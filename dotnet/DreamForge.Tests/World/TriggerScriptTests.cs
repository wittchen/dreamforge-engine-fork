// SPDX-License-Identifier: GPL-3.0-only
// The trigger scripts against revenloft-re src/game/script/trigops.c and trigger.c (tests t_trig1.c): the state part of
// each operation on the cell it names, the operations whose rest is not ported logged, a cinematic ending the script.
using System.Collections.Generic;
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.World
{
    public class TriggerScriptTests
    {
        static TriggerAction Op(int operation, int row, int col, int argument = 0, int argument2 = 0) =>
            new TriggerAction { Operation = (byte)operation, Y = (byte)row, X = (byte)col, Argument = (byte)argument, Argument2 = (byte)argument2 };

        // Level 3 with script 4 holding the operations; records made by setup.
        static GameState World(System.Action<Level> setup, params TriggerAction[] ops) =>
            New(lv => { setup?.Invoke(lv); lv.TriggerLists[4].Actions = ops; });

        static List<string> Events(GameState g)
        {
            var list = new List<string>();
            while (g.Events.TryTake(out var e)) list.Add($"{e.Kind}({e.Value},{e.Member})");
            return list;
        }

        [TestCase(0, 3, 0x00, 0x04)]       // open: enabled
        [TestCase(1, 3, 0x07, 0x03)]       // close: disabled
        [TestCase(2, 2, 0x05, 0x04)]       // toggle a switch: its position bit
        [TestCase(2, 6, 0x05, 0x01)]       // toggle a spinner: its enabled bit
        public void OpenCloseAndToggleChangeTheRecordsFlags(int operation, int kind, int flags, int after)
        {
            CellRecord r = null;
            var g = World(lv => r = Record(lv, 2, 3, (byte)kind, (byte)flags), Op(operation, 2, 3));
            Run(TriggerScripts.Run(g, 4));
            Assert.That(r.Flags, Is.EqualTo(after));
        }

        [TestCase(0, 8, 0xFF)]       // open a closed door: it starts opening
        [TestCase(0, 0, 0x00)]       // open an open door: nothing
        [TestCase(1, 0, 0x01)]       // close an open door
        [TestCase(1, 8, 0x00)]       // close a closed door: nothing
        [TestCase(2, 8, 0xFF)]
        public void ADoorMovesWithItsEnabledFlagKept(int operation, int phase, int moving)
        {
            CellRecord r = null;
            var g = World(lv => r = Record(lv, 2, 3, 1, 0x01, arg6: (byte)phase), Op(operation, 2, 3));
            Run(TriggerScripts.Run(g, 4));
            Assert.That((r.Arg7, r.Flags), Is.EqualTo(((byte)moving, (byte)0x01)));
        }

        [Test]
        public void OpenOnACellWithoutARecordOpensItsSecretDoorFixture()
        {
            var g = World(null, Op(0, 2, 3));
            g.Here.Fixtures.Add(Fixture(Fx(2, 0x8000), Fx(3, 0x8000), 2, 0));
            g.Here.Fixtures.Add(Fixture(Fx(2, 0x8000), Fx(4, 0x8000), 0x54, 0));
            g.Here.Fixtures.Add(Fixture(Fx(2, 0x1000), Fx(3, 0xF000), 0x54, 0));
            g.Here.Fixtures.Add(Fixture(Fx(2, 0x8000), Fx(3, 0x8000), 0x54, 0));
            g.Here.Fixtures[2].StateBits = 7 << 3 | 5 << 6;
            Run(TriggerScripts.Run(g, 4));
            Assert.That(g.Here.Fixtures.ConvertAll(f => f.StateBits), Is.EqualTo(new[] { 0, 0, 7 << 3 | 1 << 6, 0 }));
        }

        [Test]
        public void TheWallAndTheQuestFlagsAreSet()
        {
            var g = World(lv => SetWord(lv, 2, 3, 0x1085), Op(4, 2, 3, 7), Op(8, 0, 0, 0x30), Op(8, 0, 0, 0x31), Op(9, 0, 0, 0x31), Op(10, 0, 0, 0x32));
            Run(TriggerScripts.Run(g, 4));
            Assert.That((Word(g, 2, 3), g.TestQuestFlag(0x30), g.TestQuestFlag(0x31), g.TestQuestFlag(0x32)), Is.EqualTo((0x1087, 1, 0, 1)));
        }

        [Test]
        public void TheUnportedOperationsAreLoggedAndACinematicEndsTheScript()
        {
            var g = World(null, Op(5, 1, 1, 3, 1), Op(11, 0, 0, 11), Op(7, 0, 0, 9), Op(11, 0, 0, 20), Op(8, 0, 0, 0x30));
            Run(TriggerScripts.Run(g, 4));
            Assert.That(Events(g), Is.EqualTo(new[] { "TriggerOperation(5,3)", "TriggerOperation(11,11)", "TriggerOperation(7,9)", "TriggerOperation(11,20)" }));
            Assert.That(g.TestQuestFlag(0x30), Is.EqualTo(0), "the operation after the film does not run");
        }

        [Test]
        public void ScriptMinusOneDoesNothing()
        {
            var g = World(null, Op(8, 0, 0, 0x30));
            Run(TriggerScripts.Run(g, -1));
            Assert.That((g.TestQuestFlag(0x30), g.Events.Count), Is.EqualTo((0, 0)));
        }
    }
}
