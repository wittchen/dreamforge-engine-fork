// SPDX-License-Identifier: GPL-3.0-only
// The inventory screen's layout as data in the original's pixels (docs/architecture.md, "Screens"): the game gives its
// own (Games/<game>/...InventoryLayout). Places are given as the original gives them: a row (0 .. 399) and a column
// (0 .. 319); a column inside a member's column of the screen counts from that column's left edge.
namespace DreamForge.Simulation
{
    /// <summary>A click box of the inventory screen: rows <see cref="Row0"/> .. <see cref="Row1"/>, columns <see cref="Col0"/> .. <see cref="Col1"/>, both ends included.</summary>
    public readonly struct InventoryBox
    {
        public readonly int Row0, Row1, Col0, Col1;
        public InventoryBox(int row0, int row1, int col0, int col1) { Row0 = row0; Row1 = row1; Col0 = col0; Col1 = col1; }
        public bool Contains(int row, int col) => row >= Row0 && row <= Row1 && col >= Col0 && col <= Col1;
    }

    /// <summary>Where the inventory screen draws and takes clicks, and which pictures, strings and colours it uses.</summary>
    public sealed class InventoryLayout
    {
        // ---- the screen ----
        /// <summary>Columns of one member's part of the screen; rows of the screen.</summary>
        public int MemberWidth, ScreenRows;
        /// <summary>The RES file of the screen's pictures and of the item pictures.</summary>
        public int Group = -1, ItemGroup = -1;
        /// <summary>The INIT entry the large item pictures of the paper doll count from (res_base_item_icons).</summary>
        public int ItemPictureEntry = -1;
        /// <summary>The colour of an emptied slot box, of the frame round a member picked for a swap.</summary>
        public byte SlotColour, SelectedColour;
        /// <summary>The tint (status tint number) an item with magic gets while magic is detected.</summary>
        public int MagicTint = -1;

        // ---- the description bar ----
        /// <summary>The bar's top row and rows; the row of its text and the text's font.</summary>
        public int BarRow, BarRows, BarTextRow, BarFont;
        /// <summary>The bar's pieces (one entry): the left end, the piece over a column border, the plain pieces (a random one of <see cref="BarPlainCount"/>), the right end.</summary>
        public int BarEntry = -1, BarLeftFrame, BarBorderFrame, BarPlainFrame, BarPlainCount, BarRightFrame;
        /// <summary>The width of one piece; the middle column the bar is centred on; the column past the screen's right edge.</summary>
        public int BarStep, BarCentre, BarEnd;
        /// <summary>Strings: the labels of the damage, the armour class, the weight and a container's weight limit.</summary>
        public int DamageString = -1, AcString = -1, WeightString = -1, MaxWeightString = -1;
        /// <summary>The label before an item's charges (the program's own text, not one of the game's strings).</summary>
        public string ChargesLabel = "";
        /// <summary>A container's weight limit that means no limit.</summary>
        public int NoWeightLimit = -1;
        /// <summary>The item that shows its charges even without a charges slot (-1: none).</summary>
        public int ChargesShownItem = -1;

        // ---- the portrait box ----
        /// <summary>The box's picture (whole entry, at the top of the column), the picture of a column without a member.</summary>
        public int PortraitBoxEntry = -1, EmptyColumnEntry = -1;
        /// <summary>The name's row and font; the portrait's place.</summary>
        public int NameRow, NameFont, PortraitRow, PortraitCol;
        /// <summary>The health bar: its bottom part starts at <see cref="HealthTop"/> and is <see cref="HealthLength"/> long, at column <see cref="HealthCol"/>, <see cref="HealthWidth"/> wide.</summary>
        public int HealthTop, HealthLength, HealthCol, HealthWidth;
        /// <summary>The bar's colour when fuller than full, above <see cref="HealthLow"/>, and below it.</summary>
        public byte HealthOverColour, HealthColour, HealthLowColour;
        public int HealthLow;
        /// <summary>The effects icon and the ailments icon: entries and places.</summary>
        public int EffectsIconEntry = -1, AilmentsIconEntry = -1, IconRow, EffectsIconCol, AilmentsIconCol;

        // ---- the armour class badge ----
        /// <summary>The encumbrance picture (frame = encumbrance level) and the badge: entries, row, columns; the class's text row, span and font.</summary>
        public int LoadEntry = -1, BadgeEntry = -1, BadgeRow, LoadCol, BadgeCol, BadgeTextRow, BadgeTextSpan, BadgeFont;

        // ---- the pack grid ----
        /// <summary>The button over the grid (pack side) and the grid picture: entries and places.</summary>
        public int PackButtonEntry = -1, ButtonRow, ButtonCol, PackEntry = -1, PackRow;
        /// <summary>The grid's slots: first row and step, first column and step, slots per column.</summary>
        public int SlotRow, SlotRowStep, SlotCol, SlotColStep, SlotsPerColumn;
        /// <summary>A slot box's rows and columns.</summary>
        public int SlotRows, SlotCols;
        /// <summary>The item shown as one large picture over the grid, and its row (-1: none).</summary>
        public int SpellBookItem = -1, SpellBookRow;

