// SPDX-License-Identifier: GPL-3.0-only
// The HD package (Formats.HdPackage), its unpacking (Simulation.HdInstall) and its download (Launcher.HdDownload), on
// made-up pictures, a made-up RES file and a server of the test's own.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using DreamForge.Formats;
using DreamForge.HdPackageTool;
using DreamForge.Launcher;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.HdPackages
{
    public class HdPackageTests
    {
        const string Key = "game";
        string root, hd, res4;
        byte[][] originals;
        (string Name, int W, int H, byte[] Rgba)[] pictures;
        byte[] package;
        HdPackageInfo info;

        [SetUp]
        public void MakePackage()
        {
            root = Path.Combine(Path.GetTempPath(), "dreamforge-hd-" + Guid.NewGuid().ToString("N"));
            hd = Path.Combine(root, "game_hd");
            res4 = Path.Combine(root, "RES4");
            Directory.CreateDirectory(root);
            originals = Enumerable.Range(0, 4).Select(i => Encoding.ASCII.GetBytes($"original entry {i}")).ToArray();
            WriteRes(originals);

            // Red left, green right, the middle transparent; one of more than 256 colours; one with a half-transparent point.
            var cut = Picture(9, 3, (x, y) => x < 2 ? (200, 10, 10, 255) : x > 6 ? (10, 200, 10, 255) : (1, 2, 3, 0));
            var many = Picture(20, 20, (x, y) => (x * 12, y * 12, 7, x == 0 ? 0 : 255));
            var half = Picture(2, 1, (x, y) => (50, 60, 70, x == 0 ? 128 : 255));
            pictures = new[] { ("1.png", 9, 3, cut), ("2_0.png", 20, 20, many), ("2_1.png", 2, 1, half), ("3_p15.png", 9, 3, cut) };
            package = Package(pictures);
            info = new HdPackageInfo { Release = "hd-1", File = "game.dfhd", Size = package.Length, Sha256 = Convert.ToHexStringLower(SHA256.HashData(package)), Pictures = pictures.Length };
        }

        [TearDown]
        public void Clean() => Directory.Delete(root, true);

        static byte[] Picture(int w, int h, Func<int, int, (int R, int G, int B, int A)> at)
        {
            var o = new List<byte>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) { var (r, g, b, a) = at(x, y); o.AddRange(new[] { (byte)r, (byte)g, (byte)b, (byte)a }); }
            return o.ToArray();
        }

        void WriteRes(byte[][] entries)
        {
            using var w = new BinaryWriter(File.Create(res4));
            w.Write(entries.Length);
            int at = 4 + 4 * entries.Length;
            foreach (var e in entries) { w.Write(at); at += e.Length; }
            foreach (var e in entries) w.Write(e);
        }

        byte[] Package(IEnumerable<(string Name, int W, int H, byte[] Rgba)> from)
        {
            using var ms = new MemoryStream();
            HdPackage.Write(ms, Key, "whose work\nthis is", from.Select(p =>
            {
                Assert.That(HdPackage.IsPictureName(p.Name, out int entry), Is.True);
                return HdPackage.Lock(Key, 4, p.Name, HdPicture.FromRgba(p.W, p.H, p.Rgba), originals[entry]);
            }));
            return ms.ToArray();
        }

        HdUnpackResult Unpack(byte[] bytes)
        {
            string file = Path.Combine(root, "game.dfhd");
            File.WriteAllBytes(file, bytes);
            return HdInstall.Unpack(file, info, Key, hd, resFile: name => name == "RES4" ? res4 : null);
        }

        string[] FilesInHd() => Directory.Exists(hd)
            ? Directory.GetFiles(hd, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(hd, f).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal).ToArray()
            : Array.Empty<string>();

        // ---- the package ----

        [Test]
        public void EveryPictureComesOutAsItWentIn()
        {
            var result = Unpack(package);
            Assert.That((result.Written, result.Kept, result.NotMatching), Is.EqualTo((4, 0, 0)));
            foreach (var p in pictures)
            {
                byte[] after = PngReader.Rgba(File.ReadAllBytes(Path.Combine(hd, "RES4", p.Name)), out int w, out int h);
                Assert.That((w, h), Is.EqualTo((p.W, p.H)), p.Name);
                for (int i = 0; i < after.Length; i += 4)
                {
                    Assert.That(after[i + 3], Is.EqualTo(p.Rgba[i + 3]), $"{p.Name}: alpha of point {i / 4}");
                    if (after[i + 3] != 0) Assert.That(after.Skip(i).Take(3), Is.EqualTo(p.Rgba.Skip(i).Take(3)), $"{p.Name}: point {i / 4}");
                }
            }
            // Under the gap lies the colour of the nearer side, not the one that lay there and not black.
            byte[] cut = PngReader.Rgba(File.ReadAllBytes(Path.Combine(hd, "RES4", "1.png")), out _, out _);
            Assert.That(cut.Skip(2 * 4).Take(3), Is.EqualTo(new byte[] { 200, 10, 10 }));
            Assert.That(cut.Skip(6 * 4).Take(3), Is.EqualTo(new byte[] { 10, 200, 10 }));
            Assert.That(HdInstall.Look(hd, info).InPlace, Is.True);
            Assert.That(File.ReadAllText(Path.Combine(hd, HdInstall.NoteName)), Does.StartWith("# whose work\n# this is\n"));
        }

        [Test]
        public void TheSamePicturesGiveTheSameBytes() => Assert.That(Package(pictures.Reverse()), Is.EqualTo(package));

        /// <summary>A package as the released ones (hd-1) were locked: a change to the lock would close them all.</summary>
        [Test]
        public void AReleasedPackageStillOpens()
        {
            var result = Unpack(Convert.FromBase64String("REZIRFBBQ0sBAAMAAABvbGQEAAAAZ2FtZQEAAAAEBQAAADEucG5nMwAAAAAAAABQAAAAqY19OGKGm75kqk+3IannocLzmXLkse6mNC/qXW+UlwYlYhVgj5+NRGZ75zL5WUTzXQEIfaW4lo+e40e1sj9rlif/5rPIqeW+yuIDu5MMw/8="));
            Assert.That(result.Written, Is.EqualTo(1));
        }

        [Test]
        public void AnotherOriginalOpensNothing()
        {
            var other = originals.Select(o => (byte[])o.Clone()).ToArray();
            other[2][5] ^= 1;
            WriteRes(other);
            var result = Unpack(package);
            Assert.That((result.Written, result.NotMatching), Is.EqualTo((2, 2)));
            Assert.That(FilesInHd(), Is.EqualTo(new[] { "RES4/1.png", "RES4/3_p15.png", HdInstall.NoteName }));
            var status = HdInstall.Look(hd, info);
            Assert.That((status.InPlace, status.NotMatching), Is.EqualTo((true, 2)), "what can't fit isn't offered again");
            File.Delete(Path.Combine(hd, "RES4", "1.png"));
            Assert.That(HdInstall.Look(hd, info).InPlace, Is.False, "a missing picture is");
        }

        /// <summary>Made with the German edition alone, the pictures are offered again once the English one is there, which fits them all.</summary>
        [Test]
        public void WhatDidNotFitAnotherEditionIsOfferedAgain()
        {
            string dataPath = Path.Combine(root, "data-path.txt"), file = Path.Combine(root, "game.dfhd");
            string german = Path.Combine(root, "de"), english = Path.Combine(root, "en");
            Directory.CreateDirectory(german);
            Directory.CreateDirectory(english);
            File.Copy(res4, Path.Combine(english, "RES4"));
            originals[2][5] ^= 1;
            WriteRes(originals);
            File.Copy(res4, Path.Combine(german, "RES4"));
            File.WriteAllBytes(file, package);
            DataPaths.HostCandidates = new[] { dataPath };
            try
            {
                File.WriteAllText(dataPath, $"game-de.install = {german}\n");
                Assert.That(HdInstall.Unpack(file, info, Key, hd).NotMatching, Is.EqualTo(2));
                Assert.That(HdInstall.Look(hd, info, Key).InPlace, Is.True, "nothing more fits the German edition");
                File.AppendAllText(dataPath, $"game.install = {english}\n");
                Assert.That(HdInstall.Look(hd, info, Key).InPlace, Is.False, "the English one has the originals of the rest");
                Assert.That(HdInstall.Unpack(file, info, Key, hd).Written, Is.EqualTo(2));
                var status = HdInstall.Look(hd, info, Key);
                Assert.That((status.InPlace, status.NotMatching), Is.EqualTo((true, 0)));
            }
            finally { DataPaths.HostCandidates = Array.Empty<string>(); }
        }

        [Test]
        public void AChangedPictureIsLeftOut()
        {
            package[^1] ^= 1;   // in the last picture
            var result = Unpack(package);
            Assert.That((result.Written, result.NotMatching), Is.EqualTo((3, 1)));
            Assert.That(FilesInHd(), Has.No.Member("RES4/3_p15.png"));
        }

        [Test]
        public void AFileThatIsThereStays()
        {
            Directory.CreateDirectory(Path.Combine(hd, "RES4"));
            string own = Path.Combine(hd, "RES4", "1.png");
            File.WriteAllText(own, "the player's own");
            var result = Unpack(package);
            Assert.That((result.Written, result.Kept), Is.EqualTo((3, 1)));
            Assert.That(File.ReadAllText(own), Is.EqualTo("the player's own"));
        }

        [Test]
        public void AnEmptyFileCountsAsMissing()
        {
            Unpack(package);
            string cutOff = Path.Combine(hd, "RES4", "1.png");
            File.WriteAllBytes(cutOff, Array.Empty<byte>());
            Assert.That(HdInstall.Look(hd, info).InPlace, Is.False);
            var result = Unpack(package);
            Assert.That((result.Written, result.Kept), Is.EqualTo((1, 3)));
            Assert.That(new FileInfo(cutOff).Length, Is.GreaterThan(0));
        }

        [Test]
        public void AStoppedRunIsOfferedAgainWhateverElseIsThere()
        {
            Directory.CreateDirectory(Path.Combine(hd, "RES0"));
            for (int i = 0; i < pictures.Length; i++) File.WriteAllText(Path.Combine(hd, "RES0", $"{i}.png"), "the player's own");
            Assert.That(HdInstall.Look(hd, info).InPlace, Is.True, "as many as the package holds");
            File.WriteAllBytes(HdDownload.PartFile(info, hd), package);
            Assert.That(HdInstall.Look(hd, info).InPlace, Is.False, "the package is still there");
            Unpack(package);
            Assert.That(HdInstall.Look(hd, info).InPlace, Is.True, "unpacked, and only the package couldn't be deleted");
        }

        // Each as long as "2_1.png", whose place it takes in the directory of a whole package.
        [TestCase("../1.pn")]
        [TestCase("..\\.png")]
        [TestCase("/01.png")]
        [TestCase("21.png\n")]
        [TestCase("021.png")]
        [TestCase("2_1.pnG")]
        public void ANameThatIsNoPicturesIsRefused(string name)
        {
            byte[] bad = Package(new[] { pictures[2] });
            Encoding.ASCII.GetBytes(name).CopyTo(bad, bad.AsSpan().IndexOf(Encoding.ASCII.GetBytes("2_1.png")));
            Assert.That(() => Unpack(bad), Throws.InstanceOf<InvalidDataException>());
            Assert.That(FilesInHd(), Is.Empty);
        }

        [Test]
        public void AShortenedPackageIsRefused()
        {
            Assert.That(() => Unpack(package[..60]), Throws.InstanceOf<InvalidDataException>());
            Assert.That(() => Unpack(package[..^1]), Throws.InstanceOf<InvalidDataException>());
            Assert.That(FilesInHd(), Is.Empty);
        }

        // ---- the download ----

        /// <summary>Answers one request after another with <paramref name="answer"/>(range start or -1): status line and headers, and the bytes, after which it hangs up.</summary>
        internal sealed class Server : IDisposable
        {
            readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            public readonly List<string> Requests = new List<string>();
            public string Address => $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";

            public Server(Func<int, (string Head, byte[] Body)> answer)
            {
                listener.Start();
                _ = Task.Run(async () =>
                {
                    while (true)
                    {
                        using var client = await listener.AcceptTcpClientAsync();
                        using var stream = client.GetStream();
                        using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true);
                        string request = await reader.ReadLineAsync(), line;
                        int from = -1;
                        while (!string.IsNullOrEmpty(line = await reader.ReadLineAsync()))
                            if (line.StartsWith("Range: bytes=")) from = int.Parse(line["Range: bytes=".Length..].TrimEnd('-'));
                        lock (Requests) Requests.Add($"{request.Split(' ')[1]} {from}");
                        var (head, body) = answer(from);
                        if (head == null) { await Task.Delay(Timeout.Infinite); return; }   // never answers
                        await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {head}\r\nConnection: close\r\n\r\n"));
                        await stream.WriteAsync(body);
                    }
                });
            }

            public void Dispose() => listener.Stop();
        }

        (string, byte[]) Whole(int from) => from < 0
            ? ($"200 OK\r\nContent-Length: {package.Length}", package)
            : ($"206 Partial Content\r\nContent-Length: {package.Length - from}\r\nContent-Range: bytes {from}-{package.Length - 1}/{package.Length}", package[from..]);

        HdPicturesView Run(Server server, double patience = 20)
        {
            var job = HdPicturesJob.Start(Key, info, hd, new HdDownload(server.Address, TimeSpan.FromSeconds(patience)), _ => { }, name => name == "RES4" ? res4 : null);
            Assert.That(job.Ended.Wait(30000), Is.True, "the run ends");
            return job.Now;
        }

        [Test]
        public void ABrokenDownloadGoesOnWhereItStopped()
        {
            bool first = true;
            using var server = new Server(from =>
            {
                if (!first) return Whole(from);
                first = false;
                return (Whole(-1).Item1, package[..100]);
            });
            var view = Run(server);
            Assert.That((view.Stage, view.Problem), Is.EqualTo((HdStage.Failed, HdDownload.NoConnection)));
            Assert.That(File.ReadAllBytes(HdDownload.PartFile(info, hd)), Is.EqualTo(package[..100]));
            view = Run(server);
            Assert.That(view.Stage, Is.EqualTo(HdStage.Done), view.Problem?.English);
            Assert.That(server.Requests, Is.EqualTo(new[] { "/hd-1/game.dfhd -1", "/hd-1/game.dfhd 100" }));
            Assert.That(FilesInHd(), Is.EqualTo(new[] { "RES4/1.png", "RES4/2_0.png", "RES4/2_1.png", "RES4/3_p15.png", HdInstall.NoteName }), "the package itself is gone");
        }

        [Test]
        public void AServerThatStartsOverIsTakenFromTheStart([Values] bool namesTheLength)
        {
            Directory.CreateDirectory(hd);
            File.WriteAllBytes(HdDownload.PartFile(info, hd), package[..100]);
            using var server = new Server(_ => namesTheLength ? Whole(-1) : ("200 OK\r\nContent-Type: application/octet-stream", package));
            var view = Run(server);
            Assert.That(view.Stage, Is.EqualTo(HdStage.Done), view.Problem?.English);
        }

        [TestCase("\r\nContent-Length: 7")]
        [TestCase("\r\nContent-Type: text/html")]
        public void APageInsteadOfThePackageCostsNothing(string length)
        {
            Directory.CreateDirectory(hd);
            File.WriteAllBytes(HdDownload.PartFile(info, hd), package[..100]);
            using var server = new Server(_ => ("200 OK" + length, Encoding.ASCII.GetBytes("<html/>")));
            Assert.That(Run(server).Problem, Is.EqualTo(HdDownload.NotThePackage));
            Assert.That(File.ReadAllBytes(HdDownload.PartFile(info, hd)), Is.EqualTo(package[..100]));
        }

        [Test]
        public void ADamagedPackageIsNeverUnpacked()
        {
            byte[] damaged = (byte[])package.Clone();
            damaged[^1] ^= 1;
            using var server = new Server(_ => (Whole(-1).Item1, damaged));
            var view = Run(server);
            Assert.That(view.Stage, Is.EqualTo(HdStage.Failed));
            Assert.That(view.Problem.English, Does.Contain("damaged"));
            Assert.That(FilesInHd(), Is.Empty, "neither pictures nor the damaged file, which the next try would go on from");
        }

        [Test]
        public void WhatWentWrongIsSaid()
        {
            using (var gone = new Server(_ => ("404 Not Found\r\nContent-Length: 0", Array.Empty<byte>())))
                Assert.That(Run(gone).Problem.English, Does.Contain("isn't on GitHub"));
            using (var silent = new Server(_ => (null, null)))
                Assert.That(Run(silent, 0.3).Problem, Is.EqualTo(HdDownload.NoConnection));
        }
    }
}
