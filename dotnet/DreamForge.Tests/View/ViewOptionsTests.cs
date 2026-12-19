// SPDX-License-Identifier: GPL-3.0-only
// The options Floors, Ceiling and Sky in the picture behind the 3D view (Simulation/View/ViewBackdrop.cs: Scene.FloorsOn,
// CeilingOn, SkyOn, FillRows, FillShade) against revenloft-re src/engine/view/frame.c view_render_scene and floor.c
// view_fill_floor, view_fill_ceiling: an option that is off fills its half with the level's colour, row k from the edge
// darkened by byte 0x80 - k of g_view_row_shade (row 0: the byte behind the table, 0; B028).
using System;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class ViewOptionsTests
    {
        static readonly int[] Scale = { 9, 9, 8, 7, 7, 6, 6, 6, 5, 5, 5 };
        const byte CeilingColour = 0x60, FloorColour = 0x90, SkyColour = 0x2C;

        static IndexedImage Texture()
        {
            var px = new byte[64 * 64];
            for (int i = 0; i < px.Length; i++) px[i] = (byte)(3 * (i >> 6) + 5 * (i & 63) + 7);
            return new IndexedImage(64, 64, px);
        }

        static ViewBackdrop.Scene Scene(int sky)
        {
            var tab = ViewBackdropTests.Tables();
            var tex = Texture();
            return new ViewBackdrop.Scene
            {
                Tables = tab, Header = new LevelHeader { Sky = (byte)sky, CeilingColour = CeilingColour, FloorColour = FloorColour },
                Floor = tex, Ceiling = sky == ViewLayout.NoSky ? tex : null,
                Shade = RowShade.Build(tab, Scale, lightLevel: 10, dark: 3),   // the row bytes differ from row to row
                PartyX = 3 << 16, PartyY = 5 << 16,
                Layout = new ViewLayout { SkyColourCeiling = SkyColour, SkyFillByLight = Enumerable.Repeat(0x24, 11).ToArray() },
            };
        }

        static byte[] Row(IndexedCanvas c, int y) => c.Px.Skip(y * c.Width).Take(c.Width).Select(p => (byte)p).ToArray();

        /// <summary>The rows the original fills, from the edge: the colour, then the colour minus g_view_row_shade[0x80 - k].</summary>
        static byte Filled(byte colour, RowShade s, int k) => (byte)(colour - (k == 0 ? 0 : s.Block[128 + 0x80 - k]));

        /// <summary>
        /// Floors off: the lower half is the floor colour row by row from the bottom edge up (the edge row unshaded); the
        /// ceiling stays textured, as with the option on.
        /// </summary>
        [Test]
        public void FloorsOffFillTheLowerHalfWithTheFloorColour()
        {
            var s = Scene(ViewLayout.NoSky);
            var on = ViewBackdrop.Draw(s);
            s.FloorsOn = false;
            var off = ViewBackdrop.Draw(s);
            foreach (int k in new[] { 0, 1, 40, 127 })
                Assert.That(Row(off, 255 - k), Is.EqualTo(Enumerable.Repeat(Filled(FloorColour, s.Shade, k), 256)), $"floor row {k}");
            Assert.That(Enumerable.Range(1, 127).Any(k => Filled(FloorColour, s.Shade, k) != Filled(FloorColour, s.Shade, 1)), Is.True, "the rows are shaded apart");
            Assert.That(off.Px.Take(128 * 256), Is.EqualTo(on.Px.Take(128 * 256)), "the ceiling as before");
        }

        /// <summary>Ceiling off on a level without a sky: the upper half is the ceiling colour from the top edge down; the floor stays textured.</summary>
        [Test]
        public void CeilingOffFillsTheUpperHalfWithTheCeilingColour()
        {
            var s = Scene(ViewLayout.NoSky);
            var on = ViewBackdrop.Draw(s);
            s.CeilingOn = false;
            var off = ViewBackdrop.Draw(s);
            foreach (int k in new[] { 0, 1, 64, 127 })
                Assert.That(Row(off, k), Is.EqualTo(Enumerable.Repeat(Filled(CeilingColour, s.Shade, k), 256)), $"ceiling row {k}");
            Assert.That(off.Px.Skip(128 * 256), Is.EqualTo(on.Px.Skip(128 * 256)), "the floor as before");
        }

        /// <summary>
        /// Sky off on a level with a sky: the upper half is the ceiling byte as a colour, filled like the ceiling; the option
        /// Ceiling doesn't count there. A level whose ceiling byte is the sky colour keeps the sky colour whatever the option.
        /// </summary>
        [Test]
        public void SkyOffFillsTheSkyWithTheCeilingColour()
        {
            var s = Scene(sky: 0);
            s.SkyOn = false;
            s.CeilingOn = true;
            var off = ViewBackdrop.Draw(s);
            foreach (int k in new[] { 0, 1, 127 })
                Assert.That(Row(off, k), Is.EqualTo(Enumerable.Repeat(Filled(CeilingColour, s.Shade, k), 256)), $"row {k}");

            s.Header.CeilingColour = SkyColour;
            var flat = ViewBackdrop.Draw(s);
            Assert.That(Row(flat, 0), Is.EqualTo(Enumerable.Repeat((byte)0x24, 256)), "the sky colour of the light level");
        }

        /// <summary>Mouse look's rows beyond the window go on with the fill's colour at the edge (unshaded) when the option is off.</summary>
        [Test]
        public void TheRowsBeyondTheWindowGoOnWithTheFill()
        {
            var s = Scene(ViewLayout.NoSky);
            s.FloorsOn = false;
            s.CeilingOn = false;
            var strip = new IndexedCanvas(256, 16);
            ViewBackdrop.DrawBeyond(s, strip, below: true);
            Assert.That(strip.Px.Distinct(), Is.EqualTo(new short[] { FloorColour }));
            ViewBackdrop.DrawBeyond(s, strip, below: false);
            Assert.That(strip.Px.Distinct(), Is.EqualTo(new short[] { CeilingColour }));
        }
    }
}
