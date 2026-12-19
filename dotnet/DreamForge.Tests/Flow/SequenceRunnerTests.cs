using System;
using System.Collections.Generic;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Flow
{
    public class SequenceRunnerTests
    {
        readonly List<string> log = new List<string>();
        SequenceRunner runner;
        int T => runner.Ticks;

        [SetUp]
        public void ClearLog() => log.Clear();

        [Test]
        public void SubSequencesRunInsideTheCallerAndHandBackTheirResult()
        {
            runner = new SequenceRunner(Outer());
            FlowPump.Run(runner, log, new Dictionary<int, InputEvent[]> { [5] = new[] { InputEvent.Key(0x1c) } });

            Assert.That(log, Is.EqualTo(new[]
            {
                "t0 Frame(2)",
                "t2 WaitInput(Key, 10)",     // the middle sequence, two ticks after the outer frame
                "t5 innermost ran",          // the key ends the wait; an empty sub-sequence returns at once
                "t5 outer got 29",           // the middle sequence's result: key 0x1c + 1
                "t5 Frame(1)",
                "t6 Done",
            }));
        }

        IEnumerable<Request> Outer()
        {
            yield return Request.Frame(2);
            var got = new Out<int>();
            yield return Request.Call(Middle(got));
            log.Add($"t{T} outer got {got.Value}");
            yield return Request.Frame(1);
        }

        IEnumerable<Request> Middle(Out<int> result)
        {
            var key = new Out<int>();
            yield return Request.WaitInput(InputMask.Key, 10, key);
            yield return Request.Call(Innermost());
            result.Value = key.Value + 1;
        }

        IEnumerable<Request> Innermost()
        {
            log.Add($"t{T} innermost ran");
            yield break;
        }

        // Expected values from clock_wait_ticks, revenloft-re src/engine/core/sys.c:123-152: the deadline counts from the
        // frame mark (:126-127); a key only with flag 1 (:131); a held button is waited out to its release whatever the
        // deadline and returns 0x1f8 + buttons (:136-143); the timeout returns 0 (:149-151).
        [Test]
        public void WaitsEndAsTheOriginalWaitLoopEndsThem()
        {
            runner = new SequenceRunner(Waits());
            var input = new Dictionary<int, InputEvent[]>
            {
                [1] = new[] { InputEvent.Mouse(1) },
                [6] = new[] { InputEvent.Mouse(0) },
                [7] = new[] { InputEvent.Key(0x1c) },
            };
            FlowPump.Run(runner, log, input, step: t => t < 9 ? 1 : 2);

            Assert.That(log, Is.EqualTo(new[]
            {
                "t0 WaitInput(Mouse, 4)",
                "t6 result 505",             // pressed at 1, released at 6, past the timeout at 4: 0x1f8 + 1
                "t6 WaitInput(Mouse, 3)",
                "t9 result 0",               // the key at 7 is not in the mask: timeout
                "t9 Frame(3)",
                "t13 Frame(3)",              // the host steps 2 ticks: 11 < 12, 13
                "t17 Done",                  // the second wait counts from 13, where the code ran: 16, seen at 17
            }));
        }

        IEnumerable<Request> Waits()
        {
            var result = new Out<int>();
            yield return Request.WaitInput(InputMask.Mouse, 4, result);
            log.Add($"t{T} result {result.Value}");
            yield return Request.WaitInput(InputMask.Mouse, 3, result);
            log.Add($"t{T} result {result.Value}");
            yield return Request.Frame(3);
            yield return Request.Frame(3);
        }

        /// <summary>A frame's wait that runs past the tick counter's wrap at 2^32 still waits its ticks: the runner comes back after one frame.</summary>
        [Test]
        public void AWaitPastTheTickCountersWrapStillWaits()
        {
            var g = new GameState();
            g.Clock.Ticks = 0xFFFFFFFF;
            int frames = 0;
            var runner = new SequenceRunner(Frames(() => frames++), g);
            Assert.That((runner.Advance(0, null).Kind, frames), Is.EqualTo((RequestKind.Frame, 1)), "the first frame waits; its deadline wrapped to 2");
            Assert.That((runner.Advance(2, null).Kind, frames), Is.EqualTo((RequestKind.Frame, 1)), "two ticks later (counter 1) it still waits");
            Assert.That((runner.Advance(1, null).Kind, frames), Is.EqualTo((RequestKind.Frame, 2)), "at counter 2 the next frame begins");
        }

        // Up to 100 frames of 3 ticks each, counted.
        static IEnumerable<Request> Frames(Action counted)
        {
            for (int k = 0; k < 100; k++)
            {
                counted();
                yield return Request.Frame(3);
            }
        }
    }
}
