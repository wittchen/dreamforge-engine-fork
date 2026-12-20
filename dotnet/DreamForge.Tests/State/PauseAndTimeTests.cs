// SPDX-License-Identifier: GPL-3.0-only
// The main loop's end-of-frame calls around time (revenloft-re src/app/code2/main.c game_pause, the T key's case,
// script_run_timed_triggers; src/engine/input/mouse.c mouse_toggle_capture). The timed cases and their results are
// those of revenloft-re's story1 driver (tests/game/ui/t_story1.c, tests/expected/code2/story1.txt): the mark 1000, the
// game clock 0xB4 or 0xB5 after it, or 5000.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.State
{
    public class PauseAndTimeTests
    {
        /// <summary>
        /// P held starts the pause: the world and the game clock stand and the message line says so; letting P go does not
        /// end it, pressing it again does: the key is taken, the message expires, the clock runs again.
        /// </summary>
        [Test]
        public void ThePauseHoldsTheClockUntilPIsPressedAgain()
        {
            var g = new GameState();
            g.Clock.Ticks = 100;
            Keyboard.OnKey(g, Keyboard.ScanP);
            Keyboard.Drain(g);
            var runner = new SequenceRunner(StrahdMainLoop.Pause(g), g);
            Assert.That(runner.Advance(0, null).Kind, Is.EqualTo(RequestKind.Frame), "waits");
            Assert.That((g.WorldActive, g.Clock.Running, g.MessageText, g.MessageExpires),
                        Is.EqualTo((0, 0, StrahdMainLoop.PausedMessage, 100u + GameState.MessageTicks)));
            runner.Advance(5, null);
            runner.Advance(1, new[] { InputEvent.KeyUp(Keyboard.ScanP) });
            Assert.That(runner.Advance(20, null).Kind, Is.EqualTo(RequestKind.Frame), "letting P go does not end the pause");
            Assert.That(runner.Advance(1, new[] { InputEvent.KeyDown(Keyboard.ScanP) }), Is.SameAs(Request.Done), "P again ends it");
            Assert.That((g.Clock.GameClock, g.Clock.Running, g.WorldActive, g.PauseRequested, g.Input.Key), Is.EqualTo((0, 1, 1, 0, 0)));
            Assert.That(g.MessageExpires, Is.EqualTo(uint.MaxValue), "the message expired at once (Ticks - 1, then hud_msg_expire: -1)");
        }

        /// <summary>A P pressed and let go within one tick also ends the pause (the request its press posted).</summary>
        [Test]
        public void ATapWithinATickEndsThePause()
        {
            var g = new GameState();
            Keyboard.OnKey(g, Keyboard.ScanP);
            Keyboard.Drain(g);
            var runner = new SequenceRunner(StrahdMainLoop.Pause(g), g);
            runner.Advance(0, null);
            runner.Advance(2, new[] { InputEvent.KeyUp(Keyboard.ScanP) });
            Assert.That(runner.Advance(1, new[] { InputEvent.KeyDown(Keyboard.ScanP), InputEvent.KeyUp(Keyboard.ScanP) }), Is.SameAs(Request.Done));
            Assert.That((g.Clock.Running, g.PauseRequested), Is.EqualTo((1, 0)));
        }

        /// <summary>T at 23:00 says it is between 23:00 and 0:00 for 0x5A ticks.</summary>
        [Test]
        public void TSaysTheHour()
        {
            var g = new GameState();
            g.Clock.TimeOfDay = 23 << 16 | 0x8000;
            g.Clock.Ticks = 7;
            StrahdMainLoop.ShowTimeOfDay(g);
            Assert.That((g.MessageText, g.MessageExpires, g.MessagePending),
                        Is.EqualTo(("It is currently between 23:00 and 0:00 R.S.T.", 7u + 0x5A, 0)), "drawn at once (hud_msg_draw)");
        }

        [TestCase(0, 0xB4, 0, 1000, new int[0])]
        [TestCase(0, 0xB5, 1, 1181, new[] { 0x31 })]
        [TestCase(0, 4000, 1, 5000, new[] { 0x31 })]
        [TestCase(1, 0xB4, 1, 1000, new int[0])]
        [TestCase(1, 0xB5, 2, 1181, new[] { 0x30, 0x31 })]
        [TestCase(1, 4000, 2, 5000, new[] { 0x30, 0x31 })]
        [TestCase(2, 0xB4, 2, 1000, new int[0])]
        [TestCase(2, 0xB5, 3, 1181, new[] { 0x2F, 0x30, 0x31 })]
        [TestCase(2, 4000, 3, 5000, new[] { 0x2F, 0x30, 0x31 })]
        [TestCase(3, 0xB4, 3, 1000, new int[0])]
        [TestCase(3, 0xB5, 4, 1181, new[] { 0x2E, 0x2F, 0x30, 0x31 })]
        [TestCase(3, 4000, 4, 5000, new[] { 0x2E, 0x2F, 0x30, 0x31 })]
        [TestCase(4, 0xB4, 4, 1000, new int[0])]
        [TestCase(4, 0xB5, 0, 1181, new[] { 0x2D, 0x2E, 0x2F, 0x30, 0x31 })]
        [TestCase(4, 4000, 0, 5000, new[] { 0x2D, 0x2E, 0x2F, 0x30, 0x31 })]
        [TestCase(5, 0xB4, 5, 1000, new int[0])]
        [TestCase(5, 0xB5, 6, 1181, new int[0])]
        [TestCase(5, 4000, 6, 5000, new int[0])]
        public void TimedScriptsRunByPhase(int phase0, int after, int phase, int mark, int[] scripts)
        {
            var g = TestWorld.New(lv =>
            {
                for (int s = 0x2D; s <= 0x31; s++)
                    lv.TriggerLists[s].Actions = new[] { new TriggerAction { Operation = 6, Argument = (byte)s } };   // the music: its group names the script
            });
            g.TimedScriptPhase = phase0;
            g.TimedScriptMark = 1000;
            g.Clock.GameClock = 1000 + after;
            TestWorld.RunClicking(g, StrahdMainLoop.RunTimedTriggers(g));        // a second music waits for the first one's fade
            var ran = new List<int>();
            while (g.Events.TryTake(out var e))
                if (e.Kind == GameEventKind.PlayMusic) ran.Add(e.Sound.Group);
            Assert.That((g.TimedScriptPhase, g.TimedScriptMark, ran), Is.EqualTo((phase, mark, scripts.ToList())));
        }

        /// <summary>
        /// Capturing keeps the pointer's place and starts the motion counters again; captured, the mouse's motion counts and
        /// the pointer stays; back to the pointer, it stands where it was and the counters start again.
        /// </summary>
        [Test]
        public void CapturingKeepsThePointersPlace()
        {
            var g = new GameState();
            g.Input.PointerRow = 100;
            g.Input.PointerCol = 50;
            g.Input.MotionRow = 3;
            Mouse.ToggleCapture(g);
            Assert.That((g.Input.PointerMode, g.Input.SavedRow, g.Input.SavedCol, g.Input.MotionRow), Is.EqualTo((0, 100, 50, 0)));
            var runner = new SequenceRunner(Wait(), g);
            runner.Advance(0, new[] { InputEvent.Pointer(0, 200, 300), InputEvent.Motion(4, -6) });
            Assert.That((g.Input.PointerRow, g.Input.PointerCol, g.Input.MotionRow, g.Input.MotionCol), Is.EqualTo((100, 50, -6, 4)), "captured");
            g.Input.PointerRow = 7;
            Mouse.ToggleCapture(g);
            Assert.That((g.Input.PointerMode, g.Input.PointerRow, g.Input.PointerCol, g.Input.MotionRow, g.Input.MotionCol), Is.EqualTo((1, 100, 50, 0, 0)));
        }

        static IEnumerable<Request> Wait()
        {
            yield return Request.Frame(10);
        }
    }
}
