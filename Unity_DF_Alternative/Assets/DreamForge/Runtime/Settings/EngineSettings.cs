// SPDX-License-Identifier: GPL-3.0-only
// settings.json, the engine's settings file (docs/architecture.md, "Settings and data"), without Unity, so
// dotnet/DreamForge.Tests can run it. The game list writes it; a game reads it when its scene starts.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;
using DreamForge.Games;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DreamForge.Settings
{
    /// <summary>Mouse look, a switch of the presentation (docs/architecture.md, "Switches").</summary>
    public enum MouseLook
    {
        /// <summary>As the original: the game's cursor is free; turning is done with keys, the movement panel and the view's zones.</summary>
        Original,
        /// <summary>
        /// The pointer stays free; while the right button is held over the 3D view, the mouse turns the party and shifts
        /// the picture up and down.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "mouse look: the original turns only with keys, the movement panel and the view's zones")]
        Look,
    }

    /// <summary>How many pictures a second are drawn at most (Launcher.FrameRateLimit).</summary>
    public enum FrameRate
    {
        Thirty,
        Sixty,
        /// <summary>As many as the display shows.</summary>
        Display,
    }

    /// <summary>The presentation's section of settings.json, for all three games.</summary>
    public sealed class PresentationSettings
    {
        /// <summary>Degrees per pixel of mouse movement (the engine's value before the settings file).</summary>
        public const double DefaultLookSensitivity = 0.12;
        /// <summary>The bounds of <see cref="LookPercent"/> and <see cref="DisplaySize"/>.</summary>
        public const int LookPercentMin = 25, LookPercentMax = 300, DisplaySizeMin = 75, DisplaySizeMax = 120;

        /// <summary>What a game starts with; M switches it for the running game only.</summary>
        public MouseLook MouseLook = MouseLook.Original;
        /// <summary>Degrees the view turns or tilts per pixel of mouse movement in <see cref="Settings.MouseLook.Look"/>.</summary>
        public double LookSensitivity = DefaultLookSensitivity;
        /// <summary><see cref="LookSensitivity"/> in percent of the default, as the menu shows it.</summary>
        public int LookPercent
        {
            get => (int)Math.Round(LookSensitivity / DefaultLookSensitivity * 100);
            set => LookSensitivity = Math.Round(DefaultLookSensitivity * value / 100, 4);
        }
        /// <summary>How a game starts, as the original or modern; O switches it for the running game only.</summary>
        public PlayStyle Style = PlayStyle.Modern;
        /// <summary>With the simulation the camera glides between two scenes (World.SceneInBetween); off as in the original.</summary>
        [NotOriginal(NotOriginalKind.Addition, "in-between frames: the original shows the party's place only at its scenes")]
        public bool InBetweenFrames;
        /// <summary>HD pictures show where there are any; off, the original's.</summary>
        public bool HdPictures = true;
        public FrameRate FrameRate = FrameRate.Sixty;
        /// <summary>The size of the menu and of the party strip without the frame, in percent.</summary>
        public int DisplaySize = 100;
    }

    /// <summary>
    /// The section "play" of settings.json: what goes into the rules (Simulation.GameState.UseRules), for all three games. In
    /// <see cref="PlayStyle.Original"/> none of it holds.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: settings of the rules in the engine's menu")]
    public sealed class PlaySettings
    {
        public const int WalkingPaceMin = 50, WalkingPaceMax = 150;

        /// <summary>In percent of the engine's walking pace.</summary>
        public int WalkingPace = 100;
        public EnemyPace Enemies = EnemyPace.Normal;
        /// <summary>The game pauses when an enemy comes into view.</summary>
        public bool PauseOnSight;
        /// <summary>The game saves by itself.</summary>
        public bool Autosave = true;
    }

    /// <summary>
    /// The settings file: <c>{ "presentation": { "mouseLook": "Look", "lookSensitivity": 0.12, "inBetweenFrames": false, "style": "Modern",
    /// "hdPictures": true, "frameRate": "Sixty", "displaySize": 100 }, "play": { "walkingPace": 100, "enemies": "Normal", "pauseOnSight": false,
    /// "autosave": true }, "keys": { "pause": ["T"] }, "language": "de", "newsShown": "0.6.0" }</c>, in "keys" only what differs
    /// from the defaults (<see cref="KeyBindings"/>). A missing or
    /// broken file, a missing value or one the engine doesn't know means the default, which is the original's
    /// behaviour (of the style the fork's, of autosave on). Saving keeps everything else in the file (sections and values of later versions); a file that couldn't
    /// be read is never written over (<see cref="Problem"/>).
    /// </summary>
    public sealed class EngineSettings
    {
        /// <summary>The file's name; Unity keeps it in persistentDataPath, next to data-path.txt.</summary>
        public const string FileName = "settings.json";

        const string PresentationKey = "presentation", MouseLookKey = "mouseLook", SensitivityKey = "lookSensitivity",
                     InBetweenKey = "inBetweenFrames", StyleKey = "style",
                     HdPicturesKey = "hdPictures", FrameRateKey = "frameRate", DisplaySizeKey = "displaySize",
                     PlayKey = "play", WalkingPaceKey = "walkingPace", EnemiesKey = "enemies", PauseOnSightKey = "pauseOnSight", AutosaveKey = "autosave",
                     KeysKey = "keys", LanguageKey = "language", OldLanguagesKey = "languages", NewsKey = "newsShown";

        public readonly PresentationSettings Presentation = new PresentationSettings();
        public readonly PlaySettings Play = new PlaySettings();
        public readonly KeyBindings Keys = new KeyBindings();

        /// <summary>
        /// The language of the program and of every game that has an edition in it: <see cref="ProgramText.EnglishCode"/> or
        /// <see cref="ProgramText.GermanCode"/>. A file of 0.6.0 or before has none, but the language each game was played in
        /// ("languages"): then that of the game with another edition counts, else English.
        /// </summary>
        public string Language = ProgramText.EnglishCode;

        /// <summary>The games to play in another language than English, for <see cref="DreamForge.Simulation.DataPaths.Languages"/>: those with an edition in <see cref="Language"/>. One that isn't set up is passed over there.</summary>
        public Dictionary<string, string> GameLanguages()
        {
            var games = new Dictionary<string, string>();
            foreach (var game in GameProfile.All)
                if (game.Edition?.Language == Language) games[game.Key] = Language;
            return games;
        }

        /// <summary>The key in data-path.txt of the edition of <paramref name="game"/> in <see cref="Language"/>; the game's own when it has none in it.</summary>
        public string EditionWanted(GameProfile game) => game.Edition?.Language == Language ? game.Edition.Key(game.Key) : game.Key;

        /// <summary>The version whose news the game list has shown by itself, or that was installed first; null: none yet, as before 0.6.0.</summary>
        public string NewsShown { get; private set; }

        /// <summary>
        /// Whether the game list opens the news of <paramref name="version"/> by itself: once after an update, never after
        /// the first installation (nothing shown yet and not <paramref name="usedBefore"/>). Notes the version in the file at
        /// <paramref name="path"/>; throws as <see cref="Save"/> does, and then the version counts as not shown.
        /// </summary>
        public bool NewsDue(string version, bool usedBefore, string path)
        {
            if (NewsShown == version) return false;
            string before = NewsShown;
            NewsShown = version;
            try { Save(path); }
            catch (Exception)
            {
                NewsShown = before;     // or the next switch saved would note news nobody has seen
                throw;
            }
            return before != null || usedBefore;
        }

        /// <summary>The file as read, so that saving keeps what this engine doesn't know.</summary>
        JObject file = new JObject();

        /// <summary>
        /// Why the file couldn't be read (broken JSON, no object, no access), or null. Then the defaults hold and
        /// <see cref="Save"/> refuses: writing would lose what the player wrote into it.
        /// </summary>
        public BothLanguages Problem { get; private set; }

        /// <summary>Reads <paramref name="path"/>; every value that can't be used is reported to <paramref name="log"/> and left at its default.</summary>
        public static EngineSettings Load(string path, Action<string> log)
        {
            var settings = new EngineSettings();
            if (!File.Exists(path))
            {
                log?.Invoke($"no {FileName} at {path}: defaults");
                return settings;
            }
            try
            {
                settings.file = JObject.Parse(File.ReadAllText(path));
            }
            catch (Exception e)   // anything: the list and the game start with the defaults rather than not at all
            {
                log?.Invoke($"{path} can't be read, defaults: {e.GetType().Name}: {e.Message}");
                return new EngineSettings {
                    Problem = new BothLanguages($"{FileName} can't be read ({e.Message}); fix or remove it and start again",
                                                $"{FileName} lässt sich nicht lesen ({e.Message}); berichtige oder entferne sie und starte neu") };
            }
            var language = settings.file[LanguageKey];
            if (language != null)
            {
                string code = language.Type == JTokenType.String ? ((string)language).ToLowerInvariant() : null;
                if (code == ProgramText.EnglishCode || code == ProgramText.GermanCode) settings.Language = code;
                else log?.Invoke($"{FileName}: {LanguageKey} '{language}' is unknown, {ProgramText.EnglishCode} instead");
            }
            else if (settings.file[OldLanguagesKey] is JObject old)
                foreach (var game in GameProfile.All)
                    if (game.Edition != null && old[game.Key]?.Type == JTokenType.String && (string)old[game.Key] == game.Edition.Language)
                        settings.Language = game.Edition.Language;
            if (settings.file[NewsKey]?.Type == JTokenType.String) settings.NewsShown = (string)settings.file[NewsKey];

            var p = settings.Presentation;
            var section = settings.file[PresentationKey] as JObject;
            Name(section?[MouseLookKey], ref p.MouseLook, log);
            var sensitivity = section?[SensitivityKey];
            if (sensitivity != null)
            {
                double percent = Math.Round(Number(sensitivity) / PresentationSettings.DefaultLookSensitivity * 100);
                if (percent >= PresentationSettings.LookPercentMin && percent <= PresentationSettings.LookPercentMax) p.LookSensitivity = (double)sensitivity;
                else Unusable(sensitivity, $"no number from {PresentationSettings.LookPercentMin} to {PresentationSettings.LookPercentMax} % of {PresentationSettings.DefaultLookSensitivity}", p.LookSensitivity, log);
            }
            Flag(section?[InBetweenKey], ref p.InBetweenFrames, log);
            Name(section?[StyleKey], ref p.Style, log);
            Flag(section?[HdPicturesKey], ref p.HdPictures, log);
            Name(section?[FrameRateKey], ref p.FrameRate, log);
            Percent(section?[DisplaySizeKey], PresentationSettings.DisplaySizeMin, PresentationSettings.DisplaySizeMax, ref p.DisplaySize, log);

            var play = settings.Play;
            section = settings.file[PlayKey] as JObject;
            Percent(section?[WalkingPaceKey], PlaySettings.WalkingPaceMin, PlaySettings.WalkingPaceMax, ref play.WalkingPace, log);
            Name(section?[EnemiesKey], ref play.Enemies, log);
            Flag(section?[PauseOnSightKey], ref play.PauseOnSight, log);
            Flag(section?[AutosaveKey], ref play.Autosave, log);
            settings.Keys.Read(settings.file[KeysKey], log);
            return settings;
        }

        // One value of the file each, null when it isn't there: taken over when it can be used, else reported and left at its default.

        static void Flag(JToken token, ref bool value, Action<string> log)
        {
            if (token == null) return;
            if (token.Type == JTokenType.Boolean) value = (bool)token;
            else Unusable(token, "no true or false", value, log);
        }

        static void Percent(JToken token, int min, int max, ref int value, Action<string> log)
        {
            if (token == null) return;
            double d = Number(token);
            if (d >= min && d <= max) value = (int)Math.Round(d);
            else Unusable(token, $"no number from {min} to {max}", value, log);
        }

        static void Name<T>(JToken token, ref T value, Action<string> log) where T : struct, Enum
        {
            if (token == null) return;
            if (TryName(token, out T named)) value = named;
            else Unusable(token, "unknown", value, log);
        }

        static double Number(JToken token) => token.Type == JTokenType.Float || token.Type == JTokenType.Integer ? (double)token : double.NaN;

        static void Unusable(JToken token, string why, object instead, Action<string> log) => log?.Invoke(FormattableString.Invariant($"{FileName}: {token.Path} '{token}' is {why}, {instead} instead"));

        /// <summary>One of the enum's names, in any case; numbers and other names don't count.</summary>
        static bool TryName<T>(JToken token, out T value) where T : struct, Enum
        {
            value = default;
            if (token.Type != JTokenType.String) return false;
            string text = (string)token;
            foreach (string name in Enum.GetNames(typeof(T)))
                if (string.Equals(name, text, StringComparison.OrdinalIgnoreCase))
                {
                    value = (T)Enum.Parse(typeof(T), name);
                    return true;
                }
            return false;
        }

        /// <summary>
        /// Writes the settings to <paramref name="path"/>, with everything else the file held when it was read. Throws,
        /// without writing, when the file couldn't be read (<see cref="Problem"/>); a write that fails throws too and
        /// leaves the old file whole.
        /// </summary>
        public void Save(string path)
        {
            if (Problem != null) throw new InvalidOperationException(Problem + "; it is not written over");
            var section = Section(PresentationKey);
            section[MouseLookKey] = Presentation.MouseLook.ToString();
            section[SensitivityKey] = Presentation.LookSensitivity;
            section[InBetweenKey] = Presentation.InBetweenFrames;
            section[StyleKey] = Presentation.Style.ToString();
            section[HdPicturesKey] = Presentation.HdPictures;
            section[FrameRateKey] = Presentation.FrameRate.ToString();
            section[DisplaySizeKey] = Presentation.DisplaySize;
            section = Section(PlayKey);
            section[WalkingPaceKey] = Play.WalkingPace;
            section[EnemiesKey] = Play.Enemies.ToString();
            section[PauseOnSightKey] = Play.PauseOnSight;
            section[AutosaveKey] = Play.Autosave;
            section = Section(KeysKey);
            Keys.Write(section);
            if (section.Count == 0) file.Remove(KeysKey);
            file[LanguageKey] = Language;
            if (NewsShown != null) file[NewsKey] = NewsShown;
            else file.Remove(NewsKey);      // a save that failed may have set it
            Simulation.DataPaths.WriteWhole(path, file.ToString(Formatting.Indented) + "\n");
        }

        /// <summary>The section of the file as read, a new one when it has none.</summary>
        JObject Section(string key)
        {
            if (!(file[key] is JObject section)) file[key] = section = new JObject();
            return section;
        }
    }
}
