"""Mac Catalyst: the sample runs unseen behind the other windows, and catalyst-hooks makes its input inside its own process."""

import base64
import json
import os
import socket
import subprocess
import time
from pathlib import Path

import png
from app import wait_for
from apple import Apple, Element
from checks import Unavailable

# Virtual key codes and AppKit's function key characters
KEYS = {
    "up": (126, 0xF700), "down": (125, 0xF701), "left": (123, 0xF702), "right": (124, 0xF703), "f2": (120, 0xF705), "f5": (96, 0xF708), "f10": (109, 0xF70D), "delete": (117, 0xF728),
    "home": (115, 0xF729), "end": (119, 0xF72B), "pageup": (116, 0xF72C), "pagedown": (121, 0xF72D),
}
PLAIN = {"enter": (36, "\r"), "tab": (48, "\t"), "escape": (53, "\x1b"), "space": (49, " "), "backspace": (51, "\x7f")}
LETTERS = {"a": 0, "c": 8, "v": 9, "x": 7, "y": 16, "z": 6, "f": 3, "l": 37, "k": 40, "7": 26, "8": 28}
# Bits of NSEventModifierFlags, and the virtual key codes of the keys
MODIFIERS = {"shift": 1 << 17, "ctrl": 1 << 18, "alt": 1 << 19, "meta": 1 << 20}
MODIFIER_KEYS = {"shift": 56, "ctrl": 59, "alt": 58, "meta": 55}


