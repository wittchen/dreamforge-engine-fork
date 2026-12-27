// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: its main loop. Each frame reads the keys and the mouse, accelerates and brakes the movement axes, moves
// the party, the doors and the world, draws, waits two ticks, and runs the clicks, the clock, the hour's own rules, the
// fields that push and the level's timed scripts.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetMainLoop
    {
        /// <summary>The ticks the loop waits per frame from the frame mark.</summary>
        public const int FrameTicks = 2;

        /// <summary>The two levels in which something is heard now and then, and its sound, counted from the world's.</summary>
        const int FirstHaunted = 0x1e, LastHaunted = 0x1f, HauntedSound = 0x3b;

        [NotOriginal(NotOriginalKind.Addition, "the wording is the engine's own")]
        public const string TimeOfDayFormat = "The hour is between {0}:00 and {1}:00.";

        [PortedFrom("prophet-code2", "0x0003d010, 0x0003c534")]
        public static IEnumerable<Request> Loop(GameState g)
        {
            var m = g.Motion;
            var hooks = (ProphetHooks)g.Story;
            Keyboard.Drain(g);
            MovePanel.ResetLimits(g);
            PartyDrive.LoopBegins(g);
            g.PauseRequested = 0;
            for (;;)
            {
                m.Forward = 0;
                m.Turn = 0;
                m.Strafe = 0;
                MovePanel.PollMoveInput(g);
                yield return Request.Call(Keys(g));
                yield return Request.Call(Autosave.EachRound(g));
                Keyboard.Drain(g);
                PartyDrive.Accelerate(g);
                m.IntentA = -1;
                if (g.PauseRequested != 0)
                {
                    yield return Request.Call(GamePause.Run(g));
                    WorldClicks.Flush(g);
                }
                Keyboard.Drain(g);
                Ticks.FrameMark(g);
                HandUse.ExpireTimers(g);
                MemberEffects.ExpireEffects(g);
                yield return Request.Call(ProphetHeight.Land(g));
                SpellPanels.ExpireBusy(g);
                Mouse.TakeTurn(g);
                if (!MenzoHeight.CanWalk(g) || g.Clock.GameClock < hooks.HeldFastUntil) m.Forward = m.Strafe = 0;      // who only levitates or is held fast turns, but does not walk
                bool walks = m.Forward != 0 || m.Strafe != 0;
                if (g.Here != null) yield return Request.Call(PartyMotion.MotionUpdate(g));
                if (g.Here != null && walks) yield return Request.Call(ProphetMissiles.Met(g));
                if (g.Here != null) yield return Request.Call(ProphetFilmsEnd.Step(g, hooks));
                g.Here?.Doors.Step();
                yield return Request.Call(WorldStepAndRender(g));
                yield return Request.Call(ProphetStory.WardingScrollRead(g, hooks));
                SoundQueue.Flush(g);
                ProphetMusic.Follow(g, hooks);
                yield return Request.Frame(FrameTicks);
                EnemySight.AfterFrame(g);
                Keyboard.Drain(g);
                if (g.PendingStoryEvent != 0) yield return Request.Call(g.Story.DispatchEvent());
                yield return Request.Call(MenuOverlay.OnEscape(g));
                ProphetHeight.TakeBar(g, hooks);
                if (WorldClicks.Pending(g)) yield return Request.Call(WorldClicks.Dispatch(g));
                else Keyboard.Drain(g);
                MenzoHeight.FollowBar(g);
                MessageLine.Draw(g);
                MessageLine.Expire(g);
                int hour = g.Clock.TimeOfDay >> 16;
                yield return Request.Call(GameClock.AdvanceTime(g));
                yield return Request.Call(hooks.HourPassed(hour));
                if (g.ViewSpin != 0) g.Facing = (g.Facing + (g.StepMovement ? 0x5a : 0xf)) % 360;
                yield return Request.Call(ProphetCells.Push(g, hooks));
                if (g.Input.MouseToggleRequest != 0 || Keyboard.TakeSpace(g) != 0)
                {
                    Mouse.ToggleCapture(g);
                    g.Input.MouseToggleRequest = 0;
                }
                if (g.Here == null) continue;
                ProphetCombat.BurningSuffer(g);
                yield return Request.Call(StrahdMainLoop.RunTimedTriggers(g));
                if (g.Level >= FirstHaunted && g.Level <= LastHaunted && Monsters.Below(g, 1000) == 0)
                {
                    SoundQueue.Queue(g, g.WorldSoundBase + HauntedSound, SoundQueue.FullVolume, 0, 1);
                    SoundQueue.Flush(g);
                }
                yield return Request.Call(ProphetDesert.Stay(g, hooks));
            }
        }

        /// <summary>This frame's key: the movement keys set the axis to drive, F1 to F4 give the item on the cursor to a member, S saves and Shift+R loads quickly, T tells the time.</summary>
        [PortedFrom("prophet-code2", "0x0003c9ac")]
        static IEnumerable<Request> Keys(GameState g)
        {
            var m = g.Motion;
            bool Down(int scan) => Keyboard.IsDown(g, scan);
            // The axis 4 or 5 goes forward or back while turning.
            int Going(int axis) => Down(Keyboard.ScanUp) ? 4 : Down(Keyboard.ScanDown) ? 5 : axis;
            int key = (ushort)Keyboard.NextEvent(g, false);
            switch (key)
            {
                case 0x149: PartyDrive.Intent(m, Going(1), 1); break;
                case 0x147: PartyDrive.Intent(m, Going(1), -1); break;
                case 0x148:
                    if (Down(Keyboard.ScanHome)) PartyDrive.Intent(m, 4, -1);
                    else if (Down(Keyboard.ScanPageUp)) PartyDrive.Intent(m, 4, 1);
                    else PartyDrive.Intent(m, 0, -1);
                    break;
                case 0x150:
                    if (Down(Keyboard.ScanHome)) PartyDrive.Intent(m, 5, -1);
                    else if (Down(Keyboard.ScanPageUp)) PartyDrive.Intent(m, 5, 1);
                    else PartyDrive.Intent(m, 0, 1);
                    break;
                case 0x14d:
                case 0x151: PartyDrive.Intent(m, 2, 1); break;
                case 0x14b:
                case 0x14f: PartyDrive.Intent(m, 2, -1); break;
                case 0x14c:
                    Array.Clear(m.Velocity, 0, MotionState.Axes);
                    m.IntentA = -1;
                    break;
                case 0x13b:
                case 0x13c:
                case 0x13d:
                case 0x13e: PartyInventory.StowHeld(g, key - 0x13b); break;
                case 0x53:
                    yield return Request.Call(SaveScreens.QuickSave(g));
                    break;
                case 0x52:
                    if (Keyboard.ShiftState(g, Keyboard.ShiftLeft | Keyboard.ShiftRight) != 0) yield return Request.Call(SaveScreens.QuickLoad(g));
                    break;
                case 0x54:
                    int hour = g.Clock.TimeOfDay >> 16;
                    g.PostMessage(string.Format(g.Phrase(TimeOfDayFormat), hour, (hour + 1) % 24));
                    MessageLine.Draw(g);
                    break;
            }
        }

        /// <summary>One frame of the world: the light and the changing walls, what is seen, the world step, the draw list, then the scene frame.</summary>
        [PortedFrom("prophet-code2", "0x0003b580")]
        [NotOriginal(NotOriginalKind.Addition, "without a level or view tables nothing is cast and drawn; the scene frame is captured where the original draws")]
        internal static IEnumerable<Request> WorldStepAndRender(GameState g)
        {
            Cast(g);
            yield return Request.Call(WorldStep.Step(g));
            ProphetVoice.Step(g);
            Show(g);
        }

        /// <summary>A frame in which only the picture goes on: while something sinks, opens or hatches.</summary>
        [PortedFrom("prophet-code2", "0x0003b580")]
        internal static IEnumerable<Request> Render(GameState g)
        {
            Cast(g);
            Show(g);
            SoundQueue.Flush(g);
            yield break;
        }

        static void Cast(GameState g)
        {
            if (g.Here == null || g.View == null) return;
            ProphetView.Update(g);
            SightCast.Cast(g);
        }

        static void Show(GameState g)
        {
            if (g.Here != null && g.View != null && g.DrawTables != null) g.DrawList.Build(DrawScene.Of(g, g.DrawTables));
            g.Scene.Capture(g);
        }
    }
}
