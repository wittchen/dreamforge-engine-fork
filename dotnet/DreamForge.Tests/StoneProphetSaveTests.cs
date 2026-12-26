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

        const int Bite = 0x18, Item94At = 0x36C7;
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
            ProphetMissiles.Place(g, Bite, 90, 0, g.PartyY + 0x30000, g.PartyX).Sender = 6 | ProphetCombat.Poisons << 8;
            g.Story.ItemTaken(ProphetFilmsEnd.Item94);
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
                Assert.That(h.Missiles.Select(m => (m.Type, m.Col, m.Row, m.Count, m.Raise, m.Sender)), Is.EqualTo(g.Missiles.Select(m => (m.Type, m.Col, m.Row, m.Count, m.Raise, m.Sender))), "what burns, and until when, and who sent a bite");
                Assert.That(h.ItemCharges, Is.EqualTo(g.ItemCharges), "all charges");
                Assert.That((b.PushLeft, b.PushAngle, b.RationsTaken, b.WeekDay, b.Days, b.CleanAirDrunk, b.ChangedWalls, b.WardingRead, b.Difficulty),
                            Is.EqualTo((a.PushLeft, a.PushAngle, a.RationsTaken, a.WeekDay, a.Days, a.CleanAirDrunk, a.ChangedWalls, a.WardingRead, a.Difficulty)), "the game's own counts");
                Assert.That((Someone(h).Water, Someone(h).TriedLockLevel, Someone(h).TriedLockCell), Is.EqualTo((17, 3, 99)), "water and the lock tried");
                Assert.That((h.PartyHeight, h.HeldBonus, h.DetectUndead, h.TestQuestFlag(OnTheWay) != 0), Is.EqualTo((300, 2, 1, true)), "height, bonus, spell, flag");
                Assert.That((h.Level, h.PartyX, h.PartyY, h.Facing, h.Clock.GameClock), Is.EqualTo((g.Level, g.PartyX, g.PartyY, g.Facing, g.Clock.GameClock)), "place and time");
            });
            var was = store.ReadSlot(3);
            Assert.That(was[SaveGames.SaveFile][Item94At], Is.EqualTo(1), "the rule of item 0x94 is still to come, also in the loaded game's own save below");
            string desert = SaveGames.LevelFile(Desert);
            // With no music yet the desert takes the other of its two groups, and its header keeps it.
            foreach (var file in SaveGames.Files(h, "changed")) Same(file.Key, was[file.Key], file.Value, 0, o => file.Key == desert && o == DesertMusicAt);
        }

        // Whether the thief at place `who` tries the lock. Tools that break say something else, so then once more.
        static bool TriesLock(GameState g, int who, CellRecord lk)
        {
            const int tools = 0x24, allFailed = 0x68, none = -1;
            var c = g.Party[who];
            int last = c.TriedLockCell;
            c.TriedLockCell = none;
            for (int n = 0; n < 100; n++)
            {
                g.SetHeldItem(tools, 0);
                g.PendingStoryEvent = 0;
                TestWorld.RunClicking(g, ProphetClicks.LockUsed(g, lk));
                if (c.TriedLockCell != none) return true;
                if (g.PendingStoryEvent != allFailed) continue;
                c.TriedLockCell = last;
                return false;
            }
            throw new InvalidOperationException("the tools always break");
        }

        /// <summary>DF-E701: two thieves fail in turn at more locks than a save has room for. The latest come back, each to its thief, and nothing behind the unused bytes is written.</summary>
        [Test]
        public void ASaveKeepsTheLatestLocks()
        {
            const int level = 0xc, heavyArmour = 0x7d, each = 25, apart = 10, room = 39, recordsAt = 0x372A;
            var g = Started();
            TestWorld.RunClicking(g, GameWorld.Start(g, null, level, 5, 5, 0));
            var thieves = Enumerable.Range(0, GameState.PartySize).Where(i => g.Party[i] != null && !g.Party[i].IsEmpty).Take(2).ToArray();
            Assert.That(thieves, Has.Length.EqualTo(2));
            foreach (int i in thieves)
            {
                var c = g.Party[i];
                for (int k = 0; k < Character.Classes; k++) (c.ClassIds[k], c.Levels[k]) = (k == 0 ? ItemRules.ClassThief : -1, k == 0 ? 3 : 0);
                c.Items[PartyInventory.SlotBody] = heavyArmour;     // in it he never succeeds
            }
            // Only the thief at `who` can act.
            bool Tries(GameState s, int who, int x)
            {
                for (int i = 0; i < GameState.PartySize; i++) if (s.Party[i] != null) s.Party[i].Status = i == who ? 0 : s.Party[i].Status | PartyMotion.CannotAct;
                return TriesLock(s, who, new CellRecord { X = (byte)x, Y = 3 });
            }
            var tried = new List<(int Who, int X)>();
            for (int k = 0; k < each; k++)
                for (int m = 0; m < 2; m++)
                {
                    tried.Add((thieves[m], 1 + k + m * apart));
                    Assert.That(Tries(g, thieves[m], 1 + k + m * apart), Is.True);
                }

            byte[] Saved(ISaveStore to, int slot)
            {
                SaveGames.Save(g, to, slot, "locks");
                return to.ReadSlot(slot)[SaveGames.SaveFile];
            }
            var store = new MemorySaveStore();
            byte[] full = Saved(store, 1);
            foreach (int i in thieves) g.Party[i].Levels[0]++;       // what they failed at counts no more, so none is saved
            byte[] none = Saved(store, 2);
            Assert.That((full[FreeEnd - 1] != 0, none[FreeEnd - 1]), Is.EqualTo((true, 0)), "full to the last byte, then empty");
            var others = Enumerable.Range(0, full.Length).Where(o => (o < FreeAt || o >= FreeEnd) && full[o] != none[o]).ToArray();
            Assert.That((others.Length, others.All(o => o >= recordsAt)), Is.EqualTo((thieves.Length, true)), "outside the unused bytes only the two levels differ");

            var h = Loaded(store, 1);
            Assert.That(tried.Select(t => Tries(h, t.Who, t.X)), Is.EqualTo(tried.Select((t, k) => k < tried.Count - room)));
        }

        /// <summary>DF-E701: a thief has failed at two locks. After loading he tries neither again, under another name too; from a save without the list only the last.</summary>
        [Test]
        public void AThiefKnowsHisLocksAfterLoading()
        {
            const int level = 0xc, heavyArmour = 0x7d, listAt = 0x36C8;
            var (first, second) = (new CellRecord { X = 5, Y = 3 }, new CellRecord { X = 20, Y = 30 });
            var g = Started();
            TestWorld.RunClicking(g, GameWorld.Start(g, null, level, 5, 5, 0));
            int who = Array.IndexOf(g.Party, Someone(g));
            foreach (var c in g.Party) for (int k = 0; k < Character.Classes; k++) if (c.ClassIds[k] == ItemRules.ClassThief) c.ClassIds[k] = 0;
            (g.Party[who].ClassIds[0], g.Party[who].Levels[0], g.Party[who].Items[PartyInventory.SlotBody]) = (ItemRules.ClassThief, 3, heavyArmour);     // in it he never succeeds

            bool Tries(GameState s, CellRecord lk) => TriesLock(s, who, lk);
            Assert.That((Tries(g, first), Tries(g, second), Tries(g, first)), Is.EqualTo((true, true, false)));
            var store = new MemorySaveStore();
            SaveGames.Save(g, store, 1, "locks");
            var h = Loaded(store, 1);
            h.Party[who].Name = "ANNA";
            Assert.That((Tries(h, first), Tries(h, second)), Is.EqualTo((false, false)));
            var old = store.ReadSlot(1).ToDictionary(f => f.Key, f => (byte[])f.Value.Clone());
            Array.Clear(old[SaveGames.SaveFile], listAt, FreeEnd - listAt);
            store.ReplaceSlot(2, old);
            h = Loaded(store, 2);
            Assert.That((Tries(h, second), Tries(h, first)), Is.EqualTo((false, true)), "a save without the list");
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
            public readonly List<(GameEventKind, int)> Ended = new List<(GameEventKind, int)>();
            public Player(GameState g) { this.g = g; runner = new SequenceRunner(Prophet.World.Loop(g), g); runner.Advance(0, null); }
            void Advance(int ticks, params InputEvent[] input) { runner.Advance(ticks, input); while (g.Events.TryTake(out var e)) { Seen.Add(e.Kind); if (e.Kind == GameEventKind.Defeat || e.Kind == GameEventKind.DefeatUndone) Ended.Add((e.Kind, e.Value)); } }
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
            public void Choose(int choice, int x) { Advance(1, InputEvent.Overlay(choice, x, 0)); Frames(3); }
            public void Hold(int scan) => Advance(1, InputEvent.KeyDown(scan));
            public void Answer(bool yes) => Click((yes ? ConfirmDialog.YesCol : ConfirmDialog.NoCol) + 8, ConfirmDialog.ButtonRow + 8);
        }

        /// <summary>The menu's options open the game's own, not the engine's menu.</summary>
        [Test]
        public void TheOptionsAreTheGamesOwn()
        {
            var g = Started();
            g.UseStyle(PlayStyle.Original);             // the game's own menu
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
            g.UseStyle(PlayStyle.Original);             // the game's own menu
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

        /// <summary>In the original's style, after a defeat the game goes on from a quick save that reads when the player wants it, and starts anew otherwise; a broken one is not offered.</summary>
        [TestCase(true, true, GameEventKind.DefeatUndone)]
        [TestCase(true, false, GameEventKind.Defeat)]
        [TestCase(false, true, GameEventKind.Defeat)]
        public void TheDefeatOffersTheQuickSave(bool readable, bool yes, GameEventKind ends)
        {
            var g = Started();
            g.UseStyle(PlayStyle.Original);
            var store = new MemorySaveStore();
            g.SaveStore = store;
            SaveGames.Save(g, store, SaveGames.QuickSlot, "quick");
            if (!readable) store.ReplaceSlot(SaveGames.QuickSlot, new Dictionary<string, byte[]> { [SaveGames.SaveFile] = new byte[100] });
            var p = Defeated(g);
            if (readable) p.Answer(yes); else p.Click(160, 100);
            Assert.That(p.Seen.Where(e => e == GameEventKind.Defeat || e == GameEventKind.DefeatUndone), Is.EqualTo(new[] { ends }));
        }

        /// <summary>After a defeat the menu's page for loading: a save that does not read leads back to it, the one chosen is named, Escape goes to the title.</summary>
        [TestCase(true, GameEventKind.DefeatUndone, 12)]
        [TestCase(false, GameEventKind.Defeat, 0)]
        public void TheDefeatOffersEverySave(bool goesOn, GameEventKind ends, int value)
        {
            var g = Started();
            var store = new MemorySaveStore();
            g.SaveStore = store;
            SaveGames.Save(g, store, 12, Autosave.Name);
            store.ReplaceSlot(3, new Dictionary<string, byte[]> { [SaveGames.SaveFile] = new byte[100] });
            var p = Defeated(g);
            Assert.That((g.Overlay.Page, g.MenuOpen, g.Input.PointerMode), Is.EqualTo((OverlayPage.Load, true, 1)), "the page, with a pointer");
            p.Choose(MenuOverlay.Slot, 3);
            Assert.That(g.Overlay.Page, Is.EqualTo(OverlayPage.None), "the word that it does not read");
            p.Click(160, 100);
            Assert.That(g.Overlay.Page, Is.EqualTo(OverlayPage.Load), "the page again");
            if (goesOn) p.Choose(MenuOverlay.Slot, 12); else p.Key(Keyboard.ScanEsc);
            Assert.That(p.Ended, Is.EqualTo(new[] { (ends, value) }));
        }

        // The party walks into the desert's edge and falls, up to what waits for the player after the film.
        static Player Defeated(GameState g)
        {
            foreach (int said in new[] { 0x99, 0x9a }) g.SetQuestFlag(said);        // what is said of the desert on the way, which waits for a click
            g.PartyY = (7 << 16) + 0x8000;      // the desert's outer edge
            g.SetFacing(180);
            PartyMotion.ForgetCell(g);
            var p = new Player(g);
            Mouse.ToggleCapture(g);             // with the mouse captured there is no pointer to answer with
            p.Hold(0x148);
            p.Frames(300);
            Assert.That(p.Seen, Does.Not.Contain(GameEventKind.Defeat).And.Not.Contain(GameEventKind.DefeatUndone), "it waits");
            return p;
        }
    }
}
