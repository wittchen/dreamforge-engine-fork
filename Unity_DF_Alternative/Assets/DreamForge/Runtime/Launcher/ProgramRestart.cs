// SPDX-License-Identifier: GPL-3.0-only
// How the program starts itself anew for the way back from a game to the game list (GameStart.Leave, docs/data-setup.md,
// "Player builds"), and keeps its log on Windows. No Unity in here, so the tests run it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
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

        /// <summary>Lines of filler at most that push the last lines out of the player's buffer, and the length of each.</summary>
        const int Fillers = 16, FillerLength = 4096;

        /// <summary>
        /// Windows: copies this run's log to where the player keeps the log of the run before (Player-prev.log beside
        /// Player.log), before the new process starts. That one would put the old Player.log there itself, but seen on
        /// Windows it writes Player.log anew and leaves Player-prev.log as it was, presumably because this process still
        /// has the file open; elsewhere an open file can be renamed, and nothing is to be done. A new process that can
        /// rename it after all puts the same log there, whole.
        /// The player may hold back its last lines (on macOS it does), so a line is logged with <paramref name="write"/>
        /// and filler behind it until that line stands in the file; the copy ends with it. Throws what reading or writing the files throws.
        /// </summary>
        /// <param name="log">Application.consoleLogPath; nothing is done when it names no file.</param>
        public static void KeepLog(string log, Action<string> write)
        {
            if (string.IsNullOrEmpty(log) || !File.Exists(log)) return;
            string last = $"[Launcher] the log up to here is kept for the new start ({DateTime.Now:HH:mm:ss.fffffff})";
            byte[] mark = Encoding.ASCII.GetBytes(last);
            write(last);
            byte[] kept = ReadOpen(log);
            int at = kept.AsSpan().LastIndexOf(mark);
            for (int n = 0; at < 0 && n < Fillers; n++)
            {
                write(new string('.', FillerLength));
                kept = ReadOpen(log);
                at = kept.AsSpan().LastIndexOf(mark);
            }
            string previous = Path.Combine(Path.GetDirectoryName(log), Path.GetFileNameWithoutExtension(log) + "-prev" + Path.GetExtension(log));
            using (var file = File.Create(previous)) file.Write(kept, 0, at < 0 ? kept.Length : at + mark.Length);
        }

        // The file's bytes while the player has it open for writing, which on Windows only a reader that allows it gets.
        static byte[] ReadOpen(string path)
        {
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var bytes = new MemoryStream())
            {
                file.CopyTo(bytes);
                return bytes.ToArray();
            }
        }
    }
}
