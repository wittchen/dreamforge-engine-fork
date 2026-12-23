// SPDX-License-Identifier: GPL-3.0-only
// Companions joining and leaving (Companions, the rule part of party_npc_join; revenloft-re src/game/script/dialogue.c)
// against revenloft-re tests/expected/code2/dlg2.txt: "step op5 join, slot 1 free", "npc_join.1" (a dead companion is replaced; its pack item finds no free slot in the template, whose
// record is zeroed in the template, and is dropped at the party). The joins of the quick start's own templates in
// StrahdConversationTests.
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Items
{
    public class CompanionTests
    {
        static Character Member(string name, int status, int cls = 0, int level = 1, int item = -1)
        {
            var c = new Character { Name = name, Status = status, ClassIds = new[] { cls, -1, -1 }, Levels = new[] { level, 0, 0 }, MaxHitPoints = 20, HitPoints = 20 };
            for (int k = 0; k < Character.ItemSlots; k++) c.Items[k] = -1;
            c.Items[0] = item;
            return c;
        }

        // The world of TestWorld with Strahd's combat and item tables, members M0..M3, ten templates T0..T9 and the script.
        static GameState World(int[] status, string words)
        {
            var g = TestWorld.New();
            g.Combat = StrahdCombat.Tables;
            g.SetItemTables(StrahdItems.Tables);
            for (int j = 0; j < 4; j++) g.Party[j] = Member("M" + j, status[j], item: 10 + j);
            g.NpcTemplates = Enumerable.Range(0, 10).Select(k => Member("T" + k, 0)).ToArray();
            g.Dialogue.Script = words.Split(' ').Select(ushort.Parse).ToArray();
            g.Dialogue.Pc = 1;     // the opcode read
            return g;
        }

        [Test]
        public void ACompanionTakesTheFirstEmptySlot()
        {
            // dlg2 "step op5 join, slot 1 free": template 2 a paladin of level 4 -> slot 1, status 0x80, caster 4, pc 2
            var g = World(new[] { 0, 0x8000, 0, 0x8000 }, "5 2");
            g.NpcTemplates[2] = Member("TEMPLATE2", 0, cls: 1, level: 4);
            g.NpcTemplates[2].Thac0 = 99;
            g.NpcTemplates[2].Effects = 0x20;
            g.NpcTemplates[2].Identified = 0x7;
            g.NpcTemplates[2].HandCooldown[0] = 500;
            g.OpenContainers[1] = new OpenContainer { Kind = 1 };
            Assert.That(Companions.JoinFreeSlot(g), Is.True);
            var m = g.Party[1];
            Assert.That((m.Name, m.Status, m.Caster, g.Dialogue.Pc), Is.EqualTo(("TEMPLATE2", 0x80, 4, 2)));
            Assert.That(m.Thac0, Is.Not.EqualTo(99).And.EqualTo(Advancement.Thac0(g, 1)), "THAC0 computed again");
            Assert.That((m.Effects, m.Identified, m.HandCooldown[0]), Is.EqualTo((0, 0, 0)), "the run-time part cleared");
            Assert.That(g.OpenContainers[1].Kind, Is.EqualTo(-1), "DF-E724: the window of the one who had the slot before");
            Assert.That(g.NpcTemplates[2].Effects, Is.EqualTo(0x20), "the template itself stays");
            Assert.That(g.Party[3].Status, Is.EqualTo(0x8000), "only the first empty slot");
        }

        /// <summary>
        /// party_load_npc_template clears the whole run-time part from +0x10b to the record's end, the bytes no field names
        /// (+0x11b, +0x1f6 on) included: a companion saved after joining carries nothing of its template's run there.
        /// </summary>
        [Test]
        public void AJoiningCompanionsRecordIsClearedFromItsHandTimesOn()
        {
            var layout = StrahdsPossession.Profile.Saves;
            var g = World(new[] { 0, 0x8000, 0, 0x8000 }, "5 2");
            g.SaveLayout = layout;
            g.NpcTemplates[2].Record = Enumerable.Repeat((byte)0x5A, layout.RecordSize).ToArray();
            Assert.That(Companions.JoinFreeSlot(g), Is.True);
            var b = g.Party[1].Encode(layout);
            Assert.That(b.Skip(0x11B).Take(8), Is.All.EqualTo(0), "unk_11b");
            Assert.That(b.Skip(0x1F6), Is.All.EqualTo(0), "unk_1f6 to the end");
            Assert.That(b[0x18], Is.EqualTo(0x5A), "the age before the run-time part stays");
            Assert.That(g.NpcTemplates[2].Record[0x11B], Is.EqualTo(0x5A), "the template itself stays");
        }

        [Test]
        public void AFullPartyReadsNoTemplate()
        {
            var g = World(new[] { 0, 0x80, 0x4000, 0 }, "5 2");
            Assert.That(Companions.JoinFreeSlot(g), Is.False);
            Assert.That(g.Dialogue.Pc, Is.EqualTo(1));
        }

        [Test]
        public void AMageGetsTheMageItemInItsFirstSlot()
        {
            var g = World(new[] { 0, 0, 0x8000, 0 }, "5 7");
            g.NpcTemplates[7] = Member("RYSZARD", 0, cls: 4, level: 6, item: 0x20);
            Companions.JoinFreeSlot(g);
            Assert.That((g.Party[2].Items[0], g.Party[2].Caster), Is.EqualTo((StrahdParty.KeptOnDrop, 2)));
        }

        [Test]
        public void TheReplacedMembersItemsGoToTheNewcomerOrTheFloor()
        {
            // dlg2 "npc_join.1": member 1 (a dead companion, 0x4080, item 11 in pack slot 0) gives way to template 3; the
            // template's record is zeroed (item 0 in every slot), so item 11 finds no free pack slot and is dropped.
            var g = World(new[] { 0, 0x4080, 0, 0 }, "0 3");
            g.NpcTemplates[3] = Member("TPL3", 0, cls: 3, level: 5);
            for (int k = 0; k < Character.ItemSlots; k++) g.NpcTemplates[3].Items[k] = 0;
            Companions.TakeHandOver(g, 1);
            TestWorld.Run(Companions.Replace(g, 1));
            Assert.That(g.Party.Select(m => m.Name), Is.EqualTo(new[] { "M0", "TPL3", "M2", "M3" }));
            Assert.That((g.Party[1].Status, g.Party[1].Items[0]), Is.EqualTo((0x80, 0)));
            Assert.That(g.Here.FloorItems.Select(f => f.Type), Is.EqualTo(new[] { 11 }));
        }

        [Test]
        public void PackItemsFillFreeSlotsWithTheirMarksAndEquipmentIsDropped()
        {
            var g = World(new[] { 0, 0x80, 0, 0 }, "0 4");
            var leaving = g.Party[1];
            leaving.Items[0] = 21;
            leaving.Items[1] = StrahdParty.KeptOnDrop;                // the mage item is neither handed over nor dropped
            leaving.Items[2] = 22;
            leaving.Items[14] = 23;                                   // a hand
            leaving.Identified = 1 << 2 | 1 << 14;
            g.NpcTemplates[4].Items[0] = 30;                          // the newcomer's own first slot is taken
            Companions.TakeHandOver(g, 1);
            TestWorld.Run(Companions.Replace(g, 1));
            var m = g.Party[1];
            Assert.That(m.Items.Take(4), Is.EqualTo(new[] { 30, 21, 22, -1 }));
            Assert.That((PartyInventory.SlotIdentified(g, 1, 1), PartyInventory.SlotIdentified(g, 1, 2)), Is.EqualTo((0, 1)));
            Assert.That(g.Here.FloorItems.Select(f => (f.Type, f.Identified)), Is.EqualTo(new[] { (23, true) }));
        }

        [Test]
        public void AReplacementWithoutTemplateHandsNothingOver()
        {
            var g = World(new[] { 0, 0x80, 0, 0 }, "0 10");
            Companions.TakeHandOver(g, 1);
            TestWorld.Run(Companions.Replace(g, 1));
            Assert.That((g.Party[1].Name, g.Party[1].Items.Count(i => i == 11), g.Here.FloorItems.Count), Is.EqualTo(("M1", 1, 0)));
        }

        /// <summary>DF-E54 (review N10): the replaced member's open container window closes with the newcomer.</summary>
        [Test]
        public void AReplacementClosesTheSlotsContainerWindow()
        {
            var g = World(new[] { 0, 0x80, 0, 0 }, "0 4");
            g.OpenContainers[1] = new OpenContainer { Kind = 1, Type = 0, State = 3, Item = 0x9c };
            g.OpenContainers[2] = new OpenContainer { Kind = 1, Type = 0, State = 3, Item = 0x9c };
            Companions.TakeHandOver(g, 1);
            TestWorld.Run(Companions.Replace(g, 1));
            Assert.That((g.Party[1].Name, g.OpenContainers[1].Kind, g.OpenContainers[1].Item, g.OpenContainers[2].Kind), Is.EqualTo(("T4", -1, -1, 1)), "DF-E54");
        }

        /// <summary>N11 (DF-E19): a word that names no template leaves the chosen member's magic too; the original dispelled it first, then loaded whatever lay there.</summary>
        [Test]
        public void AReplacementWithoutTemplateDispelsNothing()
        {
            var g = World(new[] { 0, 0x80, 0, 0 }, "0 10");
            g.Party[1].Effects = 1 << 1;
            g.Party[1].EffectTimer[1] = 1000;
            TestWorld.Run(Companions.Replace(g, 1));
            Assert.That((g.Party[1].Effects, g.Dialogue.Pc), Is.EqualTo((1 << 1, 2)), "N11: the effect stays, the word is read");
        }

        [Test]
        public void ACopySharesNoArrayWithItsCharacter()
        {
            var c = Member("X", 0);
            c.Record = new byte[4];
            var copy = c.Copy();
            foreach (var f in typeof(Character).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).Where(f => f.FieldType.IsArray))
                Assert.That(f.GetValue(copy), Is.Not.SameAs(f.GetValue(c)).And.EqualTo(f.GetValue(c)), f.Name);
        }

        [Test]
        public void ALeavingCompanionIsStoredInItsTemplateWithoutItems()
        {
            var g = World(new[] { 0, 0x80, 0, 0 }, "0");
            g.Party[1].Name = "T6";
            g.Party[1].HitPoints = 7;
            Companions.StoreTemplate(g, 1);
            Assert.That((g.NpcTemplates[6].HitPoints, g.NpcTemplates[6].Status), Is.EqualTo((7, 0x80)));
            Assert.That(g.NpcTemplates[6].Items, Is.All.EqualTo(-1));
            Assert.That(g.Party[1].Items[0], Is.EqualTo(11), "the member keeps its items");
            Assert.That(g.NpcTemplates[6], Is.Not.SameAs(g.Party[1]));
            g.Party[2].Name = "NOBODY";
            var before = g.NpcTemplates.ToArray();
            Companions.StoreTemplate(g, 2);
            Assert.That(g.NpcTemplates, Is.EqualTo(before), "no template of that name");
        }

        [Test]
        public void AClericTakesTheEmptyFirstSlot()
        {
            // dlg2 "npc_join.0": member 0 free, template 3 a cleric of level 5 -> slot 0, status 0x80, the others stay
            var g = World(new[] { 0x8000, 0, 0, 0 }, "0 3");
            g.NpcTemplates[3] = Member("TPL3", 0, cls: 3, level: 5);
            Assert.That(Companions.JoinFreeSlot(g), Is.True);
            Assert.That(g.Party.Select(m => m.Name), Is.EqualTo(new[] { "TPL3", "M1", "M2", "M3" }));
            Assert.That((g.Party[0].Status, g.Party[0].Caster, g.Dialogue.Pc), Is.EqualTo((0x80, 1, 2)));
        }
    }
}
