// SPDX-License-Identifier: GPL-3.0-only
// "-game", "-level", "-cell" and "-facing" on a player's command line (GameProfile.KeyFromArguments, StartFromArguments, FacingFromArguments; docs/data-setup.md, "Player builds"),
// and the four paces "-rest-step", "-rest-learned", "-spell-fx" and "-spell-busy" (GameProfile.SpellPaceFromArguments).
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

        // Spell tables with the game's paces as Strahd sets them: rest step 2, spell relearned 0x12, animation picture 3 (the
        // original's, the field's default), grey panel 0x40.
        static SpellTables Paces() => new SpellTables { RestStepTicks = 2, RestLearnedTicks = 0x12, Panel = new SpellPanelLayout { BusyTicks = 0x40 } };

        static (int, int, int, int) Read(SpellTables t) => (t.RestStepTicks, t.RestLearnedTicks, t.FxFrameTicks, t.Panel.BusyTicks);

        // Each option sets its own pace and only that one, and says so in a line for the log.
        [TestCase("-rest-step", "9", 9, 0x12, 3, 0x40, "-rest-step 9: each 10-minute step of a rest stands 9 ticks (SpellTables.RestStepTicks)")]
        [TestCase("-rest-learned", "36", 2, 36, 3, 0x40, "-rest-learned 36: each spell relearned in a rest stands 36 ticks (SpellTables.RestLearnedTicks)")]
        [TestCase("-spell-fx", "6", 2, 0x12, 6, 0x40, "-spell-fx 6: each picture of a spell effect animation stands 6 ticks (SpellTables.FxFrameTicks)")]
        [TestCase("-SPELL-BUSY", " 0 ", 2, 0x12, 3, 0, "-spell-busy 0: the grey spell panel after a cast stands 0 ticks (SpellPanelLayout.BusyTicks)")]
        public void EachPaceGivenSetsItsTable(string option, string value, int step, int learned, int fx, int busy, string line)
        {
            var t = Paces();
            var set = GameProfile.SpellPaceFromArguments(new[] { Player, "-game", "strahd", option, value }, t, out var errors);
            Assert.That(Read(t), Is.EqualTo((step, learned, fx, busy)));
            Assert.That(set, Is.EqualTo(new[] { line }), "the line the log shows with [SIM]");
            Assert.That(errors, Is.Empty);
        }

        // Without the options, and with a bad value, the game's own paces hold; a bad value and a pace the game has no
        // table for are each reported.
        [Test]
        public void WithoutAGoodValueTheGamesPacesHold()
        {
            var t = Paces();
            Assert.That(GameProfile.SpellPaceFromArguments(new[] { Player, "-level", "9" }, t, out var errors), Is.Empty);
            Assert.That((Read(t), errors.Count), Is.EqualTo(((2, 0x12, 3, 0x40), 0)), "no option, no change, no error");

            string[] bad = { Player, "-rest-step", "-2", "-rest-learned", "-spell-fx", "fast", "-spell-busy" };
            Assert.That(GameProfile.SpellPaceFromArguments(bad, t, out errors), Is.Empty);
            Assert.That(Read(t), Is.EqualTo((2, 0x12, 3, 0x40)), "nothing of a bad value is taken");
            Assert.That(errors, Is.EqualTo(new[] { "-rest-step", "-rest-learned", "-spell-fx", "-spell-busy" }
                .Select(o => o + " needs ticks of the game clock (0 or more, 18.2 a second); the game's own value holds")));

            var noPanel = new SpellTables();
            Assert.That(GameProfile.SpellPaceFromArguments(new[] { Player, "-spell-busy", "5", "-rest-step", "4" }, noPanel, out errors), Has.Count.EqualTo(1));
            Assert.That(noPanel.RestStepTicks, Is.EqualTo(4), "the other paces are still set");
            Assert.That(errors, Is.EqualTo(new[] { "-spell-busy: the game has no spell panels" }));
            Assert.That(GameProfile.SpellPaceFromArguments(new[] { Player, "-spell-fx", "5" }, null, out errors), Is.Empty);
            Assert.That(errors, Is.EqualTo(new[] { "-spell-fx: the game has no spell tables" }));
        }
    }
}
