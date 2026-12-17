"""feature.*: each 1.1 feature with real input."""

from concurrent.futures import ThreadPoolExecutor

from app import wait_for
from checks import check, equal, expect, near


def menu_item(t, text):
    return wait_for(lambda: [n for n in t.app.nodes() if n.role == "MenuItem" and n.name == text], bool, f"the menu item '{text}'")[0]


def edit(t, row, header, text):
    t.double_tap_cell(row, header)
    t.app.wait(lambda s: s["edit"]["isEditing"], "the cell is edited")
    t.type_text(text)
    t.app.wait(lambda s: s["text"] and s["text"]["text"] == text, f"the editor holds '{text}'")


# ── Filtering ──


@check("feature.filter-row", "typing under a header filters its column, and the clear button brings the rows back")
def filter_row(t):
    t.app.open(grid={"ShowFilterRow": True})
    box = t.app.node("TextBox", "Name")
    expect(box.y >= t.app.state()["headerHeight"] - 1, f"the filter cell is at {box}")
    t.tap_node(box)
    t.app.wait(lambda s: s["text"], "the filter cell has the keyboard")
    t.type_text("Person 01")
    t.app.wait(lambda s: s["rowCount"] == 10, "the rows 010 to 019 are left")
    equal(t.app.state()["filters"], ["Name"], "the filtered columns")
    t.key("enter")
    t.app.wait(lambda s: not s["text"], "Enter closes the editor, which covers the clear button")
    box = t.app.node("TextBox", "Name")
    t.tap(box.x + box.width - 12, box.y + box.height / 2)
    t.app.wait(lambda s: s["rowCount"] == 200, "every row is back")


@check("feature.filter-panel", "the panel says what is filtered, and its button clears it")
def filter_panel(t):
    t.app.open(grid={"ShowFilterRow": True, "FilterPanelVisibility": "WhenFiltered"})
    equal([n for n in t.app.nodes() if n.name == "Clear all"], [], "the panel without a filter")
    t.tap_node(t.app.node("TextBox", "Name"))
    t.app.wait(lambda s: s["text"], "the filter cell has the keyboard")
    t.type_text("Person 01")
    t.app.wait(lambda s: s["rowCount"] == 10, "the rows are filtered")
    t.tap_cell(0, "Name")  # puts the software keyboard away, which may cover the panel
    t.app.wait(lambda s: not s["text"], "the filter cell gives the text up")
    t.app.settle()
    button = wait_for(lambda: [n for n in t.app.nodes() if n.name == "Clear all"], bool, "the panel's button")[0]
    summary = [n.name for n in t.app.nodes() if n.role == "Text" and n.name and "Person 01" in n.name]
    equal(summary, ["Name contains Person 01"], "the panel's text")
    t.tap_node(button)
    state = t.app.wait(lambda s: s["rowCount"] == 200, "every row is back")
    equal(state["filters"], [], "the filtered columns")


@check("feature.custom-filter-popup", "the filter icon opens the app's own popup, and a tap on a range applies it")
def custom_filter(t):
    t.app.open(columns=["Id", "Name", "Score"], columnProps={"Score": {"Width": 160}})
    t.app.do("filter-popup", column="Score")
    header = t.app.node("ColumnHeader", "Score")
    t.tap(header.x + header.width - 15, header.y + header.height / 2)
    state = t.app.wait(lambda s: s["popup"], "the popup is open")
    equal(state["popup"], "RangePopup", "the open popup")
    first = wait_for(lambda: [x for x in t.app.texts() if x["text"] == "Under 100"], bool, "the popup's first range")[0]
    t.tap(first["x"] + 20, first["y"] + first["height"] / 2)
    state = t.app.wait(lambda s: not s["popup"], "the popup closes")
    equal(state["filters"], ["Score"], "the filtered columns")
    equal(state["rowCount"], len([i for i in range(1, 201) if i * 37 % 101 < 100]), "the rows with a score under 100")


# ── Headers ──


