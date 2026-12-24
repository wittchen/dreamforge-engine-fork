// SPDX-License-Identifier: GPL-3.0-only
// Door leaves of the split-sideways style (LevelLayout.Doors): which cells hold a leaf, which way it stands, the
// door phases and their motion, how much of the leaf covers the cell at a phase and which texture column shows,
// and which texture a wall face takes next to a leaf. Ported from revenloft-re (commit 10017b3).
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>What stands in a leaf cell (map bit 0x80).</summary>
    public enum LeafKind
    {
        /// <summary>No leaf: the bit is clear, or the level's doors are not split-sideways.</summary>
        None,
        /// <summary>A door: a kind-1 record on the cell. It moves; walkable only when fully open.</summary>
        Door,
        /// <summary>A fixed leaf that always stands closed and blocks.</summary>
        Fixed,
        /// <summary>A fixed leaf on a passable cell (0x1000) without a record: it blocks as well (DF-E736; the original let the party through).</summary>
        FixedPassable,
        /// <summary>A fixed leaf with a teleporter record (kind 8): walking into it sends the party away.</summary>
        Teleporter,
    }

    /// <summary>Which way the passage through a leaf cell runs; the leaf stands across it.</summary>
    public enum LeafAxis
    {
        /// <summary>No open neighbour.</summary>
        None,
        /// <summary>Open neighbours towards x - 1 or x + 1 only: the leaf spans the cell along y.</summary>
        PassageX,
        /// <summary>Open neighbours towards y - 1 or y + 1 only: the leaf spans the cell along x.</summary>
        PassageY,
        /// <summary>Open neighbours on both axes: a ray meets a leaf on either.</summary>
        Both,
    }

    /// <summary>The texture a wall face shows: wall type, number offset and whether its columns run mirrored.</summary>
    public struct FaceSource
    {
        /// <summary>Wall type whose table entry is used: the cell's own, or the leaf cell's on a door frame.</summary>
        public int WallType;
        /// <summary>Added to the table's number: 1 on a door frame, a switch's position on a passable wall, else 0.</summary>
        public int Offset;
        /// <summary>The texture columns run against the usual direction (column 0 at the viewer's right).</summary>
        public bool Mirrored;
    }

    public static class DoorLeaves
    {
        /// <summary>The door phase (record byte 6) of a closed door; 0 is open.</summary>
        public const int Closed = 8, Open = 0;

        /// <summary>
        /// What stands in cell (x, y) of a split-sideways level: a door (map bit 0x80 and a kind-1 record), a teleporter
        /// leaf, a passable or a blocking fixed leaf; None without the bit or on levels with another door style.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/move.c", "move_can_stand_at")]
        public static LeafKind KindAt(CellObjects objects, int x, int y)
        {
            var lv = objects.Level;
            if (lv.Layout.Doors != DoorStyle.SplitSideways) return LeafKind.None;
            if (x < 0 || y < 0 || x >= lv.Width || y >= lv.Height || !lv.At(x, y).DoorLeaf) return LeafKind.None;
            if (objects.DoorAt(x, y) != null) return LeafKind.Door;
            var marker = objects.Find(x, y);
            if (objects.IsExit(marker)) return LeafKind.Teleporter;
            return marker == null && lv.At(x, y).Passable ? LeafKind.FixedPassable : LeafKind.Fixed;
        }

        /// <summary>Every leaf cell of a split-sideways level (doors, fixed and teleporter leaves); empty otherwise.</summary>
        public static Dictionary<(int x, int y), LeafKind> Leaves(CellObjects objects)
        {
            var lv = objects.Level;
            var result = new Dictionary<(int, int), LeafKind>();
            if (lv.Layout.Doors != DoorStyle.SplitSideways) return result;
            for (int y = 0; y < lv.Height; y++)
            for (int x = 0; x < lv.Width; x++)
            {
                var k = KindAt(objects, x, y);
                if (k != LeafKind.None) result[(x, y)] = k;
            }
            return result;
        }

        /// <summary>
        /// Which way the leaf of cell (x, y) stands. The ray caster tests the leaf at the half step of the loop that
        /// enters the cell, so a leaf faces the open neighbours it can be seen from (raycast.c, x_door and y_door).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "cast_rays")]
        public static LeafAxis Axis(Level lv, int x, int y)
        {
            bool Open(int cx, int cy) => cx >= 0 && cy >= 0 && cx < lv.Width && cy < lv.Height && lv.At(cx, cy).IsOpen;
            bool alongX = Open(x - 1, y) || Open(x + 1, y), alongY = Open(x, y - 1) || Open(x, y + 1);
            return alongX && alongY ? LeafAxis.Both : alongX ? LeafAxis.PassageX : alongY ? LeafAxis.PassageY : LeafAxis.None;
        }

        /// <summary>
        /// The side the leaf reads like a wall from (texture column 0 at the viewer's left): the leaf's columns run with
        /// the map axis on both sides, as a wall face towards x + 1 (face 2) or y - 1 (face 3) does; from the other side
        /// the picture is mirrored. The x loop of the caster meets the faces towards y -/+ 1, see LevelTextures.BaseTable.
        /// Returns the face number (LevelTextures.FaceTowards) of that side.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "hit_x, hit_y, hit_door")]
        public static int FrontFace(LeafAxis axis) => axis == LeafAxis.PassageY ? 3 : 2;

        /// <summary>
        /// The face of the leaf cell's wall type whose textures the leaf across <paramref name="axis"/> shows: S's one
        /// (LevelTextures.LeafFace); M's face 2 across a passage along x, face 1 across one along y (0x492b4, 0x4944c).
        /// </summary>
        public static int TextureFace(Level lv, LeafAxis axis) =>
            lv.Header.Format != LevelHeaderFormat.WallSetFaces ? LevelTextures.LeafFace : axis == LeafAxis.PassageY ? 1 : 2;

        /// <summary>How many pictures a door that changes its picture (LevelLayout.PictureDoorsWallSet) has between closed and open.</summary>
        public const int Pictures = 4;

        /// <summary>
        /// Whether a ray crossing the leaf at <paramref name="fraction"/> (0 .. 0xFFFF across the cell) meets it, for the
        /// cell's open state <paramref name="state"/> (phase shifted left by 12, see CellObjects.DoorState). Closed
        /// (0x8000) covers everything, open (0) nothing; phase p covers p/16 of the cell from each edge.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "door_meets")]
        public static bool Covers(int state, int fraction)
        {
            uint lo = (uint)(int)(short)state;
            uint hi = 0u - lo;
            uint f = (uint)(int)(short)(fraction & 0xFFFF);
            if (lo == 0) return false;
            return f <= lo || f >= hi;
        }

        /// <summary>
        /// The texture position (0 .. 0xFFFF) shown where a ray meets the leaf at <paramref name="fraction"/>: each half
        /// carries its piece of the picture, so the left half shows 0.5 - p/16 .. 0.5 and the right one 0.5 .. 0.5 + p/16.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "hit_door")]
        public static int TextureFraction(int state, int fraction)
        {
            uint lo = (uint)(int)(short)state;
            uint hi = 0u - lo;
            uint e = (uint)(ushort)hi - 0x8000u;
            uint v = (uint)fraction;
            if ((v & 0xFFFF) >= 0x8000) v -= e; else v += e;
            return (int)(v & 0xFFFF);
        }

        /// <summary>The texture column (0-63) for <see cref="TextureFraction"/>: bits 10-15 of it.</summary>
        public static int TextureColumn(int state, int fraction) => (TextureFraction(state, fraction) >> 10) & 63;

        /// <summary>How much of the cell each half of the leaf covers at phase <paramref name="phase"/> (0 .. 0.5).</summary>
        public static float HalfWidth(int phase) => phase <= 0 ? 0f : phase >= Closed ? 0.5f : phase / 16f;

        /// <summary>
        /// The texture face <paramref name="face"/> of wall cell (x, y) shows. A wall with the door-frame bit (0x100)
        /// whose face looks into a leaf cell shows the leaf cell's wall type + 1, its columns running with the map
        /// axis (mirrored on faces 0 and 1). Otherwise a passable wall (0x1000) shows its own type + the position of
        /// its record (switches). M, P: always the cell's own type.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "hit_x, hit_y")]
        public static FaceSource Face(CellObjects objects, int x, int y, int face)
        {
            var lv = objects.Level;
            var cell = lv.At(x, y);
            var src = new FaceSource { WallType = cell.WallType };
            if (lv.Layout.Doors == DoorStyle.SplitSideways && cell.DoorFrame)
            {
                var (dx, dy) = Towards(face);
                int nx = x + dx, ny = y + dy;
                if (nx >= 0 && ny >= 0 && nx < lv.Width && ny < lv.Height && lv.At(nx, ny).DoorLeaf)
                    return new FaceSource { WallType = lv.At(nx, ny).WallType, Offset = 1, Mirrored = face == 0 || face == 1 };
            }
            if (lv.Layout.ObjectRules == CellObjectRules.Ported && cell.Passable) src.Offset = objects.Facing(x, y);
            return src;
        }

        /// <summary>The grid step face <paramref name="face"/> looks along (the inverse of LevelTextures.FaceTowards).</summary>
        public static (int dx, int dy) Towards(int face)
        {
            switch (face)
            {
                case 0: return (-1, 0);
                case 1: return (0, 1);
                case 2: return (1, 0);
                case 3: return (0, -1);
                default: throw new System.ArgumentOutOfRangeException(nameof(face), face, "faces are 0-3");
            }
        }
    }

    /// <summary>
    /// The doors of one level and their motion. The state lives in the door records themselves (byte 6 phase, byte 7
    /// step: 1 closing, 0xFF opening), as in the original, so it stays with the level.
    /// </summary>
    public sealed class LevelDoors
    {
        readonly List<CellRecord> doors;
        readonly bool openStays;

        /// <summary>Doors moving now (g_doors_moving).</summary>
        public int Moving { get; private set; }

        [NotOriginal(NotOriginalKind.Inferred, "a level read from LEVELS.DAT counts its moving doors from their step bytes (all 0 in the data); the original starts with the count of the level before")]
        public LevelDoors(CellObjects objects)
        {
            doors = new List<CellRecord>(objects.AllDoors());
            openStays = objects.Level.Layout.OpenDoorsStay;
            foreach (var d in doors) if (d.Arg7 != 0) Moving++;
        }

        /// <summary>The doors of a level read from its work file, with the count of moving doors as stored there (g_doors_moving).</summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_read (the work file's branch)")]
        public LevelDoors(CellObjects objects, int moving)
        {
            doors = new List<CellRecord>(objects.AllDoors());
            openStays = objects.Level.Layout.OpenDoorsStay;
            Moving = moving;
        }

        public IReadOnlyList<CellRecord> Doors => doors;

        /// <summary>
        /// Starts door <paramref name="door"/> moving when it may: enabled (flag 4), not barred (flag 0x40), not moving
        /// and nothing in the doorway. Mode 1 (flag bits 0-1) closes an open door (phase 0) and opens any other from
        /// phase 8; mode 2 opens (the step is always 0xFF); mode 0 never moves. Returns true when it started.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "door_try_toggle")]
        [PortedFrom("menzo-code2", "0x00035964")]
        [OriginalBug("DF-E210", "a door of mode 2 that was open already ran its phase down from 255 to 8 for 247 frames and was closed then",
                     "it stays open (M; S as its original)", "0x00035964, 0x00035894")]
        public bool TryToggle(CellRecord door, bool doorwayClear)
        {
            if ((door.Flags & 0x04) == 0 || (door.Flags & 0x40) != 0 || door.Arg7 != 0) return false;
            if (!doorwayClear) return false;
            switch (door.Flags & 3)
            {
                case 1:
                    if (door.Arg6 == DoorLeaves.Open) door.Arg7 = 1;
                    else { door.Arg7 = 0xFF; door.Arg6 = DoorLeaves.Closed; }
                    Moving++;
                    return true;
                case 2:
                    if (openStays && door.Arg6 == DoorLeaves.Open) return false;
                    Moving++;
                    door.Arg7 = 0xFF;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// One step of every moving door: phase += step, ending at 0 or 8. When no door moves any more, every door that
        /// is not fully closed is set fully open.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "door_anim_step")]
        public void Step()
        {
            if (Moving == 0) return;
            foreach (var d in doors)
            {
                if (d.Arg7 == 0) continue;
                d.Arg6 = (byte)(d.Arg6 + d.Arg7);
                if (d.Arg6 == DoorLeaves.Open || d.Arg6 == DoorLeaves.Closed) { Moving--; d.Arg7 = 0; }
            }
            if (Moving == 0)
                foreach (var d in doors)
                    if (d.Arg6 != DoorLeaves.Closed) d.Arg6 = DoorLeaves.Open;
        }

    }
}
