using System.Text;

namespace StationeryPack.Core
{
    /// <summary>
    /// Supported ink and graphite pigments used inside the notebook and on torn pages.
    /// </summary>
    public enum InkColor
    {
        Graphite = 0,
        Black = 1,
        Blue = 2,
        Red = 3,
        Green = 4
    }

    /// <summary>
    /// Distinguishes erasable graphite pencil marks from permanent ballpoint pen ink.
    /// </summary>
    public enum WritingInstrumentKind
    {
        Pencil = 0,
        Pen = 1
    }

    /// <summary>
    /// Normalized 2D coordinate in page space (<c>[0..1]</c> across width and height).
    /// </summary>
    public readonly record struct PagePoint(float X, float Y)
    {
        public float DistanceSquaredTo(PagePoint other)
        {
            float dx = X - other.X;
            float dy = Y - other.Y;
            return dx * dx + dy * dy;
        }

        public float DistanceTo(PagePoint other) => MathF.Sqrt(DistanceSquaredTo(other));
    }

    /// <summary>
    /// Contiguous run of typed characters sharing the same pigment, instrument kind, strikethrough, and erased mask state.
    /// </summary>
    public sealed class NotebookTextRun
    {
        public string Text { get; set; } = string.Empty;
        public InkColor Color { get; set; } = InkColor.Graphite;
        public WritingInstrumentKind Instrument { get; set; } = WritingInstrumentKind.Pencil;
        public bool IsStruckThrough { get; set; }

        /// <summary>
        /// When true, characters are rendered completely transparent (<c>#00000000</c>) so erasing text with
        /// the mouse eraser preserves exact 0-pixel glyph advances for all remaining characters on the line.
        /// </summary>
        public bool IsErased { get; set; }

        /// <summary>
        /// Sub-glyph horizontal pixel adjustment applied to an <see cref="IsErased"/> gap run so visible text
        /// to the right stays locked at its exact pixel X coordinate (<c>0.0 px</c> sawtooth jitter) while typing.
        /// </summary>
        public float ExtraAdvancePx { get; set; }

        public NotebookTextRun Clone() => new()
        {
            Text = Text,
            Color = Color,
            Instrument = Instrument,
            IsStruckThrough = IsStruckThrough,
            IsErased = IsErased,
            ExtraAdvancePx = IsErased ? ExtraAdvancePx : 0f
        };
    }

    /// <summary>
    /// Single freehand polyline stroke drawn on a page (for sketches, diagrams, or manual pen cross-outs).
    /// </summary>
    public sealed class InkStroke
    {
        public InkColor Color { get; set; } = InkColor.Graphite;
        public WritingInstrumentKind Instrument { get; set; } = WritingInstrumentKind.Pencil;
        public float Thickness { get; set; } = 2f;
        public List<PagePoint> Points { get; set; } = new();

        /// <summary>
        /// Computes total polyline length in normalized page coordinates.
        /// </summary>
        public float ComputeNormalizedLength()
        {
            if (Points.Count < 2)
            {
                return 0f;
            }

            float length = 0f;
            for (int i = 1; i < Points.Count; i++)
            {
                length += Points[i - 1].DistanceTo(Points[i]);
            }

            return length;
        }

        public InkStroke Clone() => new()
        {
            Color = Color,
            Instrument = Instrument,
            Thickness = Thickness,
            Points = new List<PagePoint>(Points)
        };
    }

    /// <summary>
    /// Subtle scuffed paper-fiber patch left when abrasive sand eraser scrapes ballpoint pen ink in Realistic mode.
    /// </summary>
    public readonly record struct PaperScuffMark(float X, float Y, float Radius, float Intensity);

    /// <summary>
    /// Represents all written text, freehand strokes, and paper wear on a single notebook or torn page.
    /// </summary>
    public sealed class NotebookPageContent
    {
        public string PageId { get; set; } = Guid.NewGuid().ToString("N");
        public List<NotebookTextRun> TextRuns { get; set; } = new();
        public List<InkStroke> Strokes { get; set; } = new();
        public List<PaperScuffMark> ScuffMarks { get; set; } = new();

