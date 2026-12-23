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
    }
}
