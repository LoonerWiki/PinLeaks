using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PinLeaks
{
    [BepInPlugin(Id, "Pin Leaks", "1.1.1")]
    [DefaultExecutionOrder(10000)]
    public sealed class Plugin : BaseUnityPlugin
    {
        const string Id = "local.balloonpump.pinleaks";
        static readonly Type Sim = typeof(BalloonSimulator);
        static readonly FieldInfo Pump = AccessTools.Field(Sim, "balloonPhysics");
        static readonly FieldInfo Punctured = AccessTools.Field(Sim, "balloonPunctured");
        static readonly ConditionalWeakTable<TiedBalloon, BalloonDefinition> tiedFloats =
            new ConditionalWeakTable<TiedBalloon, BalloonDefinition>();
        static Func<BalloonSimulator, bool> overlay;
        static ConfigEntry<float> speed;
        static Camera view;
        static RepairButton button;
        static Effects effects;
        static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(Plugin), name);

        void Awake()
        {
            speed = Config.Bind("Leaks", "ValveFraction", .2f,
                new ConfigDescription("Deflation per hole, as a fraction of the open valve's speed.",
                                      new AcceptableValueRange<float>(.02f, 1f)));
            var harmony = new Harmony(Id);
            try {
                overlay = AccessTools.MethodDelegate<Func<BalloonSimulator, bool>>(
                    AccessTools.PropertyGetter(Sim, "ToolOverlayOpen"));
                foreach (var name in new[] { "HandleMouseInteraction", "UseToolAt", "PrickOnPlacedNeedles" })
                    harmony.Patch(AccessTools.Method(Sim, name), transpiler: Hook(nameof(ReplacePinHits)));
                harmony.Patch(AccessTools.Method(Sim, "Update"), postfix: Hook(nameof(UpdateLeaks)));
                harmony.Patch(AccessTools.Method(typeof(BalloonBodyPhysics), "ResetBalloon"),
                              prefix: Hook(nameof(Fresh)));
                harmony.Patch(AccessTools.Method(typeof(TiedBalloon), "Create"), postfix: Hook(nameof(Transfer)));
                harmony.Patch(AccessTools.Method(typeof(TiedBalloon), "FixedUpdate"), prefix: Hook(nameof(Shrink)));
                Logger.LogInfo("Needle leaks enabled for inflatables only. Press P or click Patch to seal one hole.");
            } catch (Exception e) {
                harmony.UnpatchSelf();
                Logger.LogError("Cannot install Pin Leaks on this game version: " + e);
            }
        }

        static bool IsInflatable(BalloonBodyPhysics body)
        {
            var def = body ? body.Definition : null;
            if (!def) return false;
            if (def.punctures) return true;

            // These two vinyl floats opt into the game's balloon burst for
            // their custom overfill effects. Identify their actual float meshes.
            var mesh = def.characterModel ? def.characterModel.bodyMesh : null;
            return mesh && ((def.name == "Swan" && mesh.name == "Swan float") ||
                            (def.name == "Stretching Swan" && mesh.name == "Stretching Swan float"));
        }

        static bool IsTiedInflatable(TiedBalloon tied) =>
            tied && (tied.Punctures || tiedFloats.TryGetValue(tied, out _));

        // Keep the original pop call (and other mods' pop effects) for balloons.
        // Only divert needle hits on inflatables, reusing the game's hit data.
        static IEnumerable<CodeInstruction> ReplacePinHits(IEnumerable<CodeInstruction> instructions,
                                                            MethodBase original, ILGenerator generator)
        {
            var pop = AccessTools.Method(Sim, "PopBalloon");
            var popTied = AccessTools.Method(Sim, "PopTied");
            var locals = original.GetMethodBody().LocalVariables;
            bool placed = original.Name == "PrickOnPlacedNeedles", mouse = original.Name == "HandleMouseInteraction";
            int activeHits = 0, tiedHits = 0;
            foreach (var code in instructions) {
                bool tied = code.Calls(popTied);
                if (!tied && !code.Calls(pop)) {
                    yield return code;
                    continue;
                }
                if (tied) ++tiedHits; else ++activeHits;
                // The stack holds the simulator, followed by the target for PopTied.
                var burst = generator.DefineLabel();
                var done = generator.DefineLabel();
                yield return new CodeInstruction(OpCodes.Dup).MoveLabelsFrom(code);
                if (!tied) yield return new CodeInstruction(OpCodes.Ldfld, Pump);
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Plugin),
                    tied ? nameof(IsTiedInflatable) : nameof(IsInflatable)));
                yield return new CodeInstruction(OpCodes.Brfalse, burst);
                string handler;
                if (placed) {
                    var needle = AccessTools.Inner(Sim, "PlacedNeedle");
                    yield return Load(locals, 1, needle);
                    yield return new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(needle, "root"));
                    handler = tied ? nameof(PlacedTied) : nameof(PlacedBody);
                } else {
                    yield return Load(locals, tied && !mouse ? 2 : 0, typeof(Ray));
                    if (tied) {
                        yield return Load(locals, mouse ? 2 : 4, typeof(float));
                        handler = nameof(PinTied);
                    } else {
                        yield return Load(locals, mouse ? 4 : 6, typeof(Vector3));
                        yield return Load(locals, mouse ? 7 : 8, typeof(Transform));
                        handler = nameof(PinBody);
                    }
                }
                yield return new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(Plugin), handler));
                yield return new CodeInstruction(OpCodes.Br, done);
                yield return code.WithLabels(burst);
                yield return new CodeInstruction(OpCodes.Nop).WithLabels(done);
            }
            if (activeHits != (placed ? 2 : 1) || tiedHits != 1)
                throw new InvalidOperationException("Unexpected needle calls in " + original.Name);
        }

        static CodeInstruction Load(IList<LocalVariableInfo> locals, int index, Type type)
        {
            if (locals[index].LocalType != type || type == null)
                throw new InvalidOperationException("Unexpected needle hit data");
            return new CodeInstruction(OpCodes.Ldloc_S, (byte)index);
        }

        static Damage OnPump(BalloonSimulator sim)
        {
            var body = (BalloonBodyPhysics)Pump.GetValue(sim);
            return body && body.isActiveAndEnabled && !(bool)Punctured.GetValue(sim) ? Damage.For(body) : null;
        }

        static void PinBody(BalloonSimulator sim, Ray ray, Vector3 point, Transform part)
        {
            OnPump(sim)?.Pierce(ray, point, part);
        }

        static void PinTied(BalloonSimulator sim, TiedBalloon tied, Ray ray, float distance)
        {
            if (tied && !tied.Flattened) Damage.For(tied).Pierce(ray, ray.GetPoint(distance), null);
        }

        static void PlacedBody(BalloonSimulator sim, GameObject pin) => OnPump(sim)?.Touch(pin);
        static void PlacedTied(BalloonSimulator sim, TiedBalloon tied, GameObject pin)
        {
            if (tied && !tied.Flattened) Damage.For(tied).Touch(pin);
        }

        static void Fresh(BalloonBodyPhysics __instance) => Damage.Remove(__instance);

        static void Transfer(BalloonBodyPhysics physics, TiedBalloon __result)
        {
            if (!__result || __result.Flattened || !IsInflatable(physics)) return;
            // A tied copy has no definition. Remember custom floats even if
            // their first encounter with a pin happens after tying.
            if (!__result.Punctures) tiedFloats.Add(__result, physics.Definition);
            Damage.Find(physics)?.Tie(__result);
        }

        static void Shrink(TiedBalloon __instance, ref float ___netWeight, float ___rubberMass,
                           ref float ___dragArea, ref float ___ringMajor, ref float ___ringTube)
        {
            var set = Damage.Find(__instance);
            if (set == null || set.Open == 0 || __instance.Flattened || !__instance.Body) return;
            set.DrainTied(Time.fixedDeltaTime * speed.Value, ref ___netWeight, ___rubberMass,
                          ref ___dragArea, ref ___ringMajor, ref ___ringTube);
        }

        static void UpdateLeaks(BalloonSimulator __instance, Camera ___simulationCamera, Canvas ___canvas,
                                Sprite ___roundedUISprite, bool ___uiHidden, GameObject ___exitOverlay,
                                bool ___balloonPunctured)
        {
            if (Damage.All.Count == 0 && (button == null || !button.Root || !button.Root.activeSelf)) return;
            view = ___simulationCamera;
            int count = 0;
            for (int i = Damage.All.Count - 1; i >= 0; --i) {
                var set = Damage.All[i];
                if (!set.Owner || !set.Owner.isActiveAndEnabled || (set.Body && ___balloonPunctured)) {
                    Damage.All.RemoveAt(i);
                    continue;
                }
                count += set.Open;
            }
            bool playing = view && Time.timeScale > 0 && !overlay(__instance) &&
                           !(___exitOverlay && ___exitOverlay.activeSelf);
            if (playing && count > 0 && Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame) {
                var pointer = UnityEngine.InputSystem.Pointer.current;
                if (Repair(pointer != null ? pointer.position.ReadValue() : view.pixelRect.center)) --count;
            }
            if (count > 0 && ___canvas && (button == null || !button.Root))
                button = new RepairButton(___canvas, ___roundedUISprite, () => Repair(view.pixelRect.center));
            button?.Show(playing && !___uiHidden, count);
            if (Time.deltaTime <= 0) return;
            foreach (var set in Damage.All) {
                if (!set.Body || set.Body.FullyDeflated) continue;
                int rate = set.Rate;
                if (rate > 0) set.Body.Deflate(Time.deltaTime * speed.Value * rate);
            }
        }

        static bool Repair(Vector2 pointer)
        {
            Hole nearest = null;
            float best = float.PositiveInfinity;
            int bestRank = int.MaxValue;
            foreach (var set in Damage.All) {
                if (!set.Owner) continue;
                foreach (var hole in set.Holes) {
                    if (hole.Patched) continue;
                    var screen = view.WorldToScreenPoint(hole.Point);
                    // Prefer the side the player can see. A hole that rolled
                    // underneath the toy can still be sealed with another press.
                    int rank = screen.z <= 0 || !view.pixelRect.Contains(screen) ? 2 :
                        Vector3.Dot(view.transform.position - hole.Point, hole.Normal) <= 0 ? 1 : 0;
                    float score = ((Vector2)screen - pointer).sqrMagnitude;
                    if (rank > bestRank || (rank == bestRank && score >= best)) continue;
                    bestRank = rank;
                    best = score;
                    nearest = hole;
                }
            }
            if (nearest == null) return false;
            nearest.Patched = true;
            button?.Confirm();
            return true;
        }

        // Run after the game and any custom skins have finished deforming.
        void LateUpdate()
        {
            if (Damage.All.Count > 0 && view) {
                if (effects == null) effects = new Effects(transform);
                effects.Draw(view, Damage.All);
            } else effects?.Hide();
        }

        void OnDestroy()
        {
            effects?.Dispose();
            effects = null;
            Damage.All.Clear();
            if (button != null && button.Root) Destroy(button.Root);
            button = null;
            new Harmony(Id).UnpatchSelf();
        }
    }
}
