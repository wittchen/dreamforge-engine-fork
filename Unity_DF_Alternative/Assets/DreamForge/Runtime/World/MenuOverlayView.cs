// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DreamForge.Core;
using DreamForge.Data;
using DreamForge.Formats;
using DreamForge.Launcher;
using DreamForge.Settings;
using DreamForge.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
// DreamForge.Simulation has its own Keyboard (the original's input); here it is the Input System's.
using Keyboard = UnityEngine.InputSystem.Keyboard;
using static DreamForge.Settings.ProgramText;

namespace DreamForge.World
{
    /// <summary>
    /// Draws the menu over the play screen (Simulation.MenuOverlay) from GameState.Overlay and tells the game what was chosen
    /// (<see cref="SimulationHost.Choose"/>), by the mouse or by the arrows and Enter; Escape is the game's. The world stays
    /// visible, darkened but for the options, which show in it. The switches on the right are the presentation's own: mouse
    /// look and the original's mode for the running game, as M and O, the language as in the game list. The options stand on
    /// tabs; those from HdPictures on are settings.json's, for all three games, and not there in the original's mode. One of them opens the
    /// page of the keys (KeyBindings), which is settings.json's too. IMGUI, in the look of
    /// the program's screens (ProgramLook), laid out from the window's left edge at 1440 rows.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: one menu for the three games, in the program's language")]
    [RequireComponent(typeof(LevelLoader))]
    public sealed class MenuOverlayView : MonoBehaviour
    {
        // ---- the pages' lines ----

        // The first page's entries; those with a gap begin a new group.
        static readonly (int Choice, string English, string German, bool Gap)[] Entries =
        {
            (MenuOverlay.Resume, "Resume", "Weiter", false),
            (GameMenu.Rest, "Rest", "Rasten", true), (GameMenu.Pray, "Pray", "Beten", false),
            (GameMenu.Memorize, "Memorize spells", "Zauber einprägen", false), (GameMenu.Automap, "Map", "Karte", false),
            (GameMenu.Save, "Save", "Speichern", true), (GameMenu.Load, "Load", "Laden", false),
            (GameMenu.Options, "Options", "Optionen", true),
            (GameMenu.Quit, "Quit", "Beenden", true),
        };

        // The options that settings.json holds, beside OptionsScreen's.
        const int HdPictures = 100, SmoothCamera = 101, Rate = 102, DisplaySize = 103, MouseSensitivity = 104,
                  WalkingPace = 105, Enemies = 106, PauseOnSight = 107, Autosaves = 108, Keys = 109;

        // The options by tab, with the note below a line; {0} is the pause key.
        static readonly (BothLanguages Name, (int Option, string English, string German, BothLanguages Note)[] Lines)[] AllTabs =
        {
            (new BothLanguages("Picture", "Bild"), new (int, string, string, BothLanguages)[]
            {
                (OptionsScreen.Palette, "Brightness", "Helligkeit", null), (OptionsScreen.Distancing, "Distance", "Sichtweite", null),
                (OptionsScreen.Floors, "Floors", "Böden", null), (OptionsScreen.Ceiling, "Ceilings", "Decken", null),
                (OptionsScreen.Sky, "Sky", "Himmel", null), (OptionsScreen.SpriteDither, "Dithering", "Rasterung", null),
                (HdPictures, "HD pictures", "HD-Bilder", null), (SmoothCamera, "Smooth camera", "Weiche Kamera", null),
                (Rate, "Frame rate", "Bildrate", new BothLanguages("While walking it shows only with the smooth camera.", "Beim Gehen nur mit weicher Kamera zu sehen.")),
                (DisplaySize, "Display size", "Größe der Anzeige", null),
            }),
            (new BothLanguages("Sound", "Ton"), new (int, string, string, BothLanguages)[]
            {
                (OptionsScreen.Sound, "Sound", "Geräusche", null), (OptionsScreen.Music, "Music", "Musik", null),
            }),
            (new BothLanguages("Controls", "Steuerung"), new (int, string, string, BothLanguages)[]
            {
                (MouseSensitivity, "Mouse sensitivity", "Mausempfindlichkeit", null), (OptionsScreen.ClickSpeed, "Double click", "Doppelklick", null),
                (OptionsScreen.StepMovement, "Step movement", "Schrittweise gehen", null), (Keys, "Keys", "Tasten", null),
            }),
            (new BothLanguages("Game", "Spiel"), new (int, string, string, BothLanguages)[]
            {
                (WalkingPace, "Walking pace", "Lauftempo", null),
                (Enemies, "Enemies", "Gegner", new BothLanguages("How fast they walk and strike.", "Wie schnell sie gehen und zuschlagen.")),
                (PauseOnSight, "Pause on sight", "Pause bei Gegnern", new BothLanguages("Stops when an enemy appears; {0} goes on.", "Hält an, wenn ein Gegner auftaucht; weiter mit {0}.")),
                (Autosaves, "Autosave", "Automatisch speichern", new BothLanguages("In every new area and every 10 minutes.", "In jedem neuen Gebiet und alle 10 Minuten.")),
            }),
        };

        // In the original's mode: without the lines of settings.json, and without a tab that has no others.
        static readonly (BothLanguages Name, (int Option, string English, string German, BothLanguages Note)[] Lines)[] OriginalTabs =
            AllTabs.Select(t => (t.Name, t.Lines.Where(l => l.Option < HdPictures).ToArray())).Where(t => t.Item2.Length > 0).ToArray();

        static readonly BothLanguages[] Rates = { BothLanguages.Same("30"), BothLanguages.Same("60"), new BothLanguages("Display", "Bildschirm") };      // by FrameRate
        static readonly BothLanguages[] Paces = { BothLanguages.Same("Normal"), new BothLanguages("Slow", "Langsam"), new BothLanguages("Very slow", "Sehr langsam") };     // by EnemyPace

        const int VolumeMax = 100;

        LevelLoader loader;
        MouseControls mouse;
        EngineSettings settings;                    // as last read or written
        bool hasHd;                                 // LevelLoader.HasHdPictures, when the options opened
        (BothLanguages Name, (int Option, string English, string German, BothLanguages Note)[] Lines)[] tabs = AllTabs;
        int tab;
        OverlayPage shown;                          // as of the last Update
        readonly int[] selected = new int[6];       // by page: the line the arrows and the pointer moved to
        Vector2 pointerAt;                          // where the pointer was last drawn; the line under it is taken only once it moves
        int sliding = -1, slidTo;                   // the option whose slider is held, and where; the game gets it when it is let go
        bool held;
        BothLanguages settingsProblem;              // why settings.json could not be written

        GameState State => loader.Host != null ? loader.Host.State : null;
        /// <summary>The menu is open and nothing covers it (the view from above, a notice, under which the game stands).</summary>
        bool Open => State != null && State.Overlay.Page != OverlayPage.None && loader.Player != null && loader.Player.InputEnabled && !OnScreenLog.NoticeOpen;

        void Awake()
        {
            loader = GetComponent<LevelLoader>();
            mouse = GetComponent<MouseControls>();
            settings = ReadSettings();
        }

        void OnDestroy()
        {
            FreePictures();
            look?.Free();
            SimulationKeys.Choosing = false;
        }

        string KeyOf(GameKey what) => SystemKeys.Label(settings.Keys, what);

