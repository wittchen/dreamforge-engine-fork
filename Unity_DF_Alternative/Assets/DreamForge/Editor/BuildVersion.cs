// SPDX-License-Identifier: GPL-3.0-only
// The version a player build carries. Its one source is the project's bundleVersion (ProjectSettings.asset, Project
// Settings > Player > Version); the game list shows it (Application.version), and a package for updates is named by it.
// "-buildVersion <version>" on the build's command line builds once under another version without editing the settings.
// No Unity in here, so the tests run it.
using System.Text.RegularExpressions;

namespace DreamForge.Build
{
    /// <summary>Chooses and checks the version of a player build (PlayerBuild.Build).</summary>
    public static class BuildVersion
    {
        /// <summary>Command-line option of the build for a version other than bundleVersion.</summary>
        public const string Option = "-buildVersion";

        // Semantic Versioning 2.0.0, the expression semver.org gives: MAJOR.MINOR.PATCH, then an optional -pre-release and
        // +build part. Velopack, which packs the updates, takes only such versions. In .NET \d is any Unicode digit and $
        // also matches before a final line break, so the expression has [0-9] and \z instead.
        static readonly Regex SemVer = new Regex(
            @"^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)" +
            @"(?:-((?:0|[1-9][0-9]*|[0-9]*[a-zA-Z-][0-9a-zA-Z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9]*[a-zA-Z-][0-9a-zA-Z-]*))*))?" +
            @"(?:\+([0-9a-zA-Z-]+(?:\.[0-9a-zA-Z-]+)*))?\z");

        /// <summary>
        /// The version to build: <paramref name="given"/> (the value of <see cref="Option"/>) when there is one, else
        /// <paramref name="bundleVersion"/>. Null when that is no semantic version (such as "1.0" or "v1.0.0"), with the
        /// reason in <paramref name="problem"/>: the build then stops before anything is built.
        /// </summary>
        public static string Choose(string given, string bundleVersion, out string problem)
        {
            string version = given ?? bundleVersion;
            string source = given != null ? Option : "bundleVersion (Project Settings > Player > Version)";
            problem = null;
            if (version != null && SemVer.IsMatch(version)) return version;
            problem = $"the version \"{version}\" from {source} is no semantic version such as 0.2.0 (semver.org)";
            return null;
        }
    }
}
