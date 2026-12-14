#!/usr/bin/env bash
# build.sh <dylib>: compiles hooks.m for a Mac Catalyst process. It needs AppKit's headers, which only a macOS build has, so it is
# compiled for macOS and then relabeled; both kinds of process load the same AppKit.
set -euo pipefail
here=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)
sdk=$(xcrun --sdk macosx --show-sdk-path)
xcrun clang -dynamiclib -fobjc-arc -O1 -Wall -Wno-deprecated-declarations -target "$(uname -m)-apple-macos14.0" -isysroot "$sdk" \
	-framework AppKit -framework CoreGraphics -F "$sdk/System/iOSSupport/System/Library/Frameworks" -Wl,-undefined,dynamic_lookup \
	-install_name @rpath/hooks.dylib -o "$1.macos" "$here/hooks.m"
xcrun vtool -set-build-version maccatalyst 17.0 "$(xcrun --sdk macosx --show-sdk-version)" -replace -output "$1" "$1.macos"
rm -f "$1.macos"
codesign --force --sign - "$1"