        int Count(OverlayPage page) =>
            page == OverlayPage.Main ? Entries.Length : page == OverlayPage.Options ? tabs[tab].Lines.Length : State.Overlay.Lines.Length;

        bool Usable(OverlayPage page, int line)
        {
            var o = State.Overlay;
            if (page == OverlayPage.Load) return !o.Slots[o.Lines[line]].Empty;
            if (page == OverlayPage.Options) return WhyNotOption(tabs[tab].Lines[line].Option) == null;
            if (page != OverlayPage.Main) return true;
            switch (Entries[line].Choice)
            {
                case GameMenu.Pray: return o.CanPray;
                case GameMenu.Memorize: return o.CanMemorize;
                case GameMenu.Automap: return o.CanMap;
                case GameMenu.Load: return o.CanLoad;
                default: return true;
            }
        }

        void Pick(OverlayPage page, int line)
        {
            if (page == OverlayPage.Main) loader.Host.Choose(Entries[line].Choice);
            else if (page == OverlayPage.Options && tabs[tab].Lines[line].Option == Keys) loader.Host.Choose(MenuOverlay.Keys);
            else if (page != OverlayPage.Options) loader.Host.Choose(MenuOverlay.Slot, State.Overlay.Lines[line]);
            else
            {
                int option = tabs[tab].Lines[line].Option;
                if (ChoicesOf(option) is { } choices) Set(option, (ValueOf(option) + 1) % choices.Length);
                else if (MaxOf(option) == 0) Set(option, ValueOf(option) ^ 1);
            }
        }

        // ---- the options' values ----

        int ValueOf(int option)
        {
            var p = settings.Presentation;
            switch (option)
            {
                case HdPictures: return p.HdPictures ? 1 : 0;
                case SmoothCamera: return p.InBetweenFrames ? 1 : 0;
                case Rate: return (int)p.FrameRate;
                case DisplaySize: return p.DisplaySize;
                case MouseSensitivity: return p.LookPercent;
                case WalkingPace: return settings.Play.WalkingPace;
                case Enemies: return (int)settings.Play.Enemies;
                case PauseOnSight: return settings.Play.PauseOnSight ? 1 : 0;
                case Autosaves: return settings.Play.Autosave ? 1 : 0;
                case Keys: return 0;     // a page of its own
                default: return OptionsScreen.ValueOf(State, option);
            }
        }

        void Set(int option, int value)
        {
            if (option < HdPictures) loader.Host.Choose(MenuOverlay.Option, option, value);
            else if (value != ValueOf(option) && Write(s => { Put(s, option, value); s.Save(UnityDataPaths.SettingsFile); })) Follow(option);
        }

        static void Put(EngineSettings s, int option, int value)
        {
            switch (option)
            {
                case HdPictures: s.Presentation.HdPictures = value != 0; break;
                case SmoothCamera: s.Presentation.InBetweenFrames = value != 0; break;
                case Rate: s.Presentation.FrameRate = (FrameRate)value; break;
                case DisplaySize: s.Presentation.DisplaySize = value; break;
                case MouseSensitivity: s.Presentation.LookPercent = value; break;
                case WalkingPace: s.Play.WalkingPace = value; break;
                case Enemies: s.Play.Enemies = (EnemyPace)value; break;
                case PauseOnSight: s.Play.PauseOnSight = value != 0; break;
                case Autosaves: s.Play.Autosave = value != 0; break;
            }
        }

        // Each setting of settings.json has one place that takes its new value over at once.
        void Follow(int option)
        {
            var p = settings.Presentation;
            switch (option)
            {
                case HdPictures: loader.Host.HdPictures = p.HdPictures; break;
                case SmoothCamera: loader.Host.SmoothCamera = p.InBetweenFrames; break;
                case Rate: FrameRateLimit.Use(p.FrameRate); break;
                case DisplaySize: GetComponent<PartyPanel>().DisplaySize = p.DisplaySize; break;       // the menu itself: OnGUI
                case MouseSensitivity: mouse.LookSensitivity = (float)p.LookSensitivity; break;
                default: loader.Host.Rules = settings.Play; break;
            }
        }

        static EngineSettings ReadSettings() => EngineSettings.Load(UnityDataPaths.SettingsFile, line => Debug.Log("[SIM] " + line));

        // The settings are read anew right before `save` changes and writes them, so nothing the game list wrote is lost; nobody
        // else writes them in play. When it can't, nothing has changed, and settingsProblem says why.
        bool Write(System.Action<EngineSettings> save)
        {
            var read = ReadSettings();
            try
            {
                save(read);
                settings = read;
                settingsProblem = null;
                return true;
            }
            catch (System.Exception e)
            {
                settingsProblem = read.Problem ?? new BothLanguages($"can't write {EngineSettings.FileName}: {e.Message}", $"{EngineSettings.FileName} lässt sich nicht schreiben: {e.Message}");
                Debug.LogWarning("[SIM] " + settingsProblem);
                return false;
            }
        }

        // Why an option can't be changed now; null when it can.
        string WhyNotOption(int option)
        {
            switch (option)
            {
                case HdPictures: return hasHd ? null : In("No HD pictures found", "Keine HD-Bilder gefunden");
                case MouseSensitivity: return mouse.MouseLookOn ? null : In("Mouse look is off", "Mouse look ist aus");
                case WalkingPace: return State.StepMovement ? In("Step movement is on", "Schrittweise gehen ist an") : null;
                default: return null;
            }
        }

        // What an option with several values offers, by value; null for the others.
        static BothLanguages[] ChoicesOf(int option) => option == Rate ? Rates : option == Enemies ? Paces : null;

        // A slider's largest value, 0 for a switch.
        int MaxOf(int option)
        {
            var l = State.OptionsLayout;
            switch (option)
            {
                case OptionsScreen.ClickSpeed: return l.ClickSpeedMax;
                case OptionsScreen.Distancing: return l.DistancingMax;
                case OptionsScreen.Palette: return l.PaletteMax;
                case OptionsScreen.SoundVolume:
                case OptionsScreen.MusicVolume: return VolumeMax;
                case DisplaySize: return PresentationSettings.DisplaySizeMax;
                case MouseSensitivity: return PresentationSettings.LookPercentMax;
                case WalkingPace: return PlaySettings.WalkingPaceMax;
                default: return 0;
            }
        }

        // A slider's smallest value, and the step of the percentages.
        static int MinOf(int option) =>
            option == DisplaySize ? PresentationSettings.DisplaySizeMin : option == MouseSensitivity ? PresentationSettings.LookPercentMin : option == WalkingPace ? PlaySettings.WalkingPaceMin : 0;
        static int StepOf(int option) => option == WalkingPace ? 10 : option >= HdPictures ? 5 : 1;

        // The slider on an option's line: its own, or the volume beside the switch in a game that has volumes; -1 for none.
        int SliderOf(int option) =>
            MaxOf(option) != 0 ? option : !State.Options.Volumes ? -1 : option == OptionsScreen.Sound ? OptionsScreen.SoundVolume : option == OptionsScreen.Music ? OptionsScreen.MusicVolume : -1;

        // ---- keys ----

