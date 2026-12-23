// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the rules it hands to the simulation.
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetWorld
    {
        /// <summary>The game's part of the simulation.</summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the spells come with their stage")]
        public static WorldRules Rules => new WorldRules
        {
            Story = g => new ProphetHooks(g),
            Loop = ProphetMainLoop.Loop, Main = ProphetFilmsRun.Main,
            FilmNames = ProphetFilms.Files, FilmTracks = ProphetFilms.Tracks, FilmTextEntry = 38, CreditsTextEntry = 42,
            IsHostileType = type => type >= 1 && type <= 0x20,
            IsAllyType = (g, type) => false,
            FrameTicks = ProphetMainLoop.FrameTicks,
            WorldSoundEntry = 15, UiSoundEntry = 13, MonsterSoundEntry = 14, CombatSoundEntry = 16,
            HudEntry = 0, PortraitEntry = 5, ViewPictureEntry = 17, MissileShapeEntry = 10,
            FigurePace = 75,            // of the original's (owner, 22 December 2026)
            Numbers = Numbers,
            DialogueEntry = 18, DialogueScriptEntry = 19, ScriptsCountAlone = true, VoiceSoundEntry = 20, DialogueMusicEntry = 44, Dialogue = ProphetDialogueLayout.Layout,
            Items = ProphetItems.Tables, SaveScreen = ProphetSaveScreens.Layout,
            Inventory = ProphetInventoryLayout.Layout, Spells = ProphetInventoryLayout.Scribing,
            Combat = Combat,
            DrawNumbers = ProphetDrawList.Numbers,
        };

        /// <summary>The lines of poison, disease and an ended effect; the saves against the harm of the cells.</summary>
        [PortedFrom("prophet-code2", "0x0004e2b4, 0x000833cf")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the lines is the engine's own")]
        [NotOriginal(NotOriginalKind.Placeholder, "the numbers of the fight come with the fight, the names of the effects with the spells")]
        static readonly CombatTables Combat = new CombatTables
        {
            PoisonFeels = "The poison burns in {0}.", DiseaseFeels = "The sickness weakens {0}.", EffectWearsOff = "{1} no longer works on {0}.",
            OwnDefeat = ProphetHooks.Defeat, DownStatus = 0xD000, LootEvent = 0x65, CompanionPeople = 9, SlowPoisonSlowsDisease = false,
            SaveDeath = StrahdCombat.Tables.SaveDeath, SaveSpell = StrahdCombat.Tables.SaveSpell,
            ClassHitDie = StrahdCombat.Tables.ClassHitDie, Thac0Points = StrahdCombat.Tables.Thac0Points, Thac0Levels = StrahdCombat.Tables.Thac0Levels,
        };

        [PortedFrom("prophet-code2", "0x00034304, 0x000338d4, 0x00033640, 0x0004e8f8, 0x00036f74")]
        static readonly WorldNumbers Numbers = new WorldNumbers
        {
            VoiceEndsPage = true,
            SecretDoorFixture = -1, ExitGateFixture = -1, TeleportSound = -1, FloorItemReplaced = -1, MarkedCellSound = -1,
            RegenerationRing = 0x39,
            FixedHitPoints = new (int, int)[0], HitPointFlags = 0x31000000,
            Groups = new FixtureGroups(0, 3, 25),
            FigureMargin = 0, FigureCrowding = 4, FullHeightBody = 0x180, ExitHeights = true,
            FiguresOnPassableCells = true, FiguresOnSeeThroughMarks = true, SeeThroughMarksArePlain = true,
            ExitsNeedEnabled = true, MapEndBlocks = true, StrafeAndForward = true, LevelChangeEndsStep = true, ArrivalKills = true, ArrivalClears = ProphetFigures.RisesBit,
            ArrivalSpares = new[] { 1 }, ArrivalRemoves = new[] { 0x41, 0x42, 0x43, 0x6c },
            FiguresFight = false, FiguresWalkFreely = true, WallSetPalette = 4,
            HeightOnFloor = MenzoHeight.Floor, PartyBody = 0xAC, HangingOffset = 0xBF, HungInOneRow = 1, DropFan = 84, DropStep = 0x7000,
            WakeDistance = 0xA0000, SleepDistance = 0xD0000, RearRank = new[] { 0, 3 },
            HoldingFixtures = new[] { ProphetClicks.Egg, ProphetClicks.Chest },
            FigureStep = ProphetFigures.Step, MissileStep = ProphetMissiles.Step,
            PassageTouched = ProphetCells.Touched, CellEntered = ProphetCells.Entered,
            LevelMusic = ProphetHooks.LevelMusic, ItemTrap = ProphetClicks.Trap,
            SpottedLine = 1098 + 0x8b, Records = new ProphetRecords(),
        };
    }
}
