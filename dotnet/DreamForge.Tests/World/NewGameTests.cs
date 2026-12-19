// SPDX-License-Identifier: GPL-3.0-only
// The title's ways into the game on Strahd's real data (Games/Strahd/StrahdTitle, StrahdMainLoop.Main): a new game with a
// created party from the quick start save, and the smoke test title, continue (the list of saves), the game runs.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class NewGameTests
    {
        static GameProfile Strahd => StrahdsPossession.Profile;

        static (GameState g, SaveGame save) Fresh()
        {
            var levels = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            var g = GameWorld.Create(Strahd, levels, name => System.IO.File.ReadAllBytes(GameData.Require(Strahd.Key, name)));
            return (g, SaveGame.Open(GameData.RequireSave(Strahd.Key), Strahd.Saves));
        }

        // A test party as the creation would hand it: the quick start's two members as a mage and a cleric.
        static Character[] TestParty(SaveGame save)
        {
            var mage = save.Party[0].Copy();
            var cleric = save.Party[1].Copy();
            mage.Name = "TESTMAGE";
            cleric.Name = "TESTCLERIC";
            (mage.ClassIds[0], mage.ClassIds[1], mage.ClassIds[2], mage.Levels[0]) = (ItemRules.ClassMage, -1, -1, 1);
            (cleric.ClassIds[0], cleric.ClassIds[1], cleric.ClassIds[2], cleric.Levels[0]) = (ItemRules.ClassCleric, -1, -1, 1);
            foreach (var c in new[] { mage, cleric })
            {
                // as the creation hands them: no caster bits, an empty pack slot 0, the books filled by the creation
                (c.Caster, c.Items[0], c.BaseArmourClass) = (0, -1, 5);
                for (int i = 0; i < c.MageSpells.Length; i++) c.MageSpells[i] = c.PriestSpells[i] = 0x11;
            }
            return new[] { mage, cleric };
        }

        /// <summary>
        /// A new game: the quick start's level and place, the created party set up as new, the game clock 0, the first
        /// template's 30 hit points, game_init's 14:00, the title closed; the timed scripts then wait their 181 ticks.
        /// </summary>
        [Test]
        public void ANewGameStartsTheCreatedPartyAtTheStart()
        {
            var (g, save) = Fresh();
            g.MenuRequest = 1;                                                      // the title's menu row and a click stay with the title
            save.QuestFlags[0] = 0xFF;                                              // a flag in the first word, which main clears
            Mouse.ClickPush(g, 100, 100, 1);
            TestWorld.RunClicking(g, StrahdTitle.NewGame(g, save, TestParty(save)));
            Assert.That((g.Facing, g.QuestFlags[0] | g.QuestFlags[1] | g.QuestFlags[2] | g.QuestFlags[3]), Is.EqualTo((270, 0u)), "facing 270, the first four quest flag words clear");
            Assert.That((g.MenuRequest, WorldClicks.Pending(g)), Is.EqualTo((0, false)), "no menu request, no click from the title");
            Assert.That((g.Level, g.PartyX, g.PartyY), Is.EqualTo((save.Level, 4 << 16 | 0x8000, 4 << 16 | 0x8000)), "the original's start level and cell");
            Assert.That((g.Party[0].Name, g.Party[1].Name, g.Party[2].IsEmpty, g.Party[3].IsEmpty), Is.EqualTo(("TESTMAGE", "TESTCLERIC", true, true)), "the created party, two slots empty");
            Assert.That((g.Party[0].Items[0], g.Party[0].Caster, g.Party[1].Caster, g.Party[0].BaseArmourClass), Is.EqualTo((0xA6, 2, 1, 10)), "set up as new");
            Assert.That(g.Party[0].MageSpells.Count(b => b == 0), Is.EqualTo(13), "the mage's 13 starting spells");
            Assert.That(g.Party[0].MageSpells.Count(b => b == 0xFF), Is.EqualTo(g.Party[0].MageSpells.Length - 13), "and nothing else in the book");
            Assert.That((g.Clock.GameClock, g.NpcTemplates[0].HitPoints, g.NpcTemplates[0].MaxHitPoints), Is.EqualTo((0, 30, 30)), "the program's game clock and template hit points");
            Assert.That((g.Clock.TimeOfDay, g.PendingStoryEvent, g.Screen.FullOpen), Is.EqualTo((0xE0000, GameState.LoadStoryEvent, false)), "14:00, the start's story event, no title");

            var runner = new SequenceRunner(StrahdMainLoop.Loop(g), g);
            var r = runner.Advance(0, null);
            for (int t = 0; t < 120 && r.Kind != RequestKind.Done; t++) r = runner.Advance(1, null);
            Assert.That(g.TimedScriptPhase, Is.EqualTo(0), "the timed scripts have not run yet (the game clock started at 0)");
        }

        /// <summary>The data probe of the stage's lead (19.12.2026): the start save a new game takes is the game copy's own, byte for byte the quick start of SAVE01.</summary>
        [Test]
        public void TheStartSaveIsByteForByteTheQuickStart()
        {
            GameData.Require(Strahd.Key, "INIT");
            string start = TitleScreen.FindStartSave(Strahd.Key, null, StrahdTitle.Layout);
            Assert.That(start, Is.Not.Null, "a start save");
            Assert.That(System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(start)), Is.Not.EqualTo("SAVE01").IgnoreCase, "the game copy's own, not the save folder");
            Assert.That(System.IO.File.ReadAllBytes(start).SequenceEqual(System.IO.File.ReadAllBytes(GameData.RequireSave(Strahd.Key))), Is.True, "equal to SAVE01's");
        }

        /// <summary>Smoke test: the title (its pictures drawn), continue asks for the list of saves; the save loaded there starts the game, which runs.</summary>
        [Test]
        public void TitleContinueTheGameRuns()
        {
            var (g, save) = Fresh();
            var runner = new SequenceRunner(StrahdMainLoop.Main(g, save, new ProgramConfig { IntroDone = true }), g);
            (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (293, 100, 1);
            int mostCalls = 0;
            var r = runner.Advance(0, null);
            for (int t = 0; t < 300 && !g.LoadRequested; t++)
            {
                mostCalls = System.Math.Max(mostCalls, g.Screen.Full.Ops.Count);
                r = runner.Advance(1, null);
            }
            Assert.That(mostCalls, Is.GreaterThanOrEqualTo(6), "the title drawn: background, four logo pieces, the version");
            Assert.That((g.LoadRequested, g.Level), Is.EqualTo((true, -1)), "continue asks for a save, no game yet");

            // the list loads the save: the presentation starts the game anew from it (SimulationHost.Begin)
            var (g2, _) = Fresh();
            IEnumerable<Request> StartThenLoop()
            {
                yield return Request.Call(GameWorld.Start(g2, save));
                yield return Request.Call(StrahdMainLoop.Loop(g2));
            }
            var game = new SequenceRunner(StartThenLoop(), g2);
            var gr = game.Advance(0, null);
            for (int t = 0; t < 300 && gr.Kind != RequestKind.Done; t++) gr = game.Advance(1, null);
            Assert.That((gr.Kind != RequestKind.Done, g2.Level, g2.Clock.GameClock > 0), Is.EqualTo((true, save.Level, true)), "the game runs from the save");
        }
    }
}
