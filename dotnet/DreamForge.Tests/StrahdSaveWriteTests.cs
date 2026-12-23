// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession: the quick start SAVE01 (SAVE.DAT and its work file LEV022.DAT) read and written back, as
// revenloft-re's tests do it (tests/res/t_fmt2.c on the formats, tests/integ/save1.txt through the game: the save from
// byte 0x32, the level file from byte 1; commit 10017b3), and a level changed in the game kept through a save.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StrahdSaveWriteTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        static byte[] QuickStartFile(string name)
        {
            string dir = Path.GetDirectoryName(GameData.RequireSave(Strahd.Key));
            string path = DataPaths.FindFile(new[] { dir }, name);
            if (path == null) Assert.Ignore($"SAVE01/{name} of '{Strahd.Key}' not found in its game folder.");
            return File.ReadAllBytes(path);
        }

        // The quick start's slot in a store in memory: SAVE.DAT and LEV022.DAT as shipped (the game folder is only read);
        // also the title's continue (World/NewGameTests).
        internal static MemorySaveStore QuickStartStore()
        {
            var store = new MemorySaveStore();
            store.ReplaceSlot(1, new Dictionary<string, byte[]>
            {
                [SaveGames.SaveFile] = QuickStartFile("SAVE.DAT"),
                [SaveGames.LevelFile(22)] = QuickStartFile("LEV022.DAT"),
            });
            return store;
        }

        /// <summary>DF-E299, DF-E300, DF-E725, DF-E726: after loading in play the loaded cell is the last cell, the half hours count from the loaded clock and from the first, and the party stands, no click waiting.</summary>
        [Test]
        public void LoadingLeavesNothingOfTheRunningGame()
        {
            var g = TestWorld.QuickStart();
            (g.Motion.LastRow, g.Motion.LastCol) = (1, 2);
            g.Clock.EffectMark += 1000000;
            g.Clock.EffectPhase = 3;
            (g.Motion.Velocity[0], g.Motion.TurnAccum, g.Motion.MouseTurnAccum, g.Input.TurnHundredths) = (160, 7, 8, 9);
            g.Input.ClickHead = (g.Input.ClickTail + 1) % InputState.ClickRingSize;
            g.Input.ClickDeferPending = true;
            TestWorld.RunClicking(g, SaveGames.Load(g, QuickStartStore(), 1, new Out<bool>()));
            Assert.That((g.Motion.LastRow, g.Motion.LastCol), Is.EqualTo(((short)(g.PartyY >> 16), (short)(g.PartyX >> 16))), "the cell entered");
            Assert.That(g.Clock.EffectMark, Is.EqualTo(g.Clock.GameClock), "the half hour's mark");
            Assert.That((g.Clock.EffectPhase, g.Motion.Velocity[0], g.Motion.TurnAccum, g.Motion.MouseTurnAccum, g.Input.TurnHundredths), Is.EqualTo((0, 0, 0, 0, 0)), "the phase and the motion");
            Assert.That((WorldClicks.Pending(g), g.Input.ClickDeferPending), Is.EqualTo((false, false)), "the clicks");
            g.PostMessage("old");
            TestWorld.RunClicking(g, SaveGames.Load(g, QuickStartStore(), 1, new Out<bool>()));
            Assert.That((g.MessagePending, g.MessageExpires < g.Clock.Ticks), Is.EqualTo((0, true)), "the message line (DF-E301)");
        }

        /// <summary>Saved at once after an arrival whose cell has a trigger, also under the longest name, the loaded party enters the cell with its first step; once entered, it does not enter it again.</summary>
        [TestCase(-1, true, "arrived")]
        [TestCase(-1, true, "a name of forty-nine characters, as many as go in")]
        [TestCase(93, false, "arrived")]
        public void ACellArrivedInIsEnteredAfterLoading(int lastRow, bool pending, string name)
        {
            var g = TestWorld.QuickStart();
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 10));
            (g.PartyX, g.PartyY) = (22 << 16 | 0x8000, 93 << 16 | 0x8000);
            (g.Motion.LastRow, g.Motion.LastCol) = (lastRow, 22);
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 2, name), Is.True);
            var loaded = new Out<bool>();
            TestWorld.RunClicking(g, SaveGames.Load(g, store, 2, loaded));
            Assert.That((loaded.Value, g.Motion.LastRow), Is.EqualTo((true, pending ? -1 : 93)));
        }

        // The offsets from <from> on where two files differ, and a difference in length.
        static List<int> Differences(byte[] a, byte[] b, int from)
        {
            var d = new List<int>();
            for (int i = from; i < System.Math.Min(a.Length, b.Length); i++) if (a[i] != b[i]) d.Add(i);
            if (a.Length != b.Length) d.Add(-1);
            return d;
        }

        /// <summary>
        /// The kernel probe on the formats (t_fmt2.c): SAVE.DAT read and written gives the same bytes from 0x32 and the same
        /// name; LEV022.DAT read as a work file and written gives the same bytes from byte 1, byte 0 zero (B152: 0xdf as shipped).
        /// </summary>
        [Test]
        public void QuickStartFilesWriteBackTheSameBytes()
        {
            var save = QuickStartFile("SAVE.DAT");
            var parsed = SaveGame.Parse(save, Strahd.Saves);
            var written = parsed.ToBytes();
            Assert.That(Differences(save, written, SaveGame.TitleSize), Is.Empty, "SAVE.DAT from 0x32");
            Assert.That(SaveGame.Parse(written, Strahd.Saves).Title, Is.EqualTo(parsed.Title), "the name");

            var capacities = StrahdItems.Tables.Containers.Select(c => c.Capacity).ToArray();
            Assert.That(parsed.ReadContainers(capacities), Is.True, "the containers split");
            Assert.That(Differences(save, parsed.ToBytes(), SaveGame.TitleSize), Is.Empty, "SAVE.DAT from 0x32, the containers written slot by slot");

            var lev = QuickStartFile("LEV022.DAT");
            var work = LevelWork.Parse(lev, 22, Strahd.Levels);
            var back = work.ToBytes();
            Assert.That(Differences(lev, back, 1), Is.Empty, "LEV022.DAT from byte 1");
            Assert.That(back[0], Is.EqualTo(0), "byte 0 (B152)");
            work.Level.Header.FogRange = 7;
            Assert.That(work.ToBytes()[Level.PrefixSize + 0x29A], Is.EqualTo(7), "a header field the game changes (the fog range) is written from the field");
        }

        /// <summary>
        /// The kernel probe through the game (integ/save1.txt): the quick start's slot loaded into the running game and
        /// saved at once gives SAVE.DAT from 0x32 and LEV022.DAT from byte 1 as loaded. The level comes from the slot's work
        /// file, not from the level the game had (its figure's hit points as stored). The level's automap cells are built when
        /// it is written (level_save_work), so exactly 41 of the quick start's stored cells differ: the file holds them by a
        /// rule without two of automap_build_cells' branches (docs/formats/levels.md, "Saved levels").
        /// </summary>
        [Test]
        public void QuickStartLoadedAndSavedGivesTheSameFiles()
        {
            var g = TestWorld.QuickStart();
            g.Here.Monsters[0].Hp = 12345;
            var loaded = new Out<bool>();
            TestWorld.RunClicking(g, SaveGames.Load(g, QuickStartStore(), 1, loaded));
            Assert.That(loaded.Value, Is.True, "loaded");
            var lev = QuickStartFile("LEV022.DAT");
            var work = LevelWork.Parse(lev, 22, Strahd.Levels);
            Assert.That(g.Here.Monsters.Select(m => m.Hp), Is.EqualTo(PlacedObject.ListOf(work.Monsters).Select(m => m.Hp)), "the figure as stored");

            var files = SaveGames.Files(g, "TEMP");
            Assert.That(files.Keys, Is.EquivalentTo(new[] { SaveGames.SaveFile, SaveGames.LevelFile(22) }), "files of the slot");
            Assert.That(Differences(QuickStartFile("SAVE.DAT"), files[SaveGames.SaveFile], SaveGame.TitleSize), Is.Empty, "SAVE.DAT from 0x32");
            int cellsAt = System.BitConverter.ToInt32(lev, 1 + 4 * 6) + 4, cells = work.Level.Width * work.Level.Height;
            var d = Differences(lev, files[SaveGames.LevelFile(22)], 1);
            Assert.That(d.Where(i => i < cellsAt || i >= cellsAt + cells), Is.Empty, "LEV022.DAT from byte 1, outside the automap cells");
            Assert.That(d, Has.Count.EqualTo(41), "the automap cells built");
        }

        /// <summary>
        /// B151: a work file whose header counts more figures than the game's table holds (100) is rejected; a work file cut
        /// short is rejected, also one cut inside the notes' length (B153: the original read the length over its counter), and
        /// one with a note that runs past the notes.
        /// </summary>
        [Test]
        public void ADamagedWorkFileIsRejected()
        {
            var lev = QuickStartFile("LEV022.DAT");
            var work = LevelWork.Parse(lev, 22, Strahd.Levels);
            work.Monsters = new byte[100 * PlacedObject.Size];
            var hundred = work.ToBytes();
            Assert.That(LevelWork.Parse(hundred, 22, Strahd.Levels).Monsters.Length, Is.EqualTo(100 * PlacedObject.Size), "100 figures read");
            Assert.Throws<System.InvalidOperationException>(() => { work.Monsters = new byte[101 * PlacedObject.Size]; work.ToBytes(); }, "101 figures are not written");
            int fixturesAt = System.BitConverter.ToInt32(hundred, 1 + 4 * 3);
            var tooMany = hundred.Take(fixturesAt).Concat(new byte[PlacedObject.Size]).Concat(hundred.Skip(fixturesAt)).ToArray();
            System.BitConverter.GetBytes((short)101).CopyTo(tooMany, Level.PrefixSize + Strahd.Levels.CountsOffset);
            Assert.Throws<InvalidDataException>(() => LevelWork.Parse(tooMany, 22, Strahd.Levels), "101 figures");
            Assert.Throws<InvalidDataException>(() => LevelWork.Parse(lev.Take(lev.Length - 600).ToArray(), 22, Strahd.Levels), "cut short");
            int notesAt = System.BitConverter.ToInt32(lev, 1 + 4 * 6) + 4 + work.Level.Width * work.Level.Height;
            Assert.Throws<InvalidDataException>(() => LevelWork.Parse(lev.Take(notesAt + 2).ToArray(), 22, Strahd.Levels), "cut inside the notes' length");
            work = LevelWork.Parse(lev, 22, Strahd.Levels);
            work.Notes = new byte[] { 0, 0, 0, 0, 2, 0, 65, 66 };
            Assert.DoesNotThrow(() => LevelWork.Parse(work.ToBytes(), 22, Strahd.Levels), "a note of two letters");
            work.Notes[4] = 200;
            Assert.Throws<InvalidDataException>(() => LevelWork.Parse(work.ToBytes(), 22, Strahd.Levels), "a note past the notes");
        }

        /// <summary>
        /// DF-E60: loading a slot with no save, one whose level file does not read, one whose containers do not split by the
        /// game's capacities or one whose level the game does not have leaves the running game as it was: its levels, the
        /// level it is on, the party's place and its first member. The slot's name is "" without a SAVE.DAT.
        /// </summary>
        [Test]
        public void LoadingAnEmptyOrDamagedSlotLeavesTheGame()
        {
            var g = TestWorld.QuickStart();
            var here = g.Here;
            var store = QuickStartStore();
            var damaged = (byte[])QuickStartFile("LEV022.DAT").Clone();
            System.BitConverter.GetBytes((short)101).CopyTo(damaged, Level.PrefixSize + Strahd.Levels.CountsOffset);
            store.ReplaceSlot(4, new Dictionary<string, byte[]> { [SaveGames.SaveFile] = QuickStartFile("SAVE.DAT"), [SaveGames.LevelFile(22)] = damaged });
            var save = QuickStartFile("SAVE.DAT");
            int ambient = save.Length - Strahd.Saves.AmbientFromEnd;
            var longer = save.Take(ambient).Append((byte)0).Concat(save.Skip(ambient)).ToArray();
            store.ReplaceSlot(5, new Dictionary<string, byte[]> { [SaveGames.SaveFile] = longer, [SaveGames.LevelFile(22)] = QuickStartFile("LEV022.DAT") });
            var elsewhere = (byte[])save.Clone();
            System.BitConverter.GetBytes(99).CopyTo(elsewhere, Strahd.Saves.LevelAt);
            store.ReplaceSlot(6, new Dictionary<string, byte[]> { [SaveGames.SaveFile] = elsewhere, [SaveGames.LevelFile(22)] = QuickStartFile("LEV022.DAT") });
            var (x, y, first) = (g.PartyX, g.PartyY, g.Party[0]);
            foreach (int slot in new[] { 3, 4, 5, 6 })
            {
                var loaded = new Out<bool> { Value = true };
                TestWorld.RunClicking(g, SaveGames.Load(g, store, slot, loaded));
                Assert.That(loaded.Value, Is.False, $"slot {slot}");
                Assert.That((g.Levels.Count, g.Levels.GetValueOrDefault(22), g.Here, g.Level, g.PartyX, g.PartyY, g.Party[0]),
                            Is.EqualTo((1, here, here, 22, x, y, first)), $"slot {slot}: the game as it was");
            }
            Assert.That((SaveGames.SlotName(store, 3), SaveGames.SlotName(store, 1)), Is.EqualTo(("", "QUICK START PARTY; ELVEN F/M - DWARVEN F/C")), "slot names");
        }

        /// <summary>
        /// DF-E62: a level read from its work file finds each fixture group's fixture from its own fixtures (here fixture 5
        /// made type 5, group 1), as a level read afresh does; the original kept the table of the last level read afresh.
        /// </summary>
        [Test]
        public void ALevelFromItsWorkFileFindsItsGroupFixtures()
        {
            var work = LevelWork.Parse(QuickStartFile("LEV022.DAT"), 22, Strahd.Levels);
            System.BitConverter.GetBytes((ushort)5).CopyTo(work.Fixtures, 5 * PlacedObject.Size + 0xE);
            var here = LevelState.FromWork(22, work);
            Assert.That(here.GroupFixture[1], Is.EqualTo(5), "group 1");
        }

        /// <summary>
        /// A companion who leaves by the story (StrahdParty.Leave, memset 0xff in revenloft-re src/game/party/move.c:317):
        /// its saved record is 0xff in every byte but the status, 0x8000; the fields of the spell books, the spell bar and
        /// Stoneskin included, which the writer puts over the record's bytes.
        /// </summary>
        [Test]
        public void ACompanionWhoLeftIsSavedAsAllFF()
        {
            var g = TestWorld.QuickStart();
            g.Party[1].MageSpells[0] = 0x21;
            g.Party[1].StoneskinCount = 3;
            StrahdParty.Leave(g, 1);
            var b = g.Party[1].Encode(Strahd.Saves);
            var expected = Enumerable.Repeat((byte)0xff, b.Length).ToArray();
            expected[0x10] = 0x00;
            expected[0x11] = 0x80;
            Assert.That(Differences(expected, b, 0), Is.Empty, "0xff but the status");
        }

        /// <summary>
        /// A save that cannot be written (the store full, or 151 missiles) leaves a slot that held a save as it was, every
        /// file and byte (all or nothing).
        /// </summary>
        [Test]
        public void ASaveThatFailsLeavesTheSlotAsItWas()
        {
            var g = TestWorld.QuickStart();
            var store = QuickStartStore();
            var before = store.ReadSlot(1);
            store.Full = true;
            Assert.That(SaveGames.Save(g, store, 1, "FULL"), Is.False, "the store full");
            store.Full = false;
            for (int i = 0; i < 151; i++) g.Missiles.Add(new PlacedObject());
            g.MissileCount = 151;
            Assert.That(SaveGames.Save(g, store, 1, "TOO MANY"), Is.False, "151 missiles");
            var after = store.ReadSlot(1);
            Assert.That(after.Keys, Is.EquivalentTo(before.Keys), "the files");
            foreach (var f in before) Assert.That(after[f.Key], Is.EqualTo(f.Value), f.Key);
        }

        /// <summary>
        /// DF-E65: the party standing in a marked cell (map bit 0x800), whose wall its motion took off the map and keeps in
        /// MotionState.SavedCellWord, is saved with the cell's wall in the work file (the map in memory stays as it is); loaded
        /// into another game, the party stands there again with the wall kept and off the map, as when it entered.
        /// </summary>
        [Test]
        public void SavingInAMarkedCellKeepsItsWall()
        {
            var g = TestWorld.QuickStart();
            int cell = 30 * 4 + 4;
            int word = g.Here.Data.WordAt(cell) | 0x800;
            g.Here.Data.SetWordAt(cell, word);
            (g.Motion.LastRow, g.Motion.LastCol, g.Motion.SavedCellWord) = (4, 4, 1);
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 2, "MARKED"), Is.True, "saved");
            var lev = store.ReadFile(2, SaveGames.LevelFile(22));
            int at = Level.PrefixSize + Strahd.Levels.HeaderSize + 2 * cell;
            Assert.That(lev[at] | lev[at + 1] << 8, Is.EqualTo(word | 1), "the cell with its wall in the file");
            Assert.That(g.Here.Data.WordAt(cell), Is.EqualTo(word), "the map in memory as it was");

            var h = TestWorld.QuickStart();
            var loaded = new Out<bool>();
            TestWorld.RunClicking(h, SaveGames.Load(h, store, 2, loaded));
            Assert.That(loaded.Value, Is.True, "loaded");
            Assert.That((h.Here.Data.WordAt(cell), h.Motion.SavedCellWord, h.Motion.LastRow, h.Motion.LastCol), Is.EqualTo((word, 1, 4, 4)),
                        "standing in the cell: its wall kept, off the map");
        }

        /// <summary>
        /// The data-loss probe: what the party changed on a level it then left (a figure killed, an item dropped) is in the
        /// save and comes back when the save is loaded into another game; the slot's levels replace the ones the loading game
        /// had visited (a level only that game had seen is gone, the saved one is there). Also the smoke test of saving and loading.
        /// </summary>
        [Test]
        public void ALeftLevelsChangesComeBackFromTheSave()
        {
            var g = TestWorld.QuickStart();
            g.Here.Monsters[0].Hp = -4;
            g.Here.FloorItems.Add(new PlacedObject { Row = 5 << 16 | 0x8000, Col = 6 << 16 | 0x8000, Type = 0x20, Cell = 5 * 30 + 6 });
            TestWorld.RunClicking(g, g.EnterLevel(5));
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 2, "LEFT LEVEL 22"), Is.True, "saved");

            var h = TestWorld.QuickStart();
            TestWorld.RunClicking(h, h.EnterLevel(7));
            var loaded = new Out<bool>();
            TestWorld.RunClicking(h, SaveGames.Load(h, store, 2, loaded));
            Assert.That(loaded.Value, Is.True, "loaded");
            Assert.That(h.Levels.Keys, Is.EquivalentTo(new[] { 22, 5 }), "the slot's levels");
            Assert.That((h.Level, h.PartyX, h.PartyY, h.Party[0].Name), Is.EqualTo((5, g.PartyX, g.PartyY, g.Party[0].Name)), "where the party was");
            var left = h.Levels[22];
            Assert.That(left.Monsters[0].Hp, Is.EqualTo(-4), "the figure killed");
            Assert.That(left.FloorItems.Select(i => (i.Type, i.Cell)), Does.Contain((0x20, 5 * 30 + 6)), "the item dropped");
        }

        /// <summary>
        /// The automap's notes are saved with their level, as level_save_work writes them (revenloft-re src/game/level/load.c:128-129:
        /// the chain's size without its ending record, then its bytes) and level_read reads them back (load.c:450-452): a note on
        /// a level left and one on the level the party is on come back when the save is loaded into another game.
        /// </summary>
        [Test]
        public void TheAutomapsNotesComeBackFromTheSave()
        {
            var g = TestWorld.QuickStart();
            NoteAt(g.Here.Notes, 40, 25, "ANNA");
            TestWorld.RunClicking(g, g.EnterLevel(5));
            NoteAt(g.Here.Notes, 16, 10, "KARTE\rZWEI");
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 2, "NOTES"), Is.True, "saved");
            var lev = store.ReadFile(2, SaveGames.LevelFile(22));
            int size = AutomapNotes.Size(g.Levels[22].Notes);
            Assert.That(size, Is.EqualTo(AutomapNotes.HeadSize + 4), "one note of four characters");
            Assert.That(LevelWork.Parse(lev, 22, Strahd.Levels).Level.NotesLength, Is.EqualTo(size), "the notes' length in LEV022.DAT");

            var h = TestWorld.QuickStart();
            var loaded = new Out<bool>();
            TestWorld.RunClicking(h, SaveGames.Load(h, store, 2, loaded));
            Assert.That(loaded.Value, Is.True, "loaded");
            Assert.That(h.Levels[22].Notes, Is.EqualTo(g.Levels[22].Notes), "the left level's note");
            Assert.That(h.Here.Notes, Is.EqualTo(g.Here.Notes), "the note on the party's level");
        }

        // A note at map pixel (x, y) with `text` at the chain's end, as the automap's text entry makes it.
        static void NoteAt(byte[] notes, int x, int y, string text)
        {
            int note = AutomapNotes.Start(notes, x, y);
            foreach (char c in text) AutomapNotes.Add(notes, note, (byte)c);
        }
    }
}
