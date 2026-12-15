// SPDX-License-Identifier: GPL-3.0-only
// The most pictures a second Unity draws, set once when the program starts, for the game list and every game.
using DreamForge.Core;
using UnityEngine;

namespace DreamForge.Launcher
{
    [NotOriginal(NotOriginalKind.Addition, "a frame rate limit; the original draws at most 9.1 pictures a second by its own loop")]
    public static class FrameRateLimit
    {
        /// <summary>Pictures a second in the editor and in development builds.</summary>
        public const int Development = 30;

        /// <summary>Pictures a second in a release build (no Development Build).</summary>
        public const int Release = 60;

#if UNITY_EDITOR
        static int editorVSyncCount;
#endif

        /// <summary>
        /// Before the first scene: vSync off, so Unity keeps to <see cref="Application.targetFrameRate"/> (with vSync on
        /// the player ignores it), then 30 or 60 pictures a second. Without a limit the editor drew 650 to 700 a second.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
#if UNITY_EDITOR
            // QualitySettings belong to the project in the editor; Play hands the quality level's vSync back when it ends.
            editorVSyncCount = QualitySettings.vSyncCount;
            Application.quitting -= RestoreEditorVSync;   // statics and handlers survive Play when the domain reload is skipped
            Application.quitting += RestoreEditorVSync;
#endif
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Debug.isDebugBuild ? Development : Release;
        }

#if UNITY_EDITOR
        static void RestoreEditorVSync() => QualitySettings.vSyncCount = editorVSyncCount;
#endif
    }
}
