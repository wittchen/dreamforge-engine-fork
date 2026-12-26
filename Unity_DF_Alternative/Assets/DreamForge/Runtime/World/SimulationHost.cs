// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Audio;
using DreamForge.Core;
using DreamForge.Data;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Launcher;
using DreamForge.Settings;
using DreamForge.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
// DreamForge.Simulation has its own Keyboard and Mouse (the original's input); here they are the Input System's.
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Mouse = UnityEngine.InputSystem.Mouse;

namespace DreamForge.World
{
    /// <summary>
    /// Pumps a game whose world runs on the simulation (docs/architecture.md, "Control flow"; GameProfile.World): every
    /// Unity frame the ticks that have passed (1193182 / 65536 a second) and the raw input (SimulationInput) go to the
    /// game's main loop through the SequenceRunner; then the presentation takes what the state shows. A new scene
    /// (SceneFrame.Version) moves the camera (gliding there with the switch "in-between frames", SceneInBetween) and the
    /// door leaves; a new level, wall or figure version rebuilds that part
    /// from the state. The screens the simulation draws (message line, sentences, pages, placards, the inventory) show
    /// through ScreenOverlay; events go to the on-screen log, the sound commands also to the sound output (SoundOutput). A click on a portrait goes to the game, whose rules open its
    /// inventory; the engine's keys C and 1 to 4 send such a click (<see cref="OpenInventory"/>). The menu that Escape opens is
    /// the simulation's (Simulation.MenuOverlay), drawn by MenuOverlayView. The game's own menu
    /// and its spell book screens are the simulation's too (Simulation.GameMenu, ScreenOverlay shows them), its save and
    /// load screens too (Simulation.SaveScreens), with the slots the host hands the state at the start
    /// (GameState.SaveStore); the title's continue shows the menu's page for loading, in the original's mode the game's load screen (Simulation.GameLoad). While the view from
    /// above is open nothing is pumped. A level shown is built anew when the state's level is another one, also of the
    /// same number (a game loaded into the running one). The presentation never writes the state beyond its raw input and
    /// the slots at the start.
    /// A start with the title runs the game's program entry (WorldRules.Main: intro, title, new game or load, main loop);
    /// the defeat and the ending go back to the title, the game's quit leaves the game (GameStart.Leave). An exception while
    /// the game runs ends this run of it: a notice, then the title (<see cref="BrokeOff"/>).
    /// </summary>
    [DefaultExecutionOrder(-40)]   // after MouseControls (-50) has set the pointer; before LevelLoader's LateUpdate
    [RequireComponent(typeof(LevelLoader))]
    public sealed class SimulationHost : MonoBehaviour
    {
        const double TicksPerSecond = 1193182.0 / 65536;
        /// <summary>The most ticks one Unity frame passes on, after a long pause (editor halted, window in the background).</summary>
        [NotOriginal(NotOriginalKind.Addition, "the original's clock runs on through such pauses")]
        const int MaxTicksPerFrame = 18;

        LevelLoader loader;
        OnScreenLog screenLog;
        ScreenOverlay screens;
        RolledView rolled;
        GameState g;
        SequenceRunner runner;
        SimulationInput input;
        double tickRest;
        bool pumping, keysRested;
        int sceneVersion = -1, wallsVersion, figuresVersion, shownLevel = -1;
        LevelState shownState;
        /// <summary>With the switch "in-between frames" (settings.json) the camera glides between two scenes; null without and while the art of PlayStyle.Original is on show.</summary>
        SceneInBetween between => shownStyle == PlayStyle.Original ? null : inBetween;
        SceneInBetween inBetween;
        PlayStyle shownStyle;   // the loader's (LevelLoader.UseStyle)
        bool shownHd;           // the same
        bool artChanged;        // since the last frame's ticks
        /// <summary>Mouse look's turn sent to the state this frame, in hundredths of a degree of the facing (InputEvent.Turn).</summary>
        int lookSent;
        /// <summary>A key's click on a portrait for the next collection (<see cref="OpenInventory"/>); null for none.</summary>
        Vector2Int? clickNext;

