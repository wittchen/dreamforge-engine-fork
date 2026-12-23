// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    /// <summary>The wall shade of the original (Simulation.WallShade, revenloft-re src/engine/view/raycast.c draw_run).</summary>
    public class WallShadeTests
    {
        static readonly int[] Scale = { 9, 9, 8, 7, 7, 6, 6, 6, 5, 5, 5 };

        [Test]
        public void OddColumnsSwapAndThePairIsCappedAsOneNumber()
        {
            var s = RowShade.Build(ViewBackdropTests.Tables(), Scale, lightLevel: 5, dark: 0);
            s.Walls[10] = 0x0305;
            s.Walls[11] = 0x0709;
            Assert.That(WallShade.Pair(s, 10, 0, oddColumn: false, unshadedTexture: false), Is.EqualTo(0x0305));
            Assert.That(WallShade.Pair(s, 10, 0, oddColumn: true, unshadedTexture: false), Is.EqualTo(0x0503));
            Assert.That(WallShade.Pair(s, 11, 0, oddColumn: false, unshadedTexture: false), Is.EqualTo(0x0709), "0x709 < 0x808: the 9 stays");
            Assert.That(WallShade.Pair(s, 11, 0, oddColumn: true, unshadedTexture: false), Is.EqualTo(0x0808), "0x907 > 0x808");
            Assert.That(WallShade.Pair(s, s.Walls.Length, 0, false, false), Is.EqualTo(System.Math.Min((int)s.Far, 0x808)), "beyond the table: the last pair");
            Assert.That(WallShade.Pair(s, 11, 0, oddColumn: true, unshadedTexture: true), Is.EqualTo(System.Math.Min((int)s.Walls[0], 0x808)), "unshaded: entry 0, not swapped");
        }

        [Test]
        public void TheShadeClassBorrowsAcrossTheBytes()
        {
            var s = RowShade.Build(ViewBackdropTests.Tables(), Scale, lightLevel: 5, dark: 0);
            s.Walls[12] = 0x0300;
            s.Walls[13] = 0x0001;
            Assert.That(WallShade.Pair(s, 12, 1, false, false), Is.EqualTo(0x0100), "0x300 - 0x101 = 0x1FF: the low byte is below 0, the borrow stays");
            Assert.That(WallShade.Pair(s, 13, 2, false, false), Is.EqualTo(0), "0x001 - 0x202 = 0xFDFF: both bytes below 0");
        }

        [Test]
        public void TheTableHoldsBothPairsOfEverySize()
        {
            var s = RowShade.Build(ViewBackdropTests.Tables(), Scale, lightLevel: 5, dark: 0);
            byte[] table = WallShade.Table(s, 0);
            Assert.That(table.Length, Is.EqualTo((s.Walls.Length + 2) * 4));
            int pair = WallShade.Pair(s, 40, 0, true, false);
            Assert.That((table[4 * 40 + 2], table[4 * 40 + 3]), Is.EqualTo(((byte)pair, (byte)(pair >> 8))), "odd column of size 40");
        }
    }
}
