namespace StationeryPack.Core
{
    /// <summary>
    /// Describes the zero-based page indices currently displayed in single-page or two-page spread view.
    /// </summary>
    public readonly record struct SpreadVisiblePages(
        int LeftPageIndex,
        int RightPageIndex,
        int ActivePageIndex,
        bool IsSpreadMode)
    {
        public bool HasLeftPage => LeftPageIndex >= 0;

        public bool HasRightPage => RightPageIndex >= 0;

        public bool CanTurnPrevious => IsSpreadMode ? LeftPageIndex > 0 : ActivePageIndex > 0;

        public bool CanTurnNext(int pageCount) =>
            pageCount > 0 && (IsSpreadMode ? LeftPageIndex + 2 < pageCount : ActivePageIndex + 1 < pageCount);
    }

    /// <summary>
    /// Responsive outer frame dimensions and binding spine/seam width for the notebook overlay.
    /// </summary>
    public readonly record struct NotebookWindowMetrics(
        float OuterWidth,
        float OuterHeight,
        float SpineWidth);

    /// <summary>
    /// Pure geometry and pagination calculations for Single Page (~800 px sheet) and
    /// Two-Page Spread notebook modes.
    /// </summary>
    public static class NotebookSpreadLayout
    {
        /// <summary>Target outer frame width in Single Page mode (~784 px paper sheet).</summary>
        public const float SingleModeMaxOuterWidth = 840f;

        /// <summary>Minimum outer frame width in Single Page mode on smaller screens.</summary>
        public const float SingleModeMinOuterWidth = 680f;

        /// <summary>Target outer frame width in Two-Page Spread mode (~780 px per sheet).</summary>
        public const float SpreadModeMaxOuterWidth = 1620f;

        /// <summary>Minimum outer frame width in Two-Page Spread mode on smaller screens.</summary>
        public const float SpreadModeMinOuterWidth = 920f;

        /// <summary>Left binding spine strip width in Single Page mode.</summary>
        public const float SingleSpineWidth = 22f;

        /// <summary>Central fold/stitching seam width between Left and Right sheets in Spread mode.</summary>
        public const float SpreadCenterSeamWidth = 28f;

        /// <summary>
        /// Computes responsive overlay frame width, height, and spine/seam thickness so a single page
        /// stays around ~800 px wide and two-page spreads fit both sheets cleanly side by side.
        /// </summary>
        public static NotebookWindowMetrics ComputeWindowMetrics(
            float screenWidth,
            float screenHeight,
            bool isTwoPageSpread,
            bool isTornPageMode)
        {
            float safeW = MathF.Max(640f, screenWidth);
            float safeH = MathF.Max(480f, screenHeight);

            float maxAllowedW = MathF.Max(600f, safeW - 24f);
            float maxAllowedH = MathF.Max(440f, safeH - 24f);

            float outerH = Math.Clamp(safeH * 0.86f, MathF.Min(590f, maxAllowedH), MathF.Min(900f, maxAllowedH));

            bool spreadActive = isTwoPageSpread && !isTornPageMode;
            if (spreadActive)
            {
                float upper = MathF.Min(SpreadModeMaxOuterWidth, maxAllowedW);
                float lower = MathF.Min(SpreadModeMinOuterWidth, upper);
                float outerW = Math.Clamp(safeW * 0.90f, lower, upper);
                return new NotebookWindowMetrics(MathF.Round(outerW), MathF.Round(outerH), SpreadCenterSeamWidth);
            }
            else
            {
                float upper = MathF.Min(SingleModeMaxOuterWidth, maxAllowedW);
                float lower = MathF.Min(SingleModeMinOuterWidth, upper);
                float outerW = Math.Clamp(safeW * 0.52f, lower, upper);
                return new NotebookWindowMetrics(MathF.Round(outerW), MathF.Round(outerH), SingleSpineWidth);
            }
        }

