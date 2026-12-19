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

        // The quick start's slot in a store in memory: SAVE.DAT and LEV022.DAT as shipped (the game folder is only read).
        static MemorySaveStore QuickStartStore()
        {
            var store = new MemorySaveStore();
            store.ReplaceSlot(1, new Dictionary<string, byte[]>
            {
                [SaveGames.SaveFile] = QuickStartFile("SAVE.DAT"),
                [SaveGames.LevelFile(22)] = QuickStartFile("LEV022.DAT"),
            });
            return store;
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
        }

        /// <summary>
        /// The kernel probe through the game (integ/save1.txt): the quick start's slot loaded into the running game and
        /// saved at once gives SAVE.DAT from 0x32 and LEV022.DAT from byte 1 as loaded. The level comes from the slot's work
        /// file, not from the level the game had (its figure's hit points as stored). Once the automap stage builds a level's
        /// automap cells when it is written, exactly 41 of the quick start's stored cells differ: the file holds them by a rule
        /// without two of automap_build_cells' branches (docs/formats/levels.md, "Saved levels").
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
            if (g.BuildAutomapCells == null) Assert.That(d, Is.Empty, "the automap cells as read");
            else Assert.That(d, Has.Count.EqualTo(41), "the automap cells built");
        }

        /// <summary>
        /// B151: a work file whose header counts more figures than the game's table holds (100) is rejected; a work file cut
        /// short is rejected (B153's other half: the original read the notes' length over its counter).
        /// </summary>
        [Test]
        public void ADamagedWorkFileIsRejected()
        {
            var lev = QuickStartFile("LEV022.DAT");
            var work = LevelWork.Parse(lev, 22, Strahd.Levels);
            work.Monsters = new byte[101 * PlacedObject.Size];
            var tooMany = work.ToBytes();
            work.Monsters = new byte[100 * PlacedObject.Size];
            Assert.That(LevelWork.Parse(work.ToBytes(), 22, Strahd.Levels).Monsters.Length, Is.EqualTo(100 * PlacedObject.Size), "100 figures read");
            Assert.Throws<InvalidDataException>(() => LevelWork.Parse(tooMany, 22, Strahd.Levels), "101 figures");
            Assert.Throws<InvalidDataException>(() => LevelWork.Parse(lev.Take(lev.Length - 600).ToArray(), 22, Strahd.Levels), "cut short");
        }

        /// <summary>
        /// DF-E60: loading a slot with no save, or one whose level file does not read, leaves the running game as it was:
        /// its levels, the level it is on and the party's place. The slot's name is "" without a SAVE.DAT.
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
            foreach (int slot in new[] { 3, 4 })
            {
                var loaded = new Out<bool> { Value = true };
                TestWorld.RunClicking(g, SaveGames.Load(g, store, slot, loaded));
                Assert.That(loaded.Value, Is.False, $"slot {slot}");
                Assert.That((g.Levels.Count, g.Levels.GetValueOrDefault(22), g.Here, g.Level), Is.EqualTo((1, here, here, 22)), $"slot {slot}: the game as it was");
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
    }
}
