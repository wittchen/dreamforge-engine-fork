// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan played: its world from the save, run by its main loop as SimulationHost runs it, with keys and mouse as
// the only means. A walk through the start level, every level entered once, and the things a player does with a door, a
// switch, an exit and an item. Where a case starts is set on the state (the party put at a place).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoRoundTests
    {
        static readonly GameProfile Menzo = Menzoberranzan.Profile;

        readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();
        LevelsFile levels;
        GameState g;
        SequenceRunner runner;

        // As SimulationHost.Begin starts a game, also over a running one (a save loaded): the level file is the same.
        [SetUp]
        public void Start()
        {
            byte[] Read(string name) => files.TryGetValue(name, out var b) ? b : files[name] = File.ReadAllBytes(GameData.Require(Menzo.Key, name));
            levels ??= LevelsFile.Open(GameData.Require(Menzo.Key, "LEVELS.DAT"));
            g = GameWorld.Create(Menzo, levels, Read);
            g.Clock.BootTicksAtZero = 0x12345;
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Open(GameData.RequireSave(Menzo.Key), Menzo.Saves)));
            runner = new SequenceRunner(Menzo.World.Loop(g), g);
            runner.Advance(0, null);
        }

        // ---- the player ----

        // A page that opens on the way (a member who says something) is clicked away.
        void Frames(int n, Action each = null)
        {
            for (int i = 0; i < n || g.Screen.PageOpen && i < n + 40; i++)
            {
                if (g.Screen.PageOpen) runner.Advance(0, new[] { InputEvent.Pointer(g.Input.Buttons == 0 ? Mouse.ButtonLeft : 0, 160, 132) });
                runner.Advance(MenzoMainLoop.FrameTicks, null);
                each?.Invoke();
            }
        }

        bool Until(Func<bool> done, int max = 60)
        {
            for (int i = 0; i < max && !done(); i++) Frames(1);
            return done();
        }

        void Down(params int[] keys) => runner.Advance(0, keys.Select(InputEvent.KeyDown).ToArray());
        void Up(params int[] keys) => runner.Advance(0, keys.Select(InputEvent.KeyUp).ToArray());

        void Click(int col, int row, int buttons, int kind = 0, int index = -1)
        {
            var press = new List<InputEvent>();
            if (kind != 0) press.Add(InputEvent.SightHit(kind, index));
            press.Add(InputEvent.Pointer(buttons, col, row));
            runner.Advance(0, press);
            runner.Advance(0, new[] { InputEvent.Pointer(0, col, row) });
            Frames(2);
        }

        // ---- the places ----

        static readonly (int X, int Y)[] Ahead = { (0, 1), (-1, 0), (0, -1), (1, 0) };     // the facings 0, 90, 180, 270

        static int Middle(int cell) => cell << 16 | 0x8000;

        void Enter(int level)
        {
            if (level != g.Level) TestWorld.RunClicking(g, LevelEntry.Enter(g, level));
        }

        void Put(int x, int y, int facing)
        {
            g.PartyX = Middle(x);
            g.PartyY = Middle(y);
            g.Facing = facing;
            PartyMotion.ForgetCell(g);
            Frames(1);
        }

        // An open cell without a record that does something where the party can stand (in the levels of passable cells only, a passable one).
        bool Free(int x, int y)
        {
            var lv = g.Here.Data;
            return x >= 0 && y >= 0 && x < lv.Width && y < lv.Height && (lv.At(x, y).IsOpen || g.Numbers.PassableOnlyLevels.Contains(g.Level)) && (g.Here.Objects.Find(x, y)?.Kind ?? 0) == 0
                   && TestWorld.CanStandAt(g, Middle(y), Middle(x), -1) != 0;
        }

        // The walls that carry a switch are seen from the cell their record's side looks at.
        static int FacingTo(CellRecord r) => new[] { 270, 180, 90, 0 }[r.Face];

        IEnumerable<(int X, int Y, int Facing)> Before(int x, int y) =>
            Enumerable.Range(0, 4).Select(k => (x - Ahead[k].X, y - Ahead[k].Y, 90 * k)).Where(p => Free(p.Item1, p.Item2));

        // ---- the round ----

        [Test]
        public void ThePartyWalksAndTurns()
        {
            var (x, y, facing) = (g.PartyX, g.PartyY, g.Facing);
            var cells = new HashSet<(int, int)>();
            foreach (var (keys, frames) in new[] { (new[] { Keyboard.ScanUp }, 40), (new[] { Keyboard.ScanUp, Keyboard.ScanPageUp }, 30), (new[] { Keyboard.ScanUp }, 40),
                                                   (new[] { Keyboard.ScanHome }, 30), (new[] { Keyboard.ScanUp, Keyboard.ScanHome }, 30), (new[] { Keyboard.ScanDown }, 30) })
            {
                Down(keys);
                Frames(frames, () => { cells.Add((g.PartyX >> 16, g.PartyY >> 16)); AllInSightAreListed(); });
                Up(keys);
            }
            Assert.That((g.PartyX, g.PartyY), Is.Not.EqualTo((x, y)));
            Assert.That(cells.Count, Is.GreaterThan(3), "cells walked over");
            Assert.That(g.Facing, Is.Not.EqualTo(facing));
        }

        /// <summary>Every level of the file with something in it, entered beside a figure or item where it has one, walked through for 20 frames.</summary>
        [Test]
        public void EveryLevelRuns()
        {
            int levels = 0, moved = 0;
            var seen = new HashSet<int>();
            for (int n = 0; n < Menzo.LevelCount; n++)
            {
                // Whole again before each: the depths and the figures of forty levels in a row kill any party, and its end needs a film.
                foreach (var c in g.Party) if (c.Status < CombatRules.StatusDead) c.HitPoints = c.MaxHitPoints;
                Enter(n);
                var lv = g.Here.Data;
                if (lv.Cells.All(c => c.IsOpen) || lv.Cells.All(c => !c.IsOpen)) continue;
                var things = g.Here.FloorItems.Take(1).Concat(g.Here.Monsters.Where(m => !m.Absent).Take(1)).Select(o => (X: o.Col >> 16, Y: o.Row >> 16)).ToList();
                var places = (from t in things from k in Enumerable.Range(0, 4) from d in new[] { 2, 1 } select (t.X - d * Ahead[k].X, t.Y - d * Ahead[k].Y, 90 * k))
                             .Concat(from y in Enumerable.Range(0, lv.Height) from x in Enumerable.Range(0, lv.Width) select (x, y, 0));
                Assert.That(places.Any(p => Free(p.Item1, p.Item2)), Is.True, $"level {n}: a place to stand");
                var (px, py, facing) = places.First(p => Free(p.Item1, p.Item2));
                levels++;
                Put(px, py, facing);
                if (AllInSightAreListed() > 0) seen.Add(n);
                Down(Keyboard.ScanUp, Keyboard.ScanPageUp);
                try { Frames(20, () => { if (g.Level == n && AllInSightAreListed() > 0) seen.Add(n); }); }
                catch (Exception e) { Assert.Fail($"level {n} from ({px}, {py}) facing {facing}, now level {g.Level} at ({g.PartyX / 65536.0}, {g.PartyY / 65536.0}), {g.Here.Data.Width} x {g.Here.Data.Height}: {e}"); }
                Up(Keyboard.ScanUp, Keyboard.ScanPageUp);
                for (int i = 0; i < 20 && g.Screen.PageOpen; i++) Frames(1);
                Assert.That((g.Screen.PageOpen, g.WorldMapPending), Is.EqualTo((false, false)), $"level {n}: back in the view");
                Assert.That(g.Party.Any(c => c.Status < CombatRules.StatusDead), Is.True, $"level {n}: somebody lives");
                if ((g.PartyX, g.PartyY) != (Middle(px), Middle(py))) moved++;
            }
            TestContext.WriteLine($"{levels} levels, moved in {moved}, something seen in {seen.Count}");
            Assert.That(moved, Is.EqualTo(levels), "levels the party walked in");
            Assert.That(seen.Count, Is.GreaterThan(20), "levels with a figure or an item in sight");
        }

        // Every figure and floor item well inside the view on a cell the rays crossed is in the draw list; returns how many there are.
        int AllInSightAreListed()
        {
            if (g.WorldMapPending || g.UiScreen != WorldClicks.ScreenView || g.Rays.Level != g.Level) return 0;
            int Count(SpriteKind kind, IReadOnlyList<PlacedObject> objects)
            {
                int n = 0;
                var c = g.Rays.Camera;
                for (int i = 0; i < objects.Count; i++)
                {
                    var o = objects[i];
                    double dx = (o.Col - c.OriginX) / 65536.0, dy = (o.Row - c.OriginY) / 65536.0, a = g.Facing * Math.PI / 180;
                    double ahead = dy * Math.Cos(a) - dx * Math.Sin(a), across = dy * Math.Sin(a) + dx * Math.Cos(a);
                    if (o.Absent || ahead < 1 || ahead > 6 || Math.Abs(across) > ahead * 0.3 || !g.Here.Data.Cells[o.Cell].InView) continue;
                    n++;
                    Assert.That(g.DrawList.Find(kind, i), Is.GreaterThanOrEqualTo(0), $"level {g.Level}: {kind} {i} at ({o.Col >> 16}, {o.Row >> 16})");
                }
                return n;
            }
            return Count(SpriteKind.Monster, g.Here.Monsters) + Count(SpriteKind.FloorItem, g.Here.FloorItems);
        }

        /// <summary>A save loaded over a running game: level, party, clock and flags are the save's again, and nothing of the game before is left.</summary>
        [Test]
        public void ALoadedSaveLeavesNothingOfTheGameBefore()
        {
            string State() => string.Join("\n", new object[]
            {
                g.Level, g.PartyX, g.PartyY, g.Facing, g.Clock.TimeOfDay, g.Clock.Ticks, g.HeldItem, g.PaletteSet, g.PictureSet, g.StepMovement, g.WorldMapPending, g.Levels.Count,
                string.Join(",", Enumerable.Range(0, 0x60).Select(g.TestQuestFlag)),
                string.Join(",", g.Party.Select(c => $"{c.Name} {c.HitPoints} {string.Join(" ", c.Items)}")),
                string.Join(",", g.Here.Data.Cells.Select(c => c.Word)),
                string.Join(",", g.Here.Data.Records.Select(r => $"{r.Flags} {r.Arg6} {r.Overlay}")),
                string.Join(",", g.Here.Monsters.Concat(g.Here.FloorItems).Concat(g.Here.Fixtures).Select(o => $"{o.Type} {o.Row} {o.Col} {o.Raise} {o.Absent}")),
            });
            string before = State();
            var party = g.Party.ToArray();
            ThePartyWalksAndTurns();
            g.SetQuestFlag(0x30);
            g.SetHeldItem(7, 0);
            g.StepMovement = true;
            g.Party[0].HitPoints = 1;
            g.Party[0].Items[0] = 7;
            g.Here.Data.SetWordAt(0, 0);
            foreach (var r in g.Here.Data.Records) r.Flags ^= 1;
            g.Here.FloorItems.Clear();
            Enter(16);
            g.WorldMapPending = true;
            Assert.That(State(), Is.Not.EqualTo(before));
            Start();
            Assert.That(State(), Is.EqualTo(before));
            Assert.That(g.Party.Intersect(party), Is.Empty);
        }

        // ---- what a player does ----

        /// <summary>The first record of <paramref name="kind"/> in the levels with a free place before it, the party put there.</summary>
        CellRecord Find(byte kind, Func<CellRecord, bool> fits, Func<CellRecord, IEnumerable<(int X, int Y, int Facing)>> places)
        {
            for (int n = 0; n < Menzo.LevelCount; n++)
            {
                Enter(n);
                foreach (var r in g.Here.Data.Records.Where(r => r.Kind == kind && fits(r)))
                    foreach (var (x, y, facing) in places(r))
                    {
                        Put(x, y, facing);
                        return r;
                    }
            }
            Assert.Fail($"no record of kind {kind} fits");
            return null;
        }

        [Test]
        public void ADoorOpensByAClickAndLetsThePartyThrough()
        {
            var door = Find(CellObjects.KindDoor, r => r.Enabled && (r.Flags & 3) == 1 && r.Arg6 == DoorLeaves.Closed && (r.Flags & 0x40) == 0,
                            r => Before(r.X, r.Y).Where(p => Free(2 * r.X - p.X, 2 * r.Y - p.Y)));
            int way = g.Facing / 90, y = g.PartyY, x = g.PartyX;
            Down(Keyboard.ScanUp);
            Frames(15);
            Up(Keyboard.ScanUp);
            Assert.That((g.PartyX >> 16, g.PartyY >> 16), Is.EqualTo((x >> 16, y >> 16)), "a closed door stops the party");
            Put(x >> 16, y >> 16, 90 * way);
            Click(160, 132, Mouse.ButtonLeft);
            Assert.That(Until(() => door.Arg6 == DoorLeaves.Open), Is.True, $"level {g.Level}: the door at ({door.X}, {door.Y}) opens");
            Down(Keyboard.ScanUp);
            Assert.That(Until(() => (g.PartyX >> 16, g.PartyY >> 16) == (door.X + Ahead[way].X, door.Y + Ahead[way].Y)), Is.True, "through the door");
            Up(Keyboard.ScanUp);
        }

        [Test]
        public void ASwitchFlipsByAClickAndBackByTheNext()
        {
            var sw = Find(CellObjects.KindSwitch, r => r.Enabled && r.Overlay != 0 && r.ClickRows > 0 && (r.Flags & 3) == 0 && r.Trigger >= 0,
                          r => Before(r.X, r.Y).Where(p => p.Facing == FacingTo(r)));
            var (row, col) = PointOn(sw);
            int overlay = sw.Overlay;
            Click(col, row, Mouse.ButtonLeft);
            Assert.That((sw.Flags & 1, (int)sw.Overlay), Is.EqualTo((1, overlay + 1)), $"level {g.Level}: the switch at ({sw.X}, {sw.Y})");
            Click(col, row, Mouse.ButtonLeft);
            Assert.That((sw.Flags & 1, (int)sw.Overlay), Is.EqualTo((0, overlay)), "back");
        }

        // The screen point in the middle of the record's area.
        (int Row, int Col) PointOn(CellRecord r)
        {
            var points = (from row in Enumerable.Range(4, 256) from col in Enumerable.Range(0, 256)
                          where RecordClicks.PointAt(g, row, col, out var p) && p.CellX == r.X && p.CellY == r.Y && RecordClicks.Hit(g, r, p.Texture, p.Row, p.Position)
                          select (row, col + WorldClicks.ViewColumn0)).ToList();
            Assert.That(points, Is.Not.Empty, $"level {g.Level}: the area of ({r.X}, {r.Y}) is in the view");
            return points[points.Count / 2];
        }

        /// <summary>
        /// The thieves' tools on the locks beside the doors of the program's list, two at each (DF-E261): a d20 of the thief's level + 3 opens, one more does not.
        /// Another lock of those levels they cannot pick.
        /// </summary>
        [Test]
        public void TheThievesToolsPickTheLocksBesideTheListedDoors()
        {
            var clicks = MenzoScreen.Clicks;
            int Pick(CellRecord lk, int roll)
            {
                g.PendingStoryEvent = 0;
                g.SetHeldItem(clicks.ThievesTools, 0);
                for (uint seed = 1; ; seed++)
                {
                    var dice = new OriginalRandom(seed);
                    if (Dice.Roll(dice, 1, 20, 0, 0) != roll || Dice.Roll(dice, 1, 20, 0, 0) <= 2) continue;     // the second keeps the tools
                    g.Random.Seed(seed);
                    break;
                }
                var hit = new Out<int>();
                var f = g.Here.Data.Header.WallTypes[g.Here.Data.At(lk.X, lk.Y).Word & 0x3f].Faces[lk.Face];
                int texture = new[] { f.UpperLeft, f.UpperRight, f.LowerLeft, f.LowerRight }[lk.Row];
                TestWorld.RunClicking(g, WorldClicks.ClickLock(g, lk.ClickRow, lk.ClickColumn, texture, lk, hit));
                Assert.That((hit.Value, g.HeldItem), Is.EqualTo((1, clicks.ThievesTools)), $"level {g.Level}: ({lk.X}, {lk.Y})");
                return g.PendingStoryEvent;
            }
            for (int m = 0; m < GameState.PartySize; m++) g.Party[m] = ItemWorld.Member(m == 1 ? ItemRules.ClassThief : ItemRules.ClassFighter);      // level 5
            foreach (var (level, x, y) in clicks.PickablePlaces)
            {
                Enter(level);
                bool Beside(CellRecord r) => Math.Abs(r.X - x) <= 1 && Math.Abs(r.Y - y) <= 1;
                var locks = g.Here.Data.Records.Where(r => r.Kind == CellObjects.KindLock).ToList();
                Assert.That(locks.Count(Beside), Is.EqualTo(2), $"level {level}: the locks beside ({x}, {y})");
                foreach (var lk in locks.Where(Beside))
                    Assert.That((Pick(lk, 9), Pick(lk, 8)), Is.EqualTo((clicks.PickFailedEvent, 0)), $"level {level}: ({lk.X}, {lk.Y})");
                var other = locks.First(r => r.Arg6 != locks.First(Beside).Arg6);
                Assert.That(Pick(other, 8), Is.EqualTo(clicks.NotPickableEvent), $"level {level}: another lock, ({other.X}, {other.Y})");
            }
        }

        [Test]
        public void AnExitTakesThePartyToItsTarget()
        {
            var exit = Find(CellObjects.KindTeleporter, r => r.Arg6 != g.Level && r.Arg6 != g.Numbers.WorldMapLevel, r => Before(r.X, r.Y));
            int from = g.Level;
            var to = ExitDestination.Of(exit, g.Here.Data.Layout.ExitTarget);
            Down(Keyboard.ScanUp);
            Assert.That(Until(() => g.Level != from), Is.True, "the party leaves");
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16), Is.EqualTo((to.Level, to.X, to.Y)));
        }

        [Test]
        public void AnItemIsTakenAndPutDownByTheRightButton()
        {
            int index = -1;
            for (int n = 0; n < Menzo.LevelCount && index < 0; n++)
            {
                Enter(n);
                for (int i = 0; i < g.Here.FloorItems.Count && index < 0; i++)
                {
                    var o = g.Here.FloorItems[i];
                    foreach (var (x, y, facing) in Before(o.Col >> 16, o.Row >> 16).Take(1))
                    {
                        index = i;
                        Put(x, y, facing);
                    }
                }
            }
            var item = g.Here.FloorItems[index];
            int count = g.Here.FloorItems.Count;
            Frames(1);
            Click(160, 200, Mouse.ButtonRight, WorldClicks.SightFloorItem, index);
            Assert.That((g.HeldItem, g.Here.FloorItems.Count, g.Here.FloorItems.Contains(item)), Is.EqualTo((item.Type, count - 1, false)), $"level {g.Level}: taken");
            Click(160, 250, Mouse.ButtonRight);
            Assert.That((g.HeldItem, g.Here.FloorItems.Count, (int)g.Here.FloorItems[^1].Type), Is.EqualTo((-1, count, item.Type)), "put down");
        }
    }
}
