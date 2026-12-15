// SPDX-License-Identifier: GPL-3.0-only
// The 256 quest flags: bit i % 32 of word i / 32 (revenloft-re src/game/story/events.c:33-45; tests/expected/code2/dice.txt
// test31=-1), and B1105.
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.State
{
    public class QuestFlagTests
    {
        [Test]
        public void FlagsSetClearAndToggleAcrossWordBoundaries()
        {
            var g = new GameState();
            g.SetQuestFlag(31);
            g.SetQuestFlag(32);
            g.SetQuestFlag(255);
            Assert.That(g.QuestFlags, Is.EqualTo(new uint[] { 0x80000000, 1, 0, 0, 0, 0, 0, 0x80000000 }), "words after set");
            Assert.That((g.TestQuestFlag(31), g.TestQuestFlag(32), g.TestQuestFlag(33), g.TestQuestFlag(255)), Is.EqualTo((-1, 1, 0, -1)), "tests: the top bit of a word gives -1 (signed shift)");

            g.ClearQuestFlag(31);
            g.ToggleQuestFlag(32);
            g.ToggleQuestFlag(63);
            Assert.That(g.QuestFlags, Is.EqualTo(new uint[] { 0, 0x80000000, 0, 0, 0, 0, 0, 0x80000000 }), "words after clear and toggles");
        }

        /// <summary>B1105: the original wrote behind the flags for 256 and more; a flag outside 0 to 255 is ignored now.</summary>
        [Test]
        public void FlagsOutsideTheSetAreIgnored()
        {
            var g = new GameState();
            g.SetQuestFlag(256);
            g.SetQuestFlag(-1);
            g.ToggleQuestFlag(300);
            Assert.That(g.QuestFlags, Is.EqualTo(new uint[8]), "nothing written");
            Assert.That((g.TestQuestFlag(256), g.TestQuestFlag(-32)), Is.EqualTo((0, 0)), "outside counts as not set");
        }
    }
}
