namespace StationeryPack.Core
{
    /// <summary>
    /// Domain model for a craftable survival notebook: manages page navigation, capacity expansion (20..60 pages),
    /// page tearing with ragged spine-stub markers, and dynamic weight calculation.
    /// </summary>
    public sealed class NotebookDocument
    {
        /// <summary>Default page count of a newly crafted notebook.</summary>
        public const int InitialPageCount = 20;

        /// <summary>Pages added per sewn-in stack of paper.</summary>
        public const int PagesPerPaperStack = 20;

        /// <summary>Maximum allowed page capacity of a single notebook.</summary>
        public const int MaxPageCount = 60;

        /// <summary>Maximum character length of a user-assigned custom notebook title.</summary>
        public const int MaxCustomTitleLength = 40;

        /// <summary>Vanilla cured leather single-piece weight in kilograms.</summary>
        public const float DefaultDriedLeatherWeightKg = 0.20f;

        /// <summary>Vanilla stack of papers weight in kilograms.</summary>
        public const float DefaultPaperStackWeightKg = 0.05f;

        /// <summary>Language-neutral index preview marker for sketch-only notebooks and torn pages.</summary>
        public const string SketchOnlyPreviewToken = "[Sketch]";

        /// <summary>Localized Russian display string for sketch-only previews.</summary>
        public const string RussianSketchPreviewLabel = "[Рисунок]";

        private const int MaxStoredTornStubs = 24;

        public string DocumentId { get; set; } = Guid.NewGuid().ToString("N");
        public string Title { get; set; } = string.Empty;
        public int CurrentPageIndex { get; set; }

        /// <summary>
        /// Zero-based index of the bookmarked page, or <c>-1</c> when no bookmark is placed.
        /// </summary>
        public int BookmarkedPageIndex { get; set; } = -1;

        public List<NotebookPageContent> Pages { get; set; } = new();

        /// <summary>
        /// Normalized vertical spine positions (<c>[0..1]</c>) where pages were previously torn out,
        /// used by the UI to draw ragged torn-paper stubs along the notebook binding.
        /// </summary>
        public List<float> TornSpineStubOffsets { get; set; } = new();

        public int PageCount => Pages.Count;

        public bool HasPages => Pages.Count > 0;

        public bool HasValidBookmark => BookmarkedPageIndex >= 0 && BookmarkedPageIndex < Pages.Count;

        public NotebookPageContent? CurrentPage =>
            Pages.Count == 0
                ? null
                : Pages[Math.Clamp(CurrentPageIndex, 0, Pages.Count - 1)];

        /// <summary>
        /// Creates a newly crafted notebook initialized with <see cref="InitialPageCount"/> blank pages.
        /// </summary>
        public static NotebookDocument CreateNew(int initialPages = InitialPageCount)
        {
            int count = Math.Clamp(initialPages, 0, MaxPageCount);
            var doc = new NotebookDocument();
            for (int i = 0; i < count; i++)
            {
                doc.Pages.Add(new NotebookPageContent());
            }
            return doc;
        }

        /// <summary>
        /// Computes dynamic notebook weight: <c>2 * DriedLeather + (PageCount / 20) * PaperStack</c>.
        /// </summary>
        public static float ComputeWeightKg(
            int pageCount,
            float singleDriedLeatherWeightKg = DefaultDriedLeatherWeightKg,
            float paperStackWeightKg = DefaultPaperStackWeightKg)
        {
            int clampedPages = Math.Clamp(pageCount, 0, MaxPageCount);
            float coverWeight = 2f * Math.Max(0f, singleDriedLeatherWeightKg);
            float pagesWeight = (clampedPages / (float)PagesPerPaperStack) * Math.Max(0f, paperStackWeightKg);
            return MathF.Round(coverWeight + pagesWeight, 4);
        }

        public float CalculateWeightKg(
            float singleDriedLeatherWeightKg = DefaultDriedLeatherWeightKg,
            float paperStackWeightKg = DefaultPaperStackWeightKg) =>
            ComputeWeightKg(Pages.Count, singleDriedLeatherWeightKg, paperStackWeightKg);

        public bool NextPage() => GoToPage(CurrentPageIndex + 1);

        public bool PreviousPage() => GoToPage(CurrentPageIndex - 1);

