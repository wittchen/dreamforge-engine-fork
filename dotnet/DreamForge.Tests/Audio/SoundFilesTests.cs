// SPDX-License-Identifier: GPL-3.0-only
// The sound output's file access across the games of one run of the program (Runtime/Audio/SoundFiles.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Audio;
using DreamForge.Formats;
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

        /// <summary>A RES file of the given entries, in order.</summary>
        static byte[] Res(params byte[][] entries)
        {
            var data = new List<byte>();
            void U32(int v) { data.AddRange(BitConverter.GetBytes(v)); }
            U32(entries.Length);
            int at = 4 + 4 * entries.Length;
            foreach (var e in entries) { U32(at); at += e.Length; }
            foreach (var e in entries) data.AddRange(e);
            return data.ToArray();
        }

        /// <summary>An "EH" entry of <paramref name="type"/> with header length 0, the u32 <paramref name="length"/> and <paramref name="bytes"/>.</summary>
        static byte[] Sound(int type, int length, params byte[] bytes) =>
            new byte[] { (byte)'E', (byte)'H', (byte)type, 0, 0 }.Concat(BitConverter.GetBytes(length)).Concat(bytes).ToArray();

        /// <summary>
        /// Music (type 3) and digital sound (type 4) have their payload after the u32 length, as long as the length says
        /// (bytes after it are not the file's); a length past the entry's end is a problem and leaves no payload.
        /// </summary>
        [Test]
        public void TheSoundsOfAResFileHaveTheirPayload()
        {
            var res = ResFile.Parse(Res(Sound(4, 2, 0x41, 0x42, 0x99), Sound(3, 3, 1, 2, 3), Sound(3, 9, 1, 2), Sound(3, 1)), "test");
            var voice = res.Entries[0];
            Assert.That((voice.PayloadOffset, voice.PayloadLength), Is.EqualTo((voice.Offset + 9, 2L)));
            Assert.That(res.ReadPayload(voice), Is.EqualTo(new byte[] { 0x41, 0x42 }), "the length's bytes, not the rest of the entry");
            Assert.That(res.ReadPayload(res.Entries[1]), Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(res.Entries[2].PayloadOffset, Is.EqualTo(-1), "a length past the entry's end");
            Assert.That(res.Entries[2].Problem, Does.Contain("runs past"));
            Assert.That(res.Entries[3].PayloadOffset, Is.EqualTo(-1), "the length itself cut off");
            Assert.That(res.Entries[3].Problem, Is.Not.Null);
            Assert.That(res.Entries[1].ToTableRow(), Does.EndWith("   3    0    -        -"), "the table of the directory stays as tools/res_list.py prints it");
        }

        /// <summary>
        /// A group of the music is the XMIDI file of its RES5 entry, the same array each time for the same game; the timbre
        /// library is read once per game and a missing one is logged once; another game reads afresh.
        /// </summary>
        [Test]
        public void ReadsTheMusicAndItsTimbresOfTheGameThatPlays()
        {
            string res5 = Path.Combine(dir, "RES5");
            File.WriteAllBytes(res5, Res(Sound(4, 1, 9), Sound(3, 2, 7, 8)));
            string timbres = Path.Combine(dir, "SAMPLE.AD");
            File.WriteAllBytes(timbres, new byte[] { 0xff, 0xff });
            var asked = new List<string>();
            var warnings = new List<string>();
            var files = new SoundFiles((string game, string name, string over, out string error) =>
            {
                asked.Add(game + "/" + name);
                error = "not here";
                return game != "one" ? null : name == "RES5" ? res5 : name == "SAMPLE.AD" ? timbres : null;
            }, warnings.Add);

            files.Use("one", null);
            byte[] group = files.ReadMusic(1);
            Assert.That(group, Is.EqualTo(new byte[] { 7, 8 }), "the XMIDI file after the length");
            Assert.That(files.ReadMusic(1), Is.SameAs(group), "the same group: the same array");
            Assert.That(files.ReadMusic(0), Is.Null, "a digital sound is no music");
            Assert.That(files.ReadMusic(5), Is.Null, "no such entry");
            var library = files.Timbres();
            Assert.That(library?.Count, Is.EqualTo(0));
            Assert.That(files.Timbres(), Is.SameAs(library));
            Assert.That(asked, Is.EqualTo(new[] { "one/RES5", "one/SAMPLE.AD" }), "each file looked for once");

            files.Use("two", null);
            Assert.That(files.ReadMusic(1), Is.Null);
            Assert.That(files.Timbres(), Is.Null);
            Assert.That(files.Timbres(), Is.Null);
            Assert.That(warnings, Has.Count.EqualTo(2), "RES5 and SAMPLE.AD of game two, each once");
            Assert.That(warnings[1], Does.StartWith("[SOUND] SAMPLE.AD not found (not here)"));
            files.Use("one", null);
            Assert.That(files.ReadMusic(1), Is.Not.SameAs(group).And.EqualTo(group), "another game read afresh");
        }
    }
}
