// SPDX-License-Identifier: GPL-3.0-only
// The cards of character creation (revenloft-re src/game/chargen/chargen.c): a card's caption, the character sheet and
// the stat panel, the nine cards drawn, turned, dealt, faded and slid, the member cards, the colour tables and the
// title animation. The steps (CharacterCreation) call these; each member keeps the signature of this file.
//
// The signatures and the state part of SetupScreen are the contract between the packages "cards" and "flow". The
// helpers the cards need on the screen (the scaled blit, the saved blocks of the two pages) are CreationScreen's, at the
// end of this file; the colour search the fade tables are built with is ColourMatch (src/engine/gfx/colormatch.c).
//
// Coordinates as in CreationScreen: revenloft-re's x is the screen row, its y the column; every member here takes the
// row first.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class CreationCards
    {
        /// <summary>The two entries of the card states after the nine cards: the captions' text numbers (CARD_CAPTION_BOTTOM, CARD_CAPTION_SECOND).</summary>
        public const int CaptionBottom = 9, CaptionSecond = 10;

        /// <summary>The picture number a card of the member screen shows for a member card (the grabbed picture, not an entry of the RES file).</summary>
        public const int MemberCard = 1;

        /// <summary>The card that shows the stat panel or the name on the review and name screens.</summary>
        public const int StatsCard = 7;

        /// <summary>Rows and columns a class icon of the sheet lies above and left of the one of the class slot before.</summary>
        const int ClassIconRows = 0x14, ClassIconCols = 1;

        /// <summary>The colour the stat panel's grab corner is filled with before the panel is drawn there (gfx_rect_fill(…, 0xfe)).</summary>
        const byte GrabFill = 0xfe;

        /// <summary>The flyer's start: a row above the screen and the screen's middle column (fly_x = -0x38, fly_y = 0xa0); its steps.</summary>
        const int FlyerStartRow = -0x38, FlyerStartCol = ScreenLayers.Width / 2, FlyerSteps = 12;

        /// <summary>The title animation's band pictures per pass and the band picture at which the first pass's second sound plays; the logo's sound at its second picture.</summary>
        const int TitleBandFrames = 0x19, TitleBandSoundAt = 0xf, TitleLogoSoundAt = 1;

        // ---- a card's caption ----------------------------------------------------------------------------------------

        /// <summary>
        /// Draws the caption <paramref name="text"/> on the card at (<paramref name="row"/>, <paramref name="col"/>) of
        /// <paramref name="rows"/> rows, centred in <paramref name="fieldCols"/> columns; <paramref name="mode"/> 0: the
        /// caption card through <paramref name="remap"/>, the words side by side 10 rows apart; 1 and 2: at the top or the
        /// foot of a plain caption card; 3: the narrow card; 4 and 5: two words, the first at the top, the second at the
        /// foot (5: on the card already drawn).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_draw_card_label")]
        public static void DrawCardLabel(CreationScreen c, int row, int col, int rows, int fieldCols, string text, int mode, byte[] remap)
        {
            var l = c.L;
            if (mode == 0) c.DrawRes(row, col, l.LabelCard, remap);
            else if (mode == 1 || mode == 2 || mode == 4) c.DrawRes(row, col, l.LabelCard);
            else if (mode == 3) c.DrawRes(row, col, l.NarrowCard);
            foreach (var (wordRow, word) in LabelWords(row, rows, text, mode)) c.TextCentred(wordRow, col, fieldCols, word, l.CardFont);
        }

        /// <summary>
        /// The texts of a caption and the row each is centred at (the text_draw_centred calls of chargen_draw_card_label):
        /// mode 0 splits at every space (two spaces give an empty word between them, a space at the end no word), the
        /// words 10 rows apart around the card's middle; modes 4 and 5 take the text up to the first space and the word
        /// after it (empty when there is none).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_draw_card_label")]
        public static List<(int Row, string Text)> LabelWords(int row, int rows, string text, int mode)
        {
            var words = new List<(int, string)>();
            text ??= "";
            if (mode == 0)
            {
                var split = new List<string>();
                int i = 0;
                while (i < text.Length)
                {
                    int start = i;
                    while (i < text.Length && text[i] != ' ') i++;
                    split.Add(text.Substring(start, i - start));
                    if (i < text.Length) i++;                       // the space becomes the word's end
                }
                int wordRow = row + rows / 2 - split.Count * 5;
                foreach (var w in split)
                {
                    words.Add((wordRow, w));
                    wordRow += 10;
                }
            }
            else if (mode == 1) words.Add((row + 8, text));
            else if (mode == 2) words.Add((row + rows - 0x11, text));
            else if (mode == 3) words.Add((rows / 2 + row - 5, text));
            else if (mode == 4 || mode == 5)
            {
                int space = text.IndexOf(' ');
                string first = space < 0 ? text : text.Substring(0, space), second = "";
                if (space >= 0)
                {
                    int end = text.IndexOf(' ', space + 1);
                    second = end < 0 ? text.Substring(space + 1) : text.Substring(space + 1, end - space - 1);
                }
                words.Add((row + 8, first));
                words.Add((row + rows - 0x10, second));         // the original reads behind the copy when there is no space: an empty text
            }
            return words;
        }

        // ---- the character sheet and the stat panel ------------------------------------------------------------------

        /// <summary>Draws the panels of the member's sheet that exist after <paramref name="step"/> screens: 1 sex, 2 race, 3 classes, 4 alignment, 5 portrait with the name, 6 stat panel.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_draw_sheet_panel")]
        public static void DrawSheetPanel(CreationScreen c, int step)
        {
            var l = c.L;
            var m = c.S.Current;
            if (step >= 1) c.DrawRes(l.SheetRow, l.SheetSexCol, m.Sex + l.SexIcon, c.Fade[0]);
            if (step >= 2) c.DrawRes(l.SheetRow, l.SheetRaceCol, m.Race, c.Fade[0]);
            if (step >= 3)
                for (int k = 2; k >= 0; k--)
                {
                    int cls = m.Class(k);
                    if (cls != CreationRules.ClassNone) c.DrawRes(l.SheetRow - k * ClassIconRows, l.SheetClassCol - k * ClassIconCols, cls + l.ClassIcon, c.Fade[0]);
                }
            if (step >= 4) c.DrawRes(l.SheetRow, l.SheetAlignmentCol, m.Alignment + l.AlignIcon, c.Fade[0]);
            if (step >= 5)
            {
                c.DrawRes(l.SheetRow, l.SheetPortraitCol, l.Frame);
                c.DrawRes(l.SheetRow + l.FaceCol, l.SheetPortraitCol, FaceEntry(c, m));
                if (c.S.Made[c.S.Slot]) c.TextCentred(l.SheetRow + 2, l.SheetPortraitCol, l.NameWidth, m.Name, l.CardFont);
            }
            if (step >= 6) DrawStatPanel(c, l.SheetRow, l.SheetStatsCol);
        }

        /// <summary>The portrait entry of <paramref name="m"/>: the portraits' base, then <see cref="CreationLayout.FacesPerSex"/> per sex.</summary>
        public static int FaceEntry(CreationScreen c, CreationMember m) => m.Sex * c.L.FacesPerSex + (c.G.Art?.PortraitBase ?? -1) + m.Face;

        /// <summary>
        /// Draws the stat panel of the member at (<paramref name="row"/>, <paramref name="col"/>): the six abilities, age,
        /// armour class, levels, hit points, one line each 10 rows apart (a blank line before the age); the line selected
        /// lit (<see cref="CreationLayout.Highlight"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_draw_stat_panel")]
        public static void DrawStatPanel(CreationScreen c, int row, int col)
        {
            var l = c.L;
            var s = c.S;
            var m = s.Current;
            int right = col + c.CardCols - 1;                    // x + 0x2f
            int k;
            c.DrawRes(row, col, l.Frame);
            row += 4;
            for (k = 0; k < 6; k++, row += 10)
            {
                byte[] colour = Highlight(c, k == s.StatSelected);
                c.TextAt(row, col + 1, c.Text(k + l.TextStatLabel), l.CardFont, colour);
                int score = m.Ability(k, CreationRules.Rolled), percent = m.Ability(CreationRules.AbilityStrengthPercent, CreationRules.Rolled);
                string value = k == CreationRules.AbilityStrength && percent != 0 ? $"{score:00}/{percent % 100:00}" : $"{score:00}";
                c.TextRight(row, right, value, l.CardFont, colour);
                if (colour != null) Unlit(c);
            }
            row += 10;
            c.TextAt(row, col + 1, c.Text(k + l.TextStatLabel), l.CardFont);
            c.TextRight(row, right, m.Age.ToString(), l.CardFont);
            row += 10;
            c.TextAt(row, col + 1, c.Text(++k + l.TextStatLabel), l.CardFont);
            c.TextRight(row, right, CreationRules.ArmourClassShown(s).ToString(), l.CardFont);
            row += 10;
            string label = c.Text(++k + l.TextStatLabel);
            k++;
            if (m.Class(1) != CreationRules.ClassNone) label = c.Text(k + l.TextStatLabel);
            c.TextAt(row, col + 1, label, l.CardFont);
            string levels = m.Level(0).ToString();
            if (m.Class(1) != CreationRules.ClassNone) levels += "/" + m.Level(1);
            if (m.Class(2) != CreationRules.ClassNone) levels += "/" + m.Level(2);
            c.TextRight(row, right, levels, l.CardFont);
            row += 10;
            k++;
            byte[] hp = Highlight(c, s.StatSelected == CreationRules.StatLineHitPoints);
            c.TextAt(row, col + 1, c.Text(k + l.TextStatLabel), l.CardFont, hp);
            c.TextRight(row, right, m.MaxHitPoints.ToString(), l.CardFont, hp);
            if (hp != null) Unlit(c);
        }

        // text_set_colour(cg->text_colour_map) with the line's colour lit, or none.
        static byte[] Highlight(CreationScreen c, bool lit)
        {
            if (!lit) return null;
            c.TextColourMap[c.L.HighlightFrom] = c.L.Highlight;
            return c.TextColourMap;
        }

        // The map's entry back to itself; the next texts go without a map (text_set_colour(0)).
        static void Unlit(CreationScreen c) => c.TextColourMap[c.L.HighlightFrom] = c.L.HighlightFrom;

        /// <summary>
        /// The member's stat panel as a card picture: what lies at the draw page's top left corner kept, the corner filled
        /// with 0xfe, the stat panel drawn there and grabbed, the corner put back (the original's sequence in
        /// chargen_step_review and chargen_edit_attributes).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_review")]
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_edit_attributes")]
        public static Picture GrabStatPanel(CreationScreen c)
        {
            var saved = c.GetBlock(0, 0, c.CardRows, c.CardCols);     // gfx_grab_sprite(0, 0, CARD_WIDTH, CARD_HEIGHT, 0xff)
            c.RectFill(0, 0, c.CardRows, c.CardCols, GrabFill);
            DrawStatPanel(c, 0, 0);
            var panel = c.Grab(0, 0, c.CardRows, c.CardCols);
            c.PutBlock(saved);                                          // gfx_draw_image(0, 0, 0, saved)
            return panel;
        }

        // ---- the cards -----------------------------------------------------------------------------------------------

        /// <summary>
        /// The grabbed picture of a card that shows <see cref="MemberCard"/> on the member screen: the table of grabbed
        /// pictures read with the card's number (B1060); a card past the table has none.
        /// </summary>
        [OriginalBug("B1060", "a card showing a member card took its picture from the four grabbed pictures by the card's number; a card past the fourth read the flyer's tables behind them as pictures",
                     "a card past the table draws no member card (unreached: only cards 2 and 3 show one, the two member cards)", "src/game/chargen/chargen.c:193, 247, 256, 271, 278, 414")]
        public static Picture MemberSprite(CreationScreen c, int card) => card >= 0 && card < c.CardSprites.Length ? c.CardSprites[card] : default;

        /// <summary>Draws the nine cards (each card's next picture; -1 none) and the two captions at the foot of the sheet.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_draw_cards")]
        public static void DrawCards(CreationScreen c)
        {
            var l = c.L;
            for (int card = 0; card < 9; card++)
            {
                int next = c.Cards[card].Next, row = c.CardRow(card), col = c.CardCol(card);
                if (next == -1) continue;
                if (c.Step == 0 && next == MemberCard) c.DrawImage(row, col, MemberSprite(c, card));
                else if (card == StatsCard && next != l.Frame) c.DrawImage(row, col, c.CardSprites[CreationScreen.SpriteStats]);
                else if (c.IsFace(next))
                {
                    c.DrawRes(row, col, l.Frame);
                    c.DrawRes(row + l.FaceCol, col, next, c.Grey[0]);
                }
                else c.DrawRes(row, col, next, c.Fade[0]);
            }
            DrawCaptions(c);
        }

        // The two captions at the foot of the sheet (CARD_CAPTION_BOTTOM, CARD_CAPTION_SECOND), each when it is set.
        static void DrawCaptions(CreationScreen c)
        {
            var l = c.L;
            int bottom = c.Cards[CaptionBottom].Next, second = c.Cards[CaptionSecond].Next;
            if (bottom != -1) DrawCardLabel(c, l.SheetRow, l.SheetStatsCol, c.CardRows, c.CardCols, c.Text(bottom), 0, c.Fade[0]);
            if (second != -1) DrawCardLabel(c, l.SheetRow, l.SheetPortraitCol, c.CardRows, c.CardCols, c.Text(second), 0, c.Fade[0]);
        }

        /// <summary>
        /// Turns the cards <paramref name="lo"/> to <paramref name="hi"/> - 1 from the picture they show to the one they are
        /// to show: each card runs through the phases 0 to 11, one card more each picture (0 the old card, 1 to 5 squeezed
        /// to a line, 6 the line in the edge colour, 7 to 11 the new card opened, from 12 the new card whole); a card that
        /// does not change is drawn again. The first two pictures redraw the captions and copy the sheet to the page shown;
        /// the later ones are shown. Then the cards are drawn whole and shown.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_flip_cards")]
        [OriginalBug("B800", "the fifth fade table was written behind the four of its object, into the cards' edge colour, whose entry 0 the middle line is drawn in",
                     "five fade tables of their own; the edge colour is entry 0 of the fifth, the same colour", "src/game/chargen/chargen.c:267, 1597-1616")]
        public static IEnumerable<Request> FlipCards(CreationScreen c, int lo, int hi)
        {
            var l = c.L;
            var phase = new int[9];
            int half = c.CardCols / 2;                                  // 0x18
            int copyTop = l.SheetRow - 2 * ClassIconRows;               // 0xec: the sheet from its third class icon down
            for (int frame = 0; phase[hi - 1] != 11; frame++)
            {
                if (c.Step == 0 && frame < 2) c.DrawRes(l.BackgroundLowerRow, 0, l.BackgroundLower);
                for (int k = lo; k - lo <= frame && k < hi; k++) phase[k]++;
                for (int k = lo; k < hi; k++)
                {
                    int cardPhase = phase[k], row = c.CardRow(k), col = c.CardCol(k), shown = c.Cards[k].Old, next = c.Cards[k].Next;
                    if (next == -1) continue;
                    if (next == shown)
                    {
                        if (k == StatsCard && next != l.Frame) c.DrawImage(row, col, c.CardSprites[CreationScreen.SpriteStats]);
                        else if (c.IsFace(shown))
                        {
                            c.DrawRes(row, col, l.Frame);
                            c.DrawRes(row + l.FaceCol, col, next, c.Grey[0]);
                        }
                        else c.DrawRes(row, col, next, c.Fade[0]);
                    }
                    else if (cardPhase == 0)
                    {
                        if (c.Step == 0 && shown == MemberCard) c.DrawImage(row, col, MemberSprite(c, k));
                        else if (c.IsFace(shown))
                        {
                            c.DrawRes(row, col, l.Frame);
                            c.DrawRes(row + l.FaceCol, col, shown, c.Grey[0]);
                        }
                        else if (k == StatsCard && shown != l.CardBlank) c.DrawImage(row, col, c.CardSprites[CreationScreen.SpriteOldStats]);
                        else c.DrawRes(row, col, shown);
                    }
                    else if (cardPhase < 6)
                    {
                        int scale = 6 - cardPhase, at = col + half - (scale * c.CardCols + 3) / 6 / 2;
                        c.DrawRes(row, col, k + l.CardBack);
                        if (c.Step == 0 && shown == MemberCard) c.DrawSpriteScaled(false, scale, 10, 1, 1, MemberSprite(c, k), row, at);
                        else if (c.IsFace(shown))
                        {
                            c.DrawSpriteScaled(false, scale, 10, 1, 1, c.Res(l.Frame), row, at);
                            c.DrawSpriteScaled(true, scale, 10, 1, 1, c.Res(shown), row + l.FaceCol, at);
                        }
                        else if (k == StatsCard && shown != l.CardBlank) c.DrawSpriteScaled(false, scale, 10, 1, 1, c.CardSprites[CreationScreen.SpriteOldStats], row, at);
                        else c.DrawSpriteScaled(false, scale, 10, 1, 1, c.Res(shown), row, at);
                    }
                    else
                    {
                        int middle = col + half;
                        if (cardPhase == 6)
                        {
                            c.DrawRes(row, col, k + l.CardBack);
                            c.RectFill(row, middle, c.CardRows, 1, c.Fade[4][0]);      // gfx_hline(x, y_mid, CARD_WIDTH, g_card_edge_colour[0])
                        }
                        else if (cardPhase < 12)
                        {
                            int scale = cardPhase - 6, at = middle - (scale * c.CardCols + 3) / 6 / 2;
                            c.DrawRes(row, col, k + l.CardBack);
                            if (c.Step == 0 && next == MemberCard) c.DrawSpriteScaled(false, scale, 6, 1, 1, MemberSprite(c, k), row, at);
                            else if (k == StatsCard && next != l.Frame) c.DrawSpriteScaled(false, scale, 6, 1, 1, c.CardSprites[CreationScreen.SpriteStats], row, at);
                            else if (c.IsFace(next))
                            {
                                c.DrawSpriteScaled(false, scale, 6, 1, 1, c.Res(l.Frame), row, at);
                                c.DrawSpriteScaled(true, scale, 6, 1, 1, c.Res(next), row + l.FaceCol, at);
                            }
                            else c.DrawSpriteScaled(false, scale, 6, 1, 1, c.Res(next), row, at);
                        }
                        else
                        {
                            if (c.Step == 0 && next == MemberCard) c.DrawImage(row, col, MemberSprite(c, k));
                            else if (k == StatsCard && next != l.Frame) c.DrawImage(row, col, c.CardSprites[CreationScreen.SpriteStats]);
                            else if (c.IsFace(next))
                            {
                                c.DrawRes(row, col, l.Frame);
                                c.DrawRes(row + l.FaceCol, col, next, c.Grey[0]);
                            }
                            else c.DrawRes(row, col, next);
                        }
                    }
                }
                if (frame < 2)
                {
                    DrawCaptions(c);
                    c.CopyRect(copyTop, 0, ScreenLayers.Height - copyTop, ScreenLayers.Width);     // cursor_copy_rect(…, 0xec, 0, 0xa4, 0x140)
                }
                else
                {
                    yield return c.Flip();
                    if (c.Left) yield break;
                }
            }
            DrawCards(c);
            yield return c.Flip();
        }

        /// <summary>
        /// Draws a screen's background on both pages (pictures, message bar, the nine empty places, the sheet up to
        /// <paramref name="sheetStep"/>), then deals a card to each place in use: the flyer crosses from above the screen
        /// in 12 steps, what lies behind it kept and put back per page, and drops the empty card on both pages.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_deal_cards")]
        public static IEnumerable<Request> DealCards(CreationScreen c, int sheetStep)
        {
            var l = c.L;
            for (int i = 0; i < 2; i++)
            {
                if (c.Step == 0) c.DrawRes(0, 0, l.BackgroundUpper);
                c.DrawRes(l.BackgroundLowerRow, 0, l.BackgroundLower);
                c.DrawRes(l.MessageRow, l.MessageCol, l.MessageBar);
                c.TextCentred(l.MessageRow, l.MessageCol, l.MessageSpan, c.Message, l.MessageFont);
                for (int slot = 0; slot < 9; slot++) c.DrawRes(c.CardRow(slot), c.CardCol(slot), slot + l.CardBack);
                if (sheetStep != 0) DrawSheetPanel(c, sheetStep);
                yield return c.Flip();
                if (c.Left) yield break;
            }
            var saved = new CreationScreen.Block[2];
            for (int k = 0; k < 9; k++)
            {
                if (c.Cards[k].Next == -1) continue;
                int startRow = FlyerStartRow, startCol = FlyerStartCol, flyRow = startRow, flyCol = startCol;
                int targetRow = c.CardRow(k) + c.CardRows / 2, targetCol = c.CardCol(k) + c.CardCols / 2;     // + 0x3d, + 0x18
                for (int j = 0, frame = 0; j < FlyerSteps; j++)
                {
                    int page = c.DrawPage;
                    if (j >= 2) c.PutBlock(saved[page]);
                    var sprite = FlyerFrame(c, frame);
                    bool mirror = frame < l.FlyerFlip.Length && l.FlyerFlip[frame];
                    int row = flyRow - sprite.Height / 2, col = flyCol - sprite.Width / 4;    // width / 2, height * 2
                    saved[page] = c.GetBlock(row, col, sprite.Height, sprite.Width);
                    c.DrawImage(row, col, sprite, mirror: mirror);
                    frame = (frame + 1) % FlyerSteps;
                    flyCol = startCol + ((targetCol - startCol) * (j + 1) + 6) / 12;
                    flyRow = startRow + ((targetRow - startRow) * (j + 1) + 6) / 12;
                    yield return c.Flip();
                    if (c.Left) yield break;
                }
                for (int page = 0; page < 2; page++)
                {
                    c.PutBlock(saved[c.DrawPage]);
                    c.DrawRes(c.CardRow(k), c.CardCol(k), l.CardBlank);
                    yield return c.Flip();
                    if (c.Left) yield break;
                }
            }
        }

        // The flyer's picture of frame `frame` (cg->flyer_frames); none past the table.
        static Picture FlyerFrame(CreationScreen c, int frame) => frame < c.L.FlyerFrames.Length ? c.Res(c.L.FlyerFrames[frame]) : default;

        /// <summary>
        /// Sets up a screen: each card's picture (<paramref name="cards"/>, nine entries; -1 none), the two captions' text
        /// numbers, the message (<paramref name="message"/> -1 none, else a text number), then deals the cards and turns
        /// them in: cards 2 and 3 on the first two screens, 0 to 5 on the others, 6 to 8 on the review screen.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_setup_screen")]
        public static IEnumerable<Request> SetupScreen(CreationScreen c, int sheetStep, int[] cards, int bottomCaption, int secondCaption, int message)
        {
            for (int i = 0; i < 11; i++) c.Cards[i].Old = c.L.CardBlank;
            for (int k = 0; k < 9; k++) c.Cards[k].Next = cards[k];
            c.Cards[CaptionBottom].Next = bottomCaption;
            c.Cards[CaptionSecond].Next = secondCaption;
            c.Message = message == -1 ? "" : c.Text(message);
            yield return Request.Call(DealCards(c, sheetStep));
            if (c.Left) yield break;
            if (c.Step < 2) yield return Request.Call(FlipCards(c, 2, 4));
            else if (c.Step != CreationRules.StepReview) yield return Request.Call(FlipCards(c, 0, 6));
            else yield return Request.Call(FlipCards(c, 6, 9));
        }

        /// <summary>
        /// Ends a screen: the cards other than <paramref name="picked"/> fade out through the fade tables and back to their
        /// empty places; a picked card slides in nine steps to (<paramref name="targetRow"/>, <paramref name="targetCol"/>),
        /// its panel's place in the sheet, and the sheet up to <paramref name="sheetStep"/> is drawn on both pages.
        /// <paramref name="picked"/> -1 only fades.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_pick_card_anim")]
        public static IEnumerable<Request> PickCardAnim(CreationScreen c, int picked, int targetRow, int targetCol, int sheetStep)
        {
            var l = c.L;
            c.SyncPages();
            for (int frame = 0; frame < 5; frame++)
            {
                for (int k = 0; k < 9; k++)
                {
                    int next = c.Cards[k].Next, row = c.CardRow(k), col = c.CardCol(k);
                    if (k == picked || next == -1) continue;
                    if (c.Step == 0) c.DrawImage(row, col, MemberSprite(c, k), c.Fade[frame]);
                    else if (k == StatsCard) c.DrawImage(row, col, c.CardSprites[CreationScreen.SpriteStats], c.Fade[frame]);
                    else if (c.IsFace(next))
                    {
                        c.DrawRes(row, col, l.Frame, c.Fade[frame]);
                        c.DrawImage(row + l.FaceCol, col, c.Res(next), c.Grey[frame]);
                    }
                    else c.DrawRes(row, col, next, c.Fade[frame]);
                }
                yield return c.Flip();
                if (c.Left) yield break;
            }
            for (int frame = 4; frame >= 0; frame--)
            {
                for (int k = 0; k < 9; k++)
                {
                    if (k == picked || c.Cards[k].Next == -1) continue;
                    c.DrawRes(c.CardRow(k), c.CardCol(k), k + l.CardBack, c.Fade[frame]);
                }
                yield return frame == 0 ? c.FlipCopy() : c.Flip();
                if (c.Left) yield break;
            }
            if (picked == -1) yield break;
            int next0 = c.Cards[picked].Next, startRow = c.CardRow(picked), startCol = c.CardCol(picked), atRow = startRow, atCol = startCol;
            c.DrawRes(startRow, startCol, picked + l.CardBack);
            var saved = new CreationScreen.Block[2];
            saved[0] = saved[1] = c.GetBlock(atRow, atCol, c.CardRows, c.CardCols);
            for (int frame = 0; frame <= 8; frame++)
            {
                int page = c.DrawPage;
                c.PutBlock(saved[page]);
                int prevRow = atRow, prevCol = atCol;
                saved[page] = c.GetBlock(atRow, atCol, c.CardRows, c.CardCols);
                if (c.IsFace(next0))
                {
                    c.DrawImage(prevRow, prevCol, c.Res(l.Frame));
                    c.DrawImage(prevRow + l.FaceCol, prevCol, c.Res(next0));
                }
                else c.DrawImage(prevRow, prevCol, c.Res(next0));
                atRow = startRow + ((targetRow - startRow) * (frame + 1) + 4) / 8;
                atCol = startCol + ((targetCol - startCol) * (frame + 1) + 4) / 8;
                yield return c.Flip();
                if (c.Left) yield break;
            }
            c.DrawRes(l.BackgroundLowerRow, 0, l.BackgroundLower);
            DrawSheetPanel(c, sheetStep);
            yield return c.FlipCopy();
        }

        /// <summary>
        /// Moves card <paramref name="card"/> in nine equal steps of an eighth of the way from its place towards
        /// (<paramref name="targetRow"/>, <paramref name="targetCol"/>), its empty place left behind, what lies behind it
        /// kept and put back per page.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_slide_card")]
        public static IEnumerable<Request> SlideCard(CreationScreen c, int card, int targetRow, int targetCol)
        {
            var l = c.L;
            c.SyncPages();
            int row = c.CardRow(card), col = c.CardCol(card);
            c.DrawRes(row, col, card + l.CardBack);
            var saved = new CreationScreen.Block[2];
            saved[0] = saved[1] = c.GetBlock(row, col, c.CardRows, c.CardCols);
            int stepRow = (targetRow - row) / 8, stepCol = (targetCol - col) / 8;
            for (int k = 0; k <= 8; k++)
            {
                int page = c.DrawPage;
                c.PutBlock(saved[page]);
                saved[page] = c.GetBlock(row, col, c.CardRows, c.CardCols);
                c.DrawImage(row, col, c.Res(c.Cards[card].Next));
                row += stepRow;
                col += stepCol;
                yield return c.Flip();
                if (c.Left) yield break;
            }
        }

        /// <summary>
        /// Builds the two member cards of the selection screen as pictures (CreationScreen.SpriteMember, + 1), drawn in the
        /// draw page's top left corner and grabbed, the corner put back after: the text of a member not made, else the
        /// frame with the face and the name.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_build_member_cards")]
        public static void BuildMemberCards(CreationScreen c)
        {
            var l = c.L;
            c.CardSprites[CreationScreen.SpriteMember] = default;
            c.CardSprites[CreationScreen.SpriteMember + 1] = default;
            var saved = c.GetBlock(0, 0, c.CardRows, c.CardCols);
            for (int member = 0; member < 2; member++)
            {
                if (!c.S.Made[member]) DrawCardLabel(c, 0, 0, c.CardRows, c.CardCols, c.Text(l.TextMemberEmpty), 0, c.Fade[0]);
                else
                {
                    var m = c.S.Party[member];
                    c.DrawRes(0, 0, l.Frame);
                    c.DrawRes(l.FaceCol, 0, FaceEntry(c, m));
                    c.TextCentred(2, 0, l.NameWidth, m.Name, l.CardFont);
                }
                c.CardSprites[CreationScreen.SpriteMember + member] = c.Grab(0, 0, c.CardRows, c.CardCols);
            }
            c.PutBlock(saved);
        }

        // ---- the colour tables ---------------------------------------------------------------------------------------

        /// <summary>
        /// Builds the five fade tables from palette <paramref name="six"/> (6-bit components): table k maps each colour to
        /// the colour of the palette nearest to it lightened by k quarters towards white (the colour search's window
        /// <see cref="CreationLayout.MatchRange"/>; a colour with nothing in the window maps to 0xff).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_build_fade_tables")]
        [OriginalBug("B800", "the fifth table was written behind the four of its object, into the cards' edge colour",
                     "five tables of their own (CreationScreen.Fade); the edge colour is entry 0 of the fifth, the same colour", "src/game/chargen/chargen.c:1597-1616")]
        public static void BuildFadeTables(CreationScreen c, byte[] six)
        {
            var match = new ColourMatch();
            match.Build(six);
            for (int level = 0; level < 5; level++)
                for (int colour = 0; colour < 0x100; colour++)
                {
                    int r = six[colour * 3], g = six[colour * 3 + 1], b = six[colour * 3 + 2];
                    int dr = ((0x3f - r) * level + 2) / 4 + r;
                    int dg = ((0x3f - g) * level + 2) / 4 + g;
                    int db = ((0x3f - b) * level + 2) / 4 + b;
                    c.Fade[level][colour] = (byte)match.Nearest((byte)dr, (byte)dg, (byte)db, (short)c.L.MatchRange);
                }
        }

        /// <summary>
        /// Builds the five grey tables from palette <paramref name="six"/>: table 0 maps each colour to the last entry of
        /// the grey ramp (the palette's first <see cref="CreationLayout.GreyRamp"/> entries, by their red) not brighter
        /// than its luminance (30 % red, 59 % green, 11 % blue), 0xff when the first already is; table k lightens that grey
        /// by k quarters towards white the same way. The scaled blits' colour map gets table 0 (gfx_set_colour_map).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_build_grey_tables")]
        [PortedFrom("revenloft-re", "src/engine/gfx/scaleblt.c", "gfx_set_colour_map")]
        public static void BuildGreyTables(CreationScreen c, byte[] six)
        {
            int ramp = c.L.GreyRamp;
            for (int colour = 0; colour < 0x100; colour++)
            {
                ushort r = six[colour * 3], g = six[colour * 3 + 1], b = six[colour * 3 + 2];
                r = (ushort)(r * 300 / 1000);
                g = (ushort)(g * 590 / 1000);
                b = (ushort)(b * 110 / 1000);
                ushort t = (ushort)(g + r + b);
                int k;
                for (k = 0; k < ramp; k++) if (six[k * 3] > t) break;
                k--;
                c.Grey[0][colour] = (byte)k;
            }
            for (int k = 1; k < 5; k++)
                for (int colour = 0; colour < 0x100; colour++)
                {
                    ushort r = six[c.Grey[0][colour] * 3];
                    ushort t = (ushort)(0x3f - r);
                    t = (ushort)((t * k + 2) / 4);
                    r = (ushort)(r + t);
                    for (t = 0; t < ramp; t++) if (six[t * 3] > r) break;
                    t--;
                    c.Grey[k][colour] = (byte)t;
                }
            Array.Copy(c.Grey[0], c.ScaleColourMap, 256);
        }

        /// <summary>Sets the stat panel's text colour map to the identity.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_init_text_map")]
        public static void InitTextMap(CreationScreen c)
        {
            for (int k = 0; k < 256; k++) c.TextColourMap[k] = (byte)k;
        }

        // ---- the title animation -------------------------------------------------------------------------------------

        /// <summary>
        /// One step of the title sign's swing: the position moves by the velocity; reaching 0x18 it turns to 0x14 going
        /// down (-2), reaching -4 to 0 going up (+2), so it swings between -2 and 0x16.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_bounce_step")]
        public static void BounceStep(ref int pos, ref int vel)
        {
            int newPos = pos + vel, newVel = vel;
            if (newPos == 0x18)
            {
                newPos = 0x14;
                newVel = -2;
            }
            if (newPos == -4)
            {
                newPos = 0;
                newVel = 2;
            }
            pos = newPos;
            vel = newVel;
        }

        /// <summary>
        /// Draws the title's swinging sign at column <paramref name="pos"/> moving by <paramref name="vel"/>: the swinging
        /// picture, mirrored while it moves up; at the turning points 0x16 (mirrored) and -2 the turn picture where it
        /// stood before; then the sign's fixed part over it.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_draw_title_sign")]
        public static void DrawTitleSign(CreationScreen c, int pos, int vel)
        {
            var l = c.L;
            if (pos == 0x16) c.DrawRes(l.SignRow, pos - vel, l.SignTurn, mirror: true);
            else if (pos == -2) c.DrawRes(l.SignRow, pos - vel, l.SignTurn);
            else c.DrawRes(l.SignRow, pos, l.SignSwing, mirror: vel > 0);
            c.DrawRes(l.SignRow, 0, l.SignFixed);
        }

        /// <summary>
        /// The title animation: the title drawn on both pages, then two passes of 10 logo pictures and 25 band pictures,
        /// <see cref="CreationLayout.TitleTicks"/> ticks each, with the swinging sign; the music starts and the palette
        /// fades in after the first picture, the logo's sound plays after each pass's second picture, the band's after the
        /// first pass's sixteenth band picture. Escape at a wait leaves the creation at once.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_title_animation")]
        [NotOriginal(NotOriginalKind.Addition, "the palette's fade in (pal_fade_in) shows through the presentation's fades (TitleScreen.ShowPalette): the original faded in eight steps of the machine's time")]
        public static IEnumerable<Request> TitleAnimation(CreationScreen c)
        {
            var l = c.L;
            var g = c.G;
            int signPos = 0, signVel = 2;
            c.DrawRes(0, 0, l.TitleUpper);
            c.DrawRes(l.BackgroundLowerRow, 0, l.TitleLower);
            var grab = l.TitleGrab;
            c.TitleSprite = c.Grab(grab.Row, grab.Col, grab.Rows, grab.Cols);
            DrawTitleSign(c, 0, 2);
            c.DrawRes(l.PieceRow, l.PieceCol, l.Piece);
            c.DuplicatePage(c.DrawPage ^ 1);
            c.ShowPage(c.DrawPage);
            c.DrawPage ^= 1;
            c.DrawImage(grab.Row, grab.Col, c.TitleSprite);
            var area = l.BackdropFirst;
            var backdrop = c.Grab(area.Row, area.Col, area.Rows, area.Cols);
            int logoPerPass = l.LogoFrames.Length / 2;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int j = 0; j < 2 * logoPerPass; j++)
                {
                    Ticks.FrameMark(g);
                    c.DrawImage(l.LogoRow, l.LogoCol, backdrop);
                    c.DrawRes(l.LogoRow, l.LogoCol, l.LogoFrames[pass * logoPerPass + j / 2]);
                    c.DrawImage(grab.Row, grab.Col, c.TitleSprite);
                    DrawTitleSign(c, signPos, signVel);
                    c.ShowPage(c.DrawPage);
                    c.DrawPage ^= 1;
                    yield return Request.Frame(l.TitleTicks);           // clock_wait_ticks(2, 0)
                    if (c.PollEscape()) yield break;
                    if (pass == 0 && j == 0)
                    {
                        if (l.TitleMusic >= 0) g.Events.Post(GameEventKind.Music, l.TitleMusic);     // snd_music_play_fade
                        TitleScreen.ShowPalette(g, l.Palette);                                     // pal_fade_in
                    }
                    if (j == TitleLogoSoundAt) g.Events.Post(GameEventKind.Sound, g.WorldSoundBase + l.TitleSoundLogo);
                    BounceStep(ref signPos, ref signVel);
                }
                for (int j = 0; j < TitleBandFrames; j++)
                {
                    Ticks.FrameMark(g);
                    c.DrawImage(l.LogoRow, l.LogoCol, backdrop);
                    if (pass == 0) c.DrawRes(l.PieceRow, l.BandFirstCol, l.BandFirst);
                    else c.DrawRes(l.PieceRow, l.BandSecondCol, l.BandSecond);
                    c.DrawImage(grab.Row, grab.Col, c.TitleSprite);
                    DrawTitleSign(c, signPos, signVel);
                    c.ShowPage(c.DrawPage);
                    c.DrawPage ^= 1;
                    yield return Request.Frame(l.TitleTicks);
                    if (c.PollEscape()) yield break;
                    BounceStep(ref signPos, ref signVel);
                    if (pass == 0 && j == TitleBandSoundAt) g.Events.Post(GameEventKind.Sound, g.WorldSoundBase + l.TitleSoundBand);
                }
                area = l.BackdropSecond;
                backdrop = c.Grab(area.Row, area.Col, area.Rows, area.Cols);
            }
        }
    }

    /// <summary>
    /// The nearest-colour search over a 256-colour palette (src/engine/gfx/colormatch.c): a 3-dimensional k-d tree of
    /// 258 nodes (0 the sentinel whose right link is the root, 257 the nil node), the components kept green, red, blue
    /// and the axis cycling through them in that order. The grey-most colour is inserted first, as the root.
    /// </summary>
    [PortedFrom("revenloft-re", "src/engine/gfx/colormatch.c", "colormatch_build")]
    public sealed class ColourMatch
    {
        const short Nil = 0x101, DistMax = 0x2e83;

        // grb[node * 3 + axis]: 0 green, 1 red, 2 blue
        readonly byte[] grb = new byte[258 * 3];
        readonly short[] index = new short[258], left = new short[258], right = new short[258];
        readonly short[] stack = new short[512];

        /// <summary>The search stack's depth after the last search (g_colormatch_sp), whether the tree is built, the nodes the last search visited.</summary>
        public short StackDepth { get; private set; }
        public bool Ready { get; private set; }
        public short Visited { get; private set; }

        /// <summary>
        /// The palette index of the colour of <paramref name="pal"/> (RGB triples) nearest to the mid grey (31, 31, 31)
        /// within a squared distance below 0x200, the first of equals; 0 when there is none. 16-bit arithmetic.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/colormatch.c", "colormatch_find_grey")]
        public static short FindGrey(byte[] pal)
        {
            short best = 0, bestDist = 0x200;
            for (int k = 0; k < 0x300; k += 3)
            {
                short r = pal[k], g = pal[k + 1], b = pal[k + 2];
                short t = (short)((r - 0x1f) * (r - 0x1f));
                short dist = (short)(t + (g - 0x1f) * (g - 0x1f) + (b - 0x1f) * (b - 0x1f));
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = (short)(k / 3);
                }
            }
            return best;
        }

        /// <summary>Builds the tree over palette <paramref name="pal"/> (RGB triples): the grey-most entry first, then the entries below it down to 0, then those above it up to 255.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/colormatch.c", "colormatch_build")]
        public void Build(byte[] pal)
        {
            index[0] = -1;
            left[0] = right[0] = Nil;
            index[257] = -1;
            left[257] = right[257] = Nil;
            int grey = FindGrey(pal);
            short node = 1;
            for (int i = grey; i >= 0; i--) Insert(pal[i * 3], pal[i * 3 + 1], pal[i * 3 + 2], (short)i, node++);
            for (int i = grey + 1; i < 0x100; i++) Insert(pal[i * 3], pal[i * 3 + 1], pal[i * 3 + 2], (short)i, node++);
            Ready = true;
        }

        /// <summary>Inserts colour (<paramref name="r"/>, <paramref name="g"/>, <paramref name="b"/>) of palette index <paramref name="paletteIndex"/> as node <paramref name="node"/>: down from the root, right when the axis's component is at least the node's.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/colormatch.c", "colormatch_insert")]
        void Insert(byte r, byte g, byte b, short paletteIndex, short node)
        {
            short parent = 0, cur = right[0], axis = -1;
            bool wentRight = true;
            grb[node * 3] = g;
            grb[node * 3 + 1] = r;
            grb[node * 3 + 2] = b;
            index[node] = paletteIndex;
            left[node] = right[node] = Nil;
            while (cur != Nil)
            {
                parent = cur;
                axis = (short)(axis == 2 ? 0 : axis + 1);
                wentRight = false;
                if (grb[node * 3 + axis] >= grb[cur * 3 + axis])
                {
                    cur = right[cur];
                    wentRight = true;
                }
                else cur = left[cur];
            }
            if (!wentRight) left[parent] = node;
            else right[parent] = node;
        }

        /// <summary>
        /// The palette index of the colour nearest to (<paramref name="r"/>, <paramref name="g"/>, <paramref name="b"/>)
        /// among the nodes whose component on the axis of their level lies in the window above the colour minus
        /// <paramref name="range"/> up to the colour plus it (16 bits; the lower bound itself is outside), the first of
        /// equals in the search's order; an exact match ends the search. -1 before the tree is built or when nothing lies
        /// in the window.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/colormatch.c", "colormatch_nearest")]
        public short Nearest(byte r, byte g, byte b, short range)
        {
            short bestDist = DistMax, bestNode = Nil;
            if (!Ready) return -1;
            var lo = new short[3];
            var hi = new short[3];
            lo[1] = (short)(r - range);
            hi[1] = (short)(r + range);
            lo[0] = (short)(g - range);
            hi[0] = (short)(g + range);
            lo[2] = (short)(b - range);
            hi[2] = (short)(b + range);
            short sp = 0;
            Visited = 0;
            stack[sp++] = -1;
            stack[sp++] = 0;
            while (sp != 0 && bestDist != 0)
            {
                short node = right[stack[--sp]];
                short axis = stack[--sp];
                while (node != Nil && bestDist != 0)
                {
                    Visited++;
                    axis = (short)(axis == 2 ? 0 : axis + 1);
                    short comp = grb[node * 3 + axis];
                    if (comp > lo[axis])
                    {
                        if (comp <= hi[axis])
                        {
                            stack[sp++] = axis;
                            stack[sp++] = node;
                            short nr = grb[node * 3 + 1], ng = grb[node * 3], nb = grb[node * 3 + 2];
                            short dist = (short)((nr - r) * (nr - r) + (ng - g) * (ng - g) + (nb - b) * (nb - b));
                            if (dist < bestDist)
                            {
                                bestDist = dist;
                                bestNode = node;
                            }
                        }
                        node = left[node];
                    }
                    else node = right[node];
                }
            }
            StackDepth = sp;
            return index[bestNode];
        }
    }

    // ---- the screen's helpers for the cards ----------------------------------------------------------------------------

    public sealed partial class CreationScreen
    {
        /// <summary>The colour map of the scaled blits (s_blit_colour_map): the first grey table, set by the grey tables' build.</summary>
        public readonly byte[] ScaleColourMap = new byte[256];

        /// <summary>A part of the draw page kept to be put back (gfx_get_block): its picture and its place, cut at the screen's edges.</summary>
        public struct Block
        {
            public Picture Picture;
            public int Row, Col, Rows, Cols;
        }

        /// <summary>Keeps the <paramref name="rows"/> × <paramref name="cols"/> pixels of the draw page at (<paramref name="row"/>, <paramref name="col"/>), cut at the screen's edges (gfx_get_block).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "gfx_get_block")]
        public Block GetBlock(int row, int col, int rows, int cols)
        {
            if (row < 0) { rows += row; row = 0; }
            if (col < 0) { cols += col; col = 0; }
            if (row + rows > ScreenLayers.Height) rows = ScreenLayers.Height - row;
            if (col + cols > ScreenLayers.Width) cols = ScreenLayers.Width - col;
            var b = new Block { Row = row, Col = col, Rows = rows, Cols = cols };
            if (rows > 0 && cols > 0) b.Picture = Grab(row, col, rows, cols);
            return b;
        }

        /// <summary>Puts a kept block back on the draw page (gfx_put_block): its place cleared first, so see-through pixels stay see-through.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "gfx_put_block")]
        [NotOriginal(NotOriginalKind.Addition, "the block's place is cleared before its picture is drawn, so pixels nothing was drawn on stay see-through; the original copied the bytes")]
        public void PutBlock(Block b)
        {
            if (b.Picture.IsEmpty || b.Rows <= 0 || b.Cols <= 0) return;
            Draw.Erase(b.Col, b.Row, b.Cols, b.Rows);
            Draw.Draw(b.Picture, b.Col, b.Row);
        }

        /// <summary>
        /// Draws <paramref name="p"/> scaled by <paramref name="numX"/> / <paramref name="denX"/> across its columns and
        /// <paramref name="numY"/> / <paramref name="denY"/> down its rows with its top left corner at
        /// (<paramref name="row"/>, <paramref name="col"/>) (gfx_draw_sprite_scaled): <paramref name="mapped"/> draws every
        /// pixel through <see cref="ScaleColourMap"/>, else the key colour is left out. A source column or row is drawn as
        /// often as its accumulator, started at half the denominator and growing by the numerator, passes the denominator.
        /// The pixels are read as the original's blit reads the sprite in memory (DF-E97).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/scale.c", "gfx_draw_sprite_scaled")]
        [PortedFrom("revenloft-re", "src/engine/gfx/scaleblt.c", "gfx_blit_scaled_xy_keyed")]
        [PortedFrom("revenloft-re", "src/engine/gfx/scaleblt.c", "gfx_blit_scaled_xy_mapped")]
        [OriginalBugKept("DF-E97", "found in the fork's reading of revenloft-re (src/engine/gfx/scaleblt.c blit_xy, src/res/sprite.c): kept as the original until the owner decides. The blit reads the key colour at byte 8 and the pixels from byte 9 of every sprite and steps back the sprite's size less one after four columns; a picture with a key colour stores size = pixels + 1, so every fourth column is read again from the first four (a squeezed card shows its first four columns over its whole width), and a grabbed picture without one is read one byte late with its first pixel as the key",
                         "src/engine/gfx/scaleblt.c:79-110")]
        public void DrawSpriteScaled(bool mapped, int numX, int denX, int numY, int denY, Picture p, int row, int col)
        {
            if (p.IsEmpty || denX <= 0 || denY <= 0) return;
            var spr = SpriteInMemory(p, out bool grabbed);
            ushort size = (ushort)(spr[0] | spr[1] << 8);
            int w2 = spr[6] << 1, n = (ushort)(w2 << 2), rows = spr[4] | spr[5] << 8;
            int back = (ushort)(size - 1), colStep = (ushort)(size >> 2);
            byte key = spr[8];
            int s = 9, smask = 0x11;
            int acc = denX >> 1;
            var columns = new List<short[]>();
            int outRows = 0;
            for (int c = 0; c < n; c++)
            {
                int s0 = s;
                acc += numX;
                while (acc >= denX)
                {
                    acc -= denX;
                    int acc2 = denY >> 1, sp = s;
                    var column = new List<short>();
                    for (int r = 0; r < rows; r++)
                    {
                        acc2 += numY;
                        if (acc2 >= denY)
                        {
                            int raw = sp < spr.Length ? spr[sp] : 0;     // B1100: the last read can lie behind the sprite
                            short px = mapped ? ScaleColourMap[raw] : (short)raw;
                            bool clear = !mapped && raw == key || grabbed && p.Transparent != SpriteSheet.NoTransparency && raw == p.Transparent;
                            do
                            {
                                column.Add(clear ? IndexedCanvas.Clear : px);
                                acc2 -= denY;
                            } while (acc2 >= denY);
                        }
                        sp += w2;
                    }
                    outRows = Math.Max(outRows, column.Count);
                    columns.Add(column.ToArray());
                }
                s = s0 + colStep;
                smask = smask << 1 | smask >> 7 & 1;
                bool carry = (smask & 0x100) != 0;
                smask &= 0xff;
                if (carry) s -= back;
            }
            if (columns.Count == 0 || outRows == 0) return;
            var block = new short[outRows * columns.Count];
            for (int k = 0; k < block.Length; k++) block[k] = IndexedCanvas.Clear;
            for (int c = 0; c < columns.Count; c++)
                for (int r = 0; r < columns[c].Length; r++) block[r * columns.Count + c] = columns[c][r];
            Draw.Draw(ScreenLayers.BlockPicture(block, columns.Count, outRows), col, row);
        }

        // The picture as the original holds it in memory: the header (+0 the size of a sprite, +4 its rows, +6 its columns
        // / 8, +7 bit 7 a key colour), the key colour when it has one, then the pixels plane by plane (column % 4), row by
        // row, column / 4 within. A picture of the game's files has the key colour its file names; a grabbed picture
        // (gfx_grab_sprite with 0xff) has none.
        static byte[] SpriteInMemory(Picture p, out bool grabbed)
        {
            grabbed = p.Res == null;
            bool keyed = !grabbed && p.Transparent != SpriteSheet.NoTransparency;
            int cols = (p.Width + 7) & ~7, rows = p.Height, pixels = rows * cols, data = keyed ? 9 : 8;
            var b = new byte[data + pixels];
            int size = pixels + (keyed ? 1 : 0);
            b[0] = (byte)size; b[1] = (byte)(size >> 8);
            b[2] = 1;
            b[4] = (byte)rows; b[5] = (byte)(rows >> 8);
            b[6] = (byte)(cols / 8);
            b[7] = (byte)(keyed ? 0x80 : 0);
            if (keyed) b[8] = (byte)p.Transparent;
            int plane = pixels / 4, perRow = cols / 4;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    byte v = c < p.Width ? p.Pixels[p.Start + r * p.Width + c] : (byte)p.Transparent;
                    b[data + (c & 3) * plane + r * perRow + (c >> 2)] = v;
                }
            return b;
        }
    }
}