        void Update()
        {
            var page = Open ? State.Overlay.Page : OverlayPage.None;
            if (!held) sliding = -1;                // the game has taken it by now
            if (page != shown)
            {
                if (shown == OverlayPage.None)
                {
                    System.Array.Clear(selected, 0, selected.Length);
                    tab = 0;
                }
                shown = page;
                LetGo();
                NoChoice();
                if (page == OverlayPage.Options)
                {
                    settings = ReadSettings();
                    hasHd = loader.HasHdPictures;
                }
            }
            var now = loader.Host != null && loader.Host.Style == PlayStyle.Original ? OriginalTabs : AllTabs;
            if (now != tabs)
            {
                tabs = now;
                Turn(tab < tabs.Length ? tab : 0);
            }
            if (page != OverlayPage.Load && page != OverlayPage.Save) FreePictures();
            else if (picturesOf != State.Overlay.Slots) ReadPictures();
            if (page == OverlayPage.Keys)
            {
                UpdateKeys();
                return;
            }
            var kb = SystemKeys.EngineKeyboard;
            if (page == OverlayPage.None || kb == null || State.Overlay.Naming != 0) return;     // while a name is typed the keys are its text
            if (page == OverlayPage.Options && kb.tabKey.wasPressedThisFrame) Turn((tab + 1) % tabs.Length);
            ref int line = ref selected[(int)page];
            if (!Usable(page, line)) Move(page, 1);
            if (kb.downArrowKey.wasPressedThisFrame) Move(page, 1);
            if (kb.upArrowKey.wasPressedThisFrame) Move(page, -1);
            if (page == OverlayPage.Options && Usable(page, line) && kb.rightArrowKey.wasPressedThisFrame) Change(tabs[tab].Lines[line].Option, 1);
            if (page == OverlayPage.Options && Usable(page, line) && kb.leftArrowKey.wasPressedThisFrame) Change(tabs[tab].Lines[line].Option, -1);
            if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && Usable(page, line)) Pick(page, line);
        }

        void Turn(int to)
        {
            tab = to;
            selected[(int)OverlayPage.Options] = 0;
            LetGo();
        }

        // A slider that goes from under the pointer: its release would come to no slider, and no button would work after it.
        void LetGo()
        {
            if (held) GUIUtility.hotControl = 0;
            held = false;
            sliding = -1;
        }

        // To the next line that can be chosen, round the ends.
        void Move(OverlayPage page, int step)
        {
            int count = Count(page), line = selected[(int)page];
            for (int i = 0; i < count; i++)
            {
                line = (line + step + count) % count;
                if (Usable(page, line)) break;
            }
            selected[(int)page] = line;
        }

        void Change(int option, int step)
        {
            if (option == Keys) return;
            int slider = SliderOf(option);
            if (ChoicesOf(option) is { } choices) Set(option, Mathf.Clamp(ValueOf(option) + step, 0, choices.Length - 1));
            else if (slider < 0) Set(option, step > 0 ? 1 : 0);
            else
            {
                int max = MaxOf(slider), by = slider >= HdPictures ? StepOf(slider) : Mathf.Max(1, max / 20);
                Set(slider, Mathf.Clamp(ValueOf(slider) + step * by, MinOf(slider), max));
            }
        }

        // ---- drawing: the frame of every page ----

        const float Rows = 1440, Margin = 72, Widest = 1560;       // the widest page with some world beside it

        static readonly Color Veil = new Color(0, 0, 0, 0.55f), Sheet = new Color(ProgramLook.Background.r, ProgramLook.Background.g, ProgramLook.Background.b, 0.96f);
        static readonly Color Edge = new Color(0.75f, 0.83f, 1f), Rule = new Color(0.30f, 0.32f, 0.37f);
        static readonly Color OptionLine = new Color(0.20f, 0.27f, 0.43f);     // darker than a switch that is on, which stands in it

        ProgramLook look;
        GUIStyle entry, small, right, cap;

