// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's choice of the music (Games/Prophet/ProphetMusic) and its sounds, which play out (SoundState.PlaysOut).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetMusicTests
    {
        const int Centre = 0x8000, LevelGroup = 7, InView = 0x40;

        static GameState World(out PlacedObject enemy)
        {
            var g = MonsterTests.World();
            g.Here.Data.Header.Music = LevelGroup;
            g.PartyX = g.PartyY = 10 << 16 | Centre;
            enemy = new PlacedObject { Type = 1, Row = 10 << 16 | Centre, Col = 10 << 16 | Centre };
            g.Here.Monsters.Add(enemy);
            g.Music.VolumeHolds = true;
            g.Story = new ProphetHooks(g);
            g.Clock.Ticks = 1000;
            MusicPlayer.Play(g, LevelGroup, MusicPlayer.LevelSong);
            return g;
        }

        // The enemy so far to the east, its cell in the picture or not.
        static void Stand(GameState g, PlacedObject enemy, int distance, bool seen)
        {
            enemy.Col = g.PartyX + distance;
            enemy.Cell = (enemy.Row >> 16) * g.Here.Data.Width + (enemy.Col >> 16);
            var cell = g.Here.Data.Cells[enemy.Cell];
            g.Here.Data.SetWordAt(enemy.Cell, (ushort)(seen ? cell.Word | InView : cell.Word & ~InView));
        }

        static int Song(GameState g)
        {
            g.Story.UpdateAmbient();
            return g.Music.Song;
        }

        [Test]
        public void AnEnemySeenIsAFightAtOnceAndOneNotSeenAfterFiveSeconds()
        {
            const int second = 18;
            var g = World(out var enemy);
            Stand(g, enemy, ProphetMusic.NearSeen, true);
            Assert.That(Song(g), Is.EqualTo(MusicPlayer.LevelSong), "two cells away");
            Stand(g, enemy, ProphetMusic.NearSeen - 1, true);
            Assert.That(Song(g), Is.EqualTo(MusicPlayer.NearSong), "nearer, in the picture");

            Stand(g, enemy, ProphetMusic.NearSeen - 1, false);
            Assert.That(Song(g), Is.EqualTo(MusicPlayer.LevelSong), "not in the picture");
            Assert.That(MusicPlayer.SequenceVolume(g), Is.Zero, "DF-E580: it fades in");
            g.Clock.Ticks += 20 * second;
            Assert.That(Song(g), Is.EqualTo(MusicPlayer.LevelSong), "as long as it likes");

            Stand(g, enemy, ProphetMusic.NearUnseen - 1, false);
            Assert.That(Song(g), Is.EqualTo(MusicPlayer.LevelSong), "beside the party, not seen");
            g.Clock.Ticks += 5 * second;
            Assert.That(Song(g), Is.EqualTo(MusicPlayer.LevelSong), "five seconds");
            g.Clock.Ticks += second;
            Assert.That(Song(g), Is.EqualTo(MusicPlayer.NearSong), "more than five");
        }

        [Test]
        public void WhoIsNoDangerIsNoFight()
        {
            var g = World(out var enemy);
            Stand(g, enemy, 0x10000, true);
            foreach (int flag in new[] { 1, 8, 0x10, 0x100, 0x200, PlacedObject.DeadBit, ProphetFigures.HiddenBit, PlacedObject.AbsentBit, ProphetFigures.PeacefulBit })
            {
                enemy.Flags = flag;
                Assert.That(Song(g), Is.EqualTo(MusicPlayer.LevelSong), flag.ToString("x"));
            }
            enemy.Flags = 0;
            MusicPlayer.Play(g, ProphetMusic.EndGroup, MusicPlayer.LevelSong);
            Assert.That(Song(g), Is.EqualTo(MusicPlayer.LevelSong), "group 0x3d goes on through everything");
        }

        /// <summary>DF-E640: the one second song without a loop starts anew while the fight lasts, and the first song still goes on where it was after it.</summary>
        [Test]
        public void ASecondSongThatEndsStartsAnew()
        {
            var g = World(out var enemy);
            g.Music.SongIntervals = (group, song) => song == MusicPlayer.NearSong ? 120 : -1;
            int starts = 0;
            void Follow()
            {
                g.Story.UpdateAmbient();
                while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.PlayMusic && e.Sound.Describe(e.Kind).Contains("song 2")) starts++;
            }
            Stand(g, enemy, 0x10000, true);
            Follow();
            g.Clock.Ticks += 10;
            Follow();
            Assert.That(starts, Is.EqualTo(1), "still playing");
            g.Clock.Ticks += 20;
            Follow();
            Assert.That((starts, g.Music.Song), Is.EqualTo((2, MusicPlayer.NearSong)));
            enemy.Dead = true;
            while (g.Events.TryTake(out _)) { }
            g.Story.UpdateAmbient();
            var after = new List<string>();
            while (g.Events.TryTake(out var e)) if (e.IsSoundCommand) after.Add(e.Sound.Describe(e.Kind));
            Assert.That(after.Any(c => c.Contains("song 1 resumed")), string.Join("; ", after));
        }

        // ------------------------------------------------------------------ with the game's files

        static readonly GameProfile Prophet = StoneProphet.Profile;

        static byte[] Read(string name) => File.ReadAllBytes(GameData.Require(Prophet.Key, name));

        static GameState Start(byte[] save = null)
        {
            var saves = DataPaths.SaveFiles(GameData.Require(Prophet.Key, "INIT"), DataPaths.Folders(Prophet.Key, null));
            if (saves.Count == 0) Assert.Ignore("SAVE01/SAVE.DAT not found");
            var g = StoneProphetFilmTests.Short(GameWorld.Create(Prophet, LevelsFile.Open(GameData.Require(Prophet.Key, "LEVELS.DAT")), Read));
            TestWorld.RunClicking(g, GameWorld.Start(g, SaveGame.Parse(save ?? File.ReadAllBytes(saves[0]), Prophet.Saves)));
            return g;
        }

        /// <summary>DF-E641: the music of the end is there after a load and after the music was off, and an older game has its level's again.</summary>
        [Test]
        public void TheMusicOfTheEndBelongsToTheSave()
        {
            var g = Start();
            byte[] before = SaveGames.Files(g, "before")[SaveGames.SaveFile];
            Assert.That(g.Music.Volume, Is.EqualTo(100), "a load sets it");
            Assert.That(LevelEntry.PlaceMusic(g), Is.EqualTo((11, MusicPlayer.LevelSong)));
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 0x28));
            byte[] keeping = SaveGames.Files(g, "keeping")[SaveGames.SaveFile];
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 0));
            ((ProphetHooks)g.Story).EndState = 2;
            byte[] ended = SaveGames.Files(g, "ended")[SaveGames.SaveFile];

            var h = Start(ended);
            Assert.That((h.Music.Group, h.Music.Song), Is.EqualTo((0x3d, 0)));
            Assert.That(LevelEntry.PlaceMusic(h), Is.EqualTo((0x3d, 0)), "for the options");
            TestWorld.RunClicking(h, LevelEntry.Enter(h, 2));
            Assert.That((h.Music.Group, h.Music.Volume), Is.EqualTo((0x3d, 70)), "through every level");
            TestWorld.RunClicking(h, h.ReadSave(SaveGame.Parse(before, Prophet.Saves)));
            Assert.That((h.Music.Group, h.Music.Song, h.Music.Volume), Is.EqualTo((11, MusicPlayer.LevelSong, 100)));

            var k = Start(ended);
            TestWorld.RunClicking(k, k.ReadSave(SaveGame.Parse(keeping, Prophet.Saves)));
            Assert.That((k.Music.Group, k.Music.Song), Is.EqualTo((1, MusicPlayer.LevelSong)), "level 0x28 goes on with what plays, but not with the end's");
        }

        /// <summary>The desert's two songs come by turns, but the first goes on when the level before had it already.</summary>
        [Test]
        public void TheDesertKnowsWhichOfItsSongsItHas()
        {
            const int same = 0x25, other = 0;
            var g = Start();
            var hooks = (ProphetHooks)g.Story;
            int Into(int level)
            {
                TestWorld.RunClicking(g, LevelEntry.Enter(g, level));
                Assert.That(hooks.LevelGroup, Is.EqualTo(g.Music.Group), $"level {level}");
                return g.Music.Group;
            }
            Assert.That(new[] { Into(other), Into(ProphetDesert.Level), Into(same), Into(ProphetDesert.Level), Into(other), Into(ProphetDesert.Level) },
                        Is.EqualTo(new[] { 2, 12, 11, 11, 2, 12 }));
            Into(same);
            MusicPlayer.Start(g, MusicPlayer.NearSong);
            Assert.That(Into(ProphetDesert.Level), Is.EqualTo(11), "the fight's song does not go on");

            Into(other);
            Assert.That(Into(ProphetDesert.Level), Is.EqualTo(12));
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 3, "desert"), Is.True);
            while (g.Events.TryTake(out _)) { }
            var loaded = new Out<bool>();
            TestWorld.RunClicking(g, SaveGames.Load(g, store, 3, loaded));
            Assert.That((loaded.Value, hooks.LevelGroup, g.Music.Group), Is.EqualTo((true, 12, 12)), "the save keeps which it has");
            while (g.Events.TryTake(out var e)) Assert.That(e.Kind, Is.Not.EqualTo(GameEventKind.PlayMusic), "it plays on over the load");
        }

        /// <summary>A party that falls into another level cries out there, after the sound of the way, which would cut the cry short.</summary>
        [Test]
        public void WhoFallsIsHeardWhereTheyComeOut()
        {
            const int way = 0x4f;
            var g = Start();
            CellRecord pit = null;
            int from = Enumerable.Range(0, Prophet.LevelCount).First(n => n != g.Level && (pit = g.LevelSource(n)?.Records.Find(
                r => r.Kind == g.LevelLayout.PitKind && ExitDestination.Of(r, g.LevelLayout.ExitTarget).Level is var to && to != n && to != g.Level && to != ProphetDesert.Level)) != null);
            TestWorld.RunClicking(g, LevelEntry.Enter(g, from));
            g.PartyHeight = MenzoHeight.Floor;
            pit.Flags |= 1;
            while (g.Events.TryTake(out _)) { }
            TestWorld.RunClicking(g, ProphetCells.Touched(g, pit.X, pit.Y, pit, new Out<int>()));
            Assert.That(g.Level, Is.Not.EqualTo(from));
            var heard = new List<int>();
            while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.PlaySample) heard.Add(e.Sound.Sample - g.WorldSoundBase);
            Assert.That(heard[0], Is.EqualTo(way));
            Assert.That(heard[1], Is.EqualTo(0x5a).Or.EqualTo(0x5f));
        }

        /// <summary>The view that rolls away is the one from above the pit, also where the level below has other colours, which draw the new view.</summary>
        [Test]
        public void TheViewAboveThePitRollsAway()
        {
            var g = Start();
            if (g.Level != ProphetDesert.Level) TestWorld.RunClicking(g, LevelEntry.Enter(g, ProphetDesert.Level));
            var pit = g.Here.Data.Records.Find(r => r.Kind == g.LevelLayout.PitKind);
            Assert.That(g.LevelSource(ExitDestination.Of(pit, g.LevelLayout.ExitTarget).Level).Header.WallSet, Is.Not.EqualTo(g.Here.Data.Header.WallSet));
            g.PartyHeight = MenzoHeight.Floor;
            pit.Flags |= 1;
            int before = g.Scene.Version, rolled = -1;
            var runner = new SequenceRunner(ProphetCells.Touched(g, pit.X, pit.Y, pit, new Out<int>()));
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(10, null))
            {
                if (g.Scene.RolledUp == 0x100) rolled = g.Scene.Version;
                g.Input.Buttons ^= 1;
            }
            Assert.That(rolled, Is.EqualTo(before));
        }

        /// <summary>The fixture that speaks does so once, seen and near, and the save remembers it.</summary>
        [Test]
        public void TheVoiceAtTheFixtureIsHeardOnce()
        {
            var g = Start();
            TestWorld.RunClicking(g, LevelEntry.Enter(g, 5));
            var f = g.Here.Fixtures.Single(x => x.Type == ProphetVoice.Fixture);
            var word = g.Here.Data.Cells[f.Cell].Word;
            void See(bool seen) => g.Here.Data.SetWordAt(f.Cell, (ushort)(seen ? word | InView : word & ~InView));
            int Voices()
            {
                while (g.Events.TryTake(out _)) { }
                ProphetVoice.Step(g);
                int voices = 0;
                while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.PlaySample && e.Sound.File == SoundQueue.VoicesFile) voices++;
                return voices;
            }
            g.PartyX = f.Col + ProphetVoice.Near + 1;
            g.PartyY = f.Row;
            See(true);
            Assert.That(Voices(), Is.Zero, "too far");
            g.PartyX--;
            See(false);
            Assert.That(Voices(), Is.Zero, "not seen");
            See(true);
            Assert.That((Voices(), Voices()), Is.EqualTo((1, 0)));
            var bytes = new byte[ProphetRecords.OtherSize];
            var records = new ProphetRecords();
            records.Write(LifeKind.Fixture, f, bytes, 0);
            Assert.That(records.Read(LifeKind.Fixture, bytes, 0).Flags, Is.EqualTo(f.Flags).And.Not.Zero);
        }

        /// <summary>What a flush finds while a sample plays is dropped, as the original's; one whose length is not known holds nothing up.</summary>
        [Test]
        public void ASoundThatPlaysIsNotCutByOneThatWasQueued()
        {
            var g = World(out _);
            var length = 10;
            g.Sound.SampleTicks = (file, sample) => length;
            var played = new List<int>();
            void Flush(int sample)
            {
                SoundQueue.Queue(g, sample, SoundQueue.FullVolume, 1, 2);
                SoundQueue.Flush(g);
                while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.PlaySample) played.Add(e.Sound.Sample);
            }
            g.Sound.PlaysOut = true;
            Flush(1);
            Flush(2);
            g.Clock.Ticks += 10;
            Flush(3);
            Assert.That(played, Is.EqualTo(new[] { 1, 3 }), "the second is gone, not late");
            length = -1;
            g.Clock.Ticks += 10;
            Flush(4);
            Flush(5);
            Assert.That(played.Skip(2), Is.EqualTo(new[] { 4, 5 }));
            g.Sound.PlaysOut = false;
            length = 10;
            Flush(6);
            Flush(7);
            Assert.That(played.Skip(4), Is.EqualTo(new[] { 6, 7 }), "in the other games the new one cuts it");
        }
    }
}
