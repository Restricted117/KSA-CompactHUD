using Brutal.ImGuiApi;
using Brutal.Numerics;
using KSA;
using System;
using System.Collections.Generic;

namespace CompactHUD
{
    internal static class HudAppearance
    {
        public static bool drawScrews = true;

        // Solid text outline, in whole pixels. 0 = off.
        public static int textOutlineSize = 1;
        public const int MaxOutline = 6;

        public static int ClampOutline(int v) => Math.Clamp(v, 0, MaxOutline);

        /// How far the outline reaches past the text ink, in pixels.
        public static float TextReachPx => ClampOutline(textOutlineSize);

        static readonly float3 PanelRgb = new float3(0.05f, 0.05f, 0.055f);

        static readonly float2 RefCanvasUv = new float2(0.719467f, 0.222222f);
        static readonly float2 ScrewSizeUv = new float2(0.02f, 0.052f) * RefCanvasUv;
        static readonly float2 ScrewInsetUv = new float2(0.011f, 0.03f) * RefCanvasUv;

        // ---- outline offset cache ----
        static int _cachedSize = -1;
        static float2[] _offsets = Array.Empty<float2>();

        static void EnsureOffsets()
        {
            int size = ClampOutline(textOutlineSize);
            if (size == _cachedSize) return;
            _cachedSize = size;

            if (size <= 0)
            {
                _offsets = Array.Empty<float2>();
                return;
            }

            // Inflate by half a pixel so the diagonals are included at small sizes —
            // a bare radius of 1 only covers the 4 cardinal directions, which reads as
            // a cross rather than a halo.
            float rr = size + 0.5f;
            float r2 = rr * rr;
            var list = new List<float2>(160);
            for (int dy = -size; dy <= size; dy++)
                for (int dx = -size; dx <= size; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    if (dx * dx + dy * dy <= r2)
                        list.Add(new float2(dx, dy));
                }
            _offsets = list.ToArray();
        }

        // ---- panel extents tracker ----
        static float2 _min, _max;
        static float2 _winMin, _winMax;
        static bool _active;

        public static void BeginFrame(float2 windowPos, float2 windowSize)
        {
            // Unwind table style left over from an exception mid-table last frame.
            while (_tableStyleDepth > 0)
            {
                PopTableStyle();
                _tableStyleDepth--;
            }

            _winMin = windowPos;
            _winMax = windowPos + windowSize;
            _min = _winMin;
            _max = _winMax;
            _active = true;
            EnsureOffsets();
        }

        static void Track(float2 a, float2 b)
        {
            if (!_active) return;
            _min = new float2(MathF.Min(_min.X, a.X), MathF.Min(_min.Y, a.Y));
            _max = new float2(MathF.Max(_max.X, b.X), MathF.Max(_max.Y, b.Y));
        }

        /// Panel body behind everything, grown to contain every outline, then the
        /// game's own screws. MUST run before ImGauge.EndWindow() flushes them.
        public static void EndFrame()
        {
            if (!_active) return;
            _active = false;

            float pa = HudStyle.Clamp(HudStyle.panelOpacity);
            if (pa <= 0.002f) return;

            float2 min = _min - new float2(1f);
            float2 max = _max + new float2(1f);
            float2 size = max - min;
            if (size.X <= 1f || size.Y <= 1f) return;

            // ImGauge passes fraction = 0.125 * refH / h; the shader treats that as
            // fraction * height * 0.5 -> radius = 0.0625 * refH, constant in pixels.
            float radius = 0.0625f * ScreenReference.UvToPixels(RefCanvasUv).Y;
            radius = MathF.Min(radius, MathF.Min(size.X, size.Y) * 0.5f);

            // GetColorU32 folds in style.Alpha; neutralise it so panel opacity is
            // not multiplied by text opacity.
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, 1f);
            ImGui.GetBackgroundDrawList(ImGui.GetMainViewport())
                 .AddRectFilled(min, max, Col(PanelRgb, 0.94f * pa), radius);
            ImGui.PopStyleVar();

            if (!drawScrews) return;

            float2 s = ScreenReference.UvToPixels(ScrewSizeUv);
            float2 inset = ScreenReference.UvToPixels(ScrewInsetUv);

            // Gauge geometry is scissored to the ImGui window, so keep screws inside it.
            float loX = _winMin.X, hiX = MathF.Max(loX, _winMax.X - s.X);
            float loY = _winMin.Y, hiY = MathF.Max(loY, _winMax.Y - s.Y);
            float x1 = Math.Clamp(min.X + inset.X, loX, hiX);
            float x2 = Math.Clamp(max.X - inset.X - s.X, loX, hiX);
            float y1 = Math.Clamp(min.Y + inset.Y, loY, hiY);
            float y2 = Math.Clamp(max.Y - inset.Y - s.Y, loY, hiY);

