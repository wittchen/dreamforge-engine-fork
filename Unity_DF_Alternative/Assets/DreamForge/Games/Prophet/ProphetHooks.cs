// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: its own rules where the mechanics ask the game. The addresses are the original program's (prophet-code2).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public sealed class ProphetHooks : PlainStoryHooks, ITriggerHooks
    {
        readonly GameState g;

        /// <summary>A button pressed on the height bar is still held (<see cref="ProphetHeight.TakeBar"/>).</summary>
        public bool HeightBarHeld;
        /// <summary>The cells the party is still pushed on, and the way (<see cref="ProphetCells.Push"/>).</summary>
        public int PushLeft, PushAngle;
        /// <summary>The party is in the desert's edge, and where it harms, since when (<see cref="ProphetDesert"/>); it stands in foul air.</summary>
        public bool OnEdge, EdgeHarms, OnHazard;
        public int EdgeMark;
        /// <summary>The lightning in the sky: the frames it still has, which one it is, and when the next may come (<see cref="ProphetView"/>).</summary>
        public int FlashFrames, FlashPicture, FlashAngle, NextFlash;
        /// <summary>The food the party has taken from the one supply.</summary>
        public int RationsTaken;
        /// <summary>A stone moves the party just now (<see cref="ProphetItemUse"/>): neither the sound of the crossing nor a line about the way.</summary>
        internal bool MovedByStone;
        /// <summary>The scroll against the figures of type 0x15 has been read (0x000951f4).</summary>
        public bool WardingRead;
        /// <summary>The song group that played before the music box's.</summary>
        internal int MusicBeforeBox = MusicState.None;
        /// <summary>Counts the midnights up to the seventh, and those of all days.</summary>
        public int WeekDay, Days;

        /// <summary>The song the desert had last; the two come by turns (<see cref="LevelMusic"/>).</summary>
        int desertSong = SecondDesertSong;

        bool loading, settled;
        int cameFrom = -1;

        public ProphetHooks(GameState state)
        {
            g = state;
            g.PartyHeight = g.Numbers.HeightOnFloor;
        }

        public override void Loading(SaveGame save) => loading = true;
        /// <summary>The loaded party stands where it harms already, and its thieves know the lock they tried last.</summary>
        public override void Loaded(SaveGame save)
        {
            loading = false;
            if (g.Here != null)
            {
                ProphetDesert.StandIn(g, this);
                EdgeMark = g.Clock.GameClock;
                OnHazard = ProphetCells.IsHazard(g, g.PartyX >> 16, g.PartyY >> 16);
            }
            foreach (var c in g.Party)
                for (int slot = 0; c != null && c.TriedLockCell > 0 && slot < Character.Classes; slot++)
                    if (c.ClassIds[slot] == ItemRules.ClassThief) failedLocks.Add((c.Name, c.Levels[slot], c.TriedLockLevel, c.TriedLockCell));
        }

        // ------------------------------------------------------------------ how strong the party is

        /// <summary>0 to 3 by the party's average level, once and for all when it comes to its first level.</summary>
        public int Difficulty { get; private set; }

        [PortedFrom("prophet-code2", "0x00039f6c, 0x0003a444, 0x0003a3f8")]
        [OriginalBug("DF-E346", "a figure type grew harder to escape with every one of its figures a level read", "once for the type (owner, 22 December 2026)", "0x0003a3f8")]
        void Settle()
        {
            settled = true;
            int levels = 0, classes = 0;
            foreach (var c in g.Party)
                for (int k = 0; c != null && !c.IsEmpty && k < Character.Classes; k++)
                    if (c.Levels[k] > 0 && c.ClassIds[k] >= 0 && c.ClassIds[k] < 6) { levels += c.Levels[k]; classes++; }
            int average = classes == 0 ? 0 : levels / classes;
            Difficulty = average < 7 ? 0 : average < 9 ? 1 : average == 9 ? 2 : 3;
            if (Difficulty == 0)
            {
                Set(8, 6, 500, 15);
                Set(0xd, 8, 3000, 13);
                Set(0x13, 8, 3000, 13);
            }
            else if (Difficulty == 3)
            {
                Set(8, 10, 2500, 11);
                Set(0xd, 16, 11000, 5);
                Set(0x13, 16, 11000, 5);
            }
            if (Difficulty > 1) Set(0x10, 10, 6000, 11);
            foreach (var t in g.MonsterTypes) t.ToHit -= Math.Min(Difficulty, 2);
        }

        void Set(int type, int dice, int xp, int toHit)
        {
            if (type >= g.MonsterTypes.Length) return;
            var t = g.MonsterTypes[type];
            t.HitDice = dice;
            t.Xp = xp;
            t.ToHit = toHit;
        }

        // ------------------------------------------------------------------ levels

        public override void LevelEntryFlags(int level)
        {
            if (!settled) Settle();
            cameFrom = g.Level;
            PushLeft = 0;                   // DF-E343
        }

        /// <summary>The party keeps its height from level to level; one row of walls puts it on the floor, and a few ways lead out high above it.</summary>
        [PortedFrom("prophet-code2", "0x00034304")]
        public override IEnumerable<Request> SetPresence()
        {
            if (!loading)
            {
                if (g.Here.Data.Header.TwoRowsFlag != 0) g.PartyHeight = MenzoHeight.Floor;
                else if (cameFrom == 9 && (g.Level == ProphetDesert.Level || g.Level == 0x25 || g.Level == 0x26)) g.PartyHeight = MenzoHeight.Highest;
            }
            if (g.Level == ProphetDesert.Level && g.TestQuestFlag(0) != 0)
                foreach (var f in g.Here.Fixtures) if (f.Type == 0x52) f.Type = 0x53;
            ProphetPresence.Set(g, loading);
            yield break;
        }

        public override void Leaving(int level, int newLevel) => ThrownItems.ReturnToThrowers(g);

        /// <summary>The lights of figure type 0 stand in the level from its first visit on; the way between the desert and level 0 is a rope.</summary>
        [PortedFrom("prophet-code2", "0x000338d4, 0x00034304")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the two lines is the engine's own")]
        [NotOriginal(NotOriginalKind.Placeholder, "that a spell brings no such line, as a stone brings none, comes with the spells")]
        public override IEnumerable<Request> Arrive(int level, int oldLevel)
        {
            foreach (var m in g.Here.Monsters)
                if (m.Type == 0 && !g.Missiles.Exists(x => x.Type == ProphetMissiles.Wisp && x.Row == m.Row && x.Col == m.Col))
                    ProphetMissiles.Place(g, ProphetMissiles.Wisp, 0, 0, m.Row, m.Col);
            if (MovedByStone) yield break;
            if (oldLevel == ProphetDesert.Level && level == 0) g.PostMessage("Hand under hand, down the rope.");
            else if (oldLevel == 0 && level == ProphetDesert.Level) g.PostMessage("Back up the rope, into the sun.");
            yield break;
        }

        const int SameLevelSound = 0x3e, OtherLevelSound = 0x4f, GateSound = 0x3f;

        /// <summary>Through an exit or by magic: the sound of it (a stone has had its own), what the place does, and a party in the air without a hold falls.</summary>
        [PortedFrom("prophet-code2", "0x0004ec3c")]
        [NotOriginal(NotOriginalKind.Placeholder, "the scene the way from level 0x14 to 2 starts, and the second sound after it, come with the story")]
        public override IEnumerable<Request> Teleported(int oldLevel)
        {
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            bool gate = oldLevel == 0x14 && g.Level == 2 && col == 2 && row == 0x14;
            if (!MovedByStone) SoundQueue.Queue(g, g.WorldSoundBase + (gate ? GateSound : oldLevel == g.Level ? SameLevelSound : OtherLevelSound), SoundQueue.FullVolume, 1, 2);
            yield return Request.Call(ProphetDesert.Edge(g, this));
            OnHazard = ProphetCells.IsHazard(g, col, row);
            yield return Request.Call(ProphetHeight.Land(g));
        }

        const int FirstDesertSong = 11, SecondDesertSong = 12;

        /// <summary>The desert has two songs by turns; the fight for the end keeps what plays; the gate's level goes on with the song before.</summary>
        [PortedFrom("prophet-code2", "0x00034304")]
        public static int LevelMusic(GameState g, LevelState here)
        {
            const int stays = 0x3d;
            if (here.Number == 0x28 || g.Music.Group == stays) return -1;
            int song = here.Data.Header.Music;
            if (here.Number != ProphetDesert.Level || g.Music.Group == song) return song;
            var hooks = (ProphetHooks)g.Story;
            return hooks.desertSong = FirstDesertSong + SecondDesertSong - hooks.desertSong;
        }

        const int DefeatLineTicks = 0x36;

        /// <summary>The defeat (<see cref="CombatTables.OwnDefeat"/>): its line, <see cref="DefeatLineTicks"/> ticks, the music; then the program starts anew.</summary>
        [PortedFrom("prophet-code2", "0x0002182c")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the line is the engine's own")]
        [NotOriginal(NotOriginalKind.Placeholder, "with a quick save the original asks whether to restore it; until the game saves, a click starts it anew")]
        public static IEnumerable<Request> Defeat(GameState g)
        {
            g.PostMessage("Your party has fallen.");
            MessageLine.Draw(g);
            yield return Request.Frame(DefeatLineTicks);
            if (g.Combat.DefeatMusic >= 0) MusicPlayer.Play(g, g.Combat.DefeatMusic, MusicPlayer.LevelSong);
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0) yield return Request.Frame(1);
            g.Events.Post(GameEventKind.Defeat);
            for (;;) yield return Request.Frame(CombatFlow.DefeatStepTicks);
        }

        // ------------------------------------------------------------------ fixtures and figures

        const int DesertGate = 0x53, Mirage = 0xeb, Portal = 0x87;

        /// <summary>The fixtures that lead elsewhere, and a chest, which is in the way only while it is shut.</summary>
        [PortedFrom("prophet-code2", "0x0004e8f8")]
        [OriginalBug("DF-E347", "through fixture 0xeb the party faced 2 degrees, not a quarter", "it faces 90 (owner, 22 December 2026)", "0x0004e8f8")]
        public override IEnumerable<Request> FixtureTouched(int fixture, Out<int> result)
        {
            var f = g.Here.Fixtures[fixture];
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            if (f.Type == ProphetClicks.Chest)
            {
                result.Value = f.Frame == 0 ? 1 : 0;
                yield break;
            }
            if (f.Type != DesertGate && f.Type != Mirage && f.Type != Portal) yield break;
            result.Value = 2;
            if (f.Type == Portal)
            {
                yield return Request.Call(PartyMotion.Teleport(g, col, row, 1, 0x21, 0, 0));
                yield break;
            }
            g.Facing = f.Type == DesertGate ? 0 : 90;
            if (f.Type == DesertGate) yield return Request.Call(PartyMotion.Teleport(g, col, row, 0x22, 0x20, 0, 4));
            else yield return Request.Call(PartyMotion.Teleport(g, col, row, 0x17, 0x18, 0, 0x1e));
        }

        [PortedFrom("prophet-code2", "0x00036f74")]
        public override FigureRole FigureRole(int type) => type == 1 ? DreamForge.Simulation.FigureRole.Rooted : DreamForge.Simulation.FigureRole.Plain;

        /// <summary>The figures a level holds at most.</summary>
        const int MaxFigures = 250;

        public IEnumerable<Request> CreateFigure(int type, int col, int row)
        {
            Create(g, type, col << 16 | PartyMotion.CellCentre, row << 16 | PartyMotion.CellCentre);
            yield break;
        }

        /// <summary>A new figure facing the party: at the end of the list, in a full one in the place of the first dead or absent one.</summary>
        [PortedFrom("prophet-code2", "0x00010010")]
        internal static PlacedObject Create(GameState g, int type, int col, int row)
        {
            var figures = g.Here.Monsters;
            int at = figures.Count < MaxFigures ? figures.Count : figures.FindIndex(f => f.Dead || f.Absent);
            if (at < 0) return null;
            var m = new PlacedObject
            {
                Col = col, Row = row, Cell = (row >> 16) * g.Here.Data.Width + (col >> 16), Type = type, Flags = g.TypeNumbered(type).Flags, Hp = ProphetRecords.HitPoints(g, type),
                Walk = new FigureWalkState { Angle = FigureWalk.Bearing(row, col, g.PartyY, g.PartyX) % 360 },
            };
            if (type == 0x11) m.Flags |= ProphetFigures.GrowledBit;
            if (at == figures.Count) figures.Add(m);
            else figures[at] = m;
            g.FiguresChanged++;
            return m;
        }

        /// <summary>Arguments 0 to 2 fly the way the trap faces, the others at the party; they stand for the missiles 0, 1 and 6.</summary>
        [PortedFrom("prophet-code2", "0x0001029c, 0x00010730")]
        public void AimTrap(TriggerAction op, ref int type, ref int angle)
        {
            if (type > 2) angle = FigureWalk.Bearing(op.Y << 16 | PartyMotion.CellCentre, op.X << 16 | PartyMotion.CellCentre, g.PartyY, g.PartyX) % 360;
            if (type < 6) type = type % 3 == 2 ? 6 : type % 3;
        }

        // ------------------------------------------------------------------ clicks

        /// <summary>The one figure that never speaks once its flag is on, and the animals, which need a spell.</summary>
        static bool Speaks(int type) => type >= 0x32 && type <= 0x6d && !(type >= 0x41 && type <= 0x43 || type == 0x5f || type == 0x60 || type == 0x6c || type == 0x6d);

        [PortedFrom("prophet-code2", "0x00040bb4, 0x00043734")]
        [NotOriginal(NotOriginalKind.Placeholder, "those who can be spoken to show no hand until the conversations are there")]
        public override int PointerTarget(int kind, int index)
        {
            if (kind == WorldClicks.SightFigure && index < g.Here.Monsters.Count) return ProphetFigures.Hostile(g, g.Here.Monsters[index]) ? 1 : 0;
            return kind == WorldClicks.SightFixture && index < g.Here.Fixtures.Count && g.HeldItem == -1 && ProphetClicks.Clickable(g.Here.Fixtures[index]) ? 2 : 0;
        }

        public override IEnumerable<Request> SpriteClicked(int kind, int index, int fl, Out<int> handled)
        {
            if (kind == WorldClicks.SightFixture && (fl & Mouse.ButtonRight) != 0 && index >= 0 && index < g.Here.Fixtures.Count)
                yield return Request.Call(ProphetClicks.Fixture(g, this, index, handled));
        }

        // ------------------------------------------------------------------ items

        public override IEnumerable<Request> UseItem(int member, int hand, int target, Out<int> handled) => ProphetItemUse.Use(g, this, member, hand, target, handled);

        public override void EffectEnded(int member, int effect) => ProphetItemUse.EffectEnded(g, member, effect);

        /// <summary>Two pieces make a third, whichever of them is in the slot.</summary>
        [PortedFrom("prophet-code2", "0x00027d24")]
        public override int JoinItems(int inSlot, int held)
        {
            foreach (var j in g.Items.Joins)
                if (inSlot == j.A && held == j.B || inSlot == j.B && held == j.A) return j.Result;
            return -1;
        }

        // The locks each thief has failed at, at the level he had then.
        readonly HashSet<(string Name, int ThiefLevel, int Level, int Cell)> failedLocks = new HashSet<(string, int, int, int)>();

        internal bool HasFailed(Character c, int thiefLevel, int level, int cell) =>
            failedLocks.Contains((c.Name, thiefLevel, level, cell));

        internal void Failed(Character c, int thiefLevel, int level, int cell)
        {
            c.TriedLockLevel = level;
            c.TriedLockCell = cell;
            failedLocks.Add((c.Name, thiefLevel, level, cell));
        }

        // ------------------------------------------------------------------ time

        const int HealingEffect = 0x23, HealingItem = 0xb4, SpoilingItem = 0xd2;

        /// <summary>Whether member <paramref name="c"/> has the item, or a bag of theirs or the pointer holds it.</summary>
        [PortedFrom("prophet-code2", "0x00025200")]
        internal static bool Has(GameState g, Character c, int item) =>
            g.HeldItem != -1 && Containers.Holds(g, g.HeldItem, item)
            || (c.Status & ItemRules.StatusGone) == 0 && Array.Exists(c.Items, i => i != -1 && Containers.Holds(g, i, item));

        /// <summary>The clock went on to the present hour from <paramref name="before"/>: water, what spoils, and those who heal.</summary>
        [PortedFrom("prophet-code2", "0x0003a6d4, 0x00055c44, 0x00033fb8")]
        [OriginalBug("DF-E348", "the day was counted once for each member, water ran out with every change of level, and an undead's healing went past its hit points",
                     "once a day, by the clock alone, up to the hit points (owner, 22 December 2026)", "0x00055c44")]
        [NotOriginal(NotOriginalKind.Placeholder, "the end of a poisoning by its hours (record + 0x32F) and Cure Disease anew for paladins with the spells")]
        public IEnumerable<Request> HourPassed(int before)
        {
            ProphetItemUse.MusicAfterBox(g, this);      // asked every frame, as this whole rule is
            int hour = g.Clock.TimeOfDay >> 16;
            if (hour == before) yield break;
            for (int h = before; h != hour; h = (h + 1) % 24)
            {
                bool midnight = (h + 1) % 24 == 0;
                for (int i = 0; i < GameState.PartySize; i++)
                {
                    var c = g.Party[i];
                    if (c == null || c.IsEmpty || (c.Status & ItemRules.StatusGone) != 0) continue;
                    if (c.Race == ProphetItems.WrappedRace && c.HasEffect(HealingEffect) && c.HitPoints < c.MaxHitPoints && !GameClock.WearsRing(c, g.Numbers.RegenerationRing))
                    {
                        c.HitPoints = Math.Min(c.MaxHitPoints, c.HitPoints + 3);
                        if (c.HitPoints >= 0) c.Status &= ~CombatRules.StatusDead;     // it comes back from the dead
                    }
                    if (c.Status >= CombatRules.StatusDead) continue;
                    if (ProphetItems.Drinks(c))
                    {
                        if (c.Water > 0) c.Water--;
                        else yield return Request.Call(ProphetItems.Thirst(g, i, h));
                    }
                    if (midnight && c.HitPoints < c.MaxHitPoints && Has(g, c, HealingItem)) c.HitPoints++;
                }
                if (!midnight) continue;
                Days++;
                if (++WeekDay <= 6) continue;
                WeekDay = 0;
                Spoil(g);
            }
        }

        // What spoils is gone from the party with its bags, and from the floor of the level.
        [PortedFrom("prophet-code2", "0x00033fb8")]
        static void Spoil(GameState g)
        {
            for (int left = PartyInventory.CountItem(g, SpoilingItem); left > 0; left--) PartyInventory.RemoveItem(g, SpoilingItem);
            if (g.Here != null && g.Here.FloorItems.RemoveAll(f => f.Type == SpoilingItem) > 0) g.FiguresChanged++;
        }

        /// <summary>The story is not there yet: what it has pending is dropped.</summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the story events come with the story")]
        public override IEnumerable<Request> DispatchEvent()
        {
            g.PendingStoryEvent = 0;
            yield break;
        }

        public override IEnumerable<Request> WorldStepAndRender() => ProphetMainLoop.WorldStepAndRender(g);
    }
}
