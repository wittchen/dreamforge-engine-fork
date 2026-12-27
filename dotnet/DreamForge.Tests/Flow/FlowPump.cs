using System;
using System.Collections.Generic;
using DreamForge.Simulation;

namespace DreamForge.Tests.Flow
{
    /// <summary>The host side in tests: a virtual clock and scripted input driving a <see cref="SequenceRunner"/>.</summary>
    static class FlowPump
    {
        /// <summary>
        /// Advances <paramref name="runner"/> until it is done, first by 0 ticks, then by <paramref name="step"/>(tick) ticks
        /// (default 1). The events of <paramref name="input"/> go with the one tick that reaches theirs, whatever the step. Each
        /// new request is logged as "t&lt;tick&gt; &lt;request&gt;".
        /// </summary>
        public static void Run(SequenceRunner runner, List<string> log, IDictionary<int, InputEvent[]> input = null, Func<int, int> step = null)
        {
            Request last = null;
            bool Done(int elapsed, IReadOnlyList<InputEvent> events)
            {
                var request = runner.Advance(elapsed, events);
                if (!ReferenceEquals(request, last)) log.Add($"t{runner.Ticks} {request}");
                last = request;
                return request.Kind == RequestKind.Done;
            }
            InputEvent[] At(int tick) => input != null && input.TryGetValue(tick, out var events) ? events : null;

            if (Done(0, At(runner.Ticks))) return;
            while (true)
            {
                int end = runner.Ticks + (step?.Invoke(runner.Ticks) ?? 1);
                for (int t = runner.Ticks + 1; t <= end; t++)
                {
                    var events = At(t);
                    if (events == null) continue;
                    if (t - 1 > runner.Ticks && Done(t - 1 - runner.Ticks, null)) return;
                    if (Done(1, events)) return;
                }
                if (end > runner.Ticks && Done(end - runner.Ticks, null)) return;
                if (runner.Ticks > 10000) throw new InvalidOperationException("the sequence does not end");
            }
        }
    }
}
