// SPDX-License-Identifier: GPL-3.0-only
// Sizes from damaged headers: the readers compute them without overflow and refuse what is no size.
using System.IO;
using DreamForge.Formats;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class DamagedSizesTests
    {
        [Test]
        public void ADecodedSizeBelowZeroIsNoSuccess()
        {
            var r = ResCompression.Decode(new byte[] { 1, 2, 3 }, ResCompression.None, -5, out byte[] output);
            Assert.That((r.Ok, output.Length), Is.EqualTo((false, 0)), "nothing decoded is not a success");
        }

        /// <summary>16,384 sprites of 1,024 x 128 pixels are 2^31 bytes: more than an array holds, not int.MinValue.</summary>
        [Test]
        public void ASpriteSheetLargerThanAnArrayIsRefused()
        {
            var entry = new byte[5 + SpriteSheet.HeaderSize + 4];
            entry[0] = (byte)'E';
            entry[1] = (byte)'H';
            entry[2] = SpriteSheet.Type;
            entry[3] = SpriteSheet.HeaderSize;
            entry[5] = 0x00; entry[6] = 0x40;   // count 16384
            entry[7] = 128;                     // height 128
            entry[9] = 128;                     // width 128 * 8
            Assert.That(() => SpriteSheet.Decode(entry), Throws.InstanceOf<InvalidDataException>());
        }

        [Test]
        public void AShadeTableLargerThanTheFileIsRefused()
        {
            var d = new byte[ViewTables.ShadeTableAt + 16];
            d[ViewTables.ShadeCountsAt + 4] = 0xFF;
            d[ViewTables.ShadeCountsAt + 5] = 0xFF;
            d[ViewTables.ShadeCountsAt + 6] = 0xFF;
            d[ViewTables.ShadeCountsAt + 7] = 0x7F;   // shade max 0x7FFFFFFF: its entry count overflows an int
            Assert.That(() => ViewTables.Parse(d), Throws.InstanceOf<InvalidDataException>().With.Message.Contains("2147483648 entries"));
        }
    }
}
