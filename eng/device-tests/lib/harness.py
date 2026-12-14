"""Discovers and starts the device test targets (called by ../run.sh; the contract is in ../README.md)."""

import argparse
import os
import re
import shutil
import signal
import subprocess
import sys
import time
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import results  # noqa: E402

DEFAULT_TIMEOUT = 5400


class Target:
    """One script under targets/, with the settings its `# key: value` header lines give."""

    def __init__(self, path):
        self.path = path
        self.name = path.stem
        header = {}
        for line in path.read_text().splitlines()[:40]:
            match = re.match(r"#\s*(description|takes-over-screen|timeout):\s*(.+?)\s*$", line)
            if match:
                header.setdefault(match.group(1), match.group(2))
        self.description = header.get("description", "")
        self.takes_over_screen = header.get("takes-over-screen", "no").lower() in ("yes", "true")
        self.timeout = int(header.get("timeout", DEFAULT_TIMEOUT))


def discover(root):
    return [Target(path) for path in sorted((root / "eng/device-tests/targets").glob("*.sh"))]


def run_target(root, target, args):
    """Runs one target and returns its summary; every way to end early becomes a failed result."""
    out = root / "artifacts/device-tests" / target.name
    shutil.rmtree(out, ignore_errors=True)
    out.mkdir(parents=True)
    env = dict(
        os.environ,
        DT_ROOT=str(root),
        DT_TARGET=target.name,
        DT_OUT=str(out),
        DT_FILTER=args.filter or "",
        DT_BUILD="1" if args.build else "0",
        DT_TAKES_OVER_SCREEN="1" if args.takes_over_screen else "0",
        DT_RESULTS=str(out / "results.jsonl"),
    )
    started = time.time()
    print(f"=== {target.name} (time limit {target.timeout} s)", flush=True)
    # The target gets a process group of its own, so that a timeout also ends what it started.
    process = subprocess.Popen(["bash", str(target.path)], cwd=root, env=env, start_new_session=True,
                               stdin=subprocess.DEVNULL)
    timed_out = False
    try:
        code = process.wait(timeout=target.timeout)
    except subprocess.TimeoutExpired:
        timed_out = True
        code = stop(process)
    except KeyboardInterrupt:
        stop(process)
        raise

    if (out / "results.jsonl").exists() or not (out / "summary.json").exists():
        results.finish(out, target.name, time.time() - started)
    if timed_out:
        results.add_failure(out, target.name, "harness", "target ends within its time limit",
                            f"stopped after {target.timeout} s")
    summary = results.read_summary(out)
    if code != 0 and summary["failed"] == 0:
        results.add_failure(out, target.name, "harness", "target script ends normally", f"exit code {code}")
        summary = results.read_summary(out)
    elif summary["passed"] + summary["failed"] + summary["skipped"] + len(summary["unavailable"]) == 0:
        if args.filter:
            print(f"{target.name}: no check matches '{args.filter}'")
        else:
            results.add_failure(out, target.name, "harness", "target reports results", "no result was written")
            summary = results.read_summary(out)
    print(f"--- {target.name}: {summary['passed']} passed, {summary['failed']} failed, {summary['skipped']} skipped, "
          f"{len(summary['unavailable'])} unavailable in {time.time() - started:.0f} s ({out})", flush=True)
    return summary


def stop(process):
    """Ends a target's process group: first SIGTERM, so its cleanup trap runs, then SIGKILL."""
    for sig, wait in ((signal.SIGTERM, 60), (signal.SIGKILL, 10)):
        try:
            os.killpg(process.pid, sig)
            return process.wait(timeout=wait)
        except ProcessLookupError:
            return process.poll()
        except subprocess.TimeoutExpired:
            continue
    return -1


def main():
    root = Path(sys.argv[1])
    parser = argparse.ArgumentParser(prog="run.sh", description="Unattended device tests for the KumikoUI samples.")
    parser.add_argument("--target", action="append", default=[], help="target to run (repeatable)")
    parser.add_argument("--all", action="store_true", help="run every target that does not take over the screen")
    parser.add_argument("--list", action="store_true", help="list the targets and exit")
    parser.add_argument("--filter", help="run only the checks whose scenario or name contains this text")
    build = parser.add_mutually_exclusive_group()
    build.add_argument("--build", dest="build", action="store_true", default=True, help="build first (default)")
    build.add_argument("--no-build", dest="build", action="store_false", help="use the app of the last build")
    parser.add_argument("--takes-over-screen", action="store_true",
                        help="allow targets that move this computer's pointer, keyboard focus or clipboard")
    args = parser.parse_args(sys.argv[2:])

    targets = discover(root)
    if args.list:
        for target in targets:
            note = " [needs --takes-over-screen]" if target.takes_over_screen else ""
            print(f"{target.name:<20} {target.description}{note}")
        return 0

    known = {target.name: target for target in targets}
    unknown = [name for name in args.target if name not in known]
    if unknown:
        parser.error(f"unknown target {', '.join(unknown)}; --list shows the targets")
    if not args.target and not args.all:
        parser.error("give --target <target>, --all or --list")
    chosen = targets if args.all else [known[name] for name in dict.fromkeys(args.target)]
    blocked = [target for target in chosen if target.takes_over_screen and not args.takes_over_screen]
    if blocked and not args.all:
        parser.error(f"{blocked[0].name} takes over the pointer, keyboard or clipboard of this computer: "
                     "add --takes-over-screen")
    for target in blocked:
        print(f"{target.name}: not started, needs --takes-over-screen")

    summaries = [run_target(root, target, args) for target in chosen if target not in blocked]
    matrix = results.write_matrix(root / "artifacts/device-tests")
    print(f"Matrix: {matrix}")
    if any(summary["failed"] for summary in summaries):
        return 1
    if not args.filter and any(summary["passed"] == 0 for summary in summaries):
        return 3
    return 0


if __name__ == "__main__":
    # A SIGTERM to run.sh must end the running target too, so it takes the same way out as Ctrl+C.
    signal.signal(signal.SIGTERM, lambda *_: (_ for _ in ()).throw(KeyboardInterrupt()))
    try:
        sys.exit(main())
    except KeyboardInterrupt:
        sys.exit(130)
