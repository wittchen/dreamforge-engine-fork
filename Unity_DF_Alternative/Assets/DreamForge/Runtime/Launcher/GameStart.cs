// SPDX-License-Identifier: GPL-3.0-only
// Which game this start of the program plays (issue #2): chosen in the game list or with "-game", then the game's scene;
// and the way back from a game to the list (issue #32).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using DreamForge.Audio;
using DreamForge.Core;
using DreamForge.World;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace DreamForge.Launcher
{
    [NotOriginal(NotOriginalKind.Addition, "one engine program with a game list; the original starts each game with its own program")]
    public static class GameStart
    {
        /// <summary>
        /// The scene that plays a game: the one after the game list in the build (Editor/PlayerBuild.cs and
        /// ProjectSettings/EditorBuildSettings.asset). By index, so no scene named after a game appears in code.
        /// </summary>
        public const int GameSceneIndex = 1;

        /// <summary>The game list's scene, the first in the build.</summary>
        public const int ListSceneIndex = 0;

        /// <summary>
        /// The game chosen in this start of the program; null when none was chosen (Play directly in a game scene in
        /// the editor), and then the scene's game plays. One start of the program plays one game: Steam reads the app id
        /// once per process (docs/data-setup.md, "Steam presence"), so <see cref="Leave"/> starts the program anew.
        /// </summary>
        public static string Key { get; private set; }

        /// <summary>True when the game was chosen in the list: leaving it then goes back there. Not with "-game" or Play directly in a game scene.</summary>
        static bool fromList;

        /// <summary>The environment this process was started with, before the Steam presence writes into it (ProgramRestart.Command).</summary>
        static Dictionary<string, string> environment;

        // Statics survive Play in the editor when "Enter Play Mode" skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Key = null;
            fromList = false;
            environment = new Dictionary<string, string>();
            foreach (DictionaryEntry variable in Environment.GetEnvironmentVariables()) environment[(string)variable.Key] = (string)variable.Value;
        }

        /// <summary>Plays the game with data-path.txt key <paramref name="key"/>: loads the game scene, which takes it as its game.</summary>
        public static void Begin(string key)
        {
            Key = key;
            Debug.Log($"[Launcher] starting '{key}'");
            SceneManager.LoadScene(GameSceneIndex);
        }

        /// <summary>Play in the game list: <see cref="Begin"/>, and leaving the game goes back to the list.</summary>
        public static void BeginFromList(string key)
        {
            fromList = true;
            Begin(key);
        }

        /// <summary>
        /// The player quits the game. Chosen in the list: the program starts anew, with the list, and this process ends, so
        /// Steam, the sound and the game's statics start fresh. In the editor, or when the new process can't be started, the
        /// list's scene loads in this one (Steam then goes on showing the first game). Otherwise the program ends with exit
        /// code <paramref name="code"/>; in the editor, Play stops.
        /// </summary>
        public static void Leave(int code)
        {
            if (fromList && (Application.isEditor || !StartAnew()))
            {
                Debug.Log("[Launcher] back to the game list");
                fromList = false;
                Key = null;
                SoundOutput.End();
                SimulationHost.ForgetProgram();
                SceneManager.LoadScene(ListSceneIndex);
                return;
            }
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(code);
#endif
        }

        /// <summary>How long the way back to the list waits for macOS's "open" at most.</summary>
        const int OpenMilliseconds = 3000;

        static bool StartAnew()
        {
            if (Application.platform == RuntimePlatform.WindowsPlayer)
                try { ProgramRestart.KeepLog(Application.consoleLogPath, Debug.Log); }
                catch (Exception e) { Debug.LogWarning($"[Launcher] the log is not kept for the new start: {e.GetType().Name}: {e.Message}"); }
            try
            {
                bool mac = Application.platform == RuntimePlatform.OSXPlayer;
                using (var started = Process.Start(ProgramRestart.Command(mac, Application.dataPath, Environment.GetCommandLineArgs(), environment)))
                {
                    // macOS: "open" starts the program and ends at once, with an error when the system refuses; one that takes longer counts as started
                    if (mac && started.WaitForExit(OpenMilliseconds) && started.ExitCode != 0)
                    {
                        Debug.LogWarning($"[Launcher] the program can't start anew: open ended with {started.ExitCode}");
                        return false;
                    }
                }
                Debug.Log("[Launcher] back to the game list: the program starts anew");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Launcher] the program can't start anew: {e.GetType().Name}: {e.Message}");
                return false;
            }
        }
    }
}
