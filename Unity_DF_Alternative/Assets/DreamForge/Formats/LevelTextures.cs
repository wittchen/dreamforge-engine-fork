// SPDX-License-Identifier: GPL-3.0-only
// Which RES4 entries a level's walls, floor and ceiling use.
// Documented (docs/formats/levels.md): the 64 wall types with four faces of four s16 texture numbers
// (lower-left, lower-right, upper-left, upper-right), numbers counted from the start of the wall set,
// header byte 0x009 (0 = two rows), the floor and ceiling tile numbers. The wall-set starts and the tile
// start come from INIT (docs/formats/types.md). Marked INFERRED below: worked out from the game data.
// S (header format TextureTables) is ported from revenloft-re instead: four tables of absolute RES4 numbers,
// one texture per face, an upper band on cells with map bit 0x200, plain floor and ceiling colours
// (docs/formats/levels.md, "Drawing a wall type (S)").
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Formats
{
    public enum FaceTextureKind
    {
        /// <summary>A wall texture.</summary>
        Wall,
        /// <summary>A column shape used as a (masked) wall; expected, not an error.</summary>
        Shape,
        /// <summary>Cannot be resolved: outside the wall set's block, outside RES4, or another kind of entry.</summary>
        Missing,
        /// <summary>The original draws nothing there, the cell still stops the view (S: texture number 0x93; M: wall type 0x3F).</summary>
        Nothing,
    }

    public struct FaceTexture
    {
        public int Number;
        public int Entry;
        public FaceTextureKind Kind;
        public string Problem;
    }

    public sealed class LevelTextures
    {
        /// <summary>Key for a face or tile that is not drawn from a texture (yet); drawn as a placeholder.</summary>
        public const int Placeholder = -2;
        /// <summary>Key for a face or band that is not drawn at all (<see cref="TextureLayout.NothingNumber"/>, <see cref="LevelLayout.NothingWallType"/>). For a wall face, LevelLayout.EmptyFaces says what stands in its place.</summary>
        public const int Nothing = -3;
        /// <summary>S's texture number for "draw nothing" (revenloft-re src/engine/view/raycast.c:66), the default of <see cref="TextureLayout.NothingNumber"/>.</summary>
        public const int NothingNumber = 0x93;

        /// <summary>
        /// INFERRED from data, not in docs: face f of a wall cell is its side facing
        /// 0 = x-1, 1 = y+1, 2 = x+1, 3 = y-1. 207 of 219 wall-mounted records (decals, switches,
        /// examine spots with exactly one open neighbour) carry the face number of that neighbour's side.
        /// </summary>
        public static int FaceTowards(int dx, int dy)
        {
            if (dx == -1 && dy == 0) return 0;
            if (dx == 0 && dy == 1) return 1;
            if (dx == 1 && dy == 0) return 2;
            if (dx == 0 && dy == -1) return 3;
            throw new System.ArgumentException($"({dx}, {dy}) is not a side");
        }

        /// <summary>Documented: header byte 0x009 = 0 means walls are two rows high (M, P). S: always one row.</summary>
        public static int Rows(LevelHeader h) => h.Format == LevelHeaderFormat.TextureTables ? 1 : h.TwoRowsFlag == 0 ? 2 : 1;

        /// <summary>True when the level has no ceiling: M, P ceiling tile -1; S sky byte other than 0xFF.</summary>
        public static bool HasSky(LevelHeader h) => h.Format == LevelHeaderFormat.TextureTables ? h.Sky != 0xFF : h.CeilingTile == -1;

        /// <summary>
        /// S: the table of a face's base wall. Faces towards x - 1 and x + 1 (0, 2) use table 0, faces towards
        /// y - 1 and y + 1 (1, 3) table 2. The caster's x loop steps the ray row by row, so it meets the faces towards
        /// y -/+ 1 and takes table 2 (hit_x); the y loop steps column by column, meets the faces towards x -/+ 1 and
        /// takes table 0 (hit_y) (revenloft-re src/engine/view/raycast.c:90, 112, 143-145, 217-221, 254-258; Simulation RayCast).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "hit_x, hit_y, cast_rays")]
        public static int BaseTable(int face) => face == 0 || face == 2 ? 0 : 2;

        /// <summary>S: the table of a face's upper band, 1 for faces towards x -/+ 1 and 3 for faces towards y -/+ 1.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "hit_x, hit_y, cast_rays")]
        public static int BandTable(int face) => BaseTable(face) + 1;

        /// <summary>
        /// Documented order within a face (marked "likely" in the docs); seam continuity of the pictures
        /// that span two textures (doors, fireplace) agrees. row 0 = lower, half 0 = the viewer's left.
        /// </summary>
        public static short Number(WallFace f, int row, int half) =>
            row == 0 ? (half == 0 ? f.LowerLeft : f.LowerRight) : (half == 0 ? f.UpperLeft : f.UpperRight);

        readonly ResFile res;
        readonly LevelHeader header;
        readonly GameInit init;
        readonly TextureLayout layout;
        readonly bool hasSet;
        /// <summary>S: walls come from the header's texture tables, not from a wall set in INIT.</summary>
        readonly bool tables;
        readonly int setStart, setEnd;
        readonly HashSet<string> warnings = new HashSet<string>();

        /// <summary>Distinct problems met while resolving (missing textures, unknown wall set, ...).</summary>
        public IEnumerable<string> Warnings => warnings;
        public int WallSetStart => setStart;
        public int WallSetEnd => setEnd;
        /// <summary>Wall textures side by side on one face (TextureLayout.TexturesAcrossFace).</summary>
        public int TexturesAcrossFace => layout.TexturesAcrossFace;
        /// <summary>S: floor and ceiling are the header's plain palette colours, not tiles.</summary>
        public bool PlainFloorAndCeiling => tables;

        /// <summary>
        /// S: height of the upper band in texel rows of the wall texture (header byte 0x009), 0 = no band. Values the
        /// original can't draw (negative as a signed byte, revenloft-re src/engine/view/raycast.c:321-322) count as 0.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "class_rows")]
        public int BandTexels => tables && header.WallHeightClass < 0x80 ? header.WallHeightClass : 0;
        /// <summary>The band's height as a fraction of the wall's (BandTexels of the texture's rows).</summary>
        public float BandFraction => (float)BandTexels / layout.WallHeight;

        LevelTextures[] regions;
        Level level;

        /// <summary>The textures of <paramref name="lv"/>; in a level made of regions (<see cref="Level.Regions"/>) each has its own (<see cref="At"/>).</summary>
        public static LevelTextures Of(ResFile res4, Level lv, GameInit init, TextureLayout layout)
        {
            var t = new LevelTextures(res4, lv.Header, init, layout) { level = lv };
            if (lv.Regions != null)
                t.regions = System.Array.ConvertAll(lv.Regions, h => new LevelTextures(res4, h, init, layout) { level = lv });
            return t;
        }

        /// <summary>The textures cell (<paramref name="x"/>, <paramref name="y"/>) has: its region's, or the level's own.</summary>
        public LevelTextures At(int x, int y) => regions == null ? this : regions[level.RegionAt(x, y)];

        /// <summary>The textures of every region, or of the level alone.</summary>
        public IReadOnlyList<LevelTextures> Regions => regions ?? new[] { this };

        /// <summary>The header these textures come from.</summary>
        public LevelHeader Header => header;

        /// <summary>
        /// The texture of the third row on wall cell (<paramref name="x"/>, <paramref name="y"/>) (<see cref="ThirdRowRule"/>), picked by
        /// the cell's number so that it stays; <see cref="Nothing"/> where the wall has none.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00053db0, 0x00053be0")]
        public int ThirdRowEntry(int x, int y)
        {
            var rule = level?.Layout.ThirdRow;
            if (rule == null || header.WallSet != rule.WallSet || !rule.TwoRowTypes.TryGetValue(level.Index, out var two)
                || System.Array.IndexOf(two, level.At(x, y).WallType) >= 0) return Nothing;
            int entry = setStart + rule.FirstTexture + (new OriginalRandom((uint)(y * level.Width + x)).Next() * rule.Textures >> 15);
            return entry < setEnd && entry < res.Entries.Count ? entry : Placeholder;
        }

        /// <param name="init">M, P: the wall-set and tile starts. S doesn't use it; it may be null there.</param>
        public LevelTextures(ResFile res4, LevelHeader header, GameInit init, TextureLayout layout)
        {
            res = res4;
            this.layout = layout;
            this.header = header;
            this.init = init;
            tables = header.Format == LevelHeaderFormat.TextureTables;
            if (tables)
            {
                if (header.WallHeightClass >= 0x80)
                    warnings.Add($"wall height class {header.WallHeightClass} is negative as a signed byte; no upper band drawn");
                return;
            }
            hasSet = init.WallSetRange(header.WallSet, out setStart, out setEnd);
            if (!hasSet)
                warnings.Add($"wall set {header.WallSet} is not in INIT's table of {init.WallSetCount} sets");
            if (init.TileStart < 0 || init.TileStart >= res.Entries.Count || !IsTile(res.Entries[init.TileStart]))
                warnings.Add($"INIT's tile start {init.TileStart} is not a tile entry in RES4");
        }

        bool IsTile(ResEntry e) => layout.IsTile(e);
        bool IsWall(ResEntry e) => layout.IsWall(e);
        bool IsShape(ResEntry e) => layout.IsShape(e);

        /// <summary>
        /// S: door leaves take the tables of the faces towards x -/+ 1 (0 for the leaf, 1 for its band) whichever way
        /// they stand (revenloft-re src/engine/view/raycast.c, hit_door).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "hit_door")]
        public const int LeafFace = 0;

        /// <summary>What one half-row of a face of a wall type shows.</summary>
        public FaceTexture Resolve(int wallType, int face, int row, int half) => Resolve(wallType, face, row, half, 0);

        /// <summary>
        /// As above; S adds <paramref name="offset"/> to the table's number: 1 on a door frame, a switch's position on a
        /// passable wall (revenloft-re src/engine/view/raycast.c, column_fill). M, P ignore it.
        /// </summary>
        public FaceTexture Resolve(int wallType, int face, int row, int half, int offset)
        {
            if (wallType == header.NothingWallType) return Nowhere;
            if (tables) return ResolveAbsolute(header.TextureTables[BaseTable(face)][wallType] + offset);
            int number = Number(header.WallTypes[wallType].Faces[face], row, half);
            var r = new FaceTexture { Number = number, Entry = -1, Kind = FaceTextureKind.Missing };
            if (!hasSet) { r.Problem = $"wall set {header.WallSet} unknown"; return r; }
            int entry = setStart + number;
            r.Entry = entry;
            if (number < 0 || entry >= setEnd)
                r.Problem = $"texture {number} is outside wall set {header.WallSet} (entries {setStart}-{setEnd - 1})";
            else if (entry >= res.Entries.Count)
                r.Problem = $"texture {number} (entry {entry}) is outside RES4";
            else if (IsWall(res.Entries[entry]))
                r.Kind = FaceTextureKind.Wall;
            else if (IsShape(res.Entries[entry]))
                r.Kind = FaceTextureKind.Shape;
            else
            {
                var e = res.Entries[entry];
                r.Problem = $"texture {number} (entry {entry}) is {(e.Kind == ResEntryKind.Eh ? $"EH type {e.Type}" : e.Kind.ToString())}";
            }
            return r;
        }

        static readonly FaceTexture Nowhere = new FaceTexture { Number = -1, Entry = -1, Kind = FaceTextureKind.Nothing };

        /// <summary>S: a texture number is a RES4 entry index; the layout's nothing number is nothing.</summary>
        FaceTexture ResolveAbsolute(int number)
        {
            var r = new FaceTexture { Number = number, Entry = number, Kind = FaceTextureKind.Missing };
            if (number == layout.NothingNumber) { r.Kind = FaceTextureKind.Nothing; r.Entry = -1; }
            else if (number < 0 || number >= res.Entries.Count)
                r.Problem = $"texture {number} is outside RES4";
            else if (IsWall(res.Entries[number]))
                r.Kind = FaceTextureKind.Wall;
            else if (IsShape(res.Entries[number]))
                r.Kind = FaceTextureKind.Shape;
            else
            {
                var e = res.Entries[number];
                r.Problem = $"texture {number} is {(e.Kind == ResEntryKind.Eh ? $"EH type {e.Type}" : e.Kind.ToString())}";
            }
            return r;
        }

        /// <summary>S: what the upper band of a face of a wall type shows (for cells with Cell.UpperBand).</summary>
        public FaceTexture ResolveBand(int wallType, int face, int offset = 0) =>
            tables ? ResolveAbsolute(header.TextureTables[BandTable(face)][wallType] + offset)
                   : Nowhere;

        /// <summary>
        /// RES4 entry of the upper band of a face (texel rows 0 .. BandTexels - 1 of it go on top of the wall), Nothing
        /// when there is none (M, P, band height 0, the nothing number), Placeholder (with a warning) when it can't be resolved.
        /// S adds <paramref name="offset"/> as <see cref="Resolve(int, int, int, int, int)"/> does.
        /// </summary>
        public int BandEntry(int wallType, int face, int offset = 0)
        {
            if (BandTexels == 0) return Nothing;
            return Entry(ResolveBand(wallType, face, offset), wallType, face);
        }

        int Entry(FaceTexture r, int wallType, int face)
        {
            if (r.Kind == FaceTextureKind.Nothing) return Nothing;
            if (r.Kind != FaceTextureKind.Missing) return r.Entry;
            warnings.Add($"wall type {wallType} face {face}: {r.Problem}");
            return Placeholder;
        }

        /// <summary>RES4 entry of column shape <paramref name="number"/> of the wall set (a wall overlay), or -1.</summary>
        public int ShapeEntry(int number)
        {
            int entry = setStart + number;
            if (!hasSet || number < 0 || entry >= setEnd || entry >= res.Entries.Count || !IsShape(res.Entries[entry])) return -1;
            return entry;
        }

        /// <summary>True when any half-row of any face of the wall type is a column shape (a masked, see-through wall).</summary>
        public bool HasShapeFace(int wallType)
        {
            int rows = Rows(header);
            for (int f = 0; f < 4; f++)
            for (int row = 0; row < rows; row++)
            for (int half = 0; half < TexturesAcrossFace; half++)
                if (Resolve(wallType, f, row, half).Kind == FaceTextureKind.Shape) return true;
            return false;
        }

        /// <summary>
        /// RES4 entry to draw for one half-row of a face: a wall texture, or a column shape drawn as a
        /// masked wall. Placeholder (with a warning) only when it cannot be resolved; Nothing when the
        /// original draws nothing.
        /// </summary>
        public int WallEntry(int wallType, int face, int row, int half) => WallEntry(wallType, face, row, half, 0);

        /// <summary>As above with S's number offset (door frame, switch position); see <see cref="Resolve(int, int, int, int, int)"/>.</summary>
        public int WallEntry(int wallType, int face, int row, int half, int offset) =>
            Entry(Resolve(wallType, face, row, half, offset), wallType, face);

        /// <summary>RES4 entry for floor/ceiling tile <paramref name="n"/> (INIT tile start + n), or Placeholder. -1 (sky) is the caller's job.</summary>
        public int TileEntry(int n)
        {
            if (tables) { warnings.Add($"tile {n}: this level has plain floor and ceiling colours, no tiles"); return Placeholder; }
            int entry = init.TileStart + n;
            if (n >= 0 && entry < res.Entries.Count && IsTile(res.Entries[entry])) return entry;
            warnings.Add($"tile {n} (entry {entry}) is not a tile entry in RES4");
            return Placeholder;
        }
    }
}
