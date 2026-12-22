namespace StationeryPack.Core
{
    /// <summary>
    /// Computes pixel-aligned notebook paper geometry so horizontal ruled lines match the exact
    /// measured multi-line pitch and glyph baseline of the active font at any screen resolution.
    /// </summary>
    public readonly struct RuledPaperLayout
    {
        /// <summary>Number of lines in the font-height measurement sample used to eliminate integer rounding drift.</summary>
        public const int SampleLineCount = 21;

        /// <summary>Fraction of single-line glyph height where the horizontal ruled baseline sits beneath letters.</summary>
        public const float BaselineRatio = 0.88f;

        public RuledPaperLayout(
            float marginLineOffsetX,
            float textLeftOffset,
            float textTopOffset,
            float textWidth,
            float textHeight,
            float linePitch,
            float baselineOffset,
            int visibleLineCount)
        {
            MarginLineOffsetX = marginLineOffsetX;
            TextLeftOffset = textLeftOffset;
            TextTopOffset = textTopOffset;
            TextWidth = textWidth;
            TextHeight = textHeight;
            LinePitch = linePitch;
            BaselineOffset = baselineOffset;
            VisibleLineCount = visibleLineCount;
        }

        public float MarginLineOffsetX { get; }
        public float TextLeftOffset { get; }
        public float TextTopOffset { get; }
        public float TextWidth { get; }
        public float TextHeight { get; }
        public float LinePitch { get; }
        public float BaselineOffset { get; }
        public int VisibleLineCount { get; }

        /// <summary>
        /// Computes exact per-line vertical advance from a single-line height and a multi-line sample height.
        /// </summary>
        public static float ComputeExactLinePitch(
            float singleLineHeight,
            float multiLineHeight,
            int sampleLineCount,
            float fallbackFontSize)
        {
            float fallback = MathF.Max(14f, fallbackFontSize * 1.22f);
            if (sampleLineCount > 1 && singleLineHeight > 1f && multiLineHeight > singleLineHeight)
            {
                float pitch = (multiLineHeight - singleLineHeight) / (sampleLineCount - 1);
                if (pitch >= 10f && pitch <= 96f)
                {
                    return pitch;
                }
            }

            return singleLineHeight >= 10f ? singleLineHeight : fallback;
        }

        /// <summary>
        /// Builds the complete paper grid and text-area layout for a page rect of the given size.
        /// </summary>
        public static RuledPaperLayout Compute(
            float pageWidth,
            float pageHeight,
            float singleLineHeight,
            float linePitch)
        {
            float safePitch = Math.Clamp(linePitch, 12f, 96f);
            float safeSingle = singleLineHeight >= 10f ? singleLineHeight : safePitch;

            float marginX = MathF.Round(Math.Clamp(pageWidth * 0.085f, 44f, 76f));
            float textLeft = marginX + 14f;
            float textWidth = MathF.Max(60f, pageWidth - textLeft - 18f);

            float textTop = MathF.Round(MathF.Max(22f, safePitch * 0.9f));
            const float bottomMargin = 16f;
            float usableHeight = MathF.Max(safePitch, pageHeight - textTop - bottomMargin);

            int visibleLines = Math.Max(1, (int)MathF.Floor(usableHeight / safePitch));
            float baselineOffset = safeSingle * BaselineRatio;
            float textHeight = MathF.Min(
                usableHeight,
                visibleLines * safePitch + MathF.Max(0f, safeSingle - safePitch) + 2f);

            return new RuledPaperLayout(
                marginX,
                textLeft,
                textTop,
                textWidth,
                textHeight,
                safePitch,
                baselineOffset,
                visibleLines);
        }

        /// <summary>
        /// Returns the local Y coordinate (from the top edge of the page rect) for the ruled line
        /// directly beneath zero-based text line <paramref name="lineIndex"/>.
        /// </summary>
        public float GetRuleOffsetY(int lineIndex) =>
            MathF.Round(TextTopOffset + BaselineOffset + lineIndex * LinePitch);
    }
}
