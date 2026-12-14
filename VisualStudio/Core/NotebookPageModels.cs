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
    }

    /// <summary>
    /// Contiguous run of typed characters sharing the same pigment, instrument kind, and strikethrough state.
    /// </summary>
    public sealed class NotebookTextRun
    {
        public string Text { get; set; } = string.Empty;
        public InkColor Color { get; set; } = InkColor.Graphite;
        public WritingInstrumentKind Instrument { get; set; } = WritingInstrumentKind.Pencil;
        public bool IsStruckThrough { get; set; }

        public NotebookTextRun Clone() => new()
        {
            Text = Text,
            Color = Color,
            Instrument = Instrument,
            IsStruckThrough = IsStruckThrough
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
            TextRuns.All(r => string.IsNullOrEmpty(r.Text));

        /// <summary>
        /// Appends typed text using the specified instrument and color, coalescing adjacent compatible runs.
        /// </summary>
        public void AppendText(string text, InkColor color, WritingInstrumentKind instrument, bool struckThrough = false)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            if (TextRuns.Count > 0)
            {
                NotebookTextRun last = TextRuns[^1];
                if (last.Color == color && last.Instrument == instrument && last.IsStruckThrough == struckThrough)
                {
                    last.Text += text;
                    return;
                }
            }

            TextRuns.Add(new NotebookTextRun
            {
                Text = text,
                Color = color,
                Instrument = instrument,
                IsStruckThrough = struckThrough
            });
        }

        /// <summary>
        /// Concatenates all runs into plain text for display preview and cursor indexing.
        /// </summary>
        public string GetPlainText()
        {
            if (TextRuns.Count == 0)
            {
                return string.Empty;
            }

            if (TextRuns.Count == 1)
            {
                return TextRuns[0].Text;
            }

            var sb = new System.Text.StringBuilder();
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
                canModify: static (_, _) => true,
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
        /// Erases freehand stroke points inside the normalized circle <c>(center, radius)</c>, splitting strokes cleanly
        /// when the eraser passes across their midsection.
        /// </summary>
        public int EraseStrokesAt(
            PagePoint center,
            float radius,
            bool canErasePencil,
            bool canErasePen,
            bool leaveScuffOnPenErase,
            out bool erasedAnyPenStroke)
        {
            erasedAnyPenStroke = false;
            if (radius <= 0f || Strokes.Count == 0 || (!canErasePencil && !canErasePen))
            {
                return 0;
            }

            float rSq = radius * radius;
            int removedPoints = 0;
            var updatedStrokes = new List<InkStroke>(Strokes.Count);

            foreach (InkStroke stroke in Strokes)
            {
                bool allowed = (stroke.Instrument == WritingInstrumentKind.Pencil && canErasePencil)
                            || (stroke.Instrument == WritingInstrumentKind.Pen && canErasePen);
                if (!allowed)
                {
                    updatedStrokes.Add(stroke);
                    continue;
                }

                List<PagePoint>? currentSegment = null;
                bool touchedThisStroke = false;

                foreach (PagePoint pt in stroke.Points)
                {
                    if (pt.DistanceSquaredTo(center) <= rSq)
                    {
                        touchedThisStroke = true;
                        removedPoints++;
                        if (stroke.Instrument == WritingInstrumentKind.Pen)
                        {
                            erasedAnyPenStroke = true;
                        }

                        if (currentSegment is { Count: > 0 })
                        {
                            updatedStrokes.Add(new InkStroke
                            {
                                Color = stroke.Color,
                                Instrument = stroke.Instrument,
                                Thickness = stroke.Thickness,
                                Points = currentSegment
                            });
                            currentSegment = null;
                        }
                    }
                    else
                    {
                        currentSegment ??= new List<PagePoint>();
                        currentSegment.Add(pt);
                    }
                }

                if (!touchedThisStroke)
                {
                    updatedStrokes.Add(stroke);
                }
                else if (currentSegment is { Count: > 0 })
                {
                    updatedStrokes.Add(new InkStroke
                    {
                        Color = stroke.Color,
                        Instrument = stroke.Instrument,
                        Thickness = stroke.Thickness,
                        Points = currentSegment
                    });
                }
            }

            if (removedPoints > 0)
            {
                Strokes = updatedStrokes;
                if (erasedAnyPenStroke && leaveScuffOnPenErase)
                {
                    AddScuffMark(center.X, center.Y, Math.Max(radius, 0.025f), intensity: 0.45f);
                }
            }

            return removedPoints;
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

            void AppendChar(char c, InkColor col, WritingInstrumentKind inst, bool struck)
            {
                if (rebuilt.Count > 0)
                {
                    NotebookTextRun prev = rebuilt[^1];
                    if (prev.Color == col && prev.Instrument == inst && prev.IsStruckThrough == struck)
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
                    IsStruckThrough = struck
                });
            }

            foreach (NotebookTextRun run in TextRuns)
            {
                foreach (char ch in run.Text)
                {
                    bool inRange = globalIdx >= startIndex && globalIdx < endExclusive;
                    globalIdx++;

                    if (inRange && canModify(run.Instrument, ch))
                    {
                        modifiedCount++;
                        if (run.Instrument == WritingInstrumentKind.Pen)
                        {
                            modifiedPenChar = true;
                        }

                        var res = transform(ch, run.Color, run.Instrument, run.IsStruckThrough);
                        if (res.keepOriginalChar)
                        {
                            AppendChar(ch, res.Color, res.Inst, res.Struck);
                        }
                        else if (res.NewChar != '\0')
                        {
                            AppendChar(res.NewChar, res.Color, res.Inst, res.Struck);
                        }
                    }
                    else
                    {
                        AppendChar(ch, run.Color, run.Instrument, run.IsStruckThrough);
                    }
                }
            }

            TextRuns = rebuilt;
            return modifiedCount;
        }
    }
}
