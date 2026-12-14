#!/usr/bin/env bash
# description: The MAUI sample's Windows App SDK head in a Parallels virtual machine, with the system's own input and UI Automation.
# takes-over-screen: no
# timeout: 7200
set -euo pipefail
source "$DT_ROOT/eng/device-tests/uno/common.sh"
exec python3 "$DT_ROOT/eng/device-tests/windows/vm.py" run "$DT_TARGET" python3 "$DT_ROOT/eng/device-tests/maui/windows_main.py"
