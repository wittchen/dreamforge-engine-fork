// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's main loop and the program entry that calls it (revenloft-re src/app/code2/main.c): each frame
// reads the movement keys and the mouse, accelerates and brakes the six movement axes, moves, draws, waits two ticks,
// then runs the story event, the menu, the clicks, the message line, the clock, the spin of the view and the timed
// scripts. A call not ported yet stands at its place as a marked placeholder.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdMainLoop
    {
        /// <summary>
        /// The ticks the loop waits per frame from the frame mark (clock_wait_ticks(2, 0)); the world rules put them into
        /// <see cref="GameState.FrameTicks"/>, and the game's frames in between wait as long.
        /// </summary>
        public const int FrameTicks = 2;

        // ==== Stage "title, menus and character creation", area 1: the program's start (begin) ====

        /// <summary>
        /// The program entry: clears the first four quest flag words, starts the game (<see cref="GameInit"/>: the title
        /// until a game is loaded or a new party made, from <paramref name="startSave"/> for a new game), schedules story
        /// event 9999 and runs the main loop until the game ends.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "main")]
        [NotOriginal(NotOriginalKind.Placeholder, "the ray caster's state is not cleared (not ported); the developer start-up hook's four environment variables are the engine's start options (-level, -cell, -facing), " +
                                                  "which skip the title (LevelLoader); a new game takes its level, place and facing from the quick start save, which holds the original's start")]
        public static IEnumerable<Request> Main(GameState g, SaveGame startSave, ProgramConfig config)
        {
            for (int i = 0; i < 4; i++) g.QuestFlags[i] = 0;
            yield return Request.Call(GameInit(g, startSave, config));
            g.PendingStoryEvent = GameState.LoadStoryEvent;
            yield return Request.Call(Loop(g));
            yield return Request.Call(GameExit.Run(g, -1));
        }

        /// <summary>
        /// The game's start-up: the title (intro, title menu, creation; StrahdTitle.Run) until a game was loaded through
        /// <paramref name="load"/> (GameLoad.Run when null: the game's load screen) or a new party made; for a new party the new game from
        /// <paramref name="startSave"/> with game_init's time of day and the start level entered (StrahdTitle.NewGame).
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "game_init")]
        [NotOriginal(NotOriginalKind.Placeholder, "the devices, the video mode, the game's tables and the view tables are the presentation's and GameWorld.Create's")]
        [OriginalBug("DF-E82", "found in the fork's reading, not in revenloft-re's list: after a load from the title game_init set the time of day to 14:00, so the saved time was lost; a load from the game menu kept it",
                     "the time of day is set for a new party only; a game loaded from the title keeps its saved time (Thomas, 19.12.2026)", "src/app/code2/main.c:425")]
        public static IEnumerable<Request> GameInit(GameState g, SaveGame startSave, ProgramConfig config, Func<GameState, Out<int>, IEnumerable<Request>> load = null)
        {
            g.Options.Store = config.Options;
            OptionsFile.Load(g);                                                        // options_load (GAME.OPT)
            MusicPlayer.SetVolume(g, GameInitVolume);                                   // snd_music_set_volume(0x5a)
            var choice = new Out<int>();
            var party = new Out<Character[]>();
            yield return Request.Call(StrahdTitle.Run(g, config, load ?? GameLoad.Run, choice, party));
            if (choice.Value == TitleScreen.Load) yield break;                         // DF-E82: the loaded game's time of day stays
            SoundQueue.SetEnabled(g, g.Options.Sound != 0);                             // the creation's end: the next run's options_load sets the effects' switch (main.c:407)
            NextRunMusic(g);                                                            // stage "sound", area "music in the simulation"
            yield return Request.Call(StrahdTitle.NewGame(g, startSave, party.Value));
        }

        // ==== Stage "sound", area "music in the simulation": the next run's music (begin) ====

        /// <summary>The music's volume game_init sets after the options (snd_music_set_volume(0x5a)); the ambience's volume reaches a song only at the driver's full volume.</summary>
        public const int GameInitVolume = 0x5a;

        /// <summary>
        /// The music as the game's program finds it when the starter runs it again after the creation's program, with or without
        /// a party: the music module begins afresh, options_load switches it by GAME.OPT, game_init sets the volume 0x5a.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "game_init")]
        [NotOriginal(NotOriginalKind.Addition, "the creation runs in the game's program; leaving it starts the game's music module afresh, as the starter's next run of the game's program did")]
        public static void NextRunMusic(GameState g)
        {
            MusicPlayer.ProgramStart(g);
            MusicPlayer.SetEnabled(g, g.Options.Music != 0);
            MusicPlayer.SetVolume(g, GameInitVolume);
        }

        // ==== Stage "sound", area "music in the simulation": the next run's music (end) ====

        // ==== Stage "title, menus and character creation", area 1: the program's start (end) ====

        /// <summary>
        /// The main loop. Per frame: the movement intent from the keys (Home, PgUp, Up, Down, Left, Right, End, PgDn and
        /// the keypad's 5, combined with a second held key) and the mouse; the velocities accelerated on the intent's axis
        /// and braked on the others; this frame's forward, turn and strafe values; the frame drawn; two ticks from the
        /// frame mark; then the end-of-frame work. Never ends: the program ends from the title or the game menu (GameExit).
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "game_main_loop")]
        [NotOriginal(NotOriginalKind.Addition, "without a current level (no level source) the party's motion is skipped; the original always has a level")]
        [OriginalBugKept("B761", "Thomas, 10.12.2026: first as the original, check later; going back while turning starts from the axis' own speed, which is 0 when it starts, not from the forward speed as going forward while turning does",
                         "src/app/code2/main.c:283")]
        public static IEnumerable<Request> Loop(GameState g)
        {
            var m = g.Motion;
            Keyboard.Drain(g);
            m.IntentA = -1;
            MovePanel.PollMoveInput(g);
            MovePanel.ResetLimits(g);     // the six limits 0xa0, 0x50, 0xa0, 0xa0, 0x50, 0x50
            Keyboard.Drain(g);
            g.PauseRequested = 0;
            for (;;)
            {
                m.Forward = 0;
                m.Turn = 0;
                m.Strafe = 0;
                MovePanel.PollMoveInput(g);
                int code = Keyboard.NextEvent(g, false);
                switch ((ushort)code)
                {
                    case 0x53:
                        yield return Request.Call(QuickSave(g));
                        break;
                    case 0x149:
                        if (Keyboard.IsDown(g, Keyboard.ScanUp)) Intent(m, 4, 1);
                        else if (Keyboard.IsDown(g, Keyboard.ScanDown)) Intent(m, 5, 1);
                        else Intent(m, 1, 1);
                        break;
                    case 0x147:
                        if (Keyboard.IsDown(g, Keyboard.ScanUp)) Intent(m, 4, -1);
                        else if (Keyboard.IsDown(g, Keyboard.ScanDown)) Intent(m, 5, -1);
                        else Intent(m, 1, -1);
                        break;
                    case 0x148:
                        if (Keyboard.IsDown(g, Keyboard.ScanHome)) Intent(m, 4, -1);
                        else if (Keyboard.IsDown(g, Keyboard.ScanPageUp)) Intent(m, 4, 1);
                        else Intent(m, 0, -1);
                        break;
                    case 0x150:
                        if (Keyboard.IsDown(g, Keyboard.ScanHome)) Intent(m, 5, -1);
                        else if (Keyboard.IsDown(g, Keyboard.ScanPageUp)) Intent(m, 5, 1);
                        else Intent(m, 0, 1);
                        break;
                    case 0x14d:
                    case 0x151:
                        Intent(m, 2, 1);
                        break;
                    case 0x14b:
                    case 0x14f:
                        Intent(m, 2, -1);
                        break;
                    case 0x14c:
                        Array.Clear(m.Velocity, 0, MotionState.Axes);
                        m.IntentA = -1;
                        break;
                    case 0x52:
                        if (Keyboard.ShiftState(g, Keyboard.ShiftLeft | Keyboard.ShiftRight) != 0) yield return Request.Call(QuickLoad(g));
                        break;
                    case 0x54:
                        ShowTimeOfDay(g);
                        break;
                }
                Keyboard.Drain(g);
                if (g.PauseRequested != 0) yield return Request.Call(Pause(g));
                Keyboard.Drain(g);
                Accelerate(g);
                Keyboard.Drain(g);
                m.IntentA = -1;
                Ticks.FrameMark(g);
                HandUse.ExpireTimers(g);
                MemberEffects.ExpireEffects(g);
                ExpireSpellPanels(g);
                Mouse.TakeTurn(g);
                if (g.Here != null) yield return Request.Call(PartyMotion.MotionUpdate(g));   // without a level the party stands
                g.Here?.Doors.Step();
                yield return Request.Call(WorldStepAndRender(g));
                // gfx_page_show and the page flip: the presentation shows the frame the runner hands it
                DrawPartyPanels(g);
                FlushSounds(g);
                UpdateAmbient(g);
                yield return Request.Frame(FrameTicks);
                PollQuit(g);
                if (g.PendingStoryEvent != 0) yield return Request.Call(DispatchStoryEvent(g));
                if (g.MenuRequest != 0) yield return Request.Call(GameMenu(g));
                if (WorldClicks.Pending(g)) yield return Request.Call(WorldClicks.Dispatch(g));
                else Keyboard.Drain(g);     // ui_click_dispatch with no click waiting: only its sys_poll_quit
                MessageLine.Draw(g);
                MessageLine.Expire(g);
                yield return Request.Call(GameClock.AdvanceTime(g));
                if (g.ViewSpin != 0) g.Facing = (g.Facing + (g.StepMovement ? 0x5a : 0xf)) % 360;
                yield return Request.Call(RunTimedTriggers(g));
                if (g.Input.MouseToggleRequest != 0 || Keyboard.TakeSpace(g) != 0)
                {
                    Mouse.ToggleCapture(g);
                    g.Input.MouseToggleRequest = 0;
                }
            }
        }

        static void Intent(MotionState m, int a, int b)
        {
            m.IntentA = a;
            m.IntentB = b;
        }

        // The loop's velocity part: the intent's axis accelerates (going forward or back while turning drives the forward
        // and turn axes together), the others brake towards 0 (axis 5 never brakes), then this frame's motion values: the
        // mouse's when it moved, else the velocities'.
        static void Accelerate(GameState g)
        {
            var m = g.Motion;
            var v = m.Velocity;
            int a = m.IntentA, b = m.IntentB, i = 0;
            if (a > -1)
            {
                if (a == 4 && v[4] == 0) v[4] = (short)(Math.Abs((int)v[0]) * b);
                if (a == 5 && v[5] == 0) v[5] = (short)(Math.Abs((int)v[5]) * b);   // B761: the original reads v[5], not v[0]
                v[a] = (short)(v[a] + b * m.Accel[a]);
                MovePanel.ClampAxis(g, a);
                if (a == 4)
                {
                    v[0] = (short)-Math.Abs((int)v[4]);
                    v[1] = v[4];
                    MovePanel.ClampAxis(g, 0);
                    i = 2;
                    MovePanel.ClampAxis(g, 1);
                }
                if (a == 5)
                {
                    v[0] = (short)Math.Abs((int)v[5]);
                    v[1] = v[5];
                    MovePanel.ClampAxis(g, 0);
                    i = 2;
                    MovePanel.ClampAxis(g, 1);
                }
            }
            for (; i < 5; i++)
            {
                if (i == a && b * v[i] >= 0) continue;
                if (v[i] > 0)
                {
                    v[i] = (short)(v[i] - m.Decel[i]);
                    if (v[i] < 0) v[i] = 0;
                }
                else if (v[i] < 0)
                {
                    v[i] = (short)(v[i] + m.Decel[i]);
                    if (v[i] > 0) v[i] = 0;
                }
            }
            unchecked
            {
                if (m.Forward != 0 || m.Turn != 0 || m.Strafe != 0)
                {
                    m.Turn = (short)((uint)(m.Turn * 10) >> 3);
                    m.Forward = (short)((uint)(m.Forward * 20) >> 3);
                }
                else
                {
                    m.Strafe = v[2];
                    m.Turn = (short)((uint)(v[1] * 20) >> 3);
                    m.Forward = (short)((uint)((v[3] + v[0]) * 20) >> 3);
                }
            }
        }

        /// <summary>The key code of P, which ends the pause (the code the event reader gives for scan code 0x19).</summary>
        public const int PauseKey = 0x50;
        /// <summary>
        /// The pause's message (g_msg_game_paused) and the time of day's (g_fmt_time_of_day, the hour and the next). The
        /// pause key is the presentation's (Runtime/World/SimulationKeys.cs: B goes in as the original's P); when that table
        /// changes, change the key named here too.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 15.12.2026: the rebuild pauses on B, P toggles the party panel; " +
                                               "the original says: Game is paused...Press 'P' to continue")]
        public const string PausedMessage = "Game is paused...Press 'B' to continue";
        public const string TimeOfDayFormat = "It is currently between {0}:00 and {1}:00 R.S.T.";

        /// <summary>The T key's case: the message line shows the hour of the time of day and the next one.</summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "game_main_loop")]
        public static void ShowTimeOfDay(GameState g)
        {
            int hour = g.Clock.TimeOfDay >> 16;
            g.PostMessage(string.Format(TimeOfDayFormat, hour, (hour + 1) % 24));
            MessageLine.Draw(g);
        }

        /// <summary>
        /// The pause: the world and the game clock stand and the message line says so; it waits until P, held when the
        /// pause began, is let go and pressed again, takes that key, ends the message and goes on.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "game_pause")]
        [NotOriginal(NotOriginalKind.Addition, "a P pressed and let go between two ticks also ends the pause (the request its press posts is read); " +
                                               "the original reads the key without pause, the simulation once a tick; so a P held at the start, let go and pressed again " +
                                               "within one tick is missed, and P must be pressed once more")]
        public static IEnumerable<Request> Pause(GameState g)
        {
            g.WorldActive = 0;
            Ticks.Push(g, 0);
            g.PostMessage(PausedMessage);
            MessageLine.Draw(g);
            while (Keyboard.NextEvent(g, false) == PauseKey) yield return Request.Frame(1);
            g.PauseRequested = 0;
            while (Keyboard.NextEvent(g, false) != PauseKey && g.PauseRequested == 0) yield return Request.Frame(1);
            if (Keyboard.NextEvent(g, false) == PauseKey) Keyboard.NextEvent(g, true);
            g.MessageExpires = g.Clock.Ticks - 1;
            MessageLine.Expire(g);
            Ticks.Pop(g);
            g.WorldActive = 1;
            Keyboard.Drain(g);
            g.PauseRequested = 0;
        }

        /// <summary>
        /// When more than 0xB4 game clock ticks have passed since the mark, the timed scripts of the phase run: phase 4
        /// runs scripts 0x2D to 0x31 and starts again at 0, phase 3 runs 0x2E to 0x31, down to phase 0 with 0x31 alone;
        /// a later phase runs none. The phase goes on by one and the mark is the game clock.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "script_run_timed_triggers")]
        [NotOriginal(NotOriginalKind.Addition, "without a current level no script runs; the original always has one")]
        public static IEnumerable<Request> RunTimedTriggers(GameState g)
        {
            if (g.Clock.GameClock <= g.TimedScriptMark + 0xB4) yield break;
            int phase = g.TimedScriptPhase;
            if (phase == 4)
            {
                yield return Request.Call(TimedScript(g, 0x2D));
                g.TimedScriptPhase = -1;
            }
            for (int script = 0x2E; script <= 0x31; script++)
                if (phase >= 0x31 - script && phase <= 4) yield return Request.Call(TimedScript(g, script));     // the switch falls through
            g.TimedScriptPhase++;
            g.TimedScriptMark = g.Clock.GameClock;
        }

        static IEnumerable<Request> TimedScript(GameState g, int script) => g.Here != null ? TriggerScripts.Run(g, script) : Array.Empty<Request>();

        // ==== Stage "spells and rest", area 1: spell panels (begin) ====

        /// <summary>The spell panels' busy times run out (<see cref="SpellPanels.ExpireBusy"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_expire_spell_panels")]
        static void ExpireSpellPanels(GameState g) => SpellPanels.ExpireBusy(g);

        /// <summary>
        /// The party panels drawn: the presentation composes the party strip from the state (PlayScreen.Compose), so only the
        /// state of hud_draw_party_panels is kept here, an open panel to be drawn again marked drawn.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_draw_party_panels")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits, the hands and the spell panels are drawn by the presentation from the state")]
        static void DrawPartyPanels(GameState g)
        {
            for (int panel = 0; panel < 2; panel++)
                if (g.SpellPanelOpen[panel] == SpellPanels.Redraw) g.SpellPanelOpen[panel] = SpellPanels.Drawn;     // spellpanel_draw
        }

        // ==== Stage "spells and rest", area 1: spell panels (end) ====

        /// <summary>
        /// One frame of the world: the view cast and its cells marked in view, the world step, the frame's draw list
        /// (<see cref="GameState.DrawList"/>, built exactly once, as building draws random numbers, and only after this
        /// frame's cast, whose camera it projects with), then the scene frame.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/frame.c", "world_step_and_render")]
        [NotOriginal(NotOriginalKind.Placeholder, "of view_render_scene only the ray cast and the sky's seed run; " +
                                                  "view_draw_sprites builds the draw list without drawing; the scene frame is captured where the original draws")]
        [NotOriginal(NotOriginalKind.Addition, "without a level or view tables when the frame starts the cast is skipped and with it the draw list; without the draw list's tables " +
                                               "or a level and view tables after the world step the list is not built either; the original always has all three")]
        internal static IEnumerable<Request> WorldStepAndRender(GameState g)
        {
            if (g.Here != null) AnimateWallTextures(g.Here.Data.Header);
            bool cast = g.Here != null && g.View != null;
            if (cast)
            {
                RayCast.Cast(g);
                SeedAfterSky(g);
                RayCast.ApplyViewCells(g);
            }
            yield return Request.Call(WorldStep.Step(g));
            if (cast && g.Here != null && g.View != null && g.DrawTables != null) g.DrawList.Build(DrawScene.Of(g, g.DrawTables));     // view_draw_sprites, after this frame's cast
            g.Scene.Capture(g);
        }

        // ==== Stage "missing functions", area E: wall texture animation (begin) ====

        /// <summary>The wall textures the original swaps each frame, from and to (g_wall_tex_swap): four groups that go round.</summary>
        [PortedFrom("revenloft-re", "src/app/code2/main_data.c", "g_wall_tex_swap")]
        public static readonly (short From, short To)[] WallTextureSwaps =
        {
            (0x15c, 0x15d), (0x15d, 0x15e), (0x15e, 0x15c), (0xaa, 0xab), (0xab, 0xaa),
            (0x11b, 0x11c), (0x11c, 0x11d), (0x11d, 0x11b), (0x101, 0x102), (0x102, 0x101),
        };

        /// <summary>The two groups of three animated wall textures (the mirrors and their kin); their second layer is 6 further on.</summary>
        public const int AnimatedFirst = 0x242, AnimatedSecond = 0x245, AnimatedCount = 3, AnimatedLayerOffset = 6;

        /// <summary>
        /// One frame of the level's wall textures: each wall type's textures of tables 0 and 2 (the walls) go through the
        /// swap table once, then a texture of one of the two animated groups steps to the next of its group, the second
        /// layer's texture (tables 1 and 3) following it 6 on. Runs at the start of every 3D frame, before the ray cast.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/rules.c", "level_animate_wall_textures")]
        public static void AnimateWallTextures(LevelHeader h)
        {
            var t = h.TextureTables;
            if (t.Length < 4) return;
            for (int i = 0; i < 63; i++)
            {
                bool done0 = false, done2 = false;
                foreach (var (from, to) in WallTextureSwaps)
                {
                    if (t[0][i] == from && !done0) { t[0][i] = to; done0 = true; }
                    if (t[2][i] == from && !done2) { t[2][i] = to; done2 = true; }
                }
                Step(t[0], t[1], i, AnimatedFirst);
                Step(t[2], t[3], i, AnimatedFirst);
                Step(t[0], t[1], i, AnimatedSecond);
                Step(t[2], t[3], i, AnimatedSecond);
            }

            static void Step(short[] wall, short[] layer, int i, int first)
            {
                int tex = (ushort)wall[i];
                if (tex < first || tex >= first + AnimatedCount) return;
                tex++;
                if (tex >= first + AnimatedCount) tex = first;
                wall[i] = (short)tex;
                layer[i] = (short)(tex + AnimatedLayerOffset);
            }
        }

        // ==== Stage "missing functions", area E: wall texture animation (end) ====

        /// <summary>
        /// view_render_scene draws the sky on a level with a sky set (not 0xFF) whose ceiling byte is not the flat sky
        /// colour 0x2C, while the Sky option is on; view_draw_sky ends by seeding the game's random numbers from the raw
        /// tick count. Only that seed belongs to the state: the presentation draws the sky (ViewSky.Draw).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/frame.c", "view_render_scene")]
        [PortedFrom("revenloft-re", "src/engine/view/sky.c", "view_draw_sky")]
        public static void SeedAfterSky(GameState g)
        {
            var h = g.Here.Data.Header;
            if (h.Sky == 0xFF || h.CeilingColour == 0x2C || !g.SkyOption) return;      // frame.c:86-89
            g.Random.Seed(g.Clock.Ticks);                                              // sky.c:41 rng_seed(pf_ticks())
        }

        // ==== Stage "sound", area "effects and voices in the simulation": the frame's sound (begin) ====

        /// <summary>The frame's queued sound plays (snd_sfx_flush_queue, after the frame is shown).</summary>
        static void FlushSounds(GameState g) => SoundQueue.Flush(g);

        /// <summary>The ambient sound and music after the frame (snd_update_ambient, StrahdAmbient.Update).</summary>
        static void UpdateAmbient(GameState g) => StrahdAmbient.Update(g);

        // ==== Stage "sound", area "effects and voices in the simulation": the frame's sound (end) ====

        // ==== Stage "title, menus and character creation", area 1: Alt+Q (begin) ====

        /// <summary>sys_poll_quit in the frame's wait (clock_wait_ticks): the keyboard handler's pending requests applied.</summary>
        [PortedFrom("revenloft-re", "src/engine/core/sys.c", "sys_poll_quit")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 19.12.2026: the quit question of Alt+Q is left out (closing the window ends the program, the game menu's quit asks); only the requests are applied")]
        static void PollQuit(GameState g) => Keyboard.Drain(g);

        // ==== Stage "title, menus and character creation", area 1: Alt+Q (end) ====

        /// <summary>The pending story event runs (story_event_dispatch, StrahdStory.Dispatch through the story hooks).</summary>
        static IEnumerable<Request> DispatchStoryEvent(GameState g) => g.Story?.DispatchEvent() ?? Array.Empty<Request>();

        // ==== Stage "spells and rest", area 4: the game menu (begin) ====

        /// <summary>The game menu (<see cref="Simulation.GameMenu.Run"/>): the strip of rest, pray, memorize and the rest along the top.</summary>
        static IEnumerable<Request> GameMenu(GameState g) => Simulation.GameMenu.Run(g);

        // ==== Stage "spells and rest", area 4: the game menu (end) ====

        // ==== Stage "saves", area 2: quick save and quick load (begin) ====

        /// <summary>
        /// The quick save: the game into the quick save's slot (SAVE00) under the quick save's name; when the slot cannot be
        /// written the message line says so. Without the game's save layout or slots nothing happens.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_quick_save")]
        [OriginalBug("DF-E63", "after the quick save the level saving stayed inhibited until the game menu closed, so a level left before that came back as it was at the quick save: figures killed stood again, items taken lay there again (the fork's find)",
                     "no inhibit: every visited level lives in GameState.Levels and is written with each save", "src/game/save/save.c:336-338")]
        [OriginalBug("B039", "a failure left the slot folder template cut at SAVE00, so the slot lists read every slot as empty until a later success", "each slot's folder is named anew (SaveGames.SlotFolder)", "src/game/save/save.c:342-346")]
        [NotOriginal(NotOriginalKind.Addition, "the slot is written whole or not at all, so a failure is the original's failed copy (Could not quick save in the message line); " +
                                               "the original's panel for a SAVE.DAT that could not be written in the work folder (Game not quick saved ...) has no work folder to fail in")]
        static IEnumerable<Request> QuickSave(GameState g)
        {
            var l = g.SaveScreen;
            if (l == null || g.SaveStore == null) yield break;
            if (!SaveGames.Save(g, g.SaveStore, SaveGames.QuickSlot, l.QuickName)) g.PostMessage(l.QuickSaveFailed);
        }

        /// <summary>
        /// The quick load: the quick save's slot (SAVE00) loaded into the running game; when it holds no save, or none that
        /// reads, the message line says so and the game stays as it was. Without the game's save layout or slots nothing happens.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_quick_load")]
        [OriginalBug("B038", "a failure left the slot folder template cut at SAVE00, so the slot lists read every slot as empty until a later success", "each slot's folder is named anew (SaveGames.SlotFolder)", "src/game/save/save.c:358-372")]
        [OriginalBug("DF-E60", "the work folder was emptied and SAVE00 copied in before it was known that it held a readable save, and a failed read said nothing (the fork's find)",
                     "the slot is read whole first; when it holds no readable save the game stays as it was and the message line says Could not quick restore", "src/game/save/save.c:367-375")]
        static IEnumerable<Request> QuickLoad(GameState g)
        {
            var l = g.SaveScreen;
            if (l == null || g.SaveStore == null) yield break;
            var loaded = new Out<bool>();
            if (g.SaveStore.Exists(SaveGames.QuickSlot)) yield return Request.Call(SaveGames.Load(g, g.SaveStore, SaveGames.QuickSlot, loaded));
            if (!loaded.Value) g.PostMessage(l.QuickRestoreFailed);
        }

        // ==== Stage "saves", area 2: quick save and quick load (end) ====

    }
}
