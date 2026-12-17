"""feature.software-keyboard: when the grid takes the keyboard on iOS, and when the software keyboard comes and goes."""

from app import wait_for
from checks import check, equal, expect

IOS = ("ios",)


def has_focus(t, what):
    wait_for(t.focus, lambda f: f["grid"], what)


@check("feature.software-keyboard", "the grid takes the keyboard on a tap only, and no software keyboard comes", only=IOS)
def on_tap_only(t):
    t.app.open()
    expect(not t.focus()["grid"], "the grid took the keyboard when it appeared")
    t.drag(180, 450, 180, 250)
    t.app.settle()
    t.app.do("change", row=1, property="Name", value="Ada")
    t.app.do("insert", row=0)
    t.app.do("scroll", y=0)
    t.app.settle()
    expect(not t.focus()["grid"], "a scroll or a change of the data took the keyboard")
    t.tap_cell(3, "Name")
    has_focus(t, "a tap gives the grid the keyboard")
    t.key("down")  # arrives after whatever keyboard the tap had shown
    t.app.wait(lambda s: s["current"]["row"] == 4, "the arrow key works")
    # UIKit also reports a keyboard without a height, for a responder that shows none
    equal([height for height in t.app.events("KeyboardShows") if float(height) > 0], [], "the heights of the keyboards or bars that came")


@check("feature.software-keyboard", "a tap in the grid ends the editing of a text field, and a scroll does not", only=IOS)
def other_field(t):
    t.app.open()
    t.app.do("focus")
    wait_for(t.focus, lambda f: f["field"], "the text field has the keyboard")
    t.drag(180, 350, 180, 200)
    expect(t.app.settle()["scroll"]["y"] > 50, "the grid did not scroll")
    expect(t.focus()["field"], "the scroll took the keyboard from the text field")
    t.tap(100, 120)
    wait_for(t.focus, lambda f: f["grid"] and not f["field"], "the tap takes the keyboard from the text field")


@check("feature.software-keyboard", "it comes once for an edit, stays from cell to cell, and goes when the edit ends", only=IOS)
def edit(t):
    t.app.open(columns=["Name", "Department", "Salary"])
    t.tap_cell(2, "Name")
    has_focus(t, "a tap gives the grid the keyboard")
    t.app.log(clear=True)
    t.key("f2")
    t.app.wait(lambda s: s["edit"]["isEditing"], "F2 edits")
    t.app.wait_event("KeyboardShows")
    equal(t.focus()["type"], "text", "the keyboard of a name")
    for column in ("Department", "Salary"):
        t.key("tab")
        t.app.wait(lambda s: s["edit"]["isEditing"] and s["edit"]["cell"]["column"] == column, f"Tab edits {column}")
    equal(wait_for(t.focus, lambda f: f["type"] == "numbers", "the keyboard for numbers")["grid"], True, "the grid has the keyboard")
    equal(t.app.events("KeyboardHides"), [], "how often the keyboard closed on the way")
    t.key("escape")
    t.app.wait(lambda s: not s["edit"]["isEditing"], "Escape ends the edit")
    t.app.wait_event("KeyboardHides")
    expect(t.focus()["grid"], "the grid lost the keyboard with the edit")


@check("feature.software-keyboard", "it goes with the filter cell and with the filter popup", only=IOS)
def filters(t):
    t.app.open(grid={"ShowFilterRow": True})
    t.tap_node(t.app.node("TextBox", "Name"))
    t.app.wait_event("KeyboardShows")
    t.tap_cell(0, "Name")
    t.app.wait_event("KeyboardHides")
    t.app.log(clear=True)
    header = t.app.node("ColumnHeader", "Name")
    t.tap(header.x + header.width - 15, header.y + header.height / 2)
    t.app.wait(lambda s: s["popup"], "the filter popup")
    t.app.wait_event("KeyboardShows")
    t.key("escape")
    t.app.wait(lambda s: not s["popup"], "the popup closes")
    t.app.wait_event("KeyboardHides")


@check("feature.software-keyboard", "a read-only grid and a disabled one leave the keyboard alone", only=IOS)
def unusable(t):
    for name, value in (("IsReadOnly", True), ("IsEnabled", False)):
        t.app.open(grid={name: value})
        t.tap_cell(3, "Name")
        t.drag(180, 450, 180, 350)  # arrives after the tap
        t.app.settle()
        expect(not t.focus()["grid"], f"{name} = {value}: the tap took the keyboard")


@check("feature.software-keyboard", "taking the keyboard changes nothing for VoiceOver", only=IOS)
def reader(t):
    t.app.open(columns=["Name", "Department"], rows=8)
    before = [(e.label, e.value, e.raw["traits"], e.custom) for e in t.elements()]
    t.tap_cell(3, "Name")
    has_focus(t, "a tap gives the grid the keyboard")
    t.app.do("clear-selection")
    after = [(e.label, e.value, e.raw["traits"], e.custom) for e in t.elements()]
    equal(after, before, "the elements")