        // ==== Stage "title, menus and character creation", area 1: the start (begin) ====

        /// <summary>
        /// What the starter keeps for one start of the program (whether the intro has played): it lasts over the loads of
        /// the game's scene that go back to the title, and a new start of the program begins anew.
        /// </summary>
        static ProgramConfig program = new ProgramConfig();

        // Statics survive Play in the editor when "Enter Play Mode" skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetProgram()
        {
            program = new ProgramConfig();
            startedAgain = false;
        }

        /// <summary>Back in the game list without a new start of the program: the next game begins as one, with its intro.</summary>
        internal static void ForgetProgram() => ResetProgram();

        /// <summary>
        /// The last run broke off and the game's scene has started again since (<see cref="BrokeOff"/>); <see cref="ran"/> is how
        /// long this run has gone on, in seconds. A run that breaks off again before <see cref="SettledSeconds"/> is not started once more.
        /// </summary>
        static bool startedAgain;
        double ran;
        const double SettledSeconds = 10;

        /// <summary>The films the program shows instead of the game's intro (<see cref="ProgramConfig.Films"/>); null: the intro.</summary>
        public static void ShowFilms(int[] films) => program.Films = films;

        // ==== Stage "title, menus and character creation", area 1: the start (end) ====

        // ==== Stage "title, menus and character creation", area 2: the options (begin) ====

        /// <summary>
        /// Where <paramref name="profile"/>'s options file (its name from the game's options layout, OptionsLayout.FileName)
        /// is kept: the user's folder (persistentDataPath), in the game's own folder there; never the game's files (the
        /// game folder's own options file is not read). Null when the game has no options file.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the options file is kept in the user's folder of the game (persistentDataPath/<game>/), not in the game's folder")]
        public static string OptionsPath(GameProfile profile)
        {
            string name = (profile.World?.Options ?? profile.World?.Spells?.Menu?.Options)?.FileName;
            return string.IsNullOrEmpty(name) ? null : System.IO.Path.Combine(UnityDataPaths.GameFolder(profile.Key), name);
        }

        /// <summary>The program's options file for <paramref name="profile"/> (made once, again only for another game); null: none.</summary>
        static IOptionsStore OptionsStore(GameProfile profile)
        {
            string path = OptionsPath(profile);
            if (path == null) program.Options = null;
            else if (!(program.Options is FileOptionsStore f && f.Path == path)) program.Options = new FileOptionsStore(path);
            return program.Options;
        }

        /// <summary>The options' count of changes taken over last (GameOptions.Version); -1: none yet.</summary>
        int optionsVersion = -1;

        // ==== Stage "title, menus and character creation", area 2: the options (end) ====

        // ==== Stage "sound", area "building block": the sound output (begin) ====

        ISoundOutput soundOutput = SilentSoundOutput.Instance;

        /// <summary>Where the simulation's sound commands go (GameEvent.IsSoundCommand), each logged first; the silent output until one is set, and again when set to null.</summary>
        public ISoundOutput SoundOutput
        {
            get => soundOutput;
            set => soundOutput = value ?? SilentSoundOutput.Instance;
        }

        /// <summary>Logs the sound command <paramref name="e"/> and hands it to <see cref="SoundOutput"/>.</summary>
        void Sound(GameEvent e)
        {
            var c = e.Sound;
            Log("sound: " + c.Describe(e.Kind));
            switch (e.Kind)
            {
                case GameEventKind.PlaySample: soundOutput.PlaySample(c.Sample, c.File, c.Volume); break;
                case GameEventKind.StopSample: soundOutput.StopSample(); break;
                case GameEventKind.Beep: soundOutput.Beep(); break;
                case GameEventKind.PlayMusic: soundOutput.PlayMusic(c.Group, c.Song, c.Fade, c.Volume, c.Tempo, c.Resume); break;
                case GameEventKind.FadeOutMusic: soundOutput.FadeOutMusic(c.Fade); break;
                case GameEventKind.StopMusic: soundOutput.StopMusic(); break;
                case GameEventKind.SetMusicVolume: soundOutput.SetMusicVolume(c.Volume, c.Always); break;
                case GameEventKind.SetMusicTempo: soundOutput.SetMusicTempo(c.Tempo); break;
                default: Debug.LogError($"[SIM] the sound command {e.Kind} has no call to the sound output"); break;
            }
        }

