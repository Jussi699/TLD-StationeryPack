using System.Text;

namespace StationeryPack.Core
{
    /// <summary>
    /// Explains why a text insertion was truncated or blocked by the physical boundaries of a notebook page.
    /// </summary>
    public enum TextInsertLimitReason
    {
        None = 0,
        LineWidthReached = 1,
        PageBottomReached = 2
    }

    /// <summary>
    /// Pure page-boundary rules enforcing strict 1:1 logical-to-ruled lines (no auto-wrapping
    /// past the right margin and no adding lines or moving the cursor past the bottom ruled line).
    /// </summary>
    public static class NotebookPageBounds
    {
        /// <summary>
        /// Counts logical lines separated by <c>\n</c> (an empty page counts as 1 line).
        /// </summary>
        public static int CountLines(string? plainText)
        {
            if (string.IsNullOrEmpty(plainText))
            {
                return 1;
            }

            int lines = 1;
            for (int i = 0; i < plainText.Length; i++)
            {
                if (plainText[i] == '\n')
                {
                    lines++;
                }
            }
            return lines;
        }

        /// <summary>
        /// Returns the zero-based logical line index containing <paramref name="caretIndex"/>.
        /// </summary>
        public static int GetLineIndexAt(string? plainText, int caretIndex)
        {
            if (string.IsNullOrEmpty(plainText) || caretIndex <= 0)
            {
                return 0;
            }

            int limit = Math.Min(caretIndex, plainText.Length);
            int line = 0;
            for (int i = 0; i < limit; i++)
            {
                if (plainText[i] == '\n')
                {
                    line++;
                }
            }
            return line;
        }

        /// <summary>
        /// Returns the highest caret index allowed so the cursor stays within the first
        /// <paramref name="maxVisibleLines"/> ruled lines of the sheet.
        /// </summary>
        public static int GetMaxCaretIndexForVisibleLines(string? plainText, int maxVisibleLines)
        {
            if (string.IsNullOrEmpty(plainText))
            {
                return 0;
            }

            int allowedLines = Math.Max(1, maxVisibleLines);
            int seenNewlines = 0;
            for (int i = 0; i < plainText.Length; i++)
            {
                if (plainText[i] == '\n')
                {
                    seenNewlines++;
                    if (seenNewlines >= allowedLines)
                    {
                        return i;
                    }
                }
            }

            return plainText.Length;
        }

        /// <summary>
        /// Finds the inclusive start and exclusive end indices of the logical line containing <paramref name="caretIndex"/>.
        /// </summary>
        public static void GetLineBoundsAt(string plainText, int caretIndex, out int lineStart, out int lineEnd)
        {
            int clamped = Math.Clamp(caretIndex, 0, plainText.Length);
            lineStart = clamped;
            while (lineStart > 0 && plainText[lineStart - 1] != '\n')
            {
                lineStart--;
            }

            lineEnd = clamped;
            while (lineEnd < plainText.Length && plainText[lineEnd] != '\n')
            {
                lineEnd++;
            }
        }

