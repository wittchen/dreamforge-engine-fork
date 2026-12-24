// SPDX-License-Identifier: GPL-3.0-only
// The play screen with HD pictures (HdFrameComposer): the originals blown up as HD files give the originals' screen, a
// picture with a file changes no other, the 3D view's window stays where it is, and what is drawn again after a change is
// what a whole new screen would be.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.World;
using NUnit.Framework;

namespace DreamForge.Tests.Screens
{
    public class HdFrameTests
    {
        const int Scale = HdFrameComposer.Scale, W = PlayScreenLayout.Width, H = PlayScreenLayout.Height;
        static readonly ScreenBox Window = new ScreenBox(32, 4, 256, 256);

        /// <summary>A game's play screen from its files, in one palette set.</summary>
        sealed class Shown
        {
            public readonly GameProfile Profile;
            public readonly Palette Palette;
            readonly int set;
            readonly ResFile[] res;
            readonly ItemTypes items;
            readonly Dictionary<(int, int), SpriteSheet> sheets = new Dictionary<(int, int), SpriteSheet>();

            public Shown(string key, int set)
            {
                Profile = GameProfile.All.First(p => p.Key == key);
                this.set = set;
                res = Enumerable.Range(0, 3).Select(i => ResFile.Open(GameData.Require(key, "RES" + i))).ToArray();
                items = ItemTypes.Open(GameData.Require(key, "OBJECTS.DAT"));
                Palette = ColorsFile.Open(GameData.Require(key, "COLORS")).Get(Math.Max(0, Profile.World.Numbers?.WallSetPalette ?? 0) + set);
            }

            SpriteSheet Sheet(int group, int entry)
            {
                if (sheets.TryGetValue((group, entry), out var s)) return s;
                return sheets[(group, entry)] = entry >= 0 && entry < res[group].Entries.Count ? SpriteSheet.Decode(res[group].ReadEntry(res[group].Entries[entry])) : null;
            }

            public IndexedCanvas Compose(GameState g) => PlayScreen.Compose(Profile.Screen, set, Sheet, g.Party, type => items[type]?.Icon ?? -1, Profile.Text, g);

            public HdFrameComposer Composer() => new HdFrameComposer(W, H, Window, Profile.Screen.SeeThroughColour);

            /// <summary>The original as a file: every pixel <paramref name="times"/> times as large, its see-through colour clear.</summary>
            public HdPixels Blown(Picture p, int times, uint add = 0)
            {
                int w = p.Width * times, h = p.Height * times;
                var o = new uint[w * h];
                bool frame = HdFrameArt.IsFrame(Profile.Screen, p.Res[3] - '0', p.Entry);
                for (int i = 0; i < o.Length; i++)
                {
                    int col = i % w / times, row = i / w / times, k = p.Pixels[p.Start + row * p.Width + col];
                    if (p.Opaque(col, row) && !(frame && k == Profile.Screen.SeeThroughColour)) o[i] = Rgb(Palette, k) + add;
                }
                return new HdPixels(w, h, o);
            }

            /// <summary>What the play screen without HD pictures shows at a pixel.</summary>
            public uint Original(IndexedCanvas c, int x, int y, Palette palette = null)
            {
                int k = c.Px[y * W + x], clear = Profile.Screen.SeeThroughColour;
                return k < 0 || Window.Contains(x, y) && (clear < 0 || k == clear) ? 0 : Rgb(palette ?? Palette, k);
            }
        }

        static uint Rgb(Palette p, int k) => (uint)(p.Rgb[k * 3] | p.Rgb[k * 3 + 1] << 8 | p.Rgb[k * 3 + 2] << 16) | 0xFF000000;

        /// <summary>A party of four in different states: at ease, badly hurt and enchanted, poisoned, dead.</summary>
        static GameState Party()
        {
            var g = ItemWorld.New(ItemWorld.Types());
            for (int i = 0; i < 4; i++) g.Party[i].Portrait = i;
            g.Party[1].HitPoints = 2;
            g.Party[1].Effects = 1;
            g.Party[2].Status = CombatRules.StatusPoisoned;
            g.Party[3].Status = CombatRules.StatusDead;
            g.Party[0].Items[EquipRules.RightHand] = 1;
            return g;
        }

        // The pixels whose block is not the original's, whole and in its place.
        static List<(int X, int Y)> Different(Shown s, IndexedCanvas c, HdFrameComposer hd, Palette palette = null)
        {
            var o = new List<(int, int)>();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    uint want = s.Original(c, x, y, palette);
                    bool same = true;
                    for (int i = 0; i < Scale * Scale; i++)
                    {
                        uint px = hd.Px[(H * Scale - 1 - y * Scale - i / Scale) * hd.Width + x * Scale + i % Scale];
                        same &= want == 0 ? px >> 24 == 0 : px == want;
                    }
                    if (!same) o.Add((x, y));
                }
            return o;
        }

