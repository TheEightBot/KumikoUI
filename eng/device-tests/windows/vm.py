"""The Windows virtual machine of the maui-windows, uno-winappsdk and uno-windows-desktop targets (see ../targets/maui-windows.md).

Builds the driver (driver/), starts it in the signed-in session of the virtual machine, and sends it commands through a mailbox: a
folder of this checkout that the machine sees as a shared folder. Everything else in the machine happens through the driver, in one
folder of its own, WORK.

Command line, for the shell scripts in ../targets and for work by hand:
    vm.py run <target> <command...>   prepares the machine, builds the target, runs the command with KUMIKO_VM_* set, and cleans up
                                      (KUMIKO_WINDOWS_VM_KEEP=1 leaves the build there for --no-build)
    vm.py clean                       removes everything the tests left in the machine
"""

import json
import os
import re
import shutil
import signal
import subprocess
import sys
import threading
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
BUILD = ROOT / "artifacts/device-tests-build"
NAME = os.environ.get("KUMIKO_WINDOWS_VM", "Windows 11 Dev")
WORK = os.environ.get("KUMIKO_WINDOWS_VM_FOLDER", r"C:\kumiko-device-tests")
IDLE = 300  # seconds without anybody's input before the tests take the machine
BUILD_TIMEOUT = 2400

if os.access("/usr/local/share/dotnet/dotnet", os.X_OK):  # the SDK that global.json wants, before a newer one on the path
    os.environ.update(DOTNET_ROOT="/usr/local/share/dotnet", PATH="/usr/local/share/dotnet:" + os.environ["PATH"])
os.environ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1"


class Missing(Exception):
    """Something the whole target needs is not there; the message says what."""


class VmError(Exception):
    """The driver answered with an error, or not at all."""


class InUse(VmError):
    """Somebody else uses the machine."""


class Driver:
    """The driver in the virtual machine: call() sends one command and returns its answer."""

    def __init__(self, mailbox):
        self.mailbox = Path(mailbox)
        self.lock = threading.Lock()
        self.closed = threading.Event()

    def call(self, cmd, timeout=60, **arguments):
        with self.lock:
            # The number goes on from one program to the next: vm.py prepares, the checks work, vm.py cleans up
            count = self.mailbox / "count"
            number = int(count.read_text()) + 1 if count.exists() else 1
            count.write_text(str(number))
            request, answer = self.mailbox / f"{number}.req", self.mailbox / f"{number}.res"
            part = self.mailbox / f"{number}.part"
            part.write_text(json.dumps({"cmd": cmd, **arguments}))
            part.rename(request)
            end = time.monotonic() + timeout
            while not answer.exists():
                if (self.mailbox / "failed").exists():
                    raise VmError("the driver ended: " + (self.mailbox / "failed").read_text(errors="replace")[:1500])
                if time.monotonic() > end:
                    raise VmError(f"the driver did not answer '{cmd}' within {timeout} s ({machine_state()})")
                time.sleep(0.001)
            reply = json.loads(answer.read_text())
            request.unlink(missing_ok=True)
            answer.unlink(missing_ok=True)
        if "error" in reply:
            raise (InUse if reply.get("kind") == "in-use" else VmError)(f"{cmd}: {reply['error']}")
        return reply["ok"]

    def keep_alive(self):
        """The driver ends by itself when nothing comes for 90 s."""

        def beat():
            while not self.closed.wait(15):
                try:
                    self.call("ping")
                except VmError:
                    return

        threading.Thread(target=beat, daemon=True).start()

    def close(self):
        self.closed.set()
        self.call("quit", 30)

    # ── Programs ──

    def execute(self, file, *args, log, timeout=120, cwd=WORK, env=None, check=True):
        """Runs a program without a window, waits for it, and returns its exit code and output. log is a file on the Mac."""
        log = Path(log)
        log.parent.mkdir(parents=True, exist_ok=True)
        pid = self.call("start", file=file, args=[str(a) for a in args], cwd=cwd, env=env or {}, log=shared(log), quiet=True)
        end = time.monotonic() + timeout
        while True:
            state = self.call("poll", pid=pid)
            if not state["running"]:
                break
            if time.monotonic() > end:
                self.call("stop", pid=pid)
                raise VmError(f"{file} {' '.join(map(str, args))[:200]} took longer than {timeout} s, see {log}")
            time.sleep(0.3)
        text = log.read_text(errors="replace")
        if check and state["code"] != 0:
            raise VmError(f"{Path(file).name} {' '.join(map(str, args))[:200]} ended with {state['code']}, see {log}:\n{text[-1500:]}")
        return state["code"], text

    def powershell(self, script, log, **options):
        return self.execute("powershell.exe", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command",
                            "$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue'; " + script, log=log, **options)


