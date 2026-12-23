// SPDX-License-Identifier: GPL-3.0-only
// The player of Stone Prophet's playthrough test: what this game has beside the common player's means (WorldPlayer): the
// fields that push, the exits at a height, the desert's edge, the fixtures that lead elsewhere, chests, locks and stones.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public sealed class ProphetPlayer : WorldPlayer
    {
        public static readonly GameProfile Prophet = StoneProphet.Profile;
        static LevelsFile levels;

        ProphetPlayer(GameState g, IEnumerable<Request> main) : base(g, main) { }

        /// <summary>The world of a new game, as the title leaves it (<see cref="ProphetTitle.NewGame"/>), with the party of the game copy's own save; the same figures' chance in every run.</summary>
        public static ProphetPlayer NewGame(uint bootTicks = 0x12345)
        {
            levels ??= LevelsFile.Open(GameData.Require(Prophet.Key, "LEVELS.DAT"));
            string save = TitleScreen.FindStartSave(Prophet.Key, null, ProphetTitle.Layout);
            if (save == null) Assert.Ignore("the game copy has no start save");
            var g = GameWorld.Create(Prophet, levels, name => Read(Prophet, name));
            g.Clock.BootTicksAtZero = bootTicks;
            IEnumerable<Request> StartThenLoop()
            {
                yield return Request.Call(ProphetTitle.NewGame(g, SaveGame.Open(save, Prophet.Saves), () => { }));
                yield return Request.Call(Prophet.World.Loop(g));
            }
            var p = new ProphetPlayer(g, StartThenLoop());
            p.Settle();
            return p;
        }

        protected override int FrameTicks => ProphetMainLoop.FrameTicks;

        // ---- the ways

        /// <summary>An exit opens to a party on the floor, above the middle of the wall, or to both (<see cref="ProphetCells.Touched"/>).</summary>
        protected override bool Takes(LevelState here, CellRecord r, bool switched) =>
            base.Takes(here, r, switched) && (IsPit(here, r) || r.ClickRow != 1 || MenzoHeight.Flying(G));

        /// <summary>The three ways that need quest flags (<see cref="ProphetCells"/>).</summary>
        protected override bool Leads(LevelState here, CellRecord r) => (here.Number, r.X, r.Y) switch
        {
            (0x14, 0x28, 0xf) or (2, 1, 0x14) => Flag(0x68) && Flag(0x69),
            (ProphetDesert.Level, 0xd, 0xe0) => Flag(0x5b),
            _ => true,
        };

        /// <summary>A field that pushes lets the party go on only the way it pushes; in the desert's edge that harms no way leads on.</summary>
        protected override bool GoesOn(LevelState here, int cell, bool on, bool off, int dx, int dy)
        {
            int x = cell % here.Data.Width, y = cell / here.Data.Width;
            if (here.Number == ProphetDesert.Level && !Flag(0x2a) && (y + dy <= 0xf || y + dy >= 0xf0 || x + dx >= 0xf0)) return false;
            var r = here.Objects.Find(x, y);
            if (r == null || r.Kind != here.Data.Layout.PushKind || !(r.Enabled || on) || off) return true;
            return (dx, dy) == r.Arg6 switch { 0 => (-1, 0), 1 => (0, 1), 2 => (1, 0), _ => (0, -1) };
        }

        /// <summary>The fixtures of <see cref="ProphetHooks.FixtureTouched"/>.</summary>
        protected override (int Level, int X, int Y)? Portal(int type) => type switch
        {
            0x53 => (4, 0x22, 0x20),
            0xeb => (0x1e, 0x17, 0x18),
            0x87 => (0, 1, 0x21),
            _ => null,
        };

        /// <summary>The party through the fixture of type <paramref name="type"/> (<see cref="Portal"/>), over the markers round it that start something.</summary>
        public void Enter(int type)
        {
            int level = G.Level;
            var f = G.Here.Fixtures.Find(f => f.Type == type);
            WalkInto(type);
            for (int k = 0; k < 4 && G.Level == level; k++) Forward(f.Col >> 16, f.Row >> 16);
            Is(G.Level == Portal(type).Value.Level, $"fixture {type:x} leads on");
        }

        /// <summary>
        /// The figure of type <paramref name="type"/> led to cell (x, y): the party goes on <paramref name="near"/> cells before it on the way
        /// that is open to the figure, a cell at a time, and waits when it falls behind, as it comes only as long as the party is near.
        /// </summary>
        public void Lead(int type, int x, int y, int near)
        {
            int who = Figure(type);
            var m = G.Here.Monsters[who];
            int Apart() => Math.Max(Math.Abs((m.Col >> 16) - (G.PartyX >> 16)), Math.Abs((m.Row >> 16) - (G.PartyY >> 16)));
            var way = WayOnFoot(who, (m.Col >> 16, m.Row >> 16), (x, y)).ToList();
            Put(way[near - 1].X, way[near - 1].Y, G.Facing);
            for (int f = 0; f < 400 && (m.Flags & FigureWalk.AwakeBit) == 0; f++) Frames(1);
            Is((m.Flags & FigureWalk.AwakeBit) != 0, $"figure {type:x} is awake");
            foreach (var (c, r) in way.Skip(near))
            {
                for (int f = 0; f < 4000 && Apart() > near; f++) Frames(1);
                Is(Apart() <= near, $"figure {type:x} comes after the party, it is at ({m.Col >> 16}, {m.Row >> 16})");
                Put(c, r, G.Facing);
            }
            for (int f = 0; f < 4000 && Apart() > near; f++) Frames(1);
            Is(Apart() <= near, $"figure {type:x} is near");
        }

        // The shortest way over cells where figure number who fits.
        IEnumerable<(int X, int Y)> WayOnFoot(int who, (int X, int Y) from, (int X, int Y) to)
        {
            bool Open((int X, int Y) at) => OnTheMap(at.X, at.Y) && Monsters.FigureFits(G, Middle(at.Y), Middle(at.X), who);
            var next = new Dictionary<(int X, int Y), (int X, int Y)> { [to] = to };
            var open = new Queue<(int X, int Y)>(new[] { to });
            while (open.Count > 0 && !next.ContainsKey(from))
            {
                var at = open.Dequeue();
                foreach (var (dx, dy) in Ahead)
                {
                    var beside = (X: at.X + dx, Y: at.Y + dy);
                    if (next.ContainsKey(beside) || !Open(beside)) continue;
                    next[beside] = at;
                    open.Enqueue(beside);
                }
            }
            Is(next.ContainsKey(from), $"a way on foot leads to {to}");
            for (var at = from; at != to; at = next[at]) yield return next[at];
        }

        // ---- items and fixtures

        /// <summary>In so many frames a door stands open.</summary>
        public const int DoorFrames = 40;

        (int Member, int Slot) SlotOf(int item)
        {
            int m = Array.FindIndex(G.Party, c => c != null && (c.Status & ItemRules.StatusGone) == 0 && c.Items.Contains(item));
            return (m, Array.IndexOf(G.Party[m].Items, item));
        }

        /// <summary>Item <paramref name="item"/> of the party onto the pointer, on the state.</summary>
        public void Hold(int item)
        {
            Is(Has(item), $"item {item:x} is with the party");
            Stow();
            var (m, slot) = SlotOf(item);
            int known = PartyInventory.SlotIdentified(G, m, slot);
            PartyInventory.SlotStore(G, m, slot, -1, 0);
            G.SetHeldItem(item, known);
        }

        /// <summary>One item after the other of type <paramref name="part"/> put on what it goes together with, until item <paramref name="whole"/> is there, by the game's rule (<see cref="ProphetItems"/>).</summary>
        public void Join(int part, int whole)
        {
            while (!Has(whole))
            {
                Hold(part);
                var (c, m) = G.Party.Select((c, m) => (c, m)).FirstOrDefault(e => e.c != null && e.c.Items.Any(i => i != -1 && G.Story.JoinItems(i, part) != -1));
                Is(c != null, $"item {part:x} goes together with another");
                int slot = Array.FindIndex(c.Items, i => i != -1 && G.Story.JoinItems(i, part) != -1);
                PartyInventory.SlotStore(G, m, slot, G.Story.JoinItems(c.Items[slot], part), 1);
                G.SetHeldItem(-1, 0);
            }
        }

        /// <summary>Item <paramref name="item"/> on the pointer put into the lock in cell (x, y), until a door it opens stands open.</summary>
        public void Unlock(int x, int y, int item)
        {
            Hold(item);
            ClickWall(x, y);
            Frames(DoorFrames);
            Stow();
        }

        /// <summary>The figure of type <paramref name="type"/> clicked with an item on the pointer, or none, until a door it opens stands open.</summary>
        public void AskToOpen(int type, int item = -1)
        {
            if (item != -1) Hold(item);
            Talk(type);
            Is(item == -1 || !Has(item), $"figure {type:x} takes item {item:x}");
            Frames(DoorFrames);
        }

        /// <summary>The chest that holds item <paramref name="item"/> opened by the right button, and the item taken up.</summary>
        public void TakeOutOfChest(int item)
        {
            int i = G.Here.Fixtures.FindIndex(f => f.Type == ProphetClicks.Chest && f.Holds != null && f.Holds.Contains(item));
            Is(i >= 0, $"a chest holds item {item:x}");
            var f = G.Here.Fixtures[i];
            Is(Near(f.Col >> 16, f.Row >> 16, () => G.DrawList.ScaleOf(SpriteKind.Fixture, i) >= G.Clicks.ClickMinScale), $"the chest at ({f.Col >> 16}, {f.Row >> 16}) is near enough to click");
            Click(ViewCol, ViewRow, WorldClicks.SightFixture, i, Mouse.ButtonRight);
            Frames(12);
            Settle();
            Take(item);
        }

        /// <summary>Item <paramref name="item"/> of the party onto the head of a member who can act, on the state: the inventory has its own tests.</summary>
        public void Wear(int item)
        {
            Is(Has(item), $"item {item:x} is with the party");
            Swap(item, Array.FindIndex(G.Party, c => c != null && c.Status < HandUse.StatusNoAction), PartyInventory.SlotHead);
        }

        /// <summary>Weapon <paramref name="item"/> into the hand of the first member who may wield it, as above.</summary>
        public void Arm(int item)
        {
            Is(Has(item), $"item {item:x} is with the party");
            int member = Array.FindIndex(G.Party, c => c != null && c.Status < HandUse.StatusNoAction && ItemRules.CanUseItem(G, Array.IndexOf(G.Party, c), item, out int kind) && kind == 1);
            Is(member >= 0, $"somebody may wield {item:x}");
            Swap(item, member, PartyInventory.SlotHand0);
        }

        void Swap(int item, int member, int slot)
        {
            Stow();
            var (from, at) = SlotOf(item);
            int old = G.Party[member].Items[slot], known = PartyInventory.SlotIdentified(G, member, slot);
            PartyInventory.SlotStore(G, from, at, old, known);
            PartyInventory.SlotStore(G, member, slot, item, 1);
        }
    }
}
