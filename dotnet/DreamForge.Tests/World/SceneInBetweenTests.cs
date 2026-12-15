// SPDX-License-Identifier: GPL-3.0-only
// The switch "in-between frames": where the camera stands between two scenes (Runtime/World/SceneInBetween.cs).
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

        [Test]
        public void ANewLevelStandsAtOnce()
        {
            var b = new SceneInBetween();
            b.Take(0, 0, 0.0);
            b.Reset();
            b.Take(Cell, 0, 0.1);
            Assert.That(b.At(0.1), Is.EqualTo((1.0 * Cell, 0.0)));
        }
    }
}
