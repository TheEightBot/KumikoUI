"""Text: an input method that composes, characters outside the basic plane, and the labels of every shipped language."""

from app import wait_for
from checks import check, equal, expect

LANGUAGES = ["en", "de", "es", "fr", "it", "ja", "ko", "pt-BR", "zh-Hans"]
EMOJI = "\U0001F600"


def edit_name(t, switch=False):
    if not switch:
        t.use_test_keyboard()
    t.app.open()
    t.double_tap_cell(1, "Name")
    t.app.wait(lambda s: s["edit"]["isEditing"] and s["text"], "the cell is in edit mode")
    t.ready_for_text()


@check("text.ime", "a composition shows in the cell while it changes, and its result replaces it")
def composition(t):
    edit_name(t)
    t.key("end")
    before = t.app.state()["text"]["text"]
    t.compose("に")
    t.app.wait(lambda s: s["text"]["composing"] == "に" and s["text"]["text"] == before + "に", "the first composition")
    t.compose("にほん")
    t.app.wait(lambda s: s["text"]["composing"] == "にほん" and s["text"]["text"] == before + "にほん", "the composition grows in place")
    expect(not t.app.events("CellEndEdit"), "composing ended the edit")
    t.commit("日本")
    state = t.app.wait(lambda s: s["text"] and s["text"]["text"] == before + "日本", "the result replaces the composition")
    equal(state["text"]["composing"], None, "what is still being composed")
    equal(state["text"]["caret"], len(before) + 2, "the caret after the result")
    t.key("enter")
    t.app.wait(lambda s: not s["edit"]["isEditing"], "Enter ends the edit")
    equal(t.app.events("CellValueChanged"), [f"Name: {before} -> {before}日本"], "the changed values")


@check("text.ime", "a character outside the basic plane is one step of the caret and one deletion")
def surrogates(t):
    edit_name(t)
    t.key("end")
    before = t.app.state()["text"]["text"]
    t.commit("a" + EMOJI)
    state = t.app.wait(lambda s: s["text"]["text"] == before + "a" + EMOJI, "the character is in the cell")
    end = state["text"]["caret"]
    equal(end, len(before) + 3, "the caret in UTF-16 units")
    t.key("left")
    t.app.wait(lambda s: s["text"]["caret"] == end - 2, "Left steps over the whole character")
    t.key("right")
    t.app.wait(lambda s: s["text"]["caret"] == end, "Right steps over the whole character")
    t.key("backspace")
    t.app.wait(lambda s: s["text"]["text"] == before + "a", "Backspace deletes the whole character")
    t.key("escape")


@check("text.ime", "an input method that is chosen during an edit writes into the cell", only=["android"])
def switch_keyboard(t):
    edit_name(t, switch=True)
    t.compose("か")
    t.app.wait(lambda s: s["text"]["composing"] == "か", "the composition")
    t.commit("課")
    t.app.wait(lambda s: s["text"]["text"].endswith("課"), "the result")


def cut_labels(t, strings):
    """The texts drawn now that do not fit their place, or were shortened to fit it."""
    found = []
    for text in t.app.texts():
        shortened = text["text"].endswith(("…", "...")) and text["text"] not in strings
        if text["cut"] or shortened:
            found.append(f"{text['text']!r} has {text['width']:.0f} of {text['neededWidth']:.0f}")
    return found


def show(t, what):
    t.app.do("show", what=what)
    t.app.settle()


def open_in(t, language, **options):
    # Short values, so that only the grid's own labels can be too long
    t.app.open(culture=language, rows=60, columns=options.pop("columns", ["Id", "Name", "Salary"]), **options)
    return set(t.app.do("strings")["strings"])


def pager(t, language):
    strings = open_in(t, language, grid={"PageSize": 10})
    t.app.wait(lambda s: s["page"]["count"] == 6, "the pager")
    return strings


def filter_panel(t, language):
    strings = open_in(t, language, columns=["Name", "Department"], grid={"FilterPanelVisibility": "Always", "ShowFilterRow": True, "NewRowPosition": "Top", "ShowGroupPanel": True})
    t.app.do("search", text="Person 0")
    t.app.settle()
    return strings


def column_menu(t, language):
    strings = open_in(t, language, grid={"IsColumnMenuEnabled": True, "AllowColumnFreezing": True, "ShowGroupPanel": True})
    show(t, "column-menu")
    t.app.wait(lambda s: s["popup"], "the column menu")
    return strings


def row_menu(t, language):
    strings = open_in(t, language, grid={"IsRowMenuEnabled": True, "AllowDeleting": True, "AllowPasting": True})
    t.hold(*t.app.cell(2, "Name").center)
    t.app.wait(lambda s: s["popup"], "the row menu")
    return strings


def filter_popup(t, language):
    strings = open_in(t, language)
    header = t.app.node("ColumnHeader", "Name")
    t.tap(header.x + header.width - 15, header.y + header.height / 2)
    t.app.wait(lambda s: s["popup"], "the filter popup")
    return strings


def edit_form(t, language):
    strings = open_in(t, language)
    show(t, "edit-form")
    wait_for(t.app.texts, lambda texts: any("Person 001" in x["text"] for x in texts), "the edit form")
    return strings


def column_chooser(t, language):
    strings = open_in(t, language)
    show(t, "column-chooser")
    return strings


def check_languages(place, open_place):
    @check("text.languages", f"no label of {place} is cut off or left in English in any shipped language")
    def languages(t):
        problems, english = [], set()
        for language in LANGUAGES:
            strings = open_place(t, language)
            labels = {text["text"] for text in t.app.texts()}
            problems += [f"{language}: {label}" for label in cut_labels(t, strings)]
            t.app.do("close-dialogs")
            if language == "en":
                english = labels
            elif labels <= english:
                problems.append(f"{language}: every label is English")
        expect(not problems, "; ".join(problems))


for place, open_place in {"the pager": pager, "the filter panel and row": filter_panel, "the column menu": column_menu,
                          "the row menu": row_menu, "the filter popup": filter_popup, "the edit form": edit_form,
                          "the column chooser": column_chooser}.items():
    check_languages(place, open_place)
