#!/usr/bin/env bash
# Unattended device tests for the KumikoUI samples: one entry point for every target (see README.md next to this file).
#
# Usage:
#   eng/device-tests/run.sh --list
#   eng/device-tests/run.sh --target <target> [--target <target> ...] [--filter <text>] [--build|--no-build]
#   eng/device-tests/run.sh --all [--filter <text>] [--build|--no-build] [--takes-over-screen]
#
# This script only discovers and starts the scripts in targets/. Exit codes: 0 nothing failed, 1 a check or a target
# failed, 2 wrong usage, 3 nothing failed but a target could run no check at all (missing tool or device).
set -euo pipefail

root=$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)
export PYTHONDONTWRITEBYTECODE=1
command -v python3 >/dev/null 2>&1 || { echo "device-tests: python3 is required" >&2; exit 2; }
exec python3 "$root/eng/device-tests/lib/harness.py" "$root" "$@"
