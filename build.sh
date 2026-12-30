#!/bin/bash
set -eu
cd "$(dirname "$0")/.."
out=${1:-BepInEx/plugins}
refs=(-r:BepInEx/core/BepInEx.dll -r:BepInEx/core/0Harmony.dll)
for dll in mscorlib System System.Core netstandard Assembly-CSharp UnityEngine \
           UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.ImageConversionModule \
           UnityEngine.UIModule UnityEngine.UI Unity.TextMeshPro Unity.InputSystem; do
    refs+=("-r:BalloonPumpSimulator_Data/Managed/$dll.dll")
done
mkdir -p "$out"
mcs -noconfig -nostdlib -langversion:7.2 -target:library -optimize+ "${refs[@]}" \
    -resource:PinLeaks/marks.png,marks.png -out:"$out/PinLeaks.dll" PinLeaks/*.cs
