// SPDX-License-Identifier: GPL-3.0-only
// Floor and ceiling pictures (decals): a cell record with the decal flag lays a RES4 picture on its cell's floor or ceiling.
// Ported from revenloft-re (commit 10017b3) src/engine/view/decal.c.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>One decal: its cell, the record's kind, floor or ceiling, and its RES4 entry.</summary>
    public struct Decal
    {
        public int X, Y;
        /// <summary>Kind of the record that carries it (S: 0 mostly, also 3, 5 and 7).</summary>
        public int Kind;
        public bool Ceiling;
        /// <summary>RES4 entry of the picture (a 64 x 64 texture, drawn without transparency).</summary>
        public int Entry;
    }

    public static class Decals
    {
        /// <summary>
        /// The decals of a level under <paramref name="rule"/> (the level layout's Decals; none when null): every cell
        /// whose record (CellObjects.Find) has the decal flag, except records of the rule's special kind without its
        /// extra flag. The picture is RES4 entry <paramref name="textureBase"/> + record byte 9.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/decal.c", "decal_draw_all")]
        [PortedFrom("menzo-code2", "0x0004c7fc, 0x0004c630")]
        [PortedFrom("prophet-code2", "0x0005a6bc, 0x0005a4f0")]
        public static List<Decal> Find(CellObjects objects, DecalRule rule, int textureBase)
        {
            var result = new List<Decal>();
            if (rule == null) return result;
            var lv = objects.Level;
            for (int x = 0; x < lv.Width; x++)
            for (int y = 0; y < lv.Height; y++)
            {
                var r = objects.Find(x, y);
                if (r == null || (r.Flags & rule.DecalFlag) == 0) continue;
                if (r.Kind == rule.KindNeedingFlag && (r.Flags & rule.KindFlag) == 0) continue;
                if (r.Kind == rule.PitKind && ((r.Flags & 3) == 0 || (r.Flags & 4) == 0)) continue;
                result.Add(new Decal
                {
                    X = x, Y = y, Kind = r.Kind,
                    Ceiling = (r.Flags & rule.CeilingFlag) != 0,
                    Entry = textureBase + (rule.PictureInOverlay ? r.Overlay >> 8 & 0xFF : rule.PictureInLastByte ? r.Row : r.ExtraArg1),
                });
            }
            return result;
        }

        /// <summary>
        /// The RES4 entry decal pictures count from: s16 entry <paramref name="index"/> of the game's INIT file (the
        /// rule's TextureBaseInitEntry), read as an unsigned 16-bit number. -1 when the file is too short.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/gamedata.c", "res_init_read_entry")]
        public static int TextureBase(byte[] init, int index)
        {
            int o = 2 * index;
            if (init == null || index < 0 || o + 1 >= init.Length) return -1;
            return init[o] | init[o + 1] << 8;
        }
    }
}
