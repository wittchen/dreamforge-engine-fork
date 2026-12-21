// SPDX-License-Identifier: GPL-3.0-only
// The playthrough's sections of the levels 0 to 5, 8, 0xb, 0xf, 0x10 to 0x12, 0x1a, 0x1b and 0x1e: the ghosts and the
// golden dust, the possession, Vladislav and the wall of level 5, the three quests of the levels 0, 1, 3 and 4, digging,
// the special scrolls, the seed puzzle, the mirrors and the magnifying glass. Each checks the quest flags it sets and
// what reads them. The order in which they can follow one another stands at each section's Needs.
using System.Linq;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    static partial class Sections
    {
        /// <summary>The first of the party's remarks in the game's strings, and line numbers the sections look for.</summary>
        const int Remarks = 0x292;

        static bool Possessed(StrahdPlayer p) => p.G.Party.Any(m => m != null && (m.Status & (StrahdParty.Possessed | StrahdParty.Gone)) == StrahdParty.Possessed);

        /// <summary>Whether a possessed member speaks (lines 0x15f to 0x162) when level <paramref name="level"/> is entered.</summary>
        static bool PossessedSpeaksIn(StrahdPlayer p, int level)
        {
            p.Visit(0x17);
            int from = p.Events.Count;
            p.Visit(level);
            return p.LinesSince(from).Any(l => l >= 0x15f && l <= 0x162);
        }

        /// <summary>
        /// Level 8: Vuko (type 0x2e) joins (flag 7) and is gone. The dust 0x7c of (16, 62), used once with the figures 0x3c
        /// and 0x3b in sight, starts the conversations 0x1a and 0x19 (0x36, 0x35, 0x28) and is used up; from then on both
        /// figures talk, and 0x3c has its further answer after 0x28 (0x29). With 0x28 and 0x29 the figure of type 0xf at the
        /// way from level 0xf to level 3 is gone.
        /// </summary>
        public static void GhostsAndDust(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "ghosts and dust";
            p.Visit(0xf);
            Assert.That(p.Figure(0xf), Is.Not.EqualTo(-1), "ghosts and dust: figure f stands in level f before");
            p.Visit(8);
            p.Talk(0x2e, new[] { 0, 0 }, p.PlaceToGiveUp());
            p.AssertFlags("Vuko joins", 7);
            Assert.That(StrahdParty.FindNpc(g, "VUKO"), Is.Not.EqualTo(-1), "ghosts and dust: Vuko is in the party");
            p.Visit(8);
            Assert.That(p.Figure(0x2e), Is.EqualTo(-1), "ghosts and dust: Vuko's figure is gone from level 8");

            p.Take(0x7c);
            Assert.That((StrahdSprites.IsTalkTarget(g, 0x3b), StrahdSprites.IsTalkTarget(g, 0x3c)), Is.EqualTo((false, false)), "ghosts and dust: neither talks before the dust");
            p.StandInSightOf((57, 54), (61, 54));
            int from = p.Events.Count;
            p.UseItem(0x7c, choose: n => g.Dialogue.Id == 0x19 && !p.Flag(0x28) ? 0 : -1);
            Assert.That(p.ConversationsSince(from), Is.EquivalentTo(new[] { 0x19, 0x1a }), "ghosts and dust: both conversations");
            p.AssertFlags("the dust", 0x35, 0x36, 0x28);
            Assert.That(p.Has(0x7c), Is.False, "ghosts and dust: the dust is used up");
            p.AssertNotFlags("the second figure's further answer comes after the first one's", 0x29);
            p.Talk(0x3c, StrahdPlayer.InTurn(0, 1));
            p.AssertFlags("the further answer after flag 28", 0x29);
            p.Talk(0x3b, StrahdPlayer.InTurn(0));
            p.Visit(0xf);
            Assert.That(p.Figure(0xf), Is.EqualTo(-1), "ghosts and dust: figure f is gone from level f");
        }

        /// <summary>
        /// The possession: the cell (22, 93) of level 0xa starts conversation 9 and possesses the first own member (0x3c);
        /// outside the safe levels, which flag 0x37 changes (then level 5 is not safe, level 7 is), that member speaks. The
        /// figure of type 0x12 in level 0xf struck down (0x20), the way back to level 8 ends it: conversation 9 with its other
        /// answer (item 0x70), 0x3d set, 0x3c and 0x20 cleared; the cell of level 0xa does nothing any more.
        /// </summary>
        public static void Possession(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "possession";
            p.Needs(flags: new[] { 0x37 });
            p.Visit(0xa);
            int from = p.Events.Count;
            p.WalkOnto(22, 93);
            p.SettleAll();
            Assert.That(p.ConversationsSince(from), Is.EqualTo(new[] { 9 }), "possession: conversation 9");
            p.AssertFlags("the possession begins", 0x3c);
            Assert.That(Possessed(p), Is.True, "possession: a member is possessed");
            from = p.Events.Count;
            p.WalkOnto(22, 93);
            p.SettleAll();
            Assert.That(p.ConversationsSince(from), Is.Empty, "possession: only once while it lasts");
            Assert.That((PossessedSpeaksIn(p, 1), PossessedSpeaksIn(p, 5), PossessedSpeaksIn(p, 7), PossessedSpeaksIn(p, 8)), Is.EqualTo((true, true, false, false)),
                        "possession: with flag 37 the member speaks in levels 1 and 5, not in 7 and 8");

            p.Visit(0xf);
            p.Kill(0x12);
            p.AssertFlags("figure 12 struck down", 0x20);
            from = p.Events.Count;
            p.Go(0xf, 9, 50, 180);
            p.WalkOnto(9, 49);
            p.SettleAll(StrahdPlayer.InTurn(0));
            Assert.That(g.Level, Is.EqualTo(8), "possession: the way leads to level 8");
            Assert.That(p.ConversationsSince(from), Is.EqualTo(new[] { 9 }), "possession: conversation 9 again");
            p.AssertFlags("the possession is over", 0x3d);
            p.AssertNotFlags("the possession is over", 0x3c, 0x20);
            Assert.That(Possessed(p), Is.False, "possession: nobody is possessed");
            p.Stow();
            Assert.That(p.Has(0x70), Is.True, "possession: the answer after flag 20 gives item 70");
            p.Visit(0xa);
            from = p.Events.Count;
            p.WalkOnto(22, 93);
            p.SettleAll();
            Assert.That(p.ConversationsSince(from), Is.Empty, "possession: never again after flag 3d");
            Assert.That(PossessedSpeaksIn(p, 1), Is.False, "possession: nobody speaks after it");
        }

        /// <summary>
        /// Level 5: the document 0x8f and the staff 0x4b (its charge shows the automap); the cell (54, 19) without Irmgarde
        /// is only remarked on; Vladislav (type 0x3d) joins (0xc), his figure is gone, and the teleporter (21, 63) to level
        /// 0x18 makes him leave (0xc cleared): his figure is back.
        /// </summary>
        public static void Level5AndVladislav(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "level 5";
            p.Visit(5);
            p.Take(0x8f);
            p.UseItem(0x8f);
            p.Take(0x4b);
            p.UseItem(0x4b);
            Assert.That(g.DetectEnemies, Is.GreaterThan(0), "level 5: the staff's effect is on");

            p.Visit(5);
            if (StrahdParty.FindNpc(g, "IRMGARDE") == -1)
            {
                int from = p.Events.Count;
                p.Step(54, 19);
                Assert.That(p.LinesSince(from), Does.Contain(Remarks + (p.Flag(0x50) ? 107 : 106)), "level 5: the wall is remarked on without Irmgarde");
                p.AssertNotFlags("the wall stands", 0x46);
            }

            p.Talk(0x3d, new[] { 2 }, p.PlaceToGiveUp());
            p.AssertFlags("Vladislav joins", 0xc);
            Assert.That(StrahdParty.FindNpc(g, "VLADISLAV"), Is.Not.EqualTo(-1), "level 5: Vladislav is in the party");
            p.Visit(5);
            Assert.That(p.Figure(0x3d), Is.EqualTo(-1), "level 5: Vladislav's figure is gone");
            int before = p.Events.Count;
            p.Step(21, 63);
            Assert.That(g.Level, Is.EqualTo(0x18), "level 5: the teleporter leads to level 18");
            Assert.That(p.LinesSince(before), Does.Contain(0x2fb), "level 5: Vladislav's farewell");
            p.AssertNotFlags("Vladislav has left", 0xc);
            Assert.That(StrahdParty.FindNpc(g, "VLADISLAV"), Is.EqualTo(-1), "level 5: Vladislav is no longer in the party");
            p.Visit(5);
            Assert.That(p.Figure(0x3d), Is.Not.EqualTo(-1), "level 5: Vladislav's figure is back");
        }

        /// <summary>Level 5, cell (54, 19) with Irmgarde in the party: the wall (54, 18) is gone (0x46), once, and the party walks through.</summary>
        public static void IrmgardesWall(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "Irmgarde's wall";
            p.Needs(companions: new[] { "IRMGARDE" });
            p.Visit(5);
            Assert.That(g.Here.Data.WordAt(18 * g.Here.Data.Width + 54) & 0x3f, Is.Not.EqualTo(0), "Irmgarde's wall: it stands before");
            int from = p.Events.Count;
            p.Step(54, 19);
            p.AssertFlags("the wall breaks", 0x46);
            Assert.That(p.LinesSince(from), Does.Contain(0x2e6), "Irmgarde's wall: her line");
            from = p.Events.Count;
            p.Step(54, 18);
            p.Step(54, 19);
            Assert.That(p.LinesSince(from), Is.Empty, "Irmgarde's wall: the cell says nothing more after flag 46");
        }

        /// <summary>
        /// The teleporter (78, 50) of level 0x12 to level 0xb makes Irmgarde leave the party (flag 9 cleared, story event
        /// 0x49).
        /// </summary>
        public static void IrmgardeLeavesForLevelB(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "Irmgarde leaves";
            p.Needs(companions: new[] { "IRMGARDE" });
            p.Visit(0x12);
            p.SetHour(14);
            p.AssertFlags("Irmgarde is in the party", 9);
            int from = p.Events.Count;
            p.WalkUntil(77, 50, 270, () => g.Level != 0x12, "the teleporter of level 12");
            p.Settle();
            Assert.That(g.Level, Is.EqualTo(0xb), "Irmgarde leaves: the teleporter leads to level b");
            Assert.That(p.LinesSince(from), Does.Contain(Remarks + 104), "Irmgarde leaves: the remark");
            p.AssertNotFlags("Irmgarde has left", 9);
            Assert.That(StrahdParty.FindNpc(g, "IRMGARDE"), Is.EqualTo(-1), "Irmgarde leaves: she is no longer in the party");
        }

        /// <summary>
        /// Item 0x7d of level 4 brought to the figure of type 0x35 in level 3 (0x48, 0x2e): the figure goes, the fixture 0x4e
        /// becomes five floor items, the relic 0x5c among them. After 0x48 the two figures of level 8 no longer talk.
        /// </summary>
        public static void Level4And3(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "levels 4 and 3";
            p.Needs(flags: new[] { 0x35, 0x36 });
            p.Visit(4);
            p.Take(0x7d);
            p.Visit(3);
            Assert.That(g.Here.Fixtures.Any(f => f.Type == StrahdConversations.DissolvingFixture), Is.True, "levels 4 and 3: the fixture stands before");
            p.Talk(0x35, new[] { 0, 0 });
            p.AssertFlags("the item given", 0x48, 0x2e);
            Assert.That(p.Has(0x7d), Is.False, "levels 4 and 3: the item is given");
            Assert.That(g.Here.Fixtures.Any(f => f.Type == StrahdConversations.DissolvingFixture), Is.False, "levels 4 and 3: the fixture has dissolved");
            Assert.That(new[] { 0x52, 0x5c, 0x5f, 0x66, 0x69 }.All(i => g.Here.FloorItems.Any(f => f.Type == i)), Is.True, "levels 4 and 3: its five items lie there");
            p.Take(0x5c);
            p.Keep(0x5c);
            p.Visit(3);
            Assert.That(p.Figure(0x35), Is.EqualTo(-1), "levels 4 and 3: figure 35 is gone after flag 2e");
            p.Visit(8);
            int from = p.Events.Count;
            Assert.That((StrahdSprites.IsTalkTarget(g, 0x3b), StrahdSprites.IsTalkTarget(g, 0x3c)), Is.EqualTo((false, false)), "levels 4 and 3: neither figure of level 8 is one to talk to after flag 48");
            foreach (int type in new[] { 0x3b, 0x3c }) p.ClickFigure(type);
            Assert.That(p.ConversationsSince(from), Is.Empty, "levels 4 and 3: the figures of level 8 no longer talk after flag 48");
        }

        /// <summary>
        /// The tome: item 0x35 of level 1 and the pieces 0x61 to 0x64 of level 0, each put into it in the inventory (flags 0
        /// to 3). The figures 0x29 and 0x39 of level 1 talk before; the tome used away from 0x39 is a document (and with the
        /// four flags a remark), before it conversation 0x17 (0x2c): 0x29 and 0x39 go, 0x2a and 0x3a come.
        /// </summary>
        public static void TomeOfEvil(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "tome";
            p.Visit(1);
            p.Talk(0x29, StrahdPlayer.InTurn(0));
            p.Talk(0x39, StrahdPlayer.InTurn(0, 0));
            Assert.That((p.Figure(0x2a), p.Figure(0x3a)), Is.EqualTo((-1, -1)), "tome: 2a and 3a are not there before");
            p.Take(0x35);
            p.StandInSightOf((27, 13));
            int from = p.Events.Count;
            p.UseItem(0x35);
            Assert.That(p.ConversationsSince(from), Is.Empty, "tome: only a document without its pieces");
            p.AssertNotFlags("without its pieces", 0x2c);
            p.Visit(0);
            foreach (int piece in new[] { 0x61, 0x62, 0x63, 0x64 })
            {
                p.Take(piece);
                p.AssertNotFlags("before the piece is in", piece - 0x61);
                p.OpenInventory();
                p.ClickPackItem(piece);
                Assert.That(g.HeldItem, Is.EqualTo(piece), $"tome: piece {piece:x} on the cursor");
                p.ClickPackItem(0x35);
                Assert.That(g.HeldItem, Is.EqualTo(-1), $"tome: piece {piece:x} has gone into the tome");
                p.CloseInventory();
                p.Settle();
                p.AssertFlags("the piece in the tome", piece - 0x61);
            }
            from = p.Events.Count;
            p.UseItem(0x35);
            Assert.That(p.LinesSince(from), Does.Contain(Remarks + 47), "tome: the remark with all four pieces away from figure 39");
            p.AssertNotFlags("away from figure 39", 0x2c);
            p.Visit(1);
            p.StandInSightOf((27, 13));
            from = p.Events.Count;
            p.UseItem(0x35);
            Assert.That(p.ConversationsSince(from), Is.EqualTo(new[] { 0x17 }), "tome: conversation 17");
            p.AssertFlags("the tome used", 0x2c);
            for (int visit = 0; visit < 2; visit++)
            {
                Assert.That((p.Figure(0x29) == -1, p.Figure(0x39) == -1, p.Figure(0x2a) != -1, p.Figure(0x3a) != -1), Is.EqualTo((true, true, true, true)),
                            $"tome: 29 and 39 have gone, 2a and 3a come ({(visit == 0 ? "at once" : "on coming back")})");
                p.Visit(1);
            }
        }

        /// <summary>
        /// The marked cells of level 1, (14, 31) (0x56) and (14, 26) (0x57): only between the two has the figure of type 0x46
        /// in level 0xa its further answer (line 0xfe).
        /// </summary>
        public static void MarkedCellsOfLevel1(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "marked cells of level 1";
            p.Needs(flags: new[] { 0x1d });
            bool OffersMore()
            {
                p.Visit(0xa);
                int from = p.Events.Count, k = 0;
                p.Talk(0x46, n => k++ == 0 && n > 2 ? 2 : -1);
                return p.LinesSince(from).Contains(0xfe);
            }
            Assert.That(OffersMore(), Is.False, "marked cells of level 1: no further answer before");
            p.Visit(1);
            p.WalkOnto(14, 31);
            p.Settle();
            p.AssertFlags("the first cell", 0x56);
            Assert.That(OffersMore(), Is.True, "marked cells of level 1: the further answer after flag 56");
            p.Visit(1);
            p.WalkOnto(14, 26);
            p.Settle();
            p.AssertFlags("the second cell", 0x57);
            Assert.That(OffersMore(), Is.False, "marked cells of level 1: no further answer after flag 57");
        }

        /// <summary>
        /// The figure of type 0x2a in level 1 and the fixture 0x9b of level 0: the cell (31, 16) sets 0x55, which gives 0x2a
        /// an answer (0x4c) as long as 0x30 is not set; its other answer gives item 0x9d (0x37), once. After 0x4c the cell
        /// before the fixture is remarked on. The rod 0x49 of level 0xf used there removes the fixture (0x30) and brings
        /// Mischa (type 0x2c), who joins (6, 0x41) and gives item 0x6f. Item 0x79 of level 0 is taken along.
        /// </summary>
        public static void RodOfRebirth(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "rod";
            p.Needs(flags: new[] { 0x2c });
            // The number of answers left when the conversation is left after the given ones.
            int Shown(params int[] answers)
            {
                int shown = 0;
                var choose = StrahdPlayer.InTurn(answers);
                p.Visit(1);
                p.Talk(0x2a, n => { shown = n; return choose(n); });
                return shown;
            }
            int reading = p.Has(0x72) ? 1 : 0;        // with item 0x72 one more answer, until flag 0x37
            int without = Shown(0) - reading;
            p.Visit(0);
            Assert.That(p.Figure(0x2c), Is.EqualTo(-1), "rod: Mischa is not there before");
            p.Step(31, 16);
            p.AssertFlags("the marked cell", 0x55);
            Assert.That(Shown(0, 0), Is.EqualTo(without + reading + 1), "rod: one more answer after flag 55");
            p.AssertFlags("that answer", 0x4c);
            Shown(0, 1);
            p.Stow();
            p.AssertFlags("the last answer", 0x37);
            Assert.That(p.Count(0x9d), Is.EqualTo(1), "rod: item 9d is given");
            Assert.That(Shown(0), Is.EqualTo(without), "rod: the last answer, and the one for item 72, are gone after flag 37");

            p.Visit(0xf);
            int from = p.Events.Count;
            p.Take(0x49);
            p.AssertFlags("the rod is remarked on", 0x80 + 0x25);
            p.UseItem(0x49);
            p.AssertNotFlags("the rod used elsewhere", 0x30);
            p.Visit(0);
            from = p.Events.Count;
            p.Step(31, 15);
            Assert.That(p.LinesSince(from), Does.Contain(Remarks + 41), "rod: story event 20 is remarked on after flag 4c, before flag 30");
            p.StandInSightOf((31, 15));
            p.UseItem(0x49);
            p.AssertFlags("the rod used before the fixture", 0x30);
            Assert.That(g.Here.Fixtures.Any(f => f.Type == 0x9b), Is.False, "rod: the fixture is gone");
            Assert.That(p.Figure(0x2c), Is.Not.EqualTo(-1), "rod: Mischa is there at once");
            Assert.That(Shown(0), Is.EqualTo(without - 1), "rod: the answer after flag 55 is gone after flag 30");
            p.Visit(0);
            p.Talk(0x2c, new[] { 1, 0, 0 }, p.PlaceToGiveUp());
            p.Stow();
            p.AssertFlags("Mischa joins", 6, 0x41);
            Assert.That((StrahdParty.FindNpc(g, "MISCHA") != -1, p.Count(0x6f)), Is.EqualTo((true, 1)), "rod: Mischa is in the party, item 6f given");
            p.Take(0x79);
            p.Keep(0x79);
            p.Visit(0);
            Assert.That(p.Figure(0x2c), Is.EqualTo(-1), "rod: Mischa's figure is gone");
        }

        /// <summary>
        /// The other way with Mischa (type 0x2c), not part of the playthrough: turned away (0x41) he still gives item 0x6f,
        /// once, and does not ask again.
        /// </summary>
        public static void MischaTurnedAway(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "Mischa turned away";
            p.Needs(flags: new[] { 0x30 });
            p.Visit(0);
            p.Talk(0x2c, new[] { 1, 0, 1 });
            p.Stow();
            p.AssertFlags("turned away", 0x41);
            p.AssertNotFlags("turned away", 6);
            int least = 9;
            var choose = StrahdPlayer.InTurn(1);
            p.Talk(0x2c, n => { least = System.Math.Min(least, n); return choose(n); });
            Assert.That((least, p.Count(0x6f)), Is.EqualTo((0, 1)), "Mischa turned away: no answer left and no second item after flag 41");
        }

        /// <summary>
        /// The document 0x113 of level 1 read (0x4a) with its remark; the relic 0x8b of level 0xe, behind the lock (14, 18)
        /// that the key 0x98 of level 0xc opens, is then remarked on with the line that knows it.
        /// </summary>
        public static void DocumentOfLevel1(StrahdPlayer p)
        {
            p.Section = "document of level 1";
            p.Visit(1);
            p.Take(0x113);
            int from = p.Events.Count;
            p.UseItem(0x113);
            p.AssertFlags("the document read", 0x4a);
            Assert.That(p.LinesSince(from), Does.Contain(Remarks + 145), "document of level 1: its remark");
            if (!p.Has(0x98))                  // the film's section may have taken the key already
            {
                p.Visit(0xc);
                p.Take(0x98);
            }
            p.Visit(0xe);
            p.Unlock(0x98, 14, 18, from: (15, 18));
            from = p.Events.Count;
            p.Take(0x8b);
            p.Keep(0x8b);
            Assert.That(p.LinesSince(from), Does.Contain(Remarks + 90), "document of level 1: item 8b is known after flag 4a");
        }

        /// <summary>
        /// Level 0xb entered (0x1e): the figure 0x24 of level 0x19 is gone, 0x42 of level 0x14 there. The pick 0x65 digs up
        /// item 0x71 once (0x40) in its field, nothing elsewhere; the fixture 0x6e shows picture 8 (0x53).
        /// </summary>
        public static void LevelBDug(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "level b";
            p.Needs(flags: new[] { 0x38 }, items: new[] { 0x65 });
            p.Visit(0x19);
            Assert.That(p.Figure(0x24), Is.Not.EqualTo(-1), "level b: figure 24 is in level 19 before");
            p.Visit(0x14);
            Assert.That(p.Figure(0x42), Is.EqualTo(-1), "level b: figure 42 is not in level 14 before");
            p.Visit(0xb);
            p.AssertFlags("level b entered", 0x1e);
            p.UseItem(0x65);
            p.AssertNotFlags("digging outside the field", 0x40);
            p.Go(0xb, 3, 119, 0);
            p.UseItem(0x65);
            p.AssertFlags("digging in the field", 0x40);
            p.UseItem(0x65);
            Assert.That(g.Here.FloorItems.Count(f => f.Type == 0x71), Is.EqualTo(1), "level b: item 71 comes up once");
            int from = p.Events.Count;
            p.Step(3, 121);
            Assert.That(p.LinesSince(from), Has.None.EqualTo(Remarks + 93), "level b: no more remark on the ground dug up (DF-E157)");
            p.Step(22, 91);
            Assert.That(p.LinesSince(from), Does.Contain(Remarks + 55), "level b: remark 29 of the level is still to come (DF-E157)");
            p.Take(0x71);
            p.ClickFixture(0x6e, 2, 117);
            p.AssertFlags("the picture", 0x53);
            p.Visit(0x19);
            Assert.That(p.Figure(0x24), Is.EqualTo(-1), "level b: figure 24 has left level 19");
            p.Visit(0x14);
            Assert.That(p.Figure(0x42), Is.Not.EqualTo(-1), "level b: figure 42 is in level 14");
        }

        /// <summary>
        /// Level 0x1a entered (0x1d): the figure 0x22 of level 0x17 is gone, 0x46 of level 0xa there. Ryszard (type 0x40) in
        /// level 0x1b: the first conversation (0x2a) leaves its three answers open for the second, in which he joins (0xb).
        /// </summary>
        public static void Level1AAndRyszard(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "level 1a and Ryszard";
            p.Visit(0x1a);
            p.AssertFlags("level 1a entered", 0x1d);
            p.Visit(0x17);
            Assert.That(p.Figure(0x22), Is.EqualTo(-1), "level 1a: figure 22 has left level 17");
            p.Visit(0xa);
            Assert.That(p.Figure(0x46), Is.Not.EqualTo(-1), "level 1a: figure 46 is in level a");
            p.Visit(0x1b);
            int first = -1;
            p.Talk(0x40, n => { if (first < 0) first = n; return -1; });
            p.AssertFlags("the first conversation", 0x2a);
            int second = -1;
            p.Talk(0x40, n => { if (second < 0) second = n; return 1; }, p.PlaceToGiveUp());
            Assert.That((first, second), Is.EqualTo((1, 3)), "level 1a and Ryszard: one answer first, three after flag 2a");
            p.AssertFlags("Ryszard joins", 0xb);
            Assert.That(StrahdParty.FindNpc(g, "RYSZARD"), Is.Not.EqualTo(-1), "level 1a and Ryszard: Ryszard is in the party");
            p.Visit(0x1b);
            Assert.That(p.Figure(0x40), Is.EqualTo(-1), "level 1a and Ryszard: his figure is gone");
        }

        /// <summary>
        /// The scrolls 0x114 and 0x115 of level 0 and 0x128 of level 1, before the figure of type 0x37 in level 0x1e: nothing
        /// but a remark until the figure of type 0x50, which walks level 0x18 by night, is struck down (0x43); then each is
        /// used up (0x32, 0x33, 0x34) and the third starts conversation 0x15 (0x27), whose first answer gives item 0x9b
        /// once (0x59); the figure is gone.
        /// </summary>
        public static void SpecialScrolls(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "special scrolls";
            p.Visit(0);
            p.Take(0x114);
            p.Take(0x115);
            p.Visit(1);
            p.TakeFromNook(0x128);
            p.Visit(0x1e);
            p.Talk(0x37, StrahdPlayer.InTurn(0));
            p.StandInSightOf((1, 9));
            int from = p.Events.Count;
            p.UseItem(0x114);
            Assert.That(p.LinesSince(from), Does.Contain(Remarks + (p.Flag(0x49) ? 43 : 42)), "special scrolls: the remark before flag 43");
            p.AssertNotFlags("before flag 43", 0x32);

            p.Visit(0x18);
            p.SetHour(14);
            Assert.That(p.Figure(0x50), Is.EqualTo(-1), "special scrolls: figure 50 is not there by day");
            p.SetHour(23);
            p.Kill(0x50);
            p.AssertFlags("figure 50 struck down", 0x43);
            p.SetHour(14);

            p.Visit(0x1e);
            p.StandInSightOf((1, 9));
            p.UseItem(0x114);
            p.AssertFlags("the first scroll", 0x32);
            p.UseItem(0x115);
            p.AssertFlags("the second scroll", 0x33);
            p.AssertNotFlags("two scrolls are not enough", 0x27);
            from = p.Events.Count;
            p.UseItem(0x128, choose: StrahdPlayer.InTurn(0, 0));
            p.Stow();
            p.AssertFlags("the third scroll", 0x34, 0x27, 0x59);
            Assert.That(p.ConversationsSince(from), Is.EqualTo(new[] { 0x15 }), "special scrolls: conversation 15");
            Assert.That((p.Count(0x9b), g.Here.FloorItems.Count(f => f.Type == 0x9b)), Is.EqualTo((1, 0)), "special scrolls: item 9b once, though asked for twice");
            Assert.That(new[] { 0x114, 0x115, 0x128 }.Any(p.Has), Is.False, "special scrolls: all three are used up");
            p.Visit(0x1e);
            Assert.That(p.Figure(0x37), Is.EqualTo(-1), "special scrolls: figure 37 is gone");
        }

        /// <summary>
        /// The seed puzzle: the four markers 0x89 of the levels 0x10 and 0x11 laid on the four goal cells of level 0x10; the
        /// last one sets 0x44, plays film 8 and gives item 0x73, once.
        /// </summary>
        public static void SeedPuzzle(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "seed puzzle";
            foreach (int level in new[] { 0x11, 0x10 })
            {
                p.Visit(level);
                while (g.Here.FloorItems.Any(f => f.Type == StrahdHooks.PuzzleMarker)) p.Take(StrahdHooks.PuzzleMarker);
            }
            Assert.That(p.Count(StrahdHooks.PuzzleMarker), Is.EqualTo(4), "seed puzzle: four markers");
            p.Visit(0x10);
            int from = p.Events.Count;
            foreach (var (col, row) in new[] { (13, 19), (11, 21), (13, 23), (15, 21) })
            {
                p.AssertNotFlags("before the last marker", StrahdStoryItems.SeedPuzzleSolved);
                p.LayOn(StrahdHooks.PuzzleMarker, col, row);
            }
            p.AssertFlags("the last marker", StrahdStoryItems.SeedPuzzleSolved);
            p.PlayUntil(() => p.Has(0x73), 3000, "film 8 ends and item 73 is there");
            p.Settle();
            p.Stow();
            Assert.That(p.Events.Skip(from).Where(e => e.Kind == GameEventKind.Scene).Select(e => e.Value), Is.EqualTo(new[] { 8 }), "seed puzzle: film 8");
            p.Take(StrahdHooks.PuzzleMarker);
            p.LayOn(StrahdHooks.PuzzleMarker, 13, 19);
            p.Settle();
            Assert.That(p.Count(0x73), Is.EqualTo(1), "seed puzzle: solved only once");
            p.Keep(0x73);
        }

        /// <summary>
        /// The mirrors of level 0x12 (its outer walls): without 0x3e one hurts the party and turns it round; after item 0x7b
        /// (0x3e, used up) it carries the party in a flight to level 0x11, whose own mirrors lead to level 0x1f.
        /// </summary>
        public static void Mirrors(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "mirrors";
            p.Needs(items: new[] { 0x7b });
            p.Visit(0x12);
            p.SetHour(14);
            int HitPoints() => g.Party.Where(m => m != null && (m.Status & StrahdParty.Gone) == 0).Sum(m => (int)m.HitPoints);
            int before = HitPoints(), from = p.Events.Count;
            p.WalkUntil(40, 1, 180, () => HitPoints() < before && g.ViewOverlay == -1, "a mirror hurts the party");
            p.Settle();
            Assert.That((g.Level, g.Facing), Is.EqualTo((0x12, 0)), "mirrors: the party is turned round where it was");
            Assert.That(p.LinesSince(from), Does.Contain(Remarks + (p.Flag(0x4e) ? 76 : 141)), "mirrors: the remark");

            from = p.Events.Count;
            p.UseItem(0x7b);
            p.AssertFlags("item 7b used", 0x3e);
            Assert.That((p.Has(0x7b), p.LinesSince(from).Contains(0x31e)), Is.EqualTo((false, true)), "mirrors: item 7b is used up, with its line");
            before = HitPoints();
            p.WalkUntil(40, 1, 180, () => g.Level == 0x11 && g.ViewOverlay == -1, "a mirror carries the party to level 11");
            Assert.That((g.PartyX >> 16, g.PartyY >> 16, g.Facing, HitPoints()), Is.EqualTo((13, 35, 180, before)), "mirrors: where the flight ends, nobody hurt");
            p.Settle();
            p.WalkUntil(p.FreeColumn(1), 1, 180, () => g.Level == 0x1f, "a mirror of level 11 leads to level 1f");
            Assert.That((g.PartyX >> 16, g.PartyY >> 16), Is.EqualTo((33, 2)), "mirrors: where it leads");
            p.Settle();
        }

        /// <summary>
        /// The letter halves 0xe6 and 0xe7 of level 2: read alone they set nothing; the glass 0x7a used with 0xe6 in the other
        /// hand sets nothing, with 0xe7 it sets 0x4f. What reads 0x4f is the end of figure 0x42's conversation (0x20) in level
        /// 0x14: story event 0x4b (line 0x2fe), checked where that conversation is played.
        /// </summary>
        public static void GlassAndLetter(StrahdPlayer p)
        {
            p.Section = "glass and letter";
            p.Needs(items: new[] { 0x7a });
            p.Visit(2);
            p.Take(0xe6);
            p.Take(0xe7);
            p.UseItem(0xe6);
            p.UseItem(0xe7);
            p.UseItem(0x7a);
            p.UseItem(0x7a, other: 0xe6);
            p.AssertNotFlags("without the glass on the second half", 0x4f);
            p.UseItem(0x7a, other: 0xe7);
            p.AssertFlags("the glass and the second half", 0x4f);
        }
    }
}
