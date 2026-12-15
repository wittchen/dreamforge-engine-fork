// SPDX-License-Identifier: GPL-3.0-only
// Mouse look without Unity: the tilt as a shift of the original's picture (Simulation.ViewShift) and when the pointer
// is locked (Simulation.MouseLookPointer). The sign of the shift on screen is checked in Unity.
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

            // The crosshair and the click take the centre of the shifted projection: with m11 = focal and m12 less the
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

        /// <summary>Esc frees the pointer; the click that locks it again must not also use, throw or walk.</summary>
        [Test]
        public void EscFreesThePointerUntilAClickThatOnlyLocksIt()
        {
            var p = new MouseLookPointer();
            Assert.That(p.Update(true, false, false, false, true), Is.True, "locked: the click acts at the centre");
            Assert.That(p.Locked, Is.True);

            p.Update(true, false, false, escPressed: true, clickPressed: false);
            Assert.That(p.Locked, Is.False, "Esc frees it");
            p.Update(true, false, false, false, false);
            Assert.That(p.Locked, Is.False, "and it stays free");

            Assert.That(p.Update(true, false, false, false, clickPressed: true), Is.False, "the click only locks");
            Assert.That(p.Locked, Is.True);
            Assert.That(p.Update(true, false, false, false, true), Is.True, "the next click acts again");
        }

        /// <summary>The release key, the menu, the sheet and the view from above free the pointer only while they last; Esc that closes the menu doesn't free it.</summary>
        [Test]
        public void ReleaseKeyAndOpenScreensFreeThePointerWhileTheyLast()
        {
            var p = new MouseLookPointer();
            p.Update(true, false, false, false, false);
            Assert.That(p.Update(true, false, releaseHeld: true, false, clickPressed: true), Is.True, "with the key held a click goes to the free pointer");
            Assert.That(p.Locked, Is.False);
            p.Update(true, false, false, false, false);
            Assert.That(p.Locked, Is.True, "letting go locks it again without a click");

            p.Update(true, otherHasMouse: true, false, false, false);
            Assert.That(p.Locked, Is.False, "menu open");
            p.Update(true, otherHasMouse: false, false, escPressed: true, false);   // Esc closed the menu this frame
            Assert.That(p.Locked, Is.True, "Esc that closed the menu leaves the pointer locked");

            p.Update(false, false, false, false, false);
            Assert.That(p.Locked, Is.False, "mouse look off");
        }
    }
}
