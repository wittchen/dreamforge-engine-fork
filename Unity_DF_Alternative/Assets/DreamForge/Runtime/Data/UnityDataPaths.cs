// SPDX-License-Identifier: GPL-3.0-only
// Tells DataPaths (Unity-free) where Unity keeps data-path.txt and in which language the program speaks and each game is played, and says where settings.json lives.
using System.IO;
using DreamForge.Settings;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.Data
{
    static class UnityDataPaths
    {
        /// <summary>The settings file: always in persistentDataPath, where a player also looks for data-path.txt first.</summary>
        public static string SettingsFile => Path.Combine(Application.persistentDataPath, EngineSettings.FileName);

        /// <summary>
        /// The player's own folder for game <paramref name="gameKey"/>: persistentDataPath/key, beside the settings, holding
        /// what the original wrote into its game folder (the saves, the options file and the automaps); never the
        /// game's folder itself (docs/data-setup.md).
        /// </summary>
        public static string GameFolder(string gameKey) => Path.Combine(Application.persistentDataPath, gameKey);

        /// <summary>Where the saves of game <paramref name="gameKey"/> are written (SAVE00 to SAVE10): straight in its <see cref="GameFolder"/>, as in the original's game folder.</summary>
        public static string SavesFolder(string gameKey) => GameFolder(gameKey);

        /// <summary>
        /// Where the first-time setup unpacks the CD images' parts, one folder per game (docs/first-time-setup.md): beside the
        /// players' own folders of the games, not in them, since the engine reads this folder as game data.
        /// </summary>
        public static string SetupCdFolders => Path.Combine(Application.persistentDataPath, "cd");

        /// <summary>The data-path.txt the first-time setup writes: the one a player build reads first.</summary>
        public static string SetupDataPathFile => Path.Combine(Application.persistentDataPath, DataPaths.FileName);

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            DataPaths.HostCandidates = new[]
            {
                Path.Combine(Application.persistentDataPath, DataPaths.FileName),
#if UNITY_EDITOR
                // Top of the repository (development only): Assets/../../data-path.txt
                Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", DataPaths.FileName)),
#endif
            };
            var settings = EngineSettings.Load(SettingsFile, line => Debug.Log("[Data] " + line));
            ProgramText.Use(settings);
            DataPaths.Languages = settings.GameLanguages();
        }
    }
}
