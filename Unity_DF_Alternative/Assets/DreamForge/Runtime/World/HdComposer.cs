// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DreamForge.Formats;
using Unity.Collections;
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
    /// map; a call keeps to its clip rectangle as the canvas does (a shaded one with an empty clip draws nothing there and
    /// here the whole picture; no caller passes one). On a brightened or dimmed screen the overrides are brightened and
    /// dimmed as their originals (<see cref="Shown"/>).
    /// </summary>
    public sealed class HdComposer
    {
        public readonly int Width, Height, Scale;
        public readonly Color32[] Px;   // top row first
        /// <summary>The calls <see cref="Px"/> shows; none: compose all.</summary>
        readonly List<IndexedCanvas.Op> drawn = new List<IndexedCanvas.Op>();

        public HdComposer(int width, int height, int scale)
        {
            Width = width; Height = height; Scale = Mathf.Max(1, scale);
            Px = new Color32[width * Scale * height * Scale];
        }

        /// <summary>
        /// Plays the canvas's calls, with <paramref name="again"/> (other colours, other pictures) all of them, else only what
        /// differs from the last time: a layer that only grew (the inventory's whole-screen layer gains calls with each click
        /// until it closes) is drawn on, and where calls were taken out or replaced (the conversation's pages, a mouth that
        /// moves) the changed parts alone are composed again, pixel for pixel as the whole would be.
        /// The overrides go from the colours <paramref name="files"/> to <paramref name="palette"/> (null: they keep theirs).
        /// </summary>
        public void Compose(IndexedCanvas canvas, Palette palette, HdArt hd, bool again = true, Palette files = null)
        {
            if (again) drawn.Clear();
            int same = canvas.SameStart(drawn);
            if (same == drawn.Count) Play(canvas, palette, hd, files, same, new ScreenBox(0, 0, Width, Height));
            else
                foreach (var part in canvas.Changed(drawn)) Play(canvas, palette, hd, files, 0, part);
            drawn.Clear();
            drawn.AddRange(canvas.Ops);
        }

        // The calls from `from` on, kept to `part` of the canvas.
        void Play(IndexedCanvas canvas, Palette palette, HdArt hd, Palette files, int from, ScreenBox part)
        {
            for (int n = from; n < canvas.Ops.Count; n++)
            {
                var op = canvas.Ops[n];
                if (!canvas.Touches(op, part)) continue;
                switch (op.What)
                {
                    case IndexedCanvas.Op.Kind.Fill:
                        FillBlock(part, Colour(op.Colour, palette));
                        break;
                    case IndexedCanvas.Op.Kind.Rect:
                        FillBlock(IndexedCanvas.Intersect(new ScreenBox(op.X, op.Y, op.W, op.H), part), Colour(op.Colour, palette));
                        break;
                    case IndexedCanvas.Op.Kind.Draw:
                        var p = op.Picture;
                        bool mapped = op.Recolour != null || op.Remap != null || op.Shade != 0;
                        var img = !mapped && p.Res != null ? hd?.Get(p.Res, p.Entry, p.Frame, p.Frames) : null;
                        var box = Clipped(op) ? IndexedCanvas.Intersect(op.Clip, part) : part;
                        if (img != null) DrawHd(files != null ? Shown(img, p, files, palette) : img, p, op, box);
                        else DrawOriginal(p, op, palette, box);
                        break;
                }
            }
        }

        readonly Dictionary<HdArt.Image, HdArt.Image> moved = new Dictionary<HdArt.Image, HdArt.Image>();
        Palette movedFrom, movedTo;

        /// <summary>The override of <paramref name="p"/> in the colours shown (<see cref="HdArt.Image.Shown"/>), made once.</summary>
        HdArt.Image Shown(HdArt.Image img, Picture p, Palette files, Palette shown)
        {
            if (movedTo == null || !Same(files, movedFrom) || !Same(shown, movedTo)) moved.Clear();
            movedFrom = files;
            movedTo = shown;
            return moved.TryGetValue(img, out var made) ? made : moved[img] = img.Shown(p, files, shown);
        }

        static bool Same(Palette a, Palette b) => a.Rgb.AsSpan().SequenceEqual(b.Rgb);

        static Color32 Colour(int k, Palette palette) =>
            k < 0 ? new Color32(0, 0, 0, 0) : new Color32(palette.Rgb[k * 3], palette.Rgb[k * 3 + 1], palette.Rgb[k * 3 + 2], 255);

        // A box of the canvas's pixels, within the canvas, in one colour.
        void FillBlock(ScreenBox box, Color32 c)
        {
            int W = Width * Scale;
            for (int y = box.Y * Scale; y < (box.Y + box.H) * Scale; y++)
                for (int x = box.X * Scale; x < (box.X + box.W) * Scale; x++) Px[y * W + x] = c;
        }

        /// <summary>Whether the call keeps to a clip rectangle (DrawShaded, a picture drawn clipped, a part copied between the conversation's pages).</summary>
        static bool Clipped(IndexedCanvas.Op op) => op.Clip.W != 0 || op.Clip.H != 0;

        void DrawOriginal(Picture p, IndexedCanvas.Op op, Palette palette, ScreenBox box)
        {
            int h = Math.Min(p.Height, op.Rows);
            for (int py = Math.Max(0, box.Y - op.Y); py < Math.Min(h, box.Y + box.H - op.Y); py++)
                for (int px = 0; px < p.Width; px++)
                {
                    byte k = p.Pixels[p.Start + py * p.Width + px];
                    if (p.Transparent != SpriteSheet.NoTransparency && k == p.Transparent) continue;
                    int sx = op.X + (op.Mirror ? p.Width - 1 - px : px), sy = op.Y + py;
                    if (!box.Contains(sx, sy)) continue;
                    int colour = op.Recolour ?? (op.Remap != null ? op.Remap[k] : (byte)(k - op.Shade));
                    FillBlock(new ScreenBox(sx, sy, 1, 1), Colour(colour, palette));
                }
        }

        void DrawHd(HdArt.Image img, Picture p, IndexedCanvas.Op op, ScreenBox box)
        {
            int rows = Math.Min(p.Height, op.Rows);
            int dw = p.Width * Scale, dh = rows * Scale, W = Width * Scale;
            int x0 = op.X * Scale, y0 = op.Y * Scale, left = box.X * Scale, right = (box.X + box.W) * Scale;
            int first = Math.Max(0, op.Mirror ? x0 + dw - right : left - x0), last = Math.Min(dw, op.Mirror ? x0 + dw - left : right - x0);
            float srcRows = img.Height * (float)rows / p.Height;   // a partly drawn picture uses the same share of the override
            var us = new float[Math.Max(0, last - first)];         // where each column reads, the same in every row
            for (int dx = first; dx < last; dx++) us[dx - first] = HdPixels.Sharp((dx + 0.5f) / dw * img.Width, (float)img.Width / dw) - 0.5f;
            for (int dy = Math.Max(0, box.Y * Scale - y0); dy < Math.Min(dh, (box.Y + box.H) * Scale - y0); dy++)
            {
                int ty = y0 + dy;
                float v = HdPixels.Sharp((dy + 0.5f) / dh * srcRows, srcRows / dh) - 0.5f;
                for (int dx = first; dx < last; dx++)
                {
                    int tx = x0 + (op.Mirror ? dw - 1 - dx : dx);
                    var s = Sample(img, us[dx - first], v);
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
            if (fx == 0 && fy == 0 && x0 >= 0 && y0 >= 0 && x0 < img.Width && y0 < img.Height)
            {
                // Right on a pixel, as nearly all are of a picture enlarged a whole number of times: no neighbour counts.
                var one = img.Pixels[y0 * img.Width + x0];
                if (one.a == 255) return one;
                if (one.a == 0) return new Color32(0, 0, 0, 0);
            }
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

        /// <summary>Fills the RGBA32 texture <paramref name="t"/> of the same size, whose bottom row is the first.</summary>
        public void CopyTo(Texture2D t)
        {
            int W = Width * Scale, H = Height * Scale;
            var rows = t.GetRawTextureData<Color32>();
            for (int y = 0; y < H; y++) NativeArray<Color32>.Copy(Px, y * W, rows, (H - 1 - y) * W, W);
            t.Apply(false);
        }
    }
}
