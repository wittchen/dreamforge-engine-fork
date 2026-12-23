// SPDX-License-Identifier: GPL-3.0-only
// The game clock's hours (revenloft-re src/game/clock/clock.c): every 0x438 ticks of the game clock the time of day goes
// on one hour and the sky follows it, at midnight the living members heal one point, a member wearing the ring of
// regeneration heals one point every hour; every half hour the poison and disease step runs (MemberEffects), then the game's.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class GameClock
    {
        /// <summary>Game clock ticks per half hour (CLOCK_TICKS_PER_HALF_HOUR).</summary>
        public const int TicksPerHalfHour = 0x21C;
        /// <summary>The ring that heals one hit point an hour (item 0x47).</summary>
        public const int RegenerationRing = 0x47;
        /// <summary>Status below this: alive (MEMBER_DEAD).</summary>
        public const int StatusDead = 0x4000;
        /// <summary>The ring slots of a member's items (SLOT_RING0, SLOT_RING1).</summary>
        public const int SlotRing0 = 12, SlotRing1 = 13;

        /// <summary>Sets the game clock and the hour mark to <paramref name="ticks"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/clock/clock.c", "clock_set")]
        public static void Set(GameState g, int ticks)
        {
            g.Clock.GameClock = ticks;
            g.Clock.HourMark = ticks;
        }

        /// <summary>
        /// The clock's step at the end of a frame. The first call takes the marks from the game clock. For every whole hour
        /// since the hour mark the time of day goes on one hour and the sky follows (<see cref="SkyClock.HourlyUpdate"/>);
        /// at midnight every living paladin's Lay on Hands is memorised and left once and every living member below full health
        /// heals one point; then every living member wearing the ring of
        /// regeneration below full health heals one point. When more than half an hour has passed since the effect mark
        /// the poison and disease step runs with the phase (<see cref="MemberEffects.PoisonDiseaseTick"/>), which then goes
        /// on modulo 4, and the game hears of the half hour (<see cref="IStoryHooks.HalfHourPassed"/>). A sequence: the poison's damage can end the game.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/clock/clock.c", "clock_advance_time")]
        [OriginalBug("B077", "`alive || not an elf` let dead members (and empty slots) heal with the ring of regeneration",
                     "only living members heal with the ring", "src/game/clock/clock.c:68")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing are the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        [NotOriginal(NotOriginalKind.Addition, "a party slot without a member (no save read) is skipped; the original always has its four records")]
        public static IEnumerable<Request> AdvanceTime(GameState g)
        {
            var c = g.Clock;
            if (c.EffectPhase == -1)
            {
                c.EffectPhase = 0;
                c.HourMark = c.GameClock;
                c.EffectMark = c.GameClock;
            }
            if (c.GameClock - c.HourMark >= ClockState.TicksPerHour)
            {
                int elapsed = c.GameClock - c.HourMark;
                c.HourMark = c.GameClock;
                while (elapsed >= ClockState.TicksPerHour)
                {
                    c.TimeOfDay = unchecked(c.TimeOfDay + 0x10000);
                    SkyClock.HourlyUpdate(g);
                    elapsed -= ClockState.TicksPerHour;
                    if ((c.TimeOfDay & unchecked((int)0xFFFF0000)) == 0)
                    {
                        foreach (var p in g.Party)
                        {
                            if (p == null || p.Status >= StatusDead) continue;
                            if (p.ClassIds[0] == ItemRules.ClassPaladin) SpellBooks.LayOnHandsAgain(g, p);
                            if (p.HitPoints < p.MaxHitPoints) p.HitPoints++;     // and the portrait redrawn
                        }
                        EndBonuses(g);
                    }
                    foreach (var p in g.Party)
                        if (p != null && p.Status < StatusDead && g.Numbers.RegenerationRing >= 0 && WearsRing(p, g.Numbers.RegenerationRing) && p.HitPoints < p.MaxHitPoints) p.HitPoints++;
                }
            }
            if (c.GameClock - c.EffectMark > TicksPerHalfHour)
            {
                c.EffectMark = c.GameClock;
                yield return Request.Call(MemberEffects.PoisonDiseaseTick(g, c.EffectPhase));
                c.EffectPhase = (c.EffectPhase + 1) % 4;
                if (g.Story != null) yield return Request.Call(g.Story.HalfHourPassed());
            }
        }

        // At midnight the bonus a spell gave a weapon ends, on the party and on the cursor; in a container it stays (M, as the original).
        [PortedFrom("menzo-code2", "0x00014d88")]
        [NotOriginal(NotOriginalKind.Addition, "session, 22.12.2026: a weapon laid on the floor or thrown loses at once what a spell had added to it; the original keeps it on the floor until midnight")]
        internal static void EndBonuses(GameState g)
        {
            foreach (var p in g.Party)
                if (p != null && (p.Status & Character.StatusEmpty) == 0) Array.Clear(p.SlotBonus, 0, p.SlotBonus.Length);
            g.HeldBonus = 0;
        }

        /// <summary>Whether member <paramref name="c"/> wears ring <paramref name="item"/> in one of the two ring slots.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/inventory.c", "party_wears_ring")]
        public static bool WearsRing(Character c, int item) => c.Items[SlotRing0] == item || c.Items[SlotRing1] == item;
    }
}