        // ==== Stage "sound", area "building block": the sound output (end) ====

        /// <summary>The state the presentation shows (read only).</summary>
        public GameState State => g;
        /// <summary>The game has captured the mouse (Space): its motion walks and turns the party, so the pointer is locked and hidden (MouseControls).</summary>
        public bool Captured => g != null && g.Input.PointerMode == 0;
        /// <summary>The play screen point and buttons the pointer gives this frame (set by MouseControls).</summary>
        public Vector2Int Pointer { get; set; }
        public int Buttons { get; set; }
        /// <summary>
        /// The buttons pressed and let go within this frame (set by MouseControls): they go to the game as a press and its
        /// release at <see cref="Pointer"/> (SimulationInput), so a click shorter than a Unity frame reaches it.
        /// </summary>
        public int Taps { get; set; }
        /// <summary>
        /// The held buttons let go and pressed again within this frame (set by MouseControls): the game gets their release
        /// and their press, so a quick second click is not lost (SimulationInput).
        /// </summary>
        public int Repressed { get; set; }
        /// <summary>
        /// Unity's sprite under a click in the view this frame: its kind (WorldClicks.SightFigure, SightFixture,
        /// SightFloorItem; 0 for none) and its number in the state's list (set by MouseControls).
        /// </summary>
        public int SightKind { get; set; }
        public int SightIndex { get; set; } = -1;
        /// <summary>Mouse look is on, and its button is held to look around (set by MouseControls each frame): the view's clicks go by it (WorldClicks.Click).</summary>
        public bool MouseLook { get; set; }
        public bool Looking { get; set; }
        /// <summary>Mouse look's key for the next hand was pressed (set by MouseControls, taken with the next frame).</summary>
        public bool NextHand { get; set; }

        /// <summary>Something was chosen in the menu over the play screen (InputEvent.Overlay, set by MenuOverlayView); it goes to the game with the next frame's input.</summary>
        public void Choose(int choice, int x = 0, int y = 0) => chosen.Add(InputEvent.Overlay(choice, x, y));
        readonly List<InputEvent> chosen = new List<InputEvent>();

        /// <summary>How the game plays and looks: settings.json's when the scene starts, then O (MouseControls); the game's state gets it with the next input.</summary>
        public PlayStyle Style { get; set; }

        // The settings the menu changes in play (MenuOverlayView); settings.json's when the scene starts.

        /// <summary>HD pictures show where there are any; taken over with the next picture, as the style is.</summary>
        public bool HdPictures { get; set; }
        /// <summary>The camera glides between two scenes; taken over with the next picture.</summary>
        public bool SmoothCamera { get; set; }
        /// <summary>The settings of the rules; the game's state gets them with the next input (GameState.UseRules).</summary>
        public PlaySettings Rules
        {
            get => rules;
            set
            {
                rules = value;
                chosen.Add(InputEvent.Rules(rules.WalkingPace, rules.Enemies, rules.PauseOnSight, rules.Autosave));
            }
        }
        PlaySettings rules;
        /// <summary>Which key does what.</summary>
        public KeyBindings Keys
        {
            get => keys;
            set
            {
                keys = value;
                input?.Use(keys);
            }
        }
        KeyBindings keys;

        /// <summary>A key of the engine's own went down in this frame. None does while the game takes text or the menu waits for a key.</summary>
        public bool Pressed(GameKey what)
        {
            var kb = SimulationKeys.TextEntry ? null : SystemKeys.EngineKeyboard;
            for (int slot = 0; kb != null && slot < KeyBindings.Slots; slot++)
                if (keys.Key(what, slot) is { } key && kb[SystemKeys.Named(key)].wasPressedThisFrame) return true;
            return false;
        }

