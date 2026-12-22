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
        public static NotebookSaveDto ToDto(NotebookDocument doc)
        {
            return new NotebookSaveDto
            {
                ModVersion = BuildInfo.Version,
                DocumentId = doc.DocumentId,
                Title = doc.Title,
                CurrentPageIndex = doc.CurrentPageIndex,
                TornSpineStubOffsets = doc.TornSpineStubOffsets.Select(static s => MathF.Round(s, 3)).ToList(),
                Pages = doc.Pages.Select(ToPageDto).ToList()
            };
        }

        public static NotebookDocument FromDto(NotebookSaveDto dto)
        {
            var doc = new NotebookDocument
            {
                DocumentId = string.IsNullOrWhiteSpace(dto.DocumentId) ? Guid.NewGuid().ToString("N") : dto.DocumentId,
                Title = dto.Title ?? string.Empty,
                TornSpineStubOffsets = dto.TornSpineStubOffsets ?? new List<float>(),
                Pages = (dto.Pages ?? new List<PageSaveDto>()).Select(FromPageDto).ToList()
            };

            if (doc.Pages.Count > NotebookDocument.MaxPageCount)
            {
                doc.Pages.RemoveRange(NotebookDocument.MaxPageCount, doc.Pages.Count - NotebookDocument.MaxPageCount);
            }

            doc.CurrentPageIndex = doc.Pages.Count == 0
                ? 0
                : Math.Clamp(dto.CurrentPageIndex, 0, doc.Pages.Count - 1);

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
                    Erased = run.IsErased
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
                PageId = string.IsNullOrWhiteSpace(dto.PageId) ? Guid.NewGuid().ToString("N") : dto.PageId
            };

            if (dto.Runs != null)
            {
                foreach (TextRunDto r in dto.Runs)
                {
                    if (!string.IsNullOrEmpty(r.Text))
                    {
                        page.AppendText(r.Text, r.Color, r.Instrument, r.Struck, r.Erased);
                    }
                }
            }

            if (dto.Strokes != null)
            {
                foreach (StrokeDto s in dto.Strokes)
                {
                    if (s.Coordinates == null || s.Coordinates.Length < 2)
                    {
                        continue;
                    }

                    int ptCount = s.Coordinates.Length / 2;
                    var pts = new List<PagePoint>(ptCount);
                    for (int i = 0; i < ptCount; i++)
                    {
                        pts.Add(new PagePoint(s.Coordinates[i * 2], s.Coordinates[i * 2 + 1]));
                    }

                    page.Strokes.Add(new InkStroke
                    {
                        Color = s.Color,
                        Instrument = s.Instrument,
                        Thickness = s.Thickness <= 0f ? 2f : s.Thickness,
                        Points = pts
                    });
                }
            }

            if (dto.Scuffs != null)
            {
                foreach (ScuffDto sc in dto.Scuffs)
                {
                    page.ScuffMarks.Add(new PaperScuffMark(sc.X, sc.Y, sc.Radius, sc.Intensity));
                }
            }

            return page;
        }
    }
}
