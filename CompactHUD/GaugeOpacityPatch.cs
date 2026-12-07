using Brutal.Numerics;
using HarmonyLib;
using KSA;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace CompactHUD
{
    internal static class GaugeOpacityPatch
    {
        public static bool Installed;          // bundle tint hooks
        public static bool TextPatchInstalled; // transpiler applied
        public static int TextTintSites;       // call sites rewritten

        static FieldInfo? _idField;
        static FieldInfo? _bundlesField;

        public static void Install(Harmony harmony)
        {
            Installed = false;
            TextPatchInstalled = false;
            TextTintSites = 0;

            // ---- TEXT: install FIRST, independent of the bundle hooks ----
            try
            {
                var flush = AccessTools.Method(typeof(ImGauge), "FlushTextQueue");
                if (flush is null)
                {
                    Console.WriteLine("[CompactHUD] FlushTextQueue not found");
                }
                else
                {
                    harmony.Patch(flush,
                        transpiler: new HarmonyMethod(typeof(GaugeOpacityPatch), nameof(TextTranspiler)));
                    TextPatchInstalled = true;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[CompactHUD] text patch failed: " + ex);
            }

            // ---- BUNDLES ----
            var resType = AccessTools.TypeByName("KSA.ImGaugeWindowResources");
            if (resType is null)
            {
                Console.WriteLine("[CompactHUD] ImGaugeWindowResources not found; panel/button opacity disabled");
                return;
            }
            _idField = AccessTools.Field(resType, "Id");
            _bundlesField = AccessTools.Field(resType, "Bundles");

            var resRender = AccessTools.Method(resType, "RenderInImGuiPass");
            var bundleRender = AccessTools.Method(typeof(GaugeBundle), "RenderInPass");
            if (resRender is null || bundleRender is null || _idField is null || _bundlesField is null)
            {
                Console.WriteLine("[CompactHUD] gauge render hooks not found; panel/button opacity disabled");
                return;
            }

            harmony.Patch(resRender,
                prefix: new HarmonyMethod(typeof(GaugeOpacityPatch), nameof(WindowPrefix)),
                finalizer: new HarmonyMethod(typeof(GaugeOpacityPatch), nameof(WindowFinalizer)));
            harmony.Patch(bundleRender,
                prefix: new HarmonyMethod(typeof(GaugeOpacityPatch), nameof(BundlePrefix)));

            Installed = true;
        }

        static void WindowPrefix(object __instance)
        {
            HudStyle.CurrentWindowId = _idField?.GetValue(__instance) as string;
            HudStyle.CurrentBundles = _bundlesField?.GetValue(__instance) as GaugeBundle[];
        }

        static void WindowFinalizer()
        {
            HudStyle.CurrentWindowId = null;
            HudStyle.CurrentBundles = null;
        }

        static void BundlePrefix(GaugeBundle __instance, ref float4 tint)
        {
            if (!HudStyle.IsOurWindow) return;
            tint = HudStyle.TintFor(__instance);
        }

        static bool IsLdloc(CodeInstruction ci) =>
            ci.opcode == OpCodes.Ldloc || ci.opcode == OpCodes.Ldloc_S ||
            ci.opcode == OpCodes.Ldloc_0 || ci.opcode == OpCodes.Ldloc_1 ||
            ci.opcode == OpCodes.Ldloc_2 || ci.opcode == OpCodes.Ldloc_3;

        // Rewrite the `tint` ARGUMENT at each DrawFittedText call, not its construction.
        static IEnumerable<CodeInstruction> TextTranspiler(IEnumerable<CodeInstruction> instructions)
        {
            var list = new List<CodeInstruction>(instructions);
            var getter = AccessTools.Method(typeof(HudStyle), nameof(HudStyle.GetGaugeTextTint));
            int patched = 0;

            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].opcode != OpCodes.Call) continue;
                if (list[i].operand is not MethodInfo mi) continue;
                if (mi.DeclaringType != typeof(GaugeCanvas)) continue;
                if (mi.Name != "DrawFittedText") continue;

                if (i == 0 || !IsLdloc(list[i - 1]))
                {
                    Console.WriteLine("[CompactHUD] tint arg not a ldloc; IL before call:");
                    for (int k = Math.Max(0, i - 8); k <= i; k++)
                        Console.WriteLine($"    {list[k].opcode} {list[k].operand}");
                    continue;
                }

                // ldloc (push float4) -> call getter (push float4): same stack effect.
                // Mutate in place so labels / exception blocks stay attached.
                list[i - 1].opcode = OpCodes.Call;
                list[i - 1].operand = getter;
                patched++;
            }

            TextTintSites = patched;
            Console.WriteLine($"[CompactHUD] gauge text tint sites patched: {patched}");
            return list;
        }
    }
}