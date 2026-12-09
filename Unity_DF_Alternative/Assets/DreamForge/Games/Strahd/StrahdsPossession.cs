// SPDX-License-Identifier: GPL-3.0-only
// Ravenloft: Strahd's Possession (1994). Sizes from docs/formats/levels.md and images.md.
using DreamForge.Formats;

namespace DreamForge.Games
{
    public static class StrahdsPossession
    {
        public static readonly GameProfile Profile = new GameProfile
        {
            Key = "strahd",
            Levels = new LevelLayout { HeaderSize = 0x2A4, RecordSize = 10, CountsOffset = 0x28A, HeaderFormat = LevelHeaderFormat.TextureTables, Doors = DoorStyle.SplitSideways, ObjectRules = CellObjectRules.Ported, ExitTarget = ExitTargetFields.ExtraArgs, Decals = new DecalRule { KindNeedingFlag = 3, KindFlag = 0x08, TextureBaseInitEntry = 7 } },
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
        };
    }
}
