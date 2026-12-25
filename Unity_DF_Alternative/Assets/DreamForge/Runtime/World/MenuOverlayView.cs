// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using System.Globalization;
using DreamForge.Core;
using DreamForge.Data;
using DreamForge.Formats;
using DreamForge.Launcher;
using DreamForge.Settings;
using DreamForge.Simulation;
using UnityEngine;
using static DreamForge.Settings.ProgramText;

namespace DreamForge.World
{
    /// <summary>
    /// Draws the menu over the play screen (Simulation.MenuOverlay) from GameState.Overlay and tells the game what was chosen
    /// (<see cref="SimulationHost.Choose"/>), by the mouse or by the arrows and Enter; Escape is the game's. The world stays
    /// visible, darkened but for the options, which show in it. The switches on the right are the presentation's own: mouse
    /// look and the original's mode for the running game, as M and O, the language as in the game list. IMGUI, in the look of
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

        // The options, by OptionsScreen's lines, with the heading above the first of each group.
        static readonly (int Option, string English, string German, BothLanguages Heading)[] OptionLines =
        {
            (OptionsScreen.Sound, "Sound", "Geräusche", new BothLanguages("Sound", "Ton")), (OptionsScreen.Music, "Music", "Musik", null),
            (OptionsScreen.Palette, "Brightness", "Helligkeit", new BothLanguages("Picture", "Bild")), (OptionsScreen.Distancing, "Distance", "Sichtweite", null),
            (OptionsScreen.Floors, "Floors", "Böden", null), (OptionsScreen.Ceiling, "Ceilings", "Decken", null),
            (OptionsScreen.Sky, "Sky", "Himmel", null), (OptionsScreen.SpriteDither, "Dithering", "Rasterung", null),
            (OptionsScreen.ClickSpeed, "Double click", "Doppelklick", new BothLanguages("Controls", "Bedienung")), (OptionsScreen.StepMovement, "Step movement", "Schrittweise gehen", null),
        };

        const int VolumeMax = 100;

        LevelLoader loader;
        MouseControls mouse;
        OverlayPage shown;                          // as of the last Update
        readonly int[] selected = new int[5];       // by page: the line the arrows and the pointer moved to
        Vector2 pointerAt;                          // where the pointer was last drawn; the line under it is taken only once it moves
        int sliding = -1, slidTo;                   // the option whose slider is held, and where; the game gets it when it is let go
        bool held;
        BothLanguages languageProblem;

        GameState State => loader.Host != null ? loader.Host.State : null;
        /// <summary>The menu is open and nothing covers it (the view from above, a notice, under which the game stands).</summary>
        bool Open => State != null && State.Overlay.Page != OverlayPage.None && loader.Player != null && loader.Player.InputEnabled && !OnScreenLog.NoticeOpen;

        void Awake()
        {
            loader = GetComponent<LevelLoader>();
            mouse = GetComponent<MouseControls>();
        }

        void OnDestroy()
        {
            FreePictures();
            look?.Free();
        }

        static int Count(OverlayPage page) =>
            page == OverlayPage.Main ? Entries.Length : page == OverlayPage.Options ? OptionLines.Length : page == OverlayPage.Load ? SaveGames.LastSlot + 1 : SaveGames.LastSlot;

        bool Usable(OverlayPage page, int line)
        {
            var o = State.Overlay;
            if (page == OverlayPage.Load) return !o.Slots[line].Empty;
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
            else if (page == OverlayPage.Load) loader.Host.Choose(MenuOverlay.Slot, line);
            else if (page == OverlayPage.Save) loader.Host.Choose(MenuOverlay.Slot, line + SaveGames.FirstSlot);
            else if (MaxOf(OptionLines[line].Option) == 0) Set(OptionLines[line].Option, OptionsScreen.ValueOf(State, OptionLines[line].Option) ^ 1);
        }

