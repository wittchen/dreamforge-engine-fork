// SPDX-License-Identifier: GPL-3.0-only
// Strahd's closing scene of the relics on the real quick start (revenloft-re src/game/world/interact.c
// story_gather_relics_scene, called from interact_click_sprites when the last of the four relics is picked up).
using DreamForge.Games;
using DreamForge.Simulation;
using System.Linq;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class StrahdRelicsTests
    {
        /// <summary>The quick start with relics <paramref name="packed"/> in the first member's pack and relic 0xe9 just picked up into the hand.</summary>
        static GameState WithRelics(params int[] packed)
        {
            var g = TestWorld.QuickStart();
            for (int k = 0; k < packed.Length; k++) g.Party[0].Items[k] = packed[k];
            g.SetHeldItem(0xe9, 0);
            return g;
        }

        [Test]
        public void TheFourthRelicTakesThePartyToLevel0x17()
        {
            var g = WithRelics(0x87, 0x88, 0x74);
            int running = g.Clock.Running;
            var shown = new System.Collections.Generic.List<int>();
            var captured = new System.Collections.Generic.HashSet<(int, int)>();
            var runner = new SequenceRunner(StrahdSprites.ItemPickedUp(g, 0xe9));
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(10, null))
            {
                if (++waits > 2000) Assert.Fail("the scene never ends");
                int now = g.Screen.ShownViewPicture;
                if (now >= 0 && (shown.Count == 0 || shown[shown.Count - 1] != now)) shown.Add(now);
                captured.Add((g.Scene.PartyX, g.Scene.PartyY));
                g.Input.Buttons = waits % 2;
            }
            g.Input.Buttons = 0;
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16, g.Facing), Is.EqualTo((0x17, 9, 0x3a, 180)), "level 0x17, cell (9, 0x3a), facing 180");
            Assert.That((StrahdParty.HasItem(g, 0x87), StrahdParty.HasItem(g, 0x88), StrahdParty.HasItem(g, 0x74)), Is.EqualTo((false, false, false)), "the three relics are taken");
            Assert.That(g.HeldItem, Is.EqualTo(0xe9), "the fourth stays in the hand");
            Assert.That(g.Clock.TimeOfDay >> 16, Is.EqualTo(StrahdRelics.NightHour), "night has fallen");
            Assert.That((g.Clock.Running, g.Clock.Depth), Is.EqualTo((running, 0)), "the clock runs as before");
            var closing = System.Linq.Enumerable.Range(StrahdRelics.ClosingPictureMark, StrahdRelics.Pictures).ToList();
            closing.Insert(StrahdRelics.ArrivalPicture + 1, StrahdRelics.RedrawPicture);
            Assert.That(shown, Is.EqualTo(closing),
                        "the 22 closing pictures stand over the view in turn, where the presentation shows them; entering level 0x17 redraws the screen " +
                        "(view_set_palette_set) with play screen picture 0x7b over the view (g_view_overlay_mode 1)");
            Assert.That(captured.Count, Is.GreaterThan(2), "each frame of the walk runs world_step_and_render, so the captured scene follows the party");
        }

        /// <summary>
        /// Each frame of the walk, the turns and the hours stands one frame of the main loop: between two captured scenes
        /// at least a tick passes, so the presentation shows every one (the original went on as fast as the machine drew).
        /// </summary>
        [Test]
        public void EachFrameOfTheSceneStandsATick()
        {
            var g = WithRelics(0x87, 0x88, 0x74);
            var runner = new SequenceRunner(StrahdSprites.ItemPickedUp(g, 0xe9), g);     // with the state: a wait that has ended runs on at once
            int waits = 0, frames = 0, version = g.Scene.Version;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(1, null))
            {
                if (++waits > 20000) Assert.Fail("the scene never ends");
                Assert.That(g.Scene.Version - version, Is.LessThanOrEqualTo(1), $"scenes captured in one tick, after {frames} frames");
                frames += g.Scene.Version - version;
                version = g.Scene.Version;
                g.Input.Buttons = waits % 2;
            }
            g.Input.Buttons = 0;
            Assert.That(g.Level, Is.EqualTo(0x17), "the scene ran to its end");
            Assert.That(frames, Is.GreaterThan(2));
        }

        /// <summary>
        /// B082 fixed (Thomas, 20.12.2026: lay the sound on when none plays): before each of the 22 closing pictures UI
        /// sound 5 is queued when no sample plays, and each picture flushes the queue. A sound of 20 ticks over pictures of
        /// 9 ticks is laid on at every third picture: 0, 3, ... 21, eight times. The original never queued it.
        /// </summary>
        [Test]
        public void TheClosingPicturesLayTheirSoundOnWhenNonePlays()
        {
            var g = WithRelics(0x87, 0x88, 0x74);
            g.Sound.SampleTicks = (file, n) => 20;
            int closing = g.UiSoundBase + StrahdRelics.ClosingSound;
            var runner = new SequenceRunner(StrahdSprites.ItemPickedUp(g, 0xe9), g);
            int waits = 0, plays = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(1, null))
            {
                if (++waits > 20000) Assert.Fail("the scene never ends");
                while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.PlaySample && e.Sound.Sample == closing) plays++;
                g.Input.Buttons = waits % 2;
            }
            g.Input.Buttons = 0;
            Assert.That(g.Level, Is.EqualTo(0x17), "the scene ran to its end");
            Assert.That(plays, Is.EqualTo(8), "UI sound 5 at the pictures 0, 3, 6, 9, 12, 15, 18, 21");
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
