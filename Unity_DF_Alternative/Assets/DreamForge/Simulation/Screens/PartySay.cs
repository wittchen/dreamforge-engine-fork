// SPDX-License-Identifier: GPL-3.0-only
// A party member says a line (revenloft-re src/game/ui/hud.c, hud_party_say): the line in a stone bubble over the
// view with the member's portrait, and the game stands until the player clicks.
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
        /// <summary>Where the portrait goes.</summary>
        public const int PortraitRow = 0x24, PortraitCol = 0x86;
        /// <summary>The status bits of a member who is dead or gone (MEMBER_DEAD, MEMBER_GONE).</summary>
        public const int Dead = 0x4000, Gone = 0x8000;

        /// <summary>
        /// Member <paramref name="member"/> says string <paramref name="line"/> of the game's strings, its [several|one]
        /// groups resolved: the text is wrapped once to count its lines (one more for the frame), the stone frame drawn
        /// over it, the portrait, the text again. The page is shown; then 9 ticks, and the buttons released, pressed and
        /// released before the page closes and the queued clicks are dropped. The line also goes to the presentation's log
        /// as an event. With <paramref name="voice"/> (g_speech_voice, 0 none) the member speaks it from the voices
        /// (<see cref="SoundQueue.PlayVoice"/>, the voice sound base plus it) while the page shows, and it stops at the
        /// click; the wait is the click's alone, with or without sound. A number from <see cref="FirstStranger"/> on is a
        /// figure's picture instead of a member (<see cref="CharacterTextLayout.StrangerOffset"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/hud.c", "hud_party_say")]
        [PortedFrom("menzo-code2", "0x000344f4")]
        [NotOriginal(NotOriginalKind.Addition, "g_speech_voice, which the callers set before and hud_party_say cleared after, is a parameter; a game without voices (no voice sound base) speaks none")]
        public static IEnumerable<Request> Say(GameState g, int member, int line, int voice = 0)
        {
            g.Events.Post(GameEventKind.PartySays, line, member);
            var art = g.Art;
            var font = art?.Font(g.DialogueLayout?.Font ?? Font);
            var page = g.Screen.OpenPage();
            string text = ExpandAlternatives(g, art?.Text(line) ?? "");
            int lines = TextWrap.Draw(page, font, true, TextRow, TextCol, LineStep, TextWidth, text) + 1;
            (g.SaveScreen?.Panel ?? MessagePanelLayout.Default).Frame(page, art, g.Random, FrameRow, FrameCol, lines * 0xc + 0x5e, FrameCols);
            var c = member >= 0 && member < g.Party.Length ? g.Party[member] : null;
            if (art != null && c != null && art.PortraitBase >= 0) page.Draw(art.Sprite(1, Portrait(art, c), 0), PortraitCol, PortraitRow);
            else if (art != null && member >= FirstStranger && art.PortraitBase >= 0)
                page.Draw(art.Sprite(1, art.PortraitBase + art.Portraits.StrangerOffset + member, 0), PortraitCol, PortraitRow);
            TextWrap.Draw(page, font, true, TextRow, TextCol, LineStep, TextWidth, text);
            bool speaks = voice != 0 && g.Dialogue.VoiceSoundBase >= 0;
            if (speaks) SoundQueue.PlayVoice(g, g.Dialogue.VoiceSoundBase + voice);     // snd_play_voice
            g.Screen.Version++;
            g.Input.MovePanelActive = 0;
            g.Input.ViewZoneActive = 0;
            yield return Request.WaitInput(InputMask.None, 9);
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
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
        public static int RandomSpeaker(GameState g)
        {
            int start = g.Random.Next() * GameState.PartySize >> 15, member = start;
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
