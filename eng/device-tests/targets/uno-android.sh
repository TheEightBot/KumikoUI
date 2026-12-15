#!/usr/bin/env bash
# description: The Uno sample's Android head on the emulator KumikoUI-Uno-Android, without a window.
# takes-over-screen: no
# timeout: 3600
set -euo pipefail
source "$DT_ROOT/eng/device-tests/uno/common.sh"

need_node
if [[ $DT_BUILD == 1 ]]; then
  need_disk
  build build -f net10.0-android
fi
run_checks
