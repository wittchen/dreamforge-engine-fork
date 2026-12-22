// SPDX-License-Identifier: GPL-3.0-only
// The command that starts the program anew for the way back to the game list (Runtime/Launcher/ProgramRestart.cs).
using System;
using System.Collections.Generic;
using DreamForge.Launcher;
using DreamForge.Steam;
using NUnit.Framework;

namespace DreamForge.Tests.Launcher
{
    public class ProgramRestartTests
    {
        const string Data = "/games/DreamForge/DreamForge_Data";
        static readonly Dictionary<string, string> Started = new Dictionary<string, string> { ["HOME"] = "/home/p" };

        /// <summary>
        /// The Steam presence writes the played game's app id into this process's environment. In the new one it would pass
        /// for an id Steam gave it, and Steam would show the old game whatever is played next, without a word.
        /// </summary>
        [Test]
        public void TheNewProcessDoesNotInheritTheOldGamesSteamApp()
        {
            string before = Environment.GetEnvironmentVariable(SteamLaunch.SteamAppIdVariable);
            Environment.SetEnvironmentVariable(SteamLaunch.SteamAppIdVariable, "1904570");
            try
            {
                var command = ProgramRestart.Command(false, Data, new[] { "DreamForge.x86_64", "-mute" }, Started);
                Assert.That(command.Environment, Is.EquivalentTo(Started), "the environment of the start, nothing added since");
                Assert.That((command.FileName, string.Join(" ", command.ArgumentList)), Is.EqualTo(("/games/DreamForge/DreamForge.x86_64", "-mute")));
            }
            finally { Environment.SetEnvironmentVariable(SteamLaunch.SteamAppIdVariable, before); }
        }

        /// <summary>The program in an AppImage lies on a mount that goes with the old process; the AppImage itself is started.</summary>
        [Test]
        public void AnAppImageIsStartedItself()
        {
            var started = new Dictionary<string, string> { ["APPIMAGE"] = "/home/p/DreamForge.AppImage" };
            var command = ProgramRestart.Command(false, "/tmp/.mount_Dream/usr/bin/DreamForge_Data", new[] { "/tmp/.mount_Dream/usr/bin/DreamForge.x86_64" }, started);
            Assert.That((command.FileName, command.ArgumentList.Count), Is.EqualTo(("/home/p/DreamForge.AppImage", 0)));
        }

        [Test]
        public void OnMacOsTheBundleIsOpenedOnceMoreWithItsArguments()
        {
            var command = ProgramRestart.Command(true, "/Applications/DreamForge.app/Contents", new[] { "/Applications/DreamForge.app/Contents/MacOS/DreamForge", "-mute" }, Started);
            Assert.That(command.FileName, Is.EqualTo("/usr/bin/open"));
            Assert.That(command.ArgumentList, Is.EqualTo(new[] { "-n", "/Applications/DreamForge.app", "--args", "-mute" }));
        }
    }
}
