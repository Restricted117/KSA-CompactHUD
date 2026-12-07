using Brutal.ImGuiApi;
using Brutal.Numerics;
using HarmonyLib;
using KSA;
using StarMap.API;

namespace CompactHUD
{
    [StarMapMod]
    public sealed class CompactHUD
    {
        // Single source of truth for the scale limits (settings UI + load clamp)
        const float MinScale = 0.75f;
        const float MaxScale = 1.25f;
        const float DefaultScale = 1.0f;

        Harmony? _harmony;

        [StarMapAllModsLoaded]
        public void FullyLoaded()
        {
            Patcher.Patch();
            VehicleWorkerHook.Install();

            var info = Utilities.LoadSettings(VehicleInfoWindow.windowName);
            if (Utilities.IsFinite(info.Position))
                VehicleInfoWindow.SetWinPos(info.Position);
            else
                VehicleInfoWindow.ResetWinPos();   // NaN/Inf in the file -> back to centre

            VehicleInfoWindow.windowScale = Utilities.IsFinite(info.Scale)
                ? Math.Clamp(info.Scale, MinScale, MaxScale)
                : DefaultScale;
            VehicleInfoWindow.verticalLayout = info.Vertical;
            VehicleInfoWindow.horizontalPivotRight = info.PivotRight;
            VehicleInfoWindow.verticalPivotTop = info.PivotTop;

            var attitude = Utilities.LoadSettings(AttitudeWindow.windowName);
            if (Utilities.IsFinite(attitude.Position))
                AttitudeWindow.SetWinPos(attitude.Position);
            else
                AttitudeWindow.ResetWinPos();

            AttitudeWindow.windowScale = Utilities.IsFinite(attitude.Scale)
                ? Math.Clamp(attitude.Scale, MinScale, MaxScale)
                : DefaultScale;

            // Shared appearance/opacity settings
            Utilities.LoadHudStyle();
            Utilities.LoadHudAppearance();

            // Must run AFTER the statics are populated so the radio buttons initialise correctly
            ProgramMenuHook.InitSettings();
        }

        [StarMapUnload]
        public void Unload()
        {
            Patcher.Unload();

            Utilities.SaveSettings(AttitudeWindow.windowName, new WindowSettings
            {
                Position = AttitudeWindow._offsetUv,
                Scale = AttitudeWindow.windowScale
            });

            Utilities.SaveSettings(VehicleInfoWindow.windowName, new WindowSettings
            {
                Position = VehicleInfoWindow._offsetUv,
                Scale = VehicleInfoWindow.windowScale,
                Vertical = VehicleInfoWindow.verticalLayout,
                PivotRight = VehicleInfoWindow.horizontalPivotRight,
                PivotTop = VehicleInfoWindow.verticalPivotTop
            });

            Utilities.SaveHudStyle();
            Utilities.SaveHudAppearance();
        }

