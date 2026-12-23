// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: its save and load screens' pictures and places, and its game menu, a panel of eight entries one below the
// other that a click on either box at the top of the view opens. The words are the engine's own.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoSaveScreens
    {
        /// <summary>The stone tiles: one entry of RES2, the second pictures of the edges 13 on, the sides always the same.</summary>
        internal static StoneTiles StonesOf(int entry) => new StoneTiles
        {
            Group = 2, Entry = entry, PastHudBase = false, Fills = 5, FillsUnderEdges = false,
            Top = 0x28, Bottom = 0xe, Second = 0xd, Left = 5, Right = 6, SidesVary = false,
            TopLeft = 0x1a, TopRight = 0x34, BottomLeft = 0xd, BottomRight = 0x27,
        };

        static readonly StoneTiles Stones = StonesOf(0x14);

        [PortedFrom("menzo-code2", "0x00014060, 0x00017d1c, 0x000184a0, 0x00018694, 0x00018110, 0x00018b0c")]
        public static readonly SaveScreenLayout Layout = new SaveScreenLayout
        {
            QuickBeep = true, Stones = Stones, SaveButtons = 0x41, LoadButtons = 0x64,
            ButtonCol = 0x14, FirstRow = 0x15, SlotRows = 0x25, ButtonRows = 0x19, ButtonCols = 0x48,
            NameCol = 100, NameRow = 0x1d, StripRows = 0xf, StripCols = 0xd8, Font = 0,
            MaxChars = 0x31, MaxWidth = 0xd2, Cursor = 0x7c,
            Panel = new MessagePanelLayout { Row = 0x23, TextRow = 0x28, Font = 0, Frame = (canvas, art, random, row, col, rows, cols) => Frame(Stones, 0x4a, canvas, art, random, row, col, rows, cols) },
            Empty = "EMPTY", QuickName = "QUICKSAVE",
            RestoreFailed = "This place holds no game to load.", SaveFailed = "The game could not be saved. Is there room on the disk?",
            QuickSaveFailed = "The quick save failed", QuickRestoreFailed = "There is no quick save to load",
        };

        /// <summary>
        /// The game's frame around the rectangle at (<paramref name="row"/>, <paramref name="col"/>) of
        /// <paramref name="rows"/> x <paramref name="cols"/> pixels: the fill of four pictures, the top, the bottom, the
        /// sides, the corners, an ornament in the middle of the top and the bottom, and on both sides of a frame higher than <paramref name="plainSides"/> rows.
        /// </summary>
        [PortedFrom("menzo-code2", "0x000308e8")]
        internal static void Frame(StoneTiles stones, int plainSides, IndexedCanvas canvas, ScreenArt art, OriginalRandom random, int row, int col, int rows, int cols)
        {
            int Of(int pictures) => (int)((uint)random.Next() * (uint)pictures >> 15);
            for (int r = 0; r < rows; r += 0x10)
                for (int c = 0; c < cols; c += 8) stones.Tile(canvas, art, Of(4), row + r, col + c);
            for (int c = 0; c < cols; c += 8) stones.Tile(canvas, art, stones.Top + Of(2) * stones.Second, row - 0x10, col + c);
            for (int c = 0; c < cols; c += 8) stones.Tile(canvas, art, stones.Bottom + Of(2) * stones.Second, row + rows, col + c);
            for (int r = 0; r < rows; r += 0x10)
            {
                stones.Tile(canvas, art, stones.Left, row + r, col - 8);
                stones.Tile(canvas, art, stones.Right, row + r, col + cols);
            }
            stones.Tile(canvas, art, stones.TopLeft, row - 0x10, col - 8);
            stones.Tile(canvas, art, stones.BottomLeft, row + rows, col - 8);
            stones.Tile(canvas, art, stones.BottomRight, row + rows, col + cols);
            stones.Tile(canvas, art, stones.TopRight, row - 0x10, col + cols);
            for (int i = 0; rows > plainSides && i < 5; i++)
                for (int k = 0; k < 6; k++) stones.Tile(canvas, art, 13 * i + 7 + k, row + rows / 2 - 0x28 + i * 0x10, k < 3 ? col - 0x18 + k * 8 : col + cols + (k - 3) * 8);
            for (int i = 0; i < 5; i++)
            {
                int at = col + cols / 2 - 0x14 + i * 8;
                stones.Tile(canvas, art, 0xf + i, row - 0x20, at);
                stones.Tile(canvas, art, 0x1c + i, row - 0x10, at);
                stones.Tile(canvas, art, 0x29 + i, row + rows, at);
                stones.Tile(canvas, art, 0x36 + i, row + rows + 0x10, at);
            }
        }
    }

    public static class MenzoMenu
    {
        /// <summary>The panel's first row and column, an entry's rows and columns, the word's row in it.</summary>
        public const int Row = 4, Col = 0x78, EntryRows = 0x20, Cols = 0x50;
        const int WordRow = 9, Rest = 0;
        /// <summary>An entry's picture in RES2, and its colours: 17 from the first on are shown as those of the entry's state.</summary>
        const int Group = 2, Entry = 0x43, FirstColour = 0x68, Colours = 0x11;

        static readonly string[] Words = { "rest", "pray", "memorize", "automap", "load", "save", "quit", "options" };
        static readonly byte[][] Remaps = { Remap(FirstColour, 0x50), Remap(FirstColour, 0x68), Remap(FirstColour, 0x80) };

        /// <summary>The colours of an entry in one of its states: the picture's, from <paramref name="first"/> on, become those from <paramref name="shown"/> on.</summary>
        [PortedFrom("menzo-code2", "0x00018b74")]
        internal static byte[] Remap(int first, int shown)
        {
            var map = new byte[256];
            for (int i = 0; i < map.Length; i++) map[i] = (byte)i;
            for (int i = 0; i < Colours; i++) map[first + i] = (byte)(shown + i);
            return map;
        }

        /// <summary>The entry (<see cref="GameMenu"/>'s numbers) at a place of the screen, -1 beside the panel.</summary>
        [PortedFrom("menzo-code2", "0x00018bc4")]
        public static int EntryAt(int row, int col) =>
            row >= Row && row < Row + Words.Length * EntryRows && col >= Col && col < Col + Cols ? (row - Row) / EntryRows : -1;

        /// <summary>
        /// The game menu: the clock stands, the entry under the pointer is lit, a click presses and runs it; the panel stands
        /// again after it. The right button leaves the menu, and the clicks queued meanwhile are dropped.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00018bc4")]
        [NotOriginal(NotOriginalKind.Placeholder, "the automap says that it is not there yet; the options leave the menu and open the engine's (owner, 22 December 2026)")]
        [NotOriginal(NotOriginalKind.Addition, "the panel is drawn on the page over the play screen; the buttons are polled once a tick")]
        public static IEnumerable<Request> Run(GameState g) => Run(g, Remaps, MenzoEvents.Rest);

        /// <summary>The same menu in the colours <paramref name="remaps"/> (<see cref="GameMenu"/>'s states) of a game; <paramref name="refusesRest"/> says whether the place forbids to rest; null: a game without its rest and its books yet.</summary>
        internal static IEnumerable<Request> Run(GameState g, byte[][] remaps, System.Func<GameState, Out<int>, IEnumerable<Request>> refusesRest)
        {
            Ticks.Push(g, 0);
            int savedScreen = g.UiScreen;
            g.UiScreen = GameMenu.Screen;
            g.MenuOpen = true;
            bool redraw = true, options = false;
            int lit = -1;
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);        // the click that opened it
            while (!options)
            {
                int at = EntryAt(g.Input.PointerRow, g.Input.PointerCol);
                if (redraw)
                {
                    if (!g.Screen.PageOpen) g.Screen.OpenPage();
                    for (int e = 0; e < Words.Length; e++) Draw(g, remaps, e, e == at ? GameMenu.Lit : GameMenu.Up);
                    redraw = false;
                }
                else if (at != lit)
                {
                    Draw(g, remaps, lit, GameMenu.Up);
                    Draw(g, remaps, at, GameMenu.Lit);
                }
                lit = at;
                int buttons = Mouse.PollButtons(g);
                if ((buttons & Mouse.ButtonRight) != 0) break;
                if (buttons == 0 || at < 0)
                {
                    yield return Request.Frame(1);
                    continue;
                }
                Draw(g, remaps, at, GameMenu.Pressed);
                yield return Request.Frame(1);
                switch (at)
                {
                    case GameMenu.Load: yield return Request.Call(SaveScreens.LoadEntry(g)); break;
                    case GameMenu.Save: yield return Request.Call(SaveScreens.SaveEntry(g)); break;
                    case GameMenu.Quit: yield return Request.Call(GameMenu.QuitEntry(g, "Leave the game?")); break;
                    case GameMenu.Options: options = true; break;
                    default:
                        if (at == Rest && refusesRest != null)
                        {
                            var refused = new Out<int>();
                            yield return Request.Call(refusesRest(g, refused));
                            if (refused.Value == 0) yield return Request.Call(Simulation.Rest.Party(g));
                            break;
                        }
                        if ((at == GameMenu.Pray || at == GameMenu.Memorize) && refusesRest != null)
                        {
                            yield return Request.Call(GameMenu.BookEntry(g, at == GameMenu.Pray, new Out<int>()));
                            break;
                        }
                        g.PostMessage(Words[at] + ": not there yet");
                        MessageLine.Draw(g);
                        break;
                }
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                redraw = true;
            }
            if (g.Screen.PageOpen) g.Screen.ClosePage();
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            WorldClicks.Flush(g);
            g.UiScreen = savedScreen;
            Ticks.Pop(g);
            g.MenuOpen = false;
            if (options) g.EngineMenuRequests++;
        }

        [PortedFrom("menzo-code2", "0x00018bc4, 0x00046810")]
        static void Draw(GameState g, byte[][] remaps, int entry, int state)
        {
            if (entry < 0 || g.Art == null) return;
            int row = Row + entry * EntryRows;
            g.Screen.Page.Draw(g.Art.Sprite(Group, Entry, 0), Col, row, remap: remaps[state]);
            var font = g.Art.Font(0);
            if (font != null) g.Screen.Page.Text(font, Words[entry], Col + ((Cols - TextWrap.Measure(font, Words[entry])) >> 1), row + WordRow);
            g.Screen.Version++;
        }
    }
}
