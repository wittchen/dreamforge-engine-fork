// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: falling, sinking to the floor and the height bar. Who holds the party up, and the bar's reckoning, are as in
// Menzoberranzan (MenzoHeight). The addresses are the original program's (prophet-code2).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetHeight
    {
        const int Floor = MenzoHeight.Floor;
        /// <summary>The worn ring that makes its wearer fall softly; the bar's sound, counted from the world's.</summary>
        const int FeatherFallRing = 0x35, BarSound = 0x5d;
        static readonly ScreenBox Bar = new ScreenBox(194, 260, 13, 140);
        const int HighestRow = 0x10c, FloorRow = 0x170;

        static bool HeldUp(GameState g) => MenzoHeight.Levitating(g) || MenzoHeight.Flying(g);

        [PortedFrom("prophet-code2", "0x0003b178")]
        public static bool CanChangeHeight(GameState g) => g.Here != null && !ProphetDesert.OneRow(g) && HeldUp(g);

        /// <summary>The party falls to the floor when nothing holds it up any more: every living member without a soft fall takes 1d8.</summary>
        [PortedFrom("prophet-code2", "0x00019d28")]
        public static IEnumerable<Request> Land(GameState g)
        {
            if (g.PartyHeight == Floor || HeldUp(g)) yield break;
            g.PartyHeight = Floor;
            yield return Request.Call(Fall(g));
        }

        /// <summary>The harm of a fall, which nobody takes while the party is held up.</summary>
        [PortedFrom("prophet-code2", "0x00019d28")]
        public static IEnumerable<Request> Fall(GameState g)
        {
            if (HeldUp(g)) yield break;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i];
                if (c == null || c.Status >= CombatRules.StatusDead || c.HasEffect(MenzoHeight.FeatherFallEffect) || GameClock.WearsRing(c, FeatherFallRing)) continue;
                yield return Request.Call(CombatFlow.DamageMember(g, i, Dice.Roll(g.Random, 1, 8, 0, 0)));
            }
        }

        /// <summary>Where the desert has one row of walls, a party in the air sinks to the floor, a third of its height at a time, unharmed.</summary>
        [PortedFrom("prophet-code2", "0x00019c80, 0x000342b0")]
        [NotOriginal(NotOriginalKind.Placeholder, "the line the party says then comes with the story")]
        public static IEnumerable<Request> Sink(GameState g)
        {
            while (g.PartyHeight > Floor)
            {
                g.PartyHeight = Math.Max(Floor, g.PartyHeight - g.PartyHeight / 3);
                yield return Request.Call(ProphetMainLoop.Render(g));
                yield return Request.Frame(3);
            }
        }

        /// <summary>This frame's clicks on the bar, and the pointer while a button pressed there is held. For the main loop, before the clicks are run.</summary>
        [PortedFrom("prophet-code2", "0x00040678, 0x000356f8, 0x0003b2e0")]
        [NotOriginal(NotOriginalKind.Addition, "the pointer is read once a frame, where the original's runs with every move of the mouse; the drag ends with the bar, as decided for Menzoberranzan (DF-E293)")]
        public static void TakeBar(GameState g, ProphetHooks hooks)
        {
            if (g.UiScreen != WorldClicks.ScreenView || !CanChangeHeight(g))
            {
                hooks.HeightBarHeld = false;
                return;
            }
            var s = g.Input;
            for (int i = s.ClickTail; i != s.ClickHead; i = (i + 1) % InputState.ClickRingSize)
            {
                var click = s.ClickRing[i];
                if (!Bar.Contains(click.Y, click.X)) continue;
                hooks.HeightBarHeld = true;
                Ask(g, click.X);
            }
            if ((s.Buttons & (Mouse.ButtonLeft | Mouse.ButtonRight)) == 0) hooks.HeightBarHeld = false;
            if (!hooks.HeightBarHeld || !Bar.Contains(s.PointerCol, s.PointerRow)) return;
            int shown = g.HeightBarRow != 0 ? g.HeightBarRow : MenzoHeight.RowOf(g.PartyHeight);
            if (Math.Clamp(s.PointerRow, HighestRow, FloorRow) != shown) Ask(g, s.PointerRow);
        }

        static void Ask(GameState g, int row)
        {
            g.HeightBarRow = Math.Clamp(row, HighestRow, FloorRow);
            SoundQueue.Queue(g, g.WorldSoundBase + BarSound, SoundQueue.FullVolume, 1, 2);
        }

        // The bar, and what stands there without it, counted from the picture set's first; the mark is the same in every set.
        const int BarPicture = 0x13, IdlePicture = 9, MarkEntry = 0x41, PictureCol = 192, PictureRow = 261;

        [PortedFrom("prophet-code2", "0x0003b178")]
        public static void Draw(IndexedCanvas canvas, int set, Func<int, int, SpriteSheet> sheet, GameState g)
        {
            bool there = CanChangeHeight(g);
            void Show(int entry, int row) => canvas.Draw(Picture.Of(sheet(2, entry), 0, "RES2", entry), PictureCol, row);
            Show(ProphetScreen.Set + set * ProphetScreen.SetSize + (there ? BarPicture : IdlePicture), PictureRow);
            if (there) Show(MarkEntry, MenzoHeight.RowOf(g.PartyHeight));
        }
    }
}
