// SPDX-License-Identifier: GPL-3.0-only
// The options file as a file of the user's (Unity_DF_Alternative/Assets/DreamForge/Simulation/Files/FileOptionsStore.cs):
// read whole or not at all, written whole into a folder it makes, through a file beside it.
using System;
using System.IO;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.State
{
    public class FileOptionsStoreTests
    {
        string folder;

        [SetUp]
        public void MakeFolder() => folder = Path.Combine(Path.GetTempPath(), "dreamforge-options-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void RemoveFolder() { if (Directory.Exists(folder)) Directory.Delete(folder, true); }

        /// <summary>
        /// No file: null (the defaults stay). A write makes the game's folder and the file; a second write replaces it
        /// whole, a shorter one too, and leaves no file beside it; reading gives back what was written last.
        /// </summary>
        [Test]
        public void WritesMakeTheFolderAndReplaceTheFileWhole()
        {
            string path = Path.Combine(folder, "strahd", "GAME.OPT");
            var store = new FileOptionsStore(path);
            Assert.That(store.Read(), Is.Null, "no file yet");

            var first = new byte[GameOptions.FileBytes];
            for (int i = 0; i < first.Length; i++) first[i] = (byte)(i + 1);
            Assert.That(store.Write(first), Is.True);
            Assert.That(File.ReadAllBytes(path), Is.EqualTo(first), "the folder made, the file written");

            var second = new byte[] { 9, 8, 7 };
            Assert.That(store.Write(second), Is.True);
            Assert.That(store.Read(), Is.EqualTo(second), "replaced whole, not written over its start");
            Assert.That(Directory.GetFiles(Path.GetDirectoryName(path)), Is.EqualTo(new[] { path }), "no file left beside it");
        }

        /// <summary>A path that can't be a file (a folder stands there): false, and the folder stays.</summary>
        [Test]
        public void AWriteThatCantBeMadeIsFalse()
        {
            string path = Path.Combine(folder, "GAME.OPT");
            Directory.CreateDirectory(path);
            var store = new FileOptionsStore(path);
            Assert.That(store.Write(new byte[GameOptions.FileBytes]), Is.False);
            Assert.That(Directory.Exists(path), Is.True);
            Assert.That(File.Exists(path + ".part"), Is.False, "the file beside it is taken away again");
        }
    }
}
