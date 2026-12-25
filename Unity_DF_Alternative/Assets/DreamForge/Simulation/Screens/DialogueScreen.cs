// SPDX-License-Identifier: GPL-3.0-only
// The conversation screen (revenloft-re src/game/script/dialogue.c): the background, the figure's pictures in the picture
// field with its corners, the figure's line in the speech box, the answer field with the menu and its highlight, the
// spoken answer, the party panel, and the question which member leaves a full party. It draws on the hidden one of the
// two pages and shows them as the original does (ScreenPages); the layout comes from the game (DialogueLayout), the
// state from GameState.Dialogue. What the script interpreter and the companions' rules do is reached through
// DialogueCalls; the rules and the companions' functions are called as the original calls them.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The calls the conversation screen makes into the script interpreter (the original's functions in the same module,
    /// dialogue_run_timers and script_step). Unset members do nothing.
    /// </summary>
    public sealed class DialogueCalls
    {
        /// <summary>dialogue_run_timers: every due timer's script run.</summary>
        public Func<GameState, IEnumerable<Request>> RunTimers;
        /// <summary>while (!script_step()): the script from the program counter up to its next stop code.</summary>
        public Func<GameState, IEnumerable<Request>> RunToStop;
        /// <summary>The figure's mouth shut before its line goes (<see cref="Conversation.CloseMouth"/>).</summary>
        public Func<GameState, Out<int>, IEnumerable<Request>> CloseMouth;
    }

    public static class DialogueScreen
    {
        static DialogueLayout L(GameState g) => g.DialogueLayout;
        static ScreenPages P(GameState g) => g.Screen.Pages;

        // ---- drawing on the draw page

        /// <summary>
        /// The screen's background: the two halves and the party panel, on the draw page (the start of a conversation;
        /// the same as dialogue_draw_screen_frame, which nothing calls).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_start_encounter")]
        public static void DrawBackground(GameState g)
        {
            var l = L(g);
            if (l.BackgroundPicture >= 0) DrawWhole(g, l.BackgroundPicture, 0, 0, ofScreen: true);
            else
            {
                DrawWhole(g, l.TopPicture, l.TopRow, l.TopCol);
                DrawWhole(g, l.BottomPicture, l.BottomRow, l.BottomCol);
            }
            if (g.Dialogue.Rules.Print?.On == true) DrawPrintButton(g);
            DrawPartyPanel(g);
        }

        // The empty speech box and answer field: pictures of their own, or their parts of the one background.
        static void DrawSpeechBox(GameState g)
        {
            var l = L(g);
            if (l.BackgroundPicture < 0) DrawWhole(g, l.SpeechPicture, l.SpeechRow, l.SpeechCol);
            else DrawWhole(g, l.BackgroundPicture, 0, 0, clip: new ScreenBox(l.SpeechShowCol, l.SpeechShowRow, l.SpeechShowCols, l.SpeechShowRows), ofScreen: true);
        }

        static void DrawAnswerField(GameState g)
        {
            var l = L(g);
            if (l.BackgroundPicture < 0) DrawWhole(g, l.AnswerPicture, l.AnswerRow, l.AnswerCol);
            else DrawWhole(g, l.BackgroundPicture, 0, 0, clip: new ScreenBox(l.AnswerCol, l.AnswerRow, l.AnswerShowCols, l.AnswerShowRows), ofScreen: true);
        }

        /// <summary>The four corner pieces of the picture field, on the draw page; a screen of one picture has them in it.</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_draw_frame_corners")]
        public static void DrawFrameCorners(GameState g)
        {
            var l = L(g);
            if (l.BackgroundPicture >= 0) return;
            for (int k = 0; k < 4; k++) DrawSprite(g, k, l.CornerRows[k], l.CornerCols[k], l.CornerPicture);
        }

        /// <summary>Picture <paramref name="picture"/> of the script (the picture base added) at (<paramref name="row"/>, <paramref name="col"/>) on the draw page (script op 16, and op 35 with its picture chosen).</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "script_step")]
        public static void DrawPicture(GameState g, int picture, int row, int col)
        {
            if (Placed(g, picture, row, col)) DrawWhole(g, g.Dialogue.PictureBase + picture, L(g).PictureRow + row, L(g).PictureCol + col);
        }

        // Whether the script may draw this picture; the first one of a conversation is as large as its field.
        [PortedFrom("prophet-code2", "0x0002dd3c")]
        static bool Placed(GameState g, int picture, int row, int col)
        {
            var d = g.Dialogue;
            if (d.Rules.OpenField != null && d.Field.H == 0 && g.Art != null)
            {
                var sheet = g.Art.Sheet(L(g).Group, d.ResBase + d.PictureBase + picture);
                if (sheet != null) d.Field = new ScreenBox(col, row, (sheet.Width + 7) & ~7, sheet.Height * sheet.Count);
            }
            return !d.LeftOut.Contains(picture);
        }

        /// <summary>As <see cref="DrawPicture"/>, each of its images flipped left to right (script op 37, gfx_mirror_picture before and after).</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "script_step")]
        [PortedFrom("revenloft-re", "src/engine/gfx/picture.c", "gfx_mirror_picture")]
        public static void DrawPictureMirrored(GameState g, int picture, int row, int col)
        {
            if (Placed(g, picture, row, col)) DrawWhole(g, g.Dialogue.PictureBase + picture, L(g).PictureRow + row, L(g).PictureCol + col, mirror: true);
        }

        /// <summary>As <see cref="DrawPicture"/>, kept inside the picture field's clip window (script op 38, gfx_set_clip and gfx_draw_res_strips).</summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "script_step")]
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "gfx_draw_res_strips")]
        public static void DrawPictureClipped(GameState g, int picture, int row, int col)
        {
            var l = L(g);
            if (!Placed(g, picture, row, col)) return;
            var f = g.Dialogue.Field;
            var clip = f.H > 0 ? new ScreenBox(f.X & ~7, f.Y, ((f.X + f.W + 7) & ~7) - (f.X & ~7), f.H)
                : new ScreenBox(l.ClipCol0, l.ClipRow0, l.ClipCol1 - l.ClipCol0 + 1, l.ClipRow1 - l.ClipRow0 + 1);
            DrawWhole(g, g.Dialogue.PictureBase + picture, l.PictureRow + row, l.PictureCol + col, clip: clip);
        }

        /// <summary>
        /// Shows the picture field (script op 17): the corners drawn; before the answer menu came up the whole draw page is
        /// shown and copied back, afterwards only the field is copied to the page shown. The wait of a sub-script is the
        /// caller's.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "script_step")]
        public static void ShowFrame(GameState g)
        {
            var l = L(g);
            var p = P(g);
            DrawFrameCorners(g);
            if (!g.Dialogue.MenuActive)
            {
                p.Show(p.DrawPage);
                p.DrawPage ^= 1;
                p.ShowBack();
                if (g.Dialogue.Rules.PageShownOnce) g.Dialogue.MenuActive = true;
                FadeIn(g);
            }
            else if (g.Dialogue.Field.H > 0) p.CopyRegion(p.DrawPage, g.Dialogue.Field.Y, g.Dialogue.Field.X, g.Dialogue.Field.H, g.Dialogue.Field.W);
            else p.CopyRegion(p.DrawPage, l.FieldRow, l.FieldCol, l.FieldRows, l.FieldCols);
        }

        /// <summary>
        /// The answer field with the numbered answers of the used slots: answer <paramref name="selected"/> in the highlight
        /// colour map, the others only when <paramref name="all"/>; <paramref name="selected"/> -1 also draws the speech
        /// box's picture again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_draw_answers")]
        public static void DrawAnswers(GameState g, int selected, bool all)
        {
            var l = L(g);
            var d = g.Dialogue;
            var page = P(g).Draw;
            var font = g.Art?.Font(l.Font);
            if (selected == -1) DrawSpeechBox(g);
            DrawAnswerField(g);
            for (int k = 0; k < DialogueState.AnswerSlots; k++)
            {
                if (d.Answers[k].TextId == DialogueState.AnswerEmpty) continue;
                var colour = k == selected ? d.TextRemap : null;
                if (k != selected && !all) continue;
                int row = AnswerPlace(g, k).Row;
                if (font != null && !l.AnswersWithNames)
                {
                    int x = page.Text(font, (k + 1).ToString(), l.AnswerNumberCol, row, colour);
                    page.Text(font, l.AnswerNumberMark.ToString(), x, row, colour);
                }
                TextWrap.Draw(page, font, false, row, l.AnswerTextCol, l.AnswerLineStep, l.AnswerTextWidth, AnswerLine(g, k), colour);
            }
        }

        // The answer as the menu shows it, with its speaker's name where the game puts it before.
        static string AnswerLine(GameState g, int slot)
        {
            var d = g.Dialogue;
            if (!L(g).AnswersWithNames) return d.AnswerTexts[slot];
            int speaker = d.Answers[slot].Speaker;
            return (speaker >= 0 ? g.Party[speaker]?.Name : "") + L(g).NameSeparator + d.AnswerTexts[slot];
        }

        /// <summary>The first row of answer <paramref name="slot"/> and the rows it has.</summary>
        [PortedFrom("menzo-code2", "0x00028674")]
        static (int Row, int Rows) AnswerPlace(GameState g, int slot)
        {
            var l = L(g);
            if (!l.AnswersWithNames) return (l.AnswerTopRow + slot * l.AnswerStep, l.AnswerStep);
            var font = g.Art?.Font(l.Font);
            int row = l.AnswerTopRow, rows = 0;
            for (int k = 0; k <= slot; k++)
            {
                if (k > 0) row += rows + l.AnswerGap;
                rows = TextWrap.Draw(null, font, false, 0, 0, l.AnswerLineStep, l.AnswerTextWidth, AnswerLine(g, k)) * l.AnswerLineStep;
            }
            return (row, rows);
        }

        /// <summary>
        /// The party panel: each member in the party with the portrait in its status tint (tint 0 when greyed out), a living
        /// one with the black strip and the health bar beside it, from below, in three colours; the middle piece; an empty
        /// slot's picture for each slot without a member.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_draw_party_panel")]
        [NotOriginal(NotOriginalKind.Addition, "a member without maximum hit points gets no health bar, where the original divided by 0")]
        public static void DrawPartyPanel(GameState g)
        {
            var l = L(g);
            var art = g.Art;
            var page = P(g).Draw;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                var m = g.Party[k];
                if (m == null || m.Status >= l.Gone) continue;
                if (l.BlackFrom > 0)
                {
                    if (m.Status >= l.BlackFrom || g.Dialogue.Greyed[k] != 0) page.Rect(l.ColOf(k), l.PortraitRow, PortraitCols, PortraitRows, 0);
                    else if (art != null && art.PortraitBase >= 0)
                        page.Draw(art.Sprite(l.PortraitGroup, PartySay.Portrait(art, m), 0), l.ColOf(k), l.PortraitRow, remap: art.Layout?.Strip?.HandTint(InventoryScreen.StatusTint(g, m)));
                    continue;
                }
                int tint = InventoryScreen.StatusTint(g, m);
                if (g.Dialogue.Greyed[k] != 0) tint = 0;
                int col = l.ColOf(k);
                if (l.FramePictures != null) DrawWhole(g, l.FramePictures[k], l.FrameRow, col + l.FrameOffset, ofScreen: true);
                if (l.DeadIsBlack && (m.Status & l.Dead) != 0) page.Rect(col, l.PortraitRow, PortraitCols, PortraitRows, 0);
                else if (art != null && art.PortraitBase >= 0)
                    page.Draw(art.Sprite(l.PortraitGroup, PartySay.Portrait(art, m), 0), col, l.PortraitRow, remap: art.Layout?.Strip?.HandTint(tint));
                if ((m.Status & l.Dead) != 0 || m.MaxHitPoints <= 0) continue;
                page.Rect(col + l.StripOffset, l.PortraitRow, l.StripCols, l.StripRows, l.StripColour);
                int bar = ((m.MaxHitPoints >> 1) + PartyInventory.EffectiveHitPoints(g, k) * l.BarLength) / m.MaxHitPoints;
                col += l.BarOffset;
                if (bar > l.BarLength) page.Rect(col, l.PortraitRow, l.BarWidth, l.BarLength, l.BarOverColour);
                else if (bar > l.BarLow) page.Rect(col, l.BarLength - bar + l.PortraitRow, l.BarWidth, bar, l.BarColour);
                else page.Rect(col, l.BarLength - bar + l.PortraitRow, l.BarWidth, bar, l.BarLowColour);
            }
            if (l.FramePictures != null || l.BlackFrom > 0) return;
            DrawSprite(g, 0, l.MiddleRow, l.MiddleCol, l.MiddlePicture);
            for (int k = 0; k < GameState.PartySize; k++)
            {
                var m = g.Party[k];
                if (m == null || (m.Status & l.Gone) != 0) DrawWhole(g, l.EmptySlotPicture, l.EmptyRow, k * l.PortraitStep + k / 2 + l.EmptyCol);
            }
        }

        /// <summary>A portrait's columns and rows.</summary>
        const int PortraitCols = 0x30, PortraitRows = 0x50;

        [PortedFrom("menzo-code2", "0x0002a754")]
        static void DrawPrintButton(GameState g)
        {
            var l = L(g);
            if (l.PrintPicture < 0 || g.Art == null) return;
            P(g).Draw.Draw(g.Art.Sprite(l.ScreenGroup, l.PrintPicture, g.Dialogue.Rules.Print.On ? 1 : 0), l.PrintCol, l.PrintRow);
        }

        // The screen comes out of the dark with the first page shown, when the conversation began in it (Conversation.Start).
        public static void FadeIn(GameState g)
        {
            if (g.PaletteFadesOut > g.PaletteFadesIn) g.PaletteFadesIn = g.PaletteFadesOut;
        }

        // ---- the conversation's steps

        /// <summary>
        /// The figure's line (script op 2): the voice number from the script, the text variant for the speaker, the speech
        /// box with the text wrapped in it; its part of the screen is shown. With a voice and the sound option on, the voice
        /// plays (<see cref="SoundQueue.PlayVoice"/>) and the timers run while the player lets go of the buttons and until a
        /// click or the voice's end, which stops it; the game's scripted reply voice to it (<see cref="IStoryHooks.ReplyVoice"/>;
        /// S: conversation 9 voice 2, conversation 0x17 voice 0) is waited for alike. Without, the timers run until a click.
        /// The part is shown again. A line that is German while its voice is English stands until a click or a key, the figure's
        /// mouth shut once the voice is over (<see cref="WaitForReader"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_say_line")]
        [NotOriginal(NotOriginalKind.Addition, "the sound device always counts as ready (g_snd_sfx_ready): whether one plays the voice is the presentation's; " +
                                               "a voice whose length the game's data do not give (RES10 lies only in the CD folder, and that is missing) plays until the click")]
        [NotOriginal(NotOriginalKind.Addition, "a game without voices (no voice sound base) plays no voice; the line waits for a click")]
        public static IEnumerable<Request> SayLine(GameState g, DialogueCalls calls)
        {
            var l = L(g);
            var d = g.Dialogue;
            var p = P(g);
            int voice = d.Pc < d.Script.Length ? d.Script[d.Pc] : DialogueState.VoiceNone;
            d.Pc++;
            int text = d.Rules.Script.AnswersByCondition ? DialogueRules.Next(g) : DialogueRules.SelectVariant(g);
            g.Story?.LineSaid(d.Id, ref voice, ref text);
            DrawSpeechBox(g);
            string line = g.Art?.Text(text + d.TextBase) ?? "";
            TextWrap.Draw(p.Draw, g.Art?.Font(l.Font), false, l.SpeechTextRow, l.SpeechTextCol, l.SpeechLineStep, l.SpeechTextWidth, line);
            g.Events.Post(GameEventKind.FigureSays, text + d.TextBase);
            d.Rules.Print?.Write(g, ConversationPrint.FigureMark, line);
            bool german = g.Art?.InGerman(text + d.TextBase) == true;
            if (voice != DialogueState.VoiceNone && g.Options.Sound != 0 && d.VoiceSoundBase >= 0)
            {
                SoundQueue.PlayVoice(g, d.VoiceSoundBase + d.VoiceBase + voice);
                p.CopyRegion(p.DrawPage, l.SpeechShowRow, l.SpeechShowCol, l.SpeechShowRows, l.SpeechShowCols);
                foreach (var r in german ? WaitForReader(g, calls, SoundQueue.IsPlaying(g)) : WaitForVoice(g, calls)) yield return r;
                if (german) SoundQueue.Stop(g);
                int reply = g.Story?.ReplyVoice(d.Id, voice) ?? DialogueState.VoiceNone;
                if (reply != DialogueState.VoiceNone)
                {
                    SoundQueue.PlayVoice(g, d.VoiceSoundBase + d.VoiceBase + reply);
                    foreach (var r in WaitForVoice(g, calls)) yield return r;
                }
            }
            else
            {
                p.CopyRegion(p.DrawPage, l.SpeechShowRow, l.SpeechShowCol, l.SpeechShowRows, l.SpeechShowCols);
                foreach (var r in german ? WaitForReader(g, calls, false) : WaitForClick(g, calls)) yield return r;
            }
            p.CopyRegion(p.DrawPage, l.SpeechShowRow, l.SpeechShowCol, l.SpeechShowRows, l.SpeechShowCols);
        }

        // ==== Stage "sound", area "effects and voices in the simulation": the spoken line (begin) ====

        // The wait of a spoken line: the timers run while the buttons are held, then until a click or the voice's end;
        // then the voice stops (dialogue.c:221-223).
        static IEnumerable<Request> WaitForVoice(GameState g, DialogueCalls calls)
        {
            while (Mouse.PollButtons(g) != 0 && (!g.Numbers.VoiceEndsPage || SoundQueue.IsPlaying(g)))
            {
                foreach (var r in Timers(g, calls)) yield return r;
                yield return Request.Frame(1);
            }
            while (Mouse.PollButtons(g) == 0 && SoundQueue.IsPlaying(g) && !Keyboard.Back(g))
            {
                foreach (var r in Timers(g, calls)) yield return r;
                yield return Request.Frame(1);
            }
            SoundQueue.Stop(g);
        }

        // ==== Stage "sound", area "effects and voices in the simulation": the spoken line (end) ====

        // The timers run until the next press of a button or a key; the caller stops a voice that still speaks. When the voice
        // ends before, the figure's mouth shuts; without one it moves on, as in the original.
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: a German line stands until a click; the original goes on when the English voice ends, which nobody reads along to")]
        static IEnumerable<Request> WaitForReader(GameState g, DialogueCalls calls, bool speaks)
        {
            int keys = g.Input.KeyPresses, buttons = g.Input.ButtonPresses;
            var open = new Out<int>();
            while (g.Input.KeyPresses == keys && g.Input.ButtonPresses == buttons)
            {
                Keyboard.Drain(g);
                if (speaks && !SoundQueue.IsPlaying(g))
                {
                    speaks = false;
                    if (calls?.CloseMouth != null) yield return Request.Call(calls.CloseMouth(g, open));
                }
                foreach (var r in Timers(g, calls)) yield return r;
                yield return Request.Frame(1);
            }
            g.Dialogue.LocalFlags |= open.Value;
            if (g.Input.KeyPresses != keys) Keyboard.Answered(g);
        }

        // The wait of a line without a voice: the timers run while the buttons are held, then until a click.
        static IEnumerable<Request> WaitForClick(GameState g, DialogueCalls calls)
        {
            while (Mouse.PollButtons(g) != 0)
            {
                foreach (var r in Timers(g, calls)) yield return r;
                yield return Request.Frame(1);
            }
            while (Mouse.PollButtons(g) == 0 && !Keyboard.Back(g))
            {
                foreach (var r in Timers(g, calls)) yield return r;
                yield return Request.Frame(1);
            }
        }

        /// <summary>
        /// The answer menu: the answers loaded and drawn, the whole page shown, the menu marked active. Until a right click
        /// or the end of the conversation: the timers run, the answer under the pointer is highlighted (its row alone counts,
        /// B065), and a left click on one lets a member say it and runs its branch up to a stop code; then the panel and the
        /// answers are drawn and shown again. The queued clicks are dropped at the end.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_answer_menu")]
        [NotOriginal(NotOriginalKind.Addition, "the answer clicked is found again where the button went down (InputState.PressRow, PressCol), not taken from the poll before: " +
                                               "the menu polls once a tick, so a move and a click within one tick chose another answer than the one clicked; the original polls without pause")]
        public static IEnumerable<Request> AnswerMenu(GameState g, DialogueCalls calls)
        {
            var l = L(g);
            var d = g.Dialogue;
            var p = P(g);
            DialogueRules.LoadAnswers(g);
            int hover = -1;
            DrawAnswers(g, hover, true);
            if (d.Rules.OpenField != null && !d.MenuActive) yield return Request.Call(d.Rules.OpenField(g, true));
            else
            {
                p.ShowWithItem(p.DrawPage);
                p.DrawPage ^= 1;
            }
            d.MenuActive = true;
            FadeIn(g);
            for (;;)
            {
                while (Mouse.PollButtons(g) != 0)
                {
                    foreach (var r in Timers(g, calls)) yield return r;
                    yield return Request.Frame(1);
                }
                int buttons;
                bool back = false;
                while ((buttons = Mouse.PollButtons(g)) == 0 && !(back = d.Rules.RightClickLeaves(d.Id) && Keyboard.Back(g)))
                {
                    foreach (var r in Timers(g, calls)) yield return r;
                    int slot = SlotAt(g, g.Input.PointerRow, g.Input.PointerCol);
                    if (slot != hover)
                    {
                        DrawAnswers(g, slot, true);
                        hover = slot;
                        p.CopyRegion(p.DrawPage, l.AnswerRow, l.AnswerCol, l.AnswerShowRows, l.AnswerShowCols);
                    }
                    yield return Request.Frame(1);
                }
                if (back || (buttons & 2) != 0 && d.Rules.RightClickLeaves(d.Id)) break;
                var print = d.Rules.Print;
                if (print != null && l.PrintPicture >= 0 && l.PrintBox.Contains(g.Input.PressCol, g.Input.PressRow))
                {
                    print.On = !print.On;
                    DrawPrintButton(g);
                    DrawPartyPanel(g);
                    p.ShowWithItem(p.DrawPage);
                    p.DrawPage ^= 1;
                    continue;
                }
                int chosen = SlotAt(g, g.Input.PressRow, g.Input.PressCol);
                if (chosen < 0 || chosen >= d.AnswerCount) continue;
                print?.Write(g, ConversationPrint.PartyMark, d.AnswerTexts[chosen]);
                SpeakAnswer(g, chosen);
                d.Pc = d.Answers[chosen].Target;
                if (calls?.RunToStop != null) yield return Request.Call(calls.RunToStop(g));
                print?.Rule(g);
                if (d.Abort || d.Done) break;
                if (print != null) DrawPrintButton(g);          // it goes off by itself when the file cannot be written
                DrawPartyPanel(g);
                DrawAnswers(g, -1, true);
                p.ShowWithItem(p.DrawPage);
                p.DrawPage ^= 1;
                hover = -1;
            }
            WorldClicks.Flush(g);
        }

        /// <summary>
        /// The answer slot under the pointer at <paramref name="row"/>, <paramref name="col"/>, -1 none: from the first
        /// answer's row down to the last used answer's place, a used slot.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_answer_menu")]
        [PortedFrom("menzo-code2", "0x0002a7c4")]
        [OriginalBugKept("B065", "kept as the original (the stage's plan, approved by Thomas 17.12.2026): the pointer's column test (y < 0x17 && y > 0x129) is never true, so the answer follows the row alone, also at the screen's edges; only the use of the menu",
                         "src/game/script/dialogue.c:796")]
        public static int SlotAt(GameState g, int row, int col)
        {
            var l = L(g);
            var d = g.Dialogue;
            if (l.AnswersWithNames)
            {
                if (col >= l.AnswerCol0 && col <= l.AnswerCol1)
                    for (int k = 0; k < d.AnswerCount; k++)
                    {
                        var (first, rows) = AnswerPlace(g, k);
                        if (row >= first && row < first + rows) return k;
                    }
                return -1;
            }
            if (col < l.AnswerCol0 && col > l.AnswerCol1 || row < l.AnswerTopRow
                || row >= l.AnswerBottomRow - (DialogueState.AnswerSlots - d.AnswerCount) * l.AnswerStep) return -1;
            int slot = (row - l.AnswerTopRow) / l.AnswerStep;
            if (slot < 0 || slot > 3) return -1;
            return d.Answers[slot].TextId == DialogueState.AnswerEmpty ? -1 : slot;
        }

        /// <summary>
        /// A member says answer <paramref name="answer"/>: the speaker drawn from the game's random numbers (the last member
        /// able to speak in the order 0, 1, ... up to the roll + 3, each member counted as its slot modulo 4), the party
        /// panel with the others greyed out, the speaker's name centred with a colon and the answer's text in the answer
        /// field; the speaker becomes the one the figure's lines are chosen for. The page is shown. With answers by
        /// condition the answer's own speaker says it.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_speak_answer")]
        [PortedFrom("menzo-code2", "0x0002a3fc")]
        public static void SpeakAnswer(GameState g, int answer)
        {
            var l = L(g);
            var d = g.Dialogue;
            var p = P(g);
            int speaker = 0;
            if (d.Rules.Script.AnswersByCondition) speaker = Math.Max(0, d.Answers[answer].Speaker);
            else
            {
                int roll = (int)((uint)g.Random.Next() * 6 >> 15);
                for (int k = 0; k < roll + 4; k++)
                {
                    var m = g.Party[k % GameState.PartySize];
                    if (m != null && (m.Status & (l.Gone | l.Dead | l.Paralysed | l.State40)) == 0) speaker = k;
                }
                speaker %= GameState.PartySize;
            }
            for (int k = 0; k < GameState.PartySize; k++)
                if (k != speaker) d.Greyed[k] = 1;
            DrawPartyPanel(g);
            Array.Clear(d.Greyed, 0, d.Greyed.Length);
            DrawAnswerField(g);
            var font = g.Art?.Font(l.Font);
            if (font != null)
            {
                string name = g.Party[speaker]?.Name ?? "";
                int x = p.Draw.Text(font, name, l.NameCol + ((l.NameSpan - TextWrap.Measure(font, name)) >> 1), l.NameRow);
                p.Draw.Text(font, l.NameMark.ToString(), x, l.NameRow);
            }
            TextWrap.Draw(p.Draw, font, false, l.SpokenRow, l.SpokenCol, l.SpokenLineStep, l.SpokenWidth, d.AnswerTexts[answer]);
            d.Speaker = speaker;
            p.ShowWithItem(p.DrawPage);
            p.DrawPage ^= 1;
        }

        /// <summary>
        /// A full party and a companion who joins: the question in a stone frame over the page shown, the party panel with
        /// the members who cannot leave greyed (possessed ones, those in state 0x40, living members who are no companion,
        /// the one the game keeps); a left click on a portrait chooses. The chosen member's items and identified bits go to
        /// the hand-over buffer; a companion says farewell and is stored back in its template. The screen flips back to the
        /// page before the question; after a spoken farewell the question's page stays shown, as in the original
        /// (hud_party_say ends copying the page shown to the draw page). <paramref name="chosen"/> gets the slot, -1 when
        /// nobody can leave (DF-E16).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/script/dialogue.c", "dialogue_choose_member_to_drop")]
        [OriginalBug("DF-E16", "when no member can leave (four living members of the player's own, or the rest possessed or in state 0x40) the question waits for a click without end and the game hangs (the fork's find)",
                     "nobody can be chosen: the question is not asked and the choice comes back without a member, so the companion does not join and the conversation goes on (Thomas, 17.12.2026)",
                     "src/game/script/dialogue.c:366-380")]
        [OriginalBugKept("DF-E20", "kept as the original (the stage's plan, approved by Thomas 17.12.2026; the fork's find): a portrait's click box is 0x30 rows by 0x20 columns from its top left, where the portrait is 0x50 by 0x30, and the right pair's box lacks its extra column; only the use of the question",
                         "src/game/script/dialogue.c:373-374")]
        public static IEnumerable<Request> ChooseMemberToDrop(GameState g, Out<int> chosen)
        {
            var l = L(g);
            var d = g.Dialogue;
            var p = P(g);
            Array.Clear(d.Greyed, 0, d.Greyed.Length);
            bool any = false;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                int status = g.Party[k]?.Status ?? l.Gone;
                if ((status & (l.Possessed | l.State40)) != 0) d.Greyed[k] = 1;
                else if ((status & l.Guest) == 0 && (status & l.Dead) == 0) d.Greyed[k] = 1;
                if (g.Story != null && g.Story.StaysInConversation(d.Id, k)) d.Greyed[k] = 1;
                any |= d.Greyed[k] == 0 && !d.Rules.Refuses(g, k);
            }
            if (!any)
            {
                Array.Clear(d.Greyed, 0, d.Greyed.Length);
                chosen.Value = -1;
                yield break;
            }
            p.ShowBack();
            (g.SaveScreen?.Panel ?? MessagePanelLayout.Default).Frame(p.Draw, g.Art, g.Random, l.DropFrameRow, l.DropFrameCol, l.DropFrameRows, l.DropFrameCols);
            TextWrap.Draw(p.Draw, g.Art?.Font(l.Font), false, l.DropTextRow, l.DropTextCol, l.DropLineStep, l.DropTextWidth, g.Phrase(l.DropPrompt));
            DrawPartyPanel(g);
            p.Show(p.DrawPage);
            p.DrawPage ^= 1;
            int pick = -1;
            while (pick < 0)
            {
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                int buttons;
                while ((buttons = Mouse.PollButtons(g)) == 0) yield return Request.Frame(1);
                if ((buttons & 2) != 0) continue;
                int row = g.Input.PointerRow, col = g.Input.PointerCol;
                for (int k = 0; k < GameState.PartySize; k++)
                {
                    int left = l.PortraitCols != null ? l.PortraitCols[k] : k * l.PortraitStep + l.PortraitCol;     // DF-E20
                    if (row >= l.DropClickRow && row < l.DropClickRow + l.DropClickRows && col >= left && col < left + l.DropClickCols && d.Greyed[k] == 0)
                    {
                        pick = k;
                        break;
                    }
                }
                if (pick < 0 || g.Story == null) continue;
                var stays = new Out<int>();
                yield return Request.Call(g.Story.CompanionAsked(pick, stays));
                if (stays.Value != 0) pick = -1;
            }
            bool guest = (g.Party[pick].Status & l.Guest) != 0;
            if (guest && g.Story != null) yield return Request.Call(g.Story.CompanionFarewell(pick));
            Companions.TakeHandOver(g, pick);       // after the farewell, with which a game's companion keeps what is its own
            if (guest)
            {
                int template = Companions.StoreTemplate(g, pick);
                if (template >= 0 && g.Story != null) yield return Request.Call(g.Story.CompanionStored(pick, template));
            }
            p.Show(p.DrawPage);
            p.DrawPage ^= 1;
            p.ShowBack();
            WorldClicks.Flush(g);
            Array.Clear(d.Greyed, 0, d.Greyed.Length);
            chosen.Value = pick;
        }

        // ---- helpers

        static IEnumerable<Request> Timers(GameState g, DialogueCalls calls)
        {
            if (calls?.RunTimers == null) yield break;
            yield return Request.Call(calls.RunTimers(g));
        }

        // gfx_draw_res(sprite, row, col, ResBase + picture, group): one image of the picture.
        static void DrawSprite(GameState g, int sprite, int row, int col, int picture)
        {
            var l = L(g);
            int entry = g.Dialogue.ResBase + picture;
            if (g.Art == null || g.Dialogue.ResBase < 0) return;
            P(g).Draw.Draw(g.Art.Sprite(l.Group, entry, sprite), col, row);
        }

        // gfx_draw_resource_picture(row, col, ResBase + picture, group): every image of the picture, one under the other
        // (a picture stored one row per image as one picture).
        // With <paramref name="ofScreen"/> the picture is an entry of the screen's own file, counted from no base.
        static void DrawWhole(GameState g, int picture, int row, int col, bool mirror = false, ScreenBox clip = default, bool ofScreen = false)
        {
            var l = L(g);
            if (g.Art == null || !ofScreen && g.Dialogue.ResBase < 0) return;
            int entry = ofScreen ? picture : g.Dialogue.ResBase + picture, group = ofScreen ? l.ScreenGroup : l.Group;
            var sheet = g.Art.Sheet(group, entry);
            if (sheet == null) return;
            var page = P(g).Draw;
            string res = "RES" + group;
            if (sheet.Height == 1 && sheet.Count > 1) page.Draw(Picture.Of(sheet, 0, res, entry), col, row, mirror, clip: clip);
            else for (int k = 0; k < sheet.Count; k++) page.Draw(Picture.Of(sheet, k, res, entry), col, row + k * sheet.Height, mirror, clip: clip);
        }
    }
}
