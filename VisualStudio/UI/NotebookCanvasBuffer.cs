using System.Runtime.InteropServices;
using StationeryPack.Core;

namespace StationeryPack.UI
{
    /// <summary>
    /// Reusable single-texture rasterizer for freehand sketches, manual strikethrough lines,
    /// and abrasive paper scuff marks on the currently displayed notebook page.
    /// Allocates its pixel buffer once and destroys its <see cref="Texture2D"/> cleanly on teardown.
    /// </summary>
    internal sealed class NotebookCanvasBuffer
    {
        public const int Width = 576;
        public const int Height = 720;
        private const int PixelCount = Width * Height;
        private const int ByteLength = PixelCount * 4;

        private readonly Color32[] _pixels = new Color32[PixelCount];
        private Texture2D? _texture;
        private bool _gpuDirty;

        public Texture2D Texture
        {
            get
            {
                EnsureTexture();
                FlushToGpuIfDirty();
                return _texture!;
            }
        }

        /// <summary>
        /// Returns the backing <see cref="Texture2D"/>, uploading pending CPU pixel edits at most once
        /// per rendered frame when <paramref name="uploadIfDirty"/> is <c>true</c> (e.g. during <c>EventType.Repaint</c>).
        /// </summary>
        public Texture2D GetTexture(bool uploadIfDirty)
        {
            EnsureTexture();
            if (uploadIfDirty)
            {
                FlushToGpuIfDirty();
            }
            return _texture!;
        }

        public void RebuildFromPage(NotebookPageContent? page)
        {
            Array.Clear(_pixels, 0, _pixels.Length);

            if (page != null)
            {
                foreach (PaperScuffMark scuff in page.ScuffMarks)
                {
                    RasterizeScuffMark(scuff);
                }

                foreach (InkStroke stroke in page.Strokes)
                {
                    if (stroke.Points.Count == 1)
                    {
                        RasterizeDot(stroke.Points[0], GetInkColor32(stroke.Color), stroke.Thickness);
                    }
                    else
                    {
                        Color32 col = GetInkColor32(stroke.Color);
                        for (int i = 1; i < stroke.Points.Count; i++)
                        {
                            RasterizeSegment(stroke.Points[i - 1], stroke.Points[i], col, stroke.Thickness);
                        }
                    }
                }
            }

            _gpuDirty = true;
        }

        public void DrawSegmentIncremental(PagePoint from, PagePoint to, InkColor color, float thickness)
        {
            RasterizeSegment(from, to, GetInkColor32(color), thickness);
            _gpuDirty = true;
        }

        public void Dispose()
        {
            _gpuDirty = false;
            if (_texture != null)
            {
                UnityEngine.Object.Destroy(_texture);
                _texture = null;
            }
        }

        public static Color32 GetInkColor32(InkColor color) => color switch
        {
            InkColor.Graphite => new Color32(74, 77, 82, 222),
            InkColor.Black => new Color32(24, 26, 30, 245),
            InkColor.Blue => new Color32(25, 62, 124, 245),
            InkColor.Red => new Color32(162, 30, 36, 245),
            InkColor.Green => new Color32(26, 96, 54, 245),
            _ => new Color32(32, 32, 32, 240)
        };

