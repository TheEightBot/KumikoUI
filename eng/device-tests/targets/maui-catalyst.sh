#!/usr/bin/env bash
# description: The MAUI sample on Mac Catalyst, unseen and driven inside its own process; the Mac stays usable.
# takes-over-screen: no
# timeout: 7200
set -euo pipefail
exec python3 "$DT_ROOT/eng/device-tests/maui/main.py" catalyst
