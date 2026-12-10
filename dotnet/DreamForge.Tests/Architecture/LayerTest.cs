using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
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

        static readonly Regex GameName = new Regex("Strahd|Menzo|Prophet|Ravenloft", RegexOptions.IgnoreCase);

        [TestCase("DreamForge.Core")]
        [TestCase("DreamForge.Formats")]
        [TestCase("DreamForge.Simulation")]
        public void NoGameNamesBelowGames(string layer)
        {
            var named = Load(layer).GetTypes()
                .SelectMany(t => new[] { t.FullName }.Concat(t.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly).Select(m => t.FullName + "." + m.Name)))
                .Where(n => n != null && GameName.IsMatch(n))
                .ToArray();
            Assert.That(named, Is.Empty, "game names belong in DreamForge.Games");
        }

        static readonly Regex SteamworksUse = new Regex(@"\bSteamworks\b(?!\.NET)|\bSteamAPI\b|com\.rlabrecque\.steamworks\.net|""DreamForge\.Steam""");

        /// <summary>
        /// Only the Steam module (Runtime/Steam) uses Steamworks.NET; no other assembly definition references it or
        /// the module, and no other source names it. Unity would compile such a reference without complaint.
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
            var outside = files.Where(f => !f.StartsWith(module, StringComparison.Ordinal)).Select(f => Path.GetRelativePath(engine, f)).ToArray();
            Assert.That(files.Length - outside.Length, Is.GreaterThanOrEqualTo(2), "the search finds the module itself (asmdef and SteamPresence.cs)");
            Assert.That(outside, Is.Empty, "Steamworks.NET belongs in Runtime/Steam only");
        }
    }
}
