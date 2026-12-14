"""Runs one MAUI target: main.py android|ios|ipad|catalyst. Reads the DT_* variables of run.sh (see ../README.md)."""

import os
import signal
import sys
from pathlib import Path

import checks

ROOT = Path(os.environ["DT_ROOT"])
OUT = Path(os.environ["DT_OUT"])


def log(text):
    print(text, flush=True)


def create(platform):
    if platform == "android":
        from android import Android
        return Android(ROOT, OUT, log)
    if platform == "ios":
        from ios import Ios
        return Ios(ROOT, OUT, log)
    if platform == "ipad":
        from ios import PAD, Ios
        return Ios(ROOT, OUT, log, PAD)
    from catalyst import Catalyst
    return Catalyst(ROOT, OUT, log)


def main():
    signal.signal(signal.SIGTERM, lambda *_: sys.exit(143))  # so that the cleanup below runs at the time limit
    import suite  # noqa: F401  registers the checks
    import devflow
    text = os.environ.get("DT_FILTER", "")
    target = create(sys.argv[1])
    from device import Missing
    try:
        try:
            target.start(os.environ.get("DT_BUILD") != "0")
        except Missing as reason:
            for scenario, name, _, only, _ in checks.CHECKS:
                if (not only or target.platform in only) and checks.results.matches(scenario, name, text):
                    checks.results.add(scenario, name, "unavailable", str(reason))
            return 0
        failed = checks.run(target, text, OUT)
        if sys.argv[1] != "ipad":  # the same build and simulator as the iPhone's, which runs it
            failed += devflow.run(target, text, OUT)
        return 1 if failed else 0
    finally:
        target.stop()


if __name__ == "__main__":
    sys.exit(main())
