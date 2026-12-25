// SPDX-License-Identifier: GPL-3.0-only
using System;
using DreamForge.Core;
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
            public enum Kind { Fill, Rect, Draw, RepeatTop }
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
            /// <summary>Clip rectangle of a <see cref="Draw"/> or <see cref="DrawShaded"/> (empty = the whole canvas).</summary>
            public ScreenBox Clip;
        }

        /// <summary>The calls since the last <see cref="Fill"/> (which starts a new list).</summary>
        public readonly System.Collections.Generic.List<Op> Ops = new System.Collections.Generic.List<Op>();

        /// <summary>
        /// Counts the times calls were taken out of <see cref="Ops"/> or the list was replaced (<see cref="Fill"/>,
        /// <see cref="CopyFrom"/>, <see cref="CopyRegion"/>): a replay that only adds the new calls is wrong then (<see cref="Changed"/>).
        /// </summary>
        public int Resets;

        /// <summary>
        /// Takes the calls out of <see cref="Ops"/> that a later rectangle or a picture without see-through pixels covers
        /// wholly (they no longer show), so a canvas drawn on again and again keeps few calls. Off by default.
        /// </summary>
        public bool PruneCovered;

        // A new call covers the box: the earlier calls wholly inside it are taken out.
        void Covered(ScreenBox box)
        {
            if (!PruneCovered || box.W <= 0 || box.H <= 0) return;
            if (Ops.RemoveAll(o => o.What != Op.Kind.Fill && Inside(Bounds(o), box)) > 0) Resets++;
        }

        public void Fill(short v)
        {
            Resets++;
            Ops.Clear();
            Ops.Add(new Op { What = Op.Kind.Fill, Colour = v });
            for (int i = 0; i < Px.Length; i++) Px[i] = v;
        }

        public void Rect(int x, int y, int w, int h, byte colour)
        {
            Covered(Intersect(new ScreenBox(x, y, w, h), new ScreenBox(0, 0, Width, Height)));
            Ops.Add(new Op { What = Op.Kind.Rect, X = x, Y = y, W = w, H = h, Colour = colour });
            for (int yy = Math.Max(0, y); yy < Math.Min(Height, y + h); yy++)
                for (int xx = Math.Max(0, x); xx < Math.Min(Width, x + w); xx++) Px[yy * Width + xx] = colour;
        }

        /// <summary>Makes the rectangle see-through again (<see cref="Clear"/>).</summary>
        public void Erase(int x, int y, int w, int h)
        {
            Covered(Intersect(new ScreenBox(x, y, w, h), new ScreenBox(0, 0, Width, Height)));
            Ops.Add(new Op { What = Op.Kind.Rect, X = x, Y = y, W = w, H = h, Colour = Clear });
            for (int yy = Math.Max(0, y); yy < Math.Min(Height, y + h); yy++)
                for (int xx = Math.Max(0, x); xx < Math.Min(Width, x + w); xx++) Px[yy * Width + xx] = Clear;
        }

        /// <summary>Gives every row the top row's colours (the clouds above the 3D window, <see cref="ViewBackdrop.DrawBeyond"/>).</summary>
        public void RepeatTopRow()
        {
            Ops.Add(new Op { What = Op.Kind.RepeatTop });
            for (int row = 1; row < Height; row++) Array.Copy(Px, 0, Px, row * Width, Width);
        }

        // ==== Stage "automap", area 1: the line (begin) ====
        /// <summary>
        /// Draws a line in <paramref name="colour"/> from (<paramref name="col0"/>, <paramref name="row0"/>) to
        /// (<paramref name="col1"/>, <paramref name="row1"/>), both ends included, with the original's stepper: a column
        /// or a row straight, else Bresenham along the longer axis from the left end. No clip rectangle applies.
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/video/vga_modex.c", "pf_video_draw_line")]
        [NotOriginal(NotOriginalKind.Addition, "each pixel is recorded as a one-pixel rectangle, which every replay of the calls (HD) draws as it is; pixels off the canvas are left out, where the original wrote past the screen")]
        public void Line(int col0, int row0, int col1, int row1, byte colour)
        {
            int dc = col1 - col0;
            if (dc == 0)
            {
                for (int row = Math.Min(row0, row1); row <= Math.Max(row0, row1); row++) Plot(col0, row, colour);
                return;
            }
            if (dc < 0)
            {
                dc = -dc;
                (col0, col1) = (col1, col0);
                (row0, row1) = (row1, row0);
            }
            int dr = row1 - row0;
            if (dr == 0)
            {
                for (int col = col0; col <= col1; col++) Plot(col, row0, colour);
                return;
            }
            int step = 1;
            if (dr < 0) { dr = -dr; step = -1; }
            int major = dr > dc ? dr : dc, minor = dr > dc ? dc : dr;
            int lt = minor << 1, err = lt - major, ge = err - major;
            int c = col0, r = row0;
            for (int n = major + 1; n > 0; n--)
            {
                Plot(c, r, colour);
                if (dr <= dc)
                {
                    c++;
                    if (err < 0) err += lt; else { err += ge; r += step; }
                }
                else
                {
                    r += step;
                    if (err < 0) err += lt; else { c++; err += ge; }
                }
            }
        }

        void Plot(int col, int row, byte colour)
        {
            if (col >= 0 && row >= 0 && col < Width && row < Height) Rect(col, row, 1, 1, colour);
        }
        // ==== Stage "automap", area 1: the line (end) ====

        /// <summary>
        /// Draws <paramref name="p"/> with its top left at (x, y), skipping its transparent colour. Only its first
        /// <paramref name="rows"/> rows when given. <paramref name="mirror"/> flips it left to right; <paramref name="remap"/>
        /// (256 entries) maps each drawn pixel's colour (the original's remapped blit, gfx_draw_res_remap). A non-empty
        /// <paramref name="clip"/> keeps the drawing inside it (the original's clip window, gfx_set_clip).
        /// </summary>
        public void Draw(Picture p, int x, int y, bool mirror = false, int rows = int.MaxValue, byte? recolour = null, byte[] remap = null,
                         ScreenBox clip = default)
        {
            if (p.IsEmpty) return;
            var op = new Op { What = Op.Kind.Draw, Picture = p, X = x, Y = y, Mirror = mirror, Rows = rows, Recolour = recolour, Remap = remap, Clip = clip };
            bool clipped = clip.W != 0 || clip.H != 0, opaque = true;
            int h = Math.Min(p.Height, rows);
            for (int py = 0; py < h; py++)
            {
                int sy = y + py;
                if (sy < 0 || sy >= Height) continue;
                for (int px = 0; px < p.Width; px++)
                {
                    int sx = x + (mirror ? p.Width - 1 - px : px);
                    if (sx < 0 || sx >= Width || clipped && !clip.Contains(sx, sy)) continue;
                    byte k = p.Pixels[p.Start + py * p.Width + px];
                    if (p.Transparent != SpriteSheet.NoTransparency && k == p.Transparent) { opaque = false; continue; }
                    Px[sy * Width + sx] = recolour ?? (remap != null ? remap[k] : k);
                }
            }
            if (opaque) Covered(Bounds(op));
            Ops.Add(op);
        }

        /// <summary>
        /// Draws <paramref name="p"/> as the original's shaded blit does: <paramref name="shade"/> subtracted from each
        /// pixel's palette index (as a byte), its transparent colour skipped, only inside <paramref name="clip"/>.
        /// </summary>
        public void DrawShaded(Picture p, int x, int y, int shade, ScreenBox clip) => DrawShaded(p, x, y, shade, null, clip);

        /// <summary>As above, each pixel's colour through <paramref name="map"/> (256 entries) instead of less the shade.</summary>
        public void DrawShaded(Picture p, int x, int y, byte[] map, ScreenBox clip) => DrawShaded(p, x, y, 0, map, clip);

        void DrawShaded(Picture p, int x, int y, int shade, byte[] map, ScreenBox clip)
        {
            if (p.IsEmpty) return;
            Ops.Add(new Op { What = Op.Kind.Draw, Picture = p, X = x, Y = y, Rows = int.MaxValue, Shade = shade, Remap = map, Clip = clip });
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
                    Px[sy * Width + sx] = map != null ? map[k] : (byte)(k - shade);
                }
            }
        }

        /// <summary>
        /// Writes <paramref name="text"/> with its first glyph's top left at (x, y); returns the pen's end x. A
        /// <paramref name="colour"/> map (256 entries) maps each glyph pixel's colour, as the original's text colour does
        /// (text_set_colour: the remap table the glyphs are drawn through; null = unchanged).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_draw_string")]
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_set_colour")]
        public int Text(GameFont font, string text, int x, int y, byte[] colour = null)
        {
            foreach (char c in text)
            {
                Draw(Picture.Of(font.Sheet, GameFont.Glyph(c), font.Res, font.Entry), x, y, remap: colour);
                x += font.Advance(c);
            }
            return x;
        }

        /// <summary>
        /// Makes this canvas a copy of <paramref name="source"/>: its pixels and its calls (the original's copy of a whole
        /// video page, pf_video_copy_page).
        /// </summary>
        public void CopyFrom(IndexedCanvas source)
        {
            if (source.Width != Width || source.Height != Height) throw new ArgumentException("the canvases differ in size");
            Array.Copy(source.Px, Px, Px.Length);
            Resets++;
            Ops.Clear();
            Ops.AddRange(source.Ops);
        }

        /// <summary>
        /// Copies <paramref name="box"/> of <paramref name="source"/> onto this canvas (the original's copy of a part of a
        /// video page, pf_video_copy_rect). The pixels are copied; the calls are the source's calls kept to the box, after
        /// the calls of this canvas that lay wholly inside it are taken out, so a replay draws the same picture.
        /// </summary>
        public void CopyRegion(IndexedCanvas source, ScreenBox box)
        {
            if (source.Width != Width || source.Height != Height) throw new ArgumentException("the canvases differ in size");
            box = Intersect(box, new ScreenBox(0, 0, Width, Height));
            if (box.W <= 0 || box.H <= 0) return;
            for (int yy = box.Y; yy < box.Y + box.H; yy++) Array.Copy(source.Px, yy * Width + box.X, Px, yy * Width + box.X, box.W);
            int before = Ops.Count;
            Ops.RemoveAll(o => o.What != Op.Kind.Fill && Inside(Bounds(o), box));
            if (Ops.Count != before) Resets++;
            foreach (var o in source.Ops)
            {
                var b = Intersect(Bounds(o), box);
                if (b.W <= 0 || b.H <= 0) continue;
                var kept = o;
                if (o.What == Op.Kind.Draw) { if (!Inside(Bounds(o), box) || o.Clip.W != 0 || o.Clip.H != 0) kept.Clip = b; }
                else { kept.What = Op.Kind.Rect; kept.X = b.X; kept.Y = b.Y; kept.W = b.W; kept.H = b.H; }
                Ops.Add(kept);
            }
        }

        /// <summary>The side of the squares <see cref="Changed"/> looks at.</summary>
        const int Square = 16;

        /// <summary>How many calls <see cref="Ops"/> and <paramref name="before"/>, an earlier list of this canvas, begin with alike.</summary>
        public int SameStart(System.Collections.Generic.IReadOnlyList<Op> before)
        {
            var all = new ScreenBox(0, 0, Width, Height);
            int n = 0;
            while (n < Ops.Count && n < before.Count && SameWithin(Ops[n], before[n], all)) n++;
            return n;
        }

        /// <summary>
        /// The parts of the canvas where a replay of <see cref="Ops"/> may differ from one of <paramref name="before"/>, an
        /// earlier list of this canvas: the squares other calls show in now, or the same in another order. The conversation's
        /// pages take calls out and add them again at the end (<see cref="CopyRegion"/>), mostly for a mouth's few pixels.
        /// </summary>
        public System.Collections.Generic.List<ScreenBox> Changed(System.Collections.Generic.IReadOnlyList<Op> before)
        {
            var changed = new System.Collections.Generic.List<ScreenBox>();
            int start = SameStart(before);
            // Only the calls behind the common start can differ: the box around them, square by square.
            int left = Width, top = Height, right = 0, bottom = 0;
            foreach (var ops in new[] { before, Ops })
                for (int n = start; n < ops.Count; n++)
                {
                    var b = Bounds(ops[n]);
                    if (b.W <= 0 || b.H <= 0) continue;
                    left = Math.Min(left, b.X);
                    top = Math.Min(top, b.Y);
                    right = Math.Max(right, b.X + b.W);
                    bottom = Math.Max(bottom, b.Y + b.H);
                }
            for (int y = top; y < bottom; y += Square)
            {
                int from = -1, h = Math.Min(Square, bottom - y);      // the first column of the changed squares side by side
                for (int x = left; x < right; x += Square)
                {
                    bool same = SameCalls(before, start, new ScreenBox(x, y, Math.Min(Square, right - x), h));
                    if (!same && from < 0) from = x;
                    if (same && from >= 0) { changed.Add(new ScreenBox(from, y, x - from, h)); from = -1; }
                }
                if (from >= 0) changed.Add(new ScreenBox(from, y, right - from, h));
            }
            return changed;
        }

        // Whether both lists, alike up to `start`, draw the same in the box: the same calls touch it in the same order, from the
        // last fill or rectangle on that covers it wholly.
        bool SameCalls(System.Collections.Generic.IReadOnlyList<Op> before, int start, ScreenBox box)
        {
            if (Next(before, start, box) == before.Count && Next(Ops, start, box) == Ops.Count) return true;
            int a = LastCover(before, box), b = LastCover(Ops, box);
            while (a < before.Count && b < Ops.Count && SameWithin(before[a], Ops[b], box))
            {
                a = Next(before, a + 1, box);
                b = Next(Ops, b + 1, box);
            }
            return a == before.Count && b == Ops.Count;
        }

        // The first call from `n` on that touches the box; the list's count for none.
        int Next(System.Collections.Generic.IReadOnlyList<Op> ops, int n, ScreenBox box)
        {
            while (n < ops.Count && !Touches(ops[n], box)) n++;
            return n;
        }

        // The last fill or rectangle that covers the box wholly; every list begins with a fill.
        int LastCover(System.Collections.Generic.IReadOnlyList<Op> ops, ScreenBox box)
        {
            int n = ops.Count - 1;
            while (n > 0 && !(Flat(ops[n]) && Inside(box, Bounds(ops[n])))) n--;
            return n;
        }

        static bool Flat(Op o) => o.What == Op.Kind.Fill || o.What == Op.Kind.Rect;

        /// <summary>Whether the call may change a pixel of the box.</summary>
        public bool Touches(Op o, ScreenBox box)
        {
            var b = Intersect(Bounds(o), box);
            return b.W > 0 && b.H > 0;
        }

        // Whether both calls draw the same in the box.
        bool SameWithin(Op a, Op b, ScreenBox box)
        {
            if (Flat(a) != Flat(b) || !Flat(a) && a.What != b.What || a.Colour != b.Colour) return false;
            ScreenBox x = Intersect(Bounds(a), box), y = Intersect(Bounds(b), box);
            if (x.X != y.X || x.Y != y.Y || x.W != y.W || x.H != y.H) return false;
            if (a.What != Op.Kind.Draw) return true;
            Picture p = a.Picture, q = b.Picture;
            return p.Res == q.Res && p.Entry == q.Entry && p.Frame == q.Frame && p.Pixels == q.Pixels && p.Start == q.Start
                   && p.Width == q.Width && p.Height == q.Height && a.X == b.X && a.Y == b.Y && a.Mirror == b.Mirror && a.Rows == b.Rows
                   && a.Recolour == b.Recolour && a.Remap == b.Remap && a.Shade == b.Shade;
        }

        // The pixels a call may change: a fill the whole canvas, a rectangle itself, a picture its rectangle within its clip.
        ScreenBox Bounds(Op o)
        {
            var all = new ScreenBox(0, 0, Width, Height);
            switch (o.What)
            {
                case Op.Kind.Fill:
                case Op.Kind.RepeatTop: return all;
                case Op.Kind.Rect: return Intersect(new ScreenBox(o.X, o.Y, o.W, o.H), all);
                default:
                    var b = Intersect(new ScreenBox(o.X, o.Y, o.Picture.Width, Math.Min(o.Picture.Height, o.Rows)), all);
                    return o.Clip.W != 0 || o.Clip.H != 0 ? Intersect(b, o.Clip) : b;
            }
        }

        public static ScreenBox Intersect(ScreenBox a, ScreenBox b)
        {
            int x0 = Math.Max(a.X, b.X), y0 = Math.Max(a.Y, b.Y);
            int x1 = Math.Min(a.X + a.W, b.X + b.W), y1 = Math.Min(a.Y + a.H, b.Y + b.H);
            return new ScreenBox(x0, y0, Math.Max(0, x1 - x0), Math.Max(0, y1 - y0));
        }

        static bool Inside(ScreenBox a, ScreenBox b) =>
            a.W <= 0 || a.H <= 0 || a.X >= b.X && a.Y >= b.Y && a.X + a.W <= b.X + b.W && a.Y + a.H <= b.Y + b.H;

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
