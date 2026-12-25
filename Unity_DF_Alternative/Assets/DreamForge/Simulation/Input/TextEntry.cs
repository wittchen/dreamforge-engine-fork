// SPDX-License-Identifier: GPL-3.0-only
// Text entry: what the original's line editors share (the automap's note, the member's name, the save's name, the
// manual check's word; revenloft-re src/game/ui/automap.c automap_edit_note, src/game/chargen/chargen.c
// chargen_edit_name, src/game/save/save.c save_edit_slot_name, src/game/ui/frontend.c front_manual_word_check). Each
// waits for a key (eng_next_event with ENG_EVENT_WAIT), appends it when its own filter and limits let it, takes the
// last character back on Backspace and ends on Enter or Escape (the note on Escape, the name and the manual word on
// Enter, the save's name on both); each draws its text and its cursor itself. The editors
// stay with their screens and use this: they switch text entry on (the presentation then sends typed keys,
// InputEvent.Key, instead of the game's key table), wait with WaitKey, hand each code to Step and switch it off at
// their end (docs/architecture.md, "Control flow").
using System;
using System.Collections.Generic;
using System.Text;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>What a key did to the line (<see cref="TextEntry.Step"/>).</summary>
    public enum TextEntryResult
    {
        /// <summary>Nothing: a key the filter or the limits refuse, or Backspace on an empty line.</summary>
        None,
        /// <summary>A character went on or came off: the editor draws the line again.</summary>
        Changed,
        /// <summary>Enter (code 0x0d); the line is unchanged.</summary>
        Enter,
        /// <summary>Escape (code 0x1b); the line is unchanged.</summary>
        Escape,
    }

    /// <summary>The text a line editor builds: the key codes taken, as characters (their codes).</summary>
    public sealed class TextLine
    {
        readonly StringBuilder text = new StringBuilder();

        /// <summary>A line that starts with <paramref name="start"/> (the save's old name, the manual check's first letter).</summary>
        public TextLine(string start = "")
        {
            text.Append(start ?? "");
        }

        public string Text => text.ToString();
        public int Length => text.Length;

        /// <summary>Puts the character of <paramref name="code"/> at the end (an editor's own, the note's line break).</summary>
        public void Append(int code) => text.Append((char)code);

        /// <summary>Takes the last character off; false when the line is empty.</summary>
        public bool RemoveLast()
        {
            if (text.Length == 0) return false;
            text.Length--;
            return true;
        }

        /// <summary>Empties the line (the save's name at the first key typed).</summary>
        public void Clear() => text.Clear();

        public override string ToString() => Text;
    }

    public static class TextEntry
    {
        /// <summary>The codes that edit and end a line (include/keys.h KEY_BACKSPACE, KEY_ENTER, KEY_ESCAPE).</summary>
        public const int Backspace = 8, Enter = 0x0d, Escape = 0x1b;

        /// <summary>Text entry on: the presentation sends typed keys as their codes (InputEvent.Key) and none of the game's key table or the engine's keys.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the original's keyboard reads every key at all times; the presentation needs to know when keys are text")]
        public static void Begin(GameState g) => g.Input.TextEntry = true;

        /// <summary>Text entry off: the game's key table goes in again; keys still held from the text stay out until let go.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the original's keyboard reads every key at all times; the presentation needs to know when keys are text")]
        public static void End(GameState g) => g.Input.TextEntry = false;

        /// <summary>
        /// A key typed in text entry (InputEvent.Key): the key of the original's keyboard that gives <paramref name="code"/>
        /// (the first in the code table) goes down. Its release is not sent: the key stays the current key until a read
        /// takes it or the next typed key replaces it, as the original's wait takes it while the key is down. Its hot keys
        /// would work as on that key, but typed text requests neither the pause (P, DF-E110) nor the Space latch that
        /// captures the mouse (Space, DF-E111). A code no key gives does nothing, nor does a German letter in a game whose
        /// fonts have none (<see cref="ScreenArt.HasUmlauts"/>).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the presentation sends a typed character, not the key's press and release; the press goes in and the release is left out, " +
                                               "so a key typed while the game draws is still there at its next read")]
        [OriginalBug("DF-E110", "the fork's find, not in revenloft-re's list: a P typed in a line editor requested the pause as the key does anywhere; the game menu clears " +
                                "the request when it closes, the automap opened by the Detect Enemies charge did not, so the pause screen followed a note with a P",
                     "a P typed in text entry requests no pause (owner's decision of 19.12.2026)", "src/engine/input/hwevent.c kbd_hot_key, src/game/items/use.c:974")]
        [OriginalBug("DF-E111", "the fork's find, not in revenloft-re's list: a space typed in a line editor set the Space latch as the key does anywhere; nothing " +
                                "clears it on the way back, so the main loop's next round took it and captured the mouse (or let it go) after a note or a save's name with a space",
                     "a space typed in text entry sets no Space latch (owner's decision of 19.12.2026)", "src/engine/input/hwevent.c kbd_on_key, src/app/code2/main.c:347")]
        public static void Typed(GameState g, int code)
        {
            if (code <= 0) return;
            if (IsUmlaut(code))
            {
                if (g.Art?.HasUmlauts == true) Keyboard.OnUmlaut(g, code);
                return;
            }
            int scan = Array.IndexOf(Keyboard.CodeTable, code);
            if (scan <= 0) return;
            Keyboard.OnKey(g, scan);
            if (scan == Keyboard.ScanP) g.Input.QueueFlags &= ~Keyboard.QueueKey;       // DF-E110: text, not the pause
            if (scan == Keyboard.ScanSpace) g.Input.QueueFlags &= ~Keyboard.QueueSpace; // DF-E111: text, not the mouse capture
            if (scan == Keyboard.ScanEsc) g.Input.EscapeInWait = false;                 // it ends the text, not the screen behind it
        }

        /// <summary>
        /// Waits for a key and gives its code (eng_next_event with ENG_EVENT_WAIT): a key wait polled once a tick,
        /// <paramref name="code"/> gets the first code that is not 0.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/input/events.c", "eng_next_event")]
        [NotOriginal(NotOriginalKind.Addition, "a key without a code (0) is waited over; the original returns 0 for it, which the save's name takes as its first key. " +
                                               "In text entry no such key comes: the presentation sends only keys with a code")]
        public static IEnumerable<Request> WaitKey(Out<int> code)
        {
            var key = new Out<int>();
            do yield return Request.WaitInput(InputMask.Key, 1, key);
            while (key.Value == 0);
            code.Value = key.Value;
        }

        /// <summary>
        /// One key <paramref name="code"/> for <paramref name="line"/>: Escape and Enter are reported (the line unchanged;
        /// which of them ends the line is the editor's: the note ends on Escape, the name and the manual word on Enter,
        /// the save's name on both),
        /// Backspace takes the last character off, any other code goes on the end when <paramref name="accepts"/> lets the
        /// code in, the line is shorter than <paramref name="maxLength"/> and <paramref name="fits"/> (the text so far, the
        /// code) says there is room (the editor's pixel width, the notes' room). What an editor does beyond this (the note's
        /// line break on Enter, the save's name cleared at the first key) it does around the call.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/automap.c", "automap_edit_note")]
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_edit_name")]
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_edit_slot_name")]
        [PortedFrom("revenloft-re", "src/game/ui/frontend.c", "front_manual_word_check")]
        public static TextEntryResult Step(TextLine line, int code, Func<int, bool> accepts, int maxLength, Func<string, int, bool> fits = null)
        {
            if (code == Escape) return TextEntryResult.Escape;
            if (code == Enter) return TextEntryResult.Enter;
            if (code == Backspace) return line.RemoveLast() ? TextEntryResult.Changed : TextEntryResult.None;
            if (!accepts(code) || line.Length >= maxLength) return TextEntryResult.None;
            if (fits != null && !fits(line.Text, code)) return TextEntryResult.None;
            line.Append(code);
            return TextEntryResult.Changed;
        }

        // The C library's character classes in the "C" locale (ctype.h), for the editors' filters.

        /// <summary>A digit or a letter of either case (isalnum).</summary>
        [NotOriginal(NotOriginalKind.Inferred, "codes from 0x80 up (the function and cursor keys' 0x100 and more) are none; how the original's library treats them is not read")]
        public static bool IsAlnum(int code) => code >= '0' && code <= '9' || code >= 'A' && code <= 'Z' || code >= 'a' && code <= 'z';

        /// <summary>A printing character that is neither a letter, a digit nor the space (ispunct).</summary>
        [NotOriginal(NotOriginalKind.Inferred, "codes from 0x80 up are none, as for IsAlnum")]
        public static bool IsPunct(int code) => code > ' ' && code < 0x7f && !IsAlnum(code);

        /// <summary>
        /// One of the four German letters the German program's keys give and its editors take: the capitals Ä, Ö, Ü and ß,
        /// as code page 437 codes.
        /// </summary>
        [PortedFrom("strahd-de-code2", "0x0005f628")]
        public static bool IsUmlaut(int code) => code == 0x8e || code == 0x99 || code == 0x9a || code == 0xe1;

        /// <summary>The space, tab, line feed, vertical tab, form feed or carriage return (isspace).</summary>
        [NotOriginal(NotOriginalKind.Inferred, "codes from 0x80 up are none, as for IsAlnum")]
        public static bool IsSpace(int code) => code == ' ' || code >= 9 && code <= 13;
    }
}
