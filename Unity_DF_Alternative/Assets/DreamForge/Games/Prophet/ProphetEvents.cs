// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's remarks: what anyone of the party says to what happens, most of it once. The lines are the game's own
// strings; here stand only their numbers. The addresses are the original program's (prophet-code2).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetEvents
    {
        /// <summary>The first line of the remarks in the game's strings, and the first quest flag of what is said once.</summary>
        public const int Lines = ProphetInventoryLayout.PlayText + 0x80, SaidFlags = 0x96;
        /// <summary>The number of a remark that may come again.</summary>
        internal const int Again = -1;

        /// <summary>Unless it has been said (flag <see cref="SaidFlags"/> + <paramref name="once"/>) anyone says line <paramref name="line"/> of the remarks; then it counts as said, also when nobody could speak.</summary>
        [PortedFrom("prophet-code2", "0x00039338")]
        internal static IEnumerable<Request> Remark(GameState g, int once, int line)
        {
            if (once == Again || g.TestQuestFlag(SaidFlags + once) == 0) yield return Request.Call(Anyone(g, Lines + line));
            if (once != Again) g.SetQuestFlag(SaidFlags + once);
        }

        /// <summary>Anyone who can says string <paramref name="text"/>; nobody can: nothing is said.</summary>
        [PortedFrom("prophet-code2", "0x00038f34, 0x000385c0")]
        internal static IEnumerable<Request> Anyone(GameState g, int text)
        {
            int speaker = PartySay.RandomSpeaker(g);
            if (speaker != -1) yield return Request.Call(PartySay.Say(g, speaker, text));
        }

        /// <summary>Runs the event that waits, if any. The remark of an event has its number.</summary>
        [PortedFrom("prophet-code2", "0x000395d4")]
        public static IEnumerable<Request> Dispatch(GameState g)
        {
            // Two lines come by turns: which one was the last.
            const int first = 0x42, second = 0x43, firstSaid = SaidFlags + 0x14, secondSaid = SaidFlags + 0x15, asks = 0x5e, answer = 0x61;
            int e = g.PendingStoryEvent;
            g.PendingStoryEvent = 0;
            switch (e)
            {
                case 1: case 2: case 3: case 5: return Remark(g, e + 1, e);
                case 4: case 6: case 0xa: case 0xc: case 0x3f: case 0x48: case 0x56: case 0x5f:
                case 0x63: case 0x64: case 0x65: case 0x68: case 0x69: case 0x6a: return Remark(g, Again, e);
                case first: case second:
                    bool turns = e == second || g.TestQuestFlag(firstSaid) != 0;
                    g.ClearQuestFlag(turns ? firstSaid : secondSaid);
                    return Remark(g, turns ? 0x15 : 0x14, turns ? second : first);
                case asks when PartyInventory.HasItem(g, answer):
                    g.SetQuestFlag(SaidFlags + asks - OnceOffset);
                    return Array.Empty<Request>();
                case 0x40: case 0x41: case 0x44: case 0x45: case 0x46: case 0x47:
                case 0x49: case 0x4a: case 0x4b: case 0x4c: case 0x4d: case 0x4e: case 0x4f: case 0x50: case 0x51: case 0x52: case 0x53: case 0x54: case 0x55:
                case asks: case 0x61: case 0x62: case 0x66: case 0x67: return Remark(g, e - OnceOffset, e);
                default: return Array.Empty<Request>();
            }
        }

        const int OnceOffset = 0x2e;
    }
}
