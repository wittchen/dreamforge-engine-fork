// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: levitating, flying, falling, the height bar, and the way through certain walls. Who levitates or flies is
// asked of the members' effects, not counted. The addresses are the original program's (menzo-code2).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoHeight
    {
        /// <summary>The effects' numbers (<see cref="Formats.Character.HasEffect"/>); the potions set them, this class reads them.</summary>
        public const int FeatherFallEffect = 0x1b, LevitateEffect = 0x1e, FlyEffect = 0x1f, PasswebEffect = 0x20;
        // The second effects that hold the party up and let it through walls, as their first ones do.
        const int OtherLevitateEffect = 0x31, OtherPasswebEffect = 0x2a;

        /// <summary>The party's height on the floor, and the highest it rises to (<see cref="GameState.PartyHeight"/>).</summary>
        public const int Floor = 0xd4, Highest = 0x180;

        /// <summary>A member's effect holds the whole party up, or lets it walk through certain walls.</summary>
        [PortedFrom("menzo-code2", "0x0001951c")]
        [OriginalBug("DF-E290", "the count of who flies goes by the bit of levitating, so a second drink, or one while levitating, left the party flying for good",
                     "it is asked of the members' effects (owner, 22 December 2026)", "0x0003c8fc")]
        public static bool Levitating(GameState g) => AnyHas(g, LevitateEffect) || AnyHas(g, OtherLevitateEffect);
        public static bool Flying(GameState g) => AnyHas(g, FlyEffect);
        public static bool Passweb(GameState g) => AnyHas(g, PasswebEffect) || AnyHas(g, OtherPasswebEffect);

        // Whether a member in the party has the effect, a dead one too: its effects go on until their time is over.
        static bool AnyHas(GameState g, int effect)
        {
            foreach (var c in g.Party) if (c != null && (c.Status & ItemRules.StatusGone) == 0 && c.HasEffect(effect)) return true;
            return false;
        }

        /// <summary>Whether the party can walk: on the floor, or anywhere above it when it flies. It can always turn.</summary>
        [PortedFrom("menzo-code2", "0x00043fa4")]
        public static bool CanWalk(GameState g) => g.PartyHeight == Floor || Flying(g);

        // ------------------------------------------------------------------ the height bar

        // The bar's box, the rows of the mark at the highest and on the floor.
        static readonly ScreenBox Bar = new ScreenBox(194, 260, 13, 140);
        const int HighestRow = 0x10c, FloorRow = 0x170;
        const int BarSound = 0x2a;

        /// <summary>Whether the height bar is there: in a level with two rows of walls, while the party levitates or flies.</summary>
        [PortedFrom("menzo-code2", "0x000319dc")]
        [OriginalBug("DF-E292", "the bar is drawn anew when levitating ends, but not when flying ends: it stays on the screen", "it goes with either (session, confirmed by the owner, 22 December 2026)", "0x00019772")]
        public static bool CanChangeHeight(GameState g) => g.Here != null && g.Here.Data.Header.TwoRowsFlag == 0 && (Levitating(g) || Flying(g));

        /// <summary>The height for the mark at screen row <paramref name="row"/>.</summary>
        [PortedFrom("menzo-code2", "0x00033500, 0x00048ab8")]
        public static int HeightAt(int row) => Math.Clamp(Floor + ((FloorRow - row) * (Highest - Floor) + 0x32) / 100, Floor, Highest);

        /// <summary>The screen row of the mark for the height <paramref name="height"/>.</summary>
        [PortedFrom("menzo-code2", "0x000319dc")]
        public static int RowOf(int height) => FloorRow - ((height - Floor) * 100 + 0x56) / (Highest - Floor);

        /// <summary>
        /// This frame's clicks on the bar, and the pointer while a button pressed there is held: the row they ask for is kept
        /// (<see cref="GameState.HeightBarRow"/>), with the bar's sound. For the main loop, before the clicks are run.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00037328, 0x0002e708, 0x00031afc")]
        [OriginalBug("DF-E293", "a drag begun while the party was held up went on after that had ended, and the party hung above the floor, unable to walk",
                     "the drag ends with the bar (session, confirmed by the owner, 22 December 2026)", "0x0002e82e")]
        [NotOriginal(NotOriginalKind.Addition, "the pointer is read once a frame, where the original's runs with every move of the mouse; so the sound comes once a frame in which the row changes")]
        public static void TakeBar(GameState g)
        {
            if (!(g.Story is MenzoHooks hooks)) return;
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
            int shown = g.HeightBarRow != 0 ? g.HeightBarRow : RowOf(g.PartyHeight);
            if (Math.Clamp(s.PointerRow, HighestRow, FloorRow) != shown) Ask(g, s.PointerRow);
        }

        static void Ask(GameState g, int row)
        {
            g.HeightBarRow = Math.Clamp(row, HighestRow, FloorRow);
            SoundQueue.Queue(g, g.UiSoundBase + BarSound, SoundQueue.FullVolume, 1, 2);
        }

        /// <summary>The party goes to the height the bar was asked for. For the main loop, after the clicks.</summary>
        [PortedFrom("menzo-code2", "0x00033500")]
        public static void FollowBar(GameState g)
        {
            if (g.HeightBarRow == 0) return;
            g.PartyHeight = HeightAt(g.HeightBarRow);
            g.HeightBarRow = 0;
        }

        // The pictures in RES2: the bar and what stands there without it, counted from the set's first; the mark is the same in every set.
        const int BarPicture = 0x1e, IdlePicture = 0x10, MarkEntry = 0x41, PictureRow = 0x107;

        /// <summary>The height bar with its mark, or what the play screen shows in its place, in picture set <paramref name="set"/>.</summary>
        [PortedFrom("menzo-code2", "0x000319dc")]
        public static void Draw(IndexedCanvas canvas, int set, Func<int, int, SpriteSheet> sheet, GameState g)
        {
            int first = MenzoScreen.Set + set * MenzoScreen.SetSize;
            void Show(int entry, int col, int row) => canvas.Draw(Picture.Of(sheet(2, entry), 0, "RES2", entry), col, row);
            if (!CanChangeHeight(g))
            {
                Show(first + IdlePicture, Bar.X - 1, PictureRow);
                return;
            }
            Show(first + BarPicture, Bar.X, PictureRow);
            Show(MarkEntry, Bar.X, RowOf(g.PartyHeight));
        }

        // ------------------------------------------------------------------ the fall

        /// <summary>The worn ring that makes its wearer fall softly.</summary>
        const int FeatherFallRing = 0x43;

        /// <summary>
        /// The party falls to the floor when it is above it and neither levitates nor flies any more: every living member
        /// without a soft fall takes 1d8. For the main loop, after MemberEffects.ExpireEffects, and after a change of level.
        /// </summary>
        [PortedFrom("menzo-code2", "0x000192c0")]
        public static IEnumerable<Request> Land(GameState g)
        {
            if (g.PartyHeight == Floor || Levitating(g) || Flying(g)) yield break;
            g.PartyHeight = Floor;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i];
                if (c == null || c.Status >= CombatRules.StatusDead || c.HasEffect(FeatherFallEffect) || GameClock.WearsRing(c, FeatherFallRing)) continue;
                yield return Request.Call(CombatFlow.DamageMember(g, i, Dice.Roll(g.Random, 1, 8, 0, 0)));
            }
        }

        // ------------------------------------------------------------------ the way through walls

        /// <summary>The walls the effect leads through: a level and the wall type there.</summary>
        [PortedFrom("menzo-code2", "0x000435bc")]
        public static readonly (int Level, int WallType)[] OpenWalls = { (0x36, 0x0d), (0x35, 0x0d), (0x28, 0x0d), (0x23, 0x0f), (0x24, 0x0f), (0x21, 0x0f), (0x0e, 0x14) };

        /// <summary>Whether the party goes through a solid wall of type <paramref name="wallType"/> in the current level.</summary>
        [PortedFrom("menzo-code2", "0x000435bc, 0x00043664")]
        [OriginalBug("DF-E294", "a party inside such a wall as the effect ends is shut in for good: every step from there still touches the wall",
                     "a step that begins touching such a wall may leave it (session, confirmed by the owner, 22 December 2026)", "0x00043884")]
        public static bool GoesThrough(GameState g, int wallType) =>
            Array.IndexOf(OpenWalls, (g.Level, wallType)) >= 0 && (Passweb(g) || Touches(g, g.Motion.PreviousY, g.Motion.PreviousX, wallType));

        // Whether the party at (row, col) touches a solid wall of the type, with the box PartyMotion.CanStandAt tests.
        static bool Touches(GameState g, int row, int col, int wallType)
        {
            const int half = 0x5800;
            var lv = g.Here.Data;
            for (int x = Math.Max(0, col - half >> 16); x <= Math.Min(lv.Width - 1, col + half >> 16); x++)
                for (int y = Math.Max(0, row - half >> 16); y <= Math.Min(lv.Height - 1, row + half >> 16); y++)
                    if ((lv.WordAt(lv.Width * y + x) & 0x183F) == wallType) return true;
            return false;
        }
    }
}
