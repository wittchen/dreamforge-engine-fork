// SPDX-License-Identifier: GPL-3.0-only
// The spell book screens (revenloft-re src/game/spells/book.c, src/game/ui/menu.c): the priests' prayer screen and the
// mages' memorisation screen, each a whole screen of its own that the game menu opens (GameMenu). Per caster the screen
// shows the member buttons, then for each of six spell levels its slots and every known spell with its memorised count
// and [-] [+]; a click there changes the count within the level's slots. The screen stands dimmed in its own palette
// (GameState.ScreenPalette); with no button held, the pointer at the right or the bottom edge shows the bare picture
// bright. The palette, its fades and the pointer's colours are the presentation's: it reads them from the state.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>A column of a level's list: the spell's index in the level and its memorised count, -1 / -1 for none (struct LSP).</summary>
    public struct SpellBookColumn
    {
        public sbyte Id, Count;
    }

    /// <summary>What the spell book screens keep while they run.</summary>
    public sealed class SpellBookState
    {
        /// <summary>Per spell level the columns of its list (g_spellbook_rows), allocated while a list runs, null otherwise.</summary>
        public readonly SpellBookColumn[][] Rows = new SpellBookColumn[SpellBookScreen.Levels][];
        /// <summary>The bright palette is shown (g_spellbook_palette_bright).</summary>
        public bool Bright;
        /// <summary>The screens' colour map (g_ui_colour_map): the text colours while a list stands.</summary>
        public readonly byte[] ColourMap = Identity();
        /// <summary>The text goes through <see cref="ColourMap"/> (text_set_colour(g_ui_colour_map)); false: unchanged (text_set_colour(0)).</summary>
        public bool TextColoured;

        static byte[] Identity()
        {
            var map = new byte[256];
            for (int k = 0; k < 256; k++) map[k] = (byte)k;
            return map;
        }
    }

    /// <summary>The spell book screens' pictures, palettes, list places and texts (book.c, menu_data.c); the game brings them (SpellTables.Book).</summary>
    public sealed class SpellBookLayout
    {
        /// <summary>
        /// RES0 entries past the HUD base: the priest's and the mage's screen (its upper half, the lower one the next entry),
        /// the priest's member buttons (the mage's the next entry; picture 0 up, 1 chosen).
        /// </summary>
        public int PriestPicture, MagePicture, Buttons;
        /// <summary>The mage's member buttons where they are not the entry after the priest's (P: one set for both books); -1: they are.</summary>
        public int MageButtons = -1;
        /// <summary>The row of the chosen member's name; the others' is 2.</summary>
        public int TabRow = 1;
        /// <summary>The column a name too wide for its button begins at, at the earliest (P: 0); without one it runs off the screen.</summary>
        public int TabNameFrom = int.MinValue;
        /// <summary>The picture stands dimmed behind the list and is shown bright at the screen's edge; false (P): it always has its own colours.</summary>
        public bool Dimmed = true;
        /// <summary>The COLORS entries of the priest's and the mage's screen.</summary>
        public int PriestPalette, MagePalette;
        /// <summary>The six levels' lists: the top row and the left column of each (g_spellbook_list_pos).</summary>
        public int[] ListRows = new int[SpellBookScreen.Levels], ListCols = new int[SpellBookScreen.Levels];
        /// <summary>The last button's word; the level's title and its slots ({0} the level from 1, the slots).</summary>
        public string Done = "", LevelFormat = "{0}", MaxFormat = "{0}";
        /// <summary>The font of every text.</summary>
        public int Font;
        /// <summary>The row under a list's top at which its clicks end.</summary>
        public int ClickEnd = 0xa5;
        /// <summary>The colours of the texts on the screen, each with the bright one the dimmed palette keeps for it.</summary>
        public (int From, int To)[] TextColours = { (0x1b, 0xf1), (0, 0xf0) };
        /// <summary>
        /// The colours once the screen stands: the pointer's pictures were remapped through them, and a changed line is
        /// written again in them. A game without such pictures keeps <see cref="TextColours"/>.
        /// </summary>
        public (int From, int To)[] PointerColours =
        {
            (8, 0xf0), (0x1b, 0xf1), (0x16, 0xf2), (0x1a, 0xf3), (0x12, 0xf4), (9, 0xf5), (0x10, 0xf6), (0xb, 0xf7), (0xa, 0xf8), (0x5c, 0xf9),
            (0x58, 0xfa), (0x55, 0xfb), (0x53, 0xfc), (0x57, 0xfd), (0x54, 0xfe), (0x56, 0xff), (0x59, 0xed), (0xd, 0xee), (0xc, 0xef),
        };
    }

    public static class SpellBookScreen
    {
        /// <summary>The spell levels a screen lists.</summary>
        public const int Levels = 6;
        /// <summary>The button that leaves the screen ("done"); the members' buttons are 0 to 3.</summary>
        public const int DoneButton = 4;
        /// <summary>
        /// The ticks a palette fade stands: the original fades in eight palette loads, each with four waits for the
        /// screen's retrace at 70 Hz, about 0.46 s (pal_fade_out, pal_fade_in, pf_video_set_palette).
        /// </summary>
        public const int FadeTicks = 8;
        /// <summary>The whole-screen layer's palette when no screen brings its own (<see cref="GameState.ScreenPalette"/>): the level's palette set.</summary>
        public const int NoPalette = -1;
        /// <summary>The palette entries the dimmed screen darkens (0 to this - 1) and how much stays: 6/8 towards black (pal_blend_toward(g_palette, 0, 0xec, 6, 3, black)).</summary>
        public const int DimmedEntries = 0xec, DimMul = 6, DimShift = 3;
        /// <summary>The pointer at this row or this column shows the bright picture (the bottom and the right edge).</summary>
        public const int EdgeRow = 0x18f, EdgeCol = 0x13f;

        // The buttons: row, first column, the columns from one to the next, the text's width; the clicks reach them above
        // this row. The lists: the title's and the slots' row, their width; the first spell column below the list's top,
        // the rows per spell, and the spell's [-] [+], count and name (with its width) from the list's column; the clicks'
        // last row below the top (exclusive), the minus' and the plus' columns. The lower half's first row.
        const int ButtonRow = 0, ButtonCol = 5, ButtonStep = 0x42, ButtonTextWidth = 0x30, ButtonClickRows = 0xf;
        /// <summary>The columns a spell's name has in the list; a longer one is cut off (or short: <see cref="ScreenArt.Text(int, GameFont, int)"/>).</summary>
        public const int NameWidth = 0x44;
        const int TitleRow = 2, SlotsRow = 0xe, TitleWidth = 0x64, FirstSpell = 0x2d, SpellRows = 0xc,
                  SignsCol = 2, CountCol = 0x19, NameCol = 0x20, ClickEnd = 0xa5,
                  MinusFirst = 2, MinusLast = 9, PlusFirst = 0xd, PlusLast = 0x15, LowerHalf = 0xc8;
        const string Signs = "[-] [+]";

        // ---- the screens

        /// <summary>
        /// The priest screen: the list of the first member who casts priest spells, then of whichever member's button is
        /// clicked next, until "done"; the slots are the paladin's row of his class level for a paladin, the cleric's
        /// otherwise, with the wisdom's bonus (<see cref="SpellBooks.SlotsForLevel"/>); the book is the member's priest book.
        /// <paramref name="shown"/> gets 1 when the screen was shown, 0 when no member casts priest spells.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_screen_priest")]
        [NotOriginal(NotOriginalKind.Addition, "the screen opens the whole-screen layer (ScreenLayers.Pages) over the play screen and closes it at the end; the page over the play screen (the menu's strip) closes when the list is shown (DrawList); " +
                                               "the original drew on its pages and left the book under the black palette until the view was redrawn")]
        [NotOriginal(NotOriginalKind.Addition, "without the game's book layout (SpellTables.Book) no screen is shown")]
        public static IEnumerable<Request> ScreenPriest(GameState g, Out<int> shown) => Screen(g, SpellBooks.Priest, shown);

        /// <summary>
        /// The mage screen, as <see cref="ScreenPriest"/> for the mages (the mage slot table, the intelligence's limit, the
        /// member's mage book); a member wearing the game's ring of spell slots gets the level 3 slots doubled
        /// (<c>g.SpellSlots[2] &lt;&lt;= 1</c>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_screen_mage")]
        [NotOriginal(NotOriginalKind.Addition, "the screen opens the whole-screen layer (ScreenLayers.Pages) over the play screen and closes it at the end; the page over the play screen (the menu's strip) closes when the list is shown (DrawList); " +
                                               "the original drew on its pages and left the book under the black palette until the view was redrawn")]
        [NotOriginal(NotOriginalKind.Addition, "without the game's ring of spell slots (ItemTables.SpellSlotRing -1) no slots are doubled; the empty ring slots would match it")]
        public static IEnumerable<Request> ScreenMage(GameState g, Out<int> shown) => Screen(g, SpellBooks.Mage, shown);

        // The loop both screens share (they differ in the slot tables, the ring and the book).
        static IEnumerable<Request> Screen(GameState g, int kind, Out<int> shown)
        {
            shown.Value = 0;
            var l = g.Spells.Book;
            if (l == null) yield break;
            var t = g.Spells;
            int member, classRow = -1;
            for (member = 0; member < GameState.PartySize; member++)
            {
                classRow = SpellBooks.CasterSlot(g, kind, member);
                if (classRow >= 0) break;
            }
            if (classRow < 0) yield break;
            g.Screen.Pages.Open();
            int hud = g.Art?.HudBase ?? 0;
            while (member != DoneButton)
            {
                shown.Value = 1;
                var m = g.Party[member];
                classRow = m.Levels[SpellBooks.CasterSlot(g, kind, member)] - 1;
                var next = new Out<int>();
                if (kind == SpellBooks.Priest)
                {
                    SpellBooks.SlotsForLevel(g, SpellBooks.Priest, member, classRow, m.ClassIds[0] == ItemRules.ClassPaladin ? t.PaladinSlots : t.ClericSlots);
                    yield return Request.Call(Menu(g, kind, member, hud + l.PriestPicture, l.PriestPalette, m.PriestSpells, g.SpellSlots, t.NameBase + t.PriestBase, next));
                }
                else
                {
                    SpellBooks.SlotsForLevel(g, SpellBooks.Mage, member, classRow, t.MageSlots);
                    if (g.Items.SpellSlotRing != -1 && GameClock.WearsRing(m, g.Items.SpellSlotRing)) g.SpellSlots[2] <<= 1;
                    yield return Request.Call(Menu(g, kind, member, hud + l.MagePicture, l.MagePalette, m.MageSpells, g.SpellSlots, t.NameBase, next));
                }
                member = next.Value;
            }
            g.Screen.Pages.Close();
        }

        /// <summary>
        /// The list of <paramref name="kind"/>'s casters with member <paramref name="selected"/>'s book
        /// <paramref name="cells"/> (<see cref="DrawList"/>) until another caster's button or "done" is clicked;
        /// <paramref name="clicked"/> gets that button. A click elsewhere goes to the counts (<see cref="AdjustCount"/>),
        /// then the buttons are polled until they are let go. With no button held the pointer at the bottom or the right
        /// edge shows the bright picture (<see cref="PalettePeek"/>), elsewhere the dimmed list (<see cref="PaletteDim"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_menu")]
        [NotOriginal(NotOriginalKind.Addition, "the original polls without pause; each pass that finds no button held, and each poll while one is held, waits a tick")]
        public static IEnumerable<Request> Menu(GameState g, int kind, int selected, int picture, int palette, byte[] cells, byte[] points, int nameBase, Out<int> clicked)
        {
            var b = g.SpellBook;
            int perLevel = cells.Length / SpellTables.Levels;
            for (int k = 0; k < Levels; k++) b.Rows[k] = new SpellBookColumn[perLevel];
            yield return Request.Call(DrawList(g, kind, selected, picture, palette, cells, points, nameBase));
            int button = 0;
            for (;;)
            {
                if (Mouse.PollButtons(g) == 0)
                {
                    if (Keyboard.Back(g))
                    {
                        PaletteDim(g, palette);
                        button = DoneButton;
                        break;
                    }
                    if ((g.Spells.Book?.Dimmed ?? true) && (g.Input.PointerRow == EdgeRow || g.Input.PointerCol == EdgeCol)) PalettePeek(g, picture, palette);
                    else PaletteDim(g, palette);
                    yield return Request.Frame(1);
                    continue;
                }
                PaletteDim(g, palette);
                if (g.Input.PointerRow < ButtonClickRows)
                {
                    int buttonCol = g.Input.PointerCol - ButtonCol;
                    button = buttonCol / ButtonStep;            // C's division: towards 0
                    int within = buttonCol % ButtonStep;
                    if (within >= 0 && within < ButtonTextWidth && button != selected)
                    {
                        if (button == DoneButton) break;
                        if (SpellBooks.CasterSlot(g, kind, button) >= 0) break;
                    }
                }
                AdjustCount(g, kind, g.Input.PointerRow, g.Input.PointerCol, picture, cells, points, nameBase);
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            }
            yield return Request.Call(LeavePalette(g));
            for (int k = 0; k < Levels; k++) b.Rows[k] = null;
            clicked.Value = button;
        }

        // ---- drawing

        /// <summary>
        /// Draws the list of <paramref name="kind"/>'s casters (0 priest, 1 mage) on the hidden page: the background
        /// picture <paramref name="picture"/> (and the next entry under it), the buttons of the casters and "done"
        /// (<paramref name="selected"/> chosen), then per spell level its title, its slots from
        /// <paramref name="points"/> and every known spell of <paramref name="cells"/> with [-] [+], its memorised count
        /// and its name (string <paramref name="nameBase"/> + its cell); the shown columns go into the state's rows. Then
        /// the screen fades out, the page is shown in palette <paramref name="palette"/> dimmed, and the screen fades in.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_draw_list")]
        [PortedFrom("prophet-code2", "0x00016360, 0x00016a8c")]
        [NotOriginal(NotOriginalKind.Addition, "the palette's fades are the presentation's (GameState.PaletteFadesOut, PaletteFadesIn); each waits FadeTicks, as long as the original's fade took; " +
                                               "the whole-screen layer lies over the play screen until the list is shown (so the play screen and the page over it, the menu's strip, fade out), then instead of it, the page closed")]
        [NotOriginal(NotOriginalKind.Placeholder, "the pointer's pictures remapped to the colours the dimming leaves (gfx_image_remap of the cursor shapes) are the presentation's; the colour map is kept for the texts drawn later")]
        public static IEnumerable<Request> DrawList(GameState g, int kind, int selected, int picture, int palette, byte[] cells, byte[] points, int nameBase)
        {
            var b = g.SpellBook;
            var l = g.Spells.Book;
            var t = g.Spells;
            var art = g.Art;
            var font = l != null ? art?.Font(l.Font) : null;
            var pages = g.Screen.Pages;
            var page = pages.Draw;
            int perLevel = cells.Length / SpellTables.Levels;
            SetIdentity(b.ColourMap);
            foreach (var (from, to) in l?.TextColours ?? Array.Empty<(int, int)>()) b.ColourMap[from] = (byte)to;
            b.TextColoured = true;
            DrawPicture(page, art, picture, 0);
            DrawPicture(page, art, picture + 1, LowerHalf);
            for (int k = 0; k <= DoneButton; k++)
            {
                if (k == DoneButton || SpellBooks.CasterSlot(g, kind, k) >= 0)
                {
                    if (art != null && art.HudBase >= 0 && l != null)
                        page.Draw(art.Sprite(0, art.HudBase + (kind == SpellBooks.Mage && l.MageButtons != -1 ? l.MageButtons : l.Buttons + kind), k == selected ? 1 : 0), k * ButtonStep + ButtonCol, ButtonRow);
                    string word = k == DoneButton ? g.Phrase(l?.Done) : g.Party[k].Name;
                    Centred(page, font, b, k != selected ? 2 : l?.TabRow ?? 1, k * ButtonStep + ButtonCol + 1, ButtonTextWidth, word, l?.TabNameFrom ?? int.MinValue);
                }
            }
            for (int level = 0; level < Levels; level++)
            {
                var row = b.Rows[level];
                for (int k = 0; k < row.Length; k++) row[k] = new SpellBookColumn { Id = -1, Count = -1 };
                int listRow = l?.ListRows[level] ?? 0, listCol = l?.ListCols[level] ?? 0;
                Centred(page, font, b, listRow + TitleRow, listCol, TitleWidth, string.Format(g.Phrase(l?.LevelFormat ?? "{0}"), level + 1));
                Centred(page, font, b, listRow + SlotsRow, listCol, TitleWidth, string.Format(g.Phrase(l?.MaxFormat ?? "{0}"), points[level]));
                listRow += FirstSpell;
                int column = 0;
                int spells = (kind == SpellBooks.Mage ? t.MageSpellsPerLevel : t.PriestSpellsPerLevel)[level];
                for (int spell = 0; spell < spells; spell++)
                {
                    int memorised = SpellBooks.Memorised(cells[level * perLevel + spell]);
                    if (memorised == SpellBooks.NotKnown) continue;
                    int at = listRow + column * SpellRows;
                    TextAt(page, font, b, at, listCol + SignsCol, Signs);
                    TextAt(page, font, b, at, listCol + CountCol, memorised.ToString());
                    Clipped(page, font, b, at, listCol + NameCol, art?.Text(nameBase + level * perLevel + spell, font, NameWidth) ?? "", NameWidth);
                    row[column] = new SpellBookColumn { Id = (sbyte)spell, Count = (sbyte)memorised };
                    column++;
                }
            }
            g.PaletteFadesOut++;
            yield return Request.Frame(FadeTicks);              // pal_fade_out
            g.ScreenPalette = palette;                          // pal_load, pal_blend_toward
            g.ScreenPaletteDimmed = l?.Dimmed ?? true;
            SetIdentity(b.ColourMap);                           // the map the pointer's pictures were remapped through
            foreach (var (from, to) in l?.PointerColours ?? Array.Empty<(int, int)>()) b.ColourMap[from] = (byte)to;
            g.Screen.ClosePage();                               // the page over the play screen (the menu's strip) faded out with it and would lie over the list
            pages.ShowWithItem(pages.DrawPage);
            pages.DrawPage ^= 1;
            g.Screen.FullOverPlay = false;                      // the screen covers the play screen, which faded out under the open layer
            g.PaletteFadesIn++;
            yield return Request.Frame(FadeTicks);              // pal_fade_in
        }

        /// <summary>
        /// Leaves a list: the screen fades out (and stays black until the next fade-in), the colour map is the identity
        /// again and the text goes on uncoloured.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_leave_palette")]
        [NotOriginal(NotOriginalKind.Addition, "the fade is the presentation's (GameState.PaletteFadesOut), waiting FadeTicks; the cleared palette is the black the fade leaves")]
        [NotOriginal(NotOriginalKind.Placeholder, "the pointer's pictures mapped back to the game's colours are the presentation's")]
        public static IEnumerable<Request> LeavePalette(GameState g)
        {
            g.PaletteFadesOut++;
            yield return Request.Frame(FadeTicks);
            SetIdentity(g.SpellBook.ColourMap);
            g.SpellBook.TextColoured = false;
        }

        /// <summary>
        /// Once while the pointer is at the edge: the bright palette <paramref name="palette"/>, the bare background picture
        /// <paramref name="picture"/> drawn on the hidden page and shown.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "spellbook_palette_peek")]
        [NotOriginal(NotOriginalKind.Addition, "the palette loaded and set is the presentation's (GameState.ScreenPalette, ScreenPaletteDimmed)")]
        public static void PalettePeek(GameState g, int picture, int palette)
        {
            var b = g.SpellBook;
            if (b.Bright) return;
            b.Bright = true;
            var pages = g.Screen.Pages;
            DrawPicture(pages.Draw, g.Art, picture, 0);
            DrawPicture(pages.Draw, g.Art, picture + 1, LowerHalf);
            pages.Show(pages.DrawPage);
            pages.DrawPage ^= 1;
            g.ScreenPalette = palette;
            g.ScreenPaletteDimmed = false;
        }

        /// <summary>The counterpart of <see cref="PalettePeek"/>: when the bright palette shows, palette <paramref name="palette"/> dimmed and the page with the list shown.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "spellbook_palette_dim")]
        [NotOriginal(NotOriginalKind.Addition, "the palette loaded, dimmed and set is the presentation's (GameState.ScreenPalette, ScreenPaletteDimmed)")]
        public static void PaletteDim(GameState g, int palette)
        {
            var b = g.SpellBook;
            if (!b.Bright) return;
            b.Bright = false;
            g.ScreenPalette = palette;
            g.ScreenPaletteDimmed = true;
            var pages = g.Screen.Pages;
            pages.ShowWithItem(pages.DrawPage);
            pages.DrawPage ^= 1;
        }

        /// <summary>
        /// A click at row <paramref name="row"/>, column <paramref name="col"/> on the list: on the [-] or the [+] of a shown
        /// spell its memorised count goes down or up by one, never below 0 and with the level's counts within its slots
        /// <paramref name="points"/>; the spell's strip is drawn again over the background <paramref name="picture"/> (its
        /// upper or lower half), copied onto the shown page, and the count goes into the book <paramref name="cells"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/book.c", "spellbook_adjust_count")]
        public static void AdjustCount(GameState g, int kind, int row, int col, int picture, byte[] cells, byte[] points, int nameBase)
        {
            var b = g.SpellBook;
            var l = g.Spells.Book;
            if (l == null) return;
            var t = g.Spells;
            int perLevel = cells.Length / SpellTables.Levels;
            for (int level = 0; level < Levels; level++)
            {
                int top = l.ListRows[level], left = l.ListCols[level];
                if (row <= top + FirstSpell || row >= top + (g.Spells.Book?.ClickEnd ?? ClickEnd)) continue;
                int delta = 0;
                if (col >= left + MinusFirst && col <= left + MinusLast) delta = -1;
                if (col >= left + PlusFirst && col <= left + PlusLast) delta = 1;
                if (delta == 0) continue;
                int visible = (row - (top + FirstSpell)) / SpellRows;
                var columns = b.Rows[level];
                if (columns[visible].Id == -1) continue;
                int used = 0;
                int spells = (kind == SpellBooks.Mage ? t.MageSpellsPerLevel : t.PriestSpellsPerLevel)[level];
                for (int k = 0; k < spells; k++)
                    if (columns[k].Id != -1) used += columns[k].Count;
                if (used + delta > points[level]) continue;
                if (delta == -1 && columns[visible].Count == 0) return;
                columns[visible].Count = (sbyte)(columns[visible].Count + delta);
                int stripRow = top + FirstSpell + visible * SpellRows, stripCol = left;
                var pages = g.Screen.Pages;
                var page = pages.Draw;
                var art = g.Art;
                // gfx_set_clip(strip_row, strip_col + 1, strip_row + 0xc, strip_col + 0x62): whole groups of four columns;
                // the picture's twelve rows from the strip's
                int clipLeft = (stripCol + 1) & ~3, clipRight = (stripCol + 0x62) / 4 * 4 + 3;
                var clip = new ScreenBox(clipLeft, stripRow, clipRight - clipLeft + 1, SpellRows);
                if (level < 3) DrawPicture(page, art, picture, 0, clip);
                else DrawPicture(page, art, picture + 1, LowerHalf, clip);
                var font = art?.Font(l.Font);
                TextAt(page, font, b, stripRow, stripCol + SignsCol, Signs);
                TextAt(page, font, b, stripRow, stripCol + CountCol, columns[visible].Count.ToString());
                Clipped(page, font, b, stripRow, stripCol + NameCol, art?.Text(nameBase + level * perLevel + columns[visible].Id, font, NameWidth) ?? "", NameWidth);
                SpellBooks.SetMemorised(cells, level * perLevel + columns[visible].Id, columns[visible].Count);
                pages.CopyRegion(pages.DrawPage, stripRow, stripCol, SpellRows, TitleWidth);
                return;
            }
        }

        // ---- helpers

        static void SetIdentity(byte[] map)
        {
            for (int k = 0; k < 256; k++) map[k] = (byte)k;
        }

        // The text colour as the texts are drawn now: a copy of the map, so a later change of the map leaves the drawn
        // calls as they were (the presentation replays them).
        static byte[] Colour(SpellBookState b) => b.TextColoured ? (byte[])b.ColourMap.Clone() : null;

        // All strips of RES0 entry `entry`, one under the other, from row `row` (gfx_draw_resource_picture,
        // gfx_draw_picture_part_clip); inside `clip` when it is given.
        static void DrawPicture(IndexedCanvas page, ScreenArt art, int entry, int row, ScreenBox clip = default)
        {
            var sheet = art?.Sheet(0, entry);
            if (sheet == null) return;
            if (sheet.Height == 1 && sheet.Count > 1) page.Draw(Picture.Of(sheet, 0, "RES0", entry), 0, row, clip: clip);
            else
                for (int k = 0; k < sheet.Count; k++) page.Draw(Picture.Of(sheet, k, "RES0", entry), 0, row + k * sheet.Height, clip: clip);
        }

        // text_draw_centred: `text` centred in `width` columns from `left`, not further left than `from`.
        static void Centred(IndexedCanvas page, GameFont font, SpellBookState b, int row, int left, int width, string text, int from = int.MinValue)
        {
            if (font == null || text == null) return;
            page.Text(font, text, Math.Max(from, left + ((width - TextWrap.Measure(font, text)) >> 1)), row, Colour(b));
        }

        // text_draw_at
        static void TextAt(IndexedCanvas page, GameFont font, SpellBookState b, int row, int col, string text)
        {
            if (font != null) page.Text(font, text, col, row, Colour(b));
        }

        // text_draw_clipped: the glyphs of `text` up to the first that no longer fits in `room` columns.
        [PortedFrom("revenloft-re", "src/engine/gfx/text.c", "text_draw_clipped")]
        static void Clipped(IndexedCanvas page, GameFont font, SpellBookState b, int row, int col, string text, int room)
        {
            if (font == null) return;
            var colour = Colour(b);
            int i = 0;
            room -= font.Advance(text.Length > 0 ? text[0] : '\0');
            while (i < text.Length && room > 0)
            {
                page.Text(font, text[i].ToString(), col, row, colour);
                col += font.Advance(text[i]);
                i++;
                room -= font.Advance(i < text.Length ? text[i] : '\0');
            }
        }
    }
}
