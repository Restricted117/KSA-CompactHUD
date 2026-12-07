using Brutal.ImGuiApi;
using Brutal.Numerics;
using KSA;
using System;
using System.Globalization;

namespace CompactHUD
{
    static internal class VehicleInfoWindow
    {
        static public float2 _offsetUv = new float2(0.5f, 0.5f);
        public const string windowName = "InfoWindow";
        public static bool hidden = false;
        public static bool verticalLayout = false;
        public static float windowScale = 1.0f;
        public static bool horizontalPivotRight = true;
        public static bool verticalPivotTop = true;
        public static float buttonHeightUv = 0.035f;
        public static float2 titleTextSizeUv = new float2(0.2375f, 0.02f);
        public static float verticalPaddingUv = 0.02f;
        public static float verticalMinHeightUv = 0.10f;
        private static float _verticalContentPx = 0f;
        private static float _verticalHeightPx = 0f;   // last APPLIED content height, for the dead-band

        // EVA column width as a fraction of the window's BASE width (0.25 * 2.85).
        public static float evaColumnWidthFraction = 0.15f;
        public static float evaColumnPaddingUv = 0.02f;
        public static float evaButtonWidthUv = 0.08f;

        static public void SetWinPos(float2 winPos) { _offsetUv = winPos; }
        static public void ResetWinPos() { _offsetUv = new float2(0.5f, 0.5f); }

