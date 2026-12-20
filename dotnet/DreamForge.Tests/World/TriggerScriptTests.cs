// SPDX-License-Identifier: GPL-3.0-only
// The trigger scripts against revenloft-re src/game/script/trigops.c and trigger.c (tests t_trig1.c): the state part of
// each operation on the cell it names, the missile, sounds and music, a cinematic ending the script.
using System.Collections.Generic;
using System.Linq;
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
        public void SoundAndMusicTakeTheTwoArgumentBytes()
        {
            var g = World(null, Op(5, 1, 1, 3, 1), Op(6, 7, 2, 0x12, 0));
            Run(TriggerScripts.Run(g, 4));
            // B180: the original read 0x0706_0103 for the sound (with the next operation's opcode and row) and 0x0403_0012 for the music
            Assert.That(Events(g), Is.EqualTo(new[] { "PlayMusic(0,-1)" }), "no music played before: nothing to fade or wait for");
            Assert.That((g.Music.Group, g.Music.Song), Is.EqualTo((0x12, 1)), "snd_music_play(0x12, 1): the music's two argument bytes");
            Assert.That((g.Sound.Slots[0].Sample, g.Sound.Slots[0].Volume, g.Sound.Slots[0].Priority), Is.EqualTo((259, 0xff, 0)), "snd_sfx_queue(259, 0xff, 0, 0): queued for the frame's end");
        }

        /// <summary>
        /// Operation 3 launches a trap's missile (trigger.c:143): the type in the first argument, from the middle of the cell
        /// (row, column), heading (8 - the second argument) % 8 × 45 degrees, caster 4. Far from the party it does not step.
        /// </summary>
        [Test]
        public void OperationThreeLaunchesATrapsMissile()
        {
            var g = World(null, Op(3, 4, 5, 2, 6));
            for (int k = 0; k < GameState.PartySize; k++) g.Party[k] = new Character();
            Run(TriggerScripts.Run(g, 4));
            var m = g.Missiles.Single();
            Assert.That((m.Type, m.Row, m.Col, m.Direction, m.Owner, g.MissileCount), Is.EqualTo((2, Fx(4, 0x8000), Fx(5, 0x8000), 90, Missiles.CasterTrap, 1)));
        }

        [Test]
        public void OperationTwelveMakesTheStoryEventPending()
        {
            var g = World(null, Op(12, 0, 0, 0x33));
            Run(TriggerScripts.Run(g, 4));
            Assert.That(g.PendingStoryEvent, Is.EqualTo(0x33));
        }

        [Test]
        public void AFilmEndsTheScriptAfterItsEffect()
        {
            var g = World(null, Op(11, 0, 0, 1), Op(8, 0, 0, 0x30));
            RunClicking(g, TriggerScripts.Run(g, 4));          // the film's placard waits for a click
            Assert.That((Events(g)[0], g.TestQuestFlag(0x2b), g.TestQuestFlag(0x30)), Is.EqualTo(("Scene(1,-1)", 1, 0)), "scene 1 sets flag 0x2b; the operation after the film does not run");
        }

        [Test]
        public void StrahdReturnsAndTheScriptGoesOn()
        {
            var g = World(null, Op(11, 0, 0, 11), Op(8, 0, 0, 0x30));
            g.Here.Monsters.Add(Figure(Fx(5, 0), Fx(5, 0), 8, absent: true));
            RunClicking(g, TriggerScripts.Run(g, 4));          // the conversation waits for its clicks
            Assert.That((Events(g)[0], g.TestQuestFlag(0x3a), g.Here.Monsters[4].Absent, g.TestQuestFlag(0x30)), Is.EqualTo(("Conversation(28,-1)", 1, false, 1)));
        }

        [TestCase(true, 0, 0x33, 0x01, Description = "Irmgarde breaks the wall: the object closes")]
        [TestCase(false, 0x2A, 0x4A, 0x05, Description = "without her: story event 0x4a, the wall and the object stay")]
        public void IrmgardeBreaksTheWallAndTheObjectCloses(bool withIrmgarde, int wall, int storyEvent, int flags)
        {
            CellRecord r = null;
            var g = New(lv => { r = Record(lv, 2, 3, 2, 0x05); lv.SetWallType(54, 18, 0x2A); lv.TriggerLists[4].Actions = new[] { Op(11, 2, 3, 13) }; }, 60, 20);
            if (withIrmgarde) g.Party[1] = new Character { Name = "IRMGARDE", Status = 0x80 };
            Run(TriggerScripts.Run(g, 4));
            Assert.That((g.Here.Data.At(54, 18).WallType, g.PendingStoryEvent, r.Flags, g.Events.Count), Is.EqualTo((wall, storyEvent, (byte)flags, 0)));
        }

        [Test]
        public void TheTextPageWaitsForAClick()
        {
            var g = World(null, Op(7, 0, 0, 9), Op(8, 0, 0, 0x30));
            g.Input.Buttons = 1;
            var runner = new SequenceRunner(TriggerScripts.Run(g, 4));
            Assert.That(runner.Advance(0, null).Kind, Is.EqualTo(RequestKind.Frame), "the button held from before is let go first");
            Assert.That((g.Screen.PageOpen, Events(g).Count), Is.EqualTo((true, 0)), "the page is drawn, nothing goes to the presentation");
            g.Input.Buttons = 0;
            runner.Advance(5, null);
            g.Input.Buttons = 2;
            runner.Advance(1, null);
            Assert.That(g.TestQuestFlag(0x30), Is.EqualTo(0), "pressed, not yet let go");
            g.Input.Buttons = 0;
            Assert.That((runner.Advance(1, null), g.TestQuestFlag(0x30), g.Screen.PageOpen), Is.EqualTo((Request.Done, 1, false)));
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
