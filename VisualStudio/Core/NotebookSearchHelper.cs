using System.Text;

namespace StationeryPack.Core
{
    /// <summary>
    /// Represents a single case-insensitive text occurrence inside a <see cref="NotebookDocument"/>.
    /// </summary>
    public readonly record struct NotebookSearchMatch(
        int PageIndex,
        int CaretIndex,
        int Length,
        int LineIndex);

    /// <summary>
    /// Pure domain helper for case-insensitive text search across notebook pages and 1-based page jump parsing.
    /// </summary>
    public static class NotebookSearchHelper
    {
        /// <summary>Maximum character length of a search query in the notebook search bar.</summary>
        public const int MaxSearchQueryLength = 36;

        /// <summary>Maximum digit count accepted in the inline page-jump field.</summary>
        public const int MaxPageJumpDigits = 3;

        /// <summary>
        /// Normalizes a raw search query by converting newlines/tabs to spaces, stripping control characters,
        /// and capping length at <see cref="MaxSearchQueryLength"/> while preserving spaces typed between words.
        /// </summary>
        public static string SanitizeSearchInput(string? rawInput)
        {
            if (string.IsNullOrEmpty(rawInput))
            {
                return string.Empty;
            }

            var sb = new StringBuilder(Math.Min(rawInput.Length, MaxSearchQueryLength));
            for (int i = 0; i < rawInput.Length && sb.Length < MaxSearchQueryLength; i++)
            {
                char ch = rawInput[i];
                if (ch is '\r' or '\n' or '\t')
                {
                    if (sb.Length > 0 && sb[^1] != ' ')
                    {
                        sb.Append(' ');
                    }
                    continue;
                }

                if (char.IsControl(ch))
                {
                    continue;
                }

                sb.Append(ch);
            }

            return sb.ToString();
        }

