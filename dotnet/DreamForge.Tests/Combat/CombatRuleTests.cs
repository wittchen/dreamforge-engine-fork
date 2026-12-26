// SPDX-License-Identifier: GPL-3.0-only
// The combat rules (Simulation/Combat) and Strahd's own (Games/Strahd/StrahdCombat.cs) without game data, in the item
// world (four fighters of strength 16, level 5, 10 hit points) with Strahd's combat tables and figure types made here;
// the combat fields of the game's own type and INIT files with game data.
using System;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.Combat
{
    public class CombatRuleTests
    {
        /// <summary>
        /// A blow takes from Strahd (type 8) only while he has more than 10 hit points, and one that would fell him leaves
        /// 10; in mode 3 none counts. Another figure loses them all.
        /// </summary>
        [TestCase(8, 0, 55, 5, 50)]
        [TestCase(8, 0, 12, 5, 7)]
        [TestCase(8, 0, 12, 12, 10)]
        [TestCase(8, 0, 10, 5, 10)]
        [TestCase(8, 3, 55, 5, 55)]
        [TestCase(5, 0, 12, 12, 0)]
        public void NoBlowFellsStrahd(int type, int mode, int hp, int damage, int left) =>
            Assert.That(StrahdCombat.HitPointsAfter(new PlacedObject { Type = (ushort)type, Top = mode, Hp = hp }, damage), Is.EqualTo(left));

        const int Weapon = 0x40, PlainWeapon = 0x41, Rod = StrahdCombat.RodOfSmiting;

        static GameState World(bool dungeon = false, params ItemWorld.Def[] items)
        {
            var g = ItemWorld.New(ItemWorld.Types(items), dungeon: dungeon);
            g.Combat = StrahdCombat.Tables;
            g.MonsterTypes = Enumerable.Range(0, 0x60).Select(k => new MonsterType { Radius = 0x8000, HitDice = 3, Hostile = StrahdHooks.IsHostileType(k) }).ToArray();
            for (int m = 0; m < GameState.PartySize; m++) { g.Party[m].Name = $"M{m}"; g.Party[m].Thac0 = 15; }
            return g;
        }

        /// <summary>A figure of <paramref name="type"/> on the party's spot, facing <paramref name="face"/>.</summary>
        static PlacedObject Figure(GameState g, int type, int hp = 20, int face = 0)
        {
            var m = new PlacedObject { Row = g.PartyY, Col = g.PartyX, Type = type, Hp = hp, Face = face };
            g.Here.Monsters.Add(m);
            return m;
        }

        [Test]
        public void ASaveLoadedLeavesTheBiosCounterRunningOn()
        {
            var strahd = StrahdsPossession.Profile;
            var save = SaveGame.Open(GameData.RequireSave(strahd.Key), strahd.Saves);
            var g = new GameState();
            g.Clock.BootTicksAtZero = 5000;
            g.Clock.Ticks = 100;
            uint before = g.Clock.BootTicks;
            RunClicking(g, g.ReadSave(save));
            Assert.That(g.Clock.BootTicks - before, Is.EqualTo(g.Clock.Ticks - save.Ticks), "only the ticks since the load");
        }

        [Test]
        public void TheBiosCounterRunsWithTheTicksAndOnPastASave()
        {
            var c = new ClockState { BootTicksAtZero = 1000, Ticks = 50 };
            Assert.That(c.BootTicks, Is.EqualTo(1050u));
            c.RebaseBootTicks(7);
            c.Ticks = 7;
            Assert.That(c.BootTicks, Is.EqualTo(1050u), "a save setting the ticks does not move it");
            c.BootTicksAtZero = ClockState.BootTicksPerDay - 1;
            c.Ticks = 1;
            Assert.That(c.BootTicks, Is.Zero, "midnight");
            Assert.That(ClockState.BootTicksAt(TimeSpan.FromHours(12)), Is.EqualTo(786520u), "18.2 ticks a second since midnight");
        }

        [Test]
        public void AnEnchantedWeaponHitsMoreEasily()
        {
            var g = World(false, new ItemWorld.Def(Weapon, 10, ench: 2), new ItemWorld.Def(PlainWeapon, 10));
            var monster = Figure(g, 4);
            uint seed = 1;
            int die;
            do { g.Random.Seed(++seed); die = Dice.Roll(g.Random, 1, 20, 0, 0); } while (die < 4 || die > 16);
            g.Party[0].Thac0 = die + 1;                                         // the plain weapon needs one more than the die
            g.Random.Seed(seed);
            bool plain = CombatRules.MemberAttackRoll(g, 0, monster, g.MonsterTypes[4], PlainWeapon, true, out int roll);
            g.Random.Seed(seed);
            bool enchanted = CombatRules.MemberAttackRoll(g, 0, monster, g.MonsterTypes[4], Weapon, true, out _);
            Assert.That((plain, enchanted, roll), Is.EqualTo((false, true, die)), "DF-E9 fixed: +2 lowers the number to beat");
        }

        /// <summary>
        /// DF-E743: in Strahd's Possession a weapon's enchantment adds to its damage, less what the dice of five weapons hold
        /// of it, but not in the original's style; the other two games add it in both. 1d1 here, and strength 16's +1.
        /// </summary>
        [TestCase(PlayStyle.Modern, Weapon, 2, false, 4)]
        [TestCase(PlayStyle.Modern, Weapon, 0, false, 2)]
        [TestCase(PlayStyle.Modern, 74, 3, false, 2)]
        [TestCase(PlayStyle.Modern, 87, 1, false, 2)]
        [TestCase(PlayStyle.Modern, 89, 2, false, 2)]
        [TestCase(PlayStyle.Modern, 104, 2, false, 2)]
        [TestCase(PlayStyle.Modern, 105, 2, false, 3)]
        [TestCase(PlayStyle.Original, Weapon, 2, false, 2)]
        [TestCase(PlayStyle.Original, 105, 2, false, 2)]
        [TestCase(PlayStyle.Original, Weapon, 2, true, 4)]
        public void AWeaponsEnchantmentAddsToItsDamage(PlayStyle style, int item, int enchantment, bool otherGame, int damage)
        {
            var g = World(false, new ItemWorld.Def(item, 10, ench: enchantment));
            if (otherGame) g.Combat = new CombatTables { PlusAddsDamage = true, StrengthHit = g.Combat.StrengthHit, StrengthDamage = g.Combat.StrengthDamage };
            g.UseStyle(style);
            var type = g.ItemTypes[item];
            (type.DamageDice, type.DamageSides) = (1, 1);
            g.Here.Monsters.Clear();
            Figure(g, 4).Flags = PlacedObject.GlowBit;
            var blow = new MemberBlow();
            CombatRules.AttackResolve(g, 0, item, 0, blow);
            Assert.That((blow.Hit, blow.Damage), Is.EqualTo((true, damage)));
        }

        [TestCase(MonsterType.ImmuneMagicLow, 2, 1, Description = "B055 fixed: 0x20000 blocks up to +2")]
        [TestCase(MonsterType.ImmuneMagicLow, 3, 9, Description = "B055 fixed: 0x20000 lets +3 through")]
        [TestCase(MonsterType.ImmuneMagicHigh, 3, 1, Description = "B055 fixed: 0x40000 blocks from +3")]
        [TestCase(MonsterType.ImmuneMagicHigh, 2, 9, Description = "0x40000 lets +2 through")]
        [TestCase(MonsterType.ImmuneEdged, 0, 1, Description = "an ordinary edged weapon against 0x4000")]
        [TestCase(MonsterType.ImmuneMagicLow, 0, 9, Description = "an ordinary weapon is not magic")]
        public void ImmunitiesBlockByWeaponClassAndEnchantment(int immunity, int enchantment, int damage)
        {
            var g = World(false, new ItemWorld.Def(Weapon, 10, ench: enchantment));
            var type = new MonsterType { Immunity = immunity };
            Assert.That(CombatRules.ApplyResistance(g, 9, type, Weapon), Is.EqualTo(damage));
        }

        [TestCase(StrahdCombat.SmitingTypeA, 20, 12, 15, 11, Description = "B057 fixed: a rolled 20 slays and spends a charge")]
        [TestCase(StrahdCombat.SmitingTypeB, 20, 0, 4, 0, Description = "no charge left: the weapon's roll")]
        [TestCase(5, 20, 12, 12, 11, Description = "B057 fixed: a rolled 20 triples against others")]
        [TestCase(5, 19, 12, 4, 12, Description = "any other roll: the weapon's roll")]
        public void TheRodOfSmitingSlaysOrTriplesOnARolledTwenty(int type, int roll, int charges, int damage, int chargesLeft)
        {
            var g = World(false, new ItemWorld.Def(Rod, 9, sub: 0));
            g.ItemCharges[0] = charges;
            var monster = Figure(g, type, hp: 15);
            int dealt = 4;
            Assert.That(StrahdCombat.WeaponHit(g, Rod, monster, roll, ref dealt), Is.True);
            Assert.That((dealt, g.ItemCharges[0]), Is.EqualTo((damage, chargesLeft)));
        }

        [Test]
        public void TheRodDoesTwoDiceOfEightAndTwelveAgainstItsTypesWithoutATwenty()
        {
            var g = World(false, new ItemWorld.Def(Rod, 9, sub: 0));
            var monster = Figure(g, StrahdCombat.SmitingTypeA);
            int dealt = 4;
            StrahdCombat.WeaponHit(g, Rod, monster, 7, ref dealt);
            Assert.That(dealt, Is.InRange(14, 28));
            Assert.That(g.ItemCharges[0], Is.EqualTo(12), "no charge spent");
        }

        [Test]
        public void NobodyGetsExperienceWhenNobodyCanAct()
        {
            var g = World();
            foreach (var c in g.Party) c.Status = CombatRules.StatusParalysed;
            Assert.DoesNotThrow(() => CombatRules.AwardXp(g, 100), "B058 fixed: no division by zero");
            Assert.That(g.Party.Select(c => c.Experience[0]), Has.All.Zero);
        }

        [Test]
        public void ExperienceRaisesALevelWithItsHitPointsAndThac0()
        {
            var g = World();
            for (int m = 1; m < 4; m++) g.Party[m].Status = CombatRules.StatusParalysed;
            var c = g.Party[0];
            c.Levels[0] = 1;
            CombatRules.AwardXp(g, 2000);
            Assert.That((c.Levels[0], c.Experience[0], c.Thac0, g.MessageText), Is.EqualTo((2, 2000u, 18, "M0 gains a level.")));
            Assert.That(c.MaxHitPoints, Is.InRange(11, 20), "a d10 more");
            Assert.That(c.HitPoints, Is.EqualTo(c.MaxHitPoints));
        }

        /// <summary>A member raised so often that its constitution is 0 gains its level with the bonus of 1, and those behind it get theirs.</summary>
        [Test]
        public void AConstitutionOfNothingDoesNotStopTheExperience()
        {
            var g = World();
            foreach (var c in g.Party) c.Levels[0] = 1;
            g.Party[1].Ability[2] = 0;
            CombatRules.AwardXp(g, 8000);
            Assert.That(g.Party.Select(c => (c.Levels[0], c.MaxHitPoints > 10)), Is.All.EqualTo((2, true)));
        }

        /// <summary>DF-E720: of three classes the lot falls only among the highest, on each of them.</summary>
        [Test]
        public void ALevelDrainSparesTheLowerClass()
        {
            var g = World();
            var c = g.Party[0] = ItemWorld.Member(ItemRules.ClassFighter, ItemRules.ClassThief, ItemRules.ClassMage);
            c.Name = "M0";
            var hit = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < 100; i++)
            {
                (c.Levels[0], c.Levels[1], c.Levels[2]) = (2, 1, 2);
                Advancement.DrainLevel(g, 0);
                hit.Add(c.Levels[0] < 2 ? 0 : c.Levels[1] < 1 ? 1 : 2);
            }
            Assert.That(hit, Is.EquivalentTo(new[] { 0, 2 }));
        }

        [Test]
        public void ADrainedLevelTakesExperienceAndHitPointsOrTheLife()
        {
            var g = World();
            var c = g.Party[0];
            Advancement.DrainLevel(g, 0);
            Assert.That((c.Levels[0], c.Experience[0], g.MessageText), Is.EqualTo((4, 12000u, "M0 loses a level.")), "the middle of level 4's range");
            Assert.That(c.MaxHitPoints, Is.InRange(1, 9));
            c.Levels[0] = 1;
            c.Status = CombatRules.StatusPoisoned;
            Advancement.DrainLevel(g, 0);
            Assert.That((c.Levels[0], c.HitPoints, c.Status), Is.EqualTo((0, 0, CombatRules.StatusDead)));
        }

        [TestCase(false, 3, Description = "with sky the next member in line")]
        [TestCase(true, 1, Description = "without sky the other member of the column")]
        public void AFigureTurnsFromAMemberItCannotAttack(bool dungeon, int target)
        {
            var g = World(dungeon);
            var monster = Figure(g, 4, face: 1);                                // facing 10 / 45 + 1: member 0
            g.Party[0].Effects = CombatRules.EffectInvisible;
            var blow = new MonsterBlow();
            CombatRules.Strike(g, monster, g.MonsterTypes[4], blow);
            Assert.That(blow.Target, Is.EqualTo(target));
        }

        [Test]
        public void VladislavIsSparedAndNeverBroughtToTenHitPoints()
        {
            var g = World();
            var c = g.Party[2];
            c.Name = "VLADISLAV";
            c.Status = 0x80;
            c.HitPoints = 14;
            var type = new MonsterType { AttackBits = MonsterType.AttackPoisons, KindFlags = MonsterType.Diseases };
            var blow = new MonsterBlow { Target = 2, Spared = g.Story.SparedSpecialAttacks(2), Damage = 5 };
            CombatRules.MonsterAfflicts(g, Figure(g, 4), type, blow);
            Assert.That((blow.Spared, blow.Wound, c.Status), Is.EqualTo((true, false, 0x80)));
        }

        [Test]
        public void ThePoolsAbsorbInTurnBeforeTheMemberDies()
        {
            var g = World();
            var c = g.Party[0];
            c.ArmourAbsorb = 3;
            c.Effects = CombatRules.EffectArmour;
            c.AbsorbExtra = 2;
            c.TempHitPoints = 4;
            c.Status = CombatRules.StatusPoisoned;
            Assert.That(CombatRules.MemberAbsorbDamage(g, 0, 15, 100), Is.False, "15 - 2 - 4 = 9 of 10: the Armour pool only wears down");
            Assert.That((c.ArmourAbsorb, c.Effects, c.AbsorbExtra, c.TempHitPoints, c.HitPoints, c.Status), Is.EqualTo((0, 0, 0, 0, 1, CombatRules.StatusPoisoned)));
            Assert.That(CombatRules.MemberAbsorbDamage(g, 0, 1, 100), Is.True);
            Assert.That((c.HitPoints, c.Status, c.HandReady[2]), Is.EqualTo((0, CombatRules.StatusDead, 100 + CombatRules.HurtTicks)));
        }

        [Test]
        public void TheAssassinDropsItsItemsAndStrahdKeepsTenHitPoints()
        {
            var g = World();
            var assassin = Figure(g, StrahdCombat.Assassin, hp: 3);
            int items = g.Here.FloorItems.Count;
            Assert.That(CombatRules.TakeDamage(g, assassin, g.MonsterTypes[9], 5, true), Is.EqualTo(MonsterDamage.Dead));
            Assert.That((g.Here.FloorItems.Count - items, g.PendingStoryEvent, assassin.Ai, assassin.Timer), Is.EqualTo((4, 1, 1, 2)));
            var strahd = Figure(g, StrahdCombat.Strahd, hp: 30);
            Assert.That((CombatRules.TakeDamage(g, strahd, g.MonsterTypes[8], 50, true), strahd.Hp), Is.EqualTo((MonsterDamage.Hurt, 10)));
        }

        [Test]
        public void ADeadFigureOfARespawnTypeComesBackFarFromTheParty()
        {
            var g = New(null, 40, 40);
            g.MonsterTypes = Enumerable.Range(0, 8).Select(k => new MonsterType { HitDice = 2, Flags = 0x10000000 }).ToArray();
            g.Here.Data.Header.RespawnTypes[1] = 3;
            g.Clock.Ticks = 1234;
            var gone = g.Here.Monsters[2];
            CombatRules.RemoveMonster(g, 2);
            Assert.That(gone.Absent, Is.True, "type 2 does not come back");
            var back = g.Here.Monsters[3];
            back.Hp = -2;
            CombatRules.RemoveMonster(g, 3);
            Assert.That(back.Absent, Is.False);
            Assert.That((back.Col & 0xFFFF, back.Row & 0xFFFF, back.Flags, back.Cell), Is.EqualTo((0x8000, 0x8000, 0x10000000, (back.Row >> 16) * 40 + (back.Col >> 16))));
            Assert.That((back.Col >> 16) - 1, Is.GreaterThanOrEqualTo(15), "15 cells from the party's column");
            Assert.That(Math.Abs((back.Row >> 16) - 9), Is.GreaterThanOrEqualTo(15), "and from its row");
            Assert.That(back.Hp, Is.InRange(2, 12));
        }

        [Test]
        public void ADrainStopsAtStrengthOne()
        {
            var g = World();
            var c = g.Party[0];
            uint seed = 0;
            do g.Random.Seed(++seed); while (CombatRules.SavingThrow(g, 0));
            foreach (int strength in new[] { 3, 1 })
            {
                c.Ability[0] = strength;
                c.StrengthDrainTick = 0;
                g.Random.Seed(seed);
                CombatRules.StrengthDrain(g, 0, new MonsterBlow { Target = 0 });
                if (strength == 3)
                {
                    Assert.That(c.Ability[0], Is.EqualTo(2));
                    Assert.That(c.StrengthDrainTick, Is.GreaterThan(g.Clock.GameClock), "the recovery started");
                }
                else Assert.That((c.Ability[0], c.StrengthDrainTick), Is.EqualTo((1, 0)), "B1104 fixed: nothing lost, no recovery started");
            }
        }

        [Test]
        public void AFigureComingBackOnAZeroTickWordTakesTheBiosCounter()
        {
            (int, int, int) Respawn(uint ticks, uint bootAtZero)
            {
                var g = New(null, 40, 40);
                g.MonsterTypes = Enumerable.Range(0, 8).Select(k => new MonsterType { HitDice = 2, Flags = 0x10000000 }).ToArray();
                g.Here.Data.Header.RespawnTypes[1] = 3;
                g.Clock.Ticks = ticks;
                g.Clock.BootTicksAtZero = bootAtZero;
                var m = g.Here.Monsters[3];
                m.Hp = -2;
                CombatRules.RemoveMonster(g, 3);
                return (m.Col, m.Row, m.Hp);
            }
            Assert.That(Respawn(0x10000, 1234), Is.EqualTo(Respawn(1234, 0)), "the low tick word 0 seeds from the BIOS counter's");
        }

        [Test]
        public void BreakingInvisibilityForNobodyOnlyEndsThePartysInvisibility()
        {
            var g = World();
            foreach (var c in g.Party) c.Effects = CombatRules.EffectInvisible | CombatRules.EffectInvisibleToUndead;
            Assert.DoesNotThrow(() => CombatRules.BreakInvisibility(g, -1), "B1103 fixed: -1 is nobody");
            Assert.That(g.Party.Select(c => c.Effects), Has.All.EqualTo(CombatRules.EffectInvisibleToUndead));
        }

        [Test]
        public void WithTheFrontRowDeadTheRearRowStrikesBareHandedWithoutSky()
        {
            var g = World(true);
            g.Here.Monsters.Clear();
            Figure(g, 4).Flags = PlacedObject.GlowBit;
            g.Party[0].Status |= CombatRules.StatusDead;
            var blow = new MemberBlow();
            CombatRules.AttackResolve(g, 2, -1, 0, blow);
            Assert.That(blow.Monster, Is.EqualTo(-1), "one of the front row lives");
            g.Party[1].Status |= CombatRules.StatusDead;
            CombatRules.AttackResolve(g, 2, -1, 0, blow);
            Assert.That((blow.Monster, blow.Hit), Is.EqualTo((0, true)), "DF-E373");
        }

        [Test]
        public void AWardsBonusMakesTheSavingThrowEasier()
        {
            var g = World(false);
            int Saved(int bonus)
            {
                g.Random.Seed(7);
                return Enumerable.Range(0, 2000).Count(_ => CombatRules.SavingThrowSpell(g, 0, bonus));
            }
            Assert.That(Saved(2) - Saved(0), Is.InRange(100, 300), "DF-E371: two of twenty faces more");
        }

        [TestCase(false, 2, 0, Description = "with sky the rear row reaches")]
        [TestCase(true, 2, -1, Description = "without sky the rear row needs a two-handed weapon")]
        [TestCase(true, 0, 0, Description = "without sky the front row reaches")]
        public void ABareHandedBlowOnAGlowingFigureAlwaysHits(bool dungeon, int member, int reached)
        {
            var g = World(dungeon);
            g.Here.Monsters.Clear();
            var monster = Figure(g, 4);
            monster.Flags = PlacedObject.GlowBit;
            g.Party[1].Effects = CombatRules.EffectInvisible;
            var blow = new MemberBlow();
            CombatRules.AttackResolve(g, member, -1, 0, blow);
            Assert.That(blow.Monster, Is.EqualTo(reached));
            Assert.That(g.Party[1].Effects, Is.Zero, "attacking breaks the party's invisibility");
            if (reached != 0) return;
            Assert.That((blow.Hit, blow.Roll), Is.EqualTo((true, 0)));
            Assert.That(blow.Damage, Is.InRange(2, 3), "1d2 and strength 16's +1");
        }
    }
}
