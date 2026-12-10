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

        RowShade(int sizes) { Walls = new ushort[sizes]; }

        /// <summary>Shade of floor row <paramref name="i"/>, counted from the window's bottom edge (0) to the horizon (127).</summary>
        public int FloorRow(int i) => Block[1 + i];
        /// <summary>Shade of ceiling row <paramref name="i"/>, counted from the window's top edge (0) to the horizon (127).</summary>
        public int CeilingRow(int i) => Block[255 - i];

        /// <summary>
        /// Builds the tables for <paramref name="lightLevel"/> (0..10) and extra darkness <paramref name="dark"/> (party
        /// light plus the scripted boost, at most 8), with the game's <paramref name="lightLevelScale"/> (11 values).
        /// The row bytes are written as the original writes them: byte 0x3A + i for sizes 0x46 to 0xC5 (into the second
        /// half), and byte 0x7F - (i - 0x32) for sizes 0x32 to 0xB1 (the first half, reversed).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "shade_build_table")]
        public static RowShade Build(ViewTables t, int[] lightLevelScale, int lightLevel, int dark)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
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
        /// The light level and extra darkness of the 3D view on <paramref name="level"/>: a level without a sky takes its
        /// own from the game's level table, a level with a sky the darkness of the hour and the boost it had (src/game/
        /// level/load.c level_enter, src/engine/view/sky.c sky_hourly_update, shade_set_ambient). The hour is the high
        /// word of <paramref name="timeOfDay"/> (16.16 hours), 0xFFFF counting as 23.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_enter")]
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "sky_hourly_update, shade_set_ambient, shade_set_boost")]
        public static (int light, int dark) LightOf(ViewLayout v, LevelHeader header, int level, int timeOfDay, int keptBoost, int partyLight)
        {
            int ambient, boost;
            if (header.Sky == ViewLayout.NoSky)
            {
                ambient = level >= 0 && level < v.AmbientByLevel.Length ? v.AmbientByLevel[level] : 0;
                boost = level >= 0 && level < v.BoostByLevel.Length ? v.BoostByLevel[level] : 0;
            }
            else
            {
                ambient = v.HourDarkness[HourOf(timeOfDay)];
                boost = keptBoost;
            }
            ambient = Math.Max(0, Math.Min(10, ambient));
            boost = Math.Max(0, Math.Min(8, boost));
            return (ambient, partyLight + boost);
        }

        /// <summary><see cref="LightOf"/> with no light boost kept from the save and no light of the party's own.</summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the saved light boost and the party's light are taken as 0 until the save's " +
                                                  "light and the effects are ported")]
        public static (int light, int dark) LightWithoutBoosts(ViewLayout v, LevelHeader header, int level, int timeOfDay) =>
            LightOf(v, header, level, timeOfDay, keptBoost: 0, partyLight: 0);

        /// <summary>
        /// The time of day (16.16 hours) the view takes: the save's when it has one (also a negative one, hour 0xFFFF),
        /// else <see cref="ViewLayout.TimeWithoutSave"/>.
        /// </summary>
        public static int TimeOfDay(ViewLayout v, SaveGame save) =>
            save != null && save.HasTimeOfDay ? save.TimeOfDay : v.TimeWithoutSave;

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
