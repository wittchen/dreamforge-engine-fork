// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DreamForge.Formats;
using UnityEngine;
using DreamForge.Simulation;

namespace DreamForge.World
{
    /// <summary>
    /// Composes an <see cref="IndexedCanvas"/>'s recorded calls again at <see cref="Scale"/> times the size, in
    /// RGBA, with HD override pictures (<see cref="HdArt"/>) in place of the originals that have one. A picture
    /// without an override is drawn as Scale x Scale blocks of its original pixels, so the result matches the
    /// original screen except where an override is. An override is stretched, its pixels with sharp edges, over the original's
    /// rectangle and blended by its alpha; only its share of rows is used when the call drew only the top rows.
    /// Recoloured, remapped and shaded pictures always use the original, since an RGBA picture has no palette index to
    /// map; a shaded call keeps to its clip rectangle as the canvas does (with an empty one the canvas draws nothing and
    /// this the whole picture; no caller passes one). On a dimmed screen the overrides are dimmed as their originals
    /// (<see cref="Shown"/>).
    /// </summary>
    public sealed class HdComposer
    {
        public readonly int Width, Height, Scale;
        public readonly Color32[] Px;   // top row first
        public int OverridesDrawn { get; private set; }

        public HdComposer(int width, int height, int scale)
        {
            Width = width; Height = height; Scale = Mathf.Max(1, scale);
            Px = new Color32[width * Scale * height * Scale];
        }

        public void Compose(IndexedCanvas canvas, Palette palette, HdArt hd) => Compose(canvas, palette, hd, 0);

        /// <summary>
        /// Plays the canvas's calls from <paramref name="from"/> on over what stands already: a layer that only grows
        /// (the inventory's whole-screen layer gains calls with each click until it closes) is drawn on, not again.
        /// The overrides go from the colours <paramref name="files"/> to <paramref name="shown"/> (both null: they keep theirs).
        /// </summary>
        public void Compose(IndexedCanvas canvas, Palette palette, HdArt hd, int from, Palette files = null, Palette shown = null)
        {
            if (from <= 0) OverridesDrawn = 0;
            for (int n = Math.Max(0, from); n < canvas.Ops.Count; n++)
            {
                var op = canvas.Ops[n];
                switch (op.What)
                {
                    case IndexedCanvas.Op.Kind.Fill:
                        var c = Colour(op.Colour, palette);
                        for (int i = 0; i < Px.Length; i++) Px[i] = c;
                        break;
                    case IndexedCanvas.Op.Kind.Rect:
                        FillBlock(op.X * Scale, op.Y * Scale, op.W * Scale, op.H * Scale, Colour(op.Colour, palette));
                        break;
                    case IndexedCanvas.Op.Kind.Draw:
                        var p = op.Picture;
                        bool mapped = op.Recolour != null || op.Remap != null || op.Shade != 0;
                        var img = !mapped && p.Res != null ? hd?.Get(p.Res, p.Entry, p.Frame, p.Frames) : null;
                        if (img != null) { DrawHd(shown != null ? Shown(img, p, files, shown) : img, p, op); OverridesDrawn++; }
                        else DrawOriginal(p, op, palette);
                        break;
                }
            }
        }

        readonly Dictionary<HdArt.Image, HdArt.Image> moved = new Dictionary<HdArt.Image, HdArt.Image>();
        Palette movedFrom, movedTo;

        /// <summary>
        /// The override of <paramref name="p"/> in other colours than its file's: each pixel moves as the original's there do
        /// (<see cref="HdFrameComposer.Show"/>), so the palette's entries that a dimmed screen leaves bright stay bright. Made once.
        /// </summary>
        HdArt.Image Shown(HdArt.Image img, Picture p, Palette files, Palette shown)
        {
            if (movedTo == null || !Same(files, movedFrom) || !Same(shown, movedTo)) moved.Clear();
            movedFrom = files;
            movedTo = shown;
            if (moved.TryGetValue(img, out var made)) return made;
            if (HdFrameComposer.ShownInOthers(p, null, files, shown))
            {
                made = new HdArt.Image { Width = img.Width, Height = img.Height, Pixels = (Color32[])img.Pixels.Clone(), Texture = img.Texture };
                HdFrameComposer.Show(MemoryMarshal.Cast<Color32, uint>(made.Pixels), img.Width, img.Height, p, null, files, shown);
            }
            else made = img;
            return moved[img] = made;
        }

        static bool Same(Palette a, Palette b) => a.Rgb.AsSpan().SequenceEqual(b.Rgb);

        static Color32 Colour(int k, Palette palette) =>
            k < 0 ? new Color32(0, 0, 0, 0) : new Color32(palette.Rgb[k * 3], palette.Rgb[k * 3 + 1], palette.Rgb[k * 3 + 2], 255);