        /// <summary>
        /// Filters <paramref name="incomingText"/> so inserting it at <paramref name="caretIndex"/>
        /// never causes any line to exceed <paramref name="maxLineWidth"/> and never pushes the
        /// total line count past <paramref name="maxVisibleLines"/>.
        /// </summary>
        public static string FilterInsertionToPageBounds(
            string? existingPlainText,
            int caretIndex,
            string? incomingText,
            int maxVisibleLines,
            float maxLineWidth,
            Func<string, float> measureLineWidth,
            out TextInsertLimitReason limitReason)
        {
            limitReason = TextInsertLimitReason.None;
            if (string.IsNullOrEmpty(incomingText))
            {
                return string.Empty;
            }

            string existing = existingPlainText ?? string.Empty;
            int clampedMaxLines = Math.Max(1, maxVisibleLines);
            int maxVisibleCaret = GetMaxCaretIndexForVisibleLines(existing, clampedMaxLines);
            int safeCaret = Math.Clamp(caretIndex, 0, maxVisibleCaret);

            GetLineBoundsAt(existing, safeCaret, out int lineStart, out int lineEnd);
            string prefix = existing[lineStart..safeCaret];
            string suffix = existing[safeCaret..lineEnd];
            int currentTotalLines = CountLines(existing);

            // Fast path: single-line insertion (normal typing, Tab, single-line paste)
            if (!incomingText.Contains('\n'))
            {
                return FitSegmentWithinWidth(prefix, suffix, incomingText, maxLineWidth, measureLineWidth, out limitReason);
            }

            // Multi-line insertion (Enter or multi-line clipboard paste)
            string[] segments = incomingText.Split('\n');
            int remainingNewLines = Math.Max(0, clampedMaxLines - currentTotalLines);

            if (remainingNewLines == 0)
            {
                limitReason = TextInsertLimitReason.PageBottomReached;
                if (segments[0].Length == 0)
                {
                    return string.Empty;
                }

                return FitSegmentWithinWidth(prefix, suffix, segments[0], maxLineWidth, measureLineWidth, out _);
            }

            int segmentsToTake = Math.Min(segments.Length, remainingNewLines + 1);
            if (segmentsToTake < segments.Length)
            {
                limitReason = TextInsertLimitReason.PageBottomReached;
            }

            var result = new StringBuilder(incomingText.Length);
            for (int i = 0; i < segmentsToTake; i++)
            {
                if (i > 0)
                {
                    result.Append('\n');
                }

                string segPrefix = i == 0 ? prefix : string.Empty;
                string segSuffix = i == segmentsToTake - 1 ? suffix : string.Empty;
                string fitted = FitSegmentWithinWidth(
                    segPrefix,
                    segSuffix,
                    segments[i],
                    maxLineWidth,
                    measureLineWidth,
                    out TextInsertLimitReason segLimit);

                result.Append(fitted);
                if (segLimit == TextInsertLimitReason.LineWidthReached && limitReason == TextInsertLimitReason.None)
                {
                    limitReason = TextInsertLimitReason.LineWidthReached;
                }
            }

            return result.ToString();
        }

        private static string FitSegmentWithinWidth(
            string prefix,
            string suffix,
            string segment,
            float maxLineWidth,
            Func<string, float> measureLineWidth,
            out TextInsertLimitReason limitReason)
        {
            limitReason = TextInsertLimitReason.None;
            if (string.IsNullOrEmpty(segment))
            {
                return string.Empty;
            }

            if (maxLineWidth <= 1f)
            {
                limitReason = TextInsertLimitReason.LineWidthReached;
                return string.Empty;
            }

            // Fast check if the entire segment fits at once
            string fullCandidate = string.Concat(prefix, segment, suffix);
            if (MeasurePrefixWidth(fullCandidate, measureLineWidth) <= maxLineWidth)
            {
                return segment;
            }

            limitReason = TextInsertLimitReason.LineWidthReached;
            if (segment.Length == 1)
            {
                return string.Empty;
            }

            var accepted = new StringBuilder(segment.Length);
            for (int i = 0; i < segment.Length; i++)
            {
                accepted.Append(segment[i]);
                string candidate = string.Concat(prefix, accepted.ToString(), suffix);
                if (MeasurePrefixWidth(candidate, measureLineWidth) > maxLineWidth)
                {
                    accepted.Length--;
                    break;
                }
            }

            return accepted.ToString();
        }

