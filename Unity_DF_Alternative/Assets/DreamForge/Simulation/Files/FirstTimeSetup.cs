// SPDX-License-Identifier: GPL-3.0-only
// The game list's first-time setup over several games (docs/first-time-setup.md, "The screen"): looks on Steam for the
// games that can't start yet and sets the found ones up one after another. No Unity in here, so the tests run it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>One game the setup looks for: its key, its title for the screen, and its Steam app (null: Steam doesn't sell it).</summary>
    public sealed class SetupGame
    {
        public string Key, Title;
        public uint? SteamAppId;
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
        public readonly List<(SetupGame Game, string Detail, string OnSteamBut)> NotFound = new List<(SetupGame, string, string)>();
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

    [NotOriginal(NotOriginalKind.Addition, "the first-time setup; the original is installed from its disc by its own installer")]
    public static class FirstTimeSetup
    {
        public const string NotOnSteam = "Not found on Steam";

        /// <summary>
        /// The games the setup looks for: those that can't start, that Steam sells, and that the data-path.txt read now
        /// (<paramref name="dataPath"/>, null when there is none) doesn't name. A player's own lines are never replaced: a
        /// game they point at a copy of their own (an external drive that isn't plugged in, a GOG copy) keeps its tile's
        /// message and is not offered.
        /// </summary>
        public static List<SetupGame> Wanted(IEnumerable<(SetupGame Game, bool CanStart)> games, IReadOnlyDictionary<string, string> dataPath) =>
            games.Where(g => !g.CanStart && g.Game.SteamAppId != null && !Named(dataPath, g.Game.Key)).Select(g => g.Game).ToList();

        /// <summary>True when <paramref name="dataPath"/> has a line for game <paramref name="key"/>.</summary>
        public static bool Named(IReadOnlyDictionary<string, string> dataPath, string key) =>
            dataPath != null && (dataPath.ContainsKey(key + ".install") || dataPath.ContainsKey(key + ".cd"));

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
                else if (!source.CanSetUp) scan.NotFound.Add((game, source.Problem, source.OnSteamBut));
                else scan.Found.Add((game, source));
            }
            return scan;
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
                if (cancel.IsCancellationRequested) result = new SetupResult { Outcome = SetupOutcome.Cancelled, Message = "the setup was stopped" };
                else
                {
                    try
                    {
                        result = install(source, file => progress?.Invoke(new SetupRunProgress { Game = game, GameNumber = number, GameCount = found.Count, File = file }), cancel)
                                 ?? new SetupResult { Outcome = SetupOutcome.Failed, Message = "the setup gave no result" };
                    }
                    catch (Exception e) { result = new SetupResult { Outcome = SetupOutcome.Failed, Message = $"the setup failed: {e.GetType().Name}: {e.Message}" }; }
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
