// SPDX-License-Identifier: GPL-3.0-only
// The scroll the figure's picture stands on in Stone Prophet's conversations: it unrolls from its middle before the first
// picture and rolls up at the end of each conversation.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetDialogueScroll
    {
        const int RodPicture = 0x27, RodAbove = 12, RodBelow = 4, Step = 8;
        /// <summary>The rows of the page that are not drawn anew under the opening scroll when the answers stand there already, and under the closing one.</summary>
        const int AnswersFrom = 0xdd, KeptFrom = 0xff, KeptRows = 0x90;
        const int Width = ScreenLayers.Width;

        [NotOriginal(NotOriginalKind.Addition, "how long the scroll takes to open and to close, in ticks (0.6 seconds; owner, 22 December 2026); the original drew step after step as fast as the machine could")]
        const int RollTicks = 11;

        /// <summary>What the script has drawn appears on the scroll as it opens; the screen comes out of the dark with its first step.</summary>
        [PortedFrom("prophet-code2", "0x0002d7e0")]
        public static IEnumerable<Request> Open(GameState g, bool withAnswers)
        {
            var pages = g.Screen.Pages;
            var field = Copy(pages.Draw);
            var rest = withAnswers ? Copy(pages.Draw) : null;
            DialogueScreen.DrawBackground(g);
            if (withAnswers) pages.Draw.CopyRegion(rest, new ScreenBox(0, AnswersFrom, Width, g.DialogueLayout.PortraitRow - AnswersFrom));
            return Roll(g, field, 1);
        }

        [PortedFrom("prophet-code2", "0x0002db08")]
        public static IEnumerable<Request> Close(GameState g)
        {
            if (g.Dialogue.Field.H == 0) yield break;
            var pages = g.Screen.Pages;
            var shown = Copy(pages.Page[pages.ShowPage]);
            DialogueScreen.DrawBackground(g);
            if (g.Dialogue.Id != ProphetDialogueLayout.Narrow) pages.Draw.CopyRegion(shown, new ScreenBox(0, KeptFrom, Width, KeptRows));
            DialogueScreen.DrawPartyPanel(g);
            yield return Request.Call(Roll(g, shown, -1));
        }

        // The page as it is now drawn under the scroll, which opens (way 1) or closes (-1) with what field has in its place.
        static IEnumerable<Request> Roll(GameState g, IndexedCanvas field, int way)
        {
            var pages = g.Screen.Pages;
            var f = g.Dialogue.Field;
            var ground = Copy(pages.Draw);
            int steps = f.H / Step;
            for (int tick = 1; tick <= RollTicks; tick++)
            {
                int rows = steps * (way > 0 ? tick : RollTicks - tick) / RollTicks * Step;
                if (way > 0 && tick == RollTicks) rows = f.H;
                if (rows < Step) rows = System.Math.Min(Step, f.H);
                int top = f.Y + f.H / 2 - rows / 2;
                pages.Draw.CopyFrom(ground);
                pages.Draw.CopyRegion(field, new ScreenBox(f.X & ~3, top, (f.X & 3) + f.W + 7 & ~7, rows));
                Rods(g, top, rows);
                pages.ShowWithItem(pages.DrawPage);
                pages.DrawPage ^= 1;
                if (way > 0 && tick == 1) DialogueScreen.FadeIn(g);
                yield return Request.Frame(1);
            }
        }

        [PortedFrom("prophet-code2", "0x0002d634")]
        static void Rods(GameState g, int row, int rows)
        {
            if (g.Art == null) return;
            var f = g.Dialogue.Field;
            void Piece(int k, int x)
            {
                var p = g.Art.Sprite(g.DialogueLayout.ScreenGroup, RodPicture, k);
                g.Screen.Pages.Draw.Draw(p, x, row - RodAbove);
                g.Screen.Pages.Draw.Draw(p, x, row + rows - RodBelow);
            }
            Piece(0, f.X - 16);
            Piece(1, f.X - 8);
            Piece(3, f.X + f.W);
            Piece(4, f.X + f.W + 8);
            for (int x = 0; x < f.W; x += 8) Piece(2, f.X + x);
        }

        static IndexedCanvas Copy(IndexedCanvas from)
        {
            var c = new IndexedCanvas(from.Width, from.Height);
            c.CopyFrom(from);
            return c;
        }
    }
}
