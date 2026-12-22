// SPDX-License-Identifier: GPL-3.0-only
// The conversation screen (Simulation/Screens/DialogueScreen.cs) against revenloft-re's characterisation tests of the
// dialogue module: the drawing calls of the answer field and the party panel (tests/game/script/t_dlg1.c,
// tests/expected/code2/dlg1.txt), the speaker's choice, the answer menu, the question which member leaves, the figure's
// line and script op 17 (t_dlg2.c, dlg2.txt), each with the original's two video pages. Made-up pictures, no game data.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Screens
{
    public class DialogueScreenTests
    {
        const int ResBase = 2, FontAdvance = 6;

        // The screen's pictures in RES9 from entry ResBase on (four 8 x 8 images each), font 1 in RES0 (6 columns a
        // character), portraits in RES1 from entry 0, the status tints as rows of the play screen's strip.
        static GameState World()
        {
            var g = TestWorld.New();
            var empty = Array.Empty<byte>();
            var files = new Dictionary<string, byte[]>
            {
                ["RES9"] = InventoryScreenTests.Res(Enumerable.Range(0, ResBase + 7).Select(k => k < ResBase ? empty : InventoryScreenTests.Sprites(4, 8)).ToArray()),
                ["RES0"] = InventoryScreenTests.Res(empty, Glyphs()),
                ["RES1"] = InventoryScreenTests.Res(Enumerable.Range(0, 0x80).Select(k => InventoryScreenTests.Sprites(1, 8)).ToArray()),
            };
            g.Art = new ScreenArt(name => files.TryGetValue(name, out var f) ? f : throw new FileNotFoundException(name))
            {
                PortraitBase = 0, Portraits = StrahdsPossession.Profile.Text,
                Layout = new PlayScreenLayout { Strip = new PartyStripLayout { HandTints = Enumerable.Range(0, 6 * 256).Select(k => (byte)(k / 256)).ToArray() } },
            };
            g.DialogueLayout = StrahdDialogueLayout.Layout;
            var d = g.Dialogue;
            d.ResBase = ResBase;
            for (int k = 0; k < 256; k++) d.TextRemap[k] = (byte)k;
            d.TextRemap[DialogueState.TextRemapHighlight] = DialogueState.HighlightColour;
            for (int k = 0; k < GameState.PartySize; k++) g.Party[k] = Member("P" + k, 0, 100, 100, k);
            g.UiScreen = 2;                                         // the conversation's screen (dialogue_start_encounter)
            g.Input.PointerShown = true;
            g.Input.PointerMode = 1;
            g.Screen.Pages.Open();
            return g;
        }

        // Font 1: every glyph 8 x 8 pixels of colour 0x1b, the text colour the highlight maps, 6 columns a character.
        static byte[] Glyphs()
        {
            var e = InventoryScreenTests.Sprites(GameFont.Characters, 8, Enumerable.Repeat((byte)FontAdvance, GameFont.Characters).ToArray());
            int pixels = GameFont.Characters * 64;
            for (int i = e.Length - pixels; i < e.Length; i++) e[i] = DialogueState.TextRemapHighlight;
            return e;
        }

        static Character Member(string name, int status, int hp, int maxHp, int k) =>
            new Character { Name = name, Status = status, HitPoints = hp, MaxHitPoints = maxHp, Sex = k & 1, Portrait = k + 3, Items = Enumerable.Repeat(-1, Character.ItemSlots).ToArray() };

        // The texts drawn in font 1: runs of glyphs side by side on one row, with whether they went through a colour map.
        static List<(int Row, int Col, string Text, bool Coloured)> Texts(IndexedCanvas c)
        {
            var runs = new List<(int Row, int Col, string Text, bool Coloured)>();
            foreach (var o in c.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES0"))
            {
                char ch = (char)o.Picture.Frame;
                bool coloured = o.Remap != null;
                if (runs.Count > 0)
                {
                    var last = runs[^1];
                    if (last.Row == o.Y && last.Col + last.Text.Length * FontAdvance == o.X && last.Coloured == coloured)
                    {
                        runs[^1] = (last.Row, last.Col, last.Text + ch, coloured);
                        continue;
                    }
                }
                runs.Add((o.Y, o.X, ch.ToString(), coloured));
            }
            return runs;
        }

        // The screen's pictures drawn: (entry past the base, image, row, column).
        static List<(int Entry, int Image, int Row, int Col)> Pictures(IndexedCanvas c) =>
            c.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES9")
                 .Select(o => (o.Picture.Entry - ResBase, o.Picture.Frame, o.Y, o.X)).ToList();

        // ---- dlg1: dialogue_draw_answers, sel -1 .. 3 x all 0 / 1, answers 0, 2, 3 used

        [TestCase(-1, false)] [TestCase(-1, true)] [TestCase(0, false)] [TestCase(0, true)] [TestCase(1, false)]
        [TestCase(1, true)] [TestCase(2, false)] [TestCase(2, true)] [TestCase(3, false)] [TestCase(3, true)]
        public void TheAnswerFieldIsDrawnAsTheOriginals(int selected, bool all)
        {
            var g = World();
            for (int k = 0; k < 4; k++)
            {
                g.Dialogue.Answers[k].TextId = k == 1 ? DialogueState.AnswerEmpty : 40 + k;
                g.Dialogue.AnswerTexts[k] = $"answer {k} text";
            }
            DialogueScreen.DrawAnswers(g, selected, all);
            var page = g.Screen.Pages.Draw;
            var pictures = Pictures(page).Where(p => p.Image <= 0).Select(p => (p.Entry, p.Row, p.Col)).ToList();
            var expectedPictures = new List<(int, int, int)>();
            if (selected == -1) expectedPictures.Add((3, 30, 172));        // gfx_draw_resource_picture(30,172,103,9)
            expectedPictures.Add((2, 220, 0));                               // gfx_draw_resource_picture(220,0,102,9)
            Assert.That(pictures, Is.EqualTo(expectedPictures), $"dlg1 draw_answers.sel{selected}.all{(all ? 1 : 0)}: the pictures");
            var expected = new List<(int, int, string, bool)>();
            foreach (int k in new[] { 0, 2, 3 })
                if (k == selected || all)
                {
                    expected.Add((221 + k * 22, 23, (k + 1) + ":", k == selected));
                    expected.Add((221 + k * 22, 31, $"answer {k} text", k == selected));
                }
            Assert.That(Texts(page), Is.EqualTo(expected), $"dlg1 draw_answers.sel{selected}.all{(all ? 1 : 0)}: the numbers and texts, the selected one in the colour map");
            Assert.That(page.Ops.Where(o => o.Remap != null).All(o => o.Remap == g.Dialogue.TextRemap), "the colour map is the conversation's");
        }

        // ---- dlg1: dialogue_draw_party_panel, party_panel.0 .. 4

        static readonly int[][] PanelStatus = { new[] { 0, 0x100, 0x4000, 0x8000 }, new[] { 0x8000, 0x8000, 0x8000, 0 }, new[] { 0, 0, 0, 0 }, new[] { 0x4100, 0x100, 0x8000, 0x4000 }, new[] { 0, 0, 0x8000, 0x8000 } };
        static readonly int[][] PanelMaxHp = { new[] { 100, 100, 100, 100 }, new[] { 30, 30, 30, 200 }, new[] { 7, 20, 80, 120 }, new[] { 50, 50, 50, 50 }, new[] { 100, 0x50, 100, 100 } };
        static readonly int[][] PanelHp = { new[] { 100, 90, 0, 0 }, new[] { 0, 0, 0, 5 }, new[] { 7, 1, 80, 119 }, new[] { 50, 25, 0, 0 }, new[] { 120, 0x14, 0, 0 } };
        static readonly int[] PanelGreyed = { -1, -1, 0, 1, -1 };

        // The rectangles of each case in dlg1 (pf_video_fill_rect(row, col, rows, cols, colour) as column, row, columns, rows, colour).
        static readonly (int, int, int, int, int)[][] PanelRects =
        {
            new[] { (61, 310, 6, 80, 0), (62, 310, 4, 80, 67), (141, 310, 6, 80, 0), (142, 318, 4, 72, 67) },
            new[] { (302, 310, 6, 80, 0), (303, 388, 4, 2, 87) },
            new[] { (61, 310, 6, 80, 0), (62, 310, 4, 80, 67), (141, 310, 6, 80, 0), (142, 386, 4, 4, 87), (222, 310, 6, 80, 0), (223, 310, 4, 80, 67), (302, 310, 6, 80, 0), (303, 311, 4, 79, 67) },
            new[] { (141, 310, 6, 80, 0), (142, 350, 4, 40, 67) },
            new[] { (61, 310, 6, 80, 0), (62, 310, 4, 80, 27), (141, 310, 6, 80, 0), (142, 370, 4, 20, 87) },
        };
        // The portraits' columns and the empty slots' columns.
        static readonly int[][] PanelPortraits = { new[] { 13, 93, 174 }, new[] { 254 }, new[] { 13, 93, 174, 254 }, new[] { 13, 93, 254 }, new[] { 13, 93 } };
        static readonly int[][] PanelEmpty = { new[] { 252 }, new[] { 11, 91, 172 }, new int[0], new[] { 172 }, new[] { 172, 252 } };

        [TestCase(0)] [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void ThePartyPanelIsDrawnAsTheOriginals(int c)
        {
            var g = World();
            for (int k = 0; k < 4; k++)
            {
                g.Party[k] = Member("P" + k, PanelStatus[c][k], PanelHp[c][k], PanelMaxHp[c][k], k);
                g.Dialogue.Greyed[k] = k == PanelGreyed[c] ? 1 : 0;
            }
            DialogueScreen.DrawPartyPanel(g);
            var page = g.Screen.Pages.Draw;
            var rects = page.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Rect).Select(o => (o.X, o.Y, o.W, o.H, (int)o.Colour)).ToList();
            Assert.That(rects, Is.EqualTo(PanelRects[c]), $"dlg1 party_panel.{c}: the strips and health bars");
            var portraits = page.Ops.Where(o => o.What == IndexedCanvas.Op.Kind.Draw && o.Picture.Res == "RES1").ToList();
            Assert.That(portraits.Select(o => (o.X, o.Y)), Is.EqualTo(PanelPortraits[c].Select(x => (x, 310))), $"dlg1 party_panel.{c}: the portraits' places");
            foreach (var o in portraits)
            {
                int k = Array.IndexOf(new[] { 13, 93, 174, 254 }, o.X);
                var m = g.Party[k];
                int entry = m.Sex * 0x17 + m.Portrait + ((m.Status & 0x100) != 0 ? 0x2e : 0);
                Assert.That(o.Picture.Entry, Is.EqualTo(entry), $"member {k}'s portrait, the possessed one 0x2e further");
                int tint = k == PanelGreyed[c] ? 0 : InventoryScreen.StatusTint(g, m);
                Assert.That(o.Remap?[0], Is.EqualTo((byte)tint), $"member {k}'s tint: 0 when greyed out, else its status tint");
            }
            var pictures = Pictures(page).Where(p => p.Image <= 0).ToList();
            Assert.That(pictures[0], Is.EqualTo((6, 0, 310, 142)), "gfx_draw_res(0,310,142,106,9): the middle piece");
            Assert.That(pictures.Skip(1).Select(p => (p.Entry, p.Row, p.Col)), Is.EqualTo(PanelEmpty[c].Select(x => (4, 308, x))), $"dlg1 party_panel.{c}: the empty slots");
        }

        // ---- dlg2: dialogue_speak_answer, the speaker

        // Seeds the game's random numbers so that the speaker's roll ((next x 6) >> 15) comes out as roll.
        static void SeedForRoll(GameState g, int roll)
        {
            for (uint s = 1; ; s++)
            {
                g.Random.Seed(s);
                if ((int)((uint)g.Random.Next() * 6 >> 15) == roll) { g.Random.Seed(s); return; }
            }
        }

        [Test]
        public void TheSpeakerIsTheLastAbleMemberCountedUpToTheRoll()
        {
            var cases = new (int[] Status, int[] Speakers, string What)[]
            {
                (new[] { 0, 0, 0, 0 }, new[] { 3, 0, 1, 2, 3, 0 }, "all able: members 0 and 3 twice as often as 1 and 2"),
                (new[] { 0x4000, 0, 0, 0 }, new[] { 3, 3, 1, 2, 3, 3 }, "member 0 dead (dlg2 speak_answer.0: speaker 2)"),
                (new[] { 0xd040, 0xd040, 0xd040, 0xd040 }, new[] { 0, 0, 0, 0, 0, 0 }, "nobody able (dlg2 speak_answer.3: speaker 0)"),
                (new[] { 0x4000, 0, 0x4000, 0 }, new[] { 3, 3, 1, 1, 3, 3 }, "members 0 and 2 dead (dlg2 speak_answer.4: speaker 1)"),
                (new[] { 0, 0x0100, 0, 0 }, new[] { 3, 0, 1, 2, 3, 0 }, "a possessed member speaks too (dlg2 speak_answer.5: speaker 0)"),
            };
            for (int c = 0; c < cases.Length; c++)
                for (int roll = 0; roll < 6; roll++)
                {
                    var (status, speakers, what) = cases[c];
                    var g = World();
                    for (int k = 0; k < 4; k++) g.Party[k] = Member("PC" + k, status[k], 50, 100, k);
                    g.Dialogue.AnswerTexts[1] = "reply 1";
                    SeedForRoll(g, roll);
                    int page = g.Screen.Pages.DrawPage;
                    DialogueScreen.SpeakAnswer(g, 1);
                    Assert.That(g.Dialogue.Speaker, Is.EqualTo(speakers[roll]), $"{what}, roll {roll}");
                    Assert.That(g.Dialogue.Greyed, Is.All.EqualTo(0), "the greyed marks are cleared again");
                    Assert.That(g.Screen.Pages.DrawPage, Is.EqualTo(page ^ 1), "the page is shown and the other one drawn on next");
                    if (c != 1 || roll != 3) continue;
                    string name = "PC" + speakers[roll];
                    var texts = Texts(g.Screen.Full);
                    Assert.That(texts, Does.Contain((231, (320 - name.Length * FontAdvance) / 2, name + ":", false)), "text_draw_centred(231,0,320,name) and the colon");
                    Assert.That(texts, Does.Contain((246, 31, "reply 1", false)), "the answer at (246, 31)");
                }
        }

        // ---- dlg2: dialogue_answer_menu A .. D

        sealed class Script
        {
            public bool Flag3;
            public int Branches, Timers;
            public DialogueCalls Calls(GameState g, int used) => new DialogueCalls { RunToStop = s => Branch(s), RunTimers = s => Tick() };

            IEnumerable<Request> Tick()
            {
                Timers++;
                yield break;
            }

            // The original test's script: word 20 sets quest flag 3 and returns (pc 23), word 24 ends the conversation (op 21, pc 26).
            IEnumerable<Request> Branch(GameState s)
            {
                Branches++;
                if (s.Dialogue.Pc == 20) { Flag3 = true; s.Dialogue.Pc = 23; }
                else if (s.Dialogue.Pc == 24) { s.Dialogue.Done = true; s.Dialogue.Pc = 26; }
                yield break;
            }
        }

        // Runs the sequence with the state and feeds the pointer steps (buttons, row, column), a few ticks after each.
        static Request Feed(GameState g, IEnumerable<Request> sequence, IEnumerable<(int Buttons, int Row, int Col)> steps, Action<int> afterStep = null)
        {
            var runner = new SequenceRunner(sequence, g);
            var r = runner.Advance(0, null);
            afterStep?.Invoke(-1);
            int n = 0;
            foreach (var (buttons, row, col) in steps)
            {
                if (r.Kind == RequestKind.Done) break;
                r = runner.Advance(2, new[] { InputEvent.Pointer(buttons, col, row) });
                for (int i = 0; i < 3 && r.Kind != RequestKind.Done; i++) r = runner.Advance(2, null);
                afterStep?.Invoke(n++);
            }
            return r;
        }

        static GameState MenuWorld(int used)
        {
            var g = World();
            for (int k = 0; k < 4; k++) g.Dialogue.Answers[k] = new DialogueAnswer { TextId = k < used ? 756 + k : DialogueState.AnswerEmpty };
            g.Dialogue.Answers[1].Target = 20;
            g.Dialogue.Answers[0].Target = 24;
            return g;
        }

        // The answers' rows on which the page shown has a pixel of the highlight colour.
        static int[] Highlighted(GameState g) =>
            new[] { 221, 243, 265, 287 }.Where(row => Enumerable.Range(0, 320).Any(x => g.Screen.Full.Px[(row + 1) * 320 + x] == DialogueState.HighlightColour)).ToArray();

        [Test]
        public void AClickOnAnAnswerRunsItsBranchAndARightClickLeavesTheMenu()
        {
            var g = MenuWorld(4);
            var script = new Script();
            int[] afterHover = null, afterOutside = null;
            var steps = new[] { (0, 0xf8, 0x50), (0, 0x20, 0x50), (0, 0xf8, 0x50), (1, 0xf8, 0x50), (0, 0xf8, 0x50), (2, 0xf8, 0x50), (0, 0xf8, 0x50) };
            var r = Feed(g, DialogueScreen.AnswerMenu(g, script.Calls(g, 4)), steps, n =>
            {
                if (n == 0) afterHover = Highlighted(g);
                if (n == 1) afterOutside = Highlighted(g);
            });
            Assert.That(r.Kind, Is.EqualTo(RequestKind.Done), "dlg2 answer_menu.A: the right click leaves the menu");
            Assert.That(afterHover, Is.EqualTo(new[] { 243 }), "the pointer on row 0xf8 highlights answer 2 (slot 1) on the page shown");
            Assert.That(afterOutside, Is.Empty, "outside the answers nothing is highlighted");
            Assert.That((g.Dialogue.Pc, script.Flag3, script.Branches, g.Dialogue.Done, g.Dialogue.MenuActive), Is.EqualTo((23, true, 1, false, true)),
                        "dlg2 answer_menu.A: pc=23 flag3=1 done=0 menu=1: slot 1's branch ran once");
            Assert.That(WorldClicks.Pending(g), Is.False, "the queued clicks are dropped");
        }

        [Test]
        public void AnAnswerThatEndsTheConversationEndsTheMenu()
        {
            var g = MenuWorld(4);
            var script = new Script();
            var r = Feed(g, DialogueScreen.AnswerMenu(g, script.Calls(g, 4)), new[] { (0, 0xe0, 0x50), (1, 0xe0, 0x50) });
            Assert.That(r.Kind, Is.EqualTo(RequestKind.Done), "dlg2 answer_menu.B: the menu ends without a right click");
            Assert.That((g.Dialogue.Pc, g.Dialogue.Done, script.Flag3), Is.EqualTo((26, true, false)), "pc=26 done=1 flag3=0");
        }

        [Test]
        public void AMoveAndAClickWithinOneTickChooseTheAnswerClicked()
        {
            var g = MenuWorld(4);
            var script = new Script();
            // the pointer rests on answer 1 (it would end the conversation), then moves to answer 2 and presses in the same event
            var r = Feed(g, DialogueScreen.AnswerMenu(g, script.Calls(g, 4)), new[] { (0, 0xe0, 0x50), (1, 0xf8, 0x50), (0, 0xf8, 0x50), (2, 0xf8, 0x50) });
            Assert.That((r.Kind, g.Dialogue.Pc, script.Flag3, g.Dialogue.Done), Is.EqualTo((RequestKind.Done, 23, true, false)),
                        "the branch of answer 2, under the click, ran, not answer 1's, under the pointer one tick before");

            // pressed on answer 2, the pointer goes on to answer 3 before the tick's poll sees the press
            g = MenuWorld(4);
            script = new Script();
            var runner = new SequenceRunner(DialogueScreen.AnswerMenu(g, script.Calls(g, 4)), g);
            runner.Advance(0, null);
            runner.Advance(2, new[] { InputEvent.Pointer(1, 0x50, 0xf8), InputEvent.Pointer(1, 0x50, 0x10e) });
            runner.Advance(2, new[] { InputEvent.Pointer(0, 0x50, 0x10e) });
            for (int i = 0; i < 3; i++) runner.Advance(2, null);
            Assert.That((g.Dialogue.Pc, script.Flag3, script.Branches), Is.EqualTo((23, true, 1)), "answer 2, where the button went down, not answer 3, where the poll found the pointer");
        }

        [Test]
        public void AClickBesideTheAnswersAndRowsPastTheLastAnswerChooseNothing()
        {
            var g = MenuWorld(4);
            var script = new Script();
            var r = Feed(g, DialogueScreen.AnswerMenu(g, script.Calls(g, 4)), new[] { (1, 0, 0), (0, 0, 0), (2, 0, 0) });
            Assert.That((r.Kind, script.Branches, g.Dialogue.Pc), Is.EqualTo((RequestKind.Done, 0, 0)), "dlg2 answer_menu.C: a click with nothing highlighted runs nothing");

            g = MenuWorld(2);
            script = new Script();
            var seen = new List<int[]>();
            r = Feed(g, DialogueScreen.AnswerMenu(g, script.Calls(g, 2)), new[] { (0, 0x11f, 0x50), (0, 0x108, 0x50), (0, 0xe0, 0x60), (2, 0xe0, 0x60) },
                     n => { if (n >= 0) seen.Add(Highlighted(g)); });
            Assert.That(seen.Take(3), Is.EqualTo(new[] { new int[0], new int[0], new[] { 221 } }),
                        "dlg2 answer_menu.D: with two answers rows 0x11f and 0x108 lie past them; row 0xe0 is answer 1");
            Assert.That((r.Kind, g.Dialogue.AnswerCount, script.Branches), Is.EqualTo((RequestKind.Done, 2, 0)), "count=2, the right click leaves");
        }

        [Test]
        public void MovingThePointerOverTheAnswersAgainAndAgainKeepsTheCallsFew()
        {
            var g = MenuWorld(4);
            var script = new Script();
            int first = 0, firstShown = 0;
            var steps = Enumerable.Range(0, 40).Select(k => (0, k % 2 == 0 ? 0xe0 : 0xf8, 0x50)).Append((2, 0xf8, 0x50));
            Feed(g, DialogueScreen.AnswerMenu(g, script.Calls(g, 4)), steps, n =>
            {
                if (n == 1) { first = g.Screen.Pages.Draw.Ops.Count; firstShown = g.Screen.Full.Ops.Count; }
                if (n == 39)
                {
                    Assert.That(g.Screen.Pages.Draw.Ops.Count, Is.LessThanOrEqualTo(first), "the draw page: each new answer field covers the last one's calls");
                    Assert.That(g.Screen.Full.Ops.Count, Is.LessThanOrEqualTo(firstShown), "the page shown: each copy of the field takes out what it covers");
                }
            });
            Assert.That(Highlighted(g), Is.EqualTo(new[] { 243 }), "the last answer under the pointer stays highlighted");
        }

        [Test]
        public void TheAnswerUnderThePointerFollowsTheRowAlone()
        {
            var g = MenuWorld(4);
            g.Dialogue.AnswerCount = 4;
            g.Dialogue.Answers[2].TextId = DialogueState.AnswerEmpty;
            Assert.That(new[] { 0xdc, 0xdd, 0xf2, 0xf3, 0x109, 0x11f, 0x129, 0x12a }.Select(row => DialogueScreen.SlotAt(g, row, 0x50)),
                        Is.EqualTo(new[] { -1, 0, 0, 1, -1, 3, 3, -1 }), "from row 0xdd on, 0x16 rows an answer, an empty slot none, up to 0x129");
            Assert.That(DialogueScreen.SlotAt(g, 0xdd, 0) == 0 && DialogueScreen.SlotAt(g, 0xdd, 0x13f) == 0,
                        "B065: the columns are never tested, the screen's edges count too");
        }

        // ---- dlg2: dialogue_choose_member_to_drop .0 .. .4

        static GameState DropWorld(int[] status, string[] names)
        {
            var g = World();
            for (int k = 0; k < 4; k++)
            {
                g.Party[k] = Member(names[k], status[k], 50, 100, k);
                g.Party[k].Items[1] = 30 + k;
                g.Party[k].Identified = 0x55 + k;
            }
            // the conversation's page before the question: background and panel shown, both pages alike
            var p = g.Screen.Pages;
            DialogueScreen.DrawBackground(g);
            p.Show(p.DrawPage);
            p.DrawPage ^= 1;
            p.ShowBack();
            return g;
        }

        [TestCase(0, new[] { 0, 0x80, 0x4000, 0x0200 }, "N0,IRMGARDE,N2,N3", 4, new[] { 1, 0x140, 0x10, 1, 0x140, 0x60 }, 1, true,
                  Description = "dlg2 choose_member.0: member 0 is the player's own and alive, member 1 a companion; the companion says farewell")]
        [TestCase(1, new[] { 0x0040, 0x0100, 0x0080, 0x4080 }, "N0,N1,IRMGARDE,N3", 4, new[] { 2, 0x140, 0x10, 1, 0x100, 0x10, 1, 0x140, 0xb0 }, 2, true,
                  Description = "dlg2 choose_member.1: state 0x40 and possessed are greyed, the right click is passed over, row 0x100 is no portrait")]
        [TestCase(2, new[] { 0, 0, 0x80, 0 }, "N0,N1,N2,N3", 4, new[] { 1, 0x136, 0x2d, 1, 0x135, 0x2d, 1, 0x166, 0x2d, 1, 0x165, 0xcc }, 2, false,
                  Description = "dlg2 choose_member.2: the box's rows are 0x136 to 0x165; a companion without a farewell (no named one): the screen flips back")]
        [TestCase(3, new[] { 0x80, 0x80, 0x4000, 0x4000 }, "IRMGARDE,VUKO,N2,N3", 0x1c, new[] { 1, 0x14, 0x14, 1, 0x140, 0xa0, 1, 0x140, 0x60 }, 1, true,
                  Description = "dlg2 choose_member.3: in conversation 0x1c Irmgarde is greyed; column 0xa0 lies between two boxes")]
        [TestCase(4, new[] { 0, 0x4000, 0, 0 }, "N0,N1,N2,N3", 4, new[] { 1, 0x140, 0x60 }, 1, false,
                  Description = "dlg2 choose_member.4: a dead member of the player's own is chosen: no farewell, no template")]
        [TestCase(5, new[] { 0x80, 0, 0x80, 0 }, "VUKO,N1,TATIAN,N3", 4, new[] { 1, 0x150, 0x35, 1, 0x172, 0x14, 1, 0x140, 0xad }, 2, true,
                  Description = "DF-E20 (the fork's case): on companion 0's portrait column 0x35 lies right of its box and row 0x172 below it; column 0xad, left of portrait 2, is in its box")]
        public void TheMemberWhoLeavesIsChosenByAClickOnAPortrait(int c, int[] status, string names, int conversation, int[] clicks, int who, bool speaks)
        {
            var g = DropWorld(status, names.Split(','));
            g.Dialogue.Id = conversation;
            while (g.Events.TryTake(out _)) { }
            var before = (short[])g.Screen.Full.Px.Clone();
            var chosen = new Out<int>();
            short[] question = null;
            var steps = Enumerable.Range(0, clicks.Length / 3).SelectMany(k => new[] { (clicks[3 * k], clicks[3 * k + 1], clicks[3 * k + 2]), (0, clicks[3 * k + 1], clicks[3 * k + 2]) }).ToList();
            if (c == 4)
            {
                g.Input.Buttons = 1;                                // dlg2 choose_member.4: the first poll finds the button still held
                steps.Insert(0, (0, 0x140, 0x60));
            }
            steps.AddRange(new[] { (0, 0x10, 0x10), (1, 0x10, 0x10), (0, 0x10, 0x10) });    // a click for the farewell's line
            var r = Feed(g, DialogueScreen.ChooseMemberToDrop(g, chosen), steps, n => { if (n == -1) question = (short[])g.Screen.Full.Px.Clone(); });
            Assert.That(r.Kind, Is.EqualTo(RequestKind.Done), "the choice ends after the click on a portrait");
            Assert.That(chosen.Value, Is.EqualTo(who), $"dlg2 choose_member.{c}: who");
            Assert.That((g.Dialogue.HandoverItems[1], g.Dialogue.HandoverItems[0], g.Dialogue.HandoverIdentified), Is.EqualTo((30 + who, -1, 0x55 + who)),
                        "the chosen member's items and identified bits in the hand-over buffer");
            var said = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) if (e.Kind == GameEventKind.PartySays) said.Add(e);
            Assert.That(said.Select(e => e.Member), Is.EqualTo(speaks ? new[] { who } : new int[0]), "a living named companion says its farewell (npc_leave_farewell, hud_party_say)");
            Assert.That(g.Dialogue.Greyed, Is.All.EqualTo(0), "greyed=0000");
            Assert.That(WorldClicks.Pending(g), Is.False, "the queued clicks are dropped");
            Assert.That(question, Is.Not.EqualTo(before), "the question stands on the page shown while the player chooses");
            if (speaks)
                Assert.That(g.Screen.Full.Px, Is.EqualTo(question), "after a spoken farewell the question's page stays shown (hud_party_say copied it to the draw page)");
            else
                Assert.That(g.Screen.Full.Px, Is.EqualTo(before), "without a farewell the screen flips back to the page before the question");
        }

        [Test]
        public void AQuickRightClickOnAPortraitChoosesNobody()
        {
            var g = DropWorld(new[] { 0, 0x80, 0, 0 }, new[] { "N0", "N1", "N2", "N3" });
            var chosen = new Out<int> { Value = 7 };
            var runner = new SequenceRunner(DialogueScreen.ChooseMemberToDrop(g, chosen), g);
            runner.Advance(0, null);
            runner.Advance(2, null);
            var r = runner.Advance(2, new[] { InputEvent.Pointer(2, 0x60, 0x140), InputEvent.Pointer(0, 0x60, 0x140) });
            for (int i = 0; i < 3; i++) r = runner.Advance(2, null);
            Assert.That((r.Kind, chosen.Value), Is.Not.EqualTo((RequestKind.Done, 1)), "the right button pressed and let go within a tick is passed over, as dialogue.c:369 passes it over");
            r = runner.Advance(2, new[] { InputEvent.Pointer(1, 0x60, 0x140), InputEvent.Pointer(0, 0x60, 0x140) });
            for (int i = 0; i < 3 && r.Kind != RequestKind.Done; i++) r = runner.Advance(2, null);
            Assert.That((r.Kind, chosen.Value), Is.EqualTo((RequestKind.Done, 1)), "the left button chooses companion 1");
        }

        [Test]
        public void TheTimersRunWhileTheLineAndTheMenuWait()
        {
            var g = World();
            var d = g.Dialogue;
            d.Script = new ushort[] { 0, 0xffff, 0x21, 0 };
            d.Pc = 1;
            var script = new Script();
            g.Input.Buttons = 1;
            var runner = new SequenceRunner(DialogueScreen.SayLine(g, script.Calls(g, 0)), g);
            runner.Advance(0, null);
            runner.Advance(6, null);
            int held = script.Timers;
            Assert.That(held, Is.GreaterThanOrEqualTo(3), "while the button is held, once a poll (dialogue_run_timers in the first wait loop)");
            runner.Advance(2, new[] { InputEvent.Pointer(0, 10, 10) });
            runner.Advance(6, null);
            Assert.That(script.Timers, Is.GreaterThanOrEqualTo(held + 3), "and while it waits for the press");

            g = MenuWorld(4);
            script = new Script();
            Feed(g, DialogueScreen.AnswerMenu(g, script.Calls(g, 4)), new[] { (0, 0xe0, 0x50), (2, 0xe0, 0x50) });
            Assert.That(script.Timers, Is.GreaterThanOrEqualTo(3), "in the answer menu, once a poll");
        }

        [Test]
        public void WhenNobodyCanLeaveTheQuestionIsNotAsked()
        {
            var g = DropWorld(new[] { 0, 0, 0, 0x100 }, new[] { "N0", "N1", "N2", "N3" });
            var before = (short[])g.Screen.Full.Px.Clone();
            var chosen = new Out<int> { Value = 7 };
            TestWorld.Run(DialogueScreen.ChooseMemberToDrop(g, chosen));
            Assert.That(chosen.Value, Is.EqualTo(-1), "DF-E16: no member, no wait (the original waits without end)");
            Assert.That(g.Screen.Full.Px, Is.EqualTo(before), "nothing is drawn or shown");
            Assert.That(g.Dialogue.Greyed, Is.All.EqualTo(0), "no member stays greyed");
        }

        // ---- dlg2: dialogue_say_line, script op 17

        [Test]
        public void TheFiguresLineShowsOnlyTheSpeechBoxAndWaitsForAClick()
        {
            var g = World();
            var d = g.Dialogue;
            d.Script = new ushort[] { 0, 7, 0, 41, 0x21, 0 };
            d.Pc = 1;
            d.TextBase = 500;
            d.VoiceSoundBase = 1000;
            d.VoiceBase = 40;
            DialogueScreen.DrawBackground(g);                       // drawn on the hidden page at the conversation's start
            g.Input.Buttons = 1;                                    // say_line.held-button: still held from the click before
            var runner = new SequenceRunner(DialogueScreen.SayLine(g, null), g);
            Assert.That(runner.Advance(0, null).Kind, Is.Not.EqualTo(RequestKind.Done), "it waits");
            var full = g.Screen.Full.Px;
            bool insideOnly = Enumerable.Range(0, 320 * 400).All(i =>
            {
                int x = i % 320, y = i / 320;
                bool inside = y >= 8 && y < 8 + 0xd2 && x >= 0xa0;
                return inside ? full[i] == g.Screen.Pages.Draw.Px[i] : full[i] == IndexedCanvas.Clear;
            });
            Assert.That(insideOnly, "gfx_page_copy_region(1,8,160,210,160): only the speech box's part reaches the page shown, the rest stands as before");
            var events = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) events.Add(e);
            Assert.That(events.Where(e => e.Kind == GameEventKind.FigureSays || e.Kind == GameEventKind.PlaySample).Select(e => (e.Kind, e.Kind == GameEventKind.PlaySample ? e.Sound.Sample * 100 + e.Sound.File : e.Value)),
                        Is.EqualTo(new[] { (GameEventKind.FigureSays, 541), (GameEventKind.PlaySample, 1047 * 100 + SoundQueue.VoicesFile) }), "res_string_get(541); the voice snd_sfx_play(1047) from RES10");
            Assert.That(d.Pc, Is.EqualTo(6), "pc=6: the voice word read, the variant list passed (condition 0 holds for speaker 0, lawful good)");
            Assert.That(runner.Advance(10, null).Kind, Is.Not.EqualTo(RequestKind.Done), "the held button does not end it");
            Assert.That(runner.Advance(2, new[] { InputEvent.Pointer(0, 10, 10) }).Kind, Is.Not.EqualTo(RequestKind.Done), "nor its release");
            var r = runner.Advance(2, new[] { InputEvent.Pointer(1, 10, 10) });
            for (int i = 0; i < 3 && r.Kind != RequestKind.Done; i++) r = runner.Advance(2, null);
            Assert.That(r.Kind, Is.EqualTo(RequestKind.Done), "a new press ends it");
        }

        /// <summary>
        /// dialogue_say_line with the sound option on: the voice plays from RES10 and the line ends at its end without a
        /// click, then it stops; in conversation 9 voice 2 is answered by voice 10, in conversation 0x17 voice 0 by voice 2,
        /// each waited for alike. With the option off nothing plays and only a click ends the line.
        /// </summary>
        [TestCase(9, 2, true, "1042 1050")]
        [TestCase(9, 3, true, "1043")]
        [TestCase(0x17, 0, true, "1040 1042")]
        [TestCase(0x17, 1, true, "1041")]
        [TestCase(9, 2, false, "")]
        public void ASpokenLineEndsWithItsVoice(int conversation, int voice, bool sound, string voices)
        {
            var g = World();
            var d = g.Dialogue;
            d.Id = conversation;
            d.Script = new ushort[] { 0, (ushort)voice, 0, 41, 0x21, 0 };
            d.Pc = 1;
            d.TextBase = 500;
            d.VoiceSoundBase = 1000;
            d.VoiceBase = 40;
            g.Options.Sound = sound ? 1 : 0;
            g.Sound.SampleTicks = (file, n) => file == SoundQueue.VoicesFile ? 6 : -1;
            g.Story = new StrahdHooks(g);       // S's reply voices (StrahdConversations.ReplyVoice)
            DialogueScreen.DrawBackground(g);
            var runner = new SequenceRunner(DialogueScreen.SayLine(g, null), g);
            var r = runner.Advance(0, null);
            for (int t = 0; t < 40 && r.Kind != RequestKind.Done; t++) r = runner.Advance(1, null);
            Assert.That(r.Kind == RequestKind.Done, Is.EqualTo(sound), sound ? "the voices' ends end it, no click" : "without sound only a click ends it");
            var events = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) events.Add(e);
            var played = events.Where(e => e.Kind == GameEventKind.PlaySample && e.Sound.File == SoundQueue.VoicesFile).Select(e => e.Sound.Sample);
            Assert.That(string.Join(" ", played), Is.EqualTo(voices), "snd_base_dialogue + the voice base + the voice, then the reply");
            Assert.That(events.Count(e => e.Kind == GameEventKind.StopSample), Is.EqualTo(played.Count()), "snd_sfx_stop after each");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Op17ShowsTheWholePageBeforeTheMenuAndOnlyThePictureFieldAfter(bool menu)
        {
            var g = World();
            var p = g.Screen.Pages;
            DialogueScreen.DrawBackground(g);
            p.Show(p.DrawPage);
            p.DrawPage ^= 1;
            p.ShowBack();
            var before = (short[])g.Screen.Full.Px.Clone();
            g.Dialogue.MenuActive = menu;
            int page = p.DrawPage;
            DialogueScreen.DrawPicture(g, 0, 0x150, 0);             // a picture outside the field, on the hidden page
            var drawn = p.Draw;
            DialogueScreen.ShowFrame(g);
            Assert.That(Pictures(drawn).Where(o => o.Entry == 5).Select(o => (o.Image, o.Row, o.Col)),
                        Is.EqualTo(new[] { (0, 8, 12), (1, 8, 116), (2, 166, 12), (3, 166, 116) }), "gfx_draw_res(0..3, ..., 105, 9): the corners");
            var full = g.Screen.Full.Px;
            int outside = 0x158 * 320 + 4;
            if (!menu)
            {
                Assert.That(p.DrawPage, Is.EqualTo(page ^ 1), "dlg2 step op17 frame menu=0: gfx_page_show(1), the draw page switched");
                Assert.That(full[outside], Is.EqualTo(drawn.Px[outside]), "the whole page is shown");
                Assert.That(p.Page[0].Px, Is.EqualTo(p.Page[1].Px), "gfx_page_show_back: both pages alike");
            }
            else
            {
                Assert.That(p.DrawPage, Is.EqualTo(page), "dlg2 step op17 frame menu=1: the draw page stays");
                Assert.That(full[outside], Is.EqualTo(before[outside]), "outside the field the page shown stands");
                int corner = 9 * 320 + 13;
                Assert.That(full[corner], Is.EqualTo(drawn.Px[corner]), "gfx_page_copy_region(1,8,12,200,144): the field with its corners is shown");
            }
        }

        [Test]
        public void APictureInStripsStaysInThePictureField()
        {
            var g = World();
            DialogueScreen.DrawPictureClipped(g, 0, 0, 0x90);
            var px = g.Screen.Pages.Draw.Px;
            var drawn = Enumerable.Range(0, 320 * 400).Where(i => px[i] != IndexedCanvas.Clear).ToList();
            Assert.That(drawn, Is.Not.Empty, "the picture's part inside the field is drawn");
            Assert.That(drawn.All(i => i % 320 >= 0xc && i % 320 <= 0x9b && i / 320 >= 8 && i / 320 <= 0xcf), "gfx_set_clip(8, 0xc, 0xcf, 0x9b): rows 8 to 0xcf, columns 0xc to 0x9b");
        }
    }
}
