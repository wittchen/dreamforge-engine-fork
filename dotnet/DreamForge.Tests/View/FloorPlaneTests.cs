// SPDX-License-Identifier: GPL-3.0-only
// Floor and ceiling lie where the camera that draws the walls and the things shows them (FloorPlane, ViewBackdrop).
using System;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class FloorPlaneTests
    {
        /// <summary>
        /// Points on the floor and the ceiling, taken through the camera of the 3D view (ViewProjection, for a world whose
        /// cells and walls have sizes of their own, as LevelLoader sets it up): the picture's pixel there shows the point's own
        /// texel, as near as half a pixel comes on the plane. In the window and on the rows beyond it that mouse look shows,
        /// from any facing, also between whole degrees.
        /// </summary>
        [TestCase("strahd", 0, 1)]
        [TestCase("menzo", 0xD4, 1)]
        [TestCase("menzo", 0xD4, 2)]
        [TestCase("menzo", 0x180, 2)]
        [TestCase("prophet", 0xD4, 2)]
        public void APointLiesWhereTheCameraShowsIt(string game, int eyeHeight, int wallRows)
        {
            var profile = new[] { StrahdsPossession.Profile, Menzoberranzan.Profile, StoneProphet.Profile }.Single(p => p.Key == game);
            var t = ViewTables.Read(System.IO.File.ReadAllBytes(GameData.Require(game, "SINTAB")), profile.View.AngleTablesOnly);
            t.SetEye(eyeHeight);
            const double cell = 2.5, wall = 3, partyX = 7.3, partyY = 4.85;
            var camera = ViewProjection.FromTables(t, cell, wall);
            var header = new LevelHeader { Sky = ViewLayout.NoSky, TwoRowsFlag = (byte)(wallRows == 2 ? 0 : 1) };
            if (profile.View.AngleTablesOnly) header.Format = LevelHeaderFormat.WallSetFaces;
            Assert.That(LevelTextures.Rows(header), Is.EqualTo(wallRows));
            // the texel's row in one picture and its column in the other
            IndexedImage Numbered(Func<int, int> number) => new IndexedImage(64, 64, Enumerable.Range(0, 64 * 64).Select(i => (byte)(100 + number(i))).ToArray());
            var tiles = new[] { Numbered(i => i / 64), Numbered(i => i % 64) };
            var shade = RowShade.Build(t, profile.View.LightLevelScale, 3, 0, wallRows);
            var window = new IndexedCanvas(ViewBackdrop.Size, ViewBackdrop.Size);
            var strip = new IndexedCanvas(ViewBackdrop.Size, ViewShift.MaxRows);
            foreach (bool ceiling in new[] { false, true })
            {
                double up = (ceiling ? wallRows - camera.EyeHeight : -camera.EyeHeight) * wall;
                int inWindow = 0, beyond = 0;
                foreach (double facing in new[] { 0, 37.25, 90, 200.6, 359.9 })
                    for (int which = 0; which < 2; which++)
                    {
                        var scene = new ViewBackdrop.Scene
                        {
                            Tables = t, Header = header, Shade = shade, Floor = tiles[which], Ceiling = tiles[which],
                            PartyX = (int)(partyX * 65536), PartyY = (int)(partyY * 65536), Facing = facing, EyeBehind = camera.EyeBehind,
                        };
                        ViewBackdrop.Draw(scene, window);
                        ViewBackdrop.DrawBeyond(scene, strip, below: !ceiling);
                        double a = facing * Math.PI / 180;
                        for (double ahead = 0.5; ahead < 4; ahead += 0.23)
                            for (double aside = -0.6; aside <= 0.6; aside += 0.17)
                            {
                                double across = aside * ahead, x = partyX - Math.Sin(a) * ahead + Math.Cos(a) * across, y = partyY + Math.Cos(a) * ahead + Math.Sin(a) * across;
                                double depth = ahead + camera.EyeBehind;
                                double column = 128 + 128 * camera.FocalX * across / depth, row = 128 - 128 * camera.FocalY * up / (depth * cell);
                                if (column < 0 || column >= 256) continue;
                                int line = (int)Math.Floor(row), edge = Math.Max(0, ceiling ? line : 255 - line), drawn;
                                if (line >= 0 && line < 256) { drawn = window.Px[line * 256 + (int)column]; inWindow++; }
                                else
                                {
                                    line = ceiling ? line + strip.Height : line - 256;
                                    if (line < 0 || line >= strip.Height) continue;
                                    drawn = strip.Px[line * 256 + (int)column];
                                    beyond++;
                                }
                                double texel = (which == 0 ? y : x) * 64, off = drawn + (ceiling ? shade.CeilingRow(edge) : shade.FloorRow(edge)) - 100 + 0.5 - texel;
                                off -= 64 * Math.Round(off / 64);
                                double rowDeep = depth / (Math.Abs(row - 128) - 0.5), pixel = 64 * (rowDeep * Math.Sqrt(1 + aside * aside) + depth / t.FocalColumns);
                                Assert.That(Math.Abs(off), Is.LessThan(pixel / 2 + 0.51), $"{(ceiling ? "ceiling" : "floor")}, facing {facing}, {ahead:0.00} ahead, {across:0.00} aside, row {row:0.0}");
                            }
                    }
                Assert.That(inWindow, Is.GreaterThan(100));
                if (Math.Abs(up) / wall * t.WallRows > 140) Assert.That(beyond, Is.GreaterThan(100));      // near enough to be seen beyond the edge
            }
        }
    }
}
