// SPDX-License-Identifier: GPL-3.0-only
// The cards of character creation (revenloft-re src/game/chargen/chargen.c): a card's caption, the character sheet and
// the stat panel, the nine cards drawn, turned, dealt, faded and slid, the member cards, the colour tables and the
// title animation. The steps (CharacterCreation) call these; each member keeps the signature of this file.
//
// GERÜST (area 4): the signatures and the state part of SetupScreen are the contract between the packages "cards" and
// "flow"; the bodies marked as placeholders are the package "cards"'s to port.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class CreationCards
    {
        /// <summary>The two entries of the card states after the nine cards: the captions' text numbers (CARD_CAPTION_BOTTOM, CARD_CAPTION_SECOND).</summary>
        public const int CaptionBottom = 9, CaptionSecond = 10;

        /// <summary>
        /// Draws the caption <paramref name="text"/> on the card at (<paramref name="row"/>, <paramref name="col"/>) of
        /// <paramref name="rows"/> rows, centred in <paramref name="fieldCols"/> columns; <paramref name="mode"/> 0: the
        /// caption card through <paramref name="remap"/>, the words side by side 10 rows apart; 1 and 2: at the top or the
        /// foot of a plain caption card; 3: the narrow card; 4 and 5: two words, the first at the top, the second at the
        /// foot (5: on the card already drawn).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_draw_card_label")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet")]
        public static void DrawCardLabel(CreationScreen c, int row, int col, int rows, int fieldCols, string text, int mode, byte[] remap) { }

        /// <summary>Draws the panels of the member's sheet that exist after <paramref name="step"/> screens: 1 sex, 2 race, 3 classes, 4 alignment, 5 portrait with the name, 6 stat panel.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_draw_sheet_panel")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet")]
        public static void DrawSheetPanel(CreationScreen c, int step) { }

        /// <summary>Draws the stat panel of the member at (<paramref name="row"/>, <paramref name="col"/>): the six abilities, age, armour class, levels, hit points; the line selected lit.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_draw_stat_panel")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet")]
        public static void DrawStatPanel(CreationScreen c, int row, int col) { }

        /// <summary>
        /// The member's stat panel as a card picture: what lies at the draw page's top left corner kept, the corner filled
        /// with 0xfe, the stat panel drawn there and grabbed, the corner put back (the original's sequence in
        /// chargen_step_review and chargen_edit_attributes).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_review")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet")]
        public static Picture GrabStatPanel(CreationScreen c) => default;

        /// <summary>Draws the nine cards (each card's next picture; -1 none) and the two captions at the foot of the sheet.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_draw_cards")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet")]
        public static void DrawCards(CreationScreen c) { }

        /// <summary>
        /// Turns the cards <paramref name="lo"/> to <paramref name="hi"/> - 1 from the picture they show to the one they are
        /// to show (phases 0 to 11, one card more each picture), then draws the cards whole and shows them.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_flip_cards")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet; only the cards' final state is drawn and shown")]
        public static IEnumerable<Request> FlipCards(CreationScreen c, int lo, int hi)
        {
            DrawCards(c);
            yield return c.Flip();
        }

        /// <summary>
        /// Draws a screen's background on both pages (pictures, message bar, the nine empty places, the sheet up to
        /// <paramref name="sheetStep"/>), then deals a card to each place in use: the flyer crosses from the top in 12 steps
        /// and drops the empty card.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_deal_cards")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet")]
        public static IEnumerable<Request> DealCards(CreationScreen c, int sheetStep)
        {
            yield break;
        }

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
        /// Ends a screen: the cards other than <paramref name="picked"/> fade out and back to their empty places; a picked
        /// card slides to (<paramref name="targetRow"/>, <paramref name="targetCol"/>), its panel's place in the sheet, and
        /// the sheet up to <paramref name="sheetStep"/> is drawn. <paramref name="picked"/> -1 only fades.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_pick_card_anim")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet")]
        public static IEnumerable<Request> PickCardAnim(CreationScreen c, int picked, int targetRow, int targetCol, int sheetStep)
        {
            yield break;
        }

        /// <summary>Moves card <paramref name="card"/> in nine steps from its place to (<paramref name="targetRow"/>, <paramref name="targetCol"/>), its empty place left behind.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_slide_card")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet")]
        public static IEnumerable<Request> SlideCard(CreationScreen c, int card, int targetRow, int targetCol)
        {
            yield break;
        }

        /// <summary>Builds the two member cards of the selection screen as pictures (CreationScreen.SpriteMember, + 1): the text of a member not made, else the frame with the face and the name.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_build_member_cards")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet")]
        public static void BuildMemberCards(CreationScreen c) { }

        /// <summary>Builds the five fade tables from palette <paramref name="six"/> (6-bit components): table k maps each colour to the nearest of the palette lightened by k quarters towards white (B800: five tables, the fifth's entry 0 the cards' edge colour).</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_build_fade_tables")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet; the tables stay the identity")]
        public static void BuildFadeTables(CreationScreen c, byte[] six)
        {
            foreach (var t in c.Fade) for (int k = 0; k < 256; k++) t[k] = (byte)k;
        }

        /// <summary>Builds the five grey tables from palette <paramref name="six"/>: each colour to the grey of the ramp of its luminance, lightened by k quarters.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_build_grey_tables")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet; the tables stay the identity")]
        public static void BuildGreyTables(CreationScreen c, byte[] six)
        {
            foreach (var t in c.Grey) for (int k = 0; k < 256; k++) t[k] = (byte)k;
        }

        /// <summary>Sets the stat panel's text colour map to the identity.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_init_text_map")]
        public static void InitTextMap(CreationScreen c)
        {
            for (int k = 0; k < 256; k++) c.TextColourMap[k] = (byte)k;
        }

        /// <summary>
        /// The title animation: the title drawn on both pages, then two passes of 35 pictures, two ticks each, with the
        /// swinging sign, the logo and the band; the music and the palette's fade in at the first picture, two sounds.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_title_animation")]
        [NotOriginal(NotOriginalKind.Placeholder, "area 4, package cards: not ported yet")]
        public static IEnumerable<Request> TitleAnimation(CreationScreen c)
        {
            yield break;
        }
    }
}
