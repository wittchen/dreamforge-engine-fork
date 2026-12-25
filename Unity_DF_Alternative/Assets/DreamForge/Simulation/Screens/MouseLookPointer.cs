// SPDX-License-Identifier: GPL-3.0-only
// Mouse look's right button, a look around or a click, and where the pointer looks for something to click beside it
// (docs/architecture.md, "Presentation").
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The right button in mouse look. The pointer is always free, with the original's cursor and clicks; while the right
    /// button is held over the 3D view the mouse turns and tilts the view instead, and the pointer waits where it was. Let
    /// go soon and without a move, the press was a click there and goes to the game then: until it ends nobody knows which
    /// of the two it is, and a look must not throw the item held.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the owner, 25.12.2026: the pointer stays free, the right button held looks around, a short right click puts down or throws; the original has no mouse look")]
    public sealed class MouseLookPointer
    {
        /// <summary>A press is a click up to this way of the mouse, in its own pixels, and this time.</summary>
        public const double ClickWay = 5, ClickSeconds = 0.3;

        double way, seconds;

        /// <summary>The mouse turns and tilts the view this frame.</summary>
        public bool Looking { get; private set; }
        /// <summary>The right button's press belongs to mouse look until it is let go, also when a screen opened meanwhile: the game doesn't see it.</summary>
        public bool HasButton { get; private set; }

        /// <summary>
        /// One frame. <paramref name="canLook"/>: mouse look is on, no screen, page or question of the game has the mouse, and
        /// the pointer is over the 3D view; <paramref name="pressed"/>: the right button went down this frame;
        /// <paramref name="held"/>: it is down at the frame's end; <paramref name="moved"/>, <paramref name="time"/>: the
        /// mouse's way and the seconds since the last frame. Returns whether a press ended as a click.
        /// </summary>
        public bool Update(bool canLook, bool pressed, bool held, double moved, double time)
        {
            if (pressed)
            {
                HasButton = Looking = canLook;
                way = seconds = 0;
            }
            else
            {
                way += moved;
                seconds += time;
            }
            if (!canLook) Looking = false;
            if (held || !HasButton) return false;
            bool click = Looking && way <= ClickWay && seconds <= ClickSeconds;
            HasButton = Looking = false;
            return click;
        }

        /// <summary>The window lost the keyboard: the look ends, and its press is no click.</summary>
        public void FocusLost() => Looking = false;
    }

    /// <summary>How far beside it the pointer finds something to click in mouse look.</summary>
    [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: a click just beside an item or a figure takes it; the original's pointer has to hit it")]
    public static class ClickReach
    {
        /// <summary>Pixels of the play screen, about 2.6 degrees.</summary>
        public const int Radius = 8;

        /// <summary>The places to look at, the nearest first, without the pointer's own; of places as far the upper, then the left one.</summary>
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
