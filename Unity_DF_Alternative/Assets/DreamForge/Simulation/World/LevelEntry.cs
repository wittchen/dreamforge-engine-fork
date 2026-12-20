// SPDX-License-Identifier: GPL-3.0-only
// Entering a level (revenloft-re src/game/level/load.c): the quest flags the level sets, the old level kept in memory
// (the original writes it to its work file), the level read the first time through the game's level source with its
// figures, fixtures and floor items placed in life records, or taken as it was left; then the light and the sky
// (SkyClock), the fog limit, the palette set and the timed scripts' phase; in step movement the figures snap to the grid,
// and a party that is down meets its defeat (CombatFlow). Which figures are present and what arriving starts are the
// game's (IStoryHooks). Unless its music already plays (its group, song 1), the music fades out while the level is read,
// and the game waits for the fade before the level's music fades in.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class LevelEntry
    {
        /// <summary>
        /// Enters level <paramref name="level"/>: its entry flags (the game's, also when it is the current one); nothing
        /// else when it is the current one. The current level stays in <see cref="GameState.Levels"/>; a level met for the
        /// first time is read through <see cref="GameState.LevelSource"/> and its figures, fixtures and floor items placed,
        /// one met before is taken as it was left; then the game decides which of its figures are present, and in step
        /// movement they snap to the grid (<see cref="Monsters.SnapToGrid"/>). The clock stands while the level is read; the
        /// missiles of the old level are gone, and so is the last frame's draw list. After the palette set the game's arrival rules run; at the end a party that is
        /// down meets its defeat (<see cref="CombatFlow.CheckAllDown"/>). Unless the level's music (its header's group, song
        /// 1) plays already, the music fades out before the level is read, and after it is settled the entry waits for the
        /// fade and fades the level's music in (<see cref="MusicPlayer"/>). What the game's rules say on the way is said where
        /// they say it: the entry is a sequence.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_enter")]
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_open")]
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_read")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing are the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when; " +
                                                  "without a level source there is no current level")]
        [NotOriginal(NotOriginalKind.Addition, "level_save_work keeps the level in memory (GameState.Levels) instead of its work file, and level_open takes it from there; " +
                                               "a save's work files are read into GameState.Levels when it is loaded (SaveGames.Load)")]
        [NotOriginal(NotOriginalKind.Addition, "the lead, 17.12.2026: the last frame's draw list is emptied with the level change, so until the next frame no entry " +
                                               "of the old level counts for the new level's sprite of the same number (a click's reach, the pointer, a hand's target); " +
                                               "the original keeps the old level's list until its next frame")]
        public static IEnumerable<Request> Enter(GameState g, int level)
        {
            g.Story?.LevelEntryFlags(level);
            int old = g.Level;
            if (old == level) yield break;
            Ticks.Push(g, 0);
            int savedWorldActive = g.WorldActive;
            g.WorldActive = 0;
            g.Level = level;
            if (!g.Levels.TryGetValue(level, out var here))
            {
                var data = g.LevelSource?.Invoke(level);
                if (data != null)
                {
                    g.Levels[level] = here = new LevelState(level, data);
                    Place(g, here);
                }
            }
            g.Here = here;
            if (here != null && !LevelMusicPlays(g, here)) MusicPlayer.FadeOut(g, g.Music.FadeTime);     // stage "sound", area "music in the simulation"
            g.DrawList.Build(new DrawScene());      // empty: the old level's entries are gone
            if (here != null && g.Story != null) yield return Request.Call(g.Story.SetPresence());     // level_read, after the figures are read or taken back
            if (here != null && g.StepMovement) Monsters.SnapToGrid(g);                                 // level_read
            SkyClock.EnterLevel(g, level);
            if (here != null) Settle(g, here);
            else Ticks.Pop(g);
            // ==== Stage "sound", area "music in the simulation": the level's music (begin) ====
            if (here != null && !LevelMusicPlays(g, here))
            {
                yield return Request.Call(MusicPlayer.WaitFade(g));
                MusicPlayer.PlayFade(g, here.Data.Header.Music, MusicPlayer.LevelSong, g.Music.FadeTime);
            }
            // ==== Stage "sound", area "music in the simulation": the level's music (end) ====
            int set = level >= 0 && level < g.PaletteSetByLevel.Length ? g.PaletteSetByLevel[level] : 0;
            if (set == 0 && g.PaletteSet == 0) g.PaletteSet = -1;
            yield return Request.Call(SetPaletteSet(g, set));
            g.WorldActive = savedWorldActive;
            if (here != null && g.Story != null) yield return Request.Call(g.Story.Arrive(level, old));  // level_arrival_events, the story part of level_enter, level_arrival_quests
            g.TimedScriptPhase = 0;
            g.TimedScriptMark = 0;
            yield return Request.Call(CombatFlow.CheckAllDown(g));
        }

        // Whether the level's music plays: its group is the loaded one and song 1 the current (snd_music_get_group, _get_song).
        static bool LevelMusicPlays(GameState g, LevelState here) => g.Music.Group == here.Data.Header.Music && g.Music.Song == MusicPlayer.LevelSong;

        /// <summary>The life records of a level read for the first time: its figures, fixtures and floor items.</summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_read")]
        static void Place(GameState g, LevelState here)
        {
            var lv = here.Data;
            for (int k = 0; k < lv.NpcSpawns.Length; k++) here.Monsters.Add(PlaceMonster(g, lv, lv.NpcSpawns[k]));
            for (int k = 0; k < lv.ObjectSpawns.Length; k++)
            {
                var s = lv.ObjectSpawns[k];
                here.Fixtures.Add(new PlacedObject
                {
                    Row = s.Y << 16 | s.YFraction, Col = s.X << 16 | s.XFraction, Type = (ushort)s.Type,
                    StateBits = (s.Facing & 7) << 3, Cell = (ushort)(s.Y * lv.Width + s.X),
                });
                int group = (s.Type - 2) / 3;
                if (group >= 0 && group < 10) here.GroupFixture[group] = k;
            }
            foreach (var s in lv.ItemSpawns) here.FloorItems.Add(PlaceFloorItem(lv, s));
        }

        /// <summary>
        /// A figure from its level record: position, type, the type's flag word, facing and cell; hit points rolled (the
        /// type's hit dice in d8) when the flag word has bit 28 or 29, else 0; 0x37 for type 8.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_place_monster")]
        public static PlacedObject PlaceMonster(GameState g, Level lv, Spawn s)
        {
            var type = g.TypeNumbered((ushort)s.Type);
            var m = new PlacedObject
            {
                Row = s.Y << 16 | s.YFraction, Col = s.X << 16 | s.XFraction, Type = (ushort)s.Type, Flags = type.Flags,
                StateBits = (s.Facing & 7) << 3, Cell = (ushort)(s.Y * lv.Width + s.X),
            };
            m.Hp = (m.Flags & 0x30000000) != 0 ? (short)Dice.Roll(g.Random, type.HitDice, 8, 0, 0) : 0;
            if (m.Type == 8) m.Hp = 0x37;
            return m;
        }

        /// <summary>A floor item from its level record: position, type (0x54 becomes 0x58) and cell.</summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_place_floor_item")]
        public static PlacedObject PlaceFloorItem(Level lv, Spawn s) => new PlacedObject
        {
            Row = s.Y << 16 | s.YFraction, Col = s.X << 16 | s.XFraction, Type = s.Type == 0x54 ? 0x58 : (ushort)s.Type,
            Cell = (ushort)(s.Y * lv.Width + s.X),
        };

        /// <summary>
        /// After the level is read: the clock runs again, no missiles (the list and its count), the fog range at least 1 and the fog limit from it
        /// and the Distancing option.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_settle")]
        static void Settle(GameState g, LevelState here)
        {
            Ticks.Pop(g);
            g.Missiles.Clear();
            g.MissileCount = 0;
            var header = here.Data.Header;
            if (header.FogRange == 0) header.FogRange = 1;
            g.FogLimit = ViewFog.LimitFor(header.FogRange, g.Distancing);
        }

        /// <summary>
        /// Shows palette set <paramref name="set"/>: when it changes, the play screen is drawn again
        /// (<see cref="ViewRedraw.Redraw"/>, while the level entry has the world stopped).
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "view_set_palette_set")]
        [NotOriginal(NotOriginalKind.Addition, "the frame strips marked for recapture (g_frame_recapture) are the presentation's")]
        static IEnumerable<Request> SetPaletteSet(GameState g, int set)
        {
            if (g.PaletteSet == set) yield break;
            g.PaletteSet = set;
            yield return Request.Call(ViewRedraw.Redraw(g));
        }
    }
}
