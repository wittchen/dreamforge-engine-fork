// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: its own part of the automap screen (MemoryAutomapScreen): the legend's rule, the places of its buttons and
// what stands on a cell. The map of the areas that Menzoberranzan has is still in the original's program, but nothing opens it.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public sealed class ProphetAutomapScreen : MemoryAutomapScreen
    {
        protected override byte[] Classes(GameState g, LevelState level, byte[] memory) => ProphetAutomap.Classes(g, level, memory);

        /// <summary>The legend's entry for the cells that harm, which the levels under the open sky do not have.</summary>
        const int HazardEntry = 9;

        [PortedFrom("prophet-code2", "0x00011cbc")]
        protected override bool LegendHas(GameState g, int entry) => entry != HazardEntry || !ProphetFigures.FarSight(g.Level);

        // The seventh to the ninth stand for nothing here.
        [PortedFrom("prophet-code2", "0x00082a1c")]
        static readonly (int Row, int Col)[] ButtonPlaces =
        {
            (205, 246), (205, 281), (240, 246), (240, 281), (275, 263), (310, 263), (310, 263), (310, 281), (310, 281), (165, 246), (165, 295), (354, 247), (354, 290),
        };

        protected override (int Row, int Col)[] Places => ButtonPlaces;
        protected override int ButtonRows => 42;

        [PortedFrom("prophet-code2", "0x00011cbc")]
        protected override void DrawSwitches(GameState g)
        {
            base.DrawSwitches(g);
            Draw(g, Picture.Exit, false);
        }

        // ==== The choice of a cell ====

        /// <summary>
        /// While a spell asks for a cell (<see cref="ProphetHooks.PicksCell"/>), a click on the map picks it and leaves: floor the
        /// map shows, not its first row or column, with no fixture and no figure on it, dead and absent ones too. Any other beeps.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00013570, 0x000132a4")]
        public override IEnumerable<Request> Click(GameState g, int row, int col, int buttons)
        {
            const int cellRows = 8, cellCols = 5;
            var hooks = (ProphetHooks)g.Story;
            if (!hooks.PicksCell || (buttons & Mouse.ButtonRight) != 0 || ButtonAt(g, row, col, buttons) >= 0 || row < 6 || row > 394 || col < 4 || col > 240)
            {
                yield return Request.Call(base.Click(g, row, col, buttons));
                yield break;
            }
            var a = g.Automap;
            int x = (row - 6) / cellRows + a.OriginX, y = (col - 4) / cellCols + a.OriginY;
            if (x > 0 && y > 0 && x < a.Width && y < a.Height && IsFloor(a.Cells[x + a.Width * y]) && g.Levels.TryGetValue(a.Level, out var level)
                && !level.Fixtures.Exists(f => On(f, x, y)) && !level.Monsters.Exists(m => On(m, x, y)))
            {
                hooks.PickedCell = (a.Level, y, x);
                yield return Request.Call(AutomapScreen.Leave(g));
            }
            else g.Events.Post(GameEventKind.Beep);
        }

        static bool IsFloor(byte c) => c == ProphetAutomap.Floor || c == ProphetAutomap.HazardFloor || c == ProphetAutomap.EdgeFloor;

        // ==== What stands on a cell ====

        /// <summary>The symbol of a pit that opens.</summary>
        const int PitIcon = AutomapScreen.TrapDoorIcon;

        // A figure that the party takes for a fixture as long as it does not see what is hidden.
        [PortedFrom("prophet-code2", "0x00044948, 0x000444fc")]
        static bool TakenForFixture(GameState g, PlacedObject m) => !m.Absent && ProphetConversations.IsAnimalType(m.Type) && !ProphetConversations.UnderstandsAnimals(g);

        public override bool HasMark(GameState g, int x, int y) => g.Automap.Live && g.Here.Monsters.Exists(m => On(m, x, y) && TakenForFixture(g, m));

        [PortedFrom("prophet-code2", "0x000110a4")]
        static bool IsPit(GameState g, CellRecord r) => r != null && r.Kind == g.LevelLayout.PitKind && r.Position != 0 && r.Drawn;

        /// <summary>
        /// Only on the party's level: on a cell seen in this game its fixtures, floor items, a way to another place of the
        /// level, a pit, and the figures to talk to or that wander; on any cell the hostile figures the map may show
        /// (<see cref="Shows"/>), and the party.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000110d8, 0x00010960, 0x00010ad8, 0x00011070, 0x00010c4c")]
        [OriginalBug("B031", "a floor item's symbol took its place in the cell from the figure of the same number", "from the item", "0x000110d8")]
        [OriginalBug("DF-E486", "a figure taken for a fixture had its symbol at the place in the cell of the fixture of the same number, one with no higher number than a fixture on the same cell had none, and one that was gone still had one",
                     "each has its symbol where it stands, as long as it is there (the owner's decision, 23.12.2026)", "0x000110d8, 0x00010960")]
        public override void DrawCellObjects(GameState g, int x, int y, int row, int col)
        {
            var a = g.Automap;
            if (!a.Live) return;
            var l = a.Layout;
            var here = g.Here;
            if (a.Cells[x + a.Width * y] < AutomapCells.Remembered)
            {
                foreach (var f in here.Fixtures)
                    if (On(f, x, y)) AutomapScreen.Symbol(g, AutomapScreen.FixtureIcon, f, row, col);
                foreach (var m in here.Monsters)
                    if (On(m, x, y) && TakenForFixture(g, m)) AutomapScreen.Symbol(g, AutomapScreen.FixtureIcon, m, row, col);
                foreach (var i in here.FloorItems)
                    if (On(i, x, y)) AutomapScreen.Symbol(g, AutomapScreen.FloorItemIcon, i, row, col);
                var record = here.Objects.Find(x, y);
                if (here.Objects.IsExit(record) && record.Arg6 == g.Level) AutomapScreen.Res(g, l.CellPictures, AutomapScreen.TeleporterIcon, row, col);
                if (IsPit(g, record)) AutomapScreen.Res(g, l.CellPictures, PitIcon, row, col);
                foreach (var m in here.Monsters)
                    if (On(m, x, y) && !m.Absent && !m.Dead && (ProphetConversations.Speaks(m.Type) || (m.Flags & PlacedObject.ErraticBit) != 0) && !TakenForFixture(g, m))
                        AutomapScreen.Symbol(g, AutomapScreen.AllyIcon, m, row, col);
            }
            foreach (var m in here.Monsters)
                if (On(m, x, y) && Shows(g, m)) AutomapScreen.Symbol(g, AutomapScreen.MonsterIcon, m, row, col);
            if (g.PartyX >> 16 == x && g.PartyY >> 16 == y)
                AutomapScreen.DrawFacingMarker(g, row + (g.PartyX & 0xFFFF) / 0x2000, (g.PartyY & 0xFFFF) / 0x3333 + col);
        }

        /// <summary>
        /// Whether the map shows a hostile figure: every one while enemies are detected, the undead while those are, but for the types that escape it; one that
        /// nobody sees wherever it is, once the party sees what is hidden; the others in sight and near, unless they hide in the ground.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00010b1c")]
        [OriginalBug("DF-E100", "while Detect Undead runs (and Detect Enemies does not) the map shows the undead only, as in S",
                     "the hostile figures in sight and near show also while the undead are detected (the owner's decision for S, 19.12.2026)", "0x00010b1c")]
        public static bool Shows(GameState g, PlacedObject m)
        {
            if (m.Absent || !ProphetFigures.Hostile(g, m)) return false;
            if (g.DetectEnemies != 0) return true;
            var type = g.TypeNumbered(m.Type);
            if (g.DetectUndead != 0 && (type.Abilities & ProphetFigures.UndeadAbility) != 0 && (type.Resistance & DrawList.NoLabel) == 0) return true;
            if ((m.Flags & ProphetFigures.InvisibleBit) != 0) return ProphetConversations.UnderstandsAnimals(g);
            return (m.Flags & ProphetFigures.HiddenBit) == 0 && (g.Here.Data.WordAt(m.Cell) & 0x40) != 0
                && Math.Abs((m.Col >> 16) - (g.PartyX >> 16)) <= AutomapCells.VisibleRadius && Math.Abs((m.Row >> 16) - (g.PartyY >> 16)) <= AutomapCells.VisibleRadius;
        }
    }
}