@check("feature.header-bands", "a band covers its columns, and a tap below it reaches the column")
def header_bands(t):
    t.app.open()
    t.app.do("bands")
    # A band is part of the header row and no element of its own (docs/ACCESSIBILITY.md), so its drawn text tells its place
    band = wait_for(lambda: [x for x in t.app.texts() if x["text"] == "Person"], bool, "the band")[0]
    ident, name = t.app.node("ColumnHeader", "Id"), t.app.node("ColumnHeader", "Name")
    expect(ident.x <= band["x"] and band["x"] + band["width"] > name.x + name.width / 2, f"the band is at {band}")
    expect(band["y"] + band["height"] <= name.y + 1, "the band is not above its columns")
    t.tap_node(name)
    t.app.wait(lambda s: s["sort"] == ["Name Ascending"], "the tap sorts the column under the band")
    t.tap_cell(1, "Name")
    equal(t.app.wait(lambda s: s["current"], "a cell is current")["current"]["row"], 1, "the row under a touch, below two header rows")


@check("feature.wrapped-headers", "a narrower column wraps its header, and the header row grows")
def wrapped_headers(t):
    t.app.open(columns=["HireDate", "Name"], grid={"HeaderTextWrap": "Word", "AutoHeaderHeight": True})
    header = t.app.node("ColumnHeader", "Hire date")
    t.drag(header.x + header.width, header.height / 2, header.x + header.width - 45, header.height / 2, hold=50)
    t.app.wait_event("ColumnResized")
    narrow = wait_for(lambda: t.app.node("ColumnHeader", "Hire date"), lambda n: n.height > header.height + 2, "the header row grows")
    expect(narrow.width < header.width - 30, f"the column is {narrow.width} wide")
    wrapped = [x for x in t.app.texts() if x["text"] in ("Hire date", "Hire")]
    expect(wrapped and not wrapped[0]["cut"], f"the header's text is cut off: {wrapped}")


@check("feature.header-keyboard", "Ctrl+Up reaches the headers, the arrows move, Enter sorts and Escape goes back")
def header_keyboard(t):
    t.app.open(grid={"AllowHeaderKeyboardNavigation": True})
    t.tap_cell(0, "Name")
    t.app.wait(lambda s: s["current"], "a cell is current")
    t.key("up", t.command)
    state = t.app.wait(lambda s: s["focusArea"] == "ColumnHeaders", "the headers have the keyboard")
    equal(state["focusedHeader"], "Name", "the focused header")
    t.key("right")
    t.app.wait(lambda s: s["focusedHeader"] == "Department", "the next header")
    t.key("enter")
    t.app.wait(lambda s: s["sort"] == ["Department Ascending"], "Enter sorts")
    t.key("escape")
    equal(t.app.wait(lambda s: s["focusArea"] == "Cells", "the cells have the keyboard")["current"]["column"], "Name", "the current cell")


@check("feature.context-menu", "a secondary click opens the row menu, and a tap opens none", only=("ios", "catalyst"))
def context_menu(t):
    t.app.open(grid={"IsRowMenuEnabled": True, "AllowDeleting": True})
    t.mouse("right-click", *t.app.cell(2, "Name").center)
    t.app.wait(lambda s: s["popup"], "the row menu")
    t.key("escape")
    t.app.wait(lambda s: not s["popup"], "the menu closes")
    t.tap_cell(3, "Name")
    state = t.app.wait(lambda s: s["selectedRows"] == [3], "the tap selects")
    expect(not state["popup"], "the tap opened a menu")