        public bool GoToPage(int targetIndex)
        {
            if (Pages.Count == 0)
            {
                CurrentPageIndex = 0;
                return false;
            }

            int clamped = Math.Clamp(targetIndex, 0, Pages.Count - 1);
            if (clamped == CurrentPageIndex)
            {
                return false;
            }

            CurrentPageIndex = clamped;
            return true;
        }

        /// <summary>
        /// Places the ribbon bookmark on <paramref name="pageIndex"/> if within <c>[0, PageCount)</c>.
        /// </summary>
        public bool SetBookmark(int pageIndex)
        {
            if (pageIndex < 0 || pageIndex >= Pages.Count)
            {
                return false;
            }

            BookmarkedPageIndex = pageIndex;
            return true;
        }

        /// <summary>
        /// Normalizes and truncates a user-supplied notebook title, collapsing control characters and
        /// repeated whitespace while capping length at <see cref="MaxCustomTitleLength"/>.
        /// </summary>
        public static string SanitizeTitle(string? rawTitle)
        {
            if (string.IsNullOrWhiteSpace(rawTitle))
            {
                return string.Empty;
            }

            var sb = new System.Text.StringBuilder(Math.Min(rawTitle.Length, MaxCustomTitleLength));
            bool prevWasSpace = true;

            for (int i = 0; i < rawTitle.Length && sb.Length < MaxCustomTitleLength; i++)
            {
                char ch = rawTitle[i];
                if (ch is '\r' or '\n' or '\t' || char.IsWhiteSpace(ch))
                {
                    if (!prevWasSpace)
                    {
                        sb.Append(' ');
                        prevWasSpace = true;
                    }
                    continue;
                }

                if (char.IsControl(ch))
                {
                    continue;
                }

                sb.Append(ch);
                prevWasSpace = false;
            }

            return sb.ToString().Trim();
        }

        /// <summary>
        /// Assigns a sanitized custom title to this notebook (pass empty/whitespace to restore the default header).
        /// Returns <c>true</c> if the stored title changed.
        /// </summary>
        public bool SetCustomTitle(string? newTitle)
        {
            string sanitized = SanitizeTitle(newTitle);
            if (string.Equals(Title, sanitized, StringComparison.Ordinal))
            {
                return false;
            }

            Title = sanitized;
            return true;
        }

        /// <summary>
        /// Removes the ribbon bookmark from this notebook.
        /// </summary>
        public void ClearBookmark() => BookmarkedPageIndex = -1;

        /// <summary>
        /// Places or moves the ribbon bookmark onto <see cref="CurrentPageIndex"/>, or removes it if
        /// <see cref="CurrentPageIndex"/> is already bookmarked.
        /// </summary>
        public bool ToggleOrMoveBookmarkToCurrentPage(out int activeOneBasedPage, out bool isNowBookmarked)
        {
            if (Pages.Count == 0)
            {
                activeOneBasedPage = 0;
                isNowBookmarked = false;
                return false;
            }

            int cur = Math.Clamp(CurrentPageIndex, 0, Pages.Count - 1);
            activeOneBasedPage = cur + 1;

            if (HasValidBookmark && BookmarkedPageIndex == cur)
            {
                BookmarkedPageIndex = -1;
                isNowBookmarked = false;
                return true;
            }

            BookmarkedPageIndex = cur;
            isNowBookmarked = true;
            return true;
        }

        /// <summary>
        /// Checks whether another paper stack can be sewn into the notebook without exceeding <see cref="MaxPageCount"/>.
        /// </summary>
        public bool CanAddPaperStack(out int pagesToAdd)
        {
            if (Pages.Count >= MaxPageCount)
            {
                pagesToAdd = 0;
                return false;
            }

            pagesToAdd = Math.Min(PagesPerPaperStack, MaxPageCount - Pages.Count);
            return pagesToAdd > 0;
        }

        /// <summary>
        /// Appends pages from a sewn-in paper stack up to <see cref="MaxPageCount"/>.
        /// </summary>
        public bool TryAddPaperStack(out int addedPages)
        {
            if (!CanAddPaperStack(out addedPages))
            {
                return false;
            }

            for (int i = 0; i < addedPages; i++)
            {
                Pages.Add(new NotebookPageContent());
            }

            CurrentPageIndex = Math.Clamp(CurrentPageIndex, 0, Pages.Count - 1);
            return true;
        }

