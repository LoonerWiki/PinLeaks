#!/bin/bash
# Launch the real Mono player with a private, muted profile and disposable game files.
set -eu
cd "$(dirname "$0")/../.."
root=$PWD
tmp=$(mktemp -d "${TMPDIR:-/tmp/opencode}/pin-leaks.XXXXXXXX")
trap 'rm -rf "$tmp"' EXIT
plugins=$tmp/BepInEx/plugins
mkdir -p "$plugins" "$tmp/BepInEx/config"
cp -a --reflink=auto BalloonPumpSimulator.x86_64 UnityPlayer.so libdecor*.so* \
    BalloonPumpSimulator_Data libdoorstop.so "Play Modded.sh" "$tmp/"
cp -a BepInEx/core "$tmp/BepInEx/"
cp BepInEx/config/BepInEx.cfg "$tmp/BepInEx/config/"
if [[ ${1:-} == --installed ]]; then
    cp BepInEx/plugins/*.dll "$plugins/"
    cp -a --reflink=auto CustomCharacters "$tmp/"
else
    PinLeaks/build.sh "$plugins"
fi
refs=(-r:BepInEx/core/BepInEx.dll -r:BepInEx/core/0Harmony.dll)
for dll in mscorlib System System.Core netstandard Assembly-CSharp UnityEngine Unity.InputSystem \
           UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.UIModule UnityEngine.UI \
           UnityEngine.ImageConversionModule Unity.TextMeshPro; do
    refs+=("-r:BalloonPumpSimulator_Data/Managed/$dll.dll")
done
mcs -noconfig -nostdlib -langversion:7.2 -target:library "${refs[@]}" \
    -out:"$plugins/CheckPinLeaks.dll" PinLeaks/tests/CheckPinLeaks.cs
cd "$tmp"
if ! timeout 100 bash "$root/CharacterTools/tests/quiet-game.sh" "./Play Modded.sh" -batchmode \
    -noaudio -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile "$tmp/player.log" \
    >console.log 2>&1 || ! grep -q '^PASS' result.txt || grep -qE '^(\[Error|.*Exception:)' BepInEx/LogOutput.log; then
    tail -n 32 console.log player.log BepInEx/LogOutput.log result.txt
    exit 1
fi
grep -E 'Pin Leaks|Carousel:' BepInEx/LogOutput.log
cat result.txt
