// SPDX-License-Identifier: GPL-3.0-only
// The one game state a game runs on (docs/architecture.md, "Simulation"): the original's state blocks as public fields
// in groups, which the ported code reads and writes as the original did its globals (revenloft-re include/c2state.h,
// include/save_fmt.h). Filled from a save by ReadSave.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public sealed class GameState : IRunnerHooks
    {
        public const int QuestFlagCount = 256, PartySize = 4;
        /// <summary>The story event every load schedules (save_read).</summary>
        public const int LoadStoryEvent = 9999;

        /// <summary>256 quest flags, flag i in bit i % 32 of word i / 32 (g->quest_flags).</summary>
        public readonly uint[] QuestFlags = new uint[QuestFlagCount / 32];
        /// <summary>The current level, -1 before one is entered (g_level).</summary>
        public int Level = -1;
        /// <summary>The party's position in 16.16 cells: x the column, y the row (gw->party_x, gw->party_y).</summary>
        public int PartyX, PartyY;
        /// <summary>The party's facing in degrees (gvr->party_facing).</summary>
        public int Facing;
        /// <summary>Step movement: whole cells and quarter turns (g_opt_step_movement).</summary>
        public bool StepMovement;
        public readonly Character[] Party = new Character[PartySize];
        /// <summary>Spell effect counters (g_detect_undead_count, g_detect_enemies_count, g_see_illusions_count, g_detect_magic_count).</summary>
        public int DetectUndead, DetectEnemies, SeeIllusions, DetectMagic;
        /// <summary>The item held by the cursor (-1: none) and its identified flag (pnt->cursor.held_item, held_identified).</summary>
        public int HeldItem = -1, HeldFlag;
        /// <summary>The magic bonus a weapon taken onto the cursor brought with it, in a game whose saves hold it (M, P); no rule reads it yet.</summary>
        public int HeldBonus;
        /// <summary>The cursor's picture: the held item's icon (OBJECTS.DAT +0x2d, a RES1 entry), -1 for the arrow (pnt->cursor.sprite).</summary>
        public int CursorSprite = -1;
        /// <summary>Counts every change of the held item, so the presentation redraws the pointer once per change.</summary>
        public int HeldChanged;

        // The items (revenloft-re include/c2items.h, c2inv.h, c2combat.h, c2state.h).
        /// <summary>The game's item tables (container types, start charges and the rules' lists); empty without a game.</summary>
        public ItemTables Items = new ItemTables();
        /// <summary>The inventory screen's layout of the game (pictures, boxes); null without one.</summary>
        public InventoryLayout InventoryLayout;
        /// <summary>The conversation screen's layout; null: none.</summary>
        public DialogueLayout DialogueLayout;
        // ==== Stage "title, menus and character creation", area 1 (begin) ====
        /// <summary>The intro's and the title's layout and the save a new game starts from (TitleScreen); null: none.</summary>
        public TitleLayout TitleLayout;
        // ==== Stage "title, menus and character creation", area 1 (end) ====
        // ==== Stage "title, menus and character creation", area 2 (begin) ====
        /// <summary>The options screen's options the state holds nowhere else, and the options file (GameOptions).</summary>
        public readonly GameOptions Options = new GameOptions();
        // ==== Stage "title, menus and character creation", area 2 (end) ====
        /// <summary>What each container type holds now (slot list and identified mask), by type number; saved.</summary>
        public ContainerContents[] Containers = Array.Empty<ContainerContents>();
        /// <summary>The charges left per kind of charged item, the item type's sub picks one (cmbt->item_charges); saved.</summary>
        public int[] ItemCharges = Array.Empty<int>();
        /// <summary>The file with the walls of the level made of regions (<see cref="RegionRule"/>), for that level read back from a save; null: the game has none.</summary>
        public byte[] RegionData;
        /// <summary>The half hours each switched item has burnt so far, by its place in <see cref="ItemTables.Switched"/>; whether one is on is asked of what the party carries (<see cref="SwitchedItems.GroupOn"/>).</summary>
        public int[] SwitchedBurn = Array.Empty<int>();
        /// <summary>The container window open on each member's off hand (g_open_container); saved.</summary>
        public readonly OpenContainer[] OpenContainers = { OpenContainer.Closed, OpenContainer.Closed, OpenContainer.Closed, OpenContainer.Closed };
        /// <summary>The hand that attacks: member * 2 + hand, 0 to 7 (g_active_hand).</summary>
        public int ActiveHand;
        /// <summary>Each member's inventory column shows the character sheet (1) or the pack grid (0) (pnl->member_sheet_mode).</summary>
        public readonly int[] SheetMode = new int[PartySize];
        /// <summary>The inventory's description bar shows a message (g_desc_msg_active) until tick <see cref="DescMessageUntil"/> (g_desc_msg_until).</summary>
        public int DescMessage;
        public uint DescMessageUntil;
        /// <summary>
        /// The description bar's message while <see cref="DescMessage"/> is set. The original shows whatever g_text_buf holds
        /// when the bar is drawn again; the port keeps the message itself (nothing writes the buffer in between while the
        /// inventory is open, assumed).
        /// </summary>
        public string DescMessageText = "";
        /// <summary>The inventory's member picked for a swap, -1 for none (g_panel_selected); the column the panel draws at (g_panel_y).</summary>
        public int PanelSelected = -1, PanelY;
        /// <summary>Flying missiles (gw->missiles, gvr->missile_count).</summary>
        public readonly List<PlacedObject> Missiles = new List<PlacedObject>();
        public int MissileCount;
        /// <summary>The member shown in each spell panel (pnl->spellpanel_member); saved. A game has two, one for a pair of members, or one for each (<see cref="SpellPanelLayout.PerMember"/>).</summary>
        public readonly int[] SpellPanelMember = new int[PartySize];
        /// <summary>Each spell panel: 0 closed, 1 open and drawn, 2 open and to be drawn again (pnl->spellpanel_open).</summary>
        public readonly int[] SpellPanelOpen = new int[PartySize];
        /// <summary>The game clock tick until which each spell panel stays greyed after a cast, 0: not busy (pnl->spellpanel_busy_until).</summary>
        public readonly uint[] SpellPanelBusyUntil = new uint[PartySize];
        /// <summary>Each spell panel's lines: one per cast left of the shown member's spells of the shown level (spls->line, g_spellpanel_count).</summary>
        public readonly List<SpellPanelLine>[] SpellPanelLines =
            { new List<SpellPanelLine>(), new List<SpellPanelLine>(), new List<SpellPanelLine>(), new List<SpellPanelLine>() };
        /// <summary>The slots per spell level the spell book rules last computed (g_spell_slots, eight counts, B1082).</summary>
        public readonly byte[] SpellSlots = new byte[SpellTables.Levels];
        /// <summary>The game's spell tables and texts (slots, ability tables, names, the spell panels' layout); empty without a game.</summary>
        public SpellTables Spells = new SpellTables();

        // ==== Stage "saves", area 2: the slots and the save screens (begin) ====
        /// <summary>The game's saves (SAVE00 to SAVE13): the presentation puts them here, tests a store in memory; null: no saving and loading.</summary>
        public ISaveStore SaveStore;
        /// <summary>The game's save and load screens (<see cref="SaveScreenLayout"/>, from <c>WorldRules.SaveScreen</c>); null: none.</summary>
        public SaveScreenLayout SaveScreen;
        // ==== Stage "saves", area 2: the slots and the save screens (end) ====
        /// <summary>
        /// Where a spell panel casts (spell_cast): (state, spell, member, result) as a sequence, the result 1 cast, 0 failed,
        /// -2 cast without using a copy, anything else aborted (<see cref="SpellCast"/>). <see cref="SpellCast.Spell"/>; tests
        /// put a cast of their own here.
        /// </summary>
        public Func<GameState, int, int, Out<int>, IEnumerable<Request>> CastSpell = SpellCast.Spell;

        // ==== Stage "spells and rest", area 4: spell book screens, menu (begin) ====
        /// <summary>
        /// The COLORS entry the whole-screen layer is shown in instead of the level's palette set
        /// (<see cref="SpellBookScreen.NoPalette"/>: the palette set); a spell book screen sets its own (g_palette after
        /// pal_load). Only for the presentation.
        /// </summary>
        public int ScreenPalette = SpellBookScreen.NoPalette;
        /// <summary>The screen palette's entries 0 to <see cref="SpellBookScreen.DimmedEntries"/> - 1 at 6/8 towards black (pal_blend_toward); false: bright.</summary>
        public bool ScreenPaletteDimmed;
        /// <summary>
        /// How many palette fades out and in ran (pal_fade_out, pal_fade_in), each over
        /// <see cref="SpellBookScreen.FadeTicks"/>: the presentation plays each new one; after a fade out the screen stays
        /// black until the next fade in.
        /// </summary>
        public int PaletteFadesOut, PaletteFadesIn;
        /// <summary>What the spell book screens keep while they run (their lists' columns, the bright palette, the colour map).</summary>
        public readonly SpellBookState SpellBook = new SpellBookState();
        /// <summary>The game menu runs (<see cref="GameMenu.Run"/>): its strip stands on the page. Only for the presentation.</summary>
        public bool MenuOpen;
        /// <summary>The menu over the play screen while it is open (<see cref="MenuOverlay"/>): what it shows and what was chosen in it.</summary>
        public readonly MenuOverlayState Overlay = new MenuOverlayState();
        /// <summary>When the game saves by itself next (<see cref="Autosave"/>).</summary>
        public readonly AutosaveState Autosaving = new AutosaveState();
        // ==== Stage "spells and rest", area 4: spell book screens, menu (end) ====
        // ==== Stage "automap", area 1: the automap's state (begin) ====
        /// <summary>The automap while its screen runs: the level shown, the scroll origin, the class bytes, the title, the frame's seeds, the notes switch; its layout from the game.</summary>
        public readonly AutomapState Automap = new AutomapState();
        // ==== Stage "automap", area 1: the automap's state (end) ====
        // ==== Stage "films and credits", area 2: the films (begin) ====
        /// <summary>
        /// Opens film n's file (CINEnn.ANM, in the game's CD folder) for reading (<see cref="AnmFile.Open"/>); null, or
        /// null returned: no film, the placard stands in (Thomas, 21.12.2026: "Tafel wie heute"). The game sets it.
        /// </summary>
        public Func<int, Stream> FilmSource;
        /// <summary>Opens the track of events beside film n's file, for a game whose films have one (<see cref="ActTrack"/>); null as with <see cref="FilmSource"/>.</summary>
        public Func<int, Stream> FilmTrackSource;
        /// <summary>
        /// The palette the whole screen is shown in while a film runs: <see cref="AnmFile.PaletteBytes"/> bytes with 6 bits
        /// per component, without the option "Palette Intensity" (Thomas, 21.12.2026: "Nein, wie im Original"); null: no
        /// film palette. Only for the presentation, which knows a film by it. <see cref="FilmPlayer"/> sets it black when
        /// a film begins and anew with each frame whose palette changed, and lets it go (null) when the film ends.
        /// </summary>
        public byte[] FilmPalette;
        /// <summary>The columns of the original's 256 the picture of the view stands to the right, while the ground shakes (P); else 0. Only for the presentation.</summary>
        public int ViewSlide;
        /// <summary>Counts every change of <see cref="FilmPalette"/> (and of its bytes), so the presentation loads it once per change.</summary>
        public int FilmPaletteVersion;
        /// <summary>The pointer is hidden while a film runs (cine_begin's mouse_hide, cine_end's mouse_show). Only for the presentation.</summary>
        public bool FilmHidesPointer;
        // ==== Stage "films and credits", area 2: the films (end) ====
        /// <summary>Ambient light and light boost (shade_set_ambient, shade_set_boost).</summary>
        public int Ambient, LightBoost;
        /// <summary>The hour the sky was last updated for, -1 for none; the night picture shown (-1 by day) and the next one (g_sky_last_hour, g_sky_night_picture, g_sky_next_night_picture).</summary>
        public int SkyLastHour = -1, SkyNightPicture = -1, SkyNextNightPicture;

        /// <summary>The story event to run at the end of the frame, 0 for none (g_pending_story_event).</summary>
        public int PendingStoryEvent;
        /// <summary>An item put on the floor outside a sequence whose check has more to do than what runs at once (<see cref="FloorItems.CheckDropped"/>), -1 for none.</summary>
        public int DropToCheck = -1;
        /// <summary>The picture drawn over the view (from the base of the view pictures), -1 for none: the mirror's flight and flash.</summary>
        public int ViewOverlay = -1;
        /// <summary>
        /// The picture the screen redraw puts over the view while a story scene runs (g_view_overlay_mode, its picture
        /// from the game): the RES file (<see cref="ViewPicture.HudGroup"/> or <see cref="ViewPicture.Group"/>, -1 none)
        /// and the picture (<see cref="ViewRedraw.Redraw"/>).
        /// </summary>
        public int RedrawOverlayGroup = -1, RedrawOverlayPicture;
        /// <summary>The view turns by itself each frame: the party stands on an active spinner (g_view_spin).</summary>
        public int ViewSpin;
        /// <summary>Requests the main loop answers: the pause screen, the game menu (g_pause_requested, g_menu_request).</summary>
        public int PauseRequested, MenuRequest;
        /// <summary>For how many frames more an enemy in view is no new one (<see cref="EnemySight"/>); 0 when none has been seen for that long.</summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: the pause when an enemy comes into view")]
        public int EnemyKnownFor;
        /// <summary>The screen on show: 0 the 3D view, 1 the inventory, 4 the automap or a spell screen (g_ui_screen).</summary>
        public int UiScreen;
        /// <summary>The world steps (g_world_active); the timed scripts' phase and mark (g_timed_script_phase, _mark).</summary>
        public int WorldActive = 1, TimedScriptPhase, TimedScriptMark;
        /// <summary>
        /// The ticks a frame of the game's main loop waits (clock_wait_ticks of its loop); the game's world rules set it
        /// (WorldRules.FrameTicks). The sequences that show a frame of the world between the loop's frames (gfx_present_page
        /// without a wait) wait as long, so the presentation shows it; 0 without a game: such a frame goes on at once.
        /// </summary>
        public int FrameTicks;
        /// <summary>
        /// The figures' pace in percent of the original's (WorldRules.FigurePace): a world step lets the figures count
        /// their timers, think, walk and attack only in that share of the world steps (<see cref="WorldStep.FiguresTakeTurn"/>).
        /// 1 to 99 slow them down; any other value is the original's pace, a turn in every world step (the pace never
        /// gives more than one turn per world step).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the figures' pace, Thomas, 17.12.2026: 'die geschwindigkeit im spiel eben war viel zu hoch', 'Der ganze Kampf'; the original's pace is 100")]
        public int FigurePace = 100;
        /// <summary>
        /// The world steps' share of a figure turn carried over, 0 to 99 (<see cref="WorldStep.FiguresTakeTurn"/>): each
        /// world step adds <see cref="FigurePace"/>; at 100 or more the figures take their turn and 100 comes off. Stays 0
        /// at the original's pace.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "what is left of a figure turn at the figures' pace (FigurePace)")]
        public int FigurePaceRest;
        /// <summary>
        /// The hands' pace in percent of the original's (WorldRules.HandPace): a hand's busy time after a blow or a use is
        /// stretched to its ticks times 100 / pace, rounded up (<see cref="HandRules.Paced"/>). 1 to 99 slow the hands
        /// down; any other value is the original's busy time.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the hands' pace, Thomas, 17.12.2026: 'die geschwindigkeit im spiel eben war viel zu hoch', 'Der ganze Kampf'; the original's pace is 100")]
        public int HandPace = 100;
        /// <summary>
        /// The figures' and the hands' pace the rules go by: the game's own, in <see cref="PlayStyle.Original"/> the original's.
        /// The figures' is lower when the player wants slower enemies (<see cref="EnemiesNow"/>); the party's blows stay as fast.
        /// </summary>
        public int FigurePaceNow => Style == PlayStyle.Original ? 100 : Enemies == EnemyPace.Slow ? 50 : Enemies == EnemyPace.VerySlow ? 35 : FigurePace;
        public int HandPaceNow => Style == PlayStyle.Original ? 100 : HandPace;
        /// <summary>How the game plays and looks; the presentation sets it for a new state and switches it (<see cref="InputKind.Style"/>). A load leaves it.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the switch between the original's handling and the fork's (PlayStyle)")]
        public PlayStyle Style { get; private set; }

        /// <summary>Plays in <paramref name="style"/> from now on (<see cref="MotionState.Use"/>).</summary>
        public void UseStyle(PlayStyle style)
        {
            if (style == Style) return;
            Style = style;
            Motion.Use(style);
        }

        /// <summary>
        /// The player's settings of the rules (settings.json, "play"): the walking pace in percent of the engine's, the enemies'
        /// pace, the pause when an enemy comes into view, the saves the game makes by itself. The presentation sets them for a
        /// new state and changes them (<see cref="InputKind.Rules"/>); no save holds them and a load leaves them. The rules go by
        /// the values with "Now", which in <see cref="PlayStyle.Original"/> are those without any of it.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: settings of the rules in the engine's menu")]
        public void UseRules(int walkingPace, EnemyPace enemies, bool pauseOnSight, bool autosave)
        {
            WalkingPace = walkingPace;
            Enemies = enemies;
            PauseOnSight = pauseOnSight;
            Autosaves = autosave;
        }
        public int WalkingPace { get; private set; } = 100;
        public EnemyPace Enemies { get; private set; }
        public bool PauseOnSight { get; private set; }
        public bool Autosaves { get; private set; }
        public int WalkingPaceNow => Style == PlayStyle.Original ? 100 : WalkingPace;
        public EnemyPace EnemiesNow => Style == PlayStyle.Original ? EnemyPace.Normal : Enemies;
        public bool PauseOnSightNow => Style != PlayStyle.Original && PauseOnSight;
        public bool AutosaveNow => Style != PlayStyle.Original && Autosaves;
        /// <summary>The message line: its text, the tick it expires, and whether it waits to be drawn (gh->msg_text, g_msg_expire_tick, pnl->msg_pending).</summary>
        public string MessageText = "";
        public uint MessageExpires = unchecked((uint)-1);
        public int MessagePending;

        public readonly MotionState Motion = new MotionState();
        public readonly ClockState Clock = new ClockState();
        public readonly InputState Input = new InputState();
        /// <summary>The one random generator everything draws from (docs/architecture.md; revenloft-re src/core/rng.c).</summary>
        public readonly OriginalRandom Random = new OriginalRandom();
        /// <summary>The visited levels by number, and the current one.</summary>
        public readonly Dictionary<int, LevelState> Levels = new Dictionary<int, LevelState>();
        public LevelState Here;
        public readonly GameEvents Events = new GameEvents();
        /// <summary>The sound effects' switch and request queue (SoundQueue; revenloft-re sfx_data.c).</summary>
        public readonly SoundState Sound = new SoundState();
        /// <summary>The music's group, song, volume, tempo, switch and fade (MusicPlayer; revenloft-re music_data.c).</summary>
        public readonly MusicState Music = new MusicState();     // stage "sound", area "music in the simulation"
        public readonly SceneFrame Scene = new SceneFrame();
        /// <summary>The conversation's state: script, answers, timers, bases, speaker (g_dialogue_*).</summary>
        public readonly DialogueState Dialogue = new DialogueState();

        /// <summary>The game's controls: the movement zones of the panel and the view (from the profile).</summary>
        public PlayScreenControls Controls;
        /// <summary>The game's own story rules.</summary>
        public IStoryHooks Story;
        /// <summary>What the screens draw from (null: the screens wait for their clicks but draw nothing), and what they have drawn.</summary>
        public ScreenArt Art;
        public readonly ScreenLayers Screen = new ScreenLayers();
        /// <summary>Reads a level's records from the game's files by number (null: no such level).</summary>
        public Func<int, Level> LevelSource;
        /// <summary>Reads RES9 entry n as a conversation script's words (null: none; res_script_load).</summary>
        public Func<int, ushort[]> DialogueSource;
        /// <summary>
        /// The built-in characters who join as companions, by number (g_npc_member_templates): taken from the save, written
        /// back when a companion leaves (<see cref="Companions.StoreTemplate"/>).
        /// </summary>
        public Character[] NpcTemplates = Array.Empty<Character>();

        // ==== Stage "saves", area 1: saving and loading (begin) ====
        /// <summary>Where the game's SAVE.DAT keeps its blocks and its records' fields (the profile's); null: no save can be written or read.</summary>
        public SaveLayout SaveLayout;
        /// <summary>The game's level layout, which the work files of a save are read with (the profile's); null: no work file is read.</summary>
        public LevelLayout LevelLayout;
        /// <summary>The menu a click area (<see cref="ScreenAction.GameMenu"/>) and Escape open: <see cref="MenuOverlay"/>, in <see cref="PlayStyle.Original"/> the game's own where that is not S's strip; null: none.</summary>
        public Func<GameState, IEnumerable<Request>> OwnMenu;
        /// <summary>Counts how often the game asked for the engine's own menu (a game without <see cref="OwnOptions"/>; all three have it, so nothing reads the count).</summary>
        public int EngineMenuRequests;
        /// <summary>The options a click area opens (<see cref="ScreenAction.Options"/>); the step switch there writes them too. Null: none.</summary>
        public Func<GameState, IEnumerable<Request>> OwnOptions;
        /// <summary>The largest values of the options and what a new volume plays, for <see cref="OptionsScreen.Set"/> outside the options screen; null: a game without options.</summary>
        public OptionsLayout OptionsLayout;
        /// <summary>
        /// Builds a level's automap cells when it is written (automap_build_cells, <see cref="AutomapCells.ForWork"/>): the
        /// state, the level, the cells. Null: a level keeps the cells it was read with.
        /// </summary>
        public Func<GameState, LevelState, byte[]> BuildAutomapCells = AutomapCells.ForWork;
        // ==== Stage "saves", area 1: saving and loading (end) ====

        // The world the rules read (gw->monster_types, gw->fixture_types, the view tables).
        /// <summary>The figure types by type number; the game fills them from its type file.</summary>
        public MonsterType[] MonsterTypes = Array.Empty<MonsterType>();
        /// <summary>The block radius of each fixture type (u16 at +2 of its record); 1 or less does not block.</summary>
        public int[] FixtureRadius = Array.Empty<int>();
        /// <summary>The height of the body of each fixture type (<see cref="PartyMotion.SharesHeight"/>); empty in a game without heights.</summary>
        public int[] FixtureHeight = Array.Empty<int>();
        /// <summary>The frames of each fixture type (byte 5 of its record): the world step cycles through them.</summary>
        public int[] FixtureFrames = Array.Empty<int>();
        /// <summary>The game's item types (OBJECTS.DAT): their names for the message line; null without them.</summary>
        public ItemTypes ItemTypes;
        /// <summary>The view tables (SINTAB): the sine table of the motion, the ray caster's tables.</summary>
        public ViewTables View;
        /// <summary>The numbers of the world's rules that differ between the games (the profile's).</summary>
        public WorldNumbers Numbers = new WorldNumbers();
        /// <summary>
        /// The party's height as the view's tables count it (<see cref="ViewTables.Eye"/>): 0xD4 on the floor, up to
        /// 0x180; 0 in a game that knows no height (S).
        /// </summary>
        public int PartyHeight;
        /// <summary>
        /// The screen coordinate of the mark on the height bar (M, 0x10C at the top to 0x170 on the floor), as the last click
        /// or drag left it; the game's height rules set it. 0: none yet.
        /// </summary>
        public int HeightBarRow;
        /// <summary>The light by a wall's facing and the wall textures shown as others (<see cref="SceneFrame.FaceLight"/>, <see cref="SceneFrame.WallSwaps"/>); the game's view rules set them.</summary>
        public readonly int[] FaceLight = new int[4];
        public Dictionary<int, int> WallSwaps;
        /// <summary>The world map is asked for: the party left its level by an exit to <see cref="WorldNumbers.WorldMapLevel"/>.</summary>
        public bool WorldMapPending;
        /// <summary>The game's view layout: the darkness of each hour, the levels' own light, the sun's path.</summary>
        public ViewLayout ViewLayout;
        /// <summary>The objects of each sky set (INIT) as the hours leave them: object 0 is the sun or moon (g_sky_sets).</summary>
        public SkyObject[][] SkyObjects = Array.Empty<SkyObject[]>();
        /// <summary>What the last ray cast left: the column records, the crossed cells, the depth limit.</summary>
        public readonly RayCastState Rays = new RayCastState();
        /// <summary>The palette set of each level (the level environment's palette_set); not read where the wall set picks it (<see cref="WorldNumbers.WallSetPalette"/>).</summary>
        public int[] PaletteSetByLevel = Array.Empty<int>();
        /// <summary>The set the play screen's pictures come from on each level (M, INIT); empty where the palette set picks them too (S).</summary>
        public byte[] PictureSetByLevel = Array.Empty<byte>();

        /// <summary>The party was sent elsewhere during the current move (g_party_teleported).</summary>
        public bool PartyTeleported;
        /// <summary>The Distancing option, 0 to 0x80 (g_opt_distancing), and the fog limit it gives (g_view_fog_limit).</summary>
        public int Distancing = 0x80, FogLimit;
        /// <summary>The Sky option (g_opt_sky, on at the start; the game's menu switches it).</summary>
        public bool SkyOption = true;
        /// <summary>P: which of the wall set's colour tables the frame is drawn with: 0 the usual ones, 1 the desert's edge's, 2 those of foul air.</summary>
        public int ShadeZone;
        /// <summary>The lightning in the sky of this frame (P).</summary>
        public SkyFlash Flash;
        /// <summary>The palette set shown (g_palette_set).</summary>
        public int PaletteSet;
        /// <summary>
        /// The set the play screen's pictures come from now: the palette set's, or the level's own. A level behind the
        /// table takes its last entry; M's program reads the byte behind the table there, which is the same number.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00032e50")]
        public int PictureSet => PictureSetByLevel.Length == 0 ? Math.Max(0, PaletteSet) : PictureSetByLevel[Math.Max(0, Math.Min(Level, PictureSetByLevel.Length - 1))];

        /// <summary>The tables a click in the view reads (switch areas, keyholes, sounds); the game fills them.</summary>
        public ClickTables Clicks = new ClickTables();
        /// <summary>The first sound of the world's sounds (INIT entry 11, gd->snd_base_world).</summary>
        public int WorldSoundBase;
        /// <summary>The first sound of the screens', the figures' and combat's sounds (INIT entries 9, 10, 12: gd->snd_base_ui, _monster, _combat); -1 none.</summary>
        public int UiSoundBase = -1, MonsterSoundBase = -1, CombatSoundBase = -1;
        /// <summary>The first picture of the missiles (INIT entry 6, view_sprite_base[3]); -1 none.</summary>
        public int MissileShapeBase = -1;
        /// <summary>The missile types (INIT, after the fixture types): shape base, block radius, views, frames, light.</summary>
        public ObjectType[] MissileTypes = Array.Empty<ObjectType>();
        /// <summary>The combat rules' tables and texts (g_combat_tables); the game fills them.</summary>
        public CombatTables Combat = new CombatTables();
        /// <summary>The draw list's tables the state doesn't hold (sprite bases, object, item and missile types, the game's figure numbers); null: no draw list is built.</summary>
        public DrawTables DrawTables;
        /// <summary>The sprites of the last frame's view (view_draw_sprites), built once per frame after the world step; the combat rules read it.</summary>
        public readonly DrawList DrawList = new DrawList();
        /// <summary>Count the changes the presentation redraws: walls (switch positions, wall types), and figures, fixtures and floor items.</summary>
        public int WallsChanged, FiguresChanged;

        /// <summary>The type of figure <paramref name="i"/> of the current level (<see cref="MonsterType.None"/> for an unknown type).</summary>
        public MonsterType TypeOf(int i) => TypeNumbered(Here.Monsters[i].Type);

        /// <summary>Figure type <paramref name="type"/>, or <see cref="MonsterType.None"/> when the table does not hold it.</summary>
        public MonsterType TypeNumbered(int type) => type >= 0 && type < MonsterTypes.Length && MonsterTypes[type] != null ? MonsterTypes[type] : MonsterType.None;

        /// <summary>How long a posted message stays, in ticks.</summary>
        public const int MessageTicks = 0x5a;

        /// <summary>
        /// A sentence of the game's program, <paramref name="english"/> as the English one holds it, in the language of the
        /// files played, or in M and P the program's (<see cref="ScreenArt.Phrase"/>).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "each language of the original has a program of its own with its sentences in it")]
        public string Phrase(string english) => Art == null ? english : Art.Phrase(english);

        /// <summary>The program speaks German (ProgramText), whatever the edition played: for the engine's own messages in play. The font of Strahd's English edition has no umlauts (<see cref="ScreenArt.HasUmlauts"/>).</summary>
        [NotOriginal(NotOriginalKind.Addition, "the program's own texts in two languages; the original's are in the language of its edition")]
        public bool ProgramGerman;

        /// <summary>What stands on the player's pause key, for the pause's message (<see cref="GamePause.Message"/>); the presentation sets it with each frame's input.</summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: every key can be changed; the original's are fixed")]
        public string PauseKey = "B";

        /// <summary>Shows <paramref name="text"/> in the message line from the next frame for <see cref="MessageTicks"/> ticks.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_msg_post")]
        public void PostMessage(string text)
        {
            MessageExpires = Clock.Ticks + MessageTicks;
            MessageText = text;
            MessagePending = 1;
        }

        /// <summary>
        /// Makes item type <paramref name="item"/> the item carried on the cursor (-1: none): the cursor shows the item's
        /// icon instead of the arrow; <paramref name="identified"/> says whether its magic is known (0 without an item).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "cursor_set_held_item")]
        public void SetHeldItem(int item, int identified)
        {
            HeldFlag = 0;
            HeldBonus = 0;
            CursorSprite = HeldItem = item;
            if (item != -1)
            {
                CursorSprite = ItemTypes?[item]?.Icon ?? -1;
                HeldFlag = identified;
            }
            HeldChanged++;
        }

        /// <summary>The containers' contents as at the start of the program.</summary>
        public void FillContainers()
        {
            Containers = new ContainerContents[Items.Containers.Length];
            for (int t = 0; t < Containers.Length; t++)
                Containers[t] = new ContainerContents((int[])Items.Containers[t].StartSlots.Clone(), Items.Containers[t].StartMask);
        }

        /// <summary>Takes the game's item tables: the containers' contents and the charges as at the start of the program.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the original's tables are initialised data of the program; the port copies the changing part into the state")]
        public void SetItemTables(ItemTables tables)
        {
            Items = tables ?? new ItemTables();
            FillContainers();
            ItemCharges = (int[])Items.StartCharges.Clone();
            SwitchedBurn = new int[Items.Switched.Length];
            foreach (var (item, type) in Items.ContainerOf)
                if (ItemTypes?[item] is { } t) t.Sub = type;
        }

        /// <summary>Whether <paramref name="i"/> names one of the 256 quest flags.</summary>
        public static bool IsQuestFlag(int i) => i >= 0 && i < QuestFlagCount;

        [PortedFrom("revenloft-re", "src/game/story/events.c", "quest_flag_set")]
        [OriginalBug("B1105", "a flag of 256 or more wrote behind the quest flags", "a flag outside 0 to 255 is ignored", "src/game/story/events.c:33")]
        public void SetQuestFlag(int i)
        {
            if (!IsQuestFlag(i)) return;
            QuestFlags[i / 32] |= 1u << (i % 32);
        }

        [PortedFrom("revenloft-re", "src/game/story/events.c", "quest_flag_clear")]
        [OriginalBug("B1105", "a flag of 256 or more wrote behind the quest flags", "a flag outside 0 to 255 is ignored", "src/game/story/events.c:37")]
        public void ClearQuestFlag(int i)
        {
            if (!IsQuestFlag(i)) return;
            QuestFlags[i / 32] &= ~(1u << (i % 32));
        }

        [PortedFrom("revenloft-re", "src/game/story/events.c", "quest_flag_toggle")]
        [OriginalBug("B1105", "a flag of 256 or more wrote behind the quest flags", "a flag outside 0 to 255 is ignored", "src/game/story/events.c:40")]
        public void ToggleQuestFlag(int i)
        {
            if (!IsQuestFlag(i)) return;
            QuestFlags[i / 32] ^= 1u << (i % 32);
        }

        /// <summary>1 when quest flag <paramref name="i"/> is set (-1 for the top bit of a word, 31, 63 ... 255: the original's signed shift), else 0.</summary>
        [PortedFrom("revenloft-re", "src/game/story/events.c", "quest_flag_test")]
        [OriginalBug("B1105", "a flag of 256 or more read behind the quest flags", "a flag outside 0 to 255 counts as not set", "src/game/story/events.c:44")]
        public int TestQuestFlag(int i) => IsQuestFlag(i) ? ((int)QuestFlags[i / 32] & (1 << (i % 32))) >> (i % 32) : 0;

        /// <summary>Sets the facing, brought into 0 to 359; in step movement it snaps to the nearest of the four compass directions.</summary>
        [PortedFrom("revenloft-re", "src/game/party/movement.c", "view_set_facing")]
        [NotOriginal(NotOriginalKind.Addition, "any number of degrees is wrapped: the original wraps the facing only once after a turn (B108), so a save it wrote can hold one outside the circle")]
        public void SetFacing(int degrees)
        {
            degrees = Simulation.Facing.Wrap(degrees);
            Facing = StepMovement ? ((degrees / 45 + 1) % 8) / 2 * 90 : degrees;
        }

        /// <summary>
        /// Takes the game over from a save as save_read does after reading the file: quest flags, position and facing (in
        /// step movement the middle of the cell), effect counters, raw ticks, time of day, the held item, the party (with
        /// the caster bits recomputed), the spell panel members (both panels closed), the game clock, ambient light and boost, the container contents, item charges and open containers;
        /// and the companions' templates (copies of the save's built-in characters);
        /// then enters the level, schedules story event 9999, takes the missiles (after the entry, which empties their list) and sets the spin of the view.
        /// The data is taken at once; the returned sequence enters the level and does the rest (the game's rules may say something on entering).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_read")]
        [OriginalBug("DF-E300", "loading set the mark of the hours but not that of the half hours: after an older save was loaded in play, poison, sickness and what burns stood still until the game clock had passed the old game's mark",
                     "the half hour starts anew as the hour does (owner, 22 December 2026, for both games)", "src/game/save/save.c, menzo-code2 0x00017664")]
        [OriginalBug("DF-E301", "a message of the running game stayed in the message line after loading in play, with an older save until the ticks had passed the old game's",
                     "loading ends it (rest of DF-E299: nothing of the running game is left)", "src/game/save/save.c, menzo-code2 0x00017664")]
        [OriginalBug("DF-E725", "loading left the count of half hours at which slowed poison takes effect where the running game had it",
                     "Thomas, 23.12.2026: fixed - it starts anew", "src/game/save/save.c:180, src/game/clock/clock.c:30")]
        [OriginalBug("DF-E726", "a party that ran while a game was loaded slid on at the loaded place by some two and a half cells; the turn begun and the clicks not yet handled went over too (the fork's find)",
                     "loading ends them (rest of DF-E299: nothing of the running game is left); keys held down stay held", "src/game/save/save.c")]
        [OriginalBug("DF-E733", "an effect that waited for the end of the frame was heard after loading, at most two (read in S's source; Stone Prophet drops them)",
                     "Thomas, 23.12.2026: loading drops them, as in Stone Prophet; what sounds already goes on, and the beep of the quick load comes after it", "src/game/save/save.c")]
        [OriginalBug("DF-E734", "a save of the night loaded in a night of the running game chose no night picture: under a sky of another set the sun could stand in the night picture's place (DF-E56)",
                     "Thomas, 23.12.2026: the loaded night has its picture, as after a new start of the game; a change of level in the same night stays as in the original (DF-E56)", "src/game/save/save.c, src/engine/view/sky.c:256-263")]
        [NotOriginal(NotOriginalKind.Placeholder, "a save without the block of templates is not supported (the original keeps the program's start values when a template is not read whole): " +
                                                  "the templates are the records the layout finds from the end of the file; " +
                                                  "the portraits redrawn are the presentation's; the party's records are the save's own objects, their caster bits recomputed")]
        public IEnumerable<Request> ReadSave(SaveGame save)
        {
            if (!save.HasGameState) throw new ArgumentException("the game's save layout does not name the game state blocks", nameof(save));
            for (int i = 0; i < QuestFlags.Length; i++) QuestFlags[i] = BitConverter.ToUInt32(save.QuestFlags, i * 4);
            PartyX = checked((int)Math.Round(save.X * 65536.0));
            PartyY = checked((int)Math.Round(save.Y * 65536.0));
            SetFacing(save.Angle);
            if (StepMovement)
            {
                PartyX = (PartyX & ~0xFFFF) | 0x8000;
                PartyY = (PartyY & ~0xFFFF) | 0x8000;
            }
            DetectUndead = save.DetectUndead;
            DetectEnemies = save.DetectEnemies;
            SeeIllusions = save.SeeIllusions;
            DetectMagic = save.DetectMagic;
            Clock.RebaseBootTicks(save.Ticks);
            Clock.Ticks = save.Ticks;
            Clock.TimeOfDay = save.TimeOfDay;
            MessagePending = 0;
            MessageExpires = Clock.Ticks - 1;
            SetHeldItem(save.HeldItem, save.HeldFlag);
            for (int m = 0; m < PartySize; m++)
            {
                var c = save.Party[m];
                Party[m] = c;
                if ((c.Status & Character.StatusEmpty) != 0) continue;
                if (c.ClassIds[0] == ClassPaladin) c.Caster |= CasterPaladin;
                if (Array.IndexOf(c.ClassIds, ClassMage) >= 0) c.Caster |= CasterMage;
                if (Array.IndexOf(c.ClassIds, ClassCleric) >= 0) c.Caster |= CasterPriest;
            }
            SpellPanelMember[0] = save.SpellPanelMember[0];
            SpellPanelMember[1] = save.SpellPanelMember[1];
            Array.Clear(SpellPanelOpen, 0, SpellPanelOpen.Length);
            Array.Clear(SpellPanelBusyUntil, 0, SpellPanelBusyUntil.Length);      // by the clock before the load
            GameClock.Set(this, save.GameClock);
            Clock.EffectMark = save.GameClock;
            Clock.EffectPhase = 0;                           // DF-E725
            EnemyKnownFor = 0;
            Array.Clear(Motion.Velocity, 0, MotionState.Axes);      // DF-E726
            Motion.TurnAccum = Motion.MouseTurnAccum = Input.TurnHundredths = 0;
            Motion.BothAxes = false;
            Motion.Slant = 0;
            Input.Asked = PointerQuestion.None;
            Input.ClickDeferPending = false;
            WorldClicks.Flush(this);
            DropToCheck = -1;
            HeightBarRow = 0;                                // asked for on the running game's height bar
            SoundQueue.Clear(this);                          // DF-E733
            SkyNightPicture = -1;                            // DF-E734: as the program starts with
            SkyNextNightPicture = 0;
            SkyClock.SetAmbient(this, save.Ambient);
            SkyClock.SetBoost(this, save.LightBoost);
            Array.Clear(SheetMode, 0, SheetMode.Length);     // pnl->member_sheet_mode
            TakeItemBlocks(save);
            NpcTemplates = save.BuiltIn == null ? Array.Empty<Character>() : Array.ConvertAll(save.BuiltIn, c => c?.Copy());
            Level = -1;
            Story?.Loading(save);
            return EnterSavedLevel(save);
        }

        // save_read's item blocks: the slot lists of the container types that have one and every mask; the charges and the
        // open containers only when the file held them whole.
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_read")]
        void TakeItemBlocks(SaveGame save)
        {
            var capacities = new int[Items.Containers.Length];
            for (int t = 0; t < capacities.Length; t++) capacities[t] = Items.Containers[t].Capacity;
            if (capacities.Length > 0 && save.ReadContainers(capacities))
                for (int t = 0; t < Containers.Length && t < save.ContainerSlots.Length; t++)
                {
                    var into = Containers[t];
                    if (into.Slots.Length > 0) Array.Copy(save.ContainerSlots[t], into.Slots, Math.Min(into.Slots.Length, save.ContainerSlots[t].Length));
                    into.Mask = save.ContainerMasks[t];
                    into.Bonus = save.ContainerBonus?[t];
                }
            if (save.ItemCharges != null) Array.Copy(save.ItemCharges, ItemCharges, Math.Min(save.ItemCharges.Length, ItemCharges.Length));     // Stone Prophet's file has room for 20 of its 33 (ProphetSaves)
            if (save.OpenContainers != null && save.OpenContainers.Length == 4 * OpenContainers.Length)
                for (int m = 0; m < OpenContainers.Length; m++)
                    OpenContainers[m] = new OpenContainer { Kind = save.OpenContainers[4 * m], Type = save.OpenContainers[4 * m + 1],
                                                            State = save.OpenContainers[4 * m + 2],
                                                            Item = OpenContainer.Restore(save.OpenContainers[4 * m + 3], Party[m]?.Items[PartyInventory.SlotHand1] ?? -1) };
        }

        // The rest of save_read: the saved level entered, then the story event of a loaded game, the missiles and the fixture flag.
        IEnumerable<Request> EnterSavedLevel(SaveGame save)
        {
            Keyboard.Drain(this);
            Motion.IntentA = -1;    // a movement key pressed in the title, a menu or a film moves no party (PartyDrive.LoopBegins)
            yield return Request.Call(EnterLevel(save.Level));
            PendingStoryEvent = LoadStoryEvent;
            Missiles.Clear();       // the level entry empties the list (level_settle); the save's missiles follow it, as save_read sets their count after level_enter
            if (save.MissileCount > 0) Missiles.AddRange(Numbers.Records.ListOf(LifeKind.Missile, save.Missiles));
            MissileCount = Missiles.Count;
            Story?.Loaded(save);
            UpdateFixtureFlag();
        }

        // Class and caster codes (revenloft-re include/codes.h CLASS_*, CASTER_*).
        const int ClassPaladin = 1, ClassCleric = 3, ClassMage = 4;
        const int CasterPriest = 1, CasterMage = 2, CasterPaladin = 4;

        /// <summary>Makes level <paramref name="level"/> the current one (<see cref="LevelEntry.Enter"/>).</summary>
        public IEnumerable<Request> EnterLevel(int level) => LevelEntry.Enter(this, level);

        // The runner's hooks: the raw clock and input go into the state as the original's interrupt handlers put them.
        void IRunnerHooks.Tick() => Simulation.Ticks.Tick(this);
        uint IRunnerHooks.Ticks => Clock.Ticks;
        uint IRunnerHooks.StartWait(int ticks)
        {
            Mouse.WaitStarts(this, ticks);
            return Simulation.Ticks.WaitDeadline(this, ticks);
        }
        bool IRunnerHooks.KeyPending() => Keyboard.Pending(this);
        int IRunnerHooks.TakeKey() => Keyboard.NextEvent(this, true);
        int IRunnerHooks.MouseButtons => Input.Buttons;
        void IRunnerHooks.Poll() => Keyboard.Drain(this);      // sys_poll_quit: the quit prompt itself is not ported

        void IRunnerHooks.Input(InputEvent e)
        {
            switch (e.Kind)
            {
                case InputKind.KeyDown:
                    Keyboard.OnKey(this, e.Code & 0x7f);
                    break;
                case InputKind.KeyUp:
                    Keyboard.OnKey(this, (e.Code & 0x7f) | 0x80);
                    break;
                case InputKind.Pointer:
                    Mouse.OnPointer(this, e.Code, e.X, e.Y);
                    break;
                case InputKind.Motion:
                    Input.MotionCol += e.X;
                    Input.MotionRow += e.Y;
                    break;
                case InputKind.SightHit:
                    Input.SightKind = e.Code;
                    Input.SightIndex = e.X;
                    break;
                case InputKind.Turn:
                    Input.TurnHundredths += e.Code;
                    break;
                case InputKind.Look:
                    Input.MouseLook = (e.Code & 1) != 0;
                    Input.Looking = (e.Code & 2) != 0;
                    break;
                case InputKind.Style:
                    UseStyle((PlayStyle)e.Code);
                    if (UiScreen == WorldClicks.ScreenView && !Screen.FullOpen)
                        PostMessage(Style == PlayStyle.Original ? (ProgramGerman ? "Original mode an" : "Original mode on")
                                                                : (ProgramGerman ? "Original mode aus" : "Original mode off"));
                    break;
                case InputKind.Rules:
                    UseRules(e.Code, (EnemyPace)e.X, (e.Y & 1) != 0, (e.Y & 2) != 0);
                    break;
                case InputKind.Overlay:
                    if (Overlay.Page != OverlayPage.None) Overlay.Choices.Enqueue(e);
                    break;
                case InputKind.NextHand:
                    if (UiScreen == WorldClicks.ScreenView && !Screen.FullOpen && !MenuOpen) Mouse.ClickPush(this, 0, 0, Mouse.ClickNextHand);
                    break;
                case InputKind.Key:
                    TextEntry.Typed(this, e.Code);      // a typed key while text entry is on
                    break;
                // Mouse and Answer are the kinds of the runner without a game state; an Answer ends an Ask.
            }
        }

        /// <summary>
        /// The view spins by itself when the party stands on a cell object of kind 6 (a spinner) that is enabled (flag
        /// bit 2) and has a non-zero byte 6; else not.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_update_fixture_flag")]
        public void UpdateFixtureFlag()
        {
            var r = Here?.Objects.Find(PartyX >> 16, PartyY >> 16);
            ViewSpin = r != null && r.Kind == CellObjects.KindSpinner && r.Enabled && r.Arg6 != 0 ? 1 : 0;
        }
    }
}
