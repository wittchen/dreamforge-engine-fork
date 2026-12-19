// SPDX-License-Identifier: GPL-3.0-only
// Tells DataPaths (Unity-free) where Unity keeps data-path.txt, and says where settings.json lives.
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
        /// Where the saves of game <paramref name="gameKey"/> are written (SAVE00 to SAVE10): persistentDataPath/Saves/key,
        /// beside the settings; never the game's folder (docs/data-setup.md).
        /// </summary>
        public static string SavesFolder(string gameKey) => Path.Combine(Application.persistentDataPath, "Saves", gameKey);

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
        }
    }
}
