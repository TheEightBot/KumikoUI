"""zoom.*, select.* and clipboard.*: real touches, wheel and keys, checked on the grid's state."""

from app import wait_for
from checks import check, equal, expect, near


def row_under(app, y):
    """The data row under a point of the grid, with the part of it above the point: 12.5 is the middle of row 12."""
    state = app.state()
    return (state["scroll"]["y"] + (y / state["zoom"] - state["headerHeight"])) / state["rowHeight"]


# ── Zoom ──


@check("zoom.pinch", "two fingers apart and together change the zoom, and the rows between them stay there")
def pinch(t):
    t.app.open(grid={"AllowZoomGestures": True})
    t.app.do("scroll", row=60)
    t.app.settle()
    x, y = 180, 300
    before = row_under(t.app, y)
    t.pinch(x, y, 100, 200)
    zoom = t.app.settle()["zoom"]
    expect(1.5 < zoom < 2.2, f"fingers twice as far apart: the zoom is {zoom}")
    near(row_under(t.app, y), before, 0.7, "the row between the fingers")
    t.pinch(x, y, 200, 100)
    near(t.app.settle()["zoom"], 1, 0.25, "the zoom after the fingers came back")
    expect(t.app.events("ZoomChanged"), "no ZoomChanged event")
    equal(t.app.state()["selectedRows"], [], "rows that the pinch selected")


@check("zoom.pinch", "the zoom stops at its limits")
def pinch_limits(t):
    t.app.open(grid={"AllowZoomGestures": True, "MinZoom": 0.8, "MaxZoom": 1.5})
    t.pinch(180, 300, 80, 320)
    near(t.app.settle()["zoom"], 1.5, 0.001, "the largest zoom")
    t.pinch(180, 300, 320, 60)
    near(t.app.settle()["zoom"], 0.8, 0.001, "the smallest zoom")


@check("zoom.pinch", "a pinch does nothing while zoom gestures are off")
def pinch_off(t):
    t.app.open()
    t.pinch(180, 300, 100, 200)
    equal(t.app.settle()["zoom"], 1, "the zoom")


@check("zoom.pan", "two fingers side by side move the rows, and one finger still scrolls at another zoom")
def two_finger_pan(t):
    t.app.open(grid={"AllowZoomGestures": True, "ZoomFactor": 1.5})
    t.two_finger_pan(180, 450, 0, -240)
    state = t.app.settle()
    near(state["scroll"]["y"], 240 / 1.5, 30, "the rows moved by two fingers")
    near(state["zoom"], 1.5, 0.1, "the zoom")
    before = state["scroll"]["y"]
    t.drag(180, 450, 180, 300)
    near(t.app.settle()["scroll"]["y"] - before, 150 / 1.5, 25, "the rows moved by one finger")


@check("zoom.wheel", "the wheel zooms with the modifier held, and scrolls without it")
def wheel(t):
    t.app.open(grid={"AllowZoomGestures": True})
    before = row_under(t.app, 300)
    t.mouse("wheel", 180, 300, notches=1, modifiers=[t.command])
    # A Mac reports how far the wheel would scroll, not its notches
    notch = 1.026 if t.platform == "catalyst" else 1.1
    state = t.app.wait(lambda s: s["zoom"] > 1.005, "the wheel zooms")
    near(state["zoom"], notch, 0.011, "the zoom after one notch")
    near(row_under(t.app, 300), before, 0.1, "the row under the pointer")
    t.mouse("wheel", 180, 300, notches=-1, modifiers=[t.command])
    near(t.app.wait(lambda s: s["zoom"] < 1.005, "the wheel zooms back")["zoom"], 1, 0.011, "the zoom after a notch back")
    t.mouse("wheel", 180, 300, notches=-3)
    state = t.app.wait(lambda s: s["scroll"]["y"] > 0, "the wheel scrolls")
    near(state["zoom"], 1, 0.011, "the zoom while the wheel scrolls")


@check("zoom.wheel", "the wheel scrolls, and does not zoom, while no modifier is held")
def wheel_scrolls(t):
    t.app.open(grid={"AllowZoomGestures": True})
    t.mouse("wheel", 180, 300, notches=-3)
    state = t.app.wait(lambda s: s["scroll"]["y"] != 0, "the wheel scrolls")
    expect(state["scroll"]["y"] > 0, "the rows moved the wrong way")
    near(state["zoom"], 1, 0.001, "the zoom")


@check("zoom.edit", "an open editor grows with its cell and keeps its text")
def zoom_edit(t):
    t.app.open(grid={"AllowZoomGestures": True})
    t.double_tap_cell(3, "Name")
    t.app.wait(lambda s: s["edit"]["isEditing"], "the cell is edited")
    t.type_text("Zoomed")
    t.app.wait(lambda s: s["text"] and s["text"]["text"] == "Zoomed", "the editor has the typed text")
    # Not on the editor: there a finger selects text
    t.pinch(200, 400, 120, 180)
    state = t.app.settle()
    expect(state["zoom"] > 1.2, f"the zoom is {state['zoom']}")
    expect(state["edit"]["isEditing"], "the pinch closed the editor")
    equal(state["text"]["text"], "Zoomed", "the editor's text")
    editor = t.app.node("TextBox")
    near(editor.height, state["rowHeight"] * state["zoom"], 6, "the height of the editor")
    t.key("enter")
    t.app.wait(lambda s: not s["edit"]["isEditing"], "Enter commits")
    equal(t.app.cell(3, "Name").value, "Zoomed", "the committed value")


@check("zoom.edit", "a touch finds the same cell at another zoom")
def zoom_hit(t):
    t.app.open(grid={"ZoomFactor": 1.6})
    t.tap_cell(6, "Name")
    state = t.app.wait(lambda s: s["current"], "a cell is current")
    equal((state["current"]["row"], state["current"]["column"]), (6, "Name"), "the tapped cell")


# ── Selection ──


@check("select.touch", "a tap selects a row, and a swipe scrolls without selecting")
def select_touch(t):
    t.app.open()
    t.tap_cell(2, "Name")
    state = t.app.wait(lambda s: s["selectedRows"], "a row is selected")
    equal(state["selectedRows"], [2], "the selected rows")
    if t.platform == "catalyst":
        t.mouse("wheel", 180, 300, notches=-12)  # dragging selects there
        t.app.wait(lambda s: s["scroll"]["y"] > 0, "the wheel scrolls")
    else:
        t.drag(180, 450, 180, 250)
    state = t.app.settle()
    expect(state["scroll"]["y"] > 100, "the swipe did not scroll")
    equal(state["selectedRows"], [2], "the selected rows after a swipe")


@check("select.touch", "a held finger that moves selects a range of cells")
def select_cells(t):
    t.app.open(grid={"GridSelectionUnit": "Cell", "GridSelectionMode": "Extended"})
    start, end = t.app.cell(2, "Id"), t.app.cell(6, "Name")
    t.drag(*start.center, *end.center, hold=1000, ms=800)
    state = t.app.wait(lambda s: s["cells"] and s["cells"][0]["bottom"] > s["cells"][0]["top"], "a range is selected")
    equal(state["cells"], [{"top": 2, "bottom": 6, "left": 0, "right": 1}], "the selected cells")
    equal(state["scroll"]["y"], 0, "the scroll offset")


@check("select.autoscroll", "a range that reaches the edge scrolls the grid and goes on growing")
def autoscroll(t):
    state = t.app.open(grid={"GridSelectionUnit": "Cell", "GridSelectionMode": "Extended"})
    visible = int((state["screen"]["height"] - state["headerHeight"]) / state["rowHeight"])
    x, y = t.app.cell(3, "Name").center
    t.drag(x, y, x, state["screen"]["height"] - 12, hold=1000, ms=800, rest=2500)
    state = t.app.wait(lambda s: not s["isAutoScrolling"], "the autoscroll ends with the touch")
    expect(state["scroll"]["y"] > 100, f"the grid scrolled by {state['scroll']['y']} only")
    equal(state["cells"][0]["top"], 3, "the first row of the range")
    expect(state["cells"][0]["bottom"] > visible, f"the range ends at row {state['cells'][0]['bottom']}, and {visible} rows fit the screen")


# ── Clipboard ──


def select_range(t, row1, header1, row2, header2):
    """Selects cells with the keyboard: a tap, then Shift and the arrows."""
    t.tap_cell(row1, header1)
    t.app.wait(lambda s: s["current"] and s["current"]["row"] == row1 and s["current"]["column"] == header1, "the first cell is current")
    for _ in range(row2 - row1):
        t.key("down", "shift")
    for _ in range(t.app.cell(0, header2).column - t.app.cell(0, header1).column):
        t.key("right", "shift")
    t.app.wait(lambda s: s["cells"] and (s["cells"][0]["top"], s["cells"][0]["bottom"]) == (row1, row2), "the range is selected")


def open_cells(t):
    t.app.open(columns=["Name", "Department", "Notes"], grid={"GridSelectionUnit": "Cell", "GridSelectionMode": "Extended", "IsUndoEnabled": True,
                                                            "AllowPasting": True, "AllowCellClearing": True})


def wait_clipboard(t, expected):
    wait_for(t.clipboard, lambda text: (text or "").replace("\r\n", "\n").rstrip("\n") == expected, f"the clipboard holds {expected!r}", 15, 0.3)


@check("clipboard.copy", "the copy shortcut puts the selected cells on the system clipboard")
def copy(t):
    open_cells(t)
    t.clipboard("before")
    select_range(t, 1, "Name", 2, "Department")
    t.key("c", t.command)
    wait_clipboard(t, "Person 002\tDesign\nPerson 003\tSupport")


@check("clipboard.paste", "the paste shortcut writes the cells of another app, as one undo step")
def paste(t):
    open_cells(t)
    t.clipboard("Ada\tMath\nGrace\tNavy")
    t.tap_cell(4, "Name")
    t.key("v", t.command)
    t.app.wait_event("CellsPasted")
    values = [t.app.cell(row, header).value for row in (4, 5) for header in ("Name", "Department")]
    equal(values, ["Ada", "Math", "Grace", "Navy"], "the pasted cells")
    equal(t.app.cell(6, "Name").value, "Person 007", "the cell below")
    t.key("z", t.command)
    wait_for(lambda: t.app.cell(4, "Name").value, lambda value: value == "Person 005", "undo takes the paste back")
    equal(t.app.cell(5, "Department").value, "Design", "the last pasted cell after one undo")


@check("clipboard.cut", "the cut shortcut copies the cells and empties them")
def cut(t):
    open_cells(t)
    t.clipboard("before")
    select_range(t, 1, "Name", 2, "Name")
    t.key("x", t.command)
    wait_clipboard(t, "Person 002\nPerson 003")
    wait_for(lambda: [t.app.cell(row, "Name").value or "" for row in (1, 2, 3)], lambda v: v == ["", "", "Person 004"], "the cut cells are empty")


@check("clipboard.clear", "Delete empties the cells and leaves the clipboard alone")
def clear(t):
    open_cells(t)
    t.clipboard("untouched")
    select_range(t, 1, "Name", 2, "Name")
    t.key("delete")
    t.app.wait_event("CellsCleared")
    equal([t.app.cell(row, "Name").value or "" for row in (1, 2, 3)], ["", "", "Person 004"], "the cells")
    equal(t.clipboard(), "untouched", "the clipboard")


@check("clipboard.exact", "cut and paste bring a currency and a date back to the last digit, where the cells show less")
def exact(t):
    t.app.open(columns=["Salary", "HireDate"], columnProps={"Salary": {"Format": "C0"}, "HireDate": {"Format": "MMM yyyy"}}, grid={
        "GridSelectionUnit": "Cell", "GridSelectionMode": "Extended", "AllowPasting": True, "AllowCellClearing": True})
    t.clipboard("before")
    held = lambda row: [t.app.do("value", row=row, property=name)["value"] for name in ("Salary", "HireDate")]
    t.app.do("change", row=1, property="Salary", value=1234.567)
    t.app.do("change", row=1, property="HireDate", value="2021-03-04T05:06:07")
    before, other = held(1), held(4)
    equal(before, ["1234.567", "2021-03-04T05:06:07.0000000"], "the values to cut")
    select_range(t, 1, "Salary", 1, "Hire date")
    t.key("x", t.command)
    wait_for(lambda: held(1), lambda now: all(a != b for a, b in zip(now, before)), "the cut empties both values", 15)
    expect("1,235" in t.clipboard(), f"other apps get {t.clipboard()!r}")
    t.tap_cell(4, "Salary")
    t.key("v", t.command)
    wait_for(lambda: held(4), lambda now: now != other, "the paste writes", 15)
    equal(held(4), before, "the pasted values")
