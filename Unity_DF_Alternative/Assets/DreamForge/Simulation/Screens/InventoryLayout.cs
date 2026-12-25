// SPDX-License-Identifier: GPL-3.0-only
// The inventory screen's layout as data in the original's pixels (docs/architecture.md, "Screens"): the game gives its
// own (Games/<game>/...InventoryLayout). Places are given as the original gives them: a row (0 .. 399) and a column
// (0 .. 319); a column inside a member's column of the screen counts from that column's left edge.
using System;

namespace DreamForge.Simulation
{
    /// <summary>A click box of the inventory screen: rows <see cref="Row0"/> .. <see cref="Row1"/>, columns <see cref="Col0"/> .. <see cref="Col1"/>, both ends included.</summary>
    public readonly struct InventoryBox
    {
        public readonly int Row0, Row1, Col0, Col1;
        public InventoryBox(int row0, int row1, int col0, int col1) { Row0 = row0; Row1 = row1; Col0 = col0; Col1 = col1; }
        public bool Contains(int row, int col) => row >= Row0 && row <= Row1 && col >= Col0 && col <= Col1;
        /// <summary>A box no click is in.</summary>
        public static readonly InventoryBox None = new InventoryBox(0, -1, 0, -1);
    }

    /// <summary>The doll picture of one race, the same for both sexes, or only while an item is in one of its hands (<see cref="InventoryLayout.DollByRace"/>).</summary>
    public readonly struct RaceDoll
    {
        /// <summary>The race, its picture's entry, the row of what it wears (-1: <see cref="InventoryLayout.DollRow"/>; the rings keep theirs), the item one hand must hold (-1: always).</summary>
        public readonly int Race, Entry, WornRow, HandItem;
        /// <summary>The entry shown from the doll's row on for whatever the race wears on its body (-1: the item's own picture).</summary>
        public readonly int BodyEntry;
        /// <summary>The item whose picture its key slot shows, and that picture's row and column (-1: <see cref="InventoryLayout.KeyPictureItem"/> at the general place).</summary>
        public readonly int KeyItem, KeyRow, KeyCol;
        public RaceDoll(int race, int entry, int wornRow = -1, int handItem = -1, int bodyEntry = -1, int keyItem = -1, int keyRow = 0, int keyCol = 0)
        {
            Race = race; Entry = entry; WornRow = wornRow; HandItem = handItem;
            BodyEntry = bodyEntry; KeyItem = keyItem; KeyRow = keyRow; KeyCol = keyCol;
        }
    }

    /// <summary>Where the inventory screen draws and takes clicks, and which pictures, strings and colours it uses.</summary>
    public sealed class InventoryLayout
    {
        /// <summary>A copy to change a few places in (<see cref="ScreenArt.Phrases"/>: an edition in another language).</summary>
        public InventoryLayout Copy() => (InventoryLayout)MemberwiseClone();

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
        /// <summary>The bar's pieces (one entry): the left end, the piece over a column border (-1: a plain one there too), the plain pieces (a random one of <see cref="BarPlainCount"/>), the right end.</summary>
        public int BarEntry = -1, BarLeftFrame, BarBorderFrame, BarPlainFrame, BarPlainCount, BarRightFrame;
        /// <summary>The pieces of each end: their pictures follow one another from <see cref="BarLeftFrame"/> and <see cref="BarRightFrame"/> on.</summary>
        public int BarEndPieces = 1;
        /// <summary>The bar lies over the doll and the box's picture, so what is under it is kept again with every column drawn; false: what lies there never changes.</summary>
        public bool BarOverColumn;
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
        /// <summary>The box's picture while the column shows the sheet; -1: the same one.</summary>
        public int SheetPortraitBoxEntry = -1;
        /// <summary>The name's row and font; the portrait's place.</summary>
        public int NameRow, NameFont, PortraitRow, PortraitCol;
        /// <summary>The health bar: its bottom part starts at <see cref="HealthTop"/> and is <see cref="HealthLength"/> long, at column <see cref="HealthCol"/>, <see cref="HealthWidth"/> wide.</summary>
        public int HealthTop, HealthLength, HealthCol, HealthWidth;
        /// <summary>The bar's colour when fuller than full, above <see cref="HealthLow"/>, and below it.</summary>
        public byte HealthOverColour, HealthColour, HealthLowColour;
        public int HealthLow;
        /// <summary>The bar of the member's water beside the health bar, as long as that one: its column (-1: none), width, colour, and the hours of a full bar.</summary>
        public int WaterCol = -1, WaterWidth, WaterFull;
        public byte WaterColour;
        /// <summary>The effects icon and the ailments icon: entries and places.</summary>
        public int EffectsIconEntry = -1, AilmentsIconEntry = -1, IconRow, EffectsIconCol, AilmentsIconCol;
        /// <summary>The picture in place of either icon while the member has none; -1: nothing is drawn.</summary>
        public int NoIconEntry = -1;

