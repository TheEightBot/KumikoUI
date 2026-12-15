"""The small test framework of the MAUI targets: checks with a scenario and a name, and what happens around them."""

import sys
import time
import traceback
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / "lib"))
import results  # noqa: E402


class Unavailable(Exception):
    """The check cannot run on this target. The message says why."""


class Skipped(Exception):
    """The check does not apply to this device."""


CHECKS = []


def check(scenario, name, only=None, unavailable=None):
    """Registers a check. only: the platforms that run it; unavailable: {platform: reason}."""

    def register(function):
        CHECKS.append((scenario, name, function, only, unavailable or {}))
        return function

    return register


def expect(condition, message):
    if not condition:
        raise AssertionError(message)


def equal(actual, expected, what):
    if actual != expected:
        raise AssertionError(f"{what}: expected {expected!r}, got {actual!r}")


def near(actual, expected, tolerance, what):
    if abs(actual - expected) > tolerance:
        raise AssertionError(f"{what}: expected {expected:.1f} within {tolerance}, got {actual:.1f}")


def run(t, text, out):
    """Runs the checks that the filter selects, in the order they were registered, and returns how many failed."""
    failed = 0
    for scenario, name, function, only, unavailable in CHECKS:
        if only and t.platform not in only or not results.matches(scenario, name, text):
            continue
        if t.platform in unavailable:
            results.add(scenario, name, "unavailable", unavailable[t.platform])
            continue
        started = time.monotonic()
        status, detail = "passed", ""
        try:
            t.before()
            function(t)
        except Unavailable as reason:
            status, detail = "unavailable", str(reason)
        except Skipped as reason:
            status, detail = "skipped", str(reason)
        except Exception as error:  # a check must not end the run
            status = "failed"
            detail = str(error) if isinstance(error, AssertionError) and str(error) else traceback.format_exc()
            failed += 1
            keep_evidence(t, out, f"{scenario}-{name}", traceback.format_exc())
        finally:
            try:
                t.after()
            except Exception as error:
                print(f"  cleaning up after [{scenario}] {name}: {error}", flush=True)
        results.add(scenario, name, status, detail, round(time.monotonic() - started, 1))
        if not t.app.is_alive():
            results.add("harness", f"the app survives [{scenario}] {name}", "failed", t.crash_report())
            failed += 1
            t.restart()
    return failed


def keep_evidence(t, out, name, trace):
    base = "".join(c if c.isalnum() or c in "-." else "-" for c in name)[:120]
    try:
        (out / f"{base}.txt").write_text(trace)
        t.screenshot(out / f"{base}.png")
    except Exception as error:
        print(f"  no screenshot of {name}: {error}", flush=True)
