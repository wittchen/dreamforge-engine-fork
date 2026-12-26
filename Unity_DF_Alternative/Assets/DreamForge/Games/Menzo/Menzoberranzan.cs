// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan (1994). Sizes from docs/formats/levels.md and images.md.
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class Menzoberranzan
    {
        public static readonly GameProfile Profile = new GameProfile
        {
            Key = "menzo",
            Levels = new LevelLayout { HeaderSize = 0x824, RecordSize = 16, CountsOffset = 0x80A, HeaderFormat = LevelHeaderFormat.WallSetFaces,
                Doors = DoorStyle.SplitSideways, ObjectRules = CellObjectRules.Ported, ExitsStartEnabled = true, OpenDoorsStay = true,
                WorkFigureSize = MenzoRecords.FigureSize, WorkFixtureSize = MenzoRecords.OtherSize, WorkItemSize = MenzoRecords.OtherSize, WorkPlaceSize = MenzoRecords.PlaceSize,
                PictureDoorsWallSet = 6, PictureDoorLow = 0x32, PictureDoorHigh = 0x37, NothingWallType = 0x3F,
                DoorFrameOverlay = new[] { 0, 0, 36, 27, 0, 0, 0, 46, 48, 0, 0, 43, 0, 10, 0, 0 },
                Decals = new DecalRule { KindNeedingFlag = 3, KindFlag = 8, PictureInOverlay = true, TextureBaseInitEntry = 11, TowardsCamera = 1f / 8f, Margin = 5f / 16f, ShadedAsFloor = true } },
            Textures = new TextureLayout { TextureType = 5, ShapeType = 6, WallHeight = 192, WallHeightPrefix = true, TileStatedSize = 4098 },
            // Steam: the DLC "Menzoberranzan" (1904550) of "Forgotten Realms: The Archives - Collection Three" (1904530).
            SteamAppId = 1904550,
            Title = "Menzoberranzan",
            LevelCount = 56,
            Saves = MenzoSaves.Layout,
            View = MenzoView.Layout,
            Sprites = MenzoDrawList.Sprites,
            Screen = MenzoScreen.Layout,
            Text = new CharacterTextLayout { PossessedBit = 0x10, PossessedOffset = 0x60, DisguisedBit = MenzoScenes.StatusDisguised, StrangerOffset = 0xb6 },
            Clicks = MenzoScreen.Clicks,
            NpcTypes = MenzoData.NpcTypes, Init = MenzoData.Init,
            AnglesClockwise = false,
            World = MenzoWorld.Rules,
            // The original's program in the installed folder (Steam: GAME/MENZO/M.EXE).
            ProgramFile = "M.EXE",
            HdPictures = new HdPackageInfo { Release = "hd-1", File = "menzo-hd-1.dfhd", Size = 31803722, Sha256 = "d39879ef2734448e84b86f51377da7261cb8f97a303d2ea59ac1d2c5b33d4e4f", Pictures = 4632 },
            GermanTexts = new PackageInfo { Release = TextInstall.Release, File = "menzo-de-1.dfde", Size = 58011, Sha256 = "c2a9bcc0b77a4c9712d621a946a5ad5690cbc3c007c874e4a00ade24b4465333" },
            TitlePicture = new ScreenPicture { Group = 0, Entry = 11, Palette = MenzoCredits.Palette },
        };
    }
}