        // The pause key for the pause's message, in the letters of the game's font; the name of its place when the font lacks one of them.
        string PauseLabel()
        {
            string label = GameFont.Coded(SystemKeys.Label(keys, GameKey.Pause));
            var font = g.Art?.Font(g.Art.Layout?.Message?.Font ?? MessageLine.Font);
            return font == null || label.All(c => font.Advance(c) > 0) ? label : keys.Key(GameKey.Pause) ?? "-";
        }

        void Awake()
        {
            loader = GetComponent<LevelLoader>();
            screenLog = GetComponent<OnScreenLog>();
            screens = GetComponent<ScreenOverlay>();
            if (screens == null) screens = gameObject.AddComponent<ScreenOverlay>();
            rolled = GetComponent<RolledView>();
            if (rolled == null) rolled = gameObject.AddComponent<RolledView>();
            if (GetComponent<MenuOverlayView>() == null) gameObject.AddComponent<MenuOverlayView>();
            var settings = EngineSettings.Load(UnityDataPaths.SettingsFile, line => Debug.Log("[SIM] " + line));
            HdPictures = shownHd = settings.Presentation.HdPictures;
            SmoothCamera = settings.Presentation.InBetweenFrames;
            rules = settings.Play;
            keys = settings.Keys;
            var party = GetComponent<PartyPanel>();
            if (party != null) party.DisplaySize = settings.Presentation.DisplaySize;
            Style = shownStyle = settings.Presentation.Style;
            loader.UseStyle(Style, HdPictures);
        }

        /// <summary>Why the last <see cref="Begin"/> returned false, for the player; null when it didn't.</summary>
        public string StartProblem { get; private set; }

        /// <summary>
        /// Starts the game anew: the state from the game's files, then <paramref name="save"/> or, for a developer's start
        /// (<paramref name="level"/> 0 or more), the party in that level's cell <paramref name="cell"/> facing <paramref name="facing"/>;
        /// with <paramref name="title"/> the game's program entry instead (intro, title, then a new game from
        /// <paramref name="save"/> or a load), or with <paramref name="quickSave"/> the one of <paramref name="saves"/> chosen after a defeat. False when the files can't be read
        /// (the old state stays) or the start throws; <see cref="StartProblem"/> says why.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "a start without the title (a developer's start, a save chosen in the editor) builds a new state, which reads the options file (GAME.OPT) again; the original kept the options in memory over a load")]
        public bool Begin(GameProfile profile, LevelsFile levels, Func<string, byte[]> read, SaveGame save, int level, Vector2Int cell, int facing = 0, bool title = false,
                          ISaveStore saves = null, bool quickSave = false)
        {
            StartProblem = null;
            var before = g;
            try
            {
                // German texts for a game without a German edition of its own (docs/translation.md); without the file it stays as it is.
                var translation = ProgramText.German && profile.World.Edition == null && DataPaths.GermanFolder(profile.Key, loader.DataFolderOverride) is string folder
                    ? GameTranslation.Open(System.IO.Path.Combine(folder, GameTranslation.FileName), profile.Key, line => Debug.LogWarning("[SIM] " + line)) : null;
                var next = GameWorld.Create(profile, levels, read, ProgramText.German, translation);
                if (translation != null)
                {
                    next.Art.Text(-1);      // reads the strings, so that the line counts them; no word (Words) stands for this number
                    Debug.Log("[SIM] " + translation);
                }
                next.SaveStore = saves;
                next.UseStyle(Style);
                next.UseRules(rules.WalkingPace, rules.Enemies, rules.PauseOnSight, rules.Autosave);
                if (quickSave && g != null) next.StepMovement = g.StepMovement;     // no save holds it, and a load leaves it as it is
                // Stage automap, area 2: the automap's text files (AUTOMAPS\AUTOnnn.MAP) go into the game's own folder, next to its saves and GAME.OPT.
                next.Automap.FileFolder = UnityDataPaths.GameFolder(profile.Key);
                var store = OptionsStore(profile);   // the title's start reads it in game_init (StrahdMainLoop.GameInit)
                if (!title)
                {
                    // A start without the title (a developer's start, a save chosen in the editor) is a new state here:
                    // it reads the options file again, where the original kept the options it had in memory.
                    next.Options.Store = store;
                    OptionsFile.Load(next);
                }
                program.PartySaves = profile.PartyFrom == null ? null : LevelLoader.SavesOf(profile.PartyFrom, null);
                var nextRunner = new SequenceRunner(StartThenLoop(next, profile, save, level, cell, facing, title, quickSave ? slotAfterDefeat : -1), next);
                nextRunner.Advance(0, Array.Empty<InputEvent>());   // the start, to the first frame
                g = next;
                runner = nextRunner;
                screens.Layers = g.Screen;
                input?.Dispose();
                input = new SimulationInput(keys);
                SimulationKeys.TextEntry = false;
                sceneVersion = -1;
                shownLevel = -1;
                optionsVersion = -1;
                shownState = null;
                tickRest = 0;
                Present();
            }
            catch (Exception ex)
            {
                if (g != before) runner = null;   // its first picture threw: nothing is pumped
                StartProblem = $"{ex.GetType().Name}: {ex.Message}";
                Debug.LogError($"[SIM] the game could not start: {ex}");
                return false;
            }
            Debug.Log(title ? $"[SIM] started with the title, raw tick {g.Clock.Ticks}"
                            : $"[SIM] started: level {g.Level} at ({g.PartyX / 65536.0:0.###}, {g.PartyY / 65536.0:0.###}), facing {g.Facing}, raw tick {g.Clock.Ticks}");
            return true;
        }

