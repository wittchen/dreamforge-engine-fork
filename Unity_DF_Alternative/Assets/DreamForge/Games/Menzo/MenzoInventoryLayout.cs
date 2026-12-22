// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the inventory screen's places, pictures, strings and colours, in the order the program's functions use
// them. The addresses are the original program's (menzo-code2).
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoInventoryLayout
    {
        /// <summary>The program counts its strings from two bases (INIT entries 36 and 37): the names and the sheet's labels from the first, the rest from the second.</summary>
        internal const int SheetText = 0, PlayText = 820;

        /// <summary>The game's inventory screen layout.</summary>
        [PortedFrom("menzo-code2", "0x00021090, 0x00022134, 0x00022364, 0x00022d38, 0x00022eac, 0x0002361c, 0x000257d8")]
        [NotOriginal(NotOriginalKind.Addition, "the wording before an item's charges is the engine's own")]
        [NotOriginal(NotOriginalKind.Placeholder, "the screen's own song in place of song 2 (Song, SongOver, SongFade) comes with the sound and music")]
        [OriginalBugKept("DF-E266", "session, confirmed by the owner, 22 December 2026: kept, it only looks odd - over an overlay the button of the pack's side stands while the column shows the sheet, " +
                                    "and the sheet's while it shows the pack", "0x0002510c, 0x00025310, 0x00025550")]
        [OriginalBugKept("DF-E267", "session, confirmed by the owner, 22 December 2026: kept - the colours of the sheet's hit points replace colour 0x18, which the font does not have, so they are white; " +
                                    "with the font's own colour more hit points than the maximum would be black", "0x00022364")]
        public static readonly InventoryLayout Layout = new InventoryLayout
        {
            MemberWidth = 0x50, ScreenRows = 0x190,
            Group = 2, ItemGroup = 1,
            ItemPictureEntry = 4,
            SlotColour = 0, SelectedColour = 0x17,
            MagicTint = 5,

            // the description bar (0x2180c, 0x21904)
            BarRow = 0x62, BarRows = 0x10, BarTextRow = 0x65, BarFont = 0,
            BarEntry = 3, BarLeftFrame = 0, BarBorderFrame = -1, BarPlainFrame = 1, BarPlainCount = 3, BarRightFrame = 4,
            BarStep = 8, BarCentre = 0xa0, BarEnd = 0x140,
            DamageString = SheetText + 0x41, AcString = SheetText + 0x43, WeightString = SheetText + 0x40, MaxWeightString = SheetText + 0x44,
            ChargesLabel = "; Charges ", NoWeightLimit = 0x7f, ChargesShownItem = 0x4a,

            // the portrait box (0x22134, 0x3218c)
            PortraitBoxEntry = 0, EmptyColumnEntry = 2,
            NameRow = 2, NameFont = 0, PortraitRow = 0x10, PortraitCol = 3,
            HealthTop = 0x10, HealthLength = 0x50, HealthCol = 0x33, HealthWidth = 4,
            HealthOverColour = 0x17, HealthColour = 0x43, HealthLowColour = 0x57, HealthLow = 0x14,
            EffectsIconEntry = 9, AilmentsIconEntry = 8, IconRow = 0x2a, EffectsIconCol = 0x44, AilmentsIconCol = 0x38,
            StatusTints = new[] { (0x4000, 0), (0x1000, 4), (0x800, 3), (0x400, 5) }, TintEffect = 0x35, EffectTint = 1,

            // the badge (0x220c4)
            LoadEntry = 7, BadgeEntry = 6, BadgeRow = 0x10, LoadCol = 0x44, BadgeCol = 0x38, BadgeTextRow = 0x16, BadgeTextSpan = 0xe, BadgeFont = 1,

            // the pack (0x2361c)
            PackButtonEntry = 5, ButtonRow = 0x43, ButtonCol = 0x38, PackEntry = 0xa, PackRow = 0x128,
            SlotRow = 0x129, SlotRowStep = 0x22, SlotCol = 5, SlotColStep = 0x12, SlotsPerColumn = 4,
            SlotRows = 0x20, SlotCols = 0x10,
            SpellBookItem = 0x34, SpellBookRow = 0x128, SpellBookEntry = 0xb,

            // the sheet (0x22364); it has no button of its own
            SheetFont = 0, SheetTitle1 = SheetText + 0x3d, SheetTitle1Row = 0x126, SheetTitle2 = SheetText + 0x3e, SheetTitle2Row = 0x15b,
            ClassRow = 0x7b, LevelRow = 0x88, LevelString = SheetText + 0x3f, AlignmentRow = 0x95, RaceRow = 0xa2,
            ClassNames = SheetText + 0x18, AlignmentNames = SheetText + 0x20, RaceNames = SheetText + 0xf, SexNames = SheetText + 0x1e,
            AbilityLabels = SheetText + 0x32, AbilityRow = 0xb8, AbilityRowStep = 0xc, AbilityCol = 0xc, CurrentCol = 0x2c, RolledCol = 0x43,
            PercentileScore = 0x12, ScoreColour = 0x17, CurrentScoreColour = 0x45,          // the program names 0x18, which its fonts do not have (DF-E263)
            SheetAcString = SheetText + 0x39, SheetAcRow = 0x104, HpString = SheetText + 0x3c, HpRow = 0x112, HpCentre = 0x28,
            SheetHpOverColour = 0x1b, SheetHpFontColour = 0x18, SheetHpEffective = true,
            XpRowMiddle = 0x145, XpRowStep = 0xb, XpSecondRow = 0x35, XpNameCol = 0x22, XpValueCol = 0x43,

            // the doll (0x22eac)
            DollEntry = 0xf, DollRow = 0x72,
            DollByRace = new[] { new RaceDoll(6, 0xd), new RaceDoll(7, 0xe, wornRow: 0x73), new RaceDoll(8, 0xc, handItem: 0x79) },
            DollBeforePack = true, PackOverDollRaces = new[] { 6, 7, 8 },
            UnshiftedBody = 0xde, HandPictures = new[] { (0x79, -1), (0x1a, 0x31), (0x1c, 0x2f), (8, 1) },
            SmallKey = 0x15, SmallAmulet = 0x13, SmallHead = 0x14, SmallHands = 0x12,
            KeyPictureItem = 6, KeyHandFrame = 1,
            RingRow = 0xf8, Ring0Col = 3, Ring1Col = 0x3d,
            MirrorRight = 0x50, OffHandRight = 0x4f,

            // the container window (0x22d38, 0x242b0)
            LidEntry = 0x16, LidStep = 3, LidRow = 0xc4, BoxEntry = 0x18, BoxStep = 3, BoxRow = 0xce,
            WindowSlotRow = 0xdb, WindowSlotRowStep = 0x22, WindowSlotColStep = 0x12, WindowRows = 100,
            WindowBox = new InventoryBox(0xdb, 0x11f, 5, 0x4d),

            // the clicks (0x257d8)
            SwapCol = 0x10,
            PortraitBox = new InventoryBox(0x10, 0x5f, 3, 0x32),
            ButtonBox = new InventoryBox(0x45, 0x60, 0x39, 0x4d),
            PackBox = new InventoryBox(0x129, 0x18c, 5, 0x4a),
            DollBox = new InventoryBox(0x6e, 0x123, 2, 0x4d),
            LoadBox = new InventoryBox(0x10, 0x27, 0x44, 0x4d),
            AilmentsBox = new InventoryBox(0x2b, 0x40, 0x39, 0x42),
            EffectsBox = new InventoryBox(0x2b, 0x40, 0x44, 0x4d),

            // the overlays (0x2510c, 0x25310, 0x25550)
            OverlayEntry = 1, OverlayRow = 0x72, OverlayRows = 0x11d, OverlayButtonOnSheet = true,
            LineRow = 0x88, LineStep = 0x12, LineIconCol = 7, LineTextRow = 4, LineTextCol = 0x10, LinesShown = 14,
            LineIconGroup = 2, LineIconEntry = 4, EffectFrame = 2, AilmentFrame = 0x3b,
            EffectNames = PlayText, EffectBits = 58,
            AilmentNames = PlayText + 0x79, AilmentBits = new[] { 0x100, 0x200, 0x400, 0x800, 0x1000, 0x10, 8 },
            MaxString = PlayText + 0x3a, CurrentString = PlayText + 0x3b, BandNames = PlayText + 0x3c,
            MaxRow = 0x88, CurrentRow = 0x96, LoadValueCol = 0x45, BandRow = 0xa4, BandCol = 6, BandSpan = 0x3c,

            // the documents (0x3b72c); the captions from INIT entry 40
            DocumentGroup = 9, DocumentEntry = 0, DocumentCentreRow = 0x84, DocumentCentreCol = 0xa0,
            CaptionStrings = 1045, CaptionStep = 0x12,

            // the loop (0x25aa8, 0x22310)
            DropKey = 0x44, DropColumn = 0x80, MageScrollEvent = 0x3a,
        };
    }
}
