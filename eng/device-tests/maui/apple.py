"""What the iOS simulator and Mac Catalyst share: UIKit's accessibility elements, read and used inside the app as VoiceOver does."""

import os
import re
import subprocess
import time
from contextlib import contextmanager

from app import App, wait_for
from device import Device, Missing

BUNDLE = "com.companyname.sampleapp.maui"
XCODE = "/Applications/Xcode-27.0.0.app"

# UIAccessibilityTraits
SELECTED, HEADER = 1 << 3, 1 << 16

# Bits of XCUIKeyModifierFlags and NSEventModifierFlags
MODIFIERS = {"shift": 1 << 17, "ctrl": 1 << 18, "alt": 1 << 19, "meta": 1 << 20}


class Element:
    """One accessibility element of the grid, in the words that every target uses; bounds in points from the grid's corner."""

    def __init__(self, raw, index, origin):
        self.raw, self.index = raw, index
        self.id = raw["identity"]
        self.label, self.value = raw["label"] or "", raw["value"]
        self.x, self.y = raw["x"] - origin[0], raw["y"] - origin[1]
        self.width, self.height = raw["width"], raw["height"]
        self.selected = bool(raw["traits"] & SELECTED)
        self.is_header = bool(raw["traits"] & HEADER)
        words = (self.value or "").split(", ")
        self.checked = False if "not checked" in words else True if "checked" in words else None
        self.is_text_box = raw["isTextBox"]
        self.custom = raw["actions"]

    def __repr__(self):
        return f"<{self.label!r} value={self.value!r} at {self.x:.0f},{self.y:.0f}>"


class Apple(Device):
    command = "meta"

    def __init__(self, root, out, log):
        self.root, self.out, self.log = root, out, log
        self.app = None
        self.restore = []
        self.focused = None
        self.tools = dict(os.environ)
        if os.path.isdir(XCODE):
            self.tools["DEVELOPER_DIR"] = XCODE

    def run(self, *command, timeout=60, check=True, **options):
        result = subprocess.run(command, capture_output=True, text=True, timeout=timeout, env=self.tools,
                                **({"stdin": subprocess.DEVNULL} if "input" not in options else {}), **options)
        if check and result.returncode:
            raise RuntimeError(f"{' '.join(command)[:200]}: {(result.stderr or result.stdout)[-600:]}")
        return result.stdout.strip()

    def build_sample(self, framework, *arguments):
        self.log("building the sample")
        log = self.out / "build.log"
        with open(log, "w") as file:
            result = subprocess.run(["dotnet", "build", "samples/SampleApp.Maui/SampleApp.Maui.csproj", "-f", framework, "-c", "Debug",
                                     "-v:q", "-nologo", *arguments],
                                    cwd=self.root, stdout=file, stderr=subprocess.STDOUT, timeout=3000, stdin=subprocess.DEVNULL, env=self.tools)
        if result.returncode:
            raise RuntimeError(f"the build failed, see {log}:\n" + "\n".join(log.read_text().splitlines()[-15:]))

    def find_app(self, framework):
        apps = sorted((self.root / f"samples/SampleApp.Maui/bin/Debug/{framework}").glob("*/*.app"), key=lambda path: path.stat().st_mtime)
        if not apps:
            raise Missing(f"there is no build of the sample for {framework}: run without --no-build")
        return apps[-1]

    def connect(self, pid):
        """Finds the port that the sample's agent listens on, and waits until it answers."""

        def listening():
            lines = self.run("lsof", "-nP", "-a", "-p", str(pid), "-iTCP", "-sTCP:LISTEN", check=False)
            for port in re.findall(r":(\d+) \(LISTEN\)", lines):
                app = App(int(port))
                if app.is_alive():
                    return app
            return None

        self.app = wait_for(listening, bool, "the sample's agent answers", 240, 1)

    def after(self):
        while self.restore:
            self.restore.pop()()

    # ── Accessibility ──

    def elements(self):
        """The grid's accessibility elements in reading order, read through UIKit's protocol inside the app."""
        screen = self.app.state()["screen"]
        answer = self.app.call("dt-native")
        return [Element(raw, index, (screen["x"], screen["y"])) for index, raw in enumerate(answer["elements"]) if not raw["isGrid"]]

    def native(self, element, action, **more):
        # By identity: a frame may have come between reading the elements and using one
        return self.app.call("dt-native", {"identity": element.id, "action": action, **more})["done"]

    def perform(self, element, action):
        """What VoiceOver does: a double tap, or a custom action by its label."""
        if action == "click":
            return self.native(element, "activate")
        return self.native(element, "custom", name={"expand": "Expand", "collapse": "Collapse"}.get(action, action))

    def set_value(self, element, text):
        """VoiceOver has no such action: its user types into the open editor."""
        self.key("a", self.command)
        self.type_text(text)
        self.app.wait(lambda s: s["text"] and s["text"]["text"] == text, "the typed text is in the editor")
        self.key("enter")

    def reader_scroll(self, forward):
        element = next(e for e in self.elements() if not e.is_header)
        self.native(element, "scroll-down" if forward else "scroll-up")

    @contextmanager
    def reader_mode(self):
        self.focused = None
        yield

    def reader_focus(self, element):
        self.native(element, "focus")
        self.focused = element.id

    def reader_focused(self):
        """VoiceOver keeps the element object it was on, so that object is followed."""
        return next((e for e in self.elements() if e.id == self.focused), None)

    def announcements(self, clear=False):
        """What the app hands to UIKit's announcement notification, from a recorder right before it."""
        return self.app.log(clear=clear)["announcements"]

    def compose(self, text):
        """Marked text, as UIKit's keyboards send it to the view that edits."""
        self.app.call("dt-native", {"compose": text})

    def commit(self, text):
        self.app.call("dt-native", {"commit": text})

    def ready_for_text(self):
        wait_for(lambda: self.app.call("dt-native", {"editing": True})["editing"], bool, "the grid's input view is first responder", 20)

    def pause(self, seconds):
        time.sleep(seconds)
