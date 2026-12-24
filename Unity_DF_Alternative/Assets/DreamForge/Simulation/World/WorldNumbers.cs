// SPDX-License-Identifier: GPL-3.0-only
// The numbers of the world's rules that differ between the games: type numbers, sounds and text lines the programs have
// written into their code. The defaults are Strahd's Possession's, whose rules came first; another game's profile gives its own.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The numbers the world's rules take from the game (<see cref="GameState.Numbers"/>). A type number, sound or line
    /// of -1 means the game has none.
    /// </summary>
    public sealed class WorldNumbers
    {
        /// <summary>The fixture type of a secret door, which trigger operation 0 opens on a cell without a record.</summary>
        public int SecretDoorFixture = TriggerScripts.SecretDoorFixture;
        /// <summary>The fixture type of an exit gate: a teleport from its cell sounds also when the level changes.</summary>
        public int ExitGateFixture = 0xad;
        /// <summary>The ring that heals one hit point an hour.</summary>
        public int RegenerationRing = GameClock.RegenerationRing;
        /// <summary>Figure types whose hit points are not rolled when the level places them.</summary>
        public (int Type, int HitPoints)[] FixedHitPoints = { (8, 0x37) };
        /// <summary>An item type of the level data that lies on the floor as another type.</summary>
        public int FloorItemReplaced = 0x54, FloorItemReplacement = 0x58;
        /// <summary>The fixtures that form groups of pieces.</summary>
        public FixtureGroups Groups = FixtureGroups.Default;
        /// <summary>The sound of a teleport, and the world's sound of a marked cell entered or left; -1: none.</summary>
        public int TeleportSound = PartyMotion.TeleportSound, MarkedCellSound = 10;
        /// <summary>The bits of a figure type's flag word with which a new figure gets hit points (S, M: 28 and 29; P: 24 as well).</summary>
        public int HitPointFlags = 0x30000000;
        /// <summary>
        /// Added to a figure's radius where its square bars a way or a door (S, M; P: nothing), and what the square is divided
        /// by for another figure (P: 4, its figures stand closer together).
        /// </summary>
        public int FigureMargin = 1000, FigureCrowding = 1;
        /// <summary>A body this high or higher is at every height (P: 0x180); 0: none is.</summary>
        public int FullHeightBody;
        /// <summary>
        /// An exit's byte 0x0A says at which height it takes the party, who keeps its own (P: 0 on the floor, 1 above, 2
        /// both); else a byte that is not 0 lets it arrive above the floor (M).
        /// </summary>
        public bool ExitHeights;
        /// <summary>The rolled hit points of a new figure times this.</summary>
        public int HitPointFactor = 1;
        /// <summary>Levels where nothing stands on a cell without map bit 0x1000 (M: two; S: none).</summary>
        public int[] PassableOnlyLevels = Array.Empty<int>();
        /// <summary>Figures and missiles pass wall cells with map bit 0x1000 (S); else only the party does (M).</summary>
        public bool FiguresOnPassableCells = true;
        /// <summary>Figures and missiles pass a marked cell (0x800) that is see-through as well (0x200, M); S lets only the party on marked cells.</summary>
        public bool FiguresOnSeeThroughMarks;
        /// <summary>Nothing moves past the end of the map (M); S has no such test, and no way there.</summary>
        public bool MapEndBlocks;
        /// <summary>A see-through marked cell makes no sound and is no secret door (M).</summary>
        public bool SeeThroughMarksArePlain;
        /// <summary>An exit works only while its record is enabled (M).</summary>
        public bool ExitsNeedEnabled;
        /// <summary>A sidestep is a step of its own before the step forward (M); in S it takes the forward step's place (B107), unless two keys walk (<see cref="MotionState.BothAxes"/>).</summary>
        public bool StrafeAndForward;
        /// <summary>
        /// A step into another level leaves the old one clean: the marked cell the party stood on gets its wall back
        /// there, and the cell it left is not looked for in the new level (M). S does both in the new level.
        /// </summary>
        public bool LevelChangeEndsStep;
        /// <summary>
        /// What an arriving party does to the figures where it arrives: M kills those whose square holds it; S moves away
        /// those of the types the level brings back within twice the square.
        /// </summary>
        public bool ArrivalKills;
        /// <summary>The flags a figure so killed loses with its hit points: P's that would let it rise again.</summary>
        public int ArrivalClears;
        /// <summary>Figure types an arriving party leaves alone, and those it only drives away, where <see cref="ArrivalKills"/>.</summary>
        public int[] ArrivalSpares = Array.Empty<int>(), ArrivalRemoves = Array.Empty<int>();
        /// <summary>
        /// Figures attack and are attacked, and bar the party's way. False while a game's combat is not there yet: they
        /// move, the party walks through them and no blow falls.
        /// </summary>
        public bool FiguresFight = true;
        /// <summary>Figures walk by M's rules (<see cref="FigureWalk"/>) instead of S's (<see cref="Monsters"/>).</summary>
        public bool FiguresWalkFreely;
        /// <summary>One world step of a figure that walks freely (P has its own).</summary>
        public FigureStepRule FigureStep = FigureWalk.Step;
        /// <summary>The blow of a figure that walks freely, by its number in the level (P has its own).</summary>
        public Func<GameState, int, IEnumerable<Request>> FigureBlow = FigureCombat.Blow;
        /// <summary>One world step of a missile in a game that moves them its own way (P); the result: it is done and leaves the list. Null: <see cref="Missiles.WorldStep"/>'s.</summary>
        public Func<GameState, PlacedObject, Out<bool>, IEnumerable<Request>> MissileStep;
        /// <summary>The launch of a missile in such a game: its type, angle, caster, row, column and the ticks it lasts (-1 none given). Null: <see cref="Missiles.Launch"/>'s.</summary>
        public Func<GameState, int, int, int, int, int, int, IEnumerable<Request>> MissileLaunch;
        /// <summary>
        /// A game's own exits and pits in passable walls (P, column and row, its record): asked when the party touches one;
        /// 0 it blocks, 1 the party passes, 2 it went elsewhere. Then figures and missiles never pass them. Null: an exit
        /// takes the party, all else blocks.
        /// </summary>
        public Func<GameState, int, int, CellRecord, Out<int>, IEnumerable<Request>> PassageTouched;
        /// <summary>What the cell the party has just entered does in a game with rules of its own (P, column and row, its record or null). Null: <see cref="PartyMotion.Move"/>'s.</summary>
        public Func<GameState, int, int, CellRecord, IEnumerable<Request>> CellEntered;
        /// <summary>The music group of a level just entered, -1 to leave what plays (P). Null: the level header's.</summary>
        public Func<GameState, LevelState, int> LevelMusic;
        /// <summary>The music group and song that belong to the place the party is in, for what brings its music back (P). Null: the level header's, <see cref="MusicPlayer.LevelSong"/>.</summary>
        public Func<GameState, (int Group, int Song)> PlaceMusic;
        /// <summary>The trap of an item about to be taken from the floor (P); null: none.</summary>
        public Func<GameState, PlacedObject, IEnumerable<Request>> ItemTrap;
        /// <summary>Fixture types that hold up to two items the level places on their very spot (P: the chests).</summary>
        public int[] HoldingFixtures = Array.Empty<int>();
        /// <summary>The figure types that float or fly: awake or asleep they rise and sink with the party (M).</summary>
        public int[] FlyingFigures = Array.Empty<int>();
        /// <summary>The level number that stands for the world map; -1 none.</summary>
        public int WorldMapLevel = -1;
        /// <summary>The party's height standing on the floor and the height of its body, in a game with heights (<see cref="GameState.PartyHeight"/>, M).</summary>
        public int HeightOnFloor, PartyBody;
        /// <summary>
        /// The height offset of the fixture types that hang from the ceiling (M; 0: none does): that high above the floor's
        /// zero in a level of two wall rows, else <see cref="HungInOneRow"/>.
        /// </summary>
        public int HangingOffset, HungInOneRow;
        /// <summary>A thrown item by M's rules: the view's width in degrees, over which the click's column turns the direction, and one of the two steps to the spot (16.16).</summary>
        public int DropFan, DropStep;
        /// <summary>
        /// The view's middle column: a throw or shot towards it goes straight ahead (THROW_DIR_AHEAD; S: one degree per
        /// three columns off it), and the party's own drops pass it (member_give_item, floor_item_drop(0x80, ...); S: 10 degrees left of the facing).
        /// </summary>
        public int AheadColumn = 0x80;
        /// <summary>A sleeping figure of <see cref="FigureWalk"/> wakes with the party this near on both axes, and falls asleep this far on both (16.16).</summary>
        public int WakeDistance, SleepDistance;
        /// <summary>
        /// The COLORS palette of a level with wall set 0, the next sets' behind it (M: the walls pick the palette); -1:
        /// the level's own entry in <see cref="GameState.PaletteSetByLevel"/> (S).
        /// </summary>
        public int WallSetPalette = -1;
        /// <summary>The two members who stand behind the others: in a dungeon they do not reach a figure while one of the others stands.</summary>
        public int[] RearRank = { 2, 3 };
        /// <summary>How the game's figures, fixtures, floor items and missiles are stored in a save.</summary>
        public LifeRecords Records = new LifeRecords();
        /// <summary>A line with a voice (<see cref="PartySay"/>) goes when the voice has ended, if no click ended it before.</summary>
        public bool VoiceEndsPage;
        /// <summary>The line of the member who spots a secret door.</summary>
        public int SpottedLine = PartyMotion.SpottedLine;
    }

    /// <summary>Fixture types that belong together as pieces of one long thing: <see cref="Count"/> groups of <see cref="Pieces"/> types from <see cref="First"/> on.</summary>
    public sealed class FixtureGroups
    {
        /// <summary>Types 2 to 31: ten groups of three.</summary>
        public static readonly FixtureGroups Default = new FixtureGroups(2, 3, 10);

        public readonly int First, Pieces, Count;

        public FixtureGroups(int first, int pieces, int count)
        {
            First = first;
            Pieces = pieces;
            Count = count;
        }

        /// <summary>The original's C division truncates towards zero: types below the first fall in group 0 with a negative piece.</summary>
        public bool Of(int type, out int group, out int piece)
        {
            group = (type - First) / Pieces;
            piece = (type - First) % Pieces;
            return group >= 0 && group < Count;
        }

        /// <summary>A table with an entry of -1 (none) for each group.</summary>
        public int[] NoFixtures()
        {
            var none = new int[Count];
            Array.Fill(none, -1);
            return none;
        }
    }
}
