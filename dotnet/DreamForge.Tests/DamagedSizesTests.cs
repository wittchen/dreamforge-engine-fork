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

        /// <summary>A size no source of its length can give is refused before anything is allocated; a size it can give is decoded.</summary>
        [Test]
        public void ADecodedSizeMoreThanTheSourceCanGiveIsRefused()
        {
            var src = new byte[] { 0x81, 7 };   // RLE: 0x81 = -127 repeats the 7 128 times
            var r = ResCompression.Decode(src, ResCompression.Rle, 1000000, out byte[] output);
            Assert.That((r.Ok, output.Length), Is.EqualTo((false, 0)), "two bytes give at most 129");
            r = ResCompression.Decode(src, ResCompression.Rle, 128, out output);
            Assert.That((r.Ok, output.Length, output[127]), Is.EqualTo((true, 128, (byte)7)));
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

        /// <summary>A tile count larger than the file can hold is taken as a file cut short in the tiles: the view tables stay, without tiles.</summary>
        [Test]
        public void ATileCountLargerThanTheFileKeepsTheViewTables()
        {
            var d = new byte[ViewTables.ShadeTableAt + 16];
            void S32(int at, int v) => System.BitConverter.GetBytes(v).CopyTo(d, at);
            S32(ViewTables.MetricsAt, 1);          // columns
            S32(ViewTables.MetricsAt + 24, 1);     // focal columns
            S32(ViewTables.MetricsAt + 28, 1);     // wall scale
            S32(ViewTables.ShadeCountsAt, 0x7FFFFFFF);   // tile count: one more overflows an int
            ViewTables t = null;
            Assert.That(() => t = ViewTables.Parse(d), Throws.Nothing);
            Assert.That((t.TileCount, t.RowsPerTexel.Length), Is.EqualTo((0x7FFFFFFF, 0)), "no tiles read");
        }
    }
}
