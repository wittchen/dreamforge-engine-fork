// SPDX-License-Identifier: GPL-3.0-only
// Ravenloft: Stone Prophet (1995). Sizes from docs/formats/levels.md and images.md.
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StoneProphet
    {
        public static readonly GameProfile Profile = new GameProfile
        {
            Key = "prophet",
            Levels = new LevelLayout { HeaderSize = 0x824, RecordSize = 16, CountsOffset = 0x80A, HeaderFormat = LevelHeaderFormat.WallSetFaces,
                WorkFigureSize = ProphetRecords.FigureSize, WorkFixtureSize = ProphetRecords.OtherSize, WorkItemSize = ProphetRecords.OtherSize, WorkPlaceSize = ProphetRecords.PlaceSize,
                MaxFigures = ProphetHooks.MaxFigures, MaxWidth = 0x100,
                // Doors, switches and the empty wall type as in M; the pictures beside doors by its own table (0x97628).
                // The desert's sixteen regions have wall sets by the program and wall types by a file of their own.
                Doors = DoorStyle.SplitSideways, ObjectRules = CellObjectRules.Ported, OpenDoorsStay = true, NothingWallType = 0x3F,
                DoorFrameOverlay = new[] { 24, 73, 44, 54, 0, 9, 74, 59, 50, 0, 74, 0, 0, 0, 0, 0 },
                ExitsStartEnabled = true, ExitKind = 9, PitKind = 8, PushKind = 7, PictureKind = 11,
                Decals = new DecalRule { KindNeedingFlag = 3, KindFlag = 8, PitKind = 8, PictureInLastByte = true, TextureBaseInitEntry = 11, TowardsCamera = 1f / 8f, Margin = 5f / 16f, ShadedAsFloor = true },
                Regions = new RegionRule { Level = ProphetDesert.Level, CellsAcross = 64, RegionsAcross = 4, File = "LEVINFO",
                    WallSets = new[] { 4, 4, 4, 4, 7, 1, 1, 5, 1, 9, 1, 6, 9, 0, 8, 1 },
                    Records = new[] { 12, 13, 14, 15, 8, 9, 10, 11, 4, 5, 6, 7, 0, 1, 2, 3 } },
                ThirdRow = new ThirdRowRule { WallSet = 4, FirstTexture = 10, Textures = 5, TwoRowTypes = new System.Collections.Generic.Dictionary<int, int[]>
                {
                    [0x29] = new[] { 0x15, 0x16, 0x1d }, [0x25] = new[] { 0x15, 0x16, 0x1e }, [0x26] = new[] { 0x15, 0x16, 0x1a, 0x1b, 0x1c, 0x1d },
                } } },
            Textures = new TextureLayout { TextureType = 5, ShapeType = 6, WallHeight = 192, WallHeightPrefix = true, TileStatedSize = 4098 },
            // Steam: the DLC "Ravenloft: Stone Prophet" (1904571) of "Dungeons & Dragons: Ravenloft Series" (1904560).
            SteamAppId = 1904571,
            Title = "Ravenloft: Stone Prophet",
            LevelCount = 43,
            Saves = ProphetSaves.Layout,
            Text = ProphetData.Text,
            NpcTypes = ProphetData.NpcTypes, Init = ProphetData.Init,
            AnglesClockwise = false,
            Screen = ProphetScreen.Layout, View = ProphetView.Layout, Sprites = MenzoDrawList.Sprites, Clicks = ProphetScreen.Clicks,
            World = ProphetWorld.Rules,
            // The original's program in the installed folder (Steam: GAME/PROPHET/SP.EXE).
            ProgramFile = "SP.EXE",
            HdPictures = new HdPackageInfo { Release = "hd-1", File = "prophet-hd-1.dfhd", Size = 38409747, Sha256 = "555b3ac2800f27ec0ff6d1c8732fb47ec41b4115f4dff5e28a1580d3e66db758", Pictures = 4156 },
            GermanTexts = new PackageInfo { Release = TextInstall.Release, File = "prophet-de-1.dfde", Size = 85457, Sha256 = "8d9fdb06ddfae708e0173653e20a40598094a045ad3043248b3bb40db7b7f90b" },
            PartyFrom = "strahd",
            TitlePicture = new ScreenPicture { Group = 0, Entry = 12, Palette = ProphetTitle.Palette },
        };
    }
}
