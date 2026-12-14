"""The Android device: an emulator of this harness, the UiAutomation driver on it, and the system settings."""

import json
import os
import re
import shutil
import socket
import subprocess
import time
from contextlib import contextmanager
from pathlib import Path

from app import App, wait_for
from checks import Unavailable
from device import Device, Missing

PACKAGE = "com.companyname.sampleapp.maui"
DRIVER = "com.kumikoui.devicetests"
AVD = "KumikoUI-MAUI-Android"
TALKBACK = "com.google.android.marvin.talkback/com.google.android.marvin.talkback.TalkBackService"

# android.view.accessibility.AccessibilityNodeInfo action ids
ACTIONS = {
    "click": 0x10, "long-click": 0x20, "reader-focus": 0x40, "clear-reader-focus": 0x80, "scroll-forward": 0x1000,
    "scroll-backward": 0x2000, "set-text": 0x200000, "expand": 0x40000, "collapse": 0x80000, "select": 0x4, "dismiss": 0x100000,
}
KEYS = {
    "up": 19, "down": 20, "left": 21, "right": 22, "enter": 66, "tab": 61, "escape": 111, "space": 62, "f2": 132, "delete": 112,
    "backspace": 67, "home": 122, "end": 123, "pageup": 92, "pagedown": 93, "back": 4,
    **{chr(97 + i): 29 + i for i in range(26)},
}
MODIFIERS = {"shift": 0x41, "alt": 0x12, "ctrl": 0x3000, "meta": 0x30000}


class Element:
    """One node of the platform's accessibility tree, in the words that every target uses; bounds in DIPs from the grid's corner."""

    def __init__(self, raw, origin, density):
        self.raw = raw
        self.id = raw["id"]
        self.label = raw["text"] or raw["description"] or ""
        self.value = raw["state"]
        left, top, right, bottom = raw["bounds"]
        self.x, self.y = (left - origin[0]) / density, (top - origin[1]) / density
        self.width, self.height = (right - left) / density, (bottom - top) / density
        self.selected = raw["selected"]
        self.checked = raw["checked"] if raw["checkable"] else None
        self.is_text_box = raw["editable"]
        if self.is_text_box:
            self.label, self.value = raw["hint"] or "", raw["text"]
        self.custom = [action["label"] for action in raw["actions"] if action["label"] and action["id"] > 0xFFFFFF]

    @property
    def is_header(self):
        return self.raw["heading"]

    def __repr__(self):
        return f"<{self.label!r} value={self.value!r} at {self.x:.0f},{self.y:.0f}>"


