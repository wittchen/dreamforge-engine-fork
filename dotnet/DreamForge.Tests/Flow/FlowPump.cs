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
        /// (default 1). The events of <paramref name="input"/> go with the advance that reaches their tick. Each new request
        /// is logged as "t&lt;tick&gt; &lt;request&gt;".
        /// </summary>
        public static void Run(SequenceRunner runner, List<string> log, IDictionary<int, InputEvent[]> input = null, Func<int, int> step = null)
        {
            Request last = null;
            int elapsed = 0;
            while (true)
            {
                var events = new List<InputEvent>();
                if (input != null)
                    for (int t = elapsed == 0 ? runner.Ticks : runner.Ticks + 1; t <= runner.Ticks + elapsed; t++)
                        if (input.TryGetValue(t, out var at)) events.AddRange(at);
                var request = runner.Advance(elapsed, events);
                if (!ReferenceEquals(request, last)) log.Add($"t{runner.Ticks} {request}");
                last = request;
                if (request.Kind == RequestKind.Done) return;
                if (runner.Ticks > 10000) throw new InvalidOperationException("the sequence does not end");
                elapsed = step?.Invoke(runner.Ticks) ?? 1;
            }
        }
    }
}
