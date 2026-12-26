// SPDX-License-Identifier: GPL-3.0-only
// The most pictures a second Unity draws, for the game list and every game: set when the program starts, then by the menu.
using DreamForge.Core;
using DreamForge.Data;
using DreamForge.Settings;
using UnityEngine;

namespace DreamForge.Launcher
{
    [NotOriginal(NotOriginalKind.Addition, "a frame rate limit; the original draws at most 9.1 pictures a second by its own loop")]
    public static class FrameRateLimit
    {
#if UNITY_EDITOR
        static int editorVSyncCount;
#endif

        /// <summary>
        /// Before the first scene: a release build takes settings.json's rate; the editor and development builds start with
        /// 30 whatever it says, which spares the computer they are made on. Without a limit the editor drew 650 to 700 a second.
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
            Use(Debug.isDebugBuild ? FrameRate.Thirty : EngineSettings.Load(UnityDataPaths.SettingsFile, line => Debug.Log("[RATE] " + line)).Presentation.FrameRate);
        }

        // With vSync on Unity takes the display's rate and ignores targetFrameRate; without it, it keeps to targetFrameRate.
        // The display's rate is set there too, for where vSync has no effect (the editor's game view).
        public static void Use(FrameRate rate)
        {
            QualitySettings.vSyncCount = rate == FrameRate.Display ? 1 : 0;
            Application.targetFrameRate = rate == FrameRate.Thirty ? 30 : rate == FrameRate.Sixty ? 60
                                        : Mathf.Max(60, Mathf.CeilToInt((float)Screen.currentResolution.refreshRateRatio.value));
        }

#if UNITY_EDITOR
        static void RestoreEditorVSync() => QualitySettings.vSyncCount = editorVSyncCount;
#endif
    }
}
