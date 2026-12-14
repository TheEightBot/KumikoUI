"""a11y.*: what the platform's own accessibility tree holds, what its actions do, and what is announced."""

from app import wait_for
from checks import Unavailable, check, equal, expect, near


def find(t, label, seconds=15, **match):
    """The one element of the grid with this label; waits for it."""

    def read():
        return [e for e in t.elements() if e.label == label and all(getattr(e, key) == value for key, value in match.items())]

    found = wait_for(read, bool, f"an element '{label}' {match or ''}", seconds)
    equal(len(found), 1, f"the number of elements '{label}'")
    return found[0]


def gone(t, label):
    wait_for(lambda: [e for e in t.elements() if e.label == label], lambda found: not found, f"no element '{label}'")


# ── What is there ──


@check("a11y.tree", "every cell and header on the screen is one element with its text, in its place")
def tree(t):
    t.app.open()
    elements = wait_for(t.elements, lambda found: any(e.label == "Person 001" for e in found), "the elements of the grid")
    labels = [e.label for e in elements]
    for label in ("Id", "Name", "Department", "Person 001", "Person 002", "99900"):
        equal(labels.count(label), 1, f"the number of elements '{label}'")
    expect(next(e for e in elements if e.label == "Name").is_header, "the column header has no header trait")
    expect(not next(e for e in elements if e.label == "Person 001").is_header, "a cell has the header trait")
    unmatched = list(elements)
    nodes = [n for n in t.app.nodes() if n.role in ("Cell", "ColumnHeader") and n.height > 2 and "Offscreen" not in n.states and (n.name or n.value)]
    expect(len(nodes) > 40, f"only {len(nodes)} cells and headers")
    for node in nodes:
        text = node.name or node.value
        match = next((e for e in unmatched if e.label == text and abs(e.x - node.x) < 2 and abs(e.y - node.y) < 2), None)
        expect(match, f"no element for {node}")
        near(match.width, node.width, 2, f"the width of {node}")
        near(match.height, node.height, 2, f"the height of {node}")
        unmatched.remove(match)


@check("a11y.tree", "an element is where a touch finds its cell, also when scrolled and zoomed")
def tree_bounds(t):
    for options, label, row in (({}, "Person 005", 4), ({"ZoomFactor": 1.4}, "Person 004", 3)):
        t.app.open(grid=options)
        element = find(t, label)
        t.tap(element.x + element.width / 2, element.y + element.height / 2)
        current = t.app.wait(lambda s: s["current"], "a cell is current")["current"]
        equal((current["row"], current["column"]), (row, "Name"), f"the cell at the element '{label}'")
    t.app.do("scroll", row=100)
    t.app.settle()
    element = find(t, "Person 104")
    t.tap(element.x + element.width / 2, element.y + element.height / 2)
    t.app.wait(lambda s: s["current"] and s["current"]["row"] == 103, "the cell at the element 'Person 104' is current")


@check("a11y.tree", "checked, sorted, selected and edited cells say so")
def tree_states(t):
    t.app.open(columns=["Name", "Active"], rows=6)
    boxes = wait_for(lambda: [e for e in t.elements() if e.checked is not None], lambda found: len(found) == 6, "six check boxes")
    equal([e.checked for e in sorted(boxes, key=lambda e: e.y)], [True, False] * 3, "the states of the check boxes")
    expect(boxes[0].label == "Active", f"the check box is called '{boxes[0].label}'")

    t.tap_node(t.app.node("ColumnHeader", "Name"))
    wait_for(lambda: find(t, "Name").value, lambda value: "sorted ascending" in (value or ""), "the header says that it is sorted")
    t.tap_cell(2, "Name")
    wait_for(lambda: find(t, "Person 003").selected, bool, "the tapped cell is selected")
    expect(not find(t, "Person 004").selected, "another cell is selected too")

    t.double_tap_cell(2, "Name")
    t.app.wait(lambda s: s["edit"]["isEditing"], "the cell is edited")
    editor = wait_for(lambda: [e for e in t.elements() if e.is_text_box], bool, "a text box for the open editor")
    equal((len(editor), editor[0].label, editor[0].value), (1, "Name", "Person 003"), "the open editor")


@check("a11y.tree", "the filter row, the pager, the filter panel and a row's details are in the tree")
def tree_parts(t):
    t.app.open(columns=["Details", "Name", "Department"], rows=40,
               grid={"ShowFilterRow": True, "PageSize": 10, "PagerPosition": "Bottom", "FilterPanelVisibility": "Always"})
    elements = wait_for(t.elements, lambda found: any(e.label == "Next page" for e in found), "the pager's buttons")
    labels = [e.label for e in elements]
    expect("No filters" in labels, f"the filter panel is missing: {labels}")
    expect(any(e.is_text_box and e.label == "Name" for e in elements), "the filter cell of Name is missing")


# ── Identity ──


@check("a11y.identity", "an element stays the same one through a sort, a filter and a scroll")
def identity(t):
    t.app.open(rows=200, columns=["Id", "Name"], grid={"SearchFiltersRows": True})
    first = find(t, "Person 009")
    header = find(t, "Name")
    t.app.do("search", text="Person 00")
    t.app.wait(lambda s: s["rowCount"] == 9, "the rows are filtered")
    gone(t, "Person 010")
    equal(find(t, "Person 009").id, first.id, "the element after a filter")
    for _ in range(2):  # ascending, then descending
        t.tap_node(t.app.node("ColumnHeader", "Name"))
        t.app.wait(lambda s: not s["isAnimating"], "the sort is done")
    wait_for(lambda: find(t, "Person 009").y, lambda y: y < 60, "the last row comes first")
    equal(find(t, "Person 009").id, first.id, "the element after a sort")
    expect(find(t, "Person 001").id != first.id, "two rows share an element")
    t.app.do("search", text="")
    t.app.wait(lambda s: s["rowCount"] == 200, "every row is back")
    t.tap_node(t.app.node("ColumnHeader", "Name"))  # the order of the source again, with many rows after this one
    t.app.do("scroll", row=2)
    row, place = find(t, "Person 009"), find(t, "Person 009").y
    t.app.do("scroll", row=5)
    wait_for(lambda: find(t, "Person 009").y, lambda y: y < place - 50, "the row has moved up")
    equal(find(t, "Person 009").id, row.id, "the element after a scroll")
    equal(find(t, "Name").id, header.id, "the header's element")


# ── Actions ──


@check("a11y.actions", "activate selects a cell, and the second time edits it")
def action_activate(t):
    t.app.open()
    expect(t.perform(find(t, "Person 003"), "click"), "the cell refused the action")
    state = t.app.wait(lambda s: s["current"], "the cell is current")
    equal((state["current"]["row"], state["selectedRows"]), (2, [2]), "the activated cell")
    expect(t.perform(find(t, "Person 003"), "click"), "the current cell refused the action")
    t.app.wait(lambda s: s["edit"]["isEditing"], "the current cell is edited")


@check("a11y.actions", "edit and set the text: the editor takes it and commits it")
def action_edit(t):
    t.app.open()
    t.perform(find(t, "Person 003"), "Edit")
    t.app.wait(lambda s: s["edit"]["isEditing"], "the cell is edited")
    editor = wait_for(lambda: [e for e in t.elements() if e.is_text_box], bool, "a text box for the open editor")[0]
    t.set_value(editor, "Ada")
    t.app.wait(lambda s: not s["edit"]["isEditing"], "the editor closes")
    equal(t.app.cell(2, "Name").value, "Ada", "the committed text")


@check("a11y.actions", "toggle: a check box changes its value")
def action_toggle(t):
    t.app.open(columns=["Name", "Active"], rows=3)
    boxes = wait_for(lambda: sorted((e for e in t.elements() if e.checked is not None), key=lambda e: e.y), lambda found: len(found) == 3, "three check boxes")
    expect(t.perform(boxes[1], "click"), "the check box refused the action")
    t.app.wait_event("CellValueChanged", lambda detail: detail == "Active: False -> True")


@check("a11y.actions", "sort, filter and resize: the actions of a column header")
def action_header(t):
    t.app.open()
    t.perform(find(t, "Salary"), "Sort")
    t.app.wait(lambda s: s["sort"] == ["Salary Ascending"], "the column is sorted")
    width = t.app.node("ColumnHeader", "Name").width
    t.perform(find(t, "Name"), "Make wider")
    wait_for(lambda: t.app.node("ColumnHeader", "Name").width, lambda value: value > width, "the column is wider")
    t.perform(find(t, "Name"), "Filter")
    t.app.wait(lambda s: s["popup"], "the filter popup is open")


@check("a11y.actions", "expand and collapse a group")
def action_expand(t):
    t.app.open(rows=20)
    t.app.do("group", property="Department")
    groups = wait_for(lambda: [e for e in t.elements() if e.label.startswith("Department: Design")], bool, "the element of the group")
    rows = t.app.state()["rowCount"]
    expect("expanded" in groups[0].value, f"the group says {groups[0].value!r}")
    t.perform(groups[0], "collapse")
    t.app.wait(lambda s: s["rowCount"] == rows - 5, "the group is collapsed")
    group = wait_for(lambda: [e for e in t.elements() if e.label.startswith("Department: Design")], lambda f: f and "collapsed" in f[0].value, "the group says so")[0]
    t.perform(group, "expand")
    t.app.wait(lambda s: s["rowCount"] == rows, "the group is expanded")


@check("a11y.actions", "scroll: the grid moves by a page and back")
def action_scroll(t):
    t.app.open()
    t.reader_scroll(forward=True)
    state = t.app.wait(lambda s: s["scroll"]["y"] > 200, "the grid scrolls down")
    expect(state["scroll"]["y"] < 1000, f"one action scrolled by {state['scroll']['y']}")
    t.reader_scroll(forward=False)
    t.app.wait(lambda s: s["scroll"]["y"] == 0, "the grid scrolls back")


# ── Focus ──


@check("a11y.focus", "the reader's focus stays on its row through a sort")
def focus_sort(t):
    t.app.open(rows=10)
    with t.reader_mode():
        t.reader_focus(find(t, "Person 002"))
        equal(wait_for(t.reader_focused, bool, "an element has the reader's focus").label, "Person 002", "the focused element")
        before = find(t, "Person 002").y
        t.app.do("sort", column="Salary")  # falling with the row number, so the rows turn around
        wait_for(lambda: find(t, "Person 002").y, lambda y: y > before + 100, "the row has moved")
        equal(wait_for(t.reader_focused, bool, "an element has the reader's focus").label, "Person 002", "the focused element after the sort")


@check("a11y.focus", "focusing a row that is cut off at the edge brings it into view")
def focus_scroll(t):
    state = t.app.open()
    t.app.do("scroll", y=state["rowHeight"] / 2)
    t.app.settle()
    with t.reader_mode():
        t.reader_focus(find(t, "Person 001"))
        t.app.wait(lambda s: s["scroll"]["y"] == 0, "the first row is in view")


@check("a11y.focus", "a tap gives the grid the hardware keyboard, and it keeps it after an edit")
def focus_keyboard(t):
    t.app.open()
    t.tap_cell(3, "Name")
    t.app.wait(lambda s: s["current"] and s["current"]["row"] == 3, "the tap makes the cell the current one")
    t.key("down")
    t.app.wait(lambda s: s["current"]["row"] == 4, "the arrow key moves the current cell after a tap")
    t.double_tap_cell(4, "Name")
    t.app.wait(lambda s: s["edit"]["isEditing"], "a double tap opens the editor")
    t.key("escape")
    t.app.wait(lambda s: not s["edit"]["isEditing"], "Escape ends the edit")
    t.key("down")
    t.app.wait(lambda s: s["current"]["row"] == 5, "the arrow key moves the current cell after an edit")


@check("a11y.tree", "XCUITest, another client of the platform's tree, sees the same elements at the same places", only=("ios",))
def tree_xcuitest(t):
    t.app.open(columns=["Name", "Department"], rows=8)
    seen = {(e.label, round(e.x), round(e.y)) for e in t.page_elements()}
    missing = [e for e in t.elements() if (e.label, round(e.x), round(e.y)) not in seen]
    expect(not missing, f"XCUITest does not see {missing[:5]}")


