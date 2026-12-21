// SPDX-License-Identifier: GPL-3.0-only
// Unity's online services and its engine diagnostics stay off in a player build: the switches of
// ProjectSettings/UnityConnectSettings.asset and ProjectSettings/ProjectSettings.asset that let a built app talk to Unity.
// A build of December 2026 opened HTTPS connections to engine-data.unity3d.com, api.uca/cdp.cloud.unity3d.com and
// config.uca.cloud.unity3d.com at start, with UnityConnectSettings m_Enabled turned on by the build. PlayerBuild turns every
// switch here off before the build and fails when one is on before or after it. It fails too when the project is bound to a
// Unity Cloud project (Binding), as the original author's project was until December 2026. No Unity in here, so the tests run it.
using System;
using System.Collections.Generic;
using System.IO;

namespace DreamForge.Build
{
    /// <summary>The service switches a player build must have off (PlayerBuild.Build).</summary>
    public static class BuildServices
    {
        /// <summary>One switch: the settings file in ProjectSettings, the field's path (dotted when nested) and what it turns on.</summary>
        public readonly struct Switch
        {
            public readonly string File;
            public readonly string Path;
            public readonly string What;

            public Switch(string file, string path, string what)
            {
                File = file;
                Path = path;
                What = what;
            }

            public override string ToString() => $"{File} {Path} ({What})";
        }

        public const string ConnectFile = "UnityConnectSettings.asset";
        /// <summary>The switch the build reads through EngineDiagnosticsSettings.enabled (Unity 6.7: per build profile), named for the log.</summary>
        public const string EngineDiagnostics = "engine diagnostics (EngineDiagnosticsSettings.enabled)";
        public const string PlayerFile = "ProjectSettings.asset";

        /// <summary>
        /// Every switch kept in the settings files, each off at 0. Unity's names in the editor API: AnalyticsSettings,
        /// PerformanceReportingSettings, CrashReportingSettings, PlayerSettings.enableCrashReportAPI; submitAnalytics and the
        /// rest have no public setter (read from UnityEditor.CoreModule, Unity 6000.3.29f1, the same in 6000.7.1f1). Engine
        /// diagnostics are not among them: up to Unity 6.3 they were InsightsSettings.m_EngineDiagnosticsEnabled here, since
        /// 6.7 they belong to the build profile and only EngineDiagnosticsSettings.enabled tells them (<see cref="EngineDiagnostics"/>).
        /// </summary>
        public static readonly IReadOnlyList<Switch> Switches = new[]
        {
            new Switch(ConnectFile, "m_Enabled", "Unity's online services (Unity Connect)"),
            new Switch(ConnectFile, "InsightsSettings.m_Enabled", "Insights"),
            new Switch(ConnectFile, "CrashReportingSettings.m_EnableCloudDiagnosticsReporting", "crash reports"),
            new Switch(ConnectFile, "UnityAnalyticsSettings.m_Enabled", "Analytics"),
            new Switch(ConnectFile, "PerformanceReportingSettings.m_Enabled", "performance reports"),
            new Switch(ConnectFile, "UnityPurchasingSettings.m_Enabled", "in-app purchasing"),
            new Switch(ConnectFile, "UnityAdsSettings.m_Enabled", "ads"),
            new Switch(PlayerFile, "submitAnalytics", "hardware statistics"),
            new Switch(PlayerFile, "enableCrashReportAPI", "crash report API"),
            new Switch(PlayerFile, "cloudEnabled", "cloud project services"),
        };

        /// <summary>
        /// The fields that bind the project to a Unity Cloud project and organization, each empty when it is not bound (as in
        /// the project templates Unity 6000.3.29f1 and 6000.7.1f1 bring). Unity's own way to unbind is Project Settings > Services >
        /// General > Unlink Project; only cloudProjectId has a public getter (PlayerSettings, CloudProjectSettings), none a setter.
        /// </summary>
        public static readonly IReadOnlyList<Switch> Binding = new[]
        {
            new Switch(PlayerFile, "cloudProjectId", "Unity Cloud project"),
            new Switch(PlayerFile, "organizationId", "Unity Cloud organization"),
            new Switch(PlayerFile, "projectName", "Unity Cloud project name"),
        };

        /// <summary>
        /// The binding fields that are set, one line each: <paramref name="text"/> gives a field's text, or null when the
        /// field is missing, which counts as set too. The line names the length, not the value, so the log does not spread it.
        /// </summary>
        public static List<string> Bound(Func<Switch, string> text)
        {
            var bound = new List<string>();
            foreach (var s in Binding)
            {
                string v = text(s);
                if (v == null) bound.Add($"{s}: field not found");
                else if (v.Trim().Length != 0) bound.Add($"{s}: set ({v.Trim().Length} characters)");
            }
            return bound;
        }

        /// <summary>The binding fields set in the settings files of the folder <paramref name="projectSettings"/>.</summary>
        public static List<string> BoundInFolder(string projectSettings)
        {
            var text = new Dictionary<string, string>();
            return Bound(s =>
            {
                if (!text.TryGetValue(s.File, out string yaml))
                    text[s.File] = yaml = File.ReadAllText(Path.Combine(projectSettings, s.File));
                return TextFromYaml(yaml, s.Path);
            });
        }

        /// <summary>
        /// The switches that are not off, one line each: <paramref name="value"/> gives a switch's value, or null when the
        /// field is missing, which counts as not off too (a renamed field must not slip through).
        /// </summary>
        public static List<string> On(Func<Switch, int?> value)
        {
            var on = new List<string>();
            foreach (var s in Switches)
            {
                int? v = value(s);
                if (v == null) on.Add($"{s}: field not found");
                else if (v != 0) on.Add($"{s}: {v}");
            }
            return on;
        }

        /// <summary>The switches not off in the settings files of the folder <paramref name="projectSettings"/>.</summary>
        public static List<string> OnInFolder(string projectSettings)
        {
            var text = new Dictionary<string, string>();
            return On(s =>
            {
                if (!text.TryGetValue(s.File, out string yaml))
                    text[s.File] = yaml = File.ReadAllText(Path.Combine(projectSettings, s.File));
                return FromYaml(yaml, s.Path);
            });
        }

        /// <summary>
        /// The whole number at <paramref name="path"/> (dotted, below the file's one object) in a Unity settings file
        /// written as text, two spaces per level; null when the field is missing or holds no whole number.
        /// </summary>
        public static int? FromYaml(string yaml, string path)
        {
            string text = TextFromYaml(yaml, path);
            return int.TryParse(text, out int v) ? v : (int?)null;
        }

        /// <summary>
        /// The text after the colon at <paramref name="path"/> (dotted, below the file's one object) in a Unity settings file
        /// written as text, two spaces per level, trimmed; empty for an empty field, null when the field is missing.
        /// </summary>
        public static string TextFromYaml(string yaml, string path)
        {
            var names = new List<string>();
            foreach (string raw in yaml.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                string text = line.TrimStart(' ');
                if (text.Length == 0 || text.StartsWith("%") || text.StartsWith("---") || text.StartsWith("-")) continue;
                int colon = text.IndexOf(':');
                if (colon <= 0) continue;
                int level = (line.Length - text.Length) / 2;
                if (level > names.Count) continue;   // deeper than its parent: not a field of a map
                names.RemoveRange(level, names.Count - level);
                names.Add(text.Substring(0, colon));
                if (level == 0) continue;            // the object's own name (UnityConnectSettings:, PlayerSettings:)
                if (string.Join(".", names.GetRange(1, names.Count - 1)) != path) continue;
                return text.Substring(colon + 1).Trim();
            }
            return null;
        }
    }
}
