namespace StationeryPack.Core
{
    /// <summary>
    /// Computes single-row toolbar item layout with an adaptive right-aligned overflow dropdown trigger
    /// that never wraps to a second row and never gets squished below its compact minimum width.
    /// </summary>
    public readonly struct ToolbarOverflowLayout
    {
        public ToolbarOverflowLayout(
            int visibleCount,
            bool hasOverflow,
            bool useCompactOverflowLabel,
            float overflowButtonWidth)
        {
            VisibleCount = visibleCount;
            HasOverflow = hasOverflow;
            UseCompactOverflowLabel = useCompactOverflowLabel;
            OverflowButtonWidth = overflowButtonWidth;
        }

        /// <summary>Number of leading items rendered directly in the single toolbar row.</summary>
        public int VisibleCount { get; }

        /// <summary>True when one or more items do not fit and must appear in the overflow dropdown.</summary>
        public bool HasOverflow { get; }

        /// <summary>True when remaining width is below the full label threshold so the trigger shows <c>...</c>.</summary>
        public bool UseCompactOverflowLabel { get; }

        /// <summary>Final guaranteed width allocated to the overflow dropdown button (0 when no overflow).</summary>
        public float OverflowButtonWidth { get; }

        /// <summary>
        /// Splits <paramref name="itemWidths"/> into inline items plus an optional adaptive overflow trigger.
        /// </summary>
        public static ToolbarOverflowLayout Compute(
            IReadOnlyList<float> itemWidths,
            float availableWidth,
            float gap,
            float fullOverflowButtonWidth,
            float compactOverflowButtonWidth)
        {
            if (itemWidths == null || itemWidths.Count == 0)
            {
                return new ToolbarOverflowLayout(0, hasOverflow: false, useCompactOverflowLabel: false, overflowButtonWidth: 0f);
            }

            float safeGap = MathF.Max(0f, gap);
            float safeCompact = MathF.Max(28f, compactOverflowButtonWidth);
            float safeFull = MathF.Max(safeCompact, fullOverflowButtonWidth);

            // First check if every item fits directly in a single row without any overflow button
            float totalAll = 0f;
            for (int i = 0; i < itemWidths.Count; i++)
            {
                if (i > 0)
                {
                    totalAll += safeGap;
                }
                totalAll += MathF.Max(0f, itemWidths[i]);
            }

            if (totalAll <= availableWidth + 0.5f)
            {
                return new ToolbarOverflowLayout(
                    itemWidths.Count,
                    hasOverflow: false,
                    useCompactOverflowLabel: false,
                    overflowButtonWidth: 0f);
            }

            // Overflow required: greedily keep leading items while reserving at least compact width for the dropdown button
            int visible = 0;
            float usedWidth = 0f;
            for (int i = 0; i < itemWidths.Count; i++)
            {
                float w = MathF.Max(0f, itemWidths[i]);
                float candidateUsed = visible == 0 ? w : usedWidth + safeGap + w;
                float requiredWithCompactOverflow = candidateUsed + safeGap + safeCompact;

                if (requiredWithCompactOverflow <= availableWidth + 0.5f)
                {
                    usedWidth = candidateUsed;
                    visible++;
                }
                else
                {
                    break;
                }
            }

            float remaining = visible == 0
                ? availableWidth
                : MathF.Max(safeCompact, availableWidth - usedWidth - safeGap);

            bool useCompact = remaining < safeFull;
            float triggerWidth = useCompact
                ? MathF.Min(remaining, MathF.Max(safeCompact, 48f))
                : safeFull;

            return new ToolbarOverflowLayout(
                visibleCount: visible,
                hasOverflow: true,
                useCompactOverflowLabel: useCompact,
                overflowButtonWidth: MathF.Max(safeCompact, triggerWidth));
        }
    }
}