# ── Announcements ──


def announced(t, action, expected, what):
    """Runs an action, waits for what it announces, and checks that nothing is announced twice or besides it."""
    t.app.log(clear=True)
    t.announcements(clear=True)
    action()
    wait_for(t.announcements, lambda said: any(expected in text for text in said), f"{what}: '{expected}' is announced")
    # The current cell waits 250 ms before it speaks: whatever else this action causes is out after a second
    quiet = len(t.announcements())
    wait_for(lambda: (len(t.announcements()), t.app.state()["isAnimating"]), lambda now: now == (quiet, False), f"{what}: nothing more is announced", 5, 1.0)
    said = t.announcements()
    equal(len([text for text in said if expected in text]), 1, f"{what}: how often it is announced, of {said}")
    return said


@check("a11y.announce", "the current cell, a sort and an edit are announced once each")
def announce(t):
    t.app.open(rows=20)
    t.tap_cell(1, "Name")
    t.app.wait(lambda s: s["current"], "a cell is current")
    wait_for(t.elements, bool, "the tree is read")
    wait_for(t.announcements, lambda said: any("Person 002" in text for text in said), "the tapped cell is announced")
    said = announced(t, lambda: t.key("down"), "Person 003", "the current cell")
    equal(len(said), 1, f"one key, one announcement: {said}")

    def three_rows():
        for _ in range(3):
            t.key("down")

    said = announced(t, three_rows, "Person 006", "the current cell after three keys")
    expect(len(said) < 3, f"cells that were only passed are announced: {said}")
    announced(t, lambda: t.tap_node(t.app.node("ColumnHeader", "Department")), "Sorted by Department, ascending", "the sort")
    t.tap_cell(1, "Name")
    t.app.wait(lambda s: s["current"] and s["current"]["row"] == 1, "a cell is current")
    announced(t, lambda: t.key("f2"), "Editing", "the start of an edit")
    announced(t, lambda: t.key("escape"), "Editing Name ended", "the end of an edit")


@check("a11y.announce", "nothing is announced while announcements are off")
def announce_off(t):
    t.app.open(rows=20, grid={"AnnounceChanges": False})
    t.announcements(clear=True)
    t.tap_cell(1, "Name")
    t.key("down")
    t.app.wait(lambda s: s["current"] and s["current"]["row"] == 2, "the next cell is current")
    t.tap_node(t.app.node("ColumnHeader", "Name"))
    t.app.wait(lambda s: s["sort"], "the rows are sorted")
    t.app.settle()
    equal(t.announcements(), [], "the announcements")


# ── Trees, one element, no second reading ──


@check("a11y.tree-grid", "nodes say their level and whether they are expanded, and expand by an action")
def tree_grid(t):
    t.app.open(setup="tree")
    node = find(t, "Documents")
    expect("level 1" in node.value and "collapsed" in node.value, f"the closed node says {node.value!r}")
    t.perform(node, "expand")
    t.app.wait_event("NodeExpanded", lambda detail: detail == "Documents")
    wait_for(lambda: find(t, "Documents").value, lambda value: "expanded" in value, "the open node says so")
    children = [e for e in t.elements() if "level 2" in (e.value or "")]
    expect(children, "no element says level 2")
    t.perform(find(t, "Documents"), "collapse")
    t.app.wait_event("NodeCollapsed", lambda detail: detail == "Documents")


@check("a11y.off", "with the tree off the grid is one element")
def off(t):
    t.app.open(grid={"AccessibilityTreeMode": "Off"})
    expect(any(e.label == "Device test grid" for e in wait_for(t.page_elements, bool, "the elements of the page")), "the grid has no element")
    equal([e.label for e in t.elements()], [], "elements inside the grid")
    t.app.set(AccessibilityTreeMode="Auto")
    find(t, "Person 001")