        void OnGUI()
        {
            if (!Open || shown != State.Overlay.Page) return;       // opened since Update: with the next frame
            if (Event.current.isMouse && Event.current.button != 0)
            {
                Event.current.Use();        // GUI.Button takes any of the mouse's buttons; the menu goes by the left one
                return;
            }
            GUI.depth = -20;   // over the game's screens (ScreenOverlay), under a notice (OnScreenLog) and the pointer
            if (look == null)
            {
                look = new ProgramLook();
                entry = new GUIStyle(look.Subheading) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Ellipsis };
                small = new GUIStyle(look.Status) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
                right = new GUIStyle(small) { alignment = TextAnchor.MiddleRight };
                cap = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter };
            }
            var before = GUI.matrix;
            // The saves and the keys fill the window's height at 100 %, so they grow no further.
            float size = shown == OverlayPage.Load || shown == OverlayPage.Save || shown == OverlayPage.Keys ? Mathf.Min(100, settings.Presentation.DisplaySize) : settings.Presentation.DisplaySize;
            float scale = Mathf.Min(Screen.height / Rows * size / 100, Screen.width / Widest);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            var window = new Rect(0, 0, Screen.width / scale, Screen.height / scale);
            if (shown != OverlayPage.Options && shown != OverlayPage.Keys) ProgramLook.Fill(window, Veil);      // what an option changes is judged in the world beside it
            switch (shown)
            {
                case OverlayPage.Main:
                    DrawEntries(window);
                    DrawSwitches(window);
                    break;
                case OverlayPage.Options: DrawOptions(window); break;
                case OverlayPage.Keys: DrawKeyPage(window); break;
                default: DrawSlots(window); break;
            }
            if (Event.current.type == EventType.Repaint) pointerAt = Event.current.mousePosition;
            GUI.matrix = before;
        }

        // The game's name without its series ("Ravenloft: "), which is too wide for the first page's heading.
        string Title => loader.Profile.Title.Substring(loader.Profile.Title.IndexOf(": ", System.StringComparison.Ordinal) + 1).TrimStart();

        // A page's sheet with its heading.
        void DrawSheet(Rect window, float width, string heading, string under)
        {
            ProgramLook.Fill(new Rect(0, 0, width, window.height), Sheet);
            ProgramLook.Fill(new Rect(width - 2, 0, 2, window.height), Rule);
            GUI.Label(new Rect(Margin, 48, width - Margin, 90), heading, look.Heading);
            GUI.Label(new Rect(Margin, 138, width - Margin, 48), under, look.Subheading);
        }

        // Line `i` of the page is lit when it is the selected one; the pointer selects it as it moves onto it. The colour of the line's small text.
        Color DrawLine(Rect r, int i, bool usable)
        {
            var at = Event.current.mousePosition;
            if (usable && State.Overlay.Naming == 0 && at != pointerAt && r.Contains(at)) selected[(int)shown] = i;
            if (selected[(int)shown] != i || !usable) return ProgramLook.Dim;
            ProgramLook.Fill(r, shown == OverlayPage.Options || shown == OverlayPage.Keys ? OptionLine : ProgramLook.ButtonColour);
            ProgramLook.Fill(new Rect(r.x, r.y, 6, r.height), Edge);
            return ProgramLook.TextColour;
        }

        // ---- the first page ----

        void DrawEntries(Rect window)
        {
            const float width = 812, height = 72, gap = 20;
            DrawSheet(window, width, Title, In("Paused", "Pause"));
            float y = 206;
            for (int i = 0; i < Entries.Length; i++)
            {
                var (choice, english, german, begins) = Entries[i];
                if (begins)
                {
                    ProgramLook.Fill(new Rect(Margin, y + gap / 2, width - 2 * Margin, 2), Rule);
                    y += gap;
                }
                var r = new Rect(Margin - 28, y, width - 2 * (Margin - 28), height);
                bool usable = Usable(OverlayPage.Main, i);
                var beside = DrawLine(r, i, usable);
                GUI.Label(new Rect(Margin, y, 420, height), In(english, german), look.Colour(entry, usable ? ProgramLook.TextColour : ProgramLook.Dim));
                float end = width - Margin;
                if (!usable) GUI.Label(new Rect(end - 420, y, 420, height), WhyNot(choice), look.Colour(right, ProgramLook.Dim));
                else if (choice == MenuOverlay.Resume) KeyCap(end, y + height / 2, "Esc");
                else if (choice == GameMenu.Save) WithKey(end, y, height, In("quick save", "Schnellspeichern"), KeyOf(GameKey.QuickSave), beside);
                else if (choice == GameMenu.Load) WithKey(end, y, height, In("quick load", "Schnellladen"), KeyOf(GameKey.QuickLoad), beside);
                if (usable && GUI.Button(r, GUIContent.none, GUIStyle.none)) Pick(OverlayPage.Main, i);
                y += height;
            }
            DrawParty(new Rect(Margin, y + 24, width - 2 * Margin, window.height - 100 - y - 24));
            if (DrawKeys(window, ("\u2191 \u2193", In("Select", "Auswählen")), ("Enter", In("Choose", "Bestätigen")), ("Esc", In("Resume", "Weiter")))) loader.Host.Choose(MenuOverlay.Resume);
        }

        static string WhyNot(int choice) =>
            choice == GameMenu.Pray ? In("no priest able to", "kein Priester dazu fähig")
            : choice == GameMenu.Memorize ? In("no mage able to", "kein Magier dazu fähig")
            : choice == GameMenu.Load ? In("no saved game yet", "noch kein Spielstand")
            : In("no map here", "hier keine Karte");

        // Every member's name and health, and what takes it out of the fight: the sheet covers the portraits with their bars and tints.
        void DrawParty(Rect r)
        {
            int count = 0;
            foreach (var c in State.Party) if (c != null && !c.IsEmpty) count++;
            if (count == 0) return;
            ProgramLook.Fill(new Rect(r.x, r.y, r.width, 2), Rule);
            float height = Mathf.Min(56, (r.height - 16) / count), y = r.y + 16;
            foreach (var c in State.Party)
            {
                if (c == null || c.IsEmpty) continue;
                float part = c.MaxHitPoints > 0 ? Mathf.Clamp01((float)c.HitPoints / c.MaxHitPoints) : 0;
                GUI.Label(new Rect(r.x, y, 250, height), PartyPanel.Title(c.Name), look.Colour(small, ProgramLook.TextColour));
                var bar = new Rect(r.x + 260, y + height / 2 - 9, r.width - 260 - 130, 18);
                bool dead = (c.Status & CombatRules.StatusDead) != 0;
                if (dead) GUI.Label(new Rect(bar.x, y, bar.width, height), In("Dead", "Tot"), look.Colour(small, ProgramLook.WarningColour));       // for the empty bar
                else
                {
                    if ((c.Status & CombatRules.StatusParalysed) != 0)
                    {
                        GUI.Label(new Rect(bar.x, y - 11, bar.width, height), In("Paralysed", "Gelähmt"), look.Colour(small, ProgramLook.WarningColour));
                        bar.y += 15;
                    }
                    ProgramLook.Fill(bar, ProgramLook.ButtonOffColour);
                    ProgramLook.Fill(new Rect(bar.x, bar.y, bar.width * part, bar.height), Color.Lerp(new Color(0.8f, 0.15f, 0.1f), new Color(0.2f, 0.75f, 0.25f), part));     // as the party strip's
                }
                GUI.Label(new Rect(r.xMax - 125, y, 125, height), $"{c.HitPoints}/{c.MaxHitPoints}", look.Colour(right, ProgramLook.Dim));
                y += height;
            }
        }

        // ---- the switches ----

        // Mouse look and the original's mode hold for the running game, as with their keys; the language is written to settings.json.
        void DrawSwitches(Rect window)
        {
            const float width = 640, inner = 44, button = 150;
            bool original = loader.Host.Style == PlayStyle.Original;
            var r = new Rect(window.width - width - Margin, Margin, width, 680);
            ProgramLook.Fill(r, Sheet);
            ProgramLook.Fill(new Rect(r.x, r.y, r.width, 4), ProgramLook.ButtonColour);
            float x = r.x + inner, end = r.xMax - inner, y = r.y + 24;
            GUI.Label(new Rect(x, y, end - x, 44), In("Changes at once", "Wirkt sofort"), look.Colour(small, ProgramLook.Dim));

            y += 60;
            GUI.Label(new Rect(x, y, 330, 66), "Mouse look", look.Colour(entry, original ? ProgramLook.Dim : ProgramLook.TextColour));
            KeyCap(end - button - 20, y + 33, KeyOf(GameKey.MouseLook));
            bool on = mouse.MouseLookOn;
            var at = new Rect(end - button, y, button, 66);
            if (original) GUI.Label(at, In("Off", "Aus"), look.Colour(look.ButtonOff, ProgramLook.Dim));
            else if (GUI.Button(at, OnOff(on), on ? look.Button : look.ButtonOff)) mouse.MouseLookOn = !on;
            Note(original ? In("Not in Original mode.", "Nicht im Original mode.") : In("Hold the right button to look around.", "Rechte Maustaste halten zum Umsehen."), ProgramLook.Dim);

            y += 170;
            GUI.Label(new Rect(x, y, 330, 66), "Original mode", look.Colour(entry, ProgramLook.TextColour));
            KeyCap(end - button - 20, y + 33, KeyOf(GameKey.OriginalMode));
            if (GUI.Button(new Rect(end - button, y, button, 66), OnOff(original), original ? look.Button : look.ButtonOff))
                loader.Host.Style = original ? PlayStyle.Modern : PlayStyle.Original;
            Note(In($"The original's look, controls and menu. {KeyOf(GameKey.OriginalMode)} in the game leads back.", $"Aussehen, Bedienung und Menü wie früher. Im Spiel führt {KeyOf(GameKey.OriginalMode)} zurück."), ProgramLook.Dim);

            y += 190;
            if (look.LanguageSwitch(new Rect(x, y, end - x, 66)) is { } language) ChooseLanguage(language);
            if (settingsProblem != null) Note(In(settingsProblem), ProgramLook.WarningColour);
            else if (loader.Profile.Edition != null) Note(In("The game itself follows at its next start, if your copy has this language.", "Das Spiel selbst folgt beim nächsten Start, wenn deine Kopie diese Sprache enthält."), ProgramLook.Dim);
            else Note(In("The game's own texts follow at its next start, as far as there are German ones.", "Die Texte des Spiels folgen beim nächsten Start, soweit es sie auf Deutsch gibt."), ProgramLook.Dim);

            void Note(string text, Color colour) => GUI.Label(new Rect(x, y + 74, end - x, 84), text, look.Colour(look.Status, colour));
        }

        void ChooseLanguage(string language) => Write(s => Choose(s, language, UnityDataPaths.SettingsFile));

        // ---- the options ----

        void DrawOptions(Rect window)
        {
            const float width = 1140, height = 78, control = 495, button = 138, gap = 4;
            DrawSheet(window, width, In("Options", "Optionen"), Title);
            float tabWidth = (width - 2 * Margin - (AllTabs.Length - 1) * gap) / AllTabs.Length;
            for (int i = 0; i < tabs.Length; i++)
                if (GUI.Button(new Rect(Margin + i * (tabWidth + gap), 206, tabWidth, 66), In(tabs[i].Name), i == tab ? look.Button : look.ButtonOff)) Turn(i);
            float y = 296;
            var lines = tabs[tab].Lines;
            for (int i = 0; i < lines.Length; i++)
            {
                var (option, english, german, note) = lines[i];
                string whyNot = WhyNotOption(option);
                DrawLine(new Rect(Margin - 28, y, width - 2 * (Margin - 28), height), i, whyNot == null);
                GUI.Label(new Rect(Margin, y, control - Margin, height), In(english, german), look.Colour(entry, whyNot == null ? ProgramLook.TextColour : ProgramLook.Dim));
                int slider = SliderOf(option), value = ValueOf(option);
                float x = control;
                if (whyNot != null) GUI.Label(new Rect(x, y, width - Margin - x, height), whyNot, look.Colour(small, ProgramLook.Dim));
                else if (option == Keys)
                {
                    if (GUI.Button(new Rect(x, y + 8, 240, height - 16), In("Change \u2026", "Ändern \u2026"), look.ButtonOff)) Pick(OverlayPage.Options, i);
                }
                else if (ChoicesOf(option) is { } choices) DrawChoices(new Rect(x, y + 8, width - Margin - x, height - 16), option, choices, value, gap);
                else
                {
                    if (slider != option)
                    {
                        if (GUI.Button(new Rect(x, y + 8, button, height - 16), OnOff(value != 0), value != 0 ? look.Button : look.ButtonOff)) Pick(OverlayPage.Options, i);
                        x += button + 44;
                    }
                    if (slider >= 0) Slider(new Rect(x, y, width - Margin - 130 - x, height), slider, new Rect(width - Margin - 110, y, 110, height));
                }
                y += height;
                if (note == null) continue;
                GUI.Label(new Rect(control, y - 6, width - control, 40), string.Format(In(note), KeyOf(GameKey.Pause)), look.Colour(small, ProgramLook.Dim));
                y += 40;
            }
            if (settingsProblem != null) DrawProblem(new Rect(width + 40, Margin, window.width - width - 40 - Margin, 0));
            if (DrawKeys(window, ("\u2191 \u2193", In("Select", "Auswählen")), ("\u2190 \u2192", In("Change", "Ändern")), ("Tab", In("Next tab", "Nächster Reiter")), ("Esc", In("Back", "Zurück"))))
                loader.Host.Choose(MenuOverlay.Back);
        }

        // One button for each value, wide as its text needs, together as wide as the line's room.
        void DrawChoices(Rect r, int option, BothLanguages[] choices, int value, float gap)
        {
            float texts = choices.Sum(c => look.Button.CalcSize(new GUIContent(In(c))).x), more = (r.width - (choices.Length - 1) * gap - texts) / choices.Length, x = r.x;
            for (int i = 0; i < choices.Length; i++)
            {
                float width = look.Button.CalcSize(new GUIContent(In(choices[i]))).x + more;
                if (GUI.Button(new Rect(x, r.y, width, r.height), In(choices[i]), i == value ? look.Button : look.ButtonOff)) Set(option, i);
                x += width + gap;
            }
        }

        // Beside the sheet, which has no room left: why a setting could not be written.
        void DrawProblem(Rect r)
        {
            var text = new GUIContent(In(settingsProblem));
            var style = look.Colour(look.Status, ProgramLook.WarningColour);
            r.height = style.CalcHeight(text, r.width - 40) + 40;
            ProgramLook.Fill(r, Sheet);
            GUI.Label(new Rect(r.x + 20, r.y + 20, r.width - 40, r.height - 40), text, style);
        }

        // An option's slider and its value; the game gets the value when the slider is let go, as the brightness makes the world's pictures anew.
        void Slider(Rect r, int option, Rect number)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive), min = MinOf(option), max = MaxOf(option), step = StepOf(option);
            var e = Event.current;
            int Here() => min + Mathf.RoundToInt(Mathf.Clamp01((e.mousePosition.x - r.x) / r.width) * (max - min) / step) * step;
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (e.button != 0 || !r.Contains(e.mousePosition)) break;
                    GUIUtility.hotControl = id;
                    (held, sliding, slidTo) = (true, option, Here());
                    e.Use();
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl != id) break;
                    slidTo = Here();
                    e.Use();
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl != id) break;
                    GUIUtility.hotControl = 0;
                    if (held) Set(option, slidTo);
                    held = false;
                    e.Use();
                    break;
            }
            int value = sliding == option ? slidTo : ValueOf(option);
            float at = r.width * (value - min) / (max - min);
            ProgramLook.Fill(new Rect(r.x, r.center.y - 5, r.width, 10), Rule);
            ProgramLook.Fill(new Rect(r.x, r.center.y - 5, at, 10), Edge);
            ProgramLook.Fill(new Rect(r.x + at - 12, r.center.y - 20, 24, 40), ProgramLook.TextColour);
            GUI.Label(number, value.ToString(CultureInfo.InvariantCulture) + (option >= HdPictures ? " %" : ""), look.Colour(right, ProgramLook.TextColour));
        }

        // ---- the keys ----

        // The page's groups; their lines are the actions in the order of GameKey, each with its key on the keypad, which stays. The first groups stand on the left.
        const int LeftGroups = 3, LeftLines = (int)GameKey.Inventory;
        static readonly (string English, string German, (string English, string German, string Keypad)[] Lines)[] KeyGroups =
        {
            ("Moving", "Bewegen", new[]
            {
                ("Forward", "Vorwärts", "Num 8"), ("Back", "Rückwärts", "Num 2"), ("Step left", "Schritt links", "Num 4"), ("Step right", "Schritt rechts", "Num 6"),
                ("Turn left", "Links drehen", "Num 7"), ("Turn right", "Rechts drehen", "Num 9"),
            }),
            ("Mouse", "Maus", new[] { ("Mouse look", "Mouse look", ""), ("Next hand", "Nächste Hand", ""), ("Capture the mouse", "Maus fangen", "") }),
            ("Game", "Spiel", new[]
            {
                ("Pause", "Pause", ""), ("Quick save", "Schnellspeichern", ""), ("Quick load", "Schnellladen", ""), ("Time of day", "Uhrzeit", ""), ("Drop (inventory)", "Ablegen (Inventar)", ""),
            }),
            ("Inventory", "Inventar öffnen", new[]
            {
                ("First member", "Erste Figur", ""), ("Member 1", "Figur 1", ""), ("Member 2", "Figur 2", ""), ("Member 3", "Figur 3", ""), ("Member 4", "Figur 4", ""),
            }),
            ("Give what you hold (not in every game)", "Gehaltenes geben (nicht in jedem Spiel)", new[]
            {
                ("To member 1", "An Figur 1", ""), ("To member 2", "An Figur 2", ""), ("To member 3", "An Figur 3", ""), ("To member 4", "An Figur 4", ""),
            }),
            ("Display", "Anzeige", new[] { ("The game's frame", "Spielrahmen", ""), ("Party strip", "Gruppenleiste", ""), ("Original mode", "Original mode", "") }),
            ("Creating a character", "Figur erschaffen", new[] { ("Raise a value", "Wert erhöhen", "Num +"), ("Lower a value", "Wert senken", "Num \u2212") }),
        };
        static readonly (string English, string German, string Keypad)[] KeyLines = KeyGroups.SelectMany(g => g.Lines).ToArray();

        // An action as a sentence names it: the inventory's lines say what they are only under their heading.
        static string NameOf(GameKey what)
        {
            string name = In(KeyLines[(int)what].English, KeyLines[(int)what].German);
            return what >= GameKey.Inventory && what <= GameKey.Inventory4 ? In("Inventory, ", "Inventar, ") + name : name;
        }

        enum Choice { None, Press, Answer, Reset }

        Choice choice;              // what the page waits for: a key for the selected place, or an answer about `asked` or about the defaults
        int place;                  // the selected line's first or second key
        string asked;               // the key pressed for it, which is another action's
        BothLanguages keyNote;      // why the last key pressed did nothing
        Key letGo;                  // pressed for the page: until it is let go no key does anything (SimulationKeys.Choosing)

        GameKey Chosen => (GameKey)selected[(int)OverlayPage.Keys];
        bool ResetSelected => selected[(int)OverlayPage.Keys] == KeyBindings.Count;      // the button, one past the lines

        void NoChoice()
        {
            choice = Choice.None;
            asked = null;
            keyNote = null;
            letGo = Key.None;
            SimulationKeys.Choosing = false;
        }

        void Begin(Choice what)
        {
            choice = what;
            asked = null;
            keyNote = null;
            SimulationKeys.Choosing = true;
        }

        void UpdateKeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (letGo != Key.None && !kb[letGo].isPressed) letGo = Key.None;
            if (letGo == Key.None && !SystemKeys.CommandHeld(kb))
            {
                bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame, escape = kb.escapeKey.wasPressedThisFrame;
                if (choice == Choice.None) Navigate(kb, enter);
                else if (escape || enter && choice != Choice.Press)
                {
                    letGo = escape ? Key.Escape : kb.enterKey.isPressed ? Key.Enter : Key.NumpadEnter;
                    Answer(enter);
                }
                else if (choice == Choice.Press) TakeKey(kb);
            }
            SimulationKeys.Choosing = choice != Choice.None || letGo != Key.None;
        }

        // The arrows over the lines, the two places of each and the two columns.
        void Navigate(Keyboard kb, bool enter)
        {
            ref int line = ref selected[(int)OverlayPage.Keys];
            int count = KeyBindings.Count + 1, was = line * KeyBindings.Slots + place;
            if (kb.downArrowKey.wasPressedThisFrame) line = (line + 1) % count;
            if (kb.upArrowKey.wasPressedThisFrame) line = (line + count - 1) % count;
            int across = ResetSelected ? 0 : (kb.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (kb.leftArrowKey.wasPressedThisFrame ? 1 : 0);
            int column = (line >= LeftLines ? KeyBindings.Slots : 0) + place + across;
            if (across != 0 && column >= 0 && column < 2 * KeyBindings.Slots)
            {
                line = line % LeftLines + column / KeyBindings.Slots * LeftLines;
                place = column % KeyBindings.Slots;
            }
            if (line * KeyBindings.Slots + place != was) keyNote = null;
            if (enter) Begin(ResetSelected ? Choice.Reset : Choice.Press);
            else if (kb.backspaceKey.wasPressedThisFrame && !ResetSelected && settings.Keys.Key(Chosen, place) != null
                     && !ChangeKeys(keys => keys.Clear(Chosen, place)) && settingsProblem == null)
                keyNote = new BothLanguages("The last key stays. Enter puts another in its place.", "Die letzte Taste bleibt. Enter setzt eine andere an ihre Stelle.");
        }

        void TakeKey(Keyboard kb)
        {
            string key = KeyBindings.Choosable.FirstOrDefault(k => kb[SystemKeys.Named(k)].wasPressedThisFrame);
            if (key == null)
            {
                if (kb.anyKey.wasPressedThisFrame && !kb.shiftKey.isPressed)     // Shift: held for quick load, whose Shift is not asked for
                    keyNote = new BothLanguages("This key stays as it is. Press another one, or Esc.", "Diese Taste bleibt, wie sie ist. Drück eine andere oder Esc.");
                return;
            }
            var (answer, _) = settings.Keys.Ask(Chosen, place, key);
            if (answer == KeyAnswer.OnlyMoves)
            {
                keyNote = new BothLanguages("The arrows are for moving only. Press another key, or Esc.", "Die Pfeile sind nur zum Bewegen da. Drück eine andere Taste oder Esc.");
                return;
            }
            letGo = SystemKeys.Named(key);
            Begin(answer == KeyAnswer.Free ? Choice.None : Choice.Answer);
            if (answer == KeyAnswer.Free) ChangeKeys(keys => keys.Set(Chosen, place, key));
            else asked = key;
        }

        // The answer to what the page waits for; the key asked about may be one that can't be had.
        void Answer(bool yes)
        {
            var (what, key) = (choice, asked);
            Begin(Choice.None);
            if (!yes) return;
            if (what == Choice.Reset) ChangeKeys(keys => { keys.Reset(); return true; });
            else if (what == Choice.Answer) ChangeKeys(keys => keys.Set(Chosen, place, key));
        }

        // Changes the keys, writes them and gives them to the game; false: nothing has changed.
        bool ChangeKeys(System.Func<KeyBindings, bool> change)
        {
            bool changed = false;
            if (!Write(s => { if (changed = change(s.Keys)) s.Save(UnityDataPaths.SettingsFile); })) return false;
            loader.Host.Keys = settings.Keys;
            return changed;
        }

        GUIStyle keyName, keyCell, keyQuestion;

        void DrawKeyPage(Rect window)
        {
            const float width = Widest, columnAt = 808, column = 680, head = 54, height = 60, cell = 172, cellsAt = 328, top = 184, foot = 1264;
            if (keyName == null)
            {
                keyName = new GUIStyle(entry) { fontSize = 28 };
                keyQuestion = new GUIStyle(keyName) { fontSize = 26, wordWrap = true, clipping = TextClipping.Overflow };     // two lines at most
                keyCell = new GUIStyle(look.ButtonOff) { fontSize = 26, clipping = TextClipping.Clip, padding = new RectOffset() };
            }
            DrawSheet(window, width, In("Keys", "Tasten"), In("For all three games", "Für alle drei Spiele"));
            var bindings = settings.Keys;
            var (answer, owner) = choice == Choice.Answer ? bindings.Ask(Chosen, place, asked) : (KeyAnswer.Free, Chosen);
            var button = new Rect(1158, 84, 330, 66);
            bool moved = Event.current.mousePosition != pointerAt && choice == Choice.None;
            if (moved && button.Contains(Event.current.mousePosition)) selected[(int)OverlayPage.Keys] = KeyBindings.Count;
            if (GUI.Button(button, In("Reset all keys", "Alle zurücksetzen"), look.ButtonOff))
            {
                selected[(int)OverlayPage.Keys] = KeyBindings.Count;
                Begin(Choice.Reset);
            }
            if (ResetSelected) Frame(button, Edge);

            float x = Margin, y = top;
            int i = 0;
            for (int group = 0; group < KeyGroups.Length; group++)
            {
                if (group == LeftGroups) (x, y) = (columnAt, top);
                GUI.Label(new Rect(x, y + 4, column, head - 8), In(KeyGroups[group].English, KeyGroups[group].German), look.Colour(small, ProgramLook.Dim));
                ProgramLook.Fill(new Rect(x, y + head - 3, column, 2), Rule);
                y += head;
                foreach (var (english, german, keypad) in KeyGroups[group].Lines)
                {
                    var what = (GameKey)i;
                    bool warned = bindings.Lacks(what) || choice == Choice.Answer && what == owner;
                    DrawLine(new Rect(x - 20, y, column + 28, height), i, choice == Choice.None || what == Chosen);
                    GUI.Label(new Rect(x, y, cellsAt, height), In(english, german), look.Colour(keyName, warned ? ProgramLook.WarningColour : ProgramLook.TextColour));
                    GUI.Label(new Rect(x, y, cellsAt - 14, height), keypad, look.Colour(right, ProgramLook.Dim));
                    for (int slot = 0; slot < KeyBindings.Slots; slot++)
                    {
                        var r = new Rect(x + cellsAt + slot * 180, y + 4, cell, height - 8);
                        bool here = what == Chosen && slot == place && !ResetSelected, waits = here && choice == Choice.Press;
                        if (moved && r.Contains(Event.current.mousePosition)) place = slot;
                        string key = bindings.Key(what, slot), text = waits ? In("press \u2026", "drücken \u2026") : SystemKeys.Label(here && choice == Choice.Answer ? asked : key);
                        if (!waits && what == GameKey.QuickLoad && (key != null || here && choice == Choice.Answer)) text = In("Shift + ", "Umschalt + ") + text;
                        if (KeyCell(r, text, key == null && !waits && !(here && choice == Choice.Answer)))
                        {
                            (selected[(int)OverlayPage.Keys], place) = (i, slot);
                            Begin(Choice.Press);
                        }
                        if (waits) ProgramLook.Fill(r, ProgramLook.ButtonColour);
                        if (waits) GUI.Label(r, text, look.Colour(cap, ProgramLook.TextColour));
                        if (choice == Choice.Answer && (here || key == asked)) Frame(r, ProgramLook.WarningColour);
                        else if (here) Frame(r, Edge);
                    }
                    y += height;
                    i++;
                }
            }
            DrawKeyFoot(window, new Rect(Margin - 20, foot, width - 2 * (Margin - 20), 78), answer, owner);
        }

        // A place for a key; a long name is written smaller.
        bool KeyCell(Rect r, string text, bool empty)
        {
            var style = look.Colour(keyCell, empty ? ProgramLook.Dim : ProgramLook.TextColour);
            var content = new GUIContent(text);
            float wide = style.CalcSize(content).x;
            int size = style.fontSize;
            if (wide > r.width - 8) style.fontSize = Mathf.FloorToInt(size * (r.width - 8) / wide);
            bool clicked = GUI.Button(r, content, style);
            style.fontSize = size;
            return clicked;
        }

        static void Frame(Rect r, Color colour)
        {
            const float line = 3;
            ProgramLook.Fill(new Rect(r.x - line, r.y - line, r.width + 2 * line, line), colour);
            ProgramLook.Fill(new Rect(r.x - line, r.yMax, r.width + 2 * line, line), colour);
            ProgramLook.Fill(new Rect(r.x - line, r.y, line, r.height), colour);
            ProgramLook.Fill(new Rect(r.xMax, r.y, line, r.height), colour);
        }

        // Below the lines: the question about a key or the defaults with its buttons, else what to do or why nothing was done; then the keys of the page.
        void DrawKeyFoot(Rect window, Rect bar, KeyAnswer answer, GameKey owner)
        {
            var text = new Rect(Margin, bar.y, bar.width - 40, bar.height);
            if (choice == Choice.Answer || choice == Choice.Reset)
            {
                bool only = answer == KeyAnswer.OnlyKey;
                string yes = choice == Choice.Reset ? In("Reset", "Zurücksetzen") : answer == KeyAnswer.Swap ? In("Swap", "Tauschen") : In("Take it", "Übernehmen"), no = only ? "OK" : In("Leave it", "Lassen");
                ProgramLook.Fill(bar, ProgramLook.ButtonOffColour);
                ProgramLook.Fill(new Rect(bar.x, bar.y, 6, bar.height), ProgramLook.WarningColour);
                text.width -= only ? 220 : 450;
                GUI.Label(text, choice == Choice.Reset ? In("Give every key its default again?", "Alle Tasten wieder auf die Vorgabe setzen?") : Question(answer, owner), look.Colour(keyQuestion, ProgramLook.WarningColour));
                bool said = !only && GUI.Button(new Rect(bar.xMax - 460, bar.y + 6, 230, bar.height - 12), yes, look.Button);
                if (GUI.Button(new Rect(bar.xMax - 220, bar.y + 6, 190, bar.height - 12), no, look.ButtonOff) || said) Answer(said);
                else if (only ? DrawKeys(window, ("Esc", no)) : DrawKeys(window, ("Enter", yes), ("Esc", no))) Answer(false);
                return;
            }
            bool press = choice == Choice.Press, warns = settingsProblem != null || keyNote != null;
            GUI.Label(text, settingsProblem != null ? In(settingsProblem) : keyNote != null ? In(keyNote)
                            : press ? In($"Press the new key for {NameOf(Chosen)}. Esc leaves everything as it is.", $"Drück die neue Taste für {NameOf(Chosen)}. Esc lässt alles, wie es ist.")
                            : In("Esc, Enter, Backspace, Shift, Cmd and the number pad's keys stay as they are.", "Esc, Enter, Rücktaste, Umschalt, Cmd und die Tasten des Ziffernblocks bleiben, wie sie sind."),
                      look.Colour(small, warns ? ProgramLook.WarningColour : press ? ProgramLook.TextColour : ProgramLook.Dim));
            if (press)
            {
                if (DrawKeys(window, ("Esc", In("Cancel", "Abbrechen")))) Answer(false);
            }
            else if (DrawKeys(window, ("\u2191 \u2193 \u2190 \u2192", In("Select", "Auswählen")), ("Enter", In("Change", "Ändern")), (In("Backspace", "Rücktaste"), In("Clear second key", "Zweite Taste leeren")), ("Esc", In("Back", "Zurück"))))
                loader.Host.Choose(MenuOverlay.Back);
        }

        // What becomes of the other action whose key was pressed.
        string Question(KeyAnswer answer, GameKey owner)
        {
            string key = SystemKeys.Label(asked), name = NameOf(owner);
            if (answer == KeyAnswer.OnlyKey) return In($"{key} is the only key for {name}. Give that another one first.", $"{key} ist die einzige Taste für {name}. Gib dem erst eine andere.");
            if (answer == KeyAnswer.Swap)
            {
                string mine = SystemKeys.Label(settings.Keys.Key(Chosen, place));
                return In($"{key} is already {name}. Swapped, {name} gets {mine}.", $"{key} ist schon {name}. Beim Tauschen bekommt {name} {(mine.Length == 1 ? "das" : "die Taste")} {mine}.");
            }
            string left = settings.Keys.Key(owner, settings.Keys.Key(owner) == asked ? 1 : 0);
            return left == null ? In($"{key} is already {name}, which then has no key.", $"{key} ist schon {name}. Dort bleibt dann keine Taste.")
                                : In($"{key} is already {name}, which keeps {SystemKeys.Label(left)}.", $"{key} ist schon {name}. Dort bleibt {SystemKeys.Label(left)}.");
        }

        // ---- the saves ----

        Texture2D[] pictures = System.Array.Empty<Texture2D>();     // by slot; null for a save without one
        OverlaySlot[] picturesOf;
        Texture2D view;                                             // on the page Save: the picture a save made now would get

        void ReadPictures()
        {
            FreePictures();
            picturesOf = State.Overlay.Slots;
            pictures = new Texture2D[picturesOf.Length];
            for (int slot = 0; slot < pictures.Length; slot++)
                pictures[slot] = picturesOf[slot].Empty ? null : Picture(State.SaveStore.ReadFile(slot, SaveGames.PictureFile));
            if (State.Overlay.Page == OverlayPage.Save) view = Picture(SavePictures.TryTake(loader.Player.Eye));
        }

        static Texture2D Picture(byte[] file)
        {
            if (file == null) return null;
            var t = new Texture2D(2, 2) { hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            if (t.LoadImage(file)) return t;
            Destroy(t);
            return null;
        }

        void FreePictures()
        {
            foreach (var t in pictures) if (t != null) Destroy(t);
            pictures = System.Array.Empty<Texture2D>();
            if (view != null) Destroy(view);
            view = null;
            picturesOf = null;
        }

        void DrawSlots(Rect window)
        {
            const float width = 1412;
            var o = State.Overlay;
            bool saving = shown == OverlayPage.Save;
            float step = saving ? 104 : 78, pictureWidth = saving ? 160 : 120, pictureHeight = saving ? 96 : 72;     // 14 lines for loading, 10 for saving
            DrawSheet(window, width, saving ? In("Save", "Speichern") : In("Load", "Laden"), Title);
            float y = 200;
            for (int i = 0; i < Count(shown); i++)
            {
                int slot = o.Lines[i];
                bool auto = slot >= SaveGames.FirstAuto;
                var s = o.Slots[slot];
                bool naming = o.Naming == slot && saving, usable = Usable(shown, i);
                if (naming) selected[(int)shown] = i;
                var r = new Rect(Margin - 28, y, width - 2 * (Margin - 28), step);
                var beside = DrawLine(r, i, usable);
                if (slot != SaveGames.QuickSlot && !auto) GUI.Label(new Rect(Margin - 10, y, 52, step), slot.ToString(CultureInfo.InvariantCulture), look.Colour(right, beside));
                var picture = new Rect(Margin + 64, y + (step - pictureHeight) / 2, pictureWidth, pictureHeight);
                ProgramLook.Fill(picture, ProgramLook.ButtonOffColour);
                var shot = naming ? view : slot < pictures.Length ? pictures[slot] : null;
                if (shot != null) GUI.DrawTexture(picture, shot, ScaleMode.ScaleAndCrop, false);
                else if (!s.Empty) GUI.Label(picture, In("no picture", "kein Bild"), look.Colour(cap, ProgramLook.Dim));
                var name = new Rect(picture.xMax + 36, y, 700, step);
                if (naming)
                {
                    ProgramLook.Fill(new Rect(name.x - 16, y + 14, name.width, step - 28), ProgramLook.Background);
                    GUI.Label(name, GameFont.Unicode(o.Name) + (Time.unscaledTime % 1 < 0.5f ? "|" : ""), look.Colour(entry, ProgramLook.TextColour));
                }
                else
                {
                    GUI.Label(name, slot == SaveGames.QuickSlot ? In("Quick save", "Schnellspeicher") : auto ? In("Autosave", "Automatisch") : s.Empty ? In("Empty", "Leer") : GameFont.Unicode(s.Name),
                              look.Colour(entry, s.Empty ? beside : ProgramLook.TextColour));
                    if (s.SavedAt is { } at)
                        GUI.Label(new Rect(width - Margin - 340, y, 330, step), at.ToString(In("d MMM yyyy, HH:mm", "dd.MM.yyyy, HH:mm"), CultureInfo.InvariantCulture), look.Colour(right, beside));
                    if (usable && GUI.Button(r, GUIContent.none, GUIStyle.none)) Pick(shown, i);
                }
                y += step;
                bool ends = slot == SaveGames.QuickSlot || auto && o.Lines[i + 1] < SaveGames.FirstAuto;       // the player's own come last
                if (!ends) continue;
                ProgramLook.Fill(new Rect(Margin, y + 6, width - 2 * Margin, 2), Rule);
                y += 14;
            }
            bool back = o.Naming != 0
                ? DrawKeys(window, ("Enter", In("Save", "Speichern")), ("Esc", In("Cancel", "Abbrechen")))
                : DrawKeys(window, ("\u2191 \u2193", In("Select", "Auswählen")), ("Enter", saving ? In("Name it", "Benennen") : In("Load", "Laden")), ("Esc", In("Back", "Zurück")));
            if (back) loader.Host.Choose(MenuOverlay.Back);
        }

        // ---- small parts ----

        static string OnOff(bool on) => on ? In("On", "An") : In("Off", "Aus");

        // A key's cap that ends at column `end`, its middle at row `middle`; its left edge.
        float KeyCap(float end, float middle, string key)
        {
            var style = look.Colour(cap, ProgramLook.TextColour);
            float width = style.CalcSize(new GUIContent(key)).x + 26;
            var r = new Rect(end - width, middle - 22, width, 44);
            ProgramLook.Fill(r, ProgramLook.Dim);
            ProgramLook.Fill(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), ProgramLook.Background);
            GUI.Label(r, key, style);
            return r.x;
        }

        void WithKey(float end, float y, float height, string what, string key, Color colour)
        {
            float x = KeyCap(end, y + height / 2, key);
            GUI.Label(new Rect(x - 316, y, 300, height), what, look.Colour(right, colour));
        }

        // The keys at a page's foot; the last one, which leads back, can be clicked: whether it was.
        bool DrawKeys(Rect window, params (string Key, string What)[] keys)
        {
            float x = Margin, middle = window.height - 48;
            bool clicked = false;
            for (int i = 0; i < keys.Length; i++)
            {
                float capWidth = cap.CalcSize(new GUIContent(keys[i].Key)).x + 26, textWidth = small.CalcSize(new GUIContent(keys[i].What)).x + 4;
                KeyCap(x + capWidth, middle, keys[i].Key);
                GUI.Label(new Rect(x + capWidth + 14, middle - 22, textWidth, 44), keys[i].What, look.Colour(small, ProgramLook.Dim));
                if (i == keys.Length - 1) clicked = GUI.Button(new Rect(x, middle - 22, capWidth + 14 + textWidth, 44), GUIContent.none, GUIStyle.none);
                x += capWidth + 14 + textWidth + 44;
            }
            return clicked;
        }
    }
}