        /// <summary>
        /// Atomically tears out the active page only if <paramref name="tryDeliverDetachedPage"/> succeeds
        /// (e.g. instantiating and binding <c>GEAR_TornPage</c> in player inventory). If delivery returns
        /// <c>false</c>, the notebook's page list, bookmark index, and spine stubs remain completely untouched.
        /// </summary>
        public bool TryTearOutCurrentPageAtomic(
            Func<NotebookPageContent, bool> tryDeliverDetachedPage,
            [NotNullWhen(true)] out NotebookPageContent? tornPage)
        {
            ArgumentNullException.ThrowIfNull(tryDeliverDetachedPage);

            NotebookPageContent? candidate = CurrentPage;
            if (candidate == null || !tryDeliverDetachedPage(candidate))
            {
                tornPage = null;
                return false;
            }

            return TryTearOutCurrentPage(out tornPage);
        }

        /// <summary>
        /// Tears out the active page, returning its detached <see cref="NotebookPageContent"/> for the new
        /// <c>GEAR_TornPage</c> inventory item, recording a ragged spine-stub marker, and decrementing page count.
        /// </summary>
        public bool TryTearOutCurrentPage([NotNullWhen(true)] out NotebookPageContent? tornPage)
        {
            if (Pages.Count == 0)
            {
                tornPage = null;
                return false;
            }

            int idx = Math.Clamp(CurrentPageIndex, 0, Pages.Count - 1);
            float stubOffset = Pages.Count <= 1
                ? 0.5f
                : Math.Clamp((idx + 0.5f) / Pages.Count, 0.05f, 0.95f);

            tornPage = Pages[idx];
            Pages.RemoveAt(idx);

            if (BookmarkedPageIndex == idx)
            {
                BookmarkedPageIndex = -1;
            }
            else if (BookmarkedPageIndex > idx)
            {
                BookmarkedPageIndex--;
            }
            else if (BookmarkedPageIndex >= Pages.Count)
            {
                BookmarkedPageIndex = -1;
            }

            if (TornSpineStubOffsets.Count >= MaxStoredTornStubs)
            {
                TornSpineStubOffsets.RemoveAt(0);
            }
            TornSpineStubOffsets.Add(MathF.Round(stubOffset, 3));

            CurrentPageIndex = Pages.Count == 0 ? 0 : Math.Min(idx, Pages.Count - 1);
            return true;
        }

        /// <summary>
        /// Extracts a short first-line preview string for inventory tooltips.
        /// </summary>
        public string GetPreviewSummary(int maxChars = 48)
        {
            if (!string.IsNullOrWhiteSpace(Title))
            {
                string trimmedTitle = Title.Trim();
                return trimmedTitle.Length <= maxChars ? trimmedTitle : trimmedTitle[..maxChars] + "...";
            }

            foreach (NotebookPageContent page in Pages)
            {
                string plain = page.GetPlainText();
                if (string.IsNullOrWhiteSpace(plain))
                {
                    continue;
                }

                string firstLine = plain
                    .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(static s => s.Trim())
                    .FirstOrDefault(static s => s.Length > 0) ?? string.Empty;

                if (firstLine.Length > 0)
                {
                    return firstLine.Length <= maxChars ? firstLine : firstLine[..maxChars] + "...";
                }
            }

            foreach (NotebookPageContent page in Pages)
            {
                if (page.Strokes.Count > 0)
                {
                    return SketchOnlyPreviewToken;
                }
            }

            return string.Empty;
        }

        /// <summary>
        /// Translates canonical (or legacy saved) sketch-only preview markers into the active UI language
        /// while returning user-written text previews trimmed as-is.
        /// </summary>
        public static string ResolveLocalizedPreviewText(string? preview, bool isRussian)
        {
            if (string.IsNullOrWhiteSpace(preview))
            {
                return string.Empty;
            }

            string trimmed = preview.Trim();
            if (string.Equals(trimmed, SketchOnlyPreviewToken, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(trimmed, RussianSketchPreviewLabel, StringComparison.OrdinalIgnoreCase))
            {
                return isRussian ? RussianSketchPreviewLabel : SketchOnlyPreviewToken;
            }

            return trimmed;
        }
    }
}
