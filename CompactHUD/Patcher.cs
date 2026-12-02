using Brutal.GlfwApi;
using Brutal.ImGuiApi;
using Brutal.Numerics;
using HarmonyLib;
using KSA;


namespace CompactHUD
{
    [HarmonyPatch]
    internal static class Patcher
    {
        private static Harmony? m_harmony = new Harmony("CompactUI");

        public static void Patch()
        {
            m_harmony?.PatchAll();
        }

        public static void Unload()
        {
            m_harmony?.UnpatchAll("CompactHUD");
            m_harmony = null;
        }

    }


    //patch to reset the attitude window state after docking to prevent them from tracking previous attitude targets
    [HarmonyPatch(typeof(Vehicle), nameof(Vehicle.MergeFrom))]
    public static class DockPatch
    {
        static void Postfix(Vehicle __instance, bool __result, string __state)
        {
            if (__instance != Program.ControlledVehicle)
                return;

            if (__instance is KittenEva)
                return;

            if (__instance.VehicleRegion == VehicleRegion.Surface)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.EnuBody);
            else if (__instance.VehicleRegion == VehicleRegion.LowOrbit)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.Lvlh);
            else if (__instance.VehicleRegion == VehicleRegion.HighOrbit)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.VlfBody);
        }
    }


    //patch to reset the attitude window state after undocking to prevent them from tracking previous attitude targets
    [HarmonyPatch(typeof(Vehicle), nameof(Vehicle.Split),
        new[] {
        typeof(Part.Connection),
        typeof(Part.Connection.IConnector),
        typeof(double),
        typeof(PoseChange),
        typeof(string)
        },
        new[] {
        ArgumentType.Normal,
        ArgumentType.Normal,
        ArgumentType.Normal,
        ArgumentType.Out,
        ArgumentType.Normal
        })]
    public static class UndockPatch
    {
        static void Postfix(Vehicle __instance, Vehicle __result)
        {
            if (__instance != Program.ControlledVehicle)
                return;

            if (__instance is KittenEva)
                return;

            if (__instance.VehicleRegion == VehicleRegion.Surface)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.EnuBody);
            else if (__instance.VehicleRegion == VehicleRegion.LowOrbit)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.Lvlh);
            else if (__instance.VehicleRegion == VehicleRegion.HighOrbit)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.VlfBody);
        }
    }


    //patch to reset the attitude window state when saves are loaded
    [HarmonyPatch(typeof(Vehicle), nameof(Vehicle.CreateVehicleFromSaveGameData))]
    public static class VehicleLoadedPatch
    {
        static void Postfix(Vehicle __result)
        {
            if (__result != Program.ControlledVehicle)
                return;

            if (__result is KittenEva)
                return;

            if (__result.VehicleRegion == VehicleRegion.Surface)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.EnuBody);
            else if (__result.VehicleRegion == VehicleRegion.LowOrbit)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.Lvlh);
            else if (__result.VehicleRegion == VehicleRegion.HighOrbit)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.VlfBody);
        }
    }


    ////patch to reset the attitude window state when rockets are launched
    [HarmonyPatch(typeof(Vehicle), "StartCrewMissions")]
    public static class VehicleLaunchedPatch
    {
        static void Postfix(Vehicle __instance)
        {
            if (__instance != Program.ControlledVehicle)
                return;

            if (__instance is KittenEva)
                return;

            if (__instance.VehicleRegion == VehicleRegion.Surface)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.EnuBody);
            else if (__instance.VehicleRegion == VehicleRegion.LowOrbit)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.Lvlh);
            else if (__instance.VehicleRegion == VehicleRegion.HighOrbit)
                AttitudeWindow.ResetWindowState(VehicleReferenceFrame.VlfBody);
        }
    }


    //patch for using keybinds to toggle SAS and RCS since the buffer gets overwritten
    [HarmonyPatch(typeof(Vehicle), nameof(Vehicle.ProcessInput))]
    public static class RcsTogglePatch
    {
        static bool Prefix(Vehicle __instance, InputAction action, GlfwKeyAction keyAction, GlfwModifier modifiers)
        {
            if (action == InputAction.ToggleRCS && keyAction == GlfwKeyAction.Press)
            {
                if (AttitudeWindow.State.ModeRCS == FlightComputerRCSMode.Disabled)
                    AttitudeWindow.State.ModeRCS = FlightComputerRCSMode.Enabled;
                else
                    AttitudeWindow.State.ModeRCS = FlightComputerRCSMode.Disabled;
            }

            if (action == InputAction.ToggleStabilization && keyAction == GlfwKeyAction.Press)
            {
                if (AttitudeWindow.State.AttitudeMode == FlightComputerAttitudeMode.Manual)
                    AttitudeWindow.State.AttitudeMode = FlightComputerAttitudeMode.Auto;
                else
                    AttitudeWindow.State.AttitudeMode = FlightComputerAttitudeMode.Manual;
            }

            return true;
        }
    }

    
    //patch to ensure that the navball frame wont be changed by the game
    [HarmonyPatch(typeof(VehicleRegionEx), nameof(VehicleRegionEx.GetVehicleReferenceFrame))]
    public static class NavballFramePatch
    {
        static void Postfix(ref VehicleReferenceFrame __result)
        {
            __result = AttitudeWindow.State.Frame;
        }
    }


    //patch to draw a tab on the top menu bar
    [HarmonyPatch(typeof(Program), nameof(Program.DrawProgramMenusHook))]
    public static class ProgramMenuHook
    {
        static public bool showSettings = false;
        static public int horizontalPivot = 0; // 0 = right 1 = left
        static public int verticalPivot = 0; // 0 = top 1 = bottom
        static public int layoutVehicleInfo = 0; // 0 = horizontal 1 = vertical

        static public void InitSettings()
        {
            layoutVehicleInfo = VehicleInfoWindow.verticalLayout ? 1 : 0;
            horizontalPivot = VehicleInfoWindow.horizontalPivotRight ? 0 : 1;
            verticalPivot = VehicleInfoWindow.verticalPivotTop ? 0 : 1;
        }

        static void Postfix()
        {
            if (Program.IsEditorOpen || !Program.IsControlledVehicleActive || Program.ControlledVehicle == null)
                return;


            if (!ImGui.BeginMenu("CompactHUD")) return;
            try
            {
                ((IGameViewportLifecycle)Program.HoveredViewport).SetMenuBarInUse(true);

                ImGui.MenuItem("Vertical Info Window", default, ref VehicleInfoWindow.verticalLayout);

                bool winHidden = AttitudeWindow.hidden || VehicleInfoWindow.hidden;
                string visToggleName = winHidden ? "Show All" : "Hide All";

                if (ImGui.MenuItem(visToggleName))
                {
                    if (winHidden)
                    {
                        AttitudeWindow.hidden = false;
                        VehicleInfoWindow.hidden = false;
                    }
                    else
                    {
                        AttitudeWindow.hidden = true;
                        VehicleInfoWindow.hidden = true;
                    }
                }

                ImGui.MenuItem("Hide Attiude Window", default, ref AttitudeWindow.hidden);
                ImGui.MenuItem("Hide Info Window", default, ref VehicleInfoWindow.hidden);

                if (ImGui.MenuItem(VehicleWorkerHook.GetIfInstalled() ? "Disable CompactHud" : "Enable CompactHud"))
                {
                    if (VehicleWorkerHook.GetIfInstalled())
                        VehicleWorkerHook.Remove();
                    if (!VehicleWorkerHook.GetIfInstalled())
                        VehicleWorkerHook.Install();
                }

                if (ImGui.MenuItem("Save Layout"))
                {
                    Utilities.SaveWinPos(AttitudeWindow._offsetUv, AttitudeWindow.windowName);
                    Utilities.SaveWinPos(VehicleInfoWindow._offsetUv, VehicleInfoWindow.windowName, VehicleInfoWindow.verticalLayout);
                }

                if (ImGui.MenuItem("Settings"))
                {
                    showSettings = !showSettings;
                }
            }
            finally 
            {
                ImGui.EndMenu();
            }

        }
    }

}