            ImGauge.Screw(new float2(x1, y1), s);
            ImGauge.Screw(new float2(x2, y1), s);
            ImGauge.Screw(new float2(x1, y2), s);
            ImGauge.Screw(new float2(x2, y2), s);
        }

        static ImColor8 Col(float3 rgb, float a) =>
            ImGui.GetColorU32(new float4(rgb.X, rgb.Y, rgb.Z, Math.Clamp(a, 0f, 1f)));

        static float4 WithAlpha(float4 c, float a) =>
            new float4(c.X, c.Y, c.Z, Math.Clamp(a, 0f, 1f));

        // ---- outline emission ----
        static void Outline(ImDrawListPtr dl, float2 pos, float2 ink, string text)
        {
            if (_offsets.Length == 0) return;

            // GetColorU32 folds in style.Alpha, which the callers below pin to
            // textOpacity, so the outline fades with the text rather than lingering.
            ImColor8 col = ImGui.GetColorU32(new float4(0f, 0f, 0f, 1f));
            for (int i = 0; i < _offsets.Length; i++)
                dl.AddText(pos + _offsets[i], col, text);

            float r = TextReachPx;
            Track(pos - new float2(r), pos + ink + new float2(r));
        }

        // ---- ImGui text: always draws at TEXT opacity, whatever the ambient is ----
        public static void Text(string text) =>
            TextColored(ImGui.GetStyleColorVec4(ImGuiCol.Text), text);

        public static void TextColored(float4 color, string text)
        {
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, HudStyle.Clamp(HudStyle.textOpacity));

            if (_offsets.Length > 0 && !string.IsNullOrEmpty(text))
            {
                float2 pos = ImGui.GetCursorScreenPos();
                Outline(ImGui.GetWindowDrawList(), pos, ImGui.CalcTextSize(text), text);
            }

            // ImGui.TextColored is printf-style (its native param is `fmt`), so a literal
            // '%' is consumed as a conversion specifier. ImGui.Text maps to
            // TextUnformatted, which renders verbatim — matching AddText in the outline
            // pass, so foreground and outline can no longer disagree.
            ImGui.PushStyleColor(ImGuiCol.Text, color);
            ImGui.Text(text);
            ImGui.PopStyleColor();

