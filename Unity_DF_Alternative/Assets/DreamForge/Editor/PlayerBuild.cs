// SPDX-License-Identifier: GPL-3.0-only
// Player builds from the menu (DreamForge > Build) or the command line (docs/data-setup.md, "Player builds"), from the
// repository root:
//   <Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.Linux64 -logFile -
//   <Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.MacOS -logFile -
// Optional: -buildOutput <path> (default Unity_DF_Alternative/Builds/<platform>/..., ignored by git).
// A macOS build gets its app icon from the game data on this machine (MacAppIcon, GameProfile.AppIcon); without them it
// builds without one.
// Every build carries NOTICE and LICENSES (BuildLicences): next to the executable, in a macOS app in Contents/Resources.
// Builds with the Steam module are for your own use only for now (NOTICE).
using System;
using System.Diagnostics;
using System.IO;
using DreamForge.Games;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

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
            bool built = summary.result == BuildResult.Succeeded;
            if (built)
            {
                string licences = Licences(output, target, out bool licencesOk);
                if (licencesOk) Debug.Log(licences);
                else Debug.LogError(licences);
                built = licencesOk;
            }
            if (built && target == BuildTarget.StandaloneOSX)
            {
                string icon = MacAppIcon(output, out bool iconOk);
                if (iconOk) Debug.Log(icon);
                else Debug.LogWarning(icon);
            }
            Finish(built, $"[Build] {target}: {summary.result}, {summary.totalErrors} errors, {summary.totalSize} bytes, {output}");
        }

        /// <summary>
        /// Puts NOTICE and LICENSES from the repository root into the build at <paramref name="output"/>
        /// (<see cref="BuildLicences"/>); a macOS app that Unity had signed is signed anew ad hoc, as adding files breaks the
        /// seal. Returns the line for the build log; <paramref name="ok"/> is false when a step failed, and the build
        /// then counts as failed: it must not go out without the notices.
        /// </summary>
        internal static string Licences(string output, BuildTarget target, out bool ok)
        {
            ok = false;
            try
            {
                string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
                string destination = BuildLicences.Destination(output);
                var copied = BuildLicences.Copy(root, destination);
                string seal = "";
                if (target == BuildTarget.StandaloneOSX && Directory.Exists(Path.Combine(output, "Contents", "_CodeSignature")))
                {
                    string said = Tool("/usr/bin/codesign", out int exit, "--force", "--sign", "-", output);
                    if (exit != 0) return $"[Build] licence notices copied, but signing the app anew failed (exit {exit}): {said.Trim()}";
                    seal = ", signed anew ad hoc";
                }
                ok = true;
                return $"[Build] licence notices: {string.Join(", ", copied)} in {destination}{seal}";
            }
            catch (Exception e)
            {
                return $"[Build] licence notices not copied: {e.GetType().Name}: {e.Message}";
            }
        }

        /// <summary>
        /// Gives the built macOS app <paramref name="app"/> its icon, made by the first game of the list that brings one
        /// (<see cref="GameProfile.AppIcon"/>) from the game data on this machine, so no picture of the game is kept in the repository or the project settings: an ICNS file in
        /// Contents/Resources under the name the app's Info.plist gives as CFBundleIconFile (the entry is added when the
        /// build wrote none); then the bundle is signed anew ad hoc if Unity had signed it, as adding a file breaks the
        /// seal. Without game data the app stays without an icon. Returns the line for the build log; <paramref name="ok"/>
        /// is false when there is no icon or a step failed.
        /// </summary>
        internal static string MacAppIcon(string app, out bool ok)
        {
            ok = false;
            GameProfile.IconMaker make = null;
            foreach (var game in GameProfile.All)
                if (game.AppIcon != null) { make = game.AppIcon; break; }
            string error = "no game brings an app icon";
            byte[] icns = make?.Invoke(out error);
            if (icns == null) return $"[Build] no app icon, the app keeps the default one: {error}";
            try
            {
                string plist = Path.Combine(app, "Contents", "Info.plist");
                if (!File.Exists(plist)) return $"[Build] no app icon: {plist} not found";
                string name = Tool("/usr/bin/plutil", out int exit, "-extract", "CFBundleIconFile", "raw", "-o", "-", plist).Trim();
                if (exit != 0 || name.Length == 0)
                {
                    name = "AppIcon.icns";
                    Tool("/usr/bin/plutil", out exit, "-replace", "CFBundleIconFile", "-string", name, plist);
                    if (exit != 0) return $"[Build] no app icon: plutil could not add CFBundleIconFile to {plist} (exit {exit})";
                }
                // The value may leave out the extension (Apple's Info.plist reference).
                string file = Path.GetExtension(name).Length == 0 ? name + ".icns" : name;
                File.WriteAllBytes(Path.Combine(app, "Contents", "Resources", file), icns);

                string seal = "";
                if (Directory.Exists(Path.Combine(app, "Contents", "_CodeSignature")))
                {
                    string said = Tool("/usr/bin/codesign", out exit, "--force", "--sign", "-", app);
                    if (exit != 0) return $"[Build] app icon {file} written, but signing the app anew failed (exit {exit}): {said.Trim()}";
                    seal = ", signed anew ad hoc";
                }
                Directory.SetLastWriteTime(app, DateTime.Now);   // lets Finder and the Dock notice the new icon
                ok = true;
                return $"[Build] app icon: Contents/Resources/{file} ({icns.Length} bytes) from the game's title picture{seal}";
            }
            catch (Exception e)
            {
                return $"[Build] no app icon: {e.GetType().Name}: {e.Message}";
            }
        }

        /// <summary>Runs a macOS tool and returns what it wrote (output and errors).</summary>
        static string Tool(string program, out int exit, params string[] args)
        {
            // Each argument in double quotes: paths may hold spaces. (Unity's Mono has no ProcessStartInfo.ArgumentList.)
            var start = new ProcessStartInfo(program, string.Join(" ", Array.ConvertAll(args, a => "\"" + a.Replace("\"", "\\\"") + "\"")))
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            };
            using (var p = Process.Start(start))
            {
                var errors = p.StandardError.ReadToEndAsync();
                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                exit = p.ExitCode;
                return output + errors.Result;
            }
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
