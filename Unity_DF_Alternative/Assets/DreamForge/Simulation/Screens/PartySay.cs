// SPDX-License-Identifier: GPL-3.0-only
// A party member says a line (revenloft-re src/game/ui/hud.c, hud_party_say): the line in a stone bubble over the
// view with the member's portrait, and the game stands until the player clicks.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class PartySay
    {
        /// <summary>The text: first row, column, rows per line, width, font; centred on the screen.</summary>
        public const int TextRow = 0x7e, TextCol = 0x55, LineStep = 0xc, TextWidth = 0x96, Font = 1;
        /// <summary>The bubble's stone frame: row, column, and its columns; its rows grow with the lines.</summary>
        public const int FrameRow = 0x20, FrameCol = 0x50, FrameCols = 0xa0;
        /// <summary>Where the portrait goes, and its rows; a picture of another height moves the text and the frame's end with it.</summary>
        public const int PortraitRow = 0x24, PortraitCol = 0x86, PortraitRows = 0x50;
        /// <summary>The ticks before a changing picture's first change and between the next ones.</summary>
        const int FirstChange = 9, NextChange = 6;
        /// <summary>The status bits of a member who is dead or gone (MEMBER_DEAD, MEMBER_GONE).</summary>
        public const int Dead = 0x4000, Gone = 0x8000;

        /// <summary>
        /// Member <paramref name="member"/> says string <paramref name="line"/> of the game's strings, its [several|one]
        /// groups resolved: the text is wrapped once to count its lines (one more for the frame), the stone frame drawn
        /// over it, the portrait, the text again. The page is shown; then 9 ticks, and the buttons released, pressed and
        /// released before the page closes and the queued clicks are dropped. The line also goes to the presentation's log
        /// as an event. With <paramref name="voice"/> (g_speech_voice, 0 none) the member speaks it from the voices
        /// (<see cref="SoundQueue.PlayVoice"/>, the voice sound base plus it) while the page shows, and it stops at the
        /// click; the wait is the click's alone, with or without sound, unless the game's pages go with the voice
        /// (<see cref="WorldNumbers.VoiceEndsPage"/>) and the line is not German (<see cref="ScreenArt.InGerman"/>); in a
        /// conversation a key ends a German one as well, as those of <see cref="DialogueScreen.SayLine"/>. A number from <see cref="FirstStranger"/> on is a
        /// figure's picture instead of a member (<see cref="CharacterTextLayout.StrangerOffset"/>), or what the game shows for
        /// it (<see cref="IStoryHooks.SpeakerPicture"/>), some of them changing while the page stands; under a German line
        /// only until its voice is over, then the first picture stays, whose mouth is shut.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_party_say")]
        [PortedFrom("menzo-code2", "0x000344f4")]
        [PortedFrom("prophet-code2", "0x000385c0, 0x000387f4, 0x00038bac, 0x00038d44")]
        [NotOriginal(NotOriginalKind.Addition, "g_speech_voice, which the callers set before and hud_party_say cleared after, is a parameter; a game without voices (no voice sound base) speaks none")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: under a German line that outlasts its English voice the speaker's picture stops changing with the voice")]
        public static IEnumerable<Request> Say(GameState g, int member, int line, int voice = 0)
        {
            g.Events.Post(GameEventKind.PartySays, line, member);
            var art = g.Art;
            var font = art?.Font(g.DialogueLayout?.Font ?? Font);
            var page = g.Screen.OpenPage();
            string text = ExpandAlternatives(g, art?.Text(line) ?? "");
            var own = art != null && member >= FirstStranger ? g.Story?.SpeakerPicture(member) : null;
            var sheet = own == null ? null : art.Sheet(own.Value.File, own.Value.Entry);
            int rows = sheet == null ? PortraitRows : sheet.Count * sheet.Height, textRow = TextRow - PortraitRows + rows;
            int lines = TextWrap.Draw(page, font, true, textRow, TextCol, LineStep, TextWidth, text) + 1;
            (g.SaveScreen?.Panel ?? MessagePanelLayout.Default).Frame(page, art, g.Random, FrameRow, FrameCol, lines * 0xc + rows + 0xe, FrameCols);
            var c = member >= 0 && member < g.Party.Length ? g.Party[member] : null;
            if (art != null && c != null && art.PortraitBase >= 0) page.Draw(art.Sprite(1, Portrait(art, c), 0), PortraitCol, PortraitRow);
            else if (art != null && member >= FirstStranger && art.PortraitBase >= 0 && own == null)
                page.Draw(art.Sprite(1, art.PortraitBase + art.Portraits.StrangerOffset + member, 0), PortraitCol, PortraitRow);
            TextWrap.Draw(page, font, true, textRow, TextCol, LineStep, TextWidth, text);
            var under = sheet != null && own.Value.Turns > 1 ? new IndexedCanvas(page.Width, page.Height) : null;
            under?.CopyFrom(page);
            void Show(bool still = false)
            {
                if (under != null) page.CopyFrom(under);
                int entry = own.Value.Entry + (under != null && !still ? g.Random.Next() * own.Value.Turns >> 15 : 0);
                PicturePage.DrawWhole(page, art.Sheet(own.Value.File, entry), entry, PortraitRow, under != null ? PortraitCol : PicturePage.CentreCol - sheet.Width / 2);
            }
            if (sheet != null) Show();
            bool speaks = voice != 0 && g.Dialogue.VoiceSoundBase >= 0;
            if (speaks) SoundQueue.PlayVoice(g, g.Dialogue.VoiceSoundBase + voice);     // snd_play_voice
            g.Screen.Version++;
            g.Input.MovePanelActive = 0;
            g.Input.ViewZoneActive = 0;
            bool german = art?.InGerman(line) == true, keys = german && g.UiScreen == Conversation.ScreenConversation;
            bool ends = speaks && g.Numbers.VoiceEndsPage && !german && SoundQueue.IsPlaying(g);      // no voice is heard: the page stands until a click
            bool stills = under != null && speaks && german && SoundQueue.IsPlaying(g);     // the mouth stops with the voice
            int shown = 0, change = FirstChange;
            IEnumerable<Request> While(Func<bool> waits)
            {
                while (waits() && !(ends && !SoundQueue.IsPlaying(g)))
                {
                    if (stills && !SoundQueue.IsPlaying(g))
                    {
                        stills = false;
                        change = int.MaxValue;
                        Show(still: true);
                        g.Screen.Version++;
                    }
                    if (under != null && shown > change)
                    {
                        Show();
                        g.Screen.Version++;
                        change = shown + NextChange;
                    }
                    yield return Request.Frame(1);
                    shown++;
                }
            }
            if (under == null && !ends) yield return Request.WaitInput(InputMask.None, 9);
            else yield return Request.Call(While(() => shown < 9));
            yield return Request.Call(While(() => Mouse.PollButtons(g) != 0));
            int pressed = g.Input.KeyPresses;
            yield return Request.Call(While(() => Mouse.PollButtons(g) == 0 && !(keys && g.Input.KeyPresses != pressed) && !Keyboard.Back(g)));
            if (keys && g.Input.KeyPresses != pressed) Keyboard.Answered(g);
            yield return Request.Call(While(() => Mouse.PollButtons(g) != 0));
            g.Screen.ClosePage();
            g.Screen.Pages.ShowBack();      // the page shown copied to the draw page, as hud_party_say leaves the two pages
            WorldClicks.Flush(g);
            if (speaks) SoundQueue.Stop(g);
        }

        /// <summary>The first speaker's number that is no member of the party.</summary>
        public const int FirstStranger = 10;

        /// <summary>The status bits that keep a member from speaking and from acting; those of a companion.</summary>
        const int Silent = 0xF240, Companion = 0x80;

        /// <summary>Whether member <paramref name="m"/> can say something.</summary>
        public static bool CanSpeak(GameState g, int m) => g.Party[m] != null && (g.Party[m].Status & Silent) == 0;

        /// <summary>From a member by chance the first who is no companion, and from there the first who can speak; -1 when nobody can.</summary>
        [PortedFrom("menzo-code2", "0x000346e4")]
        [OriginalBug("DF-E402", "with nobody able to act the search never ended", "nobody (-1), and nothing is said, as in Strahd's Possession (B080)", "0x000346e4")]
        [PortedFrom("prophet-code2", "0x00038f34")]
        [OriginalBug("DF-E525", "with nobody able to act but the one people that never speaks for the party, the search never ended",
                     "that one gives the answer in a conversation, and a remark is not made (owner, 22 December 2026)", "0x00038f34")]
        public static int RandomSpeaker(GameState g, bool answer = false)
        {
            int start = g.Random.Next() * GameState.PartySize >> 15, member = start;
            int silent = g.Dialogue.Rules.SilentRace;
            if (silent >= 0)
            {
                int Find(Predicate<Character> who)
                {
                    for (int k = 0; k < GameState.PartySize; k++)
                        if (CanSpeak(g, (start + k) % GameState.PartySize) && who(g.Party[(start + k) % GameState.PartySize])) return (start + k) % GameState.PartySize;
                    return -1;
                }
                int found = Find(c => (c.Status & Companion) == 0);
                if (found < 0) found = Find(c => c.Race != silent);
                return found < 0 && answer ? Find(c => true) : found;
            }
            do
            {
                if (((g.Party[member]?.Status ?? Gone) & Companion) == 0) break;
                member = (member + 1) % GameState.PartySize;
            } while (member != start);
            for (int tried = 0; tried < GameState.PartySize; tried++, member = (member + 1) % GameState.PartySize)
                if (CanSpeak(g, member)) return member;
            return -1;
        }

        /// <summary>The RES1 entry of <paramref name="c"/>'s portrait: per sex a set of faces, the possessed ones further on, a disguised one's own.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_party_say")]
        public static int Portrait(ScreenArt art, Character c)
        {
            var l = art.Portraits;
            int entry = c.Sex * l.PortraitPerSex + art.PortraitBase + c.Portrait;
            if (l.PossessedBit != 0 && (c.Status & l.PossessedBit) != 0) entry += l.PossessedOffset;
            if (l.DisguisedBit != 0 && (c.Status & l.DisguisedBit) != 0) entry = c.Sex * l.PortraitPerSex + art.PortraitBase + c.DisguisePortrait;
            return entry;
        }

        /// <summary>
        /// <paramref name="text"/> with each group [several|one] resolved: with exactly one member alive (neither dead nor
        /// gone) the second alternative, otherwise the first.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_expand_alternatives")]
        [NotOriginal(NotOriginalKind.Addition, "a group without its '|' or ']' ends at the end of the text; the original reads on past it")]
        public static string ExpandAlternatives(GameState g, string text)
        {
            int alive = 0;
            foreach (var m in g.Party)
                if (m != null && (m.Status & (Dead | Gone)) == 0) alive++;
            var o = new System.Text.StringBuilder(text.Length);
            int i = 0, n = text.Length;
            while (i < n)
            {
                if (text[i] != '[')
                {
                    o.Append(text[i++]);
                    continue;
                }
                i++;
                if (alive == 1)
                {
                    while (i < n && text[i++] != '|') { }
                    while (i < n && text[i] != ']') o.Append(text[i++]);
                    i++;
                }
                else
                {
                    while (i < n && text[i] != '|') o.Append(text[i++]);
                    while (i < n && text[i] != ']') i++;
                    i++;
                }
            }
            return o.ToString();
        }
    }
}