        // With the title: the game's program entry (intro, title, a new game from the save or a load, the main loop). Else
        // the game taken over from the save or the developer's start (entering the level may say something), then its main loop.
        static IEnumerable<Request> StartThenLoop(GameState g, GameProfile profile, SaveGame save, int level, Vector2Int cell, int facing, bool title, int slot)
        {
            if (title && profile.World.Main != null)
            {
                yield return Request.Call(profile.World.Main(g, save, program));
                yield break;
            }
            if (slot >= 0)
            {
                var loaded = new Out<bool>();
                yield return Request.Call(SaveGames.Load(g, g.SaveStore, slot, loaded));
                if (!loaded.Value) throw new System.IO.InvalidDataException($"no save that loads in slot {slot}");
            }
            else yield return Request.Call(GameWorld.Start(g, save, level, cell.x, cell.y, facing));
            yield return Request.Call(profile.World.Loop(g));
        }

        // The player goes on from a save after a defeat: the game starts anew from it with the next frame.
        bool fromQuickSave;
        int slotAfterDefeat;

        void Update()
        {
            if (fromQuickSave)
            {
                fromQuickSave = false;
                Log($"defeated: on from {SaveGames.SlotFolder(slotAfterDefeat)}");
                if (!loader.StartFromQuickSave()) BrokeOff("the save does not load");
                return;
            }
            var player = loader.Player;
            if (runner == null || player == null) return;
            bool on = player.InputEnabled && !OnScreenLog.NoticeOpen;   // a notice is read before the game goes on
            if (on != pumping)
            {
                // the clock stands while nothing is pumped: the raw tick counter before and after (the first cut's check)
                Debug.Log($"[SIM] {(on ? "runs" : "stops")} at raw tick {g.Clock.Ticks}");
                pumping = on;
                tickRest = 0;
                if (on) input.Swallow(Keyboard.current);   // a key that closed the view from above or a notice stays with it
            }
            if (!on) return;
            ran += Time.unscaledDeltaTime;
            if (artChanged) artChanged = false;     // the time the new art took to build is not the game's: the party would leap on
            else tickRest += Time.unscaledDeltaTime * TicksPerSecond;
            int ticks = (int)tickRest;
            tickRest -= ticks;
            if (ticks > MaxTicksPerFrame) ticks = MaxTicksPerFrame;
            between?.Pass(ticks, tickRest);
            bool clockwise = loader.Profile.AnglesClockwise;
            var captured = Captured && Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
            float lookTurn = Captured ? 0 : player.TakeLookTurn();   // the captured motion turns the party already; mouse look would turn it twice
            if (keysRested && !SimulationKeys.Choosing) input.Swallow(Keyboard.current);     // the key chosen in the menu stays there
            keysRested = SimulationKeys.Choosing;
            var events = input.Collect(keysRested ? null : Keyboard.current, Pointer, Buttons, Taps, Repressed, SightKind, SightIndex, captured, lookTurn, clockwise, clickNext,
                                       g.Input.TextEntry, g.Input.Key != 0);
            if (g.Input.MouseLook != MouseLook || g.Input.Looking != Looking) events.Insert(0, InputEvent.Look(MouseLook, Looking));   // before the clicks it is about; a new game's state gets it anew
            if (g.Style != Style) events.Insert(0, InputEvent.Style(Style));
            g.ProgramGerman = ProgramText.German;
            g.PauseKey = PauseLabel();
            if (NextHand) events.Add(InputEvent.NextHand());
            NextHand = false;
            events.AddRange(chosen);
            chosen.Clear();
            clickNext = null;
            Taps = 0;
            Repressed = 0;
            foreach (var e in events)
                if (e.Kind == InputKind.Turn) lookSent += e.Code;
            SightKind = 0;
            SightIndex = -1;
            try
            {
                var r = runner.Advance(ticks, events);
                SimulationKeys.TextEntry = g.Input.TextEntry;   // the engine's keys rest while the game takes text
                if (r.Kind == RequestKind.Done)
                {
                    Debug.Log("[SIM] the game's main loop ended");
                    runner = null;
                    SimulationKeys.TextEntry = false;
                }
                Present();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                BrokeOff("an exception while the game ran", ex);
                return;
            }
            // the loop ends only with the program or the defeat, whose events Present has taken
            if (runner == null && !leaving && !fromQuickSave) BrokeOff("the game's main loop ended by itself");
        }