        [StarMapBeforeGui]
        public void SettingsWindow(double dt)
        {
            if (!ProgramMenuHook.showSettings)
                return;

            // Centre on first creation. The (0.5, 0.5) pivot makes the position refer to
            // the window's centre instead of its top-left. ScreenReference pixels are
            // relative to the viewport origin, hence adding vp.Pos (same as ImGauge does).
            var vp = ImGui.GetMainViewport();
            float2 screenCenter = vp.Pos + ScreenReference.UvToPixels(new float2(0.5f, 0.5f));
            ImGui.SetNextWindowPos(screenCenter, ImGuiCond.FirstUseEver, new float2(0.5f, 0.5f));

            if (ImGui.Begin("CompactHUD Settings", ref ProgramMenuHook.showSettings))
            {
                ImGui.PushItemWidth(150f);

                ImGui.Text("Vehicle Info Layout");
                ImGui.RadioButton("horizontal", ref ProgramMenuHook.layoutVehicleInfo, 0);
                ImGui.SameLine();
                ImGui.RadioButton("vertical", ref ProgramMenuHook.layoutVehicleInfo, 1);

                ImGui.Text("Horizontal Pivot");
                ImGui.RadioButton("right", ref ProgramMenuHook.horizontalPivot, 0);
                ImGui.SameLine();
                ImGui.RadioButton("left", ref ProgramMenuHook.horizontalPivot, 1);

                ImGui.Text("Vertical Pivot");
                ImGui.RadioButton("top", ref ProgramMenuHook.verticalPivot, 0);
                ImGui.SameLine();
                ImGui.RadioButton("bottom", ref ProgramMenuHook.verticalPivot, 1);

                ImGui.InputFloat("Info Window Scale", ref VehicleInfoWindow.windowScale, 0.05f, 0.1f);
                ImGui.InputFloat("Flight Computer Scale", ref AttitudeWindow.windowScale, 0.05f, 0.1f);

                // InputFloat parses typed text, and float.TryParse accepts "NaN" —
                // filter before clamping, since Clamp lets NaN through.
                if (!Utilities.IsFinite(VehicleInfoWindow.windowScale))
                    VehicleInfoWindow.windowScale = DefaultScale;
                if (!Utilities.IsFinite(AttitudeWindow.windowScale))
                    AttitudeWindow.windowScale = DefaultScale;

                VehicleInfoWindow.windowScale = Math.Clamp(VehicleInfoWindow.windowScale, MinScale, MaxScale);
                AttitudeWindow.windowScale = Math.Clamp(AttitudeWindow.windowScale, MinScale, MaxScale);

                VehicleInfoWindow.horizontalPivotRight = ProgramMenuHook.horizontalPivot == 0;
                VehicleInfoWindow.verticalPivotTop = ProgramMenuHook.verticalPivot == 0;
                VehicleInfoWindow.verticalLayout = ProgramMenuHook.layoutVehicleInfo != 0;

                ImGui.PopItemWidth();

                ImGui.SeparatorText("Appearance");
                ImGui.Checkbox("Panel screws", ref HudAppearance.drawScrews);

                ImGui.PushItemWidth(190f);

                ImGui.SliderInt("Text Outline Size", ref HudAppearance.textOutlineSize,
                    0, HudAppearance.MaxOutline, "%d px");

                ImGui.SliderFloat("Panel", ref HudStyle.panelOpacity, HudStyle.MinOpacity, 1f, "%.2f");
                ImGui.SliderFloat("Buttons", ref HudStyle.buttonOpacity, HudStyle.MinOpacity, 1f, "%.2f");
                ImGui.SliderFloat("Text", ref HudStyle.textOpacity, HudStyle.MinOpacity, 1f, "%.2f");

                HudAppearance.textOutlineSize = HudAppearance.ClampOutline(HudAppearance.textOutlineSize);
                HudStyle.panelOpacity = HudStyle.Clamp(HudStyle.panelOpacity);
                HudStyle.buttonOpacity = HudStyle.Clamp(HudStyle.buttonOpacity);
                HudStyle.textOpacity = HudStyle.Clamp(HudStyle.textOpacity);

                ImGui.PopItemWidth();

                if (ImGui.Button("SOLID"))
                {
                    HudStyle.panelOpacity = 1f;
                    HudStyle.buttonOpacity = 1f;
                    HudStyle.textOpacity = 1f;
                }
                ImGui.SameLine();
                if (ImGui.Button("GHOST PANEL"))
                {
                    HudStyle.panelOpacity = 0.35f;
                    HudStyle.buttonOpacity = 1f;
                    HudStyle.textOpacity = 1f;
                }
                ImGui.SameLine();
                if (ImGui.Button("ALL 50%"))
                {
                    HudStyle.panelOpacity = 0.5f;
                    HudStyle.buttonOpacity = 0.5f;
                    HudStyle.textOpacity = 0.5f;
                }

                if (!GaugeOpacityPatch.TextPatchInstalled)
                    ImGui.TextColored(new float4(1f, 0.6f, 0.2f, 1f), "Text transpiler not installed");
                else if (GaugeOpacityPatch.TextTintSites == 0)
                    ImGui.TextColored(new float4(1f, 0.6f, 0.2f, 1f), "Text transpiler found no call sites - see console IL dump");

                if (!GaugeOpacityPatch.Installed)
                    ImGui.TextColored(new float4(1f, 0.6f, 0.2f, 1f), "Bundle hooks not installed - panel/button opacity inactive");

                if (ImGui.Button("RESET POSITIONS"))
                {
                    AttitudeWindow.ResetWinPos();
                    VehicleInfoWindow.ResetWinPos();
                }

                ImGui.End();
            }
        }

        [StarMapBeforeGui]
        public void DrawCompactUIWindows(double dt)
        {
            AttitudeWindow.DrawWindow();
            VehicleInfoWindow.DrawWindow();
        }
    }
}