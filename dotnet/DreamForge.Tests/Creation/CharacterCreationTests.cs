// SPDX-License-Identifier: GPL-3.0-only
// The steps of character creation through their screens (Simulation/Creation/CharacterCreation; revenloft-re
// src/game/chargen/chargen.c), the creation's entry from the title (Games/Strahd/StrahdTitle.CreateCharacters), the
// keypad keys of the presentation and the start option of the cards' pace. Expected values from revenloft-re's
// tests/expected/code1/chgen2.txt (wait.), chgen5.txt (class., sex., race., align., face., name.), chgen6.txt (main.,
// review., attr.), chfin.txt and tests/integ/chars1.txt (the clicks of two members). Without the game's files the cards
// draw nothing; the steps, the rules and the leave are the same.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using DreamForge.World;
using NUnit.Framework;

namespace DreamForge.Tests.Creation
{
    public class CharacterCreationTests
    {
        static CreationTables T => StrahdCreation.Tables;

        // A state without the game's files, its frames as the main loop's.
        static GameState Bare() => new GameState { FrameTicks = StrahdMainLoop.FrameTicks, TitleLayout = StrahdTitle.Layout };

        // A screen of the creation on `g` with its records set up, member `slot` being made, at screen `step`.
        static CreationScreen Screen(GameState g, int step, int slot = 0)
        {
            var s = new CreationState(T, StrahdsPossession.Profile.Saves);
            CreationRules.Init(s);
            if (slot >= 0) CreationRules.StartMember(s, slot);
            return new CreationScreen(g, StrahdCreation.Layout, s) { Step = step };
        }

        // The places the original's tests click (x = row, y = column): a card's corner + 5, the back card's corner, the accept card.
        const int Back = -1, Accept = -2, Escape = -3, KeyPlus = -4, KeyMinus = -5, KeyOther = -6, Typed = -7;
        static (int Row, int Col, int Buttons) Card(int card, int buttons = 1) => (T.CardRow[card] + 5, T.CardColumn[card] + 5, buttons);
        static (int Row, int Col, int Buttons) At(int what) => what switch
        {
            Back => (T.BackRow, T.BackColumn, 1),
            Accept => (T.CardRow[T.AcceptRowCard] + 5, T.CardColumn[T.AcceptColumnCard] + 5, 1),
            _ => (0, 0, what),                                      // a key: Buttons holds the kind
        };
        // A name typed into the name's field, character by character, then Enter (the code in Row).
        static IEnumerable<(int Row, int Col, int Buttons)> Name(string name) =>
            (name + "\r").Select(ch => ((int)ch, 0, Typed));
        // e_choice(r) of the original's tests: 0 back, 0xff accept, else card r - 1 with button 1 + (r & 1).
        static (int Row, int Col, int Buttons) Choice(int r) => r == 0 ? At(Back) : r == 0xff ? At(Accept) : Card(r - 1, 1 + (r & 1));

        /// <summary>What a driven sequence did: the events it posted, whether it ended, the ticks it ran, the inputs left.</summary>
        sealed class Run
        {
            public readonly List<GameEvent> Events = new List<GameEvent>();
            public bool Done;
            public int Ticks, Left;
        }

        // Runs `sequence` a tick at a time for at most `ticks` ticks. Whenever it polls the mouse a tick at a time (a wait
        // for a click: the last two waits each began right after a poll; a card's picture of one tick right after a poll
        // is not one), the next input goes in within one tick: a click (pressed and let go at its place) or a key tapped
        // (Escape, the keypad's + and -, another key).
        static Run Drive(GameState g, IEnumerable<Request> sequence, IEnumerable<(int Row, int Col, int Buttons)> inputs, int ticks = 30000)
        {
            var queue = new Queue<(int Row, int Col, int Buttons)>(inputs);
            var run = new Run();
            var runner = new SequenceRunner(sequence, g);
            var r = runner.Advance(0, null);
            int last = -2;
            bool polledBefore = false;
            for (int t = 1; r.Kind != RequestKind.Done && t <= ticks; t++)
            {
                while (g.Events.TryTake(out var e)) run.Events.Add(e);
                InputEvent[] input = null;
                bool polling = g.Input.BetweenPolls && polledBefore;
                polledBefore = g.Input.BetweenPolls;
                if (g.Input.TextEntry && g.Input.Key == 0 && queue.Count > 0 && queue.Peek().Buttons == Typed && t > last + 1)
                {
                    input = new[] { InputEvent.Key(queue.Dequeue().Row) };     // a character typed while the name is entered
                    last = t;
                }
                else if (polling && queue.Count > 0 && queue.Peek().Buttons != Typed && t > last + 1)
                {
                    var (row, col, buttons) = queue.Dequeue();
                    int scan = buttons switch { Escape => Keyboard.ScanEsc, KeyPlus => 0x4E, KeyMinus => 0x4A, KeyOther => 0x4B, _ => 0 };
                    input = scan != 0
                        ? new[] { InputEvent.KeyDown(scan), InputEvent.KeyUp(scan) }
                        : new[] { InputEvent.Pointer(buttons, col, row), InputEvent.Pointer(0, col, row) };
                    last = t;
                }
                r = runner.Advance(1, input);
                run.Ticks = t;
            }
            while (g.Events.TryTake(out var e)) run.Events.Add(e);
            run.Done = r.Kind == RequestKind.Done;
            run.Left = queue.Count;
            return run;
        }

