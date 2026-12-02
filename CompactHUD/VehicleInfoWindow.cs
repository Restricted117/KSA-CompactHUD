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

        // ---- Master scale ----------------------------------------------------
        // Uniformly scales the window rect, title labels, buttons and text.
        // 1.0 = default, 0.75 = 25% smaller, 1.5 = 50% bigger.
        // The pinned edge (horizontalPivotRight / verticalPivotTop) stays put.
        public static float windowScale = 1.0f;
        // ---------------------------------------------------------------------

        // Horizontal: true  -> right edge pinned, ORBIT/CRAFT on the RIGHT, extras grow LEFT
        //             false -> left edge pinned,  ORBIT/CRAFT on the LEFT,  extras grow RIGHT
        public static bool horizontalPivotRight = true;

        // Vertical:   true  -> top edge pinned,    ORBIT/CRAFT on TOP,    extras grow DOWNWARD
        //             false -> bottom edge pinned, ORBIT/CRAFT on BOTTOM, extras grow UPWARD
        public static bool verticalPivotTop = true;

        // Button height as a fraction of screen height (before windowScale).
        public static float buttonHeightUv = 0.035f;

        // Title label size, shared by BOTH layouts (before windowScale).
        public static float2 titleTextSizeUv = new float2(0.2375f, 0.02f);

        // Vertical auto-fit: extra space below the measured content, and a floor.
        public static float verticalPaddingUv = 0.02f;
        public static float verticalMinHeightUv = 0.10f;

        // Measured content height from the last drawn vertical frame, in pixels.
        private static float _verticalContentPx = 0f;

        static public void SetWinPos(float2 winPos)
        {
            _offsetUv = winPos;
        }

        static public void DrawWindow()
        {
            if (Program.IsEditorOpen || !Program.IsControlledVehicleActive || Program.ControlledVehicle == null)
                return;
            if (hidden)
                return;

            float scale = Math.Max(0.05f, windowScale);

            var rocket = Program.ControlledVehicle;

            bool bTarget = rocket.Target != null;
            bool bBurn = rocket.FlightComputer.Burn != null;

            // ORBIT/CRAFT is always shown; TARGET/BURN are conditional.
            int blockCount = 1;
            if (bTarget) blockCount++;
            if (bBurn) blockCount++;

            float2 winSizeUV;
            if (verticalLayout)
            {
                // Content is measured in real pixels and ALREADY includes the scale
                // (font, labels and buttons are scaled), so don't scale it again.
                float padPx = ScreenReference.UvToPixels(new float2(0f, verticalPaddingUv * scale)).Y;
                float minPx = ScreenReference.UvToPixels(new float2(0f, verticalMinHeightUv * scale)).Y;
                float heightPx = Math.Max(minPx, _verticalContentPx + padPx);
                float heightUv = ScreenReference.PixelsToUv(new float2(0f, heightPx)).Y;
                winSizeUV = new float2(0.25f * scale, heightUv);
            }
            else
            {
                float baseWidth = 0.25f * 2.85f;
                winSizeUV = new float2((baseWidth / 3.0f) * blockCount * scale, 0.2f * scale);
            }

            // AnchorUv is relative to the SCREEN and must stay (0,0).
            // PivotUv selects which window edge is placed on _offsetUv.
            float2 anchorUv = new float2(0f, 0f);
            float2 pivotUv = new float2(
                (!verticalLayout && horizontalPivotRight) ? 1f : 0f,
                (verticalLayout && !verticalPivotTop) ? 1f : 0f);

            // Keep the window on-screen by clamping the real PIXEL rect (not UV),
            // then convert back to the offset for the active pivot.
            float2 sizePx = ScreenReference.UvToPixels(winSizeUV);
            float2 screenPx = float2.Unpack(Program.GetWindow().Size);
            float2 posPx = ScreenReference.UvToPixels(_offsetUv) - pivotUv * sizePx;

            posPx.X = Math.Clamp(posPx.X, 0f, Math.Max(0f, screenPx.X - sizePx.X));
            posPx.Y = Math.Clamp(posPx.Y, 0f, Math.Max(0f, screenPx.Y - sizePx.Y));

            _offsetUv = ScreenReference.PixelsToUv(posPx + pivotUv * sizePx);

            var window = new ImGaugeWindow(
                "InfoWindow", "InfoWindow",
                anchorUv,
                pivotUv,
                _offsetUv,
                winSizeUV);

            ImGui.SetNextWindowScroll(new float2(0.0f, 0.0f));
            ImGauge.BeginWindow(in window, out float2 posWin, out float2 sizeWin);
            try
            {
                ImGui.SetCursorScreenPos(posWin);
                ImGauge.DrawDressedBox(posWin, sizeWin);

                void DrawCenteredLabel(string text, float2 size)
                {
                    float avail = ImGui.GetContentRegionAvail().X;
                    float offset = (avail - size.X) * 0.5f;
                    if (offset > 0) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + offset);
                    ImGauge.Label(text, size);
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
                        double twrMax = thrust / (mass * g0);
                        TWRStr += twrMax.ToString("0.00");
                    }
                    catch
                    {
                        double thrust = rocket.FlightComputer.ActiveEnginePerformanceMax.Thrust;
                        double mass = rocket.TotalMass;
                        double twrMax = thrust / (mass * 9.8);
                        TWRStr += twrMax.ToString("0.00");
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
                    throttleStr += rocket.GetManualThrottle().ToString("P", CultureInfo.InvariantCulture) + " %";
                    rcsMode = rocket.FlightComputer.RCSMode == FlightComputerRCSMode.Enabled ? true : false;
                    rcsRateMode = rocket.FlightComputer.AttitudeMode == FlightComputerAttitudeMode.Auto ? true : false;

                    if (AttitudeWindow.State.Frame == VehicleReferenceFrame.EnuBody)
                    {
                        double vel = rocket.GetSurfaceVelocityCci().Length();
                        velStr = "SURF " + velStr + Utilities.MetersToString(vel, true);
                    }
                    else
                    {
                        double vel = rocket.GetVelocityOrb().Length();
                        velStr = "ORBIT " + velStr + Utilities.MetersToString(vel, true);
                    }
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

                bool trackingNone = rocket.FlightComputer.AttitudeTrackTarget == FlightComputerAttitudeTrackTarget.None;
                float3 redColor = new float3(0.7f, 0.1f, 0.1f);
                float3 greenColor = new float3(0.1f, 0.7f, 0.1f);
                float3 blueColor = new float3(0.1f, 0.1f, 0.7f);
                float3 grayColor = new float3(0.3f, 0.3f, 0.3f);
                float4 backgroundColor = new float4(0.05f, 0.05f, 0.05f, 1.0f);
                float4 importantTextColor = new float4(0.1f, 1.0f, 0.1f, 1.0f);
                float3 autoBtnColor = AttitudeWindow.State.BurnMode == FlightComputerBurnMode.Auto ? greenColor : redColor;
                float3 deleteBtnColor = bBurn ? redColor : grayColor;

                // Titles and button height scale with the window; button WIDTHS are
                // derived from the live column width so they follow automatically.
                float2 titleTextSize = ScreenReference.UvToPixels(titleTextSizeUv * scale);
                float buttonHeightPx = ScreenReference.UvToPixels(new float2(0f, buttonHeightUv * scale)).Y;
                float textScale = 0.3f;
                float btnWidthFraction = 0.31f;

                // Body text scales with the window too
                float textScaleInfo = 0.9f * scale;

                var warpBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f),
                    backgroundColor: backgroundColor,
                    idleColor: grayColor,
                    activeColor: grayColor * 2.0f,
                    textScale: textScale,
                    disabled: !bBurn);
                var autoBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f),
                    backgroundColor: backgroundColor,
                    idleColor: autoBtnColor,
                    activeColor: autoBtnColor * 2.0f,
                    textScale: textScale,
                    disabled: false);
                var deleteBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f),
                    backgroundColor: backgroundColor,
                    idleColor: deleteBtnColor,
                    activeColor: deleteBtnColor * 2.0f,
                    textScale: textScale,
                    disabled: !bBurn);
                var removeTgtBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f),
                    backgroundColor: backgroundColor,
                    idleColor: redColor,
                    activeColor: redColor * 2.0f,
                    textScale: textScale,
                    disabled: !bTarget);

                void DrawBurnButtons()
                {
                    // Measure BEFORE offsetting the cursor, otherwise avail shrinks
                    float colWidth = ImGui.GetContentRegionAvail().X;
                    float btnWidth = colWidth * btnWidthFraction;
                    float2 btnSize = new float2(btnWidth, buttonHeightPx);

                    float groupWidth = btnWidth * 3.0f;
                    float offset = (colWidth - groupWidth) * 0.5f;
                    if (offset > 0f) ImGui.SetCursorPosX(ImGui.GetCursorPosX() + offset);

                    if (ImGauge.Button("WARP", btnSize, warpBtnStyle))
                    {
                        if (bBurn)
                            Utilities.SetFC(rocket, FlightComputerAction.WarpToNextBurn, true);
                    }
                    ImGui.SameLine(0f, 0f);
                    if (ImGauge.Button("AUTO", btnSize, autoBtnStyle))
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
                    if (ImGauge.Button("DELETE", btnSize, deleteBtnStyle))
                    {
                        Utilities.SetFC(rocket, FlightComputerAction.DeleteNextBurn, false);
                    }
                }

                // Flush-left gauge button, widthMul multiplies the burn-button width.
                bool DrawGaugeButtonLeft(string text, float widthMul, in ImGaugeStyle style)
                {
                    float colWidth = ImGui.GetContentRegionAvail().X;
                    float2 btnSize = new float2(colWidth * btnWidthFraction * widthMul, buttonHeightPx);
                    return ImGauge.Button(text, btnSize, in style);
                }

                // ---- Info blocks (shared by both layouts) ----

                void DrawTargetInfo()
                {
                    DrawCenteredLabel("TARGET", titleTextSize);
                    ImGui.Text(velStrTarget);
                    ImGui.Text(targetDistStr);

                    // Horizontal gets a rule under Distance, vertical just a blank line
                    if (verticalLayout)
                        ImGui.NewLine();
                    else
                        ImGui.Separator();

                    ImGui.Text("Closest Approach");
                    ImGui.Text(closestApproachStr);
                    ImGui.Text(closestApproachTimeStr);
                    if (DrawGaugeButtonLeft("REMOVE TGT", 1.75f, removeTgtBtnStyle))
                    {
                        rocket.SetTarget(null);
                    }
                }

                void DrawBurnInfo()
                {
                    DrawCenteredLabel("BURN", titleTextSize);
                    ImGui.TextColored(importantTextColor, startBurnTimeStr);
                    ImGui.TextColored(importantTextColor, burnDurationTimeStr);
                    DrawBurnButtons();
                    ImGui.Text(burnDVStr);
                    ImGui.Text(timeToBurnStr);
                }

                void DrawOrbitCraftInfo()
                {
                    DrawCenteredLabel("ORBIT", titleTextSize);
                    ImGui.TextColored(importantTextColor, velStr);
                    ImGui.Text(apoapsisStr);
                    ImGui.Text(periapsisStr);
                    DrawCenteredLabel("CRAFT", titleTextSize);
                    ImGui.TextColored(importantTextColor, throttleStr);
                    ImGui.TextColored(importantTextColor, deltaVStr);
                    ImGui.Text(TWRStr);
                }

                ImGuiTableFlags tableFlags = ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.PadOuterX;

                if (!verticalLayout)
                {
                    if (ImGui.BeginTable("horizontal", blockCount, tableFlags))
                    {
                        ImGui.PushFont(ImGui.GetFont(), ImGui.GetFontSize() * textScaleInfo);

                        if (horizontalPivotRight)
                        {
                            // Right edge pinned: ORBIT/CRAFT rightmost so it never moves.
                            // BURN stays in the middle, TARGET at the far end.
                            if (bTarget)
                            {
                                ImGui.TableNextColumn();
                                DrawTargetInfo();
                                ImGui.NewLine();
                            }
                            if (bBurn)
                            {
                                ImGui.TableNextColumn();
                                DrawBurnInfo();
                            }
                            ImGui.TableNextColumn();
                            DrawOrbitCraftInfo();
                        }
                        else
                        {
                            // Left edge pinned: ORBIT/CRAFT leftmost so it never moves.
                            // BURN stays in the middle, TARGET at the far end.
                            ImGui.TableNextColumn();
                            DrawOrbitCraftInfo();
                            if (bBurn)
                            {
                                ImGui.TableNextColumn();
                                DrawBurnInfo();
                            }
                            if (bTarget)
                            {
                                ImGui.TableNextColumn();
                                DrawTargetInfo();
                                ImGui.NewLine();
                            }
                        }

                        for (int i = 0; i < 5; ++i)
                        {
                            ImGui.NewLine();
                        }

                        ImGui.PopFont();
                        ImGui.EndTable();
                    }
                }
                else
                {
                    if (ImGui.BeginTable("vertical", 1, tableFlags))
                    {
                        ImGui.PushFont(ImGui.GetFont(), ImGui.GetFontSize() * textScaleInfo);

                        ImGui.TableNextColumn();

                        if (verticalPivotTop)
                        {
                            // Top edge pinned: ORBIT/CRAFT on top so it never moves.
                            // BURN stays in the middle, TARGET at the far end.
                            DrawOrbitCraftInfo();
                            if (bBurn)
                            {
                                ImGui.Separator();
                                DrawBurnInfo();
                            }
                            if (bTarget)
                            {
                                ImGui.Separator();
                                DrawTargetInfo();
                            }
                        }
                        else
                        {
                            // Bottom edge pinned: ORBIT/CRAFT on bottom so it never moves.
                            // BURN stays in the middle, TARGET at the far end.
                            if (bTarget)
                            {
                                DrawTargetInfo();
                                ImGui.Separator();
                            }
                            if (bBurn)
                            {
                                DrawBurnInfo();
                                ImGui.Separator();
                            }
                            DrawOrbitCraftInfo();
                        }

                        ImGui.PopFont();
                        ImGui.EndTable();

                        // Real content height in pixels (already includes windowScale).
                        _verticalContentPx = Math.Max(0f, ImGui.GetCursorScreenPos().Y - posWin.Y);
                    }
                }

                ImGui.SetCursorScreenPos(posWin);
                ImGui.InvisibleButton("##drag"u8, sizeWin);
                if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left))
                {
                    float2 deltaUv = ScreenReference.PixelsToUv(ImGui.GetIO().MouseDelta);
                    _offsetUv += deltaUv;
                }
            }
            catch (Exception)
            {
                Console.WriteLine("info window broken not drawing");
            }
            finally
            {
                ImGauge.EndWindow();
            }
        }
    }
}