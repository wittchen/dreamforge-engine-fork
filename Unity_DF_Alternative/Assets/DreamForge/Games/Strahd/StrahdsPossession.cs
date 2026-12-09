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
            Levels = new LevelLayout { HeaderSize = 0x2A4, RecordSize = 10, CountsOffset = 0x28A, HeaderFormat = LevelHeaderFormat.TextureTables },
            Textures = new TextureLayout { TextureType = 6, ShapeType = 7, WallHeight = 128, WallHeightPrefix = false, TileStatedSize = 4096,
                                          TexturesAcrossFace = 1 },
        };
    }
}
