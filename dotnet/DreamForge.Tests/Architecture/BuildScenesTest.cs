// SPDX-License-Identifier: GPL-3.0-only
// The diagnostics stay out of player builds (docs/architecture.md, "Layers"): their assembly is for the editor only, and
// no scene of the build uses one of their scripts, which a player would report as a missing script.
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace DreamForge.Tests.Architecture
{
    public class BuildScenesTest
    {
        static string Project => Path.Combine(RepoRoot.Find(), "Unity_DF_Alternative");
        static string Diagnostics => Path.Combine(Project, "Assets", "DreamForge", "Runtime", "Diagnostics");

        [Test]
        public void DiagnosticsAreForTheEditorOnly()
        {
            string asmdef = File.ReadAllText(Path.Combine(Diagnostics, "DreamForge.Diagnostics.asmdef"));
            var platforms = Regex.Match(asmdef, @"""includePlatforms""\s*:\s*\[(.*?)\]", RegexOptions.Singleline).Groups[1].Value;
            Assert.That(Regex.Matches(platforms, @"""([^""]+)""").Select(m => m.Groups[1].Value), Is.EqualTo(new[] { "Editor" }));
        }

        [Test]
        public void BuildScenesUseNoDiagnostics()
        {
            var diagnostics = Directory.EnumerateFiles(Diagnostics, "*.cs.meta")
                .ToDictionary(f => Regex.Match(File.ReadAllText(f), @"^guid: (\w+)", RegexOptions.Multiline).Groups[1].Value, f => Path.GetFileNameWithoutExtension(f));
            Assert.That(diagnostics, Is.Not.Empty, "the search finds the diagnostics' scripts");
            var scenes = Regex.Matches(File.ReadAllText(Path.Combine(Project, "ProjectSettings", "EditorBuildSettings.asset")), @"path: (\S+\.unity)")
                .Select(m => m.Groups[1].Value).ToArray();
            Assert.That(scenes, Is.Not.Empty, "the build has scenes");
            var used = scenes
                .SelectMany(scene => Regex.Matches(File.ReadAllText(Path.Combine(Project, scene)), @"m_Script: \{fileID: 11500000, guid: (\w+)")
                    .Select(m => m.Groups[1].Value).Where(diagnostics.ContainsKey).Select(g => $"{scene}: {diagnostics[g]}"))
                .ToArray();
            Assert.That(used, Is.Empty, "a player build has no diagnostics");
        }
    }
}
