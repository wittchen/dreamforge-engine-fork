// SPDX-License-Identifier: GPL-3.0-only
// The switch "in-between frames" (settings.json, presentation.inBetweenFrames; docs/architecture.md, "Switches"): the
// original draws the view only at its scenes, so the party's place and facing jump from one to the next; with the switch
// on the camera glides between the last two. Needs no Unity, so dotnet/DreamForge.Tests checks it.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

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
    /// missiles glide on the same clock (<see cref="TakeThings"/>, <see cref="ThingAt"/>): a missile over the span the
    /// scene before took, a figure over as many such spans as scenes pass until its next step (<see cref="ScenesToStep(int, int, int)"/>),
    /// so it walks without standing between its steps; a later scene with the same place lets the glide run on. One new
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

        /// <summary>
        /// The scenes until figure <paramref name="figure"/> of <paramref name="g"/> acts again, the scene just drawn not
        /// counted: its timer and the figures' pace (<see cref="ScenesToStep(int, int, int)"/>), or for a figure that walks
        /// freely (M) the first scene, one every <see cref="GameState.FrameTicks"/>, after the tick it waits for. At least 1.
        /// </summary>
        public static int ScenesToStep(GameState g, PlacedObject figure)
        {
            if (figure.Walk == null) return ScenesToStep(figure.Timer, g.FigurePaceNow, g.FigurePaceRest);
            long wait = (long)figure.Walk.ActsAt - g.Clock.Ticks;
            return wait < 0 ? 1 : (int)(wait / Math.Max(1, g.FrameTicks)) + 1;
        }

        /// <summary>
        /// The scenes (world steps) until a figure with <paramref name="timer"/> acts again, the scene just drawn not
        /// counted: it acts on its (<paramref name="timer"/> + 1)th figure step, and the figures step in a world step
        /// whenever the pace's rest (<paramref name="paceRest"/>, after this scene) has grown by <paramref name="pace"/>
        /// per world step to 100 (WorldStep.FiguresTakeTurn); a pace outside 1 to 99 is the original's, a figure step in every
        /// world step and no rest counted. At least 1.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "in-between frames: a figure glides over the scenes until its next step, the original shows it only at its scenes")]
        public static int ScenesToStep(int timer, int pace, int paceRest)
        {
            if (pace <= 0 || pace >= 100) return (int)Math.Max(1L, Math.Max(0L, timer) + 1);
            long owed = (Math.Max(0L, timer) + 1) * 100 - paceRest;
            return (int)Math.Max(1, (owed + pace - 1) / pace);
        }

        // The figures' and missiles' glides by their caller's key: from where it was shown when its place changed, to its
        // place, from Start over Span seconds.
        readonly Dictionary<long, (double FromX, double FromY, int ToX, int ToY, double Start, double Span)> things =
            new Dictionary<long, (double, double, int, int, double, double)>();
        readonly HashSet<long> seen = new HashSet<long>();

        /// <summary>
        /// The figures and missiles of a new scene, each by a key the caller keeps for it (its kind and number), its place
        /// (16.16) and the scenes its glide there takes (<see cref="ScenesToStep(int, int, int)"/> for a figure, 1 for a
        /// missile), on the clock's last whole tick. Call it before <see cref="Take(int, int)"/> for the same scene: one
        /// whose place changed glides on from where it is shown now, over that many spans of the scene before; one whose
        /// place stayed glides on as it did. A key not in <paramref name="now"/> is forgotten.
        /// </summary>
        public void TakeThings(IReadOnlyList<(long Key, int X, int Y, int Scenes)> now) => TakeThings(now, ticks / TicksPerSecond);

        /// <summary><see cref="TakeThings(IReadOnlyList{ValueTuple{long, int, int, int}})"/> at <paramref name="time"/> seconds.</summary>
        public void TakeThings(IReadOnlyList<(long Key, int X, int Y, int Scenes)> now, double time)
        {
            // the span of the scene before, as the camera takes it (Take): none for a first scene or after a long gap
            double scene = any && time - takenAt <= LongestGap ? time - takenAt : 0;
            seen.Clear();
            foreach (var (key, x, y, scenes) in now)
            {
                seen.Add(key);
                if (things.TryGetValue(key, out var was))
                {
                    if (was.ToX == x && was.ToY == y) continue;   // the same place: the glide runs on
                    var (atX, atY) = Along(was, time);
                    if (Math.Abs(x - atX) <= FarthestMove && Math.Abs(y - atY) <= FarthestMove)
                    {
                        things[key] = (atX, atY, x, y, time, scene * Math.Max(1, scenes));
                        continue;
                    }
                }
                things[key] = (x, y, x, y, time, 0);
            }
            if (things.Count != seen.Count)
                foreach (var key in new List<long>(things.Keys))
                    if (!seen.Contains(key)) things.Remove(key);
        }

        static (double X, double Y) Along((double FromX, double FromY, int ToX, int ToY, double Start, double Span) g, double time)
        {
            double t = g.Span <= 0 ? 1 : Math.Min(1, Math.Max(0, (time - g.Start) / g.Span));
            return (g.FromX + (g.ToX - g.FromX) * t, g.FromY + (g.ToY - g.FromY) * t);
        }

        /// <summary>Where the thing with <paramref name="key"/> stands now on the simulation's clock (16.16); false for a key the last scene did not hold.</summary>
        public bool ThingAt(long key, out double x, out double y) => ThingAt(key, (ticks + tickRest) / TicksPerSecond, out x, out y);

        /// <summary><see cref="ThingAt(long, out double, out double)"/> at <paramref name="time"/> seconds.</summary>
        public bool ThingAt(long key, double time, out double x, out double y)
        {
            x = y = 0;
            if (!things.TryGetValue(key, out var g)) return false;
            (x, y) = Along(g, time);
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
