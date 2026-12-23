// SPDX-License-Identifier: GPL-3.0-only
// Strahd's world rules on the small test world: the figures' presence by hour and quest flags, the possessed members'
// lines, arriving in a level, the world step, the story events, the possession, the films, the companions leaving, the
// finale and the mirrors (revenloft-re load.c, monster.c, events.c, trigger.c, cine_story.c, move.c, mirror.c).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.SetPresence(g));
            Assert.That((m.Absent, g.FiguresChanged), Is.EqualTo((absent, changed + 1)));
        }

        /// <summary>
        /// The quest flag rows of level_set_monster_presence (load.c:186-229): a type is absent when any flag of
        /// <paramref name="anyOf"/> is set or a flag of <paramref name="needs"/> is not.
        /// </summary>
        [TestCase(0x22, new[] { 0x1d }, new int[0])]
        [TestCase(0x24, new[] { 0x1e }, new int[0])]
        [TestCase(0x26, new[] { 0x8, 0x13 }, new int[0])]
        [TestCase(0x27, new[] { 0xe, 0xd, 0x18 }, new int[0])]
        [TestCase(0x28, new[] { 0xd, 0x18 }, new[] { 0xe })]
        [TestCase(0x29, new[] { 0x2c }, new int[0])]
        [TestCase(0x2a, new int[0], new[] { 0x2c })]
        [TestCase(0x2c, new[] { 0x6, 0x11 }, new[] { 0x30 })]
        [TestCase(0x2d, new[] { 0x4, 0xf, 0x19 }, new int[0])]
        [TestCase(0x2e, new[] { 0x7, 0x12, 0x1b }, new int[0])]
        [TestCase(0x2f, new[] { 0x7, 0x12 }, new[] { 0x1b })]
        [TestCase(0x30, new[] { 0x9, 0x45, 0x14 }, new int[0])]
        [TestCase(0x31, new[] { 0xa, 0x15, 0x23 }, new int[0])]
        [TestCase(0x33, new[] { 0x2d }, new int[0])]
        [TestCase(0x34, new[] { 0x2f }, new int[0])]
        [TestCase(0x35, new[] { 0x2e }, new int[0])]
        [TestCase(0x36, new[] { 0x2f }, new[] { 0x39 })]
        [TestCase(0x37, new[] { 0x27 }, new int[0])]
        [TestCase(0x39, new[] { 0x2c }, new int[0])]
        [TestCase(0x3a, new int[0], new[] { 0x2c })]
        [TestCase(0x3d, new[] { 0xc, 0x17 }, new int[0])]
        [TestCase(0x3f, new[] { 0x5, 0x10, 0x1c }, new int[0])]
        [TestCase(0x40, new[] { 0xb, 0x16 }, new int[0])]
        [TestCase(0x42, new int[0], new[] { 0x1e })]
        [TestCase(0x43, new[] { 0x4, 0xf }, new[] { 0x19 })]
        [TestCase(0x44, new[] { 0xa, 0x15 }, new[] { 0x23 })]
        [TestCase(0x45, new[] { 0x5, 0x10 }, new[] { 0x1c })]
        [TestCase(0x46, new int[0], new[] { 0x1d })]
        [TestCase(0x47, new[] { 0x2f }, new[] { 0x39 })]
        [TestCase(0x52, new[] { 0x14, 0x9 }, new int[0])]
        [TestCase(8, new int[0], new[] { 0x3a })]
        public void EachQuestFlagRowOfThePresenceTable(int type, int[] anyOf, int[] needs)
        {
            bool AbsentWith(IEnumerable<int> flags)
            {
                var g = New();
                foreach (int f in flags) g.SetQuestFlag(f);
                var m = Figure(Fx(5, 0), Fx(5, 0), type);
                m.Hp = 1;
                g.Here.Monsters.Add(m);
                DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.SetPresence(g));
                return m.Absent;
            }
            Assert.That(AbsentWith(needs), Is.False, "present with the flags it needs");
            foreach (int f in anyOf) Assert.That(AbsentWith(needs.Append(f)), Is.True, $"flag {f:x} moves it on");
            foreach (int f in needs) Assert.That(AbsentWith(needs.Where(n => n != f)), Is.True, $"without flag {f:x}");
        }

        [TestCase(false, false, false)]
        [TestCase(true, false, false)]
        [TestCase(true, true, true, Description = "type 0xf only with both quest flags 0x28 and 0x29")]
        public void TheFifteenthTypeNeedsBothFlags(bool flag28, bool flag29, bool absent)
        {
            var g = New();
            if (flag28) g.SetQuestFlag(0x28);
            if (flag29) g.SetQuestFlag(0x29);
            var m = Figure(Fx(5, 0), Fx(5, 0), 0xf);
            m.Hp = 1;
            g.Here.Monsters.Add(m);
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.SetPresence(g));
            Assert.That(m.Absent, Is.EqualTo(absent));
        }

        [TestCase(6, 0x19)]
        [TestCase(0, 0x1f)]
        public void TheNightFiguresKeepAwayByDay(int type, int level)
        {
            foreach (int hour in new[] { 4, 5, 20, 21 })
            {
                var g = New();
                g.Level = level;
                g.Clock.TimeOfDay = hour << 16;
                var m = Figure(Fx(5, 0), Fx(5, 0), type);
                m.Hp = 1;
                g.Here.Monsters.Add(m);
                DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.SetPresence(g));
                Assert.That(m.Absent, Is.EqualTo(hour > 4 && hour < 21), $"hour {hour}");
            }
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
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.SetPresence(g));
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
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.PossessedSpeaks(g));
            var expected = speaks ? new List<(int, int)> { (0, 0x15f + (dice.Next() * 4 >> 15)) } : new List<(int, int)>();
            Assert.That((Said(g), g.Party[0].Status & StrahdParty.State40, g.Party[1].Status),
                        Is.EqualTo((expected, speaks ? StrahdParty.State40 : 0, StrahdParty.Possessed | StrahdParty.Gone)));
        }

        // ---- arrival --------------------------------------------------------------------------------------------------------

        [TestCase(0x17, 3, 4)]
        [TestCase(0x15, 3, 0xc)]
        [TestCase(0xb, 3, 0x3d)]
        [TestCase(5, 6, 0x51, Description = "leaving level 6 without all fifteen pieces")]
        [TestCase(0xc, 6, 0xe, Description = "level 0xc's event comes last")]
        [TestCase(7, 3, 0)]
        public void ArrivingStartsTheLevelsStoryEvent(int level, int oldLevel, int storyEvent)
        {
            var g = New();
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.Arrive(g, level, oldLevel));
            Assert.That(g.PendingStoryEvent, Is.EqualTo(storyEvent));
        }

        [Test]
        public void ComingFromLevel6IntoLevel10SetsTheFlagAndEnteringRunsTheArrival()
        {
            var g = New();
            g.Level = 6;
            DreamForge.Tests.World.TestWorld.RunClicking(g, LevelEntry.Enter(g, 0xa));
            Assert.That((g.TestQuestFlag(0xc2), g.PendingStoryEvent, g.Level), Is.EqualTo((1, 0x51, 0xa)));
        }

        [Test]
        public void ArrivingInLevel8WithFlag20EndsThePossession()
        {
            var g = WithParty(StrahdParty.Possessed | StrahdParty.State40);
            g.SetQuestFlag(0x20);
            g.SetQuestFlag(0x3c);
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.Arrive(g, 8, 3));
            Assert.That((g.TestQuestFlag(0x20), g.TestQuestFlag(0x3c), g.TestQuestFlag(0x3d), g.Party[0].Status, Taken(g)[0].ToString()),
                        Is.EqualTo((0, 0, 1, 0, "Conversation(9)")));
        }

        // ---- world step -----------------------------------------------------------------------------------------------------

        [TestCase(1, 0, 0x00, 2, 0, 5, Description = "state 1 to 2, the type's wait")]
        [TestCase(2, 0, 0x00, 0, 0, 7, Description = "state 2 to 0, seven ticks")]
        [TestCase(0, 0, 0x00, 0, 1, 5, Description = "standing: the next frame")]
        [TestCase(0, 2, 0x80, 0, 0, 15, Description = "slow: three times the wait; frame 2 of 3 wraps")]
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
            Run(WorldStep.Step(g));
            Assert.That((m.State, m.Frame, (int)m.Timer, m.Flags & 0x08), Is.EqualTo((newState, newFrame, timer, 0)));
            Run(WorldStep.Step(g));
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
            Run(WorldStep.Step(g));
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
            DreamForge.Tests.World.TestWorld.RunClicking(g, g.Story.DispatchEvent());
            Assert.That((Said(g), g.TestQuestFlag(0x89), g.PendingStoryEvent), Is.EqualTo((new List<(int, int)> { (member, 0x292 + 20) }, 1, 0)));
            g.PendingStoryEvent = 9;
            DreamForge.Tests.World.TestWorld.RunClicking(g, g.Story.DispatchEvent());
            Assert.That(Said(g), Is.Empty);
        }

        [Test]
        public void NobodyAbleSaysNothingButTheRemarkIsUsed()
        {
            var g = WithParty(StrahdParty.Paralysed, StrahdParty.Dead, StrahdParty.Gone, StrahdParty.Paralysed);
            g.PendingStoryEvent = 9;
            Assert.That(Task.Run(() => DreamForge.Tests.World.TestWorld.RunClicking(g, g.Story.DispatchEvent())).Wait(5000), Is.True, "B080 fixed: the original looped for ever");
            Assert.That((Said(g), g.TestQuestFlag(0x89)), Is.EqualTo((new List<(int, int)>(), 1)));
        }

        [Test]
        public void TheFirstMemberMeetingTheConditionSpeaks()
        {
            var g = WithParty();
            g.Party[2].ClassIds[0] = 4;     // a mage: not condition 29
            g.Party[3].ClassIds[1] = 3;     // a cleric as second class
            g.PendingStoryEvent = 13;
            DreamForge.Tests.World.TestWorld.RunClicking(g, g.Story.DispatchEvent());
            Assert.That(Said(g), Is.EqualTo(new List<(int, int)> { (3, 0x292 + 27) }));
        }

        [TestCase(true, Description = "Irmgarde speaks")]
        [TestCase(false, Description = "without her nothing (the original read before the party)")]
        public void Event51IsIrmgardesLine(bool withIrmgarde)
        {
            var g = WithParty();
            if (withIrmgarde) g.Party[2] = new Character { Name = "IRMGARDE", Status = StrahdParty.Guest };
            g.PendingStoryEvent = 51;
            DreamForge.Tests.World.TestWorld.RunClicking(g, g.Story.DispatchEvent());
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
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdStory.ElfVision(g));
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
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdStory.PossessMember(g));
            var got = Enumerable.Range(0, 4).Where(i => (g.Party[i].Status & StrahdParty.Possessed) != 0).ToList();
            Assert.That((got, g.TestQuestFlag(0x3c), Taken(g).Single(e => e.Kind == GameEventKind.Conversation).ToString()),
                        Is.EqualTo((possessed == -1 ? new List<int>() : new List<int> { possessed }, 1, "Conversation(9)")));
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdStory.PossessMember(g));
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
            new SequenceRunner(StrahdStory.PlayScene(g, scene)).Advance(0, null);     // the choice comes first; after the endings the credits never return
            Assert.That(Taken(g).First().ToString(), Is.EqualTo($"Scene({played})"));
        }

        [Test]
        public void Scene7TakesThePartyToLevel11Once()
        {
            var g = WithParty();
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdStory.PlayScene(g, 7));
            Assert.That((g.Level, g.PartyX, g.PartyY, g.Facing, g.TestQuestFlag(0x25)), Is.EqualTo((0xb, Fx(2, 0x8000), Fx(0x41, 0x8000), 0x10e, 1)));
            Taken(g);
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdStory.PlayScene(g, 7));
            Assert.That(Taken(g), Is.Empty);
        }

        [Test]
        public void Scene9TurnsThePartyAndKeepsItsPlaceInTheCell()
        {
            var g = WithParty();
            g.PartyX = Fx(1, 0x1234);
            g.PartyY = Fx(9, 0x4321);
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdStory.SceneEffect(g, 9));
            Assert.That((g.PartyX, g.PartyY, g.Facing, g.Level), Is.EqualTo((Fx(0x15, 0x1234), Fx(0x2b, 0x4321), 0xb4, 3)));
        }

        [Test]
        public void TheEndingItemPlaysFilm10ThenTheCreditsEndTheProgramAndItStands()
        {
            var g = WithParty();
            var c = g.Party[0];
            for (int k = 0; k < StrahdItems.EndingRelics.Length; k++) c.Items[k] = StrahdItems.EndingRelics[k];
            c.Items[PartyInventory.SlotHand0] = 0x79;
            var runner = new SequenceRunner(StrahdItemUse.Use(g, 0, 0, -1, new Out<int>()));
            var events = new List<GameEvent>();
            var r = runner.Advance(0, null);
            for (int n = 0; r.Kind != RequestKind.Done && n < 2000 && !events.Any(e => e.Kind == GameEventKind.Exit); n++)
            {
                g.Input.Buttons = n % 2;                       // clicks through the film's placard (no film file here) and the credits
                r = runner.Advance(10, null);
                events.AddRange(Taken(g));
            }
            g.Input.Buttons = 0;
            Assert.That(events.Where(e => e.Kind == GameEventKind.Scene).Select(e => e.Value), Is.EqualTo(new[] { 10 }), "film 10, the ending");
            Assert.That(events.Where(e => e.Kind == GameEventKind.Exit).Select(e => e.Value), Is.EqualTo(new[] { 0 }), "the credits end the program with exit code 0");
            Assert.That(g.WorldActive, Is.EqualTo(0));
            for (int n = 0; n < 50; n++) r = runner.Advance(r.WaitTicks + 1, null);
            Assert.That(r.Kind, Is.EqualTo(RequestKind.Frame), "it never returns to the main loop");
            Assert.That(Taken(g), Is.Empty, "and posts nothing more");
        }

        // ---- the films in the game (stage "films and credits", area 4)

        // Every film is the same made-up one: black and a palette, then group 22's song (as the endings' last music).
        static void WithFilms(GameState g) =>
            g.FilmSource = n => new DreamForge.Tests.Films.AnmWriter(1)
                .Frame(DreamForge.Tests.Films.Anm.Clear(), DreamForge.Tests.Films.Anm.PaletteRamp())
                .Frame(DreamForge.Tests.Films.Anm.Music(22, 0)).ToStream();

        // PlayScene(scene) on the state's clock, without a click, for at most `ticks` ticks (`input` with the first step):
        // whether it ended and the events it posted.
        static (bool Done, List<GameEvent> Events) PlayOnClock(GameState g, int scene, int ticks, InputEvent[] input = null)
        {
            var runner = new SequenceRunner(StrahdStory.PlayScene(g, scene), g);
            var r = runner.Advance(0, input);
            for (int t = 0; r.Kind != RequestKind.Done && t < ticks; t++) r = runner.Advance(1, null);
            return (r.Kind == RequestKind.Done, Taken(g));
        }

        /// <summary>
        /// A film in the game plays from its file instead of the placard (it ends without a click), then cine_end: the play
        /// screen, the palette, the pointer and the clock come back, and after the film's own music the music from before.
        /// </summary>
        [TestCase(1)]
        public void AFilmInTheGamePlaysWithoutAClickAndGivesThePlayScreenAndTheMusicBack(int scene)
        {
            var g = WithParty();
            WithFilms(g);
            MusicPlayer.Play(g, 7, MusicPlayer.LevelSong);
            Taken(g);
            var (done, events) = PlayOnClock(g, scene, 2000);
            Assert.That(done, Is.True, "the film ends by itself (a placard waits for a click)");
            Assert.That((g.Screen.FullOpen, g.FilmPalette == null, g.FilmHidesPointer, g.Clock.Depth), Is.EqualTo((false, true, false, 0)), "cine_end: screen, palette, pointer, clock");
            Assert.That(events.Where(e => e.Kind == GameEventKind.PlayMusic).Select(e => e.Sound.Group), Is.EqualTo(new[] { 22, 7 }), "the film's music, then the music from before");
            Assert.That(events.Any(e => e.Kind == GameEventKind.Exit), Is.False, "no credits");
        }

        /// <summary>
        /// cine_story_closed: after an ending's film (10, or 11 without the living) the credits follow and the rest of cine_end
        /// never runs: the film's music plays on into them, the music from before does not come back, the clock stays held
        /// and the pointer hidden.
        /// </summary>
        [TestCase(0, 10)]
        [TestCase(0x4000, 11)]
        public void AnEndingsFilmLeadsIntoTheCreditsWithItsMusicAndNothingOfCineEndsRest(int status, int film)
        {
            var g = WithParty(status, status, status, status);
            WithFilms(g);
            MusicPlayer.Play(g, 7, MusicPlayer.LevelSong);
            Taken(g);
            var (done, events) = PlayOnClock(g, StrahdStory.EndingScene, 400);
            Assert.That(done, Is.False, "the credits run until a click or a key");
            Assert.That(events.Where(e => e.Kind == GameEventKind.Scene).Select(e => e.Value), Is.EqualTo(new[] { film }));
            Assert.That(g.ScreenPalette, Is.EqualTo(StrahdCredits.Palette), "the credits' screen");
            Assert.That(events.Where(e => e.Kind == GameEventKind.PlayMusic).Select(e => e.Sound.Group), Is.EqualTo(new[] { 22 }), "only the film's music; the music from before does not come back");
            Assert.That((g.Music.Group, g.Music.Playing), Is.EqualTo((22, true)), "the film's music plays on into the credits");
            Assert.That((g.Clock.Depth, g.FilmHidesPointer), Is.EqualTo((1, true)), "the clock stays held and the pointer hidden");
            Assert.That(g.FilmPalette, Is.Null, "the credits' palette took the film's place");
        }

        /// <summary>Escape in an ending's film still leads into the credits, which the Escape still held ends at once (DF-E155): the program ends.</summary>
        [Test]
        public void EscapeInTheEndingsFilmStillLeadsIntoTheCreditsAndTheProgramEnds()
        {
            var g = WithParty();
            WithFilms(g);
            var result = new Out<FilmResult>();
            var runner = new SequenceRunner(StrahdStory.PlayScene(g, StrahdStory.EndingScene, result), g);
            runner.Advance(0, new[] { InputEvent.KeyDown(Keyboard.ScanEsc) });
            runner.Advance(400, null);
            Assert.That(result.Value, Is.EqualTo(FilmResult.Aborted), "Escape ended the film");
            Assert.That(Taken(g).Where(e => e.Kind == GameEventKind.Exit).Select(e => e.Value), Is.EqualTo(new[] { 0 }), "the credits ran and ended the program");
        }

        /// <summary>The seed puzzle is also looked at when a marker falls with a pack instead of being put down by hand.</summary>
        [Test]
        public void AMarkerThatFallsWithAPackIsLookedAt()
        {
            var g = WithParty();
            g.Level = StrahdStoryItems.SeedPuzzleLevel;
            foreach (var (col, row) in new[] { (13, 19), (11, 21), (13, 23), (15, 21) }) g.Here.FloorItems.Add(new PlacedObject { Type = StrahdHooks.PuzzleMarker, Col = Fx(col, 0x8000), Row = Fx(row, 0x8000) });
            for (int k = 0; k < Character.ItemSlots; k++) g.Party[1].Items[k] = -1;
            g.Party[1].Items[3] = StrahdHooks.PuzzleMarker;
            StrahdParty.DropPack(g, 1);
            DreamForge.Tests.World.TestWorld.RunClicking(g, FloorItems.CheckDropped(g));
            Assert.That((g.TestQuestFlag(StrahdStoryItems.SeedPuzzleSolved), g.DropToCheck), Is.EqualTo((1, -1)));
        }

        [Test]
        public void VladislavLeavesWhenThePartyLeavesLevel5()
        {
            var g = WithParty();
            g.Party[1] = new Character { Name = "VLADISLAV", Status = StrahdParty.Guest };
            g.SetQuestFlag(0xc);
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.Teleported(g, 5));
            Assert.That((Said(g), g.Party[1].Status, g.TestQuestFlag(0xc)), Is.EqualTo((new List<(int, int)> { (1, 0x2fb) }, StrahdParty.Gone, 0)));
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.Teleported(g, 3));
            Assert.That(Said(g), Is.Empty);
        }

        /// <summary>RR story.txt irmgarde.k1.able, irmgarde.k1.down, irmgarde.edge 0x3fff and 0x4000 (here with her companion bit).</summary>
        [TestCase(0x80, true, Description = "irmgarde.k1.able")]
        [TestCase(0x3fff, true, Description = "irmgarde.edge 0x3fff")]
        [TestCase(0x4080, false, Description = "irmgarde.edge 0x4000: dead, she stays")]
        [TestCase(0x1080 | 0x4000, false, Description = "irmgarde.k1.down")]
        public void IrmgardeLeavesWhenTheTeleportReachesLevel11(int status, bool leaves)
        {
            var g = WithParty();
            g.Party[1] = new Character { Name = "IRMGARDE", Status = (ushort)status };
            g.SetQuestFlag(9);
            g.Level = 0xb;
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.Teleported(g, 3));
            Assert.That((g.PendingStoryEvent, g.Party[1].Status, g.TestQuestFlag(9)),
                        Is.EqualTo(leaves ? (0x49, StrahdParty.Gone, 0) : (0, status, 1)));
        }

        /// <summary>RR story.txt finale v0 i1 t2 down=0 q47=0 and q47=1; finale v3 i3 t3 down=1 with the three in separate slots.</summary>
        [TestCase(false, false, Description = "finale v0 i1 t2 down=0 q47=0")]
        [TestCase(false, true, Description = "finale v0 i1 t2 down=0 q47=1")]
        [TestCase(true, true, Description = "finale down=1: Irmgarde dead stays")]
        public void TheFinaleTakesTheCompanions(bool irmgardeDown, bool flag47)
        {
            var g = WithParty();
            g.Party[0] = new Character { Name = "VLADISLAV", Status = StrahdParty.Guest };
            g.Party[1] = new Character { Name = "IRMGARDE", Status = (ushort)(irmgardeDown ? 0x4800 : StrahdParty.Guest) };
            g.Party[2] = new Character { Name = "TATIAN", Status = StrahdParty.Guest };
            foreach (int f in new[] { 8, 9, 0xc }) g.SetQuestFlag(f);
            if (flag47) g.SetQuestFlag(0x47);
            DreamForge.Tests.World.TestWorld.RunClicking(g, StrahdWorld.EnterFinale(g));
            var status = g.Party.Select(m => (int)m.Status).ToArray();
            int[] flags = { 8, 9, 0xc, 0x13, 0x14, 0x17 };
            Assert.That((g.Level, g.PartyX, g.PartyY, g.Facing, g.PendingStoryEvent, status, flags.Select(f => g.TestQuestFlag(f)).ToArray()),
                        Is.EqualTo((0x18, Fx(0x26, 0x8000), Fx(0x37, 0x8000), 90, 0x11,
                                    new[] { 0x8000, irmgardeDown ? 0x4800 : 0x8000, 0x8000, 0 },
                                    irmgardeDown ? new[] { 0, 1, 0, 1, 0, 1 } : new[] { 0, 0, 0, 1, 1, 1 })));
        }

        [TestCase(5, 3, false, false, true, Description = "leaving level 5: Vladislav leaves, no sound")]
        [TestCase(3, 3, false, true, false, Description = "within a level: the sound")]
        [TestCase(5, 5, false, true, false, Description = "within level 5 Vladislav stays")]
        [TestCase(3, 4, true, true, false, Description = "from the exit gate's cell: the sound")]
        public void TheTeleportSoundsAndVladislavLeaves(int from, int to, bool gate, bool sound, bool leaves)
        {
            var g = WithParty();
            g.Party[1] = new Character { Name = "VLADISLAV", Status = StrahdParty.Guest };
            if (from != 3) DreamForge.Tests.World.TestWorld.RunClicking(g, LevelEntry.Enter(g, from));
            if (gate) g.Here.Fixtures.Add(Fixture(Fx(9, 0x8000), Fx(1, 0x8000), 0xad, 0));
            Taken(g);
            DreamForge.Tests.World.TestWorld.RunClicking(g, PartyMotion.Teleport(g, 1, 9, 4, 4, 0, to));
            SoundQueue.Flush(g);     // as the main loop's frame does
            var events = Taken(g);
            Assert.That((events.Any(e => e.Kind == GameEventKind.PlaySample && e.Sound.Sample == PartyMotion.TeleportSound), g.Party[1].Status == StrahdParty.Gone,
                         events.Any(e => e.Kind == GameEventKind.PartySays && e.Value == 0x2fb)), Is.EqualTo((sound, leaves, leaves)));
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
            foreach (var c in g.Party) c.HitPoints = c.MaxHitPoints = 10;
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
            Assert.That(g.Party.Select(c => (int)c.HitPoints), Is.All.InRange(8, 9), "move.c:285: each living member takes 1d2 (combat_damage_member)");
        }

        [Test]
        public void AHurtingMirrorRollsOnceForEachLivingMember()
        {
            int After(int deadMember)
            {
                var g = WithMirror(3, false);
                g.Here.Data.Header.Sky = 0xFF;                // no sky: the render does not seed the random numbers anew
                if (deadMember >= 0) g.Party[deadMember].Status = StrahdParty.Dead;
                var result = new Out<int>();
                FlowPump.Run(new SequenceRunner(StrahdMirrors.Touch(g, MirrorSlot, result), g), new List<string>());
                if (deadMember >= 0) g.Random.Next();       // the dead member's roll
                return g.Random.Next();
            }
            Assert.That(After(2), Is.EqualTo(After(-1)), "move.c:279-283: 1d2 for each member below dead, none for the dead");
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
