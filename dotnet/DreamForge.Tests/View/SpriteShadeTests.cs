// SPDX-License-Identifier: GPL-3.0-only
// The shade of decals and sprites (RowShade.DecalRow, Simulation/View/SpriteShade.cs) against the original's values for S's
// SINTAB (tile_count 127, shade_max 508, view_param_a 179 200) at S's hours, worked out from revenloft-re
// src/engine/view/sky.c (shade_build_table), floor.c (quad_span reads byte r from s_quad_span_dv; the window starts at page
// row 4; floor.asm keeps g_view_row_shade_rev and g_view_row_shade behind its 4 bytes) and sprscale.c
// (view_draw_scaled_sprite: entry (size & 0xFFF8) / 2 + shade_add of the wall table, 0 beyond it, capped at 0x808).
using System.Linq;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class SpriteShadeTests
    {
        /// <summary>The tables at <paramref name="hour"/> on a level with a sky: the hour's darkness, no boost, no party light.</summary>
        static RowShade AtHour(int hour)
        {
            var v = StrahdsPossession.Profile.View;
            return RowShade.Build(ViewBackdropTests.Tables(), v.LightLevelScale, v.HourDarkness[hour], dark: 0);
        }

        [Test]
        public void ADecalTakesTheRowShadeOfItsWindowRow()
        {
            // Night (darkness 10): the floor decal's rows turn from 8 to 7 at row 221, where the floor beside it is still 8
            // (it reads the other half of the block, to row 241); the ceiling decal's from 7 to 8 at row 15.
            var night = AtHour(0);
            Assert.That(new[] { night.DecalRow(128), night.DecalRow(220), night.DecalRow(221), night.DecalRow(255) }, Is.EqualTo(new[] { 8, 8, 7, 7 }));
            Assert.That(night.FloorRow(255 - 221), Is.EqualTo(8), "the floor in row 221");
            Assert.That(new[] { night.DecalRow(0), night.DecalRow(14), night.DecalRow(15), night.DecalRow(127) }, Is.EqualTo(new[] { 7, 7, 8, 8 }));
            // 10 and 18 o'clock (darkness 5): 4 to 3 at row 187 (the floor at row 208), the ceiling 3 to 4 at row 49.
            foreach (int hour in new[] { 10, 18 })
            {
                var s = AtHour(hour);
                Assert.That(new[] { s.DecalRow(128), s.DecalRow(186), s.DecalRow(187), s.DecalRow(255) }, Is.EqualTo(new[] { 4, 4, 3, 3 }), $"{hour}:00");
                Assert.That(new[] { s.DecalRow(48), s.DecalRow(49) }, Is.EqualTo(new[] { 3, 4 }), $"{hour}:00, ceiling");
            }
            // 14 o'clock (darkness 0): every row 1.
            var day = AtHour(14);
            for (int row = 0; row < RowShade.WindowRows; row++) Assert.That(day.DecalRow(row), Is.EqualTo(1), $"row {row} at 14:00");
            Assert.That((night.DecalRow(-10), night.DecalRow(300)), Is.EqualTo((7, 7)), "beyond the window: the edge rows");
        }

        /// <summary>M (0x4c4c4): a picture on the floor is as dark as the floor in its row, also where the two halves of the block differ.</summary>
        [Test]
        public void APictureShadedAsTheFloorTakesTheFloorsRow()
        {
            var night = AtHour(0);
            for (int row = 129; row < RowShade.WindowRows; row++) Assert.That(night.DecalRowAsFloor(row), Is.EqualTo(night.FloorRow(255 - row)), $"row {row}");
            Assert.That((night.DecalRowAsFloor(221), night.DecalRow(221)), Is.EqualTo((8, 7)));
        }

        [Test]
        public void ASpriteTakesThePairOfItsSizeAndUnshadedBeyondTheTable()
        {
            var t = ViewBackdropTests.Tables();
            int OneCell = SpriteShade.Size(t, 0x10000), TwoCells = SpriteShade.Size(t, 0x20000), FourCells = SpriteShade.Size(t, 0x40000), EightCells = SpriteShade.Size(t, 0x80000);
            Assert.That((OneCell, TwoCells, FourCells, EightCells), Is.EqualTo((700, 350, 175, 87)), "179 200 / (depth >> 8)");
            var night = AtHour(0);
            Assert.That(new[] { SpriteShade.Pair(night, OneCell, 0), SpriteShade.Pair(night, TwoCells, 0), SpriteShade.Pair(night, FourCells, 0) },
                        Is.EqualTo(new[] { 0x0304, 0x0607, 0x0808 }), "night; four cells: 0x809 capped");
            foreach (int hour in new[] { 10, 18 })
                Assert.That(new[] { SpriteShade.Pair(AtHour(hour), OneCell, 0), SpriteShade.Pair(AtHour(hour), FourCells, 0), SpriteShade.Pair(AtHour(hour), EightCells, 0) },
                            Is.EqualTo(new[] { 0x0202, 0x0404, 0x0505 }), $"{hour}:00");
            var day = AtHour(14);
            Assert.That((SpriteShade.Pair(day, OneCell, 0), SpriteShade.Pair(day, TwoCells, 0)), Is.EqualTo((0, 0x0101)), "14:00");
            Assert.That(SpriteShade.Pair(night, 500, 0), Is.EqualTo(0x0606), "size 500: entry 248");
            night.Walls[night.Walls.Length - 1] = 0x0303;   // S's last pair is 0 at every hour; set one that tells them apart
            Assert.That(SpriteShade.Pair(night, 500, 300), Is.EqualTo(0), "entry 548, beyond the table: unshaded, not the last pair as a wall");
        }

        [Test]
        public void WithoutDitheringThePairSwapsAfterEveryDrawnPictureColumn()
        {
            // Half width 52, first column 10: the left half draws 51 down to 10 (42 columns), the right half goes on at 52.
            Assert.That(new[] { 51, 50, 10, 52, 53 }.Select(c => SpriteShade.Swapped(false, 0, c, 52, 10)),
                        Is.EqualTo(new[] { false, true, true, false, true }));
            // The first column right of the middle: the right half starts there, unswapped.
            Assert.That((SpriteShade.Swapped(false, 0, 25, 20, 25), SpriteShade.Swapped(false, 0, 26, 20, 25)), Is.EqualTo((false, true)));
            // With dithering by the window column, whatever the picture column.
            Assert.That((SpriteShade.Swapped(true, 7, 51, 52, 10), SpriteShade.Swapped(true, 8, 50, 52, 10)), Is.EqualTo((true, false)));
        }
    }
}
