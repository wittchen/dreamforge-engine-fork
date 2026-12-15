// SPDX-License-Identifier: GPL-3.0-only
// Ravenloft: Strahd's Possession (1994). Sizes from docs/formats/levels.md and images.md.
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdsPossession
    {
        static ClickArea Hand(int x, int member, int hand) => new ClickArea(new ScreenBox(x, 276, 16, 32), ScreenAction.Hand, member, hand);
        static ClickArea Caster(int x, int member) => new ClickArea(new ScreenBox(x, 276, 15, 32), ScreenAction.Caster, member);
        static ClickArea Portrait(int x, int member) => new ClickArea(new ScreenBox(x, 312, 48, 80), ScreenAction.Portrait, member);
        static MoveZone Zone(int x0, int y0, int x1, int y1, Move m, int intent, int sense) =>
            new MoveZone(new ScreenBox(x0, y0, x1 - x0 + 1, y1 - y0 + 1), m, intent, sense);

        /// <summary>
        /// The play screen's controls, from revenloft-re (which writes them as row, column; here x = column, y = row,
        /// edges included): the click areas g_click_boxes in their order (src/game/world/interact_data.c, used by
        /// interact_click in src/game/world/interact.c); the movement panel's zones g_move_panel_zones and the view's
        /// zones g_view_click_zones (src/engine/input/mouse_data.c, used by mouse_click_move in src/game/ui/movepanel.c;
        /// the axes in src/app/code2/main.c); the menu opens when the pointer reaches row 0 (src/engine/input/mouse.c,
        /// src/game/ui/menu.c game_menu); over something to use or talk to the cursor is picture 1 (src/engine/gfx/cursor.c).
        /// Checked in dotnet/DreamForge.Tests/StrahdControlsTests.cs. Defined before StrahdScreen, which uses it.
        /// </summary>
        static readonly PlayScreenControls StrahdControls = new PlayScreenControls
        {
            Areas = new[]
            {
                new ClickArea(new ScreenBox(32, 4, 256, 256), ScreenAction.View),
                Hand(4, 0, 0), Caster(21, 0), Hand(37, 0, 1), Portrait(4, 0),
                Hand(57, 1, 0), Caster(74, 1), Hand(90, 1, 1), Portrait(57, 1),
                Hand(215, 2, 0), Caster(232, 2), Hand(248, 2, 1), Portrait(215, 2),
                Hand(268, 3, 0), Caster(285, 3), Hand(301, 3, 1), Portrait(268, 3),
                new ClickArea(new ScreenBox(52, 312, 5, 80), ScreenAction.SpellBar, -1, 0),
                new ClickArea(new ScreenBox(263, 312, 5, 80), ScreenAction.SpellBar, -1, 1),
                new ClickArea(new ScreenBox(140, 275, 40, 15), ScreenAction.StepToggle),   // the compass window
                new ClickArea(new ScreenBox(126, 292, 70, 100), ScreenAction.MovePanel),
            },
            PanelZones = new[]
            {
                Zone(149, 292, 171, 324, Move.Forward, 3, -1),   // double arrow: forward, starting faster in the original
                Zone(126, 309, 148, 341, Move.TurnLeft, 1, -1),
                Zone(172, 309, 194, 341, Move.TurnRight, 1, 1),
                Zone(149, 325, 171, 357, Move.Forward, 0, -1),
                Zone(126, 342, 148, 373, Move.StrafeLeft, 2, -1),
                Zone(172, 342, 194, 373, Move.StrafeRight, 2, 1),
                Zone(149, 358, 171, 389, Move.Back, 0, 1),
            },
            // thirds of the view; the left column starts at 17 because a held pointer may slide over the frame
            ViewZones = new[]
            {
                Zone(17, 4, 116, 88, Move.ForwardTurnLeft, 4, -1), Zone(117, 4, 202, 88, Move.Forward, 0, -1), Zone(203, 4, 287, 88, Move.ForwardTurnRight, 4, 1),
                Zone(17, 88, 116, 174, Move.TurnLeft, 1, -1), Zone(203, 88, 287, 174, Move.TurnRight, 1, 1),
                Zone(17, 175, 116, 259, Move.StrafeLeft, 2, -1), Zone(117, 175, 202, 259, Move.Back, 0, 1), Zone(203, 175, 287, 259, Move.StrafeRight, 2, 1),
            },
            MenuEdgeRow = 0,
            UseCursor = 1,
        };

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
            // HUD base + 0x2C: a 232 x 14 band, 192 columns = 360 degrees (src/engine/gfx/misc.c view_draw_compass,
            // window 276-289 x 140-179 after the clip's rounding to groups of four columns).
            Compass = new CompassLayout { Entry = 59 },
            Controls = StrahdControls,
        };

        /// <summary>
        /// The 3D view: projection, eye height and eye distance from SINTAB (revenloft-re src/res/sintab.c,
        /// src/engine/view/raycast.c, vmath.c); floor and ceiling per screen row as the original draws them
        /// (src/engine/view/frame.c, floor.c) with the shading of src/engine/view/sky.c. The tables are the program's:
        /// g_light_level_scale and g_hour_darkness (src/engine/view/sky_data.c), the light and boost each level
        /// without a sky sets (g_level_env, src/game/level/levelenv.c); textures count from INIT entry 7
        /// (*g_view_scene.res_base_textures). docs/formats/sintab.md. Defined before Profile, which uses it.
        /// </summary>
        static readonly ViewLayout StrahdView = new ViewLayout
        {
            ProjectionFromSintab = true,
            OriginalBackdrop = true,
            TextureBaseInitEntry = 7,
            LightLevelScale = new[] { 9, 9, 8, 7, 7, 6, 6, 6, 5, 5, 5 },
            HourDarkness = new[] { 10, 10, 10, 10, 10, 10, 10, 9, 8, 7, 5, 4, 2, 1, 0, 1, 2, 4, 5, 7, 8, 9, 10, 10 },
            AmbientByLevel = new[] { 10, 10, 10, 10, 10, 10, 10, 10, 0, 10, 10, 0, 10, 10, 10, 10, 0, 0, 0, 10, 10, 10, 0, 0, 0, 0, 0, 10, 10, 10, 10, 0, 10 },
            BoostByLevel = new[] { 3, 3, 3, 3, 3, 3, 3, 3, 0, 3, 3, 0, 3, 3, 3, 3, 0, 0, 0, 3, 3, 3, 0, 0, 0, 0, 0, 3, 3, 3, 3, 0, 3 },
            // revenloft-re src/engine/view/frame.c (ceiling byte 0x2C), src/app/code2/main_data.c (g_sky_fill_by_light), sky_data.c
            // (g_hour_sun_angle, g_hour_sun_row), include/codes.h (SKY_PIC_SUN).
            SkyColourCeiling = 0x2C,
            SkyFillByLight = new[] { 0x2B, 0x2B, 0x2A, 0x29, 0x28, 0x27, 0x26, 0x25, 0x24, 0x24, 0x24 },
            HourSunAngle = new[] { 0x2D, 0x2D, 0x2D, 0xE1, 0xE1, 0xE1, 0xE1, 0, 0, 0, 0, 0, 0, 0, 0, 0xB4, 0xB4, 0xB4, 0xB4, 0xB4, 0xB4, 0xB4, 0x2D, 0x2D },
            HourSunRow = new[] { 0x19, -0x16, -0x46, -0x16, 0x19, 0x49, 0x78, 0x78, 0x5D, 0x42, 0x27, 0xC, -0xF, -0x2A, -0x46, -0x2A,
                                 -0xF, 0xC, 0x27, 0x42, 0x5D, 0x78, 0x78, 0x49 },
            SunPicture = 0x18,
            SkyPictures = "RES8",
            // Walls darkened by their drawn size; RES4 0x242-0x24D take the nearest shade (raycast.c draw_run).
            ShadeWalls = true, UnshadedWallFirst = 0x242, UnshadedWallLast = 0x24D,
        };

        /// <summary>
        /// The click rules' tables: g_switch_tables (revenloft-re src/game/world/swtables.c: switch areas as texture, column
        /// u0..u1, row v0..v1; door and switch sounds per wall type; the lock textures sharing one keyhole), the keyholes
        /// and constants of interact_click_lock and the messages of interact_toggle_step_mode (src/game/world/interact.c,
        /// interact_data.c). Defined before Profile, which uses it.
        /// </summary>
        static readonly ClickTables StrahdClicks = new ClickTables
        {
            SwitchHits = new[]
            {
                new TextureArea(0x64, 28, 26, 39, 37), new TextureArea(0xd1, 16, 45, 26, 69), new TextureArea(0xd7, 0, 84, 8, 104),
                new TextureArea(0x142, 28, 26, 39, 37), new TextureArea(0x149, 28, 26, 39, 37), new TextureArea(0x14d, 28, 27, 37, 38),
                new TextureArea(0x153, 28, 26, 39, 37), new TextureArea(0x155, 4, 40, 16, 60), new TextureArea(0x157, 28, 20, 38, 81),
                new TextureArea(0x169, 28, 75, 38, 95), new TextureArea(0x16b, 28, 26, 39, 37), new TextureArea(0x17e, 5, 64, 15, 88),
                new TextureArea(0x180, 28, 26, 39, 37), new TextureArea(0x189, 28, 26, 39, 58), new TextureArea(0x18e, 0, 78, 10, 103),
                new TextureArea(0x1bd, 29, 29, 39, 69), new TextureArea(0x240, 16, 70, 28, 85),
            },
            SwitchSounds = new[]
            {
                (0x64, 3), (0xd7, 3), (0x142, 3), (0x149, 3), (0x14d, 3), (0x153, 3), (0x155, 3), (0x16b, 3), (0x180, 3), (0x18e, 3),
                (0xd1, 4), (0x169, 4), (0x240, 4), (0x157, 5), (0x17e, 5), (0x189, 5), (0x1bd, 5),
            },
            SwitchSoundDefault = 3,
            DoorSounds = new[]
            {
                (0x195, 14), (0x20, 15), (0x9c, 15), (0x119, 16), (0x130, 16), (0x2e, 17), (0x3c, 17), (0xb5, 17), (0xb7, 17),
                (0xeb, 17), (0xf0, 17), (0x1cc, 17), (0x122, 17), (0x193, 17), (0x1c2, 17), (0x1c4, 17), (0x1c6, 17), (0x1c8, 17),
                (0x1ca, 17), (0x134, 18), (0x167, 18), (0x1a2, 18), (0x24, 19), (0x83, 19), (0x87, 19), (0xcf, 19), (0x109, 19),
                (0x10b, 19), (0x13f, 19), (0x191, 19), (0xb9, 21), (0xbb, 21), (0xd5, 21), (0xfd, 21),
            },
            DoorSoundDefault = 0xe,
            UnlockSound = 6,
            Keyholes = new[]
            {
                new TextureArea(0x15b, 0x15, 0x12, 0x29, 0x33), new TextureArea(0x182, 0x17, 0x26, 0x29, 0x42),
                new TextureArea(0x18b, 0x19, 0x1c, 0x29, 0x35),
            },
            SharedKeyholeTextures = new[]
            {
                0x14b, 0x14c, 0x152, 0x160, 0x161, 0x162, 0x163, 0x176, 0x177, 0x17a, 0x17b, 0x17c, 0x17d, 0x18c, 0x1a1, 0x1d6,
                0x1d7, 0x1d8, 0x1d9, 0x1da, 0x1db, 0x1dc, 0x1dd,
            },
            SharedKeyhole = new TextureArea(0, 0x1d, 0x1d, 0x28, 0x35),
            ThievesTools = 0x32,
            WrongKeyEvent = 0x3e,
            PickableLocks = new[] { 0x6a, 0x90, 0x91, 0x95, 0x97, 0x9a, 0x9c, 0xa1, 0xa2, 0xa3 },
            NotPickableEvent = 0x3f,
            PickFailedEvent = 0x40,
            ToolsBrokenEvent = 0x41,
            CaptionedPicture = 4,
            PickUpMessage = "You pick up ",
            PictureCaption = 0x36f,
            SteppingOn = "Stepping Mode On",
            SteppingOff = "Stepping Mode Off",
        };

        public static readonly GameProfile Profile = new GameProfile
        {
            Key = "strahd",
            Levels = new LevelLayout { HeaderSize = 0x2A4, RecordSize = 10, CountsOffset = 0x28A, HeaderFormat = LevelHeaderFormat.TextureTables, Doors = DoorStyle.SplitSideways, ObjectRules = CellObjectRules.Ported, ExitTarget = ExitTargetFields.ExtraArgs, Decals = new DecalRule { KindNeedingFlag = 3, KindFlag = 0x08, TextureBaseInitEntry = 7, TowardsCamera = 1f / 8f },
                                  EmptyFaces = EmptyFaceFill.GroundToHorizon },
            Textures = new TextureLayout { TextureType = 6, ShapeType = 7, WallHeight = 128, WallHeightPrefix = false, TileStatedSize = 4096,
                                          TexturesAcrossFace = 1 },
            // NPCS.DAT: 0x45-byte records (revenloft-re include/records.h, struct monster_type).
            NpcTypes = new NpcTypeLayout { RecordSize = 0x45, ShapeBaseAt = 0x14, HeightAt = -1, RadiusAt = 0x16, ViewsAt = 0x18,
                                           FramesAt = 0x19, WaitAt = 0x25, SequenceAt = 0x29, FlagsAt = 0x35,
                                           HitDiceAt = 0x1D, MoveBitsAt = 0x39 },
            // INIT entries 3-5 and the fixture table after the 18 entries (revenloft-re src/res/gamedata.c).
            Init = new GameInitLayout { NpcShapeBaseAt = 0x06, ObjectShapeBaseAt = 0x08, ItemShapeBaseAt = 0x0A, ObjectTypeCountAt = 0x24,
                                        ObjectTypeRecordSize = 7, ObjectBlockRadiusAt = 2, ObjectLightAt = 6, ObjectStackHeightAt = -1,
                                        ObjectHeightOffsetAt = -1, HasWallSets = false, HasSkySets = true },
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
                                     LevelAt = 0x52, XAt = 0x56, YAt = 0x5A, AngleAt = 0x5E, TimeOfDayAt = 0x70,
                                     Thac0At = 0x10A, CasterAt = 0x131, TempHpAt = 0x113, AbsorbAt = 0x1EA,
                                     HandCooldownAt = 0x10B, ArmourAbsorbAt = 0x117, StrengthBoostAt = 0x123, DexBoostAt = 0x127,
                                     IdentifiedAt = 0x12B, EffectsAt = 0x132, EffectTimerAt = 0x136, HandReadyAt = 0x19E,
                                     LastDamageAt = 0x1AA, ItemStrengthAt = 0x1B6, GiantStrengthAt = 0x1BE, ItemEffectsAt = 0x1C2,
                                     ItemTimerAt = 0x1C6, StrengthDrainAt = 0x1EE,
                                     // The game state blocks (revenloft-re include/save_fmt.h, struct save_image, packed);
                                     // ambient light and boost sit before the item charges (0xF bytes), the ten templates
                                     // and the open containers (0x10 bytes) at the end of the file.
                                     QuestFlagsAt = 0x32, DetectUndeadAt = 0x62, DetectEnemiesAt = 0x64, SeeIllusionsAt = 0x66,
                                     DetectMagicAt = 0x6A, TicksAt = 0x6C, HeldItemAt = 0x74, HeldFlagAt = 0x76,
                                     MissileCountAt = 0x997, AmbientFromEnd = 0x10 + 10 * 0x248 + 0xF + 8 },
            // T lists counted in the file (human ... elf, fighter ... thief); portraits: INIT entry 2 (336), 23 per sex
            // and 46 on for a possessed member (status 0x100), revenloft-re src/game/ui/hud.c (hud_draw_party_panels).
            Text = new CharacterTextLayout { PortraitEntry = 336, PortraitPerSex = 23, PossessedBit = 0x100, PossessedOffset = 46,
                                             Race = 15, RaceCount = 6, Class = 21, Sex = 27, Alignment = 29, AbilityLabels = 47,
                                             ArmourClassLabel = 54, HitPointsLabel = 57, TotalXpLabel = 58 },
            Screen = StrahdScreen,
            // The character screen's RES2 pictures and the RES0 portrait effects are M's; S's are not mapped.
            HasCharacterScreenArt = false,
            // The facing angle counts counterclockwise: angle 0 steps to row + 1, 90 to column - 1, and turning left
            // raises it (revenloft-re src/game/party/move.c move_step_vector, party_motion_update). Checked in DOSBox:
            // the quick start (angle 270) faces south, and the compass shows S (dotnet/DreamForge.Tests/FacingTests.cs).
            AnglesClockwise = false,
            // Steam: the DLC "Ravenloft: Strahd's Possession" (1904570) of the collection "Dungeons & Dragons: Ravenloft
            // Series" (1904560). Steam shows the app the engine started with: 1904570 as Strahd's Possession, 1904560 as the
            // collection (checked in the editor on 10.12.2026, docs/data-setup.md, "Steam presence").
            SteamAppId = 1904570,
            View = StrahdView,
            Title = "Ravenloft: Strahd's Possession",
            LevelCount = 32,
            // The title screen's background, 320 x 400: HUD base (INIT entry 0, 15) + 0x52 = RES0 97, shown with COLORS
            // palette 12 (revenloft-re src/game/ui/frontend.c: RES_TITLE_BACKGROUND, front_draw_title_screen, and the
            // pal_load of palette 0xc before each drawing of the title).
            TitlePicture = new ScreenPicture { Group = 0, Entry = 97, Palette = 12 },
            Clicks = StrahdClicks,
            // The world runs on the simulation (docs/architecture.md, "Simulation"): the original's main loop and story
            // rules; the world's sounds count from INIT entry 11, the play screen's pictures from entry 0, the portraits from
            // entry 2, the pictures over the view from entry 14 (revenloft-re src/res/gamedata.c, res_load_game_data).
            World = new WorldRules { Loop = StrahdMainLoop.Loop, Story = g => new StrahdHooks(g), IsHostileType = StrahdHooks.IsHostileType,
                                     WorldSoundEntry = 11, HudEntry = 0, PortraitEntry = 2, ViewPictureEntry = 14,
                                     Items = StrahdItems.Tables, Inventory = StrahdInventoryLayout.Layout },
        };

    }
}
