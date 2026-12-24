// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's music (Games/Menzo/MenzoMusic) and the player's own volumes (MusicPlayer, SoundQueue).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoMusicTests
    {
        class Hooks : PlainStoryHooks
        {
            readonly GameState g;
            public Hooks(GameState g) => this.g = g;
            public override void UpdateAmbient() => MenzoMusic.Follow(g);
        }

        const int Centre = 0x8000, LevelGroup = 7;

        static GameState World(out PlacedObject enemy)
        {
            var g = MonsterTests.World();
            g.Here.Data.Header.Music = LevelGroup;
            g.PartyX = g.PartyY = 10 << 16 | Centre;
            enemy = new PlacedObject { Type = 1, Row = 10 << 16 | Centre, Col = 15 << 16 | Centre };
            g.Here.Monsters.Add(enemy);
            g.Music.VolumeHolds = true;
            return g;
        }

        static List<string> Taken(GameState g)
        {
            var list = new List<string>();
            while (g.Events.TryTake(out var e)) if (e.IsSoundCommand) list.Add(e.Sound.Describe(e.Kind));
            return list;
        }

        [Test]
        public void TheSecondSongPlaysWhileAnEnemyIsNearerThanTwoAndAHalfCells()
        {
            var g = World(out var enemy);
            MusicPlayer.Play(g, LevelGroup, MusicPlayer.LevelSong);
            Taken(g);
            enemy.Col = (12 << 16 | Centre) + 0x8000;
            MenzoMusic.Follow(g);
            Assert.That(Taken(g), Is.Empty, "2.5 cells round to 3: still far");
            enemy.Col--;
            MenzoMusic.Follow(g);
            Assert.That((g.Music.Group, g.Music.Song), Is.EqualTo((LevelGroup, MusicPlayer.NearSong)));
            Assert.That(Taken(g).Any(c => c.Contains("song 2") && !c.Contains("resumed")), "from its start");
            enemy.Dead = true;
            MenzoMusic.Follow(g);
            Assert.That(Taken(g).Any(c => c.Contains("song 1 resumed")), "a dead enemy is none: song 1 goes on");
            Assert.That(MusicPlayer.SequenceVolume(g), Is.Zero, "and fades in");

            enemy.Dead = false;
            enemy.Type = 0x20;
            MenzoMusic.Follow(g);
            Assert.That(Taken(g), Is.Empty, "a peaceful figure is no enemy");

            enemy.Type = 1;
            g.Level = 0x26;
            MenzoMusic.Follow(g);
            Assert.That(Taken(g), Is.Empty, "the level without a second song");
        }

        [Test]
        public void OtherMusicStaysAndTheMusicBoxIsHeardToItsEnd()
        {
            var g = World(out var enemy);
            enemy.Col = g.PartyX;
            MusicPlayer.Play(g, 0x2c, 0);
            Taken(g);
            MenzoMusic.Follow(g);
            Assert.That(Taken(g), Is.Empty, "a film's music stays, an enemy near or not");

            g.Music.SongIntervals = (group, song) => 120;       // a second
            MusicPlayer.Play(g, 0x30, MusicPlayer.LevelSong);
            Taken(g);
            MenzoMusic.Follow(g);
            Assert.That(Taken(g), Is.Empty, "the box still plays");
            g.Clock.Ticks += 40;
            MenzoMusic.Follow(g);
            Assert.That((g.Music.Group, g.Music.Song), Is.EqualTo((LevelGroup, MusicPlayer.NearSong)), "its song is over: the level's group again");

            MusicPlayer.Play(g, 0x30, MusicPlayer.LevelSong);
            MusicPlayer.Stop(g);
            MenzoMusic.Follow(g);
            Assert.That((g.Music.Group, g.Music.Song), Is.EqualTo((LevelGroup, MusicPlayer.NearSong)), "and when it was switched off");
        }

        /// <summary>The ticks of the fade.</summary>
        const int Fade = 46;

        // Menzoberranzan's inventory just opened beside an enemy, the fight's song on its way to silence.
        static (GameState G, SequenceRunner Runner) InventoryInAFight()
        {
            var g = Items.InventoryScreenTests.ClickWorld();
            g.SetItemTables(MenzoItems.Tables);
            g.InventoryLayout = MenzoInventoryLayout.Layout;
            g.Here.Data.Header.Music = LevelGroup;
            g.Here.Monsters.Add(new PlacedObject { Type = 1, Row = g.PartyY, Col = g.PartyX });
            g.Music.VolumeHolds = true;
            g.Story = new Hooks(g);
            MusicPlayer.Play(g, LevelGroup, MusicPlayer.NearSong);

            var runner = new SequenceRunner(InventoryScreen.Run(g));
            runner.Advance(0, null);
            runner.Advance(1, null);
            Assert.That((g.UiScreen, g.Music.Song, MusicPlayer.FadingOut(g)), Is.EqualTo((WorldClicks.ScreenInventory, MusicPlayer.NearSong, true)), "open while the song fades");
            g.Input.PointerMode = 1;
            return (g, runner);
        }

        /// <summary>The inventory opened in a fight: the second song fades out and the first starts, on closing the second plays at once; the game stands for neither.</summary>
        [TestCase(true)] [TestCase(false)]
        public void TheInventoryPlaysTheFirstSongInAFight(bool untilTheFadeIsOver)
        {
            var (g, runner) = InventoryInAFight();
            if (untilTheFadeIsOver)
            {
                for (int k = 0; k < Fade; k++) { g.Clock.Ticks++; runner.Advance(1, null); }
                Assert.That((g.Music.Song, MusicPlayer.SequenceVolume(g)), Is.EqualTo((MusicPlayer.LevelSong, g.Music.Volume)));
            }
            else g.Clock.Ticks += Fade / 2;
            Taken(g);
            Mouse.OnEvent(g, Mouse.EventRightDown, Mouse.ButtonRight, 200, 160);
            int passes = 0;
            while (runner.Advance(1, null).Kind != RequestKind.Done && passes < 10) { passes++; g.Clock.Ticks++; }
            Assert.That((g.UiScreen, passes), Is.EqualTo((WorldClicks.ScreenView, 1)), "closed with the redraw, no wait");
            MenzoMusic.Follow(g);
            Assert.That(Taken(g).Count(c => c.Contains("song 2")), Is.EqualTo(untilTheFadeIsOver ? 1 : 0), "started once, or never stopped");
            Assert.That((g.Music.Song, MusicPlayer.SequenceVolume(g)), Is.EqualTo((MusicPlayer.NearSong, g.Music.Volume)), "the fight's song at its volume");
        }

        /// <summary>A view of the inventory that waits for a click, opened while the fight's song fades: the first song starts under it, and only once.</summary>
        [TestCase(0x18, 0x48, TestName = "TheFirstSongStartsUnderAWaitingView(load)")]
        [TestCase(0x08, 0x20, TestName = "TheFirstSongStartsUnderAWaitingView(swap)")]
        public void TheFirstSongStartsUnderAWaitingView(int row, int col)
        {
            var (g, runner) = InventoryInAFight();
            void Pass(int ticks) { for (int k = 0; k < ticks; k++) { g.Clock.Ticks++; runner.Advance(1, null); } }
            void Press(int down, int up, int button)
            {
                Mouse.OnEvent(g, down, button, row, col);
                Pass(2);
                Mouse.OnEvent(g, up, 0, row, col);
                Pass(2);
            }
            Taken(g);
            Press(Mouse.EventLeftDown, Mouse.EventLeftUp, Mouse.ButtonLeft);
            Assert.That(MusicPlayer.FadingOut(g), "the view opens before the fade is over");
            Pass(Fade);
            Assert.That((g.Music.Song, MusicPlayer.SequenceVolume(g)), Is.EqualTo((MusicPlayer.LevelSong, g.Music.Volume)));
            Press(Mouse.EventRightDown, Mouse.EventRightUp, Mouse.ButtonRight);
            Assert.That(g.UiScreen, Is.EqualTo(WorldClicks.ScreenInventory), "the view was open: it took the click that else leaves the inventory");
            Assert.That(Taken(g).Count(c => c.Contains("song 1")), Is.EqualTo(1), "started once");
        }

        [Test]
        public void ThePlayersVolumesScaleTheGames()
        {
            var g = World(out _);
            MusicPlayer.SetVolume(g, MenzoMusic.StartVolume);
            MusicPlayer.Play(g, LevelGroup, MusicPlayer.LevelSong);
            Assert.That(MusicPlayer.SequenceVolume(g), Is.EqualTo(90), "a song starts at the music's volume");
            MusicPlayer.SetPlayerVolume(g, 50);
            Assert.That(MusicPlayer.SequenceVolume(g), Is.EqualTo(45));
            MusicPlayer.SetVolume(g, 75);
            Assert.That(MusicPlayer.SequenceVolume(g), Is.EqualTo(38), "and any change reaches it, rounded");
            Taken(g);

            SoundQueue.SetPlayerVolume(g, 50);
            SoundQueue.Play(g, 3);
            Assert.That(g.Events.TryTake(out var e) ? e.Sound.Volume : -1, Is.EqualTo(128));
        }
    }
}