        public bool IsEmpty =>
            Strokes.Count == 0 &&
            TextRuns.All(r => string.IsNullOrEmpty(r.Text) || r.IsErased);

        /// <summary>
        /// Appends typed text using the specified instrument and color, coalescing adjacent compatible runs.
        /// </summary>
        public void AppendText(
            string text,
            InkColor color,
            WritingInstrumentKind instrument,
            bool struckThrough = false,
            bool isErased = false,
            float extraAdvancePx = 0f)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            float safeExtra = isErased && float.IsFinite(extraAdvancePx) ? extraAdvancePx : 0f;

            if (TextRuns.Count > 0)
            {
                NotebookTextRun last = TextRuns[^1];
                if (last.Color == color &&
                    last.Instrument == instrument &&
                    last.IsStruckThrough == struckThrough &&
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

            TextRuns.Add(new NotebookTextRun
            {
                Text = text,
                Color = color,
                Instrument = instrument,
                IsStruckThrough = struckThrough,
                IsErased = isErased,
                ExtraAdvancePx = safeExtra
            });
        }

        /// <summary>
        /// Returns <c>true</c> if any non-empty run on this page is marked <see cref="NotebookTextRun.IsErased"/>.
        /// </summary>
        public bool HasAnyErasedRuns()
        {
            for (int i = 0; i < TextRuns.Count; i++)
            {
                if (TextRuns[i].IsErased && !string.IsNullOrEmpty(TextRuns[i].Text))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Sums <see cref="NotebookTextRun.ExtraAdvancePx"/> across all <see cref="NotebookTextRun.IsErased"/>
        /// runs that lie on the same logical line strictly before <paramref name="caretIndex"/>.
        /// </summary>
        public float GetCumulativeExtraAdvanceOnLineBefore(int caretIndex)
        {
            if (caretIndex <= 0 || TextRuns.Count == 0)
            {
                return 0f;
            }

            float lineExtra = 0f;
            int globalIdx = 0;
            for (int r = 0; r < TextRuns.Count; r++)
            {
                NotebookTextRun run = TextRuns[r];
                string text = run.Text;
                if (string.IsNullOrEmpty(text))
                {
                    continue;
                }

                for (int i = 0; i < text.Length; i++)
                {
                    if (globalIdx >= caretIndex)
                    {
                        return lineExtra;
                    }

                    char ch = text[i];
                    globalIdx++;

                    if (ch == '\n')
                    {
                        lineExtra = 0f;
                    }
                    else if (run.IsErased && i == 0)
                    {
                        lineExtra += run.ExtraAdvancePx;
                    }
                }
            }

            return lineExtra;
        }

        /// <summary>
        /// Concatenates visible runs into plain text for clipboard copy, previews, and cursor indexing,
        /// replacing erased placeholder characters with spaces (preserving exact character length).
        /// </summary>
        public string GetPlainText()
        {
            if (TextRuns.Count == 0)
            {
                return string.Empty;
            }

            if (TextRuns.Count == 1 && !TextRuns[0].IsErased)
            {
                return TextRuns[0].Text;
            }

            var sb = new StringBuilder();
            foreach (NotebookTextRun run in TextRuns)
            {
                if (!run.IsErased)
                {
                    sb.Append(run.Text);
                }
                else
                {
                    for (int i = 0; i < run.Text.Length; i++)
                    {
                        char ch = run.Text[i];
                        sb.Append(ch is '\n' or '\r' ? ch : ' ');
                    }
                }
            }
            return sb.ToString();
        }

        /// <summary>
        /// Returns the raw underlying glyph text (including invisible erased placeholder glyphs)
        /// so horizontal font-width measurements match rendered <c>GUI.Label</c> positions with 0-pixel drift.
        /// </summary>
        public string GetLayoutText()
        {
            if (TextRuns.Count == 0)
            {
                return string.Empty;
            }

            if (TextRuns.Count == 1)
            {
                return TextRuns[0].Text;
            }

            var sb = new StringBuilder();
            foreach (NotebookTextRun run in TextRuns)
            {
                sb.Append(run.Text);
            }
            return sb.ToString();
        }

        /// <summary>
        /// Marks a character range <c>[startIndex, startIndex + length)</c> as struck through (crossing out text).
        /// </summary>
        public int StrikeThroughRange(int startIndex, int length)
        {
            if (length <= 0 || TextRuns.Count == 0)
            {
                return 0;
            }

            return TransformCharacterRange(
                startIndex,
                length,
                canModify: static (_, ch) => ch is not '\n' and not '\r',
                transform: static (_, color, inst, _) => ('\0', color, inst, true, keepOriginalChar: true),
                out _);
        }

        /// <summary>
        /// Erases characters in <c>[startIndex, startIndex + length)</c> according to instrument erase permissions.
        /// Disallowed characters (e.g. Pen ink under a regular rubber eraser in Realistic mode) remain intact.
        /// </summary>
        public int EraseTextRange(
            int startIndex,
            int length,
            bool canErasePencil,
            bool canErasePen,
            bool leaveScuffOnPenErase,
            PagePoint scuffHintPosition,
            out bool erasedAnyPenInk)
        {
            erasedAnyPenInk = false;
            if (length <= 0 || TextRuns.Count == 0 || (!canErasePencil && !canErasePen))
            {
                return 0;
            }

            int modified = TransformCharacterRange(
                startIndex,
                length,
                canModify: (inst, ch) =>
                    ch != '\n' && ch != '\r' &&
                    ((inst == WritingInstrumentKind.Pencil && canErasePencil) ||
                     (inst == WritingInstrumentKind.Pen && canErasePen)),
                transform: static (_, color, inst, _) => ('\0', color, inst, false, keepOriginalChar: false),
                out erasedAnyPenInk);

            if (erasedAnyPenInk && leaveScuffOnPenErase)
            {
                AddScuffMark(scuffHintPosition.X, scuffHintPosition.Y, radius: 0.045f, intensity: 0.40f);
            }

            return modified;
        }

        /// <summary>
        /// Masks targeted visible characters hit by the mouse eraser as invisible (<c>IsErased = true</c>)
        /// so remaining letters stay anchored at their exact 0-pixel coordinates without shifting left or right,
        /// trims trailing blank/erased placeholders at line ends, and respects Realistic/Simplified ink rules.
        /// </summary>
        public int EraseTextInPlaceAt(
            IReadOnlyList<int> hitIndices,
            bool canErasePencil,
            bool canErasePen,
            bool leaveScuffOnPenErase,
            PagePoint scuffCenter,
            float scuffRadius,
            out int erasedPencilChars,
            out int erasedPenChars,
            out bool blockedByPermanentPen)
        {
            erasedPencilChars = 0;
            erasedPenChars = 0;
            blockedByPermanentPen = false;

            if (hitIndices == null || hitIndices.Count == 0 || TextRuns.Count == 0)
            {
                return 0;
            }

            var targetSet = new HashSet<int>(hitIndices);
            var rebuilt = new List<NotebookTextRun>(TextRuns.Count + 4);
            int globalIdx = 0;
            int totalErased = 0;

            foreach (NotebookTextRun run in TextRuns)
            {
                if (string.IsNullOrEmpty(run.Text))
                {
                    continue;
                }

                if (run.IsErased)
                {
                    AppendMergedRun(
                        rebuilt,
                        run.Text,
                        run.Color,
                        run.Instrument,
                        struckThrough: false,
                        isErased: true,
                        extraAdvancePx: run.ExtraAdvancePx);
                    globalIdx += run.Text.Length;
                    continue;
                }

                var segBuf = new StringBuilder(run.Text.Length);
                for (int i = 0; i < run.Text.Length; i++)
                {
                    char ch = run.Text[i];
                    bool targeted = !char.IsWhiteSpace(ch) && targetSet.Contains(globalIdx);
                    globalIdx++;

                    if (!targeted)
                    {
                        segBuf.Append(ch);
                        continue;
                    }

                    bool allowed = (run.Instrument == WritingInstrumentKind.Pencil && canErasePencil)
                                || (run.Instrument == WritingInstrumentKind.Pen && canErasePen);

                    if (!allowed)
                    {
                        if (run.Instrument == WritingInstrumentKind.Pen)
                        {
                            blockedByPermanentPen = true;
                        }
                        segBuf.Append(ch);
                        continue;
                    }

                    if (segBuf.Length > 0)
                    {
                        AppendMergedRun(rebuilt, segBuf.ToString(), run.Color, run.Instrument, run.IsStruckThrough, isErased: false);
                        segBuf.Clear();
                    }

                    // Keep the original character masked as transparent so its pixel width stays 100% identical (0px shift)
                    AppendMergedRun(rebuilt, ch.ToString(), InkColor.Graphite, WritingInstrumentKind.Pencil, struckThrough: false, isErased: true);

                    totalErased++;
                    if (run.Instrument == WritingInstrumentKind.Pen)
                    {
                        erasedPenChars++;
                    }
                    else
                    {
                        erasedPencilChars++;
                    }
                }

                if (segBuf.Length > 0)
                {
                    AppendMergedRun(rebuilt, segBuf.ToString(), run.Color, run.Instrument, run.IsStruckThrough, isErased: false);
                }
            }

            if (totalErased > 0)
            {
                TextRuns = TrimTrailingBlanksBeforeLineBreaks(rebuilt);
                if (erasedPenChars > 0 && leaveScuffOnPenErase)
                {
                    AddScuffMark(scuffCenter.X, scuffCenter.Y, Math.Max(0.012f, scuffRadius * 0.92f), intensity: 0.40f);
                }
            }

            return totalErased;
        }

        /// <summary>
        /// Purges trailing <c>IsErased</c> placeholder runs (and any spaces left dangling after an erased segment)
        /// when no visible non-whitespace character follows on the same line, while preserving user-typed spaces
        /// after visible text. Returns <c>true</c> if any characters were removed.
        /// </summary>
        public bool TrimTrailingErasedPlaceholders()
        {
            if (TextRuns.Count == 0)
            {
                return false;
            }

            bool hasAnyErased = false;
            for (int i = 0; i < TextRuns.Count; i++)
            {
                if (TextRuns[i].IsErased && !string.IsNullOrEmpty(TextRuns[i].Text))
                {
                    hasAnyErased = true;
                    break;
                }
            }

            if (!hasAnyErased)
            {
                return false;
            }

            var chars = new List<(char Ch, InkColor Color, WritingInstrumentKind Inst, bool Struck, bool Erased, float Extra)>(128);
            foreach (NotebookTextRun run in TextRuns)
            {
                for (int i = 0; i < run.Text.Length; i++)
                {
                    float extra = run.IsErased && i == 0 ? run.ExtraAdvancePx : 0f;
                    chars.Add((run.Text[i], run.Color, run.Instrument, run.IsStruckThrough, run.IsErased, extra));
                }
            }

            var keep = new bool[chars.Count];
            int lineEnd = chars.Count;
            for (int i = chars.Count; i >= 0; i--)
            {
                bool atLineStart = i == 0 || chars[i - 1].Ch is '\n' or '\r';
                if (!atLineStart)
                {
                    continue;
                }

                int lineStart = i;
                int lastVisible = -1;
                for (int k = lineEnd - 1; k >= lineStart; k--)
                {
                    if (!chars[k].Erased && !char.IsWhiteSpace(chars[k].Ch))
                    {
                        lastVisible = k;
                        break;
                    }
                }

                int firstTrailingErased = -1;
                for (int k = lastVisible + 1; k < lineEnd; k++)
                {
                    if (k >= lineStart && chars[k].Erased)
                    {
                        firstTrailingErased = k;
                        break;
                    }
                }

                int keepUntilExclusive = firstTrailingErased >= 0 ? firstTrailingErased : lineEnd;
                for (int k = lineStart; k < keepUntilExclusive; k++)
                {
                    keep[k] = true;
                }

                if (i > 0)
                {
                    keep[i - 1] = true; // Preserve the '\n' or '\r' delimiter itself
                    lineEnd = i - 1;
                }
            }

            int keptCount = 0;
            for (int i = 0; i < keep.Length; i++)
            {
                if (keep[i])
                {
                    keptCount++;
                }
            }

            if (keptCount == chars.Count)
            {
                return false;
            }

            var cleaned = new List<NotebookTextRun>(TextRuns.Count);
            for (int i = 0; i < chars.Count; i++)
            {
                if (!keep[i])
                {
                    continue;
                }

                var c = chars[i];
                AppendMergedRun(cleaned, c.Ch.ToString(), c.Color, c.Inst, c.Struck, c.Erased, c.Extra);
            }

            TextRuns = cleaned;
            return true;
        }

        /// <summary>
        /// Strips trailing spaces and trailing erased placeholders right before <c>\n</c> or end-of-page
        /// while preserving all gaps that precede visible characters on the same line.
        /// </summary>
        private static List<NotebookTextRun> TrimTrailingBlanksBeforeLineBreaks(List<NotebookTextRun> runs)
        {
            var chars = new List<(char Ch, InkColor Color, WritingInstrumentKind Inst, bool Struck, bool Erased, float Extra)>(128);
            foreach (NotebookTextRun run in runs)
            {
                for (int i = 0; i < run.Text.Length; i++)
                {
                    float extra = run.IsErased && i == 0 ? run.ExtraAdvancePx : 0f;
                    chars.Add((run.Text[i], run.Color, run.Instrument, run.IsStruckThrough, run.IsErased, extra));
                }
            }

            var keep = new bool[chars.Count];
            bool seenVisibleOnLine = false;
            for (int i = chars.Count - 1; i >= 0; i--)
            {
                var c = chars[i];
                if (c.Ch == '\n' || c.Ch == '\r')
                {
                    keep[i] = true;
                    seenVisibleOnLine = false;
                }
                else if (c.Erased || c.Ch == ' ')
                {
                    keep[i] = seenVisibleOnLine;
                }
                else
                {
                    keep[i] = true;
                    seenVisibleOnLine = true;
                }
            }

            var cleaned = new List<NotebookTextRun>(runs.Count);
            for (int i = 0; i < chars.Count; i++)
            {
                if (!keep[i])
                {
                    continue;
                }

                var c = chars[i];
                AppendMergedRun(cleaned, c.Ch.ToString(), c.Color, c.Inst, c.Struck, c.Erased, c.Extra);
            }

            return cleaned;
        }

        /// <summary>
        /// Erases only the portions of freehand or straight strokes that fall inside the normalized
        /// circle <c>(center, radius)</c>, clipping individual line segments cleanly at the circle boundary.
        /// </summary>
        public int EraseStrokesAt(
            PagePoint center,
            float radius,
            bool canErasePencil,
            bool canErasePen,
            bool leaveScuffOnPenErase,
            out bool erasedAnyPenStroke)
        {
            int count = EraseStrokesAt(
                center,
                radius,
                canErasePencil,
                canErasePen,
                leaveScuffOnPenErase,
                out _,
                out float erasedPenLength,
                out _);
            erasedAnyPenStroke = erasedPenLength > 0f;
            return count;
        }

        /// <summary>
        /// Erases portions of freehand or straight strokes inside <c>(center, radius)</c> and reports
        /// thickness-weighted normalized stroke lengths removed for accurate eraser durability wear.
        /// </summary>
        public int EraseStrokesAt(
            PagePoint center,
            float radius,
            bool canErasePencil,
            bool canErasePen,
            bool leaveScuffOnPenErase,
            out float erasedPencilWeightedLength,
            out float erasedPenWeightedLength,
            out bool blockedByPermanentPen)
        {
            erasedPencilWeightedLength = 0f;
            erasedPenWeightedLength = 0f;
            blockedByPermanentPen = false;

            if (radius <= 0f || Strokes.Count == 0)
            {
                return 0;
            }

            float rSq = radius * radius;
            int modifiedStrokes = 0;
            bool hitPenStroke = false;
            var updatedStrokes = new List<InkStroke>(Strokes.Count);

            foreach (InkStroke stroke in Strokes)
            {
                if (stroke.Points.Count == 0)
                {
                    continue;
                }

                bool allowed = (stroke.Instrument == WritingInstrumentKind.Pencil && canErasePencil)
                            || (stroke.Instrument == WritingInstrumentKind.Pen && canErasePen);
                if (!allowed)
                {
                    if (stroke.Instrument == WritingInstrumentKind.Pen &&
                        !blockedByPermanentPen &&
                        StrokeIntersectsCircle(stroke, center, rSq))
                    {
                        blockedByPermanentPen = true;
                    }

                    updatedStrokes.Add(stroke);
                    continue;
                }

                float beforeLen = stroke.ComputeNormalizedLength();
                if (ClipStrokeOutsideCircle(stroke, center, rSq, out List<InkStroke> survivingPieces))
                {
                    modifiedStrokes++;
                    float afterLen = 0f;
                    for (int i = 0; i < survivingPieces.Count; i++)
                    {
                        afterLen += survivingPieces[i].ComputeNormalizedLength();
                    }

                    // Single-point dots have 0 polyline length, so count an erased dot as one char-width unit
                    float removedLen = stroke.Points.Count == 1
                        ? WritingToolResolver.NormalizedStrokeLengthPerCharacter
                        : MathF.Max(0.001f, beforeLen - afterLen);
                    float thicknessWeight = Math.Clamp(stroke.Thickness / 2.5f, 0.75f, 2.0f);
                    float weightedRemoved = removedLen * thicknessWeight;

                    if (stroke.Instrument == WritingInstrumentKind.Pen)
                    {
                        hitPenStroke = true;
                        erasedPenWeightedLength += weightedRemoved;
                    }
                    else
                    {
                        erasedPencilWeightedLength += weightedRemoved;
                    }

                    updatedStrokes.AddRange(survivingPieces);
                }
                else
                {
                    updatedStrokes.Add(stroke);
                }
            }

            if (modifiedStrokes > 0)
            {
                Strokes = updatedStrokes;
                if (hitPenStroke && leaveScuffOnPenErase)
                {
                    AddScuffMark(center.X, center.Y, Math.Max(0.012f, radius * 0.92f), intensity: 0.42f);
                }
            }

            return modifiedStrokes;
        }

        private static bool StrokeIntersectsCircle(InkStroke stroke, PagePoint center, float radiusSquared)
        {
            List<PagePoint> pts = stroke.Points;
            if (pts.Count == 0)
            {
                return false;
            }

            if (pts.Count == 1)
            {
                return pts[0].DistanceSquaredTo(center) <= radiusSquared;
            }

            for (int i = 1; i < pts.Count; i++)
            {
                PagePoint a = pts[i - 1];
                PagePoint b = pts[i];
                float abx = b.X - a.X;
                float aby = b.Y - a.Y;
                float lenSq = abx * abx + aby * aby;
                float t = lenSq > 1e-10f
                    ? Math.Clamp(((center.X - a.X) * abx + (center.Y - a.Y) * aby) / lenSq, 0f, 1f)
                    : 0f;
                PagePoint closest = new(a.X + abx * t, a.Y + aby * t);
                if (closest.DistanceSquaredTo(center) <= radiusSquared)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ClipStrokeOutsideCircle(
            InkStroke stroke,
            PagePoint center,
            float radiusSquared,
            out List<InkStroke> survivingPieces)
        {
            var pieces = new List<InkStroke>();
            survivingPieces = pieces;
            List<PagePoint> pts = stroke.Points;

            if (pts.Count == 1)
            {
                return pts[0].DistanceSquaredTo(center) <= radiusSquared;
            }

            bool modified = false;
            List<PagePoint>? current = null;

            void FlushCurrent()
            {
                if (current is { Count: >= 2 })
                {
                    pieces.Add(new InkStroke
                    {
                        Color = stroke.Color,
                        Instrument = stroke.Instrument,
                        Thickness = stroke.Thickness,
                        Points = current
                    });
                }
                current = null;
            }

            void AppendSegment(PagePoint a, PagePoint b)
            {
                if (a.DistanceSquaredTo(b) < 1e-8f)
                {
                    return;
                }

                if (current == null)
                {
                    current = new List<PagePoint> { a, b };
                }
                else if (current[^1].DistanceSquaredTo(a) < 1e-6f)
                {
                    current.Add(b);
                }
                else
                {
                    FlushCurrent();
                    current = new List<PagePoint> { a, b };
                }
            }

            const float eps = 1e-4f;
            for (int i = 1; i < pts.Count; i++)
            {
                PagePoint p0 = pts[i - 1];
                PagePoint p1 = pts[i];

                float dx = p1.X - p0.X;
                float dy = p1.Y - p0.Y;
                float fx = p0.X - center.X;
                float fy = p0.Y - center.Y;

                float a = dx * dx + dy * dy;
                float c = fx * fx + fy * fy - radiusSquared;

                if (a <= 1e-10f)
                {
                    if (c <= 0f)
                    {
                        modified = true;
                        FlushCurrent();
                    }
                    continue;
                }

                float b = 2f * (fx * dx + fy * dy);
                float disc = b * b - 4f * a * c;

                if (disc <= 0f)
                {
                    AppendSegment(p0, p1);
                    continue;
                }

                float sqrtDisc = MathF.Sqrt(disc);
                float inv2a = 0.5f / a;
                float tEnter = (-b - sqrtDisc) * inv2a;
                float tExit = (-b + sqrtDisc) * inv2a;

                // Entire segment lies strictly outside the circle along its ray
                if (tExit <= eps || tEnter >= 1f - eps)
                {
                    AppendSegment(p0, p1);
                    continue;
                }

                modified = true;

                // Keep portion strictly before entering the eraser circle
                if (tEnter > eps)
                {
                    PagePoint enterPt = new(p0.X + dx * tEnter, p0.Y + dy * tEnter);
                    AppendSegment(p0, enterPt);
                    FlushCurrent();
                }
                else
                {
                    FlushCurrent();
                }

                // Keep portion strictly after exiting the eraser circle
                if (tExit < 1f - eps)
                {
                    PagePoint exitPt = new(p0.X + dx * tExit, p0.Y + dy * tExit);
                    AppendSegment(exitPt, p1);
                }
            }

            FlushCurrent();
            return modified;
        }

        public void AddScuffMark(float x, float y, float radius, float intensity)
        {
            float cx = Math.Clamp(x, 0f, 1f);
            float cy = Math.Clamp(y, 0f, 1f);

            // Merge nearby scuffs to keep serialized page JSON compact even under long drag erasing
            for (int i = 0; i < ScuffMarks.Count; i++)
            {
                PaperScuffMark existing = ScuffMarks[i];
                float dx = existing.X - cx;
                float dy = existing.Y - cy;
                if (dx * dx + dy * dy <= 0.0016f)
                {
                    ScuffMarks[i] = new PaperScuffMark(
                        existing.X,
                        existing.Y,
                        Math.Min(0.14f, Math.Max(existing.Radius, radius)),
                        Math.Min(0.95f, existing.Intensity + intensity * 0.25f));
                    return;
                }
            }

            ScuffMarks.Add(new PaperScuffMark(cx, cy, Math.Clamp(radius, 0.01f, 0.15f), Math.Clamp(intensity, 0.05f, 0.95f)));
        }

        public NotebookPageContent Clone(bool assignNewId = false) => new()
        {
            PageId = assignNewId ? Guid.NewGuid().ToString("N") : PageId,
            TextRuns = TextRuns.Select(static r => r.Clone()).ToList(),
            Strokes = Strokes.Select(static s => s.Clone()).ToList(),
            ScuffMarks = new List<PaperScuffMark>(ScuffMarks)
        };

        private int TransformCharacterRange(
            int startIndex,
            int length,
            Func<WritingInstrumentKind, char, bool> canModify,
            Func<char, InkColor, WritingInstrumentKind, bool, (char NewChar, InkColor Color, WritingInstrumentKind Inst, bool Struck, bool keepOriginalChar)> transform,
            out bool modifiedPenChar)
        {
            modifiedPenChar = false;
            int endExclusive = startIndex + length;
            int globalIdx = 0;
            int modifiedCount = 0;
            var rebuilt = new List<NotebookTextRun>(TextRuns.Count);

            void AppendChar(char c, InkColor col, WritingInstrumentKind inst, bool struck, bool erased)
            {
                if (rebuilt.Count > 0)
                {
                    NotebookTextRun prev = rebuilt[^1];
                    if (prev.Color == col &&
                        prev.Instrument == inst &&
                        prev.IsStruckThrough == struck &&
                        prev.IsErased == erased)
                    {
                        prev.Text += c;
                        return;
                    }
                }
                rebuilt.Add(new NotebookTextRun
                {
                    Text = c.ToString(),
                    Color = col,
                    Instrument = inst,
                    IsStruckThrough = struck,
                    IsErased = erased
                });
            }

            foreach (NotebookTextRun run in TextRuns)
            {
                foreach (char ch in run.Text)
                {
                    bool inRange = globalIdx >= startIndex && globalIdx < endExclusive;
                    globalIdx++;

                    if (inRange && !run.IsErased && canModify(run.Instrument, ch))
                    {
                        modifiedCount++;
                        if (run.Instrument == WritingInstrumentKind.Pen)
                        {
                            modifiedPenChar = true;
                        }

                        var res = transform(ch, run.Color, run.Instrument, run.IsStruckThrough);
                        if (res.keepOriginalChar)
                        {
                            AppendChar(ch, res.Color, res.Inst, res.Struck, erased: false);
                        }
                        else if (res.NewChar != '\0')
                        {
                            AppendChar(res.NewChar, res.Color, res.Inst, res.Struck, erased: false);
                        }
                    }
                    else
                    {
                        AppendChar(ch, run.Color, run.Instrument, run.IsStruckThrough, run.IsErased);
                    }
                }
            }

            TextRuns = rebuilt;
            return modifiedCount;
        }

        private static void AppendMergedRun(
            List<NotebookTextRun> runs,
            string text,
            InkColor color,
            WritingInstrumentKind instrument,
            bool struckThrough,
            bool isErased = false,
            float extraAdvancePx = 0f)
        {
            float safeExtra = isErased && float.IsFinite(extraAdvancePx) ? extraAdvancePx : 0f;
            if (runs.Count > 0)
            {
                NotebookTextRun prev = runs[^1];
                if (prev.Color == color &&
                    prev.Instrument == instrument &&
                    prev.IsStruckThrough == struckThrough &&
                    prev.IsErased == isErased)
                {
                    prev.Text += text;
                    if (isErased)
                    {
                        prev.ExtraAdvancePx += safeExtra;
                    }
                    return;
                }
            }

            runs.Add(new NotebookTextRun
            {
                Text = text,
                Color = color,
                Instrument = instrument,
                IsStruckThrough = struckThrough,
                IsErased = isErased,
                ExtraAdvancePx = safeExtra
            });
        }
    }
}