        /// <summary>
        /// The portrait's tint by the member's status (party_status_icon): the first status bit the member has gives its tint
        /// number, none of them <see cref="PlainTint"/>. The default is S's: dead, paralysed, the 0x40 state, poisoned, diseased.
        /// </summary>
        public (int Status, int Tint)[] StatusTints = { (0x4000, 0), (0x1000, 4), (0x40, 1), (0x800, 3), (0x400, 5) };
        /// <summary>P: the tint of a member who has <see cref="BlindStatus"/> for some hours, asked for before the status <see cref="BlindBefore"/> of the list; -1: none.</summary>
        public int BlindTint = -1, BlindBefore, BlindStatus;
        /// <summary>The tint of a member without any of them.</summary>
        public int PlainTint = 2;
        /// <summary>An effect (its number, <see cref="DreamForge.Formats.Character.HasEffect"/>) that tints a member none of <see cref="StatusTints"/> applies to, and its tint; -1: none.</summary>
        public int TintEffect = -1, EffectTint;
        /// <summary>More effects with the same tint.</summary>
        public int[] MoreTintEffects = Array.Empty<int>();

        // ---- the armour class badge ----
        /// <summary>The encumbrance picture (frame = encumbrance level) and the badge: entries, row, columns; the class's text row, span and font.</summary>
        public int LoadEntry = -1, BadgeEntry = -1, BadgeRow, LoadCol, BadgeCol, BadgeTextRow, BadgeTextSpan, BadgeFont;
        /// <summary>The first column of the class's span; -1: <see cref="BadgeCol"/>.</summary>
        public int BadgeTextCol = -1;

        // ---- the pack grid ----
        /// <summary>The button over the grid (pack side) and the grid picture: entries and places.</summary>
        public int PackButtonEntry = -1, ButtonRow, ButtonCol, PackEntry = -1, PackRow;
        /// <summary>The grid's slots: first row and step, first column and step, slots per column.</summary>
        public int SlotRow, SlotRowStep, SlotCol, SlotColStep, SlotsPerColumn;
        /// <summary>A slot box's rows and columns.</summary>
        public int SlotRows, SlotCols;
        /// <summary>The item shown as one large picture over the grid, and its row (-1: none).</summary>
        public int SpellBookItem = -1, SpellBookRow;
        /// <summary>The entry in <see cref="Group"/> of that large picture; -1: the item's own picture.</summary>
        public int SpellBookEntry = -1;

