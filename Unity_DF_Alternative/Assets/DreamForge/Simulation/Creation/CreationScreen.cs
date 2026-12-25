// SPDX-License-Identifier: GPL-3.0-only
// The screens of character creation (revenloft-re src/game/chargen/chargen.c, include/c1state.h): what the game brings
// (CreationLayout), the screens' own state beside the rules' (CreationScreen: the step, the cards, the grabbed card
// pictures, the colour tables, the message), and the thin drawing layer the ported screens draw through, one member per
// graphics call of the original (draw a picture, remapped or mirrored, grab, fill, text, the two video pages).
//
// Coordinates: revenloft-re calls the screen row x (0 to 399) and the column y (0 to 319), and a sprite's "width" is its
// rows; CARD_WIDTH 0x7a is a card's height in rows, CARD_HEIGHT 0x30 its width in columns. Every member here takes the
// row first and names it row, the column second and names it col. A picture of the fork has Width = columns and
// Height = rows: revenloft-re's sprite->width is Picture.Height, its sprite->height * 8 is Picture.Width.
//
// The cards' parts (CreationCards) and the steps (CharacterCreation) add their own members to CreationScreen in their own
// files (the class is partial).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The character creation's pictures, texts, places, palette, music and sounds, which the game brings (CODE.1's
    /// constants and tables; revenloft-re chargen.c, main_data.c, state.c). The cards' places are the rules' (CreationTables).
    /// </summary>
    public sealed class CreationLayout
    {
        /// <summary>A copy, for a game whose screens differ in some of the values only.</summary>
        public CreationLayout Copy() => (CreationLayout)MemberwiseClone();

        /// <summary>The RES file the creation's pictures are in, and the one of the portraits (RES1, from the portrait base).</summary>
        public int Group, FaceGroup;
        /// <summary>The COLORS entry the creation and its title are shown in (pal_load_colours(…, 8, …)).</summary>
        public int Palette;
        /// <summary>The fonts of the cards' texts and of the message bar.</summary>
        public int CardFont, MessageFont;

        /// <summary>
        /// Ticks a picture of the cards' animations stands (dealing, turning, fading, sliding): the original showed them as
        /// fast as it drew them; the fork stands each the game's pace (S: 1 tick, the owner's decision of 20.12.2026), unless
        /// the start option sets another. Without a game's value 1, so an animation never stands no time at all.
        /// </summary>
        public int FrameTicks = 1;

        /// <summary>What the creation begins with in place of the title animation (<see cref="CreationCards.TitleAnimation"/>), with the screen dark; null: the animation.</summary>
        public Func<GameState, IEnumerable<Request>> Opening;
        /// <summary>The lines spoken at the screens and choices; null: none.</summary>
        public CreationVoices Voices;
        /// <summary>The back card at a later class deals the class cards anew; else they only turn.</summary>
        public bool ClassBackDealsAnew;

        // ---- the screens' pictures (entries of Group) ----
        /// <summary>The two halves of the screens' background: the upper only on the member screen, the lower at row <see cref="BackgroundLowerRow"/>.</summary>
        public int BackgroundUpper = -1, BackgroundLower = -1, BackgroundLowerRow;
        /// <summary>The message bar and its place; its text goes centred over <see cref="MessageSpan"/> columns from <see cref="MessageCol"/>; the rows copied to the page shown when it changes (gfx_rect_copy(…, 0x14, 0x140)).</summary>
        public int MessageBar = -1, MessageRow, MessageCol, MessageSpan, MessageRows;
        /// <summary>An empty card (CARD_BLANK, also what the flyer drops), the first of the nine empty card places (RES_CARD_BACK + k).</summary>
        public int CardBlank = -1, CardBack = -1;
        /// <summary>The caption card (mode 0 to 2, 4) and the narrow card (mode 3) of chargen_draw_card_label.</summary>
        public int LabelCard = -1, NarrowCard = -1;
        /// <summary>The first class, sex and alignment card (+ class, sex, alignment); the races' cards are entries 0 to 5.</summary>
        public int ClassIcon = -1, SexIcon = -1, AlignIcon = -1;
        /// <summary>The frame of a portrait, the stat panel and the name field; a portrait's face lies <see cref="FaceRow"/> rows into it (x + 0x15 in the original) and <see cref="FaceCopyRows"/> of it are copied to the page shown when it is lit or greyed.</summary>
        public int Frame = -1, FaceRow, FaceCopyRows;
        /// <summary>The review screen's reroll and edit cards, the editor's plus and minus cards, the keep and delete cards.</summary>
        public int Reroll = -1, Edit = -1, Plus = -1, Minus = -1, Keep = -1, Delete = -1;
        /// <summary>The flyer that deals the cards: its frames and whether each is drawn mirrored (g_flyer_frames, g_flyer_flip).</summary>
        public int[] FlyerFrames = Array.Empty<int>();
        public bool[] FlyerFlip = Array.Empty<bool>();
        /// <summary>The flyer's start, a row above the screen and a column (fly_x, fly_y), and its steps to a card's middle (one frame each).</summary>
        public int FlyerStartRow, FlyerStartCol, FlyerSteps;

        // ---- the character sheet (the column of panels at the foot of the screen) ----
        /// <summary>The sheet's row (SHEET_X) and each panel's column: sex, race, class, alignment, portrait, stats (SHEET_ROW_*).</summary>
        public int SheetRow;
        public int SheetSexCol, SheetRaceCol, SheetClassCol, SheetAlignmentCol, SheetPortraitCol, SheetStatsCol;
        /// <summary>Rows and columns a class icon of the sheet lies above and left of the one of the class slot before.</summary>
        public int SheetClassRowStep, SheetClassColStep;
        /// <summary>The part of the screen the cards' turn copies to the page shown with its first two pictures: from its row, so many rows (cursor_copy_rect(…, 0xec, 0, 0xa4, 0x140)).</summary>
        public int SheetCopyRow, SheetCopyRows;
        /// <summary>The stat panel and the name field on the review and name screens (card 7's place) and the edit card's.</summary>
        public int PanelRow, PanelCol, EditCardCol;
        /// <summary>Where the name is typed: its row, the most characters, the field's width in pixels, the blink's ticks and colours.</summary>
        public int NameRow, NameMax, NameWidth, NameBlinkTicks;
        public byte NameCursorOff, NameCursorOn;
        /// <summary>The stat panel's text colour of the line selected (the map's entry <see cref="HighlightFrom"/> becomes it).</summary>
        public byte Highlight, HighlightFrom;

        // ---- portraits ----
        /// <summary>Portraits per sex, of both sexes, per page, offered (three pages), and the one never offered (DF-E86).</summary>
        public int FacesPerSex, FaceCount, FacesPerPage, FacesOffered, FaceBlocked = -1;
        /// <summary>The portraits offered of each sex, where they differ: the last page is filled with blank cards; null: <see cref="FacesOffered"/> of both.</summary>
        public int[] FacesOfSex;
        /// <summary>The first colours the first fade table leaves as they are.</summary>
        public int FadeKeeps;
        /// <summary>The grey ramp of the palette the grey tables map to (its first entries), and the colour match's range.</summary>
        public int GreyRamp, MatchRange;

        // ---- texts (numbers of the game's strings, T) ----
        /// <summary>The member card of a member not made; the bottom caption when both are made, else to leave.</summary>
        public int TextMemberEmpty, TextBothMade, TextLeave;
        /// <summary>The captions of the bottom card per screen: sex, race, class, class again, alignment, portrait, review; the second caption on the class (accept) and portrait (more) screens, and the editor's.</summary>
        public int TextBackSex, TextBackRace, TextBackClass, TextBackClassAgain, TextBackAlignment, TextBackPortrait, TextBackReview;
        public int TextAccept, TextMore, TextEditBack;
        /// <summary>The messages of the sex, race, class, alignment, portrait, editor, keep and name screens.</summary>
        public int MessageSex, MessageRace, MessageClass, MessageAlignment, MessagePortrait, MessageEdit, MessageKeep, MessageName;
        /// <summary>The message number the program replaces by its own string <see cref="ClickAccept"/> (TEXT_CLICK_ACCEPT).</summary>
        public int MessageClickAccept = -1;
        public string ClickAccept = "";
        /// <summary>The first label of the stat panel (six abilities, age, armour class, level, levels, hit points).</summary>
        public int TextStatLabel;

        // ---- the title animation ----
        /// <summary>The title's two halves (the lower at <see cref="BackgroundLowerRow"/>), the sign's fixed part, swinging part and turn, its row; the piece at (<see cref="PieceRow"/>, <see cref="PieceCol"/>).</summary>
        public int TitleUpper = -1, TitleLower = -1, SignFixed = -1, SignSwing = -1, SignTurn = -1, SignRow, Piece = -1, PieceRow, PieceCol;
        /// <summary>The logo's frames (two passes of five, two pictures each) and their corner; the two band pictures and their columns at <see cref="PieceRow"/>.</summary>
        public int[] LogoFrames = Array.Empty<int>();
        public int LogoRow, LogoCol, BandFirst = -1, BandSecond = -1, BandFirstCol, BandSecondCol;
        /// <summary>The title's grabs: the title sprite (row, col, rows, cols), the backdrop of the first and of the second pass.</summary>
        public (int Row, int Col, int Rows, int Cols) TitleGrab, BackdropFirst, BackdropSecond;
        /// <summary>Ticks per picture of the title animation (clock_wait_ticks(2, 0)); without a game's value 1, so it never stands no time at all.</summary>
        public int TitleTicks = 1;
        /// <summary>The band's pictures per pass, the band picture after which the first pass's band sound plays, and the logo picture after which each pass's logo sound plays.</summary>
        public int TitleBandFrames, TitleBandSoundAt, TitleLogoSoundAt;
        /// <summary>The title's music; its two sounds past the sound base (GameState.WorldSoundBase: CODE.1's INIT entry 0xb).</summary>
        public int TitleMusic = -1, TitleSoundLogo = -1, TitleSoundBand = -1;
    }

    /// <summary>The numbers of the lines the creation speaks (<see cref="CreationScreen.Speak"/>); -1: silent.</summary>
    public sealed class CreationVoices
    {
        /// <summary>A member card taken: with nobody made yet, with one made; leaving with both made.</summary>
        public int FirstMember = -1, NextMember = -1, Leave = -1;
        /// <summary>The first of the lines for the sexes and for the portraits of each sex, and of those for the races and the first classes, counted by their numbers.</summary>
        public int Sex = -1, Portrait = -1, Race = -1, Class = -1;
        /// <summary>The second and third class; the alignments by their numbers.</summary>
        public int SecondClass = -1, ThirdClass = -1;
        public int[] Alignments = Array.Empty<int>();
        /// <summary>The lines before the cards of a screen are dealt.</summary>
        public int AskRace = -1, AskClass = -1, AskAlignment = -1, AskPortrait = -1;

        /// <summary>The line at <paramref name="index"/> of those from <paramref name="first"/>; silent without them.</summary>
        public static int Of(int? first, int index) => first is int line && line >= 0 ? line + index : -1;
    }

    /// <summary>One card's pictures: the one it shows and the one it is to show next (struct card_slot); -1 none.</summary>
    public struct CardSlot
    {
        public int Old, Next;
    }

    /// <summary>
    /// The screens' part of struct chargen_state, beside the rules' <see cref="CreationState"/>: the screen (step), the
    /// cards, the grabbed card pictures, the colour tables, the message, the title sprite, and whether Escape left the
    /// creation. Its members draw on the draw page of the original's two video pages (<see cref="ScreenLayers.Pages"/>).
    /// </summary>
    public sealed partial class CreationScreen
    {
        public readonly GameState G;
        public readonly CreationLayout L;
        public readonly CreationState S;
        public CreationTables T => S.Tables;

        /// <summary>The screen shown (g_chargen_step): 0 member, 1 sex, 2 race, 3 class, 4 alignment, 5 portrait, 6 review; 7 starts over.</summary>
        public int Step;
        /// <summary>Per card the picture shown and the one to show; entries 9 and 10 are the two captions' text numbers (g_card_state).</summary>
        public readonly CardSlot[] Cards = new CardSlot[12];
        /// <summary>The grabbed card pictures: the stats of the roll before, the stats or the name, the two member cards (g_card_sprites, CARD_SPRITE_*).</summary>
        public readonly Picture[] CardSprites = new Picture[4];
        public const int SpriteOldStats = 0, SpriteStats = 1, SpriteMember = 2;
        /// <summary>
        /// The five fade tables, the palette lightened by 0 to 4 quarters (g_fade_tables and, B800, the fifth behind it,
        /// g_card_edge_colour), and the five grey tables (g_grey_tables); 256 entries each.
        /// </summary>
        public readonly byte[][] Fade = NewTables(), Grey = NewTables();
        /// <summary>The stat panel's text colour map, the identity but for the line selected (g_text_colour_map).</summary>
        public readonly byte[] TextColourMap = new byte[256];
        /// <summary>The message bar's text (g_chargen_msg).</summary>
        public string Message = "";
        /// <summary>The title picture the title animation grabbed (g_title_sprite).</summary>
        public Picture TitleSprite;
        /// <summary>
        /// Escape was pressed at a wait: the creation is left (the Esc hook's chargen_finish_and_exit(10)). Every sequence
        /// of the creation ends at once after a call that waits, when this is set.
        /// </summary>
        public bool Left;

        public CreationScreen(GameState g, CreationLayout l, CreationState s)
        {
            G = g; L = l; S = s;
            for (int k = 0; k < Cards.Length; k++) Cards[k] = new CardSlot { Old = -1, Next = -1 };
        }

        static byte[][] NewTables()
        {
            var t = new byte[5][];
            for (int k = 0; k < t.Length; k++) t[k] = new byte[256];
            return t;
        }

        /// <summary>A card's row and column (g_card_pos[card].x, .y).</summary>
        public int CardRow(int card) => T.CardRow[card];
        public int CardCol(int card) => T.CardColumn[card];
        /// <summary>A card's rows (CARD_WIDTH) and columns (CARD_HEIGHT).</summary>
        public int CardRows => T.CardRows;
        public int CardCols => T.CardColumns;

        /// <summary>Whether a card's picture number is a portrait (IS_FACE_SPRITE): an entry of the portraits' RES file from the portrait base on.</summary>
        public bool IsFace(int picture) => G.Art != null && G.Art.PortraitBase >= 0 && picture >= G.Art.PortraitBase && picture < G.Art.PortraitBase + L.FaceCount;

        // ---- the two video pages (cursor.c; the cursor itself is the presentation's) ----

        /// <summary>The pages; the page shown stands in the whole-screen layer.</summary>
        public ScreenPages Pages => G.Screen.Pages;
        /// <summary>The page drawn on (g_draw_page); gfx_set_draw_page(g_draw_page) is implied by every drawing member.</summary>
        public int DrawPage { get => Pages.DrawPage; set => Pages.DrawPage = value; }
        /// <summary>The canvas of the draw page.</summary>
        public IndexedCanvas Draw => Pages.Draw;

        /// <summary>
        /// Shows the draw page and draws on the other from now on (cursor_flip_page(g_draw_page); g_draw_page ^= 1): one
        /// picture of an animation, standing <see cref="CreationLayout.FrameTicks"/>. Use as <c>yield return c.Flip();</c>.
        /// The original's flip runs the quit check first (<see cref="PollEscape"/>), so Escape leaves the creation in the
        /// middle of an animation too: a loop that flips ends when <see cref="Left"/> is set after the flip.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "cursor_flip_page")]
        [NotOriginal(NotOriginalKind.Addition, "each page shown stands the cards' pace (CreationLayout.FrameTicks, the game's value unless a start option sets another): the original showed its pages as fast as it drew them")]
        public Request Flip()
        {
            PollEscape();
            Pages.Show(DrawPage);
            DrawPage ^= 1;
            return Request.Frame(L.FrameTicks);
        }

        /// <summary>Shows the draw page, copies it to the other and draws on the other (cursor_flip_page_copy; g_draw_page ^= 1), standing the cards' pace.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "cursor_flip_page_copy")]
        [NotOriginal(NotOriginalKind.Addition, "the page shown stands the cards' pace, as Flip")]
        public Request FlipCopy()
        {
            PollEscape();
            Pages.ShowWithItem(DrawPage);
            DrawPage ^= 1;
            return Request.Frame(L.FrameTicks);
        }

        /// <summary>
        /// Shows the draw page and copies a part of it to the other (cursor_flip_page_copy_rect; g_draw_page ^= 1), standing
        /// the cards' pace.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "cursor_flip_page_copy_rect")]
        [NotOriginal(NotOriginalKind.Addition, "the page shown stands the cards' pace, as Flip")]
        public Request FlipCopyRect(int row, int col, int rows, int cols)
        {
            PollEscape();
            Pages.Show(DrawPage);
            Pages.CopyRegion(DrawPage, row, col, rows, cols);
            DrawPage ^= 1;
            return Request.Frame(L.FrameTicks);
        }

        /// <summary>Copies a part of the draw page to the other page, which shows it when it is the one shown (cursor_copy_rect(g_draw_page, …), gfx_rect_copy onto the other page).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "cursor_copy_rect")]
        public void CopyRect(int row, int col, int rows, int cols) => Pages.CopyRegion(DrawPage, row, col, rows, cols);

        /// <summary>Copies the page shown to the other (cursor_sync_pages).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "cursor_sync_pages")]
        public void SyncPages() => Pages.ShowBack();

        /// <summary>Shows page <paramref name="page"/> without the cursor's part (gfx_set_show_page); no frame of its own.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "gfx_set_show_page")]
        public void ShowPage(int page) => Pages.Show(page);

        /// <summary>Copies the draw page onto page <paramref name="to"/> (gfx_page_duplicate).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/prims.c", "gfx_page_duplicate")]
        public void DuplicatePage(int to)
        {
            if (to == DrawPage) return;
            Pages.Page[to].CopyFrom(Draw);
            if (to == Pages.ShowPage) Pages.Show(to);
        }

        // ---- drawing on the draw page ----

        /// <summary>
        /// Picture <paramref name="entry"/> of the creation's RES file, or of the portraits' when <paramref name="entry"/>
        /// is a portrait (res_get(entry, 7) or res_get(entry, 1)); a large picture (one sprite per row) is the whole
        /// picture. Empty without the game's files.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/resfile.c", "res_get")]
        public Picture Res(int entry) => G.Art == null ? default : G.Art.Sprite(IsFace(entry) ? L.FaceGroup : L.Group, entry, 0);

        /// <summary>
        /// Draws picture <paramref name="entry"/> (<see cref="Res"/>) with its top left corner at (<paramref name="row"/>,
        /// <paramref name="col"/>), its colours through <paramref name="remap"/> (256 entries) when given, mirrored left to
        /// right when <paramref name="mirror"/>, cut at the screen's edges (gfx_draw_res, gfx_draw_res_remap,
        /// gfx_draw_resource_picture, gfx_draw_res_clip with gfx_image_mirror around it).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "gfx_draw_res")]
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "gfx_draw_res_remap")]
        public void DrawRes(int row, int col, int entry, byte[] remap = null, bool mirror = false) => DrawImage(row, col, Res(entry), remap, mirror);

        /// <summary>Draws <paramref name="p"/> with its top left corner at (<paramref name="row"/>, <paramref name="col"/>), through <paramref name="remap"/> when given (gfx_draw_image, gfx_draw_image_remap, gfx_draw_image_clipped).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "gfx_draw_image")]
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "gfx_draw_image_remap")]
        public void DrawImage(int row, int col, Picture p, byte[] remap = null, bool mirror = false)
        {
            if (p.IsEmpty) return;
            Draw.Draw(p, col, row, mirror, remap: remap);
        }

        /// <summary>Fills <paramref name="rows"/> × <paramref name="cols"/> pixels at (<paramref name="row"/>, <paramref name="col"/>) with <paramref name="colour"/> (gfx_rect_fill).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/prims.c", "gfx_rect_fill")]
        public void RectFill(int row, int col, int rows, int cols, byte colour) => Draw.Rect(col, row, cols, rows, colour);

        /// <summary>
        /// The <paramref name="rows"/> × <paramref name="cols"/> pixels of the draw page at (<paramref name="row"/>,
        /// <paramref name="col"/>) as a picture without a see-through colour (gfx_grab_sprite(…, 0xff)); pixels nothing was
        /// drawn on stay see-through.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/grab.c", "gfx_grab_sprite")]
        [NotOriginal(NotOriginalKind.Addition, "pixels nothing was drawn on stay see-through; the original copied the page's bytes")]
        public Picture Grab(int row, int col, int rows, int cols)
        {
            var block = new short[rows * cols];
            var canvas = Draw;
            for (int r = 0; r < rows; r++)
                for (int k = 0; k < cols; k++)
                {
                    int y = row + r, x = col + k;
                    block[r * cols + k] = y < 0 || y >= canvas.Height || x < 0 || x >= canvas.Width ? IndexedCanvas.Clear : canvas.Px[y * canvas.Width + x];
                }
            return ScreenLayers.BlockPicture(block, cols, rows);
        }

        // ---- texts ----

        /// <summary>String <paramref name="number"/> of the game's strings (chargen_text_load from T; the message number <see cref="CreationLayout.MessageClickAccept"/> is the program's own string); empty without the game's files.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_text_load")]
        public string Text(int number)
        {
            if (number == L.MessageClickAccept) return G.Phrase(L.ClickAccept);
            return G.Art?.Text(number) ?? "";
        }

        GameFont Font(int font) => G.Art?.Font(font);

        /// <summary>The width of <paramref name="s"/> in font <paramref name="font"/> (text_width); 0 without the game's files.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_width")]
        public int TextWidth(string s, int font) => Font(font)?.Measure(s) ?? 0;

        /// <summary>The width of character <paramref name="c"/> in font <paramref name="font"/> (text_char_width).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_char_width")]
        public int CharWidth(char c, int font) => Font(font)?.Advance(c) ?? 0;

        /// <summary>Writes <paramref name="s"/> at row <paramref name="row"/>, centred over the <paramref name="span"/> columns from <paramref name="left"/> (text_draw_centred), through the colour map <paramref name="colour"/> when given.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_draw_centred")]
        public void TextCentred(int row, int left, int span, string s, int font, byte[] colour = null)
        {
            var f = Font(font);
            if (f == null || s == null) return;
            Draw.Text(f, s, left + ((span - f.Measure(s)) >> 1), row, colour);
        }

        /// <summary>Writes <paramref name="s"/> at row <paramref name="row"/> ending at column <paramref name="rightCol"/> (text_draw_right).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_draw_right")]
        public void TextRight(int row, int rightCol, string s, int font, byte[] colour = null)
        {
            var f = Font(font);
            if (f == null || s == null) return;
            Draw.Text(f, s, rightCol - f.Measure(s), row, colour);
        }

        /// <summary>Writes <paramref name="s"/> from (<paramref name="row"/>, <paramref name="col"/>) and returns the column after it (text_draw_at, text_get_col).</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_draw_at")]
        public int TextAt(int row, int col, string s, int font, byte[] colour = null)
        {
            var f = Font(font);
            if (f == null || s == null) return col;
            return Draw.Text(f, s, col, row, colour);
        }

        // ---- the spoken lines ----

        /// <summary>
        /// Line <paramref name="line"/> is spoken and everything waits for its end. A key or a new press of a button ends it
        /// early, and neither is taken by it, so the press already counts for the screen; the press that chose the card has to
        /// be let go first.
        /// </summary>
        [PortedFrom("prophet-code1", "0x000103fc")]
        [NotOriginal(NotOriginalKind.Addition, "asked once a tick; the original asked without pause")]
        public IEnumerable<Request> Speak(int line)
        {
            if (line < 0) yield break;
            SoundQueue.PlayVoice(G, line);
            while (SoundQueue.IsPlaying(G) && PollButtons() != 0 && !Left) yield return Request.Frame(1);
            while (SoundQueue.IsPlaying(G) && PollButtons() == 0 && Keyboard.Peek(G) == 0 && !Left) yield return Request.Frame(1);
            SoundQueue.Stop(G);
        }

        // ---- Escape ----

        /// <summary>
        /// The quit check at a wait of the creation (sys_poll_quit with the creation's Esc hook): Escape pressed since the
        /// last check (<see cref="InputState.EscapePressed"/>, set at the press as CODE.1's keyboard sets its Esc bit, so a
        /// tap during an animation counts too) is taken and leaves the creation (<see cref="Left"/>); the key, when it is
        /// still the current one, is taken with it, so it does not reach the title. Call it where the original polls the
        /// mouse, waits or reads a key.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/core/sys.c", "sys_poll_quit")]
        [PortedFrom("revenloft-re", "src/game/chargen/esc_hook.c", "chargen_register_esc")]
        [NotOriginal(NotOriginalKind.Addition, "the creation runs in the game's program, whose keyboard handler is CODE.2's: CODE.1's Esc bit is a flag of its own beside it (InputState.EscapePressed), read and cleared here, and the key still current is taken with it")]
        public bool PollEscape()
        {
            if (Left) return true;
            if (G.Input.EscapePressed)
            {
                G.Input.EscapePressed = false;
                if (Keyboard.Peek(G) == EscapeKey) Keyboard.Take(G);
                Left = true;
            }
            return Left;
        }

        /// <summary>The key code of Escape.</summary>
        public const int EscapeKey = 0x1b;
    }
}
