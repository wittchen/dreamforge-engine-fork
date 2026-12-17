// SPDX-License-Identifier: GPL-3.0-only
// The defeat's wipe (ScreenLayers.WipeRandomRows): its random numbers as the original draws them, and the passes it
// keeps for the presentation to play its strips.
using DreamForge.Core;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Screens
{
    public class DefeatWipeTests
    {
        [TestCase(1u)]
        [TestCase(0x1234u)]
        public void TheWipeDrawsOneNumberPerStripAndPerStep(uint seed)
        {
            var wiped = new OriginalRandom(seed);
            var counted = new OriginalRandom(seed);
            new ScreenLayers().WipeRandomRows(wiped);
            for (int i = 0; i < ScreenLayers.WipeStrips * (1 + ScreenLayers.WipeSteps); i++) counted.Next();
            for (int i = 0; i < 5; i++) Assert.That(wiped.Next(), Is.EqualTo(counted.Next()), "the generator goes on as after the original's wipe");
        }

        [Test]
        public void EveryStepOfEveryStripIsKeptOnceInItsOwnPass()
        {
            var layers = new ScreenLayers();
            for (int i = 0; i < layers.WipePass.Length; i++) layers.WipePass[i] = ushort.MaxValue;
            int version = layers.Version;
            layers.WipeRandomRows(new OriginalRandom(7));
            Assert.That((layers.Wipes, layers.Version), Is.EqualTo((1, version + 1)));
            for (int k = 0; k < ScreenLayers.WipeStrips; k++)
            {
                int last = -1;
                for (int step = 0; step < ScreenLayers.WipeSteps; step++)
                {
                    int pass = layers.WipePass[k * ScreenLayers.WipeSteps + step];
                    Assert.That(pass, Is.LessThan(layers.WipePasses), $"strip {k} step {step} is kept");
                    Assert.That(pass, Is.GreaterThan(last), $"strip {k} step {step} comes after the one before");
                    last = pass;
                }
                Assert.That(layers.WipePass[k * ScreenLayers.WipeSteps], Is.InRange(10, 24), $"strip {k} waits 10 to 24 passes first");
            }
            Assert.That(layers.WipePasses - 1, Is.EqualTo(MaxLast(layers)), "the wipe ends with the pass of its last step");
        }

        static int MaxLast(ScreenLayers l)
        {
            int max = 0;
            for (int k = 0; k < ScreenLayers.WipeStrips; k++) max = System.Math.Max(max, l.WipePass[k * ScreenLayers.WipeSteps + ScreenLayers.WipeSteps - 1]);
            return max;
        }
    }
}
