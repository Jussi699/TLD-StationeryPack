using System.Text;

namespace StationeryPack.Core
{
    /// <summary>
    /// Positioned single-line RichText chunk produced for zero-jitter rendering of lines containing
    /// <see cref="NotebookTextRun.IsErased"/> gaps with sub-glyph <see cref="NotebookTextRun.ExtraAdvancePx"/> offsets.
    /// </summary>
    public readonly record struct NotebookRenderedChunk(int LineIndex, float LocalX, string RichMarkup);

    /// <summary>
    /// Pure IL2CPP-safe text cursor and RichText formatter operating directly on <see cref="NotebookPageContent"/>
    /// without relying on stripped <c>UnityEngine.TextEditor</c> methods.
    /// </summary>
    public sealed class NotebookTextCursor
    {
        private static readonly char[] ErasedSpacerCandidates = { 'm', 'o', 'r', ' ', 'i', '.' };

        private string _anchorPageId = string.Empty;
        private int _anchorLineIndex = -1;
        private string _anchorRightVisibleSig = string.Empty;
        private float _anchorLineWidth;
        private float _anchorRightChunkX;

        public int CaretIndex { get; private set; }

        public void ResetLineWidthAnchor()
        {
            _anchorPageId = string.Empty;
            _anchorLineIndex = -1;
            _anchorRightVisibleSig = string.Empty;
            _anchorLineWidth = 0f;
            _anchorRightChunkX = 0f;
        }

        public void ResetToEnd(NotebookPageContent? page)
        {
            ResetLineWidthAnchor();
            CaretIndex = page == null ? 0 : GetTotalLength(page);
        }

        public void ClampTo(NotebookPageContent? page)
        {
            int len = page == null ? 0 : GetTotalLength(page);
            CaretIndex = Math.Clamp(CaretIndex, 0, len);
        }

        /// <summary>
        /// Clamps <see cref="CaretIndex"/> so the cursor cannot move below the last visible ruled line on the sheet.
        /// </summary>
        public void ClampToVisibleLines(NotebookPageContent? page, int maxVisibleLines)
        {
            if (page == null)
            {
                CaretIndex = 0;
                return;
            }

            int maxIndex = NotebookPageBounds.GetMaxCaretIndexForVisibleLines(page.GetPlainText(), maxVisibleLines);
            CaretIndex = Math.Clamp(CaretIndex, 0, maxIndex);
        }

        /// <summary>
        /// Moves <see cref="CaretIndex"/> directly to <paramref name="targetIndex"/> clamped within visible lines.
        /// </summary>
        public void SetCaretIndex(NotebookPageContent? page, int targetIndex, int maxVisibleLines)
        {
            if (page == null)
            {
                CaretIndex = 0;
                return;
            }

            int maxIndex = NotebookPageBounds.GetMaxCaretIndexForVisibleLines(page.GetPlainText(), maxVisibleLines);
            CaretIndex = Math.Clamp(targetIndex, 0, maxIndex);
        }

        /// <summary>
        /// Extends <paramref name="page"/> with trailing <c>\n</c> line breaks so <paramref name="targetLineIndex"/>
        /// exists (clamped to <paramref name="maxVisibleLines"/>) and positions the caret at the start of that line.
        /// Returns the number of newlines appended.
        /// </summary>
        public int EnsureLineAndMoveCaret(
            NotebookPageContent page,
            int targetLineIndex,
            int maxVisibleLines,
            InkColor inkColor)
        {
            int safeMaxLines = Math.Max(1, maxVisibleLines);
            int clampedTarget = Math.Clamp(targetLineIndex, 0, safeMaxLines - 1);
            string plain = page.GetPlainText();
            int existingLines = NotebookPageBounds.CountLines(plain);

            if (clampedTarget < existingLines)
            {
                return 0;
            }

            int toAdd = clampedTarget - (existingLines - 1);
            page.AppendText(new string('\n', toAdd), inkColor, WritingInstrumentKind.Pencil);
            CaretIndex = GetTotalLength(page);
            return toAdd;
        }

        /// <summary>
        /// Removes uncommitted trailing empty <c>\n</c> characters from the end of <paramref name="page"/>
        /// beyond <paramref name="keepThroughLineIndex"/> without touching any non-newline content.
        /// </summary>
        public int TrimTrailingEmptyLines(NotebookPageContent page, int keepThroughLineIndex)
        {
            string plain = page.GetPlainText();
            if (string.IsNullOrEmpty(plain))
            {
                return 0;
            }

            int totalLines = NotebookPageBounds.CountLines(plain);
            int targetLines = Math.Max(1, keepThroughLineIndex + 1);
            int removable = 0;

            for (int i = plain.Length - 1; i >= 0 && totalLines - removable > targetLines; i--)
            {
                if (plain[i] == '\n')
                {
                    removable++;
                }
                else
                {
                    break;
                }
            }

            if (removable <= 0)
            {
                return 0;
            }

            int remainingToTrim = removable;
            for (int i = page.TextRuns.Count - 1; i >= 0 && remainingToTrim > 0; i--)
            {
                NotebookTextRun run = page.TextRuns[i];
                if (run.Text.Length <= remainingToTrim)
                {
                    remainingToTrim -= run.Text.Length;
                    page.TextRuns.RemoveAt(i);
                }
                else
                {
                    run.Text = run.Text[..^remainingToTrim];
                    remainingToTrim = 0;
                }
            }

            ClampTo(page);
            return removable;
        }

        private readonly record struct LineCell(
            char Ch,
            InkColor Color,
            WritingInstrumentKind Instrument,
            bool Struck,
            bool Erased,
            float ExtraAdvancePx = 0f);