        static public void DrawWindow()
        {
            if (Program.IsEditorOpen || !Program.IsControlledVehicleActive || Program.ControlledVehicle == null)
                return;
            if (hidden)
                return;

            // Math.Max lets NaN through (all comparisons against NaN are false), which
            // would poison the size -> position -> clamp chain and hide the window.
            float scale = Utilities.IsFinite(windowScale) ? Math.Max(0.05f, windowScale) : 1f;

            var rocket = Program.ControlledVehicle;
            bool bTarget = rocket.Target != null;
            bool bBurn = rocket.FlightComputer.Burn != null;
            bool bKitten = rocket is KittenEva;

            int blockCount = 1;
            if (bTarget) blockCount++;
            if (bBurn) blockCount++;
            if (bKitten) blockCount++;

            // The outline is drawn into the window draw list, which is scissored to the
            // window rect. Grow the window by the outline reach top+bottom and inset the
            // content by the same amount, so the title's outline isn't clipped.
            float outlinePad = HudAppearance.TextReachPx;
            float outlinePadUvY = ScreenReference.PixelsToUv(new float2(0f, outlinePad * 2f)).Y;

            // --- Column metrics (pixels), all derived from the base window width ---
            const float BaseWidthUv = 0.25f * 2.85f;
            float2 titleSizePx = ScreenReference.UvToPixels(titleTextSizeUv * scale);
            float stdColPx = ScreenReference.UvToPixels(new float2((BaseWidthUv / 3.0f) * scale, 0f)).X;
            float evaColPx = ScreenReference.UvToPixels(new float2(BaseWidthUv * evaColumnWidthFraction * scale, 0f)).X;
            float evaPadPx = ScreenReference.UvToPixels(new float2(evaColumnPaddingUv * scale, 0f)).X;
            float evaContentPx = Math.Max(1f, evaColPx - evaPadPx);

            float2 winSizeUV;
            if (verticalLayout)
            {
                float padPx = ScreenReference.UvToPixels(new float2(0f, verticalPaddingUv * scale)).Y;
                float minPx = ScreenReference.UvToPixels(new float2(0f, verticalMinHeightUv * scale)).Y;
                float targetPx = Math.Max(minPx, _verticalContentPx + padPx);
                targetPx = MathF.Ceiling(targetPx);
                // Dead-band on the CONTENT height only; the outline pad is added after,
                // so changing outline size can't feed back into the measurement.
                if (_verticalHeightPx <= 0f || Math.Abs(targetPx - _verticalHeightPx) > 2f)
                    _verticalHeightPx = targetPx;
                float heightUv = ScreenReference.PixelsToUv(new float2(0f, _verticalHeightPx + outlinePad * 2f)).Y;
                winSizeUV = new float2(0.25f * scale, heightUv);
            }
            else
            {
                int stdBlocks = blockCount - (bKitten ? 1 : 0);
                float totalPx = stdColPx * stdBlocks + (bKitten ? evaColPx : 0f);
                float widthUv = ScreenReference.PixelsToUv(new float2(totalPx, 0f)).X;
                winSizeUV = new float2(widthUv, 0.2f * scale + outlinePadUvY);
            }

            float2 anchorUv = new float2(0f, 0f);
            float2 pivotUv = new float2(
                (!verticalLayout && horizontalPivotRight) ? 1f : 0f,
                (verticalLayout && !verticalPivotTop) ? 1f : 0f);

            // Keep the window on-screen by clamping the real PIXEL rect (not UV).
            float2 sizePx = ScreenReference.UvToPixels(winSizeUV);
            float2 screenPx = float2.Unpack(Program.GetWindow().Size);
            float2 posPx = ScreenReference.UvToPixels(_offsetUv) - pivotUv * sizePx;
            posPx.X = Math.Clamp(posPx.X, 0f, Math.Max(0f, screenPx.X - sizePx.X));
            posPx.Y = Math.Clamp(posPx.Y, 0f, Math.Max(0f, screenPx.Y - sizePx.Y));
            _offsetUv = ScreenReference.PixelsToUv(posPx + pivotUv * sizePx);

            var window = new ImGaugeWindow(
                "InfoWindow", "InfoWindow",
                anchorUv, pivotUv, _offsetUv, winSizeUV);

            ImGui.SetNextWindowScroll(new float2(0.0f, 0.0f));
            ImGauge.BeginWindow(in window, out float2 posWin, out float2 sizeWin);
            try
            {
                // Content origin is inset by the outline pad; the panel covers the whole
                // grown window so the outline has room above the first title.
                float2 contentPos = new float2(posWin.X, posWin.Y + outlinePad);
                ImGui.SetCursorScreenPos(contentPos);
                HudAppearance.BeginFrame(posWin, sizeWin);
                HudStyle.BeginWindowScope();

                void DrawCenteredLabel(string text, float2 size)
                {
                    float avail = ImGui.GetContentRegionAvail().X;
                    float offset = (avail - size.X) * 0.5f;
                    if (offset > 0) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + offset);
                    HudAppearance.Label(text, size);
                }

                NavBallData navBall;
                string velStr = "VEL: ";
                string velStrTarget = "TGT REL: ";
                string deltaVStr = "dV: ";
                string closestApproachStr = "Distance: ";
                string closestApproachTimeStr = "Time to: ";
                string targetDistStr = "Distance: ";
                string TWRStr = "TWR: ";
                string apoapsisStr = "Ap: ";
                string periapsisStr = "Pe: ";
                string apTimeStr = " | ";
                string peTimeStr = " | ";
                string throttleStr = "Throttle: ";
                string timeToBurnStr = "Maneuver in: ";
                string startBurnTimeStr = "Begin Burn: ";
                string burnDurationTimeStr = "Burn Length: ";
                string burnDVStr = "Burn dV: ";
                bool rcsMode = true;
                bool rcsRateMode = true;

                if (rocket != null)
                {
                    navBall = rocket.NavBallData;
                    deltaVStr += Utilities.MetersToString(rocket.Parts.PerformanceSequences.TotalDeltaV, true);
                    try
                    {
                        double thrust = rocket.FlightComputer.ActiveEnginePerformanceMax.Thrust;
                        double mass = rocket.TotalMass;
                        double g0 = 6.6743e-11 * rocket.Parent.Mass / (rocket.Parent.MeanRadius * rocket.Parent.MeanRadius);
                        TWRStr += (thrust / (mass * g0)).ToString("0.00");
                    }
                    catch
                    {
                        double thrust = rocket.FlightComputer.ActiveEnginePerformanceMax.Thrust;
                        double mass = rocket.TotalMass;
                        TWRStr += (thrust / (mass * 9.8)).ToString("0.00");
                    }
                    try
                    {
                        if (rocket.Orbit.ApoapsisAltitude < 0)
                        {
                            apTimeStr += "N/A";
                            apoapsisStr += "N/A" + apTimeStr;
                        }
                        else
                        {
                            apTimeStr += Utilities.SecondsToString((rocket.NextApoapsisTime - Universe.GetElapsedTime()).Seconds());
                            apoapsisStr += Utilities.MetersToString(rocket.Orbit.ApoapsisAltitude) + apTimeStr;
                        }
                    }
                    catch
                    {
                        apTimeStr += "N/A";
                        apoapsisStr += "N/A" + apTimeStr;
                    }
                    try
                    {
                        if (rocket.Orbit.PeriapsisAltitude < 0)
                        {
                            peTimeStr += "N/A";
                            periapsisStr += "N/A" + peTimeStr;
                        }
                        else
                        {
                            peTimeStr += Utilities.SecondsToString((rocket.NextPeriapsisTime - Universe.GetElapsedTime()).Seconds());
                            periapsisStr += Utilities.MetersToString(rocket.Orbit.PeriapsisAltitude) + peTimeStr;
                        }
                    }
                    catch
                    {
                        peTimeStr += "N/A";
                        periapsisStr += "N/A" + peTimeStr;
                    }

                    // "P" already appends the percent sign — do NOT add " %" again.
                    throttleStr += rocket.GetManualThrottle().ToString("P", CultureInfo.InvariantCulture);

                    rcsMode = rocket.FlightComputer.RCSMode == FlightComputerRCSMode.Enabled;
                    rcsRateMode = rocket.FlightComputer.AttitudeMode == FlightComputerAttitudeMode.Auto;

                    if (AttitudeWindow.State.Frame == VehicleReferenceFrame.EnuBody)
                        velStr = "SURF " + velStr + Utilities.MetersToString(rocket.GetSurfaceVelocityCci().Length(), true);
                    else
                        velStr = "ORBIT " + velStr + Utilities.MetersToString(rocket.GetVelocityOrb().Length(), true);

                    if (bBurn)
                    {
                        timeToBurnStr += Utilities.SecondsToString(rocket.FlightComputer.Burn.ImpulsiveInstant.Seconds() - Universe.GetElapsedTime().Seconds());
                        startBurnTimeStr += Utilities.SecondsToString(rocket.FlightComputer.Burn.IgnitionTime.Seconds() - Universe.GetElapsedTime().Seconds());
                        burnDVStr += Utilities.MetersToString(rocket.FlightComputer.Burn.DeltaVToGoCci.Length(), true);
                        burnDurationTimeStr += Utilities.SecondsToString(rocket.FlightComputer.Burn.BurnDuration);
                    }
                    else
                    {
                        timeToBurnStr += "N/A";
                        startBurnTimeStr += "N/A";
                        burnDVStr += "N/A";
                        burnDurationTimeStr += "N/A";
                    }
                    if (bTarget)
                    {
                        try
                        {
                            double3 relVel = rocket.GetVelocityEcl() - rocket.Target.GetVelocityEcl();
                            velStrTarget += Utilities.MetersToString(relVel.Length(), true);
                            targetDistStr += Utilities.MetersToString((rocket.GetPositionEcl() - rocket.Target.GetPositionEcl()).Length());
                            closestApproachStr += Utilities.MetersToString((double)rocket.FlightPlan.TryFindNextClosestApproach(rocket.Target, Universe.GetElapsedTime())?.ClosestDistance);
                            closestApproachTimeStr += Utilities.SecondsToString((double)(rocket.FlightPlan.TryFindNextClosestApproach(rocket.Target, Universe.GetElapsedTime())?.GameTime.Seconds() - Universe.GetElapsedTime().Seconds()));
                        }
                        catch
                        {
                            //target and rocket must be in same soi for closest approach
                            closestApproachStr += "N/A";
                            closestApproachTimeStr += "N/A";
                        }
                    }
                    else
                    {
                        velStrTarget += "N/A";
                        targetDistStr += "N/A";
                        closestApproachStr += "N/A";
                        closestApproachTimeStr += "N/A";
                    }
                }

                float3 redColor = new float3(0.7f, 0.1f, 0.1f);
                float3 greenColor = new float3(0.1f, 0.7f, 0.1f);
                float3 grayColor = new float3(0.3f, 0.3f, 0.3f);
                float4 backgroundColor = new float4(0.05f, 0.05f, 0.05f, 1.0f);
                float4 importantTextColor = new float4(0.1f, 1.0f, 0.1f, 1.0f);
                float3 autoBtnColor = AttitudeWindow.State.BurnMode == FlightComputerBurnMode.Auto ? greenColor : redColor;
                float3 deleteBtnColor = bBurn ? redColor : grayColor;
                KittenEva? kitten = rocket as KittenEva;
                float3 evaDirectColor = bKitten && kitten?.ControlMode == KittenControlMode.Direct ? greenColor : grayColor;
                float3 evaViewColor = bKitten && kitten?.ControlMode == KittenControlMode.View ? greenColor : grayColor;

                // NOTE: nothing here reads sizeWin.Y — that would feed the window height
                // back into the content height and guarantee oscillation.
                float2 titleTextSize = titleSizePx;
                float2 evaTitleSize = new float2(evaContentPx, titleTextSize.Y);
                float buttonHeightPx = ScreenReference.UvToPixels(new float2(0f, buttonHeightUv * scale)).Y;
                float evaButtonWidthPx = ScreenReference.UvToPixels(new float2(evaButtonWidthUv * scale, 0f)).X;
                float textScale = 0.3f;
                float btnWidthFraction = 0.31f;
                float textScaleInfo = 0.9f * scale;

                var warpBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: grayColor, activeColor: grayColor * 2.0f,
                    textScale: textScale, disabled: !bBurn);
                var autoBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: autoBtnColor, activeColor: autoBtnColor * 2.0f,
                    textScale: textScale, disabled: false);
                var deleteBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: deleteBtnColor, activeColor: deleteBtnColor * 2.0f,
                    textScale: textScale, disabled: !bBurn);
                var removeTgtBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: redColor, activeColor: redColor * 2.0f,
                    textScale: textScale, disabled: !bTarget);
                var evaDirectBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: evaDirectColor, activeColor: evaDirectColor * 2.0f,
                    textScale: textScale, disabled: false);
                var evaViewBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f), backgroundColor: backgroundColor,
                    idleColor: evaViewColor, activeColor: evaViewColor * 2.0f,
                    textScale: textScale, disabled: false);

                void DrawBurnButtons()
                {
                    // Measure BEFORE offsetting the cursor, otherwise avail shrinks
                    float colWidth = ImGui.GetContentRegionAvail().X;
                    float btnWidth = colWidth * btnWidthFraction;
                    float2 btnSize = new float2(btnWidth, buttonHeightPx);
                    float groupWidth = btnWidth * 3.0f;
                    float offset = (colWidth - groupWidth) * 0.5f;
                    if (offset > 0f) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + offset);

                    if (HudAppearance.Button("WARP", btnSize, warpBtnStyle))
                    {
                        if (bBurn)
                            Utilities.SetFC(rocket, FlightComputerAction.WarpToNextBurn, true);
                    }
                    ImGui.SameLine(0f, 0f);
                    if (HudAppearance.Button("AUTO", btnSize, autoBtnStyle))
                    {
                        if (AttitudeWindow.State.BurnMode == FlightComputerBurnMode.Manual && bBurn)
                        {
                            AttitudeWindow.State.BurnMode = FlightComputerBurnMode.Auto;
                            AttitudeWindow.State.Target = AttitudeWindowTarget.Burn;
                        }
                        else
                        {
                            AttitudeWindow.State.BurnMode = FlightComputerBurnMode.Manual;
                            if (AttitudeWindow.State.Target == AttitudeWindowTarget.Burn)
                                AttitudeWindow.State.Target = AttitudeWindowTarget.None;
                        }
                    }
                    ImGui.SameLine(0f, 0f);
                    if (HudAppearance.Button("DELETE", btnSize, deleteBtnStyle))
                        Utilities.SetFC(rocket, FlightComputerAction.DeleteNextBurn, false);
                }

                // Fixed-size EVA buttons, centered horizontally in BOTH layouts.
                // Horizontal: stacked vertically. Vertical: side by side.
                void DrawEvaButtons()
                {
                    bool stack = !verticalLayout;
                    float gap = ImGui.GetTextLineHeightWithSpacing() - ImGui.GetTextLineHeight();
                    float2 btnSize = new float2(evaButtonWidthPx, buttonHeightPx);
                    float groupW = stack ? btnSize.X : btnSize.X * 2.0f + gap;

                    float regionW = ImGui.GetContentRegionAvail().X;
                    float2 origin = ImGui.GetCursorScreenPos();
                    float x0 = origin.X + Math.Max(0f, (regionW - groupW) * 0.5f);
                    float y0 = origin.Y;

                    ImGui.SetCursorScreenPos(new float2(x0, y0));
                    if (HudAppearance.Button("DIRECT", btnSize, evaDirectBtnStyle))
                    {
                        if (rocket is KittenEva directKitten)
                            directKitten.SetControlMode(KittenControlMode.Direct);
                    }

                    float2 second = stack
                        ? new float2(x0, y0 + btnSize.Y + gap)
                        : new float2(x0 + btnSize.X + gap, y0);
                    ImGui.SetCursorScreenPos(second);
                    if (HudAppearance.Button("VIEW", btnSize, evaViewBtnStyle))
                    {
                        if (rocket is KittenEva viewKitten)
                            viewKitten.SetControlMode(KittenControlMode.View);
                    }
                }

                bool DrawGaugeButtonLeft(string text, float widthMul, in ImGaugeStyle style)
                {
                    float colWidth = ImGui.GetContentRegionAvail().X;
                    float2 btnSize = new float2(colWidth * btnWidthFraction * widthMul, buttonHeightPx);
                    return HudAppearance.Button(text, btnSize, in style);
                }

                // ---- Info blocks (shared by both layouts) ----
                void DrawTargetInfo()
                {
                    DrawCenteredLabel("TARGET", titleTextSize);
                    HudAppearance.Text(velStrTarget);
                    HudAppearance.Text(targetDistStr);
                    if (verticalLayout) ImGui.NewLine();
                    else HudAppearance.Separator();
                    HudAppearance.Text("Closest Approach");
                    HudAppearance.Text(closestApproachStr);
                    HudAppearance.Text(closestApproachTimeStr);
                    if (DrawGaugeButtonLeft("REMOVE TGT", 1.75f, removeTgtBtnStyle))
                        rocket.SetTarget(null);
                }

                void DrawBurnInfo()
                {
                    DrawCenteredLabel("BURN", titleTextSize);
                    HudAppearance.TextColored(importantTextColor, startBurnTimeStr);
                    HudAppearance.TextColored(importantTextColor, burnDurationTimeStr);
                    DrawBurnButtons();
                    HudAppearance.Text(burnDVStr);
                    HudAppearance.Text(timeToBurnStr);
                }

                void DrawOrbitCraftInfo()
                {
                    DrawCenteredLabel("ORBIT", titleTextSize);
                    HudAppearance.TextColored(importantTextColor, velStr);
                    HudAppearance.Text(apoapsisStr);
                    HudAppearance.Text(periapsisStr);
                    DrawCenteredLabel("CRAFT", titleTextSize);
                    HudAppearance.TextColored(importantTextColor, throttleStr);
                    HudAppearance.TextColored(importantTextColor, deltaVStr);
                    HudAppearance.Text(TWRStr);
                }

                void DrawEvaInfo()
                {
                    if (verticalLayout)
                        DrawCenteredLabel("EVA MODE", titleTextSize);
                    else
                    {
                        DrawCenteredLabel("EVA", evaTitleSize);
                        DrawCenteredLabel("MODE", evaTitleSize);
                    }
                    DrawEvaButtons();
                }

                // Stretch weights keep the ratio between the narrow EVA column and the
                // standard blocks while letting ImGui absorb padding/border widths.
                void SetupColumn(bool isEva)
                {
                    ImGui.TableSetupColumn("", ImGuiTableColumnFlags.WidthStretch, isEva ? evaColPx : stdColPx);
                }

                ImGuiTableFlags tableFlags = ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.PadOuterX;

                if (!verticalLayout)
                {
                    // BeginTable/EndTable are a matched push/pop pair — both must go
                    // through HudAppearance.
                    if (HudAppearance.BeginTable("horizontal", blockCount, tableFlags))
                    {
                        // Column setup must precede the first TableNextColumn, in draw order.
                        if (horizontalPivotRight)
                        {
                            if (bKitten) SetupColumn(true);
                            if (bTarget) SetupColumn(false);
                            if (bBurn) SetupColumn(false);
                            SetupColumn(false);
                        }
                        else
                        {
                            SetupColumn(false);
                            if (bBurn) SetupColumn(false);
                            if (bTarget) SetupColumn(false);
                            if (bKitten) SetupColumn(true);
                        }

                        ImGui.PushFont(ImGui.GetFont(), ImGui.GetFontSize() * textScaleInfo);

                        if (horizontalPivotRight)
                        {
                            if (bKitten) { ImGui.TableNextColumn(); DrawEvaInfo(); }
                            if (bTarget) { ImGui.TableNextColumn(); DrawTargetInfo(); ImGui.NewLine(); }
                            if (bBurn) { ImGui.TableNextColumn(); DrawBurnInfo(); }
                            ImGui.TableNextColumn();
                            DrawOrbitCraftInfo();
                        }
                        else
                        {
                            ImGui.TableNextColumn();
                            DrawOrbitCraftInfo();
                            if (bBurn) { ImGui.TableNextColumn(); DrawBurnInfo(); }
                            if (bTarget) { ImGui.TableNextColumn(); DrawTargetInfo(); ImGui.NewLine(); }
                            if (bKitten) { ImGui.TableNextColumn(); DrawEvaInfo(); }
                        }

                        for (int i = 0; i < 5; ++i) ImGui.NewLine();

                        ImGui.PopFont();
                        HudAppearance.EndTable();
                    }
                }
                else
                {
                    if (HudAppearance.BeginTable("vertical", 1, tableFlags))
                    {
                        ImGui.PushFont(ImGui.GetFont(), ImGui.GetFontSize() * textScaleInfo);
                        ImGui.TableNextColumn();

                        if (verticalPivotTop)
                        {
                            DrawOrbitCraftInfo();
                            if (bBurn) { HudAppearance.Separator(); DrawBurnInfo(); }
                            if (bTarget) { HudAppearance.Separator(); DrawTargetInfo(); }
                            if (bKitten) { HudAppearance.Separator(); DrawEvaInfo(); }
                        }
                        else
                        {
                            if (bKitten) { DrawEvaInfo(); HudAppearance.Separator(); }
                            if (bTarget) { DrawTargetInfo(); HudAppearance.Separator(); }
                            if (bBurn) { DrawBurnInfo(); HudAppearance.Separator(); }
                            DrawOrbitCraftInfo();
                        }

                        ImGui.PopFont();
                        HudAppearance.EndTable();

                        // Measure the CONTENT height only: subtract the outline pad, and
                        // use ImGui's floored window origin. Including the pad here would
                        // feed it back into the height and grow the window every frame.
                        float contentTop = ImGui.GetWindowPos().Y + outlinePad;
                        _verticalContentPx = Math.Max(0f, ImGui.GetCursorScreenPos().Y - contentTop);
                    }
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
                Console.WriteLine("info window broken not drawing");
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