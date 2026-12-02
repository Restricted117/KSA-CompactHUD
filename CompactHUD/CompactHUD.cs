using Brutal.ImGuiApi;
using HarmonyLib;
using StarMap.API;


namespace CompactHUD
{
    
    [StarMapMod]
    public sealed class CompactHUD
    {
        Harmony? _harmony;


        [StarMapAllModsLoaded]
        public void FullyLoaded()
        {
            Patcher.Patch();
            VehicleWorkerHook.Install();

            VehicleInfoWindow.SetWinPos(Utilities.LoadWinPos(VehicleInfoWindow.windowName));
            AttitudeWindow.SetWinPos(Utilities.LoadWinPos(AttitudeWindow.windowName));
            ProgramMenuHook.InitSettings();
        }

        [StarMapUnload]
        public void Unload()
        {
            Patcher.Unload();

            Utilities.SaveWinPos(AttitudeWindow._offsetUv, AttitudeWindow.windowName);
            Utilities.SaveWinPos(VehicleInfoWindow._offsetUv, VehicleInfoWindow.windowName, VehicleInfoWindow.verticalLayout);
        }


        [StarMapBeforeGui]
        public void SettingsWindow(double dt)
        {
            if (!ProgramMenuHook.showSettings)
                return;

            if (ImGui.Begin("CompactHUD Settings", ref ProgramMenuHook.showSettings))
            {
                ImGui.PushItemWidth(150f);

                ImGui.Text("Vehicle Info Layout");
                ImGui.RadioButton("horizontal", ref ProgramMenuHook.layoutVehicleInfo, 0);
                ImGui.SameLine();
                ImGui.RadioButton("vertical", ref ProgramMenuHook.layoutVehicleInfo, 1);
                ImGui.NewLine();

                ImGui.Text("Horizontal Pivot");
                ImGui.RadioButton("right", ref ProgramMenuHook.horizontalPivot, 0);
                ImGui.SameLine();
                ImGui.RadioButton("left", ref ProgramMenuHook.horizontalPivot, 1);

                ImGui.Text("Vertical Pivot");
                ImGui.RadioButton("top", ref ProgramMenuHook.verticalPivot, 0);
                ImGui.SameLine();
                ImGui.RadioButton("bottom", ref ProgramMenuHook.verticalPivot, 1);

                ImGui.InputFloat("Info Window Scale", ref VehicleInfoWindow.windowScale, 0.05f, 0.1f);
                VehicleInfoWindow.windowScale = Math.Clamp(VehicleInfoWindow.windowScale, 0.75f, 1.25f);

                VehicleInfoWindow.horizontalPivotRight = ProgramMenuHook.horizontalPivot == 0 ? true : false;
                VehicleInfoWindow.verticalPivotTop = ProgramMenuHook.verticalPivot == 0 ? true : false;
                VehicleInfoWindow.verticalLayout = ProgramMenuHook.layoutVehicleInfo == 0 ? false : true;

                ImGui.PopItemWidth();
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