@check("feature.column-freezing", "the column menu freezes a column, which then stays while the others scroll")
def column_freezing(t):
    t.app.open(grid={"AllowColumnFreezing": True, "IsColumnMenuEnabled": True}, columnProps={"Notes": {"Width": 1600}}, columns=["Id", "Name", "Department", "Notes"])
    t.hold(*t.app.node("ColumnHeader", "Id").center)
    t.tap_node(menu_item(t, "Freeze left"))
    t.app.wait_event("ColumnFreezeChanged", lambda detail: detail == "Id Left")
    if t.platform == "catalyst":
        t.app.do("scroll", x=150)  # dragging selects there
    else:
        t.drag(300, 300, 100, 300)
    state = t.app.settle()
    expect(state["scroll"]["x"] > 80, "the columns did not scroll")
    near(t.app.node("ColumnHeader", "Id").x, 0, 1, "the place of the frozen column")
    # The line beside the frozen column: over the rows, it takes the next column in
    edge = t.app.node("ColumnHeader", "Id").width
    t.app.do("scroll", x=0)
    t.app.settle()
    t.drag(edge, 300, edge + 130, 300, hold=100)
    t.app.wait_event("ColumnFreezeChanged", lambda detail: detail == "Name Left")


@check("feature.group-panel", "a header dropped on the panel groups the rows, and its button takes the group away")
def group_panel(t):
    t.app.open(rows=40, grid={"ShowGroupPanel": True, "AllowGroupingByDrag": True})
    panel = t.app.node("Toolbar", "Grouped columns")
    header = t.app.node("ColumnHeader", "Department")
    t.drag(*header.center, panel.x + 120, panel.y + panel.height / 2, hold=700, ms=700)
    state = t.app.wait(lambda s: s["groups"], "the rows are grouped")
    equal(state["groups"], ["Department"], "the groups")
    expect(any((n.name or "").startswith("Department: Design") for n in t.app.nodes()), "no group header for Design")
    chip = t.app.node("Button", lambda name: "Department" in name)
    t.tap(chip.x + chip.width - 10, chip.y + chip.height / 2)
    t.app.wait(lambda s: not s["groups"], "the chip's button takes the group away")


@check("feature.group-panel", "a tap on the chip turns the order of the groups around")
def group_order(t):
    t.app.open(rows=40, grid={"ShowGroupPanel": True})
    t.app.do("group", property="Department")
    first = wait_for(lambda: [n.name for n in t.app.nodes() if (n.name or "").startswith("Department: ")], bool, "the groups")[0]
    chip = t.app.node("Button", lambda name: "Department" in name)
    t.tap(chip.x + 15, chip.y + chip.height / 2)
    wait_for(lambda: [n.name for n in t.app.nodes() if (n.name or "").startswith("Department: ")][0], lambda name: name != first, "another group comes first")


# ── Editing ──


@check("feature.new-item-row", "a tap on the new row starts an item, and Enter adds it")
def new_item(t):
    t.app.open(rows=5, columns=["Name", "Department"], grid={"NewRowPosition": "Bottom"})
    t.tap_node(t.app.node("Button", "Tap here to add a new row"))
    t.app.wait(lambda s: s["edit"]["isEditing"], "the first cell of the new row is edited")
    t.key("a", t.command)
    t.type_text("Newcomer")
    t.key("enter")
    t.app.wait(lambda s: s["edit"]["isEditing"] and s["text"] and s["text"]["text"] != "Newcomer", "Enter goes on to the next cell")
    t.key("enter")
    t.app.wait_event("NewItemCommitted")
    state = t.app.wait(lambda s: s["itemCount"] == 6, "the item is in the list")
    expect(not state["edit"]["isNewItemPending"], "an item is still pending")
    equal(t.app.cell(5, "Name").value, "Newcomer", "the new item")


