// SPDX-License-Identifier: GPL-3.0-only
// The original's distance shading of the 3D view: the wall shade table and the floor and ceiling shade per screen row
// (docs/formats/sintab.md, "Shading").
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The shading tables for one light level: a dithered pair of shade steps per drawn wall size (walls) and the shade
    /// of each screen row of the floor and the ceiling. A shade step darkens a pixel by subtracting it from the palette
    /// index; the palettes are ordered in ramps.
    /// </summary>
    public sealed class RowShade
    {
        /// <summary>
        /// The original's 256-byte row block: 128 bytes g_view_row_shade_rev, then 128 bytes g_view_row_shade
        /// (src/engine/view/x86/floor.asm). The floor reads bytes 1 to 128 from the window's bottom edge to the horizon,
        /// the ceiling bytes 255 down to 128 from the top edge.
        /// </summary>
        public readonly sbyte[] Block = new sbyte[256];
        /// <summary>Per drawn wall size: shade step in the low byte, the alternate (for dithering) in the high byte.</summary>
        public readonly ushort[] Walls;
        /// <summary>The pair of the farthest size (g_view_far_shade).</summary>
        public ushort Far { get; private set; }
        /// <summary>The light level the tables were built for (0 bright to 10 dark; g_shade_level).</summary>
        public int Level { get; private set; }

        /// <summary>The colours of the shade steps (<see cref="ShadeTables.Zone"/>, P); null: a step takes one off the colour's number.</summary>
        public byte[] Colours;
        readonly byte[][] maps = new byte[ShadeTables.Steps][];

        RowShade(int sizes) { Walls = new ushort[sizes]; }

        /// <summary>The colour drawn for <paramref name="index"/> darkened by <paramref name="step"/> steps.</summary>
        [PortedFrom("prophet-code2", "0x00059d00, 0x00059fd0, 0x000618fc")]
        public static byte Colour(byte[] colours, int index, int step) =>
            colours == null ? (byte)(index - step) : colours[Math.Max(0, Math.Min(ShadeTables.Steps - 1, step)) << 8 | index & 0xFF];

        /// <summary><see cref="Colour(byte[], int, int)"/> with these tables' colours.</summary>
        public byte Colour(int index, int step) => Colour(Colours, index, step);

        /// <summary>The 256 colours of <paramref name="step"/>, for a picture drawn through them.</summary>
        public byte[] Map(int step)
        {
            step = Math.Max(0, Math.Min(ShadeTables.Steps - 1, step));
            if (maps[step] != null) return maps[step];
            var m = new byte[256];
            for (int k = 0; k < 256; k++) m[k] = Colour(k, step);
            return maps[step] = m;
        }

        /// <summary>Shade of floor row <paramref name="i"/>, counted from the window's bottom edge (0) to the horizon (127).</summary>
        public int FloorRow(int i) => Block[1 + i];
        /// <summary>Shade of ceiling row <paramref name="i"/>, counted from the window's top edge (0) to the horizon (127).</summary>
        public int CeilingRow(int i) => Block[255 - i];

        /// <summary>Rows of the original's 3D window (256 x 256, the horizon at row 128).</summary>
        public const int WindowRows = 256;

        /// <summary>
        /// Rows the original draws decals above the walls of the same depth: a decal's corners lie about page row 0x80
        /// (decal_draw_square: 0x80 + size / 8 ± size / 2), a wall's about window row 128, which is page row 0x84 (the walls
        /// start at SINTAB's param5, 0x148 in S: page row 4). The floor decals' clip starts at page row 0x84, so the
        /// original cuts them at the horizon. The level shader draws decals this many rows higher (DecalPosition).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/decal.c", "decal_draw_square")]
        public const int DecalRaise = 4;

        /// <summary>
        /// Shade of a decal's pixel drawn in window row <paramref name="row"/> (0 top to 255 bottom): byte <paramref name="row"/>
        /// of the block. quad_span subtracts byte r of the memory from s_quad_span_dv on, r being the page row; the window
        /// starts at page row 4, and the block lies behind s_quad_span_dv's 4 bytes (floor.asm). So a floor decal (rows 128
        /// to 255) takes g_view_row_shade from the horizon down, a ceiling decal (rows 0 to 127) g_view_row_shade_rev; the
        /// floor itself reads the other half (<see cref="FloorRow"/>). Rows beyond the window, which mouse look shows, take
        /// the edge's.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/floor.c", "quad_span")]
        [NotOriginal(NotOriginalKind.Addition, "rows beyond the window that mouse look shows take the edge row's shade; the original's decals end at the window's edge")]
        public int DecalRow(int row) => Block[Math.Max(0, Math.Min(WindowRows - 1, row))];

        /// <summary>
        /// <see cref="DecalRow"/> for a game whose pictures on the floor are shaded like the floor beside them
        /// (<see cref="Formats.DecalRule.ShadedAsFloor"/>): the row's distance from the horizon, counted down into the floor's half.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0004c4c4")]
        [PortedFrom("prophet-code2", "0x0005a37c, 0x00055704")]
        public int DecalRowAsFloor(int row) => Block[Math.Max(0, Math.Min(WindowRows - 1, WindowRows - row))];

        /// <summary>
        /// Builds the tables for <paramref name="lightLevel"/> (0..10) and extra darkness <paramref name="dark"/> (party
        /// light plus the scripted boost, at most 8), with the game's <paramref name="lightLevelScale"/> (11 values).
        /// A game whose eye rises (<see cref="ViewTables.Eye"/>) has its own tables (<see cref="BuildByEye"/>), for a wall of
        /// <paramref name="wallTextures"/> textures one above the other and with the <paramref name="darkness"/> the party brings (<see cref="SkyClock.PartyDarkness"/>).
        /// The row bytes are written as the original writes them: byte 0x3A + i for sizes 0x46 to 0xC5 (into the second
        /// half), and byte 0x7F - (i - 0x32) for sizes 0x32 to 0xB1 (the first half, reversed).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "shade_build_table")]
        public static RowShade Build(ViewTables t, int[] lightLevelScale, int lightLevel, int dark, int wallTextures = 1, int darkness = 0, bool fog = false)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            if (t.Eye != 0) return BuildByEye(t, lightLevelScale, lightLevel, dark != 0, wallTextures, darkness != 0, fog);
            var r = new RowShade(t.ShadeMax + 1);
            if (dark > 8) dark = 8;
            int levelPlus1 = lightLevel + 1;
            int steps = t.ShadeMax + 1;
            int darkPlus1 = dark + 1;
            int rampLen = dark * (t.TileCount / (10 - darkPlus1));
            int rampStart = t.TileCount - rampLen;
            int rampLen2 = t.ShadeMax - rampStart;
            int scale = lightLevelScale[lightLevel];
            int pair = 0;
            r.Level = lightLevel;
            for (int i = 0; i < t.ShadeMax + 1; i++)
            {
                int a = (sbyte)(((steps - i + 1) * levelPlus1 + ((t.ShadeMax + 1) >> 1)) / (t.ShadeMax + 1));
                if (a < 0) a = 0;
                a = (sbyte)((a * 5 + (scale >> 1)) / scale);
                int b = a;
                if (a > 9) a = 9;
                if (b > 9) b = 9;
                if (dark != 0 && i != 0)
                {
                    int darken = i > rampStart ? ((i - rampStart) * 8 + (rampLen2 >> 1)) / rampLen2 : 0;
                    a -= darken;
                    b -= darken;
                    if (a < 0) a = 0;
                    if (b < 0) b = 0;
                }
                if ((i / (steps / (levelPlus1 * 2)) & 1) != 0) b--;
                if (a <= 2) b = a;
                if (a == 8 && b == 9) b = 8;
                pair = (b << 8) + a;
                r.Walls[i] = (ushort)pair;
                if (a > 8) a = 8;
                if (i >= 0x46 && i < 0xC6) r.Block[0x3A + i] = (sbyte)a;
                if (i >= 0x32 && i < 0xB2) r.Block[0x7F - (i - 0x32)] = (sbyte)a;
            }
            r.Far = (ushort)pair;
            return r;
        }

        /// <summary>
        /// M's tables: one shade per 8 of a column's projected height, not alternating from row to row, so both bytes of a
        /// pair are the same. The light level darkens evenly with the distance; what is drawn taller than 120 rows is lit
        /// by the party's own light, a step per 20 rows up to 8, or with a light spell (<paramref name="spellLight"/>) from
        /// 80 rows on, a step per 2 rows. Darkness the party brings (<paramref name="darkness"/>) first takes as many steps as a light spell gives. A screen row of the floor or the ceiling takes the shade of the wall whose edge
        /// lies there, so it depends on the eye's height and on how tall the level's walls are.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00047c1c, 0x00047ac8")]
        static RowShade BuildByEye(ViewTables t, int[] lightLevelScale, int lightLevel, bool spellLight, int wallTextures, bool darkness, bool fog)
        {
            const int most = ViewTables.AnglesShadeSteps - 1, darkest = 8;
            var shades = new int[most + 1];
            int scale = lightLevelScale[lightLevel];
            for (int i = 0; i <= most; i++)
            {
                int a = darkest, rows = 2 * i;
                if (lightLevel != 10)
                {
                    a = ((lightLevel + 1) * (most - i + 2) + (most + 1) / 2) / (most + 1);
                    a = Math.Min(darkest, (scale / 2 + a * 5) / scale);
                }
                int near = rows < 80 ? 0 : rows < 144 ? (rows - 80) / 2 : darkest;
                if (darkness) a += near;
                if (spellLight) a -= near;
                else a -= rows < 120 ? 0 : rows < 280 ? (rows - 120) / 20 : darkest;
                shades[i] = fog ? Fog(rows, spellLight) : Math.Max(0, Math.Min(darkest, a));
            }
            var r = new RowShade(t.ShadeMax + 1) { Level = lightLevel, Far = (ushort)(shades[most] * 0x101) };
            for (int size = 0; size < r.Walls.Length; size++) r.Walls[size] = (ushort)(shades[size >> 2] * 0x101);

            const int sizes = WindowRows / 2 - 1;
            int above = (wallTextures - 1) * ViewTables.WallTextureRows;
            int Top(int i) => -(6 * i / 2) + ((t.Eye - above) * 2 * i + 0x60) / ViewTables.WallTextureRows;
            int Bottom(int i) => Top(i) + (above * 2 * i + 0x60) / ViewTables.WallTextureRows + 2 * i;
            for (int y = 0; y < WindowRows / 2; y++)
            {
                int i = sizes - 1;
                while (i >= 1 && Top(i) <= -y) i--;
                r.Block[128 + y] = (sbyte)shades[i];            // CeilingRow counts from the top edge
                i = sizes - 1;
                while (i >= 1 && y <= Bottom(i)) i--;
                r.Block[128 - y] = (sbyte)shades[i];            // FloorRow counts from the bottom edge
            }
            return r;
        }

        /// <summary>
        /// P's shade of a wall drawn <paramref name="rows"/> high where there is fog (<see cref="ViewLayout.FogLevels"/>):
        /// the light of the level does not count, only what the party has around it, farther with a light of its own.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000558a0")]
        public static int Fog(int rows, bool light)
        {
            const int darkest = 8;
            int first = light ? 36 : 91, last = light ? 91 : 186;
            return rows >= last ? 0 : rows <= first ? darkest : Math.Max(0, darkest - (rows - first) / (light ? 7 : 12));
        }

        /// <summary>The hour of a 16.16 time of day: its high word, 0xFFFF counted as 23, modulo 24 (sky_hourly_update).</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "sky_hourly_update")]
        public static int HourOf(int timeOfDay)
        {
            int hour = (timeOfDay >> 16) & 0xFFFF;
            if (hour == 0xFFFF) hour = 23;
            return hour % 24;
        }
    }
}
