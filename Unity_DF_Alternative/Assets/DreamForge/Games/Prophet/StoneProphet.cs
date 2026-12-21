// SPDX-License-Identifier: GPL-3.0-only
// Ravenloft: Stone Prophet (1995). Sizes from docs/formats/levels.md and images.md.
using DreamForge.Formats;

namespace DreamForge.Games
{
    public static class StoneProphet
    {
        public static readonly GameProfile Profile = new GameProfile
        {
            Key = "prophet",
            Levels = new LevelLayout { HeaderSize = 0x824, RecordSize = 16, CountsOffset = 0x80A, HeaderFormat = LevelHeaderFormat.WallSetFaces },
            Textures = new TextureLayout { TextureType = 5, ShapeType = 6, WallHeight = 192, WallHeightPrefix = true, TileStatedSize = 4098 },
            // Steam: the DLC "Ravenloft: Stone Prophet" (1904571) of "Dungeons & Dragons: Ravenloft Series" (1904560).
            SteamAppId = 1904571,
            Title = "Ravenloft: Stone Prophet",
            LevelCount = 43,
            // The original's program in the installed folder (Steam: GAME/PROPHET/SP.EXE).
            ProgramFile = "SP.EXE",
            // No title picture yet: the title screen's entry and palette are not known, so the game list shows a grey tile.
        };
    }
}
