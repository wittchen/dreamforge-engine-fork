// SPDX-License-Identifier: GPL-3.0-only
// The picture behind the 3D view (#9): the row shading (shade_build_table) and the floor and ceiling rows
// (view_build_plane_table, view_draw_textured_plane), first on made-up tables with values worked out by hand from the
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
        /// <summary>A SINTAB with the given sizes, a sine per degree (0xFFFF = 1) and constant floor tables.</summary>
        internal static ViewTables Tables(int tileCount = 127, int shadeMax = 508, short hm = 0x100, short dl = 0x200)
        {
            var d = new byte[ViewTables.ShadeTableAt + (shadeMax + 1) * 2];
            void S32(int at, int v) { d[at] = (byte)v; d[at + 1] = (byte)(v >> 8); d[at + 2] = (byte)(v >> 16); d[at + 3] = (byte)(v >> 24); }
            void S16(int at, short v) { d[at] = (byte)v; d[at + 1] = (byte)(v >> 8); }
            for (int a = 0; a <= 90; a++) S32(ViewTables.SineAt + 4 * a, (int)Math.Round(Math.Sin(a * Math.PI / 180) * 0xFFFF));
            for (int i = 0; i < ViewTables.PlaneRows; i++) { S16(ViewTables.FloorHmAt + 2 * i, hm); S16(ViewTables.FloorDlAt + 2 * i, dl); }
            S32(ViewTables.MetricsAt, 256);
            S32(ViewTables.MetricsAt + 24, 175);
            S32(ViewTables.MetricsAt + 28, 179200);
            S32(ViewTables.ShadeCountsAt, tileCount);
            S32(ViewTables.ShadeCountsAt + 4, shadeMax);
            return ViewTables.Parse(d);
        }

        static readonly int[] Scale = { 9, 9, 8, 7, 7, 6, 6, 6, 5, 5, 5 };

        /// <summary>Full light, no darkness: every row byte is 1 ((764 - i) / 509 = 1, then (1 * 5 + 4) / 9 = 1).</summary>
        [Test]
        public void BrightLightShadesEveryRowByOne()
        {
            var s = RowShade.Build(Tables(), Scale, lightLevel: 0, dark: 0);
            Assert.That(s.Block.All(b => b == 1), Is.True, string.Join(",", s.Block));
        }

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
            var table = ViewBackdrop.BuildPlaneTable(tab, facing: 0);
            Assert.That((table[0].U, table[0].V, table[0].DU, table[0].DV), Is.EqualTo(((byte)178, (byte)240, (ushort)0, (ushort)1024)));

            var tex = Texture();
            var shade = RowShade.Build(tab, Scale, 0, 0);   // 1 everywhere
            var c = new IndexedCanvas(256, 256);
            ViewBackdrop.DrawPlane(c, table, tex, shade, ceiling: false, partyX: 3 << 16, partyY: 5 << 16);
            int Px(int x, int y) => c.Px[y * 256 + x];
            Assert.That(Px(0, 255), Is.EqualTo(Texel(tex, 44, 0) - 1), "bottom row, left");
            Assert.That(Px(1, 255), Is.EqualTo(Texel(tex, 44, 1) - 1), "full detail: each pixel its own texel");
            Assert.That(Px(255, 255), Is.EqualTo(Texel(tex, 44, 63) - 1), "bottom row, right");
            Assert.That(Px(1, 255 - 0x4F), Is.EqualTo(Texel(tex, 44, 1) - 1), "row 0x4F still full detail");
            Assert.That(Px(1, 255 - 0x50), Is.EqualTo(Texel(tex, 44, 0) - 1), "row 0x50: pixel 1 shares pixel 0's texel");
            Assert.That(Px(3, 128), Is.EqualTo(Texel(tex, 44, 2) - 1), "the horizon's row is low detail too");
            Assert.That(Px(0, 127), Is.EqualTo(IndexedCanvas.Clear), "the floor stops at the horizon");

            ViewBackdrop.DrawPlane(c, table, tex, shade, ceiling: false, partyX: (3 << 16) + 0x8000, partyY: 5 << 16);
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
            var table = ViewBackdrop.BuildPlaneTable(tab, facing: 90);
            Assert.That((table[0].U, table[0].V, table[0].DU, table[0].DV), Is.EqualTo(((byte)240, (byte)77, (ushort)1024, (ushort)0)));
            var tex = Texture();
            var c = new IndexedCanvas(256, 256);
            ViewBackdrop.DrawPlane(c, table, tex, RowShade.Build(tab, Scale, 0, 0), ceiling: true, partyX: 0, partyY: 0);
            Assert.That(c.Px[0 * 256 + 5], Is.EqualTo(Texel(tex, 5, 19) - 1), "top row, pixel 5");
            Assert.That(c.Px[127 * 256 + 5], Is.EqualTo(Texel(tex, 4, 19) - 1), "the ceiling's last row is low detail");
            Assert.That(c.Px[128 * 256 + 5], Is.EqualTo(IndexedCanvas.Clear), "the ceiling stops at the horizon");
        }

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

            var tex = Texture();
            var table = ViewBackdrop.BuildPlaneTable(tab, facing: 0);
            var c = new IndexedCanvas(256, 256);
            ViewBackdrop.DrawPlane(c, table, tex, s, ceiling: false, partyX: 3 << 16, partyY: 5 << 16);
            ViewBackdrop.DrawPlane(c, table, tex, s, ceiling: true, partyX: 3 << 16, partyY: 5 << 16);
            var plain = new IndexedCanvas(256, 256);
            var none = RowShade.Build(tab, Scale, 0, 0);   // 1 everywhere: the texel minus 1
            ViewBackdrop.DrawPlane(plain, table, tex, none, ceiling: false, partyX: 3 << 16, partyY: 5 << 16);
            ViewBackdrop.DrawPlane(plain, table, tex, none, ceiling: true, partyX: 3 << 16, partyY: 5 << 16);
            int Shade(int row) => (byte)(plain.Px[row * 256] + 1 - c.Px[row * 256]);
            Assert.That(Shade(255 - i), Is.EqualTo(s.Block[1 + i]), "floor row i");
            Assert.That(Shade(i), Is.EqualTo(s.Block[255 - i]), "ceiling row i");
        }

        /// <summary>Drawing into a canvas already used (the view keeps one) gives the same picture as a new canvas.</summary>
        [Test]
        public void DrawingAgainIntoTheSameCanvasLeavesNothingBehind()
        {
            var tab = Tables();
            var tex = Texture();
            var indoor = new ViewBackdrop.Scene
            {
                Tables = tab, Header = new LevelHeader { Sky = ViewLayout.NoSky }, Floor = tex, Ceiling = tex,
                Shade = RowShade.Build(tab, Scale, 0, 0), PartyX = 3 << 16, PartyY = 5 << 16,
            };
            var outdoor = new ViewBackdrop.Scene
            {
                Tables = tab, Header = new LevelHeader { Sky = 0 }, Floor = tex, Shade = indoor.Shade, PartyX = 3 << 16, PartyY = 5 << 16,
            };
            var reused = ViewBackdrop.Draw(indoor);
            ViewBackdrop.Draw(outdoor, reused);
            Assert.That(reused.Px, Is.EqualTo(ViewBackdrop.Draw(outdoor).Px), "no ceiling left over above the horizon");
        }

        // ---- mouse look: the rows beyond the window ----

        /// <summary>A floor table as S's follow it: K / (133 - i), with K of S's floor_hm (fitted, 38 971).</summary>
        static short[] DepthLawTable() =>
            Enumerable.Range(0, ViewTables.PlaneRows).Select(i => (short)Math.Round(38971.0 / (133 - i))).ToArray();

        /// <summary>
        /// The rows beyond the edge go on with the table's own law: the first continues the edge row with the table's own
        /// step (no jump at the seam), they come nearer row by row down to the largest tilt, and the window's rows stay
        /// the table's. A table that doesn't grow towards the horizon keeps its edge row.
        /// </summary>
        [Test]
        public void RowsBeyondTheEdgeContinueTheTable()
        {
            var t = DepthLawTable();
            Assert.That(Enumerable.Range(0, ViewTables.PlaneRows).Select(i => ViewBackdrop.TableRow(t, i)), Is.EqualTo(t), "the window's rows");
            AssertContinues(t, "made-up");
            Assert.That(ViewBackdrop.TableRow(t, -ViewShift.MaxRows), Is.EqualTo((short)Math.Round(38971.0 / (133 + 127))), "the law at the largest tilt");
            Assert.That(ViewBackdrop.TableRow(Enumerable.Repeat((short)0x100, ViewTables.PlaneRows).ToArray(), -5), Is.EqualTo((short)0x100),
                        "a constant table");
        }

        static void AssertContinues(short[] t, string what)
        {
            int seam = t[0] - ViewBackdrop.TableRow(t, -1), first = t[1] - t[0];
            Assert.That(seam, Is.InRange(first - 1, first + 1), $"{what}: the step at the seam is the table's own ({first})");
            for (int i = -1; i > -ViewShift.MaxRows; i--)
                Assert.That(ViewBackdrop.TableRow(t, i - 1), Is.InRange((short)1, ViewBackdrop.TableRow(t, i)), $"{what}: row {i - 1} is nearer");
        }

        /// <summary>
        /// At the largest tilt every pixel of the rows beyond the window is drawn: the floor below and the ceiling above,
        /// each the texel minus the shade of its edge row (at light 10, darkness 3: floor 5, ceiling 5); the sky colour; the
        /// clouds' top row repeated, and over it the sun that crosses the window's top edge.
        /// </summary>
        [Test]
        public void TheRowsBeyondTheWindowAreDrawnAtTheLargestTilt()
        {
            var tab = Tables();
            var plain = new IndexedImage(64, 64, Enumerable.Repeat((byte)100, 64 * 64).ToArray());
            var shade = RowShade.Build(tab, Scale, lightLevel: 10, dark: 3);
            var indoor = new ViewBackdrop.Scene
            {
                Tables = tab, Header = new LevelHeader { Sky = ViewLayout.NoSky }, Floor = plain, Ceiling = plain, Shade = shade,
            };
            var strip = new IndexedCanvas(ViewBackdrop.Size, ViewShift.MaxRows);
            ViewBackdrop.DrawBeyond(indoor, strip, below: true);
            Assert.That(strip.Px.All(p => p == 100 - shade.FloorRow(0)), Is.True, "floor below, the edge row's shade");
            ViewBackdrop.DrawBeyond(indoor, strip, below: false);
            Assert.That(strip.Px.All(p => p == 100 - shade.CeilingRow(0)), Is.True, "ceiling above, the edge row's shade");

            var view = StrahdsPossession.Profile.View;
            var colour = new ViewBackdrop.Scene
            {
                Tables = tab, Header = new LevelHeader { Sky = 0, CeilingColour = (byte)view.SkyColourCeiling }, Floor = plain, Shade = shade,
                Layout = view,
            };
            ViewBackdrop.DrawBeyond(colour, strip, below: false);
            Assert.That(strip.Px.All(p => p == view.SkyFillByLight[10]), Is.True, "the sky colour above");

            const int Base = 100;
            var set = new SkySet { TileBase = Base, Objects = new[] { new SkyObject(0x18, 0, 16, 0), new SkyObject(0, 0, 0, 0) } };
            Picture Res(int e) => e >= Base && e < Base + 0x18 ? ViewSkyTests.Plain(8, 128, (byte)e) : e == Base + 0x18 ? ViewSkyTests.Plain(16, 40, 50) : default;
            var clouds = new ViewBackdrop.Scene
            {
                Tables = tab, Header = new LevelHeader { Sky = 0 }, Floor = plain, Shade = RowShade.Build(tab, Scale, 3, 0), Layout = view,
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

        /// <summary>
        /// The strip above the window and the window are one sky: with the sun 80 rows lower nothing of it is cut, and that
        /// picture's rows are the strip's last 80 and the window's first 48.
        /// </summary>
        [TestCase(12)]   // across the edge
        [TestCase(14)]   // wholly above it
        public void TheSunGoesOnAboveTheWindow(int hour)
        {
            var tab = Tables();
            var view = StrahdsPossession.Profile.View;
            const int Base = 100, Lower = 80;
            var gradient = new byte[5 + 8 + 16 * 40];     // a sun whose rows all differ: 200, 201, ...
            new byte[] { (byte)'E', (byte)'H', 1, 8, 0, 40, 0, 1, 0, 2, 0xFF, 0, 0 }.CopyTo(gradient, 0);
            for (int i = 0; i < 16 * 40; i++) gradient[13 + i] = (byte)(200 + i / 16);
            var sun = Picture.Of(SpriteSheet.Decode(gradient));
            Picture Res(int e) => e == Base + 0x18 ? sun : ViewSkyTests.Plain(8, 128, (byte)e);
            ViewBackdrop.Scene At(int row) => new ViewBackdrop.Scene
            {
                Tables = tab, Header = new LevelHeader { Sky = 0 }, Shade = RowShade.Build(tab, Scale, 3, 0), Layout = view,
                Sky = new SkySet { TileBase = Base }, SkyPicture = Res,
                SkyObjects = new[] { new SkyObject(0x18, (short)view.HourSunAngle[hour], 16, (short)row), new SkyObject(0, 0, 0, 0) },
            };
            var scene = At(view.HourSunRow[hour]);
            var strip = new IndexedCanvas(ViewBackdrop.Size, ViewShift.MaxRows);
            ViewBackdrop.DrawBeyond(scene, strip, below: false);
            var both = strip.Px.Skip((ViewShift.MaxRows - Lower) * 256).Concat(ViewBackdrop.Draw(scene).Px.Take(48 * 256));
            Assert.That(both, Is.EqualTo(ViewBackdrop.Draw(At(view.HourSunRow[hour] + Lower)).Px.Take(128 * 256)));
        }

        // ---- Strahd's data ----

        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        static List<Level> Levels()
        {
            var file = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            return Enumerable.Range(0, file.Count).Select(i => file.ReadLevel(i, Strahd.Levels)).ToList();
        }

        /// <summary>
        /// All 32 levels: 21 without a sky, 9 with the sky colour (ceiling byte 0x2C) and 2 with clouds; every floor texture,
        /// and the ceiling texture of every level without a sky, is a 64 x 64 RES4 tile (analysis of 10.12.2026).
        /// </summary>
        [Test]
        public void StrahdFloorsAndCeilingsAreTiles()
        {
            var levels = Levels();
            var res = ResFile.Open(GameData.Require(Strahd.Key, "RES4"));
            int textureBase = Decals.TextureBase(File.ReadAllBytes(GameData.Require(Strahd.Key, "INIT")), Strahd.View.TextureBaseInitEntry);
            int indoor = levels.Count(l => l.Header.Sky == ViewLayout.NoSky);
            int colour = levels.Count(l => l.Header.Sky != ViewLayout.NoSky && l.Header.CeilingColour == 0x2C);
            Assert.That((levels.Count, indoor, colour, levels.Count - indoor - colour), Is.EqualTo((32, 21, 9, 2)));
            foreach (var l in levels)
            {
                var floor = WallTexture.Decode(res, res.Entries[textureBase + l.Header.FloorTexture], Strahd.Textures);
                Assert.That((floor.Kind, floor.Image.Width, floor.Image.Height), Is.EqualTo((WallTextureKind.Tile, 64, 64)), $"level {l.Index} floor");
                if (l.Header.Sky != ViewLayout.NoSky) continue;
                var ceiling = WallTexture.Decode(res, res.Entries[textureBase + l.Header.CeilingTexture], Strahd.Textures);
                Assert.That((ceiling.Kind, ceiling.Image.Width, ceiling.Image.Height), Is.EqualTo((WallTextureKind.Tile, 64, 64)), $"level {l.Index} ceiling");
            }
        }

        /// <summary>S's own floor tables go on beyond the edge with their own step and come nearer down to the largest tilt.</summary>
        [Test]
        public void StrahdRowsContinueAtTheEdge()
        {
            var tables = ViewTables.Open(GameData.Require(Strahd.Key, "SINTAB"));
            AssertContinues(tables.FloorHm, "floor_hm");
            AssertContinues(tables.FloorDl, "floor_dl");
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
                    PartyX = x, PartyY = y, Facing = facing,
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
