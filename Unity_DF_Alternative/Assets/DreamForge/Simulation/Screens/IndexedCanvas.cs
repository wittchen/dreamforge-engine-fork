// SPDX-License-Identifier: GPL-3.0-only
using System;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>One picture from a sprite sheet: a single sprite, or a whole large picture stored one row per sprite.</summary>
    public readonly struct Picture
    {
        public readonly int Width, Height, Transparent, Start;
        public readonly byte[] Pixels;
        /// <summary>Where it comes from, for HD overrides (<see cref="HdArt"/>): RES file ("RES2"), entry, and the
        /// picture within the entry (-1 = the entry's only or whole picture) of how many. Null Res = no identity.</summary>
        public readonly string Res;
        public readonly int Entry, Frame, Frames;

        Picture(byte[] px, int start, int w, int h, int transparent, string res = null, int entry = -1, int frame = -1, int frames = 1)
        {
            Pixels = px; Start = start; Width = w; Height = h; Transparent = transparent;
            Res = res; Entry = entry; Frame = frame; Frames = frames;
        }

        public bool IsEmpty => Pixels == null;

        /// <summary>A large picture (height-1 sprites, one per row) as one image; otherwise sprite <paramref name="index"/>.</summary>
        public static Picture Of(SpriteSheet s, int index = 0) => Of(s, index, null, -1);

        /// <summary><see cref="Of(SpriteSheet, int)"/>, remembering that it is <paramref name="res"/> entry <paramref name="entry"/>.</summary>
        public static Picture Of(SpriteSheet s, int index, string res, int entry)
        {
            if (s == null) return default;
            if (s.Height == 1 && s.Count > 1) return new Picture(s.Pixels, 0, s.Width, s.Count, s.Transparent, res, entry, -1, 1);
            if (index < 0 || index >= s.Count) return default;
            return new Picture(s.Pixels, index * s.Width * s.Height, s.Width, s.Height, s.Transparent, res, entry,
                               s.Count > 1 ? index : -1, s.Count);
        }

        public bool Opaque(int x, int y)
        {
            if (Pixels == null || x < 0 || y < 0 || x >= Width || y >= Height) return false;
            return Transparent == SpriteSheet.NoTransparency || Pixels[Start + y * Width + x] != Transparent;
        }
    }

    /// <summary>
    /// A 320 x 400 (or any size) screen in palette indices, composed the way the game draws: pictures over each
    /// other, transparent colours skipped. Converted to RGBA once per change, so it can be checked pixel by pixel
    /// against screenshots of the original.
    /// </summary>
    public sealed class IndexedCanvas
    {
        public const short Clear = -1;
        public readonly int Width, Height;
        public readonly short[] Px;

        public IndexedCanvas(int w, int h) { Width = w; Height = h; Px = new short[w * h]; Fill(Clear); }

        /// <summary>One drawing call, recorded so the same screen can be composed again with HD pictures.</summary>
        public struct Op
        {
            public enum Kind { Fill, Rect, Draw }
            public Kind What;
            public Picture Picture;
            public int X, Y, W, H, Rows;
            public bool Mirror;
            public short Colour;
            public byte? Recolour;
            /// <summary>Palette index -> palette index for each drawn pixel (256 entries), null = none.</summary>
            public byte[] Remap;
            /// <summary>Palette steps subtracted from each pixel (<see cref="DrawShaded"/>), 0 = none.</summary>
            public int Shade;
            /// <summary>Clip rectangle of a <see cref="DrawShaded"/> (empty = the whole canvas).</summary>
            public ScreenBox Clip;
        }

        /// <summary>The calls since the last <see cref="Fill"/> (which starts a new list).</summary>
        public readonly System.Collections.Generic.List<Op> Ops = new System.Collections.Generic.List<Op>();

        public void Fill(short v)
        {
            Ops.Clear();
            Ops.Add(new Op { What = Op.Kind.Fill, Colour = v });
            for (int i = 0; i < Px.Length; i++) Px[i] = v;
        }

        public void Rect(int x, int y, int w, int h, byte colour)
        {
            Ops.Add(new Op { What = Op.Kind.Rect, X = x, Y = y, W = w, H = h, Colour = colour });
            for (int yy = Math.Max(0, y); yy < Math.Min(Height, y + h); yy++)
                for (int xx = Math.Max(0, x); xx < Math.Min(Width, x + w); xx++) Px[yy * Width + xx] = colour;
        }

        /// <summary>Makes the rectangle see-through again (<see cref="Clear"/>).</summary>
        public void Erase(int x, int y, int w, int h)
        {
            Ops.Add(new Op { What = Op.Kind.Rect, X = x, Y = y, W = w, H = h, Colour = Clear });
            for (int yy = Math.Max(0, y); yy < Math.Min(Height, y + h); yy++)
                for (int xx = Math.Max(0, x); xx < Math.Min(Width, x + w); xx++) Px[yy * Width + xx] = Clear;
        }

        /// <summary>
        /// Draws <paramref name="p"/> with its top left at (x, y), skipping its transparent colour. Only its first
        /// <paramref name="rows"/> rows when given. <paramref name="mirror"/> flips it left to right; <paramref name="remap"/>
        /// (256 entries) maps each drawn pixel's colour (the original's remapped blit, gfx_draw_res_remap).
        /// </summary>
        public void Draw(Picture p, int x, int y, bool mirror = false, int rows = int.MaxValue, byte? recolour = null, byte[] remap = null)
        {
            if (p.IsEmpty) return;
            Ops.Add(new Op { What = Op.Kind.Draw, Picture = p, X = x, Y = y, Mirror = mirror, Rows = rows, Recolour = recolour, Remap = remap });
            int h = Math.Min(p.Height, rows);
            for (int py = 0; py < h; py++)
            {
                int sy = y + py;
                if (sy < 0 || sy >= Height) continue;
                for (int px = 0; px < p.Width; px++)
                {
                    int sx = x + (mirror ? p.Width - 1 - px : px);
                    if (sx < 0 || sx >= Width) continue;
                    byte k = p.Pixels[p.Start + py * p.Width + px];
                    if (p.Transparent != SpriteSheet.NoTransparency && k == p.Transparent) continue;
                    Px[sy * Width + sx] = recolour ?? (remap != null ? remap[k] : k);
                }
            }
        }

        /// <summary>
        /// Draws <paramref name="p"/> as the original's shaded blit does: <paramref name="shade"/> subtracted from each
        /// pixel's palette index (as a byte), its transparent colour skipped, only inside <paramref name="clip"/>.
        /// </summary>
        public void DrawShaded(Picture p, int x, int y, int shade, ScreenBox clip)
        {
            if (p.IsEmpty) return;
            Ops.Add(new Op { What = Op.Kind.Draw, Picture = p, X = x, Y = y, Rows = int.MaxValue, Shade = shade, Clip = clip });
            int top = Math.Max(0, clip.Y), bottom = Math.Min(Height, clip.Y + clip.H);
            int left = Math.Max(0, clip.X), right = Math.Min(Width, clip.X + clip.W);
            for (int py = 0; py < p.Height; py++)
            {
                int sy = y + py;
                if (sy < top || sy >= bottom) continue;
                for (int px = 0; px < p.Width; px++)
                {
                    int sx = x + px;
                    if (sx < left || sx >= right) continue;
                    byte k = p.Pixels[p.Start + py * p.Width + px];
                    if (p.Transparent != SpriteSheet.NoTransparency && k == p.Transparent) continue;
                    Px[sy * Width + sx] = (byte)(k - shade);
                }
            }
        }

        /// <summary>Writes <paramref name="text"/> with its first glyph's top left at (x, y); returns the pen's end x.</summary>
        public int Text(GameFont font, string text, int x, int y)
        {
            foreach (char c in text)
            {
                if (c < GameFont.Characters) Draw(Picture.Of(font.Sheet, c, font.Res, font.Entry), x, y);
                x += font.Advance(c);
            }
            return x;
        }

        /// <summary>RGBA, top row first; <see cref="Clear"/> pixels get alpha 0.</summary>
        public byte[] ToRgba(Palette palette, bool bottomUp)
        {
            var o = new byte[Px.Length * 4];
            for (int y = 0; y < Height; y++)
            {
                int dy = bottomUp ? Height - 1 - y : y;
                for (int x = 0; x < Width; x++)
                {
                    int k = Px[y * Width + x], d = (dy * Width + x) * 4;
                    if (k < 0) continue;
                    o[d] = palette.Rgb[k * 3]; o[d + 1] = palette.Rgb[k * 3 + 1]; o[d + 2] = palette.Rgb[k * 3 + 2]; o[d + 3] = 255;
                }
            }
            return o;
        }
    }
}
