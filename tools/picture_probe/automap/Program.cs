// Picture probe: the automap screen of Strahd's Possession, drawn from your game data after revenloft-re
// (src/game/ui/automap.c). Cell classes, tile choice, objects, frame, legend, buttons, title and notes are copied from
// there; the drawing uses the fork's building blocks (ScreenArt, IndexedCanvas, OriginalRandom, StrahdAppIcon.Png).
// Coordinates: revenloft-re writes gfx_draw_res(picture, x, y) with x = row (0..399) and y = column (0..319); the fork
// draws Draw(picture, column, row). So here always Draw(picture, y, x).
// A template: copy it for a new screen, keep start, palette and Save, replace the drawing and Main's list of shots.
// Usage: dotnet run --no-build --project tools/picture_probe/automap -- [OUT [PATH [LEVEL [COL ROW [FACING]]]]]
//   OUT     output folder (default: a folder in the system's temp folder; "-" for the default)
//   PATH    cells to explore on the start level, "col,row,facing;col,row,facing;..." (default or "-": turn round on 4,4)
//   LEVEL   the other level shown (default 0); COL ROW: the cell to enter it near (default 22 22); FACING after entering
// The pictures hold game graphics: keep them out of the repository.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests;

static class P
{
    static readonly GameProfile Strahd = StrahdsPossession.Profile;
    static string Out;
    static byte[] RawColors;
    static readonly StringBuilder Log = new StringBuilder();

    // ------------------------------------------------------------------ start

    // The body of the test project's TestWorld.RunClicking (internal there): waits answered with Advance(10, null),
    // the mouse button toggled so that pages waiting for a click go on.
    static void RunClicking(GameState g, IEnumerable<Request> sequence)
    {
        var runner = new SequenceRunner(sequence);
        int waits = 0;
        for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(10, null))
        {
            if (++waits > 4000) throw new Exception("never ends");
            g.Input.Buttons = waits % 2;
        }
        g.Input.Buttons = 0;
    }

    // The quick start as in InventoryScreenTests: the game files and SAVE01 found through data-path.txt (GameData).
    static GameState Start()
    {
        var levels = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
        var g = GameWorld.Create(Strahd, levels, name => File.ReadAllBytes(GameData.Require(Strahd.Key, name)));
        var save = SaveGame.Open(GameData.RequireSave(Strahd.Key), Strahd.Saves);
        RunClicking(g, GameWorld.Start(g, save));
        g.PendingStoryEvent = 0;
        return g;
    }

    // ------------------------------------------------------------------ palette, png

    static byte[] PaletteRgb(int idx)
    {
        var rgb = new byte[768];
        for (int i = 0; i < 768; i++) rgb[i] = (byte)((RawColors[1 + idx * 768 + i] & 63) * 255 / 63);
        return rgb;
    }

    // An indexed canvas as PNG, each game pixel sx wide and sy tall; see-through pixels as a grey checker board.
    static void Save(string name, IndexedCanvas c, byte[] pal, int sx, int sy, ScreenBox? crop = null)
    {
        var b = crop ?? new ScreenBox(0, 0, c.Width, c.Height);
        int w = b.W * sx, h = b.H * sy;
        var rgba = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int gx = b.X + x / sx, gy = b.Y + y / sy, k = c.Px[gy * c.Width + gx], d = (y * w + x) * 4;
                if (k < 0)
                {
                    byte v = (byte)((((x / 6) + (y / 6)) & 1) == 0 ? 0xb8 : 0xd0);
                    rgba[d] = v; rgba[d + 1] = v; rgba[d + 2] = v;
                }
                else { rgba[d] = pal[k * 3]; rgba[d + 1] = pal[k * 3 + 1]; rgba[d + 2] = pal[k * 3 + 2]; }
                rgba[d + 3] = 255;
            }
        File.WriteAllBytes(Path.Combine(Out, name), StrahdAppIcon.Png(rgba, w, h));
        Log.AppendLine($"{name}: {w}x{h}");
    }

    // ------------------------------------------------------------------ the automap (revenloft-re src/game/ui/automap.c)

    const int None = 0xff, WallLimit = 0x20, Wall = 1, Door = 2, DoorNoObject = 3, Door8000 = 4, Marked = 5;
    static readonly int[] WallTiles = { 6, 15, 14, 5, 12, 4, 0, 10, 13, 1, 3, 9, 2, 7, 8, 11 };   // amtables.c:13
    static readonly int[] LegendTiles = { 6, 0x22, 0x2a, 0x2f, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35, 0x36, 0x37, 0x38 };   // automap_data.c:35

    sealed class Note { public int X, Y; public string Text; }

    sealed class AutomapView
    {
        public GameState G;          // the live game (party, palette, HUD base, generator)
        public LevelState Shown;     // the level drawn
        public bool Live;            // g_automap_live
        public int W, H;
        public byte[] Cells;
        public int OriginCol, OriginRow;
        public bool ShowNotes;
        public List<Note> Notes = new List<Note>();
        public string Title;
        public byte LiveSky;         // sky of the live level (the frame's legend reads it)
        public uint Seed;            // floor strip and border seed
        public bool FixB031FloorItems = true;
    }

    static Picture Hud(GameState g, int plus, int index) => g.Art.Sprite(0, g.Art.HudBase + plus, index);
    // gfx_draw_res(index, x(row), y(col), hud + plus)
    static void Res(IndexedCanvas c, GameState g, int index, int row, int col, int plus, ScreenBox clip = default)
        => c.Draw(Hud(g, plus, index), col, row, clip: clip);

    static bool IsFloor(int b) => b == '/' || b == '.';

    // automap_build_cells (:422-466)
    static byte[] BuildCells(Level lv, CellObjects objects, Func<int, bool> seen, int partyCol, int partyRow)
    {
        int W = lv.Width, H = lv.Height;
        var cls = new byte[W * H];
        var tex0 = lv.Header.TextureTables[0];
        byte floor = (byte)(lv.Header.Sky == 0xff ? '/' : '.');
        bool OpenFloor(int i) => seen(i) && lv.Cells[i].WallType == 0;
        for (int col = 0; col < W; col++)
            for (int row = 0; row < H; row++)
            {
                int index = W * row + col, cb = None;
                var cell = lv.Cells[index];
                int wall = cell.WallType;
                if (row == partyRow && col == partyCol) cb = floor;
                else if (seen(index))
                {
                    if (wall != 0 && tex0[wall] != 0x93)
                    {
                        if (cell.Illusion) cb = Marked;
                        else if (cell.DoorLeaf)
                        {
                            if (objects.Find(col, row) == null) cb = DoorNoObject;
                            else if (objects.DoorState(col, row) == 0x8000) cb = Door8000;
                            else cb = Door;
                        }
                        else cb = Wall;
                    }
                    else cb = floor;
                }
                else if (wall != 0)
                {
                    if (tex0[wall] == 0x93) cb = floor;
                    else
                    {
                        if (col > 0)
                        {
                            if (row > 0 && OpenFloor(index - 1 - W)) cb = Wall;
                            if (OpenFloor(index - 1)) cb = Wall;
                            if (row < H - 1 && OpenFloor(W + index - 1)) cb = Wall;
                        }
                        if (row > 0 && OpenFloor(index - W)) cb = Wall;
                        if (row < H - 1 && OpenFloor(W + index)) cb = Wall;
                        if (col < W - 1)
                        {
                            if (row > 0 && OpenFloor(index + 1 - W)) cb = Wall;
                            if (OpenFloor(index + 1)) cb = Wall;
                            if (row < H - 1 && OpenFloor(W + index + 1)) cb = Wall;
                        }
                    }
                }
                cls[index] = (byte)cb;
            }
        return cls;
    }

    // automap_pick_wall_tile (:161-207)
    static int PickWallTile(AutomapView v, int i, int col, int row)
    {
        var c = v.Cells; int W = v.W, wallMask = 0, openMask = 0;
        if (col != 0) { if (c[i - 1] < WallLimit) wallMask = 1; if (IsFloor(c[i - 1])) openMask++; }
        if (col < v.W - 1) { if (c[i + 1] < WallLimit) wallMask += 8; if (IsFloor(c[i + 1])) openMask += 8; }
        if (row != 0) { if (c[i - W] < WallLimit) wallMask += 2; if (IsFloor(c[i - W])) openMask += 2; }
        if (row < v.H - 1) { if (c[i + W] < WallLimit) wallMask += 4; if (IsFloor(c[i + W])) openMask += 4; }
        int cls = c[i];
        if (cls == Wall) return WallTiles[wallMask];
        if (cls == Door) { if (wallMask == 6) wallMask = 0x29; if (wallMask != 9) return wallMask; return 0x2b; }
        if (cls == DoorNoObject)
        {
            if (openMask == 1) return 0x21;
            if (openMask == 2) return 0x23;
            if (openMask == 4) return 0x22;
            if (openMask == 8) return 0x20;
            if ((openMask & 9) != 0) return 0x20;
            if ((openMask & 6) != 0) return 0x22;
            return wallMask;
        }
        if (cls == Door8000) { if (wallMask == 6) wallMask = 0x28; if (wallMask != 9) return wallMask; return 0x2a; }
        if (cls != Marked) return wallMask;
        if ((openMask & 6) == 6) return 0x33;
        if ((openMask & 9) == 9) return 0x33;
        return WallTiles[wallMask];
    }

    public static readonly Dictionary<int, int> TileCount = new Dictionary<int, int>();

    // automap_draw_cell (:216-230); the colour swap 0xb1/0xb5 is read by no drawer and left out
    static void DrawCell(IndexedCanvas c, AutomapView v, int col, int row, int sx, int sy)
    {
        int i = col + v.W * row, tile = v.Cells[i];
        if (tile == None) return;
        if (tile < WallLimit) tile = PickWallTile(v, i, col, row);
        TileCount[tile] = TileCount.GetValueOrDefault(tile) + 1;
        Res(c, v.G, tile, sx, sy, 0x34);
    }

    static int Cell(int pos) => pos >> 16;
    static int Frac(int pos) => pos & 0xffff;

    public static readonly Dictionary<string, int> Symbols = new Dictionary<string, int>();
    static void Sym(IndexedCanvas c, AutomapView v, int icon, int x, int y, string what)
    {
        Symbols[what] = Symbols.GetValueOrDefault(what) + 1;
        Res(c, v.G, icon, x, y, 0x34);
    }

    static bool IsAlly(GameState g, int type) => StrahdSprites.IsTalkTarget(g, type) || StrahdSprites.IsBystander(type);

    // automap_draw_cell_objects (:264-300)
    static void DrawCellObjects(IndexedCanvas c, AutomapView v, int col, int row, int sx, int sy)
    {
        var g = v.G; var here = g.Here;
        if (v.Cells[col + v.W * row] != None)
        {
            var fx = v.Shown.Fixtures;
            for (int k = 0; k < fx.Count; k++)
            {
                var f = fx[k];
                if (Cell(f.Col) != col || Cell(f.Row) != row) continue;
                int icon; string what;
                if (f.Type >= 0x3c && f.Type <= 0x43) { icon = 0x35; what = "tree 0x35"; }
                else if (k < here.Fixtures.Count && here.Fixtures[k].Type == 0xad) { icon = 0x31; what = "teleporter 0x31"; }   // B031: the live table
                else { icon = 0x38; what = "furniture 0x38"; }
                Sym(c, v, icon, sx - 1 + Frac(f.Col) / 0x2000, Frac(f.Row) / 0x3333 + sy, what);
            }
            if (v.Live)
                for (int k = 0; k < here.FloorItems.Count; k++)
                {
                    var it = here.FloorItems[k];
                    if (Cell(it.Col) != col || Cell(it.Row) != row) continue;
                    var pos = !v.FixB031FloorItems && k < here.Monsters.Count ? here.Monsters[k] : it;   // B031: the monster table
                    Sym(c, v, 0x32, sx - 1 + Frac(pos.Col) / 0x2000, Frac(pos.Row) / 0x3333 + sy, "item 0x32");
                }
            if (v.Live)
                foreach (var f in here.Fixtures)
                    if (f.Type == 0x54 && Cell(f.Col) == col && Cell(f.Row) == row)
                        Sym(c, v, 0x30, sx - 1 + Frac(f.Col) / 0x2000, Frac(f.Row) / 0x3333 + sy, "trapdoor 0x30");
            foreach (var m in here.Monsters)   // automap_find_ally_at reads the live table, also for another level
                if (!m.Absent && IsAlly(g, m.Type) && Cell(m.Col) == col && Cell(m.Row) == row)
                    Sym(c, v, 0x37, sx - 1 + Frac(m.Col) / 0x2000, Frac(m.Row) / 0x3333 + sy, "ally 0x37");
        }
        if (v.Live)
        {
            int pc = Cell(g.PartyX), pr = Cell(g.PartyY);
            foreach (var m in here.Monsters)
            {
                if (m.Absent) continue;
                if (!g.TypeNumbered(m.Type).Hostile || Cell(m.Col) != col || Cell(m.Row) != row) continue;
                bool show;
                if (g.DetectEnemies != 0) show = true;
                else if (g.DetectUndead != 0) show = g.TypeNumbered(m.Type).IsUndead;
                else show = here.Data.Cells[m.Cell].InView && Math.Abs(Cell(m.Col) - pc) <= 10 && Math.Abs(Cell(m.Row) - pr) <= 10;
                if (show) Sym(c, v, 0x36, sx - 1 + Frac(m.Col) / 0x2000, Frac(m.Row) / 0x3333 + sy, "enemy 0x36");
            }
            if (pc == col && pr == row) DrawFacingMarker(c, v, sx + Frac(g.PartyX) / 0x2000, Frac(g.PartyY) / 0x3333 + sy);
        }
    }

    // automap_draw_facing_marker (:237-246); x = row, y = column
    static void DrawFacingMarker(IndexedCanvas c, AutomapView v, int x, int y)
    {
        var g = v.G;
        Sym(c, v, 0x34, x - 2, y, "party 0x34");
        PartyMotion.StepVector(g, 0x10000, g.Facing, out int dx, out int dy);
        int px = x << 16, py = y << 16;
        for (int k = 0; k < 8; k++) { px += dx; py += dy; }
        int ex = px >> 16, ey = py >> 16;
        if (ex >= 0 && ey >= 0 && ex <= 0x18f) Line(c, x, y, ex, ey, 0xff);
        Log.AppendLine($"  facing marker at row {x}, column {y}, facing {g.Facing}, line to row {ex}, column {ey}");
    }

    // gfx_line(row0, col0, row1, col1, colour): a plain Bresenham line (the original's line routine not compared)
    static void Line(IndexedCanvas c, int r0, int c0, int r1, int c1, byte colour)
    {
        int dc = Math.Abs(c1 - c0), dr = -Math.Abs(r1 - r0), sc = c0 < c1 ? 1 : -1, sr = r0 < r1 ? 1 : -1, err = dc + dr;
        while (true)
        {
            if (c0 >= 0 && c0 < c.Width && r0 >= 0 && r0 < c.Height) c.Px[r0 * c.Width + c0] = colour;
            if (c0 == c1 && r0 == r1) break;
            int e2 = 2 * err;
            if (e2 >= dr) { err += dr; c0 += sc; }
            if (e2 <= dc) { err += dc; r0 += sr; }
        }
    }

    static readonly ScreenBox Window = new ScreenBox(4, 6, 236, 388);   // gfx_set_clip(6, 4, 0x189, 0xef): rows 6..393, columns 4..239

    // automap_draw_backdrop (:316-326)
    static void DrawBackdrop(IndexedCanvas c, AutomapView v)
    {
        var bg = Picture.Of(v.G.Art.Sheet(0, v.G.Art.HudBase + 0x3e), 0);
        for (int k = 0; k < 3; k++)
        {
            c.Draw(bg, k * 0x60, 0, clip: Window);
            c.Draw(bg, k * 0x60, 0xc8, clip: Window);
        }
    }

    // automap_draw_notes (:333-371)
    static void DrawNotes(IndexedCanvas c, AutomapView v)
    {
        var font = v.G.Art.Font(1);
        int left = v.OriginCol * 8, top = v.OriginRow * 5, right = left + 0x184, bottom = top + 0xec;
        foreach (var q in v.Notes)
        {
            int x = q.X, columnX = x, y = q.Y, columnTop = y;
            int textHeight = font.Measure(q.Text);
            if (x >= left && x <= right && ((top <= y && bottom >= y) || (y + textHeight >= top && y + textHeight <= bottom)))
            {
                y -= top; x -= left; columnX -= left; columnTop -= top;
                foreach (char ch in q.Text)
                {
                    if (ch == '\r') { columnX += 12; y = columnTop; x = columnX; }
                    else { c.Draw(Picture.Of(font.Sheet, ch, font.Res, font.Entry), y, x, clip: Window); y += font.Advance(ch); }
                }
            }
        }
    }

    // automap_draw_overlay_frame (:302-312)
    static void DrawOverlayFrame(IndexedCanvas c, GameState g)
    {
        Res(c, g, 0, 0, 0x67, 0x3c);
        Res(c, g, 1, 0x170, 0x67, 0x3c);
        Res(c, g, 0, 0xa4, 0, 0x3d);
        Res(c, g, 1, 0xa4, 0xe4, 0x3d);
        Res(c, g, 0, 8, 0x75, 0x36);
        Res(c, g, 1, 0x17a, 0x75, 0x36);
        Res(c, g, 2, 0xc0, 4, 0x36);
        Res(c, g, 3, 0xc0, 0xe9, 0x36);
    }

    // automap_redraw_window (:378-402) with the title
    static void RedrawWindow(IndexedCanvas c, AutomapView v)
    {
        int col0 = v.OriginCol, row0 = v.OriginRow, cols = 0x30, rows = 0x2f;
        DrawBackdrop(c, v);
        for (int col = col0; col < col0 + cols; col++)
        {
            if (col < 0 || col >= v.W) continue;
            for (int row = row0; row < row0 + rows; row++)
            {
                if (row < 0 || row >= v.H) continue;
                DrawCell(c, v, col, row, (col - col0) * 8 + 6, (row - row0) * 5 + 4);
            }
        }
        for (int col = col0; col < col0 + cols; col++)
        {
            if (col < 0 || col >= v.W) continue;
            for (int row = row0; row < row0 + rows; row++)
            {
                if (row < 0 || row >= v.H) continue;
                DrawCellObjects(c, v, col, row, (col - col0) * 8 + 6, (row - row0) * 5 + 4);
            }
        }
        if (v.ShowNotes) DrawNotes(c, v);
        var font = v.G.Art.Font(1);
        c.Text(font, v.Title, 4 + ((0xec - font.Measure(v.Title)) >> 1), 0x26);   // text_draw_centred(0x26, 4, 0xec, title, 1)
        DrawOverlayFrame(c, v.G);
    }

    // automap_draw_screen_frame (:479-523); the two seeds from the clock are one chosen seed here
    static void DrawScreenFrame(IndexedCanvas c, AutomapView v)
    {
        var g = v.G;
        var bg = Picture.Of(g.Art.Sheet(0, g.Art.HudBase + 0x3e), 0);
        for (int y = 0; y != 0x120; y += 0x60) { c.Draw(bg, y, 0); c.Draw(bg, y, 0xc8); }
        var rng = new OriginalRandom(v.Seed);
        for (int y = 0xf0; y < 0x140; y += 8)
            for (int x = 0; x < 0x190; x += 0x10) Res(c, g, (int)(((uint)rng.Next() * 4) >> 15), x, y, 0x35);
        var font = g.Art.Font(1);
        for (int k = 0, x = 0x1a, id = 0xe2; k < 13; k++, id++)
        {
            if (k == 9 && v.LiveSky != 0xff) continue;
            Res(c, g, LegendTiles[k], x, 0xf6, 0x34);
            c.Text(font, g.Art.Text(id), 0xff, x);
            x += 10;
        }
        rng = new OriginalRandom(v.Seed);
        for (int y = 8; y < 0x138; y += 8)
        {
            Res(c, g, (int)(((uint)rng.Next() * 2) >> 15) + 9, 0, y, 0x35);
            Res(c, g, (int)(((uint)rng.Next() * 2) >> 15) + 5, 0x180, y, 0x35);
        }
        for (int x = 0x10; x < 0x180; x += 0x10)
        {
            Res(c, g, (int)(((uint)rng.Next() * 2) >> 15) + 0xc, x, 0, 0x35);
            Res(c, g, (int)(((uint)rng.Next() * 2) >> 15) + 0x12, x, 0xf0, 0x35);
            Res(c, g, (int)(((uint)rng.Next() * 2) >> 15) + 0xe, x, 0x138, 0x35);
        }
        Res(c, g, 8, 0, 0, 0x35);
        Res(c, g, 0xb, 0, 0x138, 0x35);
        Res(c, g, 4, 0x180, 0, 0x35);
        Res(c, g, 7, 0x180, 0x138, 0x35);
        Res(c, g, 0x10, 0, 0xf0, 0x35);
        Res(c, g, 0x11, 0x180, 0xf0, 0x35);
        Res(c, g, 0, 0x11d, 0xf0, 0x37);
        Res(c, g, 1, 0x11d, 0x130, 0x37);
        Res(c, g, v.ShowNotes ? 1 : 0, 0x11a, 0x100, 0x38);
        for (int k = 2, x = 0x136; k != 8; k += 2, x += 0x1c) Res(c, g, k, x, 0x100, 0x38);
        Res(c, g, 0, 3, 0xf3, 0x39);
        Res(c, g, 0, 0xae, 0x120, 0x3a);
        Res(c, g, 0, 0xa8, 0xf8, 0x3b);
        Res(c, g, 0, 0xf3, 0xf5, 0x3f);
    }

    static IndexedCanvas Screen(AutomapView v)
    {
        TileCount.Clear(); Symbols.Clear();
        var c = new IndexedCanvas(320, 400);
        DrawScreenFrame(c, v);
        RedrawWindow(c, v);
        Log.AppendLine("  tiles: " + string.Join(" ", TileCount.OrderBy(k => k.Key).Select(k => $"{k.Key:x2}x{k.Value}")));
        Log.AppendLine("  symbols: " + string.Join(", ", Symbols.OrderBy(k => k.Key).Select(k => $"{k.Key} x{k.Value}")));
        Log.AppendLine("  classes: " + string.Join(" ", v.Cells.GroupBy(b => b).OrderBy(gr => gr.Key).Select(gr => $"{(gr.Key == None ? "ff" : IsFloor(gr.Key) ? ((char)gr.Key).ToString() : gr.Key.ToString())}x{gr.Count()}")));
        int clear = c.Px.Count(p => p < 0);
        Log.AppendLine($"  undrawn pixels: {clear}");
        return c;
    }

    static AutomapView LiveView(GameState g, bool showNotes, uint seed)
    {
        var lv = g.Here.Data;
        int pc = Cell(g.PartyX), pr = Cell(g.PartyY);
        var v = new AutomapView
        {
            G = g, Shown = g.Here, Live = true, W = lv.Width, H = lv.Height, ShowNotes = showNotes,
            OriginCol = Math.Max(-0x28, pc - 0x18), OriginRow = Math.Max(-0x28, pr - 0x18),
            Title = g.Art.Text(0x26d + g.Level), LiveSky = lv.Header.Sky, Seed = seed,
        };
        v.Cells = BuildCells(lv, g.Here.Objects, i => lv.Cells[i].Seen, pc, pr);
        return v;
    }

    // The level as text: one line per map column x, one character per map row y.
    static string Ascii(Level lv, int pc, int pr)
    {
        var sb = new StringBuilder();
        var tex0 = lv.Header.TextureTables[0];
        for (int col = 0; col < lv.Width; col++)
        {
            for (int row = 0; row < lv.Height; row++)
            {
                var cl = lv.Cells[row * lv.Width + col];
                char ch = cl.WallType == 0 ? (cl.Seen ? '.' : ',') : (tex0[cl.WallType] == 0x93 ? (cl.Seen ? 't' : 'T') : '#');
                if (col == pc && row == pr) ch = '@';
                sb.Append(ch);
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    // ------------------------------------------------------------------ main

    static void Main(string[] args)
    {
        Out = args.Length > 0 && args[0] != "-" ? args[0] : Path.Combine(Path.GetTempPath(), "dreamforge-picture-probe", "automap");
        Directory.CreateDirectory(Out);
        RawColors = File.ReadAllBytes(GameData.Require(Strahd.Key, "COLORS"));
        var g = Start();
        var lv = g.Here.Data;
        int pc = Cell(g.PartyX), pr = Cell(g.PartyY);
        var pal = PaletteRgb(g.PaletteSet);
        uint seed = (ushort)g.Clock.Ticks;
        if (seed == 0) seed = (ushort)g.Clock.BootTicks;
        Log.AppendLine($"quick start: level {g.Level} ({g.Art.Text(0x26d + g.Level)}) {lv.Width}x{lv.Height}, party ({pc},{pr}) frac ({Frac(g.PartyX):x},{Frac(g.PartyY):x}), facing {g.Facing}, step movement {g.StepMovement}, palette set {g.PaletteSet}, HUD {g.Art.HudBase}, sky {lv.Header.Sky:x}, seed {seed}, detect enemies/undead {g.DetectEnemies}/{g.DetectUndead}");
        Log.AppendLine($"seen {lv.Cells.Count(c => c.Seen)}, in view {lv.Cells.Count(c => c.InView)}, open {lv.Cells.Count(c => c.WallType == 0)}");
        Log.AppendLine("monsters: " + string.Join("; ", g.Here.Monsters.Select(m => $"type {m.Type:x} cell ({Cell(m.Col)},{Cell(m.Row)}) absent {m.Absent} hostile {g.TypeNumbered(m.Type).Hostile} in view {lv.Cells[m.Cell].InView}")));
        Log.AppendLine("map (line = map column x, character = map row y; . seen open, , unseen open, # wall, t/T wall of texture 0x93 seen/unseen):");
        Log.Append(Ascii(lv, pc, pr));

        // 1 start, notes off
        Log.AppendLine("== start, notes off");
        var d1 = LiveView(g, false, seed);
        Log.AppendLine($"  origin ({d1.OriginCol},{d1.OriginRow})");
        var c1 = Screen(d1);
        Save("map-start.png", c1, pal, 5, 3);
        Save("map-start-1to1.png", c1, pal, 1, 1);
        Save("detail-legend.png", c1, pal, 10, 6, new ScreenBox(240, 0, 80, 160));
        Save("detail-buttons.png", c1, pal, 10, 6, new ScreenBox(240, 160, 80, 240));
        Save("detail-map-start.png", c1, pal, 10, 6, new ScreenBox(96, 150, 100, 250));

        // 2 note: notes on, a sample note of two lines near the party
        Log.AppendLine("== note");
        var d3 = LiveView(g, true, seed);
        int noteRow = 6 + (pc - d3.OriginCol) * 8 + 30, noteCol = 4 + (pr - d3.OriginRow) * 5 + 14;   // window position
        d3.Notes.Add(new Note { X = noteRow + d3.OriginCol * 8, Y = noteCol + d3.OriginRow * 5, Text = "GATE TO\rTHE WOOD" });
        Log.AppendLine($"  note at window row {noteRow}, window column {noteCol} (map pixel x {d3.Notes[0].X}, y {d3.Notes[0].Y})");
        var c3 = Screen(d3);
        Save("map-note.png", c3, pal, 5, 3);
        Save("detail-note.png", c3, pal, 10, 6, new ScreenBox(96, 150, 100, 250));

        // 3 the start level with detect enemies
        Log.AppendLine("== start, detect enemies");
        int savedDetect = g.DetectEnemies;
        g.DetectEnemies = 1;
        var c5 = Screen(LiveView(g, false, seed));
        Save("map-enemies-start.png", c5, pal, 5, 3);
        g.DetectEnemies = savedDetect;

        // 4 exploring without clicks: the party set on the cells of PATH (or turned round on 4,4), a ray cast at each
        Log.AppendLine("== exploring");
        int startFacing = g.Facing, sx0 = g.PartyX, sy0 = g.PartyY;
        var path = ExplorePath(args.Length > 1 && args[1] != "-" ? args[1] : "");
        foreach (var (col, row, facing) in path)
        {
            g.PartyX = col << 16 | 0x8000; g.PartyY = row << 16 | 0x8000; g.SetFacing(facing);
            RayCast.Cast(g); RayCast.ApplyViewCells(g);
            Log.AppendLine($"  ({col},{row}) facing {g.Facing}: seen {lv.Cells.Count(c => c.Seen)}");
        }
        Log.Append(Ascii(lv, Cell(g.PartyX), Cell(g.PartyY)));
        var c2 = Screen(LiveView(g, false, seed));
        Save("map-explored.png", c2, pal, 5, 3);
        Save("detail-map-explored.png", c2, pal, 10, 6, new ScreenBox(96, 150, 100, 250));

        // 5 all cells seen (not a game state)
        Log.AppendLine("== all cells seen (start level)");
        var dAll = LiveView(g, false, seed);
        dAll.Cells = BuildCells(lv, g.Here.Objects, i => true, Cell(g.PartyX), Cell(g.PartyY));
        var cAll = Screen(dAll);
        Save("map-start-all-seen.png", cAll, pal, 5, 3);

        // level survey, to pick the other level
        var levels = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
        for (int n = 0; n < levels.Count; n++)
        {
            var l = levels.ReadLevel(n, Strahd.Levels);
            var t0 = l.Header.TextureTables[0];
            int marked = 0, doors = 0, walls93 = 0;
            foreach (var cl in l.Cells) { if (cl.WallType == 0) continue; if (t0[cl.WallType] == 0x93) walls93++; else if (cl.Illusion) marked++; else if (cl.DoorLeaf) doors++; }
            var ft = l.ObjectSpawns.GroupBy(s => s.Type >= 0x3c && s.Type <= 0x43 ? "tree" : s.Type == 0xad ? "teleporter" : s.Type == 0x54 ? "trapdoor" : "furniture").Select(gr => gr.Key + gr.Count());
            Log.AppendLine($"L{n:x2} {l.Width}x{l.Height} sky {l.Header.Sky:x} illusion {marked} door {doors} 0x93 {walls93} fixtures {string.Join(",", ft)} '{g.Art.Text(0x26d + n)}'");
        }

        int other = args.Length > 2 ? int.Parse(args[2]) : 0;
        // 6 another level viewed from the start level; a second game enters it to have its fixture table, all cells seen
        Log.AppendLine($"== other level {other}");
        var g2 = Start();
        int ac = args.Length > 3 ? int.Parse(args[3]) : 22, ar = args.Length > 4 ? int.Parse(args[4]) : 22;
        {
            // the open cell with eight open neighbours nearest to (ac, ar)
            var ol = levels.ReadLevel(other, Strahd.Levels);
            int best = -1, bd = int.MaxValue;
            for (int i = 0; i < ol.Cells.Length; i++)
            {
                int cx = i % ol.Width, cy = i / ol.Width;
                if (ol.Cells[i].WallType != 0 || cx == 0 || cy == 0 || cx == ol.Width - 1 || cy == ol.Height - 1) continue;
                int open = 0;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) if (ol.Cells[i + dy * ol.Width + dx].WallType == 0) open++;
                if (open < 9) continue;
                int d = (cx - ac) * (cx - ac) + (cy - ar) * (cy - ar);
                if (d < bd) { bd = d; best = i; }
            }
            ac = best % ol.Width; ar = best / ol.Width;
        }
        g2.PartyX = ac << 16 | 0x8000; g2.PartyY = ar << 16 | 0x8000;
        RunClicking(g2, g2.EnterLevel(other));
        if (args.Length > 5) g2.SetFacing(int.Parse(args[5]));
        var olv = g2.Here.Data;
        Log.AppendLine($"  second game: level {g2.Level}, {olv.Width}x{olv.Height}, palette set {g2.PaletteSet}, party ({Cell(g2.PartyX)},{Cell(g2.PartyY)}), monsters {g2.Here.Monsters.Count}, present hostile {g2.Here.Monsters.Count(m => !m.Absent && g2.TypeNumbered(m.Type).Hostile)}, allies {g2.Here.Monsters.Count(m => !m.Absent && IsAlly(g2, m.Type))}, items {g2.Here.FloorItems.Count}, fixtures {g2.Here.Fixtures.Count}");
        var d7 = new AutomapView
        {
            G = g, Shown = g2.Here, Live = false, W = olv.Width, H = olv.Height, ShowNotes = false, OriginCol = -4, OriginRow = -4,
            Title = g.Art.Text(0x26d + other), LiveSky = lv.Header.Sky, Seed = seed,
        };
        d7.Cells = BuildCells(olv, g2.Here.Objects, i => true, -1, -1);
        var c7 = Screen(d7);
        Save("map-other-level-all-seen.png", c7, pal, 5, 3);

        // 7 live on the other level (the second game set there): detect enemies, the cells of one ray cast seen
        Log.AppendLine($"== level {other} live, detect enemies");
        RayCast.Cast(g2); RayCast.ApplyViewCells(g2);
        g2.DetectEnemies = 1;
        Log.AppendLine($"  seen {olv.Cells.Count(c => c.Seen)}, party ({Cell(g2.PartyX)},{Cell(g2.PartyY)}) facing {g2.Facing}");
        Log.Append(Ascii(olv, Cell(g2.PartyX), Cell(g2.PartyY)));
        var c8 = Screen(LiveView(g2, false, seed));
        Save("map-enemies-other-level.png", c8, PaletteRgb(g2.PaletteSet), 5, 3);
        g2.DetectEnemies = 0;
        Log.AppendLine($"== the same place without detect enemies");
        var c8b = Screen(LiveView(g2, false, seed));
        Save("map-no-enemies-other-level.png", c8b, PaletteRgb(g2.PaletteSet), 5, 3);

        // 8 the picture sheets RES0 HUD+0x34..0x3f
        Sheets(g, pal);

        File.WriteAllText(Path.Combine(Out, "run.txt"), Log.ToString());
        Console.Write(Log.ToString());
        Console.WriteLine($"written to {Out}");
    }

    // "col,row,facing;col,row,facing;..." or empty: turn round on cell 4,4
    static List<(int, int, int)> ExplorePath(string spec)
    {
        var l = new List<(int, int, int)>();
        if (spec == "") { foreach (int f in new[] { 0, 90, 180, 270 }) l.Add((4, 4, f)); return l; }
        foreach (var part in spec.Split(';'))
        {
            var p = part.Split(',').Select(int.Parse).ToArray();
            l.Add((p[0], p[1], p[2]));
        }
        return l;
    }

    // ------------------------------------------------------------------ sheets

    static int Nearest(byte[] pal, int r, int g, int b)
    {
        int best = 0, bd = int.MaxValue;
        for (int i = 0; i < 256; i++)
        {
            int d = (pal[i * 3] - r) * (pal[i * 3] - r) + (pal[i * 3 + 1] - g) * (pal[i * 3 + 1] - g) + (pal[i * 3 + 2] - b) * (pal[i * 3 + 2] - b);
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }

    // The automap's picture sheets RES0 HUD+0x34..0x3f, each picture labelled with its index, and their colours in the log.
    static void Sheets(GameState g, byte[] pal)
    {
        var font = g.Art.Font(1);
        byte white = (byte)Nearest(pal, 255, 255, 255), black = (byte)Nearest(pal, 0, 0, 0), grey = (byte)Nearest(pal, 96, 96, 110);
        Log.AppendLine($"== sheets RES0 {g.Art.HudBase + 0x34}..{g.Art.HudBase + 0x3f} (white {white}, black {black})");
        for (int plus = 0x34; plus <= 0x3f; plus++)
        {
            int entry = g.Art.HudBase + plus;
            var s = g.Art.Sheet(0, entry);
            bool large = s.Height == 1 && s.Count > 1;
            int n = large ? 1 : s.Count, w = large ? s.Width : s.Width, h = large ? s.Count : s.Height;
            // colours
            var used = new HashSet<int>();
            for (int i = 0; i < s.Pixels.Length; i++) if (s.Transparent == SpriteSheet.NoTransparency || s.Pixels[i] != s.Transparent) used.Add(s.Pixels[i]);
            int transparentPx = s.Transparent == SpriteSheet.NoTransparency ? 0 : s.Pixels.Count(p => p == s.Transparent);
            Log.AppendLine($"RES0 {entry} (HUD+0x{plus:x2}): {s.Count} pictures {s.Width}x{s.Height}{(large ? " (one large picture " + s.Width + "x" + s.Count + ")" : "")}, see-through {(s.Transparent == SpriteSheet.NoTransparency ? "none" : "index " + s.Transparent)}, see-through pixels {transparentPx} of {s.Pixels.Length}, colours {used.Count}: {string.Join(",", used.OrderBy(x => x).Select(x => x.ToString("x2")))}; b1/b5: {used.Contains(0xb1)}/{used.Contains(0xb5)}; 246..253: {string.Join(",", used.Where(x => x >= 246 && x <= 253).OrderBy(x => x))}");
            if (!large) Log.AppendLine("  opaque pixels per picture: " + string.Join(" ", Enumerable.Range(0, s.Count).Select(k => $"{k:x2}:{Enumerable.Range(0, s.Width * s.Height).Count(i => s.Pixels[k * s.Width * s.Height + i] != s.Transparent)}")));
            int perRow = large ? 1 : Math.Max(1, Math.Min(n, Math.Max(1, 160 / (w + 6))));
            if (plus == 0x34) perRow = 8;
            int labelW = font.Measure(plus == 0x34 ? "3F" : "19"), labelH = font.Height + 2, cw = Math.Max(w, labelW + 2) + 6, ch = h + labelH + 6;
            int rowsN = (n + perRow - 1) / perRow;
            var c = new IndexedCanvas(perRow * cw, rowsN * ch);
            for (int k = 0; k < n; k++)
            {
                int x0 = (k % perRow) * cw, y0 = (k / perRow) * ch;
                c.Rect(x0, y0, cw - 2, labelH, grey);
                string label = plus == 0x34 ? k.ToString("X2") : k.ToString();
                c.Text(font, label, x0 + 2, y0 + 1);
                c.Draw(large ? Picture.Of(s, 0) : Picture.Of(s, k), x0 + 3, y0 + labelH + 3);
            }
            int sx = 5, sy = 3;
            while ((c.Width * sx * 2) <= 1500 && (c.Height * sy * 2) <= 2400) { sx *= 2; sy *= 2; }
            Save($"res0-{entry}.png", c, pal, sx, sy);
        }
        // the palette sets: do 246..253 differ between the sets?
        int sets = RawColors[0];
        var diff = new List<string>();
        for (int i = 0xf6; i <= 0xfd; i++)
        {
            var vals = Enumerable.Range(0, sets).Select(sn => $"{RawColors[1 + sn * 768 + i * 3]:x2}{RawColors[1 + sn * 768 + i * 3 + 1]:x2}{RawColors[1 + sn * 768 + i * 3 + 2]:x2}").ToArray();
            diff.Add($"{i}: {vals.Distinct().Count()} different over {sets} sets");
        }
        Log.AppendLine("colours 246..253 per palette set: " + string.Join("; ", diff));
        Log.AppendLine($"colour 0xff in set {g.PaletteSet}: {pal[0xff * 3]},{pal[0xff * 3 + 1]},{pal[0xff * 3 + 2]}; 0xb1: {pal[0xb1 * 3]},{pal[0xb1 * 3 + 1]},{pal[0xb1 * 3 + 2]}; 0xb5: {pal[0xb5 * 3]},{pal[0xb5 * 3 + 1]},{pal[0xb5 * 3 + 2]}");
    }
}