@check("feature.row-edit", "the cells of a row are kept or discarded together")
def row_edit(t):
    t.app.open(columns=["Name", "Department"], grid={"EditCommitUnit": "Row"})
    edit(t, 1, "Name", "Ada")
    t.key("tab")
    t.app.wait(lambda s: s["edit"]["cell"] and s["edit"]["cell"]["column"] == "Department", "Tab goes on in the row")
    t.type_text("Math")
    t.key("enter")
    t.app.wait_event("RowEditEnded", lambda detail: detail == "committed 2")
    equal((t.app.cell(1, "Name").value, t.app.cell(1, "Department").value), ("Ada", "Math"), "the committed row")

    edit(t, 2, "Name", "Grace")
    t.key("tab")
    t.app.wait(lambda s: s["edit"]["cell"] and s["edit"]["cell"]["column"] == "Department", "Tab goes on in the row")
    expect(t.app.state()["edit"]["isRowEditing"], "the row is not being edited")
    t.key("escape")  # the cell
    t.app.wait(lambda s: not s["edit"]["isEditing"], "Escape closes the editor")
    if t.app.state()["edit"]["isRowEditing"]:
        t.key("escape")  # the row
    t.app.wait_event("RowEditEnded", lambda detail: detail.startswith("canceled"))
    equal(t.app.cell(2, "Name").value, "Person 003", "the first cell of the discarded row")


@check("feature.undo", "the undo and redo shortcuts take an edit back and make it again")
def undo(t):
    t.app.open(grid={"IsUndoEnabled": True})
    edit(t, 1, "Name", "Ada")
    t.key("enter")
    t.app.wait(lambda s: s["canUndo"], "there is something to undo")
    t.key("z", t.command)
    wait_for(lambda: t.app.cell(1, "Name").value, lambda value: value == "Person 002", "undo restores the name")
    t.key("z", t.command, "shift")
    wait_for(lambda: t.app.cell(1, "Name").value, lambda value: value == "Ada", "redo writes it again")
    equal([e["name"] for e in t.app.log()["events"] if e["name"] in ("Undone", "Redone")], ["Undone", "Redone"], "the steps")


@check("feature.read-only", "a locked cell does not open, and the next one does")
def read_only(t):
    t.app.open()
    t.app.do("lock", rows=2)
    t.double_tap_cell(1, "Name")
    t.app.wait_event("CellTapped", lambda detail: detail.startswith("1,Name"))
    t.app.settle()
    expect(not t.app.state()["edit"]["isEditing"], "the locked cell is edited")
    equal(t.app.events("CellBeginEdit"), [], "edits that began")
    t.double_tap_cell(2, "Name")
    t.app.wait(lambda s: s["edit"]["isEditing"], "the next row is edited")


# ── Rows ──


@check("feature.pinned-rows", "a pinned row stays at the top while the others scroll, and takes a tap there")
def pinned_rows(t):
    t.app.open()
    t.app.do("pin", row=49, position="Top")
    t.app.wait(lambda s: s["pinned"]["top"] == 1, "a row is pinned")
    place = wait_for(lambda: [n for n in t.app.nodes() if n.value == "Person 050"], bool, "the pinned row")[0]
    near(place.y, t.app.state()["headerHeight"], 1, "the place of the pinned row")
    t.drag(180, 500, 180, 250)
    expect(t.app.settle()["scroll"]["y"] > 100, "the rows did not scroll")
    still = next(n for n in t.app.nodes() if n.value == "Person 050")
    near(still.y, place.y, 1, "the place of the pinned row after a scroll")
    t.tap_node(still)
    equal(t.app.wait(lambda s: s["current"], "a cell is current")["current"]["text"], "Person 050", "the tapped cell")


@check("feature.row-details", "the toggle opens a row's details below it and closes them")
def row_details(t):
    t.app.open(columns=["Details", "Name", "Department"], rows=30)
    t.app.do("details")
    toggle = wait_for(lambda: [n for n in t.app.nodes() if n.role == "Cell" and n.row == 2 and n.column == 0], bool, "the toggle")[0]
    below = t.app.cell(2, "Name").y
    t.tap_node(toggle)
    t.app.wait_event("RowDetailsExpandedChanged", lambda detail: detail == "2 True")
    t.app.settle()
    moved = t.app.cell(2, "Name").y - below
    expect(moved > 30, f"the next row moved by {moved}")
    t.tap_node(toggle)
    t.app.wait_event("RowDetailsExpandedChanged", lambda detail: detail == "2 False")
    t.app.settle()
    near(t.app.cell(2, "Name").y, below, 1, "the next row after closing")


@check("feature.row-resize", "dragging a row's edge in the handle column changes its height")
def row_resize(t):
    t.app.open(grid={"AllowRowResize": True, "ShowRowDragHandle": True})
    row = t.app.cell(2, "Id")
    t.drag(12, row.y + row.height, 12, row.y + row.height + 40, hold=50)
    t.app.wait_event("RowResized", lambda detail: detail.startswith("2 "))
    near(t.app.cell(2, "Id").height, row.height + 40, 10, "the height of the row")
    near(t.app.cell(3, "Id").height, row.height, 1, "the height of the next row")


@check("feature.paging", "the pager's buttons turn the page")
def paging(t):
    t.app.open(rows=45, grid={"PageSize": 10, "PagerPosition": "Bottom"})
    equal(t.app.state()["rowCount"], 10, "the rows of a page")
    t.tap_node(t.app.node("Button", "Next page"))
    t.app.wait_event("PageChanged", lambda detail: detail == "2 of 5")
    equal(t.app.cell(0, "Name").value, "Person 011", "the first row of the second page")
    t.tap_node(t.app.node("Button", "Last page"))
    equal(t.app.wait(lambda s: s["page"]["index"] == 4, "the last page")["rowCount"], 5, "the rows of the last page")


@check("feature.virtual-source", "a million rows scroll, and only those near the screen are read")
def virtual_source(t):
    t.app.open(setup="virtual", rows=1_000_000)
    wait_for(lambda: t.app.cell(0, "Customer").value, lambda value: value and "oading" not in value, "the first rows are loaded")
    before = t.app.state()["rangeRequests"]
    for _ in range(2):
        t.gesture([(0, 180, 560), (100, 180, 160)])
    state = t.app.settle()
    expect(state["scroll"]["y"] > 500, f"a fling scrolled by {state['scroll']['y']}")
    t.app.do("scroll", row=500_000)
    t.app.settle()
    value = wait_for(lambda: t.app.cell(500_002, "Id").value, lambda text: text and "oading" not in text, "the rows in the middle are loaded")
    equal(value.replace(",", ""), "500003", "the number of the row")
    expect(t.app.state()["rangeRequests"] - before < 40, f"{t.app.state()['rangeRequests'] - before} requests")


@check("feature.skeletons", "rows that are still to come show placeholders without text, then their values")
def skeletons(t):
    t.app.open(setup="virtual", rows=100_000, grid={"ShowSkeletonRows": True})
    wait_for(lambda: t.app.cell(0, "Customer").value, lambda value: value and "oading" not in value, "the first rows are loaded")
    t.app.do("latency", ms=4000)
    t.app.do("scroll", row=50_000)
    cell = t.app.cell(50_003, "Customer")
    expect("Busy" in cell.states, f"the cell is not loading: {cell.value} {cell.states}")
    area = [x["text"] for x in t.app.texts() if x["y"] > 45]
    equal(area, [], "texts among the placeholders")
    wait_for(lambda: t.app.cell(50_003, "Customer"), lambda c: "Busy" not in c.states, "the rows arrive", 30)
    expect([x for x in t.app.texts() if x["y"] > 45], "the loaded rows have no text")


# ── What a pointer does ──


@check("feature.tooltips", "a held finger on a cut-off text shows all of it until it is lifted, and a short text shows none",
       unavailable={"catalyst": "a Mac has no touch screen; a resting pointer is checked instead"})
def tooltip_touch(t):
    t.app.open(columns=["Id", "Notes"], grid={"CellTooltipMode": "WhenTruncated", "ShowTooltipOnLongPress": True})
    x, y = t.app.cell(2, "Notes").center
    with ThreadPoolExecutor(1) as finger:
        held = finger.submit(t.hold, x, y, 5000)
        state = t.app.wait(lambda s: s["tooltip"], "the tooltip", 5)
        expect(state["tooltip"].startswith("Note 3: this text"), f"the tooltip says {state['tooltip']!r}")
        held.result(30)
    t.app.wait(lambda s: not s["tooltip"], "lifting the finger closes the tooltip")
    t.hold(*t.app.cell(3, "Id").center)
    t.app.settle()
    equal(len(t.app.events("TooltipOpening")), 1, "tooltips that opened")


@check("feature.tooltips", "a resting pointer shows the tooltip")
def tooltip_mouse(t):
    t.app.open(columns=["Id", "Notes"], grid={"CellTooltipMode": "WhenTruncated"})
    x, y = t.app.cell(2, "Notes").center
    t.mouse("move", x - 3, y)
    t.mouse("move", x, y)
    state = t.app.wait(lambda s: s["tooltip"], "the tooltip")
    expect(state["tooltip"].startswith("Note 3: this text"), f"the tooltip says {state['tooltip']!r}")
    t.mouse("move", *t.app.cell(5, "Id").center)
    t.app.wait(lambda s: not s["tooltip"], "the tooltip closes when the pointer moves on")


@check("feature.pointer-enter-exit", "a pointer enters and leaves each cell once")
def pointer_events(t):
    t.app.open()
    cells = [t.app.cell(row, "Name") for row in (1, 2)]
    t.mouse("move", *cells[0].center)
    t.app.wait_event("CellPointerEntered", lambda detail: detail == "Cell 1,Name")
    t.mouse("move", cells[0].center[0] + 5, cells[0].center[1])
    t.mouse("move", *cells[1].center)
    t.app.wait_event("CellPointerEntered", lambda detail: detail == "Cell 2,Name")
    equal(t.app.events("CellPointerEntered"), ["Cell 1,Name", "Cell 2,Name"], "the cells entered")
    equal(t.app.events("CellPointerExited"), ["Cell 1,Name"], "the cells left")
    t.mouse("exit", *cells[1].center)
    t.app.wait_event("CellPointerExited", lambda detail: detail == "Cell 2,Name")


@check("feature.cursors", "the pointer's shape follows what is under it", unavailable={
    "ios": "iPadOS draws its own pointer, and an iPhone has none", "android": "the control leaves the pointer's shape to Android and changes it on Windows and Mac Catalyst only"})
def cursors(t):
    t.app.open(columns=["Id", "Link"])
    header = t.app.node("ColumnHeader", "Id")
    t.mouse("move", header.x + header.width, header.height / 2)
    t.app.wait(lambda s: s["cursor"] == "ResizeHorizontal", "the resize cursor on a column's edge")
    t.check_cursor("ResizeHorizontal")
    link = t.app.node("Link")
    t.mouse("move", *link.center)
    t.app.wait(lambda s: s["cursor"] == "Hand", "the hand on a link")
    t.check_cursor("Hand")
    t.mouse("move", *t.app.cell(3, "Id").center)
    t.app.wait(lambda s: s["cursor"] == "Default", "the arrow on a cell")
    t.check_cursor("Default")


@check("feature.key-bindings", "a key that the app bound runs its command once, and the keys that the grid does not use go to the app", only=("ios", "catalyst"))
def key_bindings(t):
    t.app.open()
    t.app.do("bind", key="K", modifiers="Control", command="MoveDown")
    t.tap_cell(3, "Name")
    t.app.wait(lambda s: s["current"] and s["current"]["row"] == 3, "the tap makes the cell the current one")
    for row, modifier in ((4, "ctrl"), (5, "meta")):
        t.key("k", modifier)
        t.app.wait(lambda s: s["current"]["row"] == row, f"{modifier}+K moves down")
    t.app.log(clear=True)
    # Each key arrives after whatever the last one still caused, so that a command that ran twice shows at the end
    t.key("f5")
    t.app.wait_event("AppKey", lambda key: key == "KeyboardF5")
    t.key("7", "meta")
    t.app.wait_event("AppKey", lambda key: key == "Keyboard7")
    t.key("8", "meta")
    t.app.wait_event("AppShortcut")
    equal(t.app.events("AppShortcut"), ["Command+8"], "the app's shortcuts that ran")
    equal(t.app.state()["current"]["row"], 5, "the current row: each press moved once")


# ── Cells ──


@check("feature.hyperlink", "a tap on a link asks to open its address")
def hyperlink(t):
    t.app.open(columns=["Id", "Link"])
    link = next(n for n in t.app.nodes() if n.role == "Link" and n.name == "Person 003")
    t.tap(link.x + 20, link.y + link.height / 2)
    t.app.wait_event("LaunchRequested")
    equal(t.app.events("LaunchRequested"), ["https://example.com/person/3"], "the requested addresses")


@check("feature.conditional-formatting", "a rule colors the cells that meet it, also right after an edit")
def conditional(t):
    t.app.open(columns=["Id", "Score"], rows=12)
    t.app.do("rules")

    def colors():
        return {round(x["y"]): x["color"] for x in t.app.texts() if x["y"] > 39 and x["x"] > 70}

    expected = [i * 37 % 101 > 50 for i in range(1, 13)]
    found = [color for _, color in sorted(colors().items())]
    equal([color == "#FFFFFF" for color in found], expected, "the rows with the rule's white text")
    edit(t, 2, "Score", "99" if not expected[2] else "1")
    t.key("enter")
    wait_for(lambda: [color == "#FFFFFF" for _, color in sorted(colors().items())], lambda now: now[2] != expected[2], "the edited cell changes its color")


@check("feature.flash", "a value that changes flashes its cell, which fades out again")
def flash(t):
    t.app.open(columnProps={"Salary": {"ValueFlash": "Changed"}}, columns=["Name", "Salary"], grid={"RenderMode": "Software"})
    t.app.set()
    t.app.settle()
    equal(t.app.state()["needsFrames"], False, "frames before the change")
    t.app.do("change", row=2, property="Salary", value=5)
    t.app.wait(lambda s: s["needsFrames"], "the flash is drawn", 5)
    t.app.wait(lambda s: not s["needsFrames"], "the flash has faded")
    equal(t.app.cell(2, "Salary").value, "5", "the new value")


@check("feature.sparkline", "a series is drawn in its cell, and a tap selects it like any other")
def sparkline(t):
    t.app.open(columns=["Id", "Trend"], rows=6)
    cell = t.app.cell(2, "Trend")
    expect(t.colors_in(cell) > 2, "the cell of the series is blank")
    t.tap_node(cell)
    equal(t.app.wait(lambda s: s["current"], "a cell is current")["current"]["column"], "Trend", "the tapped column")


@check("feature.image-export", "the grid is written to an image of its size")
def image_export(t):
    t.app.open(rows=20, columns=["Name", "Department"])
    t.tap_cell(1, "Name")
    image = t.app.do("export-image")
    expect(image["bytes"] > 2000 and image["colors"] > 5, f"the image: {image}")
    screen = t.app.state()["screen"]
    near(image["height"] / image["width"], screen["height"] / screen["width"], 0.02, "the shape of the image")


@check("feature.tree-grid", "a tap on the arrow and the arrow keys open and close a node")
def tree(t):
    t.app.open(setup="tree")
    rows = t.app.state()["rowCount"]
    cell = t.app.cell(0, "Name")
    t.tap(cell.x + 14, cell.y + cell.height / 2)
    t.app.wait_event("NodeExpanded", lambda detail: detail == "Documents")
    expect(t.app.state()["rowCount"] > rows, "no row was added")
    t.tap(cell.x + 160, cell.y + cell.height / 2)
    t.app.wait(lambda s: s["current"] and s["current"]["row"] == 0, "the node is current")
    t.key("left")
    t.app.wait_event("NodeCollapsed", lambda detail: detail == "Documents")
    equal(t.app.state()["rowCount"], rows, "the rows")
    t.key("right")
    wait_for(lambda: t.app.events("NodeExpanded"), lambda found: len(found) == 2, "the right arrow opens the node")
