// SPDX-License-Identifier: GPL-3.0-only
// Strahd's closing scene of the relics on the real quick start (revenloft-re src/game/world/interact.c
// story_gather_relics_scene, called from interact_click_sprites when the last of the four relics is picked up).
using System;
using System.IO;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class StrahdRelicsTests
    {
        internal static GameState QuickStart()
        {
            var strahd = StrahdsPossession.Profile;
            var levels = LevelsFile.Open(GameData.Require(strahd.Key, "LEVELS.DAT"));
            Func<string, byte[]> read = name => File.ReadAllBytes(GameData.Require(strahd.Key, name));
            var g = GameWorld.Create(strahd, levels, read);
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Open(GameData.RequireSave(strahd.Key), strahd.Saves)));
            return g;
        }

        /// <summary>The quick start with relics <paramref name="packed"/> in the first member's pack and relic 0xe9 just picked up into the hand.</summary>
        static GameState WithRelics(params int[] packed)
        {
            var g = QuickStart();
            for (int k = 0; k < packed.Length; k++) g.Party[0].Items[k] = packed[k];
            g.SetHeldItem(0xe9, 0);
            return g;
        }

        [Test]
        public void TheFourthRelicTakesThePartyToLevel0x17()
        {
            var g = WithRelics(0x87, 0x88, 0x74);
            int running = g.Clock.Running;
            int waits = TestWorld.RunClicking(g, StrahdSprites.ItemPickedUp(g, 0xe9));
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16, g.Facing), Is.EqualTo((0x17, 9, 0x3a, 180)), "level 0x17, cell (9, 0x3a), facing 180");
            Assert.That((StrahdParty.HasItem(g, 0x87), StrahdParty.HasItem(g, 0x88), StrahdParty.HasItem(g, 0x74)), Is.EqualTo((false, false, false)), "the three relics are taken");
            Assert.That(g.HeldItem, Is.EqualTo(0xe9), "the fourth stays in the hand");
            Assert.That(g.Clock.TimeOfDay >> 16, Is.EqualTo(StrahdRelics.NightHour), "night has fallen");
            Assert.That((g.Clock.Running, g.Clock.Depth), Is.EqualTo((running, 0)), "the clock runs as before");
            Assert.That(waits, Is.GreaterThanOrEqualTo(StrahdRelics.Pictures), "the closing pictures each wait");
        }

        [Test]
        public void ThreeRelicsDoNothing()
        {
            var g = WithRelics(0x87, 0x88);
            int level = g.Level, x = g.PartyX, y = g.PartyY, facing = g.Facing;
            TestWorld.Run(StrahdSprites.ItemPickedUp(g, 0xe9));
            Assert.That((g.Level, g.PartyX, g.PartyY, g.Facing), Is.EqualTo((level, x, y, facing)));
            Assert.That((StrahdParty.HasItem(g, 0x87), StrahdParty.HasItem(g, 0x88)), Is.EqualTo((true, true)));
        }
    }
}
