// SPDX-License-Identifier: GPL-3.0-only
// The cures (Simulation/Spells/SpellCures.ApplyCure) after the cases of revenloft-re's template tests/game/spells/t_spl2.c,
// family cure. (tests/expected/code2/spl2.txt, commit 10017b3), checked by their readable effects (the template's
// checksum runs over its own party fixture and dice stubs): each spell number, the potion, raising the dead with its
// refusals, the maximum cures with the kept B044 (c), Heal's status mask. Then the scribing in the inventory (DF-E26).
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using NUnit.Framework;

namespace DreamForge.Tests.Spells
{
    public class SpellCureTests
    {
        static GameState State()
        {
            var g = ItemWorld.New(ItemWorld.Types());
            g.Spells = StrahdSpells.Tables;
            foreach (var c in g.Party) c.Name = "HERO";
            return g;
        }

        static SpellTables T => StrahdSpells.Tables;

        /// <summary>cure.s0, s12: the potion's 1d4 + 8, poison and disease cleared, never past the maximum.</summary>
        [Test]
        public void Potion()
        {
            var g = State();
            var c = g.Party[0];
            c.MaxHitPoints = 100;
            c.HitPoints = 50;
            c.Status = CombatRules.StatusPoisoned | CombatRules.StatusDiseased | 0x40;
            g.Random.Seed(7);
            Assert.That(SpellCures.ApplyCure(g, SpellCures.Potion, 0, 1), Is.EqualTo(1));
            Assert.That((c.HitPoints >= 59 && c.HitPoints <= 62, c.Status), Is.EqualTo((true, 0x40)), "1d4 + 8, ailments cleared");
            c.HitPoints = 99;
            SpellCures.ApplyCure(g, SpellCures.Potion, 0, 1);
            Assert.That(c.HitPoints, Is.EqualTo(100), "capped");
        }

        /// <summary>cure.s1, s13 and the refusals: a living member is still alive, a gone one is passed over, an elf cannot be raised, a raised one has 1 hit point and one point of constitution less.</summary>
        [Test]
        public void RaiseDead()
        {
            var g = State();
            var c = g.Party[1];
            Assert.That((SpellCures.ApplyCure(g, T.RaiseDead, 1, 0), g.MessageText), Is.EqualTo((0, "HERO is still alive.")), "alive");
            c.Status = CombatRules.StatusDead | ItemRules.StatusGone | 0x40;
            g.MessageText = "";
            Assert.That((SpellCures.ApplyCure(g, T.RaiseDead, 1, 0), c.Status, g.MessageText), Is.EqualTo((1, 0xc040, "")), "cure.s1: gone, nothing");
            c.Status = CombatRules.StatusDead | 0x40;
            c.BaseAbility[2] = 12;
            c.Ability[2] = 12;
            Assert.That((SpellCures.ApplyCure(g, T.RaiseDead, 1, 0), c.Status, c.HitPoints, c.Ability[2], g.MessageText),
                        Is.EqualTo((1, 0x40, 1, 11, "HERO is resurrected.")), "cure.s13");
            c.Status = CombatRules.StatusDead;
            c.Race = PartyMotion.RaceElf;
            Assert.That((SpellCures.ApplyCure(g, T.RaiseDead, 1, 0), g.MessageText), Is.EqualTo((0, "you cannot resurrect an elf.")), "an elf");
            c.Race = 0;
            c.Levels[2] = 0;
            Assert.That((SpellCures.ApplyCure(g, T.RaiseDead, 1, 0), g.MessageText), Is.EqualTo((0, "HERO cannot be resurrected.")), "B044 (a): a level slot 0");
            c.Levels[2] = -1;
            c.Ability[2] = 0;
            Assert.That(SpellCures.ApplyCure(g, T.RaiseDead, 1, 0), Is.EqualTo(0), "constitution 0");
            c.Ability[2] = 5;
            c.BaseAbility[2] = 18;
            Assert.That((SpellCures.ApplyCure(g, T.RaiseDead, 1, 0), c.Ability[2]), Is.EqualTo((1, 4)),
                        "B044 (b) kept: the current constitution far below the rolled one still passes the test");
        }