            ImGui.PopStyleVar();
        }

        /// Outlined text at an explicit screen position, using the ambient font and
        /// ImGuiCol.Text. Does not advance the layout cursor.
        public static void TextAt(float2 pos, string text)
        {
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, HudStyle.Clamp(HudStyle.textOpacity));
            if (_offsets.Length > 0 && !string.IsNullOrEmpty(text))
                Outline(ImGui.GetWindowDrawList(), pos, ImGui.CalcTextSize(text), text);
            ImGui.Internal.RenderText(pos, text, false);
            ImGui.PopStyleVar();
        }

        /// TreeNode with an outlined label. ImGui draws the arrow and owns the toggle;
        /// the label is drawn by us so it can carry the same outline as everything else.
        public static bool TreeNode(string id, string label, float fontScale)
        {
            ImGui.PushFont(ImGui.GetFont(), ImGui.GetFontSize() * fontScale);

            float2 rowMin = ImGui.GetCursorScreenPos();
            // Empty label -> no native text. SpanAvailWidth keeps the whole row clickable.
            bool open = ImGui.TreeNodeEx((ImString)id,
                ImGuiTreeNodeFlags.SpanAvailWidth, (ImString)"");

            float rowH = ImGui.GetItemRectSize().Y;
            float2 ink = ImGui.CalcTextSize(label);
            float2 pos = new float2(
                rowMin.X + ImGui.GetTreeNodeToLabelSpacing(),
                rowMin.Y + MathF.Max(0f, (rowH - ink.Y) * 0.5f));

            TextAt(pos, label);

            ImGui.PopFont();
            return open;
        }

        // ---- tables: PANEL opacity spans the whole table lifetime ----
        // ImGui can emit border geometry at BeginTable, row transitions, or EndTable
        // depending on version, so scoping only EndTable is not reliable. Cell text
        // re-asserts textOpacity in the wrappers above.
        const int TableStyleColorCount = 7;
        static int _tableStyleDepth;

        static void PushTableStyle()
        {
            float pa = HudStyle.Clamp(HudStyle.panelOpacity);
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, 1f);
            ImGui.PushStyleColor(ImGuiCol.TableBorderStrong,
                WithAlpha(ImGui.GetStyleColorVec4(ImGuiCol.TableBorderStrong), pa));
            ImGui.PushStyleColor(ImGuiCol.TableBorderLight,
                WithAlpha(ImGui.GetStyleColorVec4(ImGuiCol.TableBorderLight), pa));
            ImGui.PushStyleColor(ImGuiCol.TableRowBg,
                WithAlpha(ImGui.GetStyleColorVec4(ImGuiCol.TableRowBg), pa));
            ImGui.PushStyleColor(ImGuiCol.TableRowBgAlt,
                WithAlpha(ImGui.GetStyleColorVec4(ImGuiCol.TableRowBgAlt), pa));
            ImGui.PushStyleColor(ImGuiCol.Separator,
                WithAlpha(ImGui.GetStyleColorVec4(ImGuiCol.Separator), pa));
            ImGui.PushStyleColor(ImGuiCol.SeparatorHovered,
                WithAlpha(ImGui.GetStyleColorVec4(ImGuiCol.SeparatorHovered), pa));
            ImGui.PushStyleColor(ImGuiCol.SeparatorActive,
                WithAlpha(ImGui.GetStyleColorVec4(ImGuiCol.SeparatorActive), pa));
        }

        static void PopTableStyle()
        {
            ImGui.PopStyleColor(TableStyleColorCount);
            ImGui.PopStyleVar();
        }

        public static bool BeginTable(string id, int columns,
            ImGuiTableFlags flags = ImGuiTableFlags.None)
        {
            PushTableStyle();
            bool ok = ImGui.BeginTable(id, columns, flags);
            if (!ok)
            {
                // No EndTable call is legal when BeginTable returns false.
                PopTableStyle();
                return false;
            }
            _tableStyleDepth++;
            return true;
        }

        public static void EndTable()
        {
            // Guarded: a raw ImGui.BeginTable paired with this must NOT over-pop.
            if (_tableStyleDepth > 0)
            {
                PopTableStyle();
                _tableStyleDepth--;
            }
            ImGui.EndTable();
        }

        /// Horizontal rule at panel opacity. Idempotent inside the table scope.
        public static void Separator()
        {
            float pa = HudStyle.Clamp(HudStyle.panelOpacity);
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, 1f);
            ImGui.PushStyleColor(ImGuiCol.Separator,
                WithAlpha(ImGui.GetStyleColorVec4(ImGuiCol.Separator), pa));
            ImGui.Separator();
            ImGui.PopStyleColor();
            ImGui.PopStyleVar();
        }

        // ---- gauge titles ----
        public static void Label(string text, float2 size) =>
            Label(text, size, ImGaugeStyle.Default);

        public static void Label(string text, float2 size, in ImGaugeStyle style)
        {
            GaugeOutline(text, ImGui.GetCursorScreenPos(), size, style.TextScale);
            ImGauge.Label(text, size, in style);
        }

        // ---- gauge buttons ----
        public static bool Button(string text, float2 size, in ImGaugeStyle style)
        {
            GaugeOutline(text, ImGui.GetCursorScreenPos(), size, style.TextScale);
            return ImGauge.Button(text, size, in style);
        }

        /// Replicates GaugeCanvas.DrawFittedText's fit + centring so the outline lands
        /// exactly under the gauge glyph run. ImGauge always passes verticalOffset 0.
        static void GaugeOutline(string text, float2 rectMin, float2 rectSize, float textScale)
        {
            if (_offsets.Length == 0) return;
            // Single chars go through TryDrawGlyphPrimitive (+ - .), not AddText.
            if (text.Length < 2 || rectSize.X <= 0f || rectSize.Y <= 0f) return;

            float fs = MathF.Max(1f, MathF.Round(rectSize.Y * textScale / ConsoleStyle.GaugeFontInkRatio));
            ConsoleStyle.PushGaugeFont(fs);
            float2 ink = ImGui.CalcTextSize(text);
            if (ink.X > rectSize.X && ink.X > 0f)
            {
                ConsoleStyle.PopFont();
                fs = MathF.Max(1f, MathF.Floor(fs * rectSize.X / ink.X));
                ConsoleStyle.PushGaugeFont(fs);
                ink = ImGui.CalcTextSize(text);
            }
            ConsoleStyle.GetGaugeInkExtents(fs, out float inkTop, out float inkHeight);

            float2 pos = new float2(
                MathF.Round(rectMin.X + (rectSize.X - ink.X) * 0.5f),
                MathF.Round(rectMin.Y + (rectSize.Y - inkHeight) * 0.5f - inkTop));

            // Pin text opacity so glyph outlines don't inherit the table's panel alpha.
            ImGui.PushStyleVar(ImGuiStyleVar.Alpha, HudStyle.Clamp(HudStyle.textOpacity));
            Outline(ImGui.GetWindowDrawList(), pos, ink, text);
            ImGui.PopStyleVar();

            ConsoleStyle.PopFont();
        }
    }
}