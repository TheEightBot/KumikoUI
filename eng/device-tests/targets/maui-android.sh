#!/usr/bin/env bash
# description: The MAUI sample on an Android emulator of its own (KumikoUI-MAUI-Android), with real TalkBack.
# takes-over-screen: no
# timeout: 7200
set -euo pipefail
exec python3 "$DT_ROOT/eng/device-tests/maui/main.py" android
