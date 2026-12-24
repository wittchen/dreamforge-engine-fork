// SPDX-License-Identifier: GPL-3.0-only
// The rest (Simulation/Rest/RestRules, Rest; Simulation/Screens/ConfirmDialog) against revenloft-re's templates
// tests/game/party/t_rest2.c (the rules, rest2.txt) and t_rest1.c (the rest's sequence, rest1.txt), commit 10017b3. Then
// the fixed B035 (b), B036 and DF-E42 to DF-E46, the healing, the relearning with an open spell panel, Escape, and the
// quick start's refused rest.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Spells
{
    public class RestTests
    {
        static SpellTables T => StrahdSpells.Tables;
        const int ScanEscape = 1, ScanA = 0x1e;
        const int Cleric = ItemRules.ClassCleric, Mage = ItemRules.ClassMage, Paladin = ItemRules.ClassPaladin;
        const int CasterPriest = 1, CasterMage = 2, CasterPaladin = 4;
        const int Poisoned = CombatRules.StatusPoisoned, Diseased = CombatRules.StatusDiseased, Dead = CombatRules.StatusDead, Gone = ItemRules.StatusGone;

        // The templates' healthy_party: classes -1, hit points 20 + k at their maximum, level 4, names A to D, books all
        // 0 (known, nothing memorised); no sky, game clock 1000, two o'clock and 100 units. The test world's level 3 is
        // open, its figures far outside the map.
        static GameState Healthy()
        {
            var g = TestWorld.New();
            g.Spells = T;
            g.Here.Data.Header.Sky = ViewLayout.NoSky;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                var c = g.Party[k] = new Character { Name = ((char)('A' + k)).ToString(), HitPoints = 20 + k, MaxHitPoints = 20 + k };
                for (int i = 0; i < 3; i++) c.ClassIds[i] = -1;
                c.Levels[0] = 4;
                for (int i = 0; i < c.Items.Length; i++) c.Items[i] = -1;
                Array.Clear(c.MageSpells, 0, c.MageSpells.Length);
                Array.Clear(c.PriestSpells, 0, c.PriestSpells.Length);
            }
            g.Clock.GameClock = 1000;
            g.Clock.TimeOfDay = 0x20000 + 100;
            return g;
        }

        static void Cell(byte[] book, Character c, int level, int index, int memorised, int left) => book[SpellBooks.At(c, level, index)] = SpellBooks.Cell(memorised, left);

        // ------------------------------------------------------------------ the rules (t_rest2.c)

        public sealed class Rest2
        {
            public readonly int Case, End, Minute, Clock, TimeOfDay, Keys, Answers;
            public readonly int[] Left, Hp, Status;
            public Rest2(int k, int end, int minute, int clock, int tod, int keys, int answers, int[] left, int[] hp, int[] status)
            {
                Case = k; End = end; Minute = minute; Clock = clock; TimeOfDay = tod; Keys = keys; Answers = answers; Left = left; Hp = hp; Status = status;
            }
            public override string ToString() => "rest." + Case;
        }

        // rest2.txt's readable values of the cases whose fakes the real rules match: no cure is cast (the template's cure
        // heals a fixed bonus where the real one rolls dice), and only members the template's member_has_class fake calls
        // paladins are paladins. The time of day is the template's with its hour kept to 0 to 23, as the real sky update
        // keeps it (the template's fake does not). Cases 3, 5, 23 and 28 follow the fixed DF-E42, DF-E43 and DF-E44
        // (Thomas, 18.12.2026), derived by hand from the template's run: the template's damage fake leaves its poisoned or
        // diseased member at 1 hit point (here it marks it dead as well, since only the dead leave the counts, DF-E721, which
        // is the 0x4000 in the status of 3, 5, 6, 23 and 28), so the original took that member off the hurt count again each step (3 and 5
        // ended at once when the count reached 0 while another member was still hurt, 23 and 28 ended with -12 and -119);
        // now each member leaves it once, so 3 and 5 rest until Escape after the sixth step. In 23 the dying mage (first
        // class slot) leaves its 2 missing uses and the dying cleric the priest count once, so every count is 0 after the
        // first step and the rest ends; in 28 only the hurt count changes (1: the mage at 3 hit points).
        static readonly Rest2[] Rest2Cases =
        {
            new Rest2(0, 0, 0, 1000, 0x20064, 0, 0, new[] { 0, 0, 0, 0 }, new[] { 20, 21, 22, 23 }, new[] { 0x0, 0x0, 0x0, 0x0 }),
            new Rest2(2, 0, 1510, 1631800, 0x32f62, 151, 0, new[] { 2, 0, 0, 0 }, new[] { 8, 6, 22, 23 }, new[] { 0x0, 0x0, 0x0, 0x0 }),
            new Rest2(3, 0, 60, 65800, 0x30090, 6, 1, new[] { 1, 0, 0, 0 }, new[] { 9, 1, 22, 23 }, new[] { 0x0, 0x4800, 0x0, 0x0 }),
            new Rest2(4, 2, 10, 11800, 0x22b16, 0, 1, new[] { 2, 0, 0, 0 }, new[] { 9, 2, 22, 23 }, new[] { 0x0, 0x800, 0x0, 0x0 }),
            new Rest2(5, 0, 60, 65800, 0x30090, 6, 1, new[] { 1, 0, 0, 0 }, new[] { 20, 21, 1, 9 }, new[] { 0x0, 0x0, 0x4400, 0x0 }),
            new Rest2(6, 2, 10, 11800, 0x22b16, 0, 1, new[] { 1, 0, 0, 0 }, new[] { 20, 21, 1, 9 }, new[] { 0x0, 0x0, 0x4400, 0x0 }),
            new Rest2(8, 0, 40, 44200, 0x2ab2c, 4, 1, new[] { 2, 0, 0, 0 }, new[] { 20, 6, 22, 8 }, new[] { 0x0, 0x0, 0x0, 0x0 }),
            new Rest2(13, 0, 90, 98200, 0x380a6, 9, 1, new[] { 1, 0, 0, 0 }, new[] { 11, 4, 22, 23 }, new[] { 0x800, 0x8000, 0x0, 0x0 }),
            new Rest2(14, 0, 20, 22600, 0x255c8, 2, 1, new[] { 1, 0, 1, 1 }, new[] { 20, 5, 22, 23 }, new[] { 0x0, 0x0, 0x0, 0x0 }),
            new Rest2(15, 0, 20, 22600, 0x255c8, 2, 0, new[] { 1, 0, 0, 0 }, new[] { 20, 5, 22, 23 }, new[] { 0x0, 0x0, 0x0, 0x0 }),
            new Rest2(18, 0, 20, 22600, 0x255c8, 2, 1, new[] { 1, 0, 1, 1 }, new[] { 20, 5, 22, 23 }, new[] { 0x0, 0x0, 0x0, 0x0 }),
            new Rest2(20, 1, 350, 379000, 0x7d6ba, 34, 0, new[] { 1, 0, 0, 0 }, new[] { 20, 3, 22, 23 }, new[] { 0x0, 0x0, 0x0, 0x0 }),
            new Rest2(21, 0, 1210, 1307800, 0x162e86, 121, 0, new[] { 1, 0, 0, 12 }, new[] { 20, 7, 22, 23 }, new[] { 0x0, 0x0, 0x0, 0x4000 }),
            new Rest2(22, 0, 730, 789400, 0xe2d26, 73, 0, new[] { 0, 0, 0, 2 }, new[] { 20, 21, 22, 23 }, new[] { 0x0, 0x0, 0x0, 0x4000 }),
            new Rest2(23, 0, 10, 11800, 0x22b16, 1, 2, new[] { 0, 0, 0, 3 }, new[] { 1, 1, 22, 23 }, new[] { 0x4800, 0x4400, 0x0, 0x0 }),
            new Rest2(24, 0, 5010, 5411800, 0xd8ebe, 501, 0, new[] { 1, 0, 0, 0 }, new[] { 11, 21, 3, 23 }, new[] { 0x0, 0x0, 0x4000, 0x0 }),
            new Rest2(26, 0, 110, 119800, 0x3d60a, 11, 0, new[] { 2, 0, 0, 0 }, new[] { 5, 3, 22, 23 }, new[] { 0x0, 0x0, 0x0, 0x0 }),
            new Rest2(28, 0, 1210, 1307800, 0x162e86, 121, 1, new[] { 1, 0, 0, 2 }, new[] { 1, 3, 22, 23 }, new[] { 0x4800, 0x0, 0x0, 0x0 }),
        };

        // The template's case set-ups (t_rest2.c:106-161): the party, the keys before Escape, the answers, the other keys.
        static GameState Rest2Party(int k, out int keys, out List<int> answers, out (int From, int To) other)
        {
            var g = Healthy();
            var p = g.Party;
            keys = 3;
            answers = new List<int>();
            other = (-1, -1);
            g.Random.Seed((uint)(77 + k));
            switch (k)
            {
                case 2: p[0].HitPoints = 5; p[1].HitPoints = 3; keys = 150; break;
                case 3: case 4: p[1].Status = Poisoned; p[1].HitPoints = 3; p[0].HitPoints = 9; keys = 5; answers.Add(k == 3 ? 1 : 0); break;
                case 5: case 6: p[2].Status = Diseased; p[2].HitPoints = 2; p[3].HitPoints = 9; keys = 5; answers.Add(k == 5 ? 1 : 0); break;
                case 8:
                    p[0].ClassIds[0] = Cleric; p[0].Caster = CasterPriest; p[0].Levels[0] = 3; Cell(p[0].PriestSpells, p[0], 0, 1, 3, 3);
                    p[1].HitPoints = 6; p[3].HitPoints = 8; answers.Add(0);
                    break;
                case 13: p[0].Status = Poisoned; p[1].Status = Gone; p[1].ClassIds[0] = Paladin; p[1].HitPoints = 4; keys = 8; answers.Add(1); break;
                case 14: case 15: case 16: case 17: case 18: case 19:
                {
                    byte[] c01 = { 0x0f, 0x00, 0x0f, 0x0f, 0x0f, 0x22 }, c30 = { 0x01, 0x00, 0x0f, 0x0f, 0x0f, 0x0f }, c40 = { 0x0f, 0x00, 0x0f, 0x01, 0x0f, 0x0f }, c50 = { 0x0f, 0x00, 0x0f, 0x0f, 0x01, 0x0f };
                    int v = k - 14;
                    p[0].ClassIds[0] = Cleric; p[0].Caster = CasterPriest; p[0].Levels[0] = 3; p[1].HitPoints = 5;
                    var b = p[0].PriestSpells;
                    b[1] = c01[v]; b[30] = c30[v]; b[40] = c40[v]; b[50] = c50[v];
                    keys = 1; answers.Add(0);
                    break;
                }
                case 20:
                    g.Here.Data.Header.Sky = 0; g.Here.Data.Header.RespawnTypes[0] = 0; p[1].HitPoints = 3; keys = 200;      // the wandering figure: type 0, far away, room beside the party
                    break;
                case 21:
                    p[1].ClassIds[0] = Mage; p[1].Caster = CasterMage; p[1].Levels[0] = 9; p[1].HitPoints = 7;
                    for (int i = 0; i < 3; i++) { Cell(p[1].MageSpells, p[1], i, 0, 3, 0); Cell(p[1].MageSpells, p[1], i, 4, 1, 0); }
                    Cell(p[1].MageSpells, p[1], 4, 9, 2, 5);
                    p[3].ClassIds[0] = Mage; p[3].Caster = CasterMage; p[3].Status = Dead; Cell(p[3].MageSpells, p[3], 0, 0, 2, 0); keys = 120;
                    break;
                case 22:
                    p[0].ClassIds[0] = Cleric; p[0].Caster = CasterPriest; p[0].Levels[0] = 5; Cell(p[0].PriestSpells, p[0], 1, 3, 2, 0);
                    Cell(p[0].PriestSpells, p[0], 2, 2, 1, 4);
                    p[2].ClassIds[0] = Paladin; p[2].Caster = CasterPaladin; Cell(p[2].PriestSpells, p[2], 0, 2, 1, 0);
                    p[3].Caster = CasterPriest; p[3].Status = Dead; Cell(p[3].PriestSpells, p[3], 0, 0, 1, 0); keys = 120;
                    break;
                case 23:
                    p[0].ClassIds[0] = Mage; p[0].Caster = CasterMage; Cell(p[0].MageSpells, p[0], 0, 1, 2, 0); p[0].Status = Poisoned; p[0].HitPoints = 1;
                    p[1].ClassIds[0] = Cleric; p[1].Caster = CasterPriest; Cell(p[1].PriestSpells, p[1], 0, 3, 2, 1); p[1].Status = Diseased; p[1].HitPoints = 3;
                    keys = 6; answers.Add(1); answers.Add(1);
                    break;
                case 24: p[0].HitPoints = 2; p[1].HitPoints = 20; p[2].Status = Dead; p[2].HitPoints = 3; keys = 500; break;
                case 26: p[0].HitPoints = 5; p[1].HitPoints = 3; keys = 10; other = (3, 7); break;
                case 28:
                    p[1].ClassIds[0] = Mage; p[1].Caster = CasterMage; Cell(p[1].MageSpells, p[1], 2, 3, 2, 0); p[1].HitPoints = 3;
                    p[0].Status = Poisoned; p[0].HitPoints = 1; keys = 120; answers.Add(1);
                    break;
            }
            return g;
        }

        // The template's driver (t_rest2.c rest): what the rest's sequence does around the steps, with its fakes on that
        // side: the effects' expiry does nothing, the damage leaves at least 1 hit point (a member it would kill is marked dead), the prompts are answered from
        // the case (1 when its answers are used up), Escape comes at the peek after the case's number of keys.
        static int RunRules(GameState g, RestState rs, int keys, List<int> answers, (int From, int To) other, out int peeks, out int used)
        {
            int n = 0, u = 0, end = 0;
            int Ask() => u < answers.Count ? answers[u++] : 1;
            int Peek() => ++n > keys ? 0x1b : n >= other.From && n < other.To ? 0x41 : 0;
            RestRules.Begin(g, rs);
            if (RestRules.HealPromptDue(g, rs)) rs.HealWanted = Ask();
            var req = new RestCureRequest();
            var learned = new RestLearned();
            do
            {
                if (RestRules.Finished(rs)) break;
                RestRules.StepTime(g, rs);
                if (RestRules.StepWander(g, rs) == RestRules.Monster) { end = 1; break; }
                int a;
                while ((a = RestRules.StepAffliction(g, rs)) != RestRules.NoPrompt)
                {
                    if (a == RestRules.Damage)
                    {
                        var m = g.Party[rs.Member];
                        if (m.HitPoints <= rs.Damage) m.Status |= Dead;
                        m.HitPoints = Math.Max(1, m.HitPoints - rs.Damage);
                        continue;
                    }
                    if (Ask() == 0) { end = 2; break; }
                }
                if (end != 0) break;
                if (rs.HealWanted != 0)
                    while (RestRules.HealNext(g, rs, req)) RestRules.HealCured(rs, req, Rest.CastCure(g, rs, req));
                RestRules.StepRecover(g, rs);
                if (rs.TimeUp != 0) while (RestRules.RelearnNext(g, rs, learned)) { }
            } while (Peek() != 0x1b);
            peeks = n;
            used = u;
            return end;
        }

        /// <summary>rest2.0 to rest2.28 (those the real callees match): minutes, clocks, time of day, keys, answers, the counts left, hit points and status.</summary>
        [TestCaseSource(nameof(Rest2Cases))]
        public void RulesAgainstTheTemplate(Rest2 c)
        {
            var g = Rest2Party(c.Case, out int keys, out var answers, out var other);
            var rs = new RestState();
            int end = RunRules(g, rs, keys, answers, other, out int peeks, out int used);
            Assert.That((end, rs.Minute, g.Clock.GameClock, g.Clock.TimeOfDay, peeks, used), Is.EqualTo((c.End, c.Minute, c.Clock, c.TimeOfDay, c.Keys, c.Answers)), "end, minute, clock, time of day, keys, answers");
            Assert.That(new[] { rs.HurtCount, rs.MagePending, rs.PriestPending, rs.AnyPending }, Is.EqualTo(c.Left), "hurt, mage and priest pending, any pending");
            Assert.That(g.Party.Select(m => m.HitPoints), Is.EqualTo(c.Hp), "hit points");
            Assert.That(g.Party.Select(m => m.Status), Is.EqualTo(c.Status), "status");
        }

        // ------------------------------------------------------------------ rest_count_unlearned (DF-E42, DF-E44)

        // revenloft-re's t_spells.c family tomem. pinned the original's counts over its random books: the caster slot
        // tested as a truth value and the priest count taken off per cell. Both are fixed (Thomas, 18.12.2026), so its
        // checksums no longer hold; the cases below check the fixed counts instead, through the rest itself.

        /// <summary>DF-E42: a pure mage (first class slot) who dies of poison leaves its missing uses, and the rest ends by itself.</summary>
        [Test]
        public void DfE42ADyingPureMageLeavesTheCount()
        {
            var g = Healthy();
            var p = g.Party[0];
            p.ClassIds[0] = Mage;
            p.Caster = CasterMage;
            Cell(p.MageSpells, p, 0, 0, 2, 0);
            p.Status = Poisoned;
            p.HitPoints = 1;
            RunParty(g, 100);
            Assert.That((g.MessageText, p.Status & Dead), Is.EqualTo(("RESTED 10 MINUTES", Dead)), "the mage died in the first step, nothing left to recover");
        }

        /// <summary>DF-E44: a dying fighter/cleric with three used prayer cells leaves the priest count once, and the rest ends by itself.</summary>
        [Test]
        public void DfE44ADyingPriestLeavesTheCountOnce()
        {
            var g = Healthy();
            var p = g.Party[1];
            p.ClassIds[0] = ItemRules.ClassFighter;
            p.ClassIds[1] = Cleric;
            p.Caster = CasterPriest;
            for (int i = 0; i < 3; i++) Cell(p.PriestSpells, p, 0, i, 1, 0);
            p.Status = Diseased;
            p.HitPoints = 3;
            RunParty(g, 100);
            Assert.That((g.MessageText, p.Status & Dead), Is.EqualTo(("RESTED 10 MINUTES", Dead)));
        }

        /// <summary>DF-E721: a poisoned mage at 1 hit point whom temporary ones save stays in the counts, step after step.</summary>
        [Test]
        public void AMemberSavedByTemporaryHitPointsStaysInTheCounts()
        {
            var g = Healthy();
            var p = g.Party[0];
            (p.ClassIds[0], p.Caster, p.Status, p.HitPoints, p.TempHitPoints) = (Mage, CasterMage, Poisoned, 1, 40);
            Cell(p.MageSpells, p, 0, 0, 2, 0);
            var rs = new RestState();
            RestRules.Begin(g, rs);
            for (int step = 0; step < 3; step++)
                for (int ask; (ask = RestRules.StepAffliction(g, rs)) != RestRules.NoPrompt; )
                    if (ask == RestRules.Damage) TestWorld.Run(CombatFlow.DamageMember(g, rs.Member, rs.Damage));
            Assert.That((p.TempHitPoints, rs.HurtCount, rs.MagePending), Is.EqualTo((37, 1, 2)));
        }

        /// <summary>DF-E721: a member whose death takes it from the party for good (M's owner of the figurine) leaves the counts as a dead one does.</summary>
        [Test]
        public void AMemberGoneForGoodLeavesTheCounts()
        {
            var g = Healthy();
            var p = g.Party[0];
            (p.ClassIds[0], p.Caster, p.Status, p.HitPoints) = (Mage, CasterMage, Poisoned, 1);
            Cell(p.MageSpells, p, 0, 0, 2, 0);
            var rs = new RestState();
            RestRules.Begin(g, rs);
            Assert.That(RestRules.StepAffliction(g, rs), Is.EqualTo(RestRules.Damage));
            (p.Status, p.HitPoints) = (ItemRules.StatusGone, 0);
            while (RestRules.StepAffliction(g, rs) != RestRules.NoPrompt) { }
            Assert.That((rs.HurtCount, rs.MagePending), Is.EqualTo((0, 0)));
        }

        /// <summary>DF-E722: what a spell added to a weapon ends at midnight of a rest, not in the hour after it.</summary>
        [TestCase(0x17FF00, 0)]
        [TestCase(0x000100, 2)]
        public void AWeaponsBonusEndsAtMidnight(int timeOfDay, int left)
        {
            var g = Healthy();
            g.Clock.TimeOfDay = timeOfDay;
            g.Party[0].SlotBonus[PartyInventory.SlotHand0] = 2;
            RestRules.StepTime(g, new RestState());
            Assert.That(g.Party[0].SlotBonus[PartyInventory.SlotHand0], Is.EqualTo(left));
        }

        // ------------------------------------------------------------------ the sequence (t_rest1.c)

        // Runs the rest's sequence: a question is answered by a click on its yes (1) or no (0) button, from the list (yes
        // when it is used up); Escape is pressed after the given number of steps. Returns the steps shown.
        static int RunParty(GameState g, int escapeAfter, params int[] answers)
        {
            var runner = new SequenceRunner(Rest.Party(g));
            int steps = 0, asked = 0, guard = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(r.WaitTicks, null))
            {
                if (++guard > 200000) Assert.Fail("the rest never ends");
                if (g.Screen.PageOpen)
                {
                    if (r.WaitTicks == 1 && g.Input.Buttons == 0)
                    {
                        int yes = asked < answers.Length ? answers[asked] : 1;
                        asked++;
                        g.Input.PointerRow = 0xd0;
                        g.Input.PointerCol = yes == 1 ? 0xb0 : 0x70;
                        g.Input.Buttons = 1;
                    }
                    else g.Input.Buttons = 0;
                    continue;
                }
                if (r.Kind == RequestKind.WaitInput && r.WaitTicks == T.RestStepTicks && ++steps > escapeAfter) g.Input.Key = ScanEscape;
            }
            return steps;
        }

        /// <summary>rest1 rest.0: level 0x1d east of column 0x41 refuses the rest: only the message, the clocks untouched.</summary>
        [Test]
        public void TheFixedPlaceRefuses()
        {
            var g = Healthy();
            g.Level = 0x1d;
            g.PartyX = 0x50 << 16;
            g.Clock.HourMark = 7;
            Assert.That(RunParty(g, 3), Is.EqualTo(0));
            Assert.That((g.MessageText, g.Clock.GameClock, g.Clock.HourMark), Is.EqualTo(("You cannot rest here...too many monsters about", 1000, 7)));
        }

        /// <summary>rest1 rest.1: nothing to recover: no step, "RESTED 0 MINUTES", the hour mark set to the clock.</summary>
        [Test]
        public void NothingToRecover()
        {
            var g = Healthy();
            Assert.That(RunParty(g, 3), Is.EqualTo(0));
            Assert.That((g.MessageText, g.Clock.GameClock, g.Clock.HourMark), Is.EqualTo(("RESTED 0 MINUTES", 1000, 1000)));
        }

        /// <summary>
        /// A short tap of Escape, pressed and let go within a step's frame, ends the rest after that step: the frame waits
        /// for a key (the original peeked without pause and saw every key). Run with the game state, which hands the tap
        /// to the keyboard as the original's handler would.
        /// </summary>
        [Test]
        public void ATapOfEscapeEndsTheRest()
        {
            var g = Healthy();
            g.Clock.Running = 0;            // the game menu stops the game clock
            g.Party[0].HitPoints = 5;
            var runner = new SequenceRunner(Rest.Party(g), g);
            int steps = 0;
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; )
            {
                if (++steps > 1000) Assert.Fail("the tap was not seen");
                r = steps == 3 ? runner.Advance(0, new[] { InputEvent.KeyDown(ScanEscape), InputEvent.KeyUp(ScanEscape) }) : runner.Advance(r.WaitTicks, null);
            }
            Assert.That((g.MessageText, g.Clock.GameClock), Is.EqualTo(("RESTED 30 MINUTES", 1000 + 30 * ClockState.TicksPerHour)));
        }

        /// <summary>rest1 rest.20 through the rest's sequence: under a sky the wandering figure comes after 350 minutes and ends the rest without a message, the hour mark set to the clock.</summary>
        [Test]
        public void TheWanderingFigureEndsTheRest()
        {
            var g = Rest2Party(20, out _, out _, out _);
            g.MessageText = "before";
            RunParty(g, 1000);
            var m = g.Here.Monsters[0];
            Assert.That((g.MessageText, g.Clock.GameClock, g.Clock.HourMark, m.Row, m.Ai), Is.EqualTo(("before", 379000, 379000, g.PartyY + 0x10000, 1)));
        }

        /// <summary>rest1 rest.4: a poisoned member, the player does not go on: the rest ends after the first step without a message, the hour mark set.</summary>
        [Test]
        public void NoToThePoisonPromptEndsTheRest()
        {
            var g = Healthy();
            g.Party[1].Status = Poisoned;
            g.Party[1].HitPoints = 3;
            g.Party[0].HitPoints = 9;
            g.MessageText = "before";
            RunParty(g, 5, 0);
            Assert.That((g.MessageText, g.Clock.GameClock, g.Clock.HourMark, g.Party[1].HitPoints, g.Screen.PageOpen), Is.EqualTo(("before", 11800, 11800, 2, false)));
        }

        /// <summary>
        /// The question draws its 228 tiles from the game's random numbers (rest1 rest.7: with the template's seed 84 the
        /// first fill tiles are pictures 0, 1, 2, 3, 2, 2, 1), answers 1 for the right button, 0 for the left one, ignores
        /// clicks elsewhere and closes.
        /// </summary>
        [Test]
        public void TheQuestion()
        {
            var seeded = new Core.OriginalRandom(84);
            Assert.That(Enumerable.Range(0, 7).Select(_ => (int)((uint)seeded.Next() * 4 >> 15)), Is.EqualTo(new[] { 0, 1, 2, 3, 2, 2, 1 }), "the template's first tiles");
            foreach (var (row, col, expected) in new[] { (0xd0, 0xb0, 1), (0xd0, 0x70, 0) })
            {
                var g = Healthy();
                g.Random.Seed(84);
                var answer = new Out<int> { Value = -1 };
                var runner = new SequenceRunner(ConfirmDialog.Ask(g, "?", answer));
                int presses = 0;
                for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(r.WaitTicks, null))
                {
                    if (r.WaitTicks != 1 || g.Input.Buttons != 0) { g.Input.Buttons = 0; continue; }
                    presses++;
                    Assert.That(g.Input.Asked, Is.EqualTo(PointerQuestion.Place), "mouse look frees the pointer for it");
                    (g.Input.PointerRow, g.Input.PointerCol) = presses == 1 ? (0x90, col) : presses == 2 ? (row, 0xa0) : (row, col);    // above the buttons, between them, then on one
                    g.Input.Buttons = 1;
                }
                Assert.That(g.Input.Asked, Is.EqualTo(PointerQuestion.None));
                var after = new Core.OriginalRandom(84);
                for (int i = 0; i < 228; i++) after.Next();
                Assert.That((answer.Value, presses, g.Screen.PageOpen, g.Random.Next()), Is.EqualTo((expected, 3, false, after.Next())), "answer, clicks, closed, the numbers drawn");
            }
        }

        // ------------------------------------------------------------------ the fixes and the rest's paths

        /// <summary>
        /// B035 (b): a priest with Cure Serious memorised but not Cure Light is asked (the original tested Cure Light again)
        /// and, with yes, casts Cure Serious on the hurt member; its prayers count as used from rest minute 250 and come
        /// back at the end of the eight hours, each announced.
        /// </summary>
        [Test]
        public void B035ThePriestWithoutCureLightIsAsked()
        {
            var g = Healthy();
            var p = g.Party[0];
            p.ClassIds[0] = Cleric;
            p.Caster = CasterPriest;
            Assert.That(RestRules.PriestCell(g, p, T.CureSerious, out int row, out int index), Is.True);
            Cell(p.PriestSpells, p, row, index, 1, 1);
            g.Party[2].HitPoints = 21;
            RunParty(g, 1000, 1);
            Assert.That((g.Party[2].HitPoints, SpellBooks.Left(p.PriestSpells[SpellBooks.At(p, row, index)]), g.Clock.GameClock - 1000),
                        Is.EqualTo((22, 1, 480 * ClockState.TicksPerHour)), "cured, the cast back after 8 hours (DF-E25: an hour of clock a minute)");
            Assert.That(g.MessageText, Is.EqualTo("RESTED 8 HOURS 0 MINUTES"));
        }

        /// <summary>
        /// The healing: a cleric's two Cure Light casts heal the two members one point below their maximum (any roll heals
        /// one point), the hurt count reaches 0, the relearn timer is armed once; the step frames and the one announcement
        /// "A LEARNED " + the name stand as decided, the announcement drawn in the message line while it stands (hud_msg_draw:
        /// the main loop, which draws posted messages, does not run during the rest).
        /// </summary>
        [Test]
        public void TheClericHealsAndRelearns()
        {
            var g = Healthy();
            var p = g.Party[0];
            p.ClassIds[0] = Cleric;
            p.Caster = CasterPriest;
            RestRules.PriestCell(g, p, T.CureLight, out int row, out int index);
            Cell(p.PriestSpells, p, row, index, 2, 2);
            g.Party[1].HitPoints = 20;
            g.Party[3].HitPoints = 22;
            var frames = new List<int>();
            var runner = new SequenceRunner(Rest.Party(g));
            var texts = new List<string>();
            var pending = new List<int>();
            for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(r.WaitTicks, null))
            {
                if (g.Screen.PageOpen)
                {
                    if (r.WaitTicks == 1 && g.Input.Buttons == 0) { g.Input.PointerRow = 0xd0; g.Input.PointerCol = 0xb0; g.Input.Buttons = 1; }
                    else g.Input.Buttons = 0;
                    continue;
                }
                if (r.Kind != RequestKind.WaitInput) continue;
                frames.Add(r.WaitTicks);
                if (r.WaitTicks == T.RestLearnedTicks)
                {
                    texts.Add(g.MessageText);
                    pending.Add(g.MessagePending);
                }
            }
            Assert.That((g.Party[1].HitPoints, g.Party[3].HitPoints, SpellBooks.Left(p.PriestSpells[SpellBooks.At(p, row, index)])), Is.EqualTo((21, 23, 2)), "healed, the casts back");
            Assert.That(texts, Is.EqualTo(new[] { "A LEARNED " }), "one announcement (no names without the game's strings)");
            Assert.That(pending, Is.EqualTo(new[] { 0 }), "the announcement is drawn in the message line while it stands, not left pending");
            Assert.That((frames.Count(t => t == T.RestStepTicks), frames.Count(t => t == T.RestLearnedTicks)), Is.EqualTo((48, 1)), "a frame each of the 48 steps, one standing announcement");
            Assert.That(g.MessageText, Is.EqualTo("RESTED 8 HOURS 0 MINUTES"));
        }

        /// <summary>
        /// DF-E43: a poisoned member at full hit points is healed twice by the cleric's two Cure Light casts and later dies
        /// of the poison; it leaves the hurt count once, so the rest ends when the cleric's prayers are back, after 8 hours.
        /// </summary>
        [Test]
        public void DfE43AMemberLeavesTheHurtCountOnce()
        {
            var g = Healthy();
            var a = g.Party[0];
            a.ClassIds[0] = Cleric;
            a.Caster = CasterPriest;
            RestRules.PriestCell(g, a, T.CureLight, out int row, out int index);
            Cell(a.PriestSpells, a, row, index, 2, 2);
            g.Party[1].Status = Poisoned;
            RunParty(g, 1000, 1, 1);
            Assert.That((g.MessageText, g.Party[1].Status & Dead), Is.EqualTo(("RESTED 8 HOURS 0 MINUTES", Dead)));
        }

        /// <summary>The relearning with the mage's spell panel open: at the end the panel is drawn again with the casts back.</summary>
        [Test]
        public void AnOpenPanelIsRebuilt()
        {
            var g = Healthy();
            var p = g.Party[1];
            p.ClassIds[0] = Mage;
            p.Caster = CasterMage;
            Cell(p.MageSpells, p, 0, 0, 2, 0);
            g.SpellPanelOpen[0] = SpellPanels.Drawn;
            g.SpellPanelMember[0] = 1;
            RunParty(g, 1000);
            Assert.That((g.SpellPanelOpen[0], g.SpellPanelLines[0].Count, SpellBooks.Left(p.MageSpells[0])), Is.EqualTo((SpellPanels.Redraw, 2, 2)));
            Assert.That(g.MessageText, Is.EqualTo("RESTED 8 HOURS 10 MINUTES"), "one use a step: the second at minute 490");
        }

        /// <summary>
        /// B036: with the cells below and above the party walled, the wandering figure stands left of the party on the
        /// party's row (the original put the party's row into the figure's column).
        /// </summary>
        [Test]
        public void B036TheWanderingFigureStandsBesideTheParty()
        {
            var g = TestWorld.New(lv =>
            {
                TestWorld.SetWord(lv, 10, 1, 1);
                TestWorld.SetWord(lv, 8, 1, 1);
            });
            g.Here.Data.Header.RespawnTypes[0] = 2;
            Assert.That(Rest.WanderingMonster(g), Is.True);
            var m = g.Here.Monsters[2];
            Assert.That((m.Row, m.Col, m.Ai), Is.EqualTo((g.PartyY, g.PartyX - 0x10000, 1)));
            Assert.That(m.Cell, Is.EqualTo((g.PartyY >> 16) * TestWorld.W + (g.PartyX >> 16) - 1), "DF-E46: the cell index goes with the figure");
        }

        /// <summary>
        /// DF-E45: with step movement on, a hostile figure off the eight whole-cell lines from the party still keeps the
        /// space from being enclosed: the rays step as in free movement.
        /// </summary>
        [Test]
        public void DfE45StepMovementDoesNotEncloseTheRoom()
        {
            var g = TestWorld.New();
            g.MonsterTypes[0].Radius = 0x8000;
            var m = g.Here.Monsters[0];
            m.Row = TestWorld.Fx(6, 0x8000);            // three rows up and two columns right of the party: on none of the eight lines
            m.Col = TestWorld.Fx(3, 0x8000);
            g.StepMovement = true;
            Assert.That(Rest.AreaEnclosed(g), Is.False);
        }

        /// <summary>While a living figure is about, unseen and far, one beside the party forbids the rest as long as it lives; its body (M leaves the dead lying) does not.</summary>
        [Test]
        public void ABodyBesideThePartyDoesNotForbidTheRest()
        {
            var g = TestWorld.New();
            g.Spells = StrahdSpells.Tables;
            g.MonsterTypes[0].Radius = 0x8000;
            foreach (var m in g.Here.Monsters) m.Absent = true;
            var far = g.Here.Monsters[0];
            (far.Row, far.Col, far.Type, far.Absent, far.Cell) = (TestWorld.Fx(6, 0x8000), TestWorld.Fx(3, 0x8000), 0, false, ushort.MaxValue);      // a cell nobody has seen
            var near = g.Here.Monsters[1];
            (near.Row, near.Col, near.Type, near.Absent) = (g.PartyY, g.PartyX, 0, false);
            near.Cell = (ushort)((near.Row >> 16) * g.Here.Data.Width + (near.Col >> 16));
            g.Here.Data.SetWordAt(near.Cell, g.Here.Data.WordAt(near.Cell) | 0x40);
            bool living = Rest.Blocked(g);
            near.Dead = true;
            Assert.That((living, Rest.Blocked(g), Rest.AreaEnclosed(g)), Is.EqualTo((true, false, false)));
        }

        /// <summary>A figure that fits nowhere goes back; one in view or too near does not come.</summary>
        [Test]
        public void AWanderingFigureThatDoesNotFitStays()
        {
            var g = TestWorld.New(lv =>
            {
                foreach (var (r, c) in new[] { (10, 1), (8, 1), (9, 0), (9, 2) }) TestWorld.SetWord(lv, r, c, 1);
            });
            g.Here.Data.Header.RespawnTypes[0] = 2;
            var m = g.Here.Monsters[2];
            int row = m.Row, col = m.Col;
            Assert.That((Rest.WanderingMonster(g), m.Row, m.Col, m.Ai), Is.EqualTo((false, row, col, 0)));
        }

        /// <summary>
        /// The quick start: the rest is refused with the assassin in sight, in free and (DF-E45 fixed) in step movement;
        /// with the assassin gone (as after his death) the rest runs.
        /// </summary>
        [Test]
        public void TheQuickStartRefusesTheRest()
        {
            var g = TestWorld.QuickStart();
            Assert.That(Rest.Blocked(g), Is.True, "free movement: refused");
            TestWorld.RunClicking(g, Rest.Party(g));
            Assert.That(g.MessageText, Is.EqualTo("You cannot rest here...too many monsters about"));
            g.StepMovement = true;
            Assert.That(Rest.Blocked(g), Is.True, "step movement: refused too");
            foreach (var m in g.Here.Monsters) if (g.TypeNumbered(m.Type).Hostile) m.Absent = true;
            Assert.That(Rest.Blocked(g), Is.False, "no hostile figure left");
            g.Party[0].HitPoints--;
            Assert.That(RunParty(g, 3), Is.EqualTo(4));
            Assert.That(g.MessageText, Is.EqualTo("RESTED 40 MINUTES"));
        }
    }
}
