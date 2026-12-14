"""The MAUI sample on Windows, in the virtual machine that ../windows/vm.py prepared: real input, and UI Automation as a client."""

import json
import os
import sys
import time
from contextlib import contextmanager
from pathlib import Path

import vm
from app import App, AppError, LeaseLost, wait_for
from checks import Unavailable, results
from device import Device, Missing

PORT = 9223
FOLDER = rf"{vm.WORK}\src\samples\SampleApp.Maui\bin\Debug\net10.0-windows10.0.19041.0\win-arm64"
GRID = "KumikoDataGrid"  # the class of the grid's element
CURSORS = {"Default": "arrow", "Hand": "hand", "ResizeHorizontal": "ew-resize", "ResizeVertical": "ns-resize", "Text": "text"}
NO_ACTION = "UI Automation has no pattern for '{}': there it is an item of the header's menu, which ShowContextMenu opens (see the Windows check of the same scenario)"


class RemoteApp(App):
    """The same agent, asked from inside the virtual machine: it listens there only."""

    def __init__(self, driver):
        super().__init__(PORT)
        self.driver = driver

    def send(self, path, body, timeout):
        try:
            answer = self.driver.call("http", port=self.port, method="GET" if body is None else "POST", path=f"/api/v1/{path}", body=None if body is None else json.dumps(body),
                                      headers={"X-DevFlow-Lease": "eng-device-tests"}, seconds=timeout, timeout=timeout + 30)
            if answer["status"] >= 400:
                text = answer["body"]
                raise (LeaseLost if '"reason":"lease"' in text.replace(" ", "") else AppError)(f"{path}: {text[:2000]}")
            return json.loads(answer["body"])
        except (vm.VmError, ValueError) as error:
            raise AppError(f"{path}: {error}") from None


class Element:
    """One element of UI Automation in the words that every target uses; bounds in DIPs from the grid's corner."""

    def __init__(self, raw, origin):
        self.raw = raw
        self.id = raw["id"]
        self.role = raw["role"]
        self.label = raw["name"]
        self.x, self.y = raw["x"] - origin[0], raw["y"] - origin[1]
        self.width, self.height = raw["width"], raw["height"]
        self.selected = raw.get("selected", False)
        self.checked = raw.get("checked")
        self.is_text_box = raw["role"] == "Edit"
        self.is_header = raw["role"] == "HeaderItem"
        if self.is_text_box:
            self.value = raw.get("value", "")
        else:
            level = f"level {raw['level']}" if "level" in raw else ""
            expanded = raw.get("expanded", "").lower()
            self.value = ", ".join(part for part in (level, expanded if expanded != "leafnode" else "", raw["status"]) if part)

    def __repr__(self):
        return f"<{self.role} {self.label!r} value={self.value!r} at {self.x:.0f},{self.y:.0f} {self.width:.0f}x{self.height:.0f}>"


