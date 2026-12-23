// SPDX-License-Identifier: GPL-3.0-only
// The original's ray caster without the drawing: per column of the 3D window the wall a ray meets (the column records a
// click in the view picks its target from) and the cells the rays crossed, which become the map's "in view" and "seen"
// marks (revenloft-re src/engine/view/raycast.c, src/game/level/viewmark.c). Widths follow the original: 16-bit compares
// and high words where it has them, unsigned 32-bit sums for the cell index.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>One column record of the cast (the original's 7 dwords per column of gv->columns).</summary>
    public struct ViewColumn
    {
        /// <summary>The projected wall height (param_a / (depth >> 8), 16 bits); 0 when the ray met nothing.</summary>
        public int Height;
        /// <summary>The texture of the second layer (wall_tex3 / wall_tex1 of the level header, plus the object's facing); 0x93 when nothing.</summary>
        public int Overlay;
        /// <summary>The wall's texture (wall_tex2 / wall_tex0, plus the facing); 0x93 when nothing or the sky.</summary>
        public int Wall;
        /// <summary>1 when the wall is see-through (map bit 0x200).</summary>
        public int SeeThrough;
        /// <summary>The texture column times 64 (0 to 0xFC0).</summary>
        public int Position;
        /// <summary>The index of the cell met (row * width + column).</summary>
        public int Cell;
        /// <summary>The shade class of the cell (map bits 14-15).</summary>
        public int Shade;
    }

    /// <summary>What the last cast left: the column records, the crossed cells and the depth limit of the floor.</summary>
    public sealed class RayCastState
    {
        public ViewColumn[] Columns = Array.Empty<ViewColumn>();
        /// <summary>The nearest see-through wall before the one in <see cref="Columns"/>, height 0 for none; filled by <see cref="SightCast"/> only.</summary>
        public ViewColumn[] Near = Array.Empty<ViewColumn>();
        /// <summary>Counts the casts of <see cref="SightCast"/>, one a drawn frame: what M animates every fourth frame goes by it.</summary>
        public int Frames;
        /// <summary>Bit n set when a ray crossed cell n in the last cast (g_view_cast_cells).</summary>
        public uint[] Cells = Array.Empty<uint>();
        /// <summary>The smallest wall height of the cast, 0 when a ray met a 0x93 texture, 0x800 when no wall was met (g_ray_max_depth).</summary>
        public int MaxDepth;
        /// <summary>
        /// The eye and the view direction of the last cast (g_ray_origin_x, g_ray_origin_y, g_view_sin, g_view_cos) with the
        /// view tables' projection: the sprites of the frame are projected with it, as in the original, even when the world
        /// step moves or turns the party after the cast.
        /// </summary>
        public ViewCamera Camera;
        /// <summary>The level the last cast ran on, -1 before one: its cell numbers mean nothing on another level.</summary>
        public int Level = -1;
        /// <summary>Whether the party sees the invisible and through illusions, asked once a cast (<see cref="PartyInventory.SeesHidden"/>).</summary>
        public bool SeesHidden;
        /// <summary>Whether the party sees invisible figures (<see cref="PartyInventory.SeesInvisible"/>).</summary>
        public bool SeesInvisible;
    }

    /// <summary>The wall under a click (view_pick_wall_point).</summary>
    public struct WallPoint
    {
        public int Texture, Position, Row, CellX, CellY;
    }

    public static class RayCast
    {
        /// <summary>The texture number of "nothing" and of the sky.</summary>
        public const int NoTexture = 0x93;
        /// <summary>The depth limit when no wall was met.</summary>
        public const int NoDepth = 0x800;

        /// <summary>
        /// Casts one ray per column of the 3D window from the party's eye (EyeBehind behind the party) and fills
        /// <see cref="GameState.Rays"/>. Needs a level and the view tables.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "view_cast")]
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "cast_rays")]
        [OriginalBug("B027", "the shortcut \"same view as last frame\" never took (the last facing and position were never stored)", "every frame is cast", "src/engine/view/raycast.c:155")]
        [OriginalBug("B330", "the shortcut's test read the one-byte count of moving doors as a dword with the three bytes behind it", "the shortcut is gone with B027", "src/engine/view/raycast.c:155")]
        [OriginalBug("B111", "the largest wall height of the frame was written into four bytes nothing reads", "not kept", "src/engine/view/raycast.c:69")]
        [OriginalBug("B155", "the clear loop over the map cells ran 2^32 times for a map of 0 cells", "the loop runs over the real count", "src/engine/view/raycast.c:281")]
        public static void Cast(GameState g) => new Caster(g).Cast();

        /// <summary>
        /// Clears "in view" (bit 6) in every cell of the map and sets "in view" and "seen" (bit 10) in the cells the last
        /// cast crossed.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/viewmark.c", "level_apply_view_cells")]
        public static void ApplyViewCells(GameState g)
        {
            var lv = g.Here.Data;
            uint[] cells = g.Rays.Cells;
            int n = (ushort)lv.Width * (ushort)lv.Height;
            for (int i = 0; i < n; i++)
            {
                int w = lv.WordAt(i) & ~0x40;
                if ((i >> 5) < cells.Length && (cells[i >> 5] & 1u << (i & 31)) != 0) w |= 0x440;
                lv.SetWordAt(i, w);
            }
        }

        /// <summary>
        /// The wall in column <paramref name="col"/> of the last cast: texture, texture column (0 to 63), cell, and the
        /// texture row of screen row <paramref name="row"/> for a wall drawn with tile <paramref name="size"/> (-1 when
        /// none is found or the size has no tile).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "view_pick_wall_point")]
        [OriginalBug("B113", "\"no row\" was stored as a 16-bit 0xFFFF into the int result, so its upper half kept the caller's value", "the whole result is -1", "src/engine/view/raycast.c:623")]
        public static WallPoint PickWallPoint(GameState g, int size, int row, int col)
        {
            var r = g.Rays.Columns[col];
            uint idx = (uint)r.Cell, w = (uint)g.Here.Data.Width;
            var p = new WallPoint
            {
                Texture = r.Wall,
                Position = (int)((uint)r.Position >> 6),
                CellX = (int)(idx % w),
                CellY = (int)(idx / w),
                Row = -1,
            };
            var t = g.View;
            if ((uint)size >= (uint)t.TileCount) return p;
            int v = ViewTables.ScaleOf(size);
            if (v == 0) return p;
            // a SINTAB without the tiles (the tests' tables) has no rows: as if the size had no tile
            if ((uint)size >= (uint)t.RowsPerTexel.Length) return p;
            ushort[] rows = t.RowsPerTexel[size];
            int top = (int)(((uint)v >> 3) + 0x84u - ((uint)v >> 1)), sum = 0, k = 0;
            for (;;)
            {
                sum += rows[k];
                if (sum + top >= row) break;
                k++;
                if (k >= ViewTables.RowsPerTexelCount) break;
            }
            if (k != ViewTables.RowsPerTexelCount) p.Row = k;
            return p;
        }

        static int Hi(int v) => (short)((uint)v >> 16);
        static uint HiU(int v) => (uint)v >> 16;
        static void SetHi(ref int v, uint w) => v = (int)(((uint)v & 0xFFFFu) | ((w & 0xFFFFu) << 16));

        // The camera and the ray of one cast (the original's g_camera, g_ray_* and its scratch block).
        sealed class Caster
        {
            readonly GameState g;
            readonly Level lv;
            readonly ViewTables t;
            readonly RayCastState s;
            readonly uint width, cellCount;
            int viewSin, viewCos, originX, originY;
            int rayX, rayY, auxX, auxY, auxOffset, stepA, stepB, stepC;
            int fracX, fracXNeg, fracY, fracYNeg, angleBase, originRow, originCol;
            int column, tex, seeThrough;
            uint cell, doorCacheCell, edgeLo, edgeHi;

            public Caster(GameState g)
            {
                this.g = g;
                lv = g.Here.Data;
                t = g.View;
                s = g.Rays;
                width = (uint)lv.Width;
                cellCount = (uint)(ushort)lv.Width * (ushort)lv.Height;
            }

            public void Cast()
            {
                int words = (int)((cellCount + 31) / 32);
                if (s.Cells.Length != words) s.Cells = new uint[words];
                else Array.Clear(s.Cells, 0, words);
                if (s.Columns.Length != t.Columns) s.Columns = new ViewColumn[t.Columns];
                angleBase = (int)((uint)g.Facing * 10u);
                viewSin = t.Sine[g.Facing];
                viewCos = t.Sine[g.Facing + 90];
                int d = FixedMath.MulTrig(t.EyeBehind, viewCos);
                originY = (int)((uint)g.PartyY - (uint)d);
                fracY = originY & 0xFFFF;
                fracYNeg = (int)(0u - (uint)fracY);
                d = FixedMath.MulTrig(t.EyeBehind, viewSin);
                originX = (int)((uint)g.PartyX + (uint)d);
                fracX = originX & 0xFFFF;
                fracXNeg = (int)(0u - (uint)fracX);
                s.Level = g.Level;
                s.SeesHidden = PartyInventory.SeesHidden(g);
                s.SeesInvisible = PartyInventory.SeesInvisible(g);
                s.Camera = new ViewCamera(originX, originY, viewSin, viewCos, t.MiddleColumn, t.FocalColumns, t.WallScale);
                originRow = Hi(originY);
                originCol = Hi(originX);
                s.MaxDepth = NoDepth;
                doorCacheCell = 0xFFFFFFFFu;
                for (column = 0; (uint)column < (uint)t.Columns; column++) CastColumn();
            }

            int Word(uint i) => i < cellCount ? lv.WordAt((int)i) : 0;

            void Mark() => s.Cells[cell >> 5] |= 1u << (int)(cell & 31);

            // B112: a ray that leaves the map through its left or right edge ends there (the original's index test has
            // no column bound, so the ray went on in the next or the previous row)
            bool OffMap(int col) => (short)col < 0 || (short)col >= (int)width;

            void ColumnNone() => s.Columns[column] = new ViewColumn { Overlay = NoTexture, Wall = NoTexture };

            // view_hit_column_height (src/engine/view/vmath.c:30): depth along the view, at least 0x1680
            int HitHeight()
            {
                int d = FixedMath.MulTrig(rayY - originY, viewCos) - FixedMath.MulTrig(rayX - originX, viewSin);
                if (d < 0x1680) d = 0x1680;
                return (int)(((uint)t.WallScale / ((uint)d >> 8)) & 0xFFFFu);
            }

            [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "column_fill")]
            void ColumnFill(int height, uint pos, int kind, int texture, uint ext, short[] t1, short[] t2)
            {
                var r = new ViewColumn
                {
                    Shade = kind,
                    Height = height,
                    Position = (int)pos,
                    Overlay = (int)((uint)(ushort)t1[texture] + ext),
                    Wall = (int)((uint)(ushort)t2[texture] + ext),
                    SeeThrough = seeThrough,
                    Cell = (int)cell,
                };
                s.Columns[column] = r;
                if (r.Wall == NoTexture) s.MaxDepth = 0;
                if (r.Height < s.MaxDepth) s.MaxDepth = r.Height;
            }

            short[] Textures(int k) => lv.Header.TextureTables[k];

            [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "hit_x")]
            void HitX()
            {
                uint pos = ((uint)rayX >> 4) & 0xFC0u, p = pos, ext = 0;
                if ((uint)auxOffset == 0xFFFF0000u) { p = 0xFC0u - pos; SetHi(ref rayY, HiU(rayY) + 1); }
                int h = HitHeight(), texture = tex;
                Mark();
                int kind = (Word(cell) & 0xC000) >> 14;
                if ((Word(cell) & 0x100) != 0)              // a frame: a door in the cell one row back
                {
                    uint back = cell - (uint)Hi(auxOffset) * width;
                    SetHi(ref auxY, HiU(rayX));
                    if ((Word(back) & 0x80) != 0) { texture = Word(back) & 0x3F; p = pos; ext = 1; }
                }
                Mark();
                if ((Word(cell) & 0x1000) != 0 && ext == 0) ext = (uint)ObjectFacing() & 0xFFFFu;
                ColumnFill(h, p, kind, texture, ext, Textures(3), Textures(2));
            }

            [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "hit_y")]
            void HitY()
            {
                uint pos = ((uint)rayY >> 4) & 0xFC0u, p = pos, ext = 0;
                if ((uint)stepB == 0xFFFF0000u) SetHi(ref rayX, HiU(rayX) + 1);
                else p = 0xFC0u - pos;
                int h = HitHeight(), texture = tex;
                Mark();
                int kind = (Word(cell) & 0xC000) >> 14;
                if ((Word(cell) & 0x100) != 0)              // a frame: a door in the cell one column back
                {
                    uint back = cell - (uint)Hi(stepB);
                    SetHi(ref auxX, HiU(rayY));
                    if ((Word(back) & 0x80) != 0) { texture = Word(back) & 0x3F; p = pos; ext = 1; }
                }
                Mark();
                if ((Word(cell) & 0x1000) != 0 && ext == 0) ext = (uint)ObjectFacing() & 0xFFFFu;
                ColumnFill(h, p, kind, texture, ext, Textures(1), Textures(0));
            }

            // the door leaf, met at the half step; v: the ray's coordinate along the loop's own axis. The texture column
            // is shifted by the low word of edgeHi - 0x8000 towards the cell's middle; both loops use the y tables.
            [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "hit_door")]
            void HitDoor(uint v)
            {
                uint e = (uint)(ushort)edgeHi - 0x8000u;
                if ((v & 0xFFFFu) >= 0x8000u) v -= e; else v += e;
                uint pos = (v >> 4) & 0xFC0u;
                Mark();
                int kind = (Word(cell) & 0xC000) >> 14;
                ColumnFill(HitHeight(), pos, kind, tex, 0, Textures(1), Textures(0));
            }

            // the door state of the cell, cached per cast: whether the ray at the half step h meets the leaf
            [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "door_meets")]
            bool DoorMeets(uint h)
            {
                if (cell != doorCacheCell)
                {
                    edgeLo = (uint)(int)(short)DoorState();
                    edgeHi = 0u - edgeLo;
                    doorCacheCell = cell;
                }
                uint f = (uint)(int)(short)(h & 0xFFFFu);
                if (edgeLo == 0) return false;
                return f <= edgeLo || f >= edgeHi;
            }

            // view_scene_door_state / view_scene_object_facing: the level's answers for the cell by index
            int DoorState() => (ushort)g.Here.Objects.DoorState((int)(cell % width), (int)(cell / width));
            int ObjectFacing() => (ushort)g.Here.Objects.Facing((int)(cell % width), (int)(cell / width));

            // One ray: two loops step it cell by cell, the x loop row by row (auxX the row, rayX the column), the y loop
            // column by column (auxY the column, rayY the row); a 16-bit compare before every step picks the loop.
            [OriginalBug("B112", "a ray leaving through the right edge of the map went on in the next row, and one leaving through the left edge in the row before (the out-of-map test compared only the cell index with the cell count), and marked cells there as seen", "the ray ends at either edge with the \"nothing met\" record", "src/engine/view/raycast.c:202")]
            void CastColumn()
            {
                int a = t.ColumnAngles[column] + angleBase, cx, cy, A, B;
                int[] tan = t.Tangent;
                bool xle, yle;
                uint xi, yi, w, wv;
                seeThrough = 0;
                if (a < 0) { a += 0xE10; goto q3; }
                if (a >= 0x384)
                {
                    if (a < 0x708) goto q1;
                    if (a < 0xA8C) goto q2;
                    if (a < 0xE10) goto q3;
                    a -= 0xE10;                              // once only; then the first quadrant unchecked
                }
                auxOffset = 0x10000; stepB = unchecked((int)0xFFFF0000u); xle = true; yle = false;
                stepC = tan[0x383 - a]; stepA = (int)(0u - (uint)tan[a]);
                A = fracYNeg; B = fracX;
                goto setup;
            q1: auxOffset = unchecked((int)0xFFFF0000u); stepB = unchecked((int)0xFFFF0000u); xle = true; yle = true;
                stepC = (int)(0u - (uint)tan[a - 0x384]); stepA = (int)(0u - (uint)tan[0x707 - a]);
                A = fracY; B = fracX;
                goto setup;
            q2: auxOffset = unchecked((int)0xFFFF0000u); stepB = 0x10000; xle = false; yle = true;
                stepC = (int)(0u - (uint)tan[0xA8B - a]); stepA = tan[a - 0x708];
                A = fracY; B = fracXNeg;
                goto setup;
            q3: auxOffset = 0x10000; stepB = 0x10000; xle = false; yle = false;
                stepC = tan[a - 0xA8C]; stepA = tan[0xE0F - a];
                A = fracYNeg; B = fracXNeg;
            setup:
                rayY = FixedMath.MulFrac(stepC, B) + originY;
                cy = Hi(rayY);
                rayX = FixedMath.MulFrac(stepA, A) + originX;
                cx = Hi(rayX);
                auxX = (int)(((uint)originRow << 16) + (uint)auxOffset);
                auxY = (int)(((uint)originCol << 16) + (uint)stepB);
                xi = ((uint)Hi(auxX) * width + (uint)cx) & 0x7FFFFFFFu;
                w = (uint)cy * width;
                yi = ((w & 0xFFFF0000u) | ((w + HiU(auxY)) & 0xFFFFu)) & 0x7FFFFFFFu;   // add ax, word [g_ray_aux_y + 2]
            x_test:
                if (xle ? (short)cx <= (short)Hi(auxY) : (short)cx >= (short)Hi(auxY)) goto y_cell;
            x_cell:
                cell = xi;
                if (cell >= cellCount || OffMap(cx)) { ColumnNone(); return; }
                if ((Word(cell) & 0x3F) == 0) goto x_pass;
                if (s.SeesHidden && (Word(cell) & 0x800) != 0) goto x_pass;
                Mark();
                w = (uint)Word(cell);
                seeThrough = (int)((w & 0x200u) >> 9);
                tex = (int)(w & 0x3Fu);
                if ((w & 0x80u) != 0) goto x_door;
                rayY = (int)((uint)auxX & 0xFFFF0000u);
                SetHi(ref auxY, (uint)cx);
                HitX();
                return;
            x_pass:
                Mark();
            x_step:
                auxX = (int)((uint)auxX + (uint)auxOffset);
                rayX = (int)((uint)rayX + (uint)stepA);
                cx = Hi(rayX);
                xi = ((uint)Hi(auxX) * width + (uint)cx) & 0x7FFFFFFFu;
                goto x_test;
            x_door:                                          // the leaf stands at the half step
                wv = (uint)(stepA >> 1) + (uint)rayX;
                if ((short)Hi((int)wv) != (short)cx) goto x_step;
                if (!DoorMeets(wv)) goto x_step;
                rayX = (int)wv;
                rayY = (int)(((uint)auxX & 0xFFFF0000u) | 0x8000u);
                HitDoor((uint)rayX);
                return;

            y_test:
                if (yle ? (short)cy <= (short)Hi(auxX) : (short)cy >= (short)Hi(auxX)) goto x_cell;
            y_cell:
                cell = yi;
                if (cell >= cellCount || OffMap(Hi(auxY))) { ColumnNone(); return; }
                if ((Word(cell) & 0x3F) == 0) goto y_pass;
                if (s.SeesHidden && (Word(cell) & 0x800) != 0) goto y_pass;
                Mark();
                w = (uint)Word(cell);
                seeThrough = (int)((w & 0x200u) >> 9);
                tex = (int)(w & 0x3Fu);
                if ((w & 0x80u) != 0) goto y_door;
                rayX = (int)((uint)auxY & 0xFFFF0000u);
                SetHi(ref auxX, (uint)cy);
                HitY();
                return;
            y_pass:
                Mark();
            y_step:
                auxY = (int)((uint)auxY + (uint)stepB);
                rayY = (int)((uint)rayY + (uint)stepC);
                cy = Hi(rayY);
                w = (uint)cy * width;
                yi = ((w & 0xFFFF0000u) | ((w + HiU(auxY)) & 0xFFFFu)) & 0x7FFFFFFFu;
                goto y_test;
            y_door:
                wv = (uint)(stepC >> 1) + (uint)rayY;
                if ((short)Hi((int)wv) != (short)cy) goto y_step;
                if (!DoorMeets(wv)) goto y_step;
                rayY = (int)wv;
                rayX = (int)(((uint)auxY & 0xFFFF0000u) | 0x8000u);
                HitDoor((uint)rayY);
            }
        }
    }
}
