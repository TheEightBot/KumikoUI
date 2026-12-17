"""Results of a device test target: results.jsonl in, results.xml (JUnit), summary.json and matrix.md out.

A target appends one JSON object per check to $DT_RESULTS:
    {"scenario": "zoom.pinch", "name": "pinch out zooms in", "status": "passed", "detail": "", "seconds": 1.2}
status is passed, failed, skipped or unavailable; detail is required for every status but passed.

Command line, for targets written in shell:
    results.py add <scenario> <name> <status> [<detail>] [<seconds>]
"""

import json
import os
import re
import sys
import xml.etree.ElementTree as ElementTree
from pathlib import Path

STATUSES = ("passed", "failed", "skipped", "unavailable")
# XML 1.0 has no way to write these characters, and a log excerpt can hold them.
CONTROL = re.compile("[\x00-\x08\x0b\x0c\x0e-\x1f￾￿]")


def matches(scenario, name, text):
    """Whether --filter's text selects a check: part of "scenario name", ignoring case."""
    return not text or text.lower() in f"{scenario} {name}".lower()


def add(scenario, name, status, detail="", seconds=0.0, path=None):
    if status not in STATUSES:
        raise ValueError(f"unknown status {status}")
    if status != "passed" and not detail:
        raise ValueError(f"{status} needs a reason: {scenario} {name}")
    line = json.dumps({"scenario": scenario, "name": name, "status": status, "detail": detail, "seconds": seconds})
    with open(path or os.environ["DT_RESULTS"], "a") as file:
        file.write(line + "\n")
    note = f": {detail}" if status != "passed" else ""
    print(f"{status.upper():<12}[{scenario}] {name}{note}", flush=True)


def read_records(out):
    path = Path(out) / "results.jsonl"
    if not path.exists():
        return []
    records = []
    for line in path.read_text().splitlines():
        try:
            record = json.loads(line)
            if record["status"] not in STATUSES:
                raise KeyError("status")
            records.append(record)
        except (ValueError, KeyError, TypeError):
            # A line that cannot be read is a lost result, so it must not look like success.
            records.append({"scenario": "harness", "name": "result line is readable", "status": "failed",
                            "detail": line[:500]})
    return records


def finish(out, target, seconds):
    """Writes results.xml and summary.json from results.jsonl."""
    out = Path(out)
    records = read_records(out)
    count = {status: sum(r["status"] == status for r in records) for status in STATUSES}
    suite = ElementTree.Element("testsuite", name=target, tests=str(len(records)), failures=str(count["failed"]),
                                errors="0", skipped=str(count["skipped"] + count["unavailable"]),
                                time=f"{seconds:.1f}")
    scenarios = {}
    for record in records:
        case = ElementTree.SubElement(suite, "testcase", classname=f"{target}.{record['scenario']}",
                                      name=CONTROL.sub("?", record["name"]),
                                      time=f"{float(record.get('seconds') or 0):.1f}")
        detail = CONTROL.sub("?", str(record.get("detail") or ""))
        if record["status"] == "failed":
            ElementTree.SubElement(case, "failure", message=detail[:300]).text = detail
        elif record["status"] != "passed":
            prefix = "unavailable: " if record["status"] == "unavailable" else ""
            ElementTree.SubElement(case, "skipped", message=prefix + detail)
        row = scenarios.setdefault(record["scenario"], dict.fromkeys(STATUSES, 0))
        row[record["status"]] += 1
    ElementTree.ElementTree(suite).write(out / "results.xml", encoding="utf-8", xml_declaration=True)
    summary = {
        "target": target,
        "passed": count["passed"],
        "failed": count["failed"],
        "skipped": count["skipped"],
        "unavailable": [{"name": f"{r['scenario']}: {r['name']}", "reason": r.get("detail", "")}
                        for r in records if r["status"] == "unavailable"],
        "seconds": round(seconds, 1),
        "scenarios": scenarios,
    }
    (out / "summary.json").write_text(json.dumps(summary, indent=2) + "\n")
    return summary


def add_failure(out, target, scenario, name, detail):
    """Adds a failure of the harness itself to results that are already written."""
    out = Path(out)
    print(f"{'FAILED':<12}[{scenario}] {name}: {detail}", flush=True)
    summary = read_summary(out)
    summary["failed"] += 1
    row = summary.setdefault("scenarios", {}).setdefault(scenario, dict.fromkeys(STATUSES, 0))
    row["failed"] += 1
    (out / "summary.json").write_text(json.dumps(summary, indent=2) + "\n")
    path = out / "results.xml"
    tree = ElementTree.parse(path)
    top = tree.getroot()
    suite = top if top.tag == "testsuite" else top.find("testsuite")
    if suite is None:
        suite = ElementTree.SubElement(top, "testsuite", name=target, tests="0", failures="0")
    case = ElementTree.SubElement(suite, "testcase", classname=f"{target}.{scenario}", name=name, time="0")
    ElementTree.SubElement(case, "failure", message=detail).text = detail
    suite.set("tests", str(int(suite.get("tests", 0)) + 1))
    suite.set("failures", str(int(suite.get("failures", 0)) + 1))
    tree.write(path, encoding="utf-8", xml_declaration=True)


def read_summary(out):
    return json.loads((Path(out) / "summary.json").read_text())


def write_matrix(folder):
    """Writes matrix.md: scenarios against every target that has a summary in the artifacts folder."""
    summaries = [read_summary(path.parent) for path in sorted(Path(folder).glob("*/summary.json"))]
    names = sorted({scenario for summary in summaries for scenario in summary.get("scenarios", {})})
    lines = ["# Device test matrix", "",
             "passed/failed, then s = skipped and u = unavailable. An empty cell means that the target has no check.", "",
             "| Scenario | " + " | ".join(summary["target"] for summary in summaries) + " |",
             "| --- |" + " --- |" * len(summaries)]
    for name in names:
        cells = []
        for summary in summaries:
            row = summary.get("scenarios", {}).get(name)
            if row is None:
                cells.append("")
                continue
            parts = [f"{row['passed']}/{row['failed']}"] if row["passed"] or row["failed"] else []
            parts += [f"{row[key]}{key[0]}" for key in ("skipped", "unavailable") if row[key]]
            cells.append((("**FAIL** " if row["failed"] else "") + " ".join(parts)))
        lines.append(f"| {name} | " + " | ".join(cells) + " |")
    path = Path(folder) / "matrix.md"
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text("\n".join(lines) + "\n")
    return path


if __name__ == "__main__":
    if len(sys.argv) < 5 or sys.argv[1] != "add":
        sys.exit(__doc__)
    extra = sys.argv[5:] + ["", "0"][len(sys.argv[5:]):]
    add(sys.argv[2], sys.argv[3], sys.argv[4], extra[0], float(extra[1]))