        /// <summary>
        /// Inserts text at <see cref="CaretIndex"/> using the active pigment and instrument, overwriting any
        /// contiguous <c>IsErased</c> placeholder glyphs immediately ahead of the caret on the same line and
        /// coalescing adjacent compatible runs.
        /// </summary>
        public void InsertAtCaret(
            NotebookPageContent page,
            string text,
            InkColor color,
            WritingInstrumentKind instrument,
            bool struckThrough = false)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            page.TrimTrailingErasedPlaceholders();
            ClampTo(page);
            int totalLen = GetTotalLength(page);

            if (CaretIndex == totalLen && !text.Contains('\r'))
            {
                page.AppendText(text, color, instrument, struckThrough);
                CaretIndex += text.Length;
                return;
            }

            List<List<LineCell>> lines = DecomposePageLines(page, CaretIndex, out int caretLine, out int caretCol);

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '\r')
                {
                    continue;
                }

                if (ch == '\n')
                {
                    List<LineCell> curLine = lines[caretLine];
                    var rightPart = curLine.GetRange(caretCol, curLine.Count - caretCol);
                    curLine.RemoveRange(caretCol, curLine.Count - caretCol);
                    TrimTrailingErasedInLine(curLine);
                    TrimTrailingErasedInLine(rightPart);
                    lines.Insert(caretLine + 1, rightPart);
                    caretLine++;
                    caretCol = 0;
                    continue;
                }

