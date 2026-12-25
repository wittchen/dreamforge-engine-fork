// SPDX-License-Identifier: GPL-3.0-only
// The first-time setup (Simulation.GameSetup, DataPaths.Merge) on a made-up Steam collection with an English and a German game folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using DreamForge.Core;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.Setup.TinyIso;

namespace DreamForge.Tests.Setup
{
    public class GameSetupTests
    {
        const string Key = "game";
        const uint Collection = 100, OtherCollection = 101, GameApp = 200;
        /// <summary>The film is bigger than the piece the setup copies at once, so a stop can come inside it.</summary>
        const int FilmSize = (1 << 20) + 5000;
        string root, steam, collection, english, german, target, dataPath;

        [SetUp]
        public void MakeSteam()
        {
            root = Path.Combine(Path.GetTempPath(), "dreamforge-setup-" + Guid.NewGuid().ToString("N"));
            steam = Path.Combine(root, "Steam");
            string library = Path.Combine(root, "Library");
            Directory.CreateDirectory(Path.Combine(steam, "steamapps"));
            File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
                $"\"libraryfolders\" {{ \"0\" {{ \"path\" \"{Quote(steam)}\" }} \"1\" {{ \"path\" \"{Quote(library)}\" }} }}");
            Directory.CreateDirectory(Path.Combine(library, "steamapps"));
            File.WriteAllText(Path.Combine(library, "steamapps", $"appmanifest_{Collection}.acf"), $"\"AppState\" {{ \"appid\" \"{Collection}\" \"installdir\" \"The Collection\" }}");
            collection = Path.Combine(library, "steamapps", "common", "The Collection");
            // The folder names say nothing about the language, and the German one comes first: only the catalog tells.
            english = Path.Combine(collection, "games", "Zeta");
            german = Path.Combine(collection, "games", "Alpha");
            string catalog = "\uFEFF{ \"Other\": { \"Games\": { \"Else\": { \"ID\": 300, \"Languages\": { \"English\": \"/games/Else/\" } } } },\n" +
                $"  \"Group\": {{ \"Sprite\": \"x.jpg\", \"Games\": {{ \"The Game\": {{ \"ID\": {GameApp}, \"ParentID\": {Collection}, \"DLC\": true,\n" +
                "    \"Languages\": { \"Deutsch\": \"/games/Alpha/\", \"English\": \"/games/Zeta/\" }, \"PDFs\": [ \"a.pdf\", 1.5, null, false ] } } } }";
            File.WriteAllText(Path.Combine(collection, "Launcher", "contents.json").EnsureFolder(), catalog);
            // Steam's collections carry the same whole catalog: this one lists the game too, but its folder isn't here.
            File.WriteAllText(Path.Combine(library, "steamapps", $"appmanifest_{OtherCollection}.acf"), $"\"AppState\" {{ \"appid\" \"{OtherCollection}\" \"installdir\" \"Other\" }}");
            File.WriteAllText(Path.Combine(library, "steamapps", "common", "Other", "Launcher", "contents.json").EnsureFolder(), catalog);
            MakeGame(english, "english", "game.iso");
            MakeGame(german, "deutsch", "GAME.ISO");
            target = Path.Combine(root, "Engine");
            dataPath = Path.Combine(target, "data-path.txt");
        }

        [TearDown]
        public void RemoveSteam()
        {
            DataPaths.HostCandidates = Array.Empty<string>();
            DataPaths.Languages = new Dictionary<string, string>();
            Directory.Delete(root, true);
        }

        static string Quote(string path) => path.Replace("\\", "\\\\");

        // A game folder like Steam's: GAME/X with the installed files, and the CD image whose X folder holds them all
        // plus what only the disc has (RES9, a film, a folder of films); STATUS.ME lies outside the data folder.
        static void MakeGame(string folder, string language, string imageName)
        {
            string install = Path.Combine(folder, "GAME", "X");
            Directory.CreateDirectory(install);
            foreach (string f in new[] { "CODE.2", "RES0", "LEVELS.DAT" }) File.WriteAllText(Path.Combine(install, f), "installed " + f);
            Directory.CreateDirectory(Path.Combine(install, "SAVE01"));
            var image = Make(IsoDir("",
                IsoDir("X", IsoFile("CODE.2", "disc"), IsoFile("res0", "disc"), IsoFile("RES9", "nine " + language), IsoFile("CINE00.ANM", new byte[FilmSize]),
                    IsoDir("CINE", IsoFile("FILM.DFA", "film " + language)), IsoDir("SAVE01", IsoFile("SAVE.DAT", "s"))),
                IsoFile("STATUS.ME", "status")));
            File.WriteAllBytes(Path.Combine(folder, imageName), image.Bytes);
        }

