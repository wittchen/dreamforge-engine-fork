// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the rules it hands to the simulation.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoWorld
    {
        /// <summary>The game's part of the simulation.</summary>
        public static WorldRules Rules => new WorldRules
        {
            Story = g => new MenzoHooks(g), German = MenzoGerman.Text,
            Loop = MenzoMainLoop.Loop,
            SaveScreen = MenzoSaveScreens.Layout,
            Main = MenzoStory.Main,
            Title = MenzoTitle.Layout, Options = MenzoMenu.Options, OptionsTail = new byte[] { 0, 1, 0 }, MusicStartVolume = MenzoMusic.StartVolume, MusicVolumeHolds = true,
            FilmNames = AllFilms(), FilmsToChoose = MenzoFilms.Files.Length, FilmTextEntry = 38, CreditsTextEntry = 42, CreationTextEntry = 39,
            IsHostileType = type => type < 0x20,
            Automap = MenzoAutomap.Layout,
            IsAllyType = (g, type) => type == 0x41 || type >= 0x5a && type <= 0x62,
            FrameTicks = MenzoMainLoop.FrameTicks,
            WorldSoundEntry = 15, UiSoundEntry = 13, MonsterSoundEntry = 14, CombatSoundEntry = 16,
            DialogueEntry = 18, DialogueScriptEntry = 19, VoiceSoundEntry = 20, Dialogue = MenzoDialogueLayout.Layout,
            HudEntry = 0, PortraitEntry = 5, ViewPictureEntry = 17, MissileShapeEntry = 10,
            // Thomas chose 75 percent of the original's pace for Strahd's Possession; the acceptance of this stage checks it here.
            FigurePace = 75,
            Numbers = Numbers,
            Items = MenzoItems.Tables,
            Inventory = MenzoInventoryLayout.Layout,
            Spells = MenzoSpells.Tables,
            Combat = MenzoCombat.Tables,
            DrawNumbers = MenzoDrawList.Numbers, AnimateWalls = MenzoView.AnimateWalls, StoryWalls = MenzoStoryItems.AllOut, Becomes = MenzoHooks.Becomes,
            ScreenPictures = new[] { MenzoTitle.Pictures, MenzoWorldMap.Pictures, MenzoCreationFlow.Pictures },
        };

        // The story's films and, from MenzoCreationFlow.FilmBase on, the character creation's.
        static string[] AllFilms()
        {
            var names = new string[MenzoCreationFlow.FilmBase + MenzoCreationFlow.FilmCount];
            MenzoFilms.Files.CopyTo(names, 0);
            for (int n = 0; n < MenzoCreationFlow.FilmCount; n++) names[MenzoCreationFlow.FilmBase + n] = MenzoCreationFlow.FilmFile(n);
            return names;
        }

        [PortedFrom("menzo-code2", "0x00039d80, 0x00039988, 0x000304dc")]
        static readonly WorldNumbers Numbers = new WorldNumbers
        {
            SecretDoorFixture = -1, ExitGateFixture = -1, TeleportSound = -1, FloorItemReplaced = -1,
            FixedHitPoints = new[] { (0x1c, 100), (0x1d, 90), (0x1e, 92) }, HitPointFactor = 2,
            Groups = new FixtureGroups(0, 3, 25),
            PassableOnlyLevels = new[] { 0x10, 0x26 },
            FiguresOnPassableCells = false, FiguresOnSeeThroughMarks = true, SeeThroughMarksArePlain = true,
            ExitsNeedEnabled = true, MapEndBlocks = true, StrafeAndForward = true, LevelChangeEndsStep = true, ArrivalKills = true,
            FiguresWalkFreely = true, FlyingFigures = new[] { 7, 8, 9, 0x15, 0x19, 0x1b, 0x1c, 0x1d, 0x1e }, WorldMapLevel = 99, SpottedLine = 979, WallSetPalette = 9,
            HeightOnFloor = 0xD4, PartyBody = 0xAC, HangingOffset = 0xBF, HungInOneRow = 1, DropFan = 84, DropStep = 0x7000,
            WakeDistance = 0xA0000, SleepDistance = 0xD0000, RearRank = new[] { 0, 3 }, Records = new MenzoRecords(),
        };
    }
}
