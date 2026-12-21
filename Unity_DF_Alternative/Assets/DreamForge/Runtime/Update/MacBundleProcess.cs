// SPDX-License-Identifier: GPL-3.0-only
// macOS: tells Velopack where the running app bundle is (VelopackUpdater, docs/distribution.md, "Updates in the engine").
// No Unity in here, so the tests run it with Velopack's own locator.
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;
using Velopack.Locators;
using Velopack.Logging;

namespace DreamForge.Update
{
    /// <summary>
    /// The process as Velopack's macOS locator (OsxVelopackLocator) sees it. The locator finds the installed app by cutting
    /// the program's path after ".app/" and reads Contents/MacOS/UpdateMac and sq.version from there; by default it takes
    /// that path from Process.MainModule, which Unity's Mono is not known to fill with the bundle's executable. This one
    /// gives the path from the player's own Contents folder (Application.dataPath in a macOS player); starting a program and
    /// the process id stay Velopack's.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "updates of the engine itself; the original was sold on a disc")]
    public sealed class MacBundleProcess : IProcessImpl
    {
        readonly string path;
        readonly DefaultProcessImpl velopack;

        /// <param name="contents">The bundle's Contents folder, as Application.dataPath gives it in a macOS player.</param>
        /// <param name="executable">The program's file name in Contents/MacOS (the bundle's CFBundleExecutable, Unity's product name).</param>
        /// <param name="log">Where Velopack's messages about starting a program go.</param>
        public MacBundleProcess(string contents, string executable, IVelopackLogger log)
        {
            path = Path.GetFullPath(Path.Combine(contents, "MacOS", executable));
            velopack = new DefaultProcessImpl(log ?? NullVelopackLogger.Instance);
        }

        public string GetCurrentProcessPath() => path;

        public uint GetCurrentProcessId() => velopack.GetCurrentProcessId();

        public void StartProcess(string exePath, IEnumerable<string> args, string workDir, bool showWindow) =>
            velopack.StartProcess(exePath, args, workDir, showWindow);

        public void Exit(int exitCode) => velopack.Exit(exitCode);
    }
}
