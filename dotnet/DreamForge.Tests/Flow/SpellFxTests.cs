using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;

namespace DreamForge.Tests.Flow
{
    // Expected series read from spell_play_fx, revenloft-re src/game/spells/cast.c:351-390 (commit 10017b3a), with the
    // animation table g_spell_fx_anims of src/game/spells/cast_data.c:42-49 as the game brings it (StrahdSpells). Each
    // frame: mark (:359/:371), the picture over the portrait, then clock_wait_ticks(3, 0) (:367/:384); a clock that steps
    // one tick at a time therefore sees the frames at ticks 0, 3, 6, ... The picture is state (ScreenLayers.Fx), which the
    // play screen draws (PlayScreen.Compose); at the end the portraits are drawn without it (:387-389).
    public class SpellFxTests
    {
        static GameState World()
        {
            var g = ItemWorld.New(ItemWorld.Types());
            g.Spells = StrahdSpells.Tables;
            return g;
        }

        // Runs the animation with the game state and writes down the picture at each frame: tick, members, frame, column, second column.
        static List<string> Play(GameState g, int who, int anim, bool all)
        {
            var log = new List<string>();
            var runner = new SequenceRunner(SpellFx.PlayFx(g, who, anim, all), g);
            var fx = g.Screen.Fx;
            Request last = null;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(1, null))
            {
                if (r.Kind != RequestKind.Frame) Assert.Fail($"unexpected {r}");
                if (!ReferenceEquals(r, last)) log.Add($"t{runner.Ticks} m{fx.Members:x} f{fx.Frame} c{fx.Column} s{fx.SecondColumn} r{fx.Row:x} p{fx.Picture:x}");
                last = r;
                if (runner.Ticks > 1000) Assert.Fail("the animation does not end");
            }
            log.Add($"t{runner.Ticks} end m{fx.Members:x}");
            return log;
        }

        // Animation 5 over member 3 (as cast.c:1064 plays it over the caster): 8 frames of picture 0x47 at row 0x114,
        // column 4 of the member's column and the second copy 0x21 further (:362-363), three ticks each.
        [Test]
        public void OneMemberGetsAFramePerThreeTicksAndAnimationFiveTwice()
        {
            var log = Play(World(), 3, 5, false);
            var expected = new List<string>();
            for (int step = 0; step < 8; step++) expected.Add($"t{3 * step} m8 f{step} c4 s37 r114 p47");
            expected.Add("t24 end m0");
            Assert.That(log, Is.EqualTo(expected));
        }

        // Animation 2 over all members (cast.c:602): member 1 dead (0x4000) and member 3 gone (0x8000) are skipped (:374),
        // members 0 and 2 get the same frame (:372); no second copy.
        [Test]
        public void AllMembersSkipTheDeadAndGone()
        {
            var g = World();
            g.Party[1].Status = 0x4000;
            g.Party[2].Status = 0x0800;
            g.Party[3].Status = 0x8000;
            var log = Play(g, 0, 2, true);
            var frames = new[] { 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0 };   // cast_data.c:45, 0x11 frames
            var expected = frames.Select((f, step) => $"t{3 * step} m5 f{f} c4 s-1 r138 p44").ToList();
            expected.Add("t51 end m0");
            Assert.That(log, Is.EqualTo(expected));
        }
    }
}
