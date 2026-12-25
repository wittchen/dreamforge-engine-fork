// SPDX-License-Identifier: GPL-3.0-only
// The program's language, English or German, and its texts in it: the game list, the setup, the menu and the messages in
// play. The original's own texts come from the edition that is played (DataPaths.EditionKey). Each text stands in both
// languages where it is used, so that both are read and changed together; there is no table of keys to keep in step.
// Without Unity, so dotnet/DreamForge.Tests can run it.
using System;
using DreamForge.Core;

namespace DreamForge.Settings
{
    [NotOriginal(NotOriginalKind.Addition, "the program's own texts in two languages; the original's are in the language of its edition")]
    public static class ProgramText
    {
        /// <summary>The languages as settings.json names them ("language"); German also names a game's edition (GameEdition.Language).</summary>
        public const string EnglishCode = "en", GermanCode = "de";

        /// <summary>The program speaks German now, else English.</summary>
        public static bool German { get; private set; }

        /// <summary>The text in the program's language. Asked for at each drawing, so a change of the language shows at once. Not for the log, which is English.</summary>
        public static string In(string english, string german) => German ? german : english;

        /// <summary>The message in the program's language; null stays null.</summary>
        public static string In(BothLanguages text) => German ? text?.German : text?.English;

        /// <summary>Speaks the language of <paramref name="settings"/>, as read when the program or a scene starts.</summary>
        public static void Use(EngineSettings settings) => German = settings.Language == GermanCode;

        /// <summary>
        /// The player chooses the language, in the game list or in play: writes it with <paramref name="settings"/> to
        /// <paramref name="path"/> (UnityDataPaths.SettingsFile). The program's texts change at once, the edition a game is
        /// played in with the next start. Throws as <see cref="EngineSettings.Save"/> does, and then nothing has changed.
        /// </summary>
        /// <param name="language"><see cref="EnglishCode"/> or <see cref="GermanCode"/>.</param>
        public static void Choose(EngineSettings settings, string language, string path)
        {
            string before = settings.Language;
            settings.Language = language;
            try { settings.Save(path); }
            catch (Exception)
            {
                settings.Language = before;
                throw;
            }
            Use(settings);
        }
    }
}