        GameSource Find() => GameSetup.FindOnSteam(Key, GameApp, new uint[] { 999, OtherCollection, Collection }, new[] { steam });

        static string[] FilesIn(string folder) => Directory.Exists(folder)
            ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(folder, f).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal).ToArray()
            : Array.Empty<string>();

        // Files and folders, folders with a '/' at the end.
        static string[] EntriesIn(string folder) => FilesIn(folder)
            .Concat(Directory.GetDirectories(folder, "*", SearchOption.AllDirectories).Select(d => Path.GetRelativePath(folder, d).Replace('\\', '/') + "/"))
            .OrderBy(f => f, StringComparer.Ordinal).ToArray();

        const string Inventory = GameSetup.InventoryName;

        /// <summary>
        /// Steam's library leads to the collection, its catalog to the English game's folder, though the German one is
        /// listed first and sorts first; a collection whose catalog lists the game without holding its folder is passed
        /// over; the installed folder is the one with CODE.2, the image the one beside it.
        /// </summary>
        [Test]
        public void FindsTheEnglishGameOnSteam()
        {
            var source = Find();
            Assert.That(source.Problem, Is.Null);
            Assert.That(source.InstallFolder, Is.EqualTo(Path.Combine(english, "GAME", "X")));
            Assert.That(source.Image, Is.EqualTo(Path.Combine(english, "game.iso")));
            Assert.That(source.Language, Is.EqualTo("English"));

            var chosen = GameSetup.FromFolder(Key, german);
            Assert.That(chosen.InstallFolder, Is.EqualTo(Path.Combine(german, "GAME", "X")));
            Assert.That(chosen.Image, Is.EqualTo(Path.Combine(german, "GAME.ISO")), "the image's name in any case");
            Assert.That(chosen.Language, Is.EqualTo("Deutsch"));
            Assert.That(chosen.Warning.English, Does.Contain("English"));
            Assert.That(GameSetup.FromFolder(Key, collection, GameApp).InstallFolder, Is.EqualTo(source.InstallFolder), "a collection's folder chosen by hand");
            Assert.That(GameSetup.FromFolder(Key, source.InstallFolder).Image, Is.EqualTo(source.Image), "the installed folder chosen by hand: the image two folders up");

            Assert.That(GameSetup.FindOnSteam(Key, 201, new uint[] { Collection }, new[] { steam }).Problem.English, Does.Contain("doesn't list app 201"));
        }

        /// <summary>
        /// When the game's own collection is installed but its folder is gone, the source says why for the screen; a
        /// collection that only carries the game's catalog entry (every collection carries the whole catalog) says nothing,
        /// so a game the player doesn't own reads "not found", not a broken install.
        /// </summary>
        [Test]
        public void SaysWhyAnInstalledGameCantBeSetUp()
        {
            Directory.Delete(english, true);
            var own = GameSetup.FindOnSteam(Key, GameApp, new uint[] { OtherCollection, Collection }, new[] { steam });
            Assert.That(own.CanSetUp, Is.False);
            Assert.That(own.OnSteamBut?.English, Is.Not.Null.And.Contain("isn't there"), "the reason for the tile");
            var other = GameSetup.FindOnSteam(Key, GameApp, new uint[] { OtherCollection }, new[] { steam });
            Assert.That(other.CanSetUp, Is.False);
            Assert.That(other.OnSteamBut, Is.Null, "only the game's own collection counts");
        }

        // The German folder's program differs from the English one: its checksum tells the edition.
        GameEdition Edition()
        {
            string program = Path.Combine(german, "GAME", "X", "CODE.2");
            File.WriteAllText(program, "the other program");
            using var sha = System.Security.Cryptography.SHA256.Create();
            return new GameEdition { Language = "de", Name = "Deutsch", ProgramSha256 = Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(program))).ToLowerInvariant() };
        }

        /// <summary>
        /// The other edition of a game that is set up is found beside it through the catalog, either way round; set up, it
        /// has lines and a CD folder of its own, is played only when its language is chosen, and shares the HD folder.
        /// </summary>
        [Test]
        public void TheOtherEditionIsSetUpBesideTheGame()
        {
            var edition = Edition();
            var first = Find();
            Assert.That(GameSetup.Install(first, target, dataPath).Ok, Is.True);
            string before = File.ReadAllText(dataPath);
            var other = GameSetup.Beside(Key, first.InstallFolder, GameApp, edition, false);
            Assert.That((other.Key, other.Language, other.Warning), Is.EqualTo(("game-de", "Deutsch", (BothLanguages)null)));
            Assert.That(GameSetup.Install(other, target, dataPath).Ok, Is.True);

            string written = File.ReadAllText(dataPath), install = Path.Combine(german, "GAME", "X"), cd = Path.Combine(target, "game-de");
            Assert.That(written, Does.StartWith(before), "the game's own lines stay");
            Assert.That(File.ReadAllText(Path.Combine(cd, "RES9")), Is.EqualTo("nine deutsch"));
            Assert.That(File.ReadAllText(Path.Combine(target, Key, "RES9")), Is.EqualTo("nine english"));
            var map = DataPaths.Parse(written);
            Assert.That(DataPaths.GameFolders(map, Key)[0], Is.EqualTo(first.InstallFolder), "English until the player chooses");
            DataPaths.HostCandidates = new[] { dataPath };
            string hd = DataPaths.HdFolder(Key, null);
            DataPaths.Languages = new Dictionary<string, string> { [Key] = "de" };
            Assert.That(DataPaths.GameFolders(map, Key), Is.EqualTo(new[] { install, cd }));
            Assert.That(DataPaths.HdFolder(Key, null), Is.EqualTo(hd));
            Assert.That(DataPaths.OwnFolders(map, Key)[0], Is.EqualTo(first.InstallFolder), "HD pictures are made from the English originals");

            var back = GameSetup.Beside(Key, install, GameApp, edition, true);
            Assert.That((back.Key, back.InstallFolder), Is.EqualTo((Key, first.InstallFolder)));
        }

        /// <summary>
        /// Without the English edition the other one is taken from Steam, and it plays without a choice of language: a
        /// data-path.txt that names it alone counts as naming the game.
        /// </summary>
        [Test]
        public void TheOtherEditionAloneIsTheGame()
        {
            var edition = Edition();
            Directory.Delete(english, true);
            var source = GameSetup.FindOnSteam(Key, GameApp, new uint[] { Collection }, new[] { steam }, edition);
            Assert.That((source.Problem, source.Key), Is.EqualTo(((BothLanguages)null, "game-de")));
            Assert.That(GameSetup.Beside(Key, source.InstallFolder, GameApp, edition, true), Is.Null, "no English one to offer");
            Assert.That(GameSetup.Install(source, target, dataPath).Ok, Is.True);
            var map = DataPaths.Parse(File.ReadAllText(dataPath));
            Assert.That(DataPaths.GameFolders(map, Key)[0], Is.EqualTo(source.InstallFolder));
            Assert.That(FirstTimeSetup.Named(map, Key), Is.True);
        }

        /// <summary>A copy without a catalog (GOG) is told by its program, whatever its folder is called; the English one keeps the game's key.</summary>
        [Test]
        public void AChosenFolderIsToldByItsProgram()
        {
            var edition = Edition();
            Directory.Delete(Path.Combine(collection, "Launcher"), true);
            var source = GameSetup.FromFolder(Key, german, edition: edition);
            Assert.That((source.Key, source.Language, source.Warning), Is.EqualTo(("game-de", "Deutsch", (BothLanguages)null)));
            Assert.That(GameSetup.FromFolder(Key, english, edition: edition).Key, Is.EqualTo(Key));
        }

        /// <summary>
        /// The setup unpacks the files of the image's data folder (the one with RES9) that the installed folder lacks,
        /// folders below it whole, and nothing else; writes the game's two lines into data-path.txt and keeps the
        /// lines that were there; and run again keeps what is there and changes nothing.
        /// </summary>
        [Test]
        public void UnpacksWhatTheInstallLacksAndWritesDataPath()
        {
            File.WriteAllText(dataPath.EnsureFolder(), "# my games\nother.install = /elsewhere\nGAME.cd = /old/cd\n");
            var reports = new List<SetupProgress>();
            var result = GameSetup.Install(Find(), target, dataPath, reports.Add);

            Assert.That(result.Outcome, Is.EqualTo(SetupOutcome.Done), result.Message?.English);
            string cd = Path.Combine(target, Key);
            Assert.That(FilesIn(cd), Is.EqualTo(new[] { "CINE/FILM.DFA", "CINE00.ANM", "RES9", Inventory }), "not CODE.2, RES0 or SAVE01, which are installed; not STATUS.ME, outside the data folder");
            Assert.That(File.ReadAllText(Path.Combine(cd, "RES9")), Is.EqualTo("nine english"));
            Assert.That(result.FilesWritten, Is.EqualTo(3));
            Assert.That(reports.Last().Bytes, Is.EqualTo(reports.Last().TotalBytes));
            Assert.That(reports.Last().TotalBytes, Is.EqualTo(FilmSize + "nine english".Length + "film english".Length));

            string written = File.ReadAllText(dataPath);
            Assert.That(written, Is.EqualTo($"# my games\nother.install = /elsewhere\ngame.cd = {cd}\ngame.install = {Path.Combine(english, "GAME", "X")}\n"));
            var map = DataPaths.Parse(written);
            Assert.That(DataPaths.GameFolders(map, Key), Is.EqualTo(new[] { Path.Combine(english, "GAME", "X"), cd }));

            File.WriteAllText(Path.Combine(cd, "RES9"), "cut");   // a file that isn't whole is written again
            var again = GameSetup.Install(Find(), target, dataPath);
            Assert.That((again.Outcome, again.FilesWritten, again.FilesKept), Is.EqualTo((SetupOutcome.Done, 1, 2)), again.Message?.English);
            Assert.That(File.ReadAllText(Path.Combine(cd, "RES9")), Is.EqualTo("nine english"));
            Assert.That(File.ReadAllText(dataPath), Is.EqualTo(written));
        }

        /// <summary>
        /// The setup never writes to the game's folders: a target in or around them, beside them in the Steam collection,
        /// or a data-path.txt in them, is refused before anything is written.
        /// </summary>
        [Test]
        public void NeverWritesToTheGamesFolders()
        {
            var source = Find();
            var before = EntriesIn(collection);
            foreach (string t in new[] { english, Path.Combine(english, "GAME"), Path.GetDirectoryName(english) + "/../games/Zeta/", german, collection })
            {
                var result = GameSetup.Install(source, t, dataPath, null);
                Assert.That(result.Outcome, Is.EqualTo(SetupOutcome.Failed), t);
                Assert.That(result.Message.English, Does.Contain("never writes"));
            }
            Assert.That(GameSetup.Install(source, target, Path.Combine(english, "data-path.txt"), null).Outcome, Is.EqualTo(SetupOutcome.Failed));
            Assert.That(EntriesIn(collection), Is.EqualTo(before));
            Assert.That(File.Exists(dataPath), Is.False);
        }

        /// <summary>A setup stopped inside a file leaves no half file and no data-path.txt; the next run finishes.</summary>
        [Test]
        public void AStoppedSetupLeavesNoHalfFile()
        {
            using var stop = new CancellationTokenSource();
            var result = GameSetup.Install(Find(), target, dataPath, p => { if (p.File == "X/CINE00.ANM") stop.Cancel(); }, stop.Token);
            Assert.That(result.Outcome, Is.EqualTo(SetupOutcome.Cancelled), result.Message?.English);
            Assert.That(FilesIn(Path.Combine(target, Key)), Is.EqualTo(new[] { "RES9", Inventory }), "the film's first piece was written, but neither it nor its .part stays");
            Assert.That(File.Exists(dataPath), Is.False);
            Assert.That(GameSetup.Install(Find(), target, dataPath).Outcome, Is.EqualTo(SetupOutcome.Done));
            Assert.That(FilesIn(Path.Combine(target, Key)), Has.Length.EqualTo(4));

            var thrown = GameSetup.Install(Find(), target, dataPath, p => throw new InvalidOperationException("main thread only"));
            Assert.That(thrown.Outcome, Is.EqualTo(SetupOutcome.Failed), "a progress handler that throws ends the setup as a value, also for files kept");
            Assert.That(thrown.Message.English, Does.Contain("main thread only"));
        }

        /// <summary>
        /// A second setup from another image (here the German disc, whose files have the English ones' sizes) replaces the
        /// first one's files instead of keeping them; a file the setup didn't put in the folder stops it untouched; and
        /// a setup without an image takes the old "cd" line out of data-path.txt.
        /// </summary>
        [Test]
        public void ASecondSourceReplacesOnlyTheSetupsOwnFiles()
        {
            string cd = Path.Combine(target, Key);
            Assert.That(GameSetup.Install(GameSetup.FromFolder(Key, german), target, dataPath).Outcome, Is.EqualTo(SetupOutcome.Done));
            Assert.That(File.ReadAllText(Path.Combine(cd, "RES9")), Is.EqualTo("nine deutsch"));

            var second = GameSetup.Install(Find(), target, dataPath);
            Assert.That((second.Outcome, second.FilesWritten, second.FilesKept), Is.EqualTo((SetupOutcome.Done, 3, 0)), second.Message?.English);
            Assert.That(File.ReadAllText(Path.Combine(cd, "RES9")), Is.EqualTo("nine english"));
            Assert.That(File.ReadAllText(Path.Combine(cd, "CINE", "FILM.DFA")), Is.EqualTo("film english"));

            File.WriteAllText(Path.Combine(cd, "GAME.OPT"), "the player's");
            var foreign = GameSetup.Install(Find(), target, dataPath);
            Assert.That(foreign.Outcome, Is.EqualTo(SetupOutcome.Failed));
            Assert.That(foreign.Message.English, Does.Contain("GAME.OPT"));
            Assert.That(File.ReadAllText(Path.Combine(cd, "GAME.OPT")), Is.EqualTo("the player's"));

            File.Delete(Path.Combine(english, "game.iso"));
            Assert.That(GameSetup.Install(GameSetup.FromFolder(Key, english), target, dataPath).Outcome, Is.EqualTo(SetupOutcome.Done));
            Assert.That(DataPaths.Parse(File.ReadAllText(dataPath)).Keys, Is.EquivalentTo(new[] { "game.install" }));
        }

        /// <summary>A new data-path.txt starts from the one the engine reads now, so the other games' lines stay readable.</summary>
        [Test]
        public void ANewDataPathKeepsTheLinesInUse()
        {
            string old = Path.Combine(root, "repo", "data-path.txt");
            File.WriteAllText(old.EnsureFolder(), "other.install = /elsewhere\n");
            DataPaths.HostCandidates = new[] { dataPath, old };
            Assert.That(GameSetup.Install(Find(), target, dataPath).Outcome, Is.EqualTo(SetupOutcome.Done));
            var map = DataPaths.Load(out string used);
            Assert.That(used, Is.EqualTo(dataPath));
            Assert.That(map.Keys, Is.EquivalentTo(new[] { "other.install", "game.install", "game.cd" }));
        }

        /// <summary>Merge: a key's every line gets the new path (Parse takes the last one), CRLF files read, and an entry Parse couldn't read back is refused.</summary>
        [Test]
        public void MergeSetsEveryLineOfAKey()
        {
            string text = DataPaths.Merge("a.install = /1\r\n# a.install = /comment\r\nA.INSTALL = /2\r\n", new[] { new KeyValuePair<string, string>("a.install", "/new") });
            Assert.That(text, Is.EqualTo("a.install = /new\n# a.install = /comment\na.install = /new\n"));
            Assert.That(DataPaths.Merge(null, new[] { new KeyValuePair<string, string>("b.cd", "/x y") }), Is.EqualTo("b.cd = /x y\n"));
            foreach (var (key, path) in new[] { ("a=b", "/p"), ("#a", "/p"), ("a", " /p"), ("a", "/p\n/q"), ("a", "") })
                Assert.Throws<ArgumentException>(() => DataPaths.Merge("", new[] { new KeyValuePair<string, string>(key, path) }), $"{key} = {path}");
        }
    }
}
