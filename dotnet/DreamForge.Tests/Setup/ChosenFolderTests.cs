// SPDX-License-Identifier: GPL-3.0-only
// The first-time setup from a folder the player chose (GameSetup.FromFolder with the game's program and the required
// files, FirstTimeSetup.InFolder): which game a folder holds, that an incomplete copy is refused, and the way through to
// data-path.txt.
using System;
using System.IO;
using System.Linq;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.Setup.TinyIso;

namespace DreamForge.Tests.Setup
{
    public class ChosenFolderTests
    {
        static readonly string[] Required = GameCheck.RequiredFiles;
        string root, target, dataPath;

        [SetUp]
        public void MakeRoot()
        {
            root = Path.Combine(Path.GetTempPath(), "dreamforge-chosen-" + Guid.NewGuid().ToString("N"));
            target = Path.Combine(root, "Engine");
            dataPath = Path.Combine(target, "data-path.txt");
            DataPaths.HostCandidates = new[] { dataPath };
        }

        [TearDown]
        public void RemoveRoot()
        {
            DataPaths.HostCandidates = Array.Empty<string>();
            Directory.Delete(root, true);
        }

        static SetupGame Game(string key, string program) => new SetupGame { Key = key, Title = key.ToUpperInvariant() + " Game", ProgramFile = program };

        // A game's folder as Steam or GOG has it: GAME/<NAME> with CODE.2, the game's program and installed; beside it a
        // CD image whose data folder holds RES9 and disc (no image when disc is null).
        string MakeGame(string name, string program, string[] installed, string[] disc = null)
        {
            string folder = Path.Combine(root, name);
            string install = Path.Combine(folder, "GAME", name.ToUpperInvariant());
            Directory.CreateDirectory(install);
            foreach (string f in new[] { "CODE.2", program }.Concat(installed)) File.WriteAllText(Path.Combine(install, f), "installed " + f);
            if (disc != null)
            {
                var files = new[] { "RES9" }.Concat(disc).Select(f => (Node)IsoFile(f, "disc " + f)).ToArray();
                File.WriteAllBytes(Path.Combine(folder, "game.iso"), Make(IsoDir("", IsoDir(name.ToUpperInvariant(), files))).Bytes);
            }
            return folder;
        }

        static GameSource From(SetupGame g, string folder) => GameSetup.FromFolder(g.Key, folder, g.SteamAppId, g.ProgramFile, Required);

        /// <summary>
        /// A folder holds the game whose program is in it, not every game with a CODE.2: another game's folder chosen
        /// is no copy of this one. A game that starts already is named and left as it is, and a folder without a game
        /// says so; in both cases nothing is to be set up.
        /// </summary>
        [Test]
        public void TellsTheGamesInAFolderApart()
        {
            var a = Game("a", "A.EXE");
            var b = Game("b", "B.EXE");
            string folderA = MakeGame("alpha", "A.EXE", Required);
            string folderB = MakeGame("beta", "B.EXE", Required);

            var inA = FirstTimeSetup.InFolder(new[] { (a, false), (b, false) }, folderA, From);
            Assert.That(inA.Found.Select(f => f.Game.Key), Is.EqualTo(new[] { "a" }));
            Assert.That(inA.Found[0].Source.InstallFolder, Is.EqualTo(Path.Combine(folderA, "GAME", "ALPHA")));
            Assert.That(inA.Message, Is.Null);

            var inB = FirstTimeSetup.InFolder(new[] { (a, false), (b, true) }, folderB, From);
            Assert.That(inB.Found, Is.Empty, "b's folder is no copy of a");
            Assert.That(inB.Ready.Select(g => g.Key), Is.EqualTo(new[] { "b" }));
            Assert.That(inB.Message, Is.EqualTo("\u201cbeta\u201d holds B Game, which is set up already. Nothing was changed."));

            string empty = Path.Combine(root, "Downloads");
            Directory.CreateDirectory(empty);
            var none = FirstTimeSetup.InFolder(new[] { (a, false), (b, false) }, empty, From);
            Assert.That(none.Found, Is.Empty);
            Assert.That(none.Message, Does.StartWith("No game in \u201cDownloads\u201d."));
        }

