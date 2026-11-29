#!/usr/bin/env bash
# Runs the Avalonia spike on Linux inside the .NET 10 SDK container (Debian), headless with real Skia drawing,
# against the KumikoUI.SkiaSharp 1.0.0 package.
# Usage, from the repository root:
#   docker run --rm -v "$PWD":/repo -w /repo mcr.microsoft.com/dotnet/sdk:10.0 bash spike/458-skiasharp/run-linux.sh [extra msbuild args]
# Pass -p:KumikoFixLinux=true to add the Linux native packages at the versions KumikoUI's managed packages need.
set -u
apt-get update -qq >/dev/null && apt-get install -y -qq fontconfig fonts-dejavu-core >/dev/null 2>&1
# Work on a copy so the container's obj/bin never mix with the host's.
rm -rf /tmp/work && mkdir -p /tmp/work /tmp/458-out
cp spike/458-skiasharp/Directory.* /tmp/work/
mkdir /tmp/work/AvaloniaSpike
cp spike/458-skiasharp/AvaloniaSpike/*.cs spike/458-skiasharp/AvaloniaSpike/*.csproj /tmp/work/AvaloniaSpike/
cd /tmp/work/AvaloniaSpike
dotnet restore "$@" 2>&1 | grep -E "NU1|warn|error" || echo "restore: no NuGet warnings"
grep -o '"\(SkiaSharp\|HarfBuzzSharp\)[^"]*/[0-9.]*"' obj/project.assets.json | sort -u
dotnet build --no-restore "$@" 2>&1 | grep -E " error |Build succeeded" | sort -u
echo "native libraries copied for linux-$(uname -m):"
find bin/Debug/net10.0/runtimes -path '*linux*' -name '*.so' | sort
dotnet bin/Debug/net10.0/AvaloniaSpike.dll headless /tmp/458-out
echo "exit $?"