# ── The machine ──


def prlctl(*arguments, timeout=60):
    return subprocess.run(["prlctl", *arguments], capture_output=True, text=True, timeout=timeout, stdin=subprocess.DEVNULL)


def machine_state():
    return prlctl("status", NAME).stdout.strip()


def machine_info():
    return prlctl("list", "-i", NAME).stdout


def shares_clipboard():
    """Whether a copy in the machine also lands on the Mac's clipboard."""
    return not re.search(r"Shared clipboard mode:\s*off", machine_info())


def shared(path):
    """The path in the virtual machine of a file of the Mac, through the machine's shared folders."""
    path = Path(path).resolve()
    for name, folder in re.findall(r"^\s+(\S.*?) \(\+\) path='(.*?)'", machine_info_cached(), re.M):
        folder = Path(folder).expanduser().resolve()
        if path.is_relative_to(folder):
            return "\\\\Mac\\" + "\\".join([name, *path.relative_to(folder).parts])
    raise Missing(f"{NAME} shares no folder of the Mac that holds {path}")


_info = None


def machine_info_cached():
    global _info
    _info = _info or machine_info()
    return _info


def wake():
    """The machine must run. One that paused itself because nobody used it is resumed; any other state is somebody's decision."""
    if not shutil.which("prlctl"):
        raise Missing("prlctl was not found: the Windows targets need Parallels Desktop")
    info = machine_info()
    if not info:
        raise Missing(f"there is no virtual machine '{NAME}' (KUMIKO_WINDOWS_VM names another)")
    state = re.search(r"^State: (\w+)", info, re.M).group(1)
    if state == "running":
        return False
    if state != "paused":
        raise Missing(f"the virtual machine '{NAME}' is {state}: start it and sign in")
    log = Path(re.search(r"^Home: (.*)$", info, re.M).group(1).strip()) / "parallels.log"
    changes = [line for line in log.read_text(errors="replace").splitlines() if "[AUTOPAUSE] VM will be" in line or "changed to VmStatePaused" in line]
    if len(changes) < 2 or "AUTOPAUSE" not in changes[-2]:
        raise Missing(f"somebody paused the virtual machine '{NAME}': resume it")
    if prlctl("resume", NAME).returncode:
        raise Missing(f"the virtual machine '{NAME}' did not resume")
    return True


def build_driver():
    source, out = Path(__file__).parent / "driver", BUILD / "windows-driver"
    program = out / "KumikoDriver.dll"
    newest = max(p.stat().st_mtime for p in source.iterdir() if p.is_file())
    if not program.exists() or program.stat().st_mtime < newest:
        result = subprocess.run(["dotnet", "build", str(source), "-c", "Release", "-nologo", "-v", "q", "-o", str(out)],
                                capture_output=True, text=True, timeout=600, stdin=subprocess.DEVNULL)
        if result.returncode:
            raise VmError("the driver does not build:\n" + (result.stdout + result.stderr)[-2000:])
        program.touch()
    return out / "KumikoDriver.exe"


def start_driver():
    program = build_driver()
    paused = wake()
    said = ""
    for attempt in range(2):  # a busy machine now and then does not start a program it is asked for
        mailbox = BUILD / "windows-mailbox" / f"{time.strftime('%H%M%S')}-{os.getpid()}"
        mailbox.mkdir(parents=True)
        # A program without a console: prlctl starts it and returns at once
        started = prlctl("exec", NAME, "--current-user", shared(program), shared(mailbox), WORK)
        said = (started.stdout + started.stderr).strip()[:300]
        end = time.monotonic() + 45
        while time.monotonic() < end:
            if (mailbox / "failed").exists():
                raise VmError("the driver did not start: " + (mailbox / "failed").read_text(errors="replace")[:1500])
            if (mailbox / "ready").exists():
                driver = Driver(mailbox)
                driver.call("ping")
                driver.keep_alive()
                return driver, paused
            time.sleep(0.05)
        mailbox.rename(mailbox.with_name(mailbox.name + "-late"))  # one that starts later finds no mailbox and ends
    raise Missing(f"the driver did not start in '{NAME}': is somebody signed in, and is the .NET 10 runtime installed? ({machine_state()}{'; ' + said if said else ''})")


