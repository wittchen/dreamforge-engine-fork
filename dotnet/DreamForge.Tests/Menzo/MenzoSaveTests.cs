// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's saves: the shipped quick start read and written back, and levels and games changed here kept through a
// save (docs/formats/saves.md, formats/levels.md).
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
    public class MenzoSaveTests
    {
        static readonly GameProfile Menzo = Menzoberranzan.Profile;

        static string Shown(byte[] was, byte[] now, List<int> d) =>
            $"{d.Count} bytes, {string.Join(" ", d.Take(24).Select(o => o < 0 ? $"length {was.Length} {now.Length}" : $"{o:X}:{was[o]:X2}>{now[o]:X2}"))}";

        // The offsets from <from> on where two files differ, and a difference in length.
        static List<int> Differences(byte[] a, byte[] b, int from)
        {
            var d = new List<int>();
            for (int i = from; i < System.Math.Min(a.Length, b.Length); i++) if (a[i] != b[i]) d.Add(i);
            if (a.Length != b.Length) d.Add(-1);
            return d;
        }

        /// <summary>The shipped save read and written gives the same bytes from 0x32 and the same name, also with the containers written slot by slot.</summary>
        [Test]
        public void QuickStartWritesBackTheSameBytes()
        {
            var save = File.ReadAllBytes(GameData.RequireSave(Menzo.Key));
            var parsed = SaveGame.Parse(save, Menzo.Saves);
            Assert.That(Differences(save, parsed.ToBytes(), SaveGame.TitleSize), Is.Empty, "from 0x32");
            Assert.That(SaveGame.Parse(parsed.ToBytes(), Menzo.Saves).Title, Is.EqualTo(parsed.Title), "the name");
            Assert.That(parsed.ReadContainers(MenzoItems.Tables.Containers.Select(c => c.Capacity).ToArray()), Is.True, "the containers split");
            Assert.That(Differences(save, parsed.ToBytes(), SaveGame.TitleSize), Is.Empty, "the containers written slot by slot");
        }

        /// <summary>The folder with the saves the original wrote, one folder per save with SAVE.DAT and its LEVnnn.DAT; they are the user's own and never committed.</summary>
        const string OriginalSaves = "DREAMFORGE_MENZO_SAVES";

        static IEnumerable<string> OriginalSlots()
        {
            string dir = System.Environment.GetEnvironmentVariable(OriginalSaves);
            return string.IsNullOrEmpty(dir) || !Directory.Exists(dir) ? new[] { "" } : Directory.GetDirectories(dir).OrderBy(d => d).Select(Path.GetFileName);
        }

        static GameState Game() =>
            GameWorld.Create(Menzo, LevelsFile.Open(GameData.Require(Menzo.Key, "LEVELS.DAT")), name => File.ReadAllBytes(GameData.Require(Menzo.Key, name)));

        static MemorySaveStore StoreOf(string dir)
        {
            var store = new MemorySaveStore();
            store.ReplaceSlot(1, Directory.GetFiles(dir).ToDictionary(f => Path.GetFileName(f).ToUpperInvariant(), File.ReadAllBytes));
            return store;
        }

        /// <summary>
        /// A slot the original wrote, loaded into the running game and collected again, has the same files with the same bytes
        /// (byte 0 of a level's file and the rest behind the name are the original's leftovers). Two things differ on purpose:
        /// the view drawn after loading turns the fixtures' pictures on, as in the original, and a level left has the cell the
        /// party came to on its map (DF-E298).
        /// </summary>
        [TestCaseSource(nameof(OriginalSlots))]
        public void ASlotOfTheOriginalComesBackUnchanged(string slot)
        {
            if (slot == "") Assert.Ignore($"no saves of the original: {OriginalSaves} names no folder");
            var store = StoreOf(Path.Combine(System.Environment.GetEnvironmentVariable(OriginalSaves), slot));
            var g = Game();
            var loaded = new Out<bool>();
            TestWorld.RunClicking(g, SaveGames.Load(g, store, 1, loaded));
            Assert.That(loaded.Value, Is.True);
            var was = store.ReadSlot(1);
            var read = LevelState.FromWork(g.Level, LevelWork.Parse(was[SaveGames.LevelFile(g.Level)], g.Level, Menzo.Levels), g.Numbers);
            for (int i = 0; i < read.Fixtures.Count; i++) g.Here.Fixtures[i].Frame = read.Fixtures[i].Frame;
            var now = SaveGames.Files(g, SaveGames.SlotName(store, 1));
            Assert.That(now.Keys, Is.EquivalentTo(was.Keys));
            Assert.Multiple(() =>
            {
                foreach (var name in was.Keys)
                {
                    var d = Differences(was[name], now[name], name == SaveGames.SaveFile ? SaveGame.TitleSize : 1);
                    if (name != SaveGames.SaveFile && name != SaveGames.LevelFile(g.Level) && d.Count == 1 && MapCellsApart(was[name], now[name]) == 1) continue;
                    Assert.That(d, Is.Empty, $"{name}: {Shown(was[name], now[name], d)}");
                }
            });
        }

        // How many cells the maps of two files of a level have apart.
        static int MapCellsApart(byte[] a, byte[] b) =>
            Map(a) is byte[] x && Map(b) is byte[] y ? x.Zip(y, (p, q) => p == q ? 0 : 1).Sum() : 0;

        static byte[] Map(byte[] file) => LevelWork.Parse(file, 0, Menzo.Levels).Level.Automap;

        // ------------------------------------------------------------------ games changed here

        internal static GameState Started()
        {
            var g = Game();
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Open(GameData.RequireSave(Menzo.Key), Menzo.Saves)));
            return g;
        }

        internal static GameState Loaded(ISaveStore store, int slot, GameState into = null)
        {
            var g = into ?? Game();
            var loaded = new Out<bool>();
            TestWorld.RunClicking(g, SaveGames.Load(g, store, slot, loaded));
            Assert.That(loaded.Value, Is.True, "loaded");
            return g;
        }

        const int Lantern = 6, Container = 3, WithDoors = 18, OnArrival = 0x3e;

        // A game in which much has changed: a door stands open, an item was put down, a container is full, a lantern burns,
        // the party has been in a second level and levitates.
        static GameState Changed(out CellRecord door)
        {
            var g = Started();
            int first = g.Level, x = g.PartyX >> 16, y = g.PartyY >> 16, facing = g.Facing;
            TestWorld.RunClicking(g, GameWorld.Start(g, null, WithDoors, 5, 5, 0));
            door = g.Here.Doors.Doors[3];
            door.Flags |= 4;                // the game lets the player open it
            Assert.That(g.Here.Doors.TryToggle(door, true), Is.True, "the door starts to open");
            for (int i = 0; i < 40; i++) g.Here.Doors.Step();
            (g.Here.Monsters[0].Hp, g.Here.Monsters[0].Col) = (7, g.Here.Monsters[0].Col + 0x1234);
            g.SetQuestFlag(OnArrival);
            TestWorld.RunClicking(g, GameWorld.Start(g, null, first, x, y, facing));
            g.SetQuestFlag(OnArrival);      // an arrival clears it, a load must not
            Assert.That((door.Arg6, door.Arg7), Is.EqualTo(((byte)DoorLeaves.Open, (byte)0)), "the door stands open");
            TestWorld.RunClicking(g, FloorItems.DropChecked(g, 0xa0, 0x21, 1, g.PartyX, g.PartyY, false, false));
            for (int s = 0; s < g.Containers[Container].Slots.Length; s++) Containers.StoreSlot(g, Container, s, 0x20 + s, s & 1);
            g.Party[0].Items[0] = g.Items.Switched[Lantern].On;
            g.SwitchedBurn[Lantern] = 5;
            g.Party[1].Effects2 |= 1 << MenzoHeight.LevitateEffect - Character.FirstWordEffects;
            g.PartyHeight = 300;
            TestWorld.RunClicking(g, ViewRedraw.Redraw(g));
            return g;
        }

        /// <summary>Everything changed is there again after saving and loading, and the loaded game saved again has the same bytes.</summary>
        [Test]
        public void AChangedGameComesBack()
        {
            var g = Changed(out var door);
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 3, "changed"), Is.True);
            var h = Loaded(store, 3);
            var item = g.Here.FloorItems.First(o => !o.Absent);
            Assert.Multiple(() =>
            {
                Assert.That(h.Levels.Keys, Is.EquivalentTo(g.Levels.Keys), "the levels");
                Assert.That(h.Levels[WithDoors].Doors.Doors.Select(d => (d.X, d.Y, d.Arg6)), Is.EqualTo(g.Levels[WithDoors].Doors.Doors.Select(d => (d.X, d.Y, d.Arg6))).And.Member((door.X, door.Y, (byte)DoorLeaves.Open)), "the open door");
                Assert.That(h.Levels[WithDoors].Monsters.Select(m => (m.Type, m.Hp, m.Col, m.Row)), Is.EqualTo(g.Levels[WithDoors].Monsters.Select(m => (m.Type, m.Hp, m.Col, m.Row))), "the figures");
                Assert.That(h.TestQuestFlag(OnArrival), Is.Not.EqualTo(0), "no arrival's rules");
                Assert.That(h.Here.FloorItems.Any(o => !o.Absent && (o.Col, o.Row, o.Type) == (item.Col, item.Row, item.Type)), Is.True, "the item put down");
                Assert.That(h.Containers[Container].Slots, Is.EqualTo(g.Containers[Container].Slots), "the container");
                Assert.That(h.Containers[Container].Mask, Is.EqualTo(g.Containers[Container].Mask), "what is known in it");
                Assert.That((h.SwitchedBurn[Lantern], h.Party[0].Items[0]), Is.EqualTo((5, g.Items.Switched[Lantern].On)), "the burning lantern");
                Assert.That((h.PartyHeight, MenzoHeight.Levitating(h)), Is.EqualTo((300, true)), "the levitating party");
                Assert.That((h.Level, h.PartyX, h.PartyY, h.Facing, h.Clock.GameClock), Is.EqualTo((g.Level, g.PartyX, g.PartyY, g.Facing, g.Clock.GameClock)), "place and time");
            });
            var was = store.ReadSlot(3);
            for (int i = 0; i < g.Here.Fixtures.Count; i++) h.Here.Fixtures[i].Frame = g.Here.Fixtures[i].Frame;
            foreach (var file in SaveGames.Files(h, "changed")) Same(file.Key, was[file.Key], file.Value);
        }

        /// <summary>Played on with the same keys and random numbers, the loaded game comes to the same state as the one it was saved from.</summary>
        [Test]
        public void TheLoadedGameGoesOnAsTheSavedOne()
        {
            var store = new MemorySaveStore();
            var start = Changed(out _);
            start.PartyHeight = MenzoHeight.Floor;                  // who levitates stays in place
            var g = Loaded(Saved(store, start, 3), 3);              // loaded itself, so that both have drawn their first view
            Assert.That(SaveGames.Save(g, store, 4, "on"), Is.True);
            var h = Loaded(store, 4);
            for (int i = 0; i < g.Here.Fixtures.Count; i++) h.Here.Fixtures[i].Frame = g.Here.Fixtures[i].Frame;
            foreach (var s in new[] { g, h })
            {
                s.Random.Seed(5);
                var p = new Player(s);
                foreach (int key in new[] { Keyboard.ScanUp, Keyboard.ScanPageUp, Keyboard.ScanUp, Keyboard.ScanDown }) p.Hold(key, 40);
                p.Frames(200);
            }
            var a = SaveGames.Files(g, "on");
            var b = SaveGames.Files(h, "on");
            Assert.That((g.PartyX, g.PartyY), Is.Not.EqualTo((Loaded(store, 4).PartyX, Loaded(store, 4).PartyY)), "the party walked");
            foreach (var file in a) Same(file.Key, file.Value, b[file.Key]);
        }

        static void Same(string name, byte[] was, byte[] now)
        {
            var d = Differences(was, now, 0);
            Assert.That(d, Is.Empty, $"{name}: {Shown(was, now, d)}");
        }

        static ISaveStore Saved(ISaveStore store, GameState g, int slot)
        {
            Assert.That(SaveGames.Save(g, store, slot, "saved"), Is.True);
            return store;
        }

        /// <summary>A counter whose reason the engine does not know keeps it: saved unchanged as it was, one more with one more member under its effect.</summary>
        [Test]
        public void ACounterKeepsWhatItHeld()
        {
            const int At = 0x2F2E, Effect = 0x20;
            var store = new MemorySaveStore();
            var file = SaveGames.Files(Started(), "counter").ToDictionary(f => f.Key, f => f.Value);
            file[SaveGames.SaveFile][At] = 2;
            store.ReplaceSlot(3, file);
            var g = Loaded(store, 3);
            Assert.That(SaveGames.Files(g, "counter")[SaveGames.SaveFile][At], Is.EqualTo(2));
            Someone(g).Effects2 |= 1 << Effect - Character.FirstWordEffects;
            Assert.That(SaveGames.Files(g, "counter")[SaveGames.SaveFile][At], Is.EqualTo(3));
        }

        /// <summary>The woken figurine sleeps again after a load too, at the time it would have.</summary>
        [Test]
        public void TheFigurineStillTiresAfterLoading()
        {
            var store = new MemorySaveStore();
            var g = Started();
            var owner = Someone(g);
            owner.Name = "DRIZZT";
            owner.Status |= 0x80;
            owner.Items[PartyInventory.SlotHand0] = 0x79;
            ((MenzoHooks)g.Story).FigurineSleepsAt = g.Clock.GameClock + 100;
            store.ReplaceSlot(3, SaveGames.Files(g, "figurine").ToDictionary(f => f.Key, f => f.Value));
            g = Loaded(store, 3);
            MenzoStory.FigurineTires(g);
            Assert.That(PartyInventory.HasItem(g, 0x79), Is.True, "still awake");
            g.Clock.GameClock += 100;
            MenzoStory.FigurineTires(g);
            Assert.That((PartyInventory.HasItem(g, 0x79), PartyInventory.HasItem(g, 0x78)), Is.EqualTo((false, true)), "asleep");
        }

        static Character Someone(GameState g) => g.Party.First(c => c != null && (c.Status & Character.StatusEmpty) == 0);

        /// <summary>The bonus a spell gave a weapon goes with it from the hand to the cursor, into the pack and into a save, and nobody else's item gets it; at midnight it ends.</summary>
        [Test]
        public void TheBonusGoesWithTheItem()
        {
            const int Hand = PartyInventory.SlotHand0, Pack = 6, Bonus = 3;
            var g = Started();
            int m = Array.IndexOf(g.Party, Someone(g));
            var c = g.Party[m];
            int sword = Enumerable.Range(0, 0x100).First(t => ItemRules.IsWeapon(g, t));
            (c.Items[Hand], c.Items[Pack], c.SlotBonus[Hand]) = (sword, -1, Bonus);
            InventoryScreenTests.Open(g);
            MenzoInventoryTests.Click(g, MenzoInventoryTests.OnDoll(g, m, Hand));
            Assert.That((g.HeldBonus, c.SlotBonus[Hand]), Is.EqualTo((Bonus, 0)), "on the cursor");
            MenzoInventoryTests.Click(g, MenzoInventoryTests.InPack(m, Pack));
            Assert.That((g.HeldBonus, c.SlotBonus[Pack]), Is.EqualTo((0, Bonus)), "in the pack");
            var store = new MemorySaveStore();
            SaveGames.Save(g, store, 3, "bonus");
            var h = Loaded(store, 3);
            Assert.That(h.Party[m].SlotBonus[Pack], Is.EqualTo(Bonus), "in the save");
            h.Clock.TimeOfDay = 23 << 16;
            (h.Clock.EffectPhase, h.Clock.HourMark) = (0, h.Clock.GameClock - ClockState.TicksPerHour);
            TestWorld.RunClicking(h, GameClock.AdvanceTime(h));
            Assert.That(h.Party[m].SlotBonus[Pack], Is.EqualTo(0), "after midnight");
        }

        /// <summary>A boat ride goes on from the picture it was saved at.</summary>
        [Test]
        public void ABoatRideComesBack()
        {
            var g = Started();
            var store = new MemorySaveStore();
            ((MenzoHooks)g.Story).Boat.Restore(17);
            Assert.That(SaveGames.Save(g, store, 3, "boat"), Is.True);
            Assert.That(((MenzoHooks)Loaded(store, 3).Story).Boat.At, Is.EqualTo(17));
        }

        /// <summary>
        /// Loading in play leaves nothing of the running game (DF-E299, DF-E300): the party has stood in its cell already, so
        /// no trigger there runs again, the half hours count from the loaded clock, and the rules of an arrival stay out.
        /// </summary>
        [Test]
        public void NothingOfTheRunningGameIsLeft()
        {
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(Started(), store, 3, "early"), Is.True);
            var late = Started();
            (late.Motion.LastRow, late.Motion.LastCol) = (1, 2);
            late.Clock.EffectMark += 1000000;
            Loaded(store, 3, late);
            Assert.That((late.Motion.LastRow, late.Motion.LastCol), Is.EqualTo(((short)(late.PartyY >> 16), (short)(late.PartyX >> 16))), "the cell entered");
            Assert.That(late.Clock.EffectMark, Is.EqualTo(late.Clock.GameClock), "the half hour's mark");
        }

        /// <summary>What is left of the ward of a helm that was taken off is there after loading when the helm is put on again (DF-E684).</summary>
        [Test]
        public void TheWardOfAHelmTakenOffIsSaved()
        {
            const int Ward = 0x2e, Left = 1000;
            var g = Started();
            int m = Array.IndexOf(g.Party, Someone(g));
            PartyInventory.Put(g, m, PartyInventory.SlotHead, g.Items.Helms[0], 0);
            MemberEffects.Set(g.Party[m], Ward);
            g.Party[m].EffectTimer[Ward] = g.Clock.GameClock + Left;
            PartyInventory.Put(g, m, PartyInventory.SlotHead, -1, 0);
            var h = Loaded(Saved(new MemorySaveStore(), g, 3), 3);
            PartyInventory.Put(h, m, PartyInventory.SlotHead, h.Items.Helms[0], 0);
            Assert.That((h.Party[m].HasEffect(Ward), h.Party[m].EffectTimer[Ward] - h.Clock.GameClock), Is.EqualTo((true, Left)));
        }

        /// <summary>The point of strength of the helm: one the original gave is taken with it, one refused at the limit is not.</summary>
        [TestCase(0, 1)] [TestCase(1, 1)] [TestCase(-1, 0)]
        public void TheHelmTakesWhatItGave(int kept, int taken)
        {
            var g = Started();
            var c = g.Party[0];
            c.Items[PartyInventory.SlotHead] = -1;
            c.Ability[0] = 12;
            c.ItemStrengthSaved[1] = kept;
            MenzoHelm.Off(g, 0, g.Items.Helms[1]);
            Assert.That(c.Ability[0], Is.EqualTo(12 - taken));
        }

        // ------------------------------------------------------------------ the way through the screens

        // The main loop with the pointer: a click pressed and let go, a key, frames.
        sealed class Player
        {
            public readonly GameState G;
            readonly SequenceRunner runner;
            public Player(GameState g, IEnumerable<Request> sequence = null) { G = g; runner = new SequenceRunner(sequence ?? Menzo.World.Loop(g), g); runner.Advance(0, null); }
            public void Frames(int n) { for (int i = 0; i < n; i++) runner.Advance(MenzoMainLoop.FrameTicks, null); }
            public void Click(int col, int row, int button = Mouse.ButtonLeft)
            {
                runner.Advance(1, new[] { InputEvent.Pointer(0, col, row) });
                runner.Advance(1, new[] { InputEvent.Pointer(button, col, row) });
                Frames(2);
                runner.Advance(1, new[] { InputEvent.Pointer(0, col, row) });
                Frames(3);
            }
            public void Key(params int[] scans)
            {
                foreach (int k in scans) runner.Advance(1, new[] { InputEvent.KeyDown(k) });
                Frames(1);
                foreach (int k in scans) runner.Advance(1, new[] { InputEvent.KeyUp(k | 0x80) });
                Frames(2);
            }
            public void Hold(int scan, int frames)
            {
                runner.Advance(1, new[] { InputEvent.KeyDown(scan) });
                Frames(frames);
                runner.Advance(1, new[] { InputEvent.KeyUp(scan | 0x80) });
            }
            public void Entry(int entry) => Click(MenzoMenu.Col + 10, MenzoMenu.Row + entry * MenzoMenu.EntryRows + 8);
        }

        /// <summary>
        /// The player's way: a box at the top of the view opens the menu, save and a slot take a name, load brings the place
        /// back, the right button leaves the menu; the quick areas and the keys save and load without it.
        /// </summary>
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
            p.Click(10, 10);
            Assert.That(g.MenuOpen, Is.True, "the menu");
            p.Entry(GameMenu.Save);
            Assert.That(g.Screen.FullOpen, Is.True, "the save screen");
            p.Click(l.ButtonCol + 4, l.FirstRow + 2 * l.SlotRows + 4);
            p.Key(0x1e);        // a
            p.Key(0x1c);        // Enter
            p.Frames(5);
            Assert.That((store.Exists(3), g.Screen.FullOpen, g.MenuOpen), Is.EqualTo((true, false, true)), "saved, back in the menu");
            Assert.That(SaveGames.SlotName(store, 3), Is.EqualTo("A"));
            g.PartyX += 0x2000;
            p.Entry(GameMenu.Load);
            p.Click(l.ButtonCol + 4, l.FirstRow + 2 * l.SlotRows + 4);
            p.Frames(5);
            Assert.That((g.PartyX, g.Screen.FullOpen, g.MenuOpen), Is.EqualTo((x, false, true)), "loaded, back in the menu");
            g.SetQuestFlag(0x34);                       // before that nobody wants to rest
            p.Entry(GameMenu.Rest);
            Assert.That(g.MenuOpen, Is.True, "an entry not built yet leaves the menu open");
            p.Click(10, 10, Mouse.ButtonRight);
            Assert.That(g.MenuOpen, Is.False, "left by the right button");

            p.Click(118, 300);                          // the quick save
            Assert.That(store.Exists(0), Is.True, "the quick save");
            Assert.That(Beeps(g), Is.EqualTo(1), "its beep");
            g.PartyX += 0x2000;
            p.Click(118, 360);                          // the quick load
            Assert.That(g.PartyX, Is.EqualTo(x), "the quick load");
            var before = store.ReadSlot(0);
            p.Key(0x1f);                                // S
            Assert.That(store.ReadSlot(0), Is.Not.SameAs(before), "the key S");
            g.PartyX += 0x2000;
            p.Key(0x13);
            Assert.That(g.PartyX, Is.Not.EqualTo(x), "R alone does nothing");
            p.Key(Keyboard.ScanLeftShift, 0x13);        // Shift and R
            Assert.That(g.PartyX, Is.EqualTo(x), "Shift and R");
        }

        static int Beeps(GameState g)
        {
            int n = 0;
            while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.Beep) n++;
            return n;
        }

        /// <summary>
        /// The options from the menu: a switch, both volume sliders at their ends and past them, the brightness; the right
        /// button leaves to the menu, and the file holds them in its sixteen bytes, the bytes behind the options as they were.
        /// </summary>
        [Test]
        public void TheOptionsAndTheirFile()
        {
            var g = Started();
            g.UseStyle(PlayStyle.Original);             // the game's own menu
            var store = new Screens.OptionsScreenTests.MemoryStore();
            g.Options.Store = store;
            var p = new Player(g);
            int Row(int line) => 0xf + line * 0x1e + 4;
            p.Click(300, 10);
            p.Entry(GameMenu.Options);
            Assert.That(g.Screen.FullOpen, Is.True, "the options");
            p.Click(110, Row(OptionsScreen.Floors));
            p.Click(0xb0 + 37, Row(OptionsScreen.Music));
            p.Click(319, Row(OptionsScreen.Sound));
            p.Click(0xb0 + 60, Row(OptionsScreen.Sound));
            p.Click(120, Row(OptionsScreen.Music));
            p.Click(0x7c + 30, Row(OptionsScreen.Palette));
            p.Click(110, Row(10));                      // the window's size is no line here
            Assert.That((g.Options.Floors, g.Options.Music, g.Options.Sound, g.Music.PlayerVolume, g.Sound.PlayerVolume, g.Options.PaletteIntensity), Is.EqualTo((0, 0, 1, 37, 60, 3)));
            p.Click(110, 100, Mouse.ButtonRight);
            Assert.That((g.Screen.FullOpen, g.MenuOpen), Is.EqualTo((false, true)), "back in the menu");
            Assert.That(store.File, Is.EqualTo(new byte[] { 9, 0, 1, 1, 1, 0x80, 1, 0, (byte)g.FogLimit, 3, 0, 37, 60, 0, 1, 0 }));

            var next = Game();
            next.Options.Store = store;
            Assert.That(OptionsFile.Load(next), Is.True);
            Assert.That((next.Options.Floors, next.Options.Music, next.Music.PlayerVolume, next.Sound.PlayerVolume), Is.EqualTo((0, 0, 37, 60)));
            Assert.That(next.Options.Tail, Is.EqualTo(new byte[] { 0, 1, 0 }));
        }

        /// <summary>The options from the play screen's area: the right click that leaves them does nothing in the play screen below, whose quick save lies there.</summary>
        [Test]
        public void TheClickThatLeavesTheOptionsEndsThere()
        {
            var g = Started();
            var store = new MemorySaveStore();
            g.SaveStore = store;
            var p = new Player(g);
            p.Click(118, 280);
            Assert.That(g.Screen.FullOpen, Is.True, "the options");
            p.Click(118, 300, Mouse.ButtonRight);
            p.Frames(20);                               // longer than a double click may take
            Assert.That((g.Screen.FullOpen, g.UiScreen, store.Exists(0)), Is.EqualTo((false, 0, false)));
        }

        /// <summary>From the title a saved game is chosen on the load screen, and the game goes on with it.</summary>
        [Test]
        public void TheTitleLoadsASavedGame()
        {
            var g = Started();
            g.UseStyle(PlayStyle.Original);             // the game's own menu
            var store = new MemorySaveStore();
            g.SaveStore = store;
            var l = g.SaveScreen;
            var p = new Player(g);
            g.PartyX += 0x2000;
            int x = g.PartyX;
            p.Click(300, 10);
            p.Entry(GameMenu.Save);
            p.Click(l.ButtonCol + 4, l.FirstRow + 2 * l.SlotRows + 4);
            p.Key(0x1e);
            p.Key(0x1c);
            p.Frames(5);
            Assert.That(store.Exists(3), Is.True);

            var next = Game();
            next.UseStyle(PlayStyle.Original);
            next.SaveStore = store;
            p = new Player(next, MenzoStory.Main(next, SaveGame.Open(GameData.RequireSave(Menzo.Key), Menzo.Saves), new ProgramConfig { IntroDone = true }));
            p.Frames(20);
            p.Click(100, 317);
            p.Frames(30);
            p.Click(l.ButtonCol + 4, l.FirstRow + 2 * l.SlotRows + 4);
            p.Frames(40);
            Assert.That((next.Level, next.PartyX, next.Screen.FullOpen), Is.EqualTo((g.Level, x, false)), "loaded");
            for (int k = 0; k < 3 && !next.MenuOpen; k++) p.Click(300, 10);     // a remark may stand first
            Assert.That(next.MenuOpen, Is.True, "the game runs");
        }
    }
}
