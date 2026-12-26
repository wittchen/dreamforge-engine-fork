// SPDX-License-Identifier: GPL-3.0-only
// The package of German texts (Formats.TextPackage), what it writes and when it is offered (Simulation.TextInstall), and
// its run in the game list (Launcher.HdPicturesJob.StartTexts), on made-up texts and made-up RES files.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using DreamForge.Formats;
using DreamForge.Launcher;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.HdPackages
{
    public class TextPackageTests
    {
        const string Key = "game";
        static readonly (int Res, int Entry)[] Locks = { (3, 1), (4, 0), (4, 2) };
        string root, folder, texts;
        byte[] german;

        [SetUp]
        public void MakeGame()
        {
            root = Path.Combine(Path.GetTempPath(), "dreamforge-texts-" + Guid.NewGuid().ToString("N"));
            folder = Path.Combine(root, "game_de");
            texts = Path.Combine(folder, GameTranslation.FileName);
            Directory.CreateDirectory(root);
            WriteRes("RES3");
            WriteRes("RES4");
            german = Encoding.UTF8.GetBytes("DreamForge texts 1 de game 1\nT\t1\t01234567\tEine Lampe glüht.\n");
        }

        [TearDown]
        public void Clean() => Directory.Delete(root, true);

        static byte[] Original(string res, int entry) => Encoding.ASCII.GetBytes($"{res}, original entry {entry}");

        void WriteRes(string res, int changed = -1)
        {
            using var w = new BinaryWriter(File.Create(Path.Combine(root, res)));
            var entries = Enumerable.Range(0, 3).Select(i => Original(res, i)).ToArray();
            if (changed >= 0) entries[changed][^1] ^= 1;
            w.Write(entries.Length);
            int at = 4 + 4 * entries.Length;
            foreach (var e in entries) { w.Write(at); at += e.Length; }
            foreach (var e in entries) w.Write(e);
        }

        string ResFile(string name) => File.Exists(Path.Combine(root, name)) ? Path.Combine(root, name) : null;

        static byte[] Package(byte[] texts) => TextPackage.Write(Key, "what this is", texts, Locks, Locks.Select(l => Original("RES" + l.Res, l.Entry)).ToArray());

        static PackageInfo Info(byte[] package) => new PackageInfo { Release = "texts-1", File = "game.dfde", Size = package.Length, Sha256 = Convert.ToHexStringLower(SHA256.HashData(package)) };

        string Install(byte[] package)
        {
            string file = Path.Combine(root, "game.dfde");
            File.WriteAllBytes(file, package);
            return TextInstall.Install(file, Info(package), Key, folder, resFile: ResFile)?.English;
        }

        string[] FilesInFolder() => Directory.Exists(folder) ? Directory.GetFiles(folder).Select(Path.GetFileName).OrderBy(f => f, StringComparer.Ordinal).ToArray() : Array.Empty<string>();

        [Test]
        public void TheTextsComeOutAsTheyWentIn()
        {
            byte[] package = Package(german);
            Assert.That(TextInstall.Due(folder, Info(package)), Is.True);
            Assert.That(Install(package), Is.Null);
            Assert.That(File.ReadAllBytes(texts), Is.EqualTo(german));
            Assert.That(FilesInFolder(), Is.EqualTo(new[] { TextInstall.NoteName, GameTranslation.FileName }));
            Assert.That(TextInstall.Due(folder, Info(package)), Is.False);
        }

        /// <summary>Each of the entries is needed, and the player hears what is wrong with their copy.</summary>
        [TestCase("RES3", 1, "differ")]
        [TestCase("RES4", 0, "differ")]
        [TestCase("RES4", 2, "differ")]
        [TestCase("RES3", -1, "has no RES3")]
        [TestCase("RES4", -2, "RES4 of your copy")]
        public void AnotherCopyOpensNothing(string res, int changed, string why)
        {
            if (changed >= 0) WriteRes(res, changed);
            else File.Delete(Path.Combine(root, res));
            if (changed == -2) File.WriteAllBytes(Path.Combine(root, res), new byte[] { 3, 0, 0, 0, 16, 0 });     // cut off
            Assert.That(Install(Package(german)), Does.Contain(why));
            Assert.That(FilesInFolder(), Is.Empty);
        }

        [Test]
        public void ADamagedPackageOpensNothing()
        {
            byte[] package = Package(german);
            for (int length = 0; length < package.Length; length++)
                Assert.That(() => Install(package[..length]), Throws.InstanceOf<InvalidDataException>(), $"cut off after {length} bytes");
            int locked = package.Length - 1;
            package[locked] ^= 1;
            Assert.That(Install(package), Is.Not.Null);
            Assert.That(FilesInFolder(), Is.Empty);
        }

        [Test]
        public void ThePlayersOwnTextsStay()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(texts, "the player's own");
            Assert.That(TextInstall.Due(folder, Info(Package(german))), Is.False, "never offered");
            Assert.That(Install(Package(german)), Is.Null);
            Assert.That(File.ReadAllText(texts), Is.EqualTo("the player's own"), "come while the package was loading");
            Assert.That(FilesInFolder(), Is.EqualTo(new[] { GameTranslation.FileName }));
        }

        [Test]
        public void ANewPackageReplacesOnlyWhatAnOlderOneWrote()
        {
            byte[] next = Package(Encoding.UTF8.GetBytes("the next texts"));
            Install(Package(german));
            Assert.That(TextInstall.Due(folder, Info(next)), Is.True);
            Install(next);
            Assert.That(File.ReadAllText(texts), Is.EqualTo("the next texts"));
            File.AppendAllText(texts, ", changed by the player");
            Assert.That(TextInstall.Due(folder, Info(Package(german))), Is.False);
        }

        [Test]
        public void ARunLoadsAndOpensThePackage()
        {
            byte[] package = Package(german);
            using var server = new HdPackageTests.Server(_ => ($"200 OK\r\nContent-Length: {package.Length}", package));
            HdPicturesView Run()
            {
                var job = HdPicturesJob.StartTexts(Key, Info(package), folder, new HdDownload(server.Address), _ => { }, ResFile);
                Assert.That(job.Ended.Wait(30000), Is.True, "the run ends");
                return job.Now;
            }
            File.Move(Path.Combine(root, "RES3"), Path.Combine(root, "away"));
            var view = Run();
            Assert.That((view.Stage, view.Problem?.English), Is.EqualTo((HdStage.Failed, "your copy of the game has no RES3.")));
            File.Move(Path.Combine(root, "away"), Path.Combine(root, "RES3"));
            view = Run();
            Assert.That(view.Stage, Is.EqualTo(HdStage.Done), view.Problem?.English);
            Assert.That(server.Requests, Is.EqualTo(new[] { "/texts-1/game.dfde -1" }), "loaded once; the second try had it");
            Assert.That(FilesInFolder(), Is.EqualTo(new[] { TextInstall.NoteName, GameTranslation.FileName }), "the package itself is gone");
        }
    }
}
