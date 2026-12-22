// SPDX-License-Identifier: GPL-3.0-only
// The play screen around the 3D view: which pictures make the frame, where the portraits and the party strip go,
// which palette each level uses, the cursors, the compass and the controls. A descriptor from the game's profile (docs/architecture.md,
// "Screens"); the defaults are the engine's play screen of M before any game set one.
namespace DreamForge.Simulation
{
    /// <summary>A rectangle on the 320 x 400 screen, top left origin.</summary>
    public readonly struct ScreenBox
    {
        public readonly int X, Y, W, H;
        public ScreenBox(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
        /// <summary>Whether pixel (x, y) is inside: X to X + W - 1, Y to Y + H - 1.</summary>
        public bool Contains(int x, int y) => x >= X && x < X + W && y >= Y && y < Y + H;
    }

    public sealed class PlayScreenLayout
    {
        public const int Width = 320, Height = 400;

        /// <summary>RES file number (RES0, RES1 ...) and entry of the frame picture, or of its top half.</summary>
        public int Group = 2, Entry = 95;
        /// <summary>Entry of the frame's bottom half, drawn at <see cref="SecondHalfY"/> (-1: the frame is one picture).</summary>
        public int SecondHalfEntry = -1, SecondHalfY = 200;
        /// <summary>Entries this many on per palette set (frame halves and view pieces: entry + set x stride).</summary>
        public int SetStride = 0;
        /// <summary>The one-picture frame's colours 104-127 are shown 48 palette entries on (seen in the original; the
        /// presentation applies it, <see cref="PlayScreen.Compose"/> does not).</summary>
        public bool ShiftColours = true;
        /// <summary>Palette set (COLORS palette and picture set) per level; null = palette 0 everywhere, or the simulation's own per level (M: <see cref="GameState.PictureSet"/>, <see cref="WorldNumbers.WallSetPalette"/>).</summary>
        public int[] PaletteSetByLevel = null;
        /// <summary>The colour the frame has where the 3D view shows through, inside the 256 x 256 viewport at
        /// (32, 4); -1 = the whole viewport is see-through.</summary>
        public int SeeThroughColour = -1;
        /// <summary>Where party members 0-3's portraits go (48 x 80).</summary>
        public ScreenBox[] PortraitBoxes =
        {
            new ScreenBox(4, 312, 48, 80), new ScreenBox(57, 301, 48, 80),
            new ScreenBox(215, 300, 48, 80), new ScreenBox(268, 312, 48, 80),
        };
        /// <summary>Entry of the pieces drawn over the view's edges (-1: none), and where each piece goes.</summary>
        public int ViewPiecesEntry = -1;
        public (int X, int Y)[] ViewPieces = System.Array.Empty<(int, int)>();
        /// <summary>The party strip drawn into the frame; null = portraits in the boxes with the engine's labels.</summary>
        public PartyStripLayout Strip = null;
        /// <summary>What a game draws of its own on the frame, under the party strip (canvas, picture set, sheets, state); null: nothing.</summary>
        public System.Action<IndexedCanvas, int, System.Func<int, int, Formats.SpriteSheet>, GameState> Own = null;
        /// <summary>RES0 entry of the mouse cursors.</summary>
        public int CursorEntry = 58;
        /// <summary>The compass over the frame (<see cref="PlayScreen.Compass"/>); null = none.</summary>
        public CompassLayout Compass = null;
        /// <summary>The play screen's click areas and movement zones; null = the engine's controls of M (menu
        /// button, 3 x 3 arrow pad and view zones).</summary>
        public PlayScreenControls Controls = null;
        /// <summary>Where the message line shows and how its text stands in it.</summary>
        public MessageLineLayout Message = new MessageLineLayout();
    }

    /// <summary>The message line (<see cref="MessageLine"/>): its region of the screen, the rows that come back when it goes, its text.</summary>
    public sealed class MessageLineLayout
    {
        /// <summary>The region the line is drawn in; a longer text is cut at its edges.</summary>
        public ScreenBox Box = new ScreenBox(MessageLine.Col, MessageLine.Row, MessageLine.Cols, MessageLine.CopiedRows);
        /// <summary>The rows of the region that are put back when the message goes or the next one comes.</summary>
        public int SavedRows = MessageLine.SavedRows;
        /// <summary>The text's row, its first column (not read when <see cref="Centred"/>) and its font.</summary>
        public int TextRow = MessageLine.TextRow, TextCol = MessageLine.TextCol, Font = MessageLine.Font;
        /// <summary>The text stands in the middle of the region.</summary>
        public bool Centred = false;
    }

    /// <summary>The compass: a band picture that scrolls under a window of the frame with the party's facing.</summary>
    public sealed class CompassLayout
    {
        /// <summary>RES file number and entry of the band: one picture (stored one row per sprite) that repeats after
        /// <see cref="PlayScreen.CompassPeriod"/> columns; the entry goes this many on per palette set.</summary>
        public int Group = 0, Entry, SetStride = 0;
        /// <summary>The corners of the outer columns have fixed colours; otherwise they are shaded like the rest.</summary>
        public bool FixedCorners = true;
        /// <summary>The band gets darker towards its ends.</summary>
        public bool ShadedEdges = true;
        /// <summary>The window on the screen the band shows in.</summary>
        public ScreenBox Window = new ScreenBox(140, 276, 40, 14);
    }

    /// <summary>The party strip under the 3D view, drawn from the game's pictures (all positions relative to a member's column).</summary>
    public sealed class PartyStripLayout
    {
        /// <summary>Left edge of each member's column, and the strip's top row.</summary>
        public int[] Columns = { 0, 53, 211, 264 };
        public int Top = 275;
        /// <summary>The top row of each member's column when they differ (null: <see cref="Top"/> for all).</summary>
        public int[] Tops = null;
        /// <summary>The top row of member <paramref name="k"/>'s column.</summary>
        public int TopOf(int k) => Tops == null ? Top : Tops[k];
        /// <summary>RES file number of the entries below (the bare hands' too) and how many entries on each palette set is.</summary>
        public int Group = 0, SetStride = 1;
        /// <summary>The portrait background has a picture per member, this many entries on for each.</summary>
        public int BackgroundStep = 0;
        /// <summary>Entries, each plus the palette set: an empty slot's picture, the portrait background, the caster icons.</summary>
        public int EmptyEntry, BackgroundEntry, CasterEntry;
        /// <summary>The caster icon (sprite of <see cref="CasterEntry"/>) per caster kind value; -1 = none.</summary>
        public int[] CasterIcons = System.Array.Empty<int>();
        /// <summary>The caster icons, and the two bare hands, are entries one after another instead of sprites of one entry.</summary>
        public bool CasterIconEntries = false, BareHandEntries = false;
        /// <summary>The entry of the bare-hand pictures; per sex, the faces (bit per face) that use picture 1 instead of 0;
        /// a member with a status bit of <see cref="BareHandPlainBits"/> has picture 0.</summary>
        public int BareHandEntry, BareHandPlainBits = 0;
        public int[] BareHandMask = { 0, 0 };
        /// <summary>The same for the faces from 32 on (P).</summary>
        public int[] BareHandMaskHigh = { 0, 0 };
        /// <summary>The entry of a bare hand of a member whose people has its own, and its caster icon; -1: as the others'. Null: none has (S, M).</summary>
        public System.Func<DreamForge.Formats.Character, int> OwnBareHand, OwnCasterIcon;
        /// <summary>An empty slot's hands are cleared to colour 0 as well (P, whose picture of it covers the portrait only).</summary>
        public bool EmptyHandsBlack;
        /// <summary>P: a bar one column wide beside the health bar with the hours of water; full at <see cref="WaterFull"/>, 0: none.</summary>
        public (int X, int Y) WaterBarAt;
        public int WaterFull;
        public byte WaterColour;
        /// <summary>Positions relative to (column, <see cref="TopOf"/>).</summary>
        public (int X, int Y) EmptyAt = (2, 0), BackgroundAt = (1, 35), PortraitAt = (4, 37), CasterAt = (21, 0);
        /// <summary>The portrait's size, for its frames and the hurt picture's damage.</summary>
        public int PortraitWidth, PortraitHeight;
        /// <summary>
        /// The frame's colour around the portrait while an effect lasts, and inside it (one pixel in) while a status bit of
        /// <see cref="ConditionBits"/> is set; -1 = no frame.
        /// </summary>
        public int EffectsFrameColour = -1, ConditionFrameColour = -1, ConditionBits;
        /// <summary>
        /// RES0 entry of the picture over the portrait of a member who has just been hurt (-1: none), and the row of the
        /// damage under the portrait's top, centred over its width in font <see cref="DamageFont"/>.
        /// </summary>
        public int HurtEntry = -1, HurtTextY;
        /// <summary>The picture gets worse with the wounds: one entry on below two thirds of the hit points, two on below one third.</summary>
        public bool HurtByWounds = false;
        /// <summary>The health bar: top left, width and full height in rows.</summary>
        public (int X, int Y) BarAt = (48, 37);
        public int BarWidth = 4, BarHeight = 80;
        /// <summary>
        /// The bar is <see cref="BarHeight"/> x hit points / maximum rows high, shrinking from the top: above
        /// <see cref="BarHeight"/> rows it is full in <see cref="BarFullColour"/>, otherwise <see cref="BarColour"/>, or
        /// <see cref="BarLowColour"/> at <see cref="BarLowRows"/> rows or fewer.
        /// </summary>
        public byte BarFullColour = 0x1B, BarColour = 0x43, BarLowColour = 0x57;
        public int BarLowRows = 20;
        /// <summary>The two hand buttons: x of each, y, and size; they are cleared to colour 0 first.</summary>
        public int[] HandX = { 4, 37 };
        public int HandY = 1, HandWidth = 16, HandHeight = 32;
        /// <summary>Item types drawn mirrored in the first hand (first, last).</summary>
        public int MirroredFirst = 0x7E, MirroredLast = 0x85;
        /// <summary>
        /// The hand button's tints, 256 colours per state (g_status_tint_0_2 and the tables after it): 0 busy, unable to
        /// act or unusable, 1 a member who cannot use a hand, 2 ready, 5 a magic item while detect magic lasts. Empty = none.
        /// The portrait takes the same tables by the member's status (<see cref="InventoryScreen.StatusTint"/>).
        /// </summary>
        public byte[] HandTints = System.Array.Empty<byte>();
        /// <summary>The frame's colour around the active hand.</summary>
        public byte ActiveHandColour = 0x43;
        /// <summary>RES0 entry of the picture over a hand that has just hit (-1: none), the row of the damage under its top, the damage's font.</summary>
        public int ReadyEntry = -1, ReadyTextY = 12, DamageFont = 0;

        /// <summary>The 256 colours of tint <paramref name="state"/>, null when there is none.</summary>
        public byte[] HandTint(int state)
        {
            if (tints == null)
            {
                tints = new byte[HandTints.Length / 256][];
                for (int s = 0; s < tints.Length; s++) { tints[s] = new byte[256]; System.Array.Copy(HandTints, s * 256, tints[s], 0, 256); }
            }
            return state >= 0 && state < tints.Length ? tints[state] : null;
        }
        byte[][] tints;
        /// <summary>Status bits: an empty slot, and the limit below which the member is alive (health bar drawn).</summary>
        public int EmptyBit = 0x8000, AliveBelow = 0x4000;
    }
}