        // The clicks of tests/integ/chars1.txt: two members, each a human fighter of lawful good, male, the first two
        // portraits, accepted and kept, named MEMBER 1 and MEMBER 2.
        static IEnumerable<(int, int, int)> TwoMembers()
        {
            foreach (int member in new[] { 0, 1 })
            {
                yield return Card(2 + member);                          // the member card of slot 0 / 1
                yield return Card(2);                                   // male
                yield return Card(0);                                   // human
                yield return Card(0);                                   // fighter (a human has no second class)
                yield return Card(0);                                   // lawful good
                yield return Card(member);                              // portrait 0 (taken by the first), then 1
                yield return Card(7);                                   // the stats card: accept
                yield return Card(2);                                   // keep
                foreach (var key in Name("MEMBER " + (member + 1))) yield return key;   // the name
            }
        }

        /// <summary>
        /// chgen2 "wait.": a button still down on entry is waited out, a click on nothing goes on waiting, a click on a card
        /// gives 1 + the card that holds it (cards 0 to 5, on the review screen 6 to 8; overlapping cards give the later)
        /// with the click's buttons; the keypad's + and - give 7 and 9 on the review screen only.
        /// </summary>
        [Test]
        public void TheWaitGivesTheCardUnderThePointer()
        {
            var first = new[] { 1, 2, 3, 4, 5, 6, 2, 3, 4 };
            var expected = new Dictionary<int, int[]> { { 0, first }, { 3, first }, { 5, first }, { 6, new[] { 0, 0, 7, 8, 0, 0, 7, 8, 9 } } };
            foreach (var (step, hits) in expected)
                for (int k = 0; k < 9; k++)
                {
                    var g = Bare();
                    var c = Screen(g, step);
                    (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (T.BackRow, T.BackColumn, 1);      // still down on the back card
                    var hit = new Out<int>();
                    var runner = new SequenceRunner(CharacterCreation.WaitChoice(c, hit), g);
                    var r = runner.Advance(0, null);
                    r = runner.Advance(1, new[] { InputEvent.Pointer(0, T.BackColumn, T.BackRow) });
                    r = runner.Advance(1, new[] { InputEvent.Pointer(2, 1, 1), InputEvent.Pointer(0, 1, 1) });  // on nothing
                    Assert.That(r.Kind, Is.Not.EqualTo(RequestKind.Done), $"step {step}, card {k}: a click on nothing waits on");
                    var (row, col, buttons) = Card(k, 1 + (k & 1));
                    r = runner.Advance(1, new[] { InputEvent.Pointer(buttons, col, row), InputEvent.Pointer(0, col, row) });
                    if (r.Kind != RequestKind.Done) r = runner.Advance(1, new[] { InputEvent.Pointer(1, T.BackColumn, T.BackRow), InputEvent.Pointer(0, T.BackColumn, T.BackRow) });
                    Assert.That(r.Kind, Is.EqualTo(RequestKind.Done), $"step {step}, card {k}");
                    Assert.That(hit.Value, Is.EqualTo(hits[k]), $"step {step}, card {k}");
                    if (hits[k] != 0) Assert.That(c.S.Buttons, Is.EqualTo(1 + (k & 1)), $"step {step}, card {k}: the buttons");
                }
            foreach (int step in new[] { 0, 3, 5, 6 })
                foreach (var (scan, code) in new[] { (0x4E, 7), (0x4A, 9), (0x4B, 0) })
                {
                    var g = Bare();
                    var c = Screen(g, step);
                    var hit = new Out<int>();
                    var runner = new SequenceRunner(CharacterCreation.WaitChoice(c, hit), g);
                    var r = runner.Advance(0, null);
                    r = runner.Advance(1, new[] { InputEvent.KeyDown(scan), InputEvent.KeyUp(scan) });
                    for (int t = 0; t < 3 && r.Kind != RequestKind.Done; t++) r = runner.Advance(1, null);
                    if (r.Kind != RequestKind.Done) r = runner.Advance(1, new[] { InputEvent.Pointer(1, T.BackColumn, T.BackRow), InputEvent.Pointer(0, T.BackColumn, T.BackRow) });
                    Assert.That(hit.Value, Is.EqualTo(step == 6 ? code : 0), $"step {step}, key {scan:x}");
                }
        }

        /// <summary>
        /// chgen5 "class.": the class screen per slot. A halfling fighter with the accept card at the second slot; a
        /// half-elf mage / thief (accept at the third); a gnome thief, a blank mage card, then cleric (ordered cleric /
        /// thief, no third slot); a dwarf fighter, back at the second slot (picks cleared), a blank card, back (the race
        /// screen); a dwarf cleric and fighter (ordered fighter / cleric); a half-elf with accept at the first slot
        /// (ignored), fighter, mage, accept.
        /// </summary>
        [TestCase(2, new[] { 1, 2, 0xff }, 0, -1, -1, 4)]
        [TestCase(1, new[] { 5, 6, 0xff }, 4, 5, -1, 4)]
        [TestCase(3, new[] { 6, 5, 4 }, 3, 5, -1, 4)]
        [TestCase(4, new[] { 1, 0, 2, 0 }, -1, -1, -1, 2)]
        [TestCase(4, new[] { 4, 1 }, 0, 3, -1, 4)]
        [TestCase(1, new[] { 0xff, 1, 5, 0xff }, 0, 4, -1, 4)]
        public void TheClassScreenAsTheOriginal(int race, int[] choices, int c0, int c1, int c2, int step)
        {
            var g = Bare();
            var c = Screen(g, CreationRules.StepClass);
            c.S.Current.Race = race;
            var run = Drive(g, CharacterCreation.Classes(c), choices.Select(Choice).Concat(Enumerable.Repeat(At(Back), 4)));
            Assert.That(run.Done, Is.True);
            Assert.That((c.S.Current.Class(0), c.S.Current.Class(1), c.S.Current.Class(2), c.Step), Is.EqualTo((c0, c1, c2, step)));
        }

        /// <summary>
        /// chgen5 "sex.", "race.", "align.": a card that is not one of the screen's goes on waiting, a blank card too;
        /// a pick goes into the record and the step goes on; back steps back.
        /// </summary>
        [Test]
        public void TheSexRaceAndAlignmentScreensAsTheOriginal()
        {
            (int Value, int Step) Sex(params int[] choices)
            {
                var g = Bare();
                var c = Screen(g, 0);
                Drive(g, CharacterCreation.Sex(c), choices.Select(Choice).Concat(Enumerable.Repeat(At(Back), 4)));
                return (c.S.Current.Sex, c.Step);
            }
            Assert.That(Sex(3), Is.EqualTo((0, 1)), "sex.s0: card 3 male");
            Assert.That(Sex(4), Is.EqualTo((1, 1)), "sex.s1: card 4 female");
            Assert.That(Sex(1, 4), Is.EqualTo((1, 1)), "sex.s3: card 1 is no sex card");
            Assert.That(Sex(5, 3), Is.EqualTo((0, 1)), "sex.s5: card 5 is no sex card");
            Assert.That(Sex(0).Step, Is.EqualTo(-1), "sex.s4: back");

            var gr = Bare();
            var cr = Screen(gr, 1);
            Drive(gr, CharacterCreation.Race(cr), new[] { Choice(6) });
            Assert.That((cr.S.Current.Race, cr.Step), Is.EqualTo((5, 2)), "race.s6: the sixth card, elf");

            (int Value, int Step) Align(int c0, int c1, params int[] choices)
            {
                var g = Bare();
                var c = Screen(g, 4);
                c.S.Current.SetClass(0, c0);
                c.S.Current.SetClass(1, c1);
                Drive(g, CharacterCreation.Alignment(c), choices.Select(Choice).Concat(Enumerable.Repeat(At(Back), 4)));
                return (c.S.Current.Alignment, c.Step);
            }
            Assert.That(Align(0, -1, 1), Is.EqualTo((0, 5)), "align.s0: a fighter, lawful good");
            Assert.That(Align(1, -1, 6, 4, 2).Step, Is.EqualTo(3), "align.s1: a paladin's blank cards, then back");
            Assert.That(Align(2, -1, 6, 5), Is.EqualTo((4, 5)), "a ranger: chaotic neutral is blank, chaotic good taken");
            Assert.That(Align(5, -1, 1, 2), Is.EqualTo((1, 5)), "a thief is never lawful good");
        }

        /// <summary>
        /// chgen5 "face.": the portraits of the member's sex; the one the other member made of the same sex uses is blank,
        /// the accept card turns the page, a click takes page + card. DF-E86 kept: on the third page the portrait 17 is
        /// blank, a click on it does nothing (face.x0).
        /// </summary>
        [Test]
        public void ThePortraitScreenAsTheOriginal()
        {
            var g = Bare();
            var c = Screen(g, CreationRules.StepPortrait);
            c.S.Current.Sex = 1;
            c.S.Made[1] = true;
            c.S.Party[1].Sex = 1;
            c.S.Party[1].Face = 2;
            var offered = new bool[6];
            CharacterCreation.PortraitsOffered(c, 0, offered);
            Assert.That(offered, Is.EqualTo(new[] { true, true, false, true, true, true }), "face.s2: the other's portrait 2 is blank");
            CharacterCreation.PortraitsOffered(c, 12, offered);
            Assert.That(offered, Is.EqualTo(new[] { true, true, true, true, true, false }), "DF-E86: portrait 17 is never offered");
            c.S.Party[1].Sex = 0;
            CharacterCreation.PortraitsOffered(c, 0, offered);
            Assert.That(offered.All(o => o), Is.True, "the other member's sex differs: all offered");

            var run = Drive(g, CharacterCreation.Portrait(c), new[] { At(Accept), At(Accept), Card(5), Card(0) }.Concat(Enumerable.Repeat(At(Back), 4)));
            Assert.That(run.Done, Is.True);
            Assert.That((c.S.Current.Face, c.Step), Is.EqualTo((12, 6)), "face.x0: the blank card 17 does nothing, card 0 of the third page is portrait 12");

            var gb = Bare();
            var cb = Screen(gb, CreationRules.StepPortrait);
            Drive(gb, CharacterCreation.Portrait(cb), new[] { At(Back) });
            Assert.That(cb.Step, Is.EqualTo(4), "face.s1: back to the alignment");
        }

        /// <summary>
        /// chgen6 "review." and "attr.": back steps back; reroll rolls anew; the stats card goes to keep (the name, made)
        /// or delete (gone); the editor selects the line under the pointer on the stat panel and raises and lowers it with
        /// the plus and minus cards and the keypad's + and - (a ranger's strength 18 in its percentile).
        /// </summary>
        [Test]
        public void TheReviewScreenAndTheEditorAsTheOriginal()
        {
            CreationScreen Review(params (int, int, int)[] inputs)
            {
                var g = Bare();
                var c = Screen(g, CreationRules.StepReview);
                c.S.Current.Race = CreationRules.RaceHuman;
                c.S.Current.SetClass(0, CreationRules.ClassFighter);
                Drive(g, CharacterCreation.Review(c), inputs.Concat(Enumerable.Repeat(At(Back), 4)));
                return c;
            }
            Assert.That(Review(At(Back)).Step, Is.EqualTo(5), "review.s0: back to the portrait");
            var kept = Review(new[] { Card(7), Card(2) }.Concat(Name("MEMBER 1")).ToArray());
            Assert.That((kept.Step, kept.S.Made[0], kept.S.Current.Status, kept.S.Current.Name), Is.EqualTo((7, true, 0, "MEMBER 1")), "review.s3: accepted and kept, named");
            var deleted = Review(Card(7), Card(3));
            Assert.That((deleted.Step, deleted.S.Made[0], deleted.S.Current.Status & CreationRules.StatusGone), Is.EqualTo((7, false, CreationRules.StatusGone)), "review.s4: deleted");

            var gr = Bare();
            var cr = Screen(gr, CreationRules.StepReview);
            cr.S.Current.Race = CreationRules.RaceHuman;
            cr.S.Current.SetClass(0, CreationRules.ClassFighter);
            var rolls = new List<byte[]>();
            var runner = new SequenceRunner(CharacterCreation.Review(cr), gr);
            var queue = new Queue<(int Row, int Col, int Buttons)>(new[] { Card(6), Card(6), At(Back) });
            var r = runner.Advance(0, null);
            rolls.Add((byte[])cr.S.Current.Record.Clone());
            for (int t = 0, last = -2; t < 400 && r.Kind != RequestKind.Done; t++)
            {
                InputEvent[] input = null;
                if (gr.Input.BetweenPolls && queue.Count > 0 && t > last + 1)
                {
                    last = t;
                    rolls.Add((byte[])cr.S.Current.Record.Clone());
                    var (row, col, b) = queue.Dequeue();
                    input = new[] { InputEvent.Pointer(b, col, row), InputEvent.Pointer(0, col, row) };
                }
                r = runner.Advance(1, input);
            }
            Assert.That(cr.Step, Is.EqualTo(5), "review.s2: two rerolls, then back");
            Assert.That(rolls[2].SequenceEqual(rolls[1]) || rolls[3].SequenceEqual(rolls[2]), Is.False, "each reroll rolls the member anew");

            // attr.x1: a ranger of strength 18/50: the line selected on the stat panel, raised by the plus card and the
            // keypad's +, lowered by the minus card and the keypad's -
            var g = Bare();
            var c = Screen(g, CreationRules.StepReview);
            var m = c.S.Current;
            m.Race = CreationRules.RaceHuman;
            m.SetClass(0, CreationRules.ClassRanger);
            CreationRules.BeginReview(c.S, 1);
            m.SetAbility(CreationRules.AbilityStrength, CreationRules.Rolled, 18);
            m.SetAbility(CreationRules.AbilityStrengthPercent, CreationRules.Rolled, 50);
            var panel = (T.CardRow[7] + 3, T.CardColumn[7] + 5, 1);                       // row 0x60 + 1: line 0, strength
            int percentile = -1;
            var edit = Drive(g, Edit(c, () => percentile = m.Ability(CreationRules.AbilityStrengthPercent, CreationRules.Rolled)),
                             new[] { panel, Card(6), At(KeyPlus), At(KeyPlus), Card(8), At(KeyMinus), At(Back) });
            Assert.That((edit.Done, edit.Left), Is.EqualTo((true, 0)));
            Assert.That(percentile, Is.EqualTo(50 + 1 + 2 - 1 - 1), "raised by the card and twice by +, lowered by the card and by -");
            Assert.That(c.S.StatSelected, Is.EqualTo(-1), "no line selected after the editor");
        }

        // The editor, then `after` (the record read before the screen's state is gone).
        static IEnumerable<Request> Edit(CreationScreen c, System.Action after)
        {
            yield return Request.Call(CharacterCreation.EditAttributes(c));
            after();
        }

        /// <summary>chgen5 "name.": capitals, digits and space only, Backspace, at most the most characters, the field's width (6 pixels a character as the original's test font, 48 the field).</summary>
        [TestCase(15, new[] { 'A', 'B', 'C' }, "ABC")]
        [TestCase(15, new[] { 'A', '\b', '\b', 'z', '#', ' ', '9' }, " 9")]
        [TestCase(15, new[] { 'W', 'W', 'W', 'W', 'W', 'W', 'W', 'W', 'W' }, "WWWWWWW")]
        [TestCase(5, new[] { 'A', 'B', 'C', 'D', 'E', 'F', 'G' }, "ABCDE")]
        [TestCase(15, new[] { 'Q', '\b', 'R', 'S', '\b', '\b', '\b', '\b', 'T' }, "T")]
        public void TheNameTakesAKeyAsTheOriginal(int max, char[] keys, string name)
        {
            string s = "";
            foreach (char k in keys) s = CharacterCreation.NameAfterKey(s, k, max, 48, t => 6 * t.Length, ch => 6);
            Assert.That(s, Is.EqualTo(name));
        }

        /// <summary>
        /// chgen6 "main.": the main loop gives 10 when both members are made, else 0 (main.s0 both made before, back;
        /// main.s1 none). chars1: two members made through every screen, then back: the party of two with their starting
        /// equipment (the smoke test).
        /// </summary>
        /// <summary>
        /// chargen_edit_name through the text entry: the name emptied, keys typed (a lower key and one too many ignored by
        /// the rule), Backspace takes the last off, Enter ends; the text entry is on while the name is typed and off after.
        /// Escape while the name is typed leaves the creation and switches the text entry off.
        /// </summary>
        [Test]
        public void TheNameIsTypedThroughTheTextEntry()
        {
            var g = Bare();
            var c = Screen(g, CreationRules.StepReview);
            c.S.Current.Name = "OLD";
            bool onWhileTyping = false;
            var keys = Name("AB").Take(2).Append(((int)'?', 0, Typed)).Append((CharacterCreation.KeyBackspace, 0, Typed)).Concat(Name("C"));
            var runner = new SequenceRunner(Watch(CharacterCreation.EditName(c, c.L.NameRow, c.L.NameMax), () => onWhileTyping |= g.Input.TextEntry), g);
            var run = DriveRunner(g, runner, keys);
            Assert.That((run.Done, run.Left, c.S.Current.Name, onWhileTyping, g.Input.TextEntry), Is.EqualTo((true, 0, "AC", true, false)));

            var ge = Bare();
            var ce = Screen(ge, CreationRules.StepReview);
            var escaped = DriveRunner(ge, new SequenceRunner(CharacterCreation.EditName(ce, ce.L.NameRow, ce.L.NameMax), ge),
                                      new[] { ((int)'A', 0, Typed) }, escapeAt: 40);
            Assert.That((escaped.Done, ce.Left, ce.S.Current.Name, ge.Input.TextEntry), Is.EqualTo((true, true, "A", false)), "Escape leaves");
        }

        /// <summary>The creation left drops the clicks and the menu request made while it ran (its own program in the original).</summary>
        [Test]
        public void LeavingTheCreationDropsItsMenuRequest()
        {
            var g = Bare();
            var party = new Out<Character[]>();
            var inputs = new[] { At(Back) };
            var runner = new SequenceRunner(Watch(CharacterCreation.Run(g, StrahdCreation.Layout, T, StrahdsPossession.Profile.Saves, i => 0, party), () => g.MenuRequest = 1), g);
            var run = DriveRunner(g, runner, inputs);
            Assert.That((run.Done, g.MenuRequest), Is.EqualTo((true, 0)));
        }

        // Runs `inner`, calling `each` before each of its requests (a probe into the state while it runs).
        static IEnumerable<Request> Watch(IEnumerable<Request> inner, System.Action each)
        {
            var runner = inner.GetEnumerator();
            for (;;)
            {
                each();
                if (!runner.MoveNext()) yield break;
                each();
                yield return runner.Current;
            }
        }

        // Drive with a runner of its own; `escapeAt` types Escape at that tick.
        static Run DriveRunner(GameState g, SequenceRunner runner, IEnumerable<(int Row, int Col, int Buttons)> inputs, int ticks = 30000, int escapeAt = -1)
        {
            var queue = new Queue<(int Row, int Col, int Buttons)>(inputs);
            var run = new Run();
            var r = runner.Advance(0, null);
            int last = -2;
            bool polledBefore = false;
            for (int t = 1; r.Kind != RequestKind.Done && t <= ticks; t++)
            {
                InputEvent[] input = null;
                bool polling = g.Input.BetweenPolls && polledBefore;           // a wait for a click, as in Drive
                polledBefore = g.Input.BetweenPolls;
                if (t == escapeAt) input = new[] { InputEvent.Key(CreationScreen.EscapeKey) };   // Escape typed: the presentation sends it so in text entry
                else if (g.Input.TextEntry && g.Input.Key == 0 && queue.Count > 0 && queue.Peek().Buttons == Typed && t > last + 1)
                {
                    input = new[] { InputEvent.Key(queue.Dequeue().Row) };
                    last = t;
                }
                else if (polling && queue.Count > 0 && queue.Peek().Buttons != Typed && t > last + 1)
                {
                    var (row, col, buttons) = queue.Dequeue();
                    input = new[] { InputEvent.Pointer(buttons, col, row), InputEvent.Pointer(0, col, row) };
                    last = t;
                }
                r = runner.Advance(1, input);
                run.Ticks = t;
            }
            run.Done = r.Kind == RequestKind.Done;
            run.Left = queue.Count;
            return run;
        }

        [Test]
        public void TwoMembersMadeThroughEveryScreenAreTheParty()
        {
            int Result(bool made)
            {
                var g = Bare();
                var c = Screen(g, 3, -1);
                c.S.Made[0] = c.S.Made[1] = made;
                var result = new Out<int>();
                Drive(g, CharacterCreation.MainLoop(c, result), new[] { At(Back) });
                return result.Value;
            }
            Assert.That((Result(true), Result(false)), Is.EqualTo((CharacterCreation.ExitPlay, CharacterCreation.ExitNone)));

            var gs = Bare();
            var party = new Out<Character[]>();
            var run = Drive(gs, CharacterCreation.Run(gs, StrahdCreation.Layout, T, StrahdsPossession.Profile.Saves, i => 0, party), TwoMembers().Append(At(Back)));
            Assert.That((run.Done, run.Left), Is.EqualTo((true, 0)), "all clicks taken, the creation left");
            Assert.That(party.Value, Has.Length.EqualTo(2), "two members");
            Assert.That(party.Value.Select(p => (p.Name, p.Race, p.ClassIds[0], p.ClassIds[1], p.Alignment, p.Sex, p.Portrait)),
                        Is.EqualTo(new[] { ("MEMBER 1", 0, 0, -1, 0, 0, 0), ("MEMBER 2", 0, 0, -1, 0, 0, 1) }));
            Assert.That(party.Value.All(p => p.Status == 0 && p.HitPoints > 0 && p.HitPoints == p.MaxHitPoints && p.BaseArmourClass == 10), Is.True, "finished records");
            var start = T.StartEquipment[CreationRules.ClassFighter, CreationRules.RaceHuman];         // a human fighter's row
            Assert.That(party.Value[0].Items.Take(10), Is.EqualTo(start.Pack.Take(10)), "the starting equipment's pack");
            Assert.That(party.Value[0].Items.Skip(14).Take(4), Is.EqualTo(new[] { start.Hand0, start.Hand1, start.Body, start.Head }), "and the hands, body and head");
            Assert.That(run.Events.Count(e => e.Kind == GameEventKind.FadeOutMusic), Is.EqualTo(1), "the music fades out");
            Assert.That((gs.Screen.FullOpen, gs.Screen.FullOverPlay), Is.EqualTo((false, false)), "the pages closed");
        }

        /// <summary>
        /// DF-E81 fixed: back on the member screen before both members are made comes back to the title (no party, the
        /// program goes on) where the original ended the program (exit code 0). chfin: Escape leaves with code 10, a party
        /// only when both are made; one member made gives none (the rules' Finish is asked only with both: finding 8 of
        /// area 3's review).
        /// </summary>
        [Test]
        public void LeavingWithoutBothMembersGivesNoPartyAndTheProgramGoesOn()
        {
            // the run, the party and what the leave threw (the rules' Finish on members not made reads past its tables)
            (Run Run, Character[] Party, string Thrown) Leave(IEnumerable<(int, int, int)> inputs)
            {
                var g = Bare();
                var party = new Out<Character[]>();
                try
                {
                    var run = Drive(g, CharacterCreation.Run(g, StrahdCreation.Layout, T, StrahdsPossession.Profile.Saves, i => 0, party), inputs);
                    return (run, party.Value, null);
                }
                catch (System.Exception e) { return (new Run(), party.Value, e.GetType().Name); }
            }
            var back = Leave(new[] { At(Back) });
            Assert.That((back.Run.Done, back.Party), Is.EqualTo((true, (Character[])null)), "DF-E81: back before both: no party, the sequence ends (the title comes again)");
            Assert.That(back.Run.Events.Any(e => e.Kind == GameEventKind.Exit), Is.False, "DF-E81: the program does not end");

            var escape = Leave(new[] { Card(2), Card(2), Card(0), At(Escape) });
            Assert.That((escape.Thrown, escape.Run.Done, escape.Party), Is.EqualTo(((string)null, true, (Character[])null)), "Escape on the class screen: no party");

            var one = Leave(TwoMembers().Take(8 + 9).Append(At(Escape)));
            Assert.That((one.Thrown, one.Run.Done, one.Run.Left, one.Party), Is.EqualTo(((string)null, true, 0, (Character[])null)), "finding 8: one member made, Escape: no party");

            var both = Leave(TwoMembers().Append(At(Escape)));
            Assert.That(both.Party, Has.Length.EqualTo(2), "chfin case 2: Escape with both made gives the party");
        }

        /// <summary>
        /// The creation's entry: create on the title runs the creation, and two members made end the title with the party
        /// (StrahdTitle.Run gives it to game_init's new game).
        /// </summary>
        [Test]
        public void CreateOnTheTitleMakesTheParty()
        {
            var g = Bare();
            var choice = new Out<int>();
            var party = new Out<Character[]>();
            var run = Drive(g, StrahdTitle.Run(g, new ProgramConfig { IntroDone = true }, GameLoad.Run, choice, party), Create().Concat(TwoMembers()).Append(At(Back)));
            Assert.That((run.Done, run.Left, choice.Value), Is.EqualTo((true, 0, TitleScreen.Create)));
            Assert.That(party.Value?.Select(p => p.Name), Is.EqualTo(new[] { "MEMBER 1", "MEMBER 2" }));
        }

        /// <summary>
        /// The smoke test on Strahd's real data: the title's create, the creation's screens with the game's pictures and
        /// texts, two members made, and the new game with them in the game's party.
        /// </summary>
        [Test]
        public void ANewGameWithTheCreatedPartyOnTheRealData()
        {
            var profile = StrahdsPossession.Profile;
            var levels = LevelsFile.Open(GameData.Require(profile.Key, "LEVELS.DAT"));
            var g = GameWorld.Create(profile, levels, name => System.IO.File.ReadAllBytes(GameData.Require(profile.Key, name)));
            var save = SaveGame.Open(GameData.RequireSave(profile.Key), profile.Saves);
            var choice = new Out<int>();
            var party = new Out<Character[]>();
            var run = Drive(g, StrahdTitle.Run(g, new ProgramConfig { IntroDone = true }, GameLoad.Run, choice, party), Create().Concat(TwoMembers()).Append(At(Back)), 30000);
            Assert.That((run.Done, run.Left, choice.Value), Is.EqualTo((true, 0, TitleScreen.Create)), "the title ended with the party made");
            TestWorld.RunClicking(g, StrahdTitle.NewGame(g, save, party.Value));
            Assert.That((g.Party[0].Name, g.Party[1].Name, g.Party[2].IsEmpty, g.Party[3].IsEmpty), Is.EqualTo(("MEMBER 1", "MEMBER 2", true, true)));
            Assert.That(g.Party[0].Items.Count(i => i >= 0), Is.GreaterThan(0), "the starting equipment");
            Assert.That(g.Screen.FullOpen, Is.False, "the title and the creation closed");
        }

        /// <summary>
        /// game_init after a creation on Strahd's real data: the effects' and the music's switches as GAME.OPT has them
        /// (SoundQueue.SetEnabled, StrahdMainLoop.NextRunMusic), though the creation had the effects on (DF-E117); with the
        /// music on the start level's song (group 0, song 1) at game_init's volume 90, with it off none; with the effects
        /// off a sample asked for plays nothing.
        /// </summary>
        [TestCase(0, 1)]
        [TestCase(1, 0)]
        public void ANewGameTakesTheSoundAndMusicSwitchesFromTheOptions(int sound, int music)
        {
            var profile = StrahdsPossession.Profile;
            var levels = LevelsFile.Open(GameData.Require(profile.Key, "LEVELS.DAT"));
            var g = GameWorld.Create(profile, levels, name => System.IO.File.ReadAllBytes(GameData.Require(profile.Key, name)));
            var save = SaveGame.Open(GameData.RequireSave(profile.Key), profile.Saves);
            var store = new Screens.OptionsScreenTests.MemoryStore { File = new byte[] { 3, 1, 0, 1, 1, 70, (byte)sound, (byte)music, 9, 1, 1, 0, 0, 0 } };
            var run = Drive(g, StrahdMainLoop.GameInit(g, save, new ProgramConfig { IntroDone = true, Options = store }), Create().Concat(TwoMembers()).Append(At(Back)), 30000);
            Assert.That((run.Done, run.Left, g.Party[1].Name), Is.EqualTo((true, 0, "MEMBER 2")), "the creation made the party, the new game began");
            var afterCreation = run.Events.Skip(run.Events.FindLastIndex(e => e.Kind == GameEventKind.FadeOutMusic) + 1);
            Assert.That(afterCreation.Where(e => e.Kind == GameEventKind.PlayMusic).Select(e => (e.Sound.Group, e.Sound.Song, e.Sound.Volume)),
                        Is.EqualTo(music != 0 ? new[] { (0, 1, StrahdMainLoop.GameInitVolume) } : new (int, int, int)[0]), "the start level's song after the creation's music faded");
            Assert.That((g.Sound.Enabled, g.Music.Enabled), Is.EqualTo((sound != 0, music != 0)), "the switches as GAME.OPT");
            SoundQueue.Play(g, 1);
            Assert.That(g.Events.TryTake(out var played) && played.Kind == GameEventKind.PlaySample, Is.EqualTo(sound != 0), "a sample plays only with the effects on");
        }

        // The title menu's create entry: the pointer there first (the menu reads the press before the pointer), then the click.
        static IEnumerable<(int, int, int)> Create() => new[] { (310, 100, 0), (310, 100, 1) };

        /// <summary>
        /// "-card-pace" on the command line sets the creation's card pace (CreationLayout.FrameTicks) and says so; without
        /// it, with a bad value or without creation screens the game's own pace holds, a bad value and a missing table said.
        /// </summary>
        [Test]
        public void TheCardPaceIsGivenOnTheCommandLine()
        {
            const string player = "/games/DreamForge/DreamForge.x86_64";
            var l = new CreationLayout { FrameTicks = 2 };
            var set = GameProfile.CreationPaceFromArguments(new[] { player, "-game", "strahd", "-CARD-PACE", " 5 " }, l, out var errors);
            Assert.That((l.FrameTicks, errors.Count), Is.EqualTo((5, 0)));
            Assert.That(set, Is.EqualTo(new[] { "-card-pace 5: each picture of the cards' animations stands 5 ticks (CreationLayout.FrameTicks)" }), "the line the log shows with [SIM]");

            Assert.That(GameProfile.CreationPaceFromArguments(new[] { player, "-spell-fx", "3" }, l, out errors), Is.Empty);
            Assert.That((l.FrameTicks, errors.Count), Is.EqualTo((5, 0)), "no option, no change, no error");
            Assert.That(GameProfile.CreationPaceFromArguments(new[] { player, "-card-pace", "-1" }, l, out errors), Is.Empty);
            Assert.That(l.FrameTicks, Is.EqualTo(5), "nothing of a bad value is taken");
            Assert.That(errors, Is.EqualTo(new[] { "-card-pace needs ticks of the game clock (0 or more, 18.2 a second); the game's own value holds" }));
            Assert.That(GameProfile.CreationPaceFromArguments(new[] { player, "-card-pace", "4" }, null, out errors), Is.Empty);
            Assert.That(errors, Is.EqualTo(new[] { "-card-pace: the game has no character creation screens" }));
        }

        /// <summary>The keypad's + and - go in as the original's scan codes, whose codes are the ones the creation's review screen reads.</summary>
        [Test]
        public void TheKeypadsPlusAndMinusReachTheCreation()
        {
            int Code(string key) => SimulationKeys.Table.Where(e => e.Key == key).Select(e => Keyboard.CodeTable[e.Scan]).FirstOrDefault();
            Assert.That((Code("NumpadPlus"), Code("NumpadMinus")), Is.EqualTo((CharacterCreation.KeypadPlus, CharacterCreation.KeypadMinus)));
        }
    }
}
