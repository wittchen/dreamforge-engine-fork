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

        // One frame with mouse look on: the switch key held, another key with it, Esc and a click.
        static bool Frame(MouseLookPointer p, bool key = false, bool other = false, bool esc = false, bool click = false, bool screen = false) => p.Update(true, screen, key, other, esc, click);

        /// <summary>Esc frees the pointer; the click that locks it again must not also use, throw or walk.</summary>
        [Test]
        public void EscFreesThePointerUntilAClickThatOnlyLocksIt()
        {
            var p = new MouseLookPointer();
            Assert.That((Frame(p, click: true), p.Locked), Is.EqualTo((true, true)), "locked: the click acts at the centre");
            Frame(p, esc: true);
            Assert.That(p.Locked, Is.False, "Esc frees it");
            Frame(p);
            Assert.That(p.Locked, Is.False, "and it stays free");
            Assert.That((Frame(p, click: true), p.Locked), Is.EqualTo((false, true)), "the click only locks");
            Assert.That(Frame(p, click: true), Is.True, "the next click acts again");
        }

        /// <summary>The switch key frees the pointer until it is pressed again: clicks meanwhile go to the free pointer; it also locks what Esc freed.</summary>
        [Test]
        public void TheSwitchKeyFreesThePointerUntilItIsPressedAgain()
        {
            var p = new MouseLookPointer();
            Frame(p);
            Frame(p, key: true);
            Frame(p, key: true);
            Assert.That(p.Locked, Is.False, "once down is one switch");
            Frame(p);
            Assert.That((Frame(p, click: true), p.Locked), Is.EqualTo((true, false)), "a click acts at the free pointer and leaves it free");
            Frame(p, esc: true);
            Assert.That((Frame(p, click: true), p.Locked), Is.EqualTo((true, false)), "Esc changes nothing on a free pointer");
            Frame(p, key: true);
            Assert.That(p.Locked, Is.True, "pressed again");
            Frame(p);
            Frame(p, esc: true);
            Frame(p, key: true);
            Assert.That(p.Locked, Is.True, "after Esc");
        }

        /// <summary>The switch key as part of a shortcut (Alt+Tab, Alt+Q), by the other key or by the window that loses the keyboard, leaves the pointer as it was.</summary>
        [Test]
        public void AShortcutWithTheSwitchKeyChangesNothing([Values] bool wasFree, [Values] bool byFocus)
        {
            var p = new MouseLookPointer();
            Frame(p);
            if (wasFree)
            {
                Frame(p, key: true);
                Frame(p);
            }
            Frame(p, key: true);
            if (byFocus) p.FocusLost();
            else Frame(p, key: true, other: true);
            Frame(p, key: !byFocus);
            Frame(p);
            Assert.That(p.Locked, Is.EqualTo(!wasFree));
        }

        /// <summary>The menu, the sheet, a question and the view from above free the pointer only while they last; Esc that closes the menu doesn't free it, and the switch key does nothing there.</summary>
        [Test]
        public void OpenScreensFreeThePointerWhileTheyLast()
        {
            var p = new MouseLookPointer();
            Frame(p);
            Assert.That((Frame(p, click: true, screen: true), p.Locked), Is.EqualTo((true, false)), "the click answers");
            Frame(p, key: true, screen: true);
            Frame(p, esc: true);   // Esc closed the menu this frame
            Assert.That(p.Locked, Is.True, "locked again");
            p.Update(false, false, false, false, false, false);
            Assert.That(p.Locked, Is.False, "mouse look off");
        }

        /// <summary>The crosshair looks at the nearest places first, all round and no further than its reach.</summary>
        [Test]
        public void TheCrosshairLooksAtTheNearestPlacesFirst()
        {
            var far = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(CrosshairReach.Offsets, o => o.X * o.X + o.Y * o.Y));
            Assert.That(far, Is.Ordered);
            Assert.That((far[0], far[far.Length - 1], far.Length), Is.EqualTo((1, CrosshairReach.Radius * CrosshairReach.Radius, 196)));
        }
    }
}
