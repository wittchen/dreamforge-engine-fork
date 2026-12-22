// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's inventory screen layout (revenloft-re src/game/ui/inventory.c, inventory_data.c): the places,
// pictures, strings and colours of the inventory functions, in the order they appear there.
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdInventoryLayout
    {
        /// <summary>The game's inventory screen layout.</summary>
        public static readonly InventoryLayout Layout = new InventoryLayout
        {
            MemberWidth = 0x50, ScreenRows = 0x190,
            Group = 2, ItemGroup = 1,
            ItemPictureEntry = 1,                                                      // gamedata.c: res_base_item_icons
            SlotColour = 0, SelectedColour = 0x1a,                                     // inventory_redraw_member
            MagicTint = 5,                                                             // inventory_draw_item_icon: g_status_tint_5

            // inventory_draw_title_bar, inventory_describe_item, inventory_data.c g_charges_label
            BarRow = 0x62, BarRows = 0x10, BarTextRow = 0x65, BarFont = 1,
            BarEntry = 3, BarLeftFrame = 0, BarBorderFrame = 1, BarPlainFrame = 2, BarPlainCount = 3, BarRightFrame = 5,
            BarStep = 8, BarCentre = 0xa0, BarEnd = 0x140,
            DamageString = 0x3e, AcString = 0x40, WeightString = 0x3d, MaxWeightString = 0x41,
            ChargesLabel = "; CHARGES: ", NoWeightLimit = 0x7f, ChargesShownItem = 0x4a,

            // inventory_draw_portrait_box
            PortraitBoxEntry = 0, EmptyColumnEntry = 2,
            NameRow = 2, NameFont = 1, PortraitRow = 0x10, PortraitCol = 3,
            HealthTop = 0x10, HealthLength = 0x50, HealthCol = 0x2f, HealthWidth = 4,
            HealthOverColour = 0x1b, HealthColour = 0x43, HealthLowColour = 0x57, HealthLow = 0x14,
            EffectsIconEntry = 0x13, AilmentsIconEntry = 0x12, IconRow = 0x2a, EffectsIconCol = 0x44, AilmentsIconCol = 0x38,

            // inventory_draw_ac_badge
            LoadEntry = 0x11, BadgeEntry = 0x10, BadgeRow = 0x10, LoadCol = 0x44, BadgeCol = 0x38, BadgeTextRow = 0x16, BadgeTextSpan = 0xe, BadgeFont = 0,

            // inventory_draw_pack_grid
            PackButtonEntry = 1, ButtonRow = 0x45, ButtonCol = 0x38, PackEntry = 4, PackRow = 0x128,
            SlotRow = 0x129, SlotRowStep = 0x22, SlotCol = 5, SlotColStep = 0x12, SlotsPerColumn = 4,
            SlotRows = 0x20, SlotCols = 0x10,
            SpellBookItem = 0xa6, SpellBookRow = 0x127,

            // inventory_draw_character_sheet
            SheetButtonEntry = 0x24,
            SheetFont = 1, SheetTitle1 = 0x3a, SheetTitle1Row = 0x126, SheetTitle2 = 0x3b, SheetTitle2Row = 0x15b,
            ClassRow = 0x7b, LevelRow = 0x88, LevelString = 0x3c, AlignmentRow = 0x95, RaceRow = 0xa2,
            ClassNames = 0x15, AlignmentNames = 0x1d, RaceNames = 0xf, SexNames = 0x1b,
            AbilityLabels = 0x2f, AbilityRow = 0xb8, AbilityRowStep = 0xc, AbilityCol = 0xc, CurrentCol = 0x2c, RolledCol = 0x43,
            PercentileScore = 0x12, ScoreColour = 0x1b, CurrentScoreColour = 0x45,
            SheetAcString = 0x36, SheetAcRow = 0x104, HpString = 0x39, HpRow = 0x112, HpCentre = 0x28,
            XpRowMiddle = 0x145, XpRowStep = 0xb, XpSecondRow = 0x35, XpNameCol = 0x22, XpValueCol = 0x43,

            // inventory_draw_paper_doll
            DollEntry = 5, DollRow = 0x72,
            SmallKey = 0x15, SmallAmulet = 0x13, SmallHead = 0x14, SmallHands = 0x12,
            KeyPictureItem = 6, KeyHandFrame = 1,
            RingRow = 0xf8, Ring0Col = 3, Ring1Col = 0x3d,
            MirrorRight = 0x50, OffHandRight = 0x4f,

            // inventory_draw_open_container, inventory_open_container_anim, inventory_panel_click
            LidEntry = 0x14, LidStep = 2, LidRow = 0xc4, BoxEntry = 9, BoxStep = 1, BoxRow = 0xce,
            WindowSlotRow = 0xdb, WindowSlotRowStep = 0x22, WindowSlotColStep = 0x12, WindowRows = 100,
            WindowBox = new InventoryBox(0xdb, 0x11f, 5, 0x4d),

            // inventory_panel_click
            SwapCol = 0x10,
            PortraitBox = new InventoryBox(0x10, 0x5f, 3, 0x32),
            ButtonBox = new InventoryBox(0x45, 0x60, 0x39, 0x4d),
            PackBox = new InventoryBox(0x129, 0x18c, 5, 0x4a),
            DollBox = new InventoryBox(0x6e, 0x123, 2, 0x4d),
            LoadBox = new InventoryBox(0x10, 0x27, 0x44, 0x4d),
            AilmentsBox = new InventoryBox(0x2b, 0x40, 0x39, 0x42),
            EffectsBox = new InventoryBox(0x2b, 0x40, 0x44, 0x4d),

            // inventory_show_effects, inventory_show_load, inventory_show_ailments
            OverlayEntry = 0x25, OverlayRow = 0x73, OverlayRows = 0x11d,
            LineRow = 0x88, LineStep = 0x12, LineIconCol = 7, LineTextRow = 4, LineTextCol = 0x10, LinesShown = 14,
            LineIconEntry = 0x4d, EffectFrame = 2, AilmentFrame = 0x1c,
            EffectNames = 0x24c, EffectBits = 26, AilmentNames = 0x28d, AilmentBits = new[] { 0x100, 0x200, 0x400, 0x800, 0x1000 },
            MaxString = 0x266, CurrentString = 0x267, BandNames = 0x268, MaxRow = 0x88, CurrentRow = 0x96, LoadValueCol = 0x45,
            BandRow = 0xa4, BandCol = 6, BandSpan = 0x3c,

            // inventory_loop, inventory_show_item_cursor
            DropKey = 0x44, DropColumn = 0x80,
            MageScrollEvent = 0x3a,

            // item_read_document, item_read_with_glass, ui_magnifier_run (src/game/items/use.c)
            DocumentGroup = 9, DocumentEntry = 0xc, DocumentCentreRow = 0x84, DocumentCentreCol = 0xa0,
            CaptionStrings = 0x360, CaptionStep = 0x12, CaptionFont = 3, WideCaptionFont = 4, WideCaptions = new[] { 2, 5 },
            MapDocument = 5,
            MapMarkFlags = new[] { 0, 1, 2, 3 }, MapMarkRows = new[] { 3, 4, 0x81, 0x10d }, MapMarkCols = new[] { 0x26, 0x5c, 0x1b, 0x37 },
            MapMarkEntries = new[] { 0x1b, 0x1c, 0x1d, 0x1e },
            GlassBackground = 0, GlassFont = 4, GlassTintedFont = 3, GlassTint = 5,
            LensRows = 0x28, LensCols = 0x64, LensColAlign = 4, LensFrameEntry = 0x4c, LensFrameRow = -7, LensFrameCol = -0x1d,
        };
    }
}