                List<LineCell> line = lines[caretLine];
                var cell = new LineCell(ch, color, instrument, struckThrough, Erased: false);
                if (caretCol < line.Count && line[caretCol].Erased)
                {
                    line[caretCol] = cell;
                }
                else
                {
                    line.Insert(caretCol, cell);
                }
                caretCol++;
            }

            CommitDecomposedLines(page, lines, caretLine, caretCol);
        }

        /// <summary>
        /// Inserts <paramref name="incomingText"/> at <see cref="CaretIndex"/> while respecting physical sheet
        /// margins (<paramref name="maxLineWidth"/> and <paramref name="maxVisibleLines"/>), overwriting
        /// <c>IsErased</c> gaps in place so erased lines can be rewritten freely, and absorbing empty ruled
        /// lines below the caret when pressing <c>Enter</c> above bottom-of-page notes.
        /// Returns the total number of accepted characters (including <c>\n</c> and spaces) and outputs
        /// <paramref name="visibleInsertedCount"/> (non-whitespace glyphs only, for accurate pen/pencil wear).
        /// </summary>
        public int TryInsertBoundedAtCaret(
            NotebookPageContent page,
            string? incomingText,
            InkColor color,
            WritingInstrumentKind instrument,
            int maxVisibleLines,
            float maxLineWidth,
            Func<string, float> measureLineWidth,
            out int visibleInsertedCount,
            out TextInsertLimitReason limitReason,
            bool struckThrough = false)
        {
            visibleInsertedCount = 0;
            limitReason = TextInsertLimitReason.None;

            page.TrimTrailingErasedPlaceholders();
            int safeMaxLines = Math.Max(1, maxVisibleLines);
            ClampToVisibleLines(page, safeMaxLines);

            if (string.IsNullOrEmpty(incomingText))
            {
                return 0;
            }

            List<List<LineCell>> lines = DecomposePageLines(page, CaretIndex, out int caretLine, out int caretCol);
            if (caretLine >= safeMaxLines)
            {
                caretLine = safeMaxLines - 1;
                caretCol = lines[caretLine].Count;
            }

            int insertedCount = 0;
            bool skipUntilNewline = false;

            for (int i = 0; i < incomingText.Length; i++)
            {
                char ch = incomingText[i];
                if (ch == '\r')
                {
                    continue;
                }

                if (skipUntilNewline && ch != '\n')
                {
                    continue;
                }

                if (ch == '\n')
                {
                    skipUntilNewline = false;
                    if (caretLine >= safeMaxLines - 1)
                    {
                        limitReason = TextInsertLimitReason.PageBottomReached;
                        break;
                    }

                    int visibleLineLimit = Math.Min(lines.Count, safeMaxLines);
                    bool nextLineImmediateEmpty = caretLine + 1 < visibleLineLimit &&
                                                  IsVisuallyEmptyLine(lines[caretLine + 1]);
                    bool suffixVisuallyEmpty = IsVisuallyEmptyRange(lines[caretLine], caretCol, lines[caretLine].Count);
                    bool hasNonEmptyFurtherDown = HasAnyVisuallyNonEmptyLine(lines, caretLine + 2, visibleLineLimit);

                    // If the line directly beneath is already blank and there are notes anchored lower on the page
                    // (or the sheet already has maxVisibleLines rows), step onto that blank line without shifting lower notes
                    if (nextLineImmediateEmpty && suffixVisuallyEmpty && (lines.Count >= safeMaxLines || hasNonEmptyFurtherDown))
                    {
                        List<LineCell> curLine = lines[caretLine];
                        if (caretCol < curLine.Count)
                        {
                            curLine.RemoveRange(caretCol, curLine.Count - caretCol);
                        }
                        TrimTrailingErasedInLine(curLine);
                        lines[caretLine + 1].Clear();
                        caretLine++;
                        caretCol = 0;
                        insertedCount++;
                        continue;
                    }

                    if (lines.Count < safeMaxLines)
                    {
                        SplitLineAtCaret(lines, caretLine, caretCol);
                        caretLine++;
                        caretCol = 0;
                        insertedCount++;
                        continue;
                    }

                    // Sheet already has maxVisibleLines rows: absorb the nearest visually empty line below caretLine
                    int emptyIdx = FindFirstVisuallyEmptyLine(lines, caretLine + 1, visibleLineLimit);
                    if (emptyIdx < 0)
                    {
                        limitReason = TextInsertLimitReason.PageBottomReached;
                        break;
                    }

                    lines.RemoveAt(emptyIdx);
                    SplitLineAtCaret(lines, caretLine, caretCol);
                    caretLine++;
                    caretCol = 0;
                    insertedCount++;
                    continue;
                }

                if (maxLineWidth <= 1f)
                {
                    if (limitReason == TextInsertLimitReason.None)
                    {
                        limitReason = TextInsertLimitReason.LineWidthReached;
                    }
                    skipUntilNewline = true;
                    continue;
                }

                List<LineCell> targetLine = lines[caretLine];
                var snapshot = new List<LineCell>(targetLine);
                int snapshotCaretCol = caretCol;

                // Purge any legacy off-screen characters clipped past maxLineWidth before measuring or inserting
                // so invisible off-screen tails never get pulled onto the visible sheet when erasing/rewriting.
                TrimLineOverflowBeyondMaxWidth(targetLine, maxLineWidth, measureLineWidth, ref caretCol);
                var preInsertTrimmed = new List<LineCell>(targetLine);

                var newCell = new LineCell(ch, color, instrument, struckThrough, Erased: false);
                if (caretCol < targetLine.Count && targetLine[caretCol].Erased)
                {
                    targetLine[caretCol] = newCell;
                }
                else
                {
                    targetLine.Insert(caretCol, newCell);
                }

                int searchFrom = caretCol + 1;
                int padIdx = FindFirstErasedCell(targetLine, searchFrom);
                int postInsertGapEnd = padIdx >= 0 ? FindFirstNonErasedCell(targetLine, padIdx + 1) : -1;
                bool hasAnchorToStabilize = padIdx >= 0 &&
                                            postInsertGapEnd >= 0 &&
                                            !IsVisuallyEmptyRange(targetLine, postInsertGapEnd, targetLine.Count);

                float targetRightChunkX = 0f;
                if (hasAnchorToStabilize)
                {
                    string rightVisibleSig = BuildRightVisibleSignature(targetLine, postInsertGapEnd);
                    int trailingNonErasedCount = CountNonErasedFrom(targetLine, postInsertGapEnd);
                    int preGapEnd = FindIndexWithTrailingNonErasedCount(preInsertTrimmed, trailingNonErasedCount);
                    float preInsertRightX = MeasureCellsPrefixWidth(preInsertTrimmed, preGapEnd, measureLineWidth);
                    float preInsertTotalW = MeasureCellsWidth(preInsertTrimmed, measureLineWidth);

                    if (_anchorPageId == page.PageId &&
                        _anchorLineIndex == caretLine &&
                        _anchorRightVisibleSig == rightVisibleSig &&
                        _anchorLineWidth > 0f &&
                        _anchorLineWidth <= maxLineWidth)
                    {
                        targetRightChunkX = _anchorRightChunkX;
                    }
                    else
                    {
                        _anchorPageId = page.PageId;
                        _anchorLineIndex = caretLine;
                        _anchorRightVisibleSig = rightVisibleSig;
                        _anchorLineWidth = preInsertTotalW;
                        _anchorRightChunkX = preInsertRightX;
                        targetRightChunkX = preInsertRightX;
                    }

                    // Clear previous sub-glyph ExtraAdvancePx inside the active erased gap before recomputing
                    for (int g = padIdx; g < postInsertGapEnd; g++)
                    {
                        if (targetLine[g].Erased && targetLine[g].ExtraAdvancePx != 0f)
                        {
                            targetLine[g] = targetLine[g] with { ExtraAdvancePx = 0f };
                        }
                    }
                }
                else
                {
                    ResetLineWidthAnchor();
                }

                // Phase 1: Consume erased placeholders in the active gap (or further right if exceeding maxLineWidth)
                // whenever the prefix before the right-hand visible text exceeds targetRightChunkX or maxLineWidth.
                while (true)
                {
                    float curTotalWidth = MeasureCellsWidth(targetLine, measureLineWidth);
                    int curGapEnd = hasAnchorToStabilize && padIdx >= searchFrom
                        ? FindFirstNonErasedCell(targetLine, padIdx)
                        : -1;
                    float curRightX = curGapEnd >= 0
                        ? MeasureCellsPrefixWidth(targetLine, curGapEnd, measureLineWidth)
                        : curTotalWidth;

                    bool overMax = curTotalWidth > maxLineWidth;
                    bool overRightAnchor = hasAnchorToStabilize && curGapEnd >= 0 && curRightX > targetRightChunkX + 0.05f;
                    if (!overMax && !overRightAnchor)
                    {
                        break;
                    }

                    if (padIdx >= searchFrom && padIdx < targetLine.Count && targetLine[padIdx].Erased)
                    {
                        targetLine.RemoveAt(padIdx);
                        continue;
                    }

                    if (overMax)
                    {
                        int erasedIdx = FindFirstErasedCell(targetLine, searchFrom);
                        if (erasedIdx >= 0)
                        {
                            padIdx = erasedIdx;
                            targetLine.RemoveAt(erasedIdx);
                            continue;
                        }

                        if (targetLine.Count - 1 >= searchFrom &&
                            (targetLine[^1].Erased || targetLine[^1].Ch is ' ' or '\t'))
                        {
                            targetLine.RemoveAt(targetLine.Count - 1);
                            continue;
                        }
                    }

                    break;
                }

                // Phase 2 & 3: Fill whole-glyph deficit with ASCII spacers strictly <= targetRightChunkX, then lock
                // the exact sub-glyph pixel remainder into ExtraAdvancePx >= 0 so right-hand text moves 0.000 px.
                if (hasAnchorToStabilize && padIdx >= searchFrom && padIdx <= targetLine.Count)
                {
                    int newGapEnd = FindFirstNonErasedCell(targetLine, padIdx);
                    if (newGapEnd >= 0 && !IsVisuallyEmptyRange(targetLine, newGapEnd, targetLine.Count))
                    {
                        StabilizeErasedGapExact(
                            targetLine,
                            padIdx,
                            newGapEnd,
                            targetRightChunkX,
                            maxLineWidth,
                            measureLineWidth);
                    }
                }

                if (MeasureCellsWidth(targetLine, measureLineWidth) > maxLineWidth)
                {
                    lines[caretLine] = snapshot;
                    caretCol = snapshotCaretCol;
                    if (limitReason == TextInsertLimitReason.None)
                    {
                        limitReason = TextInsertLimitReason.LineWidthReached;
                    }
                    skipUntilNewline = true;
                    continue;
                }

                caretCol++;
                insertedCount++;
                if (!char.IsWhiteSpace(ch))
                {
                    visibleInsertedCount++;
                }
            }

            if (insertedCount > 0)
            {
                CommitDecomposedLines(page, lines, caretLine, caretCol);
                ClampToVisibleLines(page, safeMaxLines);
            }

            return insertedCount;
        }

        /// <summary>
        /// Attempts to delete the character before <see cref="CaretIndex"/> according to current erase permissions.
        /// Structural line breaks (<c>\n</c>) can always be removed when trailing; permanent pen ink in Realistic mode
        /// sets <paramref name="blockedByPermanentInk"/> = <c>true</c> unless an ink-capable eraser is active.
        /// </summary>
        public bool TryBackspace(
            NotebookPageContent page,
            bool canErasePencil,
            bool canErasePen,
            bool leaveScuffOnPenErase,
            out bool erasedPenInk,
            out bool blockedByPermanentInk)
        {
            ClampTo(page);
            erasedPenInk = false;
            blockedByPermanentInk = false;

            if (CaretIndex <= 0)
            {
                return false;
            }

            return TryRemoveAt(
                page,
                targetIndex: CaretIndex - 1,
                moveCaretLeftOnSuccess: true,
                canErasePencil,
                canErasePen,
                leaveScuffOnPenErase,
                out erasedPenInk,
                out blockedByPermanentInk);
        }

        public bool TryDeleteForward(
            NotebookPageContent page,
            bool canErasePencil,
            bool canErasePen,
            bool leaveScuffOnPenErase,
            out bool erasedPenInk,
            out bool blockedByPermanentInk)
        {
            ClampTo(page);
            erasedPenInk = false;
            blockedByPermanentInk = false;

            int total = GetTotalLength(page);
            if (CaretIndex >= total)
            {
                return false;
            }

            return TryRemoveAt(
                page,
                targetIndex: CaretIndex,
                moveCaretLeftOnSuccess: false,
                canErasePencil,
                canErasePen,
                leaveScuffOnPenErase,
                out erasedPenInk,
                out blockedByPermanentInk);
        }

        /// <summary>
        /// Crosses out (<c>IsStruckThrough = true</c>) the character or word immediately preceding <see cref="CaretIndex"/>
        /// so players in Realistic mode can cross out permanent pen mistakes.
        /// </summary>
        public int StrikeOutPreviousToken(NotebookPageContent page, bool wholeWord)
        {
            ClampTo(page);
            if (CaretIndex <= 0)
            {
                return 0;
            }

            string plain = page.GetPlainText();
            int end = CaretIndex;
            int start = end - 1;

            if (wholeWord)
            {
                while (start > 0 && char.IsWhiteSpace(plain[start]) && plain[start] != '\n')
                {
                    start--;
                }
                while (start > 0 && !char.IsWhiteSpace(plain[start - 1]))
                {
                    start--;
                }
            }

            int len = Math.Max(1, end - start);
            int struck = page.StrikeThroughRange(start, len);
            CaretIndex = start;
            return struck;
        }

        public void MoveHorizontal(NotebookPageContent page, int delta)
        {
            int total = GetTotalLength(page);
            CaretIndex = Math.Clamp(CaretIndex + delta, 0, total);
        }

        public void MoveToLineStart(NotebookPageContent page)
        {
            string plain = page.GetPlainText();
            CaretIndex = Math.Clamp(CaretIndex, 0, plain.Length);
            while (CaretIndex > 0 && plain[CaretIndex - 1] != '\n')
            {
                CaretIndex--;
            }
        }

        public void MoveToLineEnd(NotebookPageContent page)
        {
            string plain = page.GetPlainText();
            CaretIndex = Math.Clamp(CaretIndex, 0, plain.Length);
            while (CaretIndex < plain.Length && plain[CaretIndex] != '\n')
            {
                CaretIndex++;
            }
        }

        public void MoveVertical(NotebookPageContent page, int lineDelta)
        {
            if (lineDelta == 0)
            {
                return;
            }

            string plain = page.GetPlainText();
            CaretIndex = Math.Clamp(CaretIndex, 0, plain.Length);

            int curLineStart = CaretIndex;
            while (curLineStart > 0 && plain[curLineStart - 1] != '\n')
            {
                curLineStart--;
            }
            int column = CaretIndex - curLineStart;

            if (lineDelta < 0)
            {
                if (curLineStart == 0)
                {
                    CaretIndex = 0;
                    return;
                }

                int prevLineEnd = curLineStart - 1;
                int prevLineStart = prevLineEnd;
                while (prevLineStart > 0 && plain[prevLineStart - 1] != '\n')
                {
                    prevLineStart--;
                }
                CaretIndex = Math.Min(prevLineEnd, prevLineStart + column);
            }
            else
            {
                int curLineEnd = CaretIndex;
                while (curLineEnd < plain.Length && plain[curLineEnd] != '\n')
                {
                    curLineEnd++;
                }
                if (curLineEnd >= plain.Length)
                {
                    CaretIndex = plain.Length;
                    return;
                }

                int nextLineStart = curLineEnd + 1;
                int nextLineEnd = nextLineStart;
                while (nextLineEnd < plain.Length && plain[nextLineEnd] != '\n')
                {
                    nextLineEnd++;
                }
                CaretIndex = Math.Min(nextLineEnd, nextLineStart + column);
            }
        }

        /// <summary>
        /// Formats the page's runs into safe Unity RichText markup with an inline blinking caret at <see cref="CaretIndex"/>.
        /// </summary>
        public string BuildRichTextMarkup(NotebookPageContent page, bool showCaret)
        {
            ClampTo(page);
            var sb = new StringBuilder(256);
            int globalIdx = 0;
            bool caretPlaced = false;

            foreach (NotebookTextRun run in page.TextRuns)
            {
                if (string.IsNullOrEmpty(run.Text))
                {
                    continue;
                }

                string colorHex = run.IsErased ? "#00000000" : GetRichTextHex(run.Color);
                sb.Append("<color=").Append(colorHex).Append('>');

                foreach (char ch in run.Text)
                {
                    if (showCaret && !caretPlaced && globalIdx == CaretIndex)
                    {
                        sb.Append("<color=#8A4B18>|</color>");
                        caretPlaced = true;
                    }

                    AppendEscapedRichChar(sb, ch, struckThrough: !run.IsErased && run.IsStruckThrough);
                    globalIdx++;
                }

                sb.Append("</color>");
            }

            if (showCaret && !caretPlaced)
            {
                sb.Append("<color=#8A4B18>|</color>");
            }

            return sb.ToString();
        }

        /// <summary>
        /// Decomposes visible runs of <paramref name="page"/> into positioned single-line RichText chunks so
        /// visible segments following an <see cref="NotebookTextRun.IsErased"/> gap render at their exact
        /// sub-glyph anchored pixel X coordinate (<c>0.0 px</c> horizontal oscillation while typing).
        /// </summary>
        public void BuildSegmentedRenderChunks(
            NotebookPageContent page,
            int maxVisibleLines,
            Func<string, float> measureLineWidth,
            List<NotebookRenderedChunk> destination)
        {
            destination.Clear();
            int safeMaxLines = Math.Max(1, maxVisibleLines);
            List<List<LineCell>> lines = DecomposePageLines(page, targetCaretIndex: 0, out _, out _);
            int lineLimit = Math.Min(lines.Count, safeMaxLines);
            var sb = new StringBuilder(128);
            var plainSb = new StringBuilder(128);

            for (int lineIdx = 0; lineIdx < lineLimit; lineIdx++)
            {
                List<LineCell> line = lines[lineIdx];
                if (line.Count == 0 || IsVisuallyEmptyLine(line))
                {
                    continue;
                }

                if (FindFirstErasedCell(line, 0) < 0)
                {
                    string fullLineMarkup = FormatVisibleRangeMarkup(line, 0, line.Count, sb);
                    if (fullLineMarkup.Length > 0)
                    {
                        destination.Add(new NotebookRenderedChunk(lineIdx, 0f, fullLineMarkup));
                    }
                    continue;
                }

                plainSb.Clear();
                for (int i = 0; i < line.Count; i++)
                {
                    plainSb.Append(line[i].Ch);
                }
                string linePlain = plainSb.ToString();

                float cumulativeExtraBefore = 0f;
                int col = 0;
                while (col < line.Count)
                {
                    if (line[col].Erased)
                    {
                        cumulativeExtraBefore += line[col].ExtraAdvancePx;
                        col++;
                        continue;
                    }

                    int chunkStart = col;
                    while (col < line.Count && !line[col].Erased)
                    {
                        col++;
                    }
                    int chunkEnd = col;

                    if (IsVisuallyEmptyRange(line, chunkStart, chunkEnd))
                    {
                        continue;
                    }

                    float basePrefixW = chunkStart == 0
                        ? 0f
                        : NotebookPageBounds.MeasureLayoutPrefixWidth(linePlain[..chunkStart], measureLineWidth);
                    float localX = MathF.Max(0f, basePrefixW + cumulativeExtraBefore);
                    string chunkMarkup = FormatVisibleRangeMarkup(line, chunkStart, chunkEnd, sb);
                    if (chunkMarkup.Length > 0)
                    {
                        destination.Add(new NotebookRenderedChunk(lineIdx, localX, chunkMarkup));
                    }
                }
            }
        }

        private static string FormatVisibleRangeMarkup(
            List<LineCell> line,
            int startInclusive,
            int endExclusive,
            StringBuilder sb)
        {
            sb.Clear();
            int idx = startInclusive;
            while (idx < endExclusive)
            {
                InkColor runColor = line[idx].Color;
                sb.Append("<color=").Append(GetRichTextHex(runColor)).Append('>');
                while (idx < endExclusive && line[idx].Color == runColor)
                {
                    AppendEscapedRichChar(sb, line[idx].Ch, struckThrough: line[idx].Struck);
                    idx++;
                }
                sb.Append("</color>");
            }
            return sb.ToString();
        }

        public static string GetRichTextHex(InkColor color) => color switch
        {
            InkColor.Graphite => "#46494E",
            InkColor.Black => "#181A1D",
            InkColor.Blue => "#193E7A",
            InkColor.Red => "#9E1E24",
            InkColor.Green => "#195E34",
            _ => "#222222"
        };

        public static int GetTotalLength(NotebookPageContent page)
        {
            int sum = 0;
            foreach (NotebookTextRun r in page.TextRuns)
            {
                sum += r.Text.Length;
            }
            return sum;
        }

        private bool TryRemoveAt(
            NotebookPageContent page,
            int targetIndex,
            bool moveCaretLeftOnSuccess,
            bool canErasePencil,
            bool canErasePen,
            bool leaveScuffOnPenErase,
            out bool erasedPenInk,
            out bool blockedByPermanentInk)
        {
            erasedPenInk = false;
            blockedByPermanentInk = false;

            // Locate the targeted character and its run
            int pos = 0;
            char targetChar = '\0';
            WritingInstrumentKind targetInst = WritingInstrumentKind.Pencil;
            bool targetErased = false;
            bool found = false;

            foreach (NotebookTextRun run in page.TextRuns)
            {
                if (targetIndex < pos + run.Text.Length)
                {
                    targetChar = run.Text[targetIndex - pos];
                    targetInst = run.Instrument;
                    targetErased = run.IsErased;
                    found = true;
                    break;
                }
                pos += run.Text.Length;
            }

            if (!found)
            {
                return false;
            }

            bool isStructuralWhitespace = targetErased || targetChar is '\n' or '\r' or ' ' or '\t';
            if (!isStructuralWhitespace)
            {
                bool allowed = (targetInst == WritingInstrumentKind.Pencil && canErasePencil)
                            || (targetInst == WritingInstrumentKind.Pen && canErasePen);
                if (!allowed)
                {
                    blockedByPermanentInk = targetInst == WritingInstrumentKind.Pen;
                    return false;
                }
            }

            // Rebuild runs skipping targetIndex
            var rebuilt = new List<NotebookTextRun>(page.TextRuns.Count);
            int cur = 0;
            foreach (NotebookTextRun run in page.TextRuns)
            {
                int end = cur + run.Text.Length;
                if (targetIndex >= cur && targetIndex < end)
                {
                    int local = targetIndex - cur;
                    if (local > 0)
                    {
                        AppendCoalesced(
                            rebuilt,
                            run.Text[..local],
                            run.Color,
                            run.Instrument,
                            run.IsStruckThrough,
                            run.IsErased,
                            run.IsErased ? run.ExtraAdvancePx : 0f);
                    }
                    if (local + 1 < run.Text.Length)
                    {
                        AppendCoalesced(
                            rebuilt,
                            run.Text[(local + 1)..],
                            run.Color,
                            run.Instrument,
                            run.IsStruckThrough,
                            run.IsErased,
                            local == 0 && run.IsErased ? run.ExtraAdvancePx : 0f);
                    }
                }
                else
                {
                    AppendCoalesced(
                        rebuilt,
                        run.Text,
                        run.Color,
                        run.Instrument,
                        run.IsStruckThrough,
                        run.IsErased,
                        run.IsErased ? run.ExtraAdvancePx : 0f);
                }
                cur = end;
            }

            page.TextRuns = rebuilt;
            if (moveCaretLeftOnSuccess)
            {
                CaretIndex = Math.Max(0, CaretIndex - 1);
            }
            page.TrimTrailingErasedPlaceholders();
            ClampTo(page);
            ResetLineWidthAnchor();

            if (!isStructuralWhitespace && targetInst == WritingInstrumentKind.Pen)
            {
                erasedPenInk = true;
                if (leaveScuffOnPenErase)
                {
                    // Estimate approximate normalized position on page from character index for realistic paper scuff
                    int total = Math.Max(1, GetTotalLength(page));
                    float approxY = Math.Clamp(0.06f + (targetIndex / 65) * 0.045f, 0.05f, 0.92f);
                    float approxX = Math.Clamp(0.10f + ((targetIndex % 65) / 65f) * 0.80f, 0.10f, 0.92f);
                    page.AddScuffMark(approxX, approxY, radius: 0.028f, intensity: 0.38f);
                    _ = total;
                }
            }

            return true;
        }

        private static void AppendCoalesced(
            List<NotebookTextRun> list,
            string text,
            InkColor color,
            WritingInstrumentKind instrument,
            bool struck,
            bool isErased = false,
            float extraAdvancePx = 0f)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            float safeExtra = isErased && float.IsFinite(extraAdvancePx) ? extraAdvancePx : 0f;

            if (list.Count > 0)
            {
                NotebookTextRun last = list[^1];
                if (last.Color == color &&
                    last.Instrument == instrument &&
                    last.IsStruckThrough == struck &&
                    last.IsErased == isErased)
                {
                    last.Text += text;
                    if (isErased)
                    {
                        last.ExtraAdvancePx += safeExtra;
                    }
                    return;
                }
            }

            list.Add(new NotebookTextRun
            {
                Text = text,
                Color = color,
                Instrument = instrument,
                IsStruckThrough = struck,
                IsErased = isErased,
                ExtraAdvancePx = safeExtra
            });
        }

        private static void AppendEscapedRichChar(StringBuilder sb, char ch, bool struckThrough)
        {
            // Zero-width space breaks Unity RichText tag parsing safely so '<' and '>' render literally
            if (ch == '<')
            {
                sb.Append("<\u200B");
            }
            else if (ch == '>')
            {
                sb.Append("\u200B>");
            }
            else
            {
                sb.Append(ch);
            }

            // Combining long stroke overlay renders crisp strikethrough on printable characters in Unity IMGUI
            if (struckThrough && ch is not '\n' and not '\r')
            {
                sb.Append('\u0336');
            }
        }

        private static List<List<LineCell>> DecomposePageLines(
            NotebookPageContent page,
            int targetCaretIndex,
            out int caretLine,
            out int caretCol)
        {
            var lines = new List<List<LineCell>> { new() };
            caretLine = 0;
            caretCol = 0;
            bool caretResolved = false;
            int globalIdx = 0;

            foreach (NotebookTextRun run in page.TextRuns)
            {
                if (string.IsNullOrEmpty(run.Text))
                {
                    continue;
                }

                for (int i = 0; i < run.Text.Length; i++)
                {
                    if (!caretResolved && globalIdx == targetCaretIndex)
                    {
                        caretLine = lines.Count - 1;
                        caretCol = lines[^1].Count;
                        caretResolved = true;
                    }

                    char ch = run.Text[i];
                    globalIdx++;

                    if (ch == '\r')
                    {
                        continue;
                    }

                    if (ch == '\n')
                    {
                        lines.Add(new List<LineCell>());
                    }
                    else
                    {
                        float cellExtra = run.IsErased && i == 0 ? run.ExtraAdvancePx : 0f;
                        lines[^1].Add(new LineCell(ch, run.Color, run.Instrument, run.IsStruckThrough, run.IsErased, cellExtra));
                    }
                }
            }

            if (!caretResolved)
            {
                caretLine = lines.Count - 1;
                caretCol = lines[^1].Count;
            }

            return lines;
        }

        private void CommitDecomposedLines(
            NotebookPageContent page,
            List<List<LineCell>> lines,
            int caretLine,
            int caretCol)
        {
            var rebuilt = new List<NotebookTextRun>(Math.Max(4, page.TextRuns.Count + 2));
            int newCaretIndex = 0;
            int clampedCaretLine = Math.Clamp(caretLine, 0, Math.Max(0, lines.Count - 1));

            for (int lineIdx = 0; lineIdx < lines.Count; lineIdx++)
            {
                if (lineIdx > 0)
                {
                    AppendCoalesced(
                        rebuilt,
                        "\n",
                        rebuilt.Count > 0 && !rebuilt[^1].IsErased ? rebuilt[^1].Color : InkColor.Graphite,
                        rebuilt.Count > 0 && !rebuilt[^1].IsErased ? rebuilt[^1].Instrument : WritingInstrumentKind.Pencil,
                        struck: false,
                        isErased: false);

                    if (lineIdx <= clampedCaretLine)
                    {
                        newCaretIndex++;
                    }
                }

                List<LineCell> line = lines[lineIdx];
                TrimTrailingErasedInLine(line);

                if (lineIdx < clampedCaretLine)
                {
                    newCaretIndex += line.Count;
                }
                else if (lineIdx == clampedCaretLine)
                {
                    newCaretIndex += Math.Clamp(caretCol, 0, line.Count);
                }

                for (int c = 0; c < line.Count; c++)
                {
                    LineCell cell = line[c];
                    AppendCoalesced(
                        rebuilt,
                        cell.Ch.ToString(),
                        cell.Color,
                        cell.Instrument,
                        cell.Struck,
                        cell.Erased,
                        cell.Erased ? cell.ExtraAdvancePx : 0f);
                }
            }

            page.TextRuns = rebuilt;
            CaretIndex = Math.Clamp(newCaretIndex, 0, GetTotalLength(page));
        }

        private static void SplitLineAtCaret(List<List<LineCell>> lines, int caretLine, int caretCol)
        {
            List<LineCell> curLine = lines[caretLine];
            int safeCol = Math.Clamp(caretCol, 0, curLine.Count);
            var rightPart = curLine.GetRange(safeCol, curLine.Count - safeCol);
            curLine.RemoveRange(safeCol, curLine.Count - safeCol);
            TrimTrailingErasedInLine(curLine);
            TrimTrailingErasedInLine(rightPart);
            lines.Insert(caretLine + 1, rightPart);
        }

        private static void TrimLineOverflowBeyondMaxWidth(
            List<LineCell> line,
            float maxLineWidth,
            Func<string, float> measureLineWidth,
            ref int caretCol)
        {
            if (line.Count == 0 || maxLineWidth <= 1f)
            {
                return;
            }

            bool removedAny = false;
            while (line.Count > 0 && MeasureCellsWidth(line, measureLineWidth) > maxLineWidth)
            {
                line.RemoveAt(line.Count - 1);
                removedAny = true;
            }

            if (removedAny)
            {
                TrimTrailingErasedInLine(line);
                caretCol = Math.Clamp(caretCol, 0, line.Count);
            }
        }

        private static void TrimTrailingErasedInLine(List<LineCell> line)
        {
            int lastVisible = -1;
            for (int i = line.Count - 1; i >= 0; i--)
            {
                if (!line[i].Erased && !char.IsWhiteSpace(line[i].Ch))
                {
                    lastVisible = i;
                    break;
                }
            }

            int firstTrailingErased = -1;
            for (int i = lastVisible + 1; i < line.Count; i++)
            {
                if (line[i].Erased)
                {
                    firstTrailingErased = i;
                    break;
                }
            }

            if (firstTrailingErased >= 0)
            {
                line.RemoveRange(firstTrailingErased, line.Count - firstTrailingErased);
            }
        }

        private static bool IsVisuallyEmptyLine(List<LineCell> line) =>
            IsVisuallyEmptyRange(line, 0, line.Count);

        private static bool IsVisuallyEmptyRange(List<LineCell> line, int startInclusive, int endExclusive)
        {
            for (int i = Math.Max(0, startInclusive); i < Math.Min(line.Count, endExclusive); i++)
            {
                if (!line[i].Erased && !char.IsWhiteSpace(line[i].Ch))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool HasAnyVisuallyNonEmptyLine(List<List<LineCell>> lines, int startLine, int maxLineExclusive)
        {
            for (int i = Math.Max(0, startLine); i < Math.Min(lines.Count, maxLineExclusive); i++)
            {
                if (!IsVisuallyEmptyLine(lines[i]))
                {
                    return true;
                }
            }
            return false;
        }

        private static int FindFirstVisuallyEmptyLine(List<List<LineCell>> lines, int startLine, int maxLineExclusive)
        {
            for (int i = Math.Max(0, startLine); i < Math.Min(lines.Count, maxLineExclusive); i++)
            {
                if (IsVisuallyEmptyLine(lines[i]))
                {
                    return i;
                }
            }
            return -1;
        }

        private static string BuildRightVisibleSignature(List<LineCell> line, int startCol)
        {
            var sb = new StringBuilder(Math.Max(0, line.Count - startCol));
            for (int i = Math.Max(0, startCol); i < line.Count; i++)
            {
                if (!line[i].Erased)
                {
                    sb.Append(line[i].Ch);
                }
            }
            return sb.ToString();
        }

        private static void StabilizeErasedGapExact(
            List<LineCell> targetLine,
            int padIdx,
            int gapEnd,
            float targetRightChunkX,
            float maxLineWidth,
            Func<string, float> measureLineWidth)
        {
            // Phase 2: Insert ASCII spacers strictly from below (<= targetRightChunkX) to keep plain-text spacing close
            const int maxSpacers = 8;
            for (int step = 0; step < maxSpacers; step++)
            {
                float curRightX = MeasureCellsPrefixWidth(targetLine, gapEnd, measureLineWidth);
                if (targetRightChunkX - curRightX <= 0.25f)
                {
                    break;
                }

                char bestSpacer = '\0';
                float bestRightX = curRightX;

                targetLine.Insert(
                    padIdx,
                    new LineCell('.', InkColor.Graphite, WritingInstrumentKind.Pencil, Struck: false, Erased: true));
                int candidateGapEnd = gapEnd + 1;

                for (int c = 0; c < ErasedSpacerCandidates.Length; c++)
                {
                    char cand = ErasedSpacerCandidates[c];
                    targetLine[padIdx] = new LineCell(
                        cand,
                        InkColor.Graphite,
                        WritingInstrumentKind.Pencil,
                        Struck: false,
                        Erased: true);

                    float candTotalW = MeasureCellsWidth(targetLine, measureLineWidth);
                    float candRightX = MeasureCellsPrefixWidth(targetLine, candidateGapEnd, measureLineWidth);
                    if (candTotalW > maxLineWidth ||
                        candRightX > targetRightChunkX + 0.02f ||
                        candRightX <= curRightX + 0.05f)
                    {
                        continue;
                    }

                    if (candRightX > bestRightX)
                    {
                        bestRightX = candRightX;
                        bestSpacer = cand;
                    }
                }

                if (bestSpacer == '\0')
                {
                    targetLine.RemoveAt(padIdx);
                    break;
                }

                targetLine[padIdx] = new LineCell(
                    bestSpacer,
                    InkColor.Graphite,
                    WritingInstrumentKind.Pencil,
                    Struck: false,
                    Erased: true);
                gapEnd = candidateGapEnd;
            }

            // Phase 3: Lock the exact remaining sub-glyph pixel offset into ExtraAdvancePx (0.000 px jitter)
            float finalRightX = MeasureCellsPrefixWidth(targetLine, gapEnd, measureLineWidth);
            float deficit = targetRightChunkX - finalRightX;
            if (deficit <= 0.02f)
            {
                return;
            }

            float currentTotal = MeasureCellsWidth(targetLine, measureLineWidth);
            float maxAllowedExtra = MathF.Max(0f, maxLineWidth - currentTotal);
            float clampedDeficit = MathF.Min(deficit, maxAllowedExtra);
            if (clampedDeficit <= 0.02f)
            {
                return;
            }

            if (padIdx < gapEnd && targetLine[padIdx].Erased)
            {
                LineCell existing = targetLine[padIdx];
                targetLine[padIdx] = existing with { ExtraAdvancePx = existing.ExtraAdvancePx + clampedDeficit };
            }
        }

        private static int CountNonErasedFrom(List<LineCell> line, int startCol)
        {
            int count = 0;
            for (int i = Math.Max(0, startCol); i < line.Count; i++)
            {
                if (!line[i].Erased)
                {
                    count++;
                }
            }
            return count;
        }

        private static int FindIndexWithTrailingNonErasedCount(List<LineCell> line, int targetNonErasedCount)
        {
            if (targetNonErasedCount <= 0)
            {
                return line.Count;
            }

            int seen = 0;
            for (int i = line.Count - 1; i >= 0; i--)
            {
                if (!line[i].Erased)
                {
                    seen++;
                    if (seen == targetNonErasedCount)
                    {
                        return i;
                    }
                }
            }
            return 0;
        }

        private static int FindFirstNonErasedCell(List<LineCell> line, int startCol)
        {
            for (int i = Math.Max(0, startCol); i < line.Count; i++)
            {
                if (!line[i].Erased)
                {
                    return i;
                }
            }
            return -1;
        }

        private static int FindFirstErasedCell(List<LineCell> line, int startCol)
        {
            for (int i = Math.Max(0, startCol); i < line.Count; i++)
            {
                if (line[i].Erased)
                {
                    return i;
                }
            }
            return -1;
        }

        private static float MeasureCellsPrefixWidth(
            List<LineCell> line,
            int endExclusive,
            Func<string, float> measureLineWidth)
        {
            int count = Math.Clamp(endExclusive, 0, line.Count);
            if (count == 0)
            {
                return 0f;
            }

            var sb = new StringBuilder(count);
            float extraSum = 0f;
            for (int i = 0; i < count; i++)
            {
                sb.Append(line[i].Ch);
                if (line[i].Erased)
                {
                    extraSum += line[i].ExtraAdvancePx;
                }
            }

            float baseWidth = NotebookPageBounds.MeasureLayoutPrefixWidth(sb.ToString(), measureLineWidth);
            return MathF.Max(0f, baseWidth + extraSum);
        }

        private static float MeasureCellsWidth(List<LineCell> line, Func<string, float> measureLineWidth) =>
            MeasureCellsPrefixWidth(line, line.Count, measureLineWidth);
    }
}