class Windows(Device):
    platform = "windows"

    def __init__(self, root, out, log):
        self.root, self.out, self.log = root, out, log
        self.driver = self.app = self.pid = None
        self.listening = False

    def call(self, command, **arguments):
        try:
            return self.driver.call(command, **arguments)
        except vm.InUse as reason:
            # Nothing more may be sent, so the run ends here, and not as a passed one; vm.py cleans up
            results.add("harness", "nobody else uses the virtual machine", "failed", f"{reason}. The checks from here on did not run")
            sys.exit(1)

    # ── Start and stop ──

    def start(self, build):
        if os.environ.get("KUMIKO_VM_MISSING"):
            raise Missing(os.environ["KUMIKO_VM_MISSING"])
        self.driver = vm.Driver(os.environ["KUMIKO_VM_MAILBOX"])
        self.driver.keep_alive()
        self.call("begin")
        self.start_app()

    def start_app(self):
        self.pid = self.call("start", file=rf"{FOLDER}\SampleApp.Maui.exe", cwd=FOLDER, log=os.environ["KUMIKO_VM_OUT"] + r"\app.log")
        self.app = RemoteApp(self.driver)
        wait_for(self.app.is_alive, bool, "the sample's agent answers", 120, 0.5)
        wait_for(lambda: self.call("attach", pid=self.pid), bool, "the app has a window", 30)
        self.call("resize", width=480, height=900)  # as narrow as a phone: the checks are the same on all
        if not self.call("front"):
            raise RuntimeError("the sample did not come to the front")

    def restart(self):
        self.call("stop", pid=self.pid)
        self.start_app()

    def stop(self):
        if not self.driver:
            return
        try:
            self.call("release")
            self.call("stop", pid=self.pid)
        except vm.VmError as error:
            self.log(f"ending the sample: {error}")
        self.driver.closed.set()

    def crash_report(self):
        state = self.call("poll", pid=self.pid)
        log = self.out / "app.log"
        return f"the app ended or hangs ({state}): " + (log.read_text(errors="replace")[-2500:] if log.exists() else "no output")

    def after(self):
        self.call("release")
        self.call("restore-all")
        if self.listening:
            self.listen("off")
        self.call("move", x=2, y=self.call("window")["height"] / self.call("window")["scale"] - 4)  # off the grid: no hover, no tooltip

    def devflow_arguments(self):
        raise NotImplementedError

    def screenshot(self, path):
        self.call("screenshot", path=os.environ["KUMIKO_VM_OUT"] + "\\" + str(Path(path).relative_to(self.out)).replace("/", "\\"))

    # ── Input: coordinates are DIPs from the grid's corner ──

    def origin(self):
        """The grid's corner in DIPs of the window's client area."""
        screen = self.app.state()["screen"]
        return screen["x"] / screen["density"], screen["y"] / screen["density"]

    def to_screen(self, x, y):
        """Pixels of a screenshot, which shows the client area."""
        screen = self.app.state()["screen"]
        return screen["x"] + x * screen["density"], screen["y"] + y * screen["density"]

    def gesture(self, *fingers):
        left, top = self.origin()
        self.call("gesture", fingers=[[[ms, left + x, top + y] for ms, x, y in finger] for finger in fingers])

    def mouse(self, kind, x, y, modifiers=(), notches=0):
        left, top = self.origin()
        if kind == "exit":
            y = -10  # the text box above the grid
        for modifier in modifiers:
            self.call("key-down", key=modifier)
        try:
            self.call("move", x=left + x, y=top + y)
            if kind == "wheel":
                for _ in range(abs(notches)):
                    self.call("wheel", delta=120 if notches > 0 else -120)
        finally:
            for modifier in modifiers:
                self.call("key-up", key=modifier)

    def key(self, name, *modifiers):
        self.call("key", key=name, modifiers=list(modifiers))

    def type_text(self, text):
        self.call("type", text=text)

    def compose(self, text):
        raise Unavailable("no input method that composes is installed in the virtual machine, and injected keys leave the Japanese one in direct input (docs/uno/verification.md, note 37)")

    def commit(self, text):
        self.call("type", text=text)  # as characters, the way dictation and the emoji panel send them

    # ── Accessibility ──

    def page_elements(self):
        origin = self.origin()
        return [e for e in (Element(raw, origin) for raw in self.call("tree")) if (e.label or e.value or e.is_text_box) and not self.is_container(e)]

    def elements(self):
        """The grid's elements in reading order, without the rows that hold them."""
        origin = self.origin()
        return [e for e in (Element(raw, origin) for raw in self.call("tree", inside=GRID)) if not self.is_container(e) and not e.raw["offscreen"]]

    @staticmethod
    def is_container(element):
        return element.role in ("DataItem", "Header") and "expanded" not in element.raw

    def act(self, element, action, **arguments):
        return self.call("act", id=element.id, action=action, **arguments)

    def perform(self, element, action):
        """The same words as on the other platforms, as the pattern that does it here."""
        if action in ("Make wider", "Filter"):
            raise Unavailable(NO_ACTION.format(action))
        if action == "click":
            self.act(element, "toggle" if element.checked is not None else "invoke")
        elif action == "Edit":  # a first activation makes the cell current, the next one opens its editor
            self.act(element, "invoke")
            self.app.wait(lambda s: s["current"], "the cell is current")
            self.act(element, "invoke")
        elif action == "Sort":
            self.act(element, "invoke")
        else:
            self.act(element, action)
        return True

    def set_value(self, element, text):
        self.act(element, "set-value", text=text)

    def grid_element(self):
        return next(Element(raw, (0, 0)) for raw in self.call("tree") if raw["class"] == GRID)

    def reader_scroll(self, forward):
        self.act(self.grid_element(), "page-down" if forward else "page-up")

    def reader_focus(self, element):
        self.act(element, "focus")

    @contextmanager
    def reader_mode(self):
        """Nothing to switch on: on Windows a reader's focus is the keyboard's. The tree follows changes for a client that listens."""
        self.listen("all")
        yield
        self.listen("off")

    def reader_focused(self):
        raw = self.call("focused")
        return raw and Element(raw, self.origin())

    def listen(self, to):
        self.call("listen", to=to)
        self.listening = to != "off"
        self.call("events", clear=True)

    def announcements(self, clear=False):
        """What the app asked the platform to announce."""
        if not self.listening:
            self.listen("announcements")
        return [event["text"] for event in self.call("events", clear=clear) if event["type"] == "notification" and event["text"]]

    # ── The system ──

    def set_dark(self, on):
        self.call("set", name="theme", value="0" if on else "1")

    def set_contrast(self, on):
        self.call("set", name="contrast", value="on" if on else "off")

    def set_text_scale(self, scale):
        self.call("set", name="text-scale", value=str(round(scale * 100)))

    def wait_text_scale(self, scale):
        time.sleep(2)  # nothing tells when every program has been told; the check before this one sees the grid follow in less

    def clipboard(self, text=None):
        if os.environ.get("KUMIKO_VM_CLIPBOARD") != "own":
            raise Unavailable("the virtual machine shares its clipboard with the Mac (Parallels: shared clipboard mode on), so a copy in it would replace what the user of the Mac has copied")
        return self.call("clipboard", text=text)

    def check_cursor(self, name):
        wait_for(lambda: self.call("cursor"), lambda shown: shown == CURSORS[name], f"Windows shows the pointer '{CURSORS[name]}'", 10)
