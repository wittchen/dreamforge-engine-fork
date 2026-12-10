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
    public static class ViewSky
    {
        /// <summary>Where the original's 3D window sits on its 320 x 400 screen.</summary>
        public const int WindowColumn = 0x20, WindowRow = 4;
        /// <summary>Cloud tiles across the window, each 8 pixels wide (and 128 high).</summary>
        public const int Tiles = 0x20, TileWidth = 8;
        /// <summary>Rows of the sky: the window's upper half.</summary>
        public const int Rows = 0x80;
        /// <summary>The variants of a cloud tile; darker rows of variants at light levels 9 and 10.</summary>
        public const int TileVariants = 7;

        /// <summary>The upper half of the window in the sky colour for <paramref name="lightLevel"/> (a level whose ceiling byte is the layout's sky colour).</summary>
        [PortedFrom("revenloft-re", "src/engine/view/frame.c", "view_render_scene")]
        public static void Fill(IndexedCanvas c, ViewLayout v, int lightLevel) =>
            c.Rect(0, 0, ViewBackdrop.Size, Rows, (byte)v.SkyFillByLight[Math.Max(0, Math.Min(v.SkyFillByLight.Length - 1, lightLevel))]);

        /// <summary>
        /// The set's objects at <paramref name="hour"/>: object 0 becomes the sun by day (light below 10) or night picture
        /// <paramref name="nightPicture"/> by night, at the hour's compass angle and row.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "sky_hourly_update")]
        public static SkyObject[] ObjectsAt(SkySet set, ViewLayout v, int hour, int nightPicture)
        {
            var o = (SkyObject[])set.Objects.Clone();
            if (o.Length == 0) return o;
            int picture = v.HourDarkness[hour] < 10 ? v.SunPicture : nightPicture;
            o[0] = new SkyObject((short)picture, (short)v.HourSunAngle[hour], o[0].Width, (short)v.HourSunRow[hour]);
            return o;
        }

        /// <summary>
        /// The left screen column of an object <paramref name="width"/> wide at compass angle <paramref name="angle"/>
        /// seen facing <paramref name="facing"/>: 128 pixels per 36 degrees from column 0xA0, the screen's middle.
        /// </summary>
        public static int Column(int angle, int facing, int width) => 0xA0 - ((angle - facing) * 128 + 0x12) / 0x24 - width / 2;

        /// <summary>
        /// Draws sky set <paramref name="set"/> (objects as <see cref="ObjectsAt"/> gives them) at shade level
        /// <paramref name="lightLevel"/> for the party facing <paramref name="facing"/>. <paramref name="picture"/> gives
        /// a RES8 entry as a picture (empty when missing). Object 0 is shaded by half the level if it is the sun
        /// (<paramref name="sunPicture"/>), not at all if it is the moon. The clouds come from a generator of their own
        /// seeded from the facing, as the original seeds its one generator; the original's seed from the tick count after
        /// the sky belongs to the game's state, and the simulation sets it where the original draws the sky.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "view_draw_sky")]
        public static void Draw(IndexedCanvas c, SkySet set, SkyObject[] objects, Func<int, Picture> picture, int lightLevel, int facing,
                                int sunPicture)
        {
            var window = new ScreenBox(0, 0, ViewBackdrop.Size, Rows);
            var random = new OriginalRandom((uint)facing);
            int tileOffset = lightLevel <= 8 ? 0 : lightLevel == 9 ? 8 : lightLevel == 10 ? 0x10 : -1;
            int tileShade = lightLevel <= 8 ? lightLevel : 8;
            if (tileOffset >= 0)
                for (int i = 0; i < Tiles; i++)
                    c.DrawShaded(picture(set.TileBase + tileOffset + (random.Next() * TileVariants >> 15)), i * TileWidth, 0, tileShade,
                                 new ScreenBox(0, 0, ViewBackdrop.Size, ViewBackdrop.Size));   // unclipped: the floor covers what falls below
            for (int i = 0; i < objects.Length; i++)
            {
                var o = objects[i];
                if (i > 0 && o.Picture == 0) break;
                int shade = Math.Min(lightLevel, 8);
                if (i == 0)
                {
                    shade /= 2;
                    if (o.Picture != sunPicture) shade = 0;
                }
                int entry = o.Picture >= 8 ? o.Picture + set.TileBase : o.Picture;
                int x = Column(o.Angle, facing, o.Width);
                if (!(x < 0x120 && o.Width + x >= 0x20))
                {
                    x = Column(o.Angle + 0x168, facing, o.Width);
                    if (!(x < 0x120 && o.Width + x >= 0x20)) x = Column(o.Angle - 0x168, facing, o.Width);
                }
                c.DrawShaded(picture(entry), x - WindowColumn, o.Row - WindowRow, shade, window);
            }
        }
    }
}
