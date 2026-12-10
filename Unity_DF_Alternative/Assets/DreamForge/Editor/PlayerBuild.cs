// SPDX-License-Identifier: GPL-3.0-only
// Player builds from the menu (DreamForge > Build) or the command line (docs/data-setup.md, "Player builds"), from the
// repository root:
//   <Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.Linux64 -logFile -
//   <Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.MacOS -logFile -
// Optional: -buildOutput <path> (default Unity_DF_Alternative/Builds/<platform>/..., ignored by git).
// Builds with the Steam module are for your own use only for now (NOTICE).
using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DreamForge.Build
{
    public static class PlayerBuild
    {
        /// <summary>
        /// The scenes in a player build: the enabled ones of the editor's scene list (ProjectSettings/EditorBuildSettings.asset),
        /// so there is one list. The game list starts, the game scene follows it (Launcher.GameStart.GameSceneIndex).
        /// "-game" on the player's command line skips the list.
        /// </summary>
        static string[] Scenes() => Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path);

        /// <summary>Command-line option for the output path (relative paths start at the Unity project folder).</summary>
        const string OutputOption = "-buildOutput";

        [MenuItem("DreamForge/Build/Linux 64-bit player (Mono)")]
        public static void Linux64() => Build(BuildTarget.StandaloneLinux64, "Builds/Linux64/DreamForge.x86_64");

        [MenuItem("DreamForge/Build/macOS player (Mono)")]
        public static void MacOS() => Build(BuildTarget.StandaloneOSX, "Builds/macOS/DreamForge.app");

        static void Build(BuildTarget target, string defaultOutput)
        {
            string output = OptionValue(OutputOption) ?? defaultOutput;
            string problem = null;
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                problem = $"{target} is not installed in this Unity editor (Unity Hub > Installs > Add modules)";
            else if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) != ScriptingImplementation.Mono2x)
                problem = "the Standalone scripting backend is not Mono (Project Settings > Player > Other Settings)";
            if (problem != null)
            {
                Finish(false, $"[Build] {target}: {problem}");
                return;
            }

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes(),
                locationPathName = output,
                target = target,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            });
            var summary = report.summary;
            Finish(summary.result == BuildResult.Succeeded,
                   $"[Build] {target}: {summary.result}, {summary.totalErrors} errors, {summary.totalSize} bytes, {output}");
        }

        /// <summary>Logs the outcome; in batch mode also ends Unity with exit code 0 or 1.</summary>
        static void Finish(bool ok, string message)
        {
            if (ok) Debug.Log(message);
            else Debug.LogError(message);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }

        static string OptionValue(string option)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], option, StringComparison.OrdinalIgnoreCase))
                    return args[i + 1];
            return null;
        }
    }
}
