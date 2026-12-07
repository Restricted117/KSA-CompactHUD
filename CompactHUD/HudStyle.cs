using Brutal.ImGuiApi;
using Brutal.Numerics;
using KSA;
using System;

namespace CompactHUD
{
    /// <summary>
    /// Shared opacity for BOTH HUD windows, split into three channels.
    ///
    /// ImGauge hard-codes alpha in several places (Box packs fill alpha as 0.0f,
    /// Button packs the face as PackRgba8(idle, 1f)), so per-style alpha is a dead end.
    /// The live hook is GaugeBundle.RenderInPass's `float4 tint` parameter, which the
    /// fragment shaders multiply into their final output. GaugeOpacityPatch rewrites it
    /// per bundle. Gauge glyph text goes through ImGui's AddText instead, so its alpha
    /// comes from the FlushTextQueue tint local, patched separately.
    /// </summary>
    internal static class HudStyle
    {
        public const float MinOpacity = 0.0f;

        public static float panelOpacity = 1.0f;
        public static float buttonOpacity = 1.0f;
        public static float textOpacity = 1.0f;

        public static float Clamp(float v) =>
            float.IsFinite(v) ? Math.Clamp(v, MinOpacity, 1f) : 1f;

        // ---- render-pass scope, set by the ImGaugeWindowResources prefix ----
        internal static string? CurrentWindowId;
        internal static GaugeBundle[]? CurrentBundles;

        internal static bool IsOurWindow =>
            CurrentWindowId == VehicleInfoWindow.windowName ||
            CurrentWindowId == AttitudeWindow.windowName;

        // ImGaugeWindowResources.Bundles order: 0 Box, 1 Screw, 2 Label, 3 Button
        internal static float4 TintFor(GaugeBundle bundle)
        {
            var arr = CurrentBundles;
            int idx = arr is null ? -1 : Array.IndexOf(arr, bundle);
            float a = idx switch
            {
                0 or 1 or 2 => Clamp(panelOpacity),   // panel body, screws, label chips
                3 => Clamp(buttonOpacity),            // button faces
                _ => 1f
            };
            return new float4(1f, 1f, 1f, a);
        }

        // ---- gauge glyph text, read by the FlushTextQueue transpiler ----
        internal static bool TextScope;

        public static float4 GetGaugeTextTint() =>
            new float4(1f, 1f, 1f, TextScope ? Clamp(textOpacity) : 1f);

        // ---- per-window body scope ----
        private static bool _scoped;

        public static void BeginWindowScope()
        {
            if (_scoped) return;
            _scoped = true;
            TextScope = true;
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, Clamp(textOpacity));
        }

        /// Call INSTEAD of ImGauge.EndWindow(). EndWindow flushes the text queue, so
        /// TextScope must still be set while it runs, then cleared afterwards.
        public static void EndWindowScope()
        {
            if (_scoped)
            {
                ImGui.PopStyleVar();
                _scoped = false;
            }
            ImGauge.EndWindow();
            TextScope = false;
        }
    }
}