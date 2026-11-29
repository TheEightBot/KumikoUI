#!/bin/zsh
# Spike #457 compatibility runs. Usage: compat.sh <repo> <scratch>
set -u
REPO=$1
S=$2
APP=$REPO/spike/compat/CompatApp
VER=1.0.1-alpha.0.28
export LIBRARY_PATH=/opt/homebrew/opt/openssl@3/lib:/opt/homebrew/lib

clean() { rm -rf $APP/obj $APP/bin; }

echo "##### scenario 1: compiled against 1.0.0, DLLs swapped"
clean
rm -rf $S/swap
dotnet build $APP -c Release -o $S/swap 2>&1 | grep -E "warning|error" | sort -u
dotnet $S/swap/CompatApp.dll; echo "exit=$? (1.0.0 as built)"
cp $REPO/src/KumikoUI.Core/bin/Release/net10.0/KumikoUI.Core.dll $REPO/spike/KumikoUI.Kernel.Spike/bin/Release/net10.0/KumikoUI.Kernel.Spike.dll $S/swap/
dotnet $S/swap/CompatApp.dll 2>&1 | head -3; echo "exit=$? (swapped, deps.json unchanged)"
mv $S/swap/CompatApp.deps.json $S/swap/CompatApp.deps.json.orig
dotnet $S/swap/CompatApp.dll; echo "exit=$? (swapped, deps.json removed)"

for V in A B; do
  COMMON=(-p:KumikoCoreVersion=$VER -p:RestoreAdditionalProjectSources=$S/out/$V -p:RestorePackagesPath=$S/pkgs-$V)
  echo "##### scenario 2, variant $V: restored against the spike package, LegacyLib.dll still compiled against 1.0.0"
  clean; rm -rf $S/up-$V
  dotnet build $APP -c Release -o $S/up-$V $COMMON 2>&1 | grep -E "warning|error" | sort -u
  dotnet $S/up-$V/CompatApp.dll; echo "exit=$? (framework-dependent)"

  echo "##### variant $V: PublishTrimmed (TrimMode=full), osx-arm64"
  clean; rm -rf $S/trim-$V
  dotnet publish $APP -c Release -r osx-arm64 --self-contained -p:PublishTrimmed=true -p:TrimMode=full -o $S/trim-$V $COMMON 2>&1 | grep -E "IL[0-9]{4}|error" | sort -u
  $S/trim-$V/CompatApp; echo "exit=$? (trimmed)"

  echo "##### variant $V: PublishAot, osx-arm64"
  clean; rm -rf $S/aot-$V
  dotnet publish $APP -c Release -r osx-arm64 -p:PublishAot=true -o $S/aot-$V $COMMON 2>&1 | grep -E "IL[0-9]{4}| error " | sort -u
  $S/aot-$V/CompatApp; echo "exit=$? (native AOT)"
done

echo "##### control: 1.0.0 only, PublishAot"
clean; rm -rf $S/aot-base
dotnet publish $APP -c Release -r osx-arm64 -p:PublishAot=true -o $S/aot-base 2>&1 | grep -E "IL[0-9]{4}| error " | sort -u
$S/aot-base/CompatApp; echo "exit=$? (native AOT, 1.0.0)"
clean
