// SPDX-License-Identifier: GPL-3.0-only
// The sky in the upper half of the 3D window on levels with one (docs/formats/sintab.md, "Sky").
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// What the original draws into the upper half of its 3D window on a level with a sky: a flat sky colour, or a band
    /// of 32 cloud tiles chosen at random (seeded from the facing, so it stays put) with the sun or moon and the
    /// mountains of the level's sky set over it, placed by their compass angle. The window's pixels are the canvas's;
    /// the original's screen has the window at column 0x20, row 4.
    /// </summary>
    /// <summary>A lightning in the sky (P): its picture, where it stands (in the party's degrees) and how wide it counts; width 0: none.</summary>
    public struct SkyFlash { public int Entry, Angle, Width; }

    public static class ViewSky
    {
        /// <summary>Where the original's 3D window sits on its 320 x 400 screen.</summary>
        public const int WindowColumn = 0x20, WindowRow = 4;
        /// <summary>Cloud tiles across the window, each 8 pixels wide (and 128 high).</summary>
        public const int Tiles = 0x20, TileWidth = 8;
        /// <summary>Rows of the sky: the window's upper half.</summary>
        public const int Rows = 0x80;
        /// <summary>The variants of a cloud tile, and the entries from one row of tiles to the next darker one.</summary>
        public const int TileVariants = 7, TileStep = 8;

        /// <summary>The upper half of the window in the sky colour for <paramref name="lightLevel"/> (a level whose ceiling byte is the layout's sky colour).</summary>
        [PortedFrom("revenloft-re", "src/engine/view/frame.c", "view_render_scene")]
        public static void Fill(IndexedCanvas c, ViewLayout v, int lightLevel) =>
            c.Rect(0, 0, ViewBackdrop.Size, Rows, (byte)v.SkyFillByLight[Math.Max(0, Math.Min(v.SkyFillByLight.Length - 1, lightLevel))]);

        /// <summary>
        /// The left screen column of an object <paramref name="width"/> wide at compass angle <paramref name="angle"/>
        /// seen facing <paramref name="facing"/>: 128 pixels per 36 degrees from column 0xA0, the screen's middle. At whole
        /// degrees, the only ones the original has, it is the original's column.
        /// </summary>
        public static int Column(int angle, double facing, int width) => 0xA0 - (int)(((angle - facing) * 128 + 0x12) / 0x24) - width / 2;

        /// <summary>
        /// Draws sky set <paramref name="set"/> (objects as the hours left them, SkyClock.HourlyUpdate) at shade level
        /// <paramref name="lightLevel"/> for the party facing <paramref name="facing"/>. <paramref name="picture"/> gives
        /// a RES8 entry as a picture (empty when missing). Object 0 is shaded by half the level if it is the sun
        /// (the sun picture of <paramref name="v"/>), not at all if it is the moon. The clouds come from a generator of their own
        /// seeded from the facing's whole degree, as the original seeds its one generator; the original's seed from the tick count after
        /// the sky belongs to the game's state, and the simulation sets it where the original draws the sky.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "view_draw_sky")]
        [PortedFrom("menzo-code2", "0x00047754")]
        public static void Draw(IndexedCanvas c, SkySet set, SkyObject[] objects, Func<int, Picture> picture, int lightLevel, double facing,
                                ViewLayout v, RowShade colours = null, SkyFlash flash = default)
        {
            var random = new OriginalRandom((uint)Facing.Wrap((int)Math.Floor(facing + 0.5)));
            int tileOffset = lightLevel <= 8 || v.OneRowOfSkyTiles ? 0 : lightLevel == 9 ? TileStep : lightLevel == 10 ? 2 * TileStep : -1;
            int tileShade = lightLevel <= 8 ? lightLevel : 8;
            if (tileOffset >= 0)
                for (int i = 0; i < Tiles; i++)
                    Shaded(c, picture(set.TileBase + tileOffset + (random.Next() * TileVariants >> 15)), i * TileWidth, 0, tileShade,
                           new ScreenBox(0, 0, ViewBackdrop.Size, ViewBackdrop.Size), colours);   // unclipped: the floor covers what falls below
            DrawObjects(c, set, objects, picture, lightLevel, facing, v, colours, flash, top: 0, rows: Rows);
        }

        /// <summary>
        /// The sky objects of <see cref="Draw"/>, over the clouds already drawn: the window's top row is row
        /// <paramref name="top"/> of <paramref name="c"/>, and only the canvas's first <paramref name="rows"/> rows are
        /// drawn on. The window has them at 0 and <see cref="Rows"/>; mouse look's strip above the window
        /// (<see cref="ViewBackdrop.DrawBeyond"/>) has the window's top row just below its last.
        /// </summary>
        internal static void DrawObjects(IndexedCanvas c, SkySet set, SkyObject[] objects, Func<int, Picture> picture, int lightLevel, double facing,
                                         ViewLayout v, RowShade colours, SkyFlash flash, int top, int rows)
        {
            var clip = new ScreenBox(0, 0, ViewBackdrop.Size, rows);
            for (int i = 0; i < objects.Length; i++)
            {
                var o = objects[i];
                if (i > 0 && o.Picture == 0) break;
                int shade = Math.Min(lightLevel, 8);
                if (i == 0)
                {
                    shade /= 2;
                    if (o.Picture != v.SunPicture) shade = 0;
                }
                int entry = Entry(v, set, i, o.Picture);
                int x = Column(o.Angle, facing, o.Width);
                if (!(x < 0x120 && o.Width + x >= 0x20))
                {
                    x = Column(o.Angle + 0x168, facing, o.Width);
                    if (!(x < 0x120 && o.Width + x >= 0x20)) x = Column(o.Angle - 0x168, facing, o.Width);
                }
                Shaded(c, picture(entry), x - WindowColumn, top + o.Row - WindowRow + (i > 0 ? v.SkyObjectsLower : 0), shade, clip, colours);
                if (i == 0 && flash.Width > 0) Shaded(c, picture(flash.Entry), Column(flash.Angle, facing, flash.Width) - WindowColumn, top, 0, clip, colours);
            }
        }

        /// <summary>The entry of the sky pictures' file that picture <paramref name="picture"/> of sky object <paramref name="i"/> is (<see cref="ViewLayout.OneRowOfSkyTiles"/>).</summary>
        public static int Entry(ViewLayout v, SkySet set, int i, int picture) =>
            (v.OneRowOfSkyTiles ? i > 0 : picture >= 8) ? picture + set.TileBase : picture;

        /// <summary>
        /// Entry <paramref name="entry"/> of <paramref name="file"/>, the game's sky pictures (<paramref name="name"/>), or
        /// empty. An entry of no length stands where the next one does, and the original reads from there without asking for
        /// its length (0x00050ca0): P's fifth cloud tile shows as its sixth, and is that entry's picture for an HD file too.
        /// </summary>
        public static Picture Read(ResFile file, string name, int entry)
        {
            if (entry < 0 || entry >= file.Entries.Count) return default;
            while (entry + 1 < file.Entries.Count && file.Entries[entry].Size == 0) entry++;
            return Picture.Of(SpriteSheet.Decode(file.ReadEntry(file.Entries[entry])), 0, name, entry);
        }

        static void Shaded(IndexedCanvas c, Picture p, int x, int y, int shade, ScreenBox clip, RowShade colours)
        {
            if (colours?.Colours == null) c.DrawShaded(p, x, y, shade, clip);
            else c.DrawShaded(p, x, y, colours.Map(shade), clip);
        }
    }
}
