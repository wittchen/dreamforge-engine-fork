// SPDX-License-Identifier: GPL-3.0-only
// The engine's update check (docs/distribution.md, "Updates in the engine"), only in release builds for Windows, Linux and
// macOS (this assembly's define constraint DREAMFORGE_RELEASE and its platforms): Velopack's library looks at the fork's
// GitHub releases, downloads a newer version (a delta when it can) and hands it to Velopack's updater, which applies it
// after the program has quit and starts the new version. It acts only in a copy Velopack installed (Setup.exe, AppImage,
// the app from the macOS installer).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using DreamForge.Core;
using DreamForge.Launcher;
using UnityEngine;
using Velopack;
using Velopack.Locators;
using Velopack.Logging;
using Velopack.Sources;
using Debug = UnityEngine.Debug;

namespace DreamForge.Update
{
    [NotOriginal(NotOriginalKind.Addition, "updates of the engine itself; the original was sold on a disc")]
    public sealed class VelopackUpdater : IAppUpdater
    {
        /// <summary>The repository whose releases carry the packages (tools/velopack/pack.sh, docs/distribution.md).</summary>
        public const string Repository = "https://github.com/wittchen/dreamforge-engine-fork";
        /// <summary>
        /// A folder or URL with the packages (releases.&lt;os&gt;.json and the .nupkg files) to look at instead of GitHub: for
        /// trying an update without publishing a release (docs/distribution.md, "Tried").
        /// </summary>
        public const string FeedVariable = "DREAMFORGE_UPDATE_FEED";

        readonly UpdateManager manager;
        /// <summary>Linux: the locator that runs Velopack's updater from a copy outside the AppImage; null elsewhere.</summary>
        readonly AppImageLocator appImage;
        volatile UpdateStatus status = UpdateStatus.Nothing;
        volatile UpdateInfo found;
        int busy;

        VelopackUpdater(UpdateManager manager, AppImageLocator appImage)
        {
            this.manager = manager;
            this.appImage = appImage;
        }

        public UpdateStatus Status => status;

