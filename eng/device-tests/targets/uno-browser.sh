#!/usr/bin/env bash
# description: The Uno sample's WebAssembly head in the installed Google Chrome, headless.
# takes-over-screen: no
# timeout: 2700
set -euo pipefail
source "$DT_ROOT/eng/device-tests/uno/common.sh"

need_node
if [[ $DT_BUILD == 1 ]]; then
  need_disk
  # As CI and docs/uno/verification.md publish it, plus the app's end of the tests
  build publish -f net10.0-browserwasm -p:PublishTrimmed=true -p:TrimMode=full
fi
run_checks
