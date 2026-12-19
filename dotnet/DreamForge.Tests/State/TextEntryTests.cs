// SPDX-License-Identifier: GPL-3.0-only
// Text entry (Simulation/Input/TextEntry.cs): the step the original's line editors share (revenloft-re
// src/game/ui/automap.c automap_edit_note, src/game/chargen/chargen.c chargen_edit_name, src/game/save/save.c
// save_edit_slot_name, src/game/ui/frontend.c front_manual_word_check), a typed key on the way through the original's
// keyboard, and a line editor run on the game state that switches text entry on and off.
using System.Collections.Generic;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.State
{
    public class TextEntryTests
    {
        /// <summary>
        /// The step with the member's name's rules (A to Z, 0 to 9, space; at most 4 characters; the width as the pixel
        /// check, here 3 pixels a character and 10 in all): the filter, the length, the width, Backspace, Enter, Escape.
        /// </summary>
        [Test]
        public void StepAppendsWhatTheFilterAndTheLimitsLetIn()
        {
            var line = new TextLine();
            bool Name(int c) => c >= 'A' && c <= 'Z' || c == ' ' || c >= '0' && c <= '9';
            bool Fits(string text, int c) => 3 * (text.Length + 1) <= 10;
            TextEntryResult Key(int c) => TextEntry.Step(line, c, Name, 4, Fits);

            Assert.That(Key('a'), Is.EqualTo(TextEntryResult.None), "small letters are not in the name's filter");
            Assert.That(Key('A'), Is.EqualTo(TextEntryResult.Changed));
            Assert.That(Key('-'), Is.EqualTo(TextEntryResult.None), "nor punctuation");
            Assert.That((Key('7'), Key(' ')), Is.EqualTo((TextEntryResult.Changed, TextEntryResult.Changed)));
            Assert.That((Key('B'), line.Text), Is.EqualTo((TextEntryResult.None, "A7 ")), "the fourth would be 12 pixels wide");
            Assert.That((Key(TextEntry.Backspace), line.Text), Is.EqualTo((TextEntryResult.Changed, "A7")));
            Assert.That((Key(TextEntry.Enter), line.Text), Is.EqualTo((TextEntryResult.Enter, "A7")), "Enter leaves the line");
            Assert.That((Key(TextEntry.Escape), line.Text), Is.EqualTo((TextEntryResult.Escape, "A7")), "Escape leaves the line");
            for (int i = 0; i < 3; i++) Key(TextEntry.Backspace);
            Assert.That((Key(TextEntry.Backspace), line.Text), Is.EqualTo((TextEntryResult.None, "")), "Backspace on an empty line does nothing");

            var save = new TextLine("ABC");
            Assert.That((TextEntry.Step(save, 'D', TextEntry.IsAlnum, 3), save.Text), Is.EqualTo((TextEntryResult.None, "ABC")), "the length limit, without a width check");
        }

        /// <summary>The C library's classes in the "C" locale, and none for the keys' codes from 0x80 up (arrows 0x148).</summary>
        [Test]
        public void CharacterClassesAreTheCLocales()
        {
            Assert.That((TextEntry.IsAlnum('Z'), TextEntry.IsAlnum('z'), TextEntry.IsAlnum('0'), TextEntry.IsAlnum('-')), Is.EqualTo((true, true, true, false)));
            Assert.That((TextEntry.IsPunct('-'), TextEntry.IsPunct('`'), TextEntry.IsPunct('~'), TextEntry.IsPunct(' '), TextEntry.IsPunct('A')), Is.EqualTo((true, true, true, false, false)));
            Assert.That((TextEntry.IsSpace(' '), TextEntry.IsSpace(9), TextEntry.IsSpace(13), TextEntry.IsSpace('A')), Is.EqualTo((true, true, true, false)));
            Assert.That((TextEntry.IsAlnum(0x148), TextEntry.IsPunct(0x148), TextEntry.IsSpace(0x148), TextEntry.IsPunct(0x7f)), Is.EqualTo((false, false, false, false)));
        }

        /// <summary>
        /// A typed key goes in as the press of the original's key that gives its code (the code table): the event reader
        /// returns that code; the key stays until it is read, and a code no key gives does nothing. P is read as text and
        /// requests no pause, where the original's key (CODE.2's hot key) does (DF-E110), and a space sets no Space latch,
        /// which the main loop would take to capture the mouse (DF-E111; both the owner's decisions).
        /// </summary>
        [Test]
        public void ATypedKeyIsTheOriginalKeysPress()
        {
            var g = new GameState();
            IRunnerHooks hooks = g;
            foreach (int code in new[] { 'Q', '1', '-', ' ', TextEntry.Backspace, TextEntry.Enter, TextEntry.Escape, '/', 9 })
            {
                hooks.Input(InputEvent.Key(code));
                Assert.That(Keyboard.Pending(g), Is.True, $"{code:x2} pending");
                Assert.That(Keyboard.NextEvent(g, true), Is.EqualTo(code), $"{code:x2} read back");
            }
            hooks.Input(InputEvent.Key('a'));
            Assert.That(Keyboard.Pending(g), Is.False, "no key gives a small letter");
            hooks.Input(InputEvent.Key('P'));
            Keyboard.Drain(g);
            Assert.That((g.PauseRequested, Keyboard.NextEvent(g, true)), Is.EqualTo((0, (int)'P')), "P is read, no pause requested");
            hooks.Input(InputEvent.Key(' '));
            Assert.That((Keyboard.TakeSpace(g), Keyboard.NextEvent(g, true)), Is.EqualTo((0, (int)' ')), "a space is read, no Space latch");
        }

        /// <summary>
        /// A line editor on the game state (SequenceRunner with the state): text entry is on while it waits for keys, the
        /// keys typed (in one frame and in later ones) build the line, Enter ends it and text entry is off again.
        /// </summary>
        [Test]
        public void ALineEditorSwitchesTextEntryOnAndOff()
        {
            var g = new GameState();
            var line = new TextLine();
            var runner = new SequenceRunner(Editor(g, line), g);
            Assert.That(runner.Advance(1, null).Kind, Is.EqualTo(RequestKind.WaitInput));
            Assert.That(g.Input.TextEntry, Is.True, "on while the editor waits");
            runner.Advance(1, new[] { InputEvent.Key('N'), InputEvent.Key('O') });
            runner.Advance(1, new[] { InputEvent.Key('T'), InputEvent.Key(TextEntry.Backspace) });
            runner.Advance(2, new[] { InputEvent.Key('E') });
            Assert.That((line.Text, g.Input.TextEntry), Is.EqualTo(("NOE", true)));
            var r = runner.Advance(1, new[] { InputEvent.Key(TextEntry.Enter) });
            Assert.That((r, line.Text, g.Input.TextEntry), Is.EqualTo((Request.Done, "NOE", false)), "Enter ends it, text entry off");
        }

        static IEnumerable<Request> Editor(GameState g, TextLine line)
        {
            TextEntry.Begin(g);
            var key = new Out<int>();
            TextEntryResult result;
            do
            {
                yield return Request.Call(TextEntry.WaitKey(key));
                result = TextEntry.Step(line, key.Value, c => TextEntry.IsAlnum(c) || TextEntry.IsPunct(c) || c == ' ', 0x31);
            } while (result != TextEntryResult.Enter && result != TextEntryResult.Escape);
            TextEntry.End(g);
        }
    }
}
