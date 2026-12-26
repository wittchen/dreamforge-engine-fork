// SPDX-License-Identifier: GPL-3.0-only
// One run of "Get HD pictures" in the game list: load the package, then make the pictures from it and the original
// (docs/hd-textures.md, "Ready-made pictures"); or of "Get German texts" (docs/translation.md, "The package"), which goes
// the same way. Off the main thread; the tile draws Now. Unity-free, so the tests compile it.
using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using DreamForge.Core;
using DreamForge.Settings;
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
        public BothLanguages Problem;
        /// <summary>Done: what is in the HD folder now; null for the German texts, which are there then.</summary>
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
        public static HdPicturesJob Start(string key, HdPackageInfo package, string hdFolder, HdDownload download, Action<string> log, Func<string, string> resFile = null) =>
            Start(key, package, hdFolder, download, log, (job, file) =>
            {
                var result = HdInstall.Unpack(file, package, key, hdFolder, (n, all) => job.now = new HdPicturesView { Stage = HdStage.Writing, Done = n, Total = all }, job.cancel.Token, resFile);
                log($"{key}: {result.Written} pictures written, {result.Kept} there already, {result.NotMatching} don't fit this copy of the game");
                return HdInstall.Look(hdFolder, package, key);
            });

        /// <summary>Starts a run that puts the German texts of the game <paramref name="key"/> into <paramref name="folder"/> (DataPaths.GermanFolder).</summary>
        public static HdPicturesJob StartTexts(string key, PackageInfo package, string folder, HdDownload download, Action<string> log, Func<string, string> resFile = null) =>
            Start(key, package, folder, download, log, (job, file) =>
            {
                var problem = TextInstall.Install(file, package, key, folder, job.cancel.Token, resFile);
                if (problem != null) throw new HdDownloadFailed(problem);
                log($"{key}: German texts in place");
                return null;
            });

        /// <summary><paramref name="unpack"/> gets the loaded package's file and gives the status for <see cref="HdPicturesView.Status"/>.</summary>
        static HdPicturesJob Start(string key, PackageInfo package, string folder, HdDownload download, Action<string> log, Func<HdPicturesJob, string, HdPicturesStatus> unpack)
        {
            var job = new HdPicturesJob { now = new HdPicturesView { Stage = HdStage.Loading, Total = package.Size } };
            job.Ended = Task.Run(async () =>
            {
                HdPicturesView end;
                try
                {
                    log($"{key}: loading {package.File} ({package.Release}) into {folder}");
                    string file = await download.Get(package, folder, n => job.now = new HdPicturesView { Stage = HdStage.Loading, Done = n, Total = package.Size }, job.cancel.Token).ConfigureAwait(false);
                    var status = unpack(job, file);
                    try { File.Delete(file); }   // what was in it is there all the same
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { log($"{key}: the package stays in its folder: {e.Message}"); }
                    end = new HdPicturesView { Stage = HdStage.Done, Status = status };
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
        static BothLanguages Problem(Exception e)
        {
            if (e is HdDownloadFailed failed) return failed.Problem;
            if (e is UnauthorizedAccessException) return new BothLanguages("no permission to write to the folder next to the game.", "kein Schreibrecht im Ordner neben dem Spiel.");
            // The disk is full: Windows' two codes, which Unity's runtime also gives elsewhere, and the bare ENOSPC of .NET on Unix.
            int code = e.HResult & 0xFFFF;
            if (e is IOException && (code == 112 || code == 39 || code == 28)) return new BothLanguages("the disk is full. What is there already is kept.", "die Platte ist voll. Was schon da ist, bleibt.");
            string message = e.Message.Split('\n')[0].Trim();
            return BothLanguages.Same(message.Length <= 70 ? message : message.Substring(0, 67) + "...");
        }

        // ---- the tile's line ----

        /// <summary>The line above the button, in the program's language: the package's size, how far a run is, or how it ended.</summary>
        public static string Line(HdPicturesView view, HdPicturesStatus status, HdPackageInfo package)
        {
            switch (view?.Stage)
            {
                case HdStage.Loading: return ProgramText.In($"HD pictures: {Megabytes(view.Done)} of {Megabytes(package.Size)} MB", $"HD-Bilder: {Megabytes(view.Done)} von {Megabytes(package.Size)} MB");
                case HdStage.Writing: return ProgramText.In($"HD pictures: writing {Number(view.Done)} of {Number(view.Total)}", $"HD-Bilder: {Number(view.Done)} von {Number(view.Total)} geschrieben");
                case HdStage.Failed: return ProgramText.In("HD pictures: ", "HD-Bilder: ") + ProgramText.In(view.Problem);
            }
            if (!status.InPlace) return ProgramText.In($"HD pictures: {Megabytes(package.Size)} MB to download", $"HD-Bilder: {Megabytes(package.Size)} MB zum Herunterladen");
            if (status.NotMatching == 0) return ProgramText.In("HD pictures are in place", "HD-Bilder sind da");
            if (status.NotMatching >= status.Pictures) return ProgramText.In("HD pictures: none fits this edition of the game", "HD-Bilder: keines passt zu dieser Ausgabe des Spiels");
            return ProgramText.In($"HD pictures are in place; {Number(status.NotMatching)} of {Number(status.Pictures)} don't fit this edition of the game",
                                  $"HD-Bilder sind da; {Number(status.NotMatching)} von {Number(status.Pictures)} passen nicht zu dieser Ausgabe des Spiels");
        }

        /// <summary>The line of the German texts: what they are, or how a run goes or ended. No megabytes: a package is a fraction of one.</summary>
        public static string TextsLine(HdPicturesView view)
        {
            switch (view?.Stage)
            {
                case HdStage.Loading: return ProgramText.In("German texts: loading …", "Deutsche Texte werden geladen …");
                case HdStage.Failed: return ProgramText.In("German texts: ", "Deutsche Texte: ") + ProgramText.In(view.Problem);
                case HdStage.Done: return ProgramText.In("German texts are in place", "Deutsche Texte sind da");
            }
            return ProgramText.In("German texts: an unofficial translation", "Deutsche Texte: inoffizielle Übersetzung");      // one line: under that of the HD pictures there is no room for two
        }

        const long Mb = 1024 * 1024;
        static long Megabytes(long bytes) => (bytes + Mb - 1) / Mb;
        static string Number(long n)
        {
            string s = n.ToString("N0", CultureInfo.InvariantCulture);
            return ProgramText.In(s, s.Replace(',', '.'));
        }
    }
}
