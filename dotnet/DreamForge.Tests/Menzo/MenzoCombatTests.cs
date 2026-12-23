// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's fight on a made-up level with figure types of the tests' own: what decides who is hit, what a death
// brings, what a missile does, and what of it a save keeps.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoCombatTests
    {
        const int Size = 32, Awake = 0x10000000, Asleep = 0x20000000, Reach = 0x8000;
        const int Dead = CombatRules.StatusDead, Xp = 100;

        static int At(int cell, int fraction = 0x8000) => TestWorld.Fx(cell, fraction);

        // The party in the middle of cell (10, 10) of a level without sky, four fighters; every figure type strikes once
        // for 3 and hits but on a rolled 1.
        static GameState World(int side = Size)
        {
            var g = TestWorld.New(null, side, side);
            g.Numbers = MenzoWorld.Rules.Numbers;
            g.Combat = MenzoCombat.Tables;
            g.Items = MenzoItems.Tables;
            g.MonsterTypes = Enumerable.Range(0, 0x20).Select(_ => new MonsterType
            {
                Name = "figure", Radius = 0x5000, Height = 0x80, Frames = 4, Views = 1, Wait = 1, Steps = new[] { 0x1000, 0x1000, 0x1000, 0x1000 }, Hostile = true,
                Attacks = 1, AttackCount = 1, AttackSides = 1, AttackAdd = 2, AttackPictures = 3, AttackHalfReach = Reach, AttackStrikePicture = 1,
                ToHit = -40, Xp = Xp, HitDice = 1,
            }).ToArray();
            g.Here.Monsters.Clear();
            g.Here.Data.Header.Sky = ViewLayout.NoSky;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i] = Character.Parse(new byte[0x41C], 0, Menzoberranzan.Profile.Saves);
                (c.Name, c.HitPoints, c.MaxHitPoints, c.Levels[0], c.BaseArmourClass) = ("M" + i, 50, 50, 1, 10);
                c.ClassIds[1] = c.ClassIds[2] = -1;
                for (int k = 0; k < c.Ability.Length; k++) c.Ability[k] = 10;
                for (int k = 0; k < c.Items.Length; k++) c.Items[k] = -1;
            }
            g.PartyX = At(10);
            g.PartyY = At(10);
            g.PartyHeight = g.Numbers.HeightOnFloor;
            g.Clock.Ticks = 1000;
            g.Story = new MenzoHooks(g);
            return g;
        }

        static PlacedObject Add(GameState g, int row, int col, int type = 5, int hp = 10)
        {
            var m = TestWorld.Figure(row, col, type);
            m.Hp = (short)hp;
            m.Flags = Awake;
            m.Walk = new FigureWalkState();
            g.Here.Monsters.Add(m);
            return m;
        }

        static int Wounded(GameState g) => g.Party.Count(c => c.HitPoints < 50);

        /// <summary>A bare hand hurts for 1d2 and what strength adds, as a weapon does.</summary>
        [Test]
        public void StrengthAddsToABareHand()
        {
            var g = World();
            Add(g, At(11), At(10), hp: 1000);
            int front = Enumerable.Range(0, GameState.PartySize).First(m => ItemRules.MemberCanAct(g, m));
            g.Party[front].Ability[0] = 19;
            var blow = new MemberBlow();
            for (int i = 0; i < 100 && !blow.Hit; i++) CombatRules.AttackResolve(g, front, -1, 0, blow);
            int bonus = g.Combat.StrengthDamage[19 - 1];
            Assert.That(bonus, Is.GreaterThan(2));
            Assert.That(blow.Damage, Is.InRange(1 + bonus, 2 + bonus));
        }

        // ---- a figure's blow ----

        /// <summary>DF-E372: in reach on one axis only the blow is lost, also that of an attack that does more than hurt.</summary>
        [TestCase(11, 11, 0, true)]
        [TestCase(11, 13, 0, false)]
        [TestCase(13, 11, 0, false)]
        [TestCase(11, 13, NpcAttack.Poisons, false)]
        public void ABlowLandsOnlyInReachOnBothAxes(int row, int col, int flags, bool lands)
        {
            var g = World();
            g.MonsterTypes[5].AttackFlags = flags;
            Add(g, At(row), At(col)).Walk.Attack = 1;
            int hits = 0;
            for (int i = 0; i < 20; i++)
            {
                g.Clock.Ticks += 7;
                TestWorld.Run(FigureCombat.Blow(g, 0));
                hits = Wounded(g);
            }
            Assert.That(hits > 0, Is.EqualTo(lands));
        }

        sealed class Listening : PlainStoryHooks
        {
            public readonly List<(int Type, int Member)> Heard = new List<(int, int)>();
            public override IEnumerable<Request> BlowLanded(PlacedObject figure, int member) { Heard.Add((figure.Type, member)); yield break; }
        }

        /// <summary>The story hears of a blow that hurt, with the figure and the member hit, and of no other.</summary>
        [TestCase(11, true)]
        [TestCase(13, false)]
        public void TheStoryHearsOfABlowThatLands(int row, bool lands)
        {
            var g = World();
            var story = new Listening();
            g.Story = story;
            Add(g, At(row), At(10)).Walk.Attack = 1;
            for (int i = 0; i < 20; i++) { g.Clock.Ticks += 7; TestWorld.Run(FigureCombat.Blow(g, 0)); }
            var wounded = Enumerable.Range(0, GameState.PartySize).Where(i => g.Party[i].HitPoints < 50);
            Assert.That(story.Heard.Distinct(), Is.EquivalentTo(wounded.Select(i => (5, i))));
            Assert.That(story.Heard.Count > 0, Is.EqualTo(lands));
        }

        /// <summary>From the start of the attack to the blow and the pause after it, driven by the world step.</summary>
        [Test]
        public void AFigureBesideThePartyAttacksItAndRests()
        {
            var g = World();
            var m = Add(g, At(9, 0x4000), At(10));
            var states = new List<(int, int)>();
            for (int i = 0; i < 400 && states.Count < 5; i++)
            {
                g.Clock.Ticks++;
                TestWorld.Run(WorldStep.Step(g));
                if (states.Count == 0 && m.Walk.State == 0) continue;
                if (states.Count == 0 || states[states.Count - 1] != (m.Walk.State, m.Walk.Frame)) states.Add((m.Walk.State, m.Walk.Frame));
                if (m.Walk.State == 0) break;
            }
            Assert.That(states, Is.EqualTo(new[] { (1, 0), (1, 1), (1, 2), (0, 0) }));
            uint ended = g.Clock.Ticks;
            while (m.Walk.State == 0 && g.Clock.Ticks < ended + 400)
            {
                g.Clock.Ticks++;
                TestWorld.Run(WorldStep.Step(g));
            }
            Assert.That(g.Clock.Ticks - ended, Is.GreaterThan(0x24));
        }

        /// <summary>DF-E375: with one side of the party dead the blows fall on the other; nobody dead is hit.</summary>
        [TestCase(0, 1)] [TestCase(2, 3)]
        public void WithOneSideDeadTheBlowsFallOnTheOther(int a, int b)
        {
            var g = World();
            g.Party[a].Status = g.Party[b].Status = Dead;
            var m = Add(g, At(11), At(10));
            var hit = new HashSet<int>();
            for (int angle = 0; angle < 360; angle += 45)
                for (uint seed = 0; seed < 8; seed++)
                {
                    m.Walk.Angle = angle;
                    g.Clock.Ticks = 1000 + 977 * seed;
                    hit.Add(FigureCombat.Target(g, m, g.MonsterTypes[5]));
                }
            Assert.That(hit, Is.SubsetOf(Enumerable.Range(0, 4).Except(new[] { a, b })).And.Not.Empty);
        }

        /// <summary>DF-E370: a helm of the three makes as many more saving throws as two points on the die.</summary>
        [Test]
        public void TheHelmHelpsTheSavingThrow()
        {
            var g = World();
            int Saves()
            {
                g.Random.Seed(3);
                return Enumerable.Range(0, 2000).Count(_ => CombatRules.SavingThrow(g, 0));
            }
            int bare = Saves();
            g.Party[0].Items[PartyInventory.SlotHead] = 0xa4;
            Assert.That(Saves() - bare, Is.InRange(140, 260));
        }

        [Test]
        public void AParalysisEndsByItself()
        {
            var g = World();
            g.Party[0].Levels[0] = 0;
            for (int i = 0; i < 40 && g.Party[0].Status == 0; i++) MenzoCombat.FigureHits(g, 0xd, 0, NpcAttack.Paralyses, 1);
            Assert.That(g.Party[0].Status, Is.EqualTo(CombatRules.StatusParalysed));
            int end = g.Party[0].ParalysedUntil;
            Assert.That(end - g.Clock.GameClock, Is.EqualTo(3 * 0x2a30));
            g.Party[0] = Character.Parse(g.Party[0].Encode(Menzoberranzan.Profile.Saves), 0, Menzoberranzan.Profile.Saves);
            g.Clock.GameClock = end - 1;
            MemberEffects.ExpireEffects(g);
            Assert.That(g.Party[0].Status, Is.EqualTo(CombatRules.StatusParalysed), "a moment before");
            g.Clock.GameClock = end;
            MemberEffects.ExpireEffects(g);
            Assert.That((g.Party[0].Status, g.Party[0].ParalysedUntil), Is.EqualTo((0, 0)));
        }

        // ---- a figure's death ----

        /// <summary>DF-E374: it counts once, drops what it carries, and lies there after its pictures.</summary>
        [Test]
        public void ADeadFigureCountsOnceAndDropsWhatItCarries()
        {
            var g = World();
            var m = Add(g, At(20), At(20));
            m.Walk.Carried[1] = 0x41;
            FigureCombat.Hurt(g, 0, 4);
            Assert.That((m.Hp, m.Walk.State, g.Party[0].Experience[0]), Is.EqualTo(((short)6, FigureWalkState.Hit, 0u)));
            FigureCombat.Hurt(g, 0, 6);
            uint xp = g.Party[0].Experience[0];
            Assert.That(xp, Is.GreaterThan(0));
            Assert.That(g.Here.FloorItems.Select(i => (i.Type, i.Row, i.Col)), Is.EqualTo(new[] { (0x41, m.Row, m.Col) }));
            FigureCombat.Hurt(g, 0, 6);
            Assert.That(g.Party[0].Experience[0], Is.EqualTo(xp), "struck while it falls");
            Assert.That(FigureCombat.Strikeable(g, m), Is.False);
            for (int i = 0; i < 100 && !m.Dead; i++)
            {
                g.Clock.Ticks++;
                TestWorld.Run(WorldStep.Step(g));
            }
            Assert.That((m.Dead, g.Here.FloorItems.Count), Is.EqualTo((true, 1)));
        }

        /// <summary>Type 0x1c: four figures and a flag follow its fall; with the flag type 0x1b has a rule as well.</summary>
        [Test]
        public void TypesWithARuleForTheirFall()
        {
            var g = World();
            Add(g, At(3), At(3), 0x1c);
            Add(g, At(4), At(4), 0x1b);
            Assert.That(g.Story.FigureFell(1), Is.Empty, "without the flag nothing follows");
            TestWorld.Run(g.Story.FigureFell(0));
            Assert.That(g.Here.Monsters.Skip(2).Select(f => f.Type), Is.EqualTo(new[] { 0x1b, 0x19, 0x19, 0x19 }));
            Assert.That(g.TestQuestFlag(0x57), Is.Not.Zero);
            Assert.That(g.Story.FigureFell(2).Any(), Is.True, "with the flag");
        }

        /// <summary>DF-E377: a figure on the party's right strikes the same member whichever way both are turned.</summary>
        [Test]
        public void WhomABlowHitsFollowsTheSideNotTheFacing()
        {
            var g = World();
            var m = Add(g, At(11), At(10));
            foreach (int side in new[] { 135, 225 })
            {
                var struck = Enumerable.Range(0, 4).Select(turn =>
                {
                    g.SetFacing(90 * turn);
                    m.Walk.Angle = (side + 90 * turn) % 360;
                    return FigureCombat.Target(g, m, g.MonsterTypes[5]);
                }).ToArray();
                Assert.That(struck, Is.All.EqualTo(side == 135 ? 2 : 1), side.ToString());
            }
        }

        /// <summary>A flying figure rises to the levitating party, one that walks does not; brought down it stays down until the hour is over.</summary>
        [TestCase(0x19, 0, 0x5f)] [TestCase(5, 0, 0)] [TestCase(0x19, FigureWalk.KeptDownBit, 0)]
        public void FlyingFiguresFollowThePartysHeight(int type, int flags, int raise)
        {
            var g = World();
            g.PartyHeight = g.Numbers.HeightOnFloor + 100;
            var m = Add(g, At(3), At(3), type);
            m.Flags |= flags;
            for (int i = 0; i < 60; i++)
            {
                g.Clock.Ticks += 50;
                TestWorld.Run(WorldStep.Step(g));
            }
            Assert.That(m.Raise, Is.InRange(raise, raise == 0 ? 0 : 100));
            MenzoPresence.HourPassed(g, (g.Clock.TimeOfDay >> 16) + 1);
            Assert.That(m.Flags & FigureWalk.KeptDownBit, Is.Zero);
        }

        /// <summary>The figurine's owner leaves for good where another member would lie dead.</summary>
        [Test]
        public void TheFigurinesOwnerLeavesInsteadOfDying()
        {
            var g = World();
            g.Party[2].Name = MenzoStory.FigurineOwner;
            g.Party[2].Status = MenzoSight.StatusCompanion;
            g.Party[2].Items[3] = MenzoStory.Figurine;
            g.Party[2].Items[4] = 0x41;
            g.SetQuestFlag(1);
            TestWorld.RunClicking(g, CombatFlow.DamageMember(g, 2, 60));
            Assert.That((g.Party[2].Status, g.Party[2].Name), Is.EqualTo((ItemRules.StatusGone, "")));
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(new[] { 0x41 }));
            Assert.That((g.TestQuestFlag(1) != 0, g.TestQuestFlag(0xb) != 0), Is.EqualTo((false, true)));
            TestWorld.Run(CombatFlow.DamageMember(g, 1, 60));
            Assert.That(g.Party[1].Status, Is.EqualTo(Dead));
        }

        // ---- missiles ----

        /// <summary>DF-E376: a figure's own missile leaves it, whatever its place in the list, and hurts the party, not the other figures.</summary>
        [Test]
        public void AFiguresMissileHurtsThePartyAndNotItself()
        {
            var g = World();
            for (int i = 0; i < 7; i++) Add(g, At(i == 5 ? 6 : 2), At(10), hp: 200);    // the shooter in the sixth place, which the original left out
            TestWorld.Run(Missiles.Launch(g, 0, FigureWalk.Bearing(At(6), At(10), g.PartyY, g.PartyX), Missiles.CasterFigure, At(6), At(10)));
            for (int i = 0; i < 40 && Wounded(g) == 0; i++) TestWorld.Run(Missiles.WorldStep(g));
            Assert.That(g.Here.Monsters.All(m => m.Hp == 200), Is.True, "the figures");
            Assert.That(Wounded(g), Is.EqualTo(4));
        }

        /// <summary>With another figure right before the shooter the missile is gone at its launch, and that figure unhurt.</summary>
        [Test]
        public void AFiguresMissileSparesTheFigureBeforeIt()
        {
            var g = World();
            Add(g, At(6), At(10), hp: 200);
            var before = Add(g, At(6) + Missiles.StepDistance, At(10), hp: 200);
            TestWorld.Run(Missiles.Launch(g, 0, 0, Missiles.CasterFigure, At(6), At(10)));
            Assert.That((g.Missiles.Count, before.Hp), Is.EqualTo((0, 200)));
        }

        /// <summary>Lightning goes through one figure into the next; a ball of fire stops at the first.</summary>
        [TestCase(1, 2)] [TestCase(0, 1)]
        public void LightningFliesOn(int type, int struck)
        {
            var g = World();
            var figures = new[] { Add(g, At(8), At(10), hp: 200), Add(g, At(5), At(10), hp: 200) };
            TestWorld.Run(Missiles.Launch(g, type, 180, 0, g.PartyY, g.PartyX));
            for (int i = 0; i < 60; i++) TestWorld.Run(Missiles.WorldStep(g));
            Assert.That(figures.Count(f => f.Hp < 200), Is.EqualTo(struck));
        }

        /// <summary>DF-E379: a returning weapon turns round at the figure it meets and is in the hand again as soon as it reaches the party.</summary>
        [Test]
        public void AReturningWeaponComesStraightBackFromAFigure()
        {
            const int Weapon = 0x1c;
            var g = World();
            g.ItemTypes = Items.ItemWorld.Types(new Items.ItemWorld.Def(Weapon, ItemClass.Thrown));
            Add(g, At(7), At(10), hp: 200);
            TestWorld.Run(ThrownItems.Launch(g, Weapon, 0, 180, 0, g.PartyY, g.PartyX));
            int steps = 0;
            for (; steps < 40 && g.Here.FloorItems.Count > 0; steps++) TestWorld.Run(WorldStep.Step(g));
            Assert.That(g.Party[0].Items.Contains(Weapon), Is.True, "back");
            Assert.That(steps, Is.LessThan(ThrownItems.Range(g, Weapon, 0)), "far less than its range out and back");
        }

        // ---- the real game ----

        /// <summary>In a level of the game one figure dies and drops what it carries, another strikes, a member is hurt: a save keeps all of it.</summary>
        [Test]
        public void AFightComesBackFromASave()
        {
            var g = MenzoSaveTests.Started();
            TestWorld.RunClicking(g, GameWorld.Start(g, null, 4, 5, 5, 0));
            var near = g.Here.Monsters.First(m => !m.Absent && g.TypeNumbered(m.Type).Hostile);
            int at = g.Here.Monsters.IndexOf(near);
            near.Walk.Carried[0] = 0x41;
            FigureCombat.Hurt(g, at, near.Hp);
            TestWorld.RunClicking(g, CombatFlow.DamageMember(g, 1, 1));
            for (int i = 0; i < 200 && !near.Dead; i++)
            {
                g.Clock.Ticks += 5;
                TestWorld.RunClicking(g, WorldStep.Step(g));
            }
            var other = g.Here.Monsters.First(m => !m.Absent && !m.Dead && g.TypeNumbered(m.Type).Hostile);
            FigureCombat.Hurt(g, g.Here.Monsters.IndexOf(other), 1);
            other.Walk.State = 1;
            other.Walk.Frame = 2;
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(g, store, 3, "fight"), Is.True);
            var h = MenzoSaveTests.Loaded(store, 3);
            Assert.That(near.Dead, Is.True);
            Assert.Multiple(() =>
            {
                Assert.That(h.Here.Monsters.Select(m => (m.Type, m.Hp, m.Dead, m.Flags, m.Walk.State, m.Walk.Frame)), Is.EqualTo(g.Here.Monsters.Select(m => (m.Type, m.Hp, m.Dead, m.Flags, m.Walk.State, m.Walk.Frame))));
                Assert.That(h.Party.Select(m => (m.HitPoints, m.Status, m.Experience[0], m.LastDamage[2])), Is.EqualTo(g.Party.Select(m => (m.HitPoints, m.Status, m.Experience[0], m.LastDamage[2]))));
                Assert.That(h.Here.FloorItems.Count(o => o.Type == 0x41), Is.EqualTo(g.Here.FloorItems.Count(o => o.Type == 0x41)).And.Positive);
            });
        }
    }
}
