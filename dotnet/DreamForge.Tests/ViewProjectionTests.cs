// SPDX-License-Identifier: GPL-3.0-only
// The view projection from SINTAB (#10): the reader's offsets and the camera values, first on a made-up file, then on
// Strahd's own. Expected values for Strahd come from the analysis of 10.12.2026 (view_param_a 179200, param7 175,
// view_scale 22272 over a 256-column window; world cell 2.5, wall 3) and from issue #10.
using System;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class ViewProjectionTests
    {
        /// <summary>A SINTAB with only the fixed part: the given metrics, every other byte a value of its own offset.</summary>
        static byte[] MadeUp(int columns, int focal, int wallScale, int eyeBehind, int shadeMax = 3)
        {
            var d = new byte[ViewTables.ShadeTableAt + (shadeMax + 1) * 2];
            for (int i = 0; i < d.Length; i++) d[i] = (byte)(i * 7);
            void S32(int at, int v) { d[at] = (byte)v; d[at + 1] = (byte)(v >> 8); d[at + 2] = (byte)(v >> 16); d[at + 3] = (byte)(v >> 24); }
            S32(ViewTables.MetricsAt, columns);
            S32(ViewTables.MetricsAt + 20, eyeBehind);
            S32(ViewTables.MetricsAt + 24, focal);
            S32(ViewTables.MetricsAt + 28, wallScale);
            S32(ViewTables.ShadeCountsAt + 4, shadeMax);
            S32(ViewTables.SineAt + 4 * 90, unchecked((int)0x8000FFFF));   // sin 90 = -0xFFFF / 65536
            return d;
        }

        /// <summary>The 16-bit value the made-up file holds at <paramref name="at"/>.</summary>
        static int Filler16(int at) => (byte)(at * 7) | (byte)((at + 1) * 7) << 8;

        /// <summary>The offsets of sintab_load (revenloft-re src/res/sintab.c): each field read from its own place.</summary>
        [Test]
        public void ReaderTakesEachFieldFromItsOffset()
        {
            var t = ViewTables.Parse(MadeUp(256, 175, 179200, 22272));
            Assert.That((t.Columns, t.FocalColumns, t.WallScale, t.EyeBehind, t.ShadeMax), Is.EqualTo((256, 175, 179200, 22272, 3)));
            Assert.That(t.FloorDl[0], Is.EqualTo((short)Filler16(0x1518)), "floor_dl starts at 0x1518");
            Assert.That(t.FloorHm[127], Is.EqualTo((short)Filler16(0x1716)), "floor_hm: 128 entries from 0x1618");
            Assert.That(t.ShadeTable.Length, Is.EqualTo(4));
            Assert.That(t.ShadeTable[0], Is.EqualTo((ushort)Filler16(0x1B44)), "shade table after three s32 at 0x1B38");
            Assert.That(t.SineOf(90), Is.EqualTo(-0xFFFF / 65536.0), "sign in bit 31, magnitude in the low 16 bits");
        }

        /// <summary>Made-up metrics with round results: 90 degrees across, a wall of one cell filling the window at depth 1.</summary>
        [Test]
        public void CameraValuesFollowTheMetrics()
        {
            var t = ViewTables.Parse(MadeUp(columns: 256, focal: 128, wallScale: 65536, eyeBehind: 0x4000));
            var v = ViewProjection.FromTables(t, cellSize: 2, wallHeight: 2);
            Assert.That(v.FocalX, Is.EqualTo(1).Within(1e-12));
            Assert.That(v.HorizontalDegrees, Is.EqualTo(90).Within(1e-9));
            Assert.That(v.FocalY, Is.EqualTo(1).Within(1e-12), "65536 / 512 = 128 rows x depth = half the window");
            Assert.That(v.EyeBehind, Is.EqualTo(0.25).Within(1e-12));
            Assert.That(v.EyeHeight, Is.EqualTo(5.0 / 8));

            // a wall half as high as a cell covers twice the rows: the vertical focal length doubles
            Assert.That(ViewProjection.FromTables(t, cellSize: 2, wallHeight: 1).FocalY, Is.EqualTo(2).Within(1e-12));
            Assert.That(ViewProjection.FromTables(t, 2, 2, EyePlacement.InParty).EyeBehind, Is.EqualTo(0));
        }

        /// <summary>
        /// Strahd's own SINTAB in the engine's world (cell 2.5 m, wall 3 m): 72.4 degrees across, 47.4 down, the eye 0.34
        /// cells behind the party (issue #10).
        /// </summary>
        [Test]
        public void StrahdSeesAsTheOriginal()
        {
            Assert.That(StrahdsPossession.Profile.View?.ProjectionFromSintab, Is.True);
            var t = ViewTables.Open(GameData.Require(StrahdsPossession.Profile.Key, "SINTAB"));
            var v = ViewProjection.FromTables(t, 2.5, 3);
            Assert.That(v.HorizontalDegrees, Is.EqualTo(72.4).Within(0.05));
            Assert.That(v.VerticalDegrees, Is.EqualTo(47.4).Within(0.05));
            Assert.That(v.EyeBehind, Is.EqualTo(0.34).Within(0.005));
            Assert.That(t.Columns, Is.EqualTo(256), "the 3D window is 256 columns");
        }
    }
}
