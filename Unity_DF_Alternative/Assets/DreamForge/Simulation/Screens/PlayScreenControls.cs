// SPDX-License-Identifier: GPL-3.0-only
// The play screen's controls: which part of the screen a click goes to (click areas, first match wins), how the
// movement panel and the 3D view move the party (movement zones), and where the menu opens. A descriptor from the
// game's profile (docs/architecture.md, "Screens"), in original screen pixels (x = column, y = row, edges included).
using System;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// What a click area does. <see cref="Menu"/> and <see cref="Load"/> open the engine's menu and its list of saves (the
    /// presentation's); <see cref="GameMenu"/> opens the game's own (<see cref="GameState.OwnMenu"/>), <see cref="Options"/> its options (<see cref="GameState.OwnOptions"/>; a game without: the presentation's).
    /// </summary>
    public enum ScreenAction { None, View, Hand, Caster, Portrait, SpellBar, StepToggle, MovePanel, Menu, Load, GameMenu, QuickSave, QuickLoad, Automap, Options }

    /// <summary>How a movement zone moves the party.</summary>
    public enum Move { None, Forward, Back, TurnLeft, TurnRight, StrafeLeft, StrafeRight, ForwardTurnLeft, ForwardTurnRight }

    /// <summary>A part of the screen a click goes to. <see cref="Member"/>: the party member (hands, caster icon,
    /// portrait); <see cref="Index"/>: the hand (0, 1) or the spell bar (0, 1).</summary>
    public readonly struct ClickArea
    {
        public readonly ScreenBox Box;
        public readonly ScreenAction Action;
        public readonly int Member, Index;
        public ClickArea(ScreenBox box, ScreenAction action, int member = -1, int index = 0)
        {
            Box = box; Action = action; Member = member; Index = index;
        }
    }

    /// <summary>A zone of the movement panel or the 3D view, and the move a click or a held button there makes.</summary>
    public readonly struct MoveZone
    {
        public readonly ScreenBox Box;
        public readonly Move Move;
        /// <summary>
        /// The movement intent a held button here sets, as the original's tables give it: the axis (0 forward/back,
        /// 1 turn, 2 strafe, 3 forward from the panel's double arrow, 4 forward while turning) and its sense (-1, 1).
        /// </summary>
        public readonly int Intent, Sense;
        public MoveZone(ScreenBox box, Move move) { Box = box; Move = move; Intent = 0; Sense = 0; }
        public MoveZone(ScreenBox box, Move move, int intent, int sense) { Box = box; Move = move; Intent = intent; Sense = sense; }
    }

    public sealed class PlayScreenControls
    {
        /// <summary>The click areas in the order they are tried.</summary>
        public ClickArea[] Areas = Array.Empty<ClickArea>();
        /// <summary>The movement panel's zones (a click in the panel outside them does nothing).</summary>
        public MoveZone[] PanelZones = Array.Empty<MoveZone>();
        /// <summary>The 3D view's zones, used when a click in the view hit nothing to use; zone i shows cursor 3 + i
        /// while held.</summary>
        public MoveZone[] ViewZones = Array.Empty<MoveZone>();
        /// <summary>The pointer at this screen row or above opens the menu (-1: no such row; a menu button instead).</summary>
        public int MenuEdgeRow = -1;
        /// <summary>A right click below this screen row waits for a second one (a double click).</summary>
        public int DeferBelowRow = Mouse.DeferBelowRow;
        /// <summary>The cursor (picture of the profile's cursor entry) over something in the view to use or talk to.</summary>
        public int UseCursor = 11;

        /// <summary>The first click area containing (<paramref name="x"/>, <paramref name="y"/>); Action None if there is none.</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click")]
        public ClickArea AreaAt(int x, int y)
        {
            foreach (var a in Areas)
                if (a.Box.Contains(x, y)) return a;
            return default;
        }

        /// <summary>The index of the first zone of <paramref name="zones"/> containing (<paramref name="x"/>,
        /// <paramref name="y"/>), or -1.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/movepanel.c", "mouse_click_move")]
        [NotOriginal(NotOriginalKind.Placeholder, "a zone gives a direction only: the party moves at fixed speeds, not limited by the distance from the view's edge")]
        public static int ZoneAt(MoveZone[] zones, int x, int y)
        {
            if (zones == null) return -1;
            for (int i = 0; i < zones.Length; i++)
                if (zones[i].Box.Contains(x, y)) return i;
            return -1;
        }

        /// <summary>The move of the zone under (<paramref name="x"/>, <paramref name="y"/>), or None.</summary>
        public static Move MoveAt(MoveZone[] zones, int x, int y)
        {
            int i = ZoneAt(zones, x, y);
            return i < 0 ? Move.None : zones[i].Move;
        }
    }
}
