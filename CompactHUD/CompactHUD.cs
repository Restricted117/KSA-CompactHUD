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

                VehicleInfoWindow.horizontalPivotRight = ProgramMenuHook.horizontalPivot == 0 ? true : false;
                VehicleInfoWindow.verticalPivotTop = ProgramMenuHook.verticalPivot == 0 ? true : false;
                VehicleInfoWindow.verticalLayout = ProgramMenuHook.layoutVehicleInfo == 0 ? false : true;

                ImGui.PopItemWidth();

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