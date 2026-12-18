# Device tests

Unattended checks of the KumikoUI samples on real platforms: real touch, the platform's own accessibility API, the
system clipboard and the system settings. They run on a developer's Mac, not in CI. Nobody has to look at the screen.

```bash
eng/device-tests/run.sh --list
eng/device-tests/run.sh --target maui-android
eng/device-tests/run.sh --target maui-android --no-build --filter zoom
eng/device-tests/run.sh --all
```

| Option | Meaning |
| --- | --- |
| `--target <target>` | Run this target. Repeatable. |
| `--all` | Run every target, one after the other, except those that take over the screen. |
| `--list` | List the targets. |
| `--filter <text>` | Run only the checks whose scenario or name contains the text (case is ignored). |
| `--build`, `--no-build` | Build and install the app first (the default), or use the last build. |
| `--takes-over-screen` | Allow targets that move this Mac's pointer, keyboard focus or clipboard. |

Exit codes: 0 nothing failed; 1 a check or a target failed; 2 wrong usage; 3 nothing failed, but a target could run no
check at all, for example because its device is missing.

## Results

Each target writes to `artifacts/device-tests/<target>/` (untracked):

- `results.xml`: JUnit. The class name is `<target>.<scenario>`.
- `summary.json`: `target`, `passed`, `failed`, `skipped`, `unavailable` (a list of `name` and `reason`), `seconds`, and
  the counts per scenario.
- Screenshots and logs, mostly of failures.

`artifacts/device-tests/matrix.md` shows every scenario against every target that has results.

A check that cannot run on a target is **unavailable**, with the reason. It never counts as passed. **skipped** is for a
check that could run but does not apply to this device, for example a column that already fits on a wide screen.

## Adding a target

Add `targets/<target>.sh` and a note, `targets/<target>.md`. Nothing else has to change: `run.sh` finds the script.
Put files that only your target uses in a folder of your own, not in `lib/`.

Header lines in the first 40 lines of the script describe it:

```bash
#!/usr/bin/env bash
# description: One line for --list.
# takes-over-screen: no
# timeout: 5400
```

`run.sh` starts the script with bash, from the repository root, in its own process group, with these variables:

| Variable | Value |
| --- | --- |
| `DT_ROOT` | The repository root. |
| `DT_TARGET` | The target's name. |
| `DT_OUT` | Its output folder: exists and is empty. |
| `DT_RESULTS` | The file for results, `$DT_OUT/results.jsonl`. |
| `DT_FILTER` | The text of `--filter`, or empty. The target applies it. |
| `DT_BUILD` | `1` to build and install, `0` to use the last build. |
| `DT_TAKES_OVER_SCREEN` | `1` when `--takes-over-screen` was given. |

The script appends one JSON object per check to `$DT_RESULTS`; `run.sh` makes `results.xml` and `summary.json` from it:

```json
{"scenario": "zoom.pinch", "name": "pinch out zooms in", "status": "passed", "detail": "", "seconds": 1.2}
```

`status` is `passed`, `failed`, `skipped` or `unavailable`; everything but `passed` needs a `detail`. From a shell
script, `python3 eng/device-tests/lib/results.py add <scenario> <name> <status> [<detail>] [<seconds>]` writes a line.
From Python, put `eng/device-tests/lib` on the path and call `results.add(...)`; `results.matches(...)` applies the
filter. A target that writes its own `results.xml` and `summary.json`, and no `results.jsonl`, keeps them.

The exit code of the script only matters when it reports no failure: a code other than 0 is then itself a failure. At
the time limit the process group gets SIGTERM, then SIGKILL 60 seconds later. Clean up in a trap.

Rules for every target:

- Use only simulators and emulators whose name starts with `KumikoUI`, and shut down only what the run started.
- Change no setting of the Mac. Restore settings that a check changes on a device.
- Every wait has a time limit and waits for a state. No fixed sleep before an assertion.
- A missing tool, permission or device is reported as unavailable, by name.
- Test hooks belong in the samples, behind a debug build or a launch argument, not in the libraries' public API.
- For each group of checks, prove once that it can fail.

The three Windows targets have never run a check, because their virtual machine was in use: see
[windows/README.md](windows/README.md).

## Scenarios

The same names on every target, so that the results form one matrix:

| Group | Scenarios |
| --- | --- |
| Zoom | `zoom.pinch`, `zoom.pan`, `zoom.wheel`, `zoom.edit`, `zoom.browser` |
| Selection and clipboard | `select.touch`, `select.autoscroll`, `clipboard.copy`, `clipboard.paste`, `clipboard.cut`, `clipboard.clear`, `clipboard.exact` |
| Accessibility | `a11y.tree`, `a11y.identity`, `a11y.actions`, `a11y.focus`, `a11y.announce`, `a11y.tree-grid`, `a11y.off`, `a11y.single`, `a11y.speech` |
| System settings | `os.contrast`, `os.text-size`, `os.theme` |
| Text | `text.ime`, `text.languages`, `text.typed-keys` |
| Features | `feature.<name>`: `filter-row`, `key-bindings`, `software-keyboard`, `context-menu`, `header-bands`, `filter-panel`, `group-panel`, `header-keyboard`, `wrapped-headers`, `column-freezing`, `new-item-row`, `row-edit`, `undo`, `read-only`, `pinned-rows`, `row-details`, `row-resize`, `paging`, `virtual-source`, `skeletons`, `tooltips`, `flash`, `conditional-formatting`, `hyperlink`, `sparkline`, `image-export`, `pointer-enter-exit`, `cursors`, `tree-grid`, `custom-filter-popup` |

`suite.devflow` holds the page-by-page checks of [eng/devflow](../devflow/README.md) on the MAUI targets, and `harness`
holds failures of the harness itself.
