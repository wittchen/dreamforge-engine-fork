// Picture probe: the screens of the stage "spells and rest" of Strahd's Possession, drawn from your game data.
// Base: the real quick start (GameWorld.Start) and the fork's composers (PlayScreen, InventoryScreen, MessageLine);
// over them the spell screens at the places revenloft-re names (the function names in the comments).
// A template: copy it for a new screen, keep start, palette and PNG writer, replace the drawing and Main's list of shots.
// Usage: dotnet run --no-build --project tools/picture_probe/spellbooks -- [OUT]
// OUT defaults to a folder in the system's temp folder. The pictures hold game graphics: keep them out of the repository.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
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

    // ---------------------------------------------------------------- start

    // The body of the test project's TestWorld.RunClicking (internal there): waits answered with Advance(10, null),
    // the mouse button toggled so that pages waiting for a click go on.
    static int RunClicking(GameState g, IEnumerable<Request> sequence)
    {
        var runner = new SequenceRunner(sequence);
        int waits = 0;
        for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(10, null))
        {
            if (++waits > 2000) throw new Exception("never ends");
            g.Input.Buttons = waits % 2;
        }
        g.Input.Buttons = 0;
        return waits;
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

    // ---------------------------------------------------------------- palette, png

    // COLORS palette idx, 6-bit values; dim: entries 0..0xeb blended toward black by 6/8 (pal_blend_toward(pal, 0, 0xec, 6, 3, black)).
    static byte[] PaletteRgb(int idx, bool dim)
    {
        var rgb = new byte[768];
        for (int i = 0; i < 768; i++)
        {
            int v = RawColors[1 + idx * 768 + i] & 63;
            if (dim && i / 3 < 0xec) v = (v * 6) >> 3;
            rgb[i] = (byte)(v * 255 / 63);
        }
        return rgb;
    }

    static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(n =>
    {
        uint c = (uint)n;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        return c;
    }).ToArray();

    static uint Crc(byte[] b, int off, int len)
    {
        uint c = 0xFFFFFFFFu;
        for (int i = off; i < off + len; i++) c = CrcTable[(c ^ b[i]) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFFu;
    }

    static void Chunk(Stream s, string type, byte[] data)
    {
        var len = BitConverter.GetBytes(data.Length); Array.Reverse(len); s.Write(len);
        var td = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
        s.Write(td);
        var crc = BitConverter.GetBytes(Crc(td, 0, td.Length)); Array.Reverse(crc); s.Write(crc);
    }

    static void WritePng(string name, int w, int h, Func<int, int, (byte r, byte g, byte b)> pixel)
    {
        var raw = new MemoryStream();
        for (int y = 0; y < h; y++)
        {
            raw.WriteByte(0);
            for (int x = 0; x < w; x++) { var p = pixel(x, y); raw.WriteByte(p.r); raw.WriteByte(p.g); raw.WriteByte(p.b); }
        }
        var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Optimal, true)) { raw.Position = 0; raw.CopyTo(zs); }
        using var f = File.Create(Path.Combine(Out, name));
        f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var ih = new byte[13];
        void Be(int at, int v) { ih[at] = (byte)(v >> 24); ih[at + 1] = (byte)(v >> 16); ih[at + 2] = (byte)(v >> 8); ih[at + 3] = (byte)v; }
        Be(0, w); Be(4, h); ih[8] = 8; ih[9] = 2;
        Chunk(f, "IHDR", ih);
        Chunk(f, "IDAT", z.ToArray());
        Chunk(f, "IEND", Array.Empty<byte>());
        Log.AppendLine($"{name}: {w}x{h}");
    }

    // A region of an indexed screen, each pixel sx wide and sy tall. The view's see-through pixels (colour 254 of the frame
    // under nothing else) become a neutral grey: the 3D view is Unity's.
    static (byte, byte, byte) Grey = (58, 58, 64);

    static void Save(string name, Shot s, int sx = 4, int sy = 2, ScreenBox? crop = null)
    {
        var c = crop ?? new ScreenBox(0, 0, 320, 400);
        WritePng(name, c.W * sx, c.H * sy, (x, y) => s.Rgb(c.X + x / sx, c.Y + y / sy));
    }

    // ---------------------------------------------------------------- a screen shot

    sealed class Shot
    {
        public IndexedCanvas C;
        public short[] Base;
        public byte[] Pal;
        public (byte, byte, byte) Rgb(int x, int y)
        {
            int i = y * 320 + x;
            int k = C.Px[i];
            if (Base != null && k == 254 && Base[i] == 254 && x >= 32 && x < 288 && y >= 4 && y < 260) return Grey;
            if (k < 0) return (255, 0, 255);
            return (Pal[k * 3], Pal[k * 3 + 1], Pal[k * 3 + 2]);
        }
        public Shot Clone() => new Shot { C = CopyCanvas(C), Base = Base, Pal = Pal };
    }

    static IndexedCanvas CopyCanvas(IndexedCanvas c)
    {
        var n = new IndexedCanvas(c.Width, c.Height);
        Array.Copy(c.Px, n.Px, c.Px.Length);
        return n;
    }

    static Picture Spr(GameState g, int group, int entry, int index) => g.Art.Sprite(group, entry, index);
    static int Hud(GameState g) => g.Art.HudBase;
    static byte[] Tint(int row) => Strahd.Screen.Strip.HandTint(row);

    // The play screen as the fork composes it, with the compass window over it.
    static Shot PlayScreenShot(GameState g)
    {
        var l = Strahd.Screen;
        int set = g.PaletteSet;
        var c = PlayScreen.Compose(l, set, (grp, e) => g.Art.Sheet(grp, e), g.Party, t => g.ItemTypes[t]?.Icon ?? -1, Strahd.Text, g);
        if (l.Compass != null)
        {
            var band = g.Art.Sheet(0, l.Compass.Entry);
            var comp = PlayScreen.Compass(l.Compass, band, g.Facing);
            var w = l.Compass.Window;
            for (int y = 0; y < w.H; y++) for (int x = 0; x < w.W; x++) { short k = comp.Px[y * w.W + x]; if (k >= 0) c.Px[(w.Y + y) * 320 + w.X + x] = k; }
        }
        var basePx = (short[])c.Px.Clone();
        return new Shot { C = c, Base = basePx, Pal = PaletteRgb(set, false) };
    }

    // The message line (hud_msg_post, hud_msg_draw) laid over the shot.
    static void Message(GameState g, Shot s, string text)
    {
        g.Screen.Message.Fill(IndexedCanvas.Clear);
        g.PostMessage(text);
        MessageLine.Draw(g);
        var m = g.Screen.Message.Px;
        for (int i = 0; i < m.Length; i++) if (m[i] >= 0) s.C.Px[i] = m[i];
    }

    // ---------------------------------------------------------------- text helpers (text.c)

    static int Width(GameFont f, string s) { int w = 0; foreach (char ch in s) w += f.Advance(ch); return w; }
    static void TextAt(IndexedCanvas c, GameFont f, string s, int col, int row, byte[] colour = null) => c.Text(f, s, col, row, colour);
    static void TextCentred(IndexedCanvas c, GameFont f, string s, int row, int left, int span, byte[] colour = null) =>
        c.Text(f, s, left + ((span - Width(f, s)) >> 1), row, colour);
    // text_draw_clipped: stops before the first glyph that would not fit in the remaining room.
    static void TextClipped(IndexedCanvas c, GameFont f, string s, int col, int row, int room, byte[] colour = null)
    {
        if (s.Length == 0) return;
        room -= f.Advance(s[0]);
        int i = 0;
        while (i < s.Length && room > 0)
        {
            if (s[i] < GameFont.Characters) c.Draw(Picture.Of(f.Sheet, s[i], f.Res, f.Entry), col, row, remap: colour);
            col += f.Advance(s[i]);
            room -= i + 1 < s.Length ? f.Advance(s[i + 1]) : 0;
            i++;
        }
    }

    // ---------------------------------------------------------------- spells (records.h, spellpanel.c)

    const int MageCells = 0x6a, PriestCells = 0xba, LevelShownAt = 0x12f, FirstShownAt = 0x130;
    static int Memorised(Character c, int at, int lv, int k) => c.Record[at + lv * 10 + k] & 15;
    static int Left(Character c, int at, int lv, int k) => c.Record[at + lv * 10 + k] >> 4;
    static void SetCell(Character c, int at, int lv, int k, int mem, int left) => c.Record[at + lv * 10 + k] = (byte)(mem | left << 4);

    static bool WearsBodyArmour(GameState g, Character c) { int b = c.Items[16]; return b != -1 && g.ItemTypes[b]?.Kind == ItemClass.Armour; }

    // spellpanel_build_list: mage lines then priest lines per index, one per copy left.
    static List<(string name, int kind, int lv, int k)> BuildList(GameState g, Character m, int level)
    {
        var lines = new List<(string, int, int, int)>();
        bool mageAllowed = true;
        if (WearsBodyArmour(g, m) && (m.Race != 5 || (m.Items[16] != 0x10 && m.Items[16] != 0x5f))) mageAllowed = false;
        for (int k = 0; k < 10; k++)
        {
            if (mageAllowed && Memorised(m, MageCells, level, k) != 15)
                for (int copies = Left(m, MageCells, level, k); copies > 0; copies--) lines.Add((g.Art.Text(level * 10 + 0x42 + k), 0, level, k));
            if (Memorised(m, PriestCells, level, k) != 15)
                for (int copies = Left(m, PriestCells, level, k); copies > 0; copies--) lines.Add((g.Art.Text(level * 10 + 0x92 + k), 1, level, k));
        }
        return lines;
    }

    static int CasterIcon(int caster) => caster == 1 ? 1 : caster == 2 ? 0 : caster == 3 ? 2 : caster == 4 ? 3 : -1;

    // hud_draw_caster_icon: RES0 hud + 0x1f + set, picture by caster kind, at row 0x113, column col + 0x15, through tint row.
    static void DrawCasterIcon(IndexedCanvas c, GameState g, int member, int tintRow)
    {
        var m = g.Party[member];
        if ((m.Status & 0x8000) != 0) return;
        int icon = CasterIcon(m.Caster);
        if (icon < 0) return;
        int col = member % 2 * 53 + member / 2 * 211;
        c.Draw(Spr(g, 0, Hud(g) + 0x1f + g.PaletteSet, icon), col + 0x15, 0x113, remap: Tint(tintRow));
    }

    // spellpanel_draw: caster icons, the panel picture at row 0x136, column 2 or 0xd5, the level tab, six names.
    static void DrawSpellPanel(IndexedCanvas c, GameState g, int panel, int member, List<(string name, int kind, int lv, int k)> lines, bool busy)
    {
        int row = 0x136, col = panel == 0 ? 2 : 0xd5;
        var m = g.Party[member];
        int levelShown = (byte)m.Record[LevelShownAt], first = m.Record[FirstShownAt];
        DrawCasterIcon(c, g, member, 4);
        DrawCasterIcon(c, g, member ^ 1, InventoryScreen.StatusTint(g, g.Party[member ^ 1]));
        c.Draw(Spr(g, 0, Hud(g) + 0x15 + g.PaletteSet, 0), col, row);
        c.Draw(Spr(g, 0, Hud(g) + 0x1a + g.PaletteSet, levelShown), levelShown * 16 + col + 8, row + 3);
        row += 0x11;
        var font = g.Art.Font(1);
        for (int k = 0; k < 6; k++)
        {
            if (first + k == lines.Count) break;
            byte[] colour = busy ? Tint(0) : lines[first + k].kind == 0 ? Tint(3) : null;
            TextAt(c, font, lines[first + k].name, col + 10, row, colour);
            row += 0xb;
        }
    }

    // ---------------------------------------------------------------- cursor (cursor.c cursor_show)

    static void DrawCursor(IndexedCanvas c, GameState g, int x, int y, int item)
    {
        c.Draw(Spr(g, 0, Hud(g) + 0x2f, 0), x, y);
        if (item >= 0) c.Draw(Spr(g, 1, g.ItemTypes[item].Icon, 0), x, y);
    }

    // ---------------------------------------------------------------- menu.c

    static readonly string[] MenuEntries = { "rest", "pray", "memorize", "automap", "load", "save", "quit", "options" };

    // game_menu: eight entries of RES0 hud + 0x49 at row 0, column 40 x entry; frame 0 plain, 1 under the mouse, 2 clicked.
    static void DrawMenu(IndexedCanvas c, GameState g, int highlighted, int frameOfHighlighted)
    {
        var font = g.Art.Font(1);
        for (int e = 0; e < 8; e++)
        {
            c.Draw(Spr(g, 0, Hud(g) + 0x49, e == highlighted ? frameOfHighlighted : 0), e * 40, 0);
            TextCentred(c, font, MenuEntries[e], 0x1b, e * 40, 40);
        }
    }

    static int Rnd(GameState g, int n) => (int)((uint)(g.Random.Next() * n) >> 15);

    // ui_confirm_dialogue: stone tiles of RES0 hud + 0x35 (8 x 16), the text at row 0xaa, the buttons of hud + 0x63.
    static void DrawConfirm(IndexedCanvas c, GameState g, string msg, int pressed = -1)
    {
        int e = Hud(g) + 0x35;
        for (int r = 0xa0; r < 0xf0; r += 0x10)
            for (int col = 0x20; col < 0x120; col += 8) c.Draw(Spr(g, 0, e, Rnd(g, 4)), col, r);
        for (int col = 0x20; col < 0x118; col += 8)
        {
            c.Draw(Spr(g, 0, e, Rnd(g, 2) + 9), col, 0xa0);
            c.Draw(Spr(g, 0, e, Rnd(g, 2) + 5), col, 0xe0);
        }
        for (int r = 0xb0; r < 0xe0; r += 0x10)
        {
            c.Draw(Spr(g, 0, e, Rnd(g, 2) + 0xc), 0x20, r);
            c.Draw(Spr(g, 0, e, Rnd(g, 2) + 0xe), 0x118, r);
        }
        c.Draw(Spr(g, 0, e, 8), 0x20, 0xa0);
        c.Draw(Spr(g, 0, e, 0xb), 0x118, 0xa0);
        c.Draw(Spr(g, 0, e, 4), 0x20, 0xe0);
        c.Draw(Spr(g, 0, e, 7), 0x118, 0xe0);
        TextCentred(c, g.Art.Font(1), msg, 0xaa, 0x20, 0x100);
        c.Draw(Spr(g, 0, Hud(g) + 0x63, pressed == 0 ? 1 : 0), 0x60, 0xc8);
        c.Draw(Spr(g, 0, Hud(g) + 0x63, pressed == 1 ? 3 : 2), 0xb0, 0xc8);
    }

    // ---------------------------------------------------------------- book.c

    static readonly int[] MageSlots = {
        1,0,0,0,0,0,0,0, 2,0,0,0,0,0,0,0, 2,1,0,0,0,0,0,0, 3,2,0,0,0,0,0,0, 4,2,1,0,0,0,0,0, 4,2,2,0,0,0,0,0, 4,3,2,1,0,0,0,0, 4,3,3,2,0,0,0,0,
        4,3,3,2,1,0,0,0, 4,4,3,2,2,0,0,0, 4,4,4,3,3,0,0,0, 4,4,4,4,4,1,0,0, 5,5,5,4,4,2,0,0, 5,5,5,4,4,2,1,0, 5,5,5,5,5,2,1,0, 5,5,5,5,5,3,2,1,
        5,5,5,5,5,3,3,2, 5,5,5,5,5,3,3,2, 5,5,5,5,5,3,3,3, 5,5,5,5,5,4,3,3 };
    static readonly int[] ClericSlots = {
        1,0,0,0,0,0,0,0, 2,0,0,0,0,0,0,0, 2,1,0,0,0,0,0,0, 3,2,0,0,0,0,0,0, 3,3,1,0,0,0,0,0, 3,3,2,0,0,0,0,0, 3,3,2,1,0,0,0,0, 3,3,3,2,0,0,0,0,
        4,4,3,2,1,0,0,0, 4,4,3,3,2,0,0,0, 5,4,4,3,2,1,0,0, 6,5,5,3,2,2,0,0, 6,6,6,4,2,2,0,0, 6,6,6,5,3,2,1,0, 6,6,6,6,4,2,1,0, 7,7,7,6,4,3,1,0,
        7,7,7,7,5,3,2,0, 8,8,8,8,6,4,2,0, 9,9,8,8,6,4,2,0, 9,9,9,8,7,5,2,0 };
    static readonly int[] WisBonus = {
        9,9,0xb,0xb,0xe,0x12,0x12,0x12, 0,0,0,0,0,0,0,0, 0,0,0,0,0,0,0,0, 0,0,0,0,0,0,0,0, 0,0,0,0,0,0,0,0, 0,0,0,0,0,0,0,0, 0,0,0,0,0,0,0,0, 0,0,0,0,0,0,0,0,
        0,0,0,0,0,0,0,0, 0,0,0,0,0,0,0,0, 0,0,0,0,0,0,0,0, 0,0,0,0,0,0,0,0, 0,0,0,0,0,0,0,0, 1,0,0,0,0,0,0,0, 2,0,0,0,0,0,0,0, 2,1,0,0,0,0,0,0,
        2,2,0,0,0,0,0,0, 2,2,1,0,0,0,0,0, 2,2,1,1,0,0,0,0, 3,2,1,2,0,0,0,0, 3,3,1,3,0,0,0,0 };
    static readonly int[] MageMaxLevelByInt = { 0, 4, 4, 4, 4, 4, 4, 4, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9 };
    static readonly int[] PriestPerLevel = { 7, 6, 5, 4, 4, 2, 0, 0 }, MagePerLevel = { 7, 6, 10, 4, 2, 6, 0, 0 };
    static readonly (int x, int y)[] ListPos = { (0xf, 8), (0xf, 0x6e), (0xf, 0xd4), (0xe1, 8), (0xe1, 0x6e), (0xe1, 0xd4) };

    static int CasterSlot(Character m, int kind)
    {
        if (kind == 0) { for (int s = 0; s < 3; s++) if (m.ClassIds[s] == 3) return s; if (m.ClassIds[0] == 1 && m.Levels[0] >= 9) return 0; }
        else for (int s = 0; s < 3; s++) if (m.ClassIds[s] == 4) return s;
        return -1;
    }

    // spellbook_slots_for_level
    static int[] Slots(Character m, int kind)
    {
        int row = m.Levels[CasterSlot(m, kind)] - 1;
        var slots = new int[8];
        var table = kind == 1 ? MageSlots : ClericSlots;
        for (int k = 0; k < 8; k++) slots[k] = table[row * 8 + k];
        if (kind == 0) { if (m.ClassIds[0] != 1) for (int k = 0; k < 8; k++) if (ClericSlots[row * 8 + k] != 0) slots[k] += WisBonus[m.Ability[2] * 8 + k]; }
        else if (MageMaxLevelByInt[m.Ability[1]] != 0) for (int k = MageMaxLevelByInt[m.Ability[1]]; k < 8; k++) slots[k] = 0;
        return slots;
    }

    // spellbook_draw_list: the halves of hud + 0x30 / 0x32 (+1), the member buttons of hud + 0x4a + kind, the six lists.
    // book.c and menu.c write (x, y) as (row, column).
    static Shot BookScreen(GameState g, int kind, int selected, bool dim)
    {
        var c = new IndexedCanvas(320, 400);
        int pic = Hud(g) + (kind == 1 ? 0x32 : 0x30);
        c.Draw(Spr(g, 0, pic, 0), 0, 0);
        c.Draw(Spr(g, 0, pic + 1, 0), 0, 0xc8);
        // spellbook_palette_peek: the mouse at the screen's right or bottom edge redraws both halves over the page and
        // loads the palette at full brightness: the picture alone
        if (!dim) return new Shot { C = c, Base = null, Pal = PaletteRgb(kind == 1 ? 0xb : 0xa, false) };
        var map = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
        map[0x1b] = 0xf1; map[0] = 0xf0;
        var font = g.Art.Font(1);
        for (int k = 0; k < 5; k++)
        {
            if (k == 4 || CasterSlot(g.Party[k], kind) >= 0 && (g.Party[k].Status & 0xf240) == 0)
            {
                c.Draw(Spr(g, 0, Hud(g) + 0x4a + kind, k == selected ? 1 : 0), k * 0x42 + 5, 0);
                TextCentred(c, font, k == 4 ? "done" : g.Party[k].Name.TrimEnd('\0', ' '), (k != selected ? 1 : 0) + 1, k * 0x42 + 6, 0x30, map);
            }
        }
        var m = g.Party[selected];
        var points = Slots(m, kind);
        int at = kind == 1 ? MageCells : PriestCells, nameBase = kind == 1 ? 0x42 : 0x92;
        for (int level = 0; level < 6; level++)
        {
            int x = ListPos[level].x, y = ListPos[level].y;
            TextCentred(c, font, $"LEVEL {level + 1}", x + 2, y, 0x64, map);
            TextCentred(c, font, $"({points[level]} MAX)", x + 0xe, y, 0x64, map);
            x += 0x2d;
            int column = 0;
            int per = kind == 1 ? MagePerLevel[level] : PriestPerLevel[level];
            for (int spell = 0; spell < per; spell++)
            {
                if (Memorised(m, at, level, spell) == 15) continue;
                TextAt(c, font, "[-] [+]", y + 2, x + column * 0xc, map);
                TextAt(c, font, Memorised(m, at, level, spell).ToString(), y + 0x19, x + column * 0xc, map);
                TextClipped(c, font, g.Art.Text(nameBase + level * 10 + spell), y + 0x20, x + column * 0xc, 0x44, map);
                column++;
            }
        }
        return new Shot { C = c, Base = null, Pal = PaletteRgb(kind == 1 ? 0xb : 0xa, dim) };
    }

    // ---------------------------------------------------------------- cast.c spell_play_fx

    static readonly (int image, int x, int y, int[] frames)[] Fx =
    {
        (0x42, 0x138, 4, new[] { 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 1, 5 }),
        (0x43, 0x138, 4, new[] { 0, 1, 2, 3, 2, 4, 2, 3, 2, 4, 2, 3, 2, 4, 2, 1, 0 }),
        (0x44, 0x138, 4, new[] { 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0 }),
        (0x45, 0x138, 4, new[] { 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0 }),
        (0x46, 0x138, 4, new[] { 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0 }),
        (0x47, 0x114, 4, new[] { 0, 1, 2, 3, 4, 5, 6, 7 }),
    };

    // One picture per step of animation anim over member who: the member's column of the strip (rows 0x113 .. +0x7d,
    // 0x35 columns), the steps side by side in rows of perRow.
    static void FxSheet(string name, GameState g, int anim, int who, int perRow)
    {
        var a = Fx[anim];
        int colBase = who % 2 * 0x35 + who / 2 * 0xd3;
        var crop = new ScreenBox(colBase, 0x113, 0x35, 400 - 0x113);
        var shots = new List<Shot>();
        foreach (int f in a.frames)
        {
            var s = PlayScreenShot(g);
            s.C.Draw(Spr(g, 0, Hud(g) + a.image, f), colBase + a.y, a.x);
            if (anim == 5) s.C.Draw(Spr(g, 0, Hud(g) + a.image, f), colBase + 0x21 + a.y, a.x);
            shots.Add(s);
        }
        int sx = 4, sy = 2, gap = 12;
        int cw = crop.W * sx, ch = crop.H * sy;
        int rows = (shots.Count + perRow - 1) / perRow;
        int W = perRow * cw + (perRow - 1) * gap, H = rows * ch + (rows - 1) * gap;
        WritePng(name, W, H, (x, y) =>
        {
            int cx = x / (cw + gap), cy = y / (ch + gap), ox = x % (cw + gap), oy = y % (ch + gap);
            int i = cy * perRow + cx;
            if (ox >= cw || oy >= ch || i >= shots.Count) return (255, 255, 255);
            return shots[i].Rgb(crop.X + ox / sx, crop.Y + oy / sy);
        });
    }

    // ---------------------------------------------------------------- main

    static void Main(string[] args)
    {
        Out = args.Length > 0 && args[0] != "-" ? args[0] : Path.Combine(Path.GetTempPath(), "dreamforge-picture-probe", "spellbooks");
        Directory.CreateDirectory(Out);
        RawColors = File.ReadAllBytes(GameData.Require(Strahd.Key, "COLORS"));
        var g = Start();
        var e = g.Party[0];   // the quick start's mage
        var a = g.Party[1];   // the quick start's cleric
        Log.AppendLine($"palettes {RawColors[0]}, level {g.Level}, set {g.PaletteSet}, hud {Hud(g)}, facing {g.Facing}");
        Log.AppendLine($"member 0 body {e.Items[16]} kind {g.ItemTypes[e.Items[16]]?.Kind} '{g.ItemTypes[e.Items[16]]?.Name}', body armour {WearsBodyArmour(g, e)}; member 1 body {a.Items[16]} '{g.ItemTypes[a.Items[16]]?.Name}'");
        Log.AppendLine($"member 0 pack: {string.Join(", ", Enumerable.Range(0, 12).Select(k => e.Items[k] < 0 ? "-" : $"{k}:{e.Items[k]:x} {g.ItemTypes[e.Items[k]]?.Name}"))}");
        Log.AppendLine($"member 1 pack: {string.Join(", ", Enumerable.Range(0, 12).Select(k => a.Items[k] < 0 ? "-" : $"{k}:{a.Items[k]:x} {g.ItemTypes[a.Items[k]]?.Name}"))}");
        Log.AppendLine($"hit points: 0 {e.HitPoints}/{e.MaxHitPoints}, 1 {a.HitPoints}/{a.MaxHitPoints}");

        var saved0 = (byte[])e.Record.Clone();
        var saved1 = (byte[])a.Record.Clone();
        void Reset() { Array.Copy(saved0, e.Record, saved0.Length); Array.Copy(saved1, a.Record, saved1.Length); }

        // ---- 1 play screen, panels closed
        var closed = PlayScreenShot(g);
        Save("strip-closed.png", closed);

        // ---- 2 caster icons: picture 0..3 in tint 2 (as they are), 4 (the open panel's member), 0 (greyed)
        {
            int[] tints = { 2, 4, 0 };
            int sx = 6, sy = 3, gap = 18;
            var pal = PaletteRgb(g.PaletteSet, false);
            var sheetEntry = Hud(g) + 0x1f + g.PaletteSet;
            int cw = 16 * sx, ch = 32 * sy;
            WritePng("caster-icons.png", 4 * cw + 3 * gap, 3 * ch + 2 * gap, (x, y) =>
            {
                int cx = x / (cw + gap), cy = y / (ch + gap), ox = x % (cw + gap) / sx, oy = y % (ch + gap) / sy;
                if (x % (cw + gap) >= cw || y % (ch + gap) >= ch) return (255, 255, 255);
                var p = Spr(g, 0, sheetEntry, cx);
                byte k = p.Pixels[p.Start + oy * p.Width + ox];
                if (k == p.Transparent) return (230, 230, 230);
                k = Tint(tints[cy])[k];
                return (pal[k * 3], pal[k * 3 + 1], pal[k * 3 + 2]);
            });
        }

        // ---- 3 mage panel, quick-start data
        var quickLinesE = BuildList(g, e, (byte)e.Record[LevelShownAt]);
        var quickLinesA = BuildList(g, a, (byte)a.Record[LevelShownAt]);
        Log.AppendLine($"quick start lists: member 0 {quickLinesE.Count} [{string.Join(", ", quickLinesE.Select(l => l.name))}], member 1 {quickLinesA.Count} [{string.Join(", ", quickLinesA.Select(l => l.name))}]");
        {
            var s = PlayScreenShot(g);
            DrawSpellPanel(s.C, g, 0, 0, quickLinesE, false);
            Save("panel-mage-quickstart.png", s);
            Save("panel-mage-quickstart-detail.png", s, 8, 4, new ScreenBox(0, 270, 160, 130));
        }
        // ---- 4 mage panel, example data: ARMOR 1, MAGIC MISSILE 2 at level 1
        SetCell(e, MageCells, 0, 0, 1, 1);
        SetCell(e, MageCells, 0, 5, 2, 2);
        var linesE = BuildList(g, e, 0);
        Log.AppendLine($"example mage list: [{string.Join(", ", linesE.Select(l => l.name))}] (mage allowed: {!WearsBodyArmour(g, e)})");
        {
            var s = PlayScreenShot(g);
            DrawSpellPanel(s.C, g, 0, 0, linesE, false);
            Save("panel-mage-example.png", s);
            Save("panel-mage-example-detail.png", s, 8, 4, new ScreenBox(0, 270, 160, 130));
        }
        // ---- 5 cleric panel, quick-start data and example data
        {
            var s = PlayScreenShot(g);
            DrawSpellPanel(s.C, g, 0, 1, quickLinesA, false);
            Save("panel-cleric-quickstart.png", s);
            Save("panel-cleric-quickstart-detail.png", s, 8, 4, new ScreenBox(0, 270, 160, 130));
        }
        SetCell(a, PriestCells, 0, 0, 1, 1);   // BLESS
        SetCell(a, PriestCells, 0, 1, 2, 2);   // CURE LIGHT WOUNDS
        SetCell(a, PriestCells, 0, 3, 1, 1);   // DETECT MAGIC
        SetCell(a, PriestCells, 1, 0, 1, 1);   // AID
        SetCell(a, PriestCells, 1, 3, 2, 2);   // SLOW POISON
        var linesA = BuildList(g, a, 0);
        Log.AppendLine($"example priest list L1: [{string.Join(", ", linesA.Select(l => l.name))}]");
        {
            var s = PlayScreenShot(g);
            DrawSpellPanel(s.C, g, 0, 1, linesA, false);
            Save("panel-cleric-example.png", s);
            Save("panel-cleric-example-detail.png", s, 8, 4, new ScreenBox(0, 270, 160, 130));
            a.Record[LevelShownAt] = 1;
            var lines2 = BuildList(g, a, 1);
            Log.AppendLine($"example priest list L2: [{string.Join(", ", lines2.Select(l => l.name))}]");
            var s2 = PlayScreenShot(g);
            DrawSpellPanel(s2.C, g, 0, 1, lines2, false);
            Save("panel-cleric-level2-detail.png", s2, 8, 4, new ScreenBox(0, 270, 160, 130));
            a.Record[LevelShownAt] = 0;
        }

        // ---- 6 the cast of ARMOR by member 0 on member 1: target prompt, effect, panel busy
        {
            // spell_cast_on_member: both panels closed (the portraits shown), the prompt in the message line
            var s = PlayScreenShot(g);
            Message(g, s, "cast spell on which character?");
            Save("target-member.png", s);
            // the panel after the cast: the copy used up, the list rebuilt, all names greyed (spellpanel_busy_until), the message
            SetCell(e, MageCells, 0, 0, 1, 0);
            var after = BuildList(g, e, 0);
            var t = PlayScreenShot(g);
            DrawSpellPanel(t.C, g, 0, 0, after, true);
            Message(g, t, $"{e.Name.TrimEnd('\0', ' ')} CASTS {g.Art.Text(0x42)}");
            Save("panel-mage-cast.png", t);
            Save("panel-mage-cast-detail.png", t, 8, 4, new ScreenBox(0, 250, 290, 150));
            var u = PlayScreenShot(g);
            DrawSpellPanel(u.C, g, 0, 0, after, false);
            Save("panel-mage-ready-again-detail.png", u, 8, 4, new ScreenBox(0, 270, 160, 130));
        }
        // the other two pickers
        {
            var s = PlayScreenShot(g);
            Message(g, s, "where do you wish to cast the spell?");
            Save("target-direction.png", s);
            var t = PlayScreenShot(g);
            Message(g, t, "upon which creature is the spell to be cast? (esc aborts)");
            Save("target-creature.png", t);
            var u = PlayScreenShot(g);
            Message(g, u, "no visible creatures upon which to cast this spell.");
            Save("target-no-creature.png", u);
        }

        // ---- 7 effects: ARMOR (anim 0) on member 1, CURE LIGHT WOUNDS (anim 3) on member 1, IMPROVED IDENTIFY (anim 5) on member 0
        FxSheet("effect-armor.png", g, 0, 1, 8);
        FxSheet("effect-cure.png", g, 3, 1, 9);
        FxSheet("effect-identify.png", g, 5, 0, 8);
        FxSheet("effect-bless.png", g, 2, 0, 9);

        // ---- 8 inventory: the spell book in member 0's pack, a mage scroll written into it
        Reset();
        {
            var runner = new SequenceRunner(InventoryScreen.Run(g));
            runner.Advance(0, null);
            var s = new Shot { C = CopyCanvas(g.Screen.Full), Base = null, Pal = PaletteRgb(g.PaletteSet, false) };
            Save("book-in-inventory.png", s);
            Save("book-in-inventory-detail.png", s, 8, 4, new ScreenBox(0, 280, 80, 120));
        }
        {
            // a fresh start: the scroll of pack slot 2 taken onto the cursor before the screen opens, then clicked on the book
            var h = Start();
            var he = h.Party[0];
            int scroll = he.Items[2];
            int sid = PartyInventory.SlotIdentified(h, 0, 2);
            he.Items[2] = -1;
            h.SetHeldItem(scroll, sid);
            var runner = new SequenceRunner(InventoryScreen.Run(h));
            runner.Advance(0, null);
            var pal = PaletteRgb(h.PaletteSet, false);
            int lv = 0, idx = 0;
            int[][] range = { new[] { 173, 167 }, new[] { 179, 174 }, new[] { 189, 180 }, new[] { 193, 190 }, new[] { 195, 194 }, new[] { 201, 196 } };
            for (lv = 0; lv < 6; lv++) if (scroll <= range[lv][0]) { idx = scroll - range[lv][1]; break; }
            int known = Enumerable.Range(0, 10).Count(k => Memorised(he, MageCells, lv, k) != 15);
            string outcome = Memorised(he, MageCells, lv, idx) == 15 ? "new" : "known";
            Log.AppendLine($"scroll {scroll:x} '{h.ItemTypes[scroll]?.Name}': level {lv + 1} index {idx} = '{h.Art.Text(0x42 + lv * 10 + idx)}', known at that level {known}, outcome {outcome}");
            // step 1: the scroll on the cursor, its description in the bar (inventory_describe_item)
            var d = new Shot { C = CopyCanvas(h.Screen.Full), Base = null, Pal = pal };
            DrawCursor(d.C, h, 12, 0x13c, scroll);
            Save("book-scroll-on-cursor.png", d);
            Save("book-scroll-on-cursor-detail.png", d, 8, 4, new ScreenBox(0, 280, 80, 120));
            // step 2: clicked on the book: the bar shows the result of member_scribe_scroll
            string msg = outcome == "new" ? h.Art.Text(0x42 + lv * 10 + idx) + " SPELL SCRIBED." : "that spell is already in your spell book.";
            h.Screen.PutBlock();
            h.Random.Seed(1);
            InventoryScreen.DrawTitleBar(h, msg);
            var t = new Shot { C = CopyCanvas(h.Screen.Full), Base = null, Pal = pal };
            DrawCursor(t.C, h, 12, 0x13c, scroll);
            Save("book-scroll.png", t);
            // the two other answers, the bar only (example: a scroll of a spell not yet in the book)
            foreach (var (file, text) in new[] { ("book-message-new.png", h.Art.Text(0x42 + 2 * 10 + 1) + " SPELL SCRIBED."), ("book-message-not-understood.png", "you do not understand this spell to scribe it.") })
            {
                h.Screen.PutBlock();
                h.Random.Seed(1);
                InventoryScreen.DrawTitleBar(h, text);
                var b = new Shot { C = CopyCanvas(h.Screen.Full), Base = null, Pal = pal };
                Save(file, b, 4, 2, new ScreenBox(0, 0x58, 320, 0x1e));
            }
            var m1 = Spr(g, 0, Hud(g) + 0x49, 1); var m2 = Spr(g, 0, Hud(g) + 0x49, 2);
            int diff = 0; for (int i = 0; i < 40 * 64; i++) if (m1.Pixels[m1.Start + i] != m2.Pixels[m2.Start + i]) diff++;
            Log.AppendLine($"menu button frames 1 and 2 differ in {diff} pixels");
        }

        // ---- 9 memorize and pray screens (game menu entries "memorize" and "pray")
        Reset();
        Save("book-memorize-mage.png", BookScreen(g, 1, 0, true));
        Save("book-memorize-mage-bright.png", BookScreen(g, 1, 0, false));
        SetCell(e, MageCells, 0, 0, 1, 1);
        SetCell(e, MageCells, 0, 5, 2, 2);
        SetCell(e, MageCells, 1, 0, 1, 1);
        Save("book-memorize-mage-example.png", BookScreen(g, 1, 0, true));
        Reset();
        Save("book-pray-cleric.png", BookScreen(g, 0, 1, true));
        Log.AppendLine($"slots member 0 mage {string.Join(",", Slots(e, 1))}; member 1 priest {string.Join(",", Slots(a, 0))}");

        // ---- 10 rest: the menu bar, the heal prompt, the messages
        Reset();
        {
            var s = PlayScreenShot(g);
            DrawMenu(s.C, g, 0, 1);
            Save("rest-menu.png", s);
            var t = PlayScreenShot(g);
            DrawMenu(t.C, g, 0, 2);
            Message(g, t, "You cannot rest here...too many monsters about");
            Save("rest-refused.png", t);
            // example data: member 0 hurt, member 1 with CURE LIGHT WOUNDS memorised: the prompt is due
            int hp = e.HitPoints;
            e.HitPoints = Math.Max(1, e.MaxHitPoints / 2);
            SetCell(a, PriestCells, 0, 1, 2, 2);
            var u = PlayScreenShot(g);
            DrawMenu(u.C, g, 0, 2);
            g.Random.Seed(7);
            DrawConfirm(u.C, g, "Do you want spell casters to heal the party?");
            Save("rest-heal-prompt.png", u);
            e.HitPoints = hp;
            SetCell(a, PriestCells, 0, 1, 2, 1);
            var v = PlayScreenShot(g);
            DrawMenu(v.C, g, 0, 2);
            Message(g, v, $"{a.Name.TrimEnd('\0', ' ')} LEARNED {g.Art.Text(0x93)}");
            Save("rest-learned.png", v);
            var w = PlayScreenShot(g);
            DrawMenu(w.C, g, 0, 2);
            Message(g, w, "RESTED 8 HOURS 0 MINUTES");
            Save("rest-end.png", w);
            var x = PlayScreenShot(g);
            DrawMenu(x.C, g, 0, 2);
            g.Random.Seed(11);
            DrawConfirm(x.C, g, "party members are poisoned...continue resting?");
            Save("rest-poison-prompt.png", x);
        }

        File.WriteAllText(Path.Combine(Out, "run.txt"), Log.ToString());
        Console.Write(Log.ToString());
        Console.WriteLine($"written to {Out}");
    }
}
