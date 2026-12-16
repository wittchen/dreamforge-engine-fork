// SPDX-License-Identifier: GPL-3.0-only
// When mouse look holds the pointer at the centre of the 3D view and when it lets it go (docs/architecture.md, "Presentation").
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The pointer in mouse look. Locked, it is hidden and stands for the centre of the 3D view: the mouse turns and tilts,
    /// and the original's clicks act there. It is free, with the original's cursor and clicks, while
    /// <list type="bullet">
    /// <item>mouse look is off (the setting, or M for the running game),</item>
    /// <item>something else has the mouse: the menu, the character sheet (M, P), the game's inventory (S), the view from above,</item>
    /// <item>the release key is held (left Alt or Option), for the party strip and the menu row,</item>
    /// <item>Esc freed it: then the next click locks it again and does nothing else.</item>
    /// </list>
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "mouse look; the original's pointer is always free")]
    public sealed class MouseLookPointer
    {
        bool escaped;

        /// <summary>The pointer is locked this frame.</summary>
        public bool Locked { get; private set; }

        /// <summary>
        /// One frame. <paramref name="lookOn"/>: mouse look is on; <paramref name="otherHasMouse"/>: menu, sheet, inventory
        /// or view from above; <paramref name="releaseHeld"/>: the release key is down; <paramref name="escPressed"/>,
        /// <paramref name="clickPressed"/>: Esc or a mouse button went down this frame. Returns whether that click
        /// reaches the game (false for the click that only locks the pointer again).
        /// </summary>
        public bool Update(bool lookOn, bool otherHasMouse, bool releaseHeld, bool escPressed, bool clickPressed)
        {
            if (!lookOn) escaped = false;
            else if (escPressed && Locked) escaped = true;   // Esc frees a locked pointer; with the menu open it only closes the menu
            bool blocked = !lookOn || otherHasMouse || releaseHeld;
            bool relock = escaped && !blocked && clickPressed && !escPressed;
            if (relock) escaped = false;
            Locked = !blocked && !escaped;
            return clickPressed && !relock;
        }
    }
}
