"""The iOS simulator: XCUITest for fingers, keys, the element tree and VoiceOver (apple-driver), and simctl for the settings."""

import json
import os
import socket
import subprocess
import time
from contextlib import contextmanager

from app import wait_for
from apple import BUNDLE, Apple
from checks import Unavailable, results
from device import Missing

PAD = ("KumikoUI-MAUI-iPad-27", "com.apple.CoreSimulator.SimDeviceType.iPad-Pro-11-inch-M5-12GB")
PHONE = ("KumikoUI-MAUI-iPhone-27", "com.apple.CoreSimulator.SimDeviceType.iPhone-17-Pro")
MODIFIERS = {"shift": 1 << 1, "ctrl": 1 << 2, "alt": 1 << 3, "meta": 1 << 4}  # bits of XCUIKeyModifierFlags
# Usages of the HID keyboard page: XCTest's own way of typing drops these keys, or the app gets no key press for them
USAGES = {
    "enter": 0x28, "escape": 0x29, "backspace": 0x2A, "tab": 0x2B, "space": 0x2C, "f2": 0x3B, "f5": 0x3E, "home": 0x4A, "pageup": 0x4B, "delete": 0x4C,
    "end": 0x4D, "pagedown": 0x4E, "right": 0x4F, "left": 0x50, "down": 0x51, "up": 0x52,
}
SIZES = {1.0: "large", 1.3: "extra-extra-extra-large"}  # 17 and 23 points


def smooth(finger, frame=50):
    """The same way in short steps: a single long move is cut short by XCTest, which then lifts the finger before the grid has followed."""
    steps = [finger[0]]
    for ms, x, y in finger[1:]:
        last, from_x, from_y = steps[-1]
        count = max(1, round((ms - last) / frame)) if (x, y) != (from_x, from_y) else 1
        steps += [(last + (ms - last) * i / count, from_x + (x - from_x) * i / count, from_y + (y - from_y) * i / count) for i in range(1, count + 1)]
    return steps


class Seen:
    """An element of XCUITest's snapshot; bounds in points from the grid's corner."""

    def __init__(self, raw, origin):
        self.label, self.value, self.type = raw["label"], raw["value"], raw["type"]
        self.identifier = raw["identifier"]
        self.x, self.y, self.width, self.height = raw["x"] - origin[0], raw["y"] - origin[1], raw["width"], raw["height"]
        self.leaf = raw["children"] == 0

    def __repr__(self):
        return f"<{self.label!r} at {self.x:.0f},{self.y:.0f}>"


