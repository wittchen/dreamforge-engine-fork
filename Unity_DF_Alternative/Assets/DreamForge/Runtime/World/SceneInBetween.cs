// SPDX-License-Identifier: GPL-3.0-only
// The switch "in-between frames" (settings.json, presentation.inBetweenFrames; docs/architecture.md, "Switches"): the
// original draws the view only at its scenes, so the party's place and facing jump from one to the next; with the switch
// on the camera glides between the last two. Needs no Unity, so dotnet/DreamForge.Tests checks it.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.World
{
    /// <summary>
    /// The camera's place between two scenes: from where it stood when the last scene came to that scene's place, over
    /// as long as the scene before took. A first scene, a gap longer than <see cref="LongestGap"/> (a level entered, the
    /// game held) or a move longer than <see cref="FarthestMove"/> (a teleport) is shown at once. The host runs it on the
    /// simulation's clock (<see cref="Pass"/>, <see cref="Take(int, int)"/>, <see cref="At()"/>): a scene counts from the
    /// tick it was drawn at, not from the Unity frame it reached the screen in, so the glide moves the same way in
    /// every frame. The facing glides the same way (<see cref="Turned"/>, <see cref="YawBehind()"/>), the shorter way round,
    /// but only the part the game turned: mouse look's turn shows at once. A turn sharper than <see cref="SharpestTurn"/>
    /// in one scene (a turn about, a turning field, a quarter turn in step movement) is shown at once. The figures and
    /// missiles glide the same way between the same two scenes (<see cref="TakeThings"/>, <see cref="ThingAt"/>): one new
    /// in the scene, back from being gone, or moved farther than <see cref="FarthestMove"/> stands at once.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "in-between frames: the original shows the party's place and facing only at its scenes")]
    public sealed class SceneInBetween
    {
        /// <summary>Seconds (of the simulation's clock, as the host runs it); a longer gap between two scenes is no walk.</summary>
        public const double LongestGap = 0.5;
        /// <summary>Two cells in 16.16; a longer move between two scenes is no walk.</summary>
        public const int FarthestMove = 2 << 16;

        /// <summary>
        /// Degrees; a sharper turn between two scenes is no turn. The keys and the move panel turn at most 10 degrees a
        /// scene (turn limit 0x50); turning fields and turns about turn 90 or 180 at once.
        /// </summary>
        public const double SharpestTurn = 45;

        /// <summary>The simulation's ticks a second (1193182 / 65536).</summary>
        public const double TicksPerSecond = 1193182.0 / 65536;

        double fromX, fromY, toX, toY, takenAt, span;
        bool any;
        // The game's turns as one unwrapped angle (degrees of the camera's yaw): where the glide starts and ends, the
        // turns since the last scene, and the yaw the camera was given in the frame before.
        double fromA, toA, owed, lastYaw;
        bool anyYaw;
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

        /// <summary>
        /// The camera's yaw this frame as the state gives it (<paramref name="yaw"/>, degrees) and the part of its change
        /// since the frame before that mouse look sent this frame (<paramref name="mouseYaw"/>, degrees of yaw): the rest
        /// is the game's turn, which glides from the next scene on. Called every frame, before <see cref="Take(int, int)"/>.
        /// </summary>
        public void Turned(double yaw, double mouseYaw)
        {
            if (anyYaw) owed += Shortest(yaw - lastYaw) - mouseYaw;
            lastYaw = yaw;
            anyYaw = true;
        }

        /// <summary>Degrees of yaw the camera still lags behind the game's facing now on the simulation's clock: show the yaw less this.</summary>
        public double YawBehind() => YawBehind((ticks + tickRest) / TicksPerSecond);

        /// <summary>Degrees of yaw the camera lags behind the game's facing at <paramref name="now"/> seconds.</summary>
        public double YawBehind(double now) => toA - (fromA + (toA - fromA) * Glided(now));

        /// <summary>A new scene with the party at (<paramref name="x"/>, <paramref name="y"/>) (16.16), drawn at the clock's last whole tick.</summary>
        public void Take(int x, int y) => Take(x, y, ticks / TicksPerSecond);

        /// <summary>Where the camera stands now on the simulation's clock (16.16).</summary>
        public (double X, double Y) At() => At((ticks + tickRest) / TicksPerSecond);

        /// <summary>A new scene with the party at (<paramref name="x"/>, <paramref name="y"/>) (16.16) at <paramref name="now"/> seconds.</summary>
        public void Take(int x, int y, double now)
        {
            var (atX, atY) = At(now);
            double atA = toA - YawBehind(now), a = toA + owed;
            bool jump = !any || now - takenAt > LongestGap || Math.Abs(x - toX) > FarthestMove || Math.Abs(y - toY) > FarthestMove;
            span = jump ? 0 : now - takenAt;
            fromX = jump ? x : atX;
            fromY = jump ? y : atY;
            fromA = jump || Math.Abs(owed) > SharpestTurn ? a : atA;
            toX = x;
            toY = y;
            toA = a;
            owed = 0;
            takenAt = now;
            any = true;
        }

        /// <summary>Forgets the scenes and the things in them: the next one is shown at once (a new level).</summary>
        public void Reset()
        {
            any = false;
            things.Clear();
        }

        // The figures' and missiles' glides by their caller's key: from where it was shown when the scene came, to the scene's place.
        readonly Dictionary<long, (double FromX, double FromY, int ToX, int ToY)> things = new Dictionary<long, (double, double, int, int)>();
        readonly HashSet<long> seen = new HashSet<long>();

        /// <summary>
        /// The figures and missiles of a new scene, each by a key the caller keeps for it (its kind and number) and its
        /// place (16.16), on the clock's last whole tick. Call it before <see cref="Take(int, int)"/> for the same scene:
        /// each glides on from where it is shown now. A key not in <paramref name="now"/> is forgotten.
        /// </summary>
        public void TakeThings(IReadOnlyList<(long Key, int X, int Y)> now) => TakeThings(now, ticks / TicksPerSecond);

        /// <summary><see cref="TakeThings(IReadOnlyList{ValueTuple{long, int, int}})"/> at <paramref name="time"/> seconds.</summary>
        public void TakeThings(IReadOnlyList<(long Key, int X, int Y)> now, double time)
        {
            double t = Glided(time);
            seen.Clear();
            foreach (var (key, x, y) in now)
            {
                seen.Add(key);
                double fx = x, fy = y;
                if (things.TryGetValue(key, out var was))
                {
                    double atX = was.FromX + (was.ToX - was.FromX) * t, atY = was.FromY + (was.ToY - was.FromY) * t;
                    if (Math.Abs(x - atX) <= FarthestMove && Math.Abs(y - atY) <= FarthestMove)
                    {
                        fx = atX;
                        fy = atY;
                    }
                }
                things[key] = (fx, fy, x, y);
            }
            if (things.Count != seen.Count)
                foreach (var key in new List<long>(things.Keys))
                    if (!seen.Contains(key)) things.Remove(key);
        }

        /// <summary>Where the thing with <paramref name="key"/> stands now on the simulation's clock (16.16); false for a key the last scene did not hold.</summary>
        public bool ThingAt(long key, out double x, out double y) => ThingAt(key, (ticks + tickRest) / TicksPerSecond, out x, out y);

        /// <summary><see cref="ThingAt(long, out double, out double)"/> at <paramref name="time"/> seconds.</summary>
        public bool ThingAt(long key, double time, out double x, out double y)
        {
            x = y = 0;
            if (!things.TryGetValue(key, out var g)) return false;
            double t = Glided(time);
            x = g.FromX + (g.ToX - g.FromX) * t;
            y = g.FromY + (g.ToY - g.FromY) * t;
            return true;
        }

        /// <summary>Where the camera stands at <paramref name="now"/> seconds (16.16).</summary>
        public (double X, double Y) At(double now)
        {
            double t = Glided(now);
            return (fromX + (toX - fromX) * t, fromY + (toY - fromY) * t);
        }

        // How far the glide from the last scene has come at now: 0 to 1, 1 when it stands.
        double Glided(double now) => span <= 0 ? 1 : Math.Min(1, Math.Max(0, (now - takenAt) / span));

        // An angle's change the shorter way round: -180 to 180 degrees.
        static double Shortest(double degrees) => ((degrees % 360 + 540) % 360) - 180;
    }
}
