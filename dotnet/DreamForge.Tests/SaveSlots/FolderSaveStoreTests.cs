// SPDX-License-Identifier: GPL-3.0-only
// The saves on disk (Simulation/Files/FolderSaveStore): a slot replaced whole or not at all (DF-E64), the game's
// folder read as a fall-back and never written. Each test works in a folder of its own under the system's temp
// folder, removed afterwards.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.SaveSlots
{
    public class FolderSaveStoreTests
    {
        string root, game;

        [SetUp]
        public void MakeFolders()
        {
            string temp = Path.Combine(Path.GetTempPath(), "dreamforge-saves-" + Guid.NewGuid().ToString("N"));
            root = Path.Combine(temp, "player");
            game = Path.Combine(temp, "game");
            Directory.CreateDirectory(Path.Combine(game, "save01"));
            File.WriteAllBytes(Path.Combine(game, "save01", "save.dat"), new byte[] { 1, 2, 3 });
        }

        [TearDown]
        public void RemoveFolders() => Directory.Delete(Path.GetDirectoryName(root), true);

        static Dictionary<string, byte[]> Files(params (string, byte)[] files) => files.ToDictionary(f => f.Item1, f => new[] { f.Item2 });

        /// <summary>A slot the player's folder lacks is read from the game's; saving into it writes only the player's.</summary>
        [Test]
        public void TheGamesFolderIsReadNeverWritten()
        {
            var store = new FolderSaveStore(root, game);
            Assert.That((store.Exists(1), store.ReadFile(1, "SAVE.DAT")), Is.EqualTo((true, new byte[] { 1, 2, 3 })), "read from the game's folder, regardless of case");
            Assert.That(store.ReplaceSlot(1, Files(("save.dat", 9), ("lev022.dat", 8))), Is.True);
            Assert.That(store.ReadSlot(1).OrderBy(f => f.Key).Select(f => (f.Key, f.Value[0])), Is.EqualTo(new[] { ("LEV022.DAT", (byte)8), ("SAVE.DAT", (byte)9) }), "the player's slot, names in upper case");
            Assert.That(File.ReadAllBytes(Path.Combine(game, "save01", "save.dat")), Is.EqualTo(new byte[] { 1, 2, 3 }), "the game's folder unchanged");
            Assert.That(Directory.GetDirectories(game).Length, Is.EqualTo(1));
        }

        /// <summary>A slot's time is its SAVE.DAT's, from the folder the slot is read from; an empty slot has none.</summary>
        [Test]
        public void ASlotTellsWhenItWasSaved()
        {
            var old = new DateTime(1995, 4, 3, 2, 1, 0);
            File.SetLastWriteTime(Path.Combine(game, "save01", "save.dat"), old);
            var store = new FolderSaveStore(root, game);
            Assert.That((store.SavedAt(1), store.SavedAt(2)), Is.EqualTo(((DateTime?)old, (DateTime?)null)));
            store.ReplaceSlot(1, Files(("SAVE.DAT", 9)));
            Assert.That(store.SavedAt(1), Is.GreaterThan(old), "the player's own save");
        }

        /// <summary>DF-E64: a slot that cannot be written whole keeps what it held, and no half-written folder stays.</summary>
        [Test]
        public void AFailedSaveKeepsTheSlot()
        {
            var store = new FolderSaveStore(root);
            Assert.That(store.ReplaceSlot(2, Files(("SAVE.DAT", 5), ("LEV001.DAT", 6))), Is.True);
            Assert.That(store.ReplaceSlot(2, Files(("SAVE.DAT", 7), ("NO/SUCH/FOLDER.DAT", 8))), Is.False, "a file that cannot be written");
            Assert.That(store.ReadSlot(2).OrderBy(f => f.Key).Select(f => (f.Key, f.Value[0])), Is.EqualTo(new[] { ("LEV001.DAT", (byte)6), ("SAVE.DAT", (byte)5) }), "the slot as it was");
            Assert.That(Directory.GetDirectories(root).Select(Path.GetFileName), Is.EqualTo(new[] { "SAVE02" }), "nothing left beside it");
            Assert.That(store.ReplaceSlot(2, Files(("SAVE.DAT", 4))), Is.True);
            Assert.That(store.ReadSlot(2).Keys, Is.EqualTo(new[] { "SAVE.DAT" }), "a replaced slot holds only the new files");
        }

        /// <summary>A saves' folder in the game's folder, the one only read, is refused: nothing may write there.</summary>
        [Test]
        public void TheSavesMayNotLieInTheGamesFolder()
        {
            Assert.Throws<ArgumentException>(() => new FolderSaveStore(game, game));
            Assert.Throws<ArgumentException>(() => new FolderSaveStore(Path.Combine(game, "saves"), game + Path.DirectorySeparatorChar));
            Assert.DoesNotThrow(() => new FolderSaveStore(root, game));
        }

        /// <summary>A save cut off between its two moves left only SAVE02.old: the slot still reads its save, and the next save leaves nothing beside it.</summary>
        [Test]
        public void ASaveCutOffBetweenItsMovesKeepsTheSlot()
        {
            Directory.CreateDirectory(Path.Combine(root, "SAVE02.old"));
            File.WriteAllBytes(Path.Combine(root, "SAVE02.old", "SAVE.DAT"), new byte[] { 5 });
            var store = new FolderSaveStore(root, game);
            Assert.That((store.Exists(2), store.ReadFile(2, "SAVE.DAT")), Is.EqualTo((true, new byte[] { 5 })), "the slot as before the cut");
            Assert.That(store.ReplaceSlot(2, Files(("SAVE.DAT", 6))), Is.True);
            Assert.That(Directory.GetDirectories(root).Select(Path.GetFileName), Is.EqualTo(new[] { "SAVE02" }), "nothing left beside it");
        }
    }
}
