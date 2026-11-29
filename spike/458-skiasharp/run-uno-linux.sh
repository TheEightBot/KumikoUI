#!/usr/bin/env bash
# Runs the already-built Uno sample desktop head (samples/SampleApp.Uno, net10.0-desktop, Debug) on Linux under
# Xvfb inside the .NET 10 SDK container, then screenshots the virtual display.
# Build first on the host: dotnet build samples/SampleApp.Uno/SampleApp.Uno.csproj -f net10.0-desktop
# Usage, from the repository root:
#   docker run --rm -v "$PWD":/repo -w /repo mcr.microsoft.com/dotnet/sdk:10.0 bash spike/458-skiasharp/run-uno-linux.sh
set -u
apt-get update -qq >/dev/null
apt-get install -y -qq xvfb x11-apps imagemagick fontconfig fonts-dejavu-core libgl1 libegl1 libxi6 libxcursor1 libxrandr2 >/dev/null 2>&1
Xvfb :99 -screen 0 1280x800x24 >/dev/null 2>&1 &
export DISPLAY=:99
sleep 2
app=samples/SampleApp.Uno/bin/Debug/net10.0-desktop
echo "libSkiaSharp for linux-$(uname -m):"
ls -la "$app"/runtimes/linux-*/native/libSkiaSharp.so 2>/dev/null | grep -E "linux-(x64|arm64)/"
dotnet "$app/SampleApp.Uno.dll" > /tmp/uno.log 2>&1 &
pid=$!
sleep 25
if kill -0 $pid 2>/dev/null; then echo "Uno app still running after 25 s"; else echo "Uno app exited early"; fi
xwd -root -silent -display :99 | convert xwd:- /repo/spike/458-skiasharp/uno-linux-screen.png
grep -i -E "skia|exception|error|incompatible" /tmp/uno.log | head -20
kill $pid 2>/dev/null
echo done
