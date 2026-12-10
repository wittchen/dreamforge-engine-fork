// SPDX-License-Identifier: GPL-3.0-only
// The facing angle against the engine's yaw (Simulation.Facing). Values from revenloft-re (src/game/party/move.c
// move_step_vector, party_motion_update, party_teleport; src/game/world/interact.c interact_toggle_step_mode;
// commit 10017b3) and two DOSBox screenshots of S, measured over the compass: the quick start (angle 270) faces south
// = yaw 90; after a left turn the compass reads 339-340, which belongs to yaw 20-21.
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class FacingTests
    {
        [Test]
        public void CounterclockwiseAngles()
        {
            Assert.That(Facing.ToYaw(270, false), Is.EqualTo(90f), "quick start: angle 270 faces south, yaw 90");
            // with "angle + 180" these would be 160 and 159
            Assert.That(Facing.FromYaw(20f, false), Is.EqualTo(340), "yaw 20: the compass of the left-turn screenshot");
            Assert.That(Facing.FromYaw(21f, false), Is.EqualTo(339), "yaw 21");
            Assert.That(Facing.FromYaw(80f, false), Is.EqualTo(280), "turning left (yaw 90 -> 80) raises the angle");
        }

        [Test]
        public void ClockwiseAnglesStayAsTheyWere()
        {
            Assert.That(Facing.ToYaw(180, true), Is.EqualTo(180f), "M's saves");
            Assert.That(Facing.ToYaw(270, true), Is.EqualTo(270f));
        }

        [Test]
        public void StepModeSnapsToTheNearestQuarter()
        {
            Assert.That(new[] { Facing.SnapToQuarter(44), Facing.SnapToQuarter(45), Facing.SnapToQuarter(224), Facing.SnapToQuarter(225), Facing.SnapToQuarter(339) },
                        Is.EqualTo(new[] { 0, 90, 180, 270, 0 }));
        }

        /// <summary>An exit's turn of 2 (90 degrees) from yaw 90: S adds it to its angle (270 + 90 = 0, yaw 0); M turns clockwise.</summary>
        [Test]
        public void ExitTurnsFollowTheAngle()
        {
            Assert.That(Facing.TurnYaw(90f, 2, false), Is.EqualTo(0f), "S");
            Assert.That(Facing.TurnYaw(90f, 2, true), Is.EqualTo(180f), "M");
        }
    }
}
