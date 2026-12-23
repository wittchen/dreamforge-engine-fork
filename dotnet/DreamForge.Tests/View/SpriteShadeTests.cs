// SPDX-License-Identifier: GPL-3.0-only
// The shade of decals (RowShade.DecalRow) against the original's values for S's
// SINTAB (tile_count 127, shade_max 508, view_param_a 179 200) at S's hours, worked out from revenloft-re
// src/engine/view/sky.c (shade_build_table) and floor.c (quad_span reads byte r from s_quad_span_dv; the window starts at
// page row 4; floor.asm keeps g_view_row_shade_rev and g_view_row_shade behind its 4 bytes).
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
    }
}
