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

        /// <summary>
        /// Compiled only where UNITY_EDITOR is defined, so a player build leaves it out. Not "includePlatforms: Editor": that
        /// would make the assembly an editor assembly, and its components could no longer be added to scenes.
        /// </summary>
        [Test]
        public void DiagnosticsAreCompiledInTheEditorOnly()
        {
            string asmdef = File.ReadAllText(Path.Combine(Diagnostics, "DreamForge.Diagnostics.asmdef"));
            Assert.That(List(asmdef, "defineConstraints"), Is.EqualTo(new[] { "UNITY_EDITOR" }));
            Assert.That(List(asmdef, "includePlatforms"), Is.Empty, "an editor-only assembly can't hold scene components");
        }

        static string[] List(string json, string key) =>
            Regex.Matches(Regex.Match(json, $@"""{key}""\s*:\s*\[(.*?)\]", RegexOptions.Singleline).Groups[1].Value, @"""([^""]+)""")
                .Select(m => m.Groups[1].Value).ToArray();

        [Test]
        public void BuildScenesUseNoDiagnostics()
        {
            var diagnostics = Directory.EnumerateFiles(Diagnostics, "*.cs.meta")
                .ToDictionary(f => Regex.Match(File.ReadAllText(f), @"^guid: (\w+)", RegexOptions.Multiline).Groups[1].Value, f => Path.GetFileNameWithoutExtension(f));
            Assert.That(diagnostics, Is.Not.Empty, "the search finds the diagnostics' scripts");
            var scenes = BuildScenes();
            Assert.That(scenes, Is.Not.Empty, "the build has scenes");
            var used = scenes
                .SelectMany(scene => Regex.Matches(File.ReadAllText(Path.Combine(Project, scene)), @"m_Script: \{fileID: 11500000, guid: (\w+)")
                    .Select(m => m.Groups[1].Value).Where(diagnostics.ContainsKey).Select(g => $"{scene}: {diagnostics[g]}"))
                .ToArray();
            Assert.That(used, Is.Empty, "a player build has no diagnostics");
        }

        /// <summary>The enabled scenes of the editor's scene list, which Editor/PlayerBuild.cs builds.</summary>
        static string[] BuildScenes() =>
            Regex.Matches(File.ReadAllText(Path.Combine(Project, "ProjectSettings", "EditorBuildSettings.asset")), @"- enabled: (\d)\s+path: (\S+\.unity)")
                .Where(m => m.Groups[1].Value == "1").Select(m => m.Groups[2].Value).ToArray();

        /// <summary>The player build takes its scenes from the editor's list, so this test checks the scenes it builds.</summary>
        [Test]
        public void PlayerBuildUsesTheEditorsSceneList()
        {
            string build = File.ReadAllText(Path.Combine(Project, "Assets", "DreamForge", "Editor", "PlayerBuild.cs"));
            Assert.That(build, Does.Contain("EditorBuildSettings.scenes"));
            Assert.That(Regex.IsMatch(build, @"""[^""]*\.unity"""), Is.False, "no scene path of its own");
            Assert.That(BuildScenes(), Is.EqualTo(new[] { "Assets/DreamForge/Scenes/Launcher.unity", "Assets/DreamForge/Scenes/LevelWalkStrahd.unity" }),
                        "the game list first, the game scene second (GameStart.GameSceneIndex)");
        }
    }
}
