// SPDX-License-Identifier: GPL-3.0-only
// The switch "in-between frames" (settings.json, presentation.inBetweenFrames; docs/architecture.md, "Switches"): the
// original draws the view only at its scenes, so the party's place jumps from one to the next; with the switch on the
// camera glides between the last two. Needs no Unity, so dotnet/DreamForge.Tests checks it.
using System;
using DreamForge.Core;

namespace DreamForge.World
{
    /// <summary>
    /// The camera's place between two scenes: from where it stood when the last scene came to that scene's place, over
    /// as long as the scene before took. A first scene, a gap longer than <see cref="LongestGap"/> (a level entered, the
    /// game held) or a move longer than <see cref="FarthestMove"/> (a teleport) is shown at once. The host runs it on the
    /// simulation's clock (<see cref="Pass"/>, <see cref="Take(int, int)"/>, <see cref="At()"/>): a scene counts from the
    /// tick it was drawn at, not from the Unity frame it reached the screen in, so the glide moves the same way in
    /// every frame.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "in-between frames: the original shows the party's place only at its scenes")]
    public sealed class SceneInBetween
    {
        /// <summary>Seconds (of the simulation's clock, as the host runs it); a longer gap between two scenes is no walk.</summary>
        public const double LongestGap = 0.5;
        /// <summary>Two cells in 16.16; a longer move between two scenes is no walk.</summary>
        public const int FarthestMove = 2 << 16;

        /// <summary>The simulation's ticks a second (1193182 / 65536).</summary>
        public const double TicksPerSecond = 1193182.0 / 65536;

        double fromX, fromY, toX, toY, takenAt, span;
        bool any;
        long ticks;
        double tickRest;

        /// <summary>
        /// The simulation's clock moved on by <paramref name="passed"/> whole ticks this frame; <paramref name="rest"/> is
        /// the part of the next tick that has passed already (SimulationHost's tickRest).
        /// </summary>
        public void Pass(int passed, double rest)
        {
            ticks += passed;
            tickRest = rest;
        }

        /// <summary>A new scene with the party at (<paramref name="x"/>, <paramref name="y"/>) (16.16), drawn at the clock's last whole tick.</summary>
        public void Take(int x, int y) => Take(x, y, ticks / TicksPerSecond);

        /// <summary>Where the camera stands now on the simulation's clock (16.16).</summary>
        public (double X, double Y) At() => At((ticks + tickRest) / TicksPerSecond);

        /// <summary>A new scene with the party at (<paramref name="x"/>, <paramref name="y"/>) (16.16) at <paramref name="now"/> seconds.</summary>
        public void Take(int x, int y, double now)
        {
            var (atX, atY) = At(now);
            bool jump = !any || now - takenAt > LongestGap || Math.Abs(x - toX) > FarthestMove || Math.Abs(y - toY) > FarthestMove;
            span = jump ? 0 : now - takenAt;
            fromX = jump ? x : atX;
            fromY = jump ? y : atY;
            toX = x;
            toY = y;
            takenAt = now;
            any = true;
        }

        /// <summary>Forgets the scenes: the next one is shown at once (a new level).</summary>
        public void Reset() => any = false;

        /// <summary>Where the camera stands at <paramref name="now"/> seconds (16.16).</summary>
        public (double X, double Y) At(double now)
        {
            if (span <= 0) return (toX, toY);
            double t = Math.Min(1, Math.Max(0, (now - takenAt) / span));
            return (fromX + (toX - fromX) * t, fromY + (toY - fromY) * t);
        }
    }
}
