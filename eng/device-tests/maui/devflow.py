"""Runs eng/devflow/verify.sh against the app that is already up, and turns its PASS/FAIL/SKIP lines into results."""

import os
import re
import subprocess

from checks import results

SCENARIO = "suite.devflow"


def run(t, text, out):
    if text and text.lower() not in SCENARIO:
        return 0  # its checks are one unit: they build on each other
    log = out / "devflow.log"
    t.app.call("dt-close")
    t.app.lease("release")
    with open(log, "w") as file:
        try:
            process = subprocess.run(["bash", "eng/devflow/verify.sh", "--no-build", "--out", str(out / "devflow"), *t.devflow_arguments()],
                                     cwd=t.root, stdout=file, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL, timeout=2400,
                                     env=dict(os.environ, NO_COLOR="1"))
            code = process.returncode
        except subprocess.TimeoutExpired:
            code = "no end after 2400 s"
    failed = found = 0
    section = ""
    for line in log.read_text(errors="replace").splitlines():
        if line.startswith("== "):
            section = line[3:]
        match = re.match(r"  (PASS|FAIL|SKIP)  (.*)", line)
        if not match:
            continue
        found += 1
        kind, name = match.groups()
        if kind == "PASS":
            results.add(SCENARIO, f"{section}: {name}", "passed")
        else:
            name, _, detail = name.partition(" (")
            results.add(SCENARIO, f"{section}: {name}", "failed" if kind == "FAIL" else "skipped", detail.rstrip(")") or name)
            failed += kind == "FAIL"
    if code not in (0, 1) or not found:
        results.add(SCENARIO, "the suite runs to its end", "failed", f"exit {code}, see {log}")
        failed += 1
    return failed
