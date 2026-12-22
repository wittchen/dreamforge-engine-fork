// SPDX-License-Identifier: GPL-3.0-only
// The wall textures a level shows now against the ones it was built with: the original changes some every frame
// (revenloft-re src/game/level/rules.c level_animate_wall_textures), while the presentation builds a level's faces once,
// each with the texture its wall type had then. This says which built texture shows which texture now.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class WallTextureFrames
    {
        /// <summary>
        /// A copy of a level header's four texture tables, to compare later frames with.
        /// </summary>
        public static short[][] Copy(short[][] tables)
        {
            var c = new short[tables.Length][];
            for (int t = 0; t < tables.Length; t++) c[t] = (short[])tables[t].Clone();
            return c;
        }

        /// <summary>
        /// Fills <paramref name="shown"/> with the texture (RES4 entry) each texture of <paramref name="built"/> stands for in
        /// <paramref name="now"/>, for every entry of the tables that differs, and with itself for every built texture that
        /// is back where it was built: an entry of table t and wall type i built with texture b and now holding n shows n
        /// where b was built. A texture changed in one entry and kept in another shows the change; the game's own groups
        /// never send one texture two ways (S's 32 levels over six frames, 21.12.2026), should they, the first entry wins.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the presentation builds a level's faces once; the original draws each frame's textures as it casts")]
        public static void Shown(short[][] built, short[][] now, Dictionary<int, int> shown)
        {
            shown.Clear();
            int tables = System.Math.Min(built.Length, now.Length);
            for (int t = 0; t < tables; t++)
            {
                int n = System.Math.Min(built[t].Length, now[t].Length);
                for (int i = 0; i < n; i++)
                {
                    int b = (ushort)built[t][i], c = (ushort)now[t][i];
                    if (!shown.ContainsKey(b) || (shown[b] == b && c != b)) shown[b] = c;
                }
            }
        }
    }
}
