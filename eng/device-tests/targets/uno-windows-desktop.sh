#!/usr/bin/env bash
# description: The Uno sample's Skia desktop head on Windows in a Parallels virtual machine, with the system's own input and UI Automation.
# takes-over-screen: no
# timeout: 7200
set -euo pipefail
source "$DT_ROOT/eng/device-tests/uno/common.sh"
need_node
exec python3 "$DT_ROOT/eng/device-tests/windows/vm.py" run "$DT_TARGET" node "$DT_ROOT/eng/device-tests/uno/windows-run.mjs" "$DT_TARGET"
