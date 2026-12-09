// SPDX-License-Identifier: GPL-3.0-only
// Ravenloft: Strahd's Possession (1994). Sizes from docs/formats/levels.md and images.md.
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdsPossession
    {
        /// <summary>
        /// The play screen. RES0 entries are INIT entry 0 (the HUD base, 15) plus the original's offsets:
        /// revenloft-re src/app/code2/main.c (view_redraw_screen: halves base + 1 and + 2 per set x 3),
        /// src/game/ui/hud.c (hud_draw_view_frame: pieces base + 3 per set x 3, positions src/app/code2/main_data.c;
        /// hud_draw_party_panels, hud_draw_hand_button), src/game/ui/spellpanel.c (hud_draw_caster_icon),
        /// src/game/level/levelenv.c (palette set per level), src/engine/gfx/cursor.c (cursors base + 0x2F).
        /// Checked in dotnet/DreamForge.Tests/StrahdScreenTests.cs. Defined before Profile, which uses it.
        /// </summary>
        static readonly PlayScreenLayout StrahdScreen = new PlayScreenLayout
        {
            Group = 0, Entry = 16, SecondHalfEntry = 17, SecondHalfY = 200, SetStride = 3, ShiftColours = false,
            PaletteSetByLevel = new[] { 4, 4, 4, 2, 2, 3, 3, 2, 4, 2, 3, 3, 2, 2, 2, 4, 4, 4, 3, 4, 3, 3, 4, 3, 3, 4, 4, 3, 2, 0, 3, 4, 4 },
            SeeThroughColour = 254,
            PortraitBoxes = new[]
            {
                new ScreenBox(4, 312, 48, 80), new ScreenBox(57, 312, 48, 80),
                new ScreenBox(215, 312, 48, 80), new ScreenBox(268, 312, 48, 80),
            },
            ViewPiecesEntry = 18,
            ViewPieces = new[] { (32, 4), (32, 62), (32, 93), (32, 182), (32, 199), (32, 256),
                                 (256, 4), (283, 55), (285, 93), (285, 181), (286, 199), (275, 255) },
            Strip = new PartyStripLayout
            {
                Columns = new[] { 0, 53, 211, 264 }, Top = 275,
                EmptyEntry = 31, BackgroundEntry = 51, CasterEntry = 46, BareHandEntry = 60,
                // caster kind: 1 priest, 2 mage, 3 both, 4 paladin (include/codes.h CASTER_*)
                CasterIcons = new[] { -1, 1, 0, 2, 3 },
                // per sex, the faces drawn with the other bare hand (src/game/ui/panstate.c)
                BareHandMask = new[] { 0x88000, 0x80100 },
            },
            CursorEntry = 62,
        };

        public static readonly GameProfile Profile = new GameProfile
        {
            Key = "strahd",
            Levels = new LevelLayout { HeaderSize = 0x2A4, RecordSize = 10, CountsOffset = 0x28A, HeaderFormat = LevelHeaderFormat.TextureTables, Doors = DoorStyle.SplitSideways, ObjectRules = CellObjectRules.Ported, ExitTarget = ExitTargetFields.ExtraArgs, Decals = new DecalRule { KindNeedingFlag = 3, KindFlag = 0x08, TextureBaseInitEntry = 7 },
                                  EmptyFaces = EmptyFaceFill.GroundToHorizon },
            Textures = new TextureLayout { TextureType = 6, ShapeType = 7, WallHeight = 128, WallHeightPrefix = false, TileStatedSize = 4096,
                                          TexturesAcrossFace = 1 },
            // NPCS.DAT: 0x45-byte records (revenloft-re include/records.h, struct monster_type).
            NpcTypes = new NpcTypeLayout { RecordSize = 0x45, ShapeBaseAt = 0x14, HeightAt = -1, RadiusAt = 0x16, ViewsAt = 0x18,
                                           FramesAt = 0x19, WaitAt = 0x25, SequenceAt = 0x29, FlagsAt = 0x35 },
            // INIT entries 3-5 and the fixture table after the 18 entries (revenloft-re src/res/gamedata.c).
            Init = new GameInitLayout { NpcShapeBaseAt = 0x06, ObjectShapeBaseAt = 0x08, ItemShapeBaseAt = 0x0A, ObjectTypeCountAt = 0x24,
                                        ObjectTypeRecordSize = 7, ObjectBlockRadiusAt = 2, ObjectLightAt = 6, ObjectStackHeightAt = -1,
                                        ObjectHeightOffsetAt = -1, HasWallSets = false },
            // revenloft-re src/engine/view/sprscale.c, vmath.c, sprites.c; checked in dotnet/DreamForge.Tests/StrahdSpriteTests.cs.
            // Strahd (NPC type 8) is drawn in two layers by his own code and is absent at the start of the game.
            Sprites = new SpriteLayout { CanvasHeight = 128, PixelTexels = 7f / 8f, FootTexels = 2, TowardsCamera = 1f / 8f,
                                         Views = SpriteViewRule.Original, EmptyViewShowsNothing = true, Animate = true,
                                         TwoLayerFirst = 0x3C, TwoLayerLast = 0x43, NpcTypesNotDrawn = new[] { 8 }, StillObjectType = 0x54,
                                         FloorItemReplaced = 0x54, FloorItemReplacement = 0x58 },
            // SAVE.DAT: revenloft-re include/save_fmt.h, src/res/save_fmt.c (save_fmt_read); the record: include/records.h
            // (struct party_member), src/res/record_fmt.c. x is the column and is stored before y. Checked in
            // dotnet/DreamForge.Tests/StrahdSaveTests.cs on the quick-start save.
            Saves = new SaveLayout { RecordSize = 0x248, PartyOffset = 0x77, BuiltIns = 10, Tail = 0x10,
                                     LevelAt = 0x52, XAt = 0x56, YAt = 0x5A, AngleAt = 0x5E,
                                     Thac0At = 0x10A, CasterAt = 0x131, TempHpAt = 0x113, AbsorbAt = 0x1EA },
            // T lists counted in the file (human ... elf, fighter ... thief); portraits: INIT entry 2 (336), 23 per sex
            // and 46 on for a possessed member (status 0x100), revenloft-re src/game/ui/hud.c (hud_draw_party_panels).
            Text = new CharacterTextLayout { PortraitEntry = 336, PortraitPerSex = 23, PossessedBit = 0x100, PossessedOffset = 46,
                                             Race = 15, RaceCount = 6, Class = 21, Sex = 27, Alignment = 29, AbilityLabels = 47,
                                             ArmourClassLabel = 54, HitPointsLabel = 57, TotalXpLabel = 58 },
            Screen = StrahdScreen,
            // The character screen's RES2 pictures and the RES0 portrait effects are M's; S's are not mapped.
            HasCharacterScreenArt = false,
        };

    }
}
