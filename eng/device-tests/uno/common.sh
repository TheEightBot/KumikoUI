# Shared by ../targets/uno-*.sh. Sourced, not run.
export PATH="/opt/homebrew/bin:/usr/local/bin:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
results="$DT_ROOT/eng/device-tests/lib/results.py"
if [[ -x /usr/local/share/dotnet/dotnet ]]; then
  export DOTNET_ROOT=/usr/local/share/dotnet PATH="/usr/local/share/dotnet:$PATH"
fi

# Ends the target with one result that names what is missing.
missing() {
  python3 "$results" add harness "$1" unavailable "$2"
  exit 0
}

need_node() {
  command -v node >/dev/null || missing "Node is installed" "Node 22 or later is needed, and node is not on the path"
  (($(node -p 'parseInt(process.versions.node)') >= 22)) || missing "Node is recent enough" "Node 22 or later is needed, not $(node --version)"
}

need_disk() {
  local free
  free=$(df -g "$DT_ROOT" | awk 'NR == 2 { print $4 }')
  ((free >= 12)) || missing "there is disk space for a build" "only $free GB are free; a build needs 12"
}

# build <build|publish> <arguments...>: builds the sample with the app's end of the tests. A failure ends the target.
build() {
  local verb=$1
  shift
  echo "building (log: $DT_OUT/build.log)"
  if ! dotnet "$verb" "$DT_ROOT/samples/SampleApp.Uno" -c Release -nologo -m:4 -p:KumikoDeviceTests=true "$@" >"$DT_OUT/build.log" 2>&1; then
    python3 "$results" add harness "the sample builds" failed "$(grep -m3 -E 'error ' "$DT_OUT/build.log" | cut -c1-300 || tail -3 "$DT_OUT/build.log")"
    exit 1
  fi
}

run_checks() { exec node "$DT_ROOT/eng/device-tests/uno/run.mjs" "$DT_TARGET"; }