        void OnDestroy()
        {
            SimulationKeys.TextEntry = SimulationKeys.Choosing = false;   // the next scene's engine keys work again
            input?.Dispose();
        }

        /// <summary>Takes over what the state shows: level, walls, figures, doors and camera, then the events (the screens' layers draw themselves, ScreenOverlay).</summary>
        void Present()
        {
            var s = g.Scene;
            // Another level is entered but its first picture is still to come (the music fades, a message on arrival): the
            // art on show stays until then, as the level on show can't be built anew (LevelLoader.ArtCanChange).
            bool artCanChange = loader.ArtCanChange || s.Version != sceneVersion && g.Levels.TryGetValue(s.Level, out var next) && next != shownState;
            if (SmoothCamera != (inBetween != null) && artCanChange)
            {
                inBetween = SmoothCamera ? new SceneInBetween() : null;
                sceneVersion = -1;     // the scene shown is taken anew, so that the camera knows where it stands
            }
            if ((g.Style != shownStyle || HdPictures != shownHd) && artCanChange)
            {
                shownStyle = g.Style;
                shownHd = HdPictures;
                loader.UseStyle(g.Style, HdPictures);
                artChanged = true;
                inBetween?.Reset();
                sceneVersion = -1;     // the scene shown is taken anew, by the camera and the figures
            }
            if (g.Options.Version != optionsVersion && !g.Screen.FullOpen && artCanChange)
            {
                // The palette's intensity on the 3D art, the frame and the party panel, taken over once the whole-screen
                // layer is closed: while it stands (the options screen, whose slider changes the intensity step by step) it
                // hides them, so they are built again once, when it closes. The screens and the pointer take it at once
                // (below, MouseControls).
                optionsVersion = g.Options.Version;
                loader.UsePaletteIntensity(g.Options.PaletteIntensity);
            }
            bool clockwise = loader.Profile.AnglesClockwise;
            float yaw = SimulationKeys.CameraYaw(g.Facing, g.Input.TurnHundredths, clockwise);
            between?.Turned(yaw, (clockwise ? lookSent : -lookSent) / 100.0);   // CameraYaw: yaw = facing, or 360 - facing
            lookSent = 0;
            if (s.Version != sceneVersion && g.Levels.TryGetValue(s.Level, out var here))
            {
                if (s.Level != shownLevel || here != shownState)       // another level, or the same number loaded anew
                {
                    loader.ShowSimulationLevel(here, s.PaletteSet);
                    shownLevel = s.Level;
                    shownState = here;
                    wallsVersion = s.WallsVersion;
                    figuresVersion = s.FiguresVersion;
                    between?.Reset();
                }
                else if (s.PaletteSet != loader.PaletteSet)
                {
                    if (loader.ShowPaletteSet(s.PaletteSet)) wallsVersion = s.WallsVersion;     // it built the walls too
                }
                if (s.WallsVersion != wallsVersion) { loader.RebuildWalls(); wallsVersion = s.WallsVersion; }
                if (s.FiguresVersion != figuresVersion) { loader.RebuildSprites(); figuresVersion = s.FiguresVersion; }
                // the figures and missiles first: they glide on from where they are shown, over the span the scene before
                // took, a figure over as many as pass until its next step (SceneInBetween.TakeThings before Take)
                var things = loader.TakeFigures();
                between?.TakeThings(things);
                between?.Take(s.PartyX, s.PartyY);
                sceneVersion = s.Version;
            }
            if (shownLevel >= 0 && s.Level == shownLevel)   // a level that isn't in the state (the world map) leaves the last one standing
            {
                int x = s.PartyX, y = s.PartyY;
                if (between != null)
                {
                    var (bx, by) = between.At();
                    x = (int)Math.Round(bx);
                    y = (int)Math.Round(by);
                    yaw = (float)(((yaw - between.YawBehind()) % 360 + 360) % 360);
                }
                loader.PlaceParty(x, y, yaw);
                loader.PlaceFigures(between);
            }
            rolled.Show(s.RolledUp);
            screens.ViewRolls = s.RolledUp != 0;
            screens.PaletteSet = g.PaletteSet;
            screens.PaletteIntensity = g.Options.PaletteIntensity;
            screens.ScreenPalette = g.ScreenPalette;
            screens.ScreenPaletteDimmed = g.ScreenPaletteDimmed;
            screens.FilmPalette = g.FilmPalette;   // while a film runs the whole screen shows in its palette
            screens.FilmPaletteVersion = g.FilmPaletteVersion;
            screens.FadesOut = g.PaletteFadesOut;
            screens.FadesIn = g.PaletteFadesIn;
            screens.Clock = (runner != null ? runner.Ticks : 0) + tickRest;   // the defeat's wipe plays on the game's clock
            while (g.Events.TryTake(out var e)) Take(e);
        }

