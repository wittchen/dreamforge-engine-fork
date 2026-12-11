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