        /// <summary>
        /// Before the first scene: Velopack's start code (it finds the installed copy; on Windows the start program
        /// tools/velopack/launcher.c has already answered Velopack's hook calls), then the updater for the game list. Not
        /// installed (a plain build folder, the editor): no updater, and nothing goes on the network.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            AppUpdate.Updater = null;
            if (Application.isEditor) return;
            try
            {
                // A downloaded update is applied right away, never at a later start: Velopack's own apply on start would
                // end the process with Environment.Exit, which Unity's player doesn't expect.
                var app = VelopackApp.Build().SetAutoApplyOnStartup(false);
                AppImageLocator appImage = null;
                IVelopackLocator locator = null;
                if (Application.platform == RuntimePlatform.LinuxPlayer && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("APPIMAGE")))
                    locator = appImage = new AppImageLocator();
                else if (Application.platform == RuntimePlatform.OSXPlayer)
                {
                    // The bundle's path from the player's Contents folder, not from Process.MainModule (MacBundleProcess).
                    var log = new UnityLog();
                    locator = new OsxVelopackLocator(new MacBundleProcess(Application.dataPath, Application.productName, log), log);
                }
                if (locator != null) app.SetLocator(locator);
                app.Run();
                string feed = Environment.GetEnvironmentVariable(FeedVariable);
                var manager = string.IsNullOrEmpty(feed)
                    ? new Manager(new GithubSource(Repository, null, false, new QuickChecks()), null, locator)
                    : new Manager(feed, null, locator);
                if (!manager.IsInstalled)
                {
                    Debug.Log("[Update] not a copy Velopack installed: no update check");
                    return;
                }
                AppUpdate.Updater = new VelopackUpdater(manager, appImage);
                Debug.Log($"[Update] installed version {manager.CurrentVersion}, updates from {(string.IsNullOrEmpty(feed) ? Repository : feed)}");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Update] no update check: {e.GetType().Name}: {e.Message}");
            }
        }

        public void Check()
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            status = new UpdateStatus { Stage = UpdateStage.Checking };
            Task.Run(async () =>
            {
                // The state is written last, after busy is free, so a click on Update right after it isn't lost.
                UpdateStatus next;
                try
                {
                    var info = await manager.CheckForUpdatesAsync().ConfigureAwait(false);
                    found = info;
                    if (info == null)
                    {
                        next = UpdateStatus.Nothing;
                        Debug.Log("[Update] no newer version");
                    }
                    else
                    {
                        string version = info.TargetFullRelease.Version.ToString();
                        next = new UpdateStatus { Stage = UpdateStage.Available, Version = version };
                        Debug.Log($"[Update] version {version} is out");
                    }
                }
                catch (Exception e) { next = Failed("check", null, e); }
                Interlocked.Exchange(ref busy, 0);
                status = next;
            });
        }

        public void Download()
        {
            var info = found;
            if (info == null || Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            string version = info.TargetFullRelease.Version.ToString();
            status = new UpdateStatus { Stage = UpdateStage.Downloading, Version = version };
            Task.Run(async () =>
            {
                UpdateStatus next;
                try
                {
                    await manager.DownloadUpdatesAsync(info, percent => status = new UpdateStatus { Stage = UpdateStage.Downloading, Version = version, Percent = percent })
                                 .ConfigureAwait(false);
                    next = new UpdateStatus { Stage = UpdateStage.Restarting, Version = version };
                    Debug.Log($"[Update] version {version} downloaded");
                }
                catch (Exception e) { next = Failed("download", version, e); }
                Interlocked.Exchange(ref busy, 0);
                status = next;
            });
        }

        public bool ApplyAndRestart()
        {
            var info = found;
            if (info == null || status.Stage != UpdateStage.Restarting) return false;
            try
            {
                // Velopack's updater waits for this process to end, applies the update and starts the new version; on
                // Windows through the start program, which starts it without asking (VELOPACK_RESTART).
                appImage?.CopyUpdater();
                manager.WaitExitThenApplyUpdates(info.TargetFullRelease, false, true, null);
                return true;
            }
            catch (Exception e)
            {
                status = Failed("apply", info.TargetFullRelease.Version.ToString(), e);
                return false;
            }
        }

        /// <summary>
        /// The check's requests (the release list, each release's releases file) give up after a minute instead of
        /// Velopack's 30, so a hanging connection ends in "no connection" (owner's choice, 21.12.2026). Downloading the
        /// package keeps Velopack's limit: it may take long on a slow line.
        /// </summary>
        sealed class QuickChecks : HttpClientFileDownloader
        {
            const double Minutes = 1;

            public override Task<byte[]> DownloadBytes(string url, IDictionary<string, string> headers, double timeout) =>
                base.DownloadBytes(url, headers, Math.Min(timeout, Minutes));

            public override Task<string> DownloadString(string url, IDictionary<string, string> headers, double timeout) =>
                base.DownloadString(url, headers, Math.Min(timeout, Minutes));
        }

        /// <summary>Velopack's manager, on macOS with a lock of its own on the package folder: Velopack's fails there for every eighth path length (MacUpdateLock).</summary>
        sealed class Manager : UpdateManager
        {
            public Manager(IUpdateSource source, UpdateOptions options, IVelopackLocator locator) : base(source, options, locator) { }
            public Manager(string feed, UpdateOptions options, IVelopackLocator locator) : base(feed, options, locator) { }

            protected override Task<IDisposable> AcquireUpdateLock() => Locator is OsxVelopackLocator && Locator.PackagesDir != null
                ? Task.FromResult<IDisposable>(new MacUpdateLock(Locator.PackagesDir))
                : base.AcquireUpdateLock();
        }

        /// <summary>
        /// Linux: Velopack's updater (UpdateNix) lies in the AppImage, which is mounted only while the program runs. Started
        /// from there it lost its own file when the program quit and stopped while applying (thor, 21.12.2026: the log ends
        /// at "Loading bundle", the AppImage stayed the old version). So it runs from a copy in the user's cache folder,
        /// in the AppImage's layout (UpdaterCopy); it is told the AppImage's path and the packages' folder.
        /// </summary>
        sealed class AppImageLocator : LinuxVelopackLocator
        {
            string copy;

            public AppImageLocator() : base(null, null) { }

            public override string UpdateExePath => copy ?? base.UpdateExePath;

            public void CopyUpdater()
            {
                string from = base.UpdateExePath;
                if (from == null) throw new InvalidOperationException("Velopack's updater isn't in this AppImage");
                string to = UpdaterCopy.Make(from, UpdaterCopy.Folder(Environment.GetEnvironmentVariable("XDG_CACHE_HOME"),
                                                                       Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)));
                using (var chmod = System.Diagnostics.Process.Start(new ProcessStartInfo("chmod", $"700 \"{to}\"") { UseShellExecute = false }))
                {
                    chmod.WaitForExit();
                    if (chmod.ExitCode != 0) throw new IOException($"chmod 700 {to} failed with {chmod.ExitCode}");
                }
                copy = to;
                Debug.Log($"[Update] Velopack's updater runs from {to}");
            }
        }

        /// <summary>
        /// macOS: Velopack's own messages (where it found the app, the updater it starts) in the player's log, besides its
        /// file ~/Library/Logs/velopack_DreamForge.log; without the bundle it says so here.
        /// </summary>
        sealed class UnityLog : IVelopackLogger
        {
            public void Log(VelopackLogLevel level, string message, Exception exception)
            {
                if (level < VelopackLogLevel.Information) return;
                string line = $"[Update] Velopack: {message}{(exception != null ? ": " + exception.Message : "")}";
                if (level >= VelopackLogLevel.Warning) Debug.LogWarning(line);
                else Debug.Log(line);
            }
        }

        /// <summary>The Failed state after <paramref name="step"/>; <paramref name="version"/> is set when the newer version was already found (download, apply), so the line offers Update again.</summary>
        static UpdateStatus Failed(string step, string version, Exception e)
        {
            Debug.LogWarning($"[Update] {step} failed: {e}");
            return new UpdateStatus { Stage = UpdateStage.Failed, Version = version, Problem = Short(e) };
        }

        /// <summary>The line's reason: "no connection" when the network failed, else the innermost message, short.</summary>
        static BothLanguages Short(Exception e)
        {
            for (var x = e; x != null; x = x.InnerException)
                if (x is HttpRequestException || x is WebException || x is SocketException || x is TaskCanceledException) return new BothLanguages("no connection", "keine Verbindung");
            var inner = e;
            while (inner.InnerException != null) inner = inner.InnerException;
            string message = inner.Message.Split('\n')[0].Trim();
            return BothLanguages.Same(message.Length <= 120 ? message : message.Substring(0, 117) + "...");
        }
    }
}