        void FillBlock(int x, int y, int w, int h, Color32 c)
        {
            int W = Width * Scale, H = Height * Scale;
            for (int yy = Math.Max(0, y); yy < Math.Min(H, y + h); yy++)
                for (int xx = Math.Max(0, x); xx < Math.Min(W, x + w); xx++) Px[yy * W + xx] = c;
        }

        /// <summary>Whether the call keeps to a clip rectangle (DrawShaded, a picture drawn clipped, a part copied between the conversation's pages).</summary>
        static bool Clipped(IndexedCanvas.Op op) => op.Clip.W != 0 || op.Clip.H != 0;

        void DrawOriginal(Picture p, IndexedCanvas.Op op, Palette palette)
        {
            int h = Math.Min(p.Height, op.Rows);
            bool clipped = Clipped(op);
            for (int py = 0; py < h; py++)
                for (int px = 0; px < p.Width; px++)
                {
                    byte k = p.Pixels[p.Start + py * p.Width + px];
                    if (p.Transparent != SpriteSheet.NoTransparency && k == p.Transparent) continue;
                    int sx = op.X + (op.Mirror ? p.Width - 1 - px : px), sy = op.Y + py;
                    if (clipped && !op.Clip.Contains(sx, sy)) continue;
                    int colour = op.Recolour ?? (op.Remap != null ? op.Remap[k] : (byte)(k - op.Shade));
                    FillBlock(sx * Scale, sy * Scale, Scale, Scale, Colour(colour, palette));
                }
        }

        void DrawHd(HdArt.Image img, Picture p, IndexedCanvas.Op op)
        {
            int rows = Math.Min(p.Height, op.Rows);
            int dw = p.Width * Scale, dh = rows * Scale, W = Width * Scale, H = Height * Scale;
            float srcRows = img.Height * (float)rows / p.Height;   // a partly drawn picture uses the same share of the override
            bool clipped = Clipped(op);
            for (int dy = 0; dy < dh; dy++)
            {
                int ty = op.Y * Scale + dy;
                if (ty < 0 || ty >= H) continue;
                float v = HdPixels.Sharp((dy + 0.5f) / dh * srcRows, srcRows / dh) - 0.5f;
                for (int dx = 0; dx < dw; dx++)
                {
                    int tx = op.X * Scale + (op.Mirror ? dw - 1 - dx : dx);
                    if (tx < 0 || tx >= W) continue;
                    if (clipped && !op.Clip.Contains(tx / Scale, ty / Scale)) continue;
                    float u = HdPixels.Sharp((dx + 0.5f) / dw * img.Width, (float)img.Width / dw) - 0.5f;
                    var s = Sample(img, u, v);
                    if (s.a == 0) continue;
                    int i = ty * W + tx;
                    if (s.a == 255) { Px[i] = s; continue; }
                    var d = Px[i];
                    float a = s.a / 255f;
                    Px[i] = new Color32((byte)(s.r * a + d.r * (1 - a)), (byte)(s.g * a + d.g * (1 - a)), (byte)(s.b * a + d.b * (1 - a)),
                                        (byte)Mathf.Max(d.a, s.a));
                }
            }
        }

        /// <summary>Bilinear sample with premultiplied weights, so transparent neighbours don't darken edges.</summary>
        static Color32 Sample(HdArt.Image img, float u, float v)
        {
            int x0 = Mathf.FloorToInt(u), y0 = Mathf.FloorToInt(v);
            float fx = u - x0, fy = v - y0;
            float r = 0, g = 0, b = 0, a = 0;
            for (int j = 0; j < 2; j++)
                for (int i = 0; i < 2; i++)
                {
                    int x = Mathf.Clamp(x0 + i, 0, img.Width - 1), y = Mathf.Clamp(y0 + j, 0, img.Height - 1);
                    float w = (i == 0 ? 1 - fx : fx) * (j == 0 ? 1 - fy : fy);
                    var c = img.Pixels[y * img.Width + x];
                    float ca = c.a / 255f * w;
                    r += c.r * ca; g += c.g * ca; b += c.b * ca; a += ca;
                }
            if (a <= 0.0001f) return new Color32(0, 0, 0, 0);
            return new Color32((byte)Mathf.Clamp(r / a, 0, 255), (byte)Mathf.Clamp(g / a, 0, 255), (byte)Mathf.Clamp(b / a, 0, 255), (byte)Mathf.Clamp(a * 255, 0, 255));
        }

        /// <summary>RGBA bytes, bottom row first (for Texture2D.SetPixelData).</summary>
        public Color32[] BottomUp()
        {
            int W = Width * Scale, H = Height * Scale;
            var o = new Color32[Px.Length];
            for (int y = 0; y < H; y++) Array.Copy(Px, y * W, o, (H - 1 - y) * W, W);
            return o;
        }
    }
}