        void Set(int option, int value) => loader.Host.Choose(MenuOverlay.Option, option, value);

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
                default: return 0;
            }
        }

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
                if (shown == OverlayPage.None) System.Array.Clear(selected, 0, selected.Length);
                shown = page;
                if (held) GUIUtility.hotControl = 0;        // its release would come to no slider, and no button would work after it
                held = false;
                sliding = -1;
            }
            if (page != OverlayPage.Load && page != OverlayPage.Save) FreePictures();
            else if (picturesOf != State.Overlay.Slots) ReadPictures();
            var kb = SystemKeys.EngineKeyboard;
            if (page == OverlayPage.None || kb == null || State.Overlay.Naming != 0) return;     // while a name is typed the keys are its text
            ref int line = ref selected[(int)page];
            if (!Usable(page, line)) Move(page, 1);
            if (kb.downArrowKey.wasPressedThisFrame) Move(page, 1);
            if (kb.upArrowKey.wasPressedThisFrame) Move(page, -1);
            if (page == OverlayPage.Options && kb.rightArrowKey.wasPressedThisFrame) Change(OptionLines[line].Option, 1);
            if (page == OverlayPage.Options && kb.leftArrowKey.wasPressedThisFrame) Change(OptionLines[line].Option, -1);
            if ((kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && Usable(page, line)) Pick(page, line);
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
            int slider = SliderOf(option);
            if (slider < 0) Set(option, step > 0 ? 1 : 0);
            else
            {
                int max = MaxOf(slider), by = Mathf.Max(1, max / 20);
                Set(slider, Mathf.Clamp(OptionsScreen.ValueOf(State, slider) + step * by, 0, max));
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
            float scale = Mathf.Min(Screen.height / Rows, Screen.width / Widest);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            var window = new Rect(0, 0, Screen.width / scale, Screen.height / scale);
            if (shown != OverlayPage.Options) ProgramLook.Fill(window, Veil);      // what an option changes is judged in the world beside it
            switch (shown)
            {
                case OverlayPage.Main:
                    DrawEntries(window);
                    DrawSwitches(window);
                    break;
                case OverlayPage.Options: DrawOptions(window); break;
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
            ProgramLook.Fill(r, shown == OverlayPage.Options ? OptionLine : ProgramLook.ButtonColour);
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
                else if (choice == GameMenu.Save) WithKey(end, y, height, In("quick save", "Schnellspeichern"), "Q", beside);
                else if (choice == GameMenu.Load) WithKey(end, y, height, In("quick load", "Schnellladen"), In("Shift R", "Umschalt R"), beside);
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

        // Mouse look and the original's mode hold for the running game, as with M and O; the language is written to settings.json.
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
            KeyCap(end - button - 20, y + 33, "M");
            bool on = mouse.MouseLookOn;
            var at = new Rect(end - button, y, button, 66);
            if (original) GUI.Label(at, In("Off", "Aus"), look.Colour(look.ButtonOff, ProgramLook.Dim));
            else if (GUI.Button(at, OnOff(on), on ? look.Button : look.ButtonOff)) mouse.MouseLookOn = !on;
            Note(original ? In("Not in Original mode.", "Nicht im Original mode.") : In("Hold the right button to look around.", "Rechte Maustaste halten zum Umsehen."), ProgramLook.Dim);

            y += 170;
            GUI.Label(new Rect(x, y, 330, 66), "Original mode", look.Colour(entry, ProgramLook.TextColour));
            KeyCap(end - button - 20, y + 33, "O");
            if (GUI.Button(new Rect(end - button, y, button, 66), OnOff(original), original ? look.Button : look.ButtonOff))
                loader.Host.Style = original ? PlayStyle.Modern : PlayStyle.Original;
            Note(In("The original's look, controls and menu. O in the game leads back.", "Aussehen, Bedienung und Menü wie früher. Im Spiel führt O zurück."), ProgramLook.Dim);

            y += 190;
            if (look.LanguageSwitch(new Rect(x, y, end - x, 66)) is { } language) ChooseLanguage(language);
            if (languageProblem != null) Note(In(languageProblem), ProgramLook.WarningColour);
            else if (loader.Profile.Edition != null) Note(In("The game itself follows at its next start, if your copy has this language.", "Das Spiel selbst folgt beim nächsten Start, wenn deine Kopie diese Sprache enthält."), ProgramLook.Dim);
            else Note(In("The game's own texts follow at its next start, as far as there are German ones.", "Die Texte des Spiels folgen beim nächsten Start, soweit es sie auf Deutsch gibt."), ProgramLook.Dim);

            void Note(string text, Color colour) => GUI.Label(new Rect(x, y + 74, end - x, 84), text, look.Colour(look.Status, colour));
        }

        // The settings are read anew right before they are written, so nothing the game list wrote is lost; nobody else writes them in play.
        void ChooseLanguage(string language)
        {
            var settings = EngineSettings.Load(UnityDataPaths.SettingsFile, line => Debug.Log("[SIM] " + line));
            try
            {
                Choose(settings, language, UnityDataPaths.SettingsFile);
                languageProblem = null;
            }
            catch (System.Exception e)
            {
                languageProblem = settings.Problem ?? new BothLanguages($"can't write {EngineSettings.FileName}: {e.Message}", $"{EngineSettings.FileName} lässt sich nicht schreiben: {e.Message}");
                Debug.LogWarning("[SIM] " + languageProblem);
            }
        }

        // ---- the options ----

        void DrawOptions(Rect window)
        {
            const float width = 1140, height = 82, control = 495, button = 138;
            DrawSheet(window, width, In("Options", "Optionen"), Title);
            float y = 200;
            for (int i = 0; i < OptionLines.Length; i++)
            {
                var (option, english, german, heading) = OptionLines[i];
                if (heading != null)
                {
                    GUI.Label(new Rect(Margin, y, 400, 60), In(heading), look.Colour(small, Edge));
                    y += 60;
                }
                DrawLine(new Rect(Margin - 28, y, width - 2 * (Margin - 28), height), i, true);
                GUI.Label(new Rect(Margin, y, control - Margin, height), In(english, german), look.Colour(entry, ProgramLook.TextColour));
                int slider = SliderOf(option), value = OptionsScreen.ValueOf(State, option);
                float x = control;
                if (slider != option)
                {
                    if (GUI.Button(new Rect(x, y + 9, button, height - 18), OnOff(value != 0), value != 0 ? look.Button : look.ButtonOff)) Pick(OverlayPage.Options, i);
                    x += button + 44;
                }
                if (slider >= 0) Slider(new Rect(x, y, width - Margin - 130 - x, height), slider, new Rect(width - Margin - 110, y, 110, height));
                y += height;
            }
            if (!DrawKeys(window, ("\u2191 \u2193", In("Select", "Auswählen")), ("\u2190 \u2192", In("Change", "Ändern")), ("Esc", In("Back", "Zurück")))) return;
            loader.Host.Choose(MenuOverlay.Back);
        }

        // An option's slider and its value; the game gets the value when the slider is let go, as the brightness makes the world's pictures anew.
        void Slider(Rect r, int option, Rect number)
        {
            int id = GUIUtility.GetControlID(FocusType.Passive), max = MaxOf(option);
            var e = Event.current;
            int Here() => Mathf.RoundToInt(Mathf.Clamp01((e.mousePosition.x - r.x) / r.width) * max);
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
            int value = sliding == option ? slidTo : OptionsScreen.ValueOf(State, option);
            float at = r.width * value / max;
            ProgramLook.Fill(new Rect(r.x, r.center.y - 5, r.width, 10), Rule);
            ProgramLook.Fill(new Rect(r.x, r.center.y - 5, at, 10), Edge);
            ProgramLook.Fill(new Rect(r.x + at - 12, r.center.y - 20, 24, 40), ProgramLook.TextColour);
            GUI.Label(number, value.ToString(CultureInfo.InvariantCulture), look.Colour(right, ProgramLook.TextColour));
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
            const float width = 1412, step = 104, pictureWidth = 160, pictureHeight = 96;
            var o = State.Overlay;
            bool saving = shown == OverlayPage.Save;
            DrawSheet(window, width, saving ? In("Save", "Speichern") : In("Load", "Laden"), Title);
            float y = 200;
            for (int i = 0; i < Count(shown); i++)
            {
                int slot = saving ? i + SaveGames.FirstSlot : i;
                var s = o.Slots[slot];
                bool naming = o.Naming == slot && saving, usable = Usable(shown, i);
                if (naming) selected[(int)shown] = i;
                var r = new Rect(Margin - 28, y, width - 2 * (Margin - 28), step);
                var beside = DrawLine(r, i, usable);
                if (slot != SaveGames.QuickSlot) GUI.Label(new Rect(Margin - 10, y, 52, step), slot.ToString(CultureInfo.InvariantCulture), look.Colour(right, beside));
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
                    GUI.Label(name, slot == SaveGames.QuickSlot ? In("Quick save", "Schnellspeicher") : s.Empty ? In("Empty", "Leer") : GameFont.Unicode(s.Name),
                              look.Colour(entry, s.Empty ? beside : ProgramLook.TextColour));
                    if (s.SavedAt is { } at)
                        GUI.Label(new Rect(width - Margin - 340, y, 330, step), at.ToString(In("d MMM yyyy, HH:mm", "dd.MM.yyyy, HH:mm"), CultureInfo.InvariantCulture), look.Colour(right, beside));
                    if (usable && GUI.Button(r, GUIContent.none, GUIStyle.none)) Pick(shown, i);
                }
                y += step;
                if (slot != SaveGames.QuickSlot) continue;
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
