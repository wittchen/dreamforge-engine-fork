// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the desert, one level of 256 x 256 cells in sixteen regions, and its deadly edge. The addresses are the
// original program's (prophet-code2).
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetDesert
    {
        public const int Level = 0x29;
        /// <summary>The edge's sound, counted from the world's, and the ticks between two harms there.</summary>
        const int EdgeSound = 0x5e, EdgeTicks = 0x5a;
        const int EdgeOffFlag = 0x2a;
        /// <summary>The effect that harm ends, as it wakes a sleeper.</summary>
        const int SleepEffect = 0x23;

        /// <summary>
        /// Whether there is only one row of walls where the party stands. In the desert the program names four regions; two
        /// more have one row, and over those the party can rise.
        /// </summary>
        [PortedFrom("prophet-code2", "0x000342b0, 0x0003b178")]
        public static bool OneRow(GameState g)
        {
            if (g.Level != Level) return g.Here.Data.Header.TwoRowsFlag != 0;
            int region = g.Here.Data.RegionAt(g.PartyX >> 16, g.PartyY >> 16);
            return region == 4 || region == 6 || region == 9 || region == 12;
        }

        /// <summary>
        /// The desert's edge, for every cell the party enters and every level it comes to: first only another sky, then a
        /// tenth of the hit points again and again, at last death. The west has none.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0004ea7c")]
        [OriginalBug("DF-E341", "arriving in the edge harmed twice, once for entering the level and once for the cell", "once (session, 22 December 2026)", "0x00034304")]
        [NotOriginal(NotOriginalKind.Placeholder, "what the party says there comes with the story")]
        public static IEnumerable<Request> Edge(GameState g, ProphetHooks hooks)
        {
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            if (!StandIn(g, hooks) || !hooks.EdgeHarms) yield break;
            yield return Request.Call(Harm(g, hooks));
            if (row > 5 && row < 0xfa && col < 0xfa) yield break;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i];
                if (c != null && c.Status < CombatRules.StatusDead) yield return Request.Call(CombatFlow.DamageMember(g, i, c.HitPoints + 100));
            }
        }

        /// <summary>Whether the party's place is in the edge, and marks it, without the harm; a switched off edge leaves the marks as they are.</summary>
        internal static bool StandIn(GameState g, ProphetHooks hooks)
        {
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            if (g.Level != Level || row > 0x12 && row < 0xed && col < 0xed)
            {
                hooks.OnEdge = hooks.EdgeHarms = false;
                return false;
            }
            if (g.TestQuestFlag(EdgeOffFlag) != 0) return false;
            hooks.OnEdge = true;
            hooks.EdgeHarms = row <= 0xf || row >= 0xf0 || col >= 0xf0;
            return true;
        }

        /// <summary>The harm goes on while the party stays. For the main loop, at the end of the frame.</summary>
        [PortedFrom("prophet-code2", "0x0003c534")]
        public static IEnumerable<Request> Stay(GameState g, ProphetHooks hooks)
        {
            if (hooks.EdgeHarms && g.Clock.GameClock - hooks.EdgeMark > EdgeTicks) yield return Request.Call(Harm(g, hooks));
        }

        [PortedFrom("prophet-code2", "0x0003a514")]
        static IEnumerable<Request> Harm(GameState g, ProphetHooks hooks)
        {
            hooks.EdgeMark = g.Clock.GameClock;
            SoundQueue.Queue(g, g.WorldSoundBase + EdgeSound, SoundQueue.FullVolume, 1, 2);
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i];
                if (c == null || c.Status >= CombatRules.StatusDead) continue;
                c.Effects2 &= ~(1 << SleepEffect - Formats.Character.FirstWordEffects);
                yield return Request.Call(CombatFlow.DamageMember(g, i, c.MaxHitPoints / 10));
            }
        }
    }
}
