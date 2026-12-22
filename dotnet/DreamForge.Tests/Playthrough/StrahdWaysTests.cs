// SPDX-License-Identifier: GPL-3.0-only
// That the story's places can be walked to: the playthrough (StrahdPlaythroughTests) puts the party at a hundred places, so a
// door that stays shut, a dead exit or a switch without effect would not show there. Here a search over all levels
// (StrahdWays) starts where the opening leaves the party and goes by the game's own rules until nothing new is reached;
// what the story opens is a line in the table Story, each with what must be reached first. Then every figure, item,
// marked cell, lock, switch, exit and fixture the playthrough's sections use must be within reach, in the one state the
// levels have at the end. Three short ways walked frame by frame and click by click show that the search and the real walk agree.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public class StrahdWaysTests
    {
        static StrahdWays.StoryStep Step(string why, Func<StrahdWays, bool> ready, Action<StrahdWays> done) =>
            new StrahdWays.StoryStep { Why = why, Ready = ready, Done = done };

        static void Give(StrahdWays w, params int[] items) => w.Items.UnionWith(items);
        static void Set(StrahdWays w, params int[] flags) { foreach (int f in flags) w.G.SetQuestFlag(f); }
        static bool Has(StrahdWays w, params int[] items) => items.All(w.Items.Contains);

        static void Ended(StrahdWays w, int conversation, int flag)
        {
            var before = (uint[])w.G.QuestFlags.Clone();
            w.G.SetQuestFlag(flag);
            w.Run(StrahdConversations.Ended(w.G, conversation, before, new Out<int>()));
        }

        /// <summary>
        /// Everything the search takes as done without playing it, each with what must be within reach first; the section of the
        /// playthrough named plays it. Besides these lines it takes for granted, in every level:
        /// - a hostile figure falls where it stands (not type 0xf, which takes no harm, and not Strahd);
        /// - the small animals (types 0x4b, 0x4c, 0x51), points 1/65 of a cell wide, do not bar a way;
        /// - a living wall (type 0x21) within reach of a blow falls, and the game's own rule then opens its wall;
        /// - a film a marked cell starts does what the game's rule says (StrahdStory.SceneEffect), without being shown;
        /// - a figure or fixture is within reach when the draw list shows it near enough to click from at most two cells away.
        /// </summary>
        static List<StrahdWays.StoryStep> Story() => new List<StrahdWays.StoryStep>
        {
            Step("figure 33 of level 9 gives item 76 (Level9Relic)",
                 w => w.Figure(9, 0x33), w => { Give(w, 0x76); Set(w, 0x2d); }),
            Step("figure 25 of level 14 sees item 76: quest flag 39 brings figure 36 (CompanionsFoundAgain)",
                 w => Has(w, 0x76) && w.Figure(0x14, 0x25), w => Set(w, 0x1f, 0x39)),
            Step("figure 36 of level a brings the party to level 6 (FifteenPieces)",
                 w => w.Figure(0xa, 0x36), w => w.Transport(0xa, 107, 109, () => Ended(w, 0x14, 0x26))),
            Step("figure 34 of level 6 gives items 72 and 7a and drops 94 (FifteenPieces)",
                 w => w.Figure(6, 0x34), w => { Give(w, 0x72, 0x7a, 0x94); Set(w, 0x42, 0x2f); }),
            Step("figure 32 of level 15 sends the party off: film 6 (Mansion)",
                 w => w.Figure(0x15, 0x32), w => { Set(w, 0x24); w.Transport(0x15, 32, 15, () => w.Run(StrahdStory.SceneEffect(w.G, 6))); }),
            Step("figure 42 of level 14, there once level b was entered, gives item 7b for all fifteen pieces 75 of level 6 (PiecesPaid)",
                 w => w.Figure(0x14, 0x42) && w.AllItems(6, 0x75), w => { Give(w, 0x7b); Set(w, 0x2b); }),
            Step("item 7b used: the mirrors carry the party (Mirrors)",
                 w => Has(w, 0x7b), w => { Set(w, 0x3e); w.TryAllAgain(); }),
            Step("figure 3d of level 5 stands in the way; it joins and is gone (Level5AndVladislav)",
                 w => w.Figure(5, 0x3d), w => Set(w, 0xc)),
            Step("the pick 65 used on the marked ground of level b brings up key 71 (TheWallOpens)",
                 w => Has(w, 0x65) && w.Entered(0xb, 3, 120), w => w.InLevel(0xb, 3, 120, () => w.Run(StrahdStoryItems.DigWithPick(w.G)), "the pick")),
            Step("figure 41 of level a takes item a0: the wall (73, 113) goes (TheWallOpens)",
                 w => Has(w, 0xa0) && w.Figure(0xa, 0x41), w => w.InLevel(0xa, 70, 114, () => Ended(w, 0x1f, 0x3f), "figure 41")),
            Step("figure 35 of level 3 takes item 7d and goes, its fixture 4e turns into items (Level4And3)",
                 w => Has(w, 0x7d) && w.Figure(3, 0x35), w => { Set(w, 0x48, 0x2e); w.InLevel(3, 23, 20, () => w.Run(StrahdConversations.DissolveFixture(w.G)), "figure 35"); }),
            Step("dust 7c before the figures 3b and 3c of level 8: figure f leaves the way from level f to level 3 (GhostsAndDust)",
                 w => Has(w, 0x7c) && w.Figure(8, 0x3b) && w.Figure(8, 0x3c), w => Set(w, 0x35, 0x36, 0x28, 0x29)),
            Step("the tome 35 with the pieces 61 to 64 before figure 39 of level 1: figure 2a comes (TomeOfEvil)",
                 w => Has(w, 0x35, 0x61, 0x62, 0x63, 0x64) && w.Figure(1, 0x39), w => Set(w, 0, 1, 2, 3, 0x2c)),
            Step("figure 2a of level 1 gives item 9d (RodOfRebirth)",
                 w => w.Figure(1, 0x2a), w => { Give(w, 0x9d); Set(w, 0x37); }),
            Step("the rod 49 before the fixture 9b of level 0: it goes, figure 2c comes (RodOfRebirth)",
                 w => Has(w, 0x49) && w.Fixture(0, 0x9b), w => w.InLevel(0, 31, 15, () => w.Run(StrahdStoryItems.RodOfRebirth(w.G)), "the rod")),
            Step("figure 2c of level 0 gives item 6f (RodOfRebirth)",
                 w => w.Figure(0, 0x2c), w => { Give(w, 0x6f); Set(w, 0x41); }),
            Step("the possession: begun on (22, 93) of level a, figure 12 of level f struck down, ended on the way to level 8, gives item 70 (Possession)",
                 w => w.Entered(0xa, 22, 93) && w.Figure(0xf, 0x12, orAway: true) && w.ExitTaken(0xf, 9, 49), w => { Give(w, 0x70); Set(w, 0x3d); }),
            Step("figure 50 of level 18, there by night, struck down (SpecialScrolls)",
                 w => w.Figure(0x18, 0x50, orAway: true), w => Set(w, 0x43)),
            Step("the scrolls 114, 115 and 128 before figure 37 of level 1e give item 9b (SpecialScrolls)",
                 w => w.G.TestQuestFlag(0x43) == 1 && Has(w, 0x114, 0x115, 0x128) && w.Figure(0x1e, 0x37), w => { Give(w, 0x9b); Set(w, 0x32, 0x33, 0x34, 0x27, 0x59); }),
            Step("the four markers 89 of the levels 10 and 11 on their goal cells give item 73 (SeedPuzzle)",
                 w => w.AllItems(0x10, 0x89) && w.AllItems(0x11, 0x89) && Goals.All(c => w.Entered(0x10, c.col, c.row)), w => { Give(w, 0x73); Set(w, StrahdStoryItems.SeedPuzzleSolved); }),
            Step("Irmgarde, figure 52 of level 18, breaks the wall (54, 18) of level 5 (IrmgardesWall)",
                 w => w.Figure(0x18, 0x52) && w.Entered(5, 54, 19), w => w.InLevel(5, 54, 19, () => IrmgardeBreaksTheWall(w), "Irmgarde")),
            Step("the cell (68, 52) of level 1d brings Strahd back (StrahdReturnsAndFalls)",
                 w => w.Entered(0x1d, 68, 52), w => Set(w, 0x3a)),
            Step("Strahd struck down with item 73: he drops item 74 (StrahdReturnsAndFalls)",
                 w => Has(w, 0x73) && w.Figure(0x1d, 8), w => w.InLevel(0x1d, 76, 52, () => StrahdFalls(w), "Strahd")),
        };

        static readonly (int col, int row)[] Goals = { (13, 19), (11, 21), (13, 23), (15, 21) };

        static void IrmgardeBreaksTheWall(StrahdWays w)
        {
            var g = w.G;
            g.Dialogue.Script = new ushort[] { 5 };     // her number among the companions
            g.Dialogue.Pc = 0;
            Assert.That(Companions.JoinFreeSlot(g), Is.True, "a free place for Irmgarde");
            Assert.That(StrahdStory.IrmgardeBreaksWall(g), Is.True, "Irmgarde breaks the wall");
            StrahdParty.Leave(g, StrahdParty.FindNpc(g, "IRMGARDE"));
        }

        static void StrahdFalls(StrahdWays w)
        {
            var strahd = w.G.Here.Monsters.First(m => m.Type == 8 && !m.Absent);
            w.G.Story.MonsterDied(strahd);
            strahd.Hp = 0;
            strahd.Absent = true;
            w.Run(w.G.Story.DeathScripts(strahd));
        }

        // ---- the places of the sections

        /// <summary>Figures talked to or struck down: level, type, cell.</summary>
        static readonly (int level, int type, int col, int row)[] Figures =
        {
            (0x17, 0x22, 20, 21), (0x17, 0x27, 54, 56), (0x18, 0x52, 25, 2), (0x18, 0x44, 21, 59), (0x18, 0x50, 58, 38),
            (0x14, 0x30, 5, 11), (0x14, 0x25, 13, 8), (0x14, 0x42, 12, 9), (0x14, 0x43, 5, 28), (0x14, 0x2f, 14, 9),
            (0x19, 0x24, 31, 12), (0x19, 0x3f, 10, 5), (0x19, 0x18, 47, 11), (0x19, 0x18, 47, 13), (0x19, 0x18, 47, 14),
            (0x15, 0x2d, 32, 11), (0x15, 0x32, 32, 15), (9, 0x31, 22, 66), (9, 0x33, 1, 65),
            (0xa, 0x28, 93, 69), (0xa, 0x26, 91, 44), (0xa, 0x45, 81, 103), (0xa, 0x46, 35, 59), (0xa, 0x38, 105, 22), (0xa, 0x41, 70, 114), (0xa, 0x36, 107, 109), (0xa, 0x18, 93, 9),
            (7, 0x21, 40, 34), (6, 0x34, 60, 2), (6, 0x36, 62, 1), (8, 0x2e, 54, 28), (8, 0x3b, 61, 54), (8, 0x3c, 57, 54), (0xf, 0x12, 12, 14),
            (5, 0x3d, 21, 49), (3, 0x35, 23, 20), (1, 0x29, 15, 12), (1, 0x39, 27, 13), (1, 0x2a, 15, 12), (0, 0x2c, 31, 15),
            (0x1b, 0x40, 5, 2), (0x1e, 0x37, 1, 9), (0x1d, 8, 76, 52),
        };

        /// <summary>Items picked up: level and type (every one of that type that lies there).</summary>
        static readonly (int level, int type)[] FloorItems =
        {
            (0x17, 0x38), (0x15, 0xea), (0x15, 0x8e), (0xc, 0x8c), (0xc, 0x98), (0xa, 0x65), (0xa, 0x77), (0xa, 0x9e), (0xb, 0x71), (7, 0xa0), (6, 0x75), (0xe, 0x8b),
            (8, 0x7c), (5, 0x8f), (5, 0x4b), (4, 0x7d), (3, 0x5c), (1, 0x35), (1, 0x113), (1, 0x128), (0, 0x61), (0, 0x62), (0, 0x63), (0, 0x64), (0, 0x79), (0, 0x114), (0, 0x115),
            (0xf, 0x49), (0x10, 0x89), (0x11, 0x89), (2, 0xe6), (2, 0xe7), (0x1d, 0x74),
        };

        /// <summary>Items a figure, a film or the puzzle gives (the steps above).</summary>
        static readonly int[] GivenItems = { 0x76, 0x73, 0x72, 0x7a, 0x7b, 0x6e, 0x6f, 0x70, 0x9b, 0x9d };

        /// <summary>Cells stepped on: marked cells, the ground dug up, the goal cells of the puzzle, the way past an illusion and a broken wall, where films and figures leave the party.</summary>
        static readonly (int level, int col, int row)[] Cells =
        {
            (0x17, 9, 45), (0x19, 56, 18), (0x19, 27, 17), (0x19, 23, 17), (0x15, 28, 12), (0xc, 22, 19), (0xc, 21, 56), (0xc, 18, 22), (0xc, 33, 18), (1, 14, 31), (1, 14, 26),
            (0xa, 7, 84), (0xa, 16, 79), (0xa, 51, 55), (0xa, 80, 22), (0xa, 43, 82), (0xa, 49, 95), (0xa, 49, 94), (0xa, 43, 98), (0xa, 22, 93), (0xa, 73, 113), (0xa, 78, 113),
            (0xb, 3, 121), (0xb, 3, 120), (0xb, 3, 119), (0xb, 22, 91), (0xb, 2, 65), (7, 40, 35), (0, 31, 16), (5, 54, 19), (5, 54, 18), (5, 52, 9), (0x1d, 68, 52),
            (0x10, 13, 19), (0x10, 11, 21), (0x10, 13, 23), (0x10, 15, 21), (0x12, 40, 1), (6, 60, 4), (0xc, 23, 23), (0x11, 13, 35), (0x1f, 33, 2), (0x18, 38, 55),
        };

        /// <summary>Doors, switches and locks used by a click.</summary>
        static readonly (int level, int col, int row)[] Clicked = { (0x15, 27, 12), (0xa, 93, 8), (7, 41, 37), (0xe, 14, 18) };

        /// <summary>Exits taken: a teleporter's cell, or that of a fixture that moves the party (levels a and 5).</summary>
        static readonly (int level, int col, int row)[] Exits =
        {
            (0xa, 91, 9), (7, 40, 41), (6, 6, 63), (0xa, 49, 94), (5, 21, 63), (0x12, 78, 50), (0xf, 9, 49), (5, 55, 9),
        };

        /// <summary>Fixtures clicked or used something on.</summary>
        static readonly (int level, int type, int col, int row)[] Fixtures = { (0, 0x9b, 31, 15), (0xb, 0x6e, 2, 117) };

        static StrahdWays searched;

        /// <summary>The search from where the opening leaves the party, made once for all tests here.</summary>
        static StrahdWays Searched(out List<StrahdWays.StoryStep> story)
        {
            story = steps;
            if (searched != null) return searched;
            var p = StrahdPlayer.QuickStart();
            Sections.Opening(p);
            Assert.That((p.G.Level, p.G.PartyX >> 16, p.G.PartyY >> 16), Is.EqualTo((0x17, 9, 58)), "where the opening leaves the party");
            var w = new StrahdWays(p.G);
            w.Search(story = steps = Story());
            w.KeepWhatStaysInReach(0x17, 9, 58);
            return searched = w;
        }

        static List<StrahdWays.StoryStep> steps;

        [Test]
        public void EveryPlaceOfTheStoryCanBeWalkedTo()
        {
            var w = Searched(out var story);
            var missing = new List<string>();
            int asked = 0;
            void Check(bool ok, int level, int col, int row, string what)
            {
                asked++;
                if (!ok) missing.Add($"level {level:x} ({col}, {row}): {what}; {w.Nearest(level, col, row)}");
            }
            foreach (var (level, type, col, row) in Figures) Check(w.Usable(level, SpriteKind.Monster, type, col, row), level, col, row, $"figure {type:x}");
            foreach (var (level, type) in FloorItems)
            {
                asked++;
                var lying = w.OutOfReach(level, type);
                if (lying == null) missing.Add($"level {level:x}: no item {type:x} lies there");
                else foreach (var (col, row) in lying) missing.Add($"level {level:x} ({col}, {row}): item {type:x}; {w.Nearest(level, col, row)}");
            }
            foreach (int item in GivenItems) { asked++; if (!w.Items.Contains(item)) missing.Add($"item {item:x} is never given"); }
            foreach (var (level, col, row) in Cells) Check(w.Entered(level, col, row), level, col, row, "cell");
            foreach (var (level, col, row) in Clicked) Check(w.Used(level, col, row), level, col, row, "door, switch or lock");
            foreach (var (level, col, row) in Exits) Check(w.ExitTaken(level, col, row), level, col, row, "exit");
            foreach (var (level, type, col, row) in Fixtures) Check(w.WasUsable(level, type, col, row), level, col, row, $"fixture {type:x}");
            foreach (var step in story.Where(s => !s.Taken)) missing.Add($"never ready: {step.Why}");
            TestContext.Out.WriteLine($"{w.Levels.Count()} levels, {asked} places, {story.Count} steps of the story; cells in reach by level: " + string.Join(" ", w.Levels.Select(l => $"{l.level:x}:{l.cells}")));
            Assert.That(missing, Is.Empty, string.Join("\n", missing));
        }

        // ---- the search against the real walk

        /// <summary>
        /// From where the opening leaves the party: into the house of level 0x17, the switch (12, 42) opens the hidden door (11, 43) to
        /// level 0x13, the switch (2, 8) there its door (3, 7), and the exit (3, 12) leads back.
        /// </summary>
        [Test]
        public void TheFirstHiddenDoorWalked()
        {
            var w = Searched(out _);
            var p = StrahdPlayer.QuickStart();
            Sections.Opening(p);
            p.Section = "first hidden door";
            p.WalkTheWay(w, (0x17, 11, 42));
            Assert.That(p.HiddenDoorShut(11, 43), Is.True, "first hidden door: shut before the switch");
            p.ClickFromHere(12, 42, p.G.Clicks.InSwitchArea, "switch");
            p.WalkTo(w, 0x17, 11, 43);
            Assert.That((p.G.Level, p.G.PartyX >> 16, p.G.PartyY >> 16), Is.EqualTo((0x13, 3, 10)), "first hidden door: it leads to level 13");
            p.WalkTheWay(w, (0x13, 3, 8));
            Assert.That(p.G.Here.Objects.DoorState(3, 7), Is.Not.EqualTo(0), "first hidden door: the door (3, 7) is shut");
            p.ClickFromHere(2, 8, p.G.Clicks.InSwitchArea, "switch");
            p.WalkTheWay(w, (0x13, 3, 4));
            p.WalkTheWay(w, (0x17, 11, 44));
        }

        /// <summary>
        /// Level 0xb by its exit (94, 11) to level 0xa, the switch (93, 8), the exit (91, 9) behind it to level 7, and the lock (41, 37)
        /// with key 0x71, which opens the door to the cell (40, 35).
        /// </summary>
        [Test]
        public void TheWayToTheLockedDoorWalked()
        {
            var w = Searched(out _);
            var p = StrahdPlayer.QuickStart();
            p.Section = "locked door";
            p.Go(0xb, 94, 14, 180);
            p.WalkTheWay(w, (0xa, 93, 10));
            Assert.That(p.G.Here.Data.WordAt(9 * p.G.Here.Data.Width + 92) & 0x3f, Is.Not.EqualTo(0), "locked door: the wall before the switch");
            p.ClickFromHere(93, 8, p.G.Clicks.InSwitchArea, "switch");
            p.WalkTheWay(w, (7, 40, 37));
            Assert.That(p.G.Here.Objects.DoorState(40, 36), Is.Not.EqualTo(0), "locked door: shut before the key");
            p.G.SetHeldItem(0x71, 1);
            p.ClickFromHere(41, 37, p.G.Clicks.InKeyhole, "keyhole");
            p.G.SetHeldItem(-1, 0);
            p.WalkTheWay(w, (7, 40, 35));
        }

        /// <summary>From level 0xb by its exit (22, 22) through level 0x15, whose doors open by a click, to the cell (28, 12) and on to the document's room at (23, 4).</summary>
        [Test]
        public void DoorsClickedOpenOnTheWay()
        {
            var w = Searched(out _);
            var p = StrahdPlayer.QuickStart();
            p.Section = "doors";
            p.Go(0xb, 20, 22, 270);
            p.WalkTheWay(w, (0x15, 28, 12));
            p.WalkTheWay(w, (0x15, 23, 4));
            Assert.That(p.DoorsClicked, Is.GreaterThanOrEqualTo(2), "doors: opened on the way");
        }
    }

    /// <summary>The player walking: turned by the mouse, forward by the move panel's arrow, frame by frame, never put anywhere.</summary>
    public sealed partial class StrahdPlayer
    {
        const int ArrowCol = 160, ArrowRow = 340;
        /// <summary>So near (16.16, both axes) a point counts as come to: half the slowest step.</summary>
        const int Near = 0x780;

        /// <summary>Doors the player had to click open while walking.</summary>
        public int DoorsClicked { get; private set; }

        /// <summary>Walks the way the search knows from where the party stands to a cell; every cell on it must be one the search entered.</summary>
        public void WalkTheWay(StrahdWays w, (int level, int col, int row) to)
        {
            var here = (G.Level, G.PartyX >> 16, G.PartyY >> 16);
            var way = w.Way(here, to);
            Assert.That(way, Is.Not.Null, $"{Section}: the search knows a way from {here} to {to}");
            for (int k = 0; k < way.Count; k++)
            {
                if (way[k].level != G.Level) Assert.Fail($"{Section}: the way goes on in level {way[k].level:x} at step {k} of {way.Count} ({State()})");
                WalkToPoint(w, way[k].x, way[k].y);
            }
            Assert.That((G.Level, G.PartyX >> 16, G.PartyY >> 16), Is.EqualTo(to), $"{Section}: the end of the way ({State()})");
        }

        /// <summary>Walks straight to the middle of a cell of this level, or until the party is taken elsewhere on the way.</summary>
        public void WalkTo(StrahdWays w, int level, int col, int row)
        {
            Assert.That(G.Level, Is.EqualTo(level), $"{Section}: in level {level:x}");
            WalkToPoint(w, col << 16 | PartyMotion.CellCentre, row << 16 | PartyMotion.CellCentre);
        }

        void WalkToPoint(StrahdWays w, int x, int y)
        {
            int level = G.Level, doors = 0;
            for (int f = 0; f < 200; f++)
            {
                ClearTheWay();
                int dx = x - G.PartyX, dy = y - G.PartyY;
                if (Math.Abs(dx) <= Near && Math.Abs(dy) <= Near) return;
                TurnTo((int)Math.Round(Math.Atan2(-(double)dx, dy) * 180 / Math.PI));
                int col = x >> 16, row = y >> 16;
                if (G.Here.Objects.DoorAt(col, row) != null && G.Here.Objects.DoorState(col, row) != 0 && (G.PartyX >> 16, G.PartyY >> 16) != (col, row))
                {
                    Assert.That(doors++, Is.LessThan(3), $"{Section}: the door ({col}, {row}) opens for a click ({State()})");
                    Frames(1);
                    Click(ViewCol, ViewRow);
                    for (int k = 0; k < 30 && G.Here.Objects.DoorState(col, row) != 0; k++) Frames(1);
                    if (G.Here.Objects.DoorState(col, row) == 0) DoorsClicked++;
                    continue;
                }
                Advance(0, new[] { InputEvent.Pointer(1, ArrowCol, ArrowRow) });
                Frames(1);
                Advance(0, new[] { InputEvent.Pointer(0, ArrowCol, ArrowRow) });
                Frames(1);
                if (Busy) Settle();
                if (G.Level != level || Math.Abs(G.PartyX - x) > 3 << 16 || Math.Abs(G.PartyY - y) > 3 << 16) return;     // an exit
                Assert.That(w.Entered(level, G.PartyX >> 16, G.PartyY >> 16), Is.True, $"{Section}: the search knows the cell the party walks into ({State()})");
            }
            Assert.Fail($"{Section}: the party comes to ({x >> 16}, {y >> 16}) ({State()})");
        }

        void TurnTo(int angle)
        {
            int turn = ((angle - G.Facing) % 360 + 540) % 360 - 180;
            if (turn != 0) Advance(0, new[] { InputEvent.Turn(turn * 100) });
        }

        /// <summary>The hostile figures of the level struck down and the small animals gone, as the search takes them (on the state: the fights are the combat tests').</summary>
        void ClearTheWay()
        {
            foreach (var m in G.Here.Monsters)
                if (!m.Absent && (StrahdHooks.IsHostileType(m.Type) || G.TypeNumbered(m.Type).Radius <= 1)) { m.Hp = 0; m.Absent = true; }
        }

        /// <summary>A click on the switch or the keyhole of cell (<paramref name="col"/>, <paramref name="row"/>) from where the party stands, turned to it.</summary>
        public void ClickFromHere(int col, int row, Func<int, int, int, bool> area, string what)
        {
            var record = G.Here.Objects.Find(col, row);
            int flags = record.Flags;
            TurnTo((int)Math.Round(Math.Atan2(-(double)((col << 16 | 0x8000) - G.PartyX), (row << 16 | 0x8000) - G.PartyY) * 180 / Math.PI));
            Frames(2);
            ClickWall(col, row, area, what);
            Assert.That(record.Flags, Is.Not.EqualTo(flags), $"{Section}: the {what} of ({col}, {row}) takes the click ({State()})");
            Frames(20);
            if (Busy) Settle();
        }
    }
}
