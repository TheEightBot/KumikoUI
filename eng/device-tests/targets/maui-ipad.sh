#!/usr/bin/env bash
# description: The MAUI sample on an iPad simulator of its own (KumikoUI-MAUI-iPad-27), with a mouse as well as fingers.
# takes-over-screen: no
# timeout: 7200
set -euo pipefail
exec python3 "$DT_ROOT/eng/device-tests/maui/main.py" ipad
