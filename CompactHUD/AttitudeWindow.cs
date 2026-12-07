using Brutal.ImGuiApi;
using Brutal.Numerics;
using KSA;

namespace CompactHUD
{
    enum AttitudeWindowTarget
    {
        None, Prograde, Retrograde, RadIn, RadOut, Normal, AntiNormal, Burn, Target, AntiTarget
    };

    struct AttitudeWindowState
    {
        public VehicleReferenceFrame Frame;
        public AttitudeWindowTarget Target;
        public FlightComputerAttitudeMode AttitudeMode;
        public FlightComputerRCSMode ModeRCS;
        public FlightComputerAttitudeProfile AttitudeProfile;
        public FlightComputerBurnMode BurnMode;
        public FlightComputerManualThrustMode ThrustMode;
        public FlightComputerRollMode RollMode;

        public AttitudeWindowState()
        {
            Frame = VehicleReferenceFrame.Lvlh;
            Target = AttitudeWindowTarget.None;
            AttitudeMode = FlightComputerAttitudeMode.Auto;
            ModeRCS = FlightComputerRCSMode.Enabled;
            AttitudeProfile = FlightComputerAttitudeProfile.Balanced;
            BurnMode = FlightComputerBurnMode.Manual;
            ThrustMode = FlightComputerManualThrustMode.Direct;
            RollMode = FlightComputerRollMode.Decoupled;
        }

        public AttitudeWindowState(VehicleReferenceFrame frame)
        {
            Frame = frame;
            Target = AttitudeWindowTarget.None;
            AttitudeMode = FlightComputerAttitudeMode.Auto;
            ModeRCS = FlightComputerRCSMode.Enabled;
            AttitudeProfile = FlightComputerAttitudeProfile.Balanced;
            BurnMode = FlightComputerBurnMode.Manual;
            ThrustMode = FlightComputerManualThrustMode.Direct;
            RollMode = FlightComputerRollMode.Decoupled;
        }
    }

    static internal class AttitudeWindow
    {
        static public float2 _offsetUv = new float2(0.5f, 0.5f);
        public const string windowName = "AttitudeWindow";
        public static bool hidden = false;

        // Master scale. Multiplies the window rect; every size derived from sizeWinDef
        // (buttons, title, readout slots, padding, gaps) follows automatically.
        public static float windowScale = 1.0f;

        static bool treeOpen = false;
        static float2 sizeWinDef = new float2(200.0f, 200.0f);
        public static AttitudeWindowState State = new AttitudeWindowState();

        static public void SetWinPos(float2 winPos) { _offsetUv = winPos; }
        static public void ResetWinPos() { _offsetUv = new float2(0.5f, 0.5f); }

        static public void ResetWindowState(VehicleReferenceFrame frame = VehicleReferenceFrame.Lvlh)
        {
            if (Program.ControlledVehicle is not null)
                Program.ControlledVehicle.SetNavBallFrame(frame);
            State = new AttitudeWindowState(frame);
        }