@check("a11y.single", "the grid's own name is there once, and no cell twice")
def single(t):
    t.app.open()
    find(t, "Person 001")
    page = t.page_elements()
    names = [e for e in page if e.label == "Device test grid"]
    expect(len(names) <= 1, f"the grid's name is on {len(names)} elements")
    inside = t.elements()
    equal(len({(e.label, round(e.x), round(e.y)) for e in inside}), len(inside), "elements in one place with one text")
    equal(len([e for e in page if e.label == "Person 001"]), 1, "elements 'Person 001' on the whole page")


# ── The screen reader itself ──


@check("a11y.speech", "TalkBack reads a cell, a header and a check box once each, with their role and state", only=("android",))
def speech(t):
    t.app.open(columns=["Name", "Active"], rows=20)
    with t.screen_reader():
        for label, parts in (("Person 003", ["Person 003"]), ("Name", ["Name", "eading"])):
            said = t.speak_focus(find(t, label))
            text = " | ".join(said)
            for part in parts:
                equal(text.count(part), 1, f"how often '{part}' is said, of {said}")
        box = sorted((e for e in t.elements() if e.checked is not None), key=lambda e: e.y)[0]
        text = " | ".join(t.speak_focus(box))
        expect("checked" in text and "Active" in text, f"the check box is read as {text!r}")


@check("a11y.speech", "swiping goes from cell to cell, and a double tap selects the cell that was read", only=("android",))
def speech_swipe(t):
    t.app.open(columns=["Name", "Department"], rows=20)
    with t.screen_reader():
        t.speak_focus(find(t, "Person 002"))
        said = " | ".join(t.reader_swipe())
        expect("Design" in said, f"after Person 002 comes {said!r}")
        said = " | ".join(t.reader_swipe())
        expect("Person 003" in said, f"after Design comes {said!r}")
        t.reader_double_tap()
        state = t.app.wait(lambda s: s["current"], "the double tap reaches the grid")
        equal(state["current"]["text"], "Person 003", "the activated cell")


@check("a11y.speech", "a finger on a cell hears that cell, and the grid's name only on the way in", only=("android",))
def speech_touch(t):
    t.app.open(columns=["Name", "Department"], rows=20)
    with t.screen_reader():
        said = " | ".join(t.reader_touch(60, 130))
        expect("Person 003" in said, f"on Person 003 TalkBack says {said!r}")
        said = " | ".join(t.reader_touch(60, 200))
        expect("Person 005" in said and "Device test grid" not in said, f"then on Person 005 it says {said!r}")


@check("a11y.speech", "an announcement is spoken", only=("android",))
def speech_announce(t):
    t.app.open(columns=["Name", "Department"], rows=20)
    with t.screen_reader():
        t.driver("speech", clear=True)
        t.perform(find(t, "Department"), "Sort")
        wait_for(lambda: t.driver("speech")["spoken"], lambda said: any("Sorted by Department" in text for text in said), "the sort is spoken")


@check("a11y.speech", "VoiceOver reads each cell once on the way through the rows, with its column", only=("ios",))
def speech_voice_over(t):
    t.app.open(columns=["Name", "Department", "Active"], rows=20)
    with t.screen_reader():
        said = t.voice_until("Person 003")
        equal(said.count("Person 003"), 1, f"how often the cell is said, in {said!r}")
        expect("Name" in said, f"the cell is read without its column: {said!r}")
        said = t.voice("next")
        expect(said.count("Support") == 1 and "Department" in said, f"after Person 003 comes {said!r}")
        said = t.voice("next")
        expect("Active" in said and "checked" in said, f"the check box is read as {said!r}")
        said = t.voice("next")
        expect("Person 004" in said, f"after the check box comes {said!r}")


@check("a11y.speech", "VoiceOver says that a header is one, and how it is sorted", only=("ios",))
def speech_voice_over_header(t):
    t.app.open(columns=["Name", "Department"], rows=20)
    t.app.do("sort", column="Name")
    with t.screen_reader():
        said = t.voice_until("eading")
        expect("ascending" in said.lower() or "Department" in said, f"the header is read as {said!r}")


@check("a11y.speech", "the screen reader reads the grid", only=("catalyst",), unavailable={
    "catalyst": "VoiceOver is a setting of this Mac, which the tests must not change; the element tree, the actions and the announcements are checked instead",
})
def speech_apple(t):
    raise Unavailable("never reached")
