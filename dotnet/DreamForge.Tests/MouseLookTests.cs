// SPDX-License-Identifier: GPL-3.0-only
// Mouse look without Unity: the tilt as a shift of the original's picture (Simulation.ViewShift) and when the pointer
// looks around (Simulation.MouseLookPointer). The sign of the shift on screen is checked in Unity.
using System;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class MouseLookTests
    {
        /// <summary>
        /// The tilt brings the direction at that angle to the centre (the original's row 128 + shift), and it stops
        /// where the centre would leave the original's window. Focal lengths: S from SINTAB (47.4 degrees down) and the
        /// 82 degrees observed in M.
        /// </summary>
        [TestCase(47.4)]
        [TestCase(82.0)]
        public void ShiftShowsTheTiltedDirectionAndStaysInTheWindow(double verticalDegrees)
        {
            double focal = 1 / Math.Tan(verticalDegrees / 2 * Math.PI / 180);
            // a point the unshifted view shows 64 rows below the centre (row 192) comes to the centre
            double towardsRow192 = Math.Atan(64.0 / 128 / focal) * 180 / Math.PI;
            Assert.That(ViewShift.Rows(towardsRow192, focal), Is.EqualTo(64).Within(1e-9));
            Assert.That(ViewShift.Rows(-towardsRow192, focal), Is.EqualTo(-64).Within(1e-9), "looking up shifts the other way");

            // A look takes the centre of the shifted projection: with m11 = focal and m12 less the
            // offset, the ray through NDC (0, 0) points the tilt down (Unity: NDC y = m11 * y / -z - m12).
            foreach (double pitch in new[] { -20.0, -5.0, 5.0, towardsRow192 })
            {
                double offset = ViewShift.MatrixOffset(ViewShift.Rows(pitch, focal));
                Assert.That(Math.Atan(offset / focal) * 180 / Math.PI, Is.EqualTo(pitch).Within(1e-9), $"the centre looks {pitch} degrees down");
            }

            double max = ViewShift.MaxPitchDegrees(focal);
            Assert.That(max, Is.LessThan(verticalDegrees / 2), "never further than the original's half view");
            Assert.That(ViewShift.Rows(max, focal), Is.EqualTo(ViewShift.MaxRows).Within(1e-9));
            Assert.That(ViewShift.ClampPitch(89, focal), Is.EqualTo(max));
            Assert.That(ViewShift.Rows(-89, focal), Is.EqualTo(-ViewShift.MaxRows));
        }

        // One frame of 1/60 s with the right button down (or not) over the view.
        static bool Frame(MouseLookPointer p, bool pressed, bool held, double moved = 0, bool canLook = true) => p.Update(canLook, pressed, held, moved, 1 / 60.0);

        /// <summary>Held, the right button looks around at once; only a short press without a move is a click, and it comes when the button is let go.</summary>
        [TestCase(6, 0.0, true)]
        [TestCase(6, 3.0, false)]     // 18 pixels: a quick turn
        [TestCase(40, 0.0, false)]    // two thirds of a second: held to look
        public void OnlyAShortPressWithoutAMoveIsAClick(int frames, double movedPerFrame, bool click)
        {
            var p = new MouseLookPointer();
            Assert.That((Frame(p, true, true), p.Looking), Is.EqualTo((false, true)), "it looks at once");
            for (int i = 1; i < frames; i++) Assert.That(Frame(p, false, true, movedPerFrame), Is.False, "no click while held");
            Assert.That((Frame(p, false, false), p.Looking, p.HasButton), Is.EqualTo((click, false, false)));
            Assert.That(Frame(p, false, false), Is.False, "one click");
        }

        [Test]
        public void ATapWithinOneFrameIsAClick() => Assert.That(Frame(new MouseLookPointer(), true, false), Is.True);

        /// <summary>A screen that opens or a window that loses the keyboard ends the look; its press stays with mouse look until it is let go and is no click, so nothing held is thrown.</summary>
        [Test]
        public void ALookCutShortIsNoClick([Values] bool byFocus)
        {
            var p = new MouseLookPointer();
            Frame(p, true, true);
            if (byFocus) p.FocusLost();
            else Frame(p, false, true, canLook: false);
            Assert.That((p.Looking, p.HasButton), Is.EqualTo((false, true)));
            Assert.That((Frame(p, false, false), p.HasButton), Is.EqualTo((false, false)));
        }

        /// <summary>A press that begins off the view (a hand, a portrait) or on a page of the game is the game's from the start.</summary>
        [Test]
        public void APressElsewhereIsTheGames()
        {
            var p = new MouseLookPointer();
            Frame(p, true, true, canLook: false);
            Assert.That((p.Looking, p.HasButton), Is.EqualTo((false, false)));
            Assert.That((Frame(p, false, true), p.Looking), Is.EqualTo((false, false)), "moved over the view it stays so");
        }

        /// <summary>The pointer looks at the nearest places first, all round and no further than its reach.</summary>
        [Test]
        public void ANearMissTakesTheNearestPlaceFirst()
        {
            var far = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(ClickReach.Offsets, o => o.X * o.X + o.Y * o.Y));
            Assert.That(far, Is.Ordered);
            Assert.That((far[0], far[far.Length - 1], far.Length), Is.EqualTo((1, ClickReach.Radius * ClickReach.Radius, 196)));
        }
    }
}
