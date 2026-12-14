"""What every device can do, in terms of the few things that each one implements: gesture, mouse, key and the tree."""

import png


class Missing(Exception):
    """A tool or the device that the whole target needs is not there."""


class Device:
    """Coordinates are DIPs from the grid's top left corner; times are milliseconds."""

    platform = ""
    command = "ctrl"  # the modifier of the clipboard shortcuts
    has_mouse = True

    def before(self):
        """Runs before every check."""

    def after(self):
        """Runs after every check, also after a failed one: undoes what the check changed on the device."""

    def use_test_keyboard(self):
        """Chooses the input method that compose() and commit() speak for, where it is one of several."""

    def ready_for_text(self):
        """Waits until the platform would hand an input method's text to the editor that is open."""

    def devflow_arguments(self):
        """The options of eng/devflow/verify.sh for this device and the running app."""
        raise NotImplementedError

    def tap(self, x, y):
        self.gesture([(0, x, y), (60, x, y)])

    def double_tap(self, x, y):
        self.gesture([(0, x, y), (50, x, y)], [(150, x, y), (200, x, y)])

    def hold(self, x, y, ms=900):
        self.gesture([(0, x, y), (ms, x, y)])

    def hide_keyboard(self):
        """Puts the software keyboard away where it covers the grid and the grid leaves it open."""

    def send_key(self, name, *modifiers):
        """A key as it is, where key() first sees to it that the grid has the keyboard."""
        self.key(name, *modifiers)

    def drag(self, x1, y1, x2, y2, ms=500, hold=0, rest=250):
        """One finger: down, hold, move, and a rest at the end so that the lift does not throw the grid."""
        self.gesture([(0, x1, y1), (hold, x1, y1), (hold + ms, x2, y2), (hold + ms + rest, x2, y2)])

    def pinch(self, x, y, before, after, ms=700):
        """Two fingers on a level line around x, y: their distance goes from `before` to `after`."""
        self.gesture(*[[(0, x + side * before / 2, y), (ms, x + side * after / 2, y), (ms + 200, x + side * after / 2, y)] for side in (-1, 1)])

    def two_finger_pan(self, x, y, dx, dy, ms=600):
        self.gesture(*[[(0, x + side * 40, y), (ms, x + side * 40 + dx, y + dy), (ms + 250, x + side * 40 + dx, y + dy)] for side in (-1, 1)])

    def tap_node(self, node):
        self.tap(*node.center)

    def tap_cell(self, row, header):
        self.tap(*self.app.cell(row, header).center)

    def double_tap_cell(self, row, header):
        self.double_tap(*self.app.cell(row, header).center)

    def colors_in(self, node):
        """How many different colors the screen shows inside a node."""
        path = self.out / "colors.png"
        self.screenshot(path)
        screen = self.app.state()["screen"]
        x, y = self.to_screen(node.x + 4, node.y + 4)
        return len(png.colors(path, x, y, (node.width - 8) * screen["density"], (node.height - 8) * screen["density"]))
