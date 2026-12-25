// SPDX-License-Identifier: GPL-3.0-only
// The game list's update line (docs/distribution.md, "Updates in the engine"): what it shows, and the module that fills it.
// The module (Runtime/Update, Velopack) is only in release builds for Windows, Linux and macOS and only acts in an installed copy;
// everywhere else nothing sets Updater and the line stays empty.
using DreamForge.Core;

namespace DreamForge.Launcher
{
    public enum UpdateStage
    {
        /// <summary>No check (not an installed release build), or no newer version: the line is empty.</summary>
        None,
        Checking,
        /// <summary>A newer version is out: the line offers Update.</summary>
        Available,
        Downloading,
        /// <summary>The update is downloaded and the program is about to quit, so that it is applied and started again.</summary>
        Restarting,
        /// <summary>The check, the download or handing it over failed: the line says why, small; with a Version the newer version was found, and Update tries again.</summary>
        Failed,
    }

    /// <summary>One look at the update line. A new object for each change, so the screen never sees half of one.</summary>
    public sealed class UpdateStatus
    {
        public UpdateStage Stage;
        /// <summary>The newer version (Available, Downloading, Restarting; Failed after it was found).</summary>
        public string Version;
        /// <summary>Downloading: 0 to 100.</summary>
        public int Percent;
        /// <summary>Failed: why, short.</summary>
        public BothLanguages Problem;

        public static readonly UpdateStatus Nothing = new UpdateStatus { Stage = UpdateStage.None };
    }

    /// <summary>What the update module offers the game list. Both calls return at once; the work runs off the main thread.</summary>
    public interface IAppUpdater
    {
        /// <summary>The line's state now; any thread may change it.</summary>
        UpdateStatus Status { get; }
        /// <summary>Looks for a newer version, once per start of the list.</summary>
        void Check();
        /// <summary>Downloads the newer version; when it is there, <see cref="Status"/> becomes Restarting.</summary>
        void Download();
        /// <summary>
        /// On the main thread, when Status is Restarting: hands the update to Velopack's updater, which waits for this
        /// program to end, applies it and starts the new version. True: the caller quits now. False: Status says why not.
        /// </summary>
        bool ApplyAndRestart();
    }

    [NotOriginal(NotOriginalKind.Addition, "updates of the engine itself; the original was sold on a disc")]
    public static class AppUpdate
    {
        /// <summary>Set by the update module at start; null in every other build.</summary>
        public static IAppUpdater Updater;
    }
}
