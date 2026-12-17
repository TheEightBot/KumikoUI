#!/usr/bin/env bash
# description: The Uno sample's Skia desktop head on macOS, unseen, with input made inside the app.
# takes-over-screen: no
# timeout: 1800
set -euo pipefail
source "$DT_ROOT/eng/device-tests/uno/common.sh"

need_node
[[ $(uname) == Darwin ]] || missing "this is a Mac" "the target drives the macOS window"
command -v clang >/dev/null || missing "clang is installed" "the command line tools of Xcode are needed (xcode-select -p names none)"
# Loaded into the app: see uno/desktop/hooks.m
clang -dynamiclib -fobjc-arc -framework AppKit -O1 -o "$DT_ROOT/artifacts/device-tests/uno-desktop-hooks.dylib" "$DT_ROOT/eng/device-tests/uno/desktop/hooks.m"
if [[ $DT_BUILD == 1 ]]; then
  need_disk
  build build -f net10.0-desktop
fi
run_checks
