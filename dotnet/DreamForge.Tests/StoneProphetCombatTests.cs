// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's fight where its rules are its own: whom a blow falls on and what it does, its missiles, its weapons,
// what blinds and dazes and for how long, experience and levels. Made-up figures in a made-up level; the rules that only
// calculate were compared with the original program in an emulator, case by case, when they were written.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetCombatTests
    {
        const int Awake = FigureWalk.AwakeBit, Full = 50, Hand0 = PartyInventory.SlotHand0;

        static int At(int cell, int fraction = 0x8000) => TestWorld.Fx(cell, fraction);

        // The party in the middle of cell (10, 10) of a level without sky, four fighters; every figure type strikes for 3
        // and hits but on a rolled 1.
        static GameState World()
        {
            var g = TestWorld.New(null, 24, 24);
            var rules = StoneProphet.Profile.World;
            g.Numbers = rules.Numbers;
            g.Combat = rules.Combat;
            g.Items = rules.Items;
            g.MonsterTypes = Enumerable.Range(0, 0x21).Select(_ => new MonsterType
            {
                Name = "figure", Radius = 0x5000, Height = 0x80, Frames = 4, Views = 1, Wait = 1, Steps = new[] { 0x1000, 0x1000, 0x1000, 0x1000 }, Hostile = true,
                Attacks = 1, AttackCount = 1, AttackSides = 1, AttackAdd = 2, AttackPictures = 3, AttackHalfReach = 0xC000, AttackStrikePicture = 1,
                ToHit = -40, Xp = 100, HitDice = 1,
            }).ToArray();
            g.MissileTypes = Enumerable.Range(0, 0x1b).Select(_ => new ObjectType { Frames = 4 }).ToArray();
            g.Here.Monsters.Clear();
            g.Here.Data.Header.Sky = ViewLayout.NoSky;
            for (int i = 0; i < GameState.PartySize; i++)
            {
                var c = g.Party[i] = Character.Parse(new byte[0x41C], 0, StoneProphet.Profile.Saves);
                (c.Name, c.HitPoints, c.MaxHitPoints, c.Levels[0], c.BaseArmourClass, c.Thac0) = ("M" + i, Full, Full, 1, 10, -40);
                c.ClassIds[1] = c.ClassIds[2] = -1;
                Array.Fill(c.Ability, 10);
                Array.Fill(c.BaseAbility, 10);
                Array.Fill(c.Items, -1);
            }
            g.HeldItem = -1;
            g.PartyX = g.PartyY = At(10);
            g.PartyHeight = g.Numbers.HeightOnFloor;
            g.Clock.Ticks = 1000;
            g.Clock.GameClock = 1000;
            g.Story = new ProphetHooks(g);
            return g;
        }

        static PlacedObject Add(GameState g, int row, int col, int type = 6, int hp = 10, int flags = 0)
        {
            var m = TestWorld.Figure(row, col, type);
            m.Hp = (short)hp;
            m.Flags = Awake | flags;
            m.Walk = new FigureWalkState { Attack = 1 };
            g.Here.Monsters.Add(m);
            return m;
        }

        static void Blows(GameState g, int count, Func<bool> until = null)
        {
            for (int i = 0; i < count && until?.Invoke() != true; i++)
            {
                g.Clock.Ticks += 7;
                TestWorld.Run(ProphetCombat.Blow(g, 0));
            }
        }

        static int Bearing(GameState g, int row, int col, int toRow, int toCol) => FigureWalk.Bearing(row, col, toRow, toCol) % 360;

        static ItemTypes Things()
        {
            var b = new byte[4 + 0x100 * ItemTypes.RecordSize];
            BitConverter.GetBytes(0x100).CopyTo(b, 0);
            return ItemTypes.Parse(b);
        }

        static int Hurt(GameState g) => g.Party.Count(c => c.HitPoints < Full);

        // ---- a figure's blow ----

        /// <summary>DF-E554: whichever way the party faces, a figure on one side of it strikes the members on that side, half of the time each where two are as near.</summary>
        [Test]
        public void ABlowFallsOnTheNearestMembers([Values(0, 45, 180, 270)] int facing)
        {
            var g = World();
            g.Facing = facing;
            var near = new[] { new[] { 0, 3 }, new[] { 3 }, new[] { 2, 3 }, new[] { 2 }, new[] { 1, 2 }, new[] { 1 }, new[] { 0, 1 }, new[] { 0 } };
            var m = Add(g, At(9), At(10));
            for (int side = 0; side < 8; side++)
            {
                m.Walk.Angle = (facing + 45 * side) % 360;
                var struck = Enumerable.Range(0, 200).Select(i => { g.Clock.Ticks += 7919; return ProphetCombat.Target(g, m, g.MonsterTypes[6]); }).Distinct().OrderBy(t => t);
                Assert.That(struck, Is.EqualTo(near[side]), $"side {side}");
            }
        }

        /// <summary>
        /// Whom a blow falls on when the nearest member is down (the angles 315, 225, 135 and 45 are nearest to members 0, 1, 2 and 3):
        /// without sky the one before or behind them, then the other side; under the sky the next one around.
        /// </summary>
        [TestCase(false, 225, "", 1)]
        [TestCase(false, 135, "2", 3)]
        [TestCase(false, 225, "0 1", 2)]
        [TestCase(false, 135, "2 3", 1)]
        [TestCase(false, 225, "0 1 2 3", -1)]
        [TestCase(true, 135, "2", 1)]
        [TestCase(true, 135, "1 2", 0)]
        [TestCase(true, 315, "0", 3)]
        [TestCase(true, 225, "0 1 3", 2)]
        [TestCase(true, 225, "0 1 2 3", -1)]
        public void ABlowFindsWhoIsLeft(bool sky, int angle, string down, int struck)
        {
            var g = World();
            g.Here.Data.Header.Sky = sky ? (byte)0 : (byte)ViewLayout.NoSky;
            foreach (string member in down.Split(' ', StringSplitOptions.RemoveEmptyEntries)) g.Party[int.Parse(member)].Status = CombatRules.StatusDead;
            var m = Add(g, At(9), At(10));
            m.Walk.Angle = angle;
            Assert.That(ProphetCombat.Target(g, m, g.MonsterTypes[6]), Is.EqualTo(struck));
        }

        /// <summary>Attack flags that shoot send a missile now and then from any distance; a blow falls beside them only in reach, and the cloud's other owner never strikes.</summary>
        [TestCase(ProphetCombat.ShootsLightning, 1)]
        [TestCase(ProphetCombat.ShootsFire, 0)]
        [TestCase(ProphetCombat.ShootsBite, 0x18)]
        [TestCase(ProphetCombat.ShootsCloud, 5)]
        public void AFigureShootsFromAfar(int flags, int missile)
        {
            var g = World();
            g.MonsterTypes[6].AttackFlags = flags;
            Add(g, At(4), At(10));
            Blows(g, 40);
            Assert.That(g.Missiles.Select(m => m.Type).Distinct(), Is.EqualTo(new[] { missile }));
            Assert.That(g.Missiles.Count, Is.InRange(3, 25), "three in ten");
            Assert.That(Hurt(g), Is.Zero);
        }

        /// <summary>What a blow does beside its damage, each with its end: the paralysis by the clock, the blindness by its hours, the poison not at all.</summary>
        [Test]
        public void ABlowParalysesPoisonsAndBlinds()
        {
            var g = World();
            g.MonsterTypes[ProphetCombat.Type8].AttackFlags = ProphetCombat.Paralyses | ProphetCombat.Poisons | ProphetCombat.Blinds;
            Add(g, At(9, 0x4000), At(10), ProphetCombat.Type8);
            const int all = CombatRules.StatusParalysed | CombatRules.StatusPoisoned | ProphetCombat.StatusBlinded;
            Character C() => g.Party.FirstOrDefault(p => (p.Status & all) == all);
            foreach (var p in g.Party) p.HitPoints = p.MaxHitPoints = 5000;
            Blows(g, 400, () => C() != null);
            var c = C();
            Assert.That(c, Is.Not.Null);
            Assert.That(c.BlindHours, Is.InRange(1, 4));
            g.Here.Monsters.Clear();
            g.Clock.GameClock = c.ParalysedUntil;
            MemberEffects.ExpireEffects(g);
            Assert.That(c.Status & all, Is.EqualTo(CombatRules.StatusPoisoned | ProphetCombat.StatusBlinded));
            int hours = c.BlindHours;
            for (int h = 0; h < hours; h++)
            {
                Assert.That(c.Status & ProphetCombat.StatusBlinded, Is.Not.Zero);
                int before = g.Clock.TimeOfDay >> 16;
                g.Clock.TimeOfDay = (before + 1) % 24 << 16;
                TestWorld.Run(((ProphetHooks)g.Story).HourPassed(before));
            }
            Assert.That(c.Status & all, Is.EqualTo(CombatRules.StatusPoisoned));
        }

        /// <summary>Who loses the last point of strength or the last level dies; before that one is gone for each blow that drains.</summary>
        [TestCase(ProphetCombat.DrainsStrengthAbility)]
        [TestCase(ProphetCombat.DrainsLevelAbility)]
        public void ADrainKillsInTheEnd(int ability)
        {
            var g = World();
            g.MonsterTypes[6].Abilities = ability;
            foreach (var c in g.Party) (c.HitPoints, c.MaxHitPoints, c.Levels[0]) = (30000, 30000, 3);
            Add(g, At(9, 0x4000), At(10)).Walk.Angle = 45;     // on the third member's side
            var p = g.Party[3];
            int Now() => ability == ProphetCombat.DrainsLevelAbility ? p.Levels[0] : p.Ability[0];
            var seen = new List<int> { Now() };
            for (int i = 0; i < 2000 && p.Status < CombatRules.StatusDead; i++)
            {
                g.Clock.Ticks += 7;
                p.HitPoints = 30000;
                TestWorld.Run(ProphetCombat.Blow(g, 0));
                if (Now() != seen.Last()) seen.Add(Now());
            }
            Assert.That(p.Status & CombatRules.StatusDead, Is.Not.Zero);
            Assert.That(seen.Zip(seen.Skip(1), (a, b) => a - b), Is.All.EqualTo(1));
            Assert.That(seen.Count, Is.EqualTo(ability == ProphetCombat.DrainsLevelAbility ? 4 : 10));
        }

        /// <summary>Who has two classes above the first level and dies at the third, which has only one, dies as of any wound: nothing of its state stays.</summary>
        [Test]
        public void ADrainedThirdClassKillsLikeAWound()
        {
            var g = World();
            var type = g.MonsterTypes[6];
            (type.Abilities, type.AttackCount, type.AttackSides, type.AttackAdd) = (ProphetCombat.DrainsLevelAbility, 0, 0, 0);     // one point at most, so that only the drain kills
            foreach (var c in g.Party) (c.HitPoints, c.MaxHitPoints, c.Levels[0]) = (30000, 30000, 3);
            Add(g, At(9, 0x4000), At(10)).Walk.Angle = 45;     // on the third member's side
            var p = g.Party[3];
            (p.ClassIds[0], p.ClassIds[1], p.ClassIds[2]) = (ItemRules.ClassFighter, ItemRules.ClassMage, ItemRules.ClassThief);
            for (int i = 0; i < 2000 && p.Status < CombatRules.StatusDead; i++)
            {
                (p.Levels[0], p.Levels[1], p.Levels[2]) = (2, 2, 1);
                p.Status |= ProphetCombat.StatusBlinded;
                g.Clock.Ticks += 7;
                p.HitPoints = p.MaxHitPoints = 30000;
                TestWorld.Run(ProphetCombat.Blow(g, 0));
            }
            Assert.That((p.Levels[0], p.Levels[1], p.Levels[2], p.HitPoints, p.Status), Is.EqualTo((2, 2, 0, 0, CombatRules.StatusDead)));
        }

        /// <summary>DF-E559: the flag that wards the party keeps paralysis, poison and blindness off, by a blow as well.</summary>
        [Test]
        public void TheWardHoldsAgainstBlows()
        {
            var g = World();
            g.MonsterTypes[ProphetCombat.Type8].AttackFlags = ProphetCombat.Paralyses | ProphetCombat.Poisons | ProphetCombat.Blinds;
            Add(g, At(9, 0x4000), At(10), ProphetCombat.Type8);
            foreach (var p in g.Party) p.HitPoints = p.MaxHitPoints = 5000;
            g.SetQuestFlag(100);
            Blows(g, 200);
            Assert.That(g.Party.Any(p => p.HitPoints < 5000));
            Assert.That(g.Party.Select(p => p.Status), Is.All.Zero);
        }

        /// <summary>DF-E561: the desert's western edge wears down the figures as the others do.</summary>
        [TestCase(0x14, 5, true)]
        [TestCase(5, 0x14, true)]
        [TestCase(0x14, 0x14, false)]
        public void TheDesertsEdgeHarmsFigures(int row, int col, bool harmed)
        {
            var g = World();
            g.Level = ProphetDesert.Level;
            var m = Add(g, At(row), At(col), hp: 500);
            for (int i = 0; i < 20; i++) TestWorld.Run(WorldStep.Step(g));
            Assert.That(m.Hp < 500, Is.EqualTo(harmed));
        }

        /// <summary>DF-E563: the slow cloud kills the weak figures and takes a few hit points of the strong; who resists it is spared.</summary>
        [Test]
        public void TheSlowCloudHarmsFigures()
        {
            var g = World();
            g.MonsterTypes[7].HitDice = g.MonsterTypes[8].HitDice = 6;
            g.MonsterTypes[8].Resistance = 0x100;
            var (weak, strong, spared) = (Add(g, At(8), At(10), 6, 500), Add(g, At(8), At(10), 7, 500), Add(g, At(8), At(10), 8, 500));
            ProphetMissiles.HitFigures(g, new PlacedObject { Type = 5, Row = At(8), Col = At(10) });
            Assert.That(weak.Hp, Is.LessThanOrEqualTo(0));
            Assert.That(500 - strong.Hp, Is.InRange(1, 10));
            Assert.That(spared.Hp, Is.EqualTo(500));
        }

        // ---- missiles ----

        /// <summary>DF-E556: a bite from afar poisons where it strikes, as the figure that sent it does, and one of nobody's only hurts.</summary>
        [Test]
        public void ABiteWorksWhereItStrikes([Values] bool sent)
        {
            var g = World();
            foreach (var c in g.Party) c.HitPoints = c.MaxHitPoints = 5000;
            for (int i = 0; i < 30; i++)
            {
                var m = ProphetMissiles.Place(g, 0x18, 0, 0, g.PartyY, g.PartyX);
                m.Sender = sent ? 6 | ProphetCombat.Poisons << 8 : 0;
                TestWorld.Run(ProphetMissiles.HitParty(g, m, new Out<bool>()));
            }
            Assert.That(g.Party.Any(c => (c.Status & CombatRules.StatusPoisoned) != 0), Is.EqualTo(sent));
            Assert.That(g.Party.All(c => c.HitPoints < 5000));
        }

        /// <summary>DF-E378: a figure's missile leaves it and the others alone and hurts the party; it is as strong as the difficulty says, on the lowest once.</summary>
        [Test]
        public void AFiguresMissileHurtsTheParty()
        {
            var g = World();
            foreach (var c in g.Party) c.HitPoints = c.MaxHitPoints = 500;
            Add(g, At(7), At(10));
            TestWorld.Run(ProphetMissiles.Launch(g, 0, Bearing(g, At(7), At(10), g.PartyY, g.PartyX), Missiles.CasterFigure, At(7), At(10)));
            for (int i = 0; i < 12 && g.Missiles.Count > 0; i++) TestWorld.Run(WorldStep.Step(g));
            Assert.That((g.Missiles.Count, g.Here.Monsters[0].Hp), Is.EqualTo((0, 10)));
            Assert.That(g.Party.Select(c => 500 - c.HitPoints), Is.All.InRange(0, 6));
            Assert.That(g.Party.Any(c => c.HitPoints < 500));
        }

        /// <summary>Lightning goes through one figure into the next, a ball of fire stops at the first; what burns keeps type 5 from rising again.</summary>
        [TestCase(1, 2, true)]
        [TestCase(0, 1, false)]
        public void LightningFliesOn(int type, int struck, bool rises)
        {
            var g = World();
            g.Party[0].ClassIds[0] = ItemRules.ClassMage;
            g.Party[0].Levels[0] = 5;
            foreach (int row in new[] { 8, 6 }) Add(g, At(row), At(10), ProphetCombat.Type5, 500, ProphetFigures.RisesBit);
            TestWorld.Run(ProphetMissiles.Launch(g, type, Bearing(g, g.PartyY, g.PartyX, At(8), At(10)), 0, g.PartyY, g.PartyX));
            for (int i = 0; i < 12 && g.Missiles.Count > 0; i++) TestWorld.Run(WorldStep.Step(g));
            Assert.That(g.Here.Monsters.Count(m => m.Hp < 500), Is.EqualTo(struck));
            Assert.That((g.Here.Monsters[0].Flags & ProphetFigures.RisesBit) != 0, Is.EqualTo(rises));
            Assert.That(Hurt(g), Is.Zero, "the party's own missile spares it");
        }

        /// <summary>A party that tries to walk meets what is beside it: what flies is gone then, what stands stays.</summary>
        [TestCase(0, 0)]
        [TestCase(8, 1)]
        public void WalkingIntoAMissileHurts(int type, int left)
        {
            var g = World();
            foreach (var c in g.Party) c.HitPoints = c.MaxHitPoints = 500;
            ProphetMissiles.Place(g, type, 0, 1000, g.PartyY, g.PartyX);
            TestWorld.Run(ProphetMissiles.Met(g));
            Assert.That(g.Party.Any(c => c.HitPoints < 500));
            Assert.That(g.Missiles.Count, Is.EqualTo(left));
        }

        // ---- the party's weapons ----

        /// <summary>DF-E551: weapon 0x48 does the damage of its record, and against the undead its own two dice.</summary>
        [Test]
        public void TheWeaponAgainstTheUndead([Values] bool undead)
        {
            var g = World();
            g.ItemTypes = Things();
            var weapon = g.ItemTypes[0x48];
            (weapon.DamageDice, weapon.DamageSides, weapon.Kind) = (1, 1, ItemClass.Blunt);
            if (undead) g.MonsterTypes[6].KindFlags |= MonsterType.Undead;
            var m = Add(g, At(9), At(10), 6, 30000);
            var harm = new HashSet<int>();
            for (int i = 0; i < 200; i++)
            {
                int before = m.Hp;
                TestWorld.Run(CombatFlow.PartyAttack(g, 1, 0, 0x48, 0));
                harm.Add(before - m.Hp);
            }
            harm.Remove(0);
            Assert.That((harm.Min(), harm.Max()), Is.EqualTo(undead ? (2, 8) : (1, 1)));
        }

        /// <summary>The poisoned weapon keeps type 5 from rising again and wears a figure down by the clock, down to its death.</summary>
        [Test]
        public void ThePoisonOfAWeaponKills()
        {
            var g = World();
            g.ItemTypes = Things();
            var m = Add(g, At(9), At(10), ProphetCombat.Type5, 3, ProphetFigures.RisesBit);
            int damage = 0;
            g.Story.WeaponHit(0, 0xbf, m, 10, ref damage);
            Assert.That((m.Flags & ProphetFigures.RisesBit, m.Walk.PoisonedUntil > g.Clock.Ticks), Is.EqualTo((0, true)));
            int hour = g.Clock.TimeOfDay >> 16, steps = 0;
            for (; steps < 10 && m.Hp > 0; steps++)
            {
                g.Clock.GameClock += ProphetCombat.PoisonStep + 1;
                TestWorld.Run(((ProphetHooks)g.Story).HourPassed(hour));
            }
            Assert.That((steps, m.Walk.State), Is.EqualTo((3, FigureWalkState.Dying)));
            Assert.That(g.Party.Sum(c => c.Experience[0]), Is.GreaterThan(0));
        }

        /// <summary>Water burns type 5 and keeps it from rising again, but one that dies of it was still to rise and gives no experience; a peaceful figure is not met at all.</summary>
        [TestCase(500, false, 0)]
        [TestCase(1, false, 0)]
        [TestCase(500, true, ProphetFigures.RisesBit)]
        public void WaterBurnsWhatRises(int hp, bool peaceful, int rises)
        {
            var g = World();
            g.ItemTypes = Things();
            var m = Add(g, At(9), At(10), ProphetCombat.Type5, hp, ProphetFigures.RisesBit | (peaceful ? ProphetFigures.PeacefulBit : 0));
            var missed = new Out<int>();
            TestWorld.Run(Missiles.HitMonsters(g, new PlacedObject { Type = 0xcd, Row = At(9), Col = At(10) }, false, missed));
            Assert.That((missed.Value, m.Hp < hp, m.Flags & ProphetFigures.RisesBit), Is.EqualTo((peaceful ? 1 : 0, !peaceful, rises)));
            Assert.That(m.Walk.State == FigureWalkState.Dying, Is.EqualTo(hp == 1));
            Assert.That(g.Party.Sum(c => c.Experience[0]), Is.Zero);
        }

        /// <summary>An attack ends the party's Invisibility and the attacker's to the undead, each with its sound; the one of a potion stays, unheard.</summary>
        [Test]
        public void AnAttackEndsWhatHidesTheParty()
        {
            const int invisible = 0x20, toUndead = 1 << CombatRules.InvisibleToUndeadTimer, potion = 4;
            var g = World();
            g.CombatSoundBase = 1000;
            int Ends(int member)
            {
                SoundQueue.Clear(g);
                CombatRules.BreakInvisibility(g, member);
                return g.Sound.Slots[0].Sample;
            }
            g.Party[1].Effects = invisible;
            g.Party[1].Status = potion;
            Assert.That((Ends(0), g.Party[1].Effects), Is.EqualTo((SoundState.None, invisible)), "the potion's");
            g.Party[1].Status = 0;
            Assert.That((Ends(0), g.Party[1].Effects), Is.EqualTo((1000 + 0x2f, 0)));
            g.Party[0].Effects = g.Party[1].Effects = toUndead;
            Assert.That((Ends(0), g.Party[0].Effects, g.Party[1].Effects), Is.EqualTo((1000 + 0x31, 0, toUndead)), "the attacker's only");
            Assert.That(Ends(0), Is.EqualTo(SoundState.None), "nothing to end");
        }

        // ---- experience ----

        /// <summary>DF-E552, DF-E553: a wise cleric gets a tenth more and a clever one nothing; a level gives at least one hit point whatever the constitution.</summary>
        [Test]
        public void WisdomHelpsClericsAndNoLevelCostsHitPoints()
        {
            var g = World();
            foreach (var c in g.Party) (c.ClassIds[0], c.Ability[2]) = (ItemRules.ClassCleric, 3);
            g.Party[0].Ability[4] = 16;
            g.Party[1].Ability[3] = 16;
            CombatRules.AwardXp(g, 4000);
            Assert.That(g.Party.Select(c => c.Experience[0]), Is.EqualTo(new[] { 1100u, 1000u, 1000u, 1000u }));
            for (int i = 0; i < 40; i++)
            {
                var before = g.Party.Select(c => (c.Levels[0], c.MaxHitPoints)).ToArray();
                CombatRules.AwardXp(g, 8000);
                for (int k = 0; k < 4; k++)
                    Assert.That(g.Party[k].MaxHitPoints - before[k].MaxHitPoints, Is.GreaterThanOrEqualTo(g.Party[k].Levels[0] - before[k].Item1));
            }
            Assert.That(g.Party[0].Levels[0], Is.GreaterThan(5));
        }

        /// <summary>A figure that will rise gives nothing and rises whole; one that will not counts once.</summary>
        [Test]
        public void ARisingFigureGivesNoExperience([Values] bool rises)
        {
            var g = World();
            g.MonsterTypes[ProphetCombat.Type5].HitDice = 4;
            Add(g, At(7), At(10), ProphetCombat.Type5, 3, rises ? ProphetFigures.RisesBit : 0);
            TestWorld.Run(CombatFlow.DamageMonster(g, 0, 5, 0));
            for (int i = 0; i < 100; i++) { g.Clock.Ticks++; TestWorld.Run(WorldStep.Step(g)); }
            Assert.That(g.Party.Sum(c => c.Experience[0]), rises ? Is.Zero : Is.EqualTo(300));
            Assert.That(g.Here.Monsters[0].Dead, Is.EqualTo(!rises));
        }
    }
}
