using System.Text;

namespace StationeryPack.Core
{
    /// <summary>
    /// Pure IL2CPP-safe text cursor and RichText formatter operating directly on <see cref="NotebookPageContent"/>
    /// without relying on stripped <c>UnityEngine.TextEditor</c> methods.
    /// </summary>
    public sealed class NotebookTextCursor
    {
        public int CaretIndex { get; private set; }

        public void ResetToEnd(NotebookPageContent? page)
        {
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

        /// <summary>
        /// Inserts text at <see cref="CaretIndex"/> using the active pigment and instrument, coalescing adjacent compatible runs.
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

            ClampTo(page);
            int totalLen = GetTotalLength(page);

            if (CaretIndex == totalLen)
            {
                page.AppendText(text, color, instrument, struckThrough);
                CaretIndex += text.Length;
                return;
            }

            var rebuilt = new List<NotebookTextRun>(page.TextRuns.Count + 2);
            int pos = 0;
            bool inserted = false;

            foreach (NotebookTextRun run in page.TextRuns)
            {
                int runEnd = pos + run.Text.Length;
                if (!inserted && CaretIndex >= pos && CaretIndex <= runEnd)
                {
                    int splitOffset = CaretIndex - pos;
                    if (splitOffset > 0)
                    {
                        AppendCoalesced(rebuilt, run.Text[..splitOffset], run.Color, run.Instrument, run.IsStruckThrough, run.IsErased);
                    }

                    AppendCoalesced(rebuilt, text, color, instrument, struckThrough, isErased: false);
                    inserted = true;

                    if (splitOffset < run.Text.Length)
                    {
                        AppendCoalesced(rebuilt, run.Text[splitOffset..], run.Color, run.Instrument, run.IsStruckThrough, run.IsErased);
                    }
                }
                else
                {
                    AppendCoalesced(rebuilt, run.Text, run.Color, run.Instrument, run.IsStruckThrough, run.IsErased);
                }

                pos = runEnd;
            }

            if (!inserted)
            {
                AppendCoalesced(rebuilt, text, color, instrument, struckThrough, isErased: false);
            }

            page.TextRuns = rebuilt;
            CaretIndex += text.Length;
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
                        AppendCoalesced(rebuilt, run.Text[..local], run.Color, run.Instrument, run.IsStruckThrough, run.IsErased);
                    }
                    if (local + 1 < run.Text.Length)
                    {
                        AppendCoalesced(rebuilt, run.Text[(local + 1)..], run.Color, run.Instrument, run.IsStruckThrough, run.IsErased);
                    }
                }
                else
                {
                    AppendCoalesced(rebuilt, run.Text, run.Color, run.Instrument, run.IsStruckThrough, run.IsErased);
                }
                cur = end;
            }

            page.TextRuns = rebuilt;
            if (moveCaretLeftOnSuccess)
            {
                CaretIndex = Math.Max(0, CaretIndex - 1);
            }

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
            bool isErased = false)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (list.Count > 0)
            {
                NotebookTextRun last = list[^1];
                if (last.Color == color &&
                    last.Instrument == instrument &&
                    last.IsStruckThrough == struck &&
                    last.IsErased == isErased)
                {
                    last.Text += text;
                    return;
                }
            }

            list.Add(new NotebookTextRun
            {
                Text = text,
                Color = color,
                Instrument = instrument,
                IsStruckThrough = struck,
                IsErased = isErased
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
    }
}