        void Take(GameEvent e)
        {
            if (e.IsSoundCommand)
            {
                Sound(e);
                return;
            }
            switch (e.Kind)
            {
                case GameEventKind.ItemTaken:
                    Log($"picked up the {ItemName(e.Value)} (item {e.Value})");
                    break;
                case GameEventKind.ItemDropped:
                    Log($"dropped the {ItemName(e.Value)} (item {e.Value})");
                    break;
                case GameEventKind.Defeat:
                    BackToTitle("defeated");
                    break;
                case GameEventKind.DefeatUndone:
                    runner = null;                  // the defeat's sequence stands for good
                    fromQuickSave = true;
                    slotAfterDefeat = e.Value;
                    break;
                case GameEventKind.Exit:
                    EndProgram(e.Value);
                    break;
                default:
                    Log($"{e.Kind} {e.Value}{(e.Member >= 0 ? $" (member {e.Member})" : "")}");
                    break;
            }
        }

        /// <summary>
        /// The end of the defeat (CombatFlow.Defeat posts it after the last click), the original's game_exit(0xc), after
        /// which its starter clears the party and starts the program again, which shows the title (the game's ending ends
        /// the program after its credits instead, GameEventKind.Exit with exit code 0): the game's scene loads anew (GameStart.Begin), which begins with the title (LevelLoader;
        /// a developer's start begins at its level again), so nothing of this run is kept. <paramref name="why"/> goes to the log.
        /// </summary>
        void BackToTitle(string why)
        {
            if (leaving) return;
            leaving = true;
            runner = null;   // the defeat's sequence stands for good; nothing is pumped until the scene is gone
            startedAgain = false;   // BrokeOff sets it behind this
            SimulationKeys.TextEntry = false;
            Log($"{why}: the game's scene starts again");
            GameStart.Begin(loader.Game);
        }