class Catalyst(Apple):
    """One finger is the left mouse button here, and a pinch is the trackpad's."""

    platform = "catalyst"

    def __init__(self, root, out, log):
        super().__init__(root, out, log)
        self.process = None
        self.socket = None

    # ── Start and stop ──

    def start(self, build):
        if build:
            self.build_sample("net10.0-maccatalyst", "-p:ValidateXcodeVersion=false")
        self.bundle = self.find_app("net10.0-maccatalyst")
        # In the bundle, as the app's sandbox lets it read nothing else of this folder
        self.hooks = self.bundle / "Contents/Frameworks/hooks.dylib"
        self.hooks.parent.mkdir(parents=True, exist_ok=True)
        self.run(str(Path(__file__).parent / "catalyst-hooks/build.sh"), str(self.hooks), timeout=300)
        self.start_app()

    def start_app(self):
        self.end_app()
        with socket.socket() as probe:
            probe.bind(("127.0.0.1", 0))
            self.port = probe.getsockname()[1]
        # "open -g" starts an app behind the others; started directly, it would become the active one
        self.run("open", "-g", "-n", "--env", f"DYLD_INSERT_LIBRARIES={self.hooks}", "--env", f"KUMIKO_PORT={self.port}",
                 *(part for name, value in os.environ.items() if name.startswith("KUMIKO_") for part in ("--env", f"{name}={value}")),
                 "--stdout", str(self.out / "app.log"), "--stderr", str(self.out / "app.log"), str(self.bundle), timeout=60)
        self.process = wait_for(self.find_process, bool, "the app starts", 60)
        try:
            # macOS closes the hooks' first connection while the app starts
            window = wait_for(self.hooked, bool, "the hooks answer", 60)
            if window["inFront"] or window["alpha"] > 0:
                raise RuntimeError(f"the app came to the front: {window}")
            self.connect(self.process)
        except Exception:
            self.end_app()
            raise

    def find_process(self):
        """The one process of this bundle: the path is of this worktree, so it is no one else's."""
        found = subprocess.run(["pgrep", "-f", f"^{self.bundle}/Contents/MacOS/"], capture_output=True, text=True).stdout.split()
        return int(found[0]) if found else None

    def hooked(self):
        if self.find_process() is None:
            raise RuntimeError(self.crash_report())
        try:
            window = self.driver("ping")
            return window if window["window"] else None
        except (OSError, RuntimeError):
            self.socket = None

    def end_app(self):
        self.socket = None
        for name in ("TERM", "KILL"):
            process = self.find_process()
            if process is None:
                break
            subprocess.run(["kill", f"-{name}", str(process)], capture_output=True)
            try:
                wait_for(lambda: self.find_process() is None, bool, "the app ends", 15)
            except AssertionError:
                pass
        self.process = None

    def restart(self):
        self.start_app()

    def stop(self):
        self.after()
        self.end_app()

    def driver(self, command, **arguments):
        if self.socket is None:
            self.socket = socket.create_connection(("127.0.0.1", self.port), timeout=60).makefile("rw", encoding="utf-8", newline="\n")
        self.socket.write(json.dumps({"command": command, **arguments}) + "\n")
        self.socket.flush()
        line = self.socket.readline()
        if not line:
            self.socket = None
            raise RuntimeError("the hooks closed the connection")
        answer = json.loads(line)
        if "error" in answer:
            raise RuntimeError(f"hooks, {command}: {answer['error']}")
        return answer

    def crash_report(self):
        lines = (self.out / "app.log").read_text(errors="replace").splitlines()
        return f"the app {'hangs' if self.find_process() else 'has ended'}: " + "\n".join(lines[-25:])

    def before(self):
        super().before()
        self.driver("mouse", kind="exit", x=0, y=0)  # UIKit may have dropped the pointer since the last check: the next move enters anew

    def devflow_arguments(self):
        return ["--platform", "maccatalyst", "--agent-port", str(self.app.port), "--keep-running"]

    def screenshot(self, path):
        """The grid as it draws itself now: nothing of the unseen window is on a screen."""
        Path(path).write_bytes(base64.b64decode(self.app.call("dt-image", get=True)["png"]))

    def colors_in(self, node):
        path = self.out / "colors.png"
        self.screenshot(path)
        return len(png.colors(path, node.x + 4, node.y + 4, node.width - 8, node.height - 8))

    # ── Input ──

    def to_screen(self, x, y):
        """Points of the window, which the hooks turn into AppKit's."""
        screen = self.app.state()["screen"]
        return screen["x"] + x, screen["y"] + y

    def gesture(self, *fingers):
        if len(fingers) > 1:
            raise Unavailable("a Mac has no touch screen, and its trackpad reports no single fingers to an app")
        origin = self.to_screen(0, 0)
        steps = fingers[0]
        self.driver("mouse", kind="move", x=origin[0] + steps[0][1], y=origin[1] + steps[0][2])
        start, (last, x, y) = time.monotonic(), steps[0]
        self.driver("mouse", kind="down", x=origin[0] + x, y=origin[1] + y)
        for at, to_x, to_y in steps[1:]:
            moves = max(1, int((at - last) / 16)) if (to_x, to_y) != (x, y) else 0
            for i in range(1, moves + 1):
                self.until(start, last + (at - last) * i / moves)
                self.driver("mouse", kind="drag", x=origin[0] + x + (to_x - x) * i / moves, y=origin[1] + y + (to_y - y) * i / moves)
            self.until(start, at)
            last, x, y = at, to_x, to_y
        self.driver("mouse", kind="up", x=origin[0] + x, y=origin[1] + y)

    @staticmethod
    def until(start, ms):
        time.sleep(max(0, start + ms / 1000 - time.monotonic()))

    def double_tap(self, x, y):
        x, y = self.to_screen(x, y)
        self.driver("mouse", kind="move", x=x, y=y)
        for clicks in (1, 2):
            for kind in ("down", "up"):
                self.driver("mouse", kind=kind, x=x, y=y, clicks=clicks)

    def hold(self, x, y, ms=900):
        """What opens the menu of a cell without a secondary click, which the hooks cannot make: Shift+F10. On a header, of its column."""
        rows = min(node.y + node.height / 2 for node in self.app.nodes() if node.role == "Cell")
        self.tap(x, max(y, rows))
        self.key("f10", "shift")

    def pinch(self, x, y, before, after, ms=700):
        """Two fingers on the trackpad, with the pointer at x, y."""
        x, y = self.to_screen(x, y)
        self.driver("mouse", kind="move", x=x, y=y)
        steps = 20
        self.driver("magnify", x=x, y=y, phase=1, amount=0)
        # AppKit reports each step as the part by which the content grows over its size at the start
        for _ in range(steps):
            self.driver("magnify", x=x, y=y, phase=2, amount=(after / before - 1) / steps)
            time.sleep(ms / steps / 1000)
        self.driver("magnify", x=x, y=y, phase=4, amount=0)

    def mouse(self, kind, x, y, modifiers=(), notches=0):
        x, y = self.to_screen(x, y)
        with_flags = self.flags(modifiers)
        if with_flags:
            self.driver("modifiers", flags=with_flags, code=MODIFIER_KEYS[modifiers[0]])
        try:
            if kind == "wheel":
                self.driver("mouse", kind="move", x=x, y=y)
                for _ in range(abs(notches)):
                    self.driver("wheel", x=x, y=y, notches=1 if notches > 0 else -1)
                time.sleep(0.5)  # UIKit ends the scroll a moment after its last step, and till then a new page gets none
            elif kind == "right-click":
                raise Unavailable("UIKit passes a secondary button that is made inside the app to no gesture recognizer; the iPad target checks the same code")
            elif kind == "click":
                for step in ("move", "down", "up"):
                    self.driver("mouse", kind=step, x=x, y=y)
            else:
                self.driver("mouse", kind=kind, x=x, y=y)
        finally:
            if with_flags:
                self.driver("modifiers", flags=0, code=MODIFIER_KEYS[modifiers[0]])

    @staticmethod
    def flags(modifiers):
        return sum(MODIFIERS[modifier] for modifier in modifiers)

    def key(self, name, *modifiers):
        if modifiers:
            self.driver("modifiers", flags=self.flags(modifiers), code=MODIFIER_KEYS[modifiers[0]])
        try:
            if name in KEYS:
                self.driver("key", code=KEYS[name][0], function=KEYS[name][1])
            else:
                code, text = PLAIN.get(name) or (LETTERS[name], name)
                self.driver("key", code=code, text=text)
        finally:
            if modifiers:
                self.driver("modifiers", flags=0, code=MODIFIER_KEYS[modifiers[0]])

    def type_text(self, text):
        # As UIKit hands typed characters to the view that edits: which key makes which letter depends on this Mac's keyboard
        for character in text:
            self.commit(character)

    def check_cursor(self, name):
        """The shape that the app gives the pointer; it is recorded, and the real pointer keeps its own."""
        wait_for(lambda: self.driver("cursor")["cursor"], lambda shape: shape in {
            "Default": ("arrowCursor", "none"), "ResizeHorizontal": ("resizeLeftRightCursor", "columnResizeCursor"),
            "ResizeVertical": ("resizeUpDownCursor", "rowResizeCursor"), "Text": ("IBeamCursor",), "Hand": ("pointingHandCursor",),
        }.get(name, (name,)), f"the pointer has the shape {name}", 10)

    # ── Accessibility ──

    def page_elements(self):
        """The page's elements as UIKit gives them to VoiceOver, the grid itself included."""
        screen = self.app.state()["screen"]
        return [Element(raw, index, (screen["x"], screen["y"])) for index, raw in enumerate(self.app.call("dt-native")["elements"])]

    # ── Settings and clipboard of this one process ──

    def set_dark(self, dark):
        self.restore.append(lambda: self.driver("dark", on=False))
        self.driver("dark", on=dark)

    def set_contrast(self, high):
        self.restore.append(lambda: self.driver("contrast", on=False))
        self.driver("contrast", on=high)

    def set_text_scale(self, scale):
        raise Unavailable("macOS has no text size for a Catalyst app to follow; README.md lists the system's text size as not supported there")

    def clipboard(self, text=None):
        return self.driver("clipboard", **({} if text is None else {"set": text}))["text"]
