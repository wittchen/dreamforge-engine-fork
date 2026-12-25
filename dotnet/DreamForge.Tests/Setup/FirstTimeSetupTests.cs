// SPDX-License-Identifier: GPL-3.0-only
// The game list's setup over several games (Simulation.FirstTimeSetup): which games it sets up, and that it stops at the first failure.
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using DreamForge.Core;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Setup
{
    public class FirstTimeSetupTests
    {
        static SetupGame Game(string key, uint? app = 1) => new SetupGame { Key = key, Title = key.ToUpperInvariant(), SteamAppId = app };
        static GameSource Source(string key, string problem = null) => new GameSource { Key = key, InstallFolder = "/games/" + key, Problem = problem == null ? null : BothLanguages.Same(problem) };

        /// <summary>
        /// The games are set up one after another, each reported with its place among all; the first that fails stops the
        /// run, the games before it stay set up and the games after it are not touched (a full drive holds for them too).
        /// </summary>
        [Test]
        public void StopsAtTheFirstGameThatFails()
        {
            var found = new List<(SetupGame, GameSource)> { (Game("a"), Source("a")), (Game("b"), Source("b")), (Game("c"), Source("c")) };
            var asked = new List<string>();
            var reports = new List<string>();
            var run = FirstTimeSetup.Run(found, (source, progress, cancel) =>
            {
                asked.Add(source.Key);
                progress(new SetupProgress { File = source.Key + ".dat", Bytes = 1, TotalBytes = 1 });
                return source.Key == "b"
                    ? new SetupResult { Outcome = SetupOutcome.Failed, Message = BothLanguages.Same("300 MB are needed, 10 MB are free") }
                    : new SetupResult { Outcome = SetupOutcome.Done, Message = BothLanguages.Same("set up") };
            }, p => reports.Add($"{p.Game.Key} {p.GameNumber}/{p.GameCount} {p.File.File}"));

            Assert.That(asked, Is.EqualTo(new[] { "a", "b" }), "c is not touched");
            Assert.That(reports, Is.EqualTo(new[] { "a 1/3 a.dat", "b 2/3 b.dat" }));
            Assert.That(run.Ok, Is.False);
            Assert.That(run.Done.Select(d => d.Game.Key), Is.EqualTo(new[] { "a" }));
            Assert.That(run.StoppedAt.Key, Is.EqualTo("b"));
            Assert.That(run.Stop.Message.English, Does.Contain("10 MB are free"));

            var stopped = new CancellationTokenSource();
            stopped.Cancel();
            var cancelled = FirstTimeSetup.Run(found, (s, p, c) => { asked.Add("after the stop"); return new SetupResult { Outcome = SetupOutcome.Done }; }, null, stopped.Token);
            Assert.That(asked, Has.No.Member("after the stop"), "a stop before the first game sets nothing up");
            Assert.That(cancelled.Stop?.Outcome, Is.EqualTo(SetupOutcome.Cancelled));
        }

        /// <summary>
        /// The German edition chosen and found beside the English one is offered until data-path.txt names it; one that isn't
        /// found, or only the edition of another language, is missing. A game not set up at all misses none.
        /// </summary>
        [TestCase("g.install", "g-de", EditionState.Found)]
        [TestCase("g.install", null, EditionState.Missing)]
        [TestCase("g.install", "g", EditionState.Missing)]
        [TestCase("g-de.install", null, EditionState.SetUp)]
        [TestCase("other.install", null, EditionState.SetUp)]
        public void TheChosenEditionIsOfferedUntilItIsSetUp(string line, string beside, EditionState state) =>
            Assert.That(FirstTimeSetup.Edition(new Dictionary<string, string> { [line] = "/games/x" }, "g", "g-de", beside == null ? null : Source(beside)), Is.EqualTo(state));

        /// <summary>
        /// Only games that can't start, that Steam sells and that data-path.txt doesn't name are offered: a player's own
        /// line (a copy on a drive that isn't plugged in) is never replaced by the setup.
        /// </summary>
        [Test]
        public void NeverOffersAGameThePlayersDataPathNames()
        {
            var games = new[] { (Game("own"), false), (Game("fresh"), false), (Game("ready"), true), (Game("unsold", null), false) };
            var dataPath = new Dictionary<string, string> { ["own.install"] = "/media/usb/Strahd", ["ready.cd"] = "/cd" };
            Assert.That(FirstTimeSetup.Wanted(games, dataPath).Select(g => g.Key), Is.EqualTo(new[] { "fresh" }));
            Assert.That(FirstTimeSetup.Wanted(games, null).Select(g => g.Key), Is.EqualTo(new[] { "own", "fresh" }), "without data-path.txt");
        }

        /// <summary>A game Steam doesn't sell, one not found, one with a broken copy and one whose search throws are not set up; only the one found is.</summary>
        [Test]
        public void SetsUpOnlyWhatCanBeSetUp()
        {
            var games = new[] { Game("found"), Game("unsold", null), Game("missing"), Game("broken"), Game("throws") };
            var scan = FirstTimeSetup.Look(games, g => g.Key == "found" ? Source("found")
                                                     : g.Key == "broken" ? Source("broken", "the CD image can't be read")
                                                     : g.Key == "throws" ? throw new System.IO.IOException("disk gone")
                                                     : Source(g.Key, "not found on Steam: no Steam library found on this computer"));
            Assert.That(scan.Found.Select(f => f.Game.Key), Is.EqualTo(new[] { "found" }));
            Assert.That(scan.NotFound.Select(n => n.Game.Key), Is.EqualTo(new[] { "unsold", "missing", "broken", "throws" }));
            Assert.That(scan.NotFound.Single(n => n.Game.Key == "throws").Detail, Does.Contain("disk gone"));
        }
    }
}
