// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's conversations against the game's own scripts: every one reads whole and ends, whoever is in the party;
// the scroll opens once and closes; the row of figures who speak by turns; the picture drawn by lot; who speaks.
using System;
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
    public class StoneProphetConversationTests
    {
        static readonly GameProfile Prophet = StoneProphet.Profile;

        static byte[] Read(string name) => File.ReadAllBytes(GameData.Require(Prophet.Key, name));

        static GameState Started()
        {
            var g = GameWorld.Create(Prophet, LevelsFile.Open(GameData.Require(Prophet.Key, "LEVELS.DAT")), Read);
            StoneProphetFilmTests.Short(g);
            var saves = DataPaths.SaveFiles(GameData.Require(Prophet.Key, "INIT"), DataPaths.Folders(Prophet.Key, null));
            if (saves.Count == 0) Assert.Ignore("SAVE01/SAVE.DAT not found");
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Open(saves[0], Prophet.Saves)));
            while (g.Events.TryTake(out _)) { }
            return g;
        }

        static ProphetHooks Hooks(GameState g) => (ProphetHooks)g.Story;

        // Runs `sequence` with a player who clicks by chance and goes by the right button once `patience` waits are over; returns what it posted.
        static List<GameEvent> Play(GameState g, IEnumerable<Request> sequence, Random chance, int patience = 240)
        {
            var events = new List<GameEvent>();
            var runner = new SequenceRunner(sequence, g);
            var r = runner.Advance(0, null);
            for (int n = 0; r.Kind != RequestKind.Done; n++)
            {
                Assert.That(n, Is.LessThan(patience + 2000), $"conversation {g.Dialogue.Id:x} never ends");
                var (row, col) = chance.Next(4) == 0 ? (0x150, g.DialogueLayout.PortraitCols[chance.Next(4)] + 10) : (0xde + chance.Next(0x40), 0xb0);
                int button = n % 2 != 0 ? 0 : n > patience && n % 4 == 0 ? Mouse.ButtonRight : Mouse.ButtonLeft;
                r = runner.Advance(7, new[] { InputEvent.Pointer(button, col, row) });
                while (g.Events.TryTake(out var e)) events.Add(e);
            }
            g.Input.Buttons = 0;
            return events;
        }

        static int[] Scripts(GameState g) => Enumerable.Range(0, 0x40).Where(id =>
        {
            DialogueRules.LoadScript(g, id);
            return g.Dialogue.Script != null && g.Dialogue.Script.Length > 1;
        }).ToArray();

        /// <summary>Every script of the game is known to its last word, and ends: with the flags of the start and with some by chance, with a whole party and with one member.</summary>
        [Test]
        public void EveryConversationIsReadWholeAndEnds()
        {
            var ids = Scripts(Started());
            Assert.That(ids.Length, Is.EqualTo(48));
            foreach (int id in ids)
                for (int seed = id % 2; seed < 3; seed += 2 - id % 2)      // every other one with the start's flags, all with a member alone
                {
                    var g = Started();
                    var chance = new Random(1000 * id + seed);
                    if (seed > 0) for (int k = 0; k < 40; k++) g.SetQuestFlag(chance.Next(0x60));
                    if (seed > 1) for (int m = 1; m < GameState.PartySize; m++) g.Party[m].Status |= Character.StatusEmpty;
                    DialogueRules.LoadScript(g, id);
                    var words = g.Dialogue.Script;
                    Assert.DoesNotThrow(() => DialogueScript.Instructions(words, g.Dialogue.Rules.Script), $"script {id:x}");
                    Play(g, Conversation.Start(g, id), chance);
                    Assert.That((g.UiScreen, g.ScreenPalette, g.PaletteFadesOut - g.PaletteFadesIn, g.Screen.FullOpen, g.WorldActive),
                                Is.EqualTo((WorldClicks.ScreenView, SpellBookScreen.NoPalette, 0, false, 1)), $"conversation {id:x}, {seed}: the play screen is back");
                }
        }

        /// <summary>The scroll opens once in a conversation, however many pictures it shows, and is as large as the first one; it takes the same time for each size.</summary>
        [Test]
        public void TheScrollOpensOnceAndCloses()
        {
            var g = Started();
            var rules = g.Dialogue.Rules;
            var (open, close) = (rules.OpenField, rules.CloseField);
            var opened = new List<ScreenBox>();
            int closed = 0;
            rules.OpenField = (s, menu) => { opened.Add(s.Dialogue.Field); return open(s, menu); };
            rules.CloseField = s => { closed++; return close(s); };
            Play(g, Conversation.Start(g, 1), new Random(1));
            Assert.That((opened.Count, closed), Is.EqualTo((1, 1)));
            Assert.That((opened[0].W % 8, opened[0].W > 0 && opened[0].X + opened[0].W <= 0xa8, opened[0].H > 0 && opened[0].Y + opened[0].H < 0xde), Is.EqualTo((0, true, true)), $"{opened[0].X},{opened[0].Y} {opened[0].W}x{opened[0].H}");
        }

        /// <summary>The first line spoken stands on the screen while its voice plays, not only on the page drawn on: the scroll leaves the pages as it found them.</summary>
        [Test]
        public void TheSpokenLineIsShown()
        {
            var g = Started();
            var runner = new SequenceRunner(Conversation.Start(g, 2), g);
            runner.Advance(0, null);
            bool said = false;
            for (int n = 0; n < 400 && !said; n++)
            {
                runner.Advance(2, new[] { InputEvent.Pointer(0, 0xb0, 0xde) });
                while (g.Events.TryTake(out var e)) said |= e.Kind == GameEventKind.FigureSays;
            }
            Assert.That(said, "nobody spoke");
            var l = g.DialogueLayout;
            var full = g.Screen.Full;
            int letters = 0;
            for (int y = l.SpeechShowRow; y < l.SpeechShowRow + l.SpeechShowRows; y++)
                for (int x = l.SpeechShowCol; x < l.SpeechShowCol + l.SpeechShowCols; x++)
                    if (full.Px[y * full.Width + x] == l.TextColour) letters++;
            Assert.That(letters, Is.GreaterThan(500));
        }

        /// <summary>Four figures who stand together speak by turns; who is not there is left out, and each script knows its place in the row.</summary>
        [TestCase(true, false, new[] { 7, 0x1d, 7, 0xe, 0x16, 0x1d, 0x16, 0xe, 0x1d, 0x16, 7 })]
        [TestCase(false, false, new[] { 7, 0x1d, 7, 0xe, 0x1d, 0xe, 0x1d, 7 })]
        [TestCase(true, true, new[] { 7, 7, 0xe, 0x16, 0x16, 0xe, 0x16, 7 })]
        public void FiguresWhoStandTogetherSpeakByTurns(bool thirdThere, bool secondGone, int[] turns)
        {
            var g = Started();
            var hooks = Hooks(g);
            g.SetQuestFlag(0x2e);
            g.SetQuestFlag(0x37);
            if (thirdThere) g.SetQuestFlag(0x67);
            if (secondGone) g.SetQuestFlag(0x31);
            (hooks.SpeakerCol, hooks.SpeakerRow) = (0x1a, 0x1d);
            g.Dialogue.ChainPlace = 1;
            var heard = new List<int> { 7 };
            for (int id; (id = ProphetConversations.Next(g, heard[^1])) >= 0;) heard.Add(id);
            Assert.That(heard, Is.EqualTo(turns));

            var played = Play(g, ProphetConversations.Start(g, hooks, 0xe), new Random(3)).Where(e => e.Kind == GameEventKind.Conversation).Select(e => e.Value).ToArray();
            Assert.That(played.Take(3), Is.EqualTo(turns.Take(3)), "whoever is spoken to, the row begins with the same one");
        }

        /// <summary>Away from their place, or before both flags are on, the figure spoken to speaks alone.</summary>
        [TestCase(0x18, 0x1d, true)]
        [TestCase(0x1a, 0x1b, true)]
        [TestCase(0x1a, 0x1d, false)]
        public void AFigureAloneSpeaksForItself(int col, int row, bool flags)
        {
            var g = Started();
            var hooks = Hooks(g);
            g.SetQuestFlag(0x2e);
            if (flags) g.SetQuestFlag(0x37);
            (hooks.SpeakerCol, hooks.SpeakerRow) = (col, row);
            var played = Play(g, ProphetConversations.Start(g, hooks, 0xe), new Random(3)).Where(e => e.Kind == GameEventKind.Conversation).Select(e => e.Value).ToArray();
            Assert.That(played.First(), Is.EqualTo(0xe));
        }

        /// <summary>Of several pictures one is drawn that was not the last one; a single one is drawn each time and not remembered.</summary>
        [Test]
        public void ThePictureByLotIsNeverTheOneBefore()
        {
            var g = Started();
            var d = g.Dialogue;
            d.Script = new ushort[] { DialogueScript.DrawPictureRandom, 0, 3, 40, 11 };
            var seen = new HashSet<int>();
            var step = new Out<int>();
            for (int n = 0, last = -1; n < 60; n++, last = d.LastVariant)
            {
                d.Pc = 0;
                TestWorld.RunClicking(g, Conversation.Step(g, step));
                Assert.That(d.LastVariant, Is.Not.EqualTo(last).And.InRange(0, 2));
                seen.Add(d.LastVariant);
            }
            Assert.That(seen.Count, Is.EqualTo(3));
            d.Script[2] = 1;
            int before = d.LastVariant;
            for (int n = 0; n < 2; n++)
            {
                d.Pc = 0;
                TestWorld.RunClicking(g, Conversation.Step(g, step));
                Assert.That(d.LastVariant, Is.EqualTo(before));
            }
        }

        /// <summary>The scripts' conditions after the peoples: four more peoples, then the classes and the sexes, in this game's own order.</summary>
        [Test]
        public void TheConditionsAreThisGamesOwn()
        {
            var g = Started();
            var holds = g.Dialogue.Rules.Holds;
            var m = g.Party[0];
            var classes = new Dictionary<int, int> { [0x1e] = 0, [0x1f] = 2, [0x20] = 1, [0x21] = 4, [0x22] = 3, [0x23] = 5 };
            foreach (var (condition, c) in classes)
                for (int k = 0; k < 6; k++)
                {
                    m.ClassIds = new[] { 0xff, k, 0xff };
                    Assert.That(holds(g, m, condition), Is.EqualTo(k == c), $"{condition:x} class {k}");
                }
            for (int race = 0; race < 10; race++)
            {
                m.Race = race;
                Assert.That(Enumerable.Range(0x19, 4).Where(n => holds(g, m, n)), Is.EqualTo(race < 6 ? new int[0] : new[] { 0x19 + race - 6 }), $"race {race}");
            }
            for (int sex = 0; sex < 2; sex++)
            {
                m.Sex = sex;
                Assert.That((holds(g, m, 0x24), holds(g, m, 0x25)), Is.EqualTo((sex == 0, sex == 1)));
            }
        }

        /// <summary>The night of the scripts: from nine in the evening to four in the morning.</summary>
        [TestCase(3, true)]
        [TestCase(4, false)]
        [TestCase(20, false)]
        [TestCase(21, true)]
        public void TheScriptsKnowTheNight(int hour, bool night)
        {
            var g = Started();
            g.Clock.TimeOfDay = hour << 16;
            g.SetQuestFlag(0x5b);                   // this conversation refuses, after the hour was looked at
            Play(g, ProphetConversations.Start(g, Hooks(g), 3), new Random(1));
            Assert.That(g.TestQuestFlag(0x7f) != 0, Is.EqualTo(night));
        }
    }
}
