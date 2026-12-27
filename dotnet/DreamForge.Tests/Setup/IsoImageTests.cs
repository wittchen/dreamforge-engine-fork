// SPDX-License-Identifier: GPL-3.0-only
// The CD image reader (Formats.IsoImage) on small images built by TinyIso.
using System;
using System.IO;
using System.Linq;
using System.Text;
using DreamForge.Formats;
using NUnit.Framework;
using static DreamForge.Tests.Setup.TinyIso;

namespace DreamForge.Tests.Setup
{
    public class IsoImageTests
    {
        static IsoImage Open(byte[] bytes) => new IsoImage(new MemoryStream(bytes), true);

        /// <summary>
        /// The tree, names without ";1", each file's bytes (one over a sector), and a folder whose records fill more
        /// than one sector: the reader skips the padding at a sector's end instead of stopping there.
        /// </summary>
        [Test]
        public void ReadsTheTreeAndTheFiles()
        {
            var big = new byte[3000];
            for (int i = 0; i < big.Length; i++) big[i] = (byte)(i * 7);
            var many = Enumerable.Range(0, 60).Select(i => (Node)IsoFile($"FILE{i:D3}.DAT", $"n{i}")).ToArray();
            var iso = Make(IsoDir("", IsoDir("RLOFT", IsoFile("RES9", big), IsoDir("CINE", IsoFile("CINE00.ANM", "film"))), IsoDir("MANY", many), IsoFile("STATUS.ME", "x")), "RLOFTCD");

            using var image = Open(iso.Bytes);
            Assert.That(image.VolumeId, Is.EqualTo("RLOFTCD"));
            var paths = image.Walk().Select(e => e.Path + (e.IsDirectory ? "/" : "")).ToList();
            Assert.That(paths.Take(5), Is.EqualTo(new[] { "RLOFT/", "RLOFT/RES9", "RLOFT/CINE/", "RLOFT/CINE/CINE00.ANM", "MANY/" }));
            Assert.That(paths.Count(p => p.StartsWith("MANY/FILE")), Is.EqualTo(60), "all records of a folder over two sectors");
            Assert.That(paths.Last(), Is.EqualTo("STATUS.ME"));
            Assert.That(image.ReadAllBytes(image.Find("rloft/res9")), Is.EqualTo(big));
            Assert.That(Encoding.ASCII.GetString(image.ReadAllBytes(image.Find("MANY/FILE059.DAT"))), Is.EqualTo("n59"));
            Assert.That(image.Find("RLOFT/NOPE"), Is.Null);
        }

        [Test]
        public void ABrokenImageIsRefused()
        {
            var tree = IsoDir("", IsoDir("A", IsoFile("RES9", new byte[5000])), IsoFile("B", "b"));

            Assert.Throws<InvalidDataException>(() => Open(new byte[40 * Sector]), "no volume descriptor");

            var cut = Make(tree).Bytes;
            Assert.Throws<InvalidDataException>(() => Open(cut.Take(cut.Length - Sector).ToArray()), "a file's data past the image's end");

            var loop = Make(tree);   // folder A's record points back at the root folder
            BitConverter.GetBytes((uint)loop.SectorOf["/"]).CopyTo(loop.Bytes, (int)loop.RecordAt["A"] + 2);
            Assert.Throws<InvalidDataException>(() => Open(loop.Bytes), "a folder that is its own ancestor");

            foreach (string name in new[] { "..", "A/B", "C:D", "X ", "A?B", "CON.TXT", "TAB\tX" })
                Assert.Throws<InvalidDataException>(() => Open(Make(IsoDir("", IsoFile(name + ";1", "x"))).Bytes), $"the name {name}");
        }

        /// <summary>What the reader would read wrongly without a word: it takes each file as one run of 2048-byte blocks.</summary>
        [Test]
        public void AnImageItWouldReadWronglyIsRefused()
        {
            var tree = IsoDir("", IsoFile("B", "b"));
            byte[] With(Func<TinyIso, long> at, byte value)
            {
                var iso = Make(tree);
                iso.Bytes[at(iso)] = value;
                return iso.Bytes;
            }
            Assert.That(Open(Make(tree).Bytes).Find("B"), Is.Not.Null, "the image before it is changed");
            Assert.Throws<InvalidDataException>(() => Open(With(_ => 16 * Sector + 129, 2)), "blocks of 512 bytes");
            foreach (var (offset, what) in new[] { (1, "an extended attribute record"), (26, "interleaved: file units"), (27, "interleaved: gaps") })
                Assert.Throws<InvalidDataException>(() => Open(With(iso => iso.RecordAt["B"] + offset, 1)), what);
        }

        /// <summary>Folders side by side may share a sector; only a folder below itself is a circle (<see cref="ABrokenImageIsRefused"/>).</summary>
        [Test]
        public void TwoFoldersMayShareASector()
        {
            var iso = Make(IsoDir("", IsoDir("A", IsoFile("X", "x")), IsoDir("B", IsoFile("Y", "y"))));
            BitConverter.GetBytes((uint)iso.SectorOf["A/"]).CopyTo(iso.Bytes, (int)iso.RecordAt["B"] + 2);
            using var image = Open(iso.Bytes);
            Assert.That(image.Walk().Select(e => e.Path), Is.EqualTo(new[] { "A", "A/X", "B", "B/X" }));
        }
    }
}
