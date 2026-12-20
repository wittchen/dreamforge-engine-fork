// SPDX-License-Identifier: GPL-3.0-only
// The missiles (Simulation/World/Missiles.cs) after revenloft-re src/game/combat/missile.c, src/game/ui/spellpanel.c
// missile_step and the missiles' part of world_step (src/game/monster/monster.c:457-486), in MonsterTests' free world
// with Strahd's tables: the launch with its count and sound, the flight out of the party and into a wall, the timed
// missile's life, and the caster's multiplier against a figure (B043, B221, DF-E10, B450). No game data.
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.World
{
    public class MissileTests
    {
        static GameState World()
        {
            var g = MonsterTests.World(16, 16);
            g.PartyY = Fx(2, 0x8000);
            g.PartyX = Fx(2, 0x8000);
            return g;
        }

        static int[] Sounds(GameState g)
        {
            var list = new System.Collections.Generic.List<int>();
            SoundQueue.Flush(g);     // as the main loop's frame does
            while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.PlaySample) list.Add(e.Sound.Sample);
            return list.ToArray();
        }

        [Test]
        public void ALaunchTakesTheNextRecordAndKeepsTheCountEqual()
        {
            var g = World();
            Run(Missiles.Launch(g, 2, 90, -1, Fx(10, 0x8000), Fx(10, 0x8000)));
            g.Random.Seed(5);
            Run(Missiles.Launch(g, 8, 0, -1, Fx(12, 0x8000), Fx(12, 0x8000)));
            Assert.That((g.Missiles.Count, g.MissileCount), Is.EqualTo((2, 2)));
            var m = g.Missiles[0];
            Assert.That((m.Type, m.Direction, m.Face, m.Owner, m.Cell), Is.EqualTo((2, 90, 6, 7, 10 * 16 + 10)), "face 8 - (90 + 22) / 45");
            int life = (int)((uint)new OriginalRandom(5).Next() * 10u >> 15) + 0x14;
            Assert.That(g.Missiles[1].Count, Is.EqualTo(life), "the timed missile's life");
            Missiles.Remove(g, 0);
            Assert.That((g.Missiles.Count, g.MissileCount, g.Missiles[0].Type), Is.EqualTo((1, 1, 8)));
            Assert.Throws<System.InvalidOperationException>(() => Missiles.Remove(g, 1));
        }

        [Test]
        public void AMissileLaunchedAtThePartyFliesOutOfItAndTheCasterLosesInvisibility()
        {
            var g = World();
            var c = g.Party[1];
            c.Effects = CombatRules.EffectInvisible | CombatRules.EffectInvisibleToUndead;
            c.EffectTimer[5] = c.EffectTimer[9] = 9;
            Run(Missiles.Launch(g, 2, 0, 1, g.PartyY, g.PartyX));
            var m = g.Missiles[0];
            Assert.That(PartyMotion.PointNearParty(g, m.Row, m.Col), Is.False, "stepped out of the party");
            Assert.That((m.Row > g.PartyY, m.Col, m.State), Is.EqualTo((true, g.PartyX, 0)), "heading 0 is south");
            Assert.That((c.Effects, c.EffectTimer[5], c.EffectTimer[9]), Is.EqualTo((0, 0, 0)));
        }

        [TestCase(5, true)]
        [TestCase(9, true)]
        [TestCase(10, false)]
        public void B450ATrapsMissileOutOfViewIsHeardWithinTenCells(int cells, bool heard)
        {
            var g = World();
            Run(Missiles.Launch(g, 2, 0, Missiles.CasterTrap, Fx(2 + cells, 0x8000), Fx(2, 0x8000)));
            Assert.That(Sounds(g), Is.EqualTo(heard ? new[] { 2000 + 43 } : new int[0]));
        }

        /// <summary>The world step flies the missiles (monster.c:457-466, missile_step): a flying missile far from the party moves 0.75 cell along its heading.</summary>
        [Test]
        public void TheWorldStepFliesTheMissiles()
        {
            var g = World();
            Run(Missiles.Launch(g, 2, 0, Missiles.CasterTrap, Fx(8, 0x8000), Fx(8, 0x8000)));
            PartyMotion.StepVector(g, Missiles.StepDistance, 0, out int colStep, out int rowStep);
            Run(WorldStep.Step(g));
            var m = g.Missiles[0];
            Assert.That((m.Row, m.Col), Is.EqualTo((Fx(8, 0x8000) + rowStep, Fx(8, 0x8000) + colStep)));
        }

        [Test]
        public void AFlyingMissileEndsInAWallWithItsImpactSoundAndLeavesTheList()
        {
            var g = World();
            g.Here.Data.SetWordAt(9 * 16 + 2, 1);
            Run(Missiles.Launch(g, 0, 0, -1, Fx(5, 0x8000), Fx(2, 0x8000)));
            Sounds(g);
            int steps = 0;
            while (g.Missiles.Count != 0 && ++steps < 10) Run(Missiles.WorldStep(g));
            Assert.That((g.Missiles.Count, g.MissileCount, steps), Is.EqualTo((0, 0, 5)), "0.75 cell a step (cut to 0xAFFF) from row 5.5 until its square reaches the wall at row 9");
            Assert.That(Sounds(g), Is.EqualTo(new[] { 2000 + 0x1C }));
        }

        [Test]
        public void TheTimedMissileStandsForItsLifeAndLeaves()
        {
            var g = World();
            Run(Missiles.Launch(g, 8, 0, -1, Fx(12, 0x8000), Fx(12, 0x8000)));
            g.Missiles[0].Count = 1;
            Run(Missiles.WorldStep(g));
            Assert.That((g.Missiles.Count, g.Missiles[0].Count, g.Missiles[0].Row), Is.EqualTo((1, 0, Fx(12, 0x8000))), "it does not fly");
            g.WorldActive = 0;
            Run(Missiles.WorldStep(g));
            Assert.That(g.Missiles.Count, Is.EqualTo(1), "the world stands");
            g.WorldActive = 1;
            Run(Missiles.WorldStep(g));
            Assert.That((g.Missiles.Count, g.MissileCount), Is.EqualTo((0, 0)));
        }

        // A figure of type 1 with 200 hit points hit by a type 0 missile (1d6 times the caster's multiplier) of caster
        // `caster`; returns the damage and the 1d6 rolled from the same seed.
        static (int damage, int roll) Hit(int caster, System.Action<GameState> setup = null)
        {
            var g = World();
            setup?.Invoke(g);
            var fig = new PlacedObject { Row = Fx(8, 0x8000), Col = Fx(8, 0x8000), Type = 1, Hp = 200 };
            g.Here.Monsters.Add(fig);
            var missile = new PlacedObject { Row = fig.Row, Col = fig.Col, Type = 0 };
            missile.Owner = caster;
            g.Random.Seed(77);
            var none = new Out<int>();
            Run(Missiles.HitMonsters(g, missile, true, none));
            Assert.That(none.Value, Is.EqualTo(0), "the figure's square held it");
            return (200 - fig.Hp, Dice.Roll(new OriginalRandom(77), 1, 6, 0, 0));
        }

        [Test]
        public void B043B221AMemberWithoutAMageClassHitsWithTheDiceOnce()
        {
            var (damage, roll) = Hit(0);
            Assert.That(damage, Is.EqualTo(roll));
        }

        [Test]
        public void AMagesMissileHitsWithTheDiceTimesTheMageLevel()
        {
            var (damage, roll) = Hit(2, g => { g.Party[2].ClassIds[1] = ItemRules.ClassMage; g.Party[2].Levels[1] = 4; });
            Assert.That(damage, Is.EqualTo(4 * roll));
        }

        [Test]
        public void DFE10NobodysMissileHitsAFigureWithTheNobodyMultiplier()
        {
            var (damage, roll) = Hit(-1);
            Assert.That(damage, Is.EqualTo(5 * roll));
        }

        [Test]
        public void ATrapsMissileHitsWithTheTrapMultiplier()
        {
            var (damage, roll) = Hit(Missiles.CasterTrap);
            Assert.That(damage, Is.EqualTo(3 * roll));
        }

        // A party of four with 200 hit points each, on the missile's spot.
        static GameState PartyWorld()
        {
            var g = World();
            for (int i = 0; i < GameState.PartySize; i++) { g.Party[i].HitPoints = 200; g.Party[i].Levels[0] = 1; }
            return g;
        }

        [Test]
        public void AShockAtThePartyHitsEachMemberTheWardedOneWithASmallerDieAndABetterSave()
        {
            // spl2.txt mhitparty.s2 (missile.c:205-238): type 1 of a mage; per member the dice times the mage level, the
            // warded member a second roll two sides smaller (times the level) and +2 on the save, a saved throw halves.
            const int Shock = 1, Level = 2;
            void Setup(GameState w)
            {
                w.Party[0].ClassIds[1] = ItemRules.ClassMage;
                w.Party[0].Levels[1] = Level;
                w.Party[0].Items[PartyInventory.SlotHand0] = StrahdCombat.ShockWardItem;
            }
            var g = PartyWorld();
            Setup(g);
            var missile = new PlacedObject { Row = g.PartyY, Col = g.PartyX, Type = Shock };
            missile.Owner = 0;
            g.Random.Seed(91);
            Run(Missiles.HitParty(g, missile, true));

            var e = PartyWorld();
            Setup(e);
            e.Random.Seed(91);
            var die = e.Combat.MissileDice[Shock];
            Assert.That(die.Multiply, Is.True, "the template's member 1: 1 rolled, times 8, halved = 4");
            var expected = new int[GameState.PartySize];
            for (int m = 0; m < GameState.PartySize; m++)
            {
                int damage = Level * Dice.Roll(e.Random, die.Count, die.Sides, die.Add, 0);
                int bonus = 0;
                if (m == 0) { damage = Level * Dice.Roll(e.Random, die.Count, die.Sides - 2, die.Add, 0); bonus = 2; }
                if (CombatRules.SavingThrowSpell(e, m, bonus)) damage /= 2;
                expected[m] = 200 - damage;
            }
            Assert.That(System.Array.ConvertAll(g.Party, c => c.HitPoints), Is.EqualTo(expected));
        }

        [Test]
        public void AHarmlessThrownItemEndsItsFlightAtThePartyWithoutHarm()
        {
            // spl2.txt mhitparty.s3, .s6 (missile.c:206-209): the flight ends before the hit radius is asked, nobody is hurt.
            var g = PartyWorld();
            var item = new PlacedObject { Row = g.PartyY, Col = g.PartyX, Type = g.Combat.HarmlessMissileItems[0], Flying = true };
            Run(Missiles.HitParty(g, item, false));
            Assert.That(item.Flying, Is.False);
            Assert.That(System.Array.ConvertAll(g.Party, c => c.HitPoints), Has.All.EqualTo(200));
        }
    }
}
