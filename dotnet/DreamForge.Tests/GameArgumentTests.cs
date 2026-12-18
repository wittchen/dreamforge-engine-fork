// SPDX-License-Identifier: GPL-3.0-only
// "-game", "-level", "-cell" and "-facing" on a player's command line (GameProfile.KeyFromArguments, StartFromArguments, FacingFromArguments; docs/data-setup.md, "Player builds").
using DreamForge.Games;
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

        [Test]
        public void TheStartGivenNamesLevelAndCell()
        {
            string[] args = { Player, "-game", "strahd", "-LEVEL", "9", "-cell", " 22, 66 " };
            Assert.That(GameProfile.StartFromArguments(args, out int level, out int x, out int y, out string error), Is.True);
            Assert.That((level, x, y, error), Is.EqualTo((9, 22, 66, (string)null)), "level 9, column 22, row 66");
            Assert.That(GameProfile.StartFromArguments(new[] { Player, "-level", "23" }, out level, out x, out y, out error), Is.True);
            Assert.That((level, x, y), Is.EqualTo((23, -1, -1)), "without -cell the level's own start");
            Assert.That(GameProfile.StartFromArguments(new[] { Player, "-game", "strahd" }, out level, out _, out _, out error), Is.False);
            Assert.That((level, error), Is.EqualTo((-1, (string)null)), "without -level the save decides, no error");
        }

        [Test]
        public void TheStartGivenFacesAsGiven()
        {
            string[] args = { Player, "-game", "strahd", "-level", "9", "-cell", "23,66", "-FACING", " 270 " };
            Assert.That(GameProfile.FacingFromArguments(args, out int facing, out string error), Is.True);
            Assert.That((facing, error), Is.EqualTo((270, (string)null)), "facing 270");
            Assert.That(GameProfile.FacingFromArguments(new[] { Player, "-level", "9", "-cell", "23,66" }, out facing, out error), Is.False);
            Assert.That((facing, error), Is.EqualTo((0, (string)null)), "without -facing 0, as before, no error");
        }

        [TestCase("-facing")]
        [TestCase("-facing", "-level", "9")]
        [TestCase("-facing", "360")]
        [TestCase("-facing", "-90")]
        [TestCase("-facing", "west")]
        public void ABadFacingIsAnErrorNotAFacing(params string[] tail)
        {
            var args = new string[tail.Length + 1];
            args[0] = Player;
            tail.CopyTo(args, 1);
            Assert.That(GameProfile.FacingFromArguments(args, out int facing, out string error), Is.False);
            Assert.That((facing, error), Is.EqualTo((0, "-facing needs the game's angle in degrees (0 to 359)")));
        }

        [TestCase("-level")]
        [TestCase("-level", "-cell", "1,2")]
        [TestCase("-level", "-3")]
        [TestCase("-level", "0x17")]
        [TestCase("-level", "9", "-cell", "22")]
        [TestCase("-level", "9", "-cell", "22,x")]
        [TestCase("-level", "9", "-cell")]
        public void ABadStartIsAnErrorNotAStart(params string[] tail)
        {
            var args = new string[tail.Length + 1];
            args[0] = Player;
            tail.CopyTo(args, 1);
            Assert.That(GameProfile.StartFromArguments(args, out int level, out int x, out int y, out string error), Is.False);
            Assert.That((level, x, y), Is.EqualTo((-1, -1, -1)), "nothing of a bad start is taken");
            Assert.That(error, Does.StartWith("-level").Or.StartWith("-cell"));
        }
    }
}