        // ---- the character sheet ----
        /// <summary>The button over the sheet (sheet side).</summary>
        public int SheetButtonEntry = -1;
        /// <summary>The sheet's font; its titles (strings) and their rows.</summary>
        public int SheetFont, SheetTitle1 = -1, SheetTitle1Row, SheetTitle2 = -1, SheetTitle2Row;
        /// <summary>Rows of the classes, the levels (string <see cref="LevelString"/>), the alignment, race and sex.</summary>
        public int ClassRow, LevelRow, LevelString = -1, AlignmentRow, RaceRow;
        /// <summary>The row of its own the third class has; -1: it stands with the others.</summary>
        public int ThirdClassRow = -1;
        /// <summary>First strings of the class, alignment, race and sex names.</summary>
        public int ClassNames = -1, AlignmentNames = -1, RaceNames = -1, SexNames = -1;
        /// <summary>The ability labels: first string, first row, row step, column; the right edges of the current and rolled scores.</summary>
        public int AbilityLabels = -1, AbilityRow, AbilityRowStep, AbilityCol, CurrentCol, RolledCol;
        /// <summary>The score with a percentile, and the colour change of the current scores (from, to).</summary>
        public int PercentileScore;
        public byte ScoreColour, CurrentScoreColour;
        /// <summary>The armour class line (string, row) and the hit points line (string, row, the column it is centred on).</summary>
        public int SheetAcString = -1, SheetAcRow, HpString = -1, HpRow, HpCentre;
        /// <summary>The colour of the sheet's hit points above the maximum; -1: <see cref="HealthOverColour"/>.</summary>
        public int SheetHpOverColour = -1;
        /// <summary>The colour of the sheet's hit points up to the maximum; -1: <see cref="HealthColour"/>.</summary>
        public int SheetHpNormalColour = -1;
        /// <summary>The font's colour that the colours of the sheet's hit points replace; -1: <see cref="ScoreColour"/>.</summary>
        public int SheetHpFontColour = -1;
        /// <summary>The sheet shows the hit points with the temporary and extra ones; false: without.</summary>
        public bool SheetHpEffective;
        /// <summary>The experience lines: the row of the middle line, the row step, the second block's row offset, the columns (right edges) of the names and the numbers.</summary>
        public int XpRowMiddle, XpRowStep, XpSecondRow, XpNameCol, XpValueCol;
        /// <summary>A race whose sheet has lines of its own: in the race's line stands the name of number <see cref="OwnSheetName"/>, its own in the first class's, and the first level is 0; -1: none.</summary>
        public int OwnSheetRace = -1, OwnSheetName;
        /// <summary>The experience of a class that has none: <see cref="XpNoneText"/> in place of its lines; -1: every class shows its own.</summary>
        public long XpNone = -1;
        /// <summary>The race that has no next level: <see cref="XpNoneText"/> in place of what it needs; -1: none.</summary>
        public int NoNextLevelRace = -1;
        public string XpNoneText = "";

        // ---- the paper doll ----
        /// <summary>The doll picture: first entry and row, and how many entries on the other sex's and the small races' picture stands.</summary>
        public int DollEntry = -1, DollRow, DollSexStep = 1, DollSmallStep = 2;
        /// <summary>The row of what the doll wears; -1: <see cref="DollRow"/>.</summary>
        public int WornRow = -1;
        /// <summary>The races with a doll picture of their own; the first entry that fits holds, without one the general picture.</summary>
        public RaceDoll[] DollByRace = System.Array.Empty<RaceDoll>();
        /// <summary>The pack's items are drawn after the doll, so over what of it reaches into the grid; false: before it.</summary>
        public bool DollBeforePack;
        /// <summary>The races whose doll reaches into the pack grid: the pack's items are drawn again over it.</summary>
        public int[] PackOverDollRaces = System.Array.Empty<int>();
        /// <summary>The spell book's row among them; -1: <see cref="SpellBookRow"/>.</summary>
        public int SpellBookRowOverDoll = -1;
        /// <summary>The body item without a second picture for the small races: they get the same one, <see cref="SmallKey"/> rows lower; -1: none.</summary>
        public int UnshiftedBody = -1;
        /// <summary>The items that show another item's picture in a hand (Shown -1: none at all).</summary>
        public (int Item, int Shown)[] HandPictures = System.Array.Empty<(int, int)>();
        /// <summary>Whether a picture shown for another item is tinted by the magic of the item itself; false: by that of the item shown.</summary>
        public bool HandTintByItem;
        /// <summary>The small races' shifts of the key slot, amulet, head, gloves and hands pictures.</summary>
        public int SmallKey, SmallAmulet, SmallHead, SmallHands;
        /// <summary>The item whose picture a key shows, and the key picture's frame in a hand.</summary>
        public int KeyPictureItem = -1, KeyHandFrame;
        /// <summary>The ring boxes: row, the two columns.</summary>
        public int RingRow, Ring0Col, Ring1Col;
        /// <summary>The hands that carry the rings, shown always and before the rings, the second one mirrored: entry (-1: none), row, columns, and the race without them.</summary>
        public int RingHandsEntry = -1, RingHandsRow, RingHand0Col, RingHand1Col, NoRingHandsRace = -1;
        /// <summary>The rings are drawn over the hands' items; false: under them.</summary>
        public bool RingsOverHands;
        /// <summary>The mirrored pictures end at this column (gloves), at this one (the off hand).</summary>
        public int MirrorRight, OffHandRight;

