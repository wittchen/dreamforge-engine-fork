// SPDX-License-Identifier: GPL-3.0-only
// The game state of a game whose world runs on the simulation (docs/architecture.md, "Simulation"): the tables the
// rules read, filled from the game's files as the original's start-up reads them (revenloft-re src/res/gamedata.c),
// then the party, time and level from a save (save_read). The presentation starts it and pumps it; it never writes it.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    /// <summary>What an object of a level turns into (<see cref="WorldRules.Becomes"/>): another type, or the one it is with other pictures.</summary>
    public readonly struct StoryShape
    {
        public readonly SpriteKind Kind;
        public readonly int Type;
        /// <summary>The picture a figure's type counts from meanwhile (MonsterType.ImageBase), when an animation runs through pictures; -1: its own.</summary>
        public readonly int Passing;
        public StoryShape(SpriteKind kind, int type, int passing = -1) => (Kind, Type, Passing) = (kind, type, passing);
    }

    /// <summary>
    /// An edition of a game in another language, played by the rules and tables of the English one: its programs'
    /// sentences, and the layouts of the screens its program arranges otherwise.
    /// </summary>
    public sealed class LanguageEdition
    {
        /// <summary>The program files; the first one says whether the files played are this edition's.</summary>
        public ProgramPhrases[] Programs;
        /// <summary>The engine's own words on the game's screens in the edition's language, by the English ones; its programs have none for them.</summary>
        public IReadOnlyDictionary<string, string> OwnWords = new Dictionary<string, string>();
        public InventoryLayout Inventory;
        public DialogueLayout Dialogue;
        /// <summary>The entries of each RES file whose picture is another than in the English edition (writing in it), by "RES0".</summary>
        public IReadOnlyDictionary<string, int[]> Pictures;

        /// <summary>A film whose file is cut off on the edition's own disc, and the length it has there.</summary>
        public string CutFilm;
        public long CutFilmLength;

        /// <summary>The bytes of a film file: the English edition's, where <paramref name="own"/> is the cut one and the English files are there. Up to the cut both are the same film.</summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: the English film rather than one that breaks off; the original plays what its disc holds")]
        internal byte[] WholeFilm(string game, string name, byte[] own)
        {
            if (name != CutFilm || own.Length != CutFilmLength) return own;
            string path = DataPaths.FindFile(DataPaths.OwnFolders(DataPaths.Load(out _), game), name);
            return path == null ? own : System.IO.File.ReadAllBytes(path);
        }

        /// <summary>
        /// <see cref="Pictures"/> when the files <paramref name="read"/> gives are this edition's, told by the letters of
        /// their font, else null. The HD pictures are made from the English edition, so these are drawn from the originals.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "HD pictures; the original has only its own art")]
        public IReadOnlyDictionary<string, int[]> OwnPictures(Func<string, byte[]> read) => new ScreenArt(read).HasUmlauts ? Pictures : null;

        /// <summary>The edition's sentences by the English ones; null when the files <paramref name="read"/> gives are another edition's.</summary>
        internal Dictionary<string, string> Phrases(Func<string, byte[]> read)
        {
            var phrases = new Dictionary<string, string>(OwnWords);
            for (int k = 0; k < Programs.Length; k++)
            {
                byte[] program = null;
                try { program = read(Programs[k].File); }
                catch (Exception) { }                                   // a missing program: its sentences stay English
                if (!Programs[k].Read(program, phrases) && k == 0) return null;
            }
            return phrases;
        }
    }

    /// <summary>What a game whose world runs on the simulation adds to its profile.</summary>
    public sealed class WorldRules
    {
        /// <summary>The game's main loop on the state (the original's game_main_loop).</summary>
        public Func<GameState, IEnumerable<Request>> Loop;
        /// <summary>
        /// The game's program entry with its title (the original's main and game_init): the title until a game is loaded or
        /// a new party made from the start save, then the main loop; null: the game starts from a save only.
        /// </summary>
        public Func<GameState, SaveGame, ProgramConfig, IEnumerable<Request>> Main;
        /// <summary>The intro's and the title's layout and the save a new game starts from; null: none.</summary>
        public TitleLayout Title;
        /// <summary>The character creation's screens (S: StrahdCreation.Layout); the start option of the cards' pace writes into it.</summary>
        public CreationLayout Creation;   // stage "title, menus and character creation", area 4
        /// <summary>The game's own story rules on the state.</summary>
        public Func<GameState, IStoryHooks> Story;
        /// <summary>The game's rule for hostile figure types, by type number (mon_type_is_hostile).</summary>
        public Func<int, bool> IsHostileType;
        /// <summary>The numbers of the world's rules that differ between the games; null: the defaults (S).</summary>
        public WorldNumbers Numbers;
        /// <summary>The INIT entry the world's sounds count from (gd->snd_base_world).</summary>
        public int WorldSoundEntry = -1;
        /// <summary>The INIT entries the sounds of the screens, of the figures and of combat count from (gd->snd_base_ui, _monster, _combat); -1 none.</summary>
        public int UiSoundEntry = -1, MonsterSoundEntry = -1, CombatSoundEntry = -1;
        /// <summary>The INIT entry the missiles' pictures count from (view_sprite_base[3]); -1 none.</summary>
        public int MissileShapeEntry = -1;
        /// <summary>
        /// The INIT entries of the conversations: the script sounds (gd->snd_base_script), the conversation screen's pictures
        /// in RES9 (gd->res_base_dialogue), the voices in RES10 (gd->snd_base_dialogue) and the scripts' offset behind the
        /// pictures (g_dialogue_script_base); -1 none.
        /// </summary>
        public int ScriptSoundEntry = -1, DialogueEntry = -1, VoiceSoundEntry = -1, DialogueScriptEntry = -1;
        /// <summary>The INIT entry of the first song group of the conversations; the entry of the first script is one of RES9 itself, not counted from the pictures'.</summary>
        public int DialogueMusicEntry = -1;
        public bool ScriptsCountAlone;
        /// <summary>The combat rules' tables and texts of the program; null: none.</summary>
        public CombatTables Combat;
        /// <summary>Sets the game's own numbers in the draw list's tables (the figures with frames of their own, the flickering missiles, the glow); null: none.</summary>
        public Func<DrawTables, DrawTables> DrawNumbers;
        /// <summary>One drawn frame of the walls that change their picture, in the state's current level (its header's tables in S, <see cref="GameState.WallSwaps"/> in M and P); null: none.</summary>
        public Action<GameState> AnimateWalls;
        /// <summary>
        /// Changes every wall picture of the state's current level that an item of the story turns into another one, all at
        /// once; for the export of the originals (<see cref="LevelArt"/>), the game changes the one wall in view. Null: none.
        /// </summary>
        public Action<GameState> StoryWalls;
        /// <summary>
        /// What a figure or fixture of a type turns into in the state's level, by the story's rules or its own; for the
        /// export of the originals (<see cref="LevelArt"/>). Null: nothing.
        /// </summary>
        public Func<GameState, SpriteKind, int, IEnumerable<StoryShape>> Becomes;
        /// <summary>
        /// The pictures of screens in colours of their own that neither the title's, the creation's nor the spell books' layout
        /// names, for the export of the originals (<see cref="HdScreenArt"/>). Null: none.
        /// </summary>
        public ScreenPictures[] ScreenPictures;
        /// <summary>The ticks a frame of the game's main loop waits (<see cref="GameState.FrameTicks"/>); 0: none.</summary>
        public int FrameTicks;
        /// <summary>
        /// The figures' and the hands' pace in percent of the original's (<see cref="GameState.FigurePace"/>,
        /// <see cref="GameState.HandPace"/>): 1 to 99 slow them down; 0 (not set) and 100 or more are the original's.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the game's pace of figures and hands, Thomas, 17.12.2026: 'die geschwindigkeit im spiel eben war viel zu hoch', 'Der ganze Kampf'")]
        public int FigurePace, HandPace;
        /// <summary>The INIT entries the screens' pictures count from: the play screen's, the portraits', the pictures over the view (gd->res_base_hud, _portraits, _view_pics).</summary>
        public int HudEntry = -1, PortraitEntry = -1, ViewPictureEntry = -1;
        /// <summary>The item rules' tables of the program (container types, charges, the rules' lists); null: none.</summary>
        public ItemTables Items;
        /// <summary>The inventory screen's layout; null: none.</summary>
        public InventoryLayout Inventory;
        /// <summary>The conversation screen's layout; null: none.</summary>
        public DialogueLayout Dialogue;
        /// <summary>The game's edition in another language than its tables hold; null: none.</summary>
        public LanguageEdition Edition;
        /// <summary>What a game without a German edition says in German; its fonts get the German letters in either language. Null: none.</summary>
        public GermanText German;
        /// <summary>The spells' tables and texts of the program (slots, ability tables, names, the spell panels' layout); null: none.</summary>
        public SpellTables Spells;
        /// <summary>The save and load screens' layout (<see cref="GameState.SaveScreen"/>); null: none.</summary>
        public SaveScreenLayout SaveScreen;
        // ==== Stage "automap", area 1: the automap (begin) ====
        /// <summary>The automap's pictures, rectangles, tables and strings; null: none.</summary>
        public AutomapLayout Automap;
        /// <summary>The game's rule for the figure types the automap shows as allies (mon_type_is_talk_target or mon_type_is_bystander); null: none.</summary>
        public Func<GameState, int, bool> IsAllyType;
        // ==== Stage "automap", area 1: the automap (end) ====
        // ==== Stage "sound", area "music in the simulation": the fades' time (begin) ====
        /// <summary>
        /// The time in milliseconds every music fade of the original's takes (<see cref="MusicState.FadeTime"/>), and so the
        /// waits for them; -1 (not set): the original's 2500 (MUSIC_FADE_TIME). The start option -music-fade writes it
        /// (GameProfile.MusicFadeFromArguments).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the fades' time as a start option for the acceptance (Thomas, 20.12.2026: the waits as the original's, their time settable)")]
        public int MusicFade = -1;
        /// <summary>
        /// The music's volume the game's program sets at its start (S: game_init's snd_music_set_volume(0x5a)), for every new
        /// state, the developer's start included; 0: the music module's own 100.
        /// </summary>
        public int MusicStartVolume;
        /// <summary>The music's volume reaches every song (<see cref="MusicState.VolumeHolds"/>).</summary>
        public bool MusicVolumeHolds;
        /// <summary>What was queued while a sample plays is dropped (<see cref="SoundState.PlaysOut"/>).</summary>
        public bool SoundsPlayOut;
        // ==== Stage "sound", area "music in the simulation": the fades' time (end) ====
        // ==== Stage "films and credits", area 4: the films and the credits (begin) ====
        /// <summary>The file name of film n as a format string (S: "CINE{0:D2}.ANM", in the CD folder); null: the game has no films (placards).</summary>
        public string FilmFile;
        /// <summary>The path of film n's file below a folder of the game, for a game whose films have names of their own (null entries: none); instead of <see cref="FilmFile"/>.</summary>
        public string[] FilmNames;
        /// <summary>The options screen of a game whose menu is not S's (S: Spells.Menu.Options); null: that one's.</summary>
        public OptionsLayout Options;
        /// <summary>The bytes after the options in a new options file (<see cref="GameOptions.Tail"/>).</summary>
        public byte[] OptionsTail;
        /// <summary>How many of <see cref="FilmNames"/> from the first the start option -film may name.</summary>
        public int FilmsToChoose = int.MaxValue;
        /// <summary>The path of the track of events beside film n's file, for a game whose films have one.</summary>
        public string[] FilmTracks;
        /// <summary>The INIT entries the films' captions and the credits' lines count from in the game's strings; -1 none.</summary>
        public int FilmTextEntry = -1, CreditsTextEntry = -1;
        /// <summary>The INIT entry the captions of the character creation's voices count from; -1 none.</summary>
        public int CreationTextEntry = -1;
        // ==== Stage "films and credits", area 4: the films and the credits (end) ====
    }

    public static class GameWorld
    {
        /// <summary>
        /// A state for <paramref name="profile"/>'s game before a save is read: the levels from <paramref name="levels"/>,
        /// the figure types (NPCS.DAT), the fixtures' block radii and frames, the sky sets and the world sound base (INIT), the view layout, the view tables
        /// (SINTAB), the palette set of each level, the click tables, the item tables and the inventory layout, the spell tables, the draw list's tables, the game's story rules and what the screens draw from
        /// (the RES files and strings, read when first needed). <paramref name="read"/> gives a file's bytes by name.
        /// <paramref name="german"/>: the program speaks German, and so does a game with a <see cref="WorldRules.German"/>;
        /// a game with an edition goes by the files it is given.
        /// With a <paramref name="translation"/> the game's strings and the names of items and figures are German; the
        /// companions, known by their proper names, have those from the save and stay as they are.
        /// </summary>
        [OriginalBugKept("B700", "as revenloft-re: the scripts' offset is read as the INIT entry's 16 bits; the original stored only the low half of an int whose high half stays 0", "src/res/gamedata.c:131")]
        public static GameState Create(GameProfile profile, LevelsFile levels, Func<string, byte[]> read, bool german = false, GameTranslation translation = null)
        {
            var w = profile.World ?? throw new ArgumentException($"{profile.Key}'s world does not run on the simulation", nameof(profile));
            var g = new GameState { Clicks = profile.Clicks ?? new ClickTables(), Controls = profile.Screen?.Controls, Numbers = w.Numbers ?? new WorldNumbers() };
            if (profile.Levels.Regions != null) g.RegionData = levels.RegionData ??= read(profile.Levels.Regions.File);
            g.LevelSource = n => n >= 0 && n < levels.Count ? levels.ReadLevel(n, profile.Levels) : null;
            g.SaveLayout = profile.Saves;
            g.LevelLayout = profile.Levels;
            var npcLayout = profile.NpcTypes ?? new NpcTypeLayout();
            var npcs = NpcTypes.Parse(read("NPCS.DAT"), npcLayout);
            g.ItemTypes = ItemTypes.Parse(read("OBJECTS.DAT"));
            if (translation != null)
            {
                for (int i = 0; i < npcs.Count; i++) npcs[i].Name = translation.Of(GameTranslation.Figures, i, npcs[i].Name);
                for (int i = 0; i < g.ItemTypes.Count; i++) g.ItemTypes[i].Name = translation.Of(GameTranslation.Items, i, g.ItemTypes[i].Name);
            }
            g.SetItemTables(w.Items);
            var phrases = w.Edition?.Phrases(read);
            g.InventoryLayout = phrases != null ? w.Edition.Inventory : w.Inventory;
            g.DialogueLayout = phrases != null ? w.Edition.Dialogue : w.Dialogue;
            g.TitleLayout = w.Title;
            g.Spells = w.Spells ?? new SpellTables();
            g.SaveScreen = w.SaveScreen;
            g.MonsterTypes = Enumerable.Range(0, npcs.Count).Select(i => new MonsterType
            {
                Radius = npcs[i].Radius, Height = npcs[i].Height, HitDice = npcs[i].HitDice, Flags = npcs[i].Flags,
                OpensDoors = (npcs[i].MoveBits & npcLayout.OpensDoorsBit) != 0, Ghost = (npcs[i].MoveBits & npcLayout.GhostBit) != 0, Hostile = w.IsHostileType?.Invoke(i) ?? false,
                Wait = npcs[i].Wait, Frames = npcs[i].Frames,
                Abilities = npcs[i].MoveBits, Name = npcs[i].Name, ImageBase = npcs[i].ShapeBase, Views = npcs[i].Views, Sequence = npcs[i].Sequence,
                AttackPictures = npcs[i].AttackPictures, Light = npcs[i].Light, Flee = npcs[i].Flee,
                AttackCount = npcs[i].AttackCount, AttackSides = npcs[i].AttackSides, AttackAdd = npcs[i].AttackAdd,
                ArmourClass = npcs[i].ArmourClass, ToHit = npcs[i].ToHit, Xp = npcs[i].Xp, Shade = npcs[i].Shade,
                Steps = (int[])npcs[i].Steps.Clone(), Immunity = npcs[i].Immunity, AttackBits = npcs[i].AttackBits, KindFlags = npcs[i].KindFlags | ((npcs[i].MoveBits & npcLayout.UndeadBit) != 0 ? MonsterType.Undead : 0),
                Growl = npcs[i].Growl, AttackSound = npcs[i].AttackSound, HurtSound = npcs[i].HurtSound, DeathSound = npcs[i].DeathSound,
                Attacks = npcs[i].Attacks, AttackFlags = npcs[i].AttackFlags,
                SecondAttack = npcs[i].SecondAttack, Resistance = npcs[i].Resistance,
                AttackHalfReach = npcs[i].AttackHalfReach, AttackStrikePicture = npcs[i].AttackStrikePicture,
            }).ToArray();
            var init = read("INIT");
            var types = GameInit.Parse(init, profile.Init);
            g.FixtureRadius = types.ObjectTypes.Select(o => Math.Max(0, o.BlockRadius)).ToArray();
            g.FixtureHeight = types.ObjectTypes.Select(o => o.StackHeight).ToArray();
            g.FixtureFrames = types.ObjectTypes.Select(o => o.Frames).ToArray();
            g.SkyObjects = types.SkySets.Select(s => (SkyObject[])s.Objects.Clone()).ToArray();
            g.ViewLayout = profile.View;
            g.WorldSoundBase = Decals.TextureBase(init, w.WorldSoundEntry);      // res_init_read_entry
            g.UiSoundBase = Decals.TextureBase(init, w.UiSoundEntry);
            g.MonsterSoundBase = Decals.TextureBase(init, w.MonsterSoundEntry);
            g.CombatSoundBase = Decals.TextureBase(init, w.CombatSoundEntry);
            g.MissileShapeBase = Decals.TextureBase(init, w.MissileShapeEntry);
            g.MissileTypes = types.MissileTypes;
            g.Dialogue.ScriptSoundBase = Decals.TextureBase(init, w.ScriptSoundEntry);
            g.Dialogue.ResBase = Decals.TextureBase(init, w.DialogueEntry);
            g.Dialogue.VoiceSoundBase = Decals.TextureBase(init, w.VoiceSoundEntry);
            g.Dialogue.ScriptBase = Math.Max(0, Decals.TextureBase(init, w.DialogueScriptEntry));    // B700: 16 bits, as the original reads it
            if (w.ScriptsCountAlone) g.Dialogue.ScriptBase -= g.Dialogue.ResBase;
            g.Dialogue.MusicBase = Math.Max(0, Decals.TextureBase(init, w.DialogueMusicEntry));
            g.DialogueSource = DialogueScripts(read);
            g.Sound.SampleTicks = SampleTicks(read);       // stage "sound", area "effects and voices in the simulation"
            g.Combat = w.Combat ?? new CombatTables();
            g.FrameTicks = w.FrameTicks;
            g.FigurePace = w.FigurePace > 0 ? w.FigurePace : 100;
            g.HandPace = w.HandPace > 0 ? w.HandPace : 100;
            g.Options.Volumes = w.Options?.Volumes != null;
            g.OptionsLayout = w.Options ?? w.Spells?.Menu?.Options;
            if (w.OptionsTail != null) g.Options.Tail = (byte[])w.OptionsTail.Clone();
            g.Music.FadeTime = w.MusicFade >= 0 ? w.MusicFade : MusicState.OriginalFadeTime;    // stage "sound", area "music in the simulation"
            g.Music.SongIntervals = SongIntervals(read);      // stage "sound", area "music in the simulation": the songs that end
            g.Music.VolumeHolds = w.MusicVolumeHolds;
            g.Sound.PlaysOut = w.SoundsPlayOut;
            if (w.MusicStartVolume > 0) MusicPlayer.SetVolume(g, w.MusicStartVolume);          // the program's start (game_init), before anything plays
            g.DrawTables = (w.DrawNumbers ?? (t => t))(DrawTables.From(types, profile.Sprites, g.ItemTypes, g.MissileTypes, g.MissileShapeBase));
            g.DrawTables.Groups = g.Numbers.Groups;
            g.Clock.BootTicksAtZero = ClockState.BootTicksAt(DateTime.Now.TimeOfDay);    // pf_boot_ticks: the BIOS counter runs from midnight
            g.View = ViewTables.Read(read("SINTAB"), profile.View?.AngleTablesOnly ?? false);
            g.PaletteSetByLevel = Enumerable.Range(0, levels.Count).Select(n => PlayScreen.PaletteSet(profile.Screen, n)).ToArray();
            g.PictureSetByLevel = types.LevelPictureSets;
            g.Art = new ScreenArt(read) { Phrases = phrases, Translation = translation, Portraits = profile.Text ?? new CharacterTextLayout(), Layout = profile.Screen };
            g.Art.MakesUmlauts = w.German != null;
            if (german && w.German != null)
            {
                g.Art.Phrases = w.German.Sentences;
                g.Art.Words = w.German.Words;
                g.Art.PaintedWords = w.German.Painted;
                g.InventoryLayout = StrahdGerman.Inventory(w.Inventory);        // three German classes are too long for one row
                g.InventoryLayout.ClassRow++;                                   // below the hint bar, which hid the dots of the Ä
                g.InventoryLayout.XpNameCol += 4;                               // KÄMPFER and KLERIKER stood on the frame
            }
            g.Art.ReadBases(init, w.HudEntry, w.PortraitEntry, w.ViewPictureEntry);     // res_init_read_entry
            g.Art.ItemPictureBase = Decals.TextureBase(init, w.Inventory?.ItemPictureEntry ?? -1);
            g.Automap.Layout = w.Automap;          // stage "automap", area 1
            g.Automap.IsAlly = w.IsAllyType;
            // ==== Stage "films and credits", area 4: the films and the credits (begin) ====
            if (w.FilmFile != null)                                     // a missing file throws, which the player takes as no film
                g.FilmSource = n =>
                {
                    string name = string.Format(System.Globalization.CultureInfo.InvariantCulture, w.FilmFile, n);
                    byte[] film = read(name);
                    return new System.IO.MemoryStream(w.Edition?.WholeFilm(profile.Key, name, film) ?? film, false);
                };
            if (w.FilmNames != null)
                g.FilmSource = n => n < 0 || n >= w.FilmNames.Length || w.FilmNames[n] == null ? null : new System.IO.MemoryStream(read(w.FilmNames[n]), false);
            if (w.FilmTracks != null)
                g.FilmTrackSource = n => n < 0 || n >= w.FilmTracks.Length ? null : new System.IO.MemoryStream(read(w.FilmTracks[n]), false);
            g.Art.FilmTextBase = Decals.TextureBase(init, w.FilmTextEntry);
            g.Art.CreditsTextBase = Decals.TextureBase(init, w.CreditsTextEntry);
            g.Art.CreationTextBase = Decals.TextureBase(init, w.CreationTextEntry);
            // ==== Stage "films and credits", area 4: the films and the credits (end) ====
            g.Story = w.Story?.Invoke(g) ?? new PlainStoryHooks();
            return g;
        }

        // RES9 entry n as a script's words (res_script_load), RES9 read when first needed; null when the file or entry is
        // missing or the entry has no room for more than one word (P keeps such places). A damaged one throws: as an
        // empty script the conversation would count as held, and what follows on it would be saved.
        static Func<int, ushort[]> DialogueScripts(Func<string, byte[]> read)
        {
            ResFile res9 = null;
            return n =>
            {
                try
                {
                    res9 ??= ResFile.Parse(read("RES9"), "RES9");
                    var entry = n >= 0 && n < res9.Entries.Count ? res9.ReadEntry(res9.Entries[n]) : null;
                    return entry == null || entry.Length <= 4 ? null : DialogueScript.Read(entry);
                }
                catch (System.IO.IOException) { return null; }
            };
        }

        // ==== Stage "sound", area "effects and voices in the simulation": the samples' lengths (begin) ====

        // The clock ticks sample n of RES file f plays (SoundState.SampleTicks): the entry's Creative Voice File, its
        // length and sample rate (VocFile.Seconds); each file read when first needed and each length once. -1 when the
        // file cannot be read (RES10 lies only in the CD folder); 0 when the entry or its sound is missing, so nothing plays.
        static Func<int, int, int> SampleTicks(Func<string, byte[]> read)
        {
            var files = new Dictionary<int, ResFile>();
            var lengths = new Dictionary<(int, int), int>();
            return (file, n) =>
            {
                if (lengths.TryGetValue((file, n), out int known)) return known;
                int ticks = -1;
                try
                {
                    if (!files.TryGetValue(file, out var res))
                    {
                        files[file] = null;     // a file that cannot be read is not tried again
                        files[file] = res = ResFile.Parse(read("RES" + file), "RES" + file);
                    }
                    if (res != null) ticks = 0;
                    if (res != null && n >= 0 && n < res.Entries.Count)
                    {
                        var entry = res.ReadEntry(res.Entries[n]);
                        if (VocFile.SoundData(entry, out entry, out int offset, out int count))
                        {
                            var stats = VocFile.Scan(entry, offset, count);
                            if (stats != null && stats.RateCount > 0) ticks = SoundQueue.TicksOf(VocFile.Seconds(stats));
                        }
                    }
                }
                catch (Exception) { }
                return lengths[(file, n)] = ticks;
            };
        }

        // ==== Stage "sound", area "effects and voices in the simulation": the samples' lengths (end) ====

        // How long song k of group n plays (MusicState.SongIntervals): RES5 entry n's XMIDI file (type 3, its payload after
        // the u32 length, as the presentation reads it), the song's events counted to their end (XmidiFile.Intervals); RES5
        // read when first needed and each song once. -1 when the file, the entry or the song cannot be read, or it loops.
        static Func<int, int, int> SongIntervals(Func<string, byte[]> read)
        {
            ResFile res5 = null;
            bool tried = false;
            var lengths = new Dictionary<(int, int), int>();
            return (group, k) =>
            {
                if (lengths.TryGetValue((group, k), out int known)) return known;
                int intervals = -1;
                try
                {
                    if (!tried)
                    {
                        tried = true;       // a file that cannot be read is not tried again
                        res5 = ResFile.Parse(read("RES5"), "RES5");
                    }
                    if (res5 != null && group >= 0 && group < res5.Entries.Count)
                    {
                        var e = res5.Entries[group];
                        if (e.Kind == ResEntryKind.Eh && e.Type == 3 && e.PayloadOffset >= 0)
                        {
                            byte[] data = res5.ReadPayload(e);
                            if (XmidiFile.Find(data, 0, data.Length, k, out var song)) intervals = XmidiFile.Intervals(data, song);
                        }
                    }
                }
                catch (Exception) { }
                return lengths[(group, k)] = intervals;
            };
        }

        /// <summary>
        /// Takes the game over from <paramref name="save"/> (<see cref="GameState.ReadSave"/>). A developer's start puts
        /// the party in the middle of cell (<paramref name="x"/>, <paramref name="y"/>) of level <paramref name="level"/>
        /// instead, facing <paramref name="facing"/> (the game's angle, 0 unless given; snapped to a quarter in step
        /// movement); without a save the rest of the state stays as created. A sequence: entering a level may say
        /// something.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the developer's start in a chosen level and cell (LevelLoader's inspector fields); the original starts from a save")]
        public static IEnumerable<Request> Start(GameState g, SaveGame save, int level = -1, int x = 0, int y = 0, int facing = 0)
        {
            if (save != null) yield return Request.Call(g.ReadSave(save));
            if (level < 0) yield break;
            yield return Request.Call(g.EnterLevel(level));
            g.PartyX = x << 16 | 0x8000;
            g.PartyY = y << 16 | 0x8000;
            g.SetFacing(facing);
            g.UpdateFixtureFlag();
        }
    }
}
