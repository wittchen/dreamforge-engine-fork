// SPDX-License-Identifier: GPL-3.0-only
// Steam's folders (Simulation.SteamLibraries, ValveKeyValues): where Steam is, its libraries, an app's folder.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Setup
{
    public class SteamLibrariesTests
    {
        string root;

        [SetUp]
        public void MakeFolder()
        {
            root = Path.Combine(Path.GetTempPath(), "dreamforge-steam-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
        }

        [TearDown]
        public void RemoveFolder() => Directory.Delete(root, true);

        static string Quote(string path) => path.Replace("\\", "\\\\");

        /// <summary>KeyValues text: escapes, comments, conditions, nested blocks, keys that ignore case.</summary>
        [Test]
        public void ReadsKeyValues()
        {
            var map = ValveKeyValues.Parse("// a comment\n\"LibraryFolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\Steam \\\"Library\\\"\" [$WIN32]\n\t\t\"apps\" { \"10\" \"5\" }\n\t}\n\tbare value\n}\n");
            var folders = ValveKeyValues.Section(map, "libraryfolders");
            Assert.That(ValveKeyValues.Text(ValveKeyValues.Section(folders, "0"), "PATH"), Is.EqualTo("D:\\Steam \"Library\""));
            Assert.That(ValveKeyValues.Text(folders, "bare"), Is.EqualTo("value"));
            Assert.That(ValveKeyValues.Text(folders, "0"), Is.Null, "a block is no text");
            Assert.Throws<FormatException>(() => ValveKeyValues.Parse("\"a\" { \"b\" \"c\""));
            Assert.Throws<FormatException>(() => ValveKeyValues.Parse("\"a\" }"));
        }

        /// <summary>
        /// The libraries: Steam's own folder, the libraries its libraryfolders.vdf lists in both forms (a block with
        /// "path", and older Steam's plain path), each once, without those that aren't there; and the app's folder from
        /// its manifest in the library that has it.
        /// </summary>
        [Test]
        public void FindsTheLibrariesAndAnAppsFolder()
        {
            string steam = Path.Combine(root, "Steam"), second = Path.Combine(root, "Second Library"), old = Path.Combine(root, "old");
            foreach (string lib in new[] { steam, second, old }) Directory.CreateDirectory(Path.Combine(lib, "steamapps"));
            File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
                $"\"libraryfolders\"\n{{\n\"0\" {{ \"path\" \"{Quote(steam)}\" }}\n\"1\" {{ \"path\" \"{Quote(second)}\" }}\n\"2\" {{ \"path\" \"{Quote(Path.Combine(root, "gone"))}\" }}\n}}\n");
            File.WriteAllText(Path.Combine(steam, "config", "libraryfolders.vdf").EnsureFolder(),
                $"\"LibraryFolders\"\n{{\n\"TimeNextStatsReport\" \"1\"\n\"1\" \"{Quote(old)}\"\n\"2\" \"{Quote(second)}\"\n}}\n");

            var libraries = SteamLibraries.Libraries(new[] { steam, Path.Combine(root, "nothing") });
            Assert.That(libraries, Is.EqualTo(new[] { steam, second, old }));

            File.WriteAllText(Path.Combine(second, "steamapps", "appmanifest_42.acf"), "\"AppState\"\n{\n\"appid\" \"42\"\n\"installdir\" \"The Collection\"\n}\n");
            string app = Path.Combine(second, "steamapps", "common", "The Collection");
            Assert.That(SteamLibraries.AppFolder(libraries, 42, out string problem), Is.Null, "the manifest's folder is not there yet");
            Assert.That(problem, Does.Contain("The Collection"));
            Directory.CreateDirectory(app);
            Assert.That(SteamLibraries.AppFolder(libraries, 42, out problem), Is.EqualTo(app));
            Assert.That(SteamLibraries.AppFolder(libraries, 43, out problem), Is.Null);
            Assert.That(problem, Does.Contain("app 43"));
        }

        /// <summary>Where Steam may be: on Windows the registry first, then Program Files and the drives; on Linux the native, Flatpak and Snap folders.</summary>
        [Test]
        public void LooksWhereEachSystemKeepsSteam()
        {
            var env = new Dictionary<string, string> { ["ProgramFiles(x86)"] = @"C:\Program Files (x86)" };
            string Registry(string key, string name) => key.StartsWith("HKEY_CURRENT_USER") ? "e:/games/steam" : null;
            var windows = SteamLibraries.Candidates(SteamPlatform.Windows, k => env.TryGetValue(k, out var v) ? v : null, null, Registry, new[] { @"D:\" });
            Assert.That(windows[0], Is.EqualTo(@"e:\games\steam"));
            Assert.That(windows[1], Is.EqualTo(@"C:\Program Files (x86)\Steam"));
            Assert.That(windows, Does.Contain(@"D:\SteamLibrary"));

            var linux = SteamLibraries.Candidates(SteamPlatform.Linux, k => k == "XDG_DATA_HOME" ? "/data" : null, "/home/p", null, null);
            Assert.That(linux[0], Is.EqualTo("/data/Steam"));
            Assert.That(linux, Does.Contain("/home/p/.local/share/Steam"));
            Assert.That(linux, Does.Contain("/home/p/.var/app/com.valvesoftware.Steam/.local/share/Steam"));
            Assert.That(linux, Does.Contain("/home/p/snap/steam/common/.local/share/Steam"));
            Assert.That(SteamLibraries.Candidates(SteamPlatform.MacOS, null, "/Users/p", null, null), Is.EqualTo(new[] { "/Users/p/Library/Application Support/Steam" }));
        }
    }

    static class PathExtensions
    {
        /// <summary>Creates the file's folder and gives the path back.</summary>
        public static string EnsureFolder(this string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            return file;
        }
    }
}
