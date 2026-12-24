// SPDX-License-Identifier: GPL-3.0-only
// The sky with HD pictures (Simulation.HdSky, Games.HdSkyArt): with every original, enlarged, as its own HD file the layer
// shows the original's sky, on the data of all three games; what a layer covers and how it darkens, on made-up pictures.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class HdSkyTests
    {
        const uint Alpha = 0xFF000000;

        /// <summary>The picture in <paramref name="palette"/>'s colours, <paramref name="times"/> as large.</summary>
        internal static HdSkyPixels Enlarged(Picture p, Palette palette, int times)
        {
            int w = p.Width * times, h = p.Height * times;
            var o = new byte[w * h * 4];
            for (int i = 0; i < w * h; i++)
            {
                int x = i % w / times, y = i / w / times;
                if (!p.Opaque(x, y)) continue;
                Buffer.BlockCopy(palette.Rgb, p.Pixels[p.Start + y * p.Width + x] * 3, o, i * 4, 3);
                o[i * 4 + 3] = 255;
            }
            return new HdSkyPixels(w, h, o);
        }

        /// <summary>The layer's pixel (<paramref name="x"/>, <paramref name="y"/>), counted from the top left.</summary>
        static uint At(HdSky.Layer l, int x, int y) => l.Px[(l.Height - 1 - y) * HdSky.Layer.Width + x];

        static uint Colour(Palette p, int k) => (uint)(p.Rgb[k * 3] | p.Rgb[k * 3 + 1] << 8 | p.Rgb[k * 3 + 2] << 16);

        /// <summary>The first pixel of the layer that is not the colour of the canvas's pixel under it, or null.</summary>
        static string Difference(HdSky.Layer l, IndexedCanvas c, Palette p, bool opaque)
        {
            const int S = HdSky.Scale;
            for (int y = 0; y < l.Rows; y++)
            for (int x = 0; x < ViewBackdrop.Size; x++)
            {
                uint expected = Colour(p, c.Px[y * c.Width + x]) | (opaque ? Alpha : 0);
                for (int i = 0; i < S * S; i++)
                {
                    uint got = At(l, x * S + i % S, y * S + i / S);
                    if ((opaque ? got : got & ~Alpha) != expected) return $"column {x}, row {y}: {got:x8}, not {expected:x8}";
                }
            }
            return null;
        }

        static readonly GameProfile[] Games = { StrahdsPossession.Profile, Menzoberranzan.Profile, StoneProphet.Profile };

        /// <summary>
        /// Every level's sky at every hour in four directions, in the window and above it, the lightning too: with each file
        /// the export writes two, four or eight times as large in the HD folder, the layer is the original's sky, darkened as it is;
        /// with the files of every other entry alone it still is, and see-through where no file's picture shows.
        /// </summary>
        [TestCaseSource(nameof(Games))]
        public void EnlargedOriginalsAreTheOriginalsSky(GameProfile p)
        {
            byte[] Bytes(string name) => File.ReadAllBytes(GameData.Require(p.Key, name));
            var v = p.View;
            var levels = LevelsFile.Open(GameData.Require(p.Key, "LEVELS.DAT"));
            var colors = ColorsFile.Open(GameData.Require(p.Key, "COLORS"));
            var file = ResFile.Parse(Bytes(v.SkyPictures), v.SkyPictures);
            var sets = GameInit.Parse(Bytes("INIT"), p.Init).SkySets;
            var tables = ViewTables.Read(Bytes("SINTAB"), v.AngleTablesOnly);
            var shades = v.ShadeTables != null ? new ShadeTables(Bytes(v.ShadeTables)) : null;
            var uses = HdSkyArt.Uses(p, levels, Bytes);
            var written = uses.Files(uses, HdSkyArt.Colours(file, v.SkyPictures, colors)).ToDictionary(f => f.Name);
            var hd = new Dictionary<string, HdSkyPixels>();
            var originals = new Dictionary<int, Picture>();
            Picture Original(int entry) => originals.TryGetValue(entry, out var o) ? o : originals[entry] = ViewSky.Read(file, v.SkyPictures, entry);
            int set = 0;
            HdSkyPixels Named(int entry)
            {
                string name = LevelArt.Override(entry, set, written.ContainsKey);
                if (name == null) return null;
                return hd.TryGetValue(name, out var o) ? o
                    : hd[name] = Enlarged(Original(entry), colors.Get(written[name].PaletteSet), 2 << written[name].Entry % 3);
            }
            HdSky all = new HdSky(Named), some = new HdSky(entry => entry % 2 == 0 ? Named(entry) : null);

            var g = GameWorld.Create(p, levels, Bytes);
            var placeholder = levels.Placeholders();
            var window = new IndexedCanvas(ViewBackdrop.Size, ViewBackdrop.Size);
            var strip = new IndexedCanvas(ViewBackdrop.Size, ViewShift.MaxRows);
            var seen = new HashSet<(int, int)>();
            var drawn = new HashSet<int>();
            for (int n = 0; n < levels.Count; n++)
            {
                if (placeholder[n]) continue;
                var lv = g.LevelSource(n);
                foreach (var h in lv.Regions ?? new[] { lv.Header })
                {
                    if (h.Sky >= sets.Length || h.CeilingColour == v.SkyColourCeiling || !seen.Add((h.Sky, LevelArt.PaletteSet(g, h, n)))) continue;
                    set = LevelArt.PaletteSet(g, h, n);
                    var palette = colors.Get(set);
                    all.SetColours(palette, palette);
                    some.SetColours(palette, palette);
                    g.Here = new LevelState(n, lv);
                    for (int hour = 0; hour < 24; hour += seen.Count == 1 ? 1 : 5)     // in further colours some hours are enough
                    {
                        g.Clock.TimeOfDay = hour << 16;
                        SkyClock.EnterLevel(g, n);
                        var scene = new ViewBackdrop.Scene
                        {
                            Tables = tables, Header = h, Layout = v, Sky = sets[h.Sky], SkyObjects = g.SkyObjects[h.Sky], SkyPicture = Original,
                            Shade = RowShade.Build(tables, v.LightLevelScale, g.Ambient, 0, LevelTextures.Rows(h)),
                        };
                        if (shades != null) scene.Shade.Colours = shades.Zone(h.WallSet, hour % 2 == 0 ? 0 : 2);
                        for (int quarter = 0; quarter < 4; quarter++)
                        {
                            scene.Facing = (hour * 7 + quarter * 90) % 360;
                            if (v.SkyFlashFirst >= 0 && g.Ambient == 10)
                                scene.Flash = new SkyFlash { Entry = v.SkyFlashFirst + quarter, Angle = (int)scene.Facing + 10, Width = 0x40 };
                            ViewBackdrop.Draw(scene, window);
                            ViewBackdrop.DrawBeyond(scene, strip, below: false);
                            drawn.UnionWith(window.Ops.Concat(strip.Ops).Where(o => o.What == IndexedCanvas.Op.Kind.Draw).Select(o => o.Picture.Entry));
                            foreach (var (canvas, above) in new[] { (window, false), (strip, true) })
                            {
                                string where = $"level {n} in palette set {set}, hour {hour}, facing {scene.Facing}, {(above ? "above the window" : "window")}";
                                var layer = above ? all.Above : all.Window;
                                all.Compose(canvas, layer);
                                Assert.That(layer.Shown, Is.True, where);
                                Assert.That(Difference(layer, canvas, palette, opaque: true), Is.Null, where);
                                layer = above ? some.Above : some.Window;
                                some.Compose(canvas, layer);
                                if (!layer.Shown) continue;
                                Assert.That(Difference(layer, canvas, palette, opaque: false), Is.Null, $"{where}, every other entry");
                            }
                        }
                    }
                }
            }
            Assert.That(seen, Is.Not.Empty);
            Assert.That(drawn.Except(uses.Keys), Is.Empty, "sky pictures drawn that the export has no file for");
            Assert.That((uses.Count, written.Count), Is.EqualTo(p == StrahdsPossession.Profile ? (65, 65) : p == Menzoberranzan.Profile ? (26, 26) : (29, 29)), "entries and files, as documented");
        }

        // ---- made-up pictures ----

        /// <summary>Greys: colour k is as bright as its number.</summary>
        static readonly Palette Greys = new Palette(Enumerable.Range(0, 256).SelectMany(k => new[] { (byte)k, (byte)k, (byte)k }).ToArray());

        static HdSkyPixels Plain(int w, int h, Func<int, int, (byte Grey, byte Alpha)> at)
        {
            var o = new byte[w * h * 4];
            for (int i = 0; i < w * h; i++)
            {
                var (grey, alpha) = at(i % w, i / w);
                o[i * 4] = o[i * 4 + 1] = o[i * 4 + 2] = grey;
                o[i * 4 + 3] = alpha;
            }
            return new HdSkyPixels(w, h, o);
        }

        /// <summary>
        /// A mountain of 16 x 8 at column 40, row 20 over clouds without a file. Its file is see-through in its left quarter
        /// and half so in the next: there the layer has the clouds behind it, opaque, since the picture below shows the
        /// original mountain; beside the mountain the layer is see-through. A picture without a file over it is, too.
        /// </summary>
        [Test]
        public void TheLayerCoversWhatItReplaces()
        {
            const int S = HdSky.Scale;
            var clip = new ScreenBox(0, 0, ViewBackdrop.Size, ViewSky.Rows);
            var c = new IndexedCanvas(ViewBackdrop.Size, ViewBackdrop.Size);
            c.DrawShaded(Named(256, 128, 100, 1), 0, 0, 0, clip);
            c.DrawShaded(Named(16, 8, 50, 2), 40, 20, 0, clip);
            c.DrawShaded(Named(8, 4, 30, 3), 48, 22, 0, clip);
            var sky = new HdSky(entry => entry == 2 ? Plain(16, 8, (x, y) => (200, (byte)(x < 4 ? 0 : x < 8 ? 128 : 255))) : null);
            sky.SetColours(Greys, Greys);
            Assert.That(sky.Compose(c, sky.Window), Is.True);
            uint Grey(int x, int y) => At(sky.Window, x * S + 1, y * S + 1);
            Assert.That(Grey(39, 21), Is.EqualTo(Colour(Greys, 100)), "beside it: see-through");
            Assert.That(Grey(41, 21), Is.EqualTo(Colour(Greys, 100) | Alpha), "where only the original has the mountain: the clouds");
            Assert.That(Grey(46, 21), Is.EqualTo(Colour(Greys, 150) | Alpha), "half of each");
            Assert.That(Grey(54, 21), Is.EqualTo(Colour(Greys, 200) | Alpha), "the file");
            Assert.That(Grey(50, 23), Is.EqualTo(Colour(Greys, 30)), "a picture without a file over it: see-through");
            Assert.That(sky.Compose(c, sky.Window), Is.False, "the same calls: nothing to do");

            c.Fill(IndexedCanvas.Clear);
            c.DrawShaded(Named(256, 128, 100, 1), 0, 0, 0, clip);
            Assert.That((sky.Compose(c, sky.Window), sky.Window.Shown), Is.EqualTo((true, false)), "without the mountain nothing is shown");
        }

        /// <summary>
        /// An original of colours 100 and 200, shaded to 50 and 150 (a step takes 50 off). In its file, a colour near one of
        /// them goes where that one goes, its difference shrunk by the same share; one between them lies between.
        /// </summary>
        [Test]
        public void AColourBetweenIsShadedLikeItsNeighbours()
        {
            var o = Named(8, 8, 100, 1);
            for (int i = 32; i < 64; i++) o.Pixels[o.Start + i] = 200;
            var c = new IndexedCanvas(ViewBackdrop.Size, ViewBackdrop.Size);
            c.DrawShaded(o, 0, 0, 50, new ScreenBox(0, 0, 256, 128));
            byte[] greys = { 60, 92, 124, 148, 172, 196, 220, 252 };
            var sky = new HdSky(_ => Plain(32, 32, (x, y) => (greys[x / 4], 255)));
            sky.SetColours(Greys, Greys);
            sky.Compose(c, sky.Window);
            var got = greys.Select((_, x) => (int)(At(sky.Window, x * 4 + 1, 9) & 0xFF)).ToArray();
            Assert.That(got, Is.Ordered.Ascending);
            Assert.That(got.Zip(greys, (a, b) => b - a), Has.All.InRange(25, 65), "every one darker, by about the step");
            Assert.That(got[1], Is.EqualTo(46).Within(2), "92 by 100's half");
            Assert.That(got[5], Is.EqualTo(147).Within(2), "196 by 200's three quarters");
        }

        /// <summary>The file is in the greys, the sky is shown 40 redder: the file's pixels are, too, those of a colour the original doesn't have like the near ones.</summary>
        [Test]
        public void TheFilesFollowThePaletteShown()
        {
            var o = Named(8, 8, 100, 1);
            var c = new IndexedCanvas(ViewBackdrop.Size, ViewBackdrop.Size);
            c.DrawShaded(o, 0, 0, 50, new ScreenBox(0, 0, 256, 128));
            var red = new Palette(Greys.Rgb.Select((v, i) => i % 3 == 0 ? (byte)System.Math.Min(255, v + 40) : v).ToArray());
            var sky = new HdSky(_ => Plain(32, 32, (x, y) => ((byte)(x < 16 ? 100 : 110), 255)));
            sky.SetColours(red, Greys);
            sky.Compose(c, sky.Window);
            Assert.That(At(sky.Window, 4, 9), Is.EqualTo(Colour(red, 50) | Alpha), "the original's very colour");
            uint near = At(sky.Window, 20, 9);
            Assert.That((near & 0xFF) - (near >> 8 & 0xFF), Is.EqualTo(40).Within(3), "a colour near it, as much redder");
            Assert.That(near >> 8 & 0xFF, Is.InRange(51, 60), "and darker by the step");
        }

        /// <summary>A picture of one colour that knows it is sky entry <paramref name="entry"/>.</summary>
        static Picture Named(int w, int h, byte colour, int entry)
        {
            var e = new byte[5 + 8 + w * h];
            e[0] = (byte)'E'; e[1] = (byte)'H'; e[2] = 1; e[3] = 8;
            e[5] = (byte)h; e[6] = (byte)(h >> 8); e[7] = 1; e[9] = (byte)(w / 8); e[10] = 0xFF; e[11] = 0;
            for (int i = 0; i < w * h; i++) e[13 + i] = colour;
            return Picture.Of(SpriteSheet.Decode(e), 0, "RES8", entry);
        }
    }
}
