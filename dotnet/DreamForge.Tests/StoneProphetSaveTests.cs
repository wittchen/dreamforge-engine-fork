// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's saves: the shipped start save read and written back, and a game changed here kept through a save
// (docs/formats/saves.md, formats/levels.md).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetSaveTests
    {
        static readonly GameProfile Prophet = StoneProphet.Profile;

        static byte[] StartSave()
        {
            var saves = DataPaths.SaveFiles(GameData.Require(Prophet.Key, "INIT"), DataPaths.Folders(Prophet.Key, null));
            if (saves.Count == 0) Assert.Ignore("SAVE01/SAVE.DAT not found");
            return File.ReadAllBytes(saves[0]);
        }

        static GameState Game() =>
            StoneProphetFilmTests.Short(GameWorld.Create(Prophet, LevelsFile.Open(GameData.Require(Prophet.Key, "LEVELS.DAT")), name => File.ReadAllBytes(GameData.Require(Prophet.Key, name))));

        internal static GameState Started()
        {
            var g = Game();
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Parse(StartSave(), Prophet.Saves)));
            return g;
        }

        static GameState Loaded(ISaveStore store, int slot, GameState into = null)
        {
            var g = into ?? Game();
            var loaded = new Out<bool>();
            TestWorld.RunClicking(g, SaveGames.Load(g, store, slot, loaded));
            Assert.That(loaded.Value, Is.True, "loaded");
            return g;
        }

        static void Same(string name, byte[] was, byte[] now, int from = 0, Func<int, bool> apart = null)
        {
            var d = Enumerable.Range(from, Math.Max(0, Math.Min(was.Length, now.Length) - from)).Where(o => was[o] != now[o] && !(apart?.Invoke(o) ?? false)).ToList();
            Assert.That((d.Count, now.Length), Is.EqualTo((0, was.Length)), $"{name}: {string.Join(" ", d.Take(24).Select(o => $"{o:X}:{was[o]:X2}>{now[o]:X2}"))}");
        }

        const int MissilesAt = 0x479E, DifficultyAt = 0x3662, FreeAt = 0x36A6, FreeEnd = 0x371E, VersionBytes = 8;

        /// <summary>The shipped save read and written gives the same bytes from 0x32, also with the containers written slot by slot, and through a running game all but the missiles (the start level's lights take the places of some), how strong the party is, the version and the bytes this engine uses for itself.</summary>
        [Test]
        public void TheStartSaveWritesBackTheSameBytes()
        {
            var save = StartSave();
            var parsed = SaveGame.Parse(save, Prophet.Saves);
            Same("as read", save, parsed.ToBytes(), SaveGame.TitleSize);
            Assert.That(parsed.ReadContainers(ProphetItems.Tables.Containers.Select(c => c.Capacity).ToArray()), Is.True, "the containers split");
            Same("containers slot by slot", save, parsed.ToBytes(), SaveGame.TitleSize);
            var g = Started();
            Assert.That(g.Missiles.Count(m => m.Type == ProphetMissiles.Wisp), Is.EqualTo(g.Here.Monsters.Count(m => m.Type == 0)).And.GreaterThan(0), "a light for each figure of type 0");
            Same("through the game", save, SaveGames.Files(g, parsed.Title)[SaveGames.SaveFile], SaveGame.TitleSize,
                 o => o >= MissilesAt && o < MissilesAt + parsed.MissileCount * ProphetRecords.OtherSize || o >= DifficultyAt && o < DifficultyAt + 4 || o >= FreeAt && o < FreeEnd || o >= save.Length - VersionBytes);
        }

        /// <summary>The folder with the saves the original wrote, one folder per save with SAVE.DAT and its LEVnnn.DAT; they are the user's own and never committed.</summary>
        const string OriginalSaves = "DREAMFORGE_PROPHET_SAVES";

        static IEnumerable<string> OriginalSlots()
        {
            string dir = System.Environment.GetEnvironmentVariable(OriginalSaves);
            return string.IsNullOrEmpty(dir) || !Directory.Exists(dir) ? new[] { "" } : Directory.GetDirectories(dir).OrderBy(d => d).Select(Path.GetFileName);
        }

        /// <summary>
        /// A slot the original wrote, loaded into the running game and collected again, has the same files with the same bytes.
        /// Three things differ on purpose: the charges the original leaves out (DF-E501), a hostile figure saved while it
        /// died is away after the load, as in the original, and the desert's music changes with each arrival.
        /// The party has to have stood still when it was saved: the cells marked as in view are those of the last picture.
        /// </summary>
        [TestCaseSource(nameof(OriginalSlots))]
        public void ASlotOfTheOriginalComesBackUnchanged(string slot)
        {
            if (slot == "") Assert.Ignore($"no saves of the original: {OriginalSaves} names no folder");
            var was = Directory.GetFiles(Path.Combine(System.Environment.GetEnvironmentVariable(OriginalSaves), slot)).ToDictionary(f => Path.GetFileName(f).ToUpperInvariant(), File.ReadAllBytes);
            var store = new MemorySaveStore();
            store.ReplaceSlot(1, was);
            var g = Loaded(store, 1);
            var now = SaveGames.Files(g, SaveGames.SlotName(store, 1));
            Assert.That(now.Keys, Is.EquivalentTo(was.Keys));
            Assert.Multiple(() =>
            {
                string here = SaveGames.LevelFile(g.Level);
                foreach (var name in was.Keys)
                    Same(name, was[name], now[name], name == SaveGames.SaveFile ? SaveGame.TitleSize : 0,
                         o => name == SaveGames.SaveFile ? o >= FreeAt && o < FreeEnd : name == here && (g.Level == Desert && o == DesertMusicAt || IsAbsenceOfTheDead(g, was[here], o)));
            });
        }

        // Whether offset <o> of the current level's file is the byte with the absence bit of a figure without hit points.
        static bool IsAbsenceOfTheDead(GameState g, byte[] file, int o)
        {
            const int FiguresSection = 9, PlaceSize = 0x10, StateSize = 0x32, AbsenceByte = 0x11;
            int n = g.Here.Monsters.Count, at = o - BitConverter.ToInt32(file, FiguresSection) - n * PlaceSize;
            return at >= 0 && at / StateSize < n && at % StateSize == AbsenceByte && g.Here.Monsters[at / StateSize] is var m && m.Hp <= 0 && m.Absent;
        }

        const int Desert = 0x29, OnTheWay = 0x5a, DesertMusicAt = 0x839;

        static ProphetHooks Hooks(GameState g) => (ProphetHooks)g.Story;
        static Character Someone(GameState g) => g.Party.First(c => c != null && !c.IsEmpty);

        // Everything this game keeps beside Menzoberranzan's, changed: in the desert, in a level with something that holds items, in the party and in the hooks.
        static GameState Changed()
        {
            var g = Started();
            Assert.That(g.Level, Is.EqualTo(Desert));
            int with = Enumerable.Range(0, Prophet.LevelCount).First(n => n != Desert && g.LevelSource(n) is Level l && l.ObjectSpawns.Length > 0);
            TestWorld.RunClicking(g, GameWorld.Start(g, null, with, 5, 5, 0));
            var egg = g.Here.Fixtures[0];
            (egg.Type, egg.WideFrame, egg.Holds) = (ProphetClicks.Egg, 9, new[] { 0x21, 0x2e });
            var item = new PlacedObject { Row = g.PartyY, Col = g.PartyX, Cell = 5 * g.Here.Data.Width + 5, Type = 0x20, Count = 70000, Identified = true, Top = 1, Owner = 2, Direction = 135, StateBits = 0 };
            (item.Identified, item.Top, item.Owner) = (true, 1, 2);
            item.StateBits |= ProphetClicks.TrappedBit;
            g.Here.FloorItems.Add(item);
            TestWorld.RunClicking(g, GameWorld.Start(g, null, Desert, 232, 100, 90));      // where there are two rows of walls
            TestWorld.RunClicking(g, ViewRedraw.Redraw(g));       // a load draws the view once
            g.Missiles.Clear();
            var figure = g.Here.Monsters[g.Here.Monsters.Count - 1];
            (figure.Hp, figure.Walk.Stirred, figure.Walk.PoisonedUntil, figure.Walk.StepsLeft, figure.Walk.Frame) = (7, true, 12345, 5, 11);
            figure.Walk.Carried[1] = 0x21;
            Assert.That(ProphetMissiles.Place(g, ProphetMissiles.Fire, 90, 500, g.PartyY + 0x30000, g.PartyX), Is.Not.Null);
            for (int i = 0; i < g.ItemCharges.Length; i++) g.ItemCharges[i] = i + 1;
            var h = Hooks(g);
            (h.PushLeft, h.PushAngle, h.RationsTaken, h.WeekDay, h.Days, h.CleanAirDrunk, h.ChangedWalls, h.WardingRead) = (3, 270, 4, 5, 26, 2, 6, true);
            var c = Someone(g);
            (c.Water, c.TriedLockLevel, c.TriedLockCell) = (17, 3, 99);
            c.Effects2 |= 1 << MenzoHeight.LevitateEffect - Character.FirstWordEffects;
            g.PartyHeight = 300;
            g.HeldBonus = 2;
            g.DetectUndead = 1;
            g.SetQuestFlag(OnTheWay);
            return g;
        }

        /// <summary>Everything changed is there again after saving and loading, the desert is made of its regions, and the loaded game saved again has the same bytes.</summary>
        [Test]
        public void AChangedGameComesBack()
        {
            var g = Changed();
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 3, "changed"), Is.True, "saved, the desert with its figures and width too");
            var h = Loaded(store, 3);
            int other = g.Levels.Keys.First(n => n != Desert);
            PlacedObject Egg(GameState s) => s.Levels[other].Fixtures[0];
            PlacedObject Last(GameState s) => s.Here.Monsters[s.Here.Monsters.Count - 1];
            var (a, b) = (Hooks(g), Hooks(h));
            Assert.Multiple(() =>
            {
                Assert.That(h.Here.Data.Regions, Is.Not.Null, "the desert's regions");
                Assert.That(h.Here.Monsters.Select(m => (m.Type, m.Hp, m.Col, m.Row, m.Flags)), Is.EqualTo(g.Here.Monsters.Select(m => (m.Type, m.Hp, m.Col, m.Row, m.Flags))), "the figures");
                Assert.That((Last(h).Walk.Stirred, Last(h).Walk.PoisonedUntil, Last(h).Walk.StepsLeft, Last(h).Walk.Frame, Last(h).Walk.Carried[1]), Is.EqualTo((true, 12345u, 5, 11, 0x21)), "a figure's walk");
                Assert.That((Egg(h).Frame, Egg(h).Holds[0], Egg(h).Holds[1]), Is.EqualTo((9, 0x21, 0x2e)), "what holds items");
                var item = h.Levels[other].FloorItems.Last();
                Assert.That((item.Type, item.Count, item.Identified, item.Top, item.Owner, item.Direction, item.StateBits & ProphetClicks.TrappedBit),
                            Is.EqualTo((0x20, 70000, true, 1, 2, 135, ProphetClicks.TrappedBit)), "an item with a trap");
                Assert.That(h.Missiles.Select(m => (m.Type, m.Col, m.Row, m.Count, m.Raise)), Is.EqualTo(g.Missiles.Select(m => (m.Type, m.Col, m.Row, m.Count, m.Raise))), "what burns, and until when");
                Assert.That(h.ItemCharges, Is.EqualTo(g.ItemCharges), "all charges");
                Assert.That((b.PushLeft, b.PushAngle, b.RationsTaken, b.WeekDay, b.Days, b.CleanAirDrunk, b.ChangedWalls, b.WardingRead, b.Difficulty),
                            Is.EqualTo((a.PushLeft, a.PushAngle, a.RationsTaken, a.WeekDay, a.Days, a.CleanAirDrunk, a.ChangedWalls, a.WardingRead, a.Difficulty)), "the game's own counts");
                Assert.That((Someone(h).Water, Someone(h).TriedLockLevel, Someone(h).TriedLockCell), Is.EqualTo((17, 3, 99)), "water and the lock tried");
                Assert.That((h.PartyHeight, h.HeldBonus, h.DetectUndead, h.TestQuestFlag(OnTheWay) != 0), Is.EqualTo((300, 2, 1, true)), "height, bonus, spell, flag");
                Assert.That((h.Level, h.PartyX, h.PartyY, h.Facing, h.Clock.GameClock), Is.EqualTo((g.Level, g.PartyX, g.PartyY, g.Facing, g.Clock.GameClock)), "place and time");
            });
            var was = store.ReadSlot(3);
            string desert = SaveGames.LevelFile(Desert);
            // With no music yet the desert takes the other of its two groups, and its header keeps it.
            foreach (var file in SaveGames.Files(h, "changed")) Same(file.Key, was[file.Key], file.Value, 0, o => file.Key == desert && o == DesertMusicAt);
        }

        /// <summary>The figure types are as hard as the save's party was found, whatever game ran before, and a save without the further charges brings the start's.</summary>
        [Test]
        public void ALoadBringsTheSavesOwnStrengthAndCharges()
        {
            var store = new MemorySaveStore();
            var g = Started();
            int toHit = g.MonsterTypes[1].ToHit;
            Assert.That(Hooks(g).Difficulty, Is.Zero, "the start party");
            SaveGames.Save(g, store, 2, "easy");
            var hard = store.ReadSlot(2).ToDictionary(f => f.Key, f => (byte[])f.Value.Clone());
            hard[SaveGames.SaveFile][DifficultyAt] = 2;
            for (int i = FreeAt; i < FreeEnd; i++) hard[SaveGames.SaveFile][i] = 0;
            store.ReplaceSlot(1, hard);
            var h = Loaded(store, 1);
            Assert.That((Hooks(h).Difficulty, h.MonsterTypes[1].ToHit), Is.EqualTo((2, toHit - 2)), "after a new start");
            Loaded(store, 2, h);
            Assert.That((Hooks(h).Difficulty, h.MonsterTypes[1].ToHit), Is.EqualTo((0, toHit)), "another game loaded in play");
            Array.Fill(h.ItemCharges, 0);
            Loaded(store, 1, h);
            Assert.That((Hooks(h).Difficulty, h.MonsterTypes[1].ToHit), Is.EqualTo((2, toHit - 2)), "and back");
            Assert.That(h.ItemCharges.Skip(Prophet.Saves.Charges), Is.EqualTo(h.Items.StartCharges.Skip(Prophet.Saves.Charges)), "the charges the save lacks");
        }

        // The main loop with the pointer: a click pressed and let go, keys, frames, and what the game posted.
        sealed class Player
        {
            readonly GameState g;
            readonly SequenceRunner runner;
            public readonly List<GameEventKind> Seen = new List<GameEventKind>();
            public Player(GameState g) { this.g = g; runner = new SequenceRunner(Prophet.World.Loop(g), g); runner.Advance(0, null); }
            void Advance(int ticks, params InputEvent[] input) { runner.Advance(ticks, input); while (g.Events.TryTake(out var e)) Seen.Add(e.Kind); }
            public void Frames(int n) { for (int i = 0; i < n; i++) Advance(ProphetMainLoop.FrameTicks); }
            public void Click(int col, int row, int button = Mouse.ButtonLeft)
            {
                Advance(1, InputEvent.Pointer(0, col, row));
                Advance(1, InputEvent.Pointer(button, col, row));
                Frames(2);
                Advance(1, InputEvent.Pointer(0, col, row));
                Frames(3);
            }
            public void Key(params int[] scans)
            {
                foreach (int k in scans) Advance(1, InputEvent.KeyDown(k));
                Frames(1);
                foreach (int k in scans) Advance(1, InputEvent.KeyUp(k | 0x80));
                Frames(2);
            }
            public void Entry(int entry) => Click(MenzoMenu.Col + 10, MenzoMenu.Row + entry * MenzoMenu.EntryRows + 8);
            public void Hold(int scan) => Advance(1, InputEvent.KeyDown(scan));
            public void Answer(bool yes) => Click((yes ? ConfirmDialog.YesCol : ConfirmDialog.NoCol) + 8, ConfirmDialog.ButtonRow + 8);
        }

        /// <summary>The menu's options open the game's own, not the engine's menu.</summary>
        [Test]
        public void TheOptionsAreTheGamesOwn()
        {
            var g = Started();
            var p = new Player(g);
            p.Click(160, 373);
            p.Entry(GameMenu.Options);
            Assert.That((g.MenuOpen, g.EngineMenuRequests), Is.EqualTo((true, 0)));
        }

        /// <summary>The player's way: menu, save under a name and load; the key loads the quick save at once, a click on its picture asks before.</summary>
        [Test]
        public void SavingAndLoadingThroughTheScreens()
        {
            var g = Started();
            var store = new MemorySaveStore();
            g.SaveStore = store;
            var p = new Player(g);
            var l = g.SaveScreen;
            int x = g.PartyX;
            p.Click(160, 373);
            Assert.That(g.MenuOpen, Is.True, "the menu");
            p.Entry(GameMenu.Save);
            p.Click(l.ButtonCol + 4, l.FirstRow + 2 * l.SlotRows + 4);
            p.Key(0x1e);
            p.Key(0x1c);
            p.Frames(5);
            Assert.That((SaveGames.SlotName(store, 3), g.MenuOpen), Is.EqualTo(("A", true)), "saved, back in the menu");
            g.PartyX += 0x2000;
            p.Entry(GameMenu.Load);
            p.Click(l.ButtonCol + 4, l.FirstRow + 2 * l.SlotRows + 4);
            p.Frames(5);
            Assert.That(g.PartyX, Is.EqualTo(x), "loaded");
            p.Click(10, 10, Mouse.ButtonRight);
            Assert.That(g.MenuOpen, Is.False, "left by the right button");

            const int QuickCol = 118, SaveRow = 300, LoadRow = 360;
            p.Click(QuickCol, LoadRow);
            Assert.That(g.WorldActive, Is.Not.Zero, "nothing to ask without a quick save");
            p.Click(QuickCol, SaveRow);
            Assert.That(store.Exists(0), Is.True, "the quick save");
            g.PartyX += 0x2000;
            p.Click(QuickCol, LoadRow);
            Assert.That((g.WorldActive, g.PartyX), Is.EqualTo((0, x + 0x2000)), "it asks while the world stands");
            p.Answer(false);
            Assert.That((g.WorldActive != 0, g.PartyX), Is.EqualTo((true, x + 0x2000)), "no goes on");
            p.Click(QuickCol, LoadRow);
            p.Answer(true);
            Assert.That((g.WorldActive != 0, g.PartyX), Is.EqualTo((true, x)), "yes loads");
            g.PartyX += 0x1000;
            p.Key(0x1f);
            g.PartyX += 0x2000;
            p.Key(Keyboard.ScanLeftShift, 0x13);
            Assert.That(g.PartyX, Is.EqualTo(x + 0x1000), "Shift and R bring back what the key S saved");
        }

        /// <summary>After a defeat the game goes on from a quick save that reads when the player wants it, and starts anew otherwise; a broken one is not offered.</summary>
        [TestCase(true, true, GameEventKind.DefeatUndone)]
        [TestCase(true, false, GameEventKind.Defeat)]
        [TestCase(false, true, GameEventKind.Defeat)]
        public void TheDefeatOffersTheQuickSave(bool readable, bool yes, GameEventKind ends)
        {
            var g = Started();
            var store = new MemorySaveStore();
            g.SaveStore = store;
            SaveGames.Save(g, store, SaveGames.QuickSlot, "quick");
            if (!readable) store.ReplaceSlot(SaveGames.QuickSlot, new Dictionary<string, byte[]> { [SaveGames.SaveFile] = new byte[100] });
            foreach (int said in new[] { 0x99, 0x9a }) g.SetQuestFlag(said);        // what is said of the desert on the way, which waits for a click
            g.PartyY = (7 << 16) + 0x8000;      // the desert's outer edge
            g.SetFacing(180);
            PartyMotion.ForgetCell(g);
            var p = new Player(g);
            Mouse.ToggleCapture(g);             // with the mouse captured there is no pointer to answer with
            p.Hold(0x148);
            p.Frames(300);
            Assert.That(p.Seen, Does.Not.Contain(GameEventKind.Defeat).And.Not.Contain(GameEventKind.DefeatUndone), "it waits");
            if (readable) p.Answer(yes); else p.Click(160, 100);
            Assert.That(p.Seen.Where(e => e == GameEventKind.Defeat || e == GameEventKind.DefeatUndone), Is.EqualTo(new[] { ends }));
        }
    }
}
