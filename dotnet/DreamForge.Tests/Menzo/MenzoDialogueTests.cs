// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's conversations and story against the game's own scripts: every script reads whole and ends, whoever is in
// the party and whatever is answered; the companions come, go and are saved; the events, the talk before a fight, the fires.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoDialogueTests
    {
        static GameState Started()
        {
            var g = MenzoSaveTests.Started();
            while (g.Events.TryTake(out _)) { }
            return g;
        }

        static void Enter(GameState g, int level)
        {
            TestWorld.RunClicking(g, LevelEntry.Enter(g, level));
            while (g.Events.TryTake(out _)) { }
        }

        // Runs `sequence` with a player who clicks at a place of `at`, or at one by chance, and who goes by the right button once `patience` waits are over
        // (some answers lead back to themselves until a flag is set); returns the lines said.
        static List<(int Line, int Who)> Play(GameState g, IEnumerable<Request> sequence, Random chance = null, Func<(int Row, int Col)> at = null, int patience = 240)
        {
            var said = new List<(int, int)>();
            var runner = new SequenceRunner(sequence, g);
            var r = runner.Advance(0, null);
            for (int n = 0; r.Kind != RequestKind.Done; n++)
            {
                Assert.That(n, Is.LessThan(patience + 200), $"conversation {g.Dialogue.Id} never ends");
                var (row, col) = n % 2 == 0 && at != null ? at() : (g.Input.PointerRow, g.Input.PointerCol);
                if (n % 2 == 0 && chance != null) (row, col) = chance.Next(4) == 0 ? (0x150, g.DialogueLayout.PortraitCols[chance.Next(4)] + 10) : (0xde + chance.Next(0x40), 0x40);
                r = runner.Advance(7, new[] { InputEvent.Pointer(n % 2 != 0 ? 0 : n > patience ? Mouse.ButtonRight : Mouse.ButtonLeft, col, row) });
                while (g.Events.TryTake(out var e))
                    if (e.Kind == GameEventKind.PartySays) said.Add((e.Value, e.Member));
            }
            g.Input.Buttons = 0;
            return said;
        }

        static readonly int[] Scripts = Enumerable.Range(1, 15).Concat(Enumerable.Range(19, 8)).Concat(Enumerable.Range(30, 7)).Append(50).ToArray();

        // The level where a conversation is held that changes something in it: with a figure, or with the picture on the wall.
        static int Level(int id)
        {
            switch (id)
            {
                case 9: return 30;
                case 15: return 47;
                case MenzoConversations.OfPicture:
                    var file = LevelsFile.Open(GameData.Require(Menzoberranzan.Profile.Key, "LEVELS.DAT"));
                    var layout = Menzoberranzan.Profile.Levels;
                    return Enumerable.Range(0, Menzoberranzan.Profile.LevelCount).Single(n =>
                        file.ReadLevel(n, layout).Records.Any(r => r.Kind == layout.PictureKind && (r.Overlay >> 8 & 0xff) == MenzoScreen.Clicks.StoryPicture));
                default: return 4;
            }
        }

        /// <summary>Every script of the game is known to its last word, and ends: with four members and the flags of the start, and with two and some flags by chance.</summary>
        [Test]
        public void EveryConversationIsReadWholeAndEnds()
        {
            foreach (int id in Scripts)
                foreach (int seed in new[] { 0, 2 })
                {
                    var g = Started();
                    Enter(g, Level(id));
                    var chance = new Random(1000 * id + seed);
                    if (seed > 0)
                    {
                        for (int k = 0; k < 40; k++) g.SetQuestFlag(chance.Next(0x60));
                        g.Party[0].Status = g.Party[3].Status = 0;
                    }
                    DialogueRules.LoadScript(g, id);
                    var words = g.Dialogue.Script;
                    Assert.DoesNotThrow(() => DialogueScript.Instructions(words, g.Dialogue.Rules.Script), $"script {id}");
                    Play(g, Conversation.Start(g, id), chance);
                    Assert.That((g.UiScreen, g.ScreenPalette, g.PaletteFadesOut - g.PaletteFadesIn, g.Screen.FullOpen, g.Screen.PageOpen, g.WorldActive),
                                Is.EqualTo((WorldClicks.ScreenView, SpellBookScreen.NoPalette, id == 0x1a ? 1 : 0, false, false, 1)), $"conversation {id}, {seed}: the play screen is back");
                }
        }

        // Talks to `id` until the companion called `name` is with the party.
        static void Join(GameState g, int id, string name)
        {
            for (int seed = 0; seed < 40; seed++)
            {
                Play(g, Conversation.Start(g, id), new Random(seed));
                if (MenzoConversations.Find(g, name) >= 0) return;
            }
            Assert.Fail($"{name} never joins");
        }

        /// <summary>A companion joins, is there after saving and loading, and takes its leave: flag, words and place in the world.</summary>
        [Test]
        public void ACompanionJoinsIsSavedAndLeaves()
        {
            var g = Started();
            g.SetQuestFlag(0x16);                       // it comes along once the fires are out
            for (int m = 0; m < GameState.PartySize; m++) g.OpenContainers[m] = new OpenContainer { Kind = 3, Type = 0x28, State = 1, Item = 0x28 };
            Enter(g, 0);
            Assert.That(g.Here.Monsters.Any(m => m.Type == 0x33 && !m.Absent), Is.True);
            Join(g, 2, "BALDASSAR");
            Assert.That(g.TestQuestFlag(0), Is.EqualTo(1));
            Assert.That(g.OpenContainers[MenzoConversations.Find(g, "BALDASSAR")], Is.EqualTo(OpenContainer.Closed), "nothing of the member of before is open");
            Assert.That(g.Here.Monsters.Where(m => m.Type == 0x33).All(m => m.Absent), Is.True, "it stands there no more");
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 3, "with"), Is.True);
            var h = MenzoSaveTests.Loaded(store, 3);
            int slot = MenzoConversations.Find(h, "BALDASSAR");
            Assert.That((slot, h.TestQuestFlag(0)), Is.EqualTo((MenzoConversations.Find(g, "BALDASSAR"), 1)));
            Assert.That(h.QuestFlags, Is.EqualTo(g.QuestFlags));
            while (h.Events.TryTake(out _)) { }
            Assert.That(Play(h, h.Story.CompanionFarewell(slot)), Is.EqualTo(new[] { (408, slot) }));
            Assert.That((h.TestQuestFlag(0), h.TestQuestFlag(10)), Is.EqualTo((0, 0)));
            h.Party[slot].Status |= ItemRules.StatusDead;
            Assert.That(Play(h, h.Story.CompanionFarewell(slot)), Is.Empty, "the dead say nothing");
            Assert.That(h.TestQuestFlag(10), Is.EqualTo(1));
        }

        /// <summary>DF-E405: a companion disguised with the party, left behind and taken along again, shows the face it had.</summary>
        [Test]
        public void ADisguisedCompanionComesBackWithTheSameFace()
        {
            var g = Started();
            Enter(g, 0);
            g.SetQuestFlag(0x16);
            Join(g, 2, "BALDASSAR");
            Play(g, g.Story.PlayScene(0x18));
            int slot = MenzoConversations.Find(g, "BALDASSAR");
            int face = g.Party[slot].DisguisePortrait;
            Assert.That(face, Is.Not.Zero);
            Companions.StoreTemplate(g, slot);
            g.Party[slot].Status = ItemRules.StatusGone;
            Join(g, 2, "BALDASSAR");
            Assert.That(g.Party[MenzoConversations.Find(g, "BALDASSAR")].DisguisePortrait, Is.EqualTo(face));
        }

        /// <summary>A conversation that begins in silence leaves the level its own music at the usual volume.</summary>
        [Test]
        public void TheLevelsMusicComesAfterAConversationInSilence()
        {
            var g = Started();
            Enter(g, 0);
            MusicPlayer.Stop(g);
            int heard = MusicState.None;
            Play(g, Conversation.Start(g, 2), new Random(1), () => { if (heard == MusicState.None && g.Dialogue.MenuActive) heard = g.Music.Group; return (0xe0, 0x40); });
            Assert.That(heard, Is.Not.EqualTo((int)g.Here.Data.Header.Music), "the conversation has music of its own");
            Assert.That((g.Music.Group, g.Music.Song, g.Music.Volume), Is.EqualTo(((int)g.Here.Data.Header.Music, MusicPlayer.LevelSong, MenzoMusic.StartVolume)));
        }

        /// <summary>The first conversation after the credits, which leave the fades in one ahead, comes out of the dark.</summary>
        [Test]
        public void AConversationIsSeenAfterTheCredits()
        {
            var g = Started();
            Enter(g, 0);
            int before = g.PaletteFadesIn = g.PaletteFadesOut + 1;
            bool? seen = null;                          // at the first answers; the end goes dark again
            Play(g, Conversation.Start(g, 2), new Random(1), () =>
            {
                if (g.UiScreen == Conversation.ScreenConversation && g.Dialogue.MenuActive) seen ??= g.PaletteFadesIn > before && g.PaletteFadesIn >= g.PaletteFadesOut;
                return (0xe0, 0x40);
            });
            Assert.That(seen, Is.True);
        }

        /// <summary>Class and people decide what a newcomer casts without a book: the place of the first spell and how many.</summary>
        [TestCase(1, 3, 4, 0, 4, 2)]            // a paladin
        [TestCase(0, 5, 3, 0, 6, 5)]            // a thief beside another class
        [TestCase(2, 0xff, 0xff, 0, 9, 1)]      // a ranger
        [TestCase(0, 0xff, 0xff, 4, 11, 1)]     // a dwarf
        [TestCase(0, 0xff, 0xff, 5, 12, 1)]     // an elf
        [TestCase(0, 0xff, 0xff, 8, 13, 4)]     // of the city
        [TestCase(0, 0xff, 0xff, 0, 0, 0)]
        public void ANewcomerCastsWhatItWasBornWith(int class0, int class1, int class2, int race, int first, int count)
        {
            var g = Started();
            var c = g.Party[3];
            c.ClassIds[0] = class0;
            c.ClassIds[1] = class1;
            c.ClassIds[2] = class2;
            c.Race = (byte)race;
            c.Caster = 0;
            Array.Fill(c.MageSpells, (byte)0xff);
            MenzoConversations.Joined(g, 3, 0);
            int row = 6 * 18;
            Assert.That(Enumerable.Range(0, c.MageSpells.Length).Where(i => c.MageSpells[i] == 0x11), Is.EqualTo(Enumerable.Range(row + first, count)));
            Assert.That(c.Caster & 8, Is.EqualTo(count > 0 ? 8 : 0));
        }

        /// <summary>Companion 7: after the blow of one type, whomever it hits, its rule runs: line, flags, slot and figure.</summary>
        [Test]
        public void TheRuleOfCompanion7RunsAfterTheBlowOfOneType()
        {
            var g = Started();
            Enter(g, 4);
            g.Party[3].Name = MenzoConversations.Companion7;
            g.Party[3].Status = MenzoSight.StatusCompanion;
            g.SetQuestFlag(9);
            var other = new PlacedObject { Type = 0xc };
            Play(g, g.Story.BlowLanded(other, 1));
            Assert.That(MenzoConversations.Find(g, MenzoConversations.Companion7), Is.EqualTo(3));
            int before = g.Here.Monsters.Count(m => m.Type == 4 && !m.Absent);
            Assert.That(Play(g, g.Story.BlowLanded(new PlacedObject { Type = 0xd }, 1)), Is.EqualTo(new[] { (739, 3) }));
            Assert.That((g.Party[3].Status, g.TestQuestFlag(9), g.TestQuestFlag(0x13)), Is.EqualTo((ItemRules.StatusGone, 0, 1)));
            Assert.That(g.Here.Monsters.Count(m => m.Type == 4 && !m.Absent), Is.EqualTo(before + 1));
            Assert.That(g.Here.Monsters.Any(m => m.Type == MenzoScenes.Companion7Figure && !m.Absent), Is.False);
        }

        /// <summary>The events: said once or again, by whom, and not where the story has passed them.</summary>
        [Test]
        public void TheEventsAreSaidOnceOrAgain()
        {
            var g = Started();
            int[] Say(int e)
            {
                g.PendingStoryEvent = e;
                var said = Play(g, g.Story.DispatchEvent()).Select(s => s.Line - 948).ToArray();
                Assert.That(g.PendingStoryEvent, Is.Zero);
                return said;
            }
            Assert.That((Say(2).Single(), Say(2).Length), Is.EqualTo((4, 0)), "once");
            Assert.That((Say(0xa).Single(), Say(0xa).Single()), Is.EqualTo((0x12, 0x12)), "again");
            Assert.That((Say(7), Say(7)), Is.EqualTo((new[] { 0xe, 0xf }, new int[0])));
            Assert.That(Say(0x10).Single(), Is.EqualTo(0x18));
            g.SetQuestFlag(0x16);
            Assert.That(Say(0x10), Is.Empty, "after the fires");
            Assert.That(Say(9), Is.Empty);
            g.SetQuestFlag(0x22);
            Assert.That(Say(9).Single(), Is.EqualTo(0x11));
            Assert.That(Say(GameState.LoadStoryEvent), Is.Empty);
            foreach (var c in g.Party) c.ClassIds[0] = ItemRules.ClassFighter;
            g.Party[2].ClassIds[0] = ItemRules.ClassThief;
            g.PendingStoryEvent = 6;
            Assert.That(Play(g, g.Story.DispatchEvent()), Is.EqualTo(new[] { (948 + 0xc, 2) }), "the thief knows");
        }

        /// <summary>DF-E404: the halfling feels the stone in its level, near in both directions, once.</summary>
        [Test]
        public void TheHalflingFeelsTheStone()
        {
            var g = Started();
            Enter(g, 0x21);
            g.Party[3].Name = MenzoConversations.Halfling;
            g.Party[3].Status = MenzoSight.StatusCompanion;
            var stone = g.Here.FloorItems.First(i => i.Type == 0x17b);
            void Stand(int cols, int rows) => (g.PartyX, g.PartyY) = (stone.Col + (cols << 16), stone.Row + (rows << 16));
            Stand(0, 11);
            Assert.That(Play(g, g.Story.CellEntered()), Is.Empty);
            Stand(11, 0);
            Assert.That(Play(g, g.Story.CellEntered()), Is.Empty);
            Stand(10, 10);
            Assert.That(Play(g, g.Story.CellEntered()), Is.EqualTo(new[] { (0x22b, 3) }));
            Assert.That(Play(g, g.Story.CellEntered()), Is.Empty);
        }

        /// <summary>Whoever has heard the remark on an item left behind still hears the one on item 0x156, and the other way round (DF-E686).</summary>
        [Test]
        public void TwoRemarksDoNotShutEachOtherOut([Values] bool leftFirst)
        {
            var g = Started();
            int Said(bool left)
            {
                g.PendingStoryEvent = 0x28;
                return Play(g, left ? MenzoEvents.ItemLeft(g) : g.Story.DispatchEvent()).Count;
            }
            Assert.That((Said(leftFirst), Said(!leftFirst), Said(leftFirst), Said(!leftFirst)), Is.EqualTo((1, 1, 0, 0)));
        }

        /// <summary>A figure that can be talked to or fought goes after the talk and attacks after the other answer.</summary>
        [TestCase(0x60, true)]
        [TestCase(0x90, false)]
        [TestCase(0xb0, false)]
        public void AFigureIsTalkedToOrFought(int col, bool talk)
        {
            const int type = 0x5b;
            var g = Started();
            var figures = (ITriggerHooks)g.Story;
            Play(g, figures.CreateFigure(type, 3, 3));
            var m = g.Here.Monsters.First(f => f.Type == type);
            int index = g.Here.Monsters.IndexOf(m);
            Assert.That(g.Story.PointerTarget(WorldClicks.SightFigure, index), Is.EqualTo(2));
            if (col == 0x90)       // beside both buttons: the question stays
            {
                var runner = new SequenceRunner(MenzoEvents.TalkOrFight(g, type), g);
                for (int n = 0; n < 50; n++) runner.Advance(5, new[] { InputEvent.Pointer(n % 2, col + 8, 0xd0) });
                Assert.That((g.Screen.PageOpen, (int)m.Type), Is.EqualTo((true, type)));
                return;
            }
            var said = Play(g, MenzoEvents.TalkOrFight(g, type), at: () => (0xd0, col + 8));
            Assert.That(said.Select(s => s.Line - 1056), Is.EqualTo(talk ? new[] { 4, 5 } : new[] { 3 }));
            Assert.That(said.Last().Who, Is.EqualTo(32));
            Assert.That((m.Absent, (int)m.Type), Is.EqualTo(talk ? (true, 0x28) : (false, 6)));
        }

        /// <summary>The disguise and the pictures of the fires put out last through saving and loading.</summary>
        [Test]
        public void TheDisguiseAndThePutOutFiresAreSaved()
        {
            var g = Started();
            Enter(g, 0);
            Play(g, g.Story.PlayScene(0x18));
            var faces = g.Party.Select(c => (c.Status & 0x20, c.DisguisePortrait)).ToArray();
            Assert.That(faces.Count(f => f.Item1 != 0), Is.EqualTo(g.Party.Count(c => (c.Status & ItemRules.StatusGone) == 0)));

            WallType Burning(GameState s) => s.Here.Data.Header.WallTypes[0x33];
            int cell = Array.FindIndex(g.Here.Data.Cells, c => c.WallType == 0x33);
            Assert.That(cell, Is.GreaterThanOrEqualTo(0));
            Assert.That(Burning(g).Faces.Any(f => f.LowerLeft >= 90 && f.LowerLeft % 5 != 4), Is.True);
            var column = g.Rays.Columns[0];
            g.Rays.Level = 0;
            column.Cell = cell;
            column.Height = 0xc0;
            g.Rays.Columns[0] = column;
            PartyInventory.Put(g, 1, PartyInventory.SlotHand0, 0x73, 1);
            g.PendingStoryEvent = 0;
            Play(g, g.Story.UseItem(1, 0, -1, new Out<int>()));
            Assert.That(g.Party[1].Items[PartyInventory.SlotHand0], Is.EqualTo(0x72));
            Assert.That(Burning(g).Faces.Any(f => f.LowerLeft >= 90 && f.LowerLeft % 5 != 4), Is.False);
            Assert.That((g.TestQuestFlag(0x16), g.PendingStoryEvent), Is.EqualTo((0, 0)), "others still burn");

            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 3, "out"), Is.True);
            var h = MenzoSaveTests.Loaded(store, 3);
            Assert.That(h.Party.Select(c => (c.Status & 0x20, c.DisguisePortrait)), Is.EqualTo(faces));
            Assert.That(Burning(h).Faces, Is.EqualTo(Burning(g).Faces));
        }
    }
}