        /// <summary>
        /// Checks whether removing the newline at <paramref name="newlineIndex"/> (via Backspace at column 0
        /// or Delete at end-of-line) would keep the merged line within <paramref name="maxLineWidth"/>.
        /// </summary>
        public static bool CanRemoveNewlineWithinWidth(
            string? existingPlainText,
            int newlineIndex,
            float maxLineWidth,
            Func<string, float> measureLineWidth)
        {
            if (string.IsNullOrEmpty(existingPlainText) ||
                newlineIndex < 0 ||
                newlineIndex >= existingPlainText.Length ||
                existingPlainText[newlineIndex] != '\n')
            {
                return true;
            }

            GetLineBoundsAt(existingPlainText, newlineIndex, out int prevStart, out _);
            GetLineBoundsAt(existingPlainText, newlineIndex + 1, out _, out int nextEnd);

            string prevLine = existingPlainText[prevStart..newlineIndex];
            string nextLine = existingPlainText[(newlineIndex + 1)..nextEnd];
            if (nextLine.Length == 0 || prevLine.Length == 0)
            {
                return true;
            }

            return measureLineWidth(string.Concat(prevLine, nextLine)) <= maxLineWidth;
        }

        /// <summary>
        /// Resolves the closest character boundary index in <paramref name="plainText"/> for a mouse click
        /// at <c>(localTextX, localTextY)</c> relative to the top-left corner of the page's text rect.
        /// </summary>
        public static int ResolveCaretIndexAtPoint(
            string? plainText,
            float localTextX,
            float localTextY,
            in RuledPaperLayout layout,
            Func<string, float> measureLineWidth)
        {
            if (string.IsNullOrEmpty(plainText))
            {
                return 0;
            }

            int maxVisibleLines = Math.Max(1, layout.VisibleLineCount);
            float linePitch = MathF.Max(1f, layout.LinePitch);
            int clickedLine = Math.Clamp((int)MathF.Floor(localTextY / linePitch), 0, maxVisibleLines - 1);

            // Walk logical lines to find the target line span (or the final visible line if clicked below text)
            int lineIdx = 0;
            int lineStart = 0;
            int lineEnd = plainText.Length;
            bool reachedExactLine = false;

            for (int i = 0; i <= plainText.Length; i++)
            {
                bool atBreak = i == plainText.Length || plainText[i] == '\n';
                if (!atBreak)
                {
                    continue;
                }

                lineEnd = i;
                if (lineIdx == clickedLine)
                {
                    reachedExactLine = true;
                    break;
                }

                if (i == plainText.Length || lineIdx + 1 >= maxVisibleLines)
                {
                    // Clicked below the last typed (or last visible) line: place caret at end of that line
                    return lineEnd;
                }

                lineIdx++;
                lineStart = i + 1;
            }

            if (!reachedExactLine)
            {
                return lineEnd;
            }

            if (localTextX <= 0f || lineStart >= lineEnd)
            {
                return lineStart;
            }

            string lineText = plainText[lineStart..lineEnd];
            float fullWidth = measureLineWidth(lineText);
            if (localTextX >= fullWidth)
            {
                return lineEnd;
            }

            // Binary search for the largest prefix whose width is <= localTextX
            int lo = 0;
            int hi = lineText.Length;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                float w = MeasurePrefixWidth(lineText[..mid], measureLineWidth);
                if (w <= localTextX)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            if (lo >= lineText.Length)
            {
                return lineEnd;
            }

            float leftEdge = lo == 0 ? 0f : MeasurePrefixWidth(lineText[..lo], measureLineWidth);
            float rightEdge = MeasurePrefixWidth(lineText[..(lo + 1)], measureLineWidth);
            float glyphMid = (leftEdge + rightEdge) * 0.5f;
            return localTextX >= glyphMid ? lineStart + lo + 1 : lineStart + lo;
        }

