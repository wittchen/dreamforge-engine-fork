// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: its own part of the automap screen (MemoryAutomapScreen): what stands on a cell, the places of its
// buttons, and the map of the areas. Rows come before columns, as in the original.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public sealed class MenzoAutomapScreen : MemoryAutomapScreen
    {
        /// <summary>The button that shows the areas, and the way back from them.</summary>
        public const int ButtonAreas = 12;

        // The pictures past the layout's base.
        const int AreaPicture = 0x1E, AreaLit = 0x1F, AreaPlain = 0x2E, AreaPanel = 0x3D;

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
            map.Lit = -1;
            if (g.TestQuestFlag(AreasFlag) == 0) map.AreaView = false;
            base.Opening(g);
        }

        protected override byte[] Classes(GameState g, LevelState level, byte[] memory) => MenzoAutomap.Classes(g, level, memory);

        public override bool HidesWindow(GameState g) => Map(g).AreaView;

        [PortedFrom("menzo-code2", "0x000119c4")]
        [OriginalBug("DF-E102", "the legend's tree is shown only on a level without a sky and hidden on a level with one, where the trees stand", "the tree is shown on a level with a sky (the owner's decision for S, 19.12.2026)", "0x000119c4")]
        protected override bool LegendHas(GameState g, int entry) => entry != g.Automap.Layout.LegendTree || g.Here.Data.Header.Sky != AutomapCells.NoSky;

        [PortedFrom("menzo-code2", "0x000119c4")]
        [OriginalBug("DF-E484", "going from the map of the areas back to the level's by the button left the stones of the border undrawn, so what the areas' picture had put there stayed", "the whole frame is drawn", "0x000119c4, 0x000133d8")]
        protected override void DrawPanel(GameState g)
        {
            if (Map(g).AreaView)
            {
                AutomapScreen.Res(g, AreaPicture, 0, 0, 0);
                DrawAreas(g, -1);
                AutomapScreen.Res(g, AreaPanel, 0, 0x14, 0xF4);
                return;
            }
            base.DrawPanel(g);
            if (g.TestQuestFlag(AreasFlag) != 0) Draw(g, Picture.Areas, false);
        }

        protected override void DrawSwitches(GameState g)
        {
            if (Map(g).AreaView)
            {
                Draw(g, Picture.Exit, false);
                Draw(g, Picture.Back, false);
            }
            else base.DrawSwitches(g);
        }

        // ==== What stands on a cell ====

        /// <summary>The fixture that has the tree's symbol besides the layout's.</summary>
        const int OtherTree = 0x66;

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

        [PortedFrom("menzo-code2", "0x000666ec")]
        static readonly (int Row, int Col)[] ButtonPlaces =
        {
            (205, 246), (205, 281), (240, 246), (240, 281), (275, 263), (310, 246), (310, 281), (310, 281), (310, 281), (165, 246), (165, 295), (354, 247), (354, 290),
        };

        protected override (int Row, int Col)[] Places => ButtonPlaces;
        protected override int ButtonRows => 39;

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

        /// <summary>A click. In the map of the areas only the way out, the way back and the areas themselves do something.</summary>
        [PortedFrom("menzo-code2", "0x00012f8c")]
        public override IEnumerable<Request> Click(GameState g, int row, int col, int buttons)
        {
            var map = Map(g);
            int button = ButtonAt(g, row, col, buttons);
            if (button == ButtonAreas)
            {
                if (g.TestQuestFlag(AreasFlag) == 0) yield break;
                yield return Request.Call(Press(g, map.AreaView ? Picture.Back : Picture.Areas));
                map.AreaView = !map.AreaView;
                map.Lit = -1;
                ShowAll(g);
            }
            else if (!map.AreaView || button == ButtonExit) yield return Request.Call(base.Click(g, row, col, buttons));
            else if (row >= AutomapScreen.NoteRowFirst && row <= AutomapScreen.NoteRowLast && col >= AutomapScreen.NoteColFirst && col <= AutomapScreen.NoteColLast)
                yield return Request.Call(ClickArea(g));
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
            while (Mouse.PollButtons(g) == 0 && !Keyboard.Back(g)) yield return Request.Frame(1);
            DrawAreas(g, -1);
            Turn(g);
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
        }
    }
}
