// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the inventory screen's places, pictures, strings and colours, in the order the program's functions use
// them, the rule of its one container that watches where the party stands, and the numbers of writing a scroll into the
// spell book. The addresses are the original program's (prophet-code2).
using System.Linq;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetInventoryLayout
    {
        /// <summary>The program counts its strings from two bases: the names and the sheet's labels from the first, the lines of play from the second.</summary>
        public const int SheetText = 0, PlayText = 1098;

        /// <summary>The game's inventory screen layout.</summary>
        [PortedFrom("prophet-code2", "0x000254d0, 0x00025d9c, 0x00025e0c, 0x00025e50, 0x00025e94, 0x000260ac, 0x00026b24, 0x00026c9c, 0x00027598, 0x00029e34, 0x00044048")]
        [NotOriginal(NotOriginalKind.Addition, "the wording before an item's charges is the engine's own")]
        [NotOriginal(NotOriginalKind.Placeholder, "the document fields come with the reading of documents")]
        [OriginalBug("DF-E357", "the container window stands five rows higher than in the game before, but the click still counted its rows from the old place: the top of the lower row of slots took from the upper one",
                     "Thomas, 22.12.2026: a click takes the slot it is on", "0x000285cc")]
        [OriginalBug("DF-E263", "the current scores' colour was given to the sheet in place of a colour its fonts do not have, so current and rolled scores were both white",
                     "Thomas, 22.12.2026: the current scores are yellow, as the bar of hit points; the colour meant, that of the game before, is a dark brown here and hard to read", "0x000260ac")]
        [OriginalBugKept("DF-E267", "session, 22 December 2026, as decided for Menzoberranzan: the colours of the sheet's hit points replace a colour the font does not have, so they are white", "0x000260ac")]
        public static readonly InventoryLayout Layout = new InventoryLayout
        {
            MemberWidth = 0x50, ScreenRows = 0x190,
            Group = 2, ItemGroup = 1,
            ItemPictureEntry = 4,
            SlotColour = 0, SelectedColour = 0x8e,
            MagicTint = 5,

            // the description bar (0x254d0, 0x255ec)
            BarRow = 0x5d, BarRows = 0x10, BarTextRow = 0x60, BarFont = 0, BarOverColumn = true,
            BarEntry = 4, BarLeftFrame = 0, BarBorderFrame = -1, BarPlainFrame = 2, BarPlainCount = 3, BarRightFrame = 5, BarEndPieces = 2,
            BarStep = 8, BarCentre = 0xa0, BarEnd = 0x140,
            DamageString = SheetText + 0x43, AcString = SheetText + 0x45, WeightString = SheetText + 0x42, MaxWeightString = SheetText + 0x46,
            ChargesLabel = "; Charges ", NoWeightLimit = 0x7f, ChargesShownItem = 0x4a,

            // the portrait box (0x25e94, 0x3b85c); the button and the pack's grid are part of its two pictures
            PortraitBoxEntry = 0, SheetPortraitBoxEntry = 1, EmptyColumnEntry = 3,
            NameRow = 2, NameFont = 0, PortraitRow = 0x10, PortraitCol = 2,
            HealthTop = 0x10, HealthLength = 0x50, HealthCol = 0x32, HealthWidth = 4,
            HealthOverColour = 0x0f, HealthColour = 0xef, HealthLowColour = 0xb5, HealthLow = 0x14,
            WaterCol = 0x31, WaterWidth = 1, WaterColour = 0xe4, WaterFull = ProphetItems.HoursOfWater,
            EffectsIconEntry = 8, AilmentsIconEntry = 7, NoIconEntry = 0x5e, IconRow = 0x2a, EffectsIconCol = 0x43, AilmentsIconCol = 0x38,
            StatusTints = new[] { (0x4000, 0), (0x2000, 0), (0x1000, 4), (0x800, 3), (0x400, 5), (0x200, 4), (0x100, 6), (8, 5), (4, 1) }, BlindTint = 1, BlindBefore = 8, BlindStatus = ProphetCombat.StatusBlinded,
            TintEffect = 0x35, MoreTintEffects = new[] { 5, 9 }, EffectTint = 1,

            // the badge (0x25d9c)
            LoadEntry = 6, BadgeEntry = 5, BadgeRow = 0x11, LoadCol = 0x43, BadgeCol = 0x38, BadgeTextRow = 0x16, BadgeTextCol = 0x37, BadgeTextSpan = 0xf, BadgeFont = 1,

            // the pack (0x27598)
            SlotRow = 0x129, SlotRowStep = 0x22, SlotCol = 5, SlotColStep = 0x12, SlotsPerColumn = 4,
            SlotRows = 0x20, SlotCols = 0x10,
            SpellBookItem = ProphetItems.SpellBook, SpellBookRow = 0x123, SpellBookEntry = 0xf,

            // the sheet (0x260ac)
            SheetFont = 0, SheetTitle1 = SheetText + 0x3f, SheetTitle1Row = 0x126, SheetTitle2 = SheetText + 0x40, SheetTitle2Row = 0x15b,
            ClassRow = 0x7b, LevelRow = 0x88, LevelString = SheetText + 0x41, AlignmentRow = 0x95, RaceRow = 0xa2,
            ClassNames = SheetText + 0x1a, AlignmentNames = SheetText + 0x22, RaceNames = SheetText + 0xf, SexNames = SheetText + 0x20,
            AbilityLabels = SheetText + 0x34, AbilityRow = 0xb8, AbilityRowStep = 0xc, AbilityCol = 0xc, CurrentCol = 0x2c, RolledCol = 0x43,
            PercentileScore = 0x12, ScoreColour = 0x0f, CurrentScoreColour = 0xef,          // the program names 0x18, which its fonts do not have, and 0x45 (DF-E263)
            SheetAcString = SheetText + 0x3b, SheetAcRow = 0x104, HpString = SheetText + 0x3e, HpRow = 0x112, HpCentre = 0x28,
            SheetHpNormalColour = 0x43, SheetHpOverColour = 0x1b, SheetHpFontColour = 0x18, SheetHpEffective = true,
            XpRowMiddle = 0x145, XpRowStep = 0xb, XpSecondRow = 0x35, XpNameCol = 0x22, XpValueCol = 0x43,
            OwnSheetRace = 6, OwnSheetName = 0, XpNone = 0xfffffffe, NoNextLevelRace = ProphetItems.WrappedRace, XpNoneText = "--------",

            // the doll (0x26c9c)
            DollEntry = 0xb, DollRow = 0x64, DollSexStep = 2, DollSmallStep = 1, WornRow = 0x6c,
            DollByRace = new[]
            {
                new RaceDoll(ProphetItems.WrappedRace, 0x2a, bodyEntry: 0x2b),
                new RaceDoll(ProphetItems.AnimalRace, 0x29, bodyEntry: 0x2c, keyItem: 0xd1, keyRow: 0x79, keyCol: -2),
            },
            PackOverDollRaces = new[] { ProphetItems.WrappedRace }, SpellBookRowOverDoll = 0x128,       // that doll covers the book drawn before it
            HandPictures = new[] { (0xc, 0x23), (0xe, 0x21), (8, 1), (0x162, 1) }, HandTintByItem = true,
            SmallKey = 0x12, SmallAmulet = 0x13, SmallHead = 0x13, SmallHands = 0x12,
            KeyPictureItem = 6, KeyHandFrame = 1,
            RingRow = 0xf6, Ring0Col = 5, Ring1Col = 0x3a, RingsOverHands = true,
            RingHandsEntry = 9, RingHandsRow = 0xe9, RingHand0Col = 4, RingHand1Col = 0x33, NoRingHandsRace = ProphetItems.WrappedRace,
            MirrorRight = 0x4f, OffHandRight = 0x4f,

            // the container window (0x26b24, 0x285cc)
            LidEntry = 0x12, LidStep = 3, LidRow = 0xbf, BoxEntry = 0x14, BoxStep = 3, BoxRow = 0xc9,
            WindowSlotRow = 0xd6, WindowSlotRowStep = 0x22, WindowSlotColStep = 0x12, WindowRows = 100,
            WindowBox = new InventoryBox(0xd5, 0x119, 5, 0x4d), ContainerOpens = VesselOpens, WindowJoins = true,

            // the clicks (0x29e34, 0x28c28)
            RenameBox = new InventoryBox(0, 0xf, 0, 0x4f), NameLength = 12,
            SwapBox = new InventoryBox(0x10, 0x5f, 3, 0x32), PortraitBox = InventoryBox.None,       // the portrait itself is the swap
            ButtonBox = new InventoryBox(0x45, 0x60, 0x39, 0x4d),
            PackBox = new InventoryBox(0x129, 0x18c, 5, 0x4a),
            DollBox = new InventoryBox(0x6e, 0x123, 2, 0x4d),
            LoadBox = new InventoryBox(0x10, 0x27, 0x44, 0x4d),
            AilmentsBox = new InventoryBox(0x2b, 0x40, 0x39, 0x42),
            EffectsBox = new InventoryBox(0x2b, 0x40, 0x44, 0x4d),
            KeySlotFirstCol = 0x1a, NoHandsRace = ProphetItems.WrappedRace, DrinkRedrawsAll = true,

            // the overlays (0x2953c, 0x29794, 0x299f4)
            OverlayEntry = 2, OverlayRow = 0x72, OverlayRows = 0x11d,
            LineRow = 0x88, LineStep = 0x12, LineIconCol = 7, LineTextRow = 4, LineTextCol = 0x10, LinesShown = 14,
            LineIconGroup = 2, LineIconEntry = 0xa, EffectFrame = 0, AilmentFrame = 0x3a,
            EffectNames = PlayText, EffectBits = 58,
            AilmentNames = PlayText + 0x79, AilmentBits = new[] { 0x100, 0x200, 0x400, 0x800, 0x1000, 8, 0x10 },
            MaxString = PlayText + 0x3a, CurrentString = PlayText + 0x3b, BandNames = PlayText + 0x3c,
            MaxRow = 0x88, CurrentRow = 0x96, LoadValueCol = 0x45, BandRow = 0xa4, BandCol = 6, BandSpan = 0x3c,

            // the sounds (0x27ebc, 0x285cc, 0x27374, 0x27498)
            SwapSound = 0x53, WindowSound = 0x50, WindowSoundItems = Enumerable.Range(0x151, 9).Append(2).ToArray(),

            // the loop (0x2a160)
            DropKey = 0x44, DropColumn = 0x80,
        };

        // The vessel, the level and cells where it stays shut, and the two flags of the story its first opening sets.
        const int Vessel = 0xd6, ShutLevel = 0x28, FirstCol = 0x1c, LastCol = 0x1f, FirstRow = 0x2a, LastRow = 0x2d, OpenedFlag = 0x31, StoryFlag = 0x71;

        /// <summary>One container stays shut in one place of one level, with a beep; anywhere else it opens, and the first time the story hears of it.</summary>
        [PortedFrom("prophet-code2", "0x000278fc, 0x000285cc")]
        [OriginalBugKept("DF-E365", "session, 22 December 2026: kept, as opening it is what the story waits for - the two flags stand after any try, even when nothing goes in or something is taken out", "0x000278fc, 0x000285cc")]
        static bool VesselOpens(GameState g, int container)
        {
            if (container != Vessel) return true;
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            if (g.Level == ShutLevel && col >= FirstCol && col <= LastCol && row >= FirstRow && row <= LastRow)
            {
                g.Events.Post(GameEventKind.Beep);
                return false;
            }
            if (g.TestQuestFlag(OpenedFlag) == 0)
            {
                g.SetQuestFlag(OpenedFlag);
                g.SetQuestFlag(StoryFlag);
            }
            return true;
        }

        /// <summary>
        /// Writing a scroll into the spell book: the first and last scroll of each level, and the most spells a level of the
        /// book takes; and the tables a new party's books are opened and cut by, the rule book's. For <see cref="WorldRules.Spells"/>, which the stage of the spells fills with the rest.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00027bb4, 0x00082bfb, 0x00082c1c, 0x00082ccc, 0x00082d6c, 0x00082e0c, 0x00082edc, 0x00082efc")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the messages is the engine's own")]
        public static readonly SpellTables Scribing = new SpellTables
        {
            MageSlots = StrahdSpells.Tables.MageSlots, ClericSlots = StrahdSpells.Tables.ClericSlots, PaladinSlots = StrahdSpells.Tables.PaladinSlots,
            MageMaxLevelByInt = StrahdSpells.Tables.MageMaxLevelByInt, PriestBonusByWis = StrahdSpells.Tables.PriestBonusByWis,
            PriestSpellsPerLevel = new[] { 11, 8, 7, 6, 5, 3, 0, 0 }, MageSpellsPerLevel = new[] { 12, 12, 13, 7, 4, 7, 0, 0 }, PriestBase = 0x90, TurnsUndead = false, LayOnHands = 0x6e,
            MageScrollFirst = 0xdc, MageScrollLast = 0x112, NameBase = 0x47, ScribeMessageTicks = 0x36,
            ScrollRanges = new[] { new[] { 0xe7, 0xdc }, new[] { 0xf3, 0xe8 }, new[] { 0x100, 0xf4 }, new[] { 0x107, 0x101 }, new[] { 0x10b, 0x108 }, new[] { 0x112, 0x10c } },
            MageMaxSpellsByInt = MenzoSpells.Tables.MageMaxSpellsByInt,
            NotUnderstood = MenzoSpells.Tables.NotUnderstood, Scribed = MenzoSpells.Tables.Scribed, AlreadyKnown = MenzoSpells.Tables.AlreadyKnown,
        };
    }
}
