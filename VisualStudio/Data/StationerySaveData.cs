using System.Text.Json.Serialization;
using StationeryPack.Core;

namespace StationeryPack.Data
{
    /// <summary>
    /// Lightweight per-notebook metadata cached in <c>index.json</c> for O(1) inventory weight and tooltip lookups.
    /// </summary>
    public sealed class NotebookIndexEntry
    {
        [JsonPropertyName("guid")]
        public string ItemGuid { get; set; } = string.Empty;

        [JsonPropertyName("inst")]
        public int InstanceId { get; set; }

        [JsonPropertyName("doc")]
        public string DocumentId { get; set; } = string.Empty;

        [JsonPropertyName("pages")]
        public int PageCount { get; set; } = NotebookDocument.InitialPageCount;

        [JsonPropertyName("cur")]
        public int CurrentPageIndex { get; set; }

        [JsonPropertyName("title")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("preview")]
        public string Preview { get; set; } = string.Empty;
    }

    /// <summary>
    /// Lightweight per-torn-page metadata cached in <c>index.json</c>.
    /// </summary>
    public sealed class TornPageIndexEntry
    {
        [JsonPropertyName("guid")]
        public string ItemGuid { get; set; } = string.Empty;

        [JsonPropertyName("inst")]
        public int InstanceId { get; set; }

        [JsonPropertyName("page")]
        public string PageId { get; set; } = string.Empty;

        [JsonPropertyName("preview")]
        public string Preview { get; set; } = string.Empty;
    }

    /// <summary>
    /// Root index DTO persisted at <c>Mods/StationeryPack_Data/&lt;SaveSlot&gt;/index.json</c>.
    /// </summary>
    public sealed class SlotIndexSaveData
    {
        [JsonPropertyName("ver")]
        public string ModVersion { get; set; } = BuildInfo.Version;

        [JsonPropertyName("notebooks")]
        public List<NotebookIndexEntry> Notebooks { get; set; } = new();

        [JsonPropertyName("tornPages")]
        public List<TornPageIndexEntry> TornPages { get; set; } = new();

        [JsonPropertyName("spawnedScenes")]
        public List<string> SpawnedTabletopScenes { get; set; } = new();
    }

    public sealed class TextRunDto
    {
        [JsonPropertyName("t")]
        public string Text { get; set; } = string.Empty;

        [JsonPropertyName("c")]
        public InkColor Color { get; set; }

        [JsonPropertyName("i")]
        public WritingInstrumentKind Instrument { get; set; }

