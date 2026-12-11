// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's main loop and the program entry that calls it (revenloft-re src/app/code2/main.c): each frame
// reads the movement keys and the mouse, accelerates and brakes the six movement axes, moves, draws, waits two ticks,
// then runs the story event, the menu, the clicks, the message line, the clock, the spin of the view and the timed
// scripts. A call not ported yet stands at its place as a marked placeholder.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdMainLoop
    {
        /// <summary>The ticks the loop waits per frame from the frame mark (clock_wait_ticks(2, 0)).</summary>
        public const int FrameTicks = 2;

        /// <summary>
        /// The program entry: clears the first four quest flag words, puts the party at the middle of cell
        /// (<paramref name="startX"/>, <paramref name="startY"/>) facing <paramref name="startFacing"/>, starts the game in
        /// <paramref name="startLevel"/>, schedules story event 9999 and runs the main loop until the game ends. The
        /// defaults are the original's: level 0x16, cell (4, 4), facing 270.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "main")]
        [NotOriginal(NotOriginalKind.Placeholder, "the four environment variables of the developer start-up hook are the parameters; the ray caster's state is not cleared (not ported)")]
        public static IEnumerable<Request> Main(GameState g, int startLevel = 0x16, int startX = 4, int startY = 4, int startFacing = 0x10e)
        {
            for (int i = 0; i < 4; i++) g.QuestFlags[i] = 0;
            g.PartyX = startX << 16 | 0x8000;
            g.PartyY = startY << 16 | 0x8000;
            g.Facing = startFacing;
            GameInit(g, startLevel);
            g.PendingStoryEvent = GameState.LoadStoryEvent;
            yield return Request.Call(Loop(g));
            GameExit(g);
        }

        /// <summary>
        /// The main loop. Per frame: the movement intent from the keys (Home, PgUp, Up, Down, Left, Right, End, PgDn and
        /// the keypad's 5, combined with a second held key) and the mouse; the velocities accelerated on the intent's axis
        /// and braked on the others; this frame's forward, turn and strafe values; the frame drawn; two ticks from the
        /// frame mark; then the end-of-frame work. Ends only when quitting is requested.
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
                        QuickSave(g);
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
                        if (Keyboard.ShiftState(g, Keyboard.ShiftLeft | Keyboard.ShiftRight) != 0) QuickLoad(g);
                        break;
                    case 0x54:
                        ShowTimeOfDay(g);
                        break;
                }
                Keyboard.Drain(g);
                if (g.PauseRequested != 0) Pause(g);
                Keyboard.Drain(g);
                Accelerate(g);
                Keyboard.Drain(g);
                m.IntentA = -1;
                Ticks.FrameMark(g);
                ExpireHandTimers(g);
                ExpireEffects(g);
                ExpireSpellPanels(g);
                Mouse.TakeTurn(g);
                if (g.Here != null) yield return Request.Call(PartyMotion.MotionUpdate(g));   // without a level the party stands
                g.Here?.Doors.Step();
                WorldStepAndRender(g);
                // gfx_page_show and the page flip: the presentation shows the frame the runner hands it
                DrawPartyPanels(g);
                FlushSounds(g);
                UpdateAmbient(g);
                yield return Request.Frame(FrameTicks);
                if (QuitRequested(g)) yield break;
                if (g.PendingStoryEvent != 0) yield return Request.Call(DispatchStoryEvent(g));
                if (g.MenuRequest != 0) GameMenu(g);
                if (WorldClicks.Pending(g)) yield return Request.Call(WorldClicks.Dispatch(g));
                else Keyboard.Drain(g);     // ui_click_dispatch with no click waiting: only its sys_poll_quit
                MessageDraw(g);
                MessageExpire(g);
                AdvanceTime(g);
                if (g.ViewSpin != 0) g.Facing = (g.Facing + (g.StepMovement ? 0x5a : 0xf)) % 360;
                RunTimedTriggers(g);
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

        // ---- the calls not ported yet, at their places ----

        [NotOriginal(NotOriginalKind.Placeholder, "game_init: only enters the start level (loading, party set-up and the screen come with their ports)")]
        static void GameInit(GameState g, int level) => g.EnterLevel(level);

        [NotOriginal(NotOriginalKind.Placeholder, "game_exit: the host ends the game")]
        static void GameExit(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "save_quick_save: not ported")]
        static void QuickSave(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "save_quick_load: not ported")]
        static void QuickLoad(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "the time of day key (T): the message is not shown yet")]
        static void ShowTimeOfDay(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "game_pause: the pause screen is not ported; the request is cleared as game_pause does at its end")]
        static void Pause(GameState g)
        {
            Keyboard.Drain(g);
            g.PauseRequested = 0;
        }

        [NotOriginal(NotOriginalKind.Placeholder, "party_expire_hand_timers: not ported")]
        static void ExpireHandTimers(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "party_expire_effects: not ported")]
        static void ExpireEffects(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "hud_expire_spell_panels: not ported")]
        static void ExpireSpellPanels(GameState g) { }

        [PortedFrom("revenloft-re", "src/game/world/frame.c", "world_step_and_render")]
        [NotOriginal(NotOriginalKind.Placeholder, "wall textures do not animate, figures and missiles do not step yet, and of view_render_scene only the ray cast and the sky's seed run; the scene frame is captured where the original draws")]
        [NotOriginal(NotOriginalKind.Addition, "without a level or view tables the cast is skipped; the original always has both")]
        static void WorldStepAndRender(GameState g)
        {
            if (g.Here != null && g.View != null)
            {
                RayCast.Cast(g);
                SeedAfterSky(g);
                RayCast.ApplyViewCells(g);
            }
            g.Scene.Capture(g);
        }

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

        [NotOriginal(NotOriginalKind.Placeholder, "hud_draw_party_panels: drawn by the presentation")]
        static void DrawPartyPanels(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "snd_sfx_flush_queue: not ported")]
        static void FlushSounds(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "snd_update_ambient: not ported")]
        static void UpdateAmbient(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "sys_poll_quit in clock_wait_ticks: the quit prompt is not ported; Alt+Q ends the loop")]
        static bool QuitRequested(GameState g)
        {
            Keyboard.Drain(g);
            return (g.Input.SystemFlags & Keyboard.SystemQuit) != 0;
        }

        [NotOriginal(NotOriginalKind.Placeholder, "story_event_dispatch: runs the game's story hook when there is one (its port comes with the story rules)")]
        static IEnumerable<Request> DispatchStoryEvent(GameState g) => g.Story?.DispatchEvent() ?? Array.Empty<Request>();

        [NotOriginal(NotOriginalKind.Placeholder, "game_menu: the presentation opens the menu on the event")]
        static void GameMenu(GameState g)
        {
            g.Events.Post(GameEventKind.OpenMenu);
            g.MenuRequest = 0;
        }

        [NotOriginal(NotOriginalKind.Placeholder, "hud_msg_draw: not ported")]
        static void MessageDraw(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "hud_msg_expire: not ported")]
        static void MessageExpire(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "clock_advance_time: the time of day does not advance yet")]
        static void AdvanceTime(GameState g) { }

        [NotOriginal(NotOriginalKind.Placeholder, "script_run_timed_triggers: not ported")]
        static void RunTimedTriggers(GameState g) { }
    }
}
