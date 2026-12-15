#!/usr/bin/env bash
# description: The MAUI sample on an iOS 27 simulator of its own (KumikoUI-MAUI-iPhone-27), with real VoiceOver.
# takes-over-screen: no
# timeout: 7200
set -euo pipefail
exec python3 "$DT_ROOT/eng/device-tests/maui/main.py" ios