        [JsonPropertyName("s")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Struck { get; set; }

        [JsonPropertyName("e")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Erased { get; set; }

        [JsonPropertyName("x")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public float ExtraAdvancePx { get; set; }
    }

    public sealed class StrokeDto
    {
        [JsonPropertyName("c")]
        public InkColor Color { get; set; }

        [JsonPropertyName("i")]
        public WritingInstrumentKind Instrument { get; set; }

        [JsonPropertyName("w")]
        public float Thickness { get; set; } = 2f;

        /// <summary>
        /// Interleaved quantized <c>[x0, y0, x1, y1, ...]</c> coordinates for compact JSON storage.
        /// </summary>
        [JsonPropertyName("pts")]
        public float[] Coordinates { get; set; } = Array.Empty<float>();
    }

    public sealed class ScuffDto
    {
        [JsonPropertyName("x")]
        public float X { get; set; }

        [JsonPropertyName("y")]
        public float Y { get; set; }

        [JsonPropertyName("r")]
        public float Radius { get; set; }

        [JsonPropertyName("a")]
        public float Intensity { get; set; }
    }

    public sealed class PageSaveDto
    {
        [JsonPropertyName("id")]
        public string PageId { get; set; } = string.Empty;

        [JsonPropertyName("runs")]
        public List<TextRunDto> Runs { get; set; } = new();

        [JsonPropertyName("strokes")]
        public List<StrokeDto> Strokes { get; set; } = new();

        [JsonPropertyName("scuffs")]
        public List<ScuffDto> Scuffs { get; set; } = new();
    }

    public sealed class NotebookSaveDto
    {
        [JsonPropertyName("ver")]
        public string ModVersion { get; set; } = BuildInfo.Version;

        [JsonPropertyName("id")]
        public string DocumentId { get; set; } = string.Empty;

        [JsonPropertyName("title")]
        public string Title { get; set; } = string.Empty;

        [JsonPropertyName("cur")]
        public int CurrentPageIndex { get; set; }

        [JsonPropertyName("bm")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? BookmarkedPageIndex { get; set; }

        [JsonPropertyName("stubs")]
        public List<float> TornSpineStubOffsets { get; set; } = new();

        [JsonPropertyName("pages")]
        public List<PageSaveDto> Pages { get; set; } = new();
    }

    /// <summary>
    /// Converts between domain notebook/page objects and compact JSON DTOs with 4-decimal coordinate quantization.
    /// </summary>
    public static class StationeryDtoMapper
    {
        public const int MaxRunsPerPage = 2048;
        public const int MaxRunTextLength = 4096;
        public const int MaxTotalCharsPerPage = 16384;
        public const int MaxStrokesPerPage = 2048;
        public const int MaxPointsPerStroke = 4096;
        public const int MaxScuffsPerPage = 256;
        public const int MaxStubsPerNotebook = 64;
        public const int MaxTitleLength = 128;

        public static NotebookSaveDto ToDto(NotebookDocument doc)
        {
            return new NotebookSaveDto
            {
                ModVersion = BuildInfo.Version,
                DocumentId = doc.DocumentId,
                Title = doc.Title,
                CurrentPageIndex = doc.CurrentPageIndex,
                BookmarkedPageIndex = doc.HasValidBookmark ? doc.BookmarkedPageIndex : null,
                TornSpineStubOffsets = doc.TornSpineStubOffsets.Select(static s => MathF.Round(s, 3)).ToList(),
                Pages = doc.Pages.Select(ToPageDto).ToList()
            };
        }

        public static NotebookDocument FromDto(NotebookSaveDto dto)
        {
            string cleanTitle = NotebookDocument.SanitizeTitle(dto.Title);

            var stubs = new List<float>();
            if (dto.TornSpineStubOffsets != null)
            {
                for (int i = 0; i < dto.TornSpineStubOffsets.Count && stubs.Count < MaxStubsPerNotebook; i++)
                {
                    float stub = dto.TornSpineStubOffsets[i];
                    if (float.IsFinite(stub))
                    {
                        stubs.Add(Math.Clamp(stub, 0f, 1f));
                    }
                }
            }

            var pages = new List<NotebookPageContent>();
            if (dto.Pages != null)
            {
                for (int i = 0; i < dto.Pages.Count && pages.Count < NotebookDocument.MaxPageCount; i++)
                {
                    PageSaveDto? pageDto = dto.Pages[i];
                    if (pageDto != null)
                    {
                        pages.Add(FromPageDto(pageDto));
                    }
                }
            }

            var doc = new NotebookDocument
            {
                DocumentId = StationerySaveManager.SanitizeEntityId(dto.DocumentId),
                Title = cleanTitle,
                TornSpineStubOffsets = stubs,
                Pages = pages
            };

            doc.CurrentPageIndex = doc.Pages.Count == 0
                ? 0
                : Math.Clamp(dto.CurrentPageIndex, 0, doc.Pages.Count - 1);

            doc.BookmarkedPageIndex = dto.BookmarkedPageIndex is int bm && bm >= 0 && bm < doc.Pages.Count
                ? bm
                : -1;

            return doc;
        }

        public static PageSaveDto ToPageDto(NotebookPageContent page)
        {
            var dto = new PageSaveDto
            {
                PageId = page.PageId
            };

            foreach (NotebookTextRun run in page.TextRuns)
            {
                if (string.IsNullOrEmpty(run.Text))
                {
                    continue;
                }

                dto.Runs.Add(new TextRunDto
                {
                    Text = run.Text,
                    Color = run.Color,
                    Instrument = run.Instrument,
                    Struck = run.IsStruckThrough,
                    Erased = run.IsErased,
                    ExtraAdvancePx = run.IsErased && MathF.Abs(run.ExtraAdvancePx) >= 0.05f
                        ? MathF.Round(run.ExtraAdvancePx, 2)
                        : 0f
                });
            }

            foreach (InkStroke stroke in page.Strokes)
            {
                if (stroke.Points.Count == 0)
                {
                    continue;
                }

                var coords = new float[stroke.Points.Count * 2];
                for (int i = 0; i < stroke.Points.Count; i++)
                {
                    coords[i * 2] = MathF.Round(stroke.Points[i].X, 4);
                    coords[i * 2 + 1] = MathF.Round(stroke.Points[i].Y, 4);
                }

                dto.Strokes.Add(new StrokeDto
                {
                    Color = stroke.Color,
                    Instrument = stroke.Instrument,
                    Thickness = MathF.Round(stroke.Thickness, 2),
                    Coordinates = coords
                });
            }

            foreach (PaperScuffMark scuff in page.ScuffMarks)
            {
                dto.Scuffs.Add(new ScuffDto
                {
                    X = MathF.Round(scuff.X, 4),
                    Y = MathF.Round(scuff.Y, 4),
                    Radius = MathF.Round(scuff.Radius, 4),
                    Intensity = MathF.Round(scuff.Intensity, 3)
                });
            }

            return dto;
        }

        public static NotebookPageContent FromPageDto(PageSaveDto dto)
        {
            var page = new NotebookPageContent
            {
                PageId = StationerySaveManager.SanitizeEntityId(dto.PageId)
            };

            if (dto.Runs != null)
            {
                int totalChars = 0;
                int runCount = 0;
                foreach (TextRunDto? r in dto.Runs)
                {
                    if (runCount >= MaxRunsPerPage || totalChars >= MaxTotalCharsPerPage)
                    {
                        break;
                    }

                    if (r == null || string.IsNullOrEmpty(r.Text))
                    {
                        continue;
                    }

                    int allowedLen = Math.Min(r.Text.Length, Math.Min(MaxRunTextLength, MaxTotalCharsPerPage - totalChars));
                    if (allowedLen <= 0)
                    {
                        break;
                    }

                    string safeText = allowedLen == r.Text.Length ? r.Text : r.Text[..allowedLen];
                    InkColor safeColor = Enum.IsDefined(typeof(InkColor), r.Color) ? r.Color : InkColor.Graphite;
                    WritingInstrumentKind safeInst = Enum.IsDefined(typeof(WritingInstrumentKind), r.Instrument)
                        ? r.Instrument
                        : WritingInstrumentKind.Pencil;

                    float safeExtra = r.Erased && float.IsFinite(r.ExtraAdvancePx)
                        ? Math.Clamp(r.ExtraAdvancePx, -24f, 48f)
                        : 0f;
                    page.AppendText(safeText, safeColor, safeInst, r.Struck, r.Erased, safeExtra);
                    totalChars += safeText.Length;
                    runCount++;
                }

                page.TrimTrailingErasedPlaceholders();
            }

            if (dto.Strokes != null)
            {
                foreach (StrokeDto? s in dto.Strokes)
                {
                    if (page.Strokes.Count >= MaxStrokesPerPage)
                    {
                        break;
                    }

                    if (s?.Coordinates == null || s.Coordinates.Length < 2)
                    {
                        continue;
                    }

                    int ptCount = Math.Min(s.Coordinates.Length / 2, MaxPointsPerStroke);
                    var pts = new List<PagePoint>(ptCount);
                    for (int i = 0; i < ptCount; i++)
                    {
                        float rawX = s.Coordinates[i * 2];
                        float rawY = s.Coordinates[i * 2 + 1];
                        if (!float.IsFinite(rawX) || !float.IsFinite(rawY))
                        {
                            continue;
                        }

                        pts.Add(new PagePoint(Math.Clamp(rawX, 0f, 1f), Math.Clamp(rawY, 0f, 1f)));
                    }

                    if (pts.Count == 0)
                    {
                        continue;
                    }

                    InkColor safeColor = Enum.IsDefined(typeof(InkColor), s.Color) ? s.Color : InkColor.Graphite;
                    WritingInstrumentKind safeInst = Enum.IsDefined(typeof(WritingInstrumentKind), s.Instrument)
                        ? s.Instrument
                        : WritingInstrumentKind.Pencil;
                    float safeThickness = !float.IsFinite(s.Thickness) || s.Thickness <= 0f
                        ? 2f
                        : Math.Clamp(s.Thickness, 0.5f, 12f);

                    page.Strokes.Add(new InkStroke
                    {
                        Color = safeColor,
                        Instrument = safeInst,
                        Thickness = safeThickness,
                        Points = pts
                    });
                }
            }

            if (dto.Scuffs != null)
            {
                foreach (ScuffDto? sc in dto.Scuffs)
                {
                    if (page.ScuffMarks.Count >= MaxScuffsPerPage)
                    {
                        break;
                    }

                    if (sc == null ||
                        !float.IsFinite(sc.X) ||
                        !float.IsFinite(sc.Y) ||
                        !float.IsFinite(sc.Radius) ||
                        !float.IsFinite(sc.Intensity))
                    {
                        continue;
                    }

                    page.ScuffMarks.Add(new PaperScuffMark(
                        Math.Clamp(sc.X, 0f, 1f),
                        Math.Clamp(sc.Y, 0f, 1f),
                        Math.Clamp(sc.Radius, 0.005f, 0.25f),
                        Math.Clamp(sc.Intensity, 0.02f, 1.0f)));
                }
            }

            return page;
        }
    }
}
