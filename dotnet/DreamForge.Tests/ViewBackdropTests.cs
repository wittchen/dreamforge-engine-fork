// SPDX-License-Identifier: GPL-3.0-only
// The picture behind the 3D view (#9): the row shading (shade_build_table) and the floor and ceiling rows
// (view_draw_textured_plane; where a row's texels lie: FloorPlaneTests), first on made-up tables with values worked out by hand from the
// formulas of revenloft-re (src/engine/view/sky.c, floor.c; commit 10017b3), then on Strahd's data.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class ViewBackdropTests
    {
        /// <summary>A SINTAB with the given sizes, S's window and walls and a sine per degree (0xFFFF = 1).</summary>
        internal static ViewTables Tables(int tileCount = 127, int shadeMax = 508)
        {
            var d = new byte[ViewTables.ShadeTableAt + (shadeMax + 1) * 2];
            void S32(int at, int v) { d[at] = (byte)v; d[at + 1] = (byte)(v >> 8); d[at + 2] = (byte)(v >> 16); d[at + 3] = (byte)(v >> 24); }
            for (int a = 0; a <= 90; a++) S32(ViewTables.SineAt + 4 * a, (int)Math.Round(Math.Sin(a * Math.PI / 180) * 0xFFFF));
            S32(ViewTables.MetricsAt, 256);
            S32(ViewTables.MetricsAt + 24, 175);
            S32(ViewTables.MetricsAt + 28, 179200);
            S32(ViewTables.ShadeCountsAt, tileCount);
            S32(ViewTables.ShadeCountsAt + 4, shadeMax);
            return ViewTables.Parse(d);
        }

        static readonly int[] Scale = { 9, 9, 8, 7, 7, 6, 6, 6, 5, 5, 5 };

        /// <summary>
        /// Light 10, darkness 3 (every level without a sky): ramp of 63 sizes from 64, worked out per size i as
        /// min(9, ((510 - i) * 11 + 254) / 509) minus ((i - 64) * 8 + 222) / 444, capped at 8 for the rows.
        /// </summary>
        [Test]
        public void DarkLevelShadesAtTheBlockEdges()
        {
            var s = RowShade.Build(Tables(), Scale, lightLevel: 10, dark: 3);
            Assert.That(s.Block[0x7F], Is.EqualTo(8), "size 0x32");
            Assert.That(s.Block[0], Is.EqualTo(5), "size 0xB1");
            Assert.That(s.Block[0x80], Is.EqualTo(8), "size 0x46");
            Assert.That(s.Block[0xFF], Is.EqualTo(5), "size 0xC5");
            Assert.That((s.FloorRow(0), s.FloorRow(127)), Is.EqualTo((5, 8)), "floor: bytes 1 (size 0xB0) and 128");
            Assert.That((s.CeilingRow(0), s.CeilingRow(127)), Is.EqualTo((5, 8)), "ceiling: bytes 255 and 128");
            Assert.That(s.Walls[0], Is.EqualTo(0x0909), "size 0: 9 and 9, no darkening at size 0");
            Assert.That(s.Walls[92] & 0xFF, Is.EqualTo(8), "size 92: 9, darkened by (28 x 8 + 222) / 444 = 1");
            Assert.That(s.Far, Is.EqualTo(0), "size 508: 0, darkened by 8 and held at 0");
        }

        static readonly IndexedImage Plain = new IndexedImage(64, 64, Enumerable.Repeat((byte)100, 64 * 64).ToArray());

        /// <summary>
        /// The two halves of the block are not mirror images: floor row i takes byte 1 + i, ceiling row i byte 255 - i
        /// (g_plane_direction -1 and +1 from the block's middle, floor.c). At light 10, darkness 3 they differ in some row;
        /// there each plane must show its own byte.
        /// </summary>
        [Test]
        public void FloorAndCeilingTakeTheirOwnHalfOfTheBlock()
        {
            var tab = Tables();
            var s = RowShade.Build(tab, Scale, lightLevel: 10, dark: 3);
            int i = Enumerable.Range(0, 127).First(r => s.Block[1 + r] != s.Block[255 - r]);
            Assert.That((s.FloorRow(i), s.CeilingRow(i)), Is.EqualTo((s.Block[1 + i], s.Block[255 - i])), $"row {i}");

            var c = ViewBackdrop.Draw(new ViewBackdrop.Scene { Tables = tab, Header = new LevelHeader { Sky = ViewLayout.NoSky }, Floor = Plain, Ceiling = Plain, Shade = s });
            int Shade(int row) => 100 - c.Px[row * 256];
            Assert.That(Shade(255 - i), Is.EqualTo(s.Block[1 + i]), "floor row i");
            Assert.That(Shade(i), Is.EqualTo(s.Block[255 - i]), "ceiling row i");
        }

        // ---- mouse look: the rows beyond the window ----

        /// <summary>
        /// At the largest tilt every pixel of the rows beyond the window is drawn: the floor below and the ceiling above,
        /// each the texel minus the shade of its edge row (at light 10, darkness 3: floor 5, ceiling 5); the sky colour; the
        /// clouds' top row repeated, and over it the sun that crosses the window's top edge.
        /// </summary>
        [Test]
        public void TheRowsBeyondTheWindowAreDrawnAtTheLargestTilt()
        {
            var tab = Tables();
            var shade = RowShade.Build(tab, Scale, lightLevel: 10, dark: 3);
            var indoor = new ViewBackdrop.Scene
            {
                Tables = tab, Header = new LevelHeader { Sky = ViewLayout.NoSky }, Floor = Plain, Ceiling = Plain, Shade = shade,
            };
            var strip = new IndexedCanvas(ViewBackdrop.Size, ViewShift.MaxRows);
            ViewBackdrop.DrawBeyond(indoor, strip, below: true);
            Assert.That(strip.Px.All(p => p == 100 - shade.FloorRow(0)), Is.True, "floor below, the edge row's shade");
            ViewBackdrop.DrawBeyond(indoor, strip, below: false);
            Assert.That(strip.Px.All(p => p == 100 - shade.CeilingRow(0)), Is.True, "ceiling above, the edge row's shade");

            var view = StrahdsPossession.Profile.View;
            var colour = new ViewBackdrop.Scene
            {
                Tables = tab, Header = new LevelHeader { Sky = 0, CeilingColour = (byte)view.SkyColourCeiling }, Floor = Plain, Shade = shade,
                Layout = view,
            };
            ViewBackdrop.DrawBeyond(colour, strip, below: false);
            Assert.That(strip.Px.All(p => p == view.SkyFillByLight[10]), Is.True, "the sky colour above");

            const int Base = 100;
            var set = new SkySet { TileBase = Base, Objects = new[] { new SkyObject(0x18, 0, 16, 0), new SkyObject(0, 0, 0, 0) } };
            Picture Res(int e) => e >= Base && e < Base + 0x18 ? ViewSkyTests.Plain(8, 128, (byte)e) : e == Base + 0x18 ? ViewSkyTests.Plain(16, 40, 50) : default;
            var clouds = new ViewBackdrop.Scene
            {
                Tables = tab, Header = new LevelHeader { Sky = 0 }, Floor = Plain, Shade = RowShade.Build(tab, Scale, 3, 0), Layout = view,
                Sky = set, SkyPicture = Res,
                SkyObjects = new[] { new SkyObject(0x18, (short)view.HourSunAngle[12], 16, (short)view.HourSunRow[12]), new SkyObject(0, 0, 0, 0) },   // 12:00
            };
            var window = ViewBackdrop.Draw(clouds);
            ViewBackdrop.DrawBeyond(clouds, strip, below: false);
            Assert.That(strip.Px.Count(p => p == IndexedCanvas.Clear), Is.EqualTo(0), "the clouds above");
            // The sun, 16 x 40, at 12:00: row -15 on the screen, 19 rows above the window's top (screen row 4), columns 120 to 135.
            const short Sun = 50 - 1;
            for (int y = 0; y < strip.Height; y++)
            for (int x = 0; x < strip.Width; x++)
                Assert.That(strip.Px[y * strip.Width + x], Is.EqualTo(y >= strip.Height - 19 && x >= 120 && x < 136 ? Sun : window.Px[x / 8 * 8 + 100 * 256]),
                            $"row {y - strip.Height}, column {x}: the sun, else the cloud tile's colour");
            Assert.That(Enumerable.Range(0, 128).Where(y => window.Px[y * 256 + 120] == Sun), Is.EqualTo(Enumerable.Range(0, 21)), "the sun's other 21 rows, in the window");
        }

        // ---- Strahd's data ----

        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        static List<Level> Levels()
        {
            var file = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            return Enumerable.Range(0, file.Count).Select(i => file.ReadLevel(i, Strahd.Levels)).ToList();
        }

        /// <summary>
        /// Smoke test: the picture of level 0 (ceiling and floor), of level 22 (clouds and mountains) and of level 8 (sky
        /// colour) fills all 256 x 256 pixels. The pictures, and the quick start's (level 22, the save's spot, facing and
        /// hour), are kept as local goldens so that a later change shows.
        /// </summary>
        [Test]
        public void StrahdBackdropDraws()
        {
            var levels = Levels();
            var res = ResFile.Open(GameData.Require(Strahd.Key, "RES4"));
            var tables = ViewTables.Open(GameData.Require(Strahd.Key, "SINTAB"));
            int textureBase = Decals.TextureBase(File.ReadAllBytes(GameData.Require(Strahd.Key, "INIT")), Strahd.View.TextureBaseInitEntry);
            var save = SaveGame.Open(GameData.RequireSave(Strahd.Key), Strahd.Saves);
            var skySets = GameInit.Open(GameData.Require(Strahd.Key, "INIT"), Strahd.Init).SkySets;
            var res8 = ResFile.Open(GameData.Require(Strahd.Key, Strahd.View.SkyPictures));
            Picture Res8(int e) => e < res8.Entries.Count ? Picture.Of(SpriteSheet.Decode(res8.ReadEntry(res8.Entries[e]))) : default;
            IndexedImage Tile(int n) => WallTexture.Decode(res, res.Entries[textureBase + n], Strahd.Textures).Image;
            IndexedCanvas Draw(int level, int x, int y, int facing, int time)
            {
                var h = levels[level].Header;
                // the light and the sky as entering the level leaves them (a fresh state, so no boost is kept from another level)
                var g = new GameState { ViewLayout = Strahd.View, SkyObjects = skySets.Select(s => (SkyObject[])s.Objects.Clone()).ToArray() };
                g.Clock.TimeOfDay = time;
                g.Here = new LevelState(level, levels[level]);
                SkyClock.EnterLevel(g, level);
                return ViewBackdrop.Draw(new ViewBackdrop.Scene
                {
                    Tables = tables, Header = h, Shade = RowShade.Build(tables, Strahd.View.LightLevelScale, g.Ambient, g.LightBoost + SkyClock.PartyLight(g)),
                    Floor = Tile(h.FloorTexture), Ceiling = h.Sky == ViewLayout.NoSky ? Tile(h.CeilingTexture) : null,
                    PartyX = x, PartyY = y, Facing = facing, EyeBehind = ViewProjection.FromTables(tables, 1, 1).EyeBehind,
                    Layout = Strahd.View, Sky = h.Sky < skySets.Length ? skySets[h.Sky] : null, SkyPicture = Res8,
                    SkyObjects = h.Sky < g.SkyObjects.Length ? g.SkyObjects[h.Sky] : null,
                });
            }
            var indoor = Draw(0, 0x48000, 0x38000, 0, 14 << 16);
            Assert.That(indoor.Px.Count(p => p == IndexedCanvas.Clear), Is.EqualTo(0), "level 0: every pixel drawn");
            var sky = Draw(22, 0x48000, 0x48000, 270, 14 << 16);
            Assert.That(sky.Px.Count(p => p == IndexedCanvas.Clear), Is.EqualTo(0), "level 22: clouds, mountains and floor");
            var colour = Draw(8, 0x48000, 0x48000, 0, 14 << 16);
            Assert.That(colour.Px.Count(p => p == IndexedCanvas.Clear), Is.EqualTo(0), "level 8: sky colour and floor");
            Assert.That(save.Level, Is.EqualTo(22), "the quick-start save");
            var quick = Draw(save.Level, (int)Math.Round(save.X * 65536), (int)Math.Round(save.Y * 65536), save.Angle, save.TimeOfDay);

            string Hash(IndexedCanvas c) => GameData.Hash(c.Px.Select(p => (byte)p).ToArray());
            GameData.MatchGoldens("strahd.view-backdrop", new Dictionary<string, string>
            {
                ["level0"] = Hash(indoor), ["level22.sky"] = Hash(sky), ["level8.sky-colour"] = Hash(colour), ["quick-start.sky"] = Hash(quick),
                ["quick-start.hour"] = RowShade.HourOf(save.TimeOfDay).ToString(),
            });
        }
    }
}
