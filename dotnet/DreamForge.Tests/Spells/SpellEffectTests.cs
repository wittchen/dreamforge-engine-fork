// SPDX-License-Identifier: GPL-3.0-only
// The spells' effects that need none of the rules of SpellRules and SpellStrikes (Simulation/Spells/SpellEffects.cs) and
// the fixes of the stage at their places (Stoneskin in CombatFlow and MemberEffects, the counters, the party's light, the
// Detect labels of the draw list), after revenloft-re's template tests/game/spells/t_spl2.c (families conjure., door.,
// turn./turn2., wizeye.; tests/expected/code2/spl2.txt, commit 10017b3) and t_spl3.c (mark.), checked by their readable
// effects in the item world (the templates' checksums run over their stubbed rules and fixtures).
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Combat;
using DreamForge.Tests.Items;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.Spells
{
    public class SpellEffectTests
    {
        static GameState World() => SpellCastTests.World();

        // ---- spell_conjure_hand_item (conjure.*)

        static (int result, int hand0, int hand1) Conjure(GameState g, int item, int member, int bit = -1, int slot = -1)
        {
            int result = SpellEffects.ConjureHandItem(g, item, member, 8, bit, slot, 2, 100);
            var c = g.Party[member];
            return (result, c.Items[PartyInventory.SlotHand0], c.Items[PartyInventory.SlotHand1]);
        }

        static void Hands(GameState g, int member, int hand0, int hand1)
        {
            g.Party[member].Items[PartyInventory.SlotHand0] = hand0;
            g.Party[member].Items[PartyInventory.SlotHand1] = hand1;
        }

        /// <summary>conjure.s0: the item effect on already and the item in a hand: 0, nothing changes, no sound. DF-E436: with the item gone the spell gives a new one.</summary>
        [Test]
        public void AConjuredItemWhoseEffectIsOnDoesNothing()
        {
            var g = World();
            g.Party[2].ItemEffects = 0x45;
            Hands(g, 2, 0x7f, 0xc0);
            Assert.That(Conjure(g, 0x7f, 2, bit: 1, slot: 0), Is.EqualTo((0, 0x7f, 0xc0)));
            Assert.That(SpellCastTests.Events(g), Is.Empty);
            Hands(g, 2, -1, 0xc0);
            Assert.That(Conjure(g, 0x7f, 2, bit: 1, slot: 0), Is.EqualTo((1, 0x7f, 0xc0)));
        }

        /// <summary>conjure.s2, s5: spell items in the hands are never replaced; the both-hands item needs both free.</summary>
        [Test]
        public void SpellItemsInTheHandsStay()
        {
            var g = World();
            Hands(g, 0, 0x81, 0x86);
            Assert.That(Conjure(g, 0x7f, 0, bit: 0x100, slot: 8), Is.EqualTo((0, 0x81, 0x86)), "both hands hold spell items");
            Hands(g, 0, 0x85, -1);
            Assert.That(Conjure(g, 0x80, 0, bit: 0x80, slot: 7), Is.EqualTo((0, 0x85, -1)), "the both-hands item with a spell item in hand 0");
        }

        /// <summary>
        /// conjure.s1, s4: an item goes into the first empty hand, unidentified, with its sound and item effect; into the
        /// second hand it closes the member's open container.
        /// </summary>
        [Test]
        public void AConjuredItemTakesTheFirstEmptyHand()
        {
            var g = World();
            Hands(g, 1, -1, 28);
            g.Party[1].Identified = -1;
            g.Clock.GameClock = 1000;
            Assert.That(Conjure(g, 0x82, 1, bit: 0x100, slot: 8), Is.EqualTo((1, 0x82, 28)));
            Assert.That(PartyInventory.SlotIdentified(g, 1, PartyInventory.SlotHand0), Is.Zero, "not identified");
            Assert.That((g.Party[1].ItemEffects & 0x100, g.Party[1].ItemTimer[8]), Is.EqualTo((0x100, 1200)), "2 x 100 ticks from now");
            Assert.That(SpellCastTests.Played(g), Is.EqualTo(new[] { SpellCastTests.CombatSounds + 8 }));

            Hands(g, 2, 0x7c, -1);
            g.OpenContainers[2] = new OpenContainer { Kind = 1, Type = 2, State = 3, Item = 4 };
            Assert.That(Conjure(g, 0x82, 2), Is.EqualTo((1, 0x7c, 0x82)));
            Assert.That(g.OpenContainers[2].Kind, Is.EqualTo(-1), "the second hand closes the open container");
        }

        /// <summary>
        /// Both hands holding items: the first hand's item goes to the pack and the conjured item takes its place; with the
        /// pack full it is dropped at the party's place (party_give_item_or_drop).
        /// </summary>
        [Test]
        public void AFullHandGivesItsItemToThePackOrTheFloor()
        {
            var g = World();
            Hands(g, 0, 0x10, 0x11);
            Assert.That(Conjure(g, 0x7e, 0), Is.EqualTo((1, 0x7e, 0x11)));
            Assert.That(g.Party[0].Items[0], Is.EqualTo(0x10), "the first free pack slot");

            for (int k = 0; k < PartyInventory.PackSlots; k++) g.Party[1].Items[k] = 0x20;
            Hands(g, 1, 0x12, 0x13);
            int floor = g.Here.FloorItems.Count;
            Assert.That(Conjure(g, 0x7e, 1), Is.EqualTo((1, 0x7e, 0x13)));
            Assert.That(g.Here.FloorItems.Count, Is.EqualTo(floor + 1), "dropped");
            Assert.That(g.Here.FloorItems.Last().Type, Is.EqualTo(0x12));
        }

        /// <summary>The both-hands item: what both hands held goes to the pack, the item takes both hands.</summary>
        [Test]
        public void TheBothHandsItemTakesBothHands()
        {
            var g = World();
            Hands(g, 3, 0x10, 0x11);
            Assert.That(Conjure(g, 0x80, 3, bit: 4, slot: 2), Is.EqualTo((1, 0x80, 0x80)));
            Assert.That(g.Party[3].Items.Take(2), Is.EqualTo(new[] { 0x10, 0x11 }));
        }

        /// <summary>
        /// conjure.s6 (B046 kept): the ammunition spell item goes only into hands holding other ammunition; an empty hand
        /// does not take it and the cast fails (its sound still plays).
        /// </summary>
        [Test]
        public void B046TheAmmunitionItemNeedsAmmunitionInHand()
        {
            var g = World();
            g.ItemTypes = ItemWorld.Types(new ItemWorld.Def(0x5a, ItemClass.Bullet));
            Hands(g, 3, 0x7e, -1);
            Assert.That(Conjure(g, 0xa5, 3), Is.EqualTo((0, 0x7e, -1)), "a spell item and an empty hand");
            Hands(g, 3, 0x5a, 0x5a);
            Assert.That(Conjure(g, 0xa5, 3), Is.EqualTo((1, 0xa5, 0xa5)), "ammunition in both hands");
        }

        // ---- spell_lock_door, spell_knock (door.*)

        /// <summary>A door record at map column 5, row 3 of the test world, seen in view column 0x40 (cell 3 x 12 + 5).</summary>
        static (GameState g, CellRecord door) DoorWorld(byte flags = 0x04)
        {
            CellRecord door = null;
            var g = SpellCastTests.World();
            var lv = NewLevel();
            door = Record(lv, 3, 5, CellObjects.KindDoor, flags);
            g.Here = g.Levels[3] = new LevelState(3, lv);
            g.Rays.Columns = new ViewColumn[256];
            g.Rays.Columns[0x40].Cell = 3 * W + 5;
            return (g, door);
        }

        /// <summary>
        /// door.s1 (B049): Wizard Lock locks the door of the cell seen in the view column; the original took the cell's row as
        /// its index modulo the map's height (here row 5) and missed it.
        /// </summary>
        [Test]
        public void B049WizardLockLocksTheDoorInTheColumn()
        {
            var (g, door) = DoorWorld();
            SpellEffects.LockDoor(g, 0x40, 0x49);
            Assert.That(door.Locked, Is.True);
            Assert.That(SpellCastTests.Played(g), Is.EqualTo(new[] { SpellCastTests.CombatSounds + 0x49 }), "sfxq(373)");
        }

        /// <summary>door.s4 (B048): Knock unlocks the locked door of the cell seen in the view column.</summary>
        [Test]
        public void B048KnockUnlocksTheDoorInTheColumn()
        {
            var (g, door) = DoorWorld(0x04 | 0x40);
            Run(SpellEffects.Knock(g, 0x40, 0x32));
            Assert.That(door.Locked, Is.False);
        }

        // ---- spell_turn_undead (turn.*, turn2.*)

        const int Near = 9 * W + 2;                 // the cell next to the party (column 2, row 9), in view

        /// <summary>The spell world with undead types of the given hit dice (type k: dice[k]) and, per type, that many figures next to the party.</summary>
        static GameState UndeadWorld(int[] hitDice, int[] figures)
        {
            var g = World();
            g.MonsterTypes = hitDice.Select(hd => new MonsterType { Radius = 0x2000, HitDice = hd, KindFlags = MonsterType.Undead, Hostile = true }).ToArray();
            SetWord(g.Here.Data, 9, 2, 0x40);
            g.Here.Monsters.Clear();
            for (int type = 0; type < figures.Length; type++)
                for (int k = 0; k < figures[type]; k++)
                    g.Here.Monsters.Add(new PlacedObject { Row = Fx(9, 0x8000), Col = Fx(2, 0x8000), Cell = Near, Type = type, Hp = 10 });
            return g;
        }

        static GameState Cleric(GameState g, int member, int level)
        {
            g.Party[member] = ItemWorld.Member(ItemRules.ClassFighter, ItemRules.ClassCleric);
            g.Party[member].Levels[1] = level;
            return g;
        }

        /// <summary>
        /// B052 (a): the cleric's own level counts. Cleric level 9 against 4 hit dice is entry 17 (destroyed); the original's
        /// swapped arguments took member 3's level in class 0, a fighter's 5: entry 13, at most turned.
        /// </summary>
        [Test]
        public void B052aTheClericTurnsWithTheirOwnLevel()
        {
            var g = Cleric(UndeadWorld(new[] { 4 }, new[] { 1 }), 0, 9);
            Run(SpellEffects.TurnUndead(g, 0, false));
            Assert.That(g.Here.Monsters[0].Absent, Is.True, "destroyed");
        }

        /// <summary>
        /// B052 (b), DF-E37 (Thomas, 18.12.2026: roll the 2d4 once per hit dice and cast): 25 figures of 2 hit dice (entry 19:
        /// destroyed, 2d4 more) use up the 2d6 and then one 2d4, so at most 12 + 8 = 20 fall and some stay; the figures after
        /// them of 6 hit dice (entry 15: turned at any roll) and of 0 hit dice get nothing. The original rolled the 2d4 anew
        /// at each destruction (all 25 fell) and took the 2d6 below 0, after which every figure passed; a 0 read the counter
        /// before the five.
        /// </summary>
        [Test]
        public void B052bTheCountersBeyondTheBudgetLetNoOtherFigureThrough()
        {
            var g = Cleric(UndeadWorld(new[] { 2, 6, 0 }, new[] { 25, 3, 1 }), 1, 9);
            Run(SpellEffects.TurnUndead(g, 1, false));
            var m = g.Here.Monsters;
            int destroyed = m.Take(25).Count(f => f.Absent);
            Assert.That(destroyed, Is.InRange(4, 20), "2d6 and one 2d4 of figures of 2 hit dice destroyed, not all 25");
            Assert.That(m.Skip(25).Select(f => f.Flags & PlacedObject.FleesBit), Is.All.Zero, "the others not turned");
        }

        /// <summary>
        /// DF-E36 (Thomas, 18.12.2026: fixed): an undead figure in view that is absent (dead, not back) is passed over: it
        /// stays as it was and the party gains no experience; the original destroyed it again, with its experience.
        /// </summary>
        [Test]
        public void DfE36AnAbsentFigureIsNotTurnedAgain()
        {
            var g = Cleric(UndeadWorld(new[] { 1 }, new[] { 1 }), 0, 9);
            g.MonsterTypes[0].Xp = 100;
            var m = g.Here.Monsters[0];
            m.Absent = true;
            uint xp = g.Party[0].Experience[0];
            Run(SpellEffects.TurnUndead(g, 0, false));
            Assert.That((m.Hp, g.Party[0].Experience[0]), Is.EqualTo((10, xp)), "DF-E36: not destroyed again, no experience");
        }

        /// <summary>
        /// B052 (c): the table's index is bounded: 20 hit dice against level 1 reads entry 0 (never turned), 1 hit die against
        /// level 18 (index 29) the last entry (destroyed). The original read before and behind the table.
        /// </summary>
        [Test]
        public void B052cTheTableIndexIsBounded()
        {
            var g = Cleric(UndeadWorld(new[] { 20 }, new[] { 1 }), 0, 1);
            Run(SpellEffects.TurnUndead(g, 0, false));
            Assert.That((g.Here.Monsters[0].Absent, g.Here.Monsters[0].Flags & PlacedObject.FleesBit), Is.EqualTo((false, 0)));
            g = Cleric(UndeadWorld(new[] { 1 }, new[] { 1 }), 0, 18);
            Run(SpellEffects.TurnUndead(g, 0, false));
            Assert.That(g.Here.Monsters[0].Absent, Is.True);
        }

        /// <summary>turn.s4: a caster with Invisibility to Undead turns nothing and rolls nothing.</summary>
        [Test]
        public void TurnUndeadDoesNothingForACasterInvisibleToUndead()
        {
            var g = Cleric(UndeadWorld(new[] { 4 }, new[] { 1 }), 0, 9);
            g.Party[0].Effects = CombatRules.EffectInvisibleToUndead;
            g.Random.Seed(5);
            Run(SpellEffects.TurnUndead(g, 0, false));
            Assert.That((g.Here.Monsters[0].Absent, g.Random.Next()), Is.EqualTo((false, new Core.OriginalRandom(5).Next())));
        }

        // ---- spell_wizard_eye (wizeye.*)

        /// <summary>
        /// wizeye.s1: the party's place moves ahead in steps of 0x5000 with a frame each while it could stand there (a wall
        /// at row 11 stops the fourth step), then it is put back and the world drawn once more.
        /// </summary>
        [Test]
        public void WizardEyeLooksAheadUntilAWallAndComesBack()
        {
            var g = World();
            g.Story = null;
            g.Facing = 0;
            for (int col = 0; col < W; col++) SetWord(g.Here.Data, 11, col, 0x01);
            g.FrameTicks = 2;
            var rows = new List<int>();
            var runner = new SequenceRunner(SpellEffects.WizardEye(g, 0x48), g);
            Request last = null;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(1, null))
            {
                if (!ReferenceEquals(r, last)) rows.Add(g.PartyY);
                last = r;
            }
            PartyMotion.StepVector(g, SpellEffects.WizardEyeStep, 0, out _, out int step);
            int y = Fx(9, 0x8000);
            Assert.That(step, Is.InRange(0x4f00, 0x5000), "a step ahead");
            Assert.That(rows, Is.EqualTo(new[] { y + step, y + 2 * step, y + 3 * step, y }), "three steps stand, the fourth meets the wall's cells, then back");
            Assert.That((g.PartyX, g.PartyY), Is.EqualTo((Fx(1, 0x8000), Fx(9, 0x8000))), "put back");
        }

        // ---- spell_mark_undead (spl3 mark.*)

        [Test]
        public void MarkUndeadMarksThePresentUndead()
        {
            var g = UndeadWorld(new[] { 3, 3 }, new[] { 2, 1 });
            g.MonsterTypes[1].KindFlags = 0;
            g.Here.Monsters[1].Absent = true;
            SpellEffects.MarkUndead(g);
            Assert.That(g.Here.Monsters.Select(m => m.Flags & SpellEffects.MarkedBit), Is.EqualTo(new[] { SpellEffects.MarkedBit, 0, 0 }));
        }

        // ---- the fixes at their places

        /// <summary>
        /// DF-E22: a figure's blow on Stoneskin takes one off the counter and misses; the effect ends with the last blow. The
        /// original ended it with the first.
        /// </summary>
        [Test]
        public void DfE22StoneskinTakesAsManyBlowsAsTheCounterSays()
        {
            var g = CombatFlowTests.NewWorld();
            CombatFlowTests.AddFigure(g, CombatFlowTests.Blows);
            var c = g.Party[0];
            c.Effects |= CombatRules.EffectStoneskin;
            c.StoneskinCount = 3;
            g.Clock.Ticks = 5;
            Run(CombatFlow.MonsterAttack(g, 4));
            Assert.That((c.Effects & CombatRules.EffectStoneskin, c.StoneskinCount, c.HitPoints), Is.EqualTo((CombatRules.EffectStoneskin, 2, 10)), "the first blow taken");
            MemberEffects.StoneskinBlow(g, 0);
            Assert.That((c.Effects & CombatRules.EffectStoneskin, c.StoneskinCount), Is.EqualTo((CombatRules.EffectStoneskin, 1)));
            MemberEffects.StoneskinBlow(g, 0);
            Assert.That((c.Effects & CombatRules.EffectStoneskin, c.StoneskinCount), Is.EqualTo((0, 0)), "the last one ends it");
        }

        /// <summary>DF-E22 (Thomas, 18.12.2026: set to 0): Stoneskin ended by Dispel Magic with 3 blows left leaves no rest; the original took one off (2 stayed for the next cast).</summary>
        [Test]
        public void DfE22EveryEndOfStoneskinClearsTheCounter()
        {
            var g = CombatFlowTests.NewWorld();
            var c = g.Party[0];
            c.Effects |= CombatRules.EffectStoneskin;
            c.StoneskinCount = 3;
            MemberEffects.DispelMagic(g, 0);
            Assert.That((c.Effects & CombatRules.EffectStoneskin, c.StoneskinCount), Is.EqualTo((0, 0)), "DF-E22");
        }

        /// <summary>DF-E55: the wand's detection twice by one member counts the member once; the end takes it back.</summary>
        [Test]
        public void DfE55TheWandsDetectionCountsAMemberOnce()
        {
            var g = World();
            ItemRules.DetectEnemies(g, 0);
            ItemRules.DetectEnemies(g, 0);
            Assert.That(g.DetectEnemies, Is.EqualTo(1));
            MemberEffects.EffectExpire(g, 0, MemberEffects.EffectDetectEnemies);
            Assert.That(g.DetectEnemies, Is.Zero);
        }

        /// <summary>light_party_boost: a living member's light (0x2 or 0x400) brings 8, a dead member's none.</summary>
        [Test]
        public void TheLivingMembersLightLightsTheView()
        {
            var g = World();
            g.Party[2].Effects = 0x400;
            Assert.That(SkyClock.PartyLight(g), Is.EqualTo(8));
            g.Party[2].Status = CombatRules.StatusDead;
            Assert.That(SkyClock.PartyLight(g), Is.Zero);
        }

        /// <summary>
        /// The Detect labels (view_draw_sprites): with Detect Undead over the types below the game's bound without the
        /// no-label bit, with Detect Enemies over all of them; the row from the distance (view_label_row).
        /// </summary>
        [Test]
        public void TheDetectLabelsStandOverTheDetectedFigures()
        {
            var g = World();
            g.MonsterTypes = Enumerable.Range(0, 0x23).Select(k => new MonsterType { Radius = 0x2000, Hostile = true, Immunity = k == 1 ? DrawList.NoLabel : 0 }).ToArray();
            g.Here.Monsters.Clear();
            foreach (int type in new[] { 0, 1, 0x22 }) g.Here.Monsters.Add(Figure(Fx(9, 0), Fx(3, 0), type));
            AllInSight(g);
            bool[] Labels() => Enumerable.Range(0, g.DrawList.Count).OrderBy(j => g.DrawList[j].Index).Select(j => DrawList.Labelled(g, g.DrawList[j])).ToArray();
            Assert.That(Labels(), Is.EqualTo(new[] { false, false, false }), "no detection");
            g.DetectUndead = 1;
            Assert.That(Labels(), Is.EqualTo(new[] { true, false, false }), "Detect Undead");
            g.DetectEnemies = 1;
            Assert.That(Labels(), Is.EqualTo(new[] { true, true, false }), "Detect Enemies");
            Assert.That((DrawList.LabelRow(0x200), DrawList.LabelRow(0x41)), Is.EqualTo((0x84 + 0x20, 0x84 + 4)), "d / 2, then 0x84 - d / 2 + d / 8 + d / 2");
        }
    }
}
