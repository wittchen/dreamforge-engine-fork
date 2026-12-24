// SPDX-License-Identifier: GPL-3.0-only
// HD pictures of floor and ceiling (HdFloor): the plane without steps lies where the original draws its rows, and a picture
// covers only what the tile covers. How it is darkened: PaletteShadeTests.
using System;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class HdFloorTests
    {
        /// <summary>
        /// Every facing and row, three spots of the party: the place at the middle of an original pixel against the one the
        /// original computes (ViewBackdrop.BuildPlaneTable, DrawPlane), in texels. With the row's own table values in place of
        /// the law half a texel at most is left, what the original cuts off. The law itself keeps to the tables' rounding: 0.5 %
        /// in S; in M and P, whose distance to the horizon (32768 / floor_dl) is a whole number, half of one and what
        /// cutting floor_dl to a whole number adds.
        /// </summary>
        [TestCase("strahd", 0)]
        [TestCase("menzo", 0xD4)]
        [TestCase("menzo", 0x180)]
        [TestCase("prophet", 0xD4)]
        public void ThePlaneLiesWhereTheOriginalDrawsItsRows(string game, int eye)
        {
            var profile = new[] { StrahdsPossession.Profile, Menzoberranzan.Profile, StoneProphet.Profile }.Single(p => p.Key == game);
            var t = ViewTables.Read(System.IO.File.ReadAllBytes(GameData.Require(game, "SINTAB")), profile.View.AngleTablesOnly);
            t.SetEye(eye);
            foreach (bool ceiling in new[] { false, true })
            {
                short[] hm = ceiling ? t.CeilingHm : t.FloorHm, dl = ceiling ? t.CeilingDl : t.FloorDl;
                Assert.That(HdFloorPlane.TryFit(hm, dl, out var plane), Is.True);
                double worst = 0;
                for (int i = 0; i < ViewTables.PlaneRows; i++)
                {
                    double depth = 1 / (plane.Horizon - i), law = plane.Step * depth * 32768, start = plane.Start * depth * 128;
                    if (eye == 0) Assert.That(law, Is.EqualTo((double)dl[i]).Within(1 + dl[i] * 0.005), $"floor_dl row {i}");
                    else Assert.That(32768 / law, Is.EqualTo(32768.0 / dl[i]).Within(0.6 + 32768.0 / dl[i] / dl[i]), $"distance to the horizon, row {i}");
                    // the row's own values put in the law's place: the same factor along the start and along the step
                    double own = dl[i] / law, ownStart = hm[i] / start;
                    for (int facing = 0; facing < 360; facing++)
                    {
                        var row = Rows(t, facing, ceiling)[i];
                        foreach (var (x, y) in new[] { (0x8000, 0x8000), (0x1234, 0xFEDC), (0x77FF, 0x3C80) })
                            foreach (int column in new[] { 0, 130, 254 })
                            {
                                double u = ((uint)(byte)(row.U + (y >> 8)) << 8) + (column + 4) * row.DU, v = ((uint)(byte)(row.V + (x >> 8)) << 8) + (column + 4) * row.DV;
                                var left = plane.At(0.5 - HdFloorPlane.ColumnsBefore, i + 0.5, facing, 0, 0);     // the start alone
                                var (hu, hv) = plane.At(column + 0.5, i + 0.5, facing, x / 65536.0, y / 65536.0);
                                double Own(double at, double begin, double party) =>
                                    party - HdFloorPlane.Cut + (begin + HdFloorPlane.Cut) * ownStart + (at - party - begin) * own;
                                worst = Math.Max(worst, Math.Abs(Wrapped(Own(hu, left.U, y / 65536.0) - u / 65536)));
                                worst = Math.Max(worst, Math.Abs(Wrapped(Own(hv, left.V, x / 65536.0) - v / 65536)));
                            }
                    }
                }
                Assert.That(worst * 64, Is.LessThan(0.6), ceiling ? "ceiling, texels" : "floor, texels");
            }
        }

        static readonly System.Collections.Generic.Dictionary<(short[], int), ViewBackdrop.PlaneRow[]> tables = new();
        static ViewBackdrop.PlaneRow[] Rows(ViewTables t, int facing, bool ceiling)
        {
            var key = (ceiling ? t.CeilingHm : t.FloorHm, facing);
            return tables.TryGetValue(key, out var r) ? r : tables[key] = ViewBackdrop.BuildPlaneTable(t, facing, ceiling);
        }

        static double Wrapped(double d) => d - Math.Round(d);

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
