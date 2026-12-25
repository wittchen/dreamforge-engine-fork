// SPDX-License-Identifier: GPL-3.0-only
// The original's floor and ceiling rows (PlayStyle.Original: view_build_plane_table, view_draw_textured_plane), on made-up tables
// with values worked out by hand from the formulas of revenloft-re (src/engine/view/floor.c; commit 10017b3).
using System;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class FloorRowsTests
    {
        static readonly int[] Scale = { 9, 9, 8, 7, 7, 6, 6, 6, 5, 5, 5 };

        static ViewTables Tables()
        {
            var t = ViewBackdropTests.Tables();
            Array.Fill(t.FloorHm, (short)0x100);
            Array.Fill(t.FloorDl, (short)0x200);
            Array.Fill(t.CeilingHm, (short)0x100);
            Array.Fill(t.CeilingDl, (short)0x200);
            return t;
        }

        /// <summary>A texture whose texel (row r, column c) is unique enough to tell rows and columns apart.</summary>
        static IndexedImage Texture()
        {
            var px = new byte[64 * 64];
            for (int r = 0; r < 64; r++)
                for (int c = 0; c < 64; c++)
                    px[r * 64 + c] = (byte)(3 * r + 5 * c + 7);
            return new IndexedImage(64, 64, px);
        }

        static int Texel(IndexedImage t, int row, int col) => t.Pixels[row * 64 + col];

        /// <summary>
        /// Facing 0 with floor_hm 0x100 and floor_dl 0x200: the start is u byte 178 (sin 58 = 13894 x 256 >> 13 = 434),
        /// v byte 240 (-sin 32 = -8682 x 256 >> 13 = -272), the step 0x4000 x 0x200 >> 13 = 1024 on v only: one texel
        /// per pixel, starting 4 pixels on. So pixel x shows texture row 44, column (60 + x + 4) mod 64 = x mod 64; after
        /// row 0x50 two pixels share the even pixel's texel; a half-cell fraction moves the columns by 32.
        /// </summary>
        [Test]
        public void FloorRowsFollowThePlaneTable()
        {
            var tab = Tables();
            var table = FloorRows.Table(tab, facing: 0);
            Assert.That((table[0].U, table[0].V, table[0].DU, table[0].DV), Is.EqualTo(((byte)178, (byte)240, (ushort)0, (ushort)1024)));

            var tex = Texture();
            var shade = RowShade.Build(tab, Scale, 0, 0);   // 1 everywhere
            var c = new IndexedCanvas(256, 256);
            FloorRows.Draw(c, table, tex, shade, ceiling: false, partyX: 3 << 16, partyY: 5 << 16);
            int Px(int x, int y) => c.Px[y * 256 + x];
            Assert.That(Px(0, 255), Is.EqualTo(Texel(tex, 44, 0) - 1), "bottom row, left");
            Assert.That(Px(1, 255), Is.EqualTo(Texel(tex, 44, 1) - 1), "full detail: each pixel its own texel");
            Assert.That(Px(255, 255), Is.EqualTo(Texel(tex, 44, 63) - 1), "bottom row, right");
            Assert.That(Px(1, 255 - 0x4F), Is.EqualTo(Texel(tex, 44, 1) - 1), "row 0x4F still full detail");
            Assert.That(Px(1, 255 - 0x50), Is.EqualTo(Texel(tex, 44, 0) - 1), "row 0x50: pixel 1 shares pixel 0's texel");
            Assert.That(Px(3, 128), Is.EqualTo(Texel(tex, 44, 2) - 1), "the horizon's row is low detail too");
            Assert.That(Px(0, 127), Is.EqualTo(IndexedCanvas.Clear), "the floor stops at the horizon");

            FloorRows.Draw(c, table, tex, shade, ceiling: false, partyX: (3 << 16) + 0x8000, partyY: 5 << 16);
            Assert.That(Px(0, 255), Is.EqualTo(Texel(tex, 44, 32) - 1), "half a cell across moves the columns by 32");
        }

        /// <summary>
        /// Facing 90 (towards column - 1): the step runs along u, the start is u byte 240 and v byte 77
        /// (-sin 58 = -13894 x 256 >> 13 = -435): pixel x shows row x mod 64, column 19. The ceiling uses the same rows
        /// from the top.
        /// </summary>
        [Test]
        public void TurningAQuarterStepsAlongTheRows()
        {
            var tab = Tables();
            var table = FloorRows.Table(tab, facing: 90);
            Assert.That((table[0].U, table[0].V, table[0].DU, table[0].DV), Is.EqualTo(((byte)240, (byte)77, (ushort)1024, (ushort)0)));
            var tex = Texture();
            var c = new IndexedCanvas(256, 256);
            FloorRows.Draw(c, table, tex, RowShade.Build(tab, Scale, 0, 0), ceiling: true, partyX: 0, partyY: 0);
            Assert.That(c.Px[0 * 256 + 5], Is.EqualTo(Texel(tex, 5, 19) - 1), "top row, pixel 5");
            Assert.That(c.Px[127 * 256 + 5], Is.EqualTo(Texel(tex, 4, 19) - 1), "the ceiling's last row is low detail");
            Assert.That(c.Px[128 * 256 + 5], Is.EqualTo(IndexedCanvas.Clear), "the ceiling stops at the horizon");
        }

        /// <summary>The picture takes these rows only with the switch, for the party's facing in whole degrees.</summary>
        [Test]
        public void ThePictureTakesTheRowsOnlyWithTheSwitch()
        {
            var tab = Tables();
            var scene = new ViewBackdrop.Scene
            {
                Tables = tab, Header = new LevelHeader { Sky = ViewLayout.NoSky }, Floor = Texture(), Ceiling = Texture(), Shade = RowShade.Build(tab, Scale, 0, 0),
                Facing = -270.2, PartyX = 3 << 16, PartyY = 5 << 16,
            };
            var rows = new IndexedCanvas(256, 256);
            foreach (bool ceiling in new[] { false, true })
                FloorRows.Draw(rows, FloorRows.Table(tab, 90, ceiling), scene.Floor, scene.Shade, ceiling, scene.PartyX, scene.PartyY);
            Assert.That(ViewBackdrop.Draw(scene).Px, Is.Not.EqualTo(rows.Px));
            scene.OriginalRows = true;
            Assert.That(ViewBackdrop.Draw(scene).Px, Is.EqualTo(rows.Px));
        }
    }
}
