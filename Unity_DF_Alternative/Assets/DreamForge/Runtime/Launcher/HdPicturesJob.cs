// SPDX-License-Identifier: GPL-3.0-only
// One run of "Get HD pictures" in the game list: load the package, then make the pictures from it and the original
// (docs/hd-textures.md, "Ready-made pictures"). Off the main thread; the tile draws Now. Unity-free, so the tests compile it.
using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Launcher
{
    public enum HdStage
    {
        Loading,
        Writing,
        /// <summary>Stopped by the player: offered again, and it goes on where it stopped.</summary>
        Cancelled,
        Failed,
        Done,
    }

    /// <summary>One look at a run. A new object for each change, so the screen never sees half of one.</summary>
    public sealed class HdPicturesView
    {
        public HdStage Stage;
        /// <summary>Loading: bytes here and in all. Writing: pictures done and in all.</summary>
        public long Done, Total;
        /// <summary>Failed: why, for the tile.</summary>
        public string Problem;
        /// <summary>Done: what is in the HD folder now.</summary>
        public HdPicturesStatus Status;
    }

    [NotOriginal(NotOriginalKind.Addition, "HD pictures the player can load; the original has only its own art")]
    public sealed class HdPicturesJob
    {
        readonly CancellationTokenSource cancel = new CancellationTokenSource();
        volatile HdPicturesView now;

        public HdPicturesView Now => now;
        public bool Running => now.Stage == HdStage.Loading || now.Stage == HdStage.Writing;
        public void Cancel() => cancel.Cancel();
        /// <summary>Ends with the run, never with an exception.</summary>
        public Task Ended { get; private set; }

        /// <summary>Starts a run for the game <paramref name="key"/> into <paramref name="hdFolder"/>; <paramref name="log"/> may be called from any thread.</summary>
        public static HdPicturesJob Start(string key, HdPackageInfo package, string hdFolder, HdDownload download, Action<string> log, Func<string, string> resFile = null)
        {
            var job = new HdPicturesJob { now = new HdPicturesView { Stage = HdStage.Loading, Total = package.Size } };
            job.Ended = Task.Run(async () =>
            {
                HdPicturesView end;
                try
                {
                    log($"{key}: loading {package.File} ({package.Release}) into {hdFolder}");
                    string file = await download.Get(package, hdFolder, n => job.now = new HdPicturesView { Stage = HdStage.Loading, Done = n, Total = package.Size }, job.cancel.Token).ConfigureAwait(false);
                    var result = HdInstall.Unpack(file, package, key, hdFolder, (n, all) => job.now = new HdPicturesView { Stage = HdStage.Writing, Done = n, Total = all }, job.cancel.Token, resFile);
                    try { File.Delete(file); }   // the pictures are there all the same
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { log($"{key}: the package stays in the HD folder: {e.Message}"); }
                    log($"{key}: {result.Written} pictures written, {result.Kept} there already, {result.NotMatching} don't fit this copy of the game");
                    end = new HdPicturesView { Stage = HdStage.Done, Status = HdInstall.Look(hdFolder, package, key) };
                }
                catch (OperationCanceledException)
                {
                    log($"{key}: stopped");
                    end = new HdPicturesView { Stage = HdStage.Cancelled };
                }
                catch (Exception e)
                {
                    log($"{key}: failed: {e}");
                    end = new HdPicturesView { Stage = HdStage.Failed, Problem = Problem(e) };
                }
                job.now = end;
            });
            return job;
        }

        /// <summary>The tile's words for what went wrong; the log has the rest.</summary>
        static string Problem(Exception e)
        {
            if (e is HdDownloadFailed) return e.Message;
            if (e is UnauthorizedAccessException) return "no permission to write to the HD folder next to the game.";
            // The disk is full: Windows' two codes, which Unity's runtime also gives elsewhere, and the bare ENOSPC of .NET on Unix.
            int code = e.HResult & 0xFFFF;
            if (e is IOException && (code == 112 || code == 39 || code == 28)) return "the disk is full. What is there already is kept.";
            string message = e.Message.Split('\n')[0].Trim();
            return message.Length <= 70 ? message : message.Substring(0, 67) + "...";
        }

        // ---- the tile's line ----

        /// <summary>The line above the button: the package's size, how far a run is, or how it ended.</summary>
        public static string Line(HdPicturesView view, HdPicturesStatus status, HdPackageInfo package)
        {
            switch (view?.Stage)
            {
                case HdStage.Loading: return $"HD pictures: {Megabytes(view.Done)} of {Megabytes(package.Size)} MB";
                case HdStage.Writing: return $"HD pictures: writing {Number(view.Done)} of {Number(view.Total)}";
                case HdStage.Failed: return "HD pictures: " + view.Problem;
            }
            if (!status.InPlace) return $"HD pictures: {Megabytes(package.Size)} MB to download";
            if (status.NotMatching == 0) return "HD pictures are in place";
            if (status.NotMatching >= status.Pictures) return "HD pictures: none fits this edition of the game";
            return $"HD pictures are in place; {Number(status.NotMatching)} of {Number(status.Pictures)} don't fit this edition of the game";
        }

        const long Mb = 1024 * 1024;
        static long Megabytes(long bytes) => (bytes + Mb - 1) / Mb;
        static string Number(long n) => n.ToString("N0", CultureInfo.InvariantCulture);
    }
}
