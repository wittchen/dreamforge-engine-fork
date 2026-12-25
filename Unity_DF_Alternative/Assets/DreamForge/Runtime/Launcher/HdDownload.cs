// SPDX-License-Identifier: GPL-3.0-only
// Loads a game's HD package from the fork's GitHub release, only on the player's click (docs/distribution.md, "HD pictures").
// Unity-free: the tests compile it against a server of their own.
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Launcher
{
    /// <summary>The package couldn't be loaded; the message is the sentence for the player.</summary>
    public sealed class HdDownloadFailed : Exception
    {
        public HdDownloadFailed(string message, Exception inner = null) : base(message, inner) { }
    }

    [NotOriginal(NotOriginalKind.Addition, "HD pictures the player can load; the original has only its own art")]
    public sealed class HdDownload
    {
        const string Releases = "https://github.com/wittchen/dreamforge-engine-fork/releases/download/";
        public const string NoConnection = "no connection to GitHub. What is there already is kept.";
        public const string NotThePackage = "what came back isn't the package. Try again later.";
        const string NoFolder = "the HD folder can't be made or reached.";
        const string Damaged = "the package arrived damaged and was thrown away.";

        readonly string releases;
        readonly TimeSpan patience;

        /// <summary><paramref name="releases"/>: the address the release's tag and file name are added to; <paramref name="patience"/>: how long the server may stay silent (default a minute).</summary>
        public HdDownload(string releases = Releases, TimeSpan? patience = null)
        {
            this.releases = releases;
            this.patience = patience ?? TimeSpan.FromMinutes(1);
        }

        /// <summary>Where <see cref="Get"/> keeps the package, also a part of it after a stop.</summary>
        public static string PartFile(HdPackageInfo package, string folder) => Path.Combine(folder, package.File + ".part");

        /// <summary>
        /// Loads the package into <paramref name="folder"/>, going on where an earlier try stopped, and checks it. Gives the
        /// path of the whole, right file, which the caller deletes once it is unpacked. Throws <see cref="HdDownloadFailed"/>,
        /// OperationCanceledException, and what the disk throws.
        /// </summary>
        public async Task<string> Get(HdPackageInfo package, string folder, Action<long> progress, CancellationToken cancel)
        {
            try { Directory.CreateDirectory(folder); }
            catch (IOException e) { throw new HdDownloadFailed(NoFolder, e); }   // a link to a drive that isn't plugged in, for one
            string part = PartFile(package, folder);
            using (var file = new FileStream(part, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                if (file.Length > package.Size) file.SetLength(0);
                file.Position = file.Length;
                progress(file.Length);
                if (file.Length < package.Size) await Load(package, file, progress, cancel).ConfigureAwait(false);
                file.Flush();
                file.Position = 0;
                if (Sha256(file, cancel) == package.Sha256) return part;
            }
            File.Delete(part);
            throw new HdDownloadFailed(Damaged);
        }

        async Task Load(HdPackageInfo package, FileStream file, Action<long> progress, CancellationToken cancel)
        {
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };   // a slow line may take long; silence is timed below
            using var request = new HttpRequestMessage(HttpMethod.Get, releases + package.Release + "/" + package.File);
            request.Headers.UserAgent.ParseAdd("DreamForge");
            if (file.Length > 0) request.Headers.Range = new RangeHeaderValue(file.Length, null);
            using var answer = await FromNet(http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel), cancel).ConfigureAwait(false);
            if (answer.StatusCode == HttpStatusCode.NotFound) throw new HdDownloadFailed("the package isn't on GitHub (any more).");
            // Asked to go on, a server may still send everything: then from the start.
            var range = answer.Content.Headers.ContentRange;
            bool goesOn = answer.StatusCode == HttpStatusCode.PartialContent && range?.From == file.Length;
            if (!goesOn)
            {
                if (answer.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable || answer.StatusCode == HttpStatusCode.PartialContent)
                {
                    file.SetLength(0);   // what is here doesn't belong to what is there
                    throw new HdDownloadFailed(Damaged);
                }
                if (answer.StatusCode != HttpStatusCode.OK) throw new HdDownloadFailed($"GitHub answered with error {(int)answer.StatusCode}. Try again later.");
                // A page of some computer in between (a login, a proxy) must not cost the part that is here. A page may name no length, and a proxy may drop the package's.
                var head = answer.Content.Headers;
                if (head.ContentLength is long length ? length != package.Size : head.ContentType?.MediaType?.StartsWith("text/", StringComparison.Ordinal) == true) throw new HdDownloadFailed(NotThePackage);
                file.SetLength(0);
            }
            using var body = await FromNet(answer.Content.ReadAsStreamAsync(), cancel).ConfigureAwait(false);
            var buffer = new byte[1 << 16];
            while (file.Length < package.Size)
            {
                int n = await FromNet(body.ReadAsync(buffer, 0, (int)Math.Min(buffer.Length, package.Size - file.Length), cancel), cancel).ConfigureAwait(false);
                if (n <= 0) throw new HdDownloadFailed(NoConnection);
                file.Write(buffer, 0, n);
                progress(file.Length);
            }
        }

        /// <summary>Waits for one answer from the network, not longer than <see cref="patience"/>; whatever goes wrong there is "no connection", so that the disk's errors stay apart.</summary>
        async Task<T> FromNet<T>(Task<T> work, CancellationToken cancel)
        {
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                if (await Task.WhenAny(work, Task.Delay(patience, stop.Token)).ConfigureAwait(false) != work)
                {
                    _ = work.ContinueWith(w => w.Exception, TaskContinuationOptions.OnlyOnFaulted);   // it ends when the request is disposed
                    cancel.ThrowIfCancellationRequested();
                    throw new HdDownloadFailed(NoConnection);
                }
                stop.Cancel();
            }
            try { return await work.ConfigureAwait(false); }
            catch (Exception e)
            {
                cancel.ThrowIfCancellationRequested();
                throw new HdDownloadFailed(NoConnection, e);
            }
        }

        static string Sha256(Stream file, CancellationToken cancel)
        {
#pragma warning disable SYSLIB0021   // .NET would rather have SHA256.Create(), which in Unity finds the class by reflection (HdPackage)
            using var sha = new SHA256Managed();
#pragma warning restore SYSLIB0021
            var buffer = new byte[1 << 20];
            for (int n; (n = file.Read(buffer, 0, buffer.Length)) > 0;)
            {
                cancel.ThrowIfCancellationRequested();
                sha.TransformBlock(buffer, 0, n, null, 0);
            }
            sha.TransformFinalBlock(buffer, 0, 0);
            var hex = new StringBuilder(64);
            foreach (byte b in sha.Hash) hex.Append(b.ToString("x2"));
            return hex.ToString();
        }
    }
}
