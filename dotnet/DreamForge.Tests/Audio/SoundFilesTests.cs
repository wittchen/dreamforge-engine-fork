// SPDX-License-Identifier: GPL-3.0-only
// The sound output's file access across the games of one run of the program (Runtime/Audio/SoundFiles.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Audio;
using NUnit.Framework;

namespace DreamForge.Tests.Audio
{
    public class SoundFilesTests
    {
        string dir;

        [SetUp]
        public void MakeFolder()
        {
            dir = Path.Combine(Path.GetTempPath(), "df-soundfiles-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
        }

        [TearDown]
        public void RemoveFolder()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        /// <summary>A RES file made here: entry 0 a sound entry (type 4) holding <paramref name="mark"/>, entry 1 a music entry (type 3).</summary>
        string MakeRes(string name, byte mark)
        {
            var e0 = new byte[] { (byte)'E', (byte)'H', 4, 0, 0, 1, 0, 0, 0, mark };
            var e1 = new byte[] { (byte)'E', (byte)'H', 3, 0, 0, 1, 0, 0, 0, 7 };
            var data = new List<byte>();
            void U32(int v) { data.AddRange(BitConverter.GetBytes(v)); }
            U32(2); U32(12); U32(12 + e0.Length);
            data.AddRange(e0); data.AddRange(e1);
            string path = Path.Combine(dir, name);
            File.WriteAllBytes(path, data.ToArray());
            return path;
        }

        /// <summary>
        /// The files of the game that plays: a sound entry is read, a music entry is no sound, a file that isn't there is
        /// asked for once and logged once; another game starts afresh and asks again, the same game keeps its files.
        /// </summary>
        [Test]
        public void ReadsTheGameThatPlaysAndForgetsTheLastOne()
        {
            string a = MakeRes("a.RES6", 0x11), b = MakeRes("b.RES6", 0x22);
            var asked = new List<string>();
            var warnings = new List<string>();
            var files = new SoundFiles((string game, string name, string over, out string error) =>
            {
                asked.Add(game + "/" + name);
                error = "not here";
                return name != "RES6" ? null : game == "one" ? a : game == "two" ? b : null;
            }, warnings.Add);

            files.Use("one", null);
            Assert.That(files.Read(6, 0)?.Last(), Is.EqualTo(0x11), "game one's sound entry");
            Assert.That(files.Read(6, 1), Is.Null, "a music entry is no sound");
            Assert.That(files.Read(6, 2), Is.Null, "no such entry");
            Assert.That(files.Read(10, 0), Is.Null);
            Assert.That(files.Read(10, 5), Is.Null);
            Assert.That(asked, Is.EqualTo(new[] { "one/RES6", "one/RES10" }), "each file looked for once");
            Assert.That(warnings, Has.Count.EqualTo(1));
            Assert.That(warnings[0], Does.StartWith("[SOUND] RES10 not found (not here)"));

            files.Use("one", null);
            Assert.That(files.Read(6, 0)?.Last(), Is.EqualTo(0x11));
            Assert.That(asked, Has.Count.EqualTo(2), "the same game keeps its files");

            files.Use("two", null);
            Assert.That(files.Read(6, 0)?.Last(), Is.EqualTo(0x22), "another game: its own file");
            Assert.That(files.Read(10, 0), Is.Null);
            Assert.That(asked.Skip(2), Is.EqualTo(new[] { "two/RES6", "two/RES10" }), "another game asks afresh, also for the missing file");
        }
    }
}
