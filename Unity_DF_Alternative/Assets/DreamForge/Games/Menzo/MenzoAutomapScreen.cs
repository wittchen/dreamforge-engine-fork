// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: its own part of the automap screen: the frame and its buttons, what stands on a cell, the memory's two
// buttons, and the map of the areas. Rows come before columns, as in the original.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public sealed class MenzoAutomapScreen : OwnAutomap
    {
        /// <summary>The buttons of the layout's table; 0 to 3 are the arrows.</summary>
        public const int ButtonPreviousLevel = 4, ButtonNextLevel = 5, ButtonAddNote = 6, ButtonToggleNotes = 7, ButtonDeleteNote = 8, ButtonPrint = 9, ButtonSaveFile = 10,
                         ButtonExit = 11, ButtonAreas = 12, ButtonKeepMemory = 13, ButtonShowMemory = 14;

        // The pictures past the layout's base.
        const int Panel = 0, TopBottom = 0x0A, RightSide = 0x0B, LeftSide = 0x0C, Divider = 0x0D, AreaPicture = 0x1E, AreaLit = 0x1F, AreaPlain = 0x2E, AreaPanel = 0x3D;

        /// <summary>The quest flag of the thing that shows the areas; without it the button is not there.</summary>
        const int AreasFlag = 0x40;

        static MenzoMap Map(GameState g) => ((MenzoHooks)g.Story).Map;

        // ==== What the screen shows ====

        [PortedFrom("menzo-code2", "0x00013dfc")]
        [OriginalBug("DF-E483", "the map of the areas stays from one opening to the next, over a loaded game too: where the loaded game had no way to it, its button did nothing and the level's map was gone for as long as the program ran",
                     "without the thing that shows the areas the level's map stands", "0x00013dfc, 0x000133d8")]
        public override void Opening(GameState g)
        {
            var map = Map(g);
            map.ShowMemory = false;
            map.Lit = -1;
            if (g.TestQuestFlag(AreasFlag) == 0) map.AreaView = false;
            MenzoAutomap.Remember(g, g.Here);
        }

        [PortedFrom("menzo-code2", "0x00011870")]
        [OriginalBug("DF-E481", "the memory's button, pressed on another level, showed the cells of the party's own level under the other one's title, mixed with the other's memory; after turning to another level the memory was missing or a wrong one",
                     "each level shows its own cells and its own memory, for as long as the button is down (the owner's choice, 23.12.2026)", "0x000134d3, 0x00012c7c")]
        public override byte[] Cells(GameState g, LevelState level)
        {
            var cells = MenzoAutomap.Classes(g, level, Map(g).ShowMemory ? MenzoAutomap.Memory(g, level) : null);
            for (int i = 0; i < cells.Length; i++) if (cells[i] == MenzoAutomap.None) cells[i] = AutomapCells.None;
            return cells;
        }

        public override bool HidesWindow(GameState g) => Map(g).AreaView;

        // A piece of stone, one of three pictures.
        static void Stone(GameState g, int first, int row, int col) =>
            AutomapScreen.Res(g, g.Automap.Layout.Stones, first + (int)((uint)g.Random.Next() * 3 >> 15), row, col);

        [PortedFrom("menzo-code2", "0x000119c4")]
        [OriginalBug("DF-E102", "the legend's tree is shown only on a level without a sky and hidden on a level with one, where the trees stand", "the tree is shown on a level with a sky (the owner's decision for S, 19.12.2026)", "0x000119c4")]
        [OriginalBug("DF-E484", "going from the map of the areas back to the level's by the button left the stones of the border undrawn, so what the areas' picture had put there stayed", "the whole frame is drawn", "0x000119c4, 0x000133d8")]
        public override void DrawFrame(GameState g)
        {
            var a = g.Automap;
            var l = a.Layout;
            var map = Map(g);
            for (int col = 0; col < 3 * 0x60; col += 0x60)
                for (int row = 0; row <= 200; row += 200) AutomapScreen.Res(g, l.Backdrop, 0, row, col);
            a.BorderSeed = unchecked((int)g.Clock.Ticks);
            AutomapScreen.SeedFromTicks(g, a.BorderSeed);
            for (int col = 8; col < 0x138; col += 8)
            {
                Stone(g, 10, 0, col);
                Stone(g, 13, 0x180, col);
            }
            for (int row = 0x10; row < 0x180; row += 0x10)
            {
                Stone(g, 7, row, 0);
                Stone(g, 4, row, 0xEC);
                Stone(g, 4, row, 0x138);
            }
            AutomapScreen.Res(g, l.Stones, 0, 0, 0);
            AutomapScreen.Res(g, l.Stones, 1, 0x180, 0);
            AutomapScreen.Res(g, l.Stones, 2, 0, 0x138);
            AutomapScreen.Res(g, l.Stones, 3, 0x180, 0x138);
            if (map.AreaView)
            {
                AutomapScreen.Res(g, AreaPicture, 0, 0, 0);
                DrawAreas(g, -1);
                AutomapScreen.Res(g, AreaPanel, 0, 0x14, 0xF4);
            }
            else
            {
                AutomapScreen.Res(g, Panel, 0, 0x14, 0xF4);
                if (g.TestQuestFlag(AreasFlag) != 0) Draw(g, Picture.Areas, false);
                var font = g.Art?.Font(l.Font);
                bool sky = g.Here.Data.Header.Sky != AutomapCells.NoSky;
                for (int k = 0, row = 0x1A; k < l.LegendTiles.Length; k++)
                {
                    if (k == l.LegendTree && !sky) continue;
                    AutomapScreen.Res(g, l.CellPictures, l.LegendTiles[k], row, 0xF6);
                    if (font != null) g.Screen.Pages.Draw.Text(font, g.Art.Text(l.LegendText + k), 0xFF, row);
                    row += 10;
                }
                DrawOverlay(g);
            }
            DrawDivider(g);
            if (map.AreaView)
            {
                Draw(g, Picture.Exit, false);
                Draw(g, Picture.Back, false);
            }
            else
            {
                Draw(g, Picture.Notes, a.ShowNotes);
                Draw(g, Picture.ShowMemory, map.ShowMemory);
            }
            AutomapScreen.Res(g, l.Key, 0, 0, 0xF0);
        }

        static void DrawDivider(GameState g)
        {
            AutomapScreen.Res(g, Divider, 0, 0, 0xE4);
            AutomapScreen.Res(g, Divider, 1, 0x17B, 0xE4);
        }

        /// <summary>The stones of the border's left part and of the divider, from the seed they were first drawn with.</summary>
        [PortedFrom("menzo-code2", "0x00012064")]
        [OriginalBugKept("DF-E104", "kept as in S: fewer pieces are drawn before the left edge than the first time, so many stones there and on the divider change their picture with a note mode", "0x00012064")]
        public override void DrawBorder(GameState g)
        {
            AutomapScreen.SeedFromTicks(g, g.Automap.BorderSeed);
            for (int col = 8; col < 0xB8; col += 8)
            {
                Stone(g, 10, 0, col);
                Stone(g, 13, 0x180, col);
            }
            for (int row = 0x10; row < 0x180; row += 0x10)
            {
                Stone(g, 7, row, 0);
                Stone(g, 4, row, 0xEC);
            }
            AutomapScreen.Res(g, g.Automap.Layout.Stones, 0, 0, 0);
            AutomapScreen.Res(g, g.Automap.Layout.Stones, 1, 0x180, 0);
            DrawDivider(g);
        }

        [PortedFrom("menzo-code2", "0x00011130")]
        public override void DrawOverlay(GameState g)
        {
            AutomapScreen.Res(g, TopBottom, 0, 0x175, 0x65);
            AutomapScreen.Res(g, TopBottom, 1, 0, 0x65);
            AutomapScreen.Res(g, RightSide, 0, 0xA3, 0xE4);
            AutomapScreen.Res(g, LeftSide, 0, 0xA3, 0);
            AutomapScreen.Res(g, g.Automap.Layout.Stones, 0, 0, 0);
            AutomapScreen.Res(g, g.Automap.Layout.Stones, 1, 0x180, 0);
            DrawDivider(g);
        }

        // ==== What stands on a cell ====

        /// <summary>The fixture that has the tree's symbol besides the layout's.</summary>
        const int OtherTree = 0x66;

        static bool On(PlacedObject o, int x, int y) => o.Col >> 16 == x && o.Row >> 16 == y;

        [PortedFrom("menzo-code2", "0x00038cf0, 0x00038d54")]
        static bool Friendly(int type) =>
            type >= 0x20 && type < 0x56 && type != 0x22 && (type < 0x24 || type > 0x26) && type != 0x42 && type != 0x43 || type >= 0x5a && type < 0x63;

        /// <summary>
        /// Only on the party's level: on a cell seen in this game its fixtures, floor items, a way to another place of the
        /// level, and friendly figures; on any cell the hostile figures in sight and near, or all while enemies are
        /// detected, and the party.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00010e70, 0x0001098c, 0x00010e3c")]
        [OriginalBug("B031", "a floor item's symbol took its place in the cell from the figure of the same number", "from the item", "0x00010f75")]
        [NotOriginal(NotOriginalKind.Addition, "the legend's symbol for a trap door stands on no cell in the original either")]
        public override void DrawCellObjects(GameState g, int x, int y, int row, int col)
        {
            var a = g.Automap;
            if (!a.Live) return;
            var l = a.Layout;
            var here = g.Here;
            bool seen = a.Cells[x + a.Width * y] < AutomapCells.Remembered;
            if (seen)
            {
                foreach (var f in here.Fixtures)
                    if (On(f, x, y)) AutomapScreen.Symbol(g, f.Type >= l.TreeFirst && f.Type <= l.TreeLast || f.Type == OtherTree ? AutomapScreen.TreeIcon : AutomapScreen.FixtureIcon, f, row, col);
                foreach (var i in here.FloorItems)
                    if (On(i, x, y)) AutomapScreen.Symbol(g, AutomapScreen.FloorItemIcon, i, row, col);
                var way = here.Objects.Find(x, y);
                if (here.Objects.IsExit(way) && way.Arg6 == g.Level) AutomapScreen.Res(g, l.CellPictures, AutomapScreen.TeleporterIcon, row, col);
                foreach (var m in here.Monsters)
                    if (!m.Absent && !m.Dead && Friendly(m.Type) && On(m, x, y)) AutomapScreen.Symbol(g, AutomapScreen.AllyIcon, m, row, col);
            }
            int partyX = g.PartyX >> 16, partyY = g.PartyY >> 16;
            bool near = Math.Abs(x - partyX) <= AutomapCells.VisibleRadius && Math.Abs(y - partyY) <= AutomapCells.VisibleRadius && (here.Data.WordAt(x + a.Width * y) & 0x40) != 0;
            if (near || g.DetectEnemies != 0)
                foreach (var m in here.Monsters)
                    if (!m.Absent && !m.Dead && g.TypeNumbered(m.Type).Hostile && On(m, x, y)) AutomapScreen.Symbol(g, AutomapScreen.MonsterIcon, m, row, col);
            if (partyX == x && partyY == y)
                AutomapScreen.DrawFacingMarker(g, row + (g.PartyX & 0xFFFF) / 0x2000, (g.PartyY & 0xFFFF) / 0x3333 + col);
        }

        // ==== The buttons ====

        // A button's picture, in the order of the original's table; the way to the areas and back share a place.
        enum Picture { AddNote, Notes, DeleteNote, Print, SaveFile, Exit, Areas, Back, PreviousLevel = 9, NextLevel, KeepMemory, ShowMemory }

        [PortedFrom("menzo-code2", "0x000666ec")]
        static readonly (int Row, int Col)[] Places =
        {
            (205, 246), (205, 281), (240, 246), (240, 281), (275, 263), (310, 246), (310, 281), (310, 281), (310, 281), (165, 246), (165, 295), (354, 247), (354, 290),
        };

        /// <summary>A button's part of the screen: rows and columns.</summary>
        const int ButtonRows = 39, ButtonCols = 40;

        [PortedFrom("menzo-code2", "0x00010750, 0x000107f0")]
        static void Draw(GameState g, Picture button, bool pressed)
        {
            int b = (int)button;
            var (row, col) = Places[b];
            var (down, up, first) = b < 5 ? (1, 6, 0) : b < 9 ? (2, 7, 5) : b < 11 ? (4, 8, 9) : (5, 9, 11);
            AutomapScreen.Res(g, pressed ? down : up, b - first, row, col);
        }

        static void Show(GameState g, Picture button, bool pressed)
        {
            Draw(g, button, pressed);
            var (row, col) = Places[(int)button];
            AutomapScreen.CopyToShown(g, row, col, ButtonRows, ButtonCols);
        }

        // The whole screen anew, on both pages.
        static void ShowAll(GameState g)
        {
            var a = g.Automap;
            AutomapScreen.DrawScreenFrame(g);
            AutomapScreen.RedrawWindow(g, a.OriginX, a.OriginY, AutomapCells.WindowCols, AutomapCells.WindowRows, true);
            Turn(g);
        }

        static void Turn(GameState g)
        {
            var pages = g.Screen.Pages;
            pages.ShowWithItem(pages.DrawPage);
            pages.DrawPage ^= 1;
        }

        /// <summary>
        /// A click. The right button scrolls by ten steps on an arrow and leaves everywhere else. The notes' two modes, the
        /// print and the file work on the party's level only, the modes only while the notes show. In the map of the areas
        /// only the way out, the way back and the areas themselves do something.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00012f8c")]
        [NotOriginal(NotOriginalKind.Addition, "print writes the same text file as the file's button, and both show the notice that it is written (the owner's decisions for S, 19. and 20.12.2026); " +
                                               "a button that works at once stands pressed for a tick, in the original as long as its work took")]
        public override IEnumerable<Request> Click(GameState g, int row, int col, int buttons)
        {
            var a = g.Automap;
            var map = Map(g);
            int button = Array.FindIndex(a.Layout.ButtonBoxes, b => row >= b.Row0 && row <= b.Row1 && col >= b.Col0 && col <= b.Col1);
            bool right = (buttons & Mouse.ButtonRight) != 0, arrow = button >= 0 && button < ButtonPreviousLevel;
            if (right && !arrow) button = ButtonExit;
            if (map.AreaView && button != ButtonExit && button != ButtonAreas)
            {
                if (row >= AutomapScreen.NoteRowFirst && row <= AutomapScreen.NoteRowLast && col >= AutomapScreen.NoteColFirst && col <= AutomapScreen.NoteColLast)
                    yield return Request.Call(ClickArea(g));
                yield break;
            }
            if (arrow)
            {
                a.ScrollCommand = 1 << (right ? button + 4 : button);
                yield break;
            }
            switch (button)
            {
                case ButtonPreviousLevel:
                case ButtonNextLevel:
                    yield return Request.Call(Press(g, button == ButtonNextLevel ? Picture.NextLevel : Picture.PreviousLevel));
                    AutomapScreen.ShowLevel(g, a.Level, button == ButtonNextLevel ? 1 : -1);
                    AutomapScreen.ShowWindow(g);
                    break;
                case ButtonAddNote:
                case ButtonDeleteNote:
                    if (!a.ShowNotes || !a.Live) break;
                    var mode = button == ButtonAddNote ? Picture.AddNote : Picture.DeleteNote;
                    Show(g, mode, true);
                    yield return Request.Call(button == ButtonAddNote ? AutomapScreen.NoteMode(g) : AutomapScreen.DeleteNoteMode(g));
                    Show(g, mode, false);
                    break;
                case ButtonToggleNotes:
                    a.ShowNotes = !a.ShowNotes;
                    Show(g, Picture.Notes, a.ShowNotes);
                    AutomapScreen.ShowWindow(g);
                    break;
                case ButtonPrint:
                case ButtonSaveFile:
                    if (!a.Live) break;
                    yield return Request.Call(Press(g, button == ButtonPrint ? Picture.Print : Picture.SaveFile));
                    if (AutomapPrint.SaveFile(g, g.Level)) AutomapScreen.ShowSaved(g);
                    break;
                case ButtonExit:
                    Show(g, Picture.Exit, true);
                    yield return Request.Call(AutomapScreen.Leave(g));
                    break;
                case ButtonAreas:
                    if (g.TestQuestFlag(AreasFlag) == 0) break;
                    yield return Request.Call(Press(g, map.AreaView ? Picture.Back : Picture.Areas));
                    map.AreaView = !map.AreaView;
                    map.Lit = -1;
                    ShowAll(g);
                    break;
                case ButtonKeepMemory:
                    yield return Request.Call(Press(g, Picture.KeepMemory));
                    if (a.Live) MenzoAutomap.Remember(g, g.Here);
                    break;
                case ButtonShowMemory:
                    map.ShowMemory = !map.ShowMemory;
                    Show(g, Picture.ShowMemory, map.ShowMemory);
                    AutomapCells.Load(g, a.Level);
                    AutomapScreen.ShowWindow(g);
                    break;
            }
        }

        static IEnumerable<Request> Press(GameState g, Picture button)
        {
            Show(g, button, true);
            yield return Request.Frame(1);
            Show(g, button, false);
        }

        // ==== The map of the areas ====

        /// <summary>An area on the map: where it lies when lit, which area it is, and where its plain picture lies.</summary>
        readonly struct Area
        {
            public readonly int Row, Col, Rows, Cols, Number, PlainRow, PlainCol;

            public Area(int row, int col, int rows, int cols, int number, int plainRow, int plainCol)
            {
                Row = row;
                Col = col;
                Rows = rows;
                Cols = cols;
                Number = number;
                PlainRow = plainRow;
                PlainCol = plainCol;
            }

            public bool Visited(GameState g) => (Map(g).Areas & 1 << Number) != 0;
        }

        // In the order they are tried.
        [PortedFrom("menzo-code2", "0x00066754, 0x000667ea")]
        static readonly Area[] Areas =
        {
            new Area(217, 36, 33, 24, 9, 218, 39), new Area(289, 69, 16, 40, 11, 289, 69), new Area(286, 162, 36, 56, 13, 288, 162), new Area(91, 25, 39, 64, 0, 93, 25),
            new Area(87, 87, 44, 56, 1, 88, 87), new Area(60, 85, 129, 152, 2, 88, 85), new Area(141, 47, 29, 48, 3, 141, 47), new Area(158, 31, 75, 136, 4, 158, 34),
            new Area(177, 162, 37, 64, 5, 177, 162), new Area(204, 177, 24, 56, 6, 205, 178), new Area(228, 185, 28, 48, 7, 228, 185), new Area(212, 55, 64, 176, 8, 212, 56),
            new Area(245, 13, 61, 96, 10, 247, 13), new Area(264, 102, 79, 128, 12, 264, 105), new Area(289, 40, 94, 192, 14, 291, 41),
        };

        /// <summary>A click in these rows and columns, on no area, lights every visited area until the next click.</summary>
        static readonly AutomapButton AllAreas = new AutomapButton(7, 160, 92, 240);

        const int EveryArea = -2;

        // The areas visited, each as its lit picture under its plain one; then the lit one's (all of them) on top.
        [PortedFrom("menzo-code2", "0x00013634, 0x000136e0")]
        static void DrawAreas(GameState g, int lit)
        {
            foreach (var a in Areas)
                if (a.Visited(g))
                {
                    AutomapScreen.Res(g, AreaLit + a.Number, 0, a.Row, a.Col);
                    AutomapScreen.Res(g, AreaPlain + a.Number, 0, a.PlainRow, a.PlainCol);
                }
            for (int i = 0; i < Areas.Length; i++)
                if ((i == lit || lit == EveryArea) && Areas[i].Visited(g)) AutomapScreen.Res(g, AreaLit + Areas[i].Number, 0, Areas[i].Row, Areas[i].Col);
        }

        static int AreaAt(GameState g, int row, int col) =>
            Array.FindIndex(Areas, a => a.Visited(g) && row >= a.Row && row < a.Row + a.Rows && col >= a.Col && col < a.Col + a.Cols);

        /// <summary>The visited area under the pointer lights up.</summary>
        [PortedFrom("menzo-code2", "0x0001378c")]
        public override void Pass(GameState g)
        {
            var map = Map(g);
            if (!map.AreaView) return;
            int at = AreaAt(g, g.Input.PointerRow, g.Input.PointerCol);
            if (at == map.Lit) return;
            map.Lit = at;
            DrawAreas(g, at);
            Turn(g);
        }

        /// <summary>A click on the area under the pointer goes back to the levels' map, at the area's first level or the next one after it the party has been in.</summary>
        [PortedFrom("menzo-code2", "0x00013974")]
        [OriginalBug("DF-E480", "one area lit up under the pointer but could not be clicked: its place in the table is 0, which the click took for none", "it is clicked like the others (the owner's choice, 23.12.2026)", "0x00013985")]
        [OriginalBug("DF-E485", "the area lit when the map of the areas was left stayed noted as lit: with the pointer still on it at the next look it stayed plain until the pointer had left it", "nothing is noted as lit when the map of the areas is left or opens", "0x00013974")]
        static IEnumerable<Request> ClickArea(GameState g)
        {
            var map = Map(g);
            int row = g.Input.PointerRow, col = g.Input.PointerCol, at = AreaAt(g, row, col);
            if (at >= 0)
            {
                map.AreaView = false;
                map.Lit = -1;
                AutomapScreen.ShowLevel(g, MenzoAutomap.FirstLevel(Areas[at].Number) - 1, 1);
                ShowAll(g);
                yield break;
            }
            if (row < AllAreas.Row0 || row > AllAreas.Row1 || col < AllAreas.Col0 || col > AllAreas.Col1) yield break;
            DrawAreas(g, EveryArea);
            Turn(g);
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0) yield return Request.Frame(1);
            DrawAreas(g, -1);
            Turn(g);
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
        }
    }
}
