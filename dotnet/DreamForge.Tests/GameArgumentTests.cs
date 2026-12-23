// SPDX-License-Identifier: GPL-3.0-only
// "-game" on a player's command line (GameProfile.KeyFromArguments; docs/data-setup.md, "Player builds").
using System.Linq;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class GameArgumentTests
    {
        const string Player = "/games/DreamForge/DreamForge.x86_64";

        [Test]
        public void PicksTheGameAndIgnoresWhatSteamAppends()
        {
            // Steam on Linux appends the original's start command after "%command%"; only "-game" counts.
            string[] args = { Player, "-GAME", " Strahd ", "/steam/proton", "waitforexitandrun", "/games/rloft/DOSBOX/DOSBox.exe", "-conf", "x.conf" };
            Assert.That(GameProfile.KeyFromArguments(args, out string error), Is.EqualTo("strahd"));
            Assert.That(error, Is.Null);
        }

        [Test]
        public void WithoutTheOptionTheSceneDecides()
        {
            Assert.That(GameProfile.KeyFromArguments(new[] { Player, "-screen-fullscreen", "0" }, out string error), Is.Null);
            Assert.That(error, Is.Null);
        }

        [TestCase("-game")]
        [TestCase("-game", "-screen-fullscreen")]
        [TestCase("-game", "zork")]
        public void BadValueIsAnErrorNotAGame(params string[] tail)
        {
            var args = new string[tail.Length + 1];
            args[0] = Player;
            tail.CopyTo(args, 1);
            Assert.That(GameProfile.KeyFromArguments(args, out string error), Is.Null);
            Assert.That(error, Does.Contain("-game"));
        }
    }
}
