// SPDX-License-Identifier: GPL-3.0-only
// The view tables a program works out for the height of its eye (M), a party on its feet: expected values come from running the original's own code
// (menzo-code2 0x000485c0, 0x000488b0, 0x00047c1c, 0x00047ac8) in an emulator, 22.12.2026.
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class EyeTablesTests
    {
        static readonly int[] Scale = { 9, 9, 8, 7, 7, 6, 6, 6, 5, 5, 5 };

        static ViewTables Tables() => ViewTables.ParseAngles(new byte[ViewTables.AnglesBytes]);

        [Test]
        public void ConstantsOfTheLargestWindow()
        {
            var t = Tables();
            Assert.That((t.Columns, t.MiddleColumn, t.FocalColumns, t.WallScale, t.EyeBehind), Is.EqualTo((256, 127, 175, 179200, 22272)));
            var v = ViewProjection.FromTables(t, cellSize: 1, wallHeight: 1);
            Assert.That(v.FocalY, Is.EqualTo(v.FocalX).Within(1e-12), "a wall texture as tall as the cell is wide covers as many rows as columns");
            Assert.That(v.EyeHeight, Is.EqualTo(116 / 192.0).Within(1e-12));
            Assert.That(() => ViewTables.ParseAngles(new byte[ViewTables.AnglesBytes - 1]), Throws.InstanceOf<InvalidDataException>());
        }

        // ceiling step and start, floor step and start, in rows 0, 2, 40 and 127
        [Test]
        public void RowTablesOfAPartyOnItsFeet()
        {
            var t = Tables();
            var rows = new[] { 0, 2, 40, 127 }.SelectMany(row => new[] { t.CeilingDl[row], t.CeilingHm[row], t.FloorDl[row], t.FloorHm[row] }.Select(v => (int)v));
            Assert.That(rows, Is.EqualTo(new[] { 242, 220, 270, 246, 246, 224, 275, 250, 348, 317, 390, 355, 6553, 5963, 6553, 5963 }));
        }

        static readonly int[] Heights = { 0, 20, 45, 70, 100, 139, 300, 508 };

        // light level, light spell, wall textures; the shades of Heights; the shades of the rows -100, -60, -20, 5, 20, 60, 100 above the horizon
        [TestCase(5, false, 2, new[] { 5, 5, 4, 3, 0, 0, 0, 0 }, new[] { 2, 4, 5, 5, 5, 5, 5 })]
        [TestCase(3, true, 1, new[] { 3, 3, 0, 0, 0, 0, 0, 0 }, new[] { 0, 0, 3, 3, 3, 0, 0 })]
        [TestCase(10, false, 1, new[] { 8, 8, 8, 7, 4, 1, 0, 0 }, new[] { 6, 8, 8, 8, 8, 7, 2 })]
        public void ShadesFollowTheLightAndTheWalls(int light, bool spell, int textures, int[] walls, int[] rows)
        {
            var s = RowShade.Build(Tables(), Scale, light, spell ? 8 : 0, textures);
            for (int i = 0; i < Heights.Length; i++)
                Assert.That(s.Walls[4 * Heights[i]], Is.EqualTo(walls[i] * 0x101), $"height {Heights[i]}");
            int k = 0;
            foreach (int y in new[] { -100, -60, -20, 5, 20, 60, 100 })
                Assert.That(y < 0 ? s.FloorRow(127 + y) : s.CeilingRow(127 - y), Is.EqualTo(rows[k++]), $"row {y}");
        }

        /// <summary>The darkness the party brings leaves the far walls and darkens the near ones; a light spell takes just that back.</summary>
        [Test]
        public void DarknessTakesWhatALightSpellGives()
        {
            int[] Shades(int light) => new[] { 20, 45, 70 }.Select(h => RowShade.Build(Tables(), Scale, 3, light, 1, 8).Walls[4 * h] & 0xff).ToArray();
            Assert.That(Shades(0), Is.EqualTo(new[] { 3, 8, 8 }));
            Assert.That(Shades(8), Is.EqualTo(new[] { 3, 3, 2 }));
        }
    }
}
