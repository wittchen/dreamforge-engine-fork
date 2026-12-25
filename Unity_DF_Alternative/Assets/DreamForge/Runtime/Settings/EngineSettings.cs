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

    /// <summary>The presentation's section of settings.json.</summary>
    public sealed class PresentationSettings
    {
        /// <summary>Degrees per pixel of mouse movement (the engine's value before the settings file).</summary>
        public const double DefaultLookSensitivity = 0.12;

        /// <summary>What a game starts with; M switches it for the running game only.</summary>
        public MouseLook MouseLook = MouseLook.Original;
        /// <summary>Degrees the view turns or tilts per pixel of mouse movement in <see cref="Settings.MouseLook.Look"/>.</summary>
        public double LookSensitivity = DefaultLookSensitivity;
        /// <summary>How a game starts, as the original or modern; O switches it for the running game only.</summary>
        public PlayStyle Style = PlayStyle.Modern;
        /// <summary>With the simulation the camera glides between two scenes (World.SceneInBetween); off as in the original.</summary>
        [NotOriginal(NotOriginalKind.Addition, "in-between frames: the original shows the party's place only at its scenes")]
        public bool InBetweenFrames;
    }

    /// <summary>
    /// The settings file: <c>{ "presentation": { "mouseLook": "Look", "lookSensitivity": 0.12, "inBetweenFrames": false, "style": "Modern" },
    /// "language": "de", "newsShown": "0.6.0" }</c>. A missing or
    /// broken file, a missing value or one the engine doesn't know means the default, which is the original's
    /// behaviour (of the style the fork's). Saving keeps everything else in the file (sections and values of later versions); a file that couldn't
    /// be read is never written over (<see cref="Problem"/>).
    /// </summary>
    public sealed class EngineSettings
    {
        /// <summary>The file's name; Unity keeps it in persistentDataPath, next to data-path.txt.</summary>
        public const string FileName = "settings.json";

        const string PresentationKey = "presentation", MouseLookKey = "mouseLook", SensitivityKey = "lookSensitivity",
                     InBetweenKey = "inBetweenFrames", StyleKey = "style", LanguageKey = "language", OldLanguagesKey = "languages", NewsKey = "newsShown";

        public readonly PresentationSettings Presentation = new PresentationSettings();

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
            if (!(settings.file[PresentationKey] is JObject section)) return settings;

            var look = section[MouseLookKey];
            if (look != null)
            {
                if (TryName(look, out MouseLook value)) settings.Presentation.MouseLook = value;
                else log?.Invoke($"{FileName}: {PresentationKey}.{MouseLookKey} '{look}' is unknown, {MouseLook.Original} instead");
            }
            var sensitivity = section[SensitivityKey];
            if (sensitivity != null)
            {
                bool number = sensitivity.Type == JTokenType.Float || sensitivity.Type == JTokenType.Integer;
                double d = number ? (double)sensitivity : double.NaN;
                if (d > 0 && !double.IsInfinity(d)) settings.Presentation.LookSensitivity = d;
                else log?.Invoke($"{FileName}: {PresentationKey}.{SensitivityKey} '{sensitivity}' is no positive number, " +
                                 $"{PresentationSettings.DefaultLookSensitivity} instead");
            }
            var inBetween = section[InBetweenKey];
            if (inBetween != null)
            {
                if (inBetween.Type == JTokenType.Boolean) settings.Presentation.InBetweenFrames = (bool)inBetween;
                else log?.Invoke($"{FileName}: {PresentationKey}.{InBetweenKey} '{inBetween}' is no true or false, false instead");
            }
            var style = section[StyleKey];
            if (style != null)
            {
                if (TryName(style, out PlayStyle value)) settings.Presentation.Style = value;
                else log?.Invoke($"{FileName}: {PresentationKey}.{StyleKey} '{style}' is unknown, {PlayStyle.Modern} instead");
            }
            return settings;
        }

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
            if (!(file[PresentationKey] is JObject section))
            {
                section = new JObject();
                file[PresentationKey] = section;
            }
            section[MouseLookKey] = Presentation.MouseLook.ToString();
            section[SensitivityKey] = Presentation.LookSensitivity;
            section[InBetweenKey] = Presentation.InBetweenFrames;
            section[StyleKey] = Presentation.Style.ToString();
            file[LanguageKey] = Language;
            if (NewsShown != null) file[NewsKey] = NewsShown;
            else file.Remove(NewsKey);      // a save that failed may have set it
            Simulation.DataPaths.WriteWhole(path, file.ToString(Formatting.Indented) + "\n");
        }
    }
}
