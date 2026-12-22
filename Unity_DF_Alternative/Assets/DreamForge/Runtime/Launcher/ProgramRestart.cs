// SPDX-License-Identifier: GPL-3.0-only
// How the program starts itself anew for the way back from a game to the game list (GameStart.Leave, docs/data-setup.md,
// "Player builds"). No Unity in here, so the tests run it.
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using DreamForge.Core;

namespace DreamForge.Launcher
{
    [NotOriginal(NotOriginalKind.Addition, "one engine program with a game list; the original starts each game with its own program")]
    public static class ProgramRestart
    {
        /// <summary>
        /// The command that starts this player once more, as it was started: with the same arguments and the environment
        /// <paramref name="environment"/> it had at its start. Not with today's: the Steam presence leaves the game's app id
        /// in there (SteamAppId), and the new process would take it for one Steam gave it and show the old game for the next.
        /// - macOS: <c>open -n</c> with the app bundle, so the new window comes to the front as after a double click; it hands its environment on (man open).
        /// - Linux, in an AppImage: the AppImage ($APPIMAGE), as the program in it lies on a mount that goes when this process ends.
        /// - Otherwise the program itself, beside its data folder.
        /// </summary>
        /// <param name="mac">A macOS player.</param>
        /// <param name="dataPath">Application.dataPath: on macOS the bundle's Contents folder, elsewhere the folder DreamForge_Data beside the program.</param>
        /// <param name="commandLine">Environment.GetCommandLineArgs(): the program, then its arguments.</param>
        public static ProcessStartInfo Command(bool mac, string dataPath, IReadOnlyList<string> commandLine, IReadOnlyDictionary<string, string> environment)
        {
            var arguments = commandLine.Skip(1).ToList();
            string folder = Path.GetDirectoryName(dataPath);
            string program;
            if (mac)
            {
                program = "/usr/bin/open";
                if (arguments.Count > 0) arguments.Insert(0, "--args");
                arguments.InsertRange(0, new[] { "-n", folder });
            }
            else if (!environment.TryGetValue("APPIMAGE", out program) || program.Length == 0)
                program = Path.Combine(folder, Path.GetFileName(commandLine[0]));

            var command = new ProcessStartInfo(program) { UseShellExecute = false };
            foreach (string argument in arguments) command.ArgumentList.Add(argument);
            command.Environment.Clear();
            foreach (var variable in environment) command.Environment[variable.Key] = variable.Value;
            return command;
        }
    }
}
