// SPDX-License-Identifier: GPL-3.0-only
// The sections of the playthrough in the levels 0x18, 0x19, 0x14, 0x15, 0xc, 9, 0xa, 7, 6 and 0xe: the companions who are
// met, sent on, given up for another and found again, the relics 0x76, 0x77 and 0x8b, the way through film 6 and film 7,
// and the fifteen pieces 0x75. Each checks the quest flags it sets by what reads them. The sections stand in an order in
// which they can be played one after another; the sections of other parts of the world go between them.
using System.Linq;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    static partial class Sections
    {
        /// <summary>
        /// Level 0x18: Irmgarde (type 0x52) joins (quest flags 0x45, 0x50, 9; story event 0x69) and is no longer in the
        /// level; the figure of type 0x30 in level 0x14, who reads 9 and 0x45, is gone too.
        /// </summary>
        public static void IrmgardeJoins(StrahdPlayer p)
        {
            p.Section = "Irmgarde joins";
            p.Go(0x18, 25, 6, 180);
            p.SetHour(12);
            p.AssertHere("before she is met", 0x52);
            int mark = p.Mark;
            p.Join(0x52, new[] { 1, 0 }, "IRMGARDE", "FHALKEN");
            p.AssertFlags("the conversation with 52", 0x45, 0x50, 9);
            p.AssertSaid(mark, "story event 69 after she joined", 143);
            p.SetHour(13);
            p.AssertGone("with 9", 0x52);
            p.Go(0x14, 7, 12, 90);
            p.AssertGone("with 9 and 45", 0x30);
        }

        /// <summary>
        /// Level 0x19, before level 0xb was entered: story event 9 on the way in, the figure of type 0x24 (quest flags 0x54,
        /// 0x4d; one answer more for the letter read, 0x53), Velika (type 0x3f) sent on to level 0xa (0x1c), and the three
        /// figures of type 0x18: the last one rises once (0x3b) and talks (0x4b), all leave; when the level sets its figures
        /// again he is back and falls for good. Story events 0x1c and 0xa then have their remarks for 0x4b.
        /// </summary>
        public static void SecondVillage(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "second village";
            p.Needs(new[] { 0x53 });
            p.Go(0x19, 53, 18, 90);
            p.SetHour(12);
            p.AssertHere("before anything", 0x3f, 0x24, 0x18);
            int mark = p.Mark;
            p.Walk(56, 18);
            p.AssertSaid(mark, "story event 9", 20);

            int[] shown = p.TalkCounting(0x24, new[] { 0, 0, 1, -1 });
            Assert.That(shown.Take(2), Is.EqualTo(new[] { 1, 2 }), "second village: the letter read (53) gives 24 a second answer after the first");
            p.AssertFlags("the conversation with 24", 0x54, 0x4d);

            p.TalkCounting(0x3f, new[] { 0, 0, 2 });
            p.AssertFlags("Velika goes on", 0x1c);
            p.SetHour(13);
            p.AssertGone("with 1c", 0x3f);

            Assert.That(p.StrikeDown(0x18), Is.False, "second village: the first of the three falls");
            Assert.That(p.StrikeDown(0x18), Is.False, "second village: the second of the three falls");
            p.AssertNotFlags("while one is left", 0x3b, 0x4b);
            Assert.That(p.StrikeDown(0x18, 0), Is.True, "second village: the last one rises and talks");
            p.AssertFlags("the last one's rise and his conversation", 0x3b, 0x4b);
            p.AssertGone("after his conversation", 0x18);
            p.SetHour(14);
            p.AssertHere("alive when the figures are set again", 0x18);
            Assert.That(p.StrikeDown(0x18), Is.False, "second village: with 3b he does not rise again");
            p.SetHour(15);
            p.AssertGone("struck down for good", 0x18);

            mark = p.Mark;
            p.Walk(27, 17);
            bool cleric = StrahdParty.FindByCondition(g, 26) != -1;
            Assert.That(p.Said(mark), Is.EqualTo(cleric ? new[] { 21 } : new int[0]), "second village: story event a with 4b, said by a member of class 2");
            mark = p.Mark;
            p.Walk(23, 17);
            p.AssertSaid(mark, "story event 1c with 4b", 54);
        }

        /// <summary>
        /// Level 0x14 for the first time, without the relic 0x76: the figure of type 0x25 has an answer for quest flag 0x54
        /// and gives nothing on (0x1f and 0x39 stay clear).
        /// </summary>
        public static void House14Asks(StrahdPlayer p)
        {
            p.Section = "level 14, first visit";
            p.Needs(new[] { 0x54 });
            Assert.That(p.Has(0x76), Is.False, "level 14, first visit: before the relic 76");
            p.Go(0x14, 9, 12, 90);
            int[] shown = p.TalkCounting(0x25, new[] { 0, 1, 2, -1 });
            Assert.That(shown[0], Is.EqualTo(3), "level 14, first visit: 25 has three answers with 54, two without");
            p.AssertNotFlags("without the relic", 0x1f, 0x39);
        }

        /// <summary>
        /// Level 0x15: story events 0xc and 0x4b, the documents 0xea and 0x8e (quest flag 0x49, read by story event 0x15 of a
        /// special scroll used in vain), the figure of type 0x32 (0x24; item 0x78 once, 0x58), Glorianna (type 0x2d) who joins
        /// (4), and the second conversation with 0x32, which 0x24 shortens and which ends in film 6 and level 0xc.
        /// </summary>
        public static void Mansion(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "level 15";
            p.MakeRoom(6);
            bool said = !p.Flag(0x8c) && (StrahdParty.FindByCondition(g, 27) != -1 || StrahdParty.FindByCondition(g, 0) != -1);
            int mark = p.Mark;
            p.Go(0x15, 26, 13, 180);
            if (said) p.AssertSaid(mark, "story event c on arriving", 26);
            p.AssertHere("before anything", 0x2d, 0x32);
            bool first = !p.Flag(0xcb);
            mark = p.Mark;
            p.OpenDoor(27, 12);
            p.Walk(28, 12);
            if (first) p.AssertSaid(mark, "story event 4b", 108);
            p.AssertFlags("story event 4b", 0xcb);

            p.Take(0xea);
            p.UseOnce(0xea);
            p.Take(0x8e);
            mark = p.Mark;
            p.UseOnce(0x114);
            p.AssertSaid(mark, "a special scroll in vain, 49 clear", 42);
            p.UseOnce(0x8e);
            p.AssertFlags("the document 8e read", 0x49);
            mark = p.Mark;
            p.UseOnce(0x114);
            p.AssertSaid(mark, "a special scroll in vain, 49 set", 43);

            int[] shown = p.TalkCounting(0x32, new[] { 0, 1, -1 });
            Assert.That(shown.Take(2), Is.EqualTo(new[] { 1, 2 }), "level 15: 32 asks about Glorianna while 4, f and 19 are clear");
            p.AssertFlags("the first conversation with 32", 0x24, 0x58);
            Assert.That(p.Count(0x78), Is.EqualTo(1), "level 15: item 78 is given");
            p.UseOnce(0x78);

            p.Join(0x2d, new[] { 0, 0 }, "GLORIANNA", "IRMGARDE", "FHALKEN");
            p.AssertFlags("Glorianna joins", 4);
            p.SetHour(13);
            p.AssertGone("with 4", 0x2d);

            mark = p.Mark;
            shown = p.TalkCounting(0x32, new[] { 0, 0 });
            Assert.That(shown, Is.EqualTo(new[] { 1, 2 }), "level 15: with 24 the conversation goes on where it was");
            Assert.That(p.Events.Skip(mark).Any(e => e.Kind == GameEventKind.Scene && e.Value == 6), Is.True, "level 15: film 6 plays");
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16), Is.EqualTo((0xc, 0x17, 0x17)), "level 15: where film 6 leaves the party");
            p.AssertNotFlags("film 6 leaves film 7 to come", 0x25);
        }

        /// <summary>
        /// Level 0xc: the story events of its cells, the document 0x8c, the key 0x98 of level 0xe, and the cell (33, 18), whose film 7 leaves the party in
        /// level 0xb with quest flag 0x25, item 0x6e and the door fixture at (13, 31) gone. Back in level 0x15 the figure of
        /// type 0x32 reads 0x25 and does not send the party off again.
        /// </summary>
        public static void FilmSevenOpensLevelB(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "level c";
            p.AssertNotFlags("before film 7", 0x25);
            p.MakeRoom(3);
            p.Go(0xc, 23, 23, 270);
            foreach (var (col, row, remark) in new[] { (22, 19, 46), (21, 56, 103), (18, 22, 45) })
            {
                int m = p.Mark;
                p.Walk(col, row);
                p.AssertSaid(m, $"the cell ({col}, {row})", remark);
            }
            p.Take(0x8c);
            p.UseOnce(0x8c);
            p.Take(0x98);

            int mark = p.Mark;
            p.Walk(33, 18);
            p.PlayUntil(() => g.Level == 0xb, 6000, "film 7 brings the party to level b");
            p.Settle();
            Assert.That(p.Events.Skip(mark).Any(e => e.Kind == GameEventKind.Scene && e.Value == 7), Is.True, "level c: film 7 plays");
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16), Is.EqualTo((0xb, 2, 0x41)), "level c: where film 7 leaves the party");
            p.AssertFlags("film 7, and level b entered", 0x25, 0x1e);
            Assert.That(p.Count(0x6e), Is.EqualTo(1), "level c: film 7 gives item 6e");
            p.Stow();
            Assert.That(g.Here.Fixtures.Any(f => f.Type == 0x3c && f.Col >> 16 == 0xd && f.Row >> 16 == 0x1f), Is.False, "level c: the door fixture of level b is gone");

            p.Go(0x15, 32, 17, 180);
            int[] shown = p.TalkCounting(0x32, new[] { 0, -1 });
            Assert.That(shown[0], Is.EqualTo(p.Flag(0x19) && !p.Flag(4) && !p.Flag(0xf) ? 2 : 1), "level c: with 25 the figure 32 has its last answers");
            Assert.That(g.Level, Is.EqualTo(0x15), "level c: with 25 the figure 32 sends nobody off");
        }

        /// <summary>
        /// Level 9 with a full party, Glorianna in it: Anshelm (type 0x31) joins in her place (quest flags 0xa, 0x23; hers 4
        /// cleared, 0x19 set), the figure of type 0x33 gives the relic 0x76 (0x2d); both have left the level. Glorianna does not
        /// go back to level 0x15, and the figure of type 0x32 there has an answer about her (0x19 with 0x25).
        /// </summary>
        public static void Level9Relic(StrahdPlayer p)
        {
            p.Section = "level 9";
            p.Needs(new[] { 0x25 }, null, new[] { "FHALKEN", "GLORIANNA" });
            p.Go(9, 22, 69, 180);
            p.AssertHere("before anything", 0x31, 0x33);
            Assert.That(p.Join(0x31, new[] { 0, 0 }, "ANSHELM", "GLORIANNA"), Is.EqualTo("GLORIANNA"), "level 9: she makes room for him");
            p.AssertFlags("Anshelm joins, Glorianna leaves", 0xa, 0x23, 0x19);
            p.AssertNotFlags("Glorianna leaves alive", 4, 0xf);
            p.TalkCounting(0x33, new[] { 0, 0, 1, -1 });
            p.AssertFlags("the conversation with 33", 0x2d);
            Assert.That(p.Count(0x76), Is.EqualTo(1), "level 9: the relic 76 is given");
            p.SetHour(13);
            p.AssertGone("with a, 23 and 2d", 0x31, 0x33);

            p.Go(0x15, 32, 17, 180);
            p.AssertGone("with 19", 0x2d);
            Assert.That(p.TalkCounting(0x32, new[] { 1, -1 })[0], Is.EqualTo(2), "level 9: 32 has an answer about Glorianna with 19");
        }

        /// <summary>
        /// Level 0x14 with the relic 0x76: Glorianna (type 0x43, there with 0x19) joins again in Anshelm's place (4; his 0xa
        /// cleared), the figure of type 0x25 reads the relic (0x1f, 0x39) and has only its last answer afterwards. Anshelm waits
        /// in level 0x18 (type 0x44, there with 0x23) and joins again (0xa) in Fhalken's place (0xd cleared, 0xe).
        /// </summary>
        public static void CompanionsFoundAgain(StrahdPlayer p)
        {
            p.Section = "companions found again";
            p.Needs(new[] { 0x25, 0x19, 0x23, 0x2d }, new[] { 0x76 }, new[] { "FHALKEN", "ANSHELM" });
            p.Go(0x14, 5, 26, 0);
            p.AssertHere("with 19", 0x43);
            p.Join(0x43, new[] { 0, 0 }, "GLORIANNA", "ANSHELM");
            p.AssertFlags("Glorianna is back", 4);
            p.AssertNotFlags("Anshelm has left", 0xa, 0x15);
            p.SetHour(13);
            p.AssertGone("with 4", 0x43);

            p.AssertNotFlags("before the relic is shown", 0x39);
            Assert.That(p.TalkCounting(0x25, new[] { 1, 0, -1 })[0], Is.EqualTo(2), "companions found again: 25 has two answers for the relic");
            p.AssertFlags("25 has seen the relic", 0x1f, 0x39);
            Assert.That(p.Has(0x76), Is.True, "companions found again: the relic stays with the party");
            Assert.That(p.TalkCounting(0x25, new[] { 0, -1 })[0], Is.EqualTo(1), "companions found again: with 1f 25 has one answer left");

            p.Go(0x15, 32, 17, 180);
            Assert.That(p.TalkCounting(0x32, new[] { 0, -1 })[0], Is.EqualTo(1), "companions found again: with 4 32 no longer asks about Glorianna");

            p.Go(0x18, 21, 56, 0);
            p.AssertHere("with 23", 0x44);
            p.Join(0x44, new[] { 0, 0 }, "ANSHELM", "FHALKEN");
            p.AssertFlags("Anshelm is back, Fhalken has gone on", 0xa, 0xe);
            p.AssertNotFlags("Fhalken has left", 0xd);
            p.SetHour(14);
            p.AssertGone("with a", 0x44);
        }

        /// <summary>
        /// Level 0xa, the companions there: Fhalken (type 0x28, there with 0xe) joins again in Anshelm's place, Tatian (type
        /// 0x26; quest flag 0x1a after the first conversation, which the second reads) in Glorianna's (8), and Velika (type 0x45,
        /// there with 0x1c) in Fhalken's (5). None of them is left in the level.
        /// </summary>
        public static void TownCompanions(StrahdPlayer p)
        {
            p.Section = "level a, companions";
            p.Needs(new[] { 0x1c, 0xe }, null, new[] { "ANSHELM", "GLORIANNA" });
            p.Go(0xa, 93, 71, 180);
            p.AssertHere("with e and 1c", 0x28, 0x26, 0x45);
            p.Join(0x28, new[] { 0, 0 }, "FHALKEN", "ANSHELM");
            p.AssertFlags("Fhalken is back", 0xd);

            p.TalkCounting(0x26, new[] { -1 });
            int first = p.FirstAnswers[0];
            p.AssertFlags("26 has been met", 0x1a);
            p.TalkCounting(0x26, new[] { 0, 0, -1 });
            Assert.That(p.FirstAnswers[0], Is.Not.EqualTo(first), "level a, companions: with 1a the conversation with 26 begins with another answer");
            p.Join(0x26, new[] { 0, 1 }, "TATIAN", "GLORIANNA");
            p.AssertFlags("Tatian joins", 8);

            p.TalkCounting(0x45, new[] { 0, -1 });
            p.Join(0x45, new[] { 1 }, "VELIKA", "FHALKEN");
            p.AssertFlags("Velika joins", 5);
            p.SetHour(13);
            p.AssertGone("with 8, 5 and Tatian's 1a", 0x26, 0x45);
            p.AssertHere("Fhalken given up again", 0x28);
        }

        /// <summary>
        /// Level 0xa, the figure of type 0x46 (there with quest flag 0x1d): one answer for 0x54, and one while 0x56 is set and
        /// 0x57 is not, the flags of the cells (14, 31) and (14, 26) of level 1. The figure of type 0x38 only talks.
        /// </summary>
        public static void TownTalk(StrahdPlayer p)
        {
            p.Section = "level a, talk";
            p.Needs(new[] { 0x1d, 0x54 });
            void Hear(string when)
            {
                p.Go(0xa, 35, 61, 180);
                p.AssertHere("with 1d", 0x46);
                int answers = 2 + (p.Flag(0x54) ? 1 : 0) + (p.Flag(0x56) && !p.Flag(0x57) ? 1 : 0);
                Assert.That(p.TalkCounting(0x46, new[] { 0, answers - 1, -1 })[0], Is.EqualTo(answers), $"level a, talk: the answers of 46 {when}");
            }
            Hear("at first");
            if (!p.Flag(0x56))
            {
                p.Walk(1, 14, 31);
                p.AssertFlags("the cell (14, 31) of level 1", 0x56);
                Hear("with 56");
            }
            if (!p.Flag(0x57))
            {
                p.Walk(1, 14, 26);
                p.AssertFlags("the cell (14, 26) of level 1", 0x57);
                Hear("with 57");
            }
            p.Go(0xa, 105, 24, 180);
            p.TalkCounting(0x38, new[] { 0, 0, 1, -1 });
        }

        /// <summary>
        /// Level 0xa: the story events of the ways between the houses (once each: their own flags), and the relic 0x77 with story
        /// event 0x3c.
        /// </summary>
        public static void TownRelic(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "level a, relic";
            p.MakeRoom(3);
            p.Go(0xa, 40, 82, 0);
            foreach (var (col, row, e, remarks) in new[]
            {
                (7, 84, 76, new[] { 109, 110, 111, 112 }), (16, 79, 98, new[] { 111, 112 }), (51, 55, 96, new[] { 110, 111, 112 }), (80, 22, 97, new[] { 111, 112 }),
            })
            {
                bool first = !p.Flag(0x80 + e);
                int m = p.Mark;
                p.Walk(col, row);
                if (first) Assert.That(p.Said(m).Intersect(remarks).Count(), Is.EqualTo(1), $"level a, relic: story event {e} on ({col}, {row})");
                p.AssertFlags($"story event {e}", 0x80 + e);
                m = p.Mark;
                p.Walk(col, row);
                Assert.That(p.Said(m), Is.Empty, $"level a, relic: story event {e} only once");
            }
            bool said = !p.Flag(0xac) && (StrahdParty.FindByCondition(g, 27) != -1 || StrahdParty.FindByCondition(g, 0) != -1);
            int mark = p.Mark;
            p.Walk(43, 82);
            if (said) p.AssertSaid(mark, "story event 2c", 72, 73);

            said = StrahdParty.FindByCondition(g, 30) != -1;
            mark = p.Mark;
            p.Take(0x77);
            Assert.That(p.Has(0x77), Is.True, "level a, relic: the relic 77 is with the party");
            Assert.That(p.Said(mark), Is.EqualTo(p.Flag(0x4a) ? new[] { 95 } : said ? new[] { 94 } : new int[0]), "level a, relic: story event 3c");
        }

        /// <summary>
        /// The figure of type 0x41 in level 0xa: its answers give the map 0x126 (quest flag 0x38), and it then asks no more. The
        /// pick 0x65, used on the marked ground of level 0xb (0x40; its cell (3, 121) has a remark for 0x38), brings up the key
        /// 0x71. The switch (93, 8) of level 0xa opens the way to the exit to level 7, where the key opens the door to the figure
        /// of type 0x21 (story event 0x30), and that figure, struck down, its wall. Item 0xa0 from there goes to the figure of type
        /// 0x41 (0x3f): the wall at (73, 113) is gone and the way to item 0x9e (story event 0x36) open.
        /// </summary>
        public static void TheWallOpens(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "the wall opens";
            p.MakeRoom(6);
            p.Go(0xa, 70, 116, 180);
            p.TalkCounting(0x41, new[] { 1, 0, 0, 0 });
            p.AssertFlags("the first conversation with 41", 0x38);
            Assert.That(p.Count(0x126), Is.EqualTo(1), "the wall opens: the map is given");
            p.UseOnce(0x126);
            p.TalkCounting(0x41, new int[0]);
            Assert.That(p.Count(0x126), Is.EqualTo(1), "the wall opens: with 38 41 gives no second map and has no answers");
            Assert.That(p.Flag(0x3f) || p.WayTo(78, 113), Is.False, "the wall opens: no way to item 9e yet");

            p.Take(0x65);
            bool first = !p.Flag(0xbb);
            int mark = p.Mark;
            p.Walk(0xb, 3, 121);
            if (first) p.AssertSaid(mark, "story event 3b with 38", 93);
            if (!p.Flag(0x40))
            {
                p.Go(0xb, 3, 120, 180);
                p.UseOnce(0x65);
                p.AssertFlags("the pick 65 used on the marked ground of level b", 0x40);
                p.Take(0x71);
            }

            p.Go(0xa, 93, 10, 180);
            p.StrikeDownAt(0x18, 93, 9);
            p.Flip(93, 8);
            p.Leave(7);
            Assert.That((g.PartyX >> 16, g.PartyY >> 16), Is.EqualTo((40, 40)), "the wall opens: the arrival in level 7");
            p.Unlock(41, 37, 0x71);
            p.FramesUntil(() => g.Here.Objects.DoorState(40, 36) == 0, 200, "the door (40, 36) opens for the lock");
            mark = p.Mark;
            p.Walk(40, 35);
            p.AssertSaid(mark, "story event 30", 81);
            p.StrikeDownAt(0x21, 40, 34);
            Assert.That(g.Here.Data.WordAt(33 * g.Here.Data.Width + 40) & 0x3f, Is.EqualTo(0), "the wall opens: the figure 21 leaves its wall open");
            p.Take(0xa0);
            p.Leave(0xa);

            Assert.That(p.TalkCounting(0x41, new[] { -1 }), Is.EqualTo(new[] { 0 }), "the wall opens: 41 takes the item and leaves an empty menu");
            p.AssertFlags("41 has item a0", 0x3f);
            Assert.That(p.Has(0xa0), Is.False, "the wall opens: 41 takes item a0");
            Assert.That(p.WayTo(78, 113), Is.True, "the wall opens: the way to item 9e is open");
            p.Walk(73, 113);
            mark = p.Mark;
            bool said = StrahdParty.FindByCondition(g, 25) != -1 || StrahdParty.FindByCondition(g, 26) != -1 || StrahdParty.FindByCondition(g, 27) != -1;
            p.Take(0x9e);
            if (said) p.AssertSaid(mark, "story event 36", 87);
        }

        /// <summary>
        /// The figure of type 0x36 in level 0xa (there, with those of type 0x47, for quest flag 0x39) brings the party to level 6
        /// (0x26), only once. Leaving without all fifteen pieces 0x75 has its remark and opens the door fixture at (49, 94) of level
        /// 0xa. The figure of type 0x34 gives 0x72 and 0x7a once (0x42); at the end of its conversation (0x2f) it leaves with 0x36.
        /// The first piece has the remark for 0x4d; with all fifteen the way out is free (0xd1), and level 0xa has the remark for item 0x72.
        /// </summary>
        public static void FifteenPieces(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "level 6";
            p.Needs(new[] { 0x39, 0x4d });
            p.MakeRoom(18);
            int mark = p.Mark;
            bool first = !p.Flag(0xc2);
            p.Walk(0xa, 49, 95);
            if (first) p.AssertSaid(mark, "story event 42 before the hidden door", 101);
            Assert.That(p.HiddenDoorShut(49, 94), Is.True, "level 6: the hidden door of level a is shut");
            p.Go(0xa, 107, 111, 180);
            p.AssertHere("with 39", 0x36, 0x47);
            p.TalkCounting(0x36, new[] { 0, 0 });
            p.AssertFlags("36 brings the party over", 0x26);
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16), Is.EqualTo((6, 0x3c, 4)), "level 6: where 36 brings the party");
            Assert.That(p.TalkCounting(0x36, new[] { 0, -1 }), Is.EqualTo(new[] { 1, 1 }), "level 6: with 26 the figure 36 has one answer");
            Assert.That((g.Level, g.PartyX >> 16, g.PartyY >> 16), Is.Not.EqualTo((6, 0x3c, 4)), "level 6: with 26 it brings nobody anywhere");

            mark = p.Mark;
            p.Leave(0xa);
            p.AssertSaid(mark, "leaving without the pieces", 118);
            p.AssertNotFlags("without the pieces", 0xd1);
            Assert.That(p.HiddenDoorShut(49, 94), Is.False, "level 6: the way back opens the hidden door of level a");
            p.Walk(49, 94);

            p.Go(6, 60, 4, 180);
            mark = p.Mark;
            p.TalkCounting(0x34, new[] { 0, 1, 2, -1 });
            p.AssertFlags("the first conversation with 34", 0x42);
            p.AssertNotFlags("34 not heard out", 0x2f);
            p.AssertSaid(mark, "story event 16 while 2f is clear", 44);
            Assert.That((p.Count(0x72), p.Count(0x7a)), Is.EqualTo((1, 1)), "level 6: the items 72 and 7a are given");
            p.TalkCounting(0x34, new[] { 0, 1, 2, 1, 1 });
            Assert.That((p.Count(0x72), p.Count(0x7a)), Is.EqualTo((1, 1)), "level 6: with 42 they are not given again");
            p.AssertFlags("34 heard out", 0x2f);
            p.SetHour(13);
            p.AssertGone("with 2f", 0x34, 0x36);

            first = !p.Flag(0xa9);
            mark = p.Mark;
            p.Take(0x75);
            if (first) p.AssertSaid(mark, "story event 29 with 4d", 68);
            p.TakeAll(0x75);
            Assert.That(p.Count(0x75), Is.EqualTo(15), "level 6: all fifteen pieces");
            mark = p.Mark;
            p.Leave(0xa);
            p.AssertFlags("with the pieces", 0xd1);
            Assert.That(p.Said(mark), Does.Not.Contain(118), "level 6: with the pieces nobody misses anything");
            p.AssertGone("with 2f", 0x36, 0x47);
            first = !p.Flag(0xd0);
            mark = p.Mark;
            p.Walk(43, 98);
            if (first) p.AssertSaid(mark, "story event 50 with item 72", 117);
        }

        /// <summary>
        /// Level 0x14, after level 0xb was entered (0x1e): the figure of type 0x42 takes the fifteen pieces for item 0x7b (quest
        /// flag 0x4d; 0x4e, gone again after the conversation, with story event 0x4b for 0x4f) and shows film 1 (0x2b), which its
        /// next conversation leaves out. The figure of type 0x24 in level 0x19 has gone with 0x1e.
        /// </summary>
        public static void PiecesPaid(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "level 14, the pieces";
            p.Needs(new[] { 0x1e }, new[] { 0x75 });
            if (p.Alone)
            {
                p.MakeRoom(15);
                while (p.Count(0x75) < 15) { g.SetHeldItem(0x75, 1); p.Stow(); }
                g.SetQuestFlag(0x4f);       // a letter read elsewhere; without it 4e has no reader
            }
            p.Go(0x19, 31, 14, 180);
            p.AssertGone("with 1e", 0x24);
            p.Go(0x14, 12, 11, 180);
            p.AssertHere("with 1e", 0x42);
            bool remark = p.Flag(0x4f) && !p.Flag(0xcb);
            int mark = p.Mark;
            Assert.That(p.TalkCounting(0x42, new[] { 0, 0, 0, 0, 0 }), Is.EqualTo(new[] { 1, 2, 2, 1, 2 }), "level 14, the pieces: 42 has an answer for all fifteen");
            Assert.That((p.Count(0x75), p.Count(0x7b)), Is.EqualTo((0, 1)), "level 14, the pieces: the pieces for item 7b");
            Assert.That(p.Events.Skip(mark).Any(e => e.Kind == GameEventKind.Scene && e.Value == 1), Is.True, "level 14, the pieces: film 1 plays");
            p.AssertFlags("film 1", 0x2b, 0x4d);
            p.AssertNotFlags("after the conversation", 0x4e);
            if (remark) p.AssertSaid(mark, "story event 4b for 4e with 4f", 108);
            Assert.That(p.TalkCounting(0x42, new[] { 0, -1 }), Is.EqualTo(new[] { 1, 1 }), "level 14, the pieces: with 2b film 1 is no longer offered");
        }

        /// <summary>Level 0xe: the key 0x98 of level 0xc opens the way to the relic 0x8b, with story event 0x38, whose remark reads quest flags 0x2b and 0x4a.</summary>
        public static void RelicOfLevelE(StrahdPlayer p)
        {
            var g = p.G;
            p.Section = "level e";
            p.Needs(new[] { 0x2b }, new[] { 0x98 });
            p.MakeRoom(3);
            p.Go(0xe, 15, 18, 90);
            p.Unlock(14, 18, 0x98);
            Assert.That(g.Here.Data.WordAt(17 * g.Here.Data.Width + 15) & 0x3f, Is.EqualTo(0), "level e: the lock takes the wall (15, 17) away");
            int mark = p.Mark;
            p.Take(0x8b);
            Assert.That(p.Has(0x8b), Is.True, "level e: the relic 8b is with the party");
            p.AssertSaid(mark, "story event 38", p.Flag(0x4a) ? 90 : 89);
        }

        // ---- other ways, not part of the row above

        /// <summary>
        /// Level 0x14 without Irmgarde met: the figure of type 0x30 is there and talks; with quest flag 0x45, set by a
        /// conversation with her that ends without her joining, it is gone.
        /// </summary>
        public static void WithoutIrmgarde(StrahdPlayer p)
        {
            p.Section = "without Irmgarde";
            p.Go(0x14, 7, 12, 90);
            p.AssertHere("before 45", 0x30);
            p.TalkCounting(0x30, new[] { 0, 1, -1 });
            p.Go(0x18, 25, 6, 180);
            p.TalkCounting(0x52, new[] { 0, -1 });
            p.AssertFlags("met", 0x45);
            p.AssertNotFlags("not joined", 9, 0x50);
            p.SetHour(13);
            p.AssertHere("without 9", 0x52);
            p.Go(0x14, 7, 12, 90);
            p.AssertGone("with 45", 0x30);
        }

        /// <summary>Level 0x19: Velika (type 0x3f) joins at once (quest flag 5): she is in neither level 0x19 nor level 0xa.</summary>
        public static void VelikaAtOnce(StrahdPlayer p)
        {
            p.Section = "Velika at once";
            p.Go(0x19, 10, 8, 180);
            p.Join(0x3f, new[] { 0, 0, 1 }, "VELIKA", "FHALKEN");
            p.AssertFlags("Velika joins", 5);
            p.AssertNotFlags("not sent on", 0x1c);
            p.SetHour(13);
            p.AssertGone("with 5", 0x3f);
            p.Go(0xa, 81, 105, 180);
            p.AssertGone("with 5", 0x45);
        }
    }
}