        static public void DrawWindow()
        {
            if (Program.IsEditorOpen || !Program.IsControlledVehicleActive || Program.ControlledVehicle == null)
                return;
            if (hidden)
                return;

            float scale = Utilities.IsFinite(windowScale) ? System.MathF.Max(0.05f, windowScale) : 1f;

            // Grow the window by the outline reach top+bottom so the FLIGHT COMPUTER
            // title's outline isn't clipped by the window scissor.
            float outlinePad = HudAppearance.TextReachPx;
            float padUvY = ScreenReference.PixelsToUv(new float2(0f, outlinePad * 2f)).Y;

            float2 winSizeUV = new float2(0.265f * scale, 0.275f * scale + padUvY);
            if (treeOpen)
                winSizeUV = new float2(0.265f * scale, 0.35f * scale + padUvY);

            // Keep the window on-screen by clamping the real PIXEL rect (not UV).
            float2 anchorUv = new float2(0f, 0f);
            float2 pivotUv = new float2(0f, 0f);
            float2 sizePx = ScreenReference.UvToPixels(winSizeUV);
            float2 screenPx = float2.Unpack(Program.GetWindow().Size);
            float2 posPx = ScreenReference.UvToPixels(_offsetUv) - pivotUv * sizePx;
            posPx.X = Math.Clamp(posPx.X, 0f, Math.Max(0f, screenPx.X - sizePx.X));
            posPx.Y = Math.Clamp(posPx.Y, 0f, Math.Max(0f, screenPx.Y - sizePx.Y));
            _offsetUv = ScreenReference.PixelsToUv(posPx + pivotUv * sizePx);

            var window = new ImGaugeWindow(
                "AttitudeWindow", "AttitudeWindow",
                anchorUv, pivotUv, _offsetUv, winSizeUV);

            ImGui.SetNextWindowScroll(new float2(0.0f, 0.0f));
            ImGauge.BeginWindow(in window, out float2 posWin, out float2 sizeWin);
            try
            {
                // sizeWinDef is the CONTENT box (window minus the outline pad), so button
                // sizes, title handle and readout slots are unchanged by the pad.
                if (!treeOpen)
                    sizeWinDef = new float2(sizeWin.X, System.MathF.Max(1f, sizeWin.Y - outlinePad * 2f));

                float2 contentPos = new float2(posWin.X, posWin.Y + outlinePad);
                float2 titleHandle = new float2(sizeWinDef.X, sizeWinDef.Y * 0.065f);
                ImGui.SetCursorScreenPos(contentPos);

                // Panel tracker must open before any outlined draw call, and covers the
                // whole grown window.
                HudAppearance.BeginFrame(posWin, sizeWin);
                HudStyle.BeginWindowScope();
                HudAppearance.Label("FLIGHT COMPUTER ", titleHandle);

                Vehicle rocket = Program.ControlledVehicle;
                NavBallData navBall;
                VehicleReferenceFrame navBallFrame;
                bool bTarget = false, bBurn = false, bTargetFrame = false, bBurnFrame = false;
                bool rcsMode = true, rcsRateMode = true;
                string gStr = "0.00 G";
                string dynPressStr = "Q: 0.00";
                string atmPressStr = "ATM: 0.00";
                double gForceLimitFraction = 0f;
                double dynPressLimitFraction = 0f;

                if (rocket != null)
                {
                    navBall = rocket.NavBallData;
                    navBallFrame = navBall.Frame;
                    State.Frame = navBallFrame;
                    gStr = " " + (rocket.FlightComputer.TotalAcceleration / 9.8f).ToString("N2") + " G";
                    dynPressStr = "q: " + (rocket.ComputeDynamicPressure() / 101325.0f).ToString("N2");
                    atmPressStr = "ATM: " + (rocket.FlightComputer.AmbientPressure / 101325.0f).ToString("N2");
                    rcsMode = rocket.FlightComputer.RCSMode == FlightComputerRCSMode.Enabled;
                    rcsRateMode = rocket.FlightComputer.AttitudeMode == FlightComputerAttitudeMode.Auto;
                    bTarget = rocket.Target != null;
                    bBurn = rocket.FlightComputer.Burn != null;
                    bTargetFrame = navBallFrame == VehicleReferenceFrame.Dock;
                    bBurnFrame = navBallFrame == VehicleReferenceFrame.BurnBody;
                    gForceLimitFraction = rocket.StructuralLoad.GLoadFraction;
                    dynPressLimitFraction = rocket.StructuralLoad.DynamicPressureFraction;
                }

                bool trackingNone = rocket.FlightComputer.AttitudeTrackTarget == FlightComputerAttitudeTrackTarget.None;
                float3 redColor = new float3(0.7f, 0.1f, 0.1f);
                float3 greenColor = new float3(0.1f, 0.7f, 0.1f);
                float3 grayColor = new float3(0.3f, 0.3f, 0.3f);
                float4 backgroundColor = new float4(0.05f, 0.05f, 0.05f, 1.0f);
                float4 redText = new float4(1.0f, 0.1f, 0.1f, 1.0f);
                float4 yellowText = new float4(1.0f, 1.0f, 0.1f, 1.0f);
                float4 gForceColor = new float4(1.0f, 1.0f, 1.0f, 1.0f);
                float4 dynPressColor = new float4(1.0f, 1.0f, 1.0f, 1.0f);

                if (gForceLimitFraction >= 0.7f) gForceColor = redText;
                else if (gForceLimitFraction >= 0.5f) gForceColor = yellowText;
                if (dynPressLimitFraction >= 0.7f) dynPressColor = redText;
                else if (dynPressLimitFraction >= 0.5f) dynPressColor = yellowText;

                float3 rcsColor = rcsMode ? greenColor : redColor;
                float3 rateColor = rcsRateMode ? greenColor : redColor;
                float3 targetColor = rocket.FlightComputer.AttitudeTrackTarget == FlightComputerAttitudeTrackTarget.Toward && !trackingNone ? greenColor : grayColor;
                float3 AntiTargetColor = rocket.FlightComputer.AttitudeTrackTarget == FlightComputerAttitudeTrackTarget.Away && !trackingNone ? greenColor : grayColor;
                float3 burnColor = rocket.FlightComputer.AttitudeTrackTarget == FlightComputerAttitudeTrackTarget.PositiveDv && !trackingNone ? greenColor : grayColor;
                float3 progradeColor = State.Target == AttitudeWindowTarget.Prograde && !trackingNone ? greenColor : grayColor;
                float3 retrogradeColor = State.Target == AttitudeWindowTarget.Retrograde && !trackingNone ? greenColor : grayColor;
                float3 normalColor = State.Target == AttitudeWindowTarget.Normal && !trackingNone ? greenColor : grayColor;
                float3 antiNormColor = State.Target == AttitudeWindowTarget.AntiNormal && !trackingNone ? greenColor : grayColor;
                float3 radOutColor = State.Target == AttitudeWindowTarget.RadOut && !trackingNone ? greenColor : grayColor;
                float3 radInColor = State.Target == AttitudeWindowTarget.RadIn && !trackingNone ? greenColor : grayColor;
                float3 noneColor = State.Target == AttitudeWindowTarget.None || trackingNone ? greenColor : grayColor;

                // Derived from sizeWinDef, so these already follow windowScale
                float2 btnSize = new float2(sizeWinDef.X * 0.31f, sizeWinDef.Y * 0.12f);
                // ImGauge text scale is a FRACTION of the button box height, so it must
                // NOT be multiplied by windowScale — the box already scaled.
                float textScale = 0.275f;

                var styleRCS = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: rcsColor, activeColor: rcsColor * 2.0f,
                    textScale: textScale, disabled: false);
                var styleRateRCS = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: rateColor, activeColor: rateColor * 2.0f,
                    textScale: textScale, disabled: false);
                var styleBurn = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: burnColor, activeColor: burnColor * 2.0f,
                    textScale: textScale, disabled: !bBurn);
                var styleTarget = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: targetColor, activeColor: targetColor * 2.0f,
                    textScale: textScale, disabled: !bTarget);
                var styleAntiTarget = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: AntiTargetColor, activeColor: AntiTargetColor * 2.0f,
                    textScale: textScale, disabled: !bTarget);
                var stylePrograde = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: progradeColor, activeColor: progradeColor * 2.0f,
                    textScale: textScale, disabled: bBurnFrame);
                var styleRetrograde = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: retrogradeColor, activeColor: retrogradeColor * 2.0f,
                    textScale: textScale, disabled: bBurnFrame);
                var styleNormal = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: normalColor, activeColor: normalColor * 2.0f,
                    textScale: textScale, disabled: bTargetFrame || bBurnFrame);
                var styleAntiNormal = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: antiNormColor, activeColor: antiNormColor * 2.0f,
                    textScale: textScale, disabled: bTargetFrame || bBurnFrame);
                var styleRadOut = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: radOutColor, activeColor: radOutColor * 2.0f,
                    textScale: textScale, disabled: bTargetFrame || bBurnFrame);
                var styleRadIn = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: radInColor, activeColor: radInColor * 2.0f,
                    textScale: textScale, disabled: bTargetFrame || bBurnFrame);
                var styleNone = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: noneColor, activeColor: noneColor * 2.0f,
                    textScale: textScale, disabled: false);

                // --- Info readouts: three fixed slots, each 1/3 of the window width ---
                float infoOuterPadX = sizeWinDef.X * 0.03f;
                float infoInnerPadX = sizeWinDef.X * 0.02f;
                float infoSlotW = sizeWinDef.X / 3.0f;
                float infoBaseSize = ImGui.GetFontSize() * 0.875f * scale;
                float infoMinSize = infoBaseSize * 0.6f;
                float infoRowY = ImGui.GetCursorScreenPos().Y;
                float infoRowH;

                ImGui.PushFont(ImGui.GetFont(), infoBaseSize);
                infoRowH = ImGui.GetTextLineHeightWithSpacing();
                ImGui.PopFont();

                void DrawInfoReadout(int slot, string text, float4 color)
                {
                    float padL = (slot == 0) ? infoOuterPadX : infoInnerPadX * 0.5f;
                    float padR = (slot == 2) ? infoOuterPadX : infoInnerPadX * 0.5f;
                    float maxW = System.MathF.Max(1.0f, infoSlotW - padL - padR);
                    float x = posWin.X + slot * infoSlotW + padL;

                    float size = infoBaseSize;
                    ImGui.PushFont(ImGui.GetFont(), size);
                    float w = ImGui.CalcTextSize(text).X;
                    if (w > maxW && w > 0.0f)
                    {
                        size = System.MathF.Max(infoMinSize, size * (maxW / w) * 0.98f);
                        ImGui.PopFont();
                        ImGui.PushFont(ImGui.GetFont(), size);
                    }

                    // Widen the clip by the outline reach so it isn't truncated.
                    // The text itself is shrink-to-fit, so it still can't overflow.
                    float sp = HudAppearance.TextReachPx;
                    ImGui.PushClipRect(
                        new float2(x - sp, infoRowY - sp),
                        new float2(x + maxW + sp, infoRowY + infoRowH + sp), true);
                    ImGui.SetCursorScreenPos(new float2(x, infoRowY));
                    HudAppearance.TextColored(color, text);
                    ImGui.PopClipRect();
                    ImGui.PopFont();
                }

                DrawInfoReadout(0, gStr, gForceColor);
                DrawInfoReadout(1, dynPressStr, dynPressColor);
                DrawInfoReadout(2, atmPressStr, new float4(1f, 1f, 1f, 1f));

                ImGui.SetCursorScreenPos(new float2(posWin.X, infoRowY + infoRowH));

                // BeginTable/EndTable must BOTH go through HudAppearance — they are a
                // matched push/pop pair (7 colours + 1 style var).
                if (HudAppearance.BeginTable("table1", 1))
                {
                    ImGui.TableNextColumn();
                    float table1Gap = System.MathF.Max(0.0f, (ImGui.GetContentRegionAvail().X - 2.0f * btnSize.X) / 3.0f);
                    ImGui.SetCursorPosX(ImGui.GetCursorPosX() + table1Gap);
                    if (HudAppearance.Button("RCS", btnSize, styleRCS) && rocket != null)
                    {
                        if (rocket.FlightComputer.RCSMode == FlightComputerRCSMode.Disabled)
                            State.ModeRCS = FlightComputerRCSMode.Enabled;
                        else
                            State.ModeRCS = FlightComputerRCSMode.Disabled;
                    }
                    ImGui.SameLine(0.0f, table1Gap);
                    if (HudAppearance.Button("RATE", btnSize, styleRateRCS) && rocket != null)
                    {
                        if (rocket.FlightComputer.AttitudeMode == FlightComputerAttitudeMode.Manual)
                            State.AttitudeMode = FlightComputerAttitudeMode.Auto;
                        else
                            State.AttitudeMode = FlightComputerAttitudeMode.Manual;
                    }
                    HudAppearance.EndTable();
                }

                string attProfileStr = "";
                string rollModeStr = "";
                if (rocket.FlightComputer.HasAttitudeProfile(FlightComputerAttitudeProfile.Balanced))
                    attProfileStr = "Balanced";
                else if (rocket.FlightComputer.HasAttitudeProfile(FlightComputerAttitudeProfile.Strict))
                    attProfileStr = "Strict";
                else if (rocket.FlightComputer.HasAttitudeProfile(FlightComputerAttitudeProfile.Relaxed))
                    attProfileStr = "Relaxed";

                if (rocket.FlightComputer.RollMode == FlightComputerRollMode.Decoupled)
                    rollModeStr = "Any";
                else if (rocket.FlightComputer.RollMode == FlightComputerRollMode.Down)
                    rollModeStr = "Norm";
                else if (rocket.FlightComputer.RollMode == FlightComputerRollMode.Up)
                    rollModeStr = "Invert";

                // HudAppearance.TreeNode pushes/pops its own scaled font — do NOT wrap it
                // in another PushFont, or the scale gets applied twice.
                bool rcsSettingsOpen = HudAppearance.TreeNode("##rcsSettings", "RCS Settings", scale);

                if (rcsSettingsOpen)
                {
                    treeOpen = true;
                    float treeTextScale = 0.75f;
                    ImGui.PushFont(ImGui.GetFont(), ImGui.GetFontSize() * treeTextScale * scale);
                    if (ImGui.BeginCombo("##RCS profile", "Tracking: " + (ImString)attProfileStr))
                    {
                        if (ImGui.Selectable("Relaxed")) State.AttitudeProfile = FlightComputerAttitudeProfile.Relaxed;
                        if (ImGui.Selectable("Balanced")) State.AttitudeProfile = FlightComputerAttitudeProfile.Balanced;
                        if (ImGui.Selectable("Strict")) State.AttitudeProfile = FlightComputerAttitudeProfile.Strict;
                        ImGui.EndCombo();
                    }
                    if (ImGui.BeginCombo("##Thrust Mode", "Thrust: " + (ImString)rocket.FlightComputer.ManualThrustMode.ToString()))
                    {
                        if (ImGui.Selectable("Pulse")) State.ThrustMode = FlightComputerManualThrustMode.Pulse;
                        if (ImGui.Selectable("Direct")) State.ThrustMode = FlightComputerManualThrustMode.Direct;
                        ImGui.EndCombo();
                    }
                    if (ImGui.BeginCombo("##Roll Mode", "Roll: " + (ImString)rollModeStr))
                    {
                        if (ImGui.Selectable("Any")) State.RollMode = FlightComputerRollMode.Decoupled;
                        if (ImGui.Selectable("Norm")) State.RollMode = FlightComputerRollMode.Down;
                        if (ImGui.Selectable("Invert")) State.RollMode = FlightComputerRollMode.Up;
                        ImGui.EndCombo();
                    }
                    ImGui.PopFont();
                    ImGui.TreePop();
                }
                else
                    treeOpen = false;

                if (HudAppearance.BeginTable("table2", 3))
                {
                    ImGui.TableNextColumn();
                    if (HudAppearance.Button("BURN", btnSize, styleBurn) && rocket != null)
                        State.Target = AttitudeWindowTarget.Burn;
                    ImGui.TableNextColumn();
                    if (HudAppearance.Button("TGT", btnSize, styleTarget) && rocket != null)
                        State.Target = AttitudeWindowTarget.Target;
                    ImGui.TableNextColumn();
                    if (HudAppearance.Button("ANTI TGT", btnSize, styleAntiTarget) && rocket != null)
                        State.Target = AttitudeWindowTarget.AntiTarget;
                    HudAppearance.EndTable();
                }

                HudAppearance.Separator();

                if (HudAppearance.BeginTable("table3", 3))
                {
                    ImGui.TableNextColumn();
                    if (HudAppearance.Button("PROGDE", btnSize, stylePrograde) && rocket != null)
                        State.Target = AttitudeWindowTarget.Prograde;
                    ImGui.TableNextColumn();
                    if (HudAppearance.Button("NORM", btnSize, styleNormal) && rocket != null)
                        State.Target = AttitudeWindowTarget.Normal;
                    ImGui.TableNextColumn();
                    if (HudAppearance.Button("OUT", btnSize, styleRadOut) && rocket != null)
                        State.Target = AttitudeWindowTarget.RadOut;
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    if (HudAppearance.Button("RETRO", btnSize, styleRetrograde) && rocket != null)
                        State.Target = AttitudeWindowTarget.Retrograde;
                    ImGui.TableNextColumn();
                    if (HudAppearance.Button("ANTINML", btnSize, styleAntiNormal) && rocket != null)
                        State.Target = AttitudeWindowTarget.AntiNormal;
                    ImGui.TableNextColumn();
                    if (HudAppearance.Button("IN", btnSize, styleRadIn) && rocket != null)
                        State.Target = AttitudeWindowTarget.RadIn;
                    HudAppearance.EndTable();
                }

                if (HudAppearance.BeginTable("table4", 3))
                {
                    ImGui.TableNextColumn();
                    ImGui.TableNextColumn();
                    if (HudAppearance.Button("NONE", btnSize, styleNone) && rocket != null)
                        State.Target = AttitudeWindowTarget.None;
                    HudAppearance.EndTable();
                }

                ImGui.SetCursorScreenPos(posWin);
                ImGui.InvisibleButton("##drag"u8, sizeWin);
                if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
                {
                    float2 deltaUv = ScreenReference.PixelsToUv(ImGui.GetIO().MouseDelta);
                    if (Utilities.IsFinite(deltaUv))
                        _offsetUv += deltaUv;
                }
            }
            catch (Exception)
            {
                Console.WriteLine("attitude window broken not drawing");
            }
            finally
            {
                // EndFrame queues ImGauge.Screw instances, so it must run BEFORE
                // EndWindowScope() flushes them via ImGauge.EndWindow().
                try { HudAppearance.EndFrame(); }
                finally { HudStyle.EndWindowScope(); }
            }
        }
    }
}