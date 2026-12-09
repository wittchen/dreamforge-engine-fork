// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession: the play screen composed by Simulation.PlayScreen with the game's PlayScreenLayout (frame
// halves, view pieces, party strip) and the cursors it names. Expected counts and hashes come from an independent
// composition after revenloft-re (src/app/code2/main.c view_redraw_screen, src/game/ui/hud.c; commit 10017b3) on the
// shipped data; the hashes assume the same drawing order (halves, pieces, then per member background, portrait,
// bar, caster icon, hands).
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

        /// <summary>INIT entries 0 (HUD base) and 2 (portrait base): the profile's RES0 and RES1 entries are these plus the original's offsets.</summary>
        [Test]
        public void ProfileEntriesFollowInit()
        {
            var b = File.ReadAllBytes(GameData.Require(Strahd.Key, "INIT"));
            int hud = b[0] | b[1] << 8, portraits = b[4] | b[5] << 8;
            Assert.That((hud, portraits), Is.EqualTo((15, 336)), "INIT entries 0 and 2");
            var l = Strahd.Screen;
            Assert.That(new[] { l.Entry, l.SecondHalfEntry, l.ViewPiecesEntry, l.Strip.EmptyEntry, l.Strip.CasterEntry, l.Strip.BackgroundEntry, l.Strip.BareHandEntry, l.CursorEntry },
                        Is.EqualTo(new[] { hud + 1, hud + 2, hud + 3, hud + 0x10, hud + 0x1F, hud + 0x24, hud + 0x2D, hud + 0x2F }), "RES0 entries from the HUD base");
            Assert.That(Strahd.Text.PortraitEntry, Is.EqualTo(portraits), "first portrait");
        }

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

        [Test]
        public void PaletteSetPerLevel()
        {
            Assert.That(PlayScreen.PaletteSet(Strahd.Screen, 22), Is.EqualTo(4), "level 22 (start)");
            Assert.That(PlayScreen.PaletteSet(Strahd.Screen, 29), Is.EqualTo(0), "level 29");
            Assert.That(PlayScreen.PaletteSet(Menzoberranzan.Profile.Screen, 22), Is.EqualTo(0), "M (no layout)");
        }

        /// <summary>The cursors: RES0 62 holds 11 pictures of 16 x 32 with transparent colour 187 (entry 58 is a stone picture in S).</summary>
        [Test]
        public void CursorEntryHoldsTheCursors()
        {
            var res0 = ResFile.Open(GameData.Require(Strahd.Key, "RES0"));
            var s = SpriteSheet.Decode(res0.ReadEntry(res0.Entries[Strahd.Screen.CursorEntry]));
            Assert.That((s.Count, s.Width, s.Height, s.Transparent), Is.EqualTo((11, 16, 32, 187)), "(pictures, width, height, transparent colour)");
        }
    }
}
