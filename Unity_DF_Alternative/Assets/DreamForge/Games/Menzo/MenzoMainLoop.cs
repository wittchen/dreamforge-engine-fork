// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: its main loop. Each frame reads the keys and the mouse, accelerates and brakes the movement axes, then
// pauses when asked to, moves the party or its boat, shows the world map when the party left for it, moves the doors, draws,
// waits two ticks, and runs the clicks, the message line, the clock and the spin of the view.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoMainLoop
    {
        /// <summary>The ticks the loop waits per frame from the frame mark.</summary>
        public const int FrameTicks = 2;

        [NotOriginal(NotOriginalKind.Addition, "the wording is the engine's own")]
        public const string TimeOfDayFormat = "The hour is between {0}:00 and {1}:00.";

        [PortedFrom("menzo-code2", "0x00033500")]
        [NotOriginal(NotOriginalKind.Placeholder, "the side blinds with their keys, comma and period, are left out (the lead, 22.12.2026)")]
        [OriginalBug("DF-E688", "the clicks made while the game was paused were kept and ran once it went on: a door, a blow, an item taken up",
                     "Thomas, 23.12.2026: they are dropped, as in Stone Prophet", "0x00032e94")]
        public static IEnumerable<Request> Loop(GameState g)
        {
            var m = g.Motion;
            var boat = (g.Story as MenzoHooks)?.Boat;
            Keyboard.Drain(g);
            MovePanel.ResetLimits(g);
            PartyDrive.LoopBegins(g);
            g.PauseRequested = 0;
            if (g.WorldMapPending) yield return Request.Call(MenzoWorldMap.Run(g));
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
                MenzoStory.FigurineTires(g);
                yield return Request.Call(MenzoHeight.Land(g));
                SpellPanels.ExpireBusy(g);
                Mouse.TakeTurn(g);
                if (boat != null && boat.Rides || !MenzoHeight.CanWalk(g)) m.Forward = m.Strafe = 0;      // who rides or only levitates turns, but does not walk
                if (g.Here != null) yield return Request.Call(PartyMotion.MotionUpdate(g));
                boat?.Step(g);
                if (g.WorldMapPending)
                {
                    yield return Request.Call(MenzoWorldMap.Run(g));
                    continue;
                }
                g.Here?.Doors.Step();
                yield return Request.Call(WorldStepAndRender(g));
                SoundQueue.Flush(g);
                MenzoMusic.Follow(g);
                yield return Request.Frame(FrameTicks);
                EnemySight.AfterFrame(g);
                Keyboard.Drain(g);
                if (g.PendingStoryEvent != 0) yield return Request.Call(g.Story.DispatchEvent());
                yield return Request.Call(MenuOverlay.OnEscape(g));
                MenzoHeight.TakeBar(g);
                if (WorldClicks.Pending(g)) yield return Request.Call(WorldClicks.Dispatch(g));
                else Keyboard.Drain(g);
                MenzoHeight.FollowBar(g);
                MessageLine.Draw(g);
                MessageLine.Expire(g);
                yield return Request.Call(GameClock.AdvanceTime(g));
                MenzoHelm.ClockWentOn(g);
                if (g.ViewSpin != 0) g.Facing = (g.Facing + (g.StepMovement ? 0x5a : 0xf)) % 360;
                if (g.Input.MouseToggleRequest != 0 || Keyboard.TakeSpace(g) != 0)
                {
                    Mouse.ToggleCapture(g);
                    g.Input.MouseToggleRequest = 0;
                }
            }
        }

        /// <summary>This frame's key: the movement keys set the axis to drive, T tells the time, S is the quick save, Shift and R the quick load.</summary>
        [PortedFrom("menzo-code2", "0x00032f30")]
        static IEnumerable<Request> Keys(GameState g)
        {
            var m = g.Motion;
            bool Down(int scan) => Keyboard.IsDown(g, scan);
            // The axis 4 or 5 goes forward or back while turning.
            int Going(int axis) => Down(Keyboard.ScanUp) ? 4 : Down(Keyboard.ScanDown) ? 5 : axis;
            switch ((ushort)Keyboard.NextEvent(g, false))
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

        /// <summary>One frame of the world: the colours, the light and the changing walls, what is seen, the world step, the draw list, then the scene frame.</summary>
        [PortedFrom("menzo-code2", "0x00031e7c")]
        [NotOriginal(NotOriginalKind.Addition, "without a level or view tables nothing is cast and drawn; the scene frame is captured where the original draws")]
        internal static IEnumerable<Request> WorldStepAndRender(GameState g)
        {
            bool cast = g.Here != null && g.View != null;
            if (cast)
            {
                g.PaletteSet = MenzoSight.Set(g);
                MenzoView.Update(g);
                SightCast.Cast(g);
            }
            yield return Request.Call(WorldStep.Step(g));
            if (cast && g.Here != null && g.DrawTables != null) g.DrawList.Build(DrawScene.Of(g, g.DrawTables));
            g.Scene.Capture(g);
            if (!(g.Story is MenzoHooks hooks)) yield break;
            hooks.Boat.Draw(g);
            MenzoCombat.FigurineStep(g, hooks);
        }
    }
}
