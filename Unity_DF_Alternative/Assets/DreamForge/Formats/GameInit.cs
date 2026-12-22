// SPDX-License-Identifier: GPL-3.0-only
// INIT: docs/formats/types.md. The fields the level renderer, the draw list and the missiles need are read here. Where they sit differs between
// the games; the game hands the reader a GameInitLayout (default: M).
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>
    /// Where INIT keeps the sprite bases, the object (fixture) type table and the RES4 wall-set and tile starts. The
    /// defaults are M's; a field at -1 is not in the file.
    /// </summary>
    public sealed class GameInitLayout
    {
        /// <summary>u16: RES3 bases of NPC, object and item shapes.</summary>
        public int NpcShapeBaseAt = GameInit.NpcShapeBaseOffset, ObjectShapeBaseAt = GameInit.ObjectShapeBaseOffset,
                   ItemShapeBaseAt = GameInit.ItemShapeBaseOffset;
        /// <summary>u16 count, then records of <see cref="ObjectTypeRecordSize"/> bytes.</summary>
        public int ObjectTypeCountAt = GameInit.ObjectTypeCountOffset, ObjectTypeRecordSize = GameInit.ObjectTypeRecordSize;
        /// <summary>Fields inside an object type record (shape base +0, views +4 and frames +5 in every game).</summary>
        public int ObjectBlockRadiusAt = -1, ObjectLightAt = -1, ObjectStackHeightAt = 7, ObjectHeightOffsetAt = 8;
        /// <summary>INIT holds the tile start and the wall-set table (M, P). S keeps its textures in the level headers.</summary>
        public bool HasWallSets = true;
        /// <summary>
        /// S: after the object (fixture) types come the missile types (u16 count, 7-byte records) and the sky sets
        /// (<see cref="GameInit.SkySets"/>).
        /// </summary>
        public bool HasSkySets;
        /// <summary>M: after the sky sets one byte per level, the set its play screen's pictures come from, for this many levels; 0 none.</summary>
        public int LevelPictureSets;
    }

    /// <summary>
    /// The RES4 layout fields of INIT (where the floor/ceiling tiles start, and the table of wall-set starts), the
    /// sprite bases and the object types. Read from the user's own INIT at run time.
    /// </summary>
    public sealed class GameInit
    {
        /// <summary>u16: RES4 entry of tile 0.</summary>
        public const int TileStartOffset = 0x16;
        /// <summary>docs/formats/types.md (shape numbers): u16 RES3 base of item shapes (M: 2726).</summary>
        public const int ItemShapeBaseOffset = 0x12;
        /// <summary>docs/formats/types.md (shape numbers): u16 RES3 bases of NPC (M: 25) and object (M: 1946) shapes.</summary>
        public const int NpcShapeBaseOffset = 0x0E, ObjectShapeBaseOffset = 0x10;
        /// <summary>docs/formats/types.md (object types): u16 count, then 10-byte records.</summary>
        public const int ObjectTypeCountOffset = 0x5C, ObjectTypeRecordSize = 10;
        /// <summary>u16 x 15: RES4 entry where wall set s starts; set s ends where set s + 1 starts.</summary>
        public const int WallSetTableOffset = 0x2A;
        public const int WallSetTableLength = 15;

        public int TileStart { get; private set; }
        /// <summary>RES3 entry of item shape 0: an item's floor sprite is this + its type's shape base.</summary>
        public int ItemShapeBase { get; private set; }
        public int NpcShapeBase { get; private set; }
        public int ObjectShapeBase { get; private set; }
        /// <summary>Object types (they have no names): shape base, views, frames, and the game's other fields.</summary>
        public ObjectType[] ObjectTypes { get; private set; } = Array.Empty<ObjectType>();
        /// <summary>The missile types (S), records like the object types' (shape base, block radius, views, frames, light); empty where the layout has none.</summary>
        public ObjectType[] MissileTypes { get; private set; } = Array.Empty<ObjectType>();
        /// <summary>The sky sets (S), indexed by the level header's sky byte; empty where the layout has none.</summary>
        public SkySet[] SkySets { get; private set; } = Array.Empty<SkySet>();
        /// <summary>The picture set of each level's play screen (M); empty where the layout has none.</summary>
        public byte[] LevelPictureSets { get; private set; } = Array.Empty<byte>();
        /// <summary>15 values: the starts of wall sets 0-13, then the end of the last set. Empty where INIT has none (S).</summary>
        public int[] WallSetTable { get; private set; } = Array.Empty<int>();
        public int WallSetCount => Math.Max(0, WallSetTable.Length - 1);
        public List<string> Warnings { get; } = new List<string>();

        /// <param name="layout">The game's INIT layout; null = M.</param>
        public static GameInit Open(string path, GameInitLayout layout = null) => Parse(File.ReadAllBytes(path), layout);

        /// <param name="layout">The game's INIT layout; null = M.</param>
        [PortedFrom("revenloft-re", "src/res/gamedata.c", "res_load_game_data, res_load_fixture_types")]
        public static GameInit Parse(byte[] d, GameInitLayout layout = null)
        {
            var l = layout ?? new GameInitLayout();
            int need = l.HasWallSets ? WallSetTableOffset + 2 * WallSetTableLength
                                     : Math.Max(Math.Max(l.NpcShapeBaseAt, l.ObjectShapeBaseAt), l.ItemShapeBaseAt) + 2;
            if (d.Length < need)
                throw new InvalidDataException($"INIT is {d.Length} bytes; {(l.HasWallSets ? "the wall-set table" : "the sprite bases")} need {need}");
            var g = new GameInit
            {
                ItemShapeBase = U16(d, l.ItemShapeBaseAt), NpcShapeBase = U16(d, l.NpcShapeBaseAt), ObjectShapeBase = U16(d, l.ObjectShapeBaseAt),
            };
            if (d.Length >= l.ObjectTypeCountAt + 2)
            {
                int n = U16(d, l.ObjectTypeCountAt), at = l.ObjectTypeCountAt + 2;
                if (at + n * l.ObjectTypeRecordSize > d.Length)
                    g.Warnings.Add($"{n} object types don't fit in INIT ({d.Length} bytes)");
                else
                {
                    g.ObjectTypes = new ObjectType[n];
                    for (int i = 0; i < n; i++)
                    {
                        int o = at + i * l.ObjectTypeRecordSize;
                        g.ObjectTypes[i] = new ObjectType
                        {
                            Index = i, ShapeBase = U16(d, o), Views = d[o + 4], Frames = d[o + 5],
                            StackHeight = l.ObjectStackHeightAt < 0 ? 0 : d[o + l.ObjectStackHeightAt],
                            HeightOffset = l.ObjectHeightOffsetAt < 0 ? 0 : (short)U16(d, o + l.ObjectHeightOffsetAt),
                            BlockRadius = l.ObjectBlockRadiusAt < 0 ? -1 : U16(d, o + l.ObjectBlockRadiusAt),
                            Light = l.ObjectLightAt < 0 ? 0 : d[o + l.ObjectLightAt],
                        };
                    }
                }
            }
            if (l.HasSkySets) g.SkySets = ReadSkySets(d, l, g);
            if (!l.HasWallSets) return g;
            g.TileStart = U16(d, TileStartOffset);
            g.WallSetTable = new int[WallSetTableLength];
            for (int i = 0; i < WallSetTableLength; i++)
                g.WallSetTable[i] = U16(d, WallSetTableOffset + 2 * i);
            for (int i = 1; i < WallSetTableLength; i++)
                if (g.WallSetTable[i] < g.WallSetTable[i - 1])
                    g.Warnings.Add($"wall-set table is not ascending at {i}: {g.WallSetTable[i - 1]} then {g.WallSetTable[i]}");
            if (g.WallSetTable[WallSetTableLength - 1] != g.TileStart)
                g.Warnings.Add($"wall-set table ends at {g.WallSetTable[WallSetTableLength - 1]}, tiles start at {g.TileStart}");
            return g;
        }

        /// <summary>First RES4 entry of wall set <paramref name="s"/> and one past its last, or false if there is no such set.</summary>
        public bool WallSetRange(int s, out int start, out int end)
        {
            start = end = 0;
            if (s < 0 || s >= WallSetCount) return false;
            start = WallSetTable[s];
            end = WallSetTable[s + 1];
            return true;
        }

        /// <summary>
        /// Past the object types: the missile types (u16 count, 7-byte records laid out as the object types': shape base
        /// +0, block radius +2, views +4, frames +5, light +6), then a u16 set count and per set a u16 tile base (RES8), a
        /// u16 object count and that many 8-byte objects (s16 picture, angle, width, row). Fills <see cref="MissileTypes"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/gamedata.c", "res_load_missile_types, res_load_sky_sets")]
        static SkySet[] ReadSkySets(byte[] d, GameInitLayout l, GameInit g)
        {
            var warnings = g.Warnings;
            int at = l.ObjectTypeCountAt;
            if (at + 2 > d.Length) return Array.Empty<SkySet>();
            at += 2 + U16(d, at) * l.ObjectTypeRecordSize;
            if (at + 2 > d.Length) { warnings.Add("INIT ends before the missile types"); return Array.Empty<SkySet>(); }
            int missiles = U16(d, at);
            if (at + 2 + missiles * MissileTypeRecordSize > d.Length) { warnings.Add($"{missiles} missile types don't fit in INIT"); return Array.Empty<SkySet>(); }
            g.MissileTypes = new ObjectType[missiles];
            for (int i = 0; i < missiles; i++)
            {
                int o = at + 2 + i * MissileTypeRecordSize;
                g.MissileTypes[i] = new ObjectType { Index = i, ShapeBase = U16(d, o), BlockRadius = U16(d, o + 2), Views = d[o + 4], Frames = d[o + 5], Light = d[o + 6] };
            }
            at += 2 + missiles * MissileTypeRecordSize;
            if (at + 2 > d.Length) { warnings.Add("INIT ends before the sky sets"); return Array.Empty<SkySet>(); }
            int sets = (short)U16(d, at);
            at += 2;
            var result = new List<SkySet>();
            for (int k = 0; k < sets; k++)
            {
                if (at + 4 > d.Length) { warnings.Add($"INIT ends in sky set {k} of {sets}"); break; }
                var set = new SkySet { TileBase = (short)U16(d, at), Objects = new SkyObject[U16(d, at + 2)] };
                at += 4;
                if (at + set.Objects.Length * 8 > d.Length) { warnings.Add($"sky set {k}: {set.Objects.Length} objects don't fit in INIT"); break; }
                for (int i = 0; i < set.Objects.Length; i++, at += 8)
                    set.Objects[i] = new SkyObject((short)U16(d, at), (short)U16(d, at + 2), (short)U16(d, at + 4), (short)U16(d, at + 6));
                result.Add(set);
            }
            if (l.LevelPictureSets > 0 && result.Count == sets)
            {
                if (at + l.LevelPictureSets > d.Length) warnings.Add("INIT ends before the levels' picture sets");
                else g.LevelPictureSets = d.AsSpan(at, l.LevelPictureSets).ToArray();
            }
            return result.ToArray();
        }

        /// <summary>Bytes of a missile type record (S).</summary>
        public const int MissileTypeRecordSize = 7;

        static int U16(byte[] d, int o) => d[o] | d[o + 1] << 8;
    }

    /// <summary>A sky set from INIT (S; docs/formats/types.md, "Sky sets"): the RES8 entry of its first cloud tile and its sky objects.</summary>
    public sealed class SkySet
    {
        public int TileBase;
        public SkyObject[] Objects = Array.Empty<SkyObject>();
    }

    /// <summary>
    /// A sky object: a RES8 picture (numbers from 8 on count from the set's tile base), the compass angle it stands at
    /// (the original's degrees), its width in pixels and the window row of its top. Object 0 is the sun or moon, set
    /// by the hour.
    /// </summary>
    public readonly struct SkyObject
    {
        public readonly short Picture, Angle, Width, Row;
        public SkyObject(short picture, short angle, short width, short row) { Picture = picture; Angle = angle; Width = width; Row = row; }
    }

    /// <summary>An object type from INIT (docs/formats/types.md, "Object types").</summary>
    public sealed class ObjectType
    {
        public int Index, ShapeBase, Views, Frames, StackHeight;
        /// <summary>s16 at +8, documented as likely (M, P; 0 where the layout has none).</summary>
        public int HeightOffset;
        /// <summary>
        /// Half the side of the square it blocks, in 1/65536 of a cell (S: u16 at +2; 1 or less blocks nothing).
        /// -1 where the layout has no such field (M, P).
        /// </summary>
        public int BlockRadius;
        /// <summary>Light it gives the view (S: u8 at +6; 0 where the layout has none).</summary>
        public int Light;
    }
}
