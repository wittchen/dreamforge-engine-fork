// SPDX-License-Identifier: GPL-3.0-only
// Entering a level (revenloft-re src/game/level/load.c): the quest flags the level sets, the old level kept in memory
// (the original writes it to its work file), the level read the first time through the game's level source with its
// figures, fixtures and floor items placed in life records, or taken as it was left; then the light and the sky
// (SkyClock), the fog limit, the palette set and the timed scripts' phase; in step movement the figures snap to the grid,
// and a party that is down meets its defeat (CombatFlow). Which figures are present and what arriving starts are the
// game's (IStoryHooks). Unless its music already plays (its group, song 1), the music fades out while the level is read,
// and the game waits for the fade before the level's music fades in.
using System;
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
        /// fade and fades the level's music in (<see cref="MusicPlayer"/>); with <paramref name="keepMusic"/> the music is left as it is. What the game's rules say on the way is said where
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
        public static IEnumerable<Request> Enter(GameState g, int level, bool keepMusic = false)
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
                    g.Levels[level] = here = new LevelState(level, data, g.Numbers.Groups);
                    Place(g, here);
                }
            }
            g.Here = here;
            int music = here == null || keepMusic ? -1 : g.Numbers.LevelMusic?.Invoke(g, here) ?? here.Data.Header.Music;
            if (music >= 0 && !LevelMusicPlays(g, music)) MusicPlayer.FadeOut(g, g.Music.FadeTime);     // stage "sound", area "music in the simulation"
            g.DrawList.Build(new DrawScene());      // empty: the old level's entries are gone
            if (here != null && g.Story != null) yield return Request.Call(g.Story.SetPresence());     // level_read, after the figures are read or taken back
            if (here != null && g.StepMovement) Monsters.SnapToGrid(g);                                 // level_read
            SkyClock.EnterLevel(g, level);
            if (here != null) Settle(g, here);
            else Ticks.Pop(g);
            // ==== Stage "sound", area "music in the simulation": the level's music (begin) ====
            if (music >= 0 && !LevelMusicPlays(g, music))
            {
                yield return Request.Call(MusicPlayer.WaitFade(g));
                MusicPlayer.PlayFade(g, music, MusicPlayer.LevelSong, g.Music.FadeTime);
            }
            // ==== Stage "sound", area "music in the simulation": the level's music (end) ====
            int set = g.Numbers.WallSetPalette >= 0 && here != null ? here.Data.Header.WallSet + g.Numbers.WallSetPalette
                : level >= 0 && level < g.PaletteSetByLevel.Length ? g.PaletteSetByLevel[level] : 0;
            if (set == 0 && g.PaletteSet == 0) g.PaletteSet = -1;
            if (here != null && g.Story != null) yield return Request.Call(g.Story.BeforeColours());
            yield return Request.Call(SetPaletteSet(g, set));
            g.WorldActive = savedWorldActive;
            if (here != null && g.Story != null) yield return Request.Call(g.Story.Arrive(level, old));  // level_arrival_events, the story part of level_enter, level_arrival_quests
            g.TimedScriptPhase = 0;
            g.TimedScriptMark = 0;
            yield return Request.Call(CombatFlow.CheckAllDown(g));
        }

        /// <summary>The music group and song that belong to the place the party is in: the level header's, or the game's own (<see cref="WorldNumbers.PlaceMusic"/>).</summary>
        public static (int Group, int Song) PlaceMusic(GameState g) => g.Numbers.PlaceMusic?.Invoke(g) ?? (g.Here.Data.Header.Music, MusicPlayer.LevelSong);

        // Whether the level's music plays: its group is the loaded one and song 1 the current (snd_music_get_group, _get_song).
        static bool LevelMusicPlays(GameState g, int group) => g.Music.Group == group && g.Music.Song == MusicPlayer.LevelSong;

        /// <summary>The life records of a level read for the first time: its figures, fixtures and floor items.</summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_read")]
        static void Place(GameState g, LevelState here)
        {
            var lv = here.Data;
            for (int k = 0; k < lv.NpcSpawns.Length; k++)
            {
                var m = PlaceMonster(g, lv, lv.NpcSpawns[k]);
                if (m.Walk != null && g.StepMovement && Monsters.Snaps(g, m)) Monsters.Centre(m);     // before items are looked for on its place
                g.Numbers.Records.Placed(g, LifeKind.Figure, m, lv.NpcSpawns[k]);
                here.Monsters.Add(m);
            }
            for (int k = 0; k < lv.ObjectSpawns.Length; k++)
            {
                var s = lv.ObjectSpawns[k];
                var f = new PlacedObject
                {
                    Row = s.Y << 16 | s.YFraction, Col = s.X << 16 | s.XFraction, Type = (ushort)s.Type,
                    StateBits = (s.Facing & 7) << 3, Cell = (ushort)(s.Y * lv.Width + s.X),
                };
                f.Raise = RaiseOfFixture(g, here, f);
                if (Array.IndexOf(g.Numbers.HoldingFixtures, f.Type) >= 0) f.Holds = new[] { -1, -1 };
                g.Numbers.Records.Placed(g, LifeKind.Fixture, f, s);
                here.Fixtures.Add(f);
                if (g.Numbers.Groups.Of(s.Type, out int group, out _)) here.GroupFixture[group] = k;
            }
            foreach (var s in lv.ItemSpawns)
            {
                var item = PlaceFloorItem(g, lv, s);
                if (Carried(here, item) || Held(here, item)) continue;
                item.Raise = TopOfFixture(g, here, item);
                g.Numbers.Records.Placed(g, LifeKind.FloorItem, item, s);
                here.FloorItems.Add(item);
            }
        }

        // How far above the floor a new fixture is: hung by its type, else on top of the first fixture placed on the same spot.
        [PortedFrom("menzo-code2", "0x0002ce24, 0x0002cdcc")]
        static int RaiseOfFixture(GameState g, LevelState here, PlacedObject f)
        {
            var types = g.DrawTables?.FixtureTypes;
            var n = g.Numbers;
            if (n.HangingOffset > 0 && types != null && DrawScene.TypeIn(types, f.Type).HeightOffset == n.HangingOffset)
                return n.HeightOnFloor - (here.Data.Header.TwoRowsFlag == 0 ? n.HungInOneRow : n.HangingOffset);
            return TopOfFixture(g, here, f);
        }

        // The height of the first placed fixture on the same spot as <paramref name="o"/>, 0 with none.
        [PortedFrom("menzo-code2", "0x0002cbb0")]
        static int TopOfFixture(GameState g, LevelState here, PlacedObject o)
        {
            foreach (var f in here.Fixtures)
                if (f.Row == o.Row && f.Col == o.Col) return f.Type < g.FixtureHeight.Length ? g.FixtureHeight[f.Type] : 0;
            return 0;
        }

        // An item on a figure's very place is carried by it, when that figure walks by M's rules and has a hand free; only
        // the first figure there is asked.
        [PortedFrom("menzo-code2", "0x0002cb20")]
        static bool Carried(LevelState here, PlacedObject item)
        {
            foreach (var m in here.Monsters)
            {
                if (m.Row != item.Row || m.Col != item.Col) continue;
                int free = m.Walk == null ? -1 : Array.IndexOf(m.Walk.Carried, -1);
                if (free < 0) return false;
                m.Walk.Carried[free] = item.Type;
                return true;
            }
            return false;
        }

        // An item on a holding fixture's very place lies in it while it has a place free; only the first one there is asked.
        [PortedFrom("prophet-code2", "0x00032f94")]
        static bool Held(LevelState here, PlacedObject item)
        {
            foreach (var f in here.Fixtures)
            {
                if (f.Holds == null || f.Row != item.Row || f.Col != item.Col) continue;
                int free = Array.IndexOf(f.Holds, -1);
                if (free < 0) return false;
                f.Holds[free] = item.Type;
                return true;
            }
            return false;
        }

        /// <summary>
        /// A figure from its level record: position, type, the type's flag word, facing and cell; hit points rolled (the
        /// type's hit dice in d8) when the flag word has one of <see cref="WorldNumbers.HitPointFlags"/> (S, M: bit 28 or 29), else 0; the game's fixed ones (S: 0x37 for type 8).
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
            m.Hp = (m.Flags & g.Numbers.HitPointFlags) != 0 ? (short)(Dice.Roll(g.Random, type.HitDice, 8, 0, 0) * g.Numbers.HitPointFactor) : 0;
            foreach (var (fixedType, hitPoints) in g.Numbers.FixedHitPoints)
                if (m.Type == fixedType) m.Hp = hitPoints;
            if (g.Numbers.FiguresWalkFreely) m.Walk = FigureWalkState.Facing(s.Facing);
            return m;
        }

        /// <summary>A floor item from its level record: position, type (the game's replaced one becomes its replacement; S: 0x54 becomes 0x58) and cell.</summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_place_floor_item")]
        public static PlacedObject PlaceFloorItem(GameState g, Level lv, Spawn s) => new PlacedObject
        {
            Row = s.Y << 16 | s.YFraction, Col = s.X << 16 | s.XFraction,
            Type = (ushort)(s.Type == g.Numbers.FloorItemReplaced ? g.Numbers.FloorItemReplacement : s.Type),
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