        /// <summary>
        /// A copy whose files the game needs are neither installed nor on its CD image is refused before anything is
        /// written, with the missing names; once its image holds them, it can be set up.
        /// </summary>
        [Test]
        public void RefusesAnIncompleteCopy()
        {
            var a = Game("a", "A.EXE");
            string folder = MakeGame("alpha", "A.EXE", new[] { "LEVELS.DAT" });

            var scan = FirstTimeSetup.InFolder(new[] { (a, false) }, folder, From);
            Assert.That(scan.Found, Is.Empty);
            Assert.That(scan.Broken.Single().Problem, Is.EqualTo("COLORS and RES4 are missing, and there is no CD image beside it"));
            Assert.That(scan.Message, Does.EndWith("Nothing was changed."));

            File.WriteAllBytes(Path.Combine(folder, "game.iso"),
                Make(IsoDir("", IsoDir("ALPHA", IsoFile("LEVELS.DAT", "disc"), IsoFile("RES9", "nine"), IsoFile("RES4", "walls")))).Bytes);
            Assert.That(FirstTimeSetup.InFolder(new[] { (a, false) }, folder, From).Broken.Single().Problem,
                        Is.EqualTo("COLORS is missing in the folder and in its CD image"));

            File.WriteAllBytes(Path.Combine(folder, "game.iso"),
                Make(IsoDir("", IsoDir("ALPHA", IsoFile("LEVELS.DAT", "disc"), IsoFile("RES9", "nine"), IsoFile("RES4", "walls"), IsoFile("colors", "palettes")))).Bytes);
            Assert.That(FirstTimeSetup.InFolder(new[] { (a, false) }, folder, From).Found.Select(f => f.Game.Key), Is.EqualTo(new[] { "a" }), "the image's names in any case");
        }

        /// <summary>
        /// Two games' installed folders beside one CD image: the discs hold files of the same names, so nothing tells whose
        /// it is, and no game is set up with it; without the second game it is the first one's.
        /// </summary>
        [Test]
        public void ACdImageBesideTwoGamesIsNobodys()
        {
            var a = Game("a", "A.EXE");
            var b = Game("b", "B.EXE");
            foreach (var (name, program) in new[] { ("ALPHA", "A.EXE"), ("BETA", "B.EXE") })
                foreach (string f in new[] { "CODE.2", program }.Concat(Required))
                    File.WriteAllText(Path.Combine(root, "DOS", name, f).EnsureFolder(), "installed " + f);
            File.WriteAllBytes(Path.Combine(root, "DOS", "game.iso"), Make(IsoDir("", IsoFile("LEVELS.DAT", "disc"), IsoFile("RES9", "nine"))).Bytes);

            var scan = FirstTimeSetup.InFolder(new[] { (a, false), (b, false) }, Path.Combine(root, "DOS"), From);
            Assert.That(scan.Found, Is.Empty);
            Assert.That(scan.Broken.Select(p => p.Problem), Has.All.Contains("game.iso lies beside").And.Exactly(2).Items);

            Directory.Delete(Path.Combine(root, "DOS", "BETA"), true);
            Assert.That(FirstTimeSetup.InFolder(new[] { (a, false), (b, false) }, Path.Combine(root, "DOS"), From).Found.Select(f => f.Game.Key), Is.EqualTo(new[] { "a" }));
        }

        /// <summary>
        /// Smoke test of the game list's way from a chosen folder: the game found there is set up as from Steam, and
        /// data-path.txt keeps the player's comment and other games' lines while the game's own line gets the new folder.
        /// </summary>
        [Test]
        public void SetsUpFromTheChosenFolderAndKeepsTheOtherLines()
        {
            File.WriteAllText(dataPath.EnsureFolder(), "# my games\nother.install = /elsewhere\na.install = /media/usb/old\n");
            var a = Game("a", "A.EXE");
            string folder = MakeGame("alpha", "A.EXE", new[] { "LEVELS.DAT", "COLORS" }, new[] { "LEVELS.DAT", "RES4", "CINE00.ANM" });

            var scan = FirstTimeSetup.InFolder(new[] { (a, false) }, folder, From);
            var run = FirstTimeSetup.Run(scan.Found, (source, progress, cancel) => GameSetup.Install(source, Path.Combine(target, "cd"), dataPath, progress, cancel));

            Assert.That(run.Ok, Is.True, run.Stop?.Message);
            string text = File.ReadAllText(dataPath);
            Assert.That(text, Does.StartWith("# my games\n"));
            var lines = DataPaths.Parse(text);
            Assert.That(lines["other.install"], Is.EqualTo("/elsewhere"));
            Assert.That(lines["a.install"], Is.EqualTo(Path.Combine(folder, "GAME", "ALPHA")));
            Assert.That(lines["a.cd"], Is.EqualTo(Path.Combine(target, "cd", "a")));
            Assert.That(File.Exists(Path.Combine(target, "cd", "a", "RES4")), Is.True);
        }
    }
}
