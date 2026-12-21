using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace DreamForge.Tests.Architecture
{
    /// <summary>The layer rules of docs/architecture.md: references point down only, and only DreamForge.Games names a game.</summary>
    public class LayerTest
    {
        static readonly string[] Layers = { "DreamForge.Core", "DreamForge.Formats", "DreamForge.Simulation", "DreamForge.Games" };

        static Assembly Load(string name) => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name) ?? Assembly.Load(name);

        [TestCaseSource(nameof(Layers))]
        public void ReferencesPointDownOnly(string layer)
        {
            int own = Array.IndexOf(Layers, layer);
            var refs = Load(layer).GetReferencedAssemblies().Select(r => r.Name).ToArray();
            var up = refs.Where(r => Array.IndexOf(Layers, r) >= own).ToArray();
            var engine = refs.Where(r => r.StartsWith("UnityEngine", StringComparison.Ordinal) || r.StartsWith("Unity.", StringComparison.Ordinal)).ToArray();
            Assert.That(up, Is.Empty, $"{layer} references a layer at or above itself");
            Assert.That(engine, Is.Empty, $"{layer} references Unity");
        }

        static readonly string[] AudioMayUse = { "DreamForge.Core", "DreamForge.Formats" };

        /// <summary>
        /// The playback engine (DreamForge.Audio) stands beside the four lower layers, not in their row: it uses Core and
        /// Formats only, none of the four uses it, and Unity is not referenced. The compiled assemblies show the references
        /// that are used, the assembly definitions the ones Unity is told about; both are checked.
        /// </summary>
        [Test]
        public void AudioUsesCoreAndFormatsOnly()
        {
            var refs = Load("DreamForge.Audio").GetReferencedAssemblies().Select(r => r.Name)
                .Where(n => n.StartsWith("DreamForge.", StringComparison.Ordinal) || n.StartsWith("Unity", StringComparison.Ordinal)).ToArray();
            Assert.That(refs, Is.SubsetOf(AudioMayUse), "DreamForge.Audio references more than Core and Formats");
            foreach (string layer in Layers)
                Assert.That(Load(layer).GetReferencedAssemblies().Select(r => r.Name), Has.No.Member("DreamForge.Audio"), $"{layer} references the playback engine");

            string engine = Path.Combine(RepoRoot.Find(), "Unity_DF_Alternative", "Assets", "DreamForge");
            var audio = JObject.Parse(File.ReadAllText(Path.Combine(engine, "Audio", "DreamForge.Audio.asmdef")));
            Assert.That((bool?)audio["noEngineReferences"], Is.True, "DreamForge.Audio.asmdef sets noEngineReferences");
            Assert.That(audio["references"].Select(r => (string)r), Is.SubsetOf(AudioMayUse), "DreamForge.Audio.asmdef references more than Core and Formats");
            foreach (string asmdef in new[] { "Core/DreamForge.Core.asmdef", "Formats/DreamForge.Formats.asmdef", "Simulation/DreamForge.Simulation.asmdef", "Games/DreamForge.Games.asmdef" })
                Assert.That(JObject.Parse(File.ReadAllText(Path.Combine(engine, asmdef)))["references"].Select(r => (string)r), Has.No.Member("DreamForge.Audio"), $"{asmdef} references the playback engine");
        }

        static readonly Regex GameName = new Regex(@"Strahd|Menzo|Prophet|Ravenloft|\bAll\s*\[\s*\d|\bAll\s*\.\s*(First|Last|ElementAt|Single)", RegexOptions.IgnoreCase);

        [TestCase("DreamForge.Core")]
        [TestCase("DreamForge.Formats")]
        [TestCase("DreamForge.Simulation")]
        [TestCase("DreamForge.Audio")]
        public void NoGameNamesBelowGames(string layer)
        {
            var named = Load(layer).GetTypes()
                .SelectMany(t => new[] { t.FullName }.Concat(t.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).Select(m => t.FullName + "." + m.Name)))
                .Where(n => n != null && GameName.IsMatch(n))
                .ToArray();
            Assert.That(named, Is.Empty, "game names belong in DreamForge.Games");
        }

        /// <summary>C# comments, and string and character literals so a "//" inside one is not taken for a comment.</summary>
        static readonly Regex CommentOrLiteral = new Regex(@"@""(?:[^""]|"""")*""|""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])+'|//[^\n]*|/\*.*?\*/", RegexOptions.Singleline);

        /// <summary>The code of a C# source without its comments; string literals stay, they are code.</summary>
        static string WithoutComments(string source) =>
            CommentOrLiteral.Replace(source, m => m.Value.StartsWith("//", StringComparison.Ordinal) || m.Value.StartsWith("/*", StringComparison.Ordinal) ? "" : m.Value);

        /// <summary>
        /// Presentation (Runtime/) names no game in its code, so it has no branch by game either: such a branch has to name
        /// the game, as a key ("strahd"), a profile (StrahdsPossession) or a place in the game list (GameProfile.All[0]);
        /// GameProfile.Default is the named way. Comments may name games; the scenes hold their game key as data.
        /// Presentation doesn't compile without Unity, so this reads the sources.
        /// </summary>
        [Test]
        public void NoGameNamesInPresentationCode()
        {
            Assert.That(GameName.IsMatch(WithoutComments("int a; // strahd\nstring b = \"x//y\"; /* menzo */")), Is.False, "comments are left out");
            Assert.That(GameName.IsMatch(WithoutComments("if (game == \"prophet\") return; // x")), Is.True, "a game key in code is found");
            Assert.That(GameName.IsMatch("string g = GameProfile.All [0].Key;"), Is.True, "a game picked by its place in the list is found");
            foreach (string pick in new[] { "GameProfile.All.First()", "GameProfile.All. FirstOrDefault()", "GameProfile.All.ElementAt(0)", "GameProfile.All.Last()", "GameProfile.All.Single()" })
                Assert.That(GameName.IsMatch(pick), Is.True, $"{pick}: also a place in the list");
            Assert.That(GameName.IsMatch("foreach (var p in GameProfile.All) n = GameProfile.All.Count;"), Is.False, "going through the list is no game name");
            Assert.That(GameNamesIn("Runtime"), Is.Empty, "game names belong in DreamForge.Games");
        }

        /// <summary>
        /// The editor's build code (Editor/) names no game either: what a game brings to the build (its app icon) comes
        /// through its profile (GameProfile.AppIcon). It compiles only in Unity, so this reads the sources as above.
        /// </summary>
        [Test]
        public void NoGameNamesInBuildCode()
        {
            Assert.That(GameNamesIn("Editor"), Is.Empty, "game names belong in DreamForge.Games");
        }

        /// <summary>The code lines (comments left out) under DreamForge/<paramref name="folder"/> that name a game.</summary>
        static string[] GameNamesIn(string folder)
        {
            string root = Path.Combine(RepoRoot.Find(), "Unity_DF_Alternative", "Assets", "DreamForge", folder);
            var files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories).ToArray();
            Assert.That(files, Is.Not.Empty, $"{folder} holds C# sources");
            return files
                .SelectMany(f => WithoutComments(File.ReadAllText(f)).Split('\n').Select((line, i) => (f, i, line)))
                .Where(x => GameName.IsMatch(x.line))
                .Select(x => $"{Path.GetRelativePath(root, x.f)}: {x.line.Trim()}")
                .ToArray();
        }

        static readonly Regex SteamworksUse = new Regex(@"\bSteamworks\b(?!\.NET)|\bSteamAPI\b|com\.rlabrecque\.steamworks\.net|""DreamForge\.Steam""");

        /// <summary>
        /// Only the Steam module (Runtime/Steam) uses Steamworks.NET; no other assembly definition references it or
        /// the module, and no other source names it but the release build's list of what it leaves out. Unity would
        /// compile such a reference without complaint.
        /// </summary>
        [Test]
        public void OnlyTheSteamModuleUsesSteamworks()
        {
            string engine = Path.Combine(RepoRoot.Find(), "Unity_DF_Alternative", "Assets", "DreamForge");
            string module = Path.Combine(engine, "Runtime", "Steam") + Path.DirectorySeparatorChar;
            var files = Directory.EnumerateFiles(engine, "*.cs", SearchOption.AllDirectories)
                .Concat(Directory.EnumerateFiles(engine, "*.asmdef", SearchOption.AllDirectories))
                .Where(f => SteamworksUse.IsMatch(File.ReadAllText(f)))
                .ToArray();
            // The release build's list of what it leaves out names the package, and uses nothing of it (BuildRelease.SteamPackage).
            string leftOut = Path.Combine("Editor", "BuildRelease.cs");
            var outside = files.Where(f => !f.StartsWith(module, StringComparison.Ordinal)).Select(f => Path.GetRelativePath(engine, f))
                .Where(f => f != leftOut).ToArray();
            Assert.That(files.Length - outside.Length, Is.GreaterThanOrEqualTo(2), "the search finds the module itself (asmdef and SteamPresence.cs)");
            Assert.That(outside, Is.Empty, "Steamworks.NET belongs in Runtime/Steam only");
        }
    }
}