        /// <summary>
        /// The game can't go on: an exception came out of its rules or out of the presentation. A rule broken off half way is
        /// not played on with, not even when its caller could go on (the runner would resume it): the player gets a notice
        /// with the place of the log, and the game starts again with its title, without the intro. Breaking off again soon
        /// after that start would go on for ever; then the notice leaves the game. <paramref name="why"/> goes to the log;
        /// when <paramref name="error"/> is a file's, the notice says it, as it names the file.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "an exception in the frame ends the run with a notice and goes back to the title, with a single rule broken off too (owner, 23.12.2026)")]
        void BrokeOff(string why, Exception error = null)
        {
            if (leaving) return;
            string file = error is System.IO.IOException || error is System.IO.InvalidDataException || error is UnauthorizedAccessException ? "\n" + error.Message : "";
            soundOutput.StopMusic();   // the output outlasts the scene (SoundOutput.Attach)
            soundOutput.StopSample();
            if (startedAgain && ran < SettledSeconds)
            {
                leaving = true;
                runner = null;
                SimulationKeys.TextEntry = false;
                Log($"{why}, again right after a new start: the game stops");
                OnScreenLog.Announce(ProgramText.In("The game ran into an error again and can't go on.", "Im Spiel ist wieder ein Fehler aufgetreten, es kann nicht weitergehen.") + file,
                                     ProgramText.In("to leave the game", "um das Spiel zu verlassen"), () => GameStart.Leave(1));
                return;
            }
            program.IntroDone = true;   // an intro that broke off is not tried again
            OnScreenLog.Announce(ProgramText.In("The game ran into an error and starts again with the title. Anything not saved is lost.",
                                                "Im Spiel ist ein Fehler aufgetreten, es beginnt neu mit dem Titel. Was nicht gespeichert ist, ist verloren.") + file,
                                 ProgramText.In("to go on", "um weiterzuspielen"));
            BackToTitle(why);
            startedAgain = true;
        }

        /// <summary>
        /// The game's quit (GameExit, the original's game_exit with exit code <paramref name="code"/>): back to the game
        /// list, or the program ends (GameStart.Leave).
        /// </summary>
        void EndProgram(int code)
        {
            if (leaving) return;
            leaving = true;
            runner = null;
            Log($"the game ends (exit code {code})");
            GameStart.Leave(code);
        }

        bool leaving;

        /// <summary>
        /// The engine's keys C and 1 to 4 (PartyPanel): a click on member <paramref name="member"/>'s portrait goes to the
        /// game with the next frame's input, and its rules open the inventory as with the original's click. Only on the
        /// play screen with the free pointer and no page open, where such a click reaches the portrait, while the game runs
        /// (no view from above) and no mouse button is held, which the click would break into; false otherwise.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the engine's keys C and 1 to 4 click a portrait; the original opens the inventory only by the click")]
        public bool OpenInventory(int member)
        {
            if (g == null || runner == null || !pumping || Buttons != 0 || g.UiScreen != WorldClicks.ScreenView
                || g.Screen.FullOpen || g.Screen.PageOpen || g.Input.PointerMode != 1) return false;
            var (col, row) = SimulationKeys.PortraitPoint(g.Controls, member);
            if (col < 0) return false;
            clickNext = new Vector2Int(col, row);
            return true;
        }

        string ItemName(int type) => loader.ItemTypes != null ? loader.ItemTypes.Name(type).ToLowerInvariant() : $"item {type}";

        void Log(string text)
        {
            Debug.Log("[SIM] " + text);
            if (screenLog == null) screenLog = GetComponent<OnScreenLog>();
            screenLog?.Add(text);
        }
    }
}
