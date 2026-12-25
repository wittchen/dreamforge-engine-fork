// SPDX-License-Identifier: GPL-3.0-only
// The game list's first-time setup over several games (docs/first-time-setup.md, "The screen"): looks on Steam, or in a
// folder the player chose, for the games that can't start yet and sets the found ones up one after another. No Unity in
// here, so the tests run it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// One game the setup looks for: its key, its title for the screen, its Steam app (null: Steam doesn't sell it), and
    /// the file of its own program in its installed folder, which tells it apart in a folder the player chose
    /// (GameProfile.ProgramFile; null: any folder with CODE.2 counts).
    /// </summary>
    public sealed class SetupGame
    {
        public string Key, Title;
        public uint? SteamAppId;
        public string ProgramFile;
        /// <summary>The game's edition in another language (GameProfile.Edition); null: none.</summary>
        public GameEdition Edition;
    }

    /// <summary>What <see cref="FirstTimeSetup.InFolder"/> found in a folder the player chose.</summary>
    public sealed class FolderScan
    {
        /// <summary>The folder's own name, for the screen (the whole path for a drive's root).</summary>
        public string Name;
        /// <summary>The games in the folder that can't start yet and can be set up from it, in the order asked.</summary>
        public readonly List<(SetupGame Game, GameSource Source)> Found = new List<(SetupGame, GameSource)>();
        /// <summary>The games in the folder that start already: they are left as they are.</summary>
        public readonly List<SetupGame> Ready = new List<SetupGame>();
        /// <summary>The games in the folder whose copy can't be set up (files missing, an unreadable CD image), with why.</summary>
        public readonly List<(SetupGame Game, BothLanguages Problem)> Broken = new List<(SetupGame, BothLanguages)>();
        /// <summary>The games not in the folder, each with why it wasn't found, for the log.</summary>
        public readonly List<(SetupGame Game, string Detail)> Missing = new List<(SetupGame, string)>();

        /// <summary>
        /// The sentences for the screen about the games that aren't set up from the folder, or null when there is nothing
        /// to say. When <see cref="Found"/> is empty this is never null: it says why nothing is set up.
        /// </summary>
        public BothLanguages Message
        {
            get
            {
                List<string> english = new List<string>(), german = new List<string>();
                foreach (var (game, problem) in Broken) Say($"\u201c{Name}\u201d holds {game.Title}, but {problem.English}.", $"„{Name}“ enthält {game.Title}, aber {problem.German}.");
                if (Ready.Count > 0)
                    Say($"\u201c{Name}\u201d holds {FirstTimeSetup.Titles(Ready, "and")}, which {(Ready.Count == 1 ? "is" : "are")} set up already.",
                        $"„{Name}“ enthält {FirstTimeSetup.Titles(Ready, "und")}; {(Ready.Count == 1 ? "das Spiel ist" : "die Spiele sind")} schon eingerichtet.");
                if (Found.Count == 0 && english.Count == 0)
                    Say($"No game in \u201c{Name}\u201d. Choose the folder that holds a game's files ({GameSetup.InstallMarker}) or its CD image (game.iso, game.gog).",
                        $"Kein Spiel in „{Name}“. Wähle den Ordner mit den Dateien eines Spiels ({GameSetup.InstallMarker}) oder mit seinem CD-Abbild (game.iso, game.gog).");
                else if (Found.Count == 0) Say("Nothing was changed.", "Es wurde nichts geändert.");
                return english.Count == 0 ? null : new BothLanguages(string.Join(" ", english), string.Join(" ", german));

                void Say(string inEnglish, string inGerman)
                {
                    english.Add(inEnglish);
                    german.Add(inGerman);
                }
            }
        }
    }

    /// <summary>What <see cref="FirstTimeSetup.Look"/> found: the games that can be set up, and per game why not.</summary>
    public sealed class SetupScan
    {
        /// <summary>The games found, in the order asked, each with a source that can be set up.</summary>
        public readonly List<(SetupGame Game, GameSource Source)> Found = new List<(SetupGame, GameSource)>();
        /// <summary>
        /// The games not found, each with the reason for the log and, when Steam has the game but it can't be set up from
        /// there, the reason for the screen (<see cref="GameSource.OnSteamBut"/>; null: the screen says <see cref="FirstTimeSetup.NotOnSteam"/>).
        /// </summary>
        public readonly List<(SetupGame Game, string Detail, BothLanguages OnSteamBut)> NotFound = new List<(SetupGame, string, BothLanguages)>();
    }

    /// <summary>How far <see cref="FirstTimeSetup.Run"/> is: the game it is on (from 1, of all), and that game's own progress.</summary>
    public sealed class SetupRunProgress
    {
        public SetupGame Game;
        public int GameNumber, GameCount;
        public SetupProgress File;
    }

    /// <summary>What <see cref="FirstTimeSetup.Run"/> did: the games set up, and the result that stopped it (null when all went through).</summary>
    public sealed class SetupRunResult
    {
        public readonly List<(SetupGame Game, SetupResult Result)> Done = new List<(SetupGame, SetupResult)>();
        /// <summary>The game whose setup failed or was cancelled, and its result; null when every game was set up.</summary>
        public SetupGame StoppedAt;
        public SetupResult Stop;

        public bool Ok => Stop == null;
    }

    /// <summary>How the edition a game is to be played in stands: set up; found, but not set up yet; or not found, and the game's other edition is played.</summary>
    public enum EditionState { SetUp, Found, Missing }

    [NotOriginal(NotOriginalKind.Addition, "the first-time setup; the original is installed from its disc by its own installer")]
    public static class FirstTimeSetup
    {
        public static readonly BothLanguages NotOnSteam = new BothLanguages("Not found on Steam", "Auf Steam nicht gefunden");

        /// <summary>
        /// The games the setup looks for: those that can't start, that Steam sells, and that the data-path.txt read now
        /// (<paramref name="dataPath"/>, null when there is none) doesn't name. A player's own lines are never replaced: a
        /// game they point at a copy of their own (an external drive that isn't plugged in, a GOG copy) keeps its tile's
        /// message and is not offered.
        /// </summary>
        public static List<SetupGame> Wanted(IEnumerable<(SetupGame Game, bool CanStart)> games, IReadOnlyDictionary<string, string> dataPath) =>
            games.Where(g => !g.CanStart && g.Game.SteamAppId != null && !Named(dataPath, g.Game.Key)).Select(g => g.Game).ToList();

        /// <summary>True when <paramref name="dataPath"/> has a line for game <paramref name="key"/> or for another edition of it.</summary>
        public static bool Named(IReadOnlyDictionary<string, string> dataPath, string key) => DataPaths.IsNamed(dataPath, DataPaths.EditionKey(dataPath, key));

        /// <summary>
        /// How the edition <paramref name="wanted"/> (its key) of game <paramref name="key"/> stands;
        /// <paramref name="beside"/> is the edition found beside the one that is set up (GameSetup.Beside), or null. A game
        /// that isn't set up at all has no edition to miss.
        /// </summary>
        public static EditionState Edition(IReadOnlyDictionary<string, string> dataPath, string key, string wanted, GameSource beside) =>
            !Named(dataPath, key) || DataPaths.IsNamed(dataPath, wanted) ? EditionState.SetUp : beside?.Key == wanted ? EditionState.Found : EditionState.Missing;

        /// <summary>
        /// Looks for each of <paramref name="games"/> with <paramref name="find"/> (the game list: SteamCollections.Find over
        /// the libraries found once). A game Steam doesn't sell and a game whose source can't be set up (not installed, or a
        /// copy with a <see cref="GameSource.Problem"/>) go to <see cref="SetupScan.NotFound"/> with that problem. Looks at the
        /// disks: off the main thread. Never throws: a failing <paramref name="find"/> counts as not found, with its reason.
        /// </summary>
        public static SetupScan Look(IEnumerable<SetupGame> games, Func<SetupGame, GameSource> find)
        {
            var scan = new SetupScan();
            foreach (var game in games)
            {
                GameSource source;
                try { source = game.SteamAppId == null ? null : find(game); }
                catch (Exception e) { scan.NotFound.Add((game, $"Steam can't be looked through: {e.GetType().Name}: {e.Message}", null)); continue; }
                if (source == null) scan.NotFound.Add((game, "Steam doesn't sell it", null));
                else if (!source.CanSetUp) scan.NotFound.Add((game, source.Problem.English, source.OnSteamBut));
                else scan.Found.Add((game, source));
            }
            return scan;
        }

        /// <summary>
        /// The games in <paramref name="folder"/>, a folder the player chose: each of <paramref name="games"/> is looked
        /// for with <paramref name="fromFolder"/> (the game list: GameSetup.FromFolder with the game's Steam app, its
        /// <see cref="SetupGame.ProgramFile"/> and GameCheck.RequiredFiles). A game that can't start goes to
        /// <see cref="FolderScan.Found"/> when its source can be set up, to <see cref="FolderScan.Broken"/> when the game is
        /// there (its installed folder was found) but the copy can't be set up; a game that starts already and is there goes
        /// to <see cref="FolderScan.Ready"/>, so a working setup is never replaced. A CD image found for two games of the
        /// folder (their installed folders lie beside one image) can't be told whose it is: neither game is set up with it,
        /// since the games' discs hold files of the same names. Looks at the disks: off the main thread. Never throws: a
        /// failing <paramref name="fromFolder"/> counts as not there.
        /// </summary>
        public static FolderScan InFolder(IEnumerable<(SetupGame Game, bool CanStart)> games, string folder, Func<SetupGame, string, GameSource> fromFolder)
        {
            var scan = new FolderScan { Name = FolderName(folder) };
            var there = new List<(SetupGame Game, bool CanStart, GameSource Source)>();
            foreach (var (game, canStart) in games)
            {
                GameSource source;
                try { source = fromFolder(game, folder); }
                catch (Exception e) { scan.Missing.Add((game, $"{e.GetType().Name}: {e.Message}")); continue; }
                if (source?.InstallFolder == null) scan.Missing.Add((game, source?.Problem.English ?? "not there"));
                else there.Add((game, canStart, source));
            }
            foreach (var (game, canStart, source) in there)
            {
                var other = source.Image == null ? null
                    : there.Where(t => t.Game != game && string.Equals(t.Source.Image, source.Image, StringComparison.OrdinalIgnoreCase)).Select(t => t.Game).FirstOrDefault();
                if (canStart) scan.Ready.Add(game);
                else if (other != null)
                    scan.Broken.Add((game, new BothLanguages($"the CD image {Path.GetFileName(source.Image)} lies beside {other.Title} too; put it into the folder of the game it belongs to",
                                                             $"das CD-Abbild {Path.GetFileName(source.Image)} liegt auch neben {other.Title}; lege es in den Ordner des Spiels, zu dem es gehört")));
                else if (source.CanSetUp) scan.Found.Add((game, source));
                else scan.Broken.Add((game, source.Problem));
            }
            return scan;
        }

        /// <summary>A folder's own name for the screen; a drive's root, which has none, by its path.</summary>
        public static string FolderName(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return folder ?? "";
            string trimmed = folder.TrimEnd('/', '\\');
            string name = trimmed.Length == 0 ? folder : Path.GetFileName(trimmed);
            return string.IsNullOrEmpty(name) ? folder : name;
        }

        /// <summary>Titles for a sentence: "A", "A and B", "A, B and C", with the language's word for <paramref name="and"/>.</summary>
        public static string Titles(IEnumerable<SetupGame> games, string and)
        {
            var t = games.Select(g => g.Title).ToList();
            return t.Count <= 1 ? string.Concat(t) : string.Join(", ", t.Take(t.Count - 1)) + $" {and} " + t[t.Count - 1];
        }

        /// <summary>
        /// Sets up <paramref name="found"/> one after another with <paramref name="install"/> (the game list:
        /// GameSetup.Install into cdFolders and dataPathFile), reporting each piece with the game's place among all. Stops at
        /// the first game that fails or is cancelled: what was set up before it stays, the games after it aren't touched,
        /// since a full drive or a stop by the player holds for them as well. Never throws.
        /// </summary>
        public static SetupRunResult Run(IReadOnlyList<(SetupGame Game, GameSource Source)> found,
                                         Func<GameSource, Action<SetupProgress>, CancellationToken, SetupResult> install,
                                         Action<SetupRunProgress> progress = null, CancellationToken cancel = default)
        {
            var run = new SetupRunResult();
            for (int i = 0; i < found.Count; i++)
            {
                var (game, source) = found[i];
                int number = i + 1;
                SetupResult result;
                if (cancel.IsCancellationRequested) result = new SetupResult { Outcome = SetupOutcome.Cancelled, Message = BothLanguages.Same("the setup was stopped") };
                else
                {
                    try
                    {
                        result = install(source, file => progress?.Invoke(new SetupRunProgress { Game = game, GameNumber = number, GameCount = found.Count, File = file }), cancel)
                                 ?? new SetupResult { Outcome = SetupOutcome.Failed, Message = BothLanguages.Same("the setup gave no result") };
                    }
                    catch (Exception e) { result = new SetupResult { Outcome = SetupOutcome.Failed, Message = GameSetup.Broke(e) }; }
                }
                if (!result.Ok)
                {
                    run.StoppedAt = game;
                    run.Stop = result;
                    return run;
                }
                run.Done.Add((game, result));
            }
            return run;
        }
    }
}