class Android(Device):
    platform = "android"

    def __init__(self, root, out, log):
        self.root, self.out, self.log = root, out, log
        self.sdk = Path(os.environ.get("ANDROID_HOME") or Path.home() / "Library/Android/sdk")
        self.adb_path = shutil.which("adb") or str(self.sdk / "platform-tools/adb")
        self.serial = None
        self.emulator = None
        self.app = None
        self.socket = None
        self.instrumentation = None
        self.restore = []

    # ── Tools ──

    def adb(self, *arguments, timeout=60, check=True, binary=False):
        command = [self.adb_path, *(["-s", self.serial] if self.serial else []), *arguments]
        result = subprocess.run(command, capture_output=True, timeout=timeout, stdin=subprocess.DEVNULL)
        if check and result.returncode:
            raise RuntimeError(f"adb {' '.join(arguments)[:200]}: {result.stderr.decode(errors='replace')[:500]}")
        return result.stdout if binary else result.stdout.decode(errors="replace").strip()

    def shell(self, command, **options):
        return self.adb("shell", command, **options)

    # ── Start and stop ──

    def start(self, build):
        if not Path(self.adb_path).exists():
            raise Missing("adb was not found: set ANDROID_HOME")
        self.start_emulator()
        if build:
            self.build()
        if PACKAGE not in self.shell(f"pm list packages {PACKAGE}"):
            raise Missing("the sample is not installed on the emulator: run without --no-build")
        self.shell("settings put global stay_on_while_plugged_in 7; svc power stayon true; input keyevent WAKEUP; wm dismiss-keyguard")
        self.shell("settings put global hide_error_dialogs 0", check=False)
        # A run that was killed left its settings behind
        self.shell("ime reset; cmd uimode night no; settings put system font_scale 1.0; settings delete secure enabled_accessibility_services", check=False)
        self.start_driver()
        self.start_app()

    def start_emulator(self):
        for line in self.adb("devices").splitlines()[1:]:
            serial, _, state = line.partition("\t")
            if not serial.startswith("emulator-") or state != "device":
                continue
            name = subprocess.run([self.adb_path, "-s", serial, "emu", "avd", "name"], capture_output=True, text=True,
                                  timeout=20, stdin=subprocess.DEVNULL).stdout.split("\n")[0].strip()
            if name == AVD:
                self.serial = serial
                return
        emulator = self.sdk / "emulator/emulator"
        if not emulator.exists():
            raise Missing(f"the Android emulator was not found at {emulator}")
        if not (Path.home() / f".android/avd/{AVD}.ini").exists():
            self.create_avd()
        used = re.findall(r"emulator-(\d+)", self.adb("devices"))
        port = next(p for p in range(5590, 5680, 2) if str(p) not in used)
        self.log(f"starting the emulator {AVD} on port {port}")
        self.emulator = subprocess.Popen(
            [str(emulator), "-avd", AVD, "-port", str(port), "-no-window", "-no-audio", "-no-snapshot", "-no-boot-anim", "-gpu", "host"],
            stdout=open(self.out / "emulator.log", "w"), stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL)
        self.serial = f"emulator-{port}"

        def booted():
            if self.emulator.poll() is not None:
                raise Missing(f"the emulator ended: see {self.out / 'emulator.log'}")
            return self.shell("getprop sys.boot_completed", check=False)

        wait_for(booted, lambda value: value == "1", "the emulator has booted", 600, 2)

    def create_avd(self):
        images = sorted(self.sdk.glob("system-images/android-35/google_apis*/arm64-v8a"))
        manager = next(iter(sorted(self.sdk.glob("cmdline-tools/*/bin/avdmanager"))), None)
        if not images or not manager:
            raise Missing(f"there is no emulator {AVD}, and no Android 35 system image and avdmanager to create it with")
        image = ";".join(images[0].relative_to(self.sdk).parts)
        subprocess.run([str(manager), "create", "avd", "-n", AVD, "-k", image, "-d", "pixel_7"], input=b"no\n", check=True, timeout=120)

    def build(self):
        self.log("building and installing the sample")
        log = self.out / "build.log"
        with open(log, "w") as file:
            result = subprocess.run(
                ["dotnet", "build", "samples/SampleApp.Maui/SampleApp.Maui.csproj", "-f", "net10.0-android", "-c", "Debug", "-m:4", "-t:Install",
                 f"-p:AdbTarget=-s {self.serial}", "-v:q", "-nologo"],
                cwd=self.root, stdout=file, stderr=subprocess.STDOUT, timeout=3000, stdin=subprocess.DEVNULL)
        if result.returncode:
            raise RuntimeError(f"the build failed, see {log}:\n" + "\n".join(log.read_text().splitlines()[-15:]))

    def start_driver(self):
        apk = self.root / "artifacts/device-tests-build/driver.apk"
        source = self.root / "eng/device-tests/maui/android-driver"
        newest = max(path.stat().st_mtime for path in source.rglob("*") if path.is_file())
        if not apk.exists() or apk.stat().st_mtime < newest:
            apk.parent.mkdir(parents=True, exist_ok=True)
            subprocess.run([str(source / "build.sh"), str(self.sdk), str(apk)], check=True, capture_output=True, timeout=300)
        self.shell(f"am force-stop {DRIVER}")
        # Another checkout signs the driver with another key
        if "Success" not in self.adb("install", "-r", "-t", "-g", str(apk), check=False, timeout=120):
            self.adb("uninstall", DRIVER, check=False)
            self.adb("install", "-t", "-g", str(apk), timeout=120)
        self.instrumentation = subprocess.Popen(
            [self.adb_path, "-s", self.serial, "shell", "am", "instrument", "-w", f"{DRIVER}/.Driver"],
            stdout=open(self.out / "driver.log", "w"), stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL)
        self.driver_port = int(self.adb("forward", "tcp:0", "localabstract:kumiko-driver"))

        def ping():
            try:
                return self.driver("ping").get("ok")
            except (OSError, ValueError, RuntimeError):
                self.socket = None
                return False

        wait_for(ping, bool, "the driver on the emulator answers", 60, 0.5)

    def driver(self, command, **arguments):
        """Sends one request to the driver on the device and returns its answer."""
        if self.socket is None:
            connection = socket.create_connection(("127.0.0.1", self.driver_port), timeout=60)
            self.socket = connection.makefile("rw", encoding="utf-8", newline="\n")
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

    def start_app(self):
        self.shell(f"am force-stop {PACKAGE}")
        self.adb("logcat", "-c", check=False)
        activity = self.shell(f"cmd package resolve-activity --brief {PACKAGE}").splitlines()[-1]
        self.shell(f"am start -n {activity}")
        port = int(self.adb("forward", "tcp:0", "tcp:9223"))
        self.app = App(port)
        wait_for(self.app.is_alive, bool, "the sample's agent answers", 240, 1)

    def restart(self):
        self.start_app()

    def quit_driver(self):
        if not self.socket:
            return
        try:
            self.driver("quit")
            self.instrumentation.wait(30)
        except (OSError, RuntimeError, ValueError, subprocess.TimeoutExpired):
            self.shell(f"am force-stop {DRIVER}", check=False)
        self.socket = None

    def stop(self):
        self.after()
        self.quit_driver()
        if self.serial and self.adb("get-state", check=False) == "device":
            self.shell(f"am force-stop {PACKAGE}; am force-stop {DRIVER}", check=False)
        if self.emulator:
            self.adb("emu", "kill", check=False)
            try:
                self.emulator.wait(60)
            except subprocess.TimeoutExpired:
                self.emulator.kill()

    def crash_report(self):
        log = self.adb("logcat", "-d", "-t", "400", check=False)
        (self.out / "crash.log").write_text(log)
        lines = [line for line in log.splitlines() if re.search(r"AndroidRuntime|FATAL|Unhandled|mono-rt|ANR in", line)]
        return "the app ended or hangs: " + ("\n".join(lines[-25:]) or "see crash.log")

    def after(self):
        while self.restore:
            self.shell(self.restore.pop(), check=False)

    def devflow_arguments(self):
        # The suite asks `uiautomator dump` where the grid is, and the system connects one such client at a time
        self.quit_driver()
        # A drag that starts near the edge of the screen is the system's Back, which leaves the app
        for side in ("left", "right"):
            self.shell(f"settings put secure back_gesture_inset_scale_{side} 0")
        return ["--platform", "android", "--device", self.serial, "--keep-running"]

    def screenshot(self, path):
        Path(path).write_bytes(self.adb("exec-out", "screencap", "-p", binary=True))

    # ── Input: coordinates are DIPs from the grid's corner ──

    def to_screen(self, x, y):
        screen = self.app.state()["screen"]
        return screen["x"] + x * screen["density"], screen["y"] + y * screen["density"]

    def gesture(self, *fingers):
        """Each finger is a list of (ms, x, y)."""
        screen = self.app.state()["screen"]
        self.driver("gesture", fingers=[[[ms, screen["x"] + x * screen["density"], screen["y"] + y * screen["density"]] for ms, x, y in finger]
                                        for finger in fingers])

    def mouse(self, kind, x, y, modifiers=(), notches=0):
        x, y = self.to_screen(x, y)
        self.driver("mouse", kind=kind, x=x, y=y, meta=self.meta(modifiers), notches=notches)

    @staticmethod
    def meta(modifiers):
        value = 0
        for modifier in modifiers:
            value |= MODIFIERS[modifier]
        return value

    def key(self, name, *modifiers):
        self.driver("key", code=KEYS[name], meta=self.meta(modifiers))

    def type_text(self, text):
        self.shell("input text '" + text.replace(" ", "%s") + "'")

    # ── Accessibility ──

    def page_elements(self):
        """Everything on the app's page that has a text or a description."""
        return [e for e in self.tree() if e.raw["visible"] and (e.label or e.value or e.is_text_box)]

    def elements(self):
        """The grid's accessibility elements in reading order: the virtual views of its canvas."""
        nodes = self.tree()
        canvas = [e.id for e in nodes if e.raw["class"] == "android.widget.GridView"]
        return [e for e in nodes if e.raw["parent"] in canvas and e.raw["visible"]]

    def tree(self):
        screen = self.app.state()["screen"]
        return [Element(raw, (screen["x"], screen["y"]), screen["density"]) for raw in self.driver("tree", package=PACKAGE)["nodes"]]

    def perform(self, element, action):
        """An action id by name, or the label of a custom action."""
        if action in ACTIONS:
            number = ACTIONS[action]
        else:
            number = next((a["id"] for a in element.raw["actions"] if a["label"] == action), None)
            if number is None:
                raise AssertionError(f"{element} has no action '{action}', only {[a['label'] for a in element.raw['actions']]}")
        return self.driver("act", id=element.id, action=number)["done"]

    def set_value(self, element, text):
        self.driver("act", id=element.id, action=ACTIONS["set-text"], text=text)

    def reader_scroll(self, forward):
        canvas = next(e for e in self.tree() if e.raw["class"] == "android.widget.GridView")
        self.perform(canvas, "scroll-forward" if forward else "scroll-backward")

    def reader_focus(self, element):
        if not self.perform(element, "reader-focus"):
            raise AssertionError(f"{element} refused the reader's focus")

    @contextmanager
    def reader_mode(self):
        """Explore by touch, as with a screen reader: without it the system refuses a reader's focus."""
        enabled = "settings get secure touch_exploration_enabled"
        self.driver("explore", on=True)
        try:
            wait_for(lambda: self.shell(enabled), lambda value: value == "1", "explore by touch is on", 20)
            yield
        finally:
            self.driver("explore", on=False)
            wait_for(lambda: self.shell(enabled), lambda value: value != "1", "explore by touch is off", 20)

    def reader_focused(self):
        return next((e for e in self.tree() if e.raw["readerFocus"]), None)

    def announcements(self, clear=False):
        """What the app asked the platform to announce, from the accessibility events of the system."""
        return [event["text"] for event in self.driver("events", clear=clear)["events"]
                if event["package"] in (PACKAGE, None) and event["type"] == "TYPE_ANNOUNCEMENT" and event["text"]]

    @contextmanager
    def screen_reader(self):
        """Runs the real TalkBack with the test speech engine, which keeps what is said as text."""
        if not self.shell(f"pm list packages {TALKBACK.split('/')[0]}"):
            raise Unavailable("TalkBack is not on this system image")
        off = "settings put secure accessibility_enabled 0; settings delete secure enabled_accessibility_services; settings delete secure tts_default_synth"
        self.restore.append(off)
        self.driver("speech", clear=True)
        self.shell(f"settings put secure tts_default_synth {DRIVER}; pm grant {TALKBACK.split('/')[0]} android.permission.POST_NOTIFICATIONS; "
                   f"settings put secure enabled_accessibility_services {TALKBACK}; settings put secure accessibility_enabled 1")
        try:
            wait_for(lambda: self.shell("settings get secure touch_exploration_enabled"), lambda value: value == "1", "TalkBack runs", 60, 0.5)
            self.spoken()  # "TalkBack on", and what it finds on the screen
            yield
        finally:
            self.shell(off)
            wait_for(lambda: self.shell("settings get secure touch_exploration_enabled"), lambda value: value != "1", "TalkBack stops", 30, 0.5)

    def spoken(self):
        """Waits until something was said and nothing more follows, and returns it."""
        wait_for(lambda: self.driver("speech")["spoken"], bool, "TalkBack says something", 30)
        last = []

        def complete(said):
            same = said == last[-1:][0] if last else False
            last.append(said)
            return same

        return wait_for(lambda: self.driver("speech")["spoken"], complete, "TalkBack has finished", 30, 1.5)

    def speak_focus(self, element):
        self.driver("speech", clear=True)
        self.reader_focus(element)
        return self.spoken()

    def reader_swipe(self):
        """One finger to the right: TalkBack's gesture for the next element."""
        self.driver("speech", clear=True)
        self.touch_screen(*[(60 + i * 60, 450) for i in range(5)])
        return self.spoken()

    def reader_touch(self, x, y):
        """Explore by touch: one finger finds the element under it."""
        self.driver("speech", clear=True)
        self.touch_screen((x, y))
        return self.spoken()

    def reader_double_tap(self):
        """Anywhere on the screen: activates the element that was read."""
        self.touch_screen((200, 500))
        self.touch_screen((200, 500))

    def touch_screen(self, *points):
        """A finger on the emulator's own touch screen. What UiAutomation and the shell inject goes past TalkBack."""
        places = [[str(round(value)) for value in self.to_screen(*point)] for point in points]
        for x, y in places:
            self.adb("emu", "event", "mouse", x, y, "0", "1")
        self.adb("emu", "event", "mouse", *places[-1], "0", "0")

    # ── System settings: every change is undone after the check that made it, also when it fails ──

    def setting(self, command, restore):
        self.restore.append(restore)
        self.shell(command)

    def set_dark(self, dark):
        self.setting(f"cmd uimode night {'yes' if dark else 'no'}", "cmd uimode night no")

    def set_text_scale(self, scale):
        self.setting(f"settings put system font_scale {scale}", "settings put system font_scale 1.0")

    def wait_text_scale(self, scale):
        wait_for(lambda: self.shell("settings get system font_scale"), lambda value: float(value) == scale, "the system's text size")

    def set_contrast(self, high):
        raise Unavailable("Android has no high contrast setting that an app can read; "
                          "SystemAccessibilitySettings.HighContrast is always false there")

    def use_test_keyboard(self):
        """Makes the driver's input method the current one until the check ends."""
        name = f"{DRIVER}/.TestIme"
        if self.shell("settings get secure default_input_method") == name:
            return
        before = self.shell("settings get secure default_input_method")
        self.setting(f"ime enable {name}; ime set {name}", f"ime set {before}; ime disable {name}")
        wait_for(lambda: self.shell("settings get secure default_input_method"), lambda value: value == name, "the test input method is current", 30)

    # ── Clipboard ──

    def clipboard(self, text=None):
        self.use_test_keyboard()
        return self.driver("clipboard", **({} if text is None else {"set": text}))["text"]

    # ── Composition ──

    def ready_for_text(self):
        self.use_test_keyboard()
        wait_for(lambda: self.driver("ime"), lambda state: state["editing"], "the app's editor is connected to the test input method", 30)

    def compose(self, text):
        self.driver("ime", action="compose", text=text)

    def commit(self, text):
        self.driver("ime", action="commit", text=text)
