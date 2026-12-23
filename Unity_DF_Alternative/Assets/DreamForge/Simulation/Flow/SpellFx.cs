// SPDX-License-Identifier: GPL-3.0-only
// The spell effect animation over the party portraits (revenloft-re src/game/spells/cast.c, spell_play_fx): the frames of
// the game's animation over a member's portrait, or over every living member's, three ticks each (SpellTables.FxFrameTicks).
// The picture is state (ScreenLayers.Fx), which PlayScreen.Compose draws over the party strip.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>One spell effect animation (the original's <c>struct spell_fx_anim</c>): HUD picture, position, frame sequence.</summary>
    public sealed class SpellFxAnim
    {
        /// <summary>The picture, counted from the play screen's pictures (ScreenArt.HudBase).</summary>
        public int Image { get; }
        /// <summary>The screen row (the original's x) and the column from the member's column (the original's y).</summary>
        public int X { get; }
        public int Y { get; }
        public int FrameCount { get; }
        public IReadOnlyList<byte> Frames { get; }

        public SpellFxAnim(int image, int x, int y, int frameCount, IReadOnlyList<byte> frames)
        {
            Image = image;
            X = x;
            Y = y;
            FrameCount = frameCount;
            Frames = frames ?? throw new ArgumentNullException(nameof(frames));
        }
    }

    /// <summary>Spell effect animations over the party portraits.</summary>
    public static class SpellFx
    {
        /// <summary>
        /// The original's ticks each frame of an animation stands (clock_wait_ticks(3, 0)): the default of
        /// <see cref="SpellTables.FxFrameTicks"/>, which the animation waits.
        /// </summary>
        public const int FrameTicks = 3;

        /// <summary>
        /// Plays animation <paramref name="animIndex"/> of the game's table (<see cref="SpellTables.FxAnims"/>) over the
        /// portrait of member <paramref name="who"/>, or over every living member when <paramref name="allMembers"/> is
        /// set, one frame per <see cref="SpellTables.FxFrameTicks"/> ticks (the original's three); the game's twice-drawn
        /// animation (<see cref="SpellTables.FxDrawnTwice"/>) has a second copy further right. Afterwards the portraits are drawn again without it.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_play_fx")]
        [OriginalBug("B1084", "with every member and none alive the closing copy of the panels used an unset panel row",
                     "the picture over the portraits is taken away whole; the presentation draws the strip from the state", "src/game/spells/cast.c:387-389")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing, hud_draw_party_panels and the copies to the shown page are the presentation's: " +
                                                  "it draws the party strip and the animation's picture (ScreenLayers.Fx) from the state")]
        [NotOriginal(NotOriginalKind.Addition, "an animation number the game's table does not hold plays nothing")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 18.12.2026: the ticks per picture are the spell tables' (SpellTables.FxFrameTicks, the original's 3 by default), so the player build's command line can set them at the acceptance")]
        public static IEnumerable<Request> PlayFx(GameState g, int who, int animIndex, bool allMembers)
        {
            var t = g.Spells;
            if (animIndex < 0 || animIndex >= t.FxAnims.Length) yield break;
            var anim = t.FxAnims[animIndex];
            var fx = g.Screen.Fx;
            fx.Picture = anim.Image;
            fx.Row = anim.X;
            fx.Column = anim.Y;
            fx.FromMember = t.FxFromMember;
            fx.SecondColumn = animIndex == t.FxDrawnTwice ? anim.Y + t.FxSecondColumn : PortraitFx.None;
            for (int step = 0; step < anim.FrameCount; step++)
            {
                Ticks.FrameMark(g);                              // clock_frame_mark
                int members = 0;
                if (!allMembers) members = 1 << who;
                else
                    for (int member = 0; member < GameState.PartySize; member++)
                        if (g.Party[member] != null && g.Party[member].Status < CombatRules.StatusDead) members |= 1 << member;
                fx.Members = members;
                fx.Frame = anim.Frames[step];
                SoundQueue.Flush(g);                             // snd_sfx_flush_queue
                yield return Request.Frame(t.FxFrameTicks);      // clock_wait_ticks(3, 0)
            }
            fx.Members = 0;                                      // hud_draw_party_panels: the portraits without it
        }
    }
}