def wait_until_free(driver, paused, log):
    """The tests send real input: they wait until nobody has used the machine for IDLE seconds."""
    if paused:
        return  # it was paused because nobody had used it for half an hour
    end = time.monotonic() + IDLE + 120
    told = False
    while True:
        state = driver.call("machine")
        if state["locked"]:
            raise Missing(f"the session of '{NAME}' is locked: sign in, input cannot be sent to a locked session")
        if state["idle"] >= IDLE:
            return
        if time.monotonic() > end:
            raise Missing(f"somebody uses '{NAME}': the last input is {state['idle']} s old, and {state['front']} is in front")
        if not told:
            log(f"waiting until nobody has used the virtual machine for {IDLE} s")
            told = True
        time.sleep(5)


# ── The source and the builds ──

# Restore walks every head of a project, and the machine's workloads do not cover the mobile ones (docs/uno/verification.md, note 18)
HEADS = {
    "src/KumikoUI.Maui/KumikoUI.Maui.csproj": "net10.0-windows10.0.19041.0",
    "samples/SampleApp.Maui/SampleApp.Maui.csproj": "net10.0-windows10.0.19041.0",
    "src/KumikoUI.Uno/KumikoUI.Uno.csproj": "net10.0-desktop;net10.0-windows10.0.26100",
    "samples/SampleApp.Uno/SampleApp.Uno.csproj": "net10.0-desktop;net10.0-windows10.0.26100",
}


def git(*arguments, env=None, input=None):
    return subprocess.run(["git", *arguments], cwd=ROOT, env=env and dict(os.environ, **env), input=input, check=True, capture_output=True, text=True).stdout.strip()


def source_commit():
    """A commit of the working tree as it is, with the Windows heads only. It is on no branch, and the index stays as it was."""
    index = BUILD / "windows-index"
    shutil.copy(ROOT / git("rev-parse", "--git-path", "index"), index)
    env = {"GIT_INDEX_FILE": str(index)}
    git("add", "-A", env=env)
    for path, heads in HEADS.items():
        text = (ROOT / path).read_text()
        line, count = re.subn(r"<TargetFrameworks>.*?</TargetFrameworks>", f"<TargetFrameworks>{heads}</TargetFrameworks>", text, count=1)
        line = re.sub(r"\n\s*<TargetFrameworks Condition=.*?</TargetFrameworks>", "", line)
        if not count:
            raise VmError(f"{path} has no TargetFrameworks")
        blob = git("hash-object", "-w", "--stdin", input=line)
        git("update-index", "--cacheinfo", f"100644,{blob},{path}", env=env)
    tree = git("write-tree", env=env)
    index.unlink()
    fixed = {"GIT_AUTHOR_DATE": "2026-01-01T00:00:00Z", "GIT_COMMITTER_DATE": "2026-01-01T00:00:00Z"}  # the same tree, the same commit
    return git("commit-tree", tree, "-p", "HEAD", "-m", "device tests: working tree with the Windows heads only", env=fixed)


def send_source(driver, out):
    """Brings WORK\\src to the working tree of this checkout, through a git bundle in the shared folder."""
    commit = source_commit()
    bundle = BUILD / "source.bundle"
    ref = f"refs/kumiko-device-tests/{os.getpid()}"
    git("update-ref", ref, commit)
    try:
        git("bundle", "create", str(bundle), ref, "--tags")
    finally:
        git("update-ref", "-d", ref)
    log = out / "source.log"
    driver.powershell(
        f"if (-not (Test-Path '{WORK}\\src\\.git')) {{ git init -q '{WORK}\\src' }}; cd '{WORK}\\src'; "
        "git config core.longpaths true; git config core.autocrlf false; git config user.name x; git config user.email x; "
        "$ErrorActionPreference='Continue'; "
        f"cmd /c \"git -c safe.directory=* fetch -q --force --tags `\"{shared(bundle)}`\" {ref}:refs/heads/fetched 2>&1\"; if ($LASTEXITCODE) {{ exit 1 }}; "
        f"cmd /c \"git checkout -q --force --detach {commit} 2>&1\"; exit $LASTEXITCODE", log, timeout=300, cwd=WORK)
    bundle.unlink()


