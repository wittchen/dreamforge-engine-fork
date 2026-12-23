// SPDX-License-Identifier: GPL-3.0-only
// The player of Menzoberranzan's playthrough test: what this game has beside the common player's means (WorldPlayer):
// webs, a gate, burning walls, the boat and the world map.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;

namespace DreamForge.Tests.Playthrough
{
    public sealed class MenzoPlayer : WorldPlayer
    {
        public static readonly GameProfile Menzo = Menzoberranzan.Profile;
        static LevelsFile levels;

        MenzoPlayer(GameState g, IEnumerable<Request> main) : base(g, main) { }

        /// <summary>The world of a new game, as the title leaves it (<see cref="MenzoStory.Main"/>); the same figures' chance in every run.</summary>
        public static MenzoPlayer NewGame(uint bootTicks = 0x12345)
        {
            levels ??= LevelsFile.Open(GameData.Require(Menzo.Key, "LEVELS.DAT"));
            var g = GameWorld.Create(Menzo, levels, name => Read(Menzo, name));
            g.Clock.BootTicksAtZero = bootTicks;
            IEnumerable<Request> StartThenLoop()
            {
                yield return Request.Call(GameWorld.Start(g, SaveGame.Open(GameData.RequireSave(Menzo.Key), Menzo.Saves)));
                g.PendingStoryEvent = 1;
                yield return Request.Call(Menzo.World.Loop(g));
            }
            var p = new MenzoPlayer(g, StartThenLoop());
            p.Settle();
            return p;
        }

        /// <summary>The level number the exits onto the world map name.</summary>
        public const int WorldMap = 99;

        public MenzoBoat Boat => ((MenzoHooks)G.Story).Boat;

        protected override int FrameTicks => MenzoMainLoop.FrameTicks;

        protected override bool Elsewhere => G.WorldMapPending || OnTheWorldMap;

        protected override bool Leads(LevelState here, CellRecord r) => ExitDestination.Of(r, here.Data.Layout.ExitTarget).Level != WorldMap;

        /// <summary>The potion that leads through webs (<see cref="MenzoHeight.OpenWalls"/>); two spells do the same.</summary>
        const int WebPotion = 0x156;

        protected override bool ItemOpens(int level, int wallType, Func<int, bool> has) => has(WebPotion) && Array.IndexOf(MenzoHeight.OpenWalls, (level, wallType)) >= 0;

        /// <summary>The scene that opens a gate, and the wall type of the gate's leaves (MenzoView.StartGate).</summary>
        const int GateScene = 0x1d, GateLeaf = 0x18;

        protected override IEnumerable<int> OpenedByScene(LevelState here, int scene) =>
            scene == GateScene ? Enumerable.Range(0, here.Data.Cells.Length).Where(cell => here.Data.Cells[cell].WallType == GateLeaf) : Array.Empty<int>();

        /// <summary>The item that teaches the jump and its cell in the mage's book.</summary>
        const int JumpItem = 0x147, JumpSpell = 0x7d;

        /// <summary>From cell (x, y) in direction <paramref name="facing"/> over what stands in the way to cell (toX, toY): a jump, which an item gives for as long as the party stays in the level. It is cast on the state, the panel has its own tests.</summary>
        public void Jump(int x, int y, int facing, int toX, int toY)
        {
            if (G.Party[0].MageSpells[JumpSpell] != 0x11)
            {
                if (!Has(JumpItem)) Take(JumpItem);
                Use(JumpItem);
                Is(G.Party[0].MageSpells[JumpSpell] == 0x11, "the party can jump");
            }
            Put(x, y, facing);
            Sequences.Push(G.CastSpell(G, JumpSpell, 0, new Out<int>()).GetEnumerator());
            for (int f = 0; f < 40; f++) Frames(1);
            Settle();
            Is((G.PartyX >> 16, G.PartyY >> 16) == (toX, toY), $"the jump leads to ({toX}, {toY})");
        }

        const int FirstBurning = 0x33, LastBurning = 0x3e, NearHeight = 0xc0;

        static bool Burns(int picture) => picture >= 90 && picture % 5 != 4;

        /// <summary>The party put before a burning wall; false when none burns any more.</summary>
        public bool StandBeforeFlames()
        {
            var lv = G.Here.Data;
            for (int y = 0; y < lv.Height; y++)
                for (int x = 0; x < lv.Width; x++)
                {
                    int cell = y * lv.Width + x, type = lv.At(x, y).WallType;
                    if (type < FirstBurning || type > LastBurning || !Array.Exists(lv.Header.WallTypes[type].Faces, f => Burns(f.LowerLeft) || Burns(f.LowerRight) || Burns(f.UpperLeft) || Burns(f.UpperRight))) continue;
                    if (Near(x, y, () => Array.Exists(G.Rays.Columns, c => c.Cell == cell && c.Height >= NearHeight))) return true;
                }
            return false;
        }

        // ---- the world map

        public bool OnTheWorldMap => G.UiScreen == MenzoWorldMap.ScreenWorldMap;

        /// <summary>A place of the world map clicked; <paramref name="arrives"/>: the party goes there.</summary>
        public void Travel(int col, int row, bool arrives = true)
        {
            Is(OnTheWorldMap, "the world map is up");
            Advance(3 * SpellBookScreen.FadeTicks, InputEvent.Pointer(0, col, row));     // the map fades in first
            int mark = Events.Count;
            Click(col, row);
            for (int f = 0; f < 400 && OnTheWorldMap && !Scene(mark); f++) Frames(1);
            Settle();
            Is(OnTheWorldMap != arrives, arrives ? "the party arrives" : "the world map is up again");
        }
    }
}
