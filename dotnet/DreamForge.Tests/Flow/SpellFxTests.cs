using System;
using System.Collections.Generic;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Flow
{
    // Expected series read from spell_play_fx, revenloft-re src/game/spells/cast.c:351-390 (commit 10017b3a), with the
    // animation table g_spell_fx_anims of src/game/spells/cast_data.c:42-49. Each frame: mark (:359/:371), draw, copy to
    // the shown page, flush the sound queue, then clock_wait_ticks(3, 0) (:367/:384); a clock that steps one tick at a
    // time therefore sees the frames at ticks 0, 3, 6, ...
    public class SpellFxTests
    {
        const int ResBaseHud = 0x100;

        static readonly SpellFxAnim[] Anims =
        {
            Anim(0x42, 0x138, 4, 0xf, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 1, 5, 0, 0, 0, 0, 0),
            Anim(0x43, 0x138, 4, 0x11, 0, 1, 2, 3, 2, 4, 2, 3, 2, 4, 2, 3, 2, 4, 2, 1, 0, 0, 0, 0),
            Anim(0x44, 0x138, 4, 0x11, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0, 0, 0, 0),
            Anim(0x45, 0x138, 4, 0x11, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0, 0, 0, 0),
            Anim(0x46, 0x138, 4, 0x11, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0, 0, 0, 0),
            Anim(0x47, 0x114, 4, 8, 0, 1, 2, 3, 4, 5, 6, 7),
        };

        readonly List<string> log = new List<string>();
        SequenceRunner runner;

        [SetUp]
        public void ClearLog() => log.Clear();

        // Animation 5 over member 3 (as cast.c:1064 plays it over the caster): panel_y = 3 % 2 * 0x35 + 3 / 2 * 0xd3
        // = 0x108 (:357); each frame draws the picture twice, the second 0x21 lower (:362-363), and copies that panel (:364).
        [Test]
        public void OneMemberGetsAFramePerThreeTicksAndAnimationFiveTwice()
        {
            var fx = new FakeServices(log, () => runner.Ticks);
            runner = new SequenceRunner(new SpellFx(fx, Anims).PlayFx(3, 5, false));
            FlowPump.Run(runner, log);

            var expected = new List<string>();
            for (int step = 0; step < 8; step++)
            {
                int t = 3 * step;
                expected.Add($"t{t} dirty 3");
                expected.Add($"t{t} panels 0");
                expected.Add(Draw(t, step, 0x114, 0x108 + 4, ResBaseHud + 0x47));
                expected.Add(Draw(t, step, 0x114, 0x108 + 0x21 + 4, ResBaseHud + 0x47));
                expected.Add(Copy(t, 0x113, 0x108, 0x7d, 0x35));
                expected.Add($"t{t} flush");
                expected.Add($"t{t} Frame(3)");
            }
            expected.Add("t24 dirty 3");                          // :387-389, after the last wait
            expected.Add("t24 panels 0");
            expected.Add(Copy(24, 0x113, 0x108, 0x7d, 0x35));
            expected.Add("t24 Done");
            Assert.That(log, Is.EqualTo(expected));
        }

        // Animation 2 over all members (cast.c:602): member 1 dead (0x4000) and member 3 gone (0x8000) are skipped (:374),
        // members 0 and 2 get the same frame (:372), the whole column is copied (:382). The closing copy uses panel_y of the
        // last living member, 0xd3 of member 2, while the portrait marked is that of `who`, 0 (:387-389).
        [Test]
        public void AllMembersSkipTheDeadAndEndOnTheLastLivingPanel()
        {
            var fx = new FakeServices(log, () => runner.Ticks);
            fx.Status[1] = 0x4000;
            fx.Status[2] = 0x0800;
            fx.Status[3] = 0x8000;
            runner = new SequenceRunner(new SpellFx(fx, Anims).PlayFx(0, 2, true));
            FlowPump.Run(runner, log);

            var frames = new[] { 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0 };   // cast_data.c:45, 0x11 frames
            var expected = new List<string>();
            for (int step = 0; step < frames.Length; step++)
            {
                int t = 3 * step;
                foreach (var (member, panelY) in new[] { (0, 0), (2, 0xd3) })
                {
                    expected.Add($"t{t} dirty {member}");
                    expected.Add($"t{t} panels 0");
                    expected.Add(Draw(t, frames[step], 0x138, panelY + 4, ResBaseHud + 0x44));
                }
                expected.Add(Copy(t, 0x113, 0, 0x7d, 0x140));
                expected.Add($"t{t} flush");
                expected.Add($"t{t} Frame(3)");
            }
            expected.Add("t51 dirty 0");
            expected.Add("t51 panels 0");
            expected.Add(Copy(51, 0x113, 0xd3, 0x7d, 0x35));
            expected.Add("t51 Done");
            Assert.That(log, Is.EqualTo(expected));
        }

        static string Draw(int t, int sprite, int row, int col, int res, int group = 0) => $"t{t} draw {sprite} 0x{row:x} 0x{col:x} 0x{res:x} {group}";
        static string Copy(int t, int x, int y, int w, int h) => $"t{t} copy 0x{x:x} 0x{y:x} 0x{w:x} 0x{h:x}";

        static SpellFxAnim Anim(int image, int x, int y, int count, params int[] frames)
        {
            var all = new byte[20];
            for (int i = 0; i < frames.Length; i++) all[i] = (byte)frames[i];
            return new SpellFxAnim(image, x, y, count, all);
        }

        sealed class FakeServices : ISpellFxServices
        {
            readonly List<string> log;
            readonly Func<int> ticks;
            public readonly int[] Status = new int[4];

            public FakeServices(List<string> log, Func<int> ticks)
            {
                this.log = log;
                this.ticks = ticks;
            }

            public int ResBaseHud => SpellFxTests.ResBaseHud;
            public int MemberStatus(int member) => Status[member];
            public void MarkPortraitDirty(int member) => log.Add($"t{ticks()} dirty {member}");
            public void DrawPartyPanels(int flip) => log.Add($"t{ticks()} panels {flip}");
            public void DrawRes(int spriteNo, int row, int col, int resId, int resGroup) => log.Add(Draw(ticks(), spriteNo, row, col, resId, resGroup));
            public void CopyRegion(int x, int y, int w, int h) => log.Add(Copy(ticks(), x, y, w, h));
            public void FlushSoundQueue() => log.Add($"t{ticks()} flush");
        }
    }
}
