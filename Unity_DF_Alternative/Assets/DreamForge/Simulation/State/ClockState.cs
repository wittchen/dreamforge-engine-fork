// SPDX-License-Identifier: GPL-3.0-only
// The clock part of the game state (docs/architecture.md, "Simulation"): the raw timer ticks, the frame mark, the game
// clock with its running flag and stack, the time of day, the BIOS tick counter. revenloft-re include/c2state.h,
// src/engine/core/clock.c, src/engine/core/sys.c, src/engine/core/syssvc.c, src/game/clock/clock.c.
using System;
using DreamForge.Core;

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

        /// <summary>BIOS timer ticks in a day (0x1800B0: the BIOS counter wraps to 0 at midnight).</summary>
        public const uint BootTicksPerDay = 0x1800B0;
        /// <summary>
        /// The BIOS tick counter at <see cref="Ticks"/> 0: the ticks since midnight, 18.2 per second, of the computer's clock.
        /// The game sets it from the time of day at its start, the tests to a fixed value; <see cref="RebaseBootTicks"/> keeps
        /// the counter running on when the save sets <see cref="Ticks"/>.
        /// </summary>
        public uint BootTicksAtZero;

        /// <summary>
        /// The BIOS tick counter (clock_boot_ticks, the dword at 0040:006C): it counts with the raw timer, which runs at the
        /// same 18.2 Hz, and wraps at midnight.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/core/syssvc.c", "clock_boot_ticks")]
        [NotOriginal(NotOriginalKind.Addition, "the BIOS counter is kept as the count at raw tick 0 plus the raw ticks, as both run at 18.2 Hz; the game takes its start from the computer's time of day")]
        public uint BootTicks => (uint)(((ulong)BootTicksAtZero + Ticks) % BootTicksPerDay);

        /// <summary>Before <see cref="Ticks"/> is set to <paramref name="ticks"/>: moves <see cref="BootTicksAtZero"/> so the BIOS counter does not jump.</summary>
        public void RebaseBootTicks(uint ticks)
        {
            ulong now = BootTicks;
            BootTicksAtZero = (uint)((now + BootTicksPerDay - ticks % BootTicksPerDay) % BootTicksPerDay);
        }

        /// <summary>The BIOS counter at the time of day <paramref name="sinceMidnight"/>: 18.2 ticks a second (1 193 180 / 65 536 Hz).</summary>
        public static uint BootTicksAt(TimeSpan sinceMidnight) =>
            (uint)Math.Min(BootTicksPerDay - 1, (ulong)(sinceMidnight.Ticks / TimeSpan.TicksPerMillisecond) * 1193180UL / 65536UL / 1000UL);
    }
}
