// SPDX-License-Identifier: GPL-3.0-only
// The presentation's input to the simulation that needs no Unity (Runtime/World/SimulationKeys.cs): the key table with
// the original's scan codes (revenloft-re src/engine/input/keystate_data.c, src/app/code2/main.c), the engine's keys kept
// out, mouse look's turn in hundredths of a degree and the camera's yaw while the rules haven't taken the turn yet.
using System.Linq;
using DreamForge.World;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class SimulationKeysTests
    {
        static int Scan(string key) => SimulationKeys.Table.Single(e => e.Key == key).Scan;

        [TestCase("UpArrow", 0x48), TestCase("DownArrow", 0x50), TestCase("LeftArrow", 0x4B), TestCase("RightArrow", 0x4D)]
        [TestCase("Numpad7", 0x47), TestCase("Numpad9", 0x49), TestCase("Numpad1", 0x4F), TestCase("Numpad3", 0x51), TestCase("Numpad5", 0x4C)]
        [TestCase("W", 0x48), TestCase("S", 0x50), TestCase("A", 0x4B), TestCase("D", 0x4D)]
        [TestCase("T", 0x14), TestCase("R", 0x13), TestCase("Escape", 0x01), TestCase("Space", 0x39), TestCase("LeftShift", 0x2A), TestCase("RightShift", 0x36)]
        [TestCase("B", 0x19), TestCase("Q", 0x1F)]
        public void KeysGoInAsTheOriginalsScanCodes(string key, int scan) => Assert.That(Scan(key), Is.EqualTo(scan));

        [Test]
        public void EngineKeysNeverGoToTheSimulation()
        {
            Assert.That(SimulationKeys.Table.Select(e => e.Key), Is.Unique, "each key once");
            Assert.That(SimulationKeys.Table.Select(e => e.Key).Intersect(SimulationKeys.EngineKeys), Is.Empty);
        }

        /// <summary>Whole hundredths go out, the rest waits; turning to the right counts down where angles grow counterclockwise (S).</summary>
        [Test]
        public void LookTurnSendsWholeHundredths()
        {
            var t = new LookTurn();
            Assert.That(t.Add(0.004, clockwise: true), Is.Zero, "0.4 hundredths wait");
            Assert.That(t.Add(0.007, clockwise: true), Is.EqualTo(1), "1.1 hundredths: one goes out");
            Assert.That(t.Add(0.009, clockwise: true), Is.EqualTo(1), "0.1 kept + 0.9");
            var s = new LookTurn();
            Assert.That(s.Add(1.0, clockwise: false), Is.EqualTo(-100), "S: a degree to the right lowers the facing");
            Assert.That(s.Add(-0.255, clockwise: false), Is.EqualTo(25));
        }

        [TestCase(270, 0, false, 90f)]
        [TestCase(0, 150, false, 358.5f)]
        [TestCase(10, 50, true, 10.5f)]
        [TestCase(359, 250, true, 1.5f)]
        public void CameraYawAddsTheTurnNotYetTaken(int facing, int pending, bool clockwise, float yaw) =>
            Assert.That(SimulationKeys.CameraYaw(facing, pending, clockwise), Is.EqualTo(yaw).Within(1e-4));
    }
}