        /// <summary>
        /// Resolves the local pixel coordinates <c>(LocalX, LocalY)</c> inside the page text area for
        /// drawing a zero-shift overlay caret on <paramref name="page"/>, including any sub-glyph
        /// <see cref="NotebookTextRun.ExtraAdvancePx"/> gap offsets preceding <paramref name="caretIndex"/>.
        /// </summary>
        public static (float LocalX, float LocalY) ResolveCaretLocalPosition(
            NotebookPageContent page,
            int caretIndex,
            in RuledPaperLayout layout,
            Func<string, float> measureLineWidth)
        {
            (float baseX, float baseY) = ResolveCaretLocalPosition(
                page.GetLayoutText(),
                caretIndex,
                layout,
                measureLineWidth);
            float extra = page.GetCumulativeExtraAdvanceOnLineBefore(caretIndex);
            return (MathF.Max(0f, baseX + extra), baseY);
        }

        /// <summary>
        /// Resolves the local pixel coordinates <c>(LocalX, LocalY)</c> inside the page text area for
        /// drawing a zero-shift overlay caret at <paramref name="caretIndex"/> without injecting characters
        /// into the rendered text string.
        /// </summary>
        public static (float LocalX, float LocalY) ResolveCaretLocalPosition(
            string? layoutText,
            int caretIndex,
            in RuledPaperLayout layout,
            Func<string, float> measureLineWidth)
        {
            float linePitch = MathF.Max(1f, layout.LinePitch);
            if (string.IsNullOrEmpty(layoutText) || caretIndex <= 0)
            {
                return (0f, 0f);
            }

            int clamped = Math.Clamp(caretIndex, 0, layoutText.Length);
            int lineIdx = GetLineIndexAt(layoutText, clamped);
            GetLineBoundsAt(layoutText, clamped, out int lineStart, out _);

            int prefixLen = Math.Max(0, clamped - lineStart);
            float x = prefixLen > 0
                ? MeasurePrefixWidth(layoutText.Substring(lineStart, prefixLen), measureLineWidth)
                : 0f;

            return (x, lineIdx * linePitch);
        }

        /// <summary>
        /// Finds all visible non-whitespace character indices whose glyph centers fall strictly inside the
        /// eraser ellipse centered at <c>(localCenterX, localCenterY)</c> with radii <c>(radiusX, radiusY)</c>.
        /// Uses <paramref name="layoutText"/> for exact rendered X coordinates and <paramref name="visiblePlainText"/>
        /// to skip regular spaces and already-erased invisible placeholders.
        /// </summary>
        public static List<int> CollectCharacterIndicesInEraserZone(
            string? layoutText,
            string? visiblePlainText,
            float localCenterX,
            float localCenterY,
            float radiusX,
            float radiusY,
            in RuledPaperLayout layout,
            Func<string, float> measureLineWidth)
        {
            var hits = new List<int>();
            if (string.IsNullOrEmpty(layoutText) || radiusX <= 0.5f || radiusY <= 0.5f)
            {
                return hits;
            }

            string visible = string.IsNullOrEmpty(visiblePlainText) || visiblePlainText.Length != layoutText.Length
                ? layoutText
                : visiblePlainText;

            float linePitch = MathF.Max(1f, layout.LinePitch);
            int maxVisibleLines = Math.Max(1, layout.VisibleLineCount);

            int firstLine = Math.Clamp((int)MathF.Floor((localCenterY - radiusY) / linePitch), 0, maxVisibleLines - 1);
            int lastLine = Math.Clamp((int)MathF.Floor((localCenterY + radiusY) / linePitch), 0, maxVisibleLines - 1);

            if (localCenterY + radiusY < 0f || localCenterY - radiusY > maxVisibleLines * linePitch)
            {
                return hits;
            }

            int lineIdx = 0;
            int lineStart = 0;

            for (int i = 0; i <= layoutText.Length && lineIdx <= lastLine; i++)
            {
                bool atBreak = i == layoutText.Length || layoutText[i] == '\n';
                if (!atBreak)
                {
                    continue;
                }

                int lineEnd = i;
                if (lineIdx >= firstLine && lineEnd > lineStart)
                {
                    float glyphCenterY = lineIdx * linePitch + linePitch * 0.52f;
                    float normDy = (glyphCenterY - localCenterY) / radiusY;
                    float normDySq = normDy * normDy;

                    if (normDySq <= 1f)
                    {
                        string lineText = layoutText[lineStart..lineEnd];
                        float lineWidth = MeasurePrefixWidth(lineText, measureLineWidth);
                        if (localCenterX + radiusX >= 0f && localCenterX - radiusX <= lineWidth)
                        {
                            bool touchingRightClipEdge = layout.TextWidth > 10f &&
                                                         localCenterX + radiusX >= layout.TextWidth - 6f;
                            float prevEdge = 0f;
                            for (int col = 0; col < lineText.Length; col++)
                            {
                                float nextEdge = MeasurePrefixWidth(lineText[..(col + 1)], measureLineWidth);
                                int globalIdx = lineStart + col;

                                if (!char.IsWhiteSpace(visible[globalIdx]))
                                {
                                    float glyphCenterX = (prevEdge + nextEdge) * 0.5f;
                                    float normDx = (glyphCenterX - localCenterX) / radiusX;

                                    if (normDx * normDx + normDySq <= 1f ||
                                        (touchingRightClipEdge && glyphCenterX >= layout.TextWidth - 4f))
                                    {
                                        hits.Add(globalIdx);
                                    }
                                }

                                prevEdge = nextEdge;
                            }
                        }
                    }
                }

                lineIdx++;
                lineStart = i + 1;
            }

            return hits;
        }

