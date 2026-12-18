// SPDX-License-Identifier: GPL-3.0-only
// The conversation scripts and the interpreter's rules besides script_dialogue_op: the reader (docs/formats/scripts.md)
// on made-up scripts and on the game's 38 scripts, the text variant for the speaker (dialogue_select_variant) and the
// answer slots (dialogue_add_answer, dialogue_remove_answer, dialogue_load_answers). Expected values from revenloft-re
// src/game/script/dialogue.c and tests/expected/code2/dlg2.txt (cases "step op2 no voice", "step op19 add answer",
// "step op26 insert answer", "step op20 remove answer").
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Scripts
{
    public class DialogueTests
    {
        static ushort[] W(string s) => s.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                                        .Select(w => (ushort)(w.StartsWith("0x") ? Convert.ToInt32(w.Substring(2), 16) : int.Parse(w))).ToArray();

        // ---- the reader ----

        [Test]
        public void TheReaderWalksEveryInstructionAndFindsItsTargets()
        {
            // 25 239 | 0 2 5 6 | 2 0xffff 7 30 0x21 31 | 15 1 21 4 | 19 9 21 | 14 | 27 | 21: 34 0 21 | 7
            var s = W("25 239 0 2 5 6 2 0xffff 7 30 0x21 31 15 1 21 4 19 9 21 14 27 34 0 21 7");
            Assert.That(DialogueScript.Instructions(s), Is.EqualTo(new[] { 0, 2, 6, 12, 16, 19, 20, 21, 24 }));
            Assert.That(DialogueScript.Targets(s, 12), Is.EqualTo(new[] { 21 }), "op 15: the timer's script");
            Assert.That(DialogueScript.Targets(s, 16), Is.EqualTo(new[] { 21 }), "op 19: the answer's target");
            Assert.That(DialogueScript.Targets(s, 21), Is.EqualTo(new[] { 21 }), "op 34: the jump");
            Assert.That(DialogueScript.Targets(W("15 0 0xffff 9"), 0), Is.Empty, "0xffff is no target");
            Assert.That(DialogueScript.Targets(W("1 3 4 0xffff 6"), 0), Is.EqualTo(new[] { 4, 6 }));
        }

        [Test]
        public void ABrokenScriptIsAnError()
        {
            Assert.Throws<InvalidDataException>(() => DialogueScript.Instructions(W("16 1 2")), "op 16 cut short");
            Assert.Throws<InvalidDataException>(() => DialogueScript.Instructions(W("2 0 5 9")), "op 2 without its 0x21 pair");
            Assert.Throws<InvalidDataException>(() => DialogueScript.Instructions(W("42")), "unknown opcode");
            Assert.Throws<InvalidDataException>(() => DialogueScript.Read(new byte[] { 3, 0, 1, 0, 2, 0 }), "three words promised, two there");
            Assert.That(DialogueScript.Read(new byte[] { 2, 0, 0x1b, 0, 7, 0, 0, 0 }), Is.EqualTo(new ushort[] { 27, 7 }), "the padding behind the words is not read");
        }

        /// <summary>
        /// All 38 scripts (RES9 from the entry INIT 15 + INIT 17 names, docs/formats/scripts.md: 517) read whole, walk from
        /// word 0 to the last word, end with op 7, jump only onto instructions, keep every operand inside its table, and
        /// their answer texts fit the original's 0x100-byte buffers.
        /// </summary>
        [Test]
        public void EveryScriptOfTheGameReadsWhole()
        {
            var key = StrahdsPossession.Profile.Key;
            var init = File.ReadAllBytes(GameData.Require(key, "INIT"));
            var res9 = ResFile.Open(GameData.Require(key, "RES9"));
            var texts = TextFile.Open(GameData.Require(key, "T"));
            int first = Decals.TextureBase(init, 15) + Decals.TextureBase(init, 17);
            Assert.That(first, Is.EqualTo(517));
            Assert.That(res9.Entries.Count, Is.EqualTo(first + 38), "the scripts are RES9's last entries");
            for (int n = 0; n < 38; n++)
            {
                var entry = res9.Entries[first + n];
                Assert.That(entry.Kind, Is.EqualTo(ResEntryKind.Raw), $"script {n}");
                var s = DialogueScript.Read(res9.ReadEntry(entry));
                Assert.That(s.Length, Is.InRange(1, DialogueScript.MaxWords), $"script {n}");
                var starts = DialogueScript.Instructions(s);
                var at = new HashSet<int>(starts);
                Assert.That(s[starts.Last()], Is.EqualTo(DialogueScript.Return), $"script {n} ends with op 7");
                int textBase = 0;
                foreach (int pc in starts)
                {
                    foreach (int t in DialogueScript.Targets(s, pc)) Assert.That(at.Contains(t), $"script {n} word {pc}: target {t} is no instruction");
                    int op = s[pc];
                    string where = $"script {n} word {pc} op {op}";
                    switch (op)
                    {
                        case DialogueScript.SetTextBase: textBase = s[pc + 1]; break;
                        case DialogueScript.SetAnswerTexts: case DialogueScript.SetAnswerTargets: Assert.That(s[pc + 1], Is.LessThanOrEqualTo(4), where); break;
                        case DialogueScript.SetAnswerTarget: case DialogueScript.SetAnswerText: Assert.That(s[pc + 2], Is.LessThan(4), where); break;
                        case DialogueScript.StartTimer: Assert.That(s[pc + 1], Is.LessThan(5), where); break;
                        case DialogueScript.SetLocal: case DialogueScript.ClearLocal: case DialogueScript.ToggleLocal:
                        case DialogueScript.IfLocal: case DialogueScript.IfNotLocal: Assert.That(s[pc + 1], Is.LessThan(32), where); break;
                        case DialogueScript.NpcJoin: Assert.That(s[pc + 1], Is.LessThan(10), where); break;
                        case DialogueScript.AddAnswer: case DialogueScript.AddAnswerFirst:
                            Assert.That(texts[s[pc + 1] + textBase]?.Length ?? 0, Is.LessThan(DialogueState.AnswerTextSize), where);
                            break;
                    }
                }
            }
        }

        // ---- the text variant ----

        // A member no condition holds for: no alignment, race, class or sex of the list, every ability 12.
        static Character Nobody() => new Character
        {
            Alignment = 99, Race = 99, Sex = 99, ClassIds = new[] { -1, -1, -1 }, Ability = new[] { 12, 12, 12, 12, 12, 12 },
        };

        static GameState Speaking(Character m)
        {
            var g = new GameState();
            g.Party[0] = m;
            return g;
        }

        // condition -> what makes it hold (abilities: STR 0, DEX 1, CON 2, INT 3, WIS 4, CHA 5)
        [TestCase(0, "align 0")] [TestCase(1, "align 2")] [TestCase(2, "align 4")] [TestCase(3, "align 1")] [TestCase(4, "align 3")] [TestCase(5, "align 5")]
        [TestCase(6, "ab 5 17")] [TestCase(7, "ab 5 9")] [TestCase(8, "ab 0 17")] [TestCase(9, "ab 0 9")] [TestCase(10, "ab 3 17")] [TestCase(11, "ab 3 9")]
        [TestCase(12, "ab 1 17")] [TestCase(13, "ab 1 9")] [TestCase(14, "ab 2 17")] [TestCase(15, "ab 2 9")] [TestCase(16, "ab 4 17")] [TestCase(17, "ab 4 9")]
        [TestCase(0x12, "race 0")] [TestCase(0x13, "race 5")] [TestCase(0x14, "race 1")] [TestCase(0x15, "race 4")] [TestCase(0x16, "race 3")] [TestCase(0x17, "race 2")]
        [TestCase(0x18, "race 5")] [TestCase(0x18, "race 4")] [TestCase(0x18, "race 3")] [TestCase(0x18, "race 2")]
        [TestCase(0x19, "class 0")] [TestCase(0x1a, "class 2")] [TestCase(0x1b, "class 1")] [TestCase(0x1c, "class 4")] [TestCase(0x1d, "class 3")] [TestCase(0x1e, "class 5")]
        [TestCase(0x1f, "sex 0")] [TestCase(0x20, "sex 1")]
        public void EachConditionPicksItsTextForTheSpeakerOnly(int condition, string holds)
        {
            var m = Nobody();
            switch (holds.Split(' ')[0])
            {
                case "align": m.Alignment = int.Parse(holds.Split(' ')[1]); break;
                case "ab": m.Ability[int.Parse(holds.Split(' ')[1])] = int.Parse(holds.Split(' ')[2]); break;
                case "race": m.Race = int.Parse(holds.Split(' ')[1]); break;
                case "class": m.ClassIds[2] = int.Parse(holds.Split(' ')[1]); break;      // any class slot counts, the last one too
                case "sex": m.Sex = int.Parse(holds.Split(' ')[1]); break;
            }
            var g = Speaking(Nobody());
            g.Party[2] = m;
            g.Dialogue.Script = new[] { (ushort)condition, (ushort)50, (ushort)0x21, (ushort)60 };
            Assert.That(DialogueRules.SelectVariant(g), Is.EqualTo(60), "member 0 does not meet it");
            g.Dialogue.Pc = 0;
            g.Dialogue.Speaker = 2;
            Assert.That(DialogueRules.SelectVariant(g), Is.EqualTo(50), "the speaker meets it");
            Assert.That(g.Dialogue.Pc, Is.EqualTo(4), "behind the list");
        }

        [Test]
        public void TheFirstConditionThatHoldsWinsAndTheCounterEndsBehindTheList()
        {
            var m = Nobody();
            m.Alignment = 0;                      // lawful good
            var g = Speaking(m);
            // as dlg2 "step op2 no voice": 2 0xffff 0 41 0x21 0, the list from word 2; a zeroed member is lawful good
            g.Dialogue.Script = W("2 0xffff 0 41 0x21 0");
            g.Dialogue.Pc = 2;
            Assert.That(DialogueRules.SelectVariant(g), Is.EqualTo(41));
            Assert.That(g.Dialogue.Pc, Is.EqualTo(6));
            g.Dialogue.Script = W("7 50 0 60 0x12 70 0x21 80");
            g.Dialogue.Pc = 0;
            Assert.That(DialogueRules.SelectVariant(g), Is.EqualTo(60), "charisma 12 is not below 10: the second pair");
            m.Ability[5] = 8;
            g.Dialogue.Pc = 0;
            Assert.That(DialogueRules.SelectVariant(g), Is.EqualTo(50), "both hold: the first pair");
            Assert.That(g.Dialogue.Pc, Is.EqualTo(8));
        }

        [Test]
        public void SixteenAndTenAreNeitherHighNorLow()
        {
            var m = Nobody();
            for (int a = 0; a < 6; a++) m.Ability[a] = 16;
            var g = Speaking(m);
            g.Dialogue.Script = W("6 1 8 2 0xa 3 0xc 4 0xe 5 0x10 6 0x21 70");
            Assert.That(DialogueRules.SelectVariant(g), Is.EqualTo(70), "16 is not above 16");
            for (int a = 0; a < 6; a++) m.Ability[a] = 10;
            g.Dialogue.Script = W("7 1 9 2 0xb 3 0xd 4 0xf 5 0x11 6 0x21 70");
            g.Dialogue.Pc = 0;
            Assert.That(DialogueRules.SelectVariant(g), Is.EqualTo(70), "10 is not below 10");
        }

        // ---- DF-E19: operands outside their tables ----

        static int Rule(GameState g, string words)
        {
            g.Dialogue.Script = W(words);
            g.Dialogue.Pc = 1;
            var step = new Out<int>();
            TestWorld.Run(DialogueRules.RuleOp(g, g.Dialogue.Script[0], step));
            return step.Value;
        }

        [Test]
        public void OperandsOutsideTheirTablesAreReadButChangeNothing()
        {
            var g = Answering("0");
            Rule(g, "3 99 4");
            Assert.That((Slots(g), g.Dialogue.Pc), Is.EqualTo(("100/200 101/201 102/202 103/203", 3)), "op 3, answer 4");
            Rule(g, "0 5 1 2 3 4 5");
            Assert.That((Slots(g), g.Dialogue.Pc, g.Dialogue.AnswerCount), Is.EqualTo(("1/200 2/201 3/202 4/203", 7, 5)), "op 0, five answers");
            Rule(g, "15 5 9 30");
            Assert.That((g.Dialogue.Timers.All(t => t.Script == 0 && t.Period == 0), g.Dialogue.Pc), Is.EqualTo((true, 4)), "op 15, timer 5");
            g.Dialogue.LocalFlags = 0;
            Rule(g, "30 32");
            Assert.That(g.Dialogue.LocalFlags, Is.EqualTo(0), "op 30, flag 32 sets nothing (not flag 0)");
            g.Dialogue.LocalFlags = 1;
            Rule(g, "33 32 9");
            Assert.That(g.Dialogue.Pc, Is.EqualTo(3), "op 33, flag 32 tests as clear");
        }

        [Test]
        public void AnEmptyOrCutScriptEnds()
        {
            var g = new GameState();
            g.Dialogue.Script = Array.Empty<ushort>();
            var step = new Out<int>();
            TestWorld.Run(DialogueRules.RuleOp(g, DialogueRules.Next(g), step));
            Assert.That(step.Value, Is.EqualTo(DialogueState.StepEnd), "the word behind the script is the end");
            g.Party[0] = Nobody();
            g.Dialogue.Script = W("2 0 5 9 6");
            g.Dialogue.Pc = 2;
            DialogueRules.SelectVariant(g);
            Assert.That(g.Dialogue.Pc, Is.GreaterThanOrEqualTo(g.Dialogue.Script.Length), "a list without 0x21 ends with the script");
        }

        // ---- answers ----

        // T with string n "T<n> [A<n>|B<n>] end", as the template's res_string_get (the file is XORed with 0xDC).
        static byte[] Strings(int count)
        {
            var b = new List<byte>(BitConverter.GetBytes(count));
            var bodies = Enumerable.Range(0, count).Select(n => System.Text.Encoding.ASCII.GetBytes($"T{n} [A{n}|B{n}] end")).ToArray();
            int at = 4 + 4 * count;
            foreach (var t in bodies) { b.AddRange(BitConverter.GetBytes(at)); at += 2 + t.Length; }
            foreach (var t in bodies)
            {
                b.Add((byte)t.Length); b.Add((byte)(t.Length >> 8));
                b.AddRange(t.Select(c => (byte)(c ^ 0xDC)));
            }
            return b.ToArray();
        }

        // dlg2's reset: answers 0x100 + j / 0x200 + j, four of them, text base 500, four members alive.
        static GameState Answering(string words)
        {
            var g = new GameState { Art = new ScreenArt(name => name == "T" ? Strings(800) : throw new FileNotFoundException(name)) };
            for (int j = 0; j < 4; j++)
            {
                g.Party[j] = new Character();
                g.Dialogue.Answers[j] = new DialogueAnswer { TextId = 0x100 + j, Target = 0x200 + j };
            }
            g.Dialogue.AnswerCount = 4;
            g.Dialogue.TextBase = 500;
            g.Dialogue.Script = W(words);
            g.Dialogue.Pc = 1;           // the opcode read
            return g;
        }

        static string Slots(GameState g) => string.Join(" ", g.Dialogue.Answers.Select(a => $"{a.TextId:x}/{a.Target:x}"));

        [Test]
        public void Op19WithEverySlotUsedReadsNothing()
        {
            var g = Answering("19 61 62");
            DialogueRules.AddAnswer(g, first: false);
            Assert.That(Slots(g), Is.EqualTo("100/200 101/201 102/202 103/203"));
            Assert.That(g.Dialogue.Pc, Is.EqualTo(1), "DF-E21 kept: its operands run next");
            Assert.That(g.Dialogue.AnswerTexts, Is.EqualTo(new[] { "T756 A756 end", "T757 A757 end", "T758 A758 end", "T759 A759 end" }));
        }

        [Test]
        public void Op19FillsTheFirstFreeSlot()
        {
            var g = Answering("19 61 62");
            g.Dialogue.Answers[1].TextId = DialogueState.AnswerEmpty;
            g.Dialogue.Answers[3].TextId = DialogueState.AnswerEmpty;
            DialogueRules.AddAnswer(g, first: false);
            Assert.That(Slots(g), Is.EqualTo("100/200 3d/3e 102/202 ffff/203"));
            Assert.That((g.Dialogue.Pc, g.Dialogue.AnswerCount), Is.EqualTo((3, 3)));
            Assert.That(g.Dialogue.AnswerTexts[1], Is.EqualTo("T561 A561 end"));
        }

        [Test]
        public void Op26PutsTheAnswerInFrontAndTheFourthDropsOut()
        {
            var g = Answering("26 61 62");
            DialogueRules.AddAnswer(g, first: true);
            Assert.That(Slots(g), Is.EqualTo("3d/3e 100/200 101/201 102/202"));
            Assert.That((g.Dialogue.Pc, g.Dialogue.AnswerCount), Is.EqualTo((3, 4)));
            Assert.That(g.Dialogue.AnswerTexts[0], Is.EqualTo("T561 A561 end"));
        }

        [Test]
        public void Op20RemovesTheAnswerAndTheLaterOnesMoveUp()
        {
            var g = Answering("20 0x102");
            DialogueRules.RemoveAnswer(g);
            Assert.That(Slots(g), Is.EqualTo("100/200 101/201 103/203 ffff/203"));
            Assert.That((g.Dialogue.Pc, g.Dialogue.AnswerCount), Is.EqualTo((2, 3)));
            Assert.That(g.Dialogue.AnswerTexts.Take(3), Is.EqualTo(new[] { "T756 A756 end", "T757 A757 end", "T759 A759 end" }));
        }

        [Test]
        public void WithOneMemberLeftTheAnswersTakeTheSecondForm()
        {
            var g = Answering("19 61 62");
            for (int j = 1; j < 4; j++) g.Party[j].Status = Character.StatusEmpty;
            DialogueRules.LoadAnswers(g);
            Assert.That(g.Dialogue.AnswerTexts[0], Is.EqualTo("T756 B756 end"));
        }
    }
}
