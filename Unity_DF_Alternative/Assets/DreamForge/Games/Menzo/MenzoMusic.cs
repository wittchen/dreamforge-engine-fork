// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's choice of the music after each frame: the level's song, or its second one while an enemy is near.
using System;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoMusic
    {
        /// <summary>The volume the game's program gives the music at its start, before the player's own setting.</summary>
        [PortedFrom("menzo-code2", "0x00033934")]
        public const int StartVolume = 0x5a;
        /// <summary>From this distance on, in cells, no enemy counts as near; what no enemy at all gives.</summary>
        public const int Near = 3, Farthest = 0xf;
        /// <summary>The level whose second song never plays.</summary>
        const int LevelWithout = 0x26;

        /// <summary>
        /// After a frame, while the level's own music is the one loaded: its second song from the start while an enemy is
        /// nearer than <see cref="Near"/> cells, else its first, which goes on where the second had cut it off. Other music
        /// (a film's, a scene's) stays. The music box is heard to its end, then the level's music comes back.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00031b3c")]
        [OriginalBug("DF-E580", "the level's song was to fade in once no enemy was near, but the volume set right after it ended the fade at once: a hard cut",
                     "it fades in (Thomas, 23 December 2026)", "0x00031b3c")]
        [OriginalBug("DF-E581", "a music box switched off by hand left the level silent, near an enemy too, until the next level: its song never counted as over",
                     "the level's music comes back at once (Thomas, 23 December 2026)", "0x00031b3c, 0x000413a8")]
        public static void Follow(GameState g)
        {
            if (g.Here == null) return;
            var m = g.Music;
            int level = g.Here.Data.Header.Music;
            bool box = m.Group == MenzoStoryItems.BoxMusic;
            if (box ? m.Song != MusicState.None && !MusicPlayer.SongEnded(g) : m.Group != level) return;
            int song = g.Level != LevelWithout && NearestEnemy(g) < Near ? MusicPlayer.NearSong : MusicPlayer.LevelSong;
            if (box) MusicPlayer.Play(g, level, song);
            else if (song == MusicPlayer.LevelSong && m.Song == MusicPlayer.NearSong) MusicPlayer.Switch(g, song, m.FadeTime);
            else MusicPlayer.Start(g, song);
        }

        /// <summary>The distance in cells, rounded, to the nearest standing enemy: the larger of the column's and the row's; walls and heights do not count.</summary>
        [PortedFrom("menzo-code2", "0x0004a4e8, 0x00038c74")]
        public static int NearestEnemy(GameState g)
        {
            int nearest = Farthest;
            foreach (var m in g.Here.Monsters)
            {
                if (m.Absent || m.Dead || m.Type >= MenzoPresence.FirstPeacefulType) continue;
                int cells = (Math.Max(Math.Abs(m.Col - g.PartyX), Math.Abs(m.Row - g.PartyY)) + 0x8000) >> 16;
                if (cells < nearest) nearest = cells;
            }
            return nearest;
        }
    }
}