        /// <summary>
        /// Measures the horizontal advance of a line prefix, framing trailing spaces so trailing whitespace
        /// advances match Unity IMGUI rendering.
        /// </summary>
        public static float MeasureLayoutPrefixWidth(string prefix, Func<string, float> measureLineWidth) =>
            MeasurePrefixWidth(prefix, measureLineWidth);

        /// <summary>
        /// Returns <paramref name="text"/> unchanged when its measured pixel width fits within
        /// <paramref name="maxPixelWidth"/>; otherwise returns the longest trailing substring that fits
        /// within <paramref name="maxPixelWidth"/> so single-line IMGUI input boxes scroll horizontally
        /// to keep newly typed characters and the trailing caret visible.
        /// </summary>
        public static string SliceVisibleInputTail(
            string? text,
            float maxPixelWidth,
            Func<string, float> measureLineWidth,
            out float caretLocalX)
        {
            if (string.IsNullOrEmpty(text))
            {
                caretLocalX = 0f;
                return string.Empty;
            }

            float fullWidth = MeasurePrefixWidth(text, measureLineWidth);
            if (maxPixelWidth <= 1f || fullWidth <= maxPixelWidth)
            {
                caretLocalX = fullWidth;
                return text;
            }

            int lo = 1;
            int hi = text.Length - 1;
            int bestStart = hi;

            while (lo <= hi)
            {
                int mid = lo + ((hi - lo) >> 1);
                string candidate = text[mid..];
                float w = MeasurePrefixWidth(candidate, measureLineWidth);
                if (w <= maxPixelWidth)
                {
                    bestStart = mid;
                    hi = mid - 1;
                }
                else
                {
                    lo = mid + 1;
                }
            }

            if (bestStart > 0 && bestStart < text.Length && char.IsLowSurrogate(text[bestStart]))
            {
                bestStart = bestStart + 1 < text.Length ? bestStart + 1 : bestStart - 1;
            }

            string slice = text[bestStart..];
            caretLocalX = MathF.Min(maxPixelWidth, MeasurePrefixWidth(slice, measureLineWidth));
            return slice;
        }

        private static float MeasurePrefixWidth(string prefix, Func<string, float> measureLineWidth)
        {
            if (string.IsNullOrEmpty(prefix))
            {
                return 0f;
            }

            if (prefix[^1] == ' ')
            {
                float framed = measureLineWidth(prefix + "|") - measureLineWidth("|");
                if (framed > 0f)
                {
                    return framed;
                }
            }

            return measureLineWidth(prefix);
        }
    }
}
