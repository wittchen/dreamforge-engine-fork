// SPDX-License-Identifier: GPL-3.0-only
// Player builds from the menu (DreamForge > Build) or the command line (docs/data-setup.md, "Player builds"), from the
// repository root:
//   <Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.Linux64 -logFile -
//   <Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.MacOS -logFile -
//   <Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.Windows64 -logFile -
// Release builds, the ones to pass on, without anything of Steam (BuildRelease; docs/data-setup.md, section 5):
//   <Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.ReleaseWindows64 -logFile -
//   (likewise ReleaseLinux64 and ReleaseMacOS)
// Optional: -buildVersion <version> builds under that version instead of bundleVersion (BuildVersion).
// Optional: -buildOutput <path> (default Unity_DF_Alternative/Builds/<platform>/... or Builds/Release/<platform>/...,
// ignored by git).
// A macOS build gets its app icon from the game data on this machine (MacAppIcon, GameProfile.AppIcon); without them it
// builds without one.
// Every build carries NOTICE and LICENSES (BuildLicences): next to the executable, in a macOS app in Contents/Resources.
// Every build has Unity's online services and engine diagnostics off and no Unity Cloud binding (BuildServices); it fails
// when one is on or the project is bound.
// Builds with the Steam module are for your own use only for now (NOTICE); the release builds leave Steam out and fail
// when a file of Steam is still in them. They carry no path of the building machine either (NeutralPaths, BurstPathOut;
// tools/velopack/pack.sh refuses one that does).
using System;
using System.Diagnostics;
using System.IO;
using DreamForge.Games;
using UnityEditor;
using UnityEditor.Analytics;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.CrashReporting;
using UnityEditor.EngineDiagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DreamForge.Build
{
    public static class PlayerBuild
    {
        /// <summary>True while a release build runs, for <see cref="SteamAssemblyFilter"/> and the plugins' delegate.</summary>
        static bool releasing;

        /// <summary>
        /// The scenes in a player build: the enabled ones of the editor's scene list (ProjectSettings/EditorBuildSettings.asset),
        /// so there is one list. The game list starts, the game scene follows it (Launcher.GameStart.GameSceneIndex).
        /// "-game" on the player's command line skips the list.
        /// </summary>
        static string[] Scenes() => Array.ConvertAll(Array.FindAll(EditorBuildSettings.scenes, s => s.enabled), s => s.path);

        /// <summary>
        /// The app icon of a release build: drawn for the engine (source tools/release_icon.svg), no picture of a game. The
        /// builds for your own use keep theirs (on macOS the game's title picture, <see cref="MacAppIcon"/>).
        /// </summary>
        const string ReleaseIcon = "Assets/DreamForge/Editor/ReleaseIcon.png";

        /// <summary>Command-line option for the output path (relative paths start at the Unity project folder).</summary>
        const string OutputOption = "-buildOutput";

        [MenuItem("DreamForge/Build/Linux 64-bit player (Mono)")]
        public static void Linux64() => Build(BuildTarget.StandaloneLinux64, "Builds/Linux64/DreamForge.x86_64");

        [MenuItem("DreamForge/Build/macOS player (Mono)")]
        public static void MacOS() => Build(BuildTarget.StandaloneOSX, "Builds/macOS/DreamForge.app");

        /// <summary>
        /// Windows x64 with Mono, the only Windows backend a macOS editor builds. Since Unity 6.7 the player links the
        /// Visual C++ runtime dynamically, and the build carries its DLLs and more beside UnityPlayer.dll (the list:
        /// docs/data-setup.md, section 7): pass on the whole folder.
        /// </summary>
        [MenuItem("DreamForge/Build/Windows 64-bit player (Mono)")]
        public static void Windows64() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows64/DreamForge.exe");

        [MenuItem("DreamForge/Build/Release (to pass on)/Linux 64-bit player (Mono)")]
        public static void ReleaseLinux64() => Build(BuildTarget.StandaloneLinux64, "Builds/Release/Linux64/DreamForge.x86_64", true);

        [MenuItem("DreamForge/Build/Release (to pass on)/macOS player (Mono)")]
        public static void ReleaseMacOS() => Build(BuildTarget.StandaloneOSX, "Builds/Release/macOS/DreamForge.app", true);

        [MenuItem("DreamForge/Build/Release (to pass on)/Windows 64-bit player (Mono)")]
        public static void ReleaseWindows64() => Build(BuildTarget.StandaloneWindows64, "Builds/Release/Windows64/DreamForge.exe", true);

        static void Build(BuildTarget target, string defaultOutput, bool release = false)
        {
            string output = OptionValue(OutputOption) ?? defaultOutput;
            string version = BuildVersion.Choose(OptionValue(BuildVersion.Option), PlayerSettings.bundleVersion, out string versionProblem);
            string problem = null;
            var releaseIcon = release ? AssetDatabase.LoadAssetAtPath<Texture2D>(ReleaseIcon) : null;
            if (version == null)
                problem = versionProblem;
            else if (release && releaseIcon == null)
                problem = $"the release icon {ReleaseIcon} is missing";
            else if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
                problem = $"{target} is not installed in this Unity editor (Unity Hub > Installs > Add modules)";
            else if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone) != ScriptingImplementation.Mono2x)
                problem = "the Standalone scripting backend is not Mono (Project Settings > Player > Other Settings)";
            // The guard below switches to the target's platform profile and checks it; a profile of its own or the server
            // subtarget would build with settings it doesn't look at (since Unity 6.7 engine diagnostics are per profile).
            else if (UnityEditor.Build.Profile.BuildProfile.GetActiveBuildProfile() != null)
                problem = "a build profile of its own is active (File > Build Profiles): make the platform's profile active";
            else if (EditorUserBuildSettings.standaloneBuildSubtarget != StandaloneBuildSubtarget.Player)
                problem = "the build is set to the server subtarget (File > Build Profiles): set it to Player";
            if (problem != null)
            {
                Finish(false, $"[Build] {target}: {problem}");
                return;
            }
            // Since Unity 6.7 engine diagnostics belong to the build profile, and the Windows profile has them on from the start:
            // switch to the target first, so that turning them off and both checks act on the profile that is built.
            if (EditorUserBuildSettings.activeBuildTarget != target && !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, target))
            {
                Finish(false, $"[Build] {target}: Unity could not switch the active build target to it");
                return;
            }
            string services = ServicesOff(out bool servicesOff);
            if (!servicesOff)
            {
                Finish(false, services);
                return;
            }
            Debug.Log(services);

            BuildReport report;
            string bundleVersion = PlayerSettings.bundleVersion;
            Texture2D[] defaultIcons = null;
            string[] compilerArguments = null;
            releasing = release;
            try
            {
                if (release)
                {
                    // Unity's default icon, which every platform uses that has none of its own (none in this project).
                    defaultIcons = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
                    PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { releaseIcon }, IconKind.Any);
                    compilerArguments = PlayerSettings.GetAdditionalCompilerArguments(NamedBuildTarget.Standalone);
                    PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.Standalone, NeutralPaths(compilerArguments));
                }
                PlayerSettings.bundleVersion = version;   // the player's Application.version
                Debug.Log($"[Build] version {version}" + (version != bundleVersion ? $" ({BuildVersion.Option}; bundleVersion stays {bundleVersion})" : ""));
                if (release) LeaveOutSteamPlugins();
                report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = Scenes(),
                    locationPathName = output,
                    target = target,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.None,   // uncompressed (no LZ4): an update only needs the files that changed
                    // The Steam module's assembly definition has the release define as its "not" constraint.
                    extraScriptingDefines = release ? new[] { BuildRelease.Define } : null,
                });
            }
            finally
            {
                releasing = false;
                PlayerSettings.bundleVersion = bundleVersion;
                if (defaultIcons != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, defaultIcons, IconKind.Any);
                if (compilerArguments != null) PlayerSettings.SetAdditionalCompilerArguments(NamedBuildTarget.Standalone, compilerArguments);
                // The build writes ProjectSettings.asset while it holds this build's version, icon and arguments: write it back.
                AssetDatabase.SaveAssets();
            }
            var summary = report.summary;
            bool built = summary.result == BuildResult.Succeeded;
            if (built)
            {
                // The build itself has turned UnityConnectSettings m_Enabled on before (December 2026): look again.
                services = ServicesCheck("after the build", out servicesOff);
                if (servicesOff) Debug.Log(services);
                else Debug.LogError(services);
                built = servicesOff;
            }
            if (built && release)
            {
                string steam = SteamLeftOut(output, out bool steamOut);
                if (steamOut) Debug.Log(steam);
                else Debug.LogError(steam);
                built = steamOut;
            }
            if (built && release && target == BuildTarget.StandaloneOSX)
            {
                string burst = BurstPathOut(output, out bool burstOk);
                if (burstOk) Debug.Log(burst);
                else Debug.LogError(burst);
                built = burstOk;
            }
            if (built)
            {
                string licences = Licences(output, target, out bool licencesOk);
                if (licencesOk) Debug.Log(licences);
                else Debug.LogError(licences);
                built = licencesOk;
            }
            if (built && target == BuildTarget.StandaloneOSX && !release)   // the game's picture stays out of a build passed on
            {
                string icon = MacAppIcon(output, out bool iconOk);
                if (iconOk) Debug.Log(icon);
                else Debug.LogWarning(icon);
            }
            Finish(built, $"[Build] {target}: {summary.result}, {summary.totalErrors} errors, {summary.totalSize} bytes, version {version}, {output}");
        }

        /// <summary>
        /// Keeps Steamworks.NET's native libraries (steam_api, steam_api64, libsteam_api, steam_api.bundle) out of a
        /// release build: the package is read-only, so its plugins can't take a define constraint; the delegate asks
        /// <see cref="releasing"/>, so the builds for your own use keep them.
        /// </summary>
        static void LeaveOutSteamPlugins()
        {
            foreach (var plugin in PluginImporter.GetAllImporters())
                if (plugin.assetPath.StartsWith("Packages/" + BuildRelease.SteamPackage + "/"))
                    plugin.SetIncludeInBuildDelegate(_ => !releasing);
        }

        /// <summary>Keeps the managed assemblies of Steam (<see cref="BuildRelease.IsSteamName"/>) out of a release build.</summary>
        sealed class SteamAssemblyFilter : IFilterBuildAssemblies
        {
            public int callbackOrder => 0;

            public string[] OnFilterAssemblies(BuildOptions options, string[] assemblies) =>
                releasing ? Array.FindAll(assemblies, a => !BuildRelease.IsSteamName(Path.GetFileName(a))) : assemblies;
        }

        /// <summary>
        /// After a release build: deletes the note Steamworks.NET's build step writes into every Windows and Linux build
        /// (Plugins/Steamworks.NET.txt) and Unity's folder of debug information that is not to be shipped
        /// (…_BackUpThisFolder_ButDontShipItWithYourGame), then looks through the whole build for a file of Steam
        /// (<see cref="BuildRelease.SteamFiles"/>). Returns the line for the build log; <paramref name="ok"/> is false when
        /// one is left, and the build then counts as failed.
        /// </summary>
        internal static string SteamLeftOut(string output, out bool ok)
        {
            ok = false;
            try
            {
                string folder = BuildRelease.BuildFolder(output);
                string data = Path.Combine(folder, Path.GetFileNameWithoutExtension(output) + "_Data");
                string note = Path.Combine(data, "Plugins", "Steamworks.NET.txt");
                if (File.Exists(note)) File.Delete(note);
                string debug = Path.Combine(folder, Path.GetFileNameWithoutExtension(output) + "_BackUpThisFolder_ButDontShipItWithYourGame");
                if (Directory.Exists(debug)) Directory.Delete(debug, true);
                var left = BuildRelease.SteamFiles(folder);
                if (left.Count > 0)
                    return $"[Build] release build: files of Steam are still in it, the build fails: {string.Join(", ", left)}";
                ok = true;
                return $"[Build] release build: no file of Steam in {folder}";
            }
            catch (Exception e)
            {
                return $"[Build] release build not checked for files of Steam, the build fails: {e.GetType().Name}: {e.Message}";
            }
        }

        /// <summary>
        /// The compiler arguments of a release build: <paramref name="arguments"/> and "-pathmap", which writes the project
        /// folder as "." into the assemblies (each names its debug file with its path). Unity gives the packages' assemblies
        /// the same argument itself, but not the project's own.
        /// </summary>
        internal static string[] NeutralPaths(string[] arguments)
        {
            var all = new System.Collections.Generic.List<string>(arguments);
            all.Add($"-pathmap:\"{Path.GetDirectoryName(Application.dataPath)}\"=.");
            return all.ToArray();
        }

        /// <summary>
        /// Takes the building machine's path out of the Burst library of the macOS app <paramref name="app"/>: Burst's linker
        /// writes the temporary file it links into as the library's own name (LC_ID_DYLIB), which nothing reads, as Unity
        /// loads the library by its place in the app. The library is signed anew ad hoc; the app is by
        /// <see cref="Licences"/>, which comes after. Returns the line for the build log; <paramref name="ok"/> is false
        /// when a step failed, and the build then counts as failed.
        /// </summary>
        internal static string BurstPathOut(string app, out bool ok)
        {
            const string name = "lib_burst_generated.bundle";
            string file = Path.Combine(app, "Contents", "PlugIns", name);
            ok = !File.Exists(file);
            if (ok) return $"[Build] release build: no {name} in it";
            try
            {
                string said = Tool("/usr/bin/install_name_tool", out int exit, "-id", name, file);
                if (exit == 0) said = Tool("/usr/bin/codesign", out exit, "--force", "--sign", "-", file);
                ok = exit == 0;
                return ok
                    ? $"[Build] release build: {name} names itself without the build folder, signed anew ad hoc"
                    : $"[Build] release build: the build folder's path could not be taken out of {name}, the build fails (exit {exit}): {said.Trim()}";
            }
            catch (Exception e)
            {
                return $"[Build] release build: the build folder's path could not be taken out of {name}, the build fails: {e.GetType().Name}: {e.Message}";
            }
        }

        /// <summary>
        /// Turns every switch of <see cref="BuildServices.Switches"/> off, through Unity's setters where there is one and
        /// the serialized field otherwise, saves the settings and looks at them again (<see cref="ServicesCheck"/>).
        /// Returns the line for the build log; <paramref name="ok"/> is false when a switch is still on or missing.
        /// </summary>
        internal static string ServicesOff(out bool ok)
        {
            ok = false;
            try
            {
                AnalyticsSettings.enabled = false;
                PerformanceReportingSettings.enabled = false;
                CrashReportingSettings.enabled = false;
                EngineDiagnosticsSettings.enabled = false;
                PlayerSettings.enableCrashReportAPI = false;
                foreach (string file in new[] { BuildServices.ConnectFile, BuildServices.PlayerFile })
                {
                    var settings = Settings(file);
                    if (settings == null) continue;   // reported by the check
                    foreach (var s in BuildServices.Switches)
                    {
                        if (s.File != file) continue;
                        var field = settings.FindProperty(s.Path);
                        if (field == null) continue;
                        if (field.propertyType == SerializedPropertyType.Boolean) field.boolValue = false;
                        else field.intValue = 0;
                    }
                    settings.ApplyModifiedPropertiesWithoutUndo();
                }
                AssetDatabase.SaveAssets();
            }
            catch (Exception e)
            {
                return $"[Build] Unity's services could not be turned off, the build fails: {e.GetType().Name}: {e.Message}";
            }
            return ServicesCheck("before the build", out ok);
        }

        /// <summary>
        /// Reads every switch of <see cref="BuildServices.Switches"/> and every field of <see cref="BuildServices.Binding"/>
        /// from the settings in memory, which the build uses. Returns the line for the build log; <paramref name="ok"/> is
        /// false when a switch is on, a binding field is set, or one of them is missing.
        /// </summary>
        internal static string ServicesCheck(string when, out bool ok)
        {
            var settings = new System.Collections.Generic.Dictionary<string, SerializedObject>();
            var on = BuildServices.On(s =>
            {
                if (!settings.TryGetValue(s.File, out var file)) settings[s.File] = file = Settings(s.File);
                var field = file?.FindProperty(s.Path);
                if (field == null) return null;
                return field.propertyType == SerializedPropertyType.Boolean ? (field.boolValue ? 1 : 0) : field.intValue;
            });
            if (EngineDiagnosticsSettings.enabled) on.Add($"{BuildServices.EngineDiagnostics}: on");
            on.AddRange(BuildServices.Bound(s =>
            {
                if (!settings.TryGetValue(s.File, out var file)) settings[s.File] = file = Settings(s.File);
                return file?.FindProperty(s.Path)?.stringValue;
            }));
            ok = on.Count == 0;
            return ok
                ? $"[Build] Unity's online services and engine diagnostics are off and no Unity Cloud project is bound {when} ({BuildServices.Switches.Count} switches, {BuildServices.Binding.Count} binding fields)"
                : $"[Build] Unity's services are not off or a Unity Cloud project is bound {when}, the build fails: {string.Join("; ", on)}";
        }

        /// <summary>The object of a settings file in ProjectSettings, to read and write its fields; null when there is none.</summary>
        static SerializedObject Settings(string file)
        {
            var objects = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/" + file);
            return objects.Length > 0 && objects[0] != null ? new SerializedObject(objects[0]) : null;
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

        /// <summary>The value after <paramref name="option"/> on the command line; "" when it is the last word, null without it.</summary>
        static string OptionValue(string option)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], option, StringComparison.OrdinalIgnoreCase))
                    return i + 1 < args.Length ? args[i + 1] : "";
            return null;
        }
    }
}
