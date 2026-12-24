// SPDX-License-Identifier: GPL-3.0-only
// HD pictures of floor and ceiling (HdFloor): a picture covers only what the tile covers. Where it lies: FloorPlaneTests; how
// it is darkened: PaletteShadeTests.
using System.Linq;
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class HdFloorTests
    {
        /// <summary>
        /// An HD picture covers a half only where the picture behind the view shows the tile: with the option off, a sky or
        /// P's one colour over the ceiling, the scene drawn with a tile and without it is the same there.
        /// </summary>
        [Test]
        public void AnHdPictureCoversOnlyWhatTheTileCovers()
        {
            var tab = ViewBackdropTests.Tables();
            IndexedImage Plain(byte k) => new IndexedImage(64, 64, Enumerable.Repeat(k, 64 * 64).ToArray());
            foreach (bool floors in new[] { true, false })
                foreach (bool ceilings in new[] { true, false })
                    foreach (byte sky in new byte[] { 0, ViewLayout.NoSky })
                        foreach (int fill in new[] { -1, 7 })
                        {
                            ViewBackdrop.Scene Scene(byte floor, byte ceiling) => new ViewBackdrop.Scene
                            {
                                Tables = tab, Header = new LevelHeader { Sky = sky }, Shade = RowShade.Build(tab, new[] { 9, 9, 8, 7, 7, 6, 6, 6, 5, 5, 5 }, 0, 0),
                                Floor = Plain(floor), Ceiling = Plain(ceiling), FloorsOn = floors, CeilingOn = ceilings, CeilingFill = fill,
                            };
                            var one = ViewBackdrop.Draw(Scene(100, 150));
                            var other = ViewBackdrop.Draw(Scene(101, 151));
                            string what = $"floors {floors}, ceiling {ceilings}, sky {sky}, fill {fill}";
                            Assert.That(HdFloor.DrawsFloor(Scene(100, 150)), Is.EqualTo(one.Px[200 * 256] != other.Px[200 * 256]), "floor: " + what);
                            Assert.That(HdFloor.DrawsCeiling(Scene(100, 150)), Is.EqualTo(one.Px[50 * 256] != other.Px[50 * 256]), "ceiling: " + what);
                        }
        }
    }
}
