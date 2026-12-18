// SPDX-License-Identifier: GPL-3.0-only
// One Unity frame's keys and pointer as raw events (Runtime/World/SimulationKeys.cs, SimulationFrameInput), the cases
// besides a plain tap: a held key or button let go and pressed again within the frame, a held button let go and tapped,
// a tap of one button while the other is held, a held key let go and tapped, two Unity keys with one scan code, a tap where the pointer moved.
using System.Collections.Generic;
using DreamForge.Simulation;
using DreamForge.World;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class FrameInputBranchTests
    {
        const int ScanT = 0x14, ScanUp = 0x48;

        static List<InputEvent> Keys(int[] scans, HashSet<int> down, int[] held, int[] tapped, int[] repressed = null)
        {
            var events = new List<InputEvent>();
            SimulationFrameInput.Keys(events, scans, down, new HashSet<int>(), new HashSet<int>(held), new HashSet<int>(tapped),
                                      new HashSet<int>(repressed ?? new int[0]));
            return events;
        }

        /// <summary>A held key let go and pressed again within the frame goes up and down again; one not held before goes down, up and down.</summary>
        [Test]
        public void AKeyLetGoAndPressedAgainWithinTheFrameGoesUpAndDown()
        {
            var down = new HashSet<int> { ScanT };
            Assert.That(Keys(new[] { ScanT }, down, new[] { ScanT }, new int[0], new[] { ScanT }),
                        Is.EqualTo(new[] { InputEvent.KeyUp(ScanT), InputEvent.KeyDown(ScanT) }), "held before");
            Assert.That(down, Is.EquivalentTo(new[] { ScanT }), "held afterwards");
            down.Clear();
            Assert.That(Keys(new[] { ScanT }, down, new[] { ScanT }, new int[0], new[] { ScanT }),
                        Is.EqualTo(new[] { InputEvent.KeyDown(ScanT), InputEvent.KeyUp(ScanT), InputEvent.KeyDown(ScanT) }), "pressed, let go, pressed");
        }

        /// <summary>A held button let go and pressed again within the frame (a quick second click) goes to the game as its release and a press.</summary>
        [Test]
        public void AButtonLetGoAndPressedAgainWithinTheFrameIsASecondClick()
        {
            var events = new List<InputEvent>();
            var last = (150, 100, 1);
            SimulationFrameInput.Pointer(events, ref last, 150, 100, 1, 0, WorldClicks.SightFigure, 2, repressed: 1);
            Assert.That(events, Is.EqualTo(new[]
            {
                InputEvent.Pointer(0, 150, 100),
                InputEvent.SightHit(WorldClicks.SightFigure, 2), InputEvent.Pointer(1, 150, 100),
            }), "let go, then pressed with the hit");
            Assert.That(last, Is.EqualTo((150, 100, 1)));
        }

        /// <summary>A button pressed, let go and pressed again within the frame: two presses reach the game.</summary>
        [Test]
        public void AButtonPressedTwiceWithinTheFrameIsTwoClicks()
        {
            var events = new List<InputEvent>();
            var last = (150, 100, 0);
            SimulationFrameInput.Pointer(events, ref last, 150, 100, 1, 0, 0, -1, repressed: 1);
            Assert.That(events, Is.EqualTo(new[] { InputEvent.Pointer(1, 150, 100), InputEvent.Pointer(0, 150, 100), InputEvent.Pointer(1, 150, 100) }));
        }

        /// <summary>A held button let go, pressed and let go again within the frame (isPressed false, pressed this frame): its release, the second press with the hit and that one's release reach the game.</summary>
        [Test]
        public void AHeldButtonLetGoAndTappedIsASecondClick()
        {
            var events = new List<InputEvent>();
            var last = (150, 100, 1);
            SimulationFrameInput.Pointer(events, ref last, 150, 100, 0, 1, WorldClicks.SightFigure, 2);
            Assert.That(events, Is.EqualTo(new[]
            {
                InputEvent.Pointer(0, 150, 100),
                InputEvent.SightHit(WorldClicks.SightFigure, 2), InputEvent.Pointer(1, 150, 100),
                InputEvent.Pointer(0, 150, 100),
            }), "let go, pressed with the hit, let go");
            Assert.That(last, Is.EqualTo((150, 100, 0)));
        }

        /// <summary>A tap of the right button while the left is held: both, then the left alone; the left stays held.</summary>
        [Test]
        public void ATapWhileTheOtherButtonIsHeld()
        {
            var events = new List<InputEvent>();
            var last = (150, 100, 1);
            SimulationFrameInput.Pointer(events, ref last, 150, 100, 1, 2, 0, -1);
            Assert.That(events, Is.EqualTo(new[] { InputEvent.Pointer(3, 150, 100), InputEvent.Pointer(1, 150, 100) }));
            Assert.That(last, Is.EqualTo((150, 100, 1)));
        }

        /// <summary>A tap where the pointer moved to: the press and the release both at the new point.</summary>
        [Test]
        public void ATapWhereThePointerMoved()
        {
            var events = new List<InputEvent>();
            var last = (150, 100, 0);
            SimulationFrameInput.Pointer(events, ref last, 160, 110, 0, 1, 0, -1);
            Assert.That(events, Is.EqualTo(new[] { InputEvent.Pointer(1, 160, 110), InputEvent.Pointer(0, 160, 110) }));
        }

        /// <summary>A held key let go and tapped again within the frame: up, then down and up.</summary>
        [Test]
        public void AHeldKeyLetGoAndTapped()
        {
            var down = new HashSet<int> { ScanT };
            Assert.That(Keys(new[] { ScanT }, down, new int[0], new[] { ScanT }),
                        Is.EqualTo(new[] { InputEvent.KeyUp(ScanT), InputEvent.KeyDown(ScanT), InputEvent.KeyUp(ScanT) }));
            Assert.That(down, Is.Empty);
        }

        /// <summary>Two Unity keys with one scan code (the up arrow and W), one held and one tapped: the scan goes down once and stays.</summary>
        [Test]
        public void TwoKeysWithOneScanHeldAndTapped()
        {
            var down = new HashSet<int>();
            Assert.That(Keys(new[] { ScanUp, ScanUp }, down, new[] { ScanUp }, new[] { ScanUp }), Is.EqualTo(new[] { InputEvent.KeyDown(ScanUp) }));
            Assert.That(down, Is.EquivalentTo(new[] { ScanUp }));
        }
    }
}
