// SPDX-License-Identifier: GPL-3.0-only
// Strahd's world rules on the small test world: the figures' presence by hour and quest flags, the possessed members'
// lines, arriving in a level, the world step, the story events, the possession, the films, the companions leaving, the
// finale and the mirrors (revenloft-re load.c, monster.c, events.c, trigger.c, cine_story.c, move.c, mirror.c).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Flow;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.World
{
    public class StrahdStoryTests
    {
        static GameState WithParty(params int[] status)
        {
            var g = New();
            for (int i = 0; i < 4; i++)
                g.Party[i] = new Character { Name = "M" + i, Status = (ushort)(i < status.Length ? status[i] : 0) };
            g.Random.Seed(77);
            return g;
        }

        static List<GameEvent> Taken(GameState g)
        {
            var list = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) list.Add(e);
            return list;
        }

        static List<(int member, int line)> Said(GameState g) =>
            Taken(g).Where(e => e.Kind == GameEventKind.PartySays).Select(e => (e.Member, e.Value)).ToList();

        // ---- presence -------------------------------------------------------------------------------------------------------

        [TestCase(0, 0x12, 12, -1, 1, true, Description = "kept away by day in its level")]
        [TestCase(0, 0x12, 4, -1, 1, false, Description = "before 5:00 present")]
        [TestCase(0, 0x12, 21, -1, 1, false, Description = "from 21:00 present")]
        [TestCase(0, 3, 12, -1, 1, false, Description = "another level: present by day")]
        [TestCase(2, 3, 0, -1, 0, true, Description = "a dead hostile is absent")]
        [TestCase(0x22, 3, 0, -1, 0, false, Description = "a dead friend stays")]
        [TestCase(0x22, 3, 0, 0x1d, 1, true, Description = "quest flag 0x1d moved it on")]
        [TestCase(8, 3, 0, -1, 1, true, Description = "Strahd is away until he returns")]
        [TestCase(8, 3, 0, 0x3a, 1, false, Description = "returned (quest flag 0x3a)")]
        [TestCase(0x28, 3, 0, -1, 1, true, Description = "not yet brought (quest flag 0xe)")]
        [TestCase(0x28, 3, 0, 0xe, 1, false, Description = "brought")]
        public void FiguresArePresentByHourAndQuestFlags(int type, int level, int hour, int flag, int hp, bool absent)
        {
            var g = New();
            g.Level = level;
            g.Clock.TimeOfDay = hour << 16;
            if (flag != -1) g.SetQuestFlag(flag);
            var m = Figure(Fx(5, 0), Fx(5, 0), type, absent: !absent);
            m.Hp = (short)hp;
            g.Here.Monsters.Add(m);
            int changed = g.FiguresChanged;
            StrahdWorld.SetPresence(g);
            Assert.That((m.Absent, g.FiguresChanged), Is.EqualTo((absent, changed + 1)));
        }

        [Test]
        public void TheGuardBecomesAFighterOnceQuestFlag25IsSet()
        {
            var g = New();
            g.MonsterTypes[1].HitDice = 3;
            g.SetQuestFlag(0x25);
            var m = Figure(Fx(5, 0), Fx(5, 0), 0x4e);
            g.Here.Monsters.Add(m);
            var dice = new OriginalRandom();
            dice.Seed(5);
            g.Random.Seed(5);
            StrahdWorld.SetPresence(g);
            Assert.That((m.Type, m.Flags, m.Hp), Is.EqualTo(((ushort)1, 0x10000000, (short)Dice.Roll(dice, 3, 8, 0, 0))));
        }

        [TestCase(0, false, true, Description = "level 0 is never safe")]
        [TestCase(0x15, false, false, Description = "level 0x15 is always safe")]
        [TestCase(6, true, false, Description = "level 6 is safe once quest flag 0x37 is set")]
        [TestCase(6, false, true)]
        [TestCase(0xc, false, false, Description = "level 0xc is safe only before quest flag 0x37")]
        [TestCase(0xc, true, true)]
        public void ThePossessedSpeakOutsideTheSafeLevels(int level, bool flag37, bool speaks)
        {
            var g = WithParty(StrahdParty.Possessed | StrahdParty.State40, StrahdParty.Possessed | StrahdParty.Gone, 0, 0);
            g.Level = level;
            if (flag37) g.SetQuestFlag(0x37);
            var dice = new OriginalRandom();
            dice.Seed(77);
            StrahdWorld.PossessedSpeaks(g);
            var expected = speaks ? new List<(int, int)> { (0, 0x15f + (dice.Next() * 4 >> 15)) } : new List<(int, int)>();
            Assert.That((Said(g), g.Party[0].Status & StrahdParty.State40, g.Party[1].Status),
                        Is.EqualTo((expected, speaks ? StrahdParty.State40 : 0, StrahdParty.Possessed | StrahdParty.Gone)));
        }

        // ---- arrival --------------------------------------------------------------------------------------------------------

        [TestCase(0x17, 3, 4)]
        [TestCase(0x15, 3, 0xc)]
        [TestCase(0xb, 3, 0x3d)]
        [TestCase(0xc, 3, 0xe)]
        [TestCase(5, 6, 0x51, Description = "leaving level 6 without all fifteen pieces")]
        [TestCase(0xc, 6, 0xe, Description = "level 0xc's event comes last")]
        [TestCase(7, 3, 0)]
        public void ArrivingStartsTheLevelsStoryEvent(int level, int oldLevel, int storyEvent)
        {
            var g = New();
            StrahdWorld.Arrive(g, level, oldLevel);
            Assert.That(g.PendingStoryEvent, Is.EqualTo(storyEvent));
        }

        [Test]
        public void ComingFromLevel6IntoLevel10SetsTheFlagAndEnteringRunsTheArrival()
        {
            var g = New();
            g.Level = 6;
            LevelEntry.Enter(g, 0xa);
            Assert.That((g.TestQuestFlag(0xc2), g.PendingStoryEvent, g.Level), Is.EqualTo((1, 0x51, 0xa)));
        }

        [Test]
        public void ArrivingInLevel8WithFlag20EndsThePossession()
        {
            var g = WithParty(StrahdParty.Possessed | StrahdParty.State40);
            g.SetQuestFlag(0x20);
            g.SetQuestFlag(0x3c);
            StrahdWorld.Arrive(g, 8, 3);
            Assert.That((g.TestQuestFlag(0x20), g.TestQuestFlag(0x3c), g.TestQuestFlag(0x3d), g.Party[0].Status, Taken(g)[0].ToString()),
                        Is.EqualTo((0, 0, 1, 0, "Conversation(9)")));
        }

        // ---- world step -----------------------------------------------------------------------------------------------------

        [TestCase(1, 0, 0x00, 2, 0, 5, Description = "state 1 to 2, the type's wait")]
        [TestCase(2, 0, 0x00, 0, 0, 7, Description = "state 2 to 0, seven ticks")]
        [TestCase(0, 0, 0x00, 0, 1, 5, Description = "standing: the next frame")]
        [TestCase(0, 2, 0x80, 0, 0, 15, Description = "slow: three times the wait; frame 2 of 3 wraps")]
        [TestCase(0, 0, 0x30000000, 0, 0, 5, Description = "a walking figure keeps its frame (mon_move not ported)")]
        public void TheWorldStepTurnsTheFigures(int state, int frame, int flags, int newState, int newFrame, int timer)
        {
            var g = New();
            g.WorldActive = 1;
            g.MonsterTypes[1].Wait = 5;
            g.MonsterTypes[1].Frames = 3;
            var m = Figure(Fx(5, 0), Fx(5, 0), 1);
            m.Flags = flags | 0x08;
            m.State = state;
            m.Frame = frame;
            g.Here.Monsters.Add(m);
            WorldStep.Step(g);
            Assert.That((m.State, m.Frame, (int)m.Timer, m.Flags & 0x08), Is.EqualTo((newState, newFrame, timer, 0)));
            WorldStep.Step(g);
            Assert.That((int)m.Timer, Is.EqualTo(timer - 1), "a running wait counts down");
        }

        [Test]
        public void FixturesTurnButNotTheSecretDoor()
        {
            var g = New();
            g.FixtureFrames = new int[0xB0];
            g.FixtureFrames[2] = g.FixtureFrames[0x54] = 4;
            var turning = Fixture(Fx(5, 0), Fx(5, 0), 2, 3);
            var door = Fixture(Fx(6, 0), Fx(6, 0), 0x54, 1);
            g.Here.Fixtures.AddRange(new[] { turning, door });
            WorldStep.Step(g);
            Assert.That((turning.Frame, door.Frame), Is.EqualTo((0, 1)));
        }

        // ---- story events ---------------------------------------------------------------------------------------------------

        [Test]
        public void ARemarkIsSaidOnce()
        {
            var g = WithParty();
            var dice = new OriginalRandom();
            dice.Seed(77);
            int member = dice.Next() * 4 >> 15;
            g.PendingStoryEvent = 9;
            g.Story.DispatchEvent().ToList();
            Assert.That((Said(g), g.TestQuestFlag(0x89), g.PendingStoryEvent), Is.EqualTo((new List<(int, int)> { (member, 0x292 + 20) }, 1, 0)));
            g.PendingStoryEvent = 9;
            g.Story.DispatchEvent().ToList();
            Assert.That(Said(g), Is.Empty);
        }

        [Test]
        public void NobodyAbleSaysNothingButTheRemarkIsUsed()
        {
            var g = WithParty(StrahdParty.Paralysed, StrahdParty.Dead, StrahdParty.Gone, StrahdParty.Paralysed);
            g.PendingStoryEvent = 9;
            g.Story.DispatchEvent().ToList();
            Assert.That((Said(g), g.TestQuestFlag(0x89)), Is.EqualTo((new List<(int, int)>(), 1)), "B080 fixed: the original looped for ever");
        }

        [Test]
        public void TheFirstMemberMeetingTheConditionSpeaks()
        {
            var g = WithParty();
            g.Party[2].ClassIds[0] = 4;     // a mage: not condition 29
            g.Party[3].ClassIds[1] = 3;     // a cleric as second class
            g.PendingStoryEvent = 13;
            g.Story.DispatchEvent().ToList();
            Assert.That(Said(g), Is.EqualTo(new List<(int, int)> { (3, 0x292 + 27) }));
        }

        [TestCase(true, Description = "Irmgarde speaks")]
        [TestCase(false, Description = "without her nothing (the original read before the party)")]
        public void Event51IsIrmgardesLine(bool withIrmgarde)
        {
            var g = WithParty();
            if (withIrmgarde) g.Party[2] = new Character { Name = "IRMGARDE", Status = StrahdParty.Guest };
            g.PendingStoryEvent = 51;
            g.Story.DispatchEvent().ToList();
            Assert.That(Said(g), Is.EqualTo(withIrmgarde ? new List<(int, int)> { (2, 0x2e6) } : new List<(int, int)>()));
        }

        [Test]
        public void TheElfHasAVisionOneTimeInTwo()
        {
            var g = WithParty(StrahdParty.Paralysed);
            g.Party[0].Race = 5;            // an elf who cannot act
            g.Party[2].Race = 5;
            var dice = new OriginalRandom();
            dice.Seed(77);
            bool sees = Dice.Roll(dice, 1, 2, 0, 0) == 1;
            StrahdStory.ElfVision(g);
            Assert.That(Said(g), Is.EqualTo(sees ? new List<(int, int)> { (2, 0x2cd) } : new List<(int, int)>()));
        }

        // ---- possession -----------------------------------------------------------------------------------------------------

        [TestCase(new[] { 0, 0, 0, 0 }, new[] { "A", "B", "C", "D" }, 0)]
        [TestCase(new[] { 0x4000, 0x2000, 0x80, 0 }, new[] { "A", "B", "C", "D" }, 3, Description = "dead, state 0x2000 and companions are passed")]
        [TestCase(new[] { 0x80, 0x80, 0x80, 0x8000 }, new[] { "IRMGARDE", "BOB", "TATIAN", "D" }, 1, Description = "only companions: not the three of the story")]
        [TestCase(new[] { 0x80, 0x80, 0x80, 0x8000 }, new[] { "IRMGARDE", "VLADISLAV", "TATIAN", "D" }, -1, Description = "B202 fixed: nobody is possessed")]
        public void StrahdPossessesAMember(int[] status, string[] names, int possessed)
        {
            var g = WithParty(status);
            for (int i = 0; i < 4; i++) g.Party[i].Name = names[i];
            StrahdStory.PossessMember(g);
            var got = Enumerable.Range(0, 4).Where(i => (g.Party[i].Status & StrahdParty.Possessed) != 0).ToList();
            Assert.That((got, g.TestQuestFlag(0x3c), Taken(g).Single().ToString()),
                        Is.EqualTo((possessed == -1 ? new List<int>() : new List<int> { possessed }, 1, "Conversation(9)")));
            StrahdStory.PossessMember(g);
            Assert.That(Taken(g), Is.Empty, "once active nothing more");
        }

        // ---- films, companions, finale ---------------------------------------------------------------------------------------

        [TestCase(2, new[] { 0, 0, 0x8000, 0 }, 4, Description = "scene 2 for three members")]
        [TestCase(2, new[] { 0, 0x8000, 0x8000, 0x8000 }, 2)]
        [TestCase(10, new[] { 0x4000, 0x80, 0x8000, 0x4000 }, 11, Description = "the ending without the living")]
        [TestCase(10, new[] { 0x4000, 0, 0x8000, 0x4000 }, 10)]
        public void TheFilmIsChosenByTheParty(int scene, int[] status, int played)
        {
            var g = WithParty(status);
            StrahdStory.PlayScene(g, scene);
            Assert.That(Taken(g).First().ToString(), Is.EqualTo($"Scene({played})"));
        }

        [Test]
        public void Scene7TakesThePartyToLevel11Once()
        {
            var g = WithParty();
            StrahdStory.PlayScene(g, 7);
            Assert.That((g.Level, g.PartyX, g.PartyY, g.Facing, g.TestQuestFlag(0x25)), Is.EqualTo((0xb, Fx(2, 0x8000), Fx(0x41, 0x8000), 0x10e, 1)));
            Taken(g);
            StrahdStory.PlayScene(g, 7);
            Assert.That(Taken(g), Is.Empty);
        }

        [Test]
        public void Scene9TurnsThePartyAndKeepsItsPlaceInTheCell()
        {
            var g = WithParty();
            g.PartyX = Fx(1, 0x1234);
            g.PartyY = Fx(9, 0x4321);
            StrahdStory.SceneEffect(g, 9);
            Assert.That((g.PartyX, g.PartyY, g.Facing, g.Level), Is.EqualTo((Fx(0x15, 0x1234), Fx(0x2b, 0x4321), 0xb4, 3)));
        }

        [Test]
        public void VladislavLeavesWhenThePartyLeavesLevel5()
        {
            var g = WithParty();
            g.Party[1] = new Character { Name = "VLADISLAV", Status = StrahdParty.Guest };
            g.SetQuestFlag(0xc);
            StrahdWorld.Teleported(g, 5);
            Assert.That((Said(g), g.Party[1].Status, g.TestQuestFlag(0xc)), Is.EqualTo((new List<(int, int)> { (1, 0x2fb) }, StrahdParty.Gone, 0)));
            StrahdWorld.Teleported(g, 3);
            Assert.That(Said(g), Is.Empty);
        }

        [Test]
        public void TouchingTheFinaleFixtureEntersTheEnding()
        {
            var g = WithParty();
            g.Party[3] = new Character { Name = "TATIAN", Status = StrahdParty.Guest };
            g.Here.Fixtures.Add(Fixture(Fx(2, 0x8000), Fx(2, 0x8000), 0x7a, 0));
            var result = new Out<int>();
            Run(g.Story.FixtureTouched(g.Here.Fixtures.Count - 1, result));
            Assert.That((result.Value, g.Level, g.PartyX, g.PartyY, g.Facing, g.PendingStoryEvent, g.Party[3].Status, g.TestQuestFlag(0x13)),
                        Is.EqualTo((2, 0x18, Fx(0x26, 0x8000), Fx(0x37, 0x8000), 90, 0x11, StrahdParty.Gone, 1)));
        }

        // ---- mirrors --------------------------------------------------------------------------------------------------------

        const int MirrorSlot = 5;

        static GameState WithMirror(int level, bool flag3e)
        {
            var g = WithParty();
            var tables = new short[1][];
            tables[0] = new short[0x40];
            tables[0][MirrorSlot] = 0x244;
            tables[0][6] = 0x241;
            g.Here.Data.Header.TextureTables = tables;
            g.Level = level;
            if (flag3e) g.SetQuestFlag(0x3e);
            return g;
        }

        [TestCase(3, false, MirrorSlot, StrahdMirrors.Hurt)]
        [TestCase(3, false, 6, StrahdMirrors.None)]
        [TestCase(8, true, MirrorSlot, StrahdMirrors.Flight)]
        [TestCase(0x11, true, MirrorSlot, StrahdMirrors.Gate)]
        [TestCase(3, true, MirrorSlot, StrahdMirrors.None)]
        [TestCase(8, true, 6, StrahdMirrors.None)]
        public void TheMirrorsKind(int level, bool flag3e, int slot, int kind) =>
            Assert.That(StrahdMirrors.Kind(WithMirror(level, flag3e), slot), Is.EqualTo(kind));

        [Test]
        public void AHurtingMirrorTurnsThePartyAndBlocks()
        {
            var g = WithMirror(3, false);
            g.Motion.PreviousX = Fx(1, 0x8000);
            g.Motion.PreviousY = Fx(8, 0x8000);
            g.Here.Data.SetWallType(2, 8, MirrorSlot);
            var result = new Out<int>();
            var log = new List<string>();
            FlowPump.Run(new SequenceRunner(PartyMotion.CanStandAt(g, Fx(8, 0x8000), Fx(2, 0x8000), PartyMotion.MoverParty, result), g), log);
            Assert.That((result.Value, g.PartyTeleported, g.PartyX, g.PartyY, g.Facing, g.ViewOverlay, g.PendingStoryEvent),
                        Is.EqualTo((0, true, Fx(1, 0x8000), Fx(8, 0x8000), 190, -1, 0x2e)), "B109 fixed: the move ends where the mirror put the party");
        }

        [TestCase(false, 0x47, Description = "the whole flight")]
        [TestCase(true, 1, Description = "Esc ends it after the first picture")]
        public void TheMirrorsFlightEndsAtTheCastleGate(bool escape, int pictures)
        {
            var g = WithMirror(8, true);
            if (escape) g.Input.Key = 1;
            var result = new Out<int>();
            var log = new List<string>();
            FlowPump.Run(new SequenceRunner(StrahdMirrors.Touch(g, MirrorSlot, result), g), log, step: _ => 6);
            Assert.That((result.Value, g.Level, g.PartyX, g.PartyY, g.Facing, g.ViewOverlay, log.Count(l => l.EndsWith("Frame(6)"))),
                        Is.EqualTo((1, 0x11, Fx(0xd, 0x8000), Fx(0x23, 0x8000), 180, -1, pictures)));
        }
    }
}
