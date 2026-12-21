// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan (1994). Sizes from docs/formats/levels.md and images.md.
using DreamForge.Formats;

namespace DreamForge.Games
{
    public static class Menzoberranzan
    {
        public static readonly GameProfile Profile = new GameProfile
        {
            Key = "menzo",
            Levels = new LevelLayout { HeaderSize = 0x824, RecordSize = 16, CountsOffset = 0x80A, HeaderFormat = LevelHeaderFormat.WallSetFaces },
            Textures = new TextureLayout { TextureType = 5, ShapeType = 6, WallHeight = 192, WallHeightPrefix = true, TileStatedSize = 4098 },
            // Steam: the DLC "Menzoberranzan" (1904550) of "Forgotten Realms: The Archives - Collection Three" (1904530).
            SteamAppId = 1904550,
            Title = "Menzoberranzan",
            LevelCount = 56,
            // The original's program in the installed folder (Steam: GAME/MENZO/M.EXE).
            ProgramFile = "M.EXE",
            // No title picture yet: RES0 11 is the 320 x 400 title screen (docs/formats/images.md), but the COLORS palette
            // it is shown with is not known, so the game list shows a grey tile.
        };
    }
}
