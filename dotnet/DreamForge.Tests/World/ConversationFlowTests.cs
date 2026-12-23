// SPDX-License-Identifier: GPL-3.0-only
// A conversation as a sequence (Simulation.Conversation; revenloft-re src/game/script/dialogue.c script_step,
// dialogue_run_timers, dialogue_play, party_npc_join, dialogue_start_encounter) and the play screen drawn again with its
// world step (ViewRedraw, view_redraw_screen, src/app/code2/main.c:130): the screen's opcodes, the sub-script and its
// wait, the timers, the film, a companion joining into a free slot or in place of a chosen member or not at all
// (DF-E16), a story exit with the template, the consequences, and the world standing while the screen is redrawn at
// the end of a conversation. Each sequence runs on the game state and is checked by an effect only it has.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.World
{
    public class ConversationFlowTests
    {
        static ushort[] W(string s) => s.Split(' ').Select(w => (ushort)(w.StartsWith("0x") ? System.Convert.ToInt32(w.Substring(2), 16) : int.Parse(w))).ToArray();

        static Character Member(string name, int status)
        {
            var c = new Character { Name = name, Status = status, ClassIds = new[] { 0, -1, -1 }, Levels = new[] { 3, 0, 0 }, HitPoints = 20, MaxHitPoints = 20 };
            for (int k = 0; k < Character.ItemSlots; k++) c.Items[k] = -1;
            return c;
        }

        // The movement test world with the conversation screen's layout, the combat tables, four members and ten templates.
        static GameState World(params (string name, int status)[] party)
        {
            var g = MonsterTests.World(16, 16);
            g.DialogueLayout = StrahdDialogueLayout.Layout;
            g.Combat = StrahdCombat.Tables;
            g.SetItemTables(StrahdItems.Tables);
            for (int j = 0; j < 4; j++) g.Party[j] = j < party.Length ? Member(party[j].name, party[j].status) : Member("", Character.StatusEmpty);
            g.NpcTemplates = StrahdConversations.Named.Select(n => Member(n.Name, 0)).ToArray();
            return g;
        }

        // One instruction of script <paramref name="words"/> from word 0 on the game state, answering each wait with a click.
        static int Step(GameState g, string words)
        {
            g.Dialogue.Script = W(words);
            g.Dialogue.Pc = 0;
            var step = new Out<int>();
            RunClicking(g, Conversation.Step(g, step));
            return step.Value;
        }

        static List<GameEvent> Events(GameState g)
        {
            var list = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) list.Add(e);
            return list;
        }

        // ---- a conversation from a click on its figure to its end (the game's data) ----

        /// <summary>
        /// The quick start in level 9 next to Strahd's prisoner (script 15): a click on the figure, the player choosing the
        /// first answer each time. Anshelm joins in the first empty slot, the script's flags are set, the figure leaves,
        /// and world, screen and clock are as before.
        /// </summary>
        [Test]
        public void AClickOnAFigureRunsItsConversationToTheEnd()
        {
            var g = QuickStart();
            RunClicking(g, g.EnterLevel(9));
            g.PartyX = Fx(22, 0x8000);
            g.PartyY = Fx(66, 0x8000);
            Events(g);
            int figure = g.Here.Monsters.FindIndex(m => m.Type == 0x31);
            int depth = g.Clock.Depth;
            var handled = new Out<int>();
            var runner = new SequenceRunner(g.Story.SpriteClicked(1, figure, 1, handled), g);
            int waits = 0;
            const int AnswerRow = 0xdd + 2, AnswerCol = 0x50;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; waits++)
            {
                if (waits > 500) Assert.Fail("the conversation never ends");
                r = runner.Advance(5, new[] { InputEvent.Pointer(waits % 2, AnswerCol, AnswerRow) });
            }
            var events = Events(g);
            Assert.That(handled.Value, Is.EqualTo(1));
            Assert.That(events.First().ToString(), Is.EqualTo("Conversation(15)"));
            Assert.That(events.Count(e => e.Kind == GameEventKind.FigureSays), Is.GreaterThanOrEqualTo(2), "the figure's lines");
            Assert.That((g.Party[2].Name, g.Party[2].Status), Is.EqualTo(("ANSHELM", Companions.Guest)), "op 5: the first empty slot");
            Assert.That((g.TestQuestFlag(0x23), g.TestQuestFlag(0xa)), Is.EqualTo((1, 1)));
            Assert.That(g.Here.Monsters[figure].Absent, Is.True, "op 22: the prisoner leaves the level");
            Assert.That((g.WorldActive, g.UiScreen, g.Screen.FullOpen, g.Clock.Depth), Is.EqualTo((1, WorldClicks.ScreenView, false, depth)));
        }

        // ---- the screen's opcodes ----

        [Test]
        public void ASubScriptsFrameWaitsFourTicksAndMarksTheFrame()
        {
            var g = World(("A", 0));
            g.Screen.Pages.Open();
            g.Dialogue.MenuActive = true;
            g.Dialogue.Script = W("18 3 27 17 7");
            var step = new Out<int>();
            var runner = new SequenceRunner(Conversation.Step(g, step), g);
            var first = runner.Advance(0, null);
            Assert.That((first.Kind, first.WaitTicks, g.Dialogue.InCall), Is.EqualTo((RequestKind.Frame, 4, true)), "op 17 inside op 18");
            g.Clock.FrameMark = 0;
            Assert.That(runner.Advance(4, null), Is.SameAs(Request.Done));
            Assert.That((g.Clock.FrameMark, g.Dialogue.Pc, g.Dialogue.InCall, step.Value), Is.EqualTo((g.Clock.Ticks, 2, false, DialogueState.StepContinue)),
                        "the frame marked after the wait, the counter back behind op 18");
        }

        [Test]
        public void ASubScriptsFrameWaitsFromTheConversationsLastMarkThroughThePolls()
        {
            var g = World(("A", 0));
            g.Screen.Pages.Open();
            g.Dialogue.MenuActive = true;
            g.Dialogue.Script = W("18 3 27 17 7");
            g.Clock.Ticks = 100;
            g.Dialogue.FrameMark = 90;      // the mark of an earlier op 17; a one-tick poll since cleared the clock's
            g.Clock.FrameMark = 0;
            var runner = new SequenceRunner(Conversation.Step(g, new Out<int>()), g);
            Assert.That(runner.Advance(0, null), Is.SameAs(Request.Done), "4 ticks from tick 90 have passed: no wait, as in the original");
            Assert.That(g.Dialogue.FrameMark, Is.EqualTo(100u), "the new mark");
        }

        [Test]
        public void ADueTimerRunsItsScriptAndIsDueAgainAPeriodLater()
        {
            var g = World(("A", 0));
            g.Dialogue.Script = W("27 10 5 7 10 6 7");
            g.Clock.Ticks = 100;
            g.Dialogue.Timers[0] = new DialogueTimer { Script = 1, Period = 20, Due = 99 };
            g.Dialogue.Timers[1] = new DialogueTimer { Script = 4, Period = 20, Due = 100 };
            for (int k = 2; k < 5; k++) g.Dialogue.Timers[k].Script = -1;
            g.Dialogue.Pc = 9;
            Run(Conversation.RunTimers(g));
            Assert.That((g.TestQuestFlag(5), g.TestQuestFlag(6)), Is.EqualTo((1, 0)), "due after tick 99, not yet after tick 100");
            Assert.That((g.Dialogue.Timers[0].Due, g.Dialogue.Timers[1].Due, g.Dialogue.Pc), Is.EqualTo((120, 100, 9)));
        }

        [Test]
        public void Op36PlaysTheFilmAndEndsTheConversation()
        {
            var g = World(("A", 0));
            g.Screen.Pages.Open();
            Assert.That(Step(g, "36 1"), Is.EqualTo(DialogueState.StepEnd));
            Assert.That((g.Dialogue.Done, g.TestQuestFlag(0x2b), g.Screen.FullOpen), Is.EqualTo((true, 1, false)), "film 1's effect; the film cleared the conversation's pages");
            Assert.That(Events(g).Select(e => e.ToString()), Does.Contain("Scene(1)"));
        }

        [Test]
        public void TheOtherOpcodesGiveTakeSoundAndPlay()
        {
            var g = World(("A", 0));
            g.Dialogue.ScriptSoundBase = 100;
            g.Dialogue.Answers[1].TextId = 7;
            Step(g, "4 55 5");
            Assert.That((g.Dialogue.Answers[1].TextId, g.Dialogue.Pc), Is.EqualTo((7, 3)), "op 4, answer 5: DF-E19");
            Step(g, "4 55 1");
            Assert.That(g.Dialogue.Answers[1].TextId, Is.EqualTo(55));
            Events(g);
            Step(g, "28 3");
            Step(g, "28 5");
            Assert.That(Events(g).Select(e => e.ToString()), Is.EqualTo(new[] { "PlaySample(sample 105 of RES6 at volume 255)" }), "sound 3 is skipped; snd_sfx_play, not queued");
            g.Dialogue.Id = StrahdConversations.SkipsMusic;
            Assert.That((Step(g, "29 6"), g.Dialogue.Pc, Events(g).Count), Is.EqualTo((0, 2, 0)), "no music in conversation 0x1a");
            g.Dialogue.Id = 3;
            Step(g, "29 6");
            Assert.That(Events(g).Select(e => e.ToString()), Is.EqualTo(new[] { "PlayMusic(music group 6 song 1 at volume 55, tempo 100, faded in over 2500 ms)" }),
                        "no music played, so there is no fade to wait for; tempo 100 and volume 0x37, group 6's song 1 faded in (dialogue.c:666-669)");
            Step(g, "6 0x55");
            Assert.That(g.HeldItem, Is.EqualTo(0x55), "op 6 onto the empty cursor");
            Step(g, "40 0x55");
            Assert.That(g.HeldItem, Is.EqualTo(-1), "op 40 takes it");
        }

        // ---- companions joining ----

        [Test]
        public void ACompanionJoinsInAFreeSlotWithoutAChoice()
        {
            var g = World(("A", 0), ("B", 0));
            Step(g, "5 6");
            Assert.That((g.Party[2].Name, g.Party[2].Status, g.Dialogue.Pc), Is.EqualTo(("ANSHELM", Companions.Guest, 2)));
        }

        [Test]
        public void WithTheGroupFullTheChosenCompanionLeavesForTheNewOne()
        {
            var g = World(("A", 0), ("VUKO", Companions.Guest), ("C", 0), ("D", 0));
            g.Party[1].Items[0] = 0x20;
            g.SetQuestFlag(4 + 3);
            g.Dialogue.Script = W("5 6");
            g.Dialogue.Pc = 1;
            var runner = new SequenceRunner(Conversation.NpcJoin(g), g);
            int waits = 0;
            // a click on member 1's portrait (rows 0x136 to 0x165, its first 0x20 columns from 0x50 + 0xd)
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; waits++)
            {
                if (waits > 200) Assert.Fail("the choice never ends");
                r = runner.Advance(5, new[] { InputEvent.Pointer(waits % 2, 0x50 + 0xd + 4, 0x140) });
            }
            Assert.That((g.Party[1].Name, g.Party[1].Status, g.Party[1].Items.Count(i => i == 0x20)), Is.EqualTo(("ANSHELM", Companions.Guest, 1)), "Vuko's pack item handed over");
            Assert.That((g.TestQuestFlag(4 + 3), g.TestQuestFlag(0x21)), Is.EqualTo((0, 1)), "Vuko's farewell flags");
            Assert.That(g.NpcTemplates[3].Items, Is.All.EqualTo(-1), "Vuko stored back into his template");
        }

        [Test]
        public void WithNobodyToChooseTheCompanionDoesNotJoin()
        {
            var g = World(("A", 0), ("B", 0), ("C", 0), ("D", 0));
            g.Dialogue.Script = W("5 6 27");
            g.Dialogue.Pc = 1;
            Run(Conversation.NpcJoin(g));
            Assert.That((g.Party.Select(m => m.Name), g.Dialogue.Pc), Is.EqualTo((new[] { "A", "B", "C", "D" }, 2)), "DF-E16: the template word is passed over");
        }

        // ---- a story exit ----

        [Test]
        public void VladislavLeavesWithHisTemplateStoredAndHisSlotFilled()
        {
            var g = World(("A", 0), ("VLADISLAV", Companions.Guest));
            g.Party[1].HitPoints = 9;
            g.Party[1].Items[0] = 0x20;
            g.SetQuestFlag(0xc);
            RunClicking(g, StrahdWorld.VladislavLeaves(g));
            var slot = g.Party[1];
            Assert.That((slot.Status, slot.Name, slot.HitPoints, slot.Ability[5]), Is.EqualTo((Character.StatusEmpty, new string('\u00ff', 16), -1, 0xff)), "every byte 0xff, then gone");
            Assert.That((g.NpcTemplates[8].HitPoints, g.NpcTemplates[8].Status), Is.EqualTo((9, Companions.Guest)), "his record as he left");
            Assert.That(g.NpcTemplates[8].Items, Is.All.EqualTo(-1));
            Assert.That((g.TestQuestFlag(0xc), g.Here.FloorItems.Select(f => f.Type)), Is.EqualTo((0, new[] { 0x20 })), "his pack dropped");
        }

        /// <summary>DF-E727 to DF-E730: with a companion who goes of its own accord go its magic, its spell panel, its container window and its turn to strike.</summary>
        [TestCase(false)]
        [TestCase(true, Description = "at the finale, where the record stays")]
        public void ACompanionWhoGoesLeavesNothingOpen(bool finale)
        {
            var g = World(("A", 0), ("VLADISLAV", Companions.Guest));
            g.Spells = StrahdSpells.Tables;
            foreach (var c in g.Party) (c.ClassIds[0], c.ClassIds[1], c.ClassIds[2]) = (ItemRules.ClassFighter, -1, -1);
            var gone = g.Party[1];
            gone.Effects = CombatRules.EffectInvisible;
            for (int k = 0; k < gone.EffectTimer.Length; k++) gone.EffectTimer[k] = int.MaxValue;
            (g.SpellPanelMember[0], g.SpellPanelOpen[0]) = (1, SpellPanels.Drawn);
            g.OpenContainers[1] = new OpenContainer { Kind = 1 };
            g.ActiveHand = 2;
            RunClicking(g, finale ? StrahdWorld.EnterFinale(g) : StrahdWorld.VladislavLeaves(g));
            int effects = finale ? g.Party[1].Effects : g.NpcTemplates[8].Effects;
            Assert.That((g.Party[1].Status & Companions.Gone, effects, g.SpellPanelOpen[0], g.OpenContainers[1].Kind, g.ActiveHand / 2), Is.EqualTo((Companions.Gone, 0, SpellPanels.Closed, -1, 0)));
        }

        /// <summary>A damaged script that jumps in a circle ends with an error instead of holding the program for ever.</summary>
        [Test, CancelAfter(20000)]
        public void AScriptThatRunsInACircleIsAnError()
        {
            var g = World(("A", 0));
            g.Dialogue.Script = W($"{DialogueScript.Jump} 0");
            Assert.Throws<System.IO.InvalidDataException>(() => Run(Conversation.RunToStop(g)));
        }

        // ---- the encounter and the redraw ----

        // A figure that counts its timer in each world step with the world active, and a fixture with 7 frames that steps always.
        static (PlacedObject figure, PlacedObject fixture) Stepping(GameState g)
        {
            var m = Figure(Fx(5, 0x8000), Fx(5, 0x8000), 1);
            m.Timer = 1000;
            g.Here.Monsters.Add(m);
            g.FixtureFrames = new int[3];
            g.FixtureFrames[2] = 7;
            var f = Fixture(Fx(2, 0x8000), Fx(2, 0x8000), 2, 0);
            g.Here.Fixtures.Add(f);
            return (m, f);
        }

        [Test]
        public void AtTheEndOfAConversationTheScreenIsRedrawnWhileTheWorldStands()
        {
            var g = World(("A", 0));
            var (m, f) = Stepping(g);
            g.UiScreen = 5;
            RunClicking(g, Conversation.Start(g, 3));
            Assert.That((f.Frame, m.Timer), Is.EqualTo((1, 1000)), "one world step: the fixture's frame, but no figure's turn (dialogue.c:945 before :947)");
            Assert.That((g.WorldActive, g.UiScreen, g.Screen.FullOpen, g.Clock.Depth), Is.EqualTo((1, 5, false, 0)), "the screen as before, after the redraw's view");
            RunClicking(g, ViewRedraw.Redraw(g));
            Assert.That((f.Frame, m.Timer), Is.EqualTo((2, 999)), "the control: with the world active the figure takes its turn");
        }

        [Test]
        public void TheConversationsConsequencesFollowItsScript()
        {
            var g = World(("A", 0));
            RunClicking(g, Conversation.Start(g, 0x12));
            Assert.That(g.PendingStoryEvent, Is.EqualTo(0x16), "conversation 0x12's story event");
            g.Here.Fixtures.Add(Fixture(Fx(3, 0x8000), Fx(3, 0x8000), StrahdConversations.DissolvingFixture, 0));
            g.SetQuestFlag(0x2e);
            RunClicking(g, Conversation.Start(g, 0x13));
            Assert.That(g.Here.Fixtures.Any(x => x.Type == StrahdConversations.DissolvingFixture), Is.False, "after conversation 0x13's script");
            MusicPlayer.Play(g, 7, MusicPlayer.LevelSong);
            Events(g);
            RunClicking(g, Conversation.Start(g, StrahdConversations.KeepsMusic));
            Assert.That(Events(g).Any(e => e.Kind == GameEventKind.FadeOutMusic || e.Kind == GameEventKind.PlayMusic || e.Kind == GameEventKind.StopMusic), Is.False, "Strahd's return keeps the music");
        }

        [Test]
        public void AFilmAndLeavingTheInventoryRedrawTheScreenWithAWorldStep()
        {
            var g = World(("A", 0));
            var (m, f) = Stepping(g);
            RunClicking(g, StrahdStory.PlayScene(g, 1));
            Assert.That((f.Frame, m.Timer), Is.EqualTo((1, 999)), "cine_end's redraw");
            g.InventoryLayout = StrahdInventoryLayout.Layout;
            g.Screen.OpenFull();
            RunClicking(g, InventoryScreen.Click(g, 297, 0x55, InventoryScreen.ClickRight));
            Assert.That((f.Frame, m.Timer, g.Screen.FullOpen), Is.EqualTo((2, 998, false)), "leaving the inventory (inventory.c:1411)");
            RunClicking(g, StrahdStory.PlayScene(g, StrahdStory.PrologueScene));
            Assert.That(f.Frame, Is.EqualTo(2), "no redraw after the prologue");
        }

        // The music that plays before a conversation or a film: group 7's song 1 at volume 90 and tempo 103.
        static void MusicBefore(GameState g)
        {
            MusicPlayer.Play(g, 7, MusicPlayer.LevelSong);
            MusicPlayer.SetVolume(g, 90);
            MusicPlayer.SetTempo(g, 103);
            Events(g);
        }

        // The songs' commands (played, stopped, faded out); the redraw at the end runs the ambience, which sets the volume and
        // tempo by the nearest hostile figure (main.c:157).
        static string[] MusicEvents(GameState g) => Events(g).Where(e => e.Kind == GameEventKind.PlayMusic || e.Kind == GameEventKind.StopMusic || e.Kind == GameEventKind.FadeOutMusic)
                                                             .Select(e => e.ToString()).ToArray();

        /// <summary>
        /// dialogue_start_encounter: the music's group, song, volume and tempo are remembered before it fades out; at the end
        /// it fades out, the fade is waited for, and the remembered music fades in with its volume and tempo (dialogue.c:937-943).
        /// </summary>
        [Test]
        public void AConversationBringsBackTheMusicWithItsVolumeAndTempo()
        {
            var g = World(("A", 0));
            MusicBefore(g);
            RunClicking(g, Conversation.Start(g, 0x12));
            var music = MusicEvents(g);
            Assert.That(music.First(), Is.EqualTo("FadeOutMusic(the music fades out over 2500 ms)"), "faded out at the start");
            Assert.That(music.Last(), Is.EqualTo("PlayMusic(music group 7 song 1 at volume 90, tempo 103, faded in over 2500 ms)"), "and back at the end, with its volume and tempo");
            Assert.That((g.Music.Group, g.Music.Song), Is.EqualTo((7, 1)));
        }

        /// <summary>
        /// cine_begin and cine_end: the music is remembered and faded out before a film, faded out again after it, the fade
        /// waited for, and the remembered music faded in with its volume and tempo; scenes 2 to 7 stop it and enter a level,
        /// which fades its own music in, and nothing comes back (MUSIC_SCENE_OWN).
        /// </summary>
        [Test]
        public void AFilmBringsBackTheMusicUnlessItsSceneEntersALevel()
        {
            var g = World(("A", 0));
            MusicBefore(g);
            RunClicking(g, StrahdStory.PlayScene(g, 1));
            Assert.That(MusicEvents(g), Is.EqualTo(new[]
            {
                "FadeOutMusic(the music fades out over 2500 ms)", "FadeOutMusic(the music fades out over 2500 ms)", "FadeOutMusic(the music fades out over 2500 ms)",
                "StopMusic(the music stops)", "PlayMusic(music group 7 song 1 at volume 90, tempo 103, faded in over 2500 ms)",
            }), "cine_begin's fade, cine_end's two fades and the wait, then the music back (player.c:397-402)");

            g.LevelSource = n =>
            {
                var lv = NewLevel(16, 16);
                lv.Header.Music = 0x20;
                return lv;
            };
            MusicBefore(g);
            RunClicking(g, StrahdStory.PlayScene(g, 6));
            var music = MusicEvents(g);
            Assert.That(music.Last(), Does.StartWith("PlayMusic(music group 32 song 1 at volume"), "level 0xc's own music");
            Assert.That(music.Count(e => e.StartsWith("PlayMusic")), Is.EqualTo(1), "and nothing brought back");
        }

        [Test]
        public void TheClockStandsWhileTheFilmsPlacardWaits()
        {
            var g = World(("A", 0));
            g.Clock.Running = 1;
            int clock = g.Clock.GameClock;
            uint ticks = g.Clock.Ticks;
            var runner = new SequenceRunner(StrahdStory.PlayScene(g, 1), g);      // on the state: the ticks reach the clock
            int waits = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; waits++)
            {
                if (waits > 2000) Assert.Fail("the placard never ends");
                r = runner.Advance(1, waits % 5 == 0 ? new[] { InputEvent.Pointer(waits / 5 % 2, 0, 0) } : null);
            }
            Assert.That(g.Clock.Ticks - ticks, Is.GreaterThanOrEqualTo(10u), "time passed while the placard waited");
            Assert.That((g.Clock.GameClock - clock <= 1, g.Clock.Running, g.Clock.Depth), Is.EqualTo((true, 1, 0)), "cine_begin holds it, cine_end lets it go (one tick at most after the end)");
            IEnumerable<Request> Wait() { yield return Request.Frame(10); }
            var control = new SequenceRunner(Wait(), g);
            control.Advance(0, null);
            control.Advance(10, null);
            Assert.That(g.Clock.GameClock, Is.GreaterThan(clock), "the control: a plain wait lets the running clock count");
        }

        [Test]
        public void ANewPaletteSetRedrawsTheScreenWhileTheLevelEntryStopsTheWorld()
        {
            var g = World(("A", 0));
            g.PaletteSetByLevel = new[] { 0, 0, 0, 0, 2 };
            g.PaletteSet = 0;
            var visited = new LevelState(4, NewLevel(16, 16));    // a level visited before: its figure and fixture are taken back
            g.Levels[4] = visited;
            g.Here = visited;
            var (m, f) = Stepping(g);
            g.Here = g.Levels[3];
            RunClicking(g, g.EnterLevel(4));
            Assert.That((g.Here, g.PaletteSet, g.WorldActive), Is.EqualTo((visited, 2, 1)));
            Assert.That((f.Frame, m.Timer), Is.EqualTo((1, 1000)), "view_set_palette_set's redraw: one world step with the world stopped (load.c:288, level_open :326)");
            RunClicking(g, g.EnterLevel(3));
            g.PaletteSetByLevel = new[] { 0, 0, 0, 2, 2 };
            g.PaletteSet = 2;
            g.Levels[3].Fixtures.Clear();
            RunClicking(g, g.EnterLevel(4));
            Assert.That(f.Frame, Is.EqualTo(1), "the same palette set: no redraw");
        }
    }
}
