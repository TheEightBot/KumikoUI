"""os.*: the system's theme, text size and contrast, changed while the app runs and put back afterwards."""

from checks import check, equal, expect, near


def brightness(color):
    return sum(int(color[i:i + 2], 16) for i in (1, 3, 5)) / 3


@check("os.theme", "the grid turns dark and light again with the system")
def theme(t):
    t.set_dark(False)
    t.app.open(grid={"FollowSystemTheme": True})
    light = t.app.wait(lambda s: brightness(s["background"]) > 200, "the grid is light", 30)
    t.set_dark(True)
    dark = t.app.wait(lambda s: brightness(s["background"]) < 100, "the grid is dark", 30)
    expect(brightness(dark["textColor"]) > 150, f"the dark text color is {dark['textColor']}")
    expect(t.app.texts()[0]["color"] != "#1E1E1E", "the drawn text is still dark")
    t.set_dark(False)
    after = t.app.wait(lambda s: brightness(s["background"]) > 200, "the grid is light again", 30)
    equal((after["background"], after["textColor"]), (light["background"], light["textColor"]), "the colors")


def cell_size(t):
    """The drawn font size and the height of a cell."""
    return next(x["fontSize"] for x in t.app.texts() if x["text"] == "Person 002"), t.app.cell(1, "Name").height


@check("os.text-size", "the grid's text and rows grow with the system's text size, and shrink back")
def text_size(t):
    t.set_text_scale(1.0)
    before = t.app.open(rows=100, grid={"TextScaling": "FollowSystem"})
    near(before["textScale"], 1, 0.01, "the scale before")
    font, row = cell_size(t)
    t.set_text_scale(1.3)
    large = t.app.wait(lambda s: s["textScale"] > 1.15, "the grid's text is larger", 40)
    new_font, new_row = cell_size(t)
    near(new_font / font, large["textScale"], 0.05, "the growth of the drawn text")
    expect(new_row > row * 1.1, f"the rows went from {row} to {new_row}")
    cut = [text["text"] for text in t.app.texts() if text["neededHeight"] > text["height"] + 1]
    equal(cut, [], "texts that are higher than their rows")
    t.tap_cell(2, "Name")
    equal(t.app.wait(lambda s: s["current"], "a cell is current")["current"]["row"], 2, "the cell under a touch")
    t.set_text_scale(1.0)
    t.app.wait(lambda s: s["textScale"] < 1.01, "the grid's text is as before", 40)
    equal(cell_size(t), (font, row), "font size and row height")


@check("os.text-size", "a grid that does not follow the system keeps its size")
def text_size_off(t):
    t.set_text_scale(1.0)
    before = t.app.open(rows=100, grid={"TextScaling": "None"})
    t.set_text_scale(1.3)
    t.wait_text_scale(1.3)
    state = t.app.wait(lambda s: s["appVisible"], "the page is back")
    equal((state["textScale"], state["rowHeight"]), (1, before["rowHeight"]), "text scale and row height")


@check("os.contrast", "the grid turns to its high contrast theme with the system, and back")
def contrast(t):
    t.set_contrast(False)
    before = t.app.open(grid={"FollowSystemContrast": True})
    expect(before["theme"] != "HighContrast", "the grid starts in high contrast")
    t.set_contrast(True)
    high = t.app.wait(lambda s: abs(brightness(s["background"]) - brightness(s["textColor"])) > 250, "the grid has black and white text", 30)
    expect(high["background"] != before["background"] or high["textColor"] != before["textColor"], "no color changed")
    t.set_contrast(False)
    after = t.app.wait(lambda s: s["textColor"] == before["textColor"], "the colors are back", 30)
    equal(after["background"], before["background"], "the background")
