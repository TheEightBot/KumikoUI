#!/usr/bin/env bash
# Builds the Android driver with the SDK's own tools (no Gradle, no download). Usage: build.sh <android-sdk> <output.apk>
set -euo pipefail
sdk=$1
apk=$2
source=$(cd "$(dirname "$0")" && pwd)
tools=$(ls -d "$sdk"/build-tools/*/ | grep -v -- -rc | sort -V | tail -1)
platform=$(ls -d "$sdk"/platforms/android-*/ | sort -V | tail -1)android.jar
work=$(dirname "$apk")/driver-obj
rm -rf "$work"
mkdir -p "$work/classes"
"${tools}aapt2" compile --dir "$source/res" -o "$work/res.zip"
"${tools}aapt2" link -o "$work/driver.apk" -I "$platform" --manifest "$source/AndroidManifest.xml" "$work/res.zip"
javac -nowarn -Xlint:none --release 11 -cp "$platform" -d "$work/classes" "$source"/src/com/kumikoui/devicetests/*.java
"${tools}d8" --min-api 33 --lib "$platform" --output "$work" $(find "$work/classes" -name '*.class')
(cd "$work" && zip -q driver.apk classes.dex)
"${tools}zipalign" -f 4 "$work/driver.apk" "$work/aligned.apk"
keystore=$(dirname "$apk")/driver.keystore
[ -f "$keystore" ] || keytool -genkeypair -keystore "$keystore" -storepass android -keypass android -alias driver \
	-keyalg RSA -keysize 2048 -validity 10000 -dname "CN=KumikoUI device tests" 2>/dev/null
"${tools}apksigner" sign --ks "$keystore" --ks-pass pass:android --out "$apk" "$work/aligned.apk"
rm -rf "$work"