        /// <summary>
        /// Resolves which zero-based page indices are visible in the current view mode.
        /// </summary>
        public static SpreadVisiblePages ResolveVisiblePages(
            int pageCount,
            int currentPageIndex,
            bool isTwoPageSpread)
        {
            if (pageCount <= 0)
            {
                return new SpreadVisiblePages(-1, -1, 0, isTwoPageSpread);
            }

            int clampedCurrent = Math.Clamp(currentPageIndex, 0, pageCount - 1);
            if (!isTwoPageSpread)
            {
                return new SpreadVisiblePages(clampedCurrent, -1, clampedCurrent, IsSpreadMode: false);
            }

            int leftIndex = (clampedCurrent / 2) * 2;
            int rightIndex = leftIndex + 1 < pageCount ? leftIndex + 1 : -1;
            return new SpreadVisiblePages(leftIndex, rightIndex, clampedCurrent, IsSpreadMode: true);
        }

        /// <summary>
        /// Computes the target page index when flipping forward (<paramref name="direction"/> &gt; 0)
        /// or backward (<paramref name="direction"/> &lt; 0) by one page or one two-page spread.
        /// Returns <c>-1</c> when already at the boundary.
        /// </summary>
        public static int ResolveTurnTargetPage(
            int pageCount,
            int currentPageIndex,
            int direction,
            bool isTwoPageSpread)
        {
            if (pageCount <= 0 || direction == 0)
            {
                return -1;
            }

            int step = direction > 0 ? 1 : -1;
            int clamped = Math.Clamp(currentPageIndex, 0, pageCount - 1);

            if (!isTwoPageSpread)
            {
                int target = clamped + step;
                return target >= 0 && target < pageCount ? target : -1;
            }

            int leftIndex = (clamped / 2) * 2;
            int targetLeft = leftIndex + step * 2;
            if (targetLeft < 0 || targetLeft >= pageCount)
            {
                return -1;
            }

            return targetLeft;
        }

        /// <summary>
        /// Formats the concise bottom-bar page counter and dynamic notebook weight label.
        /// </summary>
        public static string FormatPageCounterText(
            int pageCount,
            int currentPageIndex,
            bool isTwoPageSpread,
            float weightKg,
            bool isRussian = true,
            bool includeWeight = true)
        {
            if (pageCount <= 0)
            {
                if (!includeWeight)
                {
                    return isRussian
                        ? $"0 / {NotebookDocument.MaxPageCount} стр."
                        : $"0 / {NotebookDocument.MaxPageCount} pgs";
                }

                return isRussian
                    ? $"0 / {NotebookDocument.MaxPageCount} стр. ({weightKg:0.00} кг)"
                    : $"0 / {NotebookDocument.MaxPageCount} pgs ({weightKg:0.00} kg)";
            }

            SpreadVisiblePages vis = ResolveVisiblePages(pageCount, currentPageIndex, isTwoPageSpread);
            if (vis.IsSpreadMode && vis.HasRightPage)
            {
                if (!includeWeight)
                {
                    return isRussian
                        ? $"Стр. {vis.LeftPageIndex + 1}–{vis.RightPageIndex + 1} / {pageCount}"
                        : $"Pg. {vis.LeftPageIndex + 1}–{vis.RightPageIndex + 1} / {pageCount}";
                }

                return isRussian
                    ? $"Стр. {vis.LeftPageIndex + 1}–{vis.RightPageIndex + 1} / {pageCount} ({weightKg:0.00} кг)"
                    : $"Pg. {vis.LeftPageIndex + 1}–{vis.RightPageIndex + 1} / {pageCount} ({weightKg:0.00} kg)";
            }

            if (!includeWeight)
            {
                return isRussian
                    ? $"Стр. {vis.LeftPageIndex + 1} / {pageCount}"
                    : $"Pg. {vis.LeftPageIndex + 1} / {pageCount}";
            }

            return isRussian
                ? $"Стр. {vis.LeftPageIndex + 1} / {pageCount} ({weightKg:0.00} кг)"
                : $"Pg. {vis.LeftPageIndex + 1} / {pageCount} ({weightKg:0.00} kg)";
        }
    }
}