        [TestCase("strahd", 0)]
        [TestCase("strahd", 2)]
        [TestCase("strahd", 4)]
        [TestCase("menzo", 0)]
        [TestCase("menzo", 3)]
        [TestCase("prophet", 0)]
        public void TheOriginalsBlownUpGiveTheOriginalScreen(string game, int set)
        {
            var s = new Shown(game, set);
            var c = s.Compose(Party());
            Assert.That(c.Ops.Count(op => op.What == IndexedCanvas.Op.Kind.Draw && op.Remap != null), Is.GreaterThan(3), "tinted pictures");
            foreach (int times in new[] { 1, 2, 4, 8 })
            {
                var hd = s.Composer();
                int asked = 0;
                hd.Compose(c, s.Palette, s.Palette, p => { asked++; return s.Blown(p, times); });
                Assert.That(asked, Is.GreaterThan(8));
                Assert.That(Different(s, c, hd), Is.Empty, $"{times} times");
            }
            var none = s.Composer();
            none.Compose(c, s.Palette, s.Palette, p => default);
            Assert.That(Different(s, c, none), Is.Empty, "no file");
            Assert.That(HdFrameComposer.Overridden(c, p => default), Is.False);
        }

        /// <summary>
        /// The screen is shown in other colours than the files have, as for a party that sees in the dark: the originals blown up
        /// give the original screen in those, states included, and a file's own colour moves as the original's there.
        /// </summary>
        [TestCase("strahd", 2)]
        [TestCase("menzo", 1)]
        [TestCase("prophet", 0)]
        public void TheFilesFollowThePaletteShown(string game, int set)
        {
            var s = new Shown(game, set);
            var c = s.Compose(Party());
            var red = new Palette(s.Palette.Rgb.Select((v, i) => i % 3 == 0 ? (byte)Math.Min(255, v + 40) : v).ToArray());
            foreach (int times in new[] { 1, 4 })
            {
                var hd = s.Composer();
                hd.Compose(c, red, s.Palette, p => s.Blown(p, times));
                Assert.That(Different(s, c, hd, red), Is.Empty, $"{times} times");
            }
            var portrait = c.Ops.First(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES1" && o.Picture.Width >= 40 && o.Picture.Height >= 60);
            HdPixels File(Picture p) => p.Entry == portrait.Picture.Entry && p.Res == "RES1" ? Plain(p, 0xFF2040C0) : default;
            HdFrameComposer plain = s.Composer(), moved = s.Composer();
            plain.Compose(c, s.Palette, s.Palette, File);
            moved.Compose(c, red, s.Palette, File);
            int at = (H * Scale - 1 - (portrait.Y + portrait.Picture.Height / 2) * Scale) * moved.Width + (portrait.X + portrait.Picture.Width / 2) * Scale;
            Assert.That(plain.Px[at], Is.EqualTo(0xFF2040C0));
            Assert.That(moved.Px[at] & 0xFFFFFF00, Is.EqualTo(0xFF204000), "green and blue stay");
            Assert.That((int)(moved.Px[at] & 255), Is.EqualTo(0xC0 + 40).Within(3), "redder like the original's pixels there");
        }

        /// <summary>
        /// One member's portrait in other colours: only pixels of that portrait change. When the member dies and the hands
        /// change, the screen drawn on is the one a composer without a past draws, and the dead one's picture is dark.
        /// </summary>
        [TestCase("strahd", 2)]
        [TestCase("menzo", 1)]
        [TestCase("prophet", 0)]
        public void OnlyThePictureWithAFileChanges(string game, int set)
        {
            var s = new Shown(game, set);
            var g = Party();
            var before = s.Compose(g);
            int member = 0;
            var portrait = before.Ops.First(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES1" && o.Picture.Width >= 40 && o.Picture.Height >= 60);
            HdPixels Files(Picture p) => p.Res == "RES1" && p.Entry == portrait.Picture.Entry ? Plain(p, 0xFF2040C0) : default;
            var hd = s.Composer();
            Assert.That(HdFrameComposer.Overridden(before, Files), Is.True);
            Assert.That(hd.Compose(before, s.Palette, s.Palette, Files), Is.True);
            var changed = Different(s, before, hd);
            Assert.That(changed.Count, Is.GreaterThan(portrait.Picture.Width * portrait.Picture.Height / 2));
            Assert.That(changed.All(p => p.X >= portrait.X && p.X < portrait.X + portrait.Picture.Width && p.Y >= portrait.Y && p.Y < portrait.Y + portrait.Picture.Height), Is.True);
            Assert.That(hd.Compose(s.Compose(g), s.Palette, s.Palette, Files), Is.False, "nothing has changed");

            long alive = Light(hd, portrait);
            g.Party[member].Status = CombatRules.StatusDead;
            g.Party[1].HitPoints = 9;
            var after = s.Compose(g);
            Assert.That(hd.Compose(after, s.Palette, s.Palette, Files), Is.True);
            var whole = s.Composer();
            whole.Compose(after, s.Palette, s.Palette, Files);
            Assert.That(hd.Px, Is.EqualTo(whole.Px));
            Assert.That(Light(hd, portrait), Is.LessThan(alive * 3 / 4), "dead");
        }

        // A file of one colour, not the original's size.
        static HdPixels Plain(Picture p, uint colour) => new HdPixels(p.Width * 5, p.Height * 5, Enumerable.Repeat(colour, p.Width * p.Height * 25).ToArray());

        static long Light(HdFrameComposer hd, IndexedCanvas.Op at)
        {
            long sum = 0;
            for (int y = at.Y * Scale; y < (at.Y + at.Picture.Height) * Scale; y++)
                for (int x = at.X * Scale; x < (at.X + at.Picture.Width) * Scale; x++)
                {
                    uint px = hd.Px[(H * Scale - 1 - y) * hd.Width + x];
                    sum += (px & 255) + (px >> 8 & 255) + (px >> 16 & 255);
                }
            return sum;
        }

        /// <summary>A picture drawn mirrored is the mirrored picture, also between the original's pixels; one that is no longer drawn leaves nothing.</summary>
        [Test]
        public void AMirroredPictureIsMirroredAndAGonePictureIsGone()
        {
            var palette = new Palette(Enumerable.Range(0, 768).Select(i => (byte)(i / 3)).ToArray());
            var picture = Picture.Of(SpriteSheet.Decode(InventoryScreenTests.Sprites(1, 8)), 0, "RES1", 1);
            var ramp = Enumerable.Range(0, 12 * 8).Select(i => 0xFF000000 | (uint)(i % 12 * 20)).ToArray();
            var flipped = Enumerable.Range(0, 12 * 8).Select(i => 0xFF000000 | (uint)((11 - i % 12) * 20)).ToArray();
            HdFrameComposer Drawn(uint[] file, bool mirror)
            {
                var canvas = new IndexedCanvas(W, H);
                canvas.Draw(picture, 100, 300, mirror);
                var hd = new HdFrameComposer(W, H, Window, -1);
                hd.Compose(canvas, palette, palette, p => new HdPixels(12, 8, file));
                return hd;
            }
            var mirrored = Drawn(ramp, true);
            Assert.That(mirrored.Px, Is.Not.EqualTo(Drawn(ramp, false).Px));
            Assert.That(mirrored.Px, Is.EqualTo(Drawn(flipped, false).Px));
            Assert.That(mirrored.Compose(new IndexedCanvas(W, H), palette, palette, p => default), Is.True);
            Assert.That(mirrored.Px.All(px => px == 0), Is.True, "gone");
        }

        /// <summary>
        /// Under a spell list (ScreenPalettes.Dimmed) a file in the original's colours gets the original's dimmed ones, whatever
        /// its size, and stays bright where the original does (the palette's last entries).
        /// </summary>
        [Test]
        public void AFileOfAnySizeIsDimmedAsItsOriginal()
        {
            var bright = new Palette(Enumerable.Range(0, 768).Select(i => ColorsFile.Scale6To8((byte)(i * 37 % 64))).ToArray());
            var dimmed = ScreenPalettes.Dimmed(bright);
            var picture = Picture.Of(SpriteSheet.Decode(InventoryScreenTests.Sprites(1, 8)));
            for (int i = 0; i < 64; i++) picture.Pixels[picture.Start + i] = (byte)(i * 4);
            foreach (var (w, h) in new[] { (8, 8), (16, 16), (24, 24), (20, 12) })
            {
                uint[] File(Palette p) => Enumerable.Range(0, w * h).Select(i => Rgb(p, ((i / w * 8 + 7) / h * 8 + (i % w * 8 + 7) / w) * 4)).ToArray();
                var px = File(bright);
                HdFrameComposer.Show(px, w, h, picture, null, bright, dimmed);
                Assert.That(px, Is.EqualTo(File(dimmed)), $"{w} x {h}");
            }
        }

        /// <summary>The palettes the originals are exported in: S's set of the picture, M's and P's first wall palette; -1 for what the play screen doesn't draw.</summary>
        [Test]
        public void EveryPictureIsExportedInTheColoursItIsShownIn()
        {
            int Set(GameProfile p, int group, int entry) => HdFrameArt.PaletteSet(p.Screen, p.World.Numbers, p.World.Spells, -1, group, entry);
            var strahd = StrahdsPossession.Profile;
            Assert.That(new[] { 16, 17, 22, 23, 26, 32, 35, 55, 50, 40, 45, 60, 59 }.Select(e => Set(strahd, 0, e)), Is.EqualTo(new[] { 0, 0, 2, 2, 3, 1, 4, 4, 4, 4, 4, -1, -1 }));
            Assert.That(Set(strahd, 1, 16), Is.EqualTo(-1), "a portrait");
            Assert.That((Set(Menzoberranzan.Profile, 1, 5), Set(Menzoberranzan.Profile, 2, 95)), Is.EqualTo((9, 9)));
            Assert.That((Set(StoneProphet.Profile, 1, 5), Set(StoneProphet.Profile, 2, 100)), Is.EqualTo((4, 4)));
        }
    }
}
