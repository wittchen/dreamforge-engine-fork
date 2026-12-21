// SPDX-License-Identifier: GPL-3.0-only
// The intro, the title menu and the start-up around them (Simulation/Screens/TitleScreen, Games/Strahd/StrahdTitle,
// StrahdMainLoop.GameInit; revenloft-re src/game/ui/frontend.c, src/app/code2/main.c), the game menu's quit and the
// program's end. Expected values from revenloft-re's tests/expected/code2/front1.txt and front2.txt.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Screens
{
    public class TitleScreenTests
    {
        static TitleLayout L => StrahdTitle.Layout;

        // A state without the game's files and story (no pictures drawn, no films), its frames as the main loop's.
        static GameState Bare() => new GameState { FrameTicks = StrahdMainLoop.FrameTicks, TitleLayout = StrahdTitle.Layout };

        // A screen row of each menu entry's band.
        const int LoadRow = 293, CreateRow = 310, QuitRow = 350;
        const int ScanEscape = 1;

        /// <summary>What a driven sequence did: the events it posted, whether it ended, the ticks it ran.</summary>
        sealed class Run
        {
            public readonly List<GameEvent> Events = new List<GameEvent>();
            public bool Done;
            public int Ticks;
        }

        // Runs `sequence` one tick at a time for at most `ticks` ticks; before each tick `input` (with the tick's number from
        // 1) may set the state's input and return key events for it; `stop` ends the run early.
        static Run Drive(GameState g, IEnumerable<Request> sequence, int ticks, System.Func<int, InputEvent[]> input = null, System.Func<bool> stop = null)
        {
            var run = new Run();
            var runner = new SequenceRunner(sequence, g);
            var r = runner.Advance(0, null);
            for (int t = 1; r.Kind != RequestKind.Done && t <= ticks; t++)
            {
                while (g.Events.TryTake(out var e)) run.Events.Add(e);
                if (stop != null && stop()) break;
                r = runner.Advance(1, input?.Invoke(t));
                run.Ticks = t;
            }
            while (g.Events.TryTake(out var e)) run.Events.Add(e);
            run.Done = r.Kind == RequestKind.Done;
            return run;
        }

        /// <summary>front1 "intro played": each logo piece's place at the steps of its flight ((distance × step + 7) / 14 along its axis), the last step at its end.</summary>
        [Test]
        public void TheLogoFliesAsTheOriginal()
        {
            // the template's strips(row, col, picture) per step, steps 1 to 11: piece 0's row, piece 1's column, piece 2's row, piece 3's column
            int[] row0 = { -64, -59, -53, -48, -42, -37, -31, -26, -20, -15, -9 };
            int[] col1 = { -223, -206, -189, -171, -154, -137, -120, -103, -86, -69, -51 };
            int[] row2 = { 386, 371, 357, 343, 329, 314, 300, 286, 271, 257, 243 };
            int[] col3 = { 307, 295, 282, 269, 257, 244, 231, 219, 206, 194, 181 };
            for (int step = 1; step <= 11; step++)
            {
                Assert.That(TitleScreen.LogoAt(L, 0, step), Is.EqualTo((85, row0[step - 1])), $"piece 0, step {step}");
                Assert.That(TitleScreen.LogoAt(L, 1, step), Is.EqualTo((col1[step - 1], 79)), $"piece 1, step {step}");
                Assert.That(TitleScreen.LogoAt(L, 2, step), Is.EqualTo((0, row2[step - 1])), $"piece 2, step {step}");
                Assert.That(TitleScreen.LogoAt(L, 3, step), Is.EqualTo((col3[step - 1], 341)), $"piece 3, step {step}");
            }
            for (int piece = 0; piece < 4; piece++) Assert.That(TitleScreen.LogoAt(L, piece, 14), Is.EqualTo(L.LogoEnd[piece]), $"piece {piece} ends at its place");
        }

        /// <summary>front2 "menu.hover" (DF-E84 kept): the entry is picked by the row alone, up to rows 285, 300, 317 and 399; above the panel it is the intro; below the screen none.</summary>
        [Test]
        public void TheMenuEntryIsPickedByTheRowAlone()
        {
            var rows = new[] { 0, 64, 256, 285, 286, 300, 301, 317, 318, 399, 400, 416 };
            var want = new[] { 0, 0, 0, 0, 1, 1, 2, 2, 3, 3, -1, -1 };
            Assert.That(rows.Select(r => TitleScreen.ItemAt(L, r)), Is.EqualTo(want));
        }

        /// <summary>
        /// front1 "intro played": the first card comes 0x78 ticks after the films, the cards stand 0x78, 0x6a and 0x79
        /// ticks from their drawing, the background stands 0x37 before the logo's 14 steps.
        /// </summary>
        [Test]
        public void TheIntroCardsStandTheirTicks()
        {
            var g = Bare();
            var ins = new List<uint>();
            var outs = new List<uint>();
            uint start = g.Clock.Ticks;
            int seenIn = 0, seenOut = 0, framesAfterBackground = 0;
            var runner = new SequenceRunner(TitleScreen.PlayIntro(g, L), g);
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(1, null))
            {
                if (g.PaletteFadesIn != seenIn) { ins.Add(g.Clock.Ticks); seenIn = g.PaletteFadesIn; }
                if (g.PaletteFadesOut != seenOut) { outs.Add(g.Clock.Ticks); seenOut = g.PaletteFadesOut; }
                if (r.WaitTicks == g.FrameTicks && ins.Count == 4) framesAfterBackground++;
                if (g.Clock.Ticks - start > 2000) Assert.Fail("the intro never ends");
            }
            Assert.That(ins.Count, Is.EqualTo(4), "three cards and the background faded in");
            Assert.That(ins[0] - start, Is.EqualTo((uint)L.CardWait), "the first card after the wait");
            for (int card = 0; card < 3; card++)
                Assert.That(outs[card] - ins[card], Is.EqualTo((uint)L.CardTicks[card]), $"card {card} stands its ticks");
            Assert.That(ins[3] - outs[2], Is.EqualTo((uint)TitleScreen.FadeTicks), "the background after the fade out");
            Assert.That(g.Clock.Ticks - ins[3], Is.EqualTo((uint)(L.BackgroundTicks + L.LogoSteps * g.FrameTicks)), "the background stands, then the logo flies in 14 frames");
        }

        /// <summary>front1 "esc card0" to "esc card3": Escape in a card or on the background ends the intro at once, without the logo's flight, the music stopped.</summary>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void EscapeEndsTheIntroAtOnce(int card)
        {
            var g = Bare();
            int pressedAt = -1;
            var run = Drive(g, TitleScreen.PlayIntro(g, L), 3000, t =>
            {
                if (pressedAt >= 0 || g.PaletteFadesIn != card + 1) return null;
                pressedAt = t;
                return new[] { InputEvent.KeyDown(ScanEscape) };
            });
            Assert.That(run.Done, Is.True, "the intro ended");
            Assert.That(g.PaletteFadesIn, Is.EqualTo(card + 1), "no card or background after it");
            Assert.That(run.Ticks - pressedAt, Is.LessThanOrEqualTo(TitleScreen.FadeTicks + 1), "at once: only the fade out after the key");
            Assert.That(run.Events.Last(e => e.IsSoundCommand).Kind, Is.EqualTo(GameEventKind.StopMusic), "the music stopped (snd_music_stop)");
            Assert.That(g.Music.Song, Is.EqualTo(MusicState.None));
        }

        /// <summary>
        /// front_intro_and_title: Escape in the intro film (cine_play(0) gives 1) skips the prologue film and the cards,
        /// Escape in the prologue the cards; the intro ends without the logo's flight. Without it the prologue plays, then the
        /// three cards and the background.
        /// </summary>
        [TestCase(0, new[] { 0 }, 0)]
        [TestCase(12, new[] { 0, 12 }, 0)]
        [TestCase(-1, new[] { 0, 12 }, 4)]
        public void EscapeInAnIntroFilmSkipsWhatFollowsOfTheIntro(int escapeIn, int[] films, int fadesIn)
        {
            var g = Bare();
            g.Story = new StrahdHooks(g);
            var opened = new List<int>();
            g.FilmSource = n =>
            {
                opened.Add(n);
                return new Films.AnmWriter(1).Frame(Films.Anm.Clear(), Films.Anm.PaletteRamp()).Frame().ToStream();
            };
            bool pressed = false;
            var run = Drive(g, TitleScreen.PlayIntro(g, L), 3000, t =>
            {
                if (pressed || opened.Count == 0 || opened[opened.Count - 1] != escapeIn) return null;
                pressed = true;
                return new[] { InputEvent.KeyDown(ScanEscape) };
            });
            Assert.That(run.Done, Is.True, "the intro ended");
            Assert.That(opened, Is.EqualTo(films), "the films played");
            Assert.That(g.PaletteFadesIn, Is.EqualTo(fadesIn), "the cards and the background faded in, or none");
        }

        // The intro and title with the pointer on `row` and the button held from the start (the intro takes no clicks; the
        // menu runs the entry once the pointer has lit it), until the title's choice.
        static (Run run, int choice) Title(GameState g, ProgramConfig config, int row, System.Func<GameState, Out<int>, IEnumerable<Request>> load = null)
        {
            var choice = new Out<int> { Value = -1 };
            (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (row, 100, 1);
            var run = Drive(g, TitleScreen.IntroAndTitle(g, L, config, load ?? GameLoad.Run, choice), 3000);
            return (run, choice.Value);
        }

        /// <summary>DF-E83 fixed: the intro (its cards' music) plays at the first title of a start of the program, not at the next.</summary>
        [Test]
        public void TheIntroPlaysAtTheFirstTitleOnly()
        {
            var config = new ProgramConfig();
            var first = Title(Bare(), config, QuitRow);
            var second = Title(Bare(), config, QuitRow);
            Assert.That((first.choice, second.choice), Is.EqualTo((TitleScreen.Quit, TitleScreen.Quit)), "both titles reach the menu and quit");
            Assert.That(first.run.Events.Count(e => e.Kind == GameEventKind.PlayMusic && e.Sound.Group == L.CardMusic), Is.EqualTo(1), "the first title plays the intro");
            Assert.That(second.run.Events.Count(e => e.Kind == GameEventKind.PlayMusic && e.Sound.Group == L.CardMusic), Is.EqualTo(0), "the second does not");
            Assert.That(config.IntroDone, Is.True);
        }

        /// <summary>
        /// frontend.c:329-332 and 240-241: the title keeps the sound and music options and switches both on for the intro;
        /// a load from the title puts them back as they were, quit leaves them on (here both were off before); create:
        /// CreateGivesTheSoundAndMusicOptionsBack. The effects' switch goes with the sound option (DF-E117).
        /// </summary>
        [TestCase(QuitRow, false, TitleScreen.Quit, 1)]
        [TestCase(LoadRow, true, TitleScreen.Load, 0)]
        public void TheIntroSwitchesSoundAndMusicOnAndALoadPutsThemBack(int row, bool introDone, int entry, int after)
        {
            var g = Bare();
            (g.Options.Sound, g.Options.Music) = (0, 0);
            g.Sound.Enabled = false;
            g.Music.Enabled = false;
            IEnumerable<Request> LoadInto(GameState s, Out<int> loaded)
            {
                loaded.Value = 1;
                yield break;
            }
            int duringSound = -1, duringMusic = -1;
            bool duringEffects = false, duringMusicOn = false;
            var choice = new Out<int> { Value = -1 };
            (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (row, 100, 1);
            var run = Drive(g, TitleScreen.IntroAndTitle(g, L, new ProgramConfig { IntroDone = introDone }, LoadInto, choice), 3000, t =>
            {
                if (t == 1) (duringSound, duringMusic, duringEffects, duringMusicOn) = (g.Options.Sound, g.Options.Music, g.Sound.Enabled, g.Music.Enabled);
                return null;
            });
            Assert.That((run.Done, choice.Value), Is.EqualTo((true, entry)));
            Assert.That((duringSound, duringMusic), Is.EqualTo((1, 1)), "both on from the start of the title");
            Assert.That((g.Options.Sound, g.Options.Music), Is.EqualTo((after, after)), "after the title's choice");
            Assert.That((duringEffects, g.Sound.Enabled), Is.EqualTo((true, after != 0)), "the effects on in the title, then as the option (DF-E117)");
            Assert.That((duringMusicOn, g.Music.Enabled), Is.EqualTo((true, after != 0)), "the music on in the title, then as the option (DF-E117)");
        }

        /// <summary>front2 "menu.create", "menu.quit": a press on create or quit fades the screen out and returns the entry; quit stops the music.</summary>
        [TestCase(CreateRow, TitleScreen.Create)]
        [TestCase(QuitRow, TitleScreen.Quit)]
        public void CreateAndQuitLeaveTheMenu(int row, int entry)
        {
            var g = Bare();
            MusicPlayer.Play(g, L.CardMusic, MusicPlayer.LevelSong);       // the intro's music still plays
            var (run, choice) = Title(g, new ProgramConfig { IntroDone = true }, row);
            Assert.That((run.Done, choice, g.PaletteFadesOut), Is.EqualTo((true, entry, 1)), "the entry, after one fade out");
            Assert.That(run.Events.Count(e => e.Kind == GameEventKind.StopMusic), Is.EqualTo(entry == TitleScreen.Quit ? 1 : 0), "only quit stops the music");
        }

        /// <summary>
        /// The intro forces sound and music on; create gives the player's options back, as the original's next run read
        /// them again, and leaves the effects on for the creation, as the creation's own program had them (DF-E117).
        /// </summary>
        [Test]
        public void CreateGivesTheSoundAndMusicOptionsBack()
        {
            var g = Bare();
            (g.Options.Sound, g.Options.Music) = (0, 0);
            g.Sound.Enabled = false;
            var (run, choice) = Title(g, new ProgramConfig { IntroDone = true }, CreateRow);
            Assert.That((choice, g.Options.Sound, g.Options.Music), Is.EqualTo((TitleScreen.Create, 0, 0)), "the options as before the title");
            Assert.That(g.Sound.Enabled, Is.True, "the effects stay on for the creation");
        }

        /// <summary>
        /// front2 "menu.loadfail": continue shows the game's load screen (SaveScreens.Load on the state's slots); the right
        /// button there (save_screen_load's 2) brings the title back in its palette, faded in, with no game loaded.
        /// </summary>
        [Test]
        public void ContinueWithoutALoadShowsTheTitleAgain()
        {
            var g = Bare();
            g.SaveScreen = StrahdSaves.Layout;
            g.SaveStore = new MemorySaveStore();
            var choice = new Out<int> { Value = -1 };
            (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (LoadRow, 100, 1);
            int phase = 0;
            var run = Drive(g, TitleScreen.IntroAndTitle(g, L, new ProgramConfig { IntroDone = true }, GameLoad.Run, choice), 400, t =>
            {
                switch (phase)
                {
                    case 0: if (g.ScreenPalette == L.FilmPalette) { g.Input.Buttons = 0; phase = 1; } break;   // the load screen
                    case 1: g.Input.Buttons = Mouse.ButtonRight; phase = 2; break;
                    case 2: g.Input.Buttons = 0; phase = 3; break;
                }
                return null;
            });
            Assert.That(phase, Is.EqualTo(3), "continue showed the load screen, right-clicked");
            Assert.That((run.Done, choice.Value), Is.EqualTo((false, -1)), "the title goes on");
            Assert.That((g.Screen.FullOpen, g.ScreenPalette, g.PaletteFadesIn > g.PaletteFadesOut), Is.EqualTo((true, L.TitlePalette, true)), "the title again, faded in");
        }

        /// <summary>
        /// DF-E82 fixed: a game loaded from the title keeps its saved time of day (the original's game_init set 14:00 after
        /// it); here a load straight into the state stands in for the load screen's.
        /// </summary>
        [Test]
        public void ALoadFromTheTitleKeepsTheTimeOfDay()
        {
            var g = Bare();
            const int saved = 0x30000;
            IEnumerable<Request> LoadInto(GameState s, Out<int> loaded)
            {
                s.Clock.TimeOfDay = saved;
                loaded.Value = 1;
                yield break;
            }
            (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (LoadRow, 100, 1);
            var run = Drive(g, StrahdMainLoop.GameInit(g, null, new ProgramConfig { IntroDone = true }, LoadInto), 400);
            Assert.That(run.Done, Is.True, "the start-up ended with the load");
            Assert.That((g.Clock.TimeOfDay, g.Screen.FullOpen), Is.EqualTo((saved, false)), "the saved time stays, the title is closed");
        }

        /// <summary>
        /// Create runs the creation, whose back card before two members are made comes back to the title (DF-E81), whose
        /// quit ends the program with exit code 0 (game_exit(0)) and stands.
        /// </summary>
        [Test]
        public void CreateShowsTheCreationThenTheTitleQuitsTheProgram()
        {
            var g = Bare();
            var choice = new Out<int>();
            var party = new Out<Character[]>();
            int phase = 0;
            (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (CreateRow, 100, 1);
            var run = Drive(g, StrahdTitle.Run(g, new ProgramConfig { IntroDone = true }, GameLoad.Run, choice, party), 3000, t =>
            {
                // the creation (its palette): let go; the back card pressed for a tick when the member screen waits for a
                // card (it polls the mouse a tick at a time); the title again (its palette): quit
                if (phase == 0 && g.ScreenPalette == StrahdCreation.Layout.Palette) phase = 1;
                if (phase == 1) { g.Input.Buttons = 0; phase = 2; }
                else if (phase == 2 && g.Input.BetweenPolls) { (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (StrahdCreation.Tables.BackRow, StrahdCreation.Tables.BackColumn, 1); phase = 3; }
                else if (phase == 3) { g.Input.Buttons = 0; phase = 4; }
                else if (phase == 4 && g.ScreenPalette == L.TitlePalette) { g.Input.PointerRow = QuitRow; phase = 5; }      // the menu reads the press before the pointer
                else if (phase == 5) { g.Input.Buttons = 1; phase = 6; }
                return null;
            });
            Assert.That(phase, Is.EqualTo(6), "the creation was shown and left");
            Assert.That(run.Events.Where(e => e.Kind == GameEventKind.Exit).Select(e => e.Value), Is.EqualTo(new[] { 0 }), "quit ends the program with code 0");
            Assert.That((run.Done, party.Value), Is.EqualTo((false, (Character[])null)), "it stands for good; no party was made");
        }

        /// <summary>
        /// front2 "menu.intro": the intro entry plays the film again and fades the title in from black; a later create
        /// then fades out and the creation's title animation fades its screen in again, so the creation's first screen
        /// is not left dark.
        /// </summary>
        [Test]
        public void TheIntroEntryLeavesTheFadesInStep()
        {
            var g = Bare();
            var choice = new Out<int>();
            var party = new Out<Character[]>();
            int phase = 0, outs = 0, ins = 0;
            bool lastWasIn = true, creationLit = false;
            (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (64, 100, 1);
            Drive(g, StrahdTitle.Run(g, new ProgramConfig { IntroDone = true }, GameLoad.Run, choice, party), 3000, t =>
            {
                if (g.PaletteFadesOut != outs) { outs = g.PaletteFadesOut; lastWasIn = false; }
                if (g.PaletteFadesIn != ins) { ins = g.PaletteFadesIn; lastWasIn = true; }
                if (phase == 0 && ins >= 2) { g.Input.Buttons = 0; phase = 1; }                // the intro entry ran
                else if (phase == 1) { g.Input.PointerRow = CreateRow; phase = 2; }
                else if (phase == 2) { g.Input.Buttons = 1; phase = 3; }
                else if (phase == 3 && g.ScreenPalette == StrahdCreation.Layout.Palette && g.Input.BetweenPolls) { creationLit = lastWasIn; phase = 4; }   // the member screen waits
                return null;
            }, () => phase == 4);
            Assert.That(phase, Is.EqualTo(4), "the intro entry, then the creation's member screen");
            Assert.That(creationLit, Is.True, "the last fade before the member screen is a fade in");
        }

        /// <summary>
        /// The creation left without a party (its back card before two members are made) fades out, and the title's
        /// palette then fades in, as the entry into the creation fades: the title does not jump in over the creation's
        /// screen.
        /// </summary>
        [Test]
        public void TheCreationLeftFadesOutBeforeTheTitle()
        {
            var g = Bare();
            var choice = new Out<int>();
            var party = new Out<Character[]>();
            int phase = 0, outs = 0, ins = 0, outsAtBack = -1;
            bool lastWasIn = false, titleLit = false;
            (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (CreateRow, 100, 1);
            Drive(g, StrahdTitle.Run(g, new ProgramConfig { IntroDone = true }, GameLoad.Run, choice, party), 3000, t =>
            {
                if (g.PaletteFadesOut != outs) { outs = g.PaletteFadesOut; lastWasIn = false; }
                if (g.PaletteFadesIn != ins) { ins = g.PaletteFadesIn; lastWasIn = true; }
                if (phase == 0 && g.ScreenPalette == StrahdCreation.Layout.Palette) phase = 1;
                if (phase == 1) { g.Input.Buttons = 0; phase = 2; }
                else if (phase == 2 && g.Input.BetweenPolls) { (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (StrahdCreation.Tables.BackRow, StrahdCreation.Tables.BackColumn, 1); outsAtBack = outs; phase = 3; }
                else if (phase == 3) { g.Input.Buttons = 0; phase = 4; }
                else if (phase == 4 && g.ScreenPalette == L.TitlePalette) { titleLit = lastWasIn; phase = 5; }
                return null;
            }, () => phase == 5);
            Assert.That(phase, Is.EqualTo(5), "the creation was shown and left, the title came");
            Assert.That((outs - outsAtBack, titleLit), Is.EqualTo((1, true)), "one fade out after the creation, then the title faded in");
        }

        /// <summary>
        /// A new game's save: the game folder's own SAVE.DAT when there is one; else the save folder SAVE01 by its name,
        /// not the first save folder (here SAVE00 comes first).
        /// </summary>
        [Test]
        public void TheStartSaveIsTheGamesOwnElseSave01ByName()
        {
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "df-startsave-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dir, "SAVE00"));
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dir, "save01"));
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "INIT"), new byte[1]);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "SAVE00", "SAVE.DAT"), new byte[1]);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "save01", "save.dat"), new byte[1]);
                string fallback = TitleScreen.FindStartSave("strahd", dir, L);
                Assert.That(System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(fallback)), Is.EqualTo("save01"), "without the game's own: SAVE01 by name");
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "SAVE.DAT"), new byte[1]);
                Assert.That(System.IO.Path.GetDirectoryName(TitleScreen.FindStartSave("strahd", dir, L)), Is.EqualTo(dir), "the game's own SAVE.DAT first");
            }
            finally { System.IO.Directory.Delete(dir, true); }
        }

        // The game menu with the pointer on its quit entry; the test world with the game's tables.
        static GameState MenuWorld()
        {
            var g = TestWorld.New();
            g.Spells = StrahdSpells.Tables;
            g.TitleLayout = StrahdTitle.Layout;
            (g.Input.PointerRow, g.Input.PointerCol) = (10, Simulation.GameMenu.Quit * g.Spells.Menu.EntryCols + 5);
            return g;
        }

        // Drives the game menu: press quit, let go; when the question stands, press on `answerCol` (below the strip, so the
        // menu ends when the question does not end the program).
        static Run QuitFromTheMenu(GameState g, int answerCol, out bool asked)
        {
            int phase = 0;
            bool question = false;
            var run = Drive(g, Simulation.GameMenu.Run(g), 2000, t =>
            {
                switch (phase)
                {
                    case 0: g.Input.Buttons = 1; phase = 1; break;
                    case 1: g.Input.Buttons = 0; phase = 2; break;
                    case 2:
                        if (g.Screen.PageOpen && g.Input.Buttons == 0 && t > 3)
                        {
                            question = true;
                            (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (ConfirmDialog.ButtonRow + 2, answerCol + 2, 1);
                            phase = 3;
                        }
                        break;
                    case 3: g.Input.Buttons = 0; phase = 4; break;      // no: the pointer stands below the strip, so the menu ends
                }
                return null;
            });
            asked = question;
            return run;
        }

        /// <summary>The game menu's quit asks "do you wish to quit?"; yes ends the program with exit code -1 (game_exit(-1)) and the menu stands.</summary>
        [Test]
        public void QuitYesEndsTheProgram()
        {
            var g = MenuWorld();
            var run = QuitFromTheMenu(g, ConfirmDialog.YesCol, out bool asked);
            Assert.That(asked, Is.True, "the question stood");
            Assert.That(run.Events.Where(e => e.Kind == GameEventKind.Exit).Select(e => e.Value), Is.EqualTo(new[] { -1 }), "the program ends with -1");
            Assert.That(run.Done, Is.False, "nothing goes on after it");
        }

        /// <summary>The game menu's quit answered no draws the view again and the menu goes on until the pointer leaves it.</summary>
        [Test]
        public void QuitNoGoesBackToTheGame()
        {
            var g = MenuWorld();
            var run = QuitFromTheMenu(g, ConfirmDialog.NoCol, out bool asked);
            Assert.That(asked, Is.True, "the question stood");
            Assert.That(run.Events.Any(e => e.Kind == GameEventKind.Exit), Is.False, "no end");
            Assert.That((run.Done, g.MenuOpen, g.Screen.PageOpen), Is.EqualTo((true, false, false)), "the menu ended when the pointer left");
        }
    }
}