        private void EnsureTexture()
        {
            if (_texture != null)
            {
                return;
            }

            _texture = new Texture2D(Width, Height, TextureFormat.RGBA32, mipChain: false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            _gpuDirty = true;
            FlushToGpuIfDirty();
        }

        /// <summary>
        /// Uploads the managed <c>Color32[]</c> buffer directly into native RGBA32 texture memory via a
        /// pinned pointer (<c>LoadRawTextureData(IntPtr, int)</c>), avoiding the 1.66 MB per-call
        /// <c>Il2CppStructArray&lt;Color32&gt;</c> marshaling allocation of <c>SetPixels32</c>.
        /// </summary>
        private void FlushToGpuIfDirty()
        {
            if (!_gpuDirty || _texture == null)
            {
                return;
            }

            GCHandle handle = GCHandle.Alloc(_pixels, GCHandleType.Pinned);
            try
            {
                _texture.LoadRawTextureData(handle.AddrOfPinnedObject(), ByteLength);
            }
            finally
            {
                handle.Free();
            }

            _texture.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            _gpuDirty = false;
        }

        private void RasterizeScuffMark(PaperScuffMark scuff)
        {
            if (!float.IsFinite(scuff.X) ||
                !float.IsFinite(scuff.Y) ||
                !float.IsFinite(scuff.Radius) ||
                !float.IsFinite(scuff.Intensity))
            {
                return;
            }

            int cx = Math.Clamp((int)MathF.Round(Math.Clamp(scuff.X, 0f, 1f) * (Width - 1)), 0, Width - 1);
            int cy = Math.Clamp((int)MathF.Round((1f - Math.Clamp(scuff.Y, 0f, 1f)) * (Height - 1)), 0, Height - 1);
            int radPx = Math.Clamp((int)MathF.Round(Math.Clamp(scuff.Radius, 0.005f, 0.30f) * Width), 4, Width);
            int rSq = radPx * radPx;

            int minX = Math.Max(0, cx - radPx);
            int maxX = Math.Min(Width - 1, cx + radPx);
            int minY = Math.Max(0, cy - radPx);
            int maxY = Math.Min(Height - 1, cy + radPx);

            byte maxAlpha = (byte)Math.Clamp((int)(scuff.Intensity * 115f), 18, 130);

            for (int y = minY; y <= maxY; y++)
            {
                int dy = y - cy;
                for (int x = minX; x <= maxX; x++)
                {
                    int dx = x - cx;
                    int d2 = dx * dx + dy * dy;
                    if (d2 > rSq)
                    {
                        continue;
                    }

                    // Deterministic paper-fiber grain hash so scuffed area looks rough and fibrous
                    int grain = ((x * 73856093) ^ (y * 19349663)) & 31;
                    if (grain < 9)
                    {
                        continue;
                    }

                    float falloff = 1f - (d2 / (float)rSq);
                    byte a = (byte)(maxAlpha * falloff);
                    if (a > 4)
                    {
                        BlendPixel(x, y, new Color32(176, 168, 150, a));
                    }
                }
            }
        }

        private void RasterizeDot(PagePoint pt, Color32 col, float thickness)
        {
            if (!float.IsFinite(pt.X) || !float.IsFinite(pt.Y))
            {
                return;
            }

            float safeThickness = !float.IsFinite(thickness) ? 2f : Math.Clamp(thickness, 0.5f, 16f);
            int cx = Math.Clamp((int)MathF.Round(Math.Clamp(pt.X, 0f, 1f) * (Width - 1)), 0, Width - 1);
            int cy = Math.Clamp((int)MathF.Round((1f - Math.Clamp(pt.Y, 0f, 1f)) * (Height - 1)), 0, Height - 1);
            float r = Math.Max(0.75f, safeThickness * 0.5f);
            int ir = (int)MathF.Ceiling(r);
            float rSq = r * r;

            for (int dy = -ir; dy <= ir; dy++)
            {
                int py = cy + dy;
                if (py < 0 || py >= Height) continue;
                for (int dx = -ir; dx <= ir; dx++)
                {
                    if (dx * dx + dy * dy > rSq) continue;
                    int px = cx + dx;
                    if (px < 0 || px >= Width) continue;
                    BlendPixel(px, py, col);
                }
            }
        }

        private void RasterizeSegment(PagePoint p0, PagePoint p1, Color32 col, float thickness)
        {
            if (!float.IsFinite(p0.X) || !float.IsFinite(p0.Y) || !float.IsFinite(p1.X) || !float.IsFinite(p1.Y))
            {
                return;
            }

            PagePoint c0 = new(Math.Clamp(p0.X, 0f, 1f), Math.Clamp(p0.Y, 0f, 1f));
            PagePoint c1 = new(Math.Clamp(p1.X, 0f, 1f), Math.Clamp(p1.Y, 0f, 1f));

            int x0 = Math.Clamp((int)MathF.Round(c0.X * (Width - 1)), 0, Width - 1);
            int y0 = Math.Clamp((int)MathF.Round((1f - c0.Y) * (Height - 1)), 0, Height - 1);
            int x1 = Math.Clamp((int)MathF.Round(c1.X * (Width - 1)), 0, Width - 1);
            int y1 = Math.Clamp((int)MathF.Round((1f - c1.Y) * (Height - 1)), 0, Height - 1);

            int steps = Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            if (steps == 0)
            {
                RasterizeDot(c0, col, thickness);
                return;
            }

            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                PagePoint interp = new(c0.X + (c1.X - c0.X) * t, c0.Y + (c1.Y - c0.Y) * t);
                RasterizeDot(interp, col, thickness);
            }
        }

        private void BlendPixel(int x, int y, Color32 src)
        {
            int idx = y * Width + x;
            Color32 dst = _pixels[idx];
            if (dst.a == 0)
            {
                _pixels[idx] = src;
                return;
            }

            int sa = src.a;
            int inv = 255 - sa;
            byte outA = (byte)Math.Min(255, sa + (dst.a * inv) / 255);
            byte outR = (byte)((src.r * sa + dst.r * inv) / 255);
            byte outG = (byte)((src.g * sa + dst.g * inv) / 255);
            byte outB = (byte)((src.b * sa + dst.b * inv) / 255);
            _pixels[idx] = new Color32(outR, outG, outB, outA);
        }
    }
}