        /// <summary>cure.s2 to s4, s14 to s16: the cures of wounds with the caster's maximum bit (used up): 8, 16 (B044 (c) kept, the dice reach 17), 27.</summary>
        [TestCase(0x51, 8, 1, 8)]
        [TestCase(0x6e, 16, 3, 17)]
        [TestCase(0x78, 27, 6, 27)]
        public void MaximumCures(int spell, int max, int low, int high)
        {
            var g = State();
            var c = g.Party[0];
            c.MaxHitPoints = 100;
            c.HitPoints = 10;
            g.Party[2].Effects = SpellCures.MaxCureEffect | 1;
            SpellCures.ApplyCure(g, spell, 0, 2);
            Assert.That((c.HitPoints, g.Party[2].Effects), Is.EqualTo((10 + max, 1)), "the maximum, the bit used up");
            SpellCures.ApplyCure(g, spell, 0, 2);
            Assert.That(c.HitPoints, Is.InRange(10 + max + low, 10 + max + high), "rolled without the bit");
        }

        /// <summary>cure.s5, s17 (Heal keeps 0x1c0 only, full hit points), s6 to s8 (each ailment cure clears its own), s9 (lay on hands: twice the caster's paladin level), s10, s11 (no cure).</summary>
        [Test]
        public void TheOtherCures()
        {
            var g = State();
            var c = g.Party[3];
            c.MaxHitPoints = 30;
            c.HitPoints = 5;
            c.Status = 0x1dc0;
            SpellCures.ApplyCure(g, T.Heal, 3, 0);
            Assert.That((c.Status, c.HitPoints), Is.EqualTo((0x1c0, 30)), "cure.s5: status & 0x1c0, full");
            c.Status = 0x9c40;
            SpellCures.ApplyCure(g, T.CureDisease, 3, 0);
            Assert.That(c.Status, Is.EqualTo(0x9840), "cure.s7");
            SpellCures.ApplyCure(g, T.NeutralizePoison, 3, 0);
            SpellCures.ApplyCure(g, T.RemoveParalysis, 3, 0);
            Assert.That(c.Status, Is.EqualTo(0x8040), "neutralize poison, remove paralysis");
            c.HitPoints = 5;
            g.Party[1].ClassIds[0] = ItemRules.ClassPaladin;
            g.Party[1].Levels[0] = 7;
            SpellCures.ApplyCure(g, T.LayOnHands, 3, 1);
            Assert.That(c.HitPoints, Is.EqualTo(19), "cure.s9: 2 x 7");
            int hp = c.HitPoints, status = c.Status;
            Assert.That((SpellCures.ApplyCure(g, 0x7f, 3, 1), SpellCures.ApplyCure(g, 0, 3, 1), c.HitPoints, c.Status), Is.EqualTo((1, 1, hp, status)), "cure.s10, s11: no cure");
        }

        // ---- scribing in the inventory (inventory_swap_hand_slot, member_scribe_scroll)

        const int Book = 0xa6, FirstScroll = 0xa7;

        static GameState ScribeWorld(int cls)
        {
            var g = InventoryScreenTests.ClickWorld();
            g.Spells = StrahdSpells.Tables;
            g.ItemTypes = ItemWorld.Types(new ItemWorld.Def(Book, 0), new ItemWorld.Def(FirstScroll, 0));
            g.Party[1] = ItemWorld.Member(cls);
            g.Party[1].Items[0] = Book;
            InventoryScreenTests.Open(g);
            g.SetHeldItem(FirstScroll, 1);
            InventoryScreenTests.Click(g, 297, 0x50 + 5, InventoryScreen.ClickLeft);      // member 1's pack slot 0, the book
            return g;
        }

        /// <summary>A mage reads the first mage scroll on the book: the spell is learned (0 memorised, 0 left), the scroll leaves the cursor, the bar says so, quest flag 0xba is set.</summary>
        [Test]
        public void AMageScribesTheScroll()
        {
            var g = ScribeWorld(ItemRules.ClassMage);
            Assert.That((g.Party[1].MageSpells[0], g.HeldItem, g.Party[1].Items[0]), Is.EqualTo(((byte)0, -1, Book)), "learned, the scroll gone, the book stays");
            Assert.That((g.DescMessage, g.DescMessageText.EndsWith(" SPELL SCRIBED."), g.TestQuestFlag(0xba)), Is.EqualTo((1, true, 1)), "the bar's message, the quest flag");
        }

        /// <summary>DF-E26 (fixed): a fighter with the book keeps the scroll and learns nothing; the bar says the spell is not understood, the quest flag is set as in the original.</summary>
        [Test]
        public void DfE26OnlyAMageScribes()
        {
            var g = ScribeWorld(ItemRules.ClassFighter);
            Assert.That((g.Party[1].MageSpells[0], g.HeldItem), Is.EqualTo(((byte)0xff, FirstScroll)), "DF-E26: nothing learned, the scroll on the cursor");
            Assert.That((g.DescMessageText, g.TestQuestFlag(0xba)), Is.EqualTo(("you do not understand this spell to scribe it.", 1)));
        }
    }
}
