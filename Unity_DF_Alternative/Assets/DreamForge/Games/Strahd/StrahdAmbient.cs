// SPDX-License-Identifier: GPL-3.0-only
// Strahd's ambience after each frame (revenloft-re src/app/code2/main.c, snd_update_ambient and snd_start_area_music):
// the level's music follows the distance to the nearest hostile figure, and now and then a random ambient sound of the
// level and the time of day is queued.
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdAmbient
    {
        /// <summary>The farthest distance <see cref="NearestHostileDistance"/> gives, in cells.</summary>
        public const int FarthestHostile = 0xf;
        /// <summary>The figure type that never counts as near (mon_nearest_hostile_dist skips it).</summary>
        public const int SkippedType = 8;
        /// <summary>The ambient sound's queue slot and priority (snd_sfx_queue(m, 0xff, 1, 6)).</summary>
        public const int SoundSlot = 1, SoundPriority = 6;

        /// <summary>
        /// After a frame: the music by the distance n to the nearest hostile figure: farther than one cell the level's song 1
        /// (from song 2 it goes on where it was halted, faded in; else from its start), at volume 100 - (n - 1) and tempo
        /// 107 - (n - 1) / 2, closer and louder and faster; within one cell song 2 at volume and tempo 100 (MusicPlayer: the
        /// volume reaches a song only at the driver's full volume, as the original's). Then with a chance of 32
        /// in 32768 (a random number times 1000, shifted right by 15, above 0x3e6) the level's random ambient sound
        /// (<see cref="StartAreaSound"/>). The random number is drawn every time, music or not.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "snd_update_ambient")]
        public static void Update(GameState g)
        {
            if (g.Here == null) return;     // no level: nothing to hear (the original always has one)
            int n = NearestHostileDistance(g);
            // ==== Stage "sound", area "music in the simulation": song 1 or 2 by the distance n (begin) ====
            var music = g.Music;
            if (n > 1)
            {
                if (music.Song != MusicPlayer.LevelSong)
                {
                    if (music.Song == MusicPlayer.NearSong) MusicPlayer.Switch(g, MusicPlayer.LevelSong, music.FadeTime);
                    else MusicPlayer.Start(g, MusicPlayer.LevelSong);
                }
                n--;
                MusicPlayer.SetVolume(g, 100 - n);
                MusicPlayer.SetTempo(g, 107 - n / 2);
            }
            else if (music.Song != MusicPlayer.NearSong)
            {
                MusicPlayer.Start(g, MusicPlayer.NearSong);
                MusicPlayer.SetVolume(g, 100);
                MusicPlayer.SetTempo(g, 100);
            }
            // ==== Stage "sound", area "music in the simulation": song 1 or 2 by the distance n (end) ====
            if ((int)((uint)(g.Random.Next() * 1000) >> 15) > 0x3e6) StartAreaSound(g);
        }

        /// <summary>
        /// The level's random ambient sound: by level, at night (21 to 4 o'clock) another range on some levels, an
        /// absolute RES6 sample number (no sound base) queued in slot 1 with priority 6; other levels are silent. The
        /// ranges of levels 28 and 29 (32 to 34) and of level 6 (34 to 37) share sound 34, as in the original.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "snd_start_area_music")]
        public static void StartAreaSound(GameState g)
        {
            int h = g.Clock.TimeOfDay >> 16;
            bool night = h >= 21 || h <= 4;
            int m = -1;
            switch (g.Level)
            {
                case 22: m = 0; break;
                case 9: case 23: case 24: case 25: case 26: case 31: m = Pick(g, 3) + (night ? 4 : 1); break;
                case 11: m = Pick(g, 4) + (night ? 11 : 7); break;
                case 1: m = 15; break;
                case 2: m = Pick(g, 2) + 16; break;
                case 0: m = Pick(g, 2) + 18; break;
                case 8: m = Pick(g, 2) + (night ? 22 : 20); break;
                case 3: m = Pick(g, 2) + 24; break;
                case 4: m = Pick(g, 2) + 26; break;
                case 12: case 13: case 14: m = Pick(g, 3) + 28; break;
                case 28: case 29: m = Pick(g, 3) + 32; break;
                case 6: m = Pick(g, 4) + 34; break;
                case 5: m = Pick(g, 4) + 38; break;
                case 16: case 17: m = Pick(g, 4) + 42; break;
            }
            if (m != -1) SoundQueue.Queue(g, m, SoundQueue.FullVolume, SoundSlot, SoundPriority);
        }

        // (unsigned)rng_next() * k / 0x8000: one of k, from a random number 0 to 0x7FFF.
        static int Pick(GameState g, int k) => (int)((uint)g.Random.Next() * (uint)k / 0x8000);

        /// <summary>
        /// The distance in cells to the nearest present hostile figure of the level, type 8 excepted: the larger of its
        /// column and row distance to the party, rounded; <see cref="FarthestHostile"/> when none is nearer.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/kinds.c", "mon_nearest_hostile_dist")]
        public static int NearestHostileDistance(GameState g)
        {
            int nearest = FarthestHostile;
            var monsters = g.Here.Monsters;
            for (int i = 0; i < monsters.Count; i++)
            {
                var m = monsters[i];
                if (m.Absent) continue;
                if (m.Type == SkippedType) continue;
                if (!g.TypeNumbered(m.Type).Hostile) continue;
                int dc = System.Math.Abs(m.Col - g.PartyX), dr = System.Math.Abs(m.Row - g.PartyY);
                int dist = ((dc > dr ? dc : dr) + 0x8000) >> 16;
                if (dist < nearest) nearest = dist;
            }
            return nearest;
        }
    }
}
