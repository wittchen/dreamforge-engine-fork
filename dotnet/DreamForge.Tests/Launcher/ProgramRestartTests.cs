// SPDX-License-Identifier: GPL-3.0-only
// The command that starts the program anew for the way back to the game list, and the log kept over it on Windows
// (Runtime/Launcher/ProgramRestart.cs).
using System;
using System.Collections.Generic;
using System.IO;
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

        /// <summary>
        /// The log of the run that ends stands whole in Player-prev.log before the new process writes Player.log anew, its
        /// last lines too, which the player still holds back (<paramref name="buffer"/>) and among which an error's are;
        /// the log is read while it is open for writing.
        /// </summary>
        [TestCase(1, TestName = "TheLogIsKept_WrittenAtOnce")]
        [TestCase(5120, TestName = "TheLogIsKept_LastLinesHeldBack")]
        public void TheLogOfTheRunIsKeptForTheNewStart(int buffer)
        {
            string folder = Directory.CreateTempSubdirectory("dreamforge-log").FullName;
            try
            {
                string log = Path.Combine(folder, "Player.log"), previous = Path.Combine(folder, "Player-prev.log");
                File.WriteAllText(previous, "the run before, longer than this one" + new string('x', 9000));
                using (var player = new BufferedStream(new FileStream(log, FileMode.Create, FileAccess.Write, FileShare.Read, 0), buffer))
                {
                    void Write(string line) => player.Write(System.Text.Encoding.UTF8.GetBytes(line + "\n"));
                    Write("start");
                    Write("the error");
                    ProgramRestart.KeepLog(log, Write);
                }
                var kept = File.ReadAllLines(previous);
                Assert.That((kept.Length, kept[0], kept[1]), Is.EqualTo((3, "start", "the error")), "then the line that ends the copy, without filler");
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
