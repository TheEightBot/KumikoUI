#!/usr/bin/env bash
# description: The Uno sample's iOS head on an iOS 27 simulator of its own (KumikoUI-Uno-iPhone-27), with real VoiceOver.
# takes-over-screen: no
# timeout: 5400
set -euo pipefail
source "$DT_ROOT/eng/device-tests/uno/common.sh"
if [[ -d /Applications/Xcode-27.0.0.app ]]; then export DEVELOPER_DIR=/Applications/Xcode-27.0.0.app; fi

need_node
if [[ $DT_BUILD == 1 ]]; then
  need_disk
  # Compiling ahead of time with LLVM, as a release for a phone does, takes the better part of an hour
  build build -f net10.0-ios -r iossimulator-arm64 -p:ValidateXcodeVersion=false -p:UseInterpreter=true -p:MtouchUseLlvm=false
fi
run_checks
