// SPDX-License-Identifier: GPL-3.0-only
// Strahd's own numbers around the conversations (StrahdConversations; revenloft-re src/game/script/dialogue.c): the
// companions' farewells and flags, the dissolving fixture (B068 fixed), the consequences of five conversations, the
// member who cannot be dropped, and the quick start's templates and scripts from the game data.
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.World
{
    public class StrahdConversationTests
    {
        static GameState WithParty(params (string name, int status)[] members)
        {
            var g = New();
            for (int j = 0; j < 4; j++)
            {
                var c = new Character { Name = j < members.Length ? members[j].name : "", Status = j < members.Length ? members[j].status : Character.StatusEmpty };
                for (int k = 0; k < Character.ItemSlots; k++) c.Items[k] = -1;
                g.Party[j] = c;
            }
            return g;
        }

        [Test]
        public void ALivingCompanionSaysFarewellAndItsFlagsChange()
        {
            var g = WithParty(("A", 0), ("VUKO", 0x80));
            g.SetQuestFlag(4 + 3);
            int waits = RunClicking(g, StrahdConversations.Farewell(g, 1));
            Assert.That(waits, Is.GreaterThan(0), "the farewell waits for a click");
            var said = Taken(g).Where(e => e.Kind == GameEventKind.PartySays).ToArray();
            Assert.That(said.Select(e => (e.Member, e.Value)), Is.EqualTo(new[] { (1, 0x18b) }));
            Assert.That((g.TestQuestFlag(7), g.TestQuestFlag(0x21), g.TestQuestFlag(0x1b), g.TestQuestFlag(0xf + 3)), Is.EqualTo((0, 1, 1, 0)), "0x1b too: DF-E156");
        }

        [Test]
        public void ADeadCompanionLeavesWithoutAWordAndMarksItsDeath()
        {
            var g = WithParty(("A", 0), ("FHALKEN", 0x4080));
            Run(StrahdConversations.Farewell(g, 1));
            Assert.That(Taken(g).Any(e => e.Kind == GameEventKind.PartySays), Is.False);
            Assert.That((g.TestQuestFlag(0xf + 9), g.TestQuestFlag(0xe)), Is.EqualTo((1, 1)));
            var other = WithParty(("A", 0), ("STRANGER", 0x80));
            Run(StrahdConversations.Farewell(other, 1));
            Assert.That(other.QuestFlags, Is.All.EqualTo(0), "not one of the ten");
        }

        static GameEvent[] Taken(GameState g)
        {
            var list = new System.Collections.Generic.List<GameEvent>();
            while (g.Events.TryTake(out var e)) list.Add(e);
            return list.ToArray();
        }

        [Test]
        public void TheFixtureDissolvesIntoFiveItemsAndTheListIsOneShorter()
        {
            var g = New();
            g.Here.Fixtures.Add(Fixture(Fx(2, 0x8000), Fx(3, 0x8000), 1, 0));
            g.Here.Fixtures.Add(Fixture(Fx(5, 0x8000), Fx(6, 0x8000), StrahdConversations.DissolvingFixture, 0));
            g.Here.Fixtures.Add(Fixture(Fx(7, 0x8000), Fx(8, 0x8000), 2, 0));
            g.Here.Fixtures.Add(Fixture(Fx(9, 0x8000), Fx(9, 0x8000), StrahdConversations.DissolvingFixture, 0));
            g.SetQuestFlag(0x2e);
            Run(StrahdConversations.Played(g, 0x13));
            Assert.That(g.Here.Fixtures.Select(f => f.Type), Is.EqualTo(new[] { 1, 2, StrahdConversations.DissolvingFixture }), "B068 fixed: the first one goes, nothing is doubled");
            Assert.That(g.Here.FloorItems.Select(f => (f.Type, f.Row, f.Col)),
                        Is.EqualTo(new[] { 0x52, 0x5c, 0x5f, 0x66, 0x69 }.Select(t => (t, Fx(5, 0x8000), Fx(6, 0x8000)))));
            Run(StrahdConversations.Played(g, 0x12));
            Assert.That(g.Here.Fixtures, Has.Count.EqualTo(3), "only after conversation 0x13");
        }

        static int Ended(GameState g, int conversation, uint[] flagsAtStart = null)
        {
            var back = new Out<int>();
            RunClicking(g, StrahdConversations.Ended(g, conversation, flagsAtStart ?? new uint[8], back));
            return back.Value;
        }

        [Test]
        public void Conversation0x1fWithItsFlagOpensTheWall()
        {
            var g = New(lv => lv.SetWallType(0x49, 0x71, 5), 0x50, 0x80);
            Assert.That(Ended(g, 0x1f), Is.EqualTo(1));
            Assert.That(g.Here.Data.At(0x49, 0x71).WallType, Is.EqualTo(5), "without quest flag 0x3f");
            g.SetQuestFlag(0x3f);
            Ended(g, 0x1f);
            Assert.That(g.Here.Data.At(0x49, 0x71).WallType, Is.EqualTo(0));
        }

        [Test]
        public void Conversation0x14ThatSetItsFlagTakesThePartyToLevel6()
        {
            var g = New();
            g.LevelSource = n => NewLevel(0x40, 8);
            g.SetQuestFlag(0x26);
            var before = (uint[])g.QuestFlags.Clone();
            Assert.That((Ended(g, 0x14, before), g.Level), Is.EqualTo((1, 3)), "the flag was set before");
            Assert.That(Ended(g, 0x14), Is.EqualTo(0), "the conversation set it: the music stays away");
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16, g.Facing), Is.EqualTo((6, 0x3c, 4, 0xb4)));
        }

        [Test]
        public void TheOtherConsequencesRaiseTheirStoryEvents()
        {
            var g = WithParty(("A", 0), ("IRMGARDE", 0x80));
            Ended(g, 0x12);
            Assert.That(g.PendingStoryEvent, Is.EqualTo(0x16));
            g.PendingStoryEvent = 0;
            g.SetQuestFlag(0x2f);
            Ended(g, 0x12);
            Assert.That(g.PendingStoryEvent, Is.EqualTo(0));
            g.SetQuestFlag(0x4e);
            g.SetQuestFlag(0x4f);
            Ended(g, 0x20);
            Assert.That((g.PendingStoryEvent, g.TestQuestFlag(0x4e)), Is.EqualTo((0x4b, 0)));
            g.PendingStoryEvent = 0;
            Ended(g, 0x25);
            Assert.That(g.PendingStoryEvent, Is.EqualTo(0x69));
        }

        [Test]
        public void IrmgardeCannotBeDroppedWhenStrahdReturns()
        {
            var g = WithParty(("A", 0), ("B", 0), ("IRMGARDE", 0x80));
            Assert.That(StrahdConversations.Stays(g, 0x1c, 2), Is.True);
            Assert.That(StrahdConversations.Stays(g, 0x1b, 2), Is.False);
            Assert.That(StrahdConversations.Stays(g, 0x1c, 1), Is.False);
        }

        /// <summary>
        /// The quick start: the ten templates in the order of the farewell table, the scripts from RES9 through the INIT
        /// entries, and Anshelm (template 6, as script 15 lets him join) taking the first empty slot with his own record.
        /// </summary>
        [Test]
        public void TheQuickStartsTemplatesJoinWithTheirOwnRecords()
        {
            var g = QuickStart();
            Assert.That(g.NpcTemplates.Select(t => t.Name), Is.EqualTo(StrahdConversations.Named.Select(n => n.Name)));
            Assert.That(g.Dialogue.ResBase + g.Dialogue.ScriptBase, Is.EqualTo(517));
            var script = g.DialogueSource(g.Dialogue.ResBase + 15 + g.Dialogue.ScriptBase);
            Assert.That(DialogueScript.Instructions(script), Is.Not.Empty);
            DialogueRules.LoadScript(g, 15);
            Assert.That(g.Dialogue.Script, Is.EqualTo(script));
            var anshelm = g.NpcTemplates[6];
            int free = System.Array.FindIndex(g.Party, m => m.IsEmpty);
            g.Dialogue.Script = new ushort[] { 5, 6 };
            g.Dialogue.Pc = 1;
            Assert.That(Companions.JoinFreeSlot(g), Is.True);
            var m = g.Party[free];
            Assert.That((m.Name, m.Status, m.HitPoints, m.MaxHitPoints), Is.EqualTo(("ANSHELM", anshelm.Status | 0x80, anshelm.HitPoints, anshelm.MaxHitPoints)));
            Assert.That(m, Is.Not.SameAs(anshelm));
        }
    }
}