        // ---- the character sheet ----
        /// <summary>The button over the sheet (sheet side).</summary>
        public int SheetButtonEntry = -1;
        /// <summary>The sheet's font; its titles (strings) and their rows.</summary>
        public int SheetFont, SheetTitle1 = -1, SheetTitle1Row, SheetTitle2 = -1, SheetTitle2Row;
        /// <summary>Rows of the classes, the levels (string <see cref="LevelString"/>), the alignment, race and sex.</summary>
        public int ClassRow, LevelRow, LevelString = -1, AlignmentRow, RaceRow;
        /// <summary>First strings of the class, alignment, race and sex names.</summary>
        public int ClassNames = -1, AlignmentNames = -1, RaceNames = -1, SexNames = -1;
        /// <summary>The ability labels: first string, first row, row step, column; the right edges of the current and rolled scores.</summary>
        public int AbilityLabels = -1, AbilityRow, AbilityRowStep, AbilityCol, CurrentCol, RolledCol;
        /// <summary>The score with a percentile, and the colour change of the current scores (from, to).</summary>
        public int PercentileScore;
        public byte ScoreColour, CurrentScoreColour;
        /// <summary>The armour class line (string, row) and the hit points line (string, row, the column it is centred on).</summary>
        public int SheetAcString = -1, SheetAcRow, HpString = -1, HpRow, HpCentre;
        /// <summary>The experience lines: the row of the middle line, the row step, the second block's row offset, the columns (right edges) of the names and the numbers.</summary>
        public int XpRowMiddle, XpRowStep, XpSecondRow, XpNameCol, XpValueCol;

        // ---- the paper doll ----
        /// <summary>The doll picture: first entry (+ sex, + 2 for the small races) and row.</summary>
        public int DollEntry = -1, DollRow;
        /// <summary>The small races' shifts of the key slot, amulet, head, gloves and hands pictures.</summary>
        public int SmallKey, SmallAmulet, SmallHead, SmallHands;
        /// <summary>The item whose picture a key shows, and the key picture's frame in a hand.</summary>
        public int KeyPictureItem = -1, KeyHandFrame;
        /// <summary>The ring boxes: row, the two columns.</summary>
        public int RingRow, Ring0Col, Ring1Col;
        /// <summary>The mirrored pictures end at this column (gloves), at this one (the off hand).</summary>
        public int MirrorRight, OffHandRight;

        // ---- the container window ----
        /// <summary>The lid frames (first entry, two per kind), their row; the open box (first entry, one per kind), its row.</summary>
        public int LidEntry = -1, LidRow, BoxEntry = -1, BoxRow;
        /// <summary>The window's slots: first row, row step, column step (the first column is the container type's); the window's rows.</summary>
        public int WindowSlotRow, WindowSlotRowStep, WindowSlotColStep, WindowRows;
        /// <summary>The clicks the window takes.</summary>
        public InventoryBox WindowBox;

        // ---- the clicks ----
        /// <summary>A click left of this column swaps members.</summary>
        public int SwapCol;
        /// <summary>The portrait, the sheet / pack button, the pack grid, the doll, the encumbrance icon, the ailments icon, the effects icon.</summary>
        public InventoryBox PortraitBox, ButtonBox, PackBox, DollBox, LoadBox, AilmentsBox, EffectsBox;

        // ---- the overlays (effects, load, ailments) ----
        /// <summary>The overlay picture and its row; the rows refreshed under it.</summary>
        public int OverlayEntry = -1, OverlayRow, OverlayRows;
        /// <summary>The lines: first row, row step, icon column, text row offset and column; the most lines shown.</summary>
        public int LineRow, LineStep, LineIconCol, LineTextRow, LineTextCol, LinesShown;
        /// <summary>The icons (RES0 entry from the play screen's base, frames per effect and per ailment).</summary>
        public int LineIconEntry = -1, EffectFrame, AilmentFrame;
        /// <summary>The effects: first name string, number of effect bits; the ailments: first name string, first status bit, number.</summary>
        public int EffectNames = -1, EffectBits, AilmentNames = -1, AilmentFirstBit, AilmentCount;
        /// <summary>The load lines: strings of the heaviest load's and the carried weight's labels, the first band name; rows; the numbers' right column; the band's row, column, span.</summary>
        public int MaxString = -1, CurrentString = -1, BandNames = -1, MaxRow, CurrentRow, LoadValueCol, BandRow, BandCol, BandSpan;

        // ---- the loop ----
        /// <summary>The key that drops the held item, the view column it is dropped towards.</summary>
        public int DropKey = -1, DropColumn;
        /// <summary>The story event a mage scroll on the cursor raises (0: none).</summary>
        public int MageScrollEvent;

        // ---- documents read from the hand and the magnifying glass ----
        /// <summary>The documents' RES file and the entry of document 0; the point a document is centred on (row, column).</summary>
        public int DocumentGroup = -1, DocumentEntry, DocumentCentreRow, DocumentCentreCol;
        /// <summary>The string of caption 1; the caption's rows per line; its font, and the font of the captions in <see cref="WideCaptions"/> (counted from 0).</summary>
        public int CaptionStrings = -1, CaptionStep, CaptionFont, WideCaptionFont;
        public int[] WideCaptions = System.Array.Empty<int>();
        /// <summary>The document that is the map; its marks: the quest flag each needs, the row, column and entry (in <see cref="DocumentGroup"/>) of each.</summary>
        public int MapDocument = -1;
        public int[] MapMarkFlags = System.Array.Empty<int>(), MapMarkRows = System.Array.Empty<int>(), MapMarkCols = System.Array.Empty<int>(), MapMarkEntries = System.Array.Empty<int>();
        /// <summary>Through the glass: the page's colour, the caption's font on the plain page and on the tinted one, the tint (a status tint).</summary>
        public int GlassBackground, GlassFont, GlassTintedFont, GlassTint;
        /// <summary>The lens: rows and columns it shows, its column a multiple of this; its frame (HUD entry) and the frame's place from the lens's corner.</summary>
        public int LensRows, LensCols, LensColAlign = 1, LensFrameEntry = -1, LensFrameRow, LensFrameCol;
    }
}
