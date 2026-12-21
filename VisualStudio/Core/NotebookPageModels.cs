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
            erasedAnyPenStroke = false;
            if (radius <= 0f || Strokes.Count == 0 || (!canErasePencil && !canErasePen))
            {
                return 0;
            }

            float rSq = radius * radius;
            int modifiedStrokes = 0;
            var updatedStrokes = new List<InkStroke>(Strokes.Count);

            foreach (InkStroke stroke in Strokes)
            {
                bool allowed = (stroke.Instrument == WritingInstrumentKind.Pencil && canErasePencil)
                            || (stroke.Instrument == WritingInstrumentKind.Pen && canErasePen);
                if (!allowed || stroke.Points.Count == 0)
                {
                    updatedStrokes.Add(stroke);
                    continue;
                }

                if (ClipStrokeOutsideCircle(stroke, center, rSq, out List<InkStroke> survivingPieces))
                {
                    modifiedStrokes++;
                    if (stroke.Instrument == WritingInstrumentKind.Pen)
                    {
                        erasedAnyPenStroke = true;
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
                if (erasedAnyPenStroke && leaveScuffOnPenErase)
                {
                    AddScuffMark(center.X, center.Y, Math.Max(0.012f, radius * 0.92f), intensity: 0.42f);
                }
            }

            return modifiedStrokes;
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