def dotnet(driver, *arguments, log, timeout=BUILD_TIMEOUT, check=True):
    env = {
        "DOTNET_CLI_TELEMETRY_OPTOUT": "1", "DOTNET_NOLOGO": "1", "MSBUILDDISABLENODEREUSE": "1", "DOTNET_CLI_UI_LANGUAGE": "en",
        # New packages go to the tests' own folder; those the user has are read from theirs
        "NUGET_PACKAGES": rf"{WORK}\packages",
        "NUGET_FALLBACK_PACKAGES": rf"{driver.call('machine')['profile']}\.nuget\packages",
    }
    return driver.execute("dotnet.exe", *arguments, "-nodeReuse:false", "-m:2", log=log, timeout=timeout, cwd=rf"{WORK}\src", env=env, check=check)


# ── The targets ──

MARK = rf"{WORK}\this-folder-belongs-to-the-device-tests.txt"
FREE = 10  # GB on the machine's disk that a build needs

# The build, and for an app package the folder with its AppxManifest.xml
TARGETS = {
    "maui-windows": (["samples/SampleApp.Maui", "-f", "net10.0-windows10.0.19041.0", "-c", "Debug"], None),
    "uno-winappsdk": (["samples/SampleApp.Uno", "-f", "net10.0-windows10.0.26100", "-c", "Release", "-p:KumikoDeviceTests=true"],
                      r"samples\SampleApp.Uno\bin\Release\net10.0-windows10.0.26100"),
    "uno-windows-desktop": (["samples/SampleApp.Uno", "-f", "net10.0-desktop", "-c", "Release", "-p:KumikoDeviceTests=true"], None),
}


def say(text):
    print(text, flush=True)


def claim_folder(driver, out):
    """WORK is removed at the end, so it must be a folder that the tests made."""
    driver.powershell(
        f"if ((Get-ChildItem -Force '{WORK}' | Where-Object Name -ne 'settings-to-restore.json') -and -not (Test-Path '{MARK}')) {{ 'not ours'; exit 1 }}; "
        f"Set-Content '{MARK}' 'KumikoUI, eng/device-tests/windows/vm.py: made and removed by the device tests.'", out / "folder.log")


def register(driver, folder, out):
    """Installs the package from the build output, for this user only, and returns the id to start it with."""
    _, text = driver.powershell(
        f"$m = Get-ChildItem -Recurse '{WORK}\\src\\{folder}' -Filter AppxManifest.xml | Where-Object FullName -notlike '*\\AppX\\*' | Select-Object -First 1; "
        "if (-not $m) { $m = Get-ChildItem -Recurse '" + rf"{WORK}\src\{folder}" + "' -Filter AppxManifest.xml | Select-Object -First 1 }; "
        "if (-not $m) { 'no AppxManifest.xml'; exit 1 }; "
        "$x = [xml](Get-Content $m.FullName); $n = $x.Package.Identity.Name; "
        f"Get-AppxPackage -Name $n | ForEach-Object {{ if ($_.InstallLocation -like '{WORK}*') {{ Remove-AppxPackage $_ }} else {{ 'installed by somebody else: ' + $_.InstallLocation; exit 1 }} }}; "
        "Add-AppxPackage -Register $m.FullName; "
        "'app=' + (Get-AppxPackage -Name $n).PackageFamilyName + '!' + @($x.Package.Applications.Application)[0].Id", out / "register.log", timeout=300, cwd="C:\\")
    return re.search(r"^app=(.+)$", text, re.M).group(1).strip()


def unregister(driver, out):
    """Removes every package that was installed from WORK."""
    driver.powershell(f"Get-AppxPackage | Where-Object InstallLocation -like '{WORK}*' | ForEach-Object {{ $_.PackageFullName; Remove-AppxPackage $_ }}",
                      out / "unregister.log", timeout=300, cwd="C:\\")


