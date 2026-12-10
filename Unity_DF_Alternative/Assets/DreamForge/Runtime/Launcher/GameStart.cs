// SPDX-License-Identifier: GPL-3.0-only
// Which game this start of the program plays (issue #2): chosen in the game list or with "-game", then the game's scene.
using DreamForge.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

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

        /// <summary>
        /// The game chosen in this start of the program; null when none was chosen (Play directly in a game scene in
        /// the editor), and then the scene's game plays. One start of the program plays one game: Steam reads the app id
        /// once per process (docs/data-setup.md, "Steam presence").
        /// </summary>
        public static string Key { get; private set; }

        // Statics survive Play in the editor when "Enter Play Mode" skips the domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Key = null;

        /// <summary>Plays the game with data-path.txt key <paramref name="key"/>: loads the game scene, which takes it as its game.</summary>
        public static void Begin(string key)
        {
            Key = key;
            Debug.Log($"[Launcher] starting '{key}'");
            SceneManager.LoadScene(GameSceneIndex);
        }
    }
}
