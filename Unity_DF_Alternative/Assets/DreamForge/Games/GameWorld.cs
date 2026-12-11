// SPDX-License-Identifier: GPL-3.0-only
// The game state of a game whose world runs on the simulation (docs/architecture.md, "Simulation"): the tables the
// rules read, filled from the game's files as the original's start-up reads them (revenloft-re src/res/gamedata.c),
// then the party, time and level from a save (save_read). The presentation starts it and pumps it; it never writes it.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    /// <summary>What a game whose world runs on the simulation adds to its profile.</summary>
    public sealed class WorldRules
    {
        /// <summary>The game's main loop on the state (the original's game_main_loop).</summary>
        public Func<GameState, IEnumerable<Request>> Loop;
        /// <summary>The game's own story rules on the state.</summary>
        public Func<GameState, IStoryHooks> Story;
        /// <summary>The game's rule for hostile figure types, by type number (mon_type_is_hostile).</summary>
        public Func<int, bool> IsHostileType;
        /// <summary>The INIT entry the world's sounds count from (gd->snd_base_world).</summary>
        public int WorldSoundEntry;
    }

    public static class GameWorld
    {
        /// <summary>
        /// A state for <paramref name="profile"/>'s game before a save is read: the levels from <paramref name="levels"/>,
        /// the figure types (NPCS.DAT), the fixtures' block radii and frames, the sky sets and the world sound base (INIT), the view layout, the view tables
        /// (SINTAB), the palette set of each level, the click tables and the game's story rules. <paramref name="read"/>
        /// gives a file's bytes by name.
        /// </summary>
        public static GameState Create(GameProfile profile, LevelsFile levels, Func<string, byte[]> read)
        {
            var w = profile.World ?? throw new ArgumentException($"{profile.Key}'s world does not run on the simulation", nameof(profile));
            var g = new GameState { Clicks = profile.Clicks ?? new ClickTables(), Controls = profile.Screen?.Controls };
            g.LevelSource = n => n >= 0 && n < levels.Count ? levels.ReadLevel(n, profile.Levels) : null;
            var npcs = NpcTypes.Parse(read("NPCS.DAT"), profile.NpcTypes);
            g.MonsterTypes = Enumerable.Range(0, npcs.Count).Select(i => new MonsterType
            {
                Radius = npcs[i].Radius, HitDice = npcs[i].HitDice, Flags = npcs[i].Flags,
                OpensDoors = (npcs[i].MoveBits & 0x40) != 0, Ghost = (npcs[i].MoveBits & 0x80) != 0, Hostile = w.IsHostileType(i),
                Wait = npcs[i].Wait, Frames = npcs[i].Frames,
            }).ToArray();
            var init = read("INIT");
            var types = GameInit.Parse(init, profile.Init);
            g.FixtureRadius = types.ObjectTypes.Select(o => o.BlockRadius).ToArray();
            g.FixtureFrames = types.ObjectTypes.Select(o => o.Frames).ToArray();
            g.SkyObjects = types.SkySets.Select(s => (SkyObject[])s.Objects.Clone()).ToArray();
            g.ViewLayout = profile.View;
            g.WorldSoundBase = Decals.TextureBase(init, w.WorldSoundEntry);      // res_init_read_entry
            g.View = ViewTables.Parse(read("SINTAB"));
            g.PaletteSetByLevel = Enumerable.Range(0, levels.Count).Select(n => PlayScreen.PaletteSet(profile.Screen, n)).ToArray();
            g.Story = w.Story(g);
            return g;
        }

        /// <summary>
        /// Takes the game over from <paramref name="save"/> (<see cref="GameState.ReadSave"/>). A developer's start puts
        /// the party in the middle of cell (<paramref name="x"/>, <paramref name="y"/>) of level <paramref name="level"/>
        /// instead, facing 0; without a save the rest of the state stays as created.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the developer's start in a chosen level and cell (LevelLoader's inspector fields); the original starts from a save")]
        public static void Start(GameState g, SaveGame save, int level = -1, int x = 0, int y = 0)
        {
            if (save != null) g.ReadSave(save);
            if (level < 0) return;
            g.EnterLevel(level);
            g.PartyX = x << 16 | 0x8000;
            g.PartyY = y << 16 | 0x8000;
            g.Facing = 0;
            g.UpdateFixtureFlag();
        }
    }
}
