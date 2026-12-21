// SPDX-License-Identifier: GPL-3.0-only
// The check of a release build (Editor/BuildRelease.cs, called by PlayerBuild): it finds every file of Steam the builds of
// December 2026 held, in the places they held them, and none of the engine's own. The tree is made in a temporary folder.
using System;
using System.IO;
using DreamForge.Build;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class BuildReleaseTests
    {
        static readonly string[] Steam =
        {
            // Windows (the build of 21.12.2026, docs/data-setup.md section 7)
            "DreamForge_Data/Plugins/x86_64/steam_api64.dll",
            "DreamForge_Data/Managed/com.rlabrecque.steamworks.net.dll",
            "DreamForge_Data/Plugins/Steamworks.NET.txt",
            // Linux
            "DreamForge_Data/Plugins/libsteam_api.so",
            "DreamForge_Data/Managed/DreamForge.Steam.dll",
            // macOS: a bundle is a folder
            "DreamForge.app/Contents/PlugIns/steam_api.bundle/Contents/MacOS/libsteam_api.dylib",
            "steam_appid.txt",
            // forms of Steamworks the package doesn't ship today: Steamworks.NET outside Unity's package manager, Valve's
            // encrypted app tickets
            "DreamForge_Data/Plugins/x86_64/Steamworks.NET.dll",
            "DreamForge_Data/Plugins/x86_64/sdkencryptedappticket64.dll",
        };

        static readonly string[] Own =
        {
            "DreamForge.exe", "UnityPlayer.dll", "NOTICE",
            "DreamForge_Data/Managed/DreamForge.Simulation.dll",   // holds SteamLibraries, the setup's search, by type name only
            "DreamForge_Data/Managed/DreamForge.Games.dll",
            "DreamForge_Data/Plugins/x86_64/lib_burst_generated.dll",
        };

        /// <summary>Every file of Steam is found once (a bundle as its folder), and nothing of the engine's own.</summary>
        [Test]
        public void TheCheckFindsEveryFileOfSteamAndNothingElse()
        {
            string root = Path.Combine(Path.GetTempPath(), "dreamforge-release-" + Guid.NewGuid().ToString("N"));
            try
            {
                foreach (string file in Steam) Make(root, file);
                foreach (string file in Own) Make(root, file);

                Assert.That(BuildRelease.SteamFiles(root), Is.EqualTo(new[]
                {
                    "DreamForge.app/Contents/PlugIns/steam_api.bundle/",
                    "DreamForge_Data/Managed/DreamForge.Steam.dll",
                    "DreamForge_Data/Managed/com.rlabrecque.steamworks.net.dll",
                    "DreamForge_Data/Plugins/Steamworks.NET.txt",
                    "DreamForge_Data/Plugins/libsteam_api.so",
                    "DreamForge_Data/Plugins/x86_64/Steamworks.NET.dll",
                    "DreamForge_Data/Plugins/x86_64/sdkencryptedappticket64.dll",
                    "DreamForge_Data/Plugins/x86_64/steam_api64.dll",
                    "steam_appid.txt",
                }));

                foreach (string file in Steam) Delete(root, file);
                Assert.That(BuildRelease.SteamFiles(root), Is.Empty, "a release build without Steam passes");
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }

        static void Make(string root, string file)
        {
            string path = Path.Combine(root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "");
        }

        static void Delete(string root, string file)
        {
            string path = Path.Combine(root, file);
            File.Delete(path);
            if (file.Contains("steam_api.bundle")) Directory.Delete(Path.Combine(root, "DreamForge.app"), true);
        }
    }
}
