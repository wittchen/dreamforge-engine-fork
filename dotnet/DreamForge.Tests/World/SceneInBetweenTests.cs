// SPDX-License-Identifier: GPL-3.0-only
// The switch "in-between frames": where the camera stands between two scenes (Runtime/World/SceneInBetween.cs).
using DreamForge.Simulation;
using DreamForge.World;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class SceneInBetweenTests
    {
        const int Cell = 1 << 16;

        [Test]
        public void TheCameraGlidesBetweenTwoScenesAsLongAsTheSceneBeforeTook()
        {
            var b = new SceneInBetween();
            b.Take(10 * Cell, 4 * Cell, 1.0);
            Assert.That(b.At(1.05), Is.EqualTo((10.0 * Cell, 4.0 * Cell)), "the first scene stands at once");
            b.Take(11 * Cell, 4 * Cell, 1.1);
            Assert.That(b.At(1.1), Is.EqualTo((10.0 * Cell, 4.0 * Cell)), "it starts where the camera stood");
            Assert.That(b.At(1.15).X, Is.EqualTo(10.5 * Cell).Within(1), "half the time, half the way");
            Assert.That(b.At(1.3), Is.EqualTo((11.0 * Cell, 4.0 * Cell)), "after the time it stands at the scene");
        }

        [Test]
        public void AnEarlySceneStartsFromWhereTheCameraIs()
        {
            var b = new SceneInBetween();
            b.Take(0, 0, 0.0);
            b.Take(2 * Cell, 0, 0.1);
            b.Take(2 * Cell, Cell, 0.15);   // halfway through the glide to (2, 0)
            Assert.That(b.At(0.15).X, Is.EqualTo(1.0 * Cell).Within(1));
            Assert.That(b.At(0.2), Is.EqualTo((2.0 * Cell, 1.0 * Cell)), "the new glide takes the 0.05 s the scene before took");
        }

        [TestCase(3 * Cell, 0, 0.1, false)]
        [TestCase(0, -3 * Cell, 0.1, false)]
        [TestCase(Cell, 0, 0.6, false)]
        [TestCase(Cell, 0, 0.1, true)]
        public void ATeleportOrALongGapStandsAtOnce(int dx, int dy, double gap, bool glides)
        {
            var b = new SceneInBetween();
            b.Take(10 * Cell, 10 * Cell, 2.0);
            b.Take(10 * Cell + dx, 10 * Cell + dy, 2.0 + gap);
            Assert.That(b.At(2.0 + gap) == (10.0 * Cell + dx, 10.0 * Cell + dy), Is.EqualTo(!glides));
        }

        // As SimulationHost pumps: every Unity frame the ticks passed go to the clock, a scene every 2 ticks
        // (StrahdMainLoop.FrameTicks) at the party's top speed, the camera placed once a frame.
        [TestCase(30)]
        [TestCase(60)]
        public void AnEvenWalkGlidesEvenlyInEveryFrame(int framesPerSecond)
        {
            const int step = 0xAFFF;
            var b = new SceneInBetween();
            double rest = 0;
            long ticks = 0, due = 2;
            int x = 0;
            b.Take(x, 0);
            var places = new System.Collections.Generic.List<double>();
            for (int frame = 0; frame < 2 * framesPerSecond; frame++)
            {
                rest += SceneInBetween.TicksPerSecond / framesPerSecond;
                int passed = (int)rest;
                rest -= passed;
                ticks += passed;
                b.Pass(passed, rest);
                if (ticks >= due)
                {
                    due = ticks + 2;
                    x += step;
                    b.Take(x, 0);
                }
                if (frame >= framesPerSecond) places.Add(b.At().X);   // the second second: the walk is under way
            }
            double even = step * SceneInBetween.TicksPerSecond / 2 / framesPerSecond;
            for (int i = 1; i < places.Count; i++)
                Assert.That(places[i] - places[i - 1], Is.EqualTo(even).Within(even * 0.01), $"frame {i}: no standing picture, no jolt");
        }

        // As SimulationHost pumps and turns: the keys' turn, 10 degrees a scene, from 260 (over 0 in the second second, the one
        // looked at); the camera's yaw is the state's yaw less what the camera still lags behind.
        [TestCase(30)]
        [TestCase(60)]
        public void AnEvenTurnGlidesEvenlyTheShorterWayOverNorth(int framesPerSecond)
        {
            var b = new SceneInBetween();
            double rest = 0, yaw = 260;
            long ticks = 0, due = 2;
            b.Turned(yaw, 0);
            b.Take(0, 0);
            var shown = new System.Collections.Generic.List<double>();
            for (int frame = 0; frame < 2 * framesPerSecond; frame++)
            {
                rest += SceneInBetween.TicksPerSecond / framesPerSecond;
                int passed = (int)rest;
                rest -= passed;
                ticks += passed;
                b.Pass(passed, rest);
                bool scene = ticks >= due;
                if (scene)
                {
                    due = ticks + 2;
                    yaw = (yaw + 10) % 360;
                }
                b.Turned(yaw, 0);
                if (scene) b.Take(0, 0);
                if (frame >= framesPerSecond) shown.Add(yaw - b.YawBehind());
            }
            double even = 10 * SceneInBetween.TicksPerSecond / 2 / framesPerSecond;
            for (int i = 1; i < shown.Count; i++)
            {
                double turned = ((shown[i] - shown[i - 1]) % 360 + 540) % 360 - 180;
                Assert.That(turned, Is.EqualTo(even).Within(even * 0.01), $"frame {i}: no standing view, no jolt, never the long way round");
            }
        }

        [Test]
        public void MouseLookTurnsAtOnceAndASharpTurnStandsAtOnce()
        {
            var b = new SceneInBetween();
            b.Turned(0, 0);
            b.Take(0, 0, 0.0);
            b.Turned(10, 0);                 // the game turned 10 degrees
            b.Take(0, 0, 0.11);
            b.Turned(10, 0);
            Assert.That(b.YawBehind(0.11), Is.EqualTo(10).Within(1e-9), "the game's turn starts to glide");
            b.Turned(40, 30);                // mouse look turned 30 more this frame
            Assert.That(b.YawBehind(0.165), Is.EqualTo(5).Within(1e-9), "half way through the game's turn; the mouse's 30 not held back");
            b.Turned(220, 0);                // a turn about
            b.Take(0, 0, 0.22);
            Assert.That(b.YawBehind(0.22), Is.EqualTo(0).Within(1e-9), "a turn about stands at once");
        }

        [Test]
        public void ANewLevelStandsAtOnce()
        {
            var b = new SceneInBetween();
            b.Take(0, 0, 0.0);
            b.Reset();
            b.Take(Cell, 0, 0.1);
            Assert.That(b.At(0.1), Is.EqualTo((1.0 * Cell, 0.0)));
        }

        // ---- figures and missiles ----

        static (long, int, int, int)[] One(long key, int x, int y) => new[] { (key, x, y, 1) };

        static (double, double) Thing(SceneInBetween b, long key, double time)
        {
            Assert.That(b.ThingAt(key, time, out double x, out double y), Is.True);
            return (x, y);
        }

        [Test]
        public void AFigureGlidesBetweenTwoScenesOnTheCamerasClock()
        {
            var b = new SceneInBetween();
            b.TakeThings(One(7, 5 * Cell, 5 * Cell), 1.0);
            b.Take(0, 0, 1.0);
            Assert.That(Thing(b, 7, 1.05), Is.EqualTo((5.0 * Cell, 5.0 * Cell)), "a new figure stands at once");
            b.TakeThings(One(7, 6 * Cell, 5 * Cell), 1.1);
            b.Take(0, 0, 1.1);
            Assert.That(Thing(b, 7, 1.1), Is.EqualTo((5.0 * Cell, 5.0 * Cell)), "it starts where it was shown");
            Assert.That(Thing(b, 7, 1.15).Item1, Is.EqualTo(5.5 * Cell).Within(1), "half the scene's time, half the way");
            Assert.That(Thing(b, 7, 1.3), Is.EqualTo((6.0 * Cell, 5.0 * Cell)), "then it stands at the scene's place");
        }

        [Test]
        public void AJumpOrAReturnStandsAtOnce()
        {
            var b = new SceneInBetween();
            b.TakeThings(new[] { (1L, 0, 0, 1), (2L, 0, 0, 1) }, 1.0);
            b.Take(0, 0, 1.0);
            b.TakeThings(One(1, 3 * Cell, 0), 1.1);     // figure 2 is gone in this scene
            b.Take(0, 0, 1.1);
            Assert.That(Thing(b, 1, 1.12), Is.EqualTo((3.0 * Cell, 0.0)), "more than two cells: a jump");
            Assert.That(b.ThingAt(2, 1.12, out _, out _), Is.False, "a figure the scene does not hold is forgotten");
            b.TakeThings(new[] { (1L, 3 * Cell, 0, 1), (2L, Cell, 0, 1) }, 1.2);
            b.Take(0, 0, 1.2);
            Assert.That(Thing(b, 2, 1.2), Is.EqualTo((1.0 * Cell, 0.0)), "back from being gone: at once");
        }

        [Test]
        public void AFigureMovedAgainMidGlideGlidesOnFromWhereItIsShown()
        {
            var b = new SceneInBetween();
            b.TakeThings(One(1, 0, 0), 1.0);
            b.Take(0, 0, 1.0);
            b.TakeThings(One(1, 2 * Cell, 0), 1.1);
            b.Take(0, 0, 1.1);
            b.TakeThings(One(1, 2 * Cell, 2 * Cell), 1.15);   // halfway through the glide to (2, 0)
            b.Take(0, 0, 1.15);
            Assert.That(Thing(b, 1, 1.15).Item1, Is.EqualTo(1.0 * Cell).Within(1), "it starts where it is shown");
            var (x, y) = Thing(b, 1, 1.175);
            Assert.That(x, Is.EqualTo(1.5 * Cell).Within(1), "and takes the 0.05 s the scene before took");
            Assert.That(y, Is.EqualTo(1.0 * Cell).Within(1));
        }

        [Test]
        public void ALongGapStandsTheFiguresAtOnce()
        {
            var b = new SceneInBetween();
            b.TakeThings(One(1, 0, 0), 1.0);
            b.Take(0, 0, 1.0);
            b.TakeThings(One(1, Cell, 0), 2.0);
            b.Take(0, 0, 2.0);
            Assert.That(Thing(b, 1, 2.0), Is.EqualTo((1.0 * Cell, 0.0)));
        }

        [Test]
        public void AFigureWhosePlaceStaysGlidesOnAsItDid()
        {
            var b = new SceneInBetween();
            b.TakeThings(new[] { (1L, 0, 0, 1) }, 1.0);
            b.Take(0, 0, 1.0);
            b.TakeThings(new[] { (1L, Cell, 0, 2) }, 1.1);    // a step, the next in two scenes: over 0.2 s
            b.Take(0, 0, 1.1);
            b.TakeThings(new[] { (1L, Cell, 0, 1) }, 1.15);   // a scene sooner than the one before, the same place
            b.Take(0, 0, 1.15);
            Assert.That(Thing(b, 1, 1.2).Item1, Is.EqualTo(0.5 * Cell).Within(1), "the glide is not begun anew");
            Assert.That(Thing(b, 1, 1.35), Is.EqualTo((1.0 * Cell, 0.0)), "then it stands at its place");
        }

        [TestCase(0, 100, 0, 1)]
        [TestCase(1, 100, 0, 2)]
        [TestCase(0, 50, 0, 2)]
        [TestCase(1, 50, 0, 4)]
        [TestCase(1, 50, 50, 3)]
        [TestCase(21, 100, 0, 22)]
        [TestCase(0, 0, 0, 1)]
        [TestCase(2, 0, 0, 3)]        // outside 1 to 99 the figures step in every world step (WorldStep.FiguresTakeTurn)
        [TestCase(1, 150, 80, 2)]     // and no rest counts
        public void AFigureActsAgainAfterItsTimerAtItsPace(int timer, int pace, int rest, int scenes)
        {
            Assert.That(SceneInBetween.ScenesToStep(timer, pace, rest), Is.EqualTo(scenes));
        }

        // As SimulationHost pumps (a scene every 2 ticks, StrahdMainLoop.FrameTicks): in each scene's world step the pace's
        // rest grows by the pace, at 100 the figures step, and a figure whose timer is 0 walks a step and waits its type's
        // wait, else counts its timer down. Shown in every frame of the second second it glides evenly, never standing.
        [TestCase(0, 100, 60)]
        [TestCase(1, 100, 60)]
        [TestCase(0, 50, 60)]
        [TestCase(1, 50, 60)]
        [TestCase(1, 50, 30)]
        public void AFigureGlidesUntilItsNextStepWithoutStanding(int wait, int pace, int framesPerSecond)
        {
            const int step = Cell / 2;
            var b = new SceneInBetween();
            double rest = 0;
            long ticks = 0, due = 2;
            int x = 0, timer = wait, paceRest = 0;
            b.TakeThings(new[] { (1L, x, 0, 1) });
            b.Take(0, 0);
            var places = new System.Collections.Generic.List<double>();
            for (int frame = 0; frame < 2 * framesPerSecond; frame++)
            {
                rest += SceneInBetween.TicksPerSecond / framesPerSecond;
                int passed = (int)rest;
                rest -= passed;
                ticks += passed;
                b.Pass(passed, rest);
                if (ticks >= due)
                {
                    due = ticks + 2;
                    paceRest += pace;
                    if (paceRest >= 100)
                    {
                        paceRest -= 100;
                        if (timer != 0) timer--;
                        else
                        {
                            x += step;
                            timer = wait;
                        }
                    }
                    b.TakeThings(new[] { (1L, x, 0, SceneInBetween.ScenesToStep(timer, pace, paceRest)) });
                    b.Take(0, 0);
                }
                if (frame >= framesPerSecond)
                {
                    Assert.That(b.ThingAt(1, out double at, out _), Is.True);
                    places.Add(at);
                }
            }
            double scenesPerStep = (wait + 1) * 100.0 / pace;
            double even = step / (scenesPerStep * 2) * SceneInBetween.TicksPerSecond / framesPerSecond;
            for (int i = 1; i < places.Count; i++)
                Assert.That(places[i] - places[i - 1], Is.EqualTo(even).Within(even * 0.01), $"frame {i}: no standing figure, no jolt");
        }

        /// <summary>A figure that walks freely acts in the first scene after the tick it waits for (scenes every 2 ticks), whatever its timer.</summary>
        [TestCase(0, 1)] [TestCase(1, 1)] [TestCase(2, 2)] [TestCase(7, 4)] [TestCase(8, 5)] [TestCase(-3, 1)]
        public void AFreelyWalkingFigureGlidesUntilTheTickItWaitsFor(int wait, int scenes)
        {
            var g = new GameState { FrameTicks = 2 };
            g.Clock.Ticks = 100;
            var figure = new PlacedObject { Timer = 30, Walk = new FigureWalkState { ActsAt = (uint)(100 + wait) } };
            Assert.That(SceneInBetween.ScenesToStep(g, figure), Is.EqualTo(scenes));
        }
    }
}
