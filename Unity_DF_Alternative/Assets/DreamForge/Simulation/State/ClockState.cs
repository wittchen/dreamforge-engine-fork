// SPDX-License-Identifier: GPL-3.0-only
// The clock part of the game state (docs/architecture.md, "Simulation"): the raw timer ticks, the frame mark, the game
// clock with its running flag and stack, the time of day. revenloft-re include/c2state.h, src/engine/core/clock.c,
// src/engine/core/sys.c, src/game/clock/clock.c.
namespace DreamForge.Simulation
{
    public sealed class ClockState
    {
        /// <summary>Entries of the running-flag stack (g_clock_state_stack).</summary>
        public const int StackSize = 14;
        /// <summary>Game clock ticks per game hour.</summary>
        public const int TicksPerHour = 0x438;

        /// <summary>The raw timer tick count, 18.2 per second (clock_ticks); set from the save (clock_ticks_set).</summary>
        public uint Ticks;
        /// <summary>The tick of the last clock_frame_mark, 0 for none (g_frame_mark_tick).</summary>
        public uint FrameMark;
        /// <summary>The game clock: the ticks it has run (g_game_clock).</summary>
        public int GameClock;
        /// <summary>Non-zero while the game clock counts (g_clock_running).</summary>
        public int Running = 1;
        /// <summary>The running flags saved by clock_state_push, as bytes, and how many there are.</summary>
        public readonly byte[] Stack = new byte[StackSize];
        public int Depth;
        /// <summary>Time of day in 16.16 hours (gvr->time_of_day).</summary>
        public int TimeOfDay;
        /// <summary>The game clock at the last hour and effect step of clock_advance_time (g_clock_hour_mark, g_clock_effect_mark).</summary>
        public int HourMark, EffectMark;
        /// <summary>The poison and disease step's phase 0..3, -1 before the first clock step (g_effect_tick_phase).</summary>
        public int EffectPhase = -1;
    }
}