class Ios(Apple):
    platform = "ios"

    def __init__(self, root, out, log, device=PHONE):
        super().__init__(root, out, log)
        self.name, self.type = device
        self.udid = None
        self.booted = False
        self.runner = None
        self.socket = None
        self.is_pad = device is PAD

    def simctl(self, *arguments, **options):
        return self.run("xcrun", "simctl", *arguments, **options)

    # ── Start and stop ──

    def start(self, build):
        try:
            runtimes = json.loads(self.simctl("list", "runtimes", "available", "-j"))["runtimes"]
        except (OSError, RuntimeError) as problem:
            raise Missing(f"Xcode 27 with an iOS simulator runtime is needed: {problem}") from None
        runtimes = [r for r in runtimes if r["platform"] == "iOS" and int(r["version"].split(".")[0]) >= 27]
        if not runtimes:
            raise Missing("there is no iOS 27 simulator runtime: install it in Xcode, Settings, Components")
        devices = json.loads(self.simctl("list", "devices", "available", "-j"))["devices"]
        found = [d for group in devices.values() for d in group if d["name"] == self.name]
        self.udid = found[0]["udid"] if found else self.simctl("create", self.name, self.type, runtimes[-1]["identifier"])
        if not found or found[0]["state"] != "Booted":
            self.log(f"booting the simulator {self.name}")
            self.simctl("boot", self.udid)
            self.booted = True
        self.simctl("bootstatus", self.udid, "-b", timeout=600)
        if build:
            self.build_sample("net10.0-ios", "-p:RuntimeIdentifier=iossimulator-arm64", "-p:ValidateXcodeVersion=false")
        self.simctl("install", self.udid, str(self.find_app("net10.0-ios")), timeout=300)
        # A run that was killed left its settings behind
        for setting, value in (("appearance", "light"), ("increase_contrast", "disabled"), ("content_size", "large")):
            self.simctl("ui", self.udid, setting, value)
        self.start_app()
        self.start_runner()

    def start_app(self):
        answer = self.simctl("launch", "--terminate-running-process", self.udid, BUNDLE, timeout=120)
        self.pid = int(answer.split()[-1])
        self.connect(self.pid)

    def restart(self):
        self.start_app()

    def before(self):
        super().before()
        # XCUITest ends its runner now and then, for one under VoiceOver: then a new one, rather than failing every check after it
        try:
            alive = self.runner.poll() is None and self.driver("ping")
        except (OSError, RuntimeError, ValueError):
            alive = False
        if not alive:
            results.add("harness", "the XCUITest driver runs through the run", "failed",
                        f"it ended during the check before; a new one was started (see {self.out / 'driver.log'})")
            if self.runner.poll() is None:
                self.runner.terminate()
                self.runner.wait(60)
            ended = int(time.time())
            (self.out / "driver.log").rename(self.out / f"driver-ended-{ended}.log")
            if (self.out / "driver.xcresult").exists():
                (self.out / "driver.xcresult").rename(self.out / f"driver-ended-{ended}.xcresult")
            self.socket = None
            self.start_runner()

    def start_runner(self):
        folder = self.root / "artifacts/device-tests-build/ios-driver"
        project = self.root / "eng/device-tests/maui/apple-driver/KumikoDriver.xcodeproj"
        self.log("building the driver")
        log = self.run("xcodebuild", "build-for-testing", "-quiet", "-project", str(project), "-scheme", "KumikoDriver", "-destination",
                       f"platform=iOS Simulator,id={self.udid}", "-derivedDataPath", str(folder), timeout=900)
        (self.out / "driver-build.log").write_text(log)
        tests = sorted((folder / "Build/Products").glob("*.xctestrun"), key=lambda path: path.stat().st_mtime)[-1]
        with socket.socket() as probe:
            probe.bind(("127.0.0.1", 0))
            self.port = probe.getsockname()[1]
        environment = dict(self.tools, TEST_RUNNER_KUMIKO_PORT=str(self.port), TEST_RUNNER_KUMIKO_APP=BUNDLE)
        self.runner = subprocess.Popen(
            ["xcodebuild", "test-without-building", "-xctestrun", str(tests), "-destination", f"platform=iOS Simulator,id={self.udid}",
             "-resultBundlePath", str(self.out / "driver.xcresult")],
            stdout=open(self.out / "driver.log", "w"), stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL, env=environment)

        def ping():
            if self.runner.poll() is not None:
                raise RuntimeError(f"the driver ended: see {self.out / 'driver.log'}")
            try:
                return self.driver("ping")
            except (OSError, RuntimeError):
                return None

        self.has_mouse = wait_for(ping, bool, "the driver in the simulator answers", 300, 1)["pointer"]
        self.driver("voiceover-off")  # as a run that was killed may have left it
        # The runner is an app too, and came to the front
        self.simctl("launch", self.udid, BUNDLE)
        self.app.open()

        def arrives():
            self.driver("key", key="7", modifiers=self.flags(["meta"]))
            return self.app.events("AppKey")

        wait_for(arrives, bool, "a hardware key reaches the app: the simulator drops the first one with a modifier", 60, 1)

    def driver(self, command, **arguments):
        if self.socket is None:
            self.socket = socket.create_connection(("127.0.0.1", self.port), timeout=90).makefile("rw", encoding="utf-8", newline="\n")
        try:
            self.socket.write(json.dumps({"command": command, **arguments}) + "\n")
            self.socket.flush()
            line = self.socket.readline()
        except OSError:
            self.socket = None
            raise
        if not line:
            self.socket = None
            raise RuntimeError("the driver closed the connection")
        answer = json.loads(line)
        if "error" in answer:
            raise RuntimeError(f"driver, {command}: {answer['error']}")
        return answer

    def stop(self):
        self.after()
        if self.runner:
            try:
                self.driver("quit")
                self.runner.wait(60)
            except (OSError, RuntimeError, ValueError, subprocess.TimeoutExpired):
                self.runner.terminate()
        if self.udid:
            self.simctl("terminate", self.udid, BUNDLE, check=False)
            if self.booted:
                self.simctl("shutdown", self.udid, check=False, timeout=120)

    def crash_report(self):
        log = self.simctl("spawn", self.udid, "log", "show", "--last", "2m", "--predicate", 'process == "SampleApp.Maui"', check=False, timeout=120)
        (self.out / "crash.log").write_text(log)
        return "the app ended or hangs; see crash.log"

    def devflow_arguments(self):
        return ["--platform", "ios", "--device", self.udid, "--agent-port", str(self.app.port), "--keep-running"]

    def screenshot(self, path):
        self.simctl("io", self.udid, "screenshot", str(path))

    # ── Input ──

    def to_screen(self, x, y):
        screen = self.app.state()["screen"]
        return screen["x"] + x, screen["y"] + y

    def gesture(self, *fingers):
        screen = self.app.state()["screen"]
        self.driver("gesture", fingers=[[[ms, screen["x"] + x, screen["y"] + y] for ms, x, y in smooth(finger)] for finger in fingers])

    def mouse(self, kind, x, y, modifiers=(), notches=0):
        if not self.has_mouse:
            raise Unavailable("an iPhone has no pointer, and XCUITest sends none to it")
        if kind == "move":
            raise Unavailable("XCUITest's hover does not reach the app in the simulator; its click does, with the pointer's enter and exit")
        if kind == "wheel" and modifiers:
            raise Unavailable("XCUITest's scroll reaches the app without the modifier that is held; its click does with it")
        x, y = self.to_screen(x, y)
        self.driver("mouse", kind=kind, x=x, y=y, modifiers=self.flags(modifiers), delta=-notches * 100)

    @staticmethod
    def flags(modifiers):
        return sum(MODIFIERS[modifier] for modifier in modifiers)

    def key(self, name, *modifiers):
        if name in USAGES and not modifiers:
            self.driver("key", usage=USAGES[name])
        else:
            self.driver("key", key=name, modifiers=self.flags(modifiers))
        if name == "v" and "meta" in modifiers:
            # iOS asks once before an app reads what another one copied
            self.driver("press", label="Allow Paste", seconds=10)

    def type_text(self, text):
        self.driver("type", text=text)

    def focus(self):
        """What has the keyboard: the grid, the native field above it, or neither; and the type that the grid asks for."""
        return self.app.call("dt-native", {"focus": True})

    # ── Accessibility ──

    def page_elements(self):
        """Every element that XCUITest, a client of the same API as VoiceOver, sees in the app."""
        screen = self.app.state()["screen"]
        seen = [Seen(raw, (screen["x"], screen["y"])) for raw in self.driver("tree")["elements"]]
        return [e for e in seen if e.label or e.value]

    @contextmanager
    def screen_reader(self):
        """The simulator's own VoiceOver, which answers with what it says."""
        self.driver("voiceover-on")
        self.restore.append(lambda: self.driver("voiceover-off"))
        try:
            yield
        finally:
            self.restore.pop()()

    def voice(self, step):
        def say():
            try:
                return [self.driver(f"voiceover-{step}")["said"]]
            except RuntimeError as problem:
                # VoiceOver takes a while to start, and refuses a step while it speaks
                if "Failed to send" not in str(problem):
                    raise

        try:
            return wait_for(say, bool, "VoiceOver takes a step", 60, 1)[0]
        except AssertionError:
            if not self.is_pad:
                raise
            raise Unavailable("the simulator's VoiceOver was on for 60 s and took no step on this iPad; maui-ios checks what it says on an iPhone")

    def voice_until(self, text, step="next", limit=40):
        said = [self.voice(step)]
        while text not in said[-1]:
            if len(said) > limit:
                raise AssertionError(f"VoiceOver did not come to {text!r}; it said {said}")
            said.append(self.voice(step))
        return said[-1]

    # ── System settings ──

    def setting(self, name, value, normal):
        self.restore.append(lambda: self.simctl("ui", self.udid, name, normal))
        self.simctl("ui", self.udid, name, value)

    def set_dark(self, dark):
        self.setting("appearance", "dark" if dark else "light", "light")

    def set_contrast(self, high):
        self.setting("increase_contrast", "enabled" if high else "disabled", "disabled")

    def set_text_scale(self, scale):
        self.setting("content_size", SIZES[scale], "large")

    def wait_text_scale(self, scale):
        wait_for(lambda: self.simctl("ui", self.udid, "content_size"), lambda value: value == SIZES[scale], "the system's text size")

    # ── Clipboard ──

    def clipboard(self, text=None):
        """The simulator's pasteboard. A Simulator window may copy it to the Mac's, which no test may touch."""
        if not subprocess.run(["pgrep", "-x", "Simulator"], capture_output=True).returncode:
            synced = self.run("defaults", "read", "com.apple.iphonesimulator", "PasteboardAutomaticSync", check=False)
            if synced != "0":
                raise Unavailable("the Simulator app is open and copies this pasteboard to the Mac's clipboard: quit it, "
                                  "or turn off Edit, Automatically Sync Pasteboard")
        if text is not None:
            self.simctl("pbcopy", self.udid, input=text)
        return self.simctl("pbpaste", self.udid)
