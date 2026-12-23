// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's choice of the music after each frame: the level's song, or the group's second one while an enemy is near.
using System;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetMusic
    {
        /// <summary>The volume the game's program gives the music at its start, before the player's own setting.</summary>
        [PortedFrom("prophet-code2", "0x0003d45c")]
        public const int StartVolume = 0x5a;
        /// <summary>The music group that goes on through everything from film 0x0b on, with its only song, and the music box's.</summary>
        public const int EndGroup = 0x3d, EndSong = 0, BoxGroup = 0x31;
        /// <summary>How near an enemy in the picture is a fight at once, and how near one the party does not see, in 1/65536 of a cell.</summary>
        public const int NearSeen = 0x20000, NearUnseen = 0x15000;
        /// <summary>For how many seconds one that is not seen has to be near.</summary>
        public const int UnseenSeconds = 5;
        const int TicksPerSecond = 0x12;
        /// <summary>The figure's flags that make it no danger: turned, held, fleeing, dead, hidden, absent, and two that nothing names (0x100, 0x200).</summary>
        const int Harmless = 0x3000b19;

        /// <summary>
        /// After a frame: the second song of the loaded group from its start while an enemy is near, else its first, which
        /// goes on where the second had cut it off. Group 0x3d stays; the music box is heard to its end, then the level's
        /// music comes back.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0003b470, 0x0003c144")]
        [OriginalBug("DF-E580", "as in Menzoberranzan: the level's song was to fade in once no enemy was near, but the volume set right after it ended the fade at once: a hard cut",
                     "it fades in, as decided for Menzoberranzan (owner, 23 December 2026)", "0x0003b470")]
        [OriginalBug("DF-E640", "the second song of the desert's group 0x0c is the only one that ends by itself, after 39 seconds: a longer fight there went on in silence",
                     "it starts anew while an enemy is near (owner, 23 December 2026)", "0x0003b470")]
        [NotOriginal(NotOriginalKind.Addition, "without a level or a loaded group nothing is chosen")]
        public static void Follow(GameState g, ProphetHooks hooks)
        {
            if (g.Here == null || g.UiScreen == Conversation.ScreenConversation) return;
            int song = EnemyNear(g, hooks) ? MusicPlayer.NearSong : MusicPlayer.LevelSong;
            var m = g.Music;
            if (m.Group == EndGroup || m.Group == MusicState.None) return;
            if (m.Group == BoxGroup)
            {
                if (m.Song == MusicState.None || MusicPlayer.SongEnded(g)) MusicPlayer.Play(g, hooks.LevelGroup, song);
            }
            else if (song == MusicPlayer.LevelSong && m.Song == MusicPlayer.NearSong) MusicPlayer.Switch(g, song, m.FadeTime);
            else
            {
                if (song == MusicPlayer.NearSong && MusicPlayer.SongEnded(g)) MusicPlayer.Stop(g);
                MusicPlayer.Start(g, song);
            }
        }

        /// <summary>The music group and song that belong to the place: the level's, or those of the end once it has begun.</summary>
        [PortedFrom("prophet-code2", "0x00017828")]
        [OriginalBug("DF-E641", "the music of the end was not part of the game's state: after a load it was missing (level 3 has none of its own), the music switched off and on asked for a song the group does not have, " +
                                "and an older game loaded from there kept it, or at least its volume",
                     "it belongs to the state the save holds (owner, 23 December 2026)", "0x00017828, 0x00034304")]
        public static (int Group, int Song) OfPlace(ProphetHooks hooks) => hooks.EndHasBegun ? (EndGroup, EndSong) : (hooks.LevelGroup, MusicPlayer.LevelSong);

        /// <summary>The music of the end, unless it plays: at its film's volume (DF-E641).</summary>
        internal static void StartEnd(GameState g)
        {
            if (g.Music.Group == EndGroup) return;
            MusicPlayer.SetVolume(g, ProphetFilms.FilmVolume);
            MusicPlayer.PlayFade(g, EndGroup, EndSong, g.Music.FadeTime);
        }

        /// <summary>
        /// Whether the party is in a fight, for the music: an enemy in the picture nearer than two cells, or for more than
        /// five seconds one nearer than 1.3 cells that is not seen; the larger of the column's and the row's distance counts.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0003b320")]
        static bool EnemyNear(GameState g, ProphetHooks hooks)
        {
            bool unseen = false;
            foreach (var m in g.Here.Monsters)
            {
                if ((m.Flags & Harmless) != 0 || !ProphetFigures.Hostile(g, m)) continue;
                int distance = Math.Max(Math.Abs(m.Col - g.PartyX), Math.Abs(m.Row - g.PartyY));
                if (!Monsters.InView(g, m.Cell)) unseen |= distance < NearUnseen;
                else if (distance < NearSeen) return true;
            }
            uint now = g.Clock.Ticks / TicksPerSecond;
            if (!unseen) hooks.UnseenSince = 0;
            else if (hooks.UnseenSince == 0) hooks.UnseenSince = now;
            return unseen && unchecked(now - hooks.UnseenSince) > UnseenSeconds;
        }
    }
}
