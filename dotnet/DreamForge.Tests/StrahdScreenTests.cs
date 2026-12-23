// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession: the play screen composed by Simulation.PlayScreen with the game's PlayScreenLayout (frame
// halves, view pieces, party strip). Expected counts and hashes come from an independent
// composition after revenloft-re (src/app/code2/main.c view_redraw_screen, src/game/ui/hud.c; commit 10017b3) on the
// shipped data; the hashes assume the same drawing order (halves, pieces, then per member background, portrait,
// bar, caster icon, hands). The portraits' status tint, condition frame and hurt picture are checked with made-up
// pictures against hud.c, party.c and damage.c.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StrahdScreenTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;
        const int W = PlayScreenLayout.Width;

        static IndexedCanvas Compose(int set, IReadOnlyList<Character> party)
        {
            var res = new[] { ResFile.Open(GameData.Require(Strahd.Key, "RES0")), ResFile.Open(GameData.Require(Strahd.Key, "RES1")) };
            var items = ItemTypes.Open(GameData.Require(Strahd.Key, "OBJECTS.DAT"));
            SpriteSheet Sheet(int group, int entry) =>
                entry >= 0 && entry < res[group].Entries.Count ? SpriteSheet.Decode(res[group].ReadEntry(res[group].Entries[entry])) : null;
            return PlayScreen.Compose(Strahd.Screen, set, Sheet, party, type => items[type]?.Icon ?? -1, Strahd.Text);
        }

        static int Count(IndexedCanvas c, int x0, int y0, int w, int h, int colour)
        {
            int n = 0;
            for (int y = y0; y < y0 + h; y++)
                for (int x = x0; x < x0 + w; x++)
                    if (c.Px[y * W + x] == colour) n++;
            return n;
        }

        static string Hash(IndexedCanvas c, int fromRow = 0) => GameData.Hash(c.Px.Skip(fromRow * W).Select(v => (byte)v).ToArray());

        /// <summary>
        /// Per palette set 0-4, the frame with its twelve view pieces and no strip: the viewport keeps 64879 (set 0) or
        /// 64876 pixels of the see-through colour 254 (65536 without the pieces), and the whole picture its hash.
        /// </summary>
        [Test]
        public void FrameWithViewPiecesPerPaletteSet()
        {
            int[] seeThrough = { 64879, 64876, 64876, 64876, 64876 };
            string[] hashes = { "b5df6ee9e370a0b7", "b8fd99f73a028084", "5149e97fc86295c4", "b09a0185b4aee1d0", "9e799744b259f91e" };
            for (int set = 0; set < 5; set++)
            {
                var c = Compose(set, Array.Empty<Character>());
                Assert.That(c.Px.Count(v => v < 0), Is.Zero, $"set {set}: every pixel drawn");
                Assert.That(Count(c, 32, 4, 256, 256, 254), Is.EqualTo(seeThrough[set]), $"set {set}: see-through pixels in the viewport");
                Assert.That(Hash(c), Is.EqualTo(hashes[set]), $"set {set}: picture");
            }
        }

        /// <summary>
        /// Set 4 (level 22) with the quick-start party: the portraits fill boxes 0 and 1, the empty-slot pictures boxes
        /// 2 and 3; both full health bars (80 rows of colour 67) lie on the portraits' right four columns; the compass
        /// window stays see-through (548 pixels of 254).
        /// </summary>
        [Test]
        public void PartyStripOfTheQuickStartParty()
        {
            var save = SaveGame.Open(GameData.RequireSave(Strahd.Key), Strahd.Saves);
            var c = Compose(4, save.Party);
            foreach (var b in Strahd.Screen.PortraitBoxes)
                Assert.That(Count(c, b.X, b.Y, b.W, b.H, 254), Is.Zero, $"see-through pixels left in the portrait box at ({b.X}, {b.Y})");
            Assert.That(new[] { 48, 101, 259, 312 }.Select(x => Count(c, x, 312, 4, 80, 67)), Is.EqualTo(new[] { 320, 320, 0, 0 }), "health bar pixels per column");
            Assert.That(Count(c, 140, 276, 40, 14, 254), Is.EqualTo(548), "compass window");
            Assert.That(Hash(c), Is.EqualTo("69987e35be6728e9"), "picture");
            Assert.That(Hash(c, Strahd.Screen.Strip.Top), Is.EqualTo("1b9a8ed820565d0b"), "strip rows");
        }

        // ---- compass (revenloft-re src/engine/gfx/misc.c view_draw_compass, compass_shade) ----

        static SpriteSheet CompassBand()
        {
            var res0 = ResFile.Open(GameData.Require(Strahd.Key, "RES0"));
            return SpriteSheet.Decode(res0.ReadEntry(res0.Entries[Strahd.Screen.Compass.Entry]));
        }

        /// <summary>
        /// The 40 x 14 window at angles 270 (S in the middle: the quick start in DOSBox), 339 (E left, SE right: the
        /// DOSBox screenshot after a left turn) and 0. The hashes come from an independent drawing after revenloft-re
        /// that matches both DOSBox screenshots (mean error 4.5 and 4.6 per colour channel); the corners are the
        /// shading's fixed colours. Over the composed frame of set 4 no pixel of the see-through colour is left.
        /// </summary>
        [Test]
        public void CompassWindow()
        {
            var band = CompassBand();
            var l = Strahd.Screen.Compass;
            var hashes = new Dictionary<int, string> { [270] = "bc20962ed1da39b2", [339] = "10944aa5b3859907", [0] = "fe17d474eda7b30b" };
            foreach (var (angle, hash) in hashes)
            {
                var c = PlayScreen.Compass(l, band, angle);
                Assert.That((c.Width, c.Height), Is.EqualTo((40, 14)), "window size");
                Assert.That(c.Px.Count(v => v == IndexedCanvas.Clear), Is.Zero, $"angle {angle}: every pixel drawn");
                Assert.That(new[] { c.Px[0], c.Px[39], c.Px[1], c.Px[40], c.Px[38] }, Is.EqualTo(new short[] { 0x0D, 0x0D, 0x50, 0x50, 0x50 }),
                            $"angle {angle}: corners (0, 0), (39, 0), (1, 0), (0, 1), (38, 0)");
                Assert.That(GameData.Hash(c.Px.Select(v => (byte)v).ToArray()), Is.EqualTo(hash), $"angle {angle}");
            }
            var frame = Compose(4, Array.Empty<Character>());
            var compass = PlayScreen.Compass(l, band, 270);
            Assert.That(Count(frame, l.Window.X, l.Window.Y, l.Window.W, l.Window.H, 254), Is.EqualTo(548), "see-through pixels in the window before");
            for (int y = 0; y < compass.Height; y++)
                for (int x = 0; x < compass.Width; x++)
                    frame.Px[(l.Window.Y + y) * W + l.Window.X + x] = compass.Px[y * compass.Width + x];
            Assert.That(Count(frame, l.Window.X, l.Window.Y, l.Window.W, l.Window.H, 254), Is.Zero, "see-through pixels left in the window");
        }

        // ---- the portraits with made-up pictures, no game data

        // Every RES entry the same small sheet; font 0 (the damage's) 6 columns a character.
        static readonly SpriteSheet MadeUp = SpriteSheet.Decode(InventoryScreenTests.Sprites(4, 8));

        static IndexedCanvas ComposeMadeUp(IReadOnlyList<Character> party, GameState g = null) =>
            PlayScreen.Compose(Strahd.Screen, 4, (group, entry) => MadeUp, party, type => -1, Strahd.Text, g);

        static GameState StripWorld()
        {
            var g = ItemWorld.New(ItemWorld.Types());
            var res0 = InventoryScreenTests.Res(InventoryScreenTests.Sprites(GameFont.Characters, 8, Enumerable.Repeat((byte)6, GameFont.Characters).ToArray()));
            g.Art = new ScreenArt(name => name == "RES0" ? res0 : throw new FileNotFoundException(name));
            return g;
        }

        // Member k's hurt picture (RES0 entry, column, row) and the damage's glyphs on its row (column of the first, text).
        static (int entry, int x, int y, int textX, string text)? Hurt(IndexedCanvas c, int k)
        {
            int x = Strahd.Screen.Strip.Columns[k] + 4;
            var draws = c.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw).ToList();
            var picture = draws.Where(o => o.Picture.Res == "RES0" && o.X == x && o.Y == 312).ToList();
            var glyphs = draws.Where(o => o.Picture.Res == "RES0" && o.Picture.Entry == 0 && o.Y == 348 && o.X >= x && o.X < x + 48).ToList();
            if (picture.Count == 0) return null;
            return (picture[0].Picture.Entry, picture[0].X, picture[0].Y, glyphs.Count > 0 ? glyphs[0].X : -1,
                    new string(glyphs.Select(o => (char)o.Picture.Frame).ToArray()));
        }

        /// <summary>
        /// hud_draw_party_panels (hud.c:263-266): member 1 (column 53) hurt for 7 at game clock 1000 (damage.c: last damage
        /// [2] = 7, ready [2] = 1000 + 0x36) gets HUD base 15 + 0x5B = 106 over the portrait at (57, 312) and the 7 in font
        /// 0 at row 0x138 + 0x24 = 348, centred over 48 columns: 57 + (48 - 6) / 2 = 78. party_expire_hand_timers
        /// (party.c:110) keeps the time until clock 1053 and clears it at 1054, so the picture is gone then.
        /// </summary>
        [Test]
        public void AHurtMemberShowsTheDamageOverThePortraitWhileTheTimeRuns()
        {
            var g = StripWorld();
            g.Clock.GameClock = 1000;
            CombatRules.MemberAbsorbDamage(g, 1, 7, g.Clock.GameClock);
            Assert.That(Hurt(ComposeMadeUp(g.Party, g), 1), Is.EqualTo((106, 57, 312, 78, "7")), "just hurt");
            Assert.That(Hurt(ComposeMadeUp(g.Party, g), 0), Is.Null, "member 0 is not hurt");
            g.Clock.GameClock = 1053;
            HandUse.ExpireTimers(g);
            Assert.That(Hurt(ComposeMadeUp(g.Party, g), 1), Is.EqualTo((106, 57, 312, 78, "7")), "one tick before the end");
            g.Clock.GameClock = 1054;
            HandUse.ExpireTimers(g);
            Assert.That(Hurt(ComposeMadeUp(g.Party, g), 1), Is.Null, "the time has ended");
        }

        /// <summary>
        /// The portrait's tint is g_status_tint_0_2 + r x 0x100 with r from party_status_icon (party.c:155-164): dead 0
        /// before paralysed (0x1000) 4 before 0x40 1 before poisoned (0x800) 3 before diseased (0x400) 5, else 2; the inner
        /// frame in 0x53 with any of 0x1E00 (hud.c:262).
        /// </summary>
        [TestCase(0x4000 | 0x1000 | 0x40 | 0x800 | 0x400, 0, true)]
        [TestCase(0x1000 | 0x40 | 0x800 | 0x400, 4, true)]
        [TestCase(0x40 | 0x800 | 0x400, 1, true)]
        [TestCase(0x800 | 0x400, 3, true)]
        [TestCase(0x400, 5, true)]
        [TestCase(0x200, 2, true)]
        [TestCase(0x40, 1, false)]
        [TestCase(0, 2, false)]
        public void ThePortraitsTintFollowsTheStatus(int status, int tint, bool conditionFrame)
        {
            var party = Enumerable.Range(0, 4).Select(k => ItemWorld.Member(ItemRules.ClassFighter)).ToArray();
            party[2].Status = status;
            var c = ComposeMadeUp(party);
            var portrait = c.Ops.Single(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES1" && o.X == 211 + 4);
            Assert.That(portrait.Remap, Is.EqualTo(Strahd.Screen.Strip.HandTint(tint)), "tint");
            Assert.That(c.Ops.Count(o => o.What == IndexedCanvas.Op.Kind.Rect && o.Colour == 0x53 && o.X >= 215 && o.X < 263), Is.EqualTo(conditionFrame ? 4 : 0), "condition frame");
        }
    }
}
