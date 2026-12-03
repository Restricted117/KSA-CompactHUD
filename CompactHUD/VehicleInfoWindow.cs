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
        private static float _verticalHeightPx = 0f;   // last APPLIED height, for the dead-band

        // EVA column width as a fraction of the window's BASE width (0.25 * 2.85).
        // A standard block is 1/3 (~0.333) of base width.
        public static float evaColumnWidthFraction = 0.15f;
        // Horizontal padding inside the EVA column (UV, scaled).
        public static float evaColumnPaddingUv = 0.02f;
        // EVA buttons are a FIXED size (UV, scaled). Keep this under
        // (0.25 * 2.85 * evaColumnWidthFraction - evaColumnPaddingUv) so they fit the column.
        public static float evaButtonWidthUv = 0.08f;

        static public void SetWinPos(float2 winPos)
        {
            _offsetUv = winPos;
        }

        static public void ResetWinPos()
        {
            _offsetUv = new float2(0.5f, 0.5f);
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
            bool bKitten = rocket is KittenEva;

            // ORBIT/CRAFT is always shown; TARGET/BURN/EVA are conditional.
            int blockCount = 1;
            if (bTarget) blockCount++;
            if (bBurn) blockCount++;
            if (bKitten) blockCount++;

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
                // Content is measured in real pixels and ALREADY includes the scale
                // (font, labels and buttons are scaled), so don't scale it again.
                float padPx = ScreenReference.UvToPixels(new float2(0f, verticalPaddingUv * scale)).Y;
                float minPx = ScreenReference.UvToPixels(new float2(0f, verticalMinHeightUv * scale)).Y;

                float targetPx = Math.Max(minPx, _verticalContentPx + padPx);
                // Quantize to whole pixels: ImGui floors the window size anyway, and the
                // UV<->px round trip must not be able to dither by a fraction of a pixel.
                targetPx = MathF.Ceiling(targetPx);
                // Dead-band: a measure->apply feedback loop can sustain ±1px oscillation.
                // Ignore changes small enough to be that, so it settles.
                if (_verticalHeightPx <= 0f || Math.Abs(targetPx - _verticalHeightPx) > 2f)
                    _verticalHeightPx = targetPx;

                float heightUv = ScreenReference.PixelsToUv(new float2(0f, _verticalHeightPx)).Y;
                winSizeUV = new float2(0.25f * scale, heightUv);
            }
            else
            {
                // Standard blocks get a third of the base width; EVA gets its own fraction.
                int stdBlocks = blockCount - (bKitten ? 1 : 0);
                float totalPx = stdColPx * stdBlocks + (bKitten ? evaColPx : 0f);
                float widthUv = ScreenReference.PixelsToUv(new float2(totalPx, 0f)).X;
                winSizeUV = new float2(widthUv, 0.2f * scale);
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
                KittenEva? kitten = rocket as KittenEva;
                float3 evaDirectColor = bKitten && kitten?.ControlMode == KittenControlMode.Direct ? greenColor : grayColor;
                float3 evaViewColor = bKitten && kitten?.ControlMode == KittenControlMode.View ? greenColor : grayColor;

                // Titles and button height scale with the window; burn button WIDTHS are
                // derived from the live column width, EVA button width is fixed.
                // NOTE: nothing here reads sizeWin.Y — that would feed the window height
                // back into the content height and guarantee oscillation.
                float2 titleTextSize = titleSizePx;
                float2 evaTitleSize = new float2(evaContentPx, titleTextSize.Y);
                float buttonHeightPx = ScreenReference.UvToPixels(new float2(0f, buttonHeightUv * scale)).Y;
                float evaButtonWidthPx = ScreenReference.UvToPixels(new float2(evaButtonWidthUv * scale, 0f)).X;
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
                var evaDirectBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f),
                    backgroundColor: backgroundColor,
                    idleColor: evaDirectColor,
                    activeColor: evaDirectColor * 2.0f,
                    textScale: textScale,
                    disabled: false);
                var evaViewBtnStyle = new ImGaugeStyle(
                    textColor: new float3(1f, 1f, 1f),
                    backgroundColor: backgroundColor,
                    idleColor: evaViewColor,
                    activeColor: evaViewColor * 2.0f,
                    textScale: textScale,
                    disabled: false);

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

                // Fixed-size EVA buttons, centered horizontally in BOTH layouts.
                // Horizontal layout: stacked vertically, no vertical centering.
                // Vertical layout:   side by side, no vertical centering.
                // Nothing here reads the available HEIGHT, which keeps the vertical
                // content measurement independent of the window height.
                void DrawEvaButtons()
                {
                    bool stack = !verticalLayout;

                    // ItemSpacing.Y without touching the style struct
                    float gap = ImGui.GetTextLineHeightWithSpacing() - ImGui.GetTextLineHeight();

                    float2 btnSize = new float2(evaButtonWidthPx, buttonHeightPx);
                    float groupW = stack ? btnSize.X : btnSize.X * 2.0f + gap;

                    // Measure BEFORE moving the cursor
                    float regionW = ImGui.GetContentRegionAvail().X;
                    float2 origin = ImGui.GetCursorScreenPos();

                    float x0 = origin.X + Math.Max(0f, (regionW - groupW) * 0.5f);
                    float y0 = origin.Y;

                    ImGui.SetCursorScreenPos(new float2(x0, y0));
                    if (ImGauge.Button("DIRECT", btnSize, evaDirectBtnStyle))
                    {
                        if (rocket is KittenEva directKitten)
                            directKitten.SetControlMode(KittenControlMode.Direct);
                    }

                    float2 second = stack
                        ? new float2(x0, y0 + btnSize.Y + gap)
                        : new float2(x0 + btnSize.X + gap, y0);
                    ImGui.SetCursorScreenPos(second);
                    if (ImGauge.Button("VIEW", btnSize, evaViewBtnStyle))
                    {
                        if (rocket is KittenEva viewKitten)
                            viewKitten.SetControlMode(KittenControlMode.View);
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

                void DrawEvaInfo()
                {
                    if (verticalLayout)
                    {
                        // One full-width title, same box as the other vertical section titles
                        DrawCenteredLabel("EVA MODE", titleTextSize);
                    }
                    else
                    {
                        // Narrow column: two stacked labels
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
                    if (ImGui.BeginTable("horizontal", blockCount, tableFlags))
                    {
                        // Column setup must happen before the first TableNextColumn,
                        // and in the same order the blocks are drawn.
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
                            // Right edge pinned: ORBIT/CRAFT rightmost so it never moves.
                            if (bKitten)
                            {
                                ImGui.TableNextColumn();
                                DrawEvaInfo();
                            }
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
                            if (bKitten)
                            {
                                ImGui.TableNextColumn();
                                DrawEvaInfo();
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
                            if (bKitten)
                            {
                                ImGui.Separator();
                                DrawEvaInfo();
                            }
                        }
                        else
                        {
                            // Bottom edge pinned: ORBIT/CRAFT on bottom so it never moves.
                            if (bKitten)
                            {
                                DrawEvaInfo();
                                ImGui.Separator();
                            }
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

                        // Measure against ImGui's ACTUAL (floored) window origin, not the
                        // requested posWin: mixing the two injects frac(posWin.Y) into the
                        // measurement, which the position clamp then feeds back into the height.
                        _verticalContentPx = Math.Max(0f, ImGui.GetCursorScreenPos().Y - ImGui.GetWindowPos().Y);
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