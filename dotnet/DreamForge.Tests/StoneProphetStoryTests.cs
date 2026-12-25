// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's remarks, companions and story rules with the game's files: what is said once and what by turns, the
// promises and the deeds, the rules of companions 8 and 5, the draughts, the walls' lines, the pictures
// of the strangers who speak, and the fields a save keeps of it.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetStoryTests
    {
        static readonly GameProfile Prophet = StoneProphet.Profile;

        static byte[] Read(string name) => File.ReadAllBytes(GameData.Require(Prophet.Key, name));

        static GameState New() => StoneProphetFilmTests.Short(GameWorld.Create(Prophet, LevelsFile.Open(GameData.Require(Prophet.Key, "LEVELS.DAT")), Read));

        static SaveGame Save()
        {
            var saves = DataPaths.SaveFiles(GameData.Require(Prophet.Key, "INIT"), DataPaths.Folders(Prophet.Key, null));
            if (saves.Count == 0) Assert.Ignore("SAVE01/SAVE.DAT not found");
            return SaveGame.Open(saves[0], Prophet.Saves);
        }

        static GameState Start()
        {
            var g = New();
            TestWorld.RunClicking(g, GameWorld.Start(g, Save()));
            g.PendingStoryEvent = 0;
            return g;
        }

        static ProphetHooks Hooks(GameState g) => (ProphetHooks)g.Story;
        static bool Flag(GameState g, int n) => g.TestQuestFlag(n) != 0;
        static bool[] Flags(GameState g, params int[] flags) => flags.Select(n => Flag(g, n)).ToArray();

        // Companion `n` in the second slot, alive.
        static void Join(GameState g, int n)
        {
            var c = g.Party[1] = g.NpcTemplates[n].Copy();
            c.Status = Companions.Guest;
            c.HitPoints = 10;
            g.SetQuestFlag(n);
        }

        /// <summary>A remark is made once, some every time, two by turns; what waited is gone, and a number nobody knows says nothing.</summary>
        [Test]
        public void RemarksComeOnceOrByTurns()
        {
            const int said = 0x96;
            var g = Start();
            foreach (int n in new[] { 1, 0x14, 0x15 }) g.ClearQuestFlag(said + n + (n == 1 ? 1 : 0));
            int Waits(int e)
            {
                g.PendingStoryEvent = e;
                int waits = TestWorld.RunClicking(g, g.Story.DispatchEvent());
                Assert.That(g.PendingStoryEvent, Is.EqualTo(0));
                return waits;
            }
            Assert.That((Waits(1) > 0, Flag(g, said + 2), Waits(1)), Is.EqualTo((true, true, 0)), "once");
            Assert.That((Waits(6) > 0, Waits(6) > 0), Is.EqualTo((true, true)), "every time");
            Assert.That((Waits(0), Waits(0x7f)), Is.EqualTo((0, 0)), "nothing waits");
            for (int turn = 0; turn < 4; turn++)
            {
                Assert.That(Waits(0x42), Is.GreaterThan(0));
                Assert.That(Flags(g, said + 0x14, said + 0x15), Is.EqualTo(new[] { turn % 2 == 0, turn % 2 != 0 }), $"turn {turn}");
            }
        }

        /// <summary>A remark with a voice stands until a click when no voice is heard, the sound option off or the voice missing; it was gone at once, and counted as made.</summary>
        [Test]
        public void ARemarkWithoutSoundWaitsForTheClick([Values(0, 1)] int sound)
        {
            var g = Start();
            g.Options.Sound = sound;
            if (sound != 0) g.Dialogue.VoiceSoundBase = 0x7000;
            var runner = new SequenceRunner(PartySay.Say(g, 1, 0x1a6, 0x57), g);
            runner.Advance(0, null);
            for (int n = 0; n < 40; n++) Assert.That(runner.Advance(5, null).Kind, Is.Not.EqualTo(RequestKind.Done), $"after {5 * n} ticks");
            runner.Advance(1, new[] { InputEvent.Pointer(Mouse.ButtonLeft, 160, 100) });
            runner.Advance(1, new[] { InputEvent.Pointer(0, 160, 100) });
            Assert.That(runner.Advance(1, null).Kind, Is.EqualTo(RequestKind.Done));
        }

        /// <summary>A remark goes with its voice; one that is German while the voice is English stands until the click.</summary>
        [Test]
        public void AGermanRemarkOutlastsItsVoice([Values] bool german)
        {
            var g = Start();
            g.Options.Sound = 1;
            g.Sound.SampleTicks = (file, n) => 20;
            if (german) g.Art.Words = new Dictionary<int, string> { [0x1a6] = "Eine Lampe." };
            var runner = new SequenceRunner(PartySay.Say(g, 1, 0x1a6, 0x57), g);
            runner.Advance(0, null);
            for (int n = 0; n < 40; n++) runner.Advance(1, null);
            Assert.That(runner.Advance(1, null).Kind == RequestKind.Done, Is.Not.EqualTo(german));
        }

        /// <summary>The moving picture of figure 99 stops with the voice of its German remark, at the first of its four, the mouth shut.</summary>
        [Test]
        public void AFigureStopsMovingWithTheVoiceOfItsGermanRemark()
        {
            var g = Start();
            g.Options.Sound = 1;
            g.Sound.SampleTicks = (file, n) => 60;
            g.Art.Words = new Dictionary<int, string> { [0x1a6] = "Eine Lampe." };
            var runner = new SequenceRunner(PartySay.Say(g, 99, 0x1a6, 0x57), g);
            runner.Advance(0, null);
            int[] Pictures(int ticks) => Enumerable.Range(0, ticks).Select(_ =>
            {
                runner.Advance(1, null);
                return g.Screen.Page.Ops[g.Screen.Page.Ops.Count - 1].Picture.Entry;
            }).Distinct().ToArray();
            Assert.That(Pictures(55), Has.Length.GreaterThan(1), "the voice speaks");
            Pictures(10);
            Assert.That(Pictures(100), Is.EqualTo(new[] { g.Story.SpeakerPicture(99).Value.Entry }), "the remark stands");
        }

        /// <summary>A promise given and not kept costs a deed, once; the deed that belongs to it makes up for it.</summary>
        [Test]
        public void PromisesAreSettled()
        {
            var g = New();
            var hooks = Hooks(g);
            ProphetStory.Settle(g, hooks);
            Assert.That((hooks.Deeds, ProphetStory.AnyDeed(g), ProphetStory.AnyPromiseBroken(g)), Is.EqualTo((0, false, false)));
            foreach (int flag in new[] { 0x5e, 0x5d, 0x51, 0x30, 0x2c, 0x2b, 0x3d }) g.SetQuestFlag(flag);
            for (int n = 0; n < 2; n++) ProphetStory.Settle(g, hooks);
            Assert.That(Flags(g, 0x4b, 0x4c, 0x4d, 0x4e, 0x4f), Is.EqualTo(new[] { true, false, false, false, true }));
            Assert.That((hooks.Deeds, ProphetStory.AnyPromiseBroken(g)), Is.EqualTo((-2, true)));
            for (int n = 0; n < 2; n++) ProphetStory.Deed(g, hooks, 6);
            Assert.That((hooks.Deeds, ProphetStory.AnyDeed(g), ProphetStory.AnyPromiseBroken(g)), Is.EqualTo((-1, true, true)), "a deed counts once");
            ProphetStory.Deed(g, hooks, 8);
            Assert.That(ProphetStory.AnyPromiseBroken(g), Is.False);
        }

        /// <summary>DF-E521: a fallen figure of type 0x17 is absent, and in level 0xc its flag is set, so promise 4 is not broken.</summary>
        [Test]
        public void TheFallOfType17SetsItsFlag([Values(0xc, 1)] int level)
        {
            var g = Start();
            var hooks = Hooks(g);
            TestWorld.RunClicking(g, PartyMotion.Teleport(g, 0, 0, 5, 5, 0, level));
            var m = new PlacedObject { Type = 0x17, Dead = true };
            g.Here.Monsters.Add(m);
            foreach (int flag in new[] { 0x5f, 0x48, 0x4f }) g.ClearQuestFlag(flag);
            g.SetQuestFlag(0x3d);
            TestWorld.RunClicking(g, hooks.FigureFell(g.Here.Monsters.Count - 1));
            ProphetStory.Settle(g, hooks);
            Assert.That((m.Dead, m.Absent, Flag(g, 0x4f)), Is.EqualTo((false, true, level != 0xc)));
        }

        /// <summary>A figure of type 0x36 has none of the bits that let a figure act; near the party it is gone all the same, and its event comes.</summary>
        [Test]
        public void Type36GoesWhenThePartyIsNear()
        {
            var g = Start();
            var type = g.TypeNumbered(ProphetFigures.Type36);
            var m = new PlacedObject { Type = ProphetFigures.Type36, Flags = type.Flags, Walk = FigureWalkState.Facing(0), Row = g.PartyY + 0x10000, Col = g.PartyX };
            g.Here.Monsters.Add(m);
            ProphetFigures.Step(g, g.Here.Monsters.Count - 1, out _);
            Assert.That((m.Absent, g.PendingStoryEvent), Is.EqualTo((true, 0x42)));
        }

        /// <summary>DF-E699, DF-E703: a jump ends the turning, wherever it leads; within the level a figure of type 0x36 is still waited for, another level ends that.</summary>
        [Test]
        public void AJumpEndsTheTurningAndLeavesTheWait([Values] bool sameLevel)
        {
            var g = Start();
            g.ViewSpin = 1;
            Hooks(g).Type36Until = g.Clock.Ticks + 0x10000;
            TestWorld.RunClicking(g, PartyMotion.Teleport(g, 0, 0, 0xa, 0x10, 0, sameLevel ? g.Level : 0x25));
            Assert.That((g.ViewSpin, Hooks(g).Type36Until != 0), Is.EqualTo((0, sameLevel)));
        }

        /// <summary>DF-E520: after its farewell companion 8's own flag is off everywhere; the others are set by the level.</summary>
        [Test]
        public void Companion8CanBeMetAgain([Values(1, 0x28)] int level)
        {
            var g = Start();
            g.Level = level;
            Join(g, 8);
            foreach (int flag in new[] { 0x3e, 0x3f, 0x2f, 0x40, 0x1c }) g.ClearQuestFlag(flag);
            TestWorld.RunClicking(g, g.Story.CompanionFarewell(1));
            bool itsLevel = level == 0x28;
            Assert.That(Flags(g, 8, 0x3e, 0x3f, 0x2f, 0x40, 0x1c), Is.EqualTo(new[] { false, !itsLevel, !itsLevel, itsLevel, itsLevel, itsLevel }));
        }

        /// <summary>DF-E522: on coming back to level 0xc there are as many draughts as were drunk, and they are counted anew.</summary>
        [Test]
        public void TheDraughtsAreAsManyAsWereDrunk([Values(0, 3, 7)] int drunk)
        {
            const int level = 0xc, draught = 0xa6;
            var g = Start();
            var hooks = Hooks(g);
            g.SetQuestFlag(0x75);
            TestWorld.RunClicking(g, PartyMotion.Teleport(g, 0, 0, 5, 5, 0, level));
            TestWorld.RunClicking(g, PartyMotion.Teleport(g, 0, 0, 5, 5, 0, 1));
            int before = g.Levels[level].FloorItems.Count(i => i.Type == draught);
            hooks.CleanAirDrunk = drunk;
            TestWorld.RunClicking(g, PartyMotion.Teleport(g, 0, 0, 5, 5, 0, level));
            Assert.That((g.Here.FloorItems.Count(i => i.Type == draught) - before, hooks.CleanAirDrunk), Is.EqualTo((drunk, 0)));
        }

        /// <summary>The rule of companion 5 after its time, unless it is gone.</summary>
        [Test]
        public void TheRuleOfCompanion5([Values] bool gone)
        {
            var g = Start();
            Join(g, 5);
            var c = g.Party[1];
            Assert.That(c.Race, Is.EqualTo(ProphetItems.DeadRace));
            c.HitPoints = 0;
            c.Status |= Companions.Dead | (gone ? Companions.Gone : 0);
            g.Story.MemberDied(1);
            TestWorld.RunClicking(g, Hooks(g).HourPassed(5));
            Assert.That((c.Status & Companions.Dead) != 0, "not yet");
            g.Clock.GameClock = Hooks(g).Companion5Due;
            TestWorld.RunClicking(g, Hooks(g).HourPassed(6));
            Assert.That(((c.Status & Companions.Dead) == 0, c.HitPoints), Is.EqualTo((!gone, gone ? 0 : 1)));
        }

        /// <summary>Whoever speaks and is no member has a picture that is drawn, whatever the walls around.</summary>
        [Test]
        public void StrangersHaveTheirPictures([Values(0x60, 99)] int speaker)
        {
            var g = Start();
            var picture = g.Story.SpeakerPicture(speaker);
            Assert.That(picture.HasValue);
            Assert.That(TestWorld.RunClicking(g, PartySay.Say(g, speaker, ProphetEvents.Lines + 1)), Is.GreaterThan(0));
        }

        /// <summary>A save keeps the count of the item used at its place, the tick of figure type 0x36's rule and the time of companion 5's.</summary>
        [Test]
        public void ASaveKeepsTheStorysTimes()
        {
            var g = Start();
            var hooks = Hooks(g);
            (hooks.UsedAtPlace, hooks.Type36Until, hooks.Companion5Due) = (2, 0x12345678, 0x0abcdef0);
            var files = new Dictionary<string, byte[]>(SaveGames.Files(g, "times"));
            var h = New();
            TestWorld.RunClicking(h, GameWorld.Start(h, SaveGame.Parse(files[SaveGames.SaveFile], Prophet.Saves)));
            Assert.That((Hooks(h).UsedAtPlace, Hooks(h).Type36Until, Hooks(h).Companion5Due), Is.EqualTo((2, 0x12345678u, 0x0abcdef0)));
        }

        /// <summary>The walls that speak: 0x4b lines, four of them for two walls each.</summary>
        [Test]
        public void EveryWallHasItsLine()
        {
            const int first = ProphetInventoryLayout.PlayText + 0x8d;
            Assert.That(new[] { 0, 1, 2, 0xc, 0xd, 0x1b, 0x1c, 0x30, 0x31, 0x32 }.Select(n => ProphetStory.WallLine(n) - first),
                        Is.EqualTo(new[] { 0, 0, 1, 0xb, 0xb, 0x19, 0x19, 0x2d, 0x2d, 0x2e }));
        }
    }
}