        /// <summary>
        /// Extracts up to <paramref name="maxDigits"/> ASCII decimal digits (<c>0..9</c>) from <paramref name="rawInput"/>.
        /// </summary>
        public static string ExtractAsciiDigits(string? rawInput, int maxDigits = MaxPageJumpDigits)
        {
            if (string.IsNullOrEmpty(rawInput) || maxDigits <= 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder(Math.Min(rawInput.Length, maxDigits));
            for (int i = 0; i < rawInput.Length && sb.Length < maxDigits; i++)
            {
                char ch = rawInput[i];
                if (ch is >= '0' and <= '9')
                {
                    sb.Append(ch);
                }
            }

            return sb.ToString();
        }

        /// <summary>
        /// Parses a 1-based page number from <paramref name="rawInput"/> and clamps values <c>&gt;= 1</c> into
        /// <c>[0, pageCount - 1]</c>. Returns <c>false</c> for empty, non-numeric, or <c>&lt;= 0</c> inputs.
        /// </summary>
        public static bool TryParsePageJumpTarget(
            string? rawInput,
            int pageCount,
            out int targetZeroBasedPage)
        {
            targetZeroBasedPage = -1;
            if (pageCount <= 0 || string.IsNullOrWhiteSpace(rawInput))
            {
                return false;
            }

            if (!int.TryParse(rawInput.Trim(), out int oneBased) || oneBased < 1)
            {
                return false;
            }

            targetZeroBasedPage = Math.Clamp(oneBased, 1, pageCount) - 1;
            return true;
        }

        /// <summary>
        /// Finds all non-overlapping case-insensitive occurrences of <paramref name="query"/> across every page
        /// of <paramref name="doc"/>, writing them into <paramref name="destination"/> in reading order.
        /// Whitespace-only queries return <c>0</c> matches so spaces or erased placeholders are never matched alone.
        /// </summary>
        public static int FindMatches(
            NotebookDocument? doc,
            string? query,
            List<NotebookSearchMatch> destination)
        {
            destination.Clear();
            if (doc == null || !doc.HasPages || string.IsNullOrWhiteSpace(query))
            {
                return 0;
            }

            string needle = SanitizeSearchInput(query);
            if (string.IsNullOrWhiteSpace(needle))
            {
                return 0;
            }

            int needleLen = needle.Length;
            for (int p = 0; p < doc.Pages.Count; p++)
            {
                string plain = doc.Pages[p].GetPlainText();
                if (plain.Length < needleLen)
                {
                    continue;
                }

                int searchFrom = 0;
                int lineCursorPos = 0;
                int currentLine = 0;

                while (searchFrom <= plain.Length - needleLen)
                {
                    int idx = plain.IndexOf(needle, searchFrom, StringComparison.OrdinalIgnoreCase);
                    if (idx < 0)
                    {
                        break;
                    }

                    for (int k = lineCursorPos; k < idx; k++)
                    {
                        if (plain[k] == '\n')
                        {
                            currentLine++;
                        }
                    }
                    lineCursorPos = idx;

                    destination.Add(new NotebookSearchMatch(
                        PageIndex: p,
                        CaretIndex: idx,
                        Length: needleLen,
                        LineIndex: currentLine));

                    searchFrom = idx + needleLen;
                }
            }

            return destination.Count;
        }

        /// <summary>
        /// Convenience overload returning a new list of all case-insensitive matches in <paramref name="doc"/>.
        /// </summary>
        public static IReadOnlyList<NotebookSearchMatch> FindMatches(NotebookDocument? doc, string? query)
        {
            var results = new List<NotebookSearchMatch>();
            FindMatches(doc, query, results);
            return results;
        }

        /// <summary>
        /// Selects the first match at or after <c>(originPageIndex, originCaretIndex)</c>, wrapping around
        /// to index <c>0</c> when all matches precede the origin position. Returns <c>-1</c> when empty.
        /// </summary>
        public static int FindNearestMatchIndex(
            IReadOnlyList<NotebookSearchMatch>? matches,
            int originPageIndex,
            int originCaretIndex)
        {
            if (matches == null || matches.Count == 0)
            {
                return -1;
            }

            for (int i = 0; i < matches.Count; i++)
            {
                NotebookSearchMatch m = matches[i];
                if (m.PageIndex > originPageIndex ||
                    (m.PageIndex == originPageIndex && m.CaretIndex >= originCaretIndex))
                {
                    return i;
                }
            }

            return 0;
        }

        /// <summary>
        /// Steps <paramref name="currentMatchIndex"/> forward (<paramref name="direction"/> &gt;= 0) or
        /// backward (<paramref name="direction"/> &lt; 0) with wrap-around across <paramref name="matchCount"/>.
        /// </summary>
        public static int StepMatchIndex(int matchCount, int currentMatchIndex, int direction)
        {
            if (matchCount <= 0)
            {
                return -1;
            }

            int step = direction >= 0 ? 1 : -1;
            if (currentMatchIndex < 0 || currentMatchIndex >= matchCount)
            {
                return step > 0 ? 0 : matchCount - 1;
            }

            return (currentMatchIndex + step + matchCount) % matchCount;
        }

        /// <summary>
        /// Keeps the active match anchored to <paramref name="activePageIndex"/> when editing text on that page
        /// (preferring the first match at/after <paramref name="approxMatchStartCaret"/>, else the last match on
        /// the same page), falling back to <see cref="FindNearestMatchIndex"/> only if the page has no matches left.
        /// </summary>
        public static int FindBestMatchAfterEdit(
            IReadOnlyList<NotebookSearchMatch>? matches,
            int activePageIndex,
            int approxMatchStartCaret)
        {
            if (matches == null || matches.Count == 0)
            {
                return -1;
            }

            int lastOnActivePage = -1;
            for (int i = 0; i < matches.Count; i++)
            {
                NotebookSearchMatch m = matches[i];
                if (m.PageIndex < activePageIndex)
                {
                    continue;
                }

                if (m.PageIndex > activePageIndex)
                {
                    break;
                }

                if (m.CaretIndex >= approxMatchStartCaret)
                {
                    return i;
                }

                lastOnActivePage = i;
            }

            if (lastOnActivePage >= 0)
            {
                return lastOnActivePage;
            }

            return FindNearestMatchIndex(matches, activePageIndex, approxMatchStartCaret);
        }
    }
}