        // ---- the container window ----
        /// <summary>The lid's two pictures and the open box: entry of kind 0, entries from one kind to the next, row.</summary>
        public int LidEntry = -1, LidStep = 2, LidRow, BoxEntry = -1, BoxStep = 1, BoxRow;
        /// <summary>The window's slots: first row, row step, column step (the first column is the container type's); the window's rows.</summary>
        public int WindowSlotRow, WindowSlotRowStep, WindowSlotColStep, WindowRows;
        /// <summary>The clicks the window takes.</summary>
        public InventoryBox WindowBox;
        /// <summary>
        /// The game's own rule for a container before an item goes in (and, in the open window, before any exchange): gets the container's item, false
        /// refuses. Null: none.
        /// </summary>
        public Func<GameState, int, bool> ContainerOpens;
        /// <summary>Two items that go together become one in the window too, as in the pack (<see cref="IStoryHooks.JoinItems"/>); false: they change places.</summary>
        public bool WindowJoins;

        // ---- the clicks ----
        /// <summary>A click above this row swaps members (0: none does).</summary>
        public int SwapCol;
        /// <summary>The box whose left click swaps members, and the one whose left click renames the member.</summary>
        public InventoryBox SwapBox = InventoryBox.None, RenameBox = InventoryBox.None;
        /// <summary>The longest name a member can be given.</summary>
        public int NameLength;
        /// <summary>The column of the doll from which on a quiver goes to the key slot; left of it, it goes into the hand. 0: anywhere on that half.</summary>
        public int KeySlotFirstCol;
        /// <summary>The race whose hands neither take nor give an item; -1: none.</summary>
        public int NoHandsRace = -1;
        /// <summary>A drink drunk at the head can change every member, so all columns are drawn again.</summary>
        public bool DrinkRedrawsAll;
        /// <summary>The portrait, the sheet / pack button, the pack grid, the doll, the encumbrance icon, the ailments icon, the effects icon.</summary>
        public InventoryBox PortraitBox, ButtonBox, PackBox, DollBox, LoadBox, AilmentsBox, EffectsBox;

        // ---- the overlays (effects, load, ailments) ----
        /// <summary>The overlay picture and its row; the rows refreshed under it.</summary>
        public int OverlayEntry = -1, OverlayRow, OverlayRows;
        /// <summary>The pack button stands over an overlay while the column shows the sheet; false: while it shows the pack.</summary>
        public bool OverlayButtonOnSheet;
        /// <summary>The lines: first row, row step, icon column, text row offset and column; the most lines shown.</summary>
        public int LineRow, LineStep, LineIconCol, LineTextRow, LineTextCol, LinesShown;
        /// <summary>The icons: their RES file (-1: RES0, the entry counted from the play screen's base), entry, first frame of the effects and of the ailments.</summary>
        public int LineIconGroup = -1, LineIconEntry = -1, EffectFrame, AilmentFrame;
        /// <summary>The effects: first name string, number of effect bits; the ailments: first name string.</summary>
        public int EffectNames = -1, EffectBits, AilmentNames = -1;
        /// <summary>The status bits shown as ailments, in the order of their icons and names.</summary>
        public int[] AilmentBits = System.Array.Empty<int>();
        /// <summary>The load lines: strings of the heaviest load's and the carried weight's labels, the first band name; rows; the numbers' right column; the band's row, column, span.</summary>
        public int MaxString = -1, CurrentString = -1, BandNames = -1, MaxRow, CurrentRow, LoadValueCol, BandRow, BandCol, BandSpan;

        // ---- the sounds (counted from the world's sounds, GameState.WorldSoundBase; -1: none) ----
        /// <summary>The sound of an item changing its place, and that of a container's window opening and closing for the items <see cref="WindowSoundItems"/>.</summary>
        public int SwapSound = -1, WindowSound = -1;
        public int[] WindowSoundItems = Array.Empty<int>();

        // ---- the loop ----
        /// <summary>The key that drops the held item, the view column it is dropped towards.</summary>
        public int DropKey = -1, DropColumn;
        /// <summary>The story event a mage scroll on the cursor raises (0: none).</summary>
        public int MageScrollEvent;
        /// <summary>The song of the screen and the song it takes the place of while that one plays; -1: the music goes on.</summary>
        public int Song = -1, SongOver = -1;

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
