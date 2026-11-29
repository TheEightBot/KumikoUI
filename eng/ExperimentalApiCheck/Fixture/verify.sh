#!/usr/bin/env bash
# Proves the experimental-API rule of docs/VERSIONING.md end to end (#459):
#   1. pack the fixture library 1.0.0 (the baseline) into .feed/;
#   2. pack 1.1.0, which changes a member of an [Experimental] type, with package validation against 1.0.0:
#      it passes because the change is recorded in Library/CompatibilitySuppressions.1.1.0.xml;
#      without that file the same pack fails with CP0002;
#   3. eng/ExperimentalApiCheck accepts that suppression file (every suppressed API is experimental) ...
#   4. ... and rejects Negative/CompatibilitySuppressions.xml, which suppresses a change to a stable member;
#   5. an app using the experimental type builds with the documented NoWarn, and fails with KUMIKOEXP001 without it.
# Needs network access to nuget.org (the PublicAPI analyzer). Run from anywhere: eng/ExperimentalApiCheck/Fixture/verify.sh
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
tool="$here/../ExperimentalApiCheck.csproj"
cd "$here"
rm -rf .feed .unsuppressed .packages bin obj

step() { printf '\n== %s\n' "$*"; }

step "pack 1.0.0 (baseline)"
dotnet pack Library -c Release -p:FixtureVersion=1.0.0 -o .feed

step "without the suppressions, package validation fails the 1.1.0 pack"
set +e
out="$(dotnet pack Library -c Release -p:FixtureVersion=1.1.0 -p:FixtureSuppress=false -o .unsuppressed 2>&1)"
code=$?
set -e
if [ "$code" -eq 0 ] || ! grep -q 'error CP0002' <<<"$out"; then
  echo "$out"
  echo "expected the pack to fail with error CP0002" >&2
  exit 1
fi
echo "failed as expected: $(grep -m1 -o 'error CP0002:[^[]*' <<<"$out")"

step "pack 1.1.0 with package validation against 1.0.0"
dotnet pack Library -c Release -p:FixtureVersion=1.1.0 -o .feed

baseline=".packages/kumikoui.fixture.experimental/1.0.0"
test -d "$baseline" || { echo "baseline package was not restored to $baseline" >&2; exit 1; }

step "ExperimentalApiCheck accepts the suppressions of the experimental change"
dotnet run --project "$tool" -c Release -- Library/CompatibilitySuppressions.1.1.0.xml "$baseline"

step "ExperimentalApiCheck rejects a suppression of a stable member"
set +e
dotnet run --project "$tool" -c Release --no-build -- Negative/CompatibilitySuppressions.xml "$baseline"
code=$?
set -e
if [ "$code" -ne 1 ]; then
  echo "expected exit code 1 for Negative/CompatibilitySuppressions.xml, got $code" >&2
  exit 1
fi

step "app with the documented suppression builds"
dotnet build App -c Release

step "app without the suppression fails with KUMIKOEXP001"
set +e
out="$(dotnet build App -c Release -p:FixtureSuppress=false --no-incremental 2>&1)"
code=$?
set -e
if [ "$code" -eq 0 ] || ! grep -q 'error KUMIKOEXP001' <<<"$out"; then
  echo "$out"
  echo "expected the build to fail with error KUMIKOEXP001" >&2
  exit 1
fi
echo "failed as expected: $(grep -m1 -o 'error KUMIKOEXP001:[^[]*' <<<"$out")"

step "all checks passed"