def clean(driver, out):
    """Leaves the machine as it was: no package, no folder. The driver has restored the settings before."""
    unregister(driver, out)
    driver.powershell(f"if (Test-Path '{MARK}') {{ cmd /c rd /s /q '\\\\?\\{WORK}' }}; if (Test-Path '{WORK}') {{ Start-Sleep 3; cmd /c rd /s /q '\\\\?\\{WORK}' }}; "
                      f"if (Test-Path '{WORK}') {{ 'still there: ' + (Get-ChildItem -Recurse -Force '{WORK}' | Select-Object -First 5 -Expand FullName); exit 1 }}", out / "clean.log", timeout=900, cwd="C:\\")


def prepare(driver, target, paused, out):
    """Builds, waits until nobody uses the machine, and returns the variables of the checks."""
    claim_folder(driver, out)
    arguments, package = TARGETS[target]
    if os.environ.get("DT_BUILD", "1") == "1":
        free = driver.call("machine")["freeGB"]
        if free < FREE:
            raise Missing(f"only {free} GB are free on the disk of '{NAME}'; a build needs {FREE}")
        say(f"building in the virtual machine (log: {out / 'build.log'})")
        send_source(driver, out)
        code, text = dotnet(driver, "build", *arguments, "-nologo", "-v:m", log=out / "build.log", check=False)
        if code:
            errors = sorted({re.sub(r" \[.*", "", line.strip()) for line in text.splitlines() if re.search(r"\berror\b", line)})
            raise VmError("the sample does not build in the virtual machine:\n" + "\n".join(errors[:5] or [text[-500:]]))
    elif driver.powershell(f"Test-Path '{WORK}\\src\\{arguments[0]}\\bin'", out / "built.log")[1].strip() != "True":
        raise Missing("there is no build in the virtual machine: run without --no-build (with KUMIKO_WINDOWS_VM_KEEP=1 it stays there)")
    env = {"KUMIKO_VM_MAILBOX": str(driver.mailbox), "KUMIKO_VM_WORK": WORK, "KUMIKO_VM_OUT": shared(out), "KUMIKO_VM_CLIPBOARD": "shared" if shares_clipboard() else "own"}
    if package:
        env["KUMIKO_VM_APP"] = register(driver, package, out)
    wait_until_free(driver, paused, say)
    return env


def run(target, command):
    sys.path.insert(0, str(Path(__file__).parents[1] / "lib"))
    import results

    out = Path(os.environ["DT_OUT"])
    driver, env, code = None, {}, 1
    try:
        try:
            driver, paused = start_driver()
            env = prepare(driver, target, paused, out)
        except (Missing, InUse) as reason:
            env = {"KUMIKO_VM_MISSING": str(reason)}
        except VmError as error:
            results.add("harness", "the sample is built in the virtual machine", "failed", str(error))
            return 1
        if driver:
            driver.closed.set()  # the checks keep it alive from here
        code = subprocess.run(command, env=dict(os.environ, **env), stdin=subprocess.DEVNULL).returncode
        return code
    finally:
        signal.signal(signal.SIGTERM, signal.SIG_IGN)
        if driver:
            finish(driver, out, keep=os.environ.get("DT_BUILD") == "0" or os.environ.get("KUMIKO_WINDOWS_VM_KEEP") == "1")


def finish(driver, out, keep):
    """Settings first: the driver restores them when it ends, and a new one when it could not."""
    driver = Driver(driver.mailbox)
    try:
        driver.call("stop-all")
        left = driver.call("settings")["to-restore"]
        if left:
            driver.call("restore-all")
    except VmError:
        driver, _ = start_driver()  # restores the settings as it starts
    driver.closed.set()
    driver = Driver(driver.mailbox)
    driver.keep_alive()
    try:
        unregister(driver, out) if keep else clean(driver, out)
        say("the virtual machine is as before" + (f", except for {WORK}" if keep else ""))
    finally:
        driver.close()
        shutil.rmtree(driver.mailbox, ignore_errors=True)


def main():
    signal.signal(signal.SIGTERM, lambda *_: sys.exit(143))
    if sys.argv[1] == "run":
        return run(sys.argv[2], sys.argv[3:])
    if sys.argv[1] == "clean":
        out = BUILD / "logs"
        out.mkdir(parents=True, exist_ok=True)
        driver, _ = start_driver()
        finish(driver, out, keep=False)
        return 0
    sys.exit(__doc__)


if __name__ == "__main__":
    sys.exit(main())
