// SPDX-License-Identifier: GPL-3.0-only
// When mouse look holds the pointer at the centre of the 3D view and when it lets it go, and where its crosshair looks for
// something to click beside its middle (docs/architecture.md, "Presentation").
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The pointer in mouse look. Locked, it is hidden and stands for the centre of the 3D view: the mouse turns and tilts,
    /// and a click acts there. It is free, with the original's cursor and clicks, while
    /// <list type="bullet">
    /// <item>mouse look is off (the setting, or M for the running game),</item>
    /// <item>something else has the mouse: the menu, the character sheet (M, P), the game's inventory (S), the view from
    /// above, a question of the game (<see cref="PointerQuestion.Place"/>),</item>
    /// <item>the switch key freed it (left Alt or Option), for the party strip and the menu row: until it is pressed again,</item>
    /// <item>Esc freed it: then the next click locks it again and does nothing else, and so does the switch key.</item>
    /// </list>
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "mouse look; the original's pointer is always free")]
    public sealed class MouseLookPointer
    {
        enum Freed { No, ByKey, ByEsc }

        Freed freed, before;   // before: what the switch key's press now held found
        bool keyDown, canUndo;

        /// <summary>The pointer is locked this frame.</summary>
        public bool Locked { get; private set; }

        /// <summary>
        /// One frame. <paramref name="lookOn"/>: mouse look is on; <paramref name="otherHasMouse"/>: menu, sheet, inventory,
        /// question or view from above; <paramref name="switchHeld"/>: the switch key is down, which switches when it goes down;
        /// <paramref name="otherKey"/>: a key that makes it part of a shortcut goes down or is held (Alt+Tab), which takes the
        /// switch back; <paramref name="escPressed"/>, <paramref name="clickPressed"/>: Esc or a mouse button went down this
        /// frame. Returns whether that click reaches the game (false for the click that only locks the pointer again).
        /// </summary>
        public bool Update(bool lookOn, bool otherHasMouse, bool switchHeld, bool otherKey, bool escPressed, bool clickPressed)
        {
            if (switchHeld && otherKey) Undo();
            else if (switchHeld && !keyDown && lookOn && !otherHasMouse)
            {
                before = freed;
                freed = freed == Freed.No ? Freed.ByKey : Freed.No;
                canUndo = true;
            }
            if (!switchHeld) canUndo = false;
            keyDown = switchHeld;
            if (!lookOn)
            {
                freed = Freed.No;
                canUndo = false;
            }
            else if (escPressed && Locked) freed = Freed.ByEsc;   // Esc frees a locked pointer; with the menu open it only closes the menu
            bool blocked = !lookOn || otherHasMouse;
            bool relock = freed == Freed.ByEsc && !blocked && clickPressed && !escPressed;
            if (relock) freed = Freed.No;
            Locked = !blocked && freed == Freed.No;
            return clickPressed && !relock;
        }

        /// <summary>The window lost the keyboard: a switch key still down belonged to the system's shortcut (Alt+Tab), so its switch is taken back.</summary>
        public void FocusLost() => Undo();

        void Undo()
        {
            if (canUndo) freed = before;
            canUndo = false;
        }
    }

    /// <summary>How far beside its middle mouse look's crosshair finds something to click.</summary>
    [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: a click just beside an item or a figure takes it; the original's pointer has to hit it")]
    public static class CrosshairReach
    {
        /// <summary>Pixels of the play screen, about 2.6 degrees; the crosshair's arms are 3 long.</summary>
        public const int Radius = 8;

        /// <summary>The places to look at, the nearest first, without the middle itself; of places as far the upper, then the left one.</summary>
        public static readonly (int X, int Y)[] Offsets = MakeOffsets();

        static (int X, int Y)[] MakeOffsets()
        {
            var all = new List<(int X, int Y)>();
            for (int y = -Radius; y <= Radius; y++)
                for (int x = -Radius; x <= Radius; x++)
                    if ((x != 0 || y != 0) && x * x + y * y <= Radius * Radius) all.Add((x, y));
            all.Sort((a, b) => (a.X * a.X + a.Y * a.Y, a.Y, a.X).CompareTo((b.X * b.X + b.Y * b.Y, b.Y, b.X)));
            return all.ToArray();
        }
    }
}
