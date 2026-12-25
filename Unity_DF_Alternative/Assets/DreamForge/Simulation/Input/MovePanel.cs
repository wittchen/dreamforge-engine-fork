// SPDX-License-Identifier: GPL-3.0-only
// The mouse as movement: a held button on the movement panel (the compass) or on a zone around the 3D view sets the
// movement intent, a view zone also the speed limits by the distance from the view's edge; the captured mouse gives
// forward and turn values. And the speed limits of the movement axes. revenloft-re src/game/ui/movepanel.c,
// src/game/party/movement.c. The zones and their intents come from the game's controls (PlayScreenControls).
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class MovePanel
    {
        /// <summary>S's movement panel: screen rows 0x124..0x187, columns 0x7e..0xc3 (edges included).</summary>
        public const int PanelRow0 = 0x124, PanelRow1 = 0x187, PanelCol0 = 0x7e, PanelCol1 = 0xc3;

        /// <summary>The movement panel of the game's play screen, where a held button moves the party and the pointer is kept while it does (its click area, <see cref="ScreenAction.MovePanel"/>); S's without one.</summary>
        public static ScreenBox PanelBox(GameState g)
        {
            if (g.Controls != null)
                foreach (var a in g.Controls.Areas)
                    if (a.Action == ScreenAction.MovePanel) return a.Box;
            return new ScreenBox(PanelCol0, PanelRow0, PanelCol1 - PanelCol0 + 1, PanelRow1 - PanelRow0 + 1);
        }
        /// <summary>The zones around the 3D view: rows 4 up to 0x104, columns 0x11 up to 0x120 (ends excluded).</summary>
        public const int ViewRow0 = 4, ViewRowEnd = 0x104, ViewCol0 = 0x11, ViewColEnd = 0x120;
        /// <summary>The speed limit at a view zone's edge; it falls by one per pixel towards the view's centre.</summary>
        const int EdgeLimit = 0x56;
        /// <summary>The captured mouse's forward value is kept within this, and drags by this per frame with the right button.</summary>
        const int CaptureMax = 0xa0, CaptureDrag = 8;

        /// <summary>A click started on the border of the 3D view: the view zones take the held button.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/movepanel.c", "mouse_begin_view_click")]
        public static void BeginViewClick(GameState g) => g.Input.ViewZoneActive = 1;

        /// <summary>
        /// The left button is held at screen row <paramref name="x"/>, column <paramref name="y"/>: on the movement panel the
        /// zone under it sets the movement intent; on a zone around the 3D view (once a click there began) it sets the
        /// intent and the speed limits by the distance from the view's edge and remembers the zone (3 + its index).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/movepanel.c", "mouse_click_move")]
        [NotOriginal(NotOriginalKind.Addition, "the owner, 25.12.2026: a click while mouse look looks around never walks the party")]
        public static void ClickMove(GameState g, int x, int y)
        {
            var s = g.Input;
            var zones = g.Controls;
            if (s.ViewZoneActive == 0 && PanelBox(g).Contains(y, x))
            {
                s.MovePanelActive = 1;
                int i = zones == null ? -1 : PlayScreenControls.ZoneAt(zones.PanelZones, y, x);
                if (i < 0) return;
                Keyboard.Drain(g);      // a key's request is applied before the click overwrites it
                g.Motion.IntentA = zones.PanelZones[i].Intent;
                g.Motion.IntentB = zones.PanelZones[i].Sense;
            }
            else if (s.ViewZoneActive != 0 && !s.Looking && x >= ViewRow0 && x < ViewRowEnd && y >= ViewCol0 && y < ViewColEnd)
            {
                s.ViewZoneActive = 1;
                int i = zones == null ? -1 : PlayScreenControls.ZoneAt(zones.ViewZones, y, x);
                if (i < 0) return;
                Keyboard.Drain(g);
                g.Motion.IntentA = zones.ViewZones[i].Intent;
                g.Motion.IntentB = zones.ViewZones[i].Sense;
                switch (i)
                {
                    case 0: LimitWalk(g, 0, EdgeLimit - (x - 4)); SetLimit(g, 1, EdgeLimit - (y - 0x20)); break;
                    case 1: LimitWalk(g, 0, EdgeLimit - (x - 4)); break;
                    case 2: LimitWalk(g, 0, EdgeLimit - (x - 4)); SetLimit(g, 1, EdgeLimit - (0x120 - y)); break;
                    case 3: SetLimit(g, 1, EdgeLimit - (y - 0x20)); break;
                    case 4: SetLimit(g, 1, EdgeLimit - (0x120 - y)); break;
                    case 5: LimitWalk(g, 2, EdgeLimit - y + 0x20); break;
                    case 6: LimitWalk(g, 0, EdgeLimit - (0x104 - x)); break;
                    case 7: LimitWalk(g, 2, EdgeLimit - (0x120 - y)); break;
                }
                s.ViewZoneActive = i + 3;
            }
        }

        /// <summary>
        /// The mouse as this frame's movement. Captured: the motion counters give forward (rows) and turn (columns), the
        /// right button drags forward by 8 per frame, kept within ±0xa0. Pointer: no motion; the left button runs
        /// <see cref="ClickMove"/>, no button ends the held zones.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/movepanel.c", "mouse_poll_move_input")]
        public static void PollMoveInput(GameState g)
        {
            var s = g.Input;
            var m = g.Motion;
            Keyboard.Drain(g);      // sys_poll_quit
            s.PointerButtons = s.Buttons;
            if (s.PointerMode == 0)
            {
                Mouse.GetMotion(g, out int forward, out int turn);
                m.Forward = forward;
                m.Turn = turn;
                m.Strafe = 0;
                if ((s.PointerButtons & Mouse.ButtonRight) != 0)
                {
                    if (m.MouseTurnAccum == 0) m.MouseTurnAccum = m.Forward;
                    m.MouseTurnAccum -= CaptureDrag;
                    m.Forward = m.MouseTurnAccum;
                }
                else m.MouseTurnAccum = 0;
                if (m.Forward < -CaptureMax) m.Forward = -CaptureMax;
                if (m.Forward > CaptureMax) m.Forward = CaptureMax;
                return;
            }
            m.Turn = 0;
            m.Forward = 0;
            m.Strafe = 0;
            if (s.PointerButtons != 0)
            {
                if ((s.PointerButtons & Mouse.ButtonLeft) != 0) ClickMove(g, s.PointerRow, s.PointerCol);
            }
            else
            {
                s.MovePanelActive = 0;
                if (s.ViewZoneActive != 0)
                {
                    s.ViewZoneActive = 0;
                    ResetLimits(g);
                }
            }
        }

        /// <summary>Clamps the velocity of axis <paramref name="i"/> to ± its limit.</summary>
        [PortedFrom("revenloft-re", "src/game/party/movement.c", "move_clamp_axis")]
        public static void ClampAxis(GameState g, int i)
        {
            var m = g.Motion;
            if (m.Velocity[i] > m.Limit[i]) m.Velocity[i] = m.Limit[i];
            else if (m.Velocity[i] < -m.Limit[i]) m.Velocity[i] = (short)-m.Limit[i];
        }

        [PortedFrom("revenloft-re", "src/game/party/movement.c", "move_set_limit")]
        public static void SetLimit(GameState g, int i, int v) => g.Motion.Limit[i] = (short)v;

        /// <summary>A view zone's limit for a walking axis; a zone only slows down, so no more than the style's own limit (the original's lies above every zone's).</summary>
        [NotOriginal(NotOriginalKind.Addition, "the zones' edge would walk faster than the fork's full pace, which lies below the original's")]
        static void LimitWalk(GameState g, int i, int v) => SetLimit(g, i, System.Math.Min(v, MotionState.LimitsOf(g.Style)[i]));

        /// <summary>The six speed limits back to their defaults.</summary>
        [PortedFrom("revenloft-re", "src/game/party/movement.c", "move_reset_limits")]
        public static void ResetLimits(GameState g) => System.Array.Copy(MotionState.LimitsOf(g.Style), g.Motion.Limit, MotionState.Axes);
    }
}
