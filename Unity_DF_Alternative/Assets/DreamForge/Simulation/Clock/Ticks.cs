// SPDX-License-Identifier: GPL-3.0-only
// The raw timer: one tick 18.2 times a second runs the tick hook (a deferred right click falls due, the game clock
// counts while it runs); the frame mark the main loop waits from; the stack of the clock's running flag.
// revenloft-re src/engine/core/clock.c, src/engine/core/sys.c.
using System;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class Ticks
    {
        const int MostAtOnce = 18;

        /// <summary>
        /// How many of the <paramref name="passed"/> ticks the host passes on with one picture: at most a second's, after a long
        /// pause (editor halted, window in the background). In step movement one frame of the main loop, as a key counts as held
        /// for all of them: after a picture that took long a tap walked or turned two or three times. A whole screen (a film, the
        /// inventory) moves no party and goes on with its sound.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the original's clock runs on through such pauses, but its loop never makes up for them")]
        public static int AtOnce(GameState g, int passed) =>
            Math.Min(passed, g.StepMovement && !g.Screen.FullOpen ? Math.Max(1, g.FrameTicks) : MostAtOnce);

        /// <summary>One raw tick: the counter goes up and the tick hook runs, as the timer interrupt does.</summary>
        public static void Tick(GameState g)
        {
            g.Clock.Ticks++;
            TickHook(g);
        }

        /// <summary>A deferred right click whose deadline has passed goes into the ring as a right click; the game clock counts while it runs.</summary>
        [PortedFrom("revenloft-re", "src/engine/core/clock.c", "clock_tick_hook")]
        public static void TickHook(GameState g)
        {
            var s = g.Input;
            if (s.ClickDeferPending && g.Clock.Ticks > s.ClickDeferDeadline)
            {
                Mouse.ClickPush(g, s.ClickDeferRow, s.ClickDeferCol, Mouse.ButtonRight);
                s.ClickDeferPending = false;
            }
            if (g.Clock.Running != 0) g.Clock.GameClock = unchecked(g.Clock.GameClock + 1);
        }

        /// <summary>Saves the running flag (as a byte) and sets it to <paramref name="running"/>; ignored when the stack is full.</summary>
        [PortedFrom("revenloft-re", "src/engine/core/clock.c", "clock_state_push")]
        public static void Push(GameState g, int running)
        {
            var c = g.Clock;
            if (c.Depth >= ClockState.StackSize) return;
            c.Stack[c.Depth++] = (byte)c.Running;
            c.Running = running;
        }

        /// <summary>Restores the running flag saved by the last push (nothing when the stack is empty).</summary>
        [PortedFrom("revenloft-re", "src/engine/core/clock.c", "clock_state_pop")]
        public static void Pop(GameState g)
        {
            var c = g.Clock;
            if (c.Depth != 0) c.Running = c.Stack[--c.Depth];
        }

        /// <summary>Marks the start of a frame: the main loop's wait counts from here.</summary>
        [PortedFrom("revenloft-re", "src/engine/core/sys.c", "clock_frame_mark")]
        public static void FrameMark(GameState g) => g.Clock.FrameMark = g.Clock.Ticks;

        /// <summary>
        /// The tick a wait of <paramref name="ticks"/> ends at: from the frame mark when there is one, else from now; the
        /// mark is cleared (the original clears it when the wait ends; nothing sets it meanwhile).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/core/sys.c", "clock_wait_ticks")]
        public static uint WaitDeadline(GameState g, int ticks)
        {
            var c = g.Clock;
            uint deadline = c.FrameMark != 0 ? c.FrameMark + (uint)ticks : (uint)ticks + c.Ticks;
            c.FrameMark = 0;
            return deadline;
        }
    }
}
