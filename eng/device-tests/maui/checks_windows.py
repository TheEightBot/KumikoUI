"""What only Windows can be asked: the patterns of UI Automation, and the events a screen reader follows."""

import time

from app import wait_for
from checks import Unavailable, check, equal, expect, near
from checks_a11y import find

ONLY = ["windows"]


@check("a11y.tree", "the bounds are pixels of the screen: the element at a cell's middle is that cell", only=ONLY)
def hit_test(t):
    for options in ({}, {"ZoomFactor": 1.4}):
        t.app.open(grid=options)
        find(t, "Person 001")
        screen = t.app.state()["screen"]
        expect(screen["density"] > 1, "the display scale is 100%: pixels and the units of the app are the same, so this shows nothing")
        left, top = t.origin()
        for row in (0, 5):
            cell = t.app.cell(row, "Name")
            x, y = cell.center
            at = t.call("at", x=left + x, y=top + y)
            equal(at["name"], f"Person {row + 1:03}", f"the element at row {row}, {options}")
            near(at["screen"][2], cell.width * screen["density"], 2, "its width in pixels")


@check("a11y.tree", "the table patterns tell its size, the place of a cell and its header", only=ONLY)
def table(t):
    t.app.open(rows=250)
    cell = find(t, "Person 004")
    grid = t.grid_element()
    equal((grid.raw["rows"], grid.raw["columns"]), (250, 6), "rows and columns")
    equal((cell.raw["row"], cell.raw["column"]), (3, 1), "the place of the cell")
    equal([h["name"].split(",")[0] for h in t.act(cell, "headers")], ["Name"], "the header of the cell")
    far = t.act(t.grid_element(), "item", row=200, column=1)
    equal((far["name"], far["offscreen"]), ("Person 201", True), "a cell below the last one shown")


@check("a11y.actions", "a cell below comes into view, and a header's menu opens", only=ONLY)
def into_view(t):
    t.app.open(rows=250, grid={"IsColumnMenuEnabled": True})
    find(t, "Person 001")
    far = t.call("act", id=t.grid_element().id, action="item", row=200, column=1)
    t.call("act", id=far["id"], action="scroll-into-view")
    t.app.settle()
    shown = t.call("act", id=far["id"], action="again")
    equal((shown["name"], shown["offscreen"]), ("Person 201", False), "the cell")
    t.act(find(t, "Name"), "menu")
    t.app.wait(lambda s: s["popup"], "the column menu is open")


@check("a11y.focus", "each key tells a listening client the new current cell once, and the focused element is that cell", only=ONLY)
def focus_events(t):
    t.app.open(rows=20)
    find(t, "Person 001")
    t.listen("all")
    t.tap_cell(1, "Name")
    t.app.wait(lambda s: s["current"], "a cell is current")
    wait_for(lambda: t.call("events"), lambda found: any(e["type"] == "focus" and e.get("name") == "Person 002" for e in found), "the platform follows")
    time.sleep(0.5)
    for key, text in (("down", "Person 003"), ("down", "Person 004"), ("right", "Support")):
        t.call("events", clear=True)
        t.key(key)
        wait_for(lambda: t.call("events"), lambda found: any(text in (e.get("name") or "") + (e["text"] or "") for e in found if e["type"] in ("focus", "notification")), f"{key} tells {text}")
        time.sleep(0.8)  # a second one would come with the grid's own delay of 250 ms
        told = [(e["type"], e["name"] if e["type"] == "focus" else e["text"]) for e in t.call("events") if e["type"] in ("focus", "notification")]
        equal(told, [("focus", text)], f"what {key} tells")
        equal(t.reader_focused().label, text, "the focused element")


@check("a11y.focus", "assistive technology moves the focus to a cell, and the grid takes the keyboard", only=ONLY)
def take_focus(t):
    t.app.open(rows=20)
    t.act(next(e for e in t.page_elements() if e.raw["automationId"] == "dt-before"), "focus")
    t.app.wait(lambda s: s["nativeFocus"] == "before", "the text box has the keyboard")
    t.act(find(t, "Person 005"), "focus")
    t.app.wait(lambda s: s["current"] and s["current"]["row"] == 4 and s["nativeFocus"] is None, "the cell is current")
    t.key("down")
    t.app.wait(lambda s: s["current"]["row"] == 5, "the next key goes on from there")


@check("a11y.speech", "Narrator reads the grid", only=ONLY)
def speech(t):
    raise Unavailable("Narrator was not tried: starting it changes what the user of the virtual machine sees and hears, and the machine was never free. The element tree, the actions and the events are checked instead")
