// SPDX-License-Identifier: GPL-3.0-only
// Builds level geometry from a parsed level's cell grid (docs/formats/levels.md: wall type 0 = open),
// either in debug colours or textured from the wall-type table (see Formats/LevelTextures). A face that draws nothing
// (S: texture number 0x93) is left out of the wall mesh; the level layout's EmptyFaces rule may put open ground to the
// horizon and a blocker in its place (BuildHorizon, BuildEmptyFaceBlockers).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace DreamForge.World
{
    public struct LevelGeometrySettings
    {
        public float CellSize;
        /// <summary>Height of one row of wall texture. 1.5 x CellSize gives square texels (a face is 128 x 192).</summary>
        public float RowHeight;
        public bool TintVanishingWalls;
        /// <summary>
        /// S: the header's plain floor and ceiling palette colours (sRGB), used when LevelTextures.PlainFloorAndCeiling
        /// and the floor and ceiling are not drawn behind the level (<see cref="CeilingBehind"/>); drawn flat then.
        /// </summary>
        public Color FloorColour, CeilingColour;
        /// <summary>
        /// The eye sees the floor and ceiling in the picture behind the level (ViewBackdrop, S), as the original draws
        /// them before the walls. The strip above a wall without a band then writes only depth, so that the picture
        /// shows there as in the original and no wall further back shows through.
        /// </summary>
        public bool CeilingBehind;
        /// <summary>The eye sees at least the floor in that picture; the other half is the ceiling (<see cref="CeilingBehind"/>) or the sky.</summary>
        public bool PictureBehind;
        /// <summary>Nothing stands at the map's edge: the picture behind shows there, as a ray that leaves the map draws nothing (P).</summary>
        public bool OpenEdge;
        /// <summary>The party sees through illusions: their walls are a part of their own, drawn half through, and what lies behind them is built (P).</summary>
        public bool IllusionsHalfSeen;
    }

    /// <summary>A mesh with one submesh per texture key (see LevelTextureCache).</summary>
    public sealed class MeshPart
    {
        public Mesh Mesh;
        public int[] Keys;
    }

    public sealed class LevelMeshes
    {
        public MeshPart Floor, Ceiling, Walls, WallTops, Illusions;
        public int Rows;
        /// <summary>Height of the ceiling: the base wall, plus S's upper band on levels that have one.</summary>
        public float WallHeight;
        public int OpenCells, WallFaces, EdgeFaces, WallCells, PlaceholderQuads;
        /// <summary>Wall cells with a masked face, which get floor and ceiling quads too.</summary>
        public int MaskedWallCells;
        /// <summary>Wall type -> number of wall cells with it.</summary>
        public SortedDictionary<int, int> WallTypeCells = new SortedDictionary<int, int>();
        public int VanishingCells;
        /// <summary>Door cells: built as separate pieces (BuildDoor); the static mesh treats them as open.</summary>
        public int DoorCells;

        public void Destroy()
        {
            foreach (var p in new[] { Floor, Ceiling, Walls, WallTops, Illusions })
                if (p?.Mesh != null) Object.Destroy(p.Mesh);
        }
    }

    /// <summary>
    /// Grid x -> world +X, grid y -> world +Z: cell (x, y) covers [x*s, (x+1)*s] x [y*s, (y+1)*s].
    /// Handedness checked against the game in DOSBox (level 1): facing y+1 (towards the inn's door),
    /// x-1 is on the LEFT (the fireplace at x = 1). Seen from above with +Z at the top, the level is the
    /// ASCII map (y going down) flipped vertically.
    /// </summary>
    public static class LevelGeometryBuilder
    {
        // Neighbour offsets in grid space, from the open cell towards the wall.
        static readonly (int dx, int dy)[] Sides = { (0, -1), (0, 1), (-1, 0), (1, 0) };

        /// <summary>World position of grid point (gx, gy) (cell units, so a cell centre is x + 0.5).</summary>
        public static Vector3 GridToWorld(float gx, float gy, float cellSize, float height = 0f) =>
            new Vector3(gx * cellSize, height, gy * cellSize);

        /// <summary>World direction of a grid step (dx, dy).</summary>
        public static Vector3 GridDir(float dx, float dy) => new Vector3(dx, 0, dy);

        /// <param name="textures">null = debug colours; otherwise the walls, floor and ceiling are textured.</param>
        /// <param name="doorCells">Wall cells that are doors. They get floor and ceiling like open cells, their
        /// neighbours' faces into them (the door jambs), and no faces of their own: see <see cref="BuildDoor"/>.</param>
        public static LevelMeshes Build(Level lv, LevelGeometrySettings s, LevelTextures textures,
                                        ICollection<Vector2Int> doorCells = null)
        {
            int w = lv.Width, h = lv.Height;
            float c = s.CellSize;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Color Col(Color k) => linear ? k.linear : k;
            bool textured = textures != null;
            var heights = Heights(lv, s, textures);
            // a level made of regions (P's desert) has a wall set and a number of rows in each
            Dictionary<LevelTextures, WallHeights> byRegion = null;
            if (textured && lv.Regions != null)
            {
                byRegion = textures.Regions.ToDictionary(t => t, t => Heights(lv, s, t));
                heights.Rows = byRegion.Values.Max(k => k.Rows);
                heights.Base = byRegion.Values.Max(k => k.Base);
                heights.Ceiling = byRegion.Values.Max(k => k.Ceiling);
            }
            int rows = heights.Rows;
            float top = heights.Ceiling;

            var floor = new MeshData();
            var ceiling = new MeshData();
            var walls = new MeshData();
            var tops = new MeshData();
            var illusions = new MeshData();
            bool SeenThrough(Cell k) => s.IllusionsHalfSeen && textured && !k.IsOpen && k.Illusion && !k.UpperBand;     // one with bit 0x200 has holes of its own and is drawn as ever
            var result = new LevelMeshes { Rows = rows, WallHeight = top };
            // Which texture a wall face takes: S's door frames and switch positions (DoorLeaves.Face); M, P: its own (M's door
            // frames are pictures over the wall, WallOverlays).
            var objects = textured && lv.Header.Format == LevelHeaderFormat.TextureTables ? new CellObjects(lv) : null;

            bool sky = heights.Sky;
            FloorAndCeiling(lv, s, textures, sky, out int floorKey, out int ceilKey, out Color floorCol, out Color ceilCol);
            heights.FillColour = ceilCol;
            if (floorKey == LevelTextures.Placeholder) result.PlaceholderQuads++;
            if (ceilKey == LevelTextures.Placeholder) result.PlaceholderQuads++;

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // zN = the cell's edge towards y-1, zS = towards y+1.
                float x0 = x * c, x1 = (x + 1) * c, zN = y * c, zS = (y + 1) * c;
                var cell = lv.At(x, y);
                bool door = !cell.IsOpen && doorCells != null && doorCells.Contains(new Vector2Int(x, y));
                if (door) result.DoorCells++;

                if (!cell.IsOpen && !door)
                {
                    result.WallCells++;
                    result.WallTypeCells.TryGetValue(cell.WallType, out int n);
                    result.WallTypeCells[cell.WallType] = n + 1;
                    if (cell.VanishingWall) result.VanishingCells++;
                    float cellTop = heights.CellTop(cell);
                    tops.Quad(LevelTextureCache.White, Vector3.up, Col(WallColour(cell, s)),
                              V(x0, cellTop, zN), V(x1, cellTop, zN), V(x1, cellTop, zS), V(x0, cellTop, zS));
                    // A masked (see-through) wall cell gets the level's floor and ceiling under it, so its
                    // cut-out pixels show floor rather than the empty space below the cell.
                    if (textured && textures.At(x, y).HasShapeFace(cell.WallType))
                    {
                        result.MaskedWallCells++;
                        Tiles(floor, ceiling, floorKey, ceilKey, floorCol, ceilCol, sky && textured, x0, x1, zN, zS, top);
                    }
                    if (!SeenThrough(cell)) continue;
                }
                else if (!door) result.OpenCells++;
                Tiles(floor, ceiling, floorKey, ceilKey, floorCol, ceilCol, sky && textured, x0, x1, zN, zS, top);

                // A wall face on every side that borders a wall cell or the map edge, facing into this cell.
                foreach (var (dx, dy) in Sides)
                {
                    int nx = x + dx, ny = y + dy;
                    bool inside = nx >= 0 && nx < w && ny >= 0 && ny < h;
                    Cell nb = inside ? lv.At(nx, ny) : default;
                    if (inside && (nb.IsOpen || doorCells != null && doorCells.Contains(new Vector2Int(nx, ny)))) continue;
                    if (!inside && s.OpenEdge) continue;
                    bool illusion = inside && SeenThrough(nb);
                    if (illusion && SeenThrough(cell)) continue;
                    result.WallFaces++;
                    if (!inside) result.EdgeFaces++;

                    // The shared edge, ordered from the viewer's left to right as seen from this cell.
                    Vector3 forward = GridDir(dx, dy);
                    Vector3 normal = -forward;                                // points back into this cell
                    Vector3 right = Vector3.Cross(Vector3.up, forward);
                    Vector3 mid = GridToWorld(x + 0.5f + dx * 0.5f, y + 0.5f + dy * 0.5f, c);
                    Vector3 a = mid - right * (c / 2f), b = mid + right * (c / 2f);

                    if (textured && inside)
                    {
                        // The wall cell's face that looks back at us. A mirrored face (S's door frames on faces 0 and 1)
                        // runs its texture from the viewer's right.
                        int nbFace = LevelTextures.FaceTowards(-dx, -dy);
                        var src = objects != null ? DoorLeaves.Face(objects, nx, ny, nbFace) : new FaceSource { WallType = nb.WallType };
                        var own = textures.At(nx, ny);
                        var ownHeights = heights;
                        if (byRegion != null) { ownHeights = byRegion[own]; ownHeights.FillColour = heights.FillColour; }
                        result.PlaceholderQuads += TexturedFace(illusion ? illusions : walls, own, nb, nbFace, ownHeights, s.RowHeight,
                                                                src.Mirrored ? b : a, src.Mirrored ? a : b, normal,
                                                                src.WallType, src.Offset, own.ThirdRowEntry(nx, ny));
                        continue;
                    }

                    Color k = inside ? WallColour(nb, s) : DebugPalette.MapEdge;
                    if (dx != 0) k *= DebugPalette.EastWestShade;
                    k.a = 1;
                    walls.Quad(LevelTextureCache.White, normal, Col(k), a, b, b + Vector3.up * top, a + Vector3.up * top);
                }
            }

            result.Floor = floor.ToPart($"Level{lv.Index}_Floor");
            result.Ceiling = ceiling.ToPart($"Level{lv.Index}_Ceiling");
            result.Walls = walls.ToPart($"Level{lv.Index}_Walls");
            result.Illusions = illusions.ToPart($"Level{lv.Index}_Illusions");
            result.WallTops = tops.ToPart($"Level{lv.Index}_WallTops");
            return result;
        }

        /// <summary>
        /// The key (LevelTextureCache) and vertex colour of the cells' floor and ceiling: tiles (M, P), S's plain header
        /// colours, or the debug colours without textures.
        /// </summary>
        static void FloorAndCeiling(Level lv, LevelGeometrySettings s, LevelTextures textures, bool sky,
                                    out int floorKey, out int ceilKey, out Color floorCol, out Color ceilCol)
        {
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Color Col(Color k) => linear ? k.linear : k;
            bool textured = textures != null;
            bool plain = textured && textures.PlainFloorAndCeiling;
            floorKey = textured && !plain ? textures.TileEntry(lv.Header.FloorTile) : LevelTextureCache.White;
            ceilKey = textured && !sky && !plain ? textures.TileEntry(lv.Header.CeilingTile) : LevelTextureCache.White;
            floorCol = plain ? Col(s.FloorColour) : textured ? Color.white : Col(DebugPalette.Floor);
            ceilCol = plain ? Col(s.CeilingColour) : textured ? Color.white : Col(sky ? DebugPalette.SkyCeiling : DebugPalette.Ceiling);
        }

        /// <summary>
        /// Heights of one level's walls. Base: the wall's rows. Band: S's upper band on cells with map bit 0x200, 0 on
        /// levels without such cells. Ceiling: base plus band. The ceiling is raised for the whole level, so a face
        /// without a band gets a strip in the ceiling colour above it (FillColour), as the original shows the ceiling
        /// colour above such walls; with a sky there is no strip and the band stands out above its neighbours.
        /// </summary>
        struct WallHeights
        {
            public int Rows;
            public float Base, Band, Ceiling;
            public bool Sky;
            public Color FillColour;
            /// <summary>Texture key of the strip: White (FillColour), or DepthOnly when the ceiling is drawn behind.</summary>
            public int FillKey;
            /// <summary>A face that draws nothing still ends the view: only the picture behind the level shows there (M's wall type 0x3f).</summary>
            public bool NothingEndsView;

            public bool HasBand(Cell cell) => Band > 0f && cell.UpperBand;

            /// <summary>Where the top of a wall cell is drawn (seen from above).</summary>
            public float CellTop(Cell cell) => !Sky ? Ceiling : Base + (HasBand(cell) ? Band : 0f);
        }

        static WallHeights Heights(Level lv, LevelGeometrySettings s, LevelTextures textures)
        {
            var header = textures != null ? textures.Header : lv.Header;
            var hts = new WallHeights { Rows = LevelTextures.Rows(header), Sky = LevelTextures.HasSky(header) };
            hts.FillKey = s.CeilingBehind ? LevelTextureCache.DepthOnly : LevelTextureCache.White;
            hts.NothingEndsView = s.PictureBehind && lv.Header.Format == LevelHeaderFormat.WallSetFaces;
            hts.Base = hts.Rows * s.RowHeight;
            if (textures != null && textures.BandTexels > 0 && lv.Cells.Any(cell => !cell.IsOpen && cell.UpperBand))
                hts.Band = s.RowHeight * textures.BandFraction;
            hts.Ceiling = hts.Base + hts.Band;
            return hts;
        }

        /// <summary>
        /// One face of a wall cell between a and b (the viewer's left and right ends at floor level), split into
        /// the textures across it (M, P: left and right half; S: one) and rows; on S's band cells the upper band on
        /// top, elsewhere a strip in the ceiling colour up to a raised ceiling. Returns the number of placeholder quads.
        /// <paramref name="wallType"/> (-1 = the cell's own) and <paramref name="offset"/> pick S's texture: a door frame
        /// shows the leaf cell's type + 1, a switch its type + position (DoorLeaves.Face); the band still follows the cell.
        /// A texture that draws nothing (LevelTextures.Nothing) gets no quad; see <see cref="BuildHorizon"/>. In M, with the
        /// picture behind the level, it gets one that only hides what lies behind it (LevelTextureCache.ViewEnd).
        /// </summary>
        static int TexturedFace(MeshData m, LevelTextures textures, Cell cell, int face, WallHeights hts, float rowHeight,
                                Vector3 a, Vector3 b, Vector3 normal, int wallType = -1, int offset = 0, int thirdRow = LevelTextures.Nothing)
        {
            int placeholders = 0;
            int across = textures.TexturesAcrossFace;
            int type = wallType < 0 ? cell.WallType : wallType;
            for (int row = 0; row < hts.Rows; row++)
            for (int half = 0; half < across; half++)
            {
                int key = textures.WallEntry(type, face, row, half, offset);
                if (key == LevelTextures.Nothing)
                {
                    if (!hts.NothingEndsView) continue;
                    key = LevelTextureCache.ViewEnd;
                }
                if (key == LevelTextures.Placeholder) placeholders++;
                Vector3 l = Vector3.Lerp(a, b, half / (float)across), r = Vector3.Lerp(a, b, (half + 1) / (float)across);
                Vector3 lo = Vector3.up * (row * rowHeight), hi = Vector3.up * ((row + 1) * rowHeight);
                m.Quad(key, normal, Color.white, l + lo, r + lo, r + hi, l + hi);
            }

            if (thirdRow != LevelTextures.Nothing)   // the same picture on both halves (LevelTextures.ThirdRowEntry)
                for (int half = 0; half < across; half++)
                {
                    Vector3 l = Vector3.Lerp(a, b, half / (float)across), r = Vector3.Lerp(a, b, (half + 1) / (float)across);
                    Vector3 lo = Vector3.up * (hts.Rows * rowHeight), hi = Vector3.up * ((hts.Rows + 1) * rowHeight);
                    m.Quad(thirdRow, normal, Color.white, l + lo, r + lo, r + hi, l + hi);
                }

            float top = hts.Base;
            if (hts.HasBand(cell))
            {
                // revenloft-re src/engine/view/raycast.c:490-513: texel rows 0 .. band - 1 (the top of the texture,
                // v from 1 - fraction to 1) directly on top of the wall.
                int key = textures.BandEntry(type, face, offset);
                if (key == LevelTextures.Placeholder) placeholders++;
                if (key != LevelTextures.Nothing)
                {
                    Vector3 lo = Vector3.up * hts.Base, hi = Vector3.up * (hts.Base + hts.Band);
                    m.Quad(key, normal, Color.white, a + lo, b + lo, b + hi, a + hi,
                           new Rect(0f, 1f - textures.BandFraction, 1f, textures.BandFraction));
                    top += hts.Band;
                }
            }
            if (!hts.Sky && top < hts.Ceiling)
                m.Quad(hts.FillKey, normal, hts.FillColour, a + Vector3.up * top, b + Vector3.up * top,
                       b + Vector3.up * hts.Ceiling, a + Vector3.up * hts.Ceiling);
            return placeholders;
        }

        /// <summary>How far an overlay sits in front of its wall face, as a fraction of the cell size (no z-fighting).</summary>
        public const float OverlayLift = 0.002f;

        /// <summary>
        /// Wall overlays (switch and lock pictures, M's door frames): one masked quad per overlay, on its face's half-row or,
        /// for a door frame, in the middle of the row.
        /// </summary>
        public static MeshPart BuildOverlays(Level lv, LevelGeometrySettings s, IList<WallOverlay> overlays)
        {
            float c = s.CellSize;
            var m = new MeshData();
            foreach (var o in overlays)
            {
                Vector2Int d = o.Wall - o.From;
                Vector3 forward = GridDir(d.x, d.y);
                Vector3 normal = -forward;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Vector3 mid = GridToWorld(o.From.x + 0.5f + d.x * 0.5f, o.From.y + 0.5f + d.y * 0.5f, c) + normal * (c * OverlayLift);
                Vector3 a = mid - right * (c / 2f), b = mid + right * (c / 2f);
                float from = o.DoorFrame ? 0.25f : o.Half / 2f;
                Vector3 l = Vector3.Lerp(a, b, from), r = Vector3.Lerp(a, b, from + 0.5f);
                Vector3 lo = Vector3.up * (o.Row * s.RowHeight), hi = Vector3.up * ((o.Row + 1) * s.RowHeight);
                m.Quad(o.Entry, normal, Color.white, l + lo, r + lo, r + hi, l + hi);
            }
            return m.ToPart($"Level{lv.Index}_Overlays");
        }

        /// <summary>
        /// The moving part of door cell (x, y), in world coordinates: its wall type's faces on every side that
        /// borders an open cell or another door, looking out of the cell, plus its top (seen from above).
        /// </summary>
        public static MeshPart BuildDoor(Level lv, LevelGeometrySettings s, LevelTextures textures, int x, int y,
                                         ICollection<Vector2Int> doorCells)
        {
            textures = textures?.At(x, y);
            float c = s.CellSize;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var heights = Heights(lv, s, textures);
            heights.FillColour = textures != null && textures.PlainFloorAndCeiling
                ? (linear ? s.CeilingColour.linear : s.CeilingColour) : Color.white;
            float top = heights.Ceiling;
            var cell = lv.At(x, y);
            var m = new MeshData();
            foreach (var (dx, dy) in Sides)
            {
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= lv.Width || ny >= lv.Height) continue;
                if (!lv.At(nx, ny).IsOpen && !doorCells.Contains(new Vector2Int(nx, ny))) continue;
                // Seen from the neighbour, looking back at the door (direction -dx, -dy).
                Vector3 forward = GridDir(-dx, -dy);
                Vector3 normal = -forward;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Vector3 mid = GridToWorld(x + 0.5f + dx * 0.5f, y + 0.5f + dy * 0.5f, c);
                Vector3 a = mid - right * (c / 2f), b = mid + right * (c / 2f);
                if (textures != null)
                    TexturedFace(m, textures, cell, LevelTextures.FaceTowards(dx, dy), heights, s.RowHeight, a, b, normal);
                else
                {
                    Color k = DebugPalette.WallType(cell.WallType);
                    if (dx != 0) k *= DebugPalette.EastWestShade;
                    k.a = 1;
                    m.Quad(LevelTextureCache.White, normal, linear ? k.linear : k, a, b, b + Vector3.up * top, a + Vector3.up * top);
                }
            }
            float x0 = x * c, x1 = (x + 1) * c, zN = y * c, zS = (y + 1) * c;
            Color t = DebugPalette.WallType(cell.WallType);
            float cellTop = heights.CellTop(cell);
            m.Quad(LevelTextureCache.White, Vector3.up, linear ? t.linear : t,
                   V(x0, cellTop, zN), V(x1, cellTop, zN), V(x1, cellTop, zS), V(x0, cellTop, zS));
            return m.ToPart($"Level{lv.Index}_Door_{x}_{y}");
        }

        /// <summary>Which part of a split-sideways leaf <see cref="BuildLeaf"/> builds.</summary>
        public enum LeafPart { Whole, LowHalf, HighHalf }

        /// <summary>
        /// The ends of the leaf of cell (x, y) standing across <paramref name="axis"/>, at floor level in world
        /// coordinates: <paramref name="a"/> is the left end and <paramref name="b"/> the right end seen from the leaf's
        /// front, <paramref name="normal"/> points to the front. Texture column 0 is at a. The front is DoorLeaves.FrontFace,
        /// in every game: M's leaf's columns run with the map axis from both sides as well (0x492b4, 0x4944c).
        /// </summary>
        public static void LeafEnds(int x, int y, float cellSize, LeafAxis axis, out Vector3 a, out Vector3 b, out Vector3 normal)
        {
            var (dx, dy) = DoorLeaves.Towards(DoorLeaves.FrontFace(axis));
            Vector3 forward = GridDir(-dx, -dy);                              // the front viewer looks at the leaf
            normal = -forward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 mid = GridToWorld(x + 0.5f, y + 0.5f, cellSize);
            a = mid - right * (cellSize / 2f);
            b = mid + right * (cellSize / 2f);
        }

        /// <summary>
        /// A split-sideways leaf of cell (x, y) (LevelLayout.Doors), closed: a two-sided quad in the middle of the cell,
        /// across the passage (on cells open on both axes, one across each), showing the leaf texture (table 0 of the
        /// cell's wall type, its band from table 1 on band cells). The texture runs with the map axis, so it reads like a
        /// wall from the front and mirrored from the back (raycast.c, hit_door). <paramref name="part"/> picks the whole
        /// leaf (fixed leaves) or one half with its half of the picture (doors; Door slides the halves apart).
        /// </summary>
        public static MeshPart BuildLeaf(Level lv, LevelGeometrySettings s, LevelTextures textures, int x, int y, LeafPart part)
        {
            textures = textures?.At(x, y);
            float c = s.CellSize;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var hts = Heights(lv, s, textures);
            hts.FillColour = textures != null && textures.PlainFloorAndCeiling
                ? (linear ? s.CeilingColour.linear : s.CeilingColour) : Color.white;
            var cell = lv.At(x, y);
            var axis = DoorLeaves.Axis(lv, x, y);
            var m = new MeshData();
            // A door's halves slide along one axis (no door in S is open on both); a fixed leaf open on both axes gets a
            // leaf across each, as a ray from either side meets one.
            var axes = axis == LeafAxis.Both && part == LeafPart.Whole ? new[] { LeafAxis.PassageX, LeafAxis.PassageY }
                     : new[] { axis == LeafAxis.PassageY ? LeafAxis.PassageY : LeafAxis.PassageX };
            float u0 = part == LeafPart.HighHalf ? 0.5f : 0f, u1 = part == LeafPart.LowHalf ? 0.5f : 1f;
            foreach (var ax in axes)
            {
                LeafEnds(x, y, c, ax, out var a, out var b, out var normal);
                int face = LeafTextureFace(lv, ax);
                Vector3 l = Vector3.Lerp(a, b, u0), r = Vector3.Lerp(a, b, u1);
                foreach (var n in new[] { normal, -normal })   // same corners and UVs on both sides
                {
                    if (textures != null) LeafFace(m, textures, cell, face, hts, s.RowHeight, l, r, n, u0, u1);
                    else
                    {
                        Color k = DebugPalette.WallType(cell.WallType);
                        k.a = 1;
                        m.Quad(LevelTextureCache.White, n, linear ? k.linear : k, l, r, r + Vector3.up * hts.Ceiling, l + Vector3.up * hts.Ceiling);
                    }
                }
            }
            return m.ToPart($"Level{lv.Index}_Leaf_{x}_{y}_{part}");
        }

        /// <summary>
        /// The face of the leaf cell's wall type whose textures the leaf across <paramref name="axis"/> shows: S's one
        /// (LevelTextures.LeafFace); M's face 2 across a passage along x, face 1 across one along y (0x492b4, 0x4944c).
        /// </summary>
        static int LeafTextureFace(Level lv, LeafAxis axis) =>
            lv.Header.Format != LevelHeaderFormat.WallSetFaces ? LevelTextures.LeafFace : axis == LeafAxis.PassageY ? 1 : 2;

        /// <summary>
        /// One side of a leaf between l and r (columns u0 .. u1 of the leaf): the leaf's textures over the wall's rows (S
        /// one across the leaf, M two, so each half of a door shows its own), the band on band cells, and the ceiling-colour
        /// strip above as on walls (<see cref="TexturedFace"/>).
        /// </summary>
        static void LeafFace(MeshData m, LevelTextures textures, Cell cell, int face, WallHeights hts, float rowHeight,
                             Vector3 l, Vector3 r, Vector3 normal, float u0, float u1)
        {
            int across = textures.TexturesAcrossFace;
            for (int row = 0; row < hts.Rows; row++)
            for (int half = 0; half < across; half++)
            {
                float from = Mathf.Max(u0, half / (float)across), to = Mathf.Min(u1, (half + 1) / (float)across);
                if (from >= to) continue;                                     // the other half's texture
                int key = textures.WallEntry(cell.WallType, face, row, half);
                if (key == LevelTextures.Nothing) continue;
                Vector3 p = Vector3.Lerp(l, r, (from - u0) / (u1 - u0)), q = Vector3.Lerp(l, r, (to - u0) / (u1 - u0));
                Vector3 lo = Vector3.up * (row * rowHeight), hi = Vector3.up * ((row + 1) * rowHeight);
                m.Quad(key, normal, Color.white, p + lo, q + lo, q + hi, p + hi, new Rect(from * across - half, 0f, (to - from) * across, 1f));
            }
            float top = hts.Base;
            if (hts.HasBand(cell))
            {
                int key = textures.BandEntry(cell.WallType, face);
                if (key != LevelTextures.Nothing)
                {
                    Vector3 lo = Vector3.up * hts.Base, hi = Vector3.up * (hts.Base + hts.Band);
                    m.Quad(key, normal, Color.white, l + lo, r + lo, r + hi, l + hi,
                           new Rect(u0, 1f - textures.BandFraction, u1 - u0, textures.BandFraction));
                    top += hts.Band;
                }
            }
            if (!hts.Sky && top < hts.Ceiling)
                m.Quad(hts.FillKey, normal, hts.FillColour, l + Vector3.up * top, r + Vector3.up * top,
                       r + Vector3.up * hts.Ceiling, l + Vector3.up * hts.Ceiling);
        }

        /// <summary>
        /// Floor and ceiling pictures (Simulation.Decals): one textured quad over the cell (less the rule's margin), just above the floor
        /// or just below the ceiling, in the tiles' orientation. The original draws them without transparency.
        /// </summary>
        public static MeshPart BuildDecals(Level lv, LevelGeometrySettings s, LevelTextures textures, IList<Decal> decals)
        {
            float c = s.CellSize, lift = c * OverlayLift, margin = lv.Layout.Decals?.Margin ?? 0f;
            float top = Heights(lv, s, textures).Ceiling;
            var m = new MeshData();
            foreach (var d in decals)
            {
                float x0 = (d.X + margin) * c, x1 = (d.X + 1 - margin) * c, zN = (d.Y + margin) * c, zS = (d.Y + 1 - margin) * c;
                if (d.Ceiling)
                    m.Quad(d.Entry, Vector3.down, Color.white, V(x0, top - lift, zS), V(x1, top - lift, zS), V(x1, top - lift, zN), V(x0, top - lift, zN));
                else
                    m.Quad(d.Entry, Vector3.up, Color.white, V(x0, lift, zS), V(x1, lift, zS), V(x1, lift, zN), V(x0, lift, zN));
            }
            return m.ToPart($"Level{lv.Index}_Decals");
        }

        /// <summary>
        /// How far the horizon planes (<see cref="BuildHorizon"/>) lie under the floor and over the ceiling, as a fraction
        /// of the cell size. The cells' own floor and ceiling stay in front of them in the depth buffer (no z-fighting),
        /// and the step is far too small to see where the cells' floor ends.
        /// </summary>
        public const float HorizonGap = OverlayLift;

        /// <summary>
        /// Open ground to the horizon for faces that draw nothing (LevelLayout.EmptyFaces, Simulation.EmptyFaces): one
        /// floor plane <see cref="HorizonGap"/> under the floor, reaching <paramref name="reach"/> past every edge of the
        /// map, and on levels without a sky one ceiling plane as far over the ceiling, in the cells' floor and ceiling
        /// colours. Through such a face the floor then runs on to the camera's far clip plane when
        /// <paramref name="reach"/> is at least that distance, which leaves it a hair under the horizon. The cells' own
        /// floor and ceiling cover the planes everywhere else. It is only right while nothing open lies behind such a
        /// face (in the data the map edge always does). The planes take the cells' key, so a tiled floor or ceiling would
        /// need a repeating texture here: LevelTextureCache clamps (S, the only game with such faces, draws plain colours).
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "a 3D equivalent, not a port: in the original a face with texture 0x93 sets the frame's depth limit to 0 " +
                     "(revenloft-re src/engine/view/raycast.c:66), so the raycaster fills floor and ceiling or sky down to the horizon " +
                     "(src/engine/view/frame.c:79-85); a 3D view gets the same picture from planes past the map edge. In the cells' flat colours, " +
                     "without the original's textured, row-shaded floor and its sky")]
        public static MeshPart BuildHorizon(Level lv, LevelGeometrySettings s, LevelTextures textures, float reach)
        {
            float c = s.CellSize, gap = c * HorizonGap;
            var heights = Heights(lv, s, textures);
            FloorAndCeiling(lv, s, textures, heights.Sky, out int floorKey, out int ceilKey, out Color floorCol, out Color ceilCol);
            float x0 = -reach, x1 = lv.Width * c + reach, zN = -reach, zS = lv.Height * c + reach;
            float down = -gap, up = heights.Ceiling + gap;
            var m = new MeshData();
            m.Quad(floorKey, Vector3.up, floorCol, V(x0, down, zS), V(x1, down, zS), V(x1, down, zN), V(x0, down, zN));
            if (!heights.Sky)
                m.Quad(ceilKey, Vector3.down, ceilCol, V(x0, up, zS), V(x1, up, zS), V(x1, up, zN), V(x0, up, zN));
            return m.ToPart($"Level{lv.Index}_Horizon");
        }

        /// <summary>
        /// Blockers for faces that draw nothing: one quad per face (Simulation.EmptyFaces), where the face would stand,
        /// from the floor to the ceiling. Meant for a collider without a renderer: the wall mesh, whose collider stops the
        /// party at every other face, has no quad there.
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the original stops the party at the cell because it is a wall; the walker moves a " +
                     "CharacterController against the wall mesh's collider, which has no quad where a face draws nothing")]
        public static MeshPart BuildEmptyFaceBlockers(Level lv, LevelGeometrySettings s, LevelTextures textures, IList<EmptyFace> faces)
        {
            float c = s.CellSize;
            float top = Heights(lv, s, textures).Ceiling;
            var m = new MeshData();
            foreach (var f in faces)
            {
                // As the wall face from the open cell (Build): the shared edge, from the viewer's left to right.
                Vector3 forward = GridDir(f.Dx, f.Dy);
                Vector3 normal = -forward;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Vector3 mid = GridToWorld(f.X + 0.5f + f.Dx * 0.5f, f.Y + 0.5f + f.Dy * 0.5f, c);
                Vector3 a = mid - right * (c / 2f), b = mid + right * (c / 2f);
                m.Quad(LevelTextureCache.White, normal, Color.white, a, b, b + Vector3.up * top, a + Vector3.up * top);
            }
            return m.ToPart($"Level{lv.Index}_EmptyFaceBlockers");
        }

        // Tiles: top row towards y-1, left column towards x-1; the ceiling uses the same mapping.
        // DOSBox (level 1) confirms the axes: facing the door, the floor boards (tile rows) run left to
        // right and the ceiling boards (tile columns) run towards and away. Whether a tile is also
        // mirrored or turned 180 degrees is not known.
        static void Tiles(MeshData floor, MeshData ceiling, int floorKey, int ceilKey, Color floorCol, Color ceilCol,
                          bool noCeiling, float x0, float x1, float zN, float zS, float top)
        {
            floor.Quad(floorKey, Vector3.up, floorCol, V(x0, 0, zS), V(x1, 0, zS), V(x1, 0, zN), V(x0, 0, zN));
            if (!noCeiling)
                ceiling.Quad(ceilKey, Vector3.down, ceilCol, V(x0, top, zS), V(x1, top, zS), V(x1, top, zN), V(x0, top, zN));
        }

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        static Color WallColour(Cell cell, LevelGeometrySettings s)
        {
            var k = DebugPalette.WallType(cell.WallType);
            return s.TintVanishingWalls && cell.VanishingWall ? DebugPalette.Vanishing(k) : k;
        }

        sealed class MeshData
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector3> n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<Color> col = new List<Color>();
            readonly SortedDictionary<int, List<int>> tris = new SortedDictionary<int, List<int>>();

            static readonly Vector2[] Corners = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            static readonly Rect FullTexture = new Rect(0f, 0f, 1f, 1f);

            /// <summary>
            /// Adds a quad with corners bottom-left, bottom-right, top-right, top-left of its texture
            /// (UV (0,0), (1,0), (1,1), (0,1)), whose front side faces <paramref name="normal"/>.
            /// </summary>
            public void Quad(int key, Vector3 normal, Color k, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3) =>
                Quad(key, normal, k, p0, p1, p2, p3, FullTexture);

            /// <summary>As above, showing only the part <paramref name="uvRect"/> of the texture (UV, (0, 0) at bottom left).</summary>
            public void Quad(int key, Vector3 normal, Color k, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Rect uvRect)
            {
                int i = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                for (int j = 0; j < 4; j++)
                {
                    n.Add(normal); col.Add(k);
                    uv.Add(new Vector2(uvRect.x + Corners[j].x * uvRect.width, uvRect.y + Corners[j].y * uvRect.height));
                }
                if (!tris.TryGetValue(key, out var t)) tris[key] = t = new List<int>();
                // Unity treats Cross(b - a, c - a) as the front side; pick the winding that faces the normal.
                if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) >= 0)
                { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                else
                { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
            }

            public MeshPart ToPart(string name)
            {
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.DontSave };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetColors(col);
                var keys = new int[tris.Count];
                m.subMeshCount = tris.Count;
                int s = 0;
                foreach (var kv in tris) { keys[s] = kv.Key; m.SetTriangles(kv.Value, s++); }
                m.RecalculateBounds();
                return new MeshPart { Mesh = m, Keys = keys };
            }
        }
    }
}
