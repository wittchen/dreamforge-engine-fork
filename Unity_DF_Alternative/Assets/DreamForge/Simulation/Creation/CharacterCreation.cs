// SPDX-License-Identifier: GPL-3.0-only
// The steps of character creation (revenloft-re src/game/chargen/chargen.c): the wait for a card, the member screen and
// a made member's review, sex, race, classes, alignment, portrait, the review with the attribute editor, keep or
// delete and the name, the main loop and leaving it. They draw through CreationScreen and CreationCards and decide by
// CreationRules (the stage's area 3).
//
// Escape: the original's quit check runs at every poll of the mouse, every key read and every page shown, and its Esc
// hook leaves the creation program at once (chargen_finish_and_exit(10)). Here the check sets CreationScreen.Left; every
// sequence ends after a call that can wait or show a page when it is set, and Run leaves as with code 10.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class CharacterCreation
    {
        /// <summary>The main loop's result when both members were made (CHARGEN_EXIT_PLAY), and when not.</summary>
        public const int ExitPlay = 0xa, ExitNone = 0;
        /// <summary>The screen after the last, where the main loop starts over (CHARGEN_STEP_DONE).</summary>
        public const int StepDone = 7;
        /// <summary>The screens of the step table (g_step_table): member, sex, race, class, alignment, portrait, review.</summary>
        public const int StepMember = 0, StepSex = 1, StepRace = 2, StepAlignment = 4;
        /// <summary>The key codes of the keypad's + and -, which raise and lower on the review screen (chargen_wait_choice).</summary>
        public const int KeypadPlus = 0x14e, KeypadMinus = 0x14a;
        /// <summary>The hit codes the review screen's cards and the keypad keys give: raise (card 6, +), the stat panel (card 7), lower (card 8, -).</summary>
        public const int HitRaise = 7, HitPanel = 8, HitLower = 9;
        /// <summary>The hit codes of the two member cards and of the keep and delete cards (cards 2 and 3).</summary>
        public const int HitFirst = 3, HitSecond = 4;
        /// <summary>
        /// A card's picture number that stands for its grabbed picture on the member screen (CreationScreen.CardSprites,
        /// chargen_draw_cards), and the stats card's on the review screen (any but the frame's; a reroll turns its lowest
        /// bit so the card turns over).
        /// </summary>
        public const int MemberCard = 1, StatsCard = 2;
        /// <summary>The stats card's pictures after the name was entered: the one it shows and the one it is to show (chargen_enter_name).</summary>
        public const int NameCardOld = 0, NameCardNext = 1;
        /// <summary>The key codes the name's field takes besides the characters: Backspace and Enter.</summary>
        public const int KeyBackspace = 8, KeyEnter = 0xd;

        /// <summary>
        /// The character creation in the game's program: its set-up (chargen_init's screen part: the pages, the palette,
        /// the colour tables, the records; the music begins afresh, as in the creation's own program), the main loop with the
        /// title animation, and leaving it (chargen_finish_and_exit: the music faded out and its fade waited for): <paramref name="party"/> gets the two members made, with their starting equipment
        /// (<paramref name="itemKind"/>: an item's kind, OBJECTS.DAT +0x2F), when both were made, else stays null and the
        /// caller shows the title again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_init")]
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_finish_and_exit")]
        [OriginalBug("DF-E81", "found in the fork's reading of revenloft-re, not in its list: the back card of the member screen before both members were made ended the whole program " +
                               "(exit code 0: the text mode set, the starter ended), while Escape there (exit code 10 without both) came back to the title",
                     "both come back to the title, no party made (Thomas, 19.12.2026); with both members made the back card and Escape start the game, as in the original",
                     "src/game/chargen/chargen.c:1743-1758, src/app/sdl/main.c:153-158")]
        [NotOriginal(NotOriginalKind.Addition, "the creation runs in the game's program on the two pages (ScreenPages), opened without the play screen under them and closed when it is left; " +
                                               "the two members go to the caller instead of the file CHARS, and the program goes on where the original's creation program ended; " +
                                               "the clicks queued and a menu request made while it ran are dropped when it is left, as the original's program ended with them")]
        [NotOriginal(NotOriginalKind.Placeholder, "the cursor (cursor_init, cursor_show) is the presentation's")]
        public static IEnumerable<Request> Run(GameState g, CreationLayout l, CreationTables t, SaveLayout layout, Func<int, int> itemKind, Out<Character[]> party)
        {
            party.Value = null;
            MusicPlayer.ProgramStart(g);                                // the creation's own program: the title's music ends, the music's start values (stage "sound", area "music in the simulation")
            var s = new CreationState(t, layout);
            var c = new CreationScreen(g, l, s);
            // chargen_init: the pages; the palette set while the screen is dark (the title animation fades it in)
            c.Pages.Open();
            g.Screen.FullOverPlay = false;
            g.ScreenPalette = l.Palette;                                // pal_load_colours(…, 8, …), gfx_set_palette
            byte[] six = g.Art?.PaletteSix(l.Palette);
            if (six != null) ColorsFile.ApplyBrightness(six, g.Options.PaletteIntensity);   // pal_load_colours: pal_apply_brightness
            if (six != null) CreationCards.BuildGreyTables(c, six);
            CreationCards.InitTextMap(c);
            if (six != null) CreationCards.BuildFadeTables(c, six);
            c.DrawPage = 1;                                             // g_draw_page = 1
            c.ShowPage(c.DrawPage ^ 1);                                 // gfx_set_show_page(g_draw_page ^ 1)
            CreationRules.Init(s);                                      // the four records
            g.Input.EscapePressed = false;                              // an Escape of the title does not leave the creation
            var result = new Out<int>();
            yield return Request.Call(MainLoop(c, result));
            int code = c.Left ? ExitPlay : result.Value;                // the Esc hook's chargen_finish_and_exit(10)
            // chargen_finish_and_exit(code)
            MusicPlayer.FadeOut(g, g.Music.FadeTime);                   // snd_music_fade_out(0x9c4)
            yield return Request.Call(MusicPlayer.WaitFade(g));         // snd_music_wait_fade
            c.Pages.Close();
            WorldClicks.Flush(g);                                       // the creation's clicks and a menu request stay with it:
            g.MenuRequest = 0;                                          // the original's creation was a program of its own
            if (code == ExitPlay && s.Made[0] && s.Made[1])
            {
                var records = CreationRules.Finish(s, itemKind);       // chargen_assign_start_equipment, chargen_write_chars
                party.Value = new[] { records[0], records[1] };
            }
            // DF-E81: code 0 (the member screen left before both were made) set the text mode and ended the program; it
            // comes back to the title now, as code 10 without both members did
        }

        /// <summary>The main loop (chargen_main_loop): the title animation, then the screens one after the other until the member screen is left; <paramref name="result"/> gets <see cref="ExitPlay"/> when both members were made, else <see cref="ExitNone"/>.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_main_loop")]
        [PortedFrom("prophet-code1", "0x00016134")]
        [NotOriginal(NotOriginalKind.Addition, "Escape ends the screens' sequences and the main loop, and Run leaves as the Esc hook's chargen_finish_and_exit(10) did; the original left the program from inside the poll")]
        public static IEnumerable<Request> MainLoop(CreationScreen c, Out<int> result)
        {
            CreationState s = c.S;
            result.Value = ExitNone;
            c.Step = StepMember;
            // pal_load_colours(g_palette, 0, 8, "COLORS", 0x100): the palette Run set
            yield return Request.Call(c.L.Opening != null ? c.L.Opening(c.G) : CreationCards.TitleAnimation(c));
            if (c.Left) yield break;
            do
            {
                if (c.Step == StepDone) c.Step = StepMember;
                yield return Request.Call(Screen(c));
                if (c.Left) yield break;
                yield return Request.Call(Released(c));
                if (c.Left) yield break;
            } while (s.Slot != -1);
            if (s.Made[0] && s.Made[1])
            {
                result.Value = ExitPlay;
                if (c.L.Voices != null) yield return Request.Call(c.Speak(c.L.Voices.Leave));
            }
        }

        // The screen of the step table (g_step_table[g_chargen_step]).
        static IEnumerable<Request> Screen(CreationScreen c)
        {
            switch (c.Step)
            {
                case StepMember: return SelectMember(c);
                case StepSex: return Sex(c);
                case StepRace: return Race(c);
                case CreationRules.StepClass: return Classes(c);
                case StepAlignment: return Alignment(c);
                case CreationRules.StepPortrait: return Portrait(c);
                default: return Review(c);
            }
        }

        /// <summary>
        /// Waits until a button is pressed on a card and gives its hit code (<see cref="CreationRules.HitTest"/>) in
        /// <paramref name="hit"/>, the buttons in the rules' state; on the review screen the keypad's + and - give 7 and 9.
        /// Escape at the wait leaves the creation (<see cref="CreationScreen.Left"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_wait_choice")]
        [NotOriginal(NotOriginalKind.Addition, "the original polls without pause; here each pass waits a tick, and a keypad key is answered after a tick, so a held + or - repeats once a tick (the original at every pass)")]
        public static IEnumerable<Request> WaitChoice(CreationScreen c, Out<int> hit)
        {
            hit.Value = CreationRules.HitNone;
            var g = c.G;
            yield return Request.Call(Released(c));
            if (c.Left) yield break;
            for (;;)
            {
                int buttons = c.PollButtons();
                if (c.Left) yield break;
                if (buttons == 0)
                {
                    if (c.Step == CreationRules.StepReview)
                    {
                        int key = Keyboard.Peek(g);                     // eng_next_event(&ev, ENG_EVENT_PEEK): the key stays
                        if (key == KeypadPlus || key == KeypadMinus)
                        {
                            hit.Value = key == KeypadPlus ? HitRaise : HitLower;
                            yield return Request.Frame(1);
                            yield break;
                        }
                    }
                    yield return Request.Frame(1);
                    continue;
                }
                c.S.Buttons = buttons;                                  // cgr->buttons = g_cursor_drawn_buttons
                int h = CreationRules.HitTest(c.T, c.Step, g.Input.PointerRow, g.Input.PointerCol);
                if (h >= 0)
                {
                    hit.Value = h;
                    yield break;
                }
                yield return Request.Frame(1);
            }
        }

        /// <summary>Waits until no button is held (while (cursor_poll_buttons());), a tick a pass; Escape ends it.</summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "cursor_poll_buttons")]
        public static IEnumerable<Request> Released(CreationScreen c)
        {
            while (c.PollButtons() != 0 && !c.Left) yield return Request.Frame(1);
        }

        /// <summary>
        /// The member screen: the two member cards (hit 3 and 4); a member made is reviewed, an empty place is started
        /// (the sex screen next). The back card leaves the creation (slot -1). Its caption says play when both are made.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_select_member")]
        [PortedFrom("prophet-code1", "0x000127e8")]
        public static IEnumerable<Request> SelectMember(CreationScreen c)
        {
            CreationState s = c.S;
            CreationLayout l = c.L;
            CreationCards.BuildMemberCards(c);
            yield return Request.Call(CreationCards.SetupScreen(c, 0, Cards(-1, -1, MemberCard, MemberCard), s.Made[0] && s.Made[1] ? l.TextBothMade : l.TextLeave, -1, -1));
            if (c.Left) yield break;
            var choice = new Out<int>();
            bool done = false;
            do
            {
                yield return Request.Call(WaitChoice(c, choice));
                if (c.Left) yield break;
                if (choice.Value > 0)
                {
                    if (choice.Value >= HitFirst && choice.Value <= HitSecond)
                    {
                        int slot = choice.Value - HitFirst;
                        if (l.Voices != null)
                        {
                            yield return Request.Call(c.Speak(s.Made[0] || s.Made[1] ? l.Voices.NextMember : l.Voices.FirstMember));
                            if (c.Left) yield break;
                        }
                        s.Slot = slot;
                        if (s.Made[slot])
                        {
                            yield return Request.Call(ReviewMember(c));
                            if (c.Left) yield break;
                        }
                        else
                        {
                            yield return Request.Call(CreationCards.PickCardAnim(c, -1, -1, -1, -1));
                            if (c.Left) yield break;
                            c.Step++;
                            CreationRules.StartMember(s, slot);         // the slot and its hand cooldowns
                            done = true;
                        }
                    }
                }
                else
                {
                    s.Slot = -1;
                    done = true;
                }
            } while (!done);
            c.CardSprites[CreationScreen.SpriteMember] = default;
            c.CardSprites[CreationScreen.SpriteMember + 1] = default;
        }

        /// <summary>
        /// A made member's review: its sheet with the keep and delete cards in place of the member cards; delete empties
        /// the place (gone, not made) and the caption says leave; either rebuilds the member cards and turns them back.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_review_member")]
        public static IEnumerable<Request> ReviewMember(CreationScreen c)
        {
            CreationState s = c.S;
            CreationLayout l = c.L;
            c.Cards[2].Old = c.Cards[2].Next;
            c.Cards[3].Old = c.Cards[3].Next;
            c.Cards[2].Next = l.Keep;
            c.Cards[3].Next = l.Delete;
            yield return Request.Call(CreationCards.FlipCards(c, 0, 6));
            if (c.Left) yield break;
            CreationCards.DrawSheetPanel(c, 6);
            yield return c.FlipCopyRect(l.BackgroundLowerRow, 0, ScreenLayers.Height - l.BackgroundLowerRow, ScreenLayers.Width);
            if (c.Left) yield break;
            var choice = new Out<int>();
            bool done = false;
            do
            {
                yield return Request.Call(WaitChoice(c, choice));
                if (c.Left) yield break;
                switch (choice.Value)
                {
                    case HitSecond:
                        s.Current.Status = CreationRules.StatusGone;
                        s.Made[s.Slot] = false;
                        c.Cards[CreationCards.CaptionBottom].Next = l.TextLeave;
                        done = true;                                    // falls through: the card also closes the screen
                        break;
                    case HitFirst:
                        done = true;
                        break;
                }
            } while (!done);
            c.Cards[2].Old = c.Cards[2].Next;
            c.Cards[3].Old = c.Cards[3].Next;
            c.Cards[2].Next = MemberCard;
            c.Cards[3].Next = MemberCard;
            CreationCards.BuildMemberCards(c);
            yield return Request.Call(CreationCards.FlipCards(c, 0, 6));
        }

        /// <summary>The sex screen: cards 2 and 3 (hit 3 and 4) are male and female; the back card steps back to the member screen.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_sex")]
        [PortedFrom("prophet-code1", "0x00012994")]
        public static IEnumerable<Request> Sex(CreationScreen c)
        {
            CreationLayout l = c.L;
            yield return Request.Call(CreationCards.SetupScreen(c, 0, Cards(-1, -1, l.SexIcon, l.SexIcon + 1), l.TextBackSex, -1, l.MessageSex));
            if (c.Left) yield break;
            var choice = new Out<int>();
            for (;;)
            {
                yield return Request.Call(WaitChoice(c, choice));
                if (c.Left) yield break;
                if (choice.Value > 0)
                {
                    if (choice.Value < HitFirst || choice.Value > HitSecond) continue;
                    c.S.Current.Sex = choice.Value - HitFirst;
                    yield return Request.Call(c.Speak(CreationVoices.Of(l.Voices?.Sex, choice.Value - HitFirst)));
                    if (c.Left) yield break;
                    c.Step++;
                    yield return Request.Call(CreationCards.PickCardAnim(c, choice.Value - 1, l.SheetRow, l.SheetSexCol, 1));
                }
                else
                {
                    c.Step--;
                    yield return Request.Call(CreationCards.PickCardAnim(c, -1, -1, -1, -1));
                }
                yield break;
            }
        }

        /// <summary>The race screen: the six race cards (card k is race k); the back card steps back to the sex screen.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_race")]
        [PortedFrom("prophet-code1", "0x00012a88")]
        public static IEnumerable<Request> Race(CreationScreen c)
        {
            CreationLayout l = c.L;
            yield return Request.Call(CreationCards.SetupScreen(c, 1, Cards(0, 1, 2, 3, 4, 5), l.TextBackRace, -1, l.MessageRace, l.Voices?.AskRace ?? -1));
            if (c.Left) yield break;
            var choice = new Out<int>();
            yield return Request.Call(WaitChoice(c, choice));
            if (c.Left) yield break;
            if (choice.Value != 0)
            {
                c.S.Current.Race = choice.Value - 1;
                yield return Request.Call(c.Speak(CreationVoices.Of(l.Voices?.Race, choice.Value - 1)));
                if (c.Left) yield break;
                c.Step++;
                yield return Request.Call(CreationCards.PickCardAnim(c, choice.Value - 1, l.SheetRow, l.SheetRaceCol, 2));
            }
            else
            {
                c.Step--;
                yield return Request.Call(CreationCards.PickCardAnim(c, -1, -1, -1, -1));
            }
        }

        /// <summary>
        /// The class screen for up to three classes: per class slot the six class cards (blank where the race and the
        /// classes picked allow none, CreationRules.AllowedClasses); a pick goes into the record and, at the next slot,
        /// its card slides to the sheet. The back card at the first slot steps back to the race screen, at a later slot
        /// it clears the picks and starts over; the accept card (from the second slot) takes the classes picked. A choice
        /// taken puts the classes in their order (CreationRules.OrderClasses) and goes on to the alignment.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_class")]
        [PortedFrom("prophet-code1", "0x000136c8")]
        public static IEnumerable<Request> Classes(CreationScreen c)
        {
            CreationState s = c.S;
            CreationLayout l = c.L;
            var classSprite = new int[6];
            var allowed = new bool[6];
            var hit = new Out<int>();
            int choice = 0, result = 0, pickState;
            bool screenShown = false;
            CreationRules.ClearClasses(s);
            pickState = 0;
            for (int slot = 0; slot < 3 && result != -1 && pickState == 0; slot++)
            {
                if (!CreationRules.AllowedClasses(s, allowed, slot)) break;
                for (int m = 0; m < 6; m++) classSprite[m] = allowed[m] ? m + l.ClassIcon : l.CardBlank;
                if (screenShown)
                {
                    if (slot != 0)
                    {
                        yield return Request.Call(CreationCards.SlideCard(c, choice - 1, l.SheetRow, l.SheetClassCol));
                        if (c.Left) yield break;
                    }
                    for (int j = 0; j < 6; j++)
                    {
                        if (classSprite[j] != l.CardBlank)
                        {
                            if (slot == 0)
                            {
                                c.Cards[j].Old = c.Cards[j].Next;
                                c.Cards[j].Next = classSprite[j];
                            }
                            else
                            {
                                c.Cards[j].Next = classSprite[j];
                                c.Cards[j].Old = classSprite[j];
                            }
                        }
                        else
                        {
                            c.Cards[j].Old = c.Cards[j].Next;
                            c.Cards[j].Next = l.CardBlank;
                        }
                    }
                    c.DrawRes(l.BackgroundLowerRow, 0, l.BackgroundLower);
                    CreationCards.DrawSheetPanel(c, 3);
                    c.Cards[CreationCards.CaptionBottom].Next = l.TextBackClassAgain;
                    c.Cards[CreationCards.CaptionSecond].Next = l.TextAccept;
                    yield return Request.Call(CreationCards.FlipCards(c, 0, 6));
                }
                else
                {
                    yield return Request.Call(CreationCards.SetupScreen(c, 3, Cards(classSprite[0], classSprite[1], classSprite[2], classSprite[3], classSprite[4], classSprite[5]),
                                                                       l.TextBackClass, -1, l.MessageClass, l.Voices?.AskClass ?? -1));
                    screenShown = true;
                }
                if (c.Left) yield break;
                yield return Request.Call(Released(c));
                if (c.Left) yield break;
                pickState = 0;
                do
                {
                    yield return Request.Call(WaitChoice(c, hit));
                    if (c.Left) yield break;
                    choice = hit.Value;
                    if (choice != 0 && choice != CreationRules.HitAccept)
                    {
                        if (classSprite[choice - 1] != l.CardBlank)
                        {
                            yield return Request.Call(c.Speak(slot == 0 ? CreationVoices.Of(l.Voices?.Class, choice - 1) : (slot == 1 ? l.Voices?.SecondClass : l.Voices?.ThirdClass) ?? -1));
                            if (c.Left) yield break;
                            s.Current.SetClass(slot, choice - 1);
                            result = 1;
                            pickState = 1;
                        }
                    }
                    else if (choice == CreationRules.HitAccept && slot != 0)
                    {
                        result = 1;
                        pickState = 2;
                    }
                    else if (choice == 0)
                    {
                        if (slot != 0)
                        {
                            CreationRules.ClearClasses(s);
                            slot = -1;
                            if (l.ClassBackDealsAnew) screenShown = false;
                        }
                        else result = -1;
                        pickState = 1;
                    }
                } while (pickState == 0);
                pickState--;
            }
            if (choice != 0 && choice != CreationRules.HitAccept) yield return Request.Call(CreationCards.PickCardAnim(c, choice - 1, l.SheetRow, l.SheetClassCol, 3));
            else yield return Request.Call(CreationCards.PickCardAnim(c, -1, -1, -1, -1));
            if (c.Left) yield break;
            c.Step += result;
            if (result == 1) CreationRules.OrderClasses(s);
        }

        /// <summary>The alignment screen: the six alignment cards, blank where the classes allow none (CreationRules.AllowedAlignments); the back card steps back to the class screen.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_alignment")]
        [PortedFrom("prophet-code1", "0x00013be0")]
        public static IEnumerable<Request> Alignment(CreationScreen c)
        {
            CreationLayout l = c.L;
            var allowed = new bool[6];
            var sprite = new int[6];
            CreationRules.AllowedAlignments(c.S, allowed);
            for (int i = 0; i < 6; i++) sprite[i] = allowed[i] ? i + l.AlignIcon : l.CardBlank;
            yield return Request.Call(CreationCards.SetupScreen(c, 3, Cards(sprite[0], sprite[1], sprite[2], sprite[3], sprite[4], sprite[5]), l.TextBackAlignment, -1, l.MessageAlignment,
                                                               l.Voices?.AskAlignment ?? -1));
            if (c.Left) yield break;
            var choice = new Out<int>();
            for (;;)
            {
                yield return Request.Call(WaitChoice(c, choice));
                if (c.Left) yield break;
                if (choice.Value != 0)
                {
                    if (sprite[choice.Value - 1] == l.CardBlank) continue;
                    if (l.Voices != null && choice.Value <= l.Voices.Alignments.Length)
                    {
                        yield return Request.Call(c.Speak(l.Voices.Alignments[choice.Value - 1]));
                        if (c.Left) yield break;
                    }
                    c.S.Current.Alignment = choice.Value - 1;
                    c.Step++;
                    yield return Request.Call(CreationCards.PickCardAnim(c, choice.Value - 1, l.SheetRow, l.SheetAlignmentCol, 4));
                }
                else
                {
                    c.Step--;
                    yield return Request.Call(CreationCards.PickCardAnim(c, -1, -1, -1, -1));
                }
                yield break;
            }
        }

        /// <summary>
        /// The portraits of the member's sex offered on the six cards of a page (<see cref="CreationLayout.FacesPerPage"/>
        /// pages of <see cref="CreationLayout.FacesOffered"/>, or of <see cref="CreationLayout.FacesOfSex"/>): false where the card is blank, the portrait the other
        /// member made of the same sex uses, or the portrait never offered (<see cref="CreationLayout.FaceBlocked"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_portrait")]
        [OriginalBugKept("DF-E86", "Thomas, 19.12.2026: kept as the original, marked (found in the fork's reading of revenloft-re, not in its list): the portrait at page + card 17 is blanked, " +
                                   "so of each sex's 23 portraits only the first 17 are offered; the others belong to the companions",
                         "src/game/chargen/chargen.c:949")]
        public static void PortraitsOffered(CreationScreen c, int page, bool[] offered)
        {
            CreationState s = c.S;
            int sex = s.Current.Sex, other = s.Slot ^ 1;
            for (int k = 0; k < 6; k++)
            {
                if (s.Party[other].Sex == sex && s.Made[other] && s.Party[other].Face == page + k) offered[k] = false;
                else if (page + k == c.L.FaceBlocked) offered[k] = false;      // DF-E86
                else offered[k] = c.L.FacesOfSex == null || page + k < c.L.FacesOfSex[sex];
            }
        }

        /// <summary>
        /// The portrait screen: six portraits of the member's sex a page, grey but the one under the pointer, which shows
        /// in colour (asked every tick); a click on one takes it and goes on to the review, the accept card turns the page,
        /// the back card steps back to the alignment.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_portrait")]
        [PortedFrom("prophet-code1", "0x00013d38")]
        [NotOriginal(NotOriginalKind.Addition, "the pointer and the buttons are asked once a tick; the original asked without pause")]
        public static IEnumerable<Request> Portrait(CreationScreen c)
        {
            CreationState s = c.S;
            CreationLayout l = c.L;
            var g = c.G;
            var offered = new bool[6];
            int page = 0, state = 0, sex = s.Current.Sex;
            bool first = true;
            var hitOut = new Out<int>();
            while (state == 0)
            {
                if (!first) for (int k = 0; k < 6; k++) c.Cards[k].Old = c.Cards[k].Next;
                PortraitsOffered(c, page, offered);
                for (int k = 0; k < 6; k++) c.Cards[k].Next = offered[k] ? CreationCards.FaceEntry(c, sex, page + k) : l.CardBlank;
                if (first)
                {
                    yield return Request.Call(CreationCards.SetupScreen(c, 4, Cards(c.Cards[0].Next, c.Cards[1].Next, c.Cards[2].Next, c.Cards[3].Next, c.Cards[4].Next, c.Cards[5].Next),
                                                                       l.TextBackPortrait, l.TextMore, l.MessagePortrait, l.Voices?.AskPortrait ?? -1));
                    first = false;
                }
                else yield return Request.Call(CreationCards.FlipCards(c, 0, 6));
                if (c.Left) yield break;
                yield return Request.Call(Released(c));
                if (c.Left) yield break;
                state = 0;
                for (;;)
                {
                    int prev = -1, hit;
                    while (c.PollButtons() == 0)
                    {
                        if (c.Left) yield break;
                        hit = CreationRules.HitTest(c.T, c.Step, g.Input.PointerRow, g.Input.PointerCol);
                        if (prev != hit)
                        {
                            if (prev > 0 && prev != CreationRules.HitAccept && offered[prev - 1]) DrawPortraitCard(c, prev - 1, CreationCards.FaceEntry(c, sex, page + prev - 1), c.Grey[0]);
                            if (hit > 0 && hit != CreationRules.HitAccept && offered[hit - 1]) DrawPortraitCard(c, hit - 1, CreationCards.FaceEntry(c, sex, page + hit - 1), null);
                            prev = hit;
                        }
                        yield return Request.Frame(1);
                    }
                    if (c.Left) yield break;
                    hit = CreationRules.HitTest(c.T, c.Step, g.Input.PointerRow, g.Input.PointerCol);
                    if (hit < 0)
                    {
                        yield return Request.Frame(1);
                        continue;
                    }
                    if (hit != 0 && hit != CreationRules.HitAccept)
                    {
                        if (offered[hit - 1])
                        {
                            s.Current.Face = page + hit - 1;
                            yield return Request.Call(CreationCards.PickCardAnim(c, hit - 1, l.SheetRow, l.SheetPortraitCol, 5));
                            if (c.Left) yield break;
                            yield return Request.Call(c.Speak(CreationVoices.Of(l.Voices?.Portrait, sex)));
                            if (c.Left) yield break;
                            state = 2;
                            c.Step++;
                        }
                    }
                    else if (hit == CreationRules.HitAccept)
                    {
                        page += l.FacesPerPage;
                        if (page >= (l.FacesOfSex != null ? l.FacesOfSex[sex] : l.FacesOffered)) page = 0;
                        state = 1;
                    }
                    else
                    {
                        c.Step--;
                        yield return Request.Call(CreationCards.PickCardAnim(c, -1, -1, -1, -1));
                        if (c.Left) yield break;
                        state = 2;
                    }
                    if (state != 0) break;
                    yield return Request.Frame(1);                      // a click on a blank card: the button is still down
                }
                state--;
            }
        }

        // Card `card` of the portrait screen drawn anew on the draw page and copied to the page shown: the frame, and the
        // face through `remap` (the grey table) or in its colours.
        static void DrawPortraitCard(CreationScreen c, int card, int face, byte[] remap)
        {
            int row = c.CardRow(card), col = c.CardCol(card);
            c.DrawRes(row, col, c.L.Frame);
            c.DrawRes(row + c.L.FaceRow, col, face, remap);
            c.CopyRect(row + c.L.FaceRow, col, c.L.FaceCopyRows, c.CardCols);     // cursor_copy_rect(…, x + 0x15, y, 0x50, 0x30)
        }

        /// <summary>
        /// The review screen of a member rolled anew (the generator seeded with the clock): the stats card between the
        /// reroll and edit cards. Back steps back to the portrait; reroll rolls again and turns the stats card; the stats
        /// card goes on to keep or delete; edit opens the attribute editor.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_review")]
        public static IEnumerable<Request> Review(CreationScreen c)
        {
            CreationState s = c.S;
            CreationLayout l = c.L;
            CreationRules.BeginReview(s, c.G.Clock.Ticks);              // rng_seed(clock_ticks()), the roll, no line selected
            c.CardSprites[CreationScreen.SpriteStats] = CreationCards.GrabStatPanel(c);
            yield return Request.Call(CreationCards.SetupScreen(c, 5, Cards(-1, -1, -1, -1, -1, -1, l.Reroll, StatsCard, l.Edit), l.TextBackReview, -1, l.MessageClickAccept));
            if (c.Left) yield break;
            var choice = new Out<int>();
            int result;
            do
            {
                for (int k = 0; k < 2; k++)
                {
                    c.DrawImage(l.PanelRow, l.PanelCol, c.CardSprites[CreationScreen.SpriteStats]);
                    c.DrawRes(l.PanelRow, l.EditCardCol, l.Edit);
                    yield return c.Flip();
                    if (c.Left) yield break;
                }
                result = 0;
                do
                {
                    yield return Request.Call(WaitChoice(c, choice));
                    if (c.Left) yield break;
                    switch (choice.Value)
                    {
                        case 0:
                            result = 2;
                            yield return Request.Call(CreationCards.PickCardAnim(c, -1, -1, -1, -1));
                            if (c.Left) yield break;
                            c.Step--;
                            break;
                        case HitRaise:                                  // the reroll card
                            c.CardSprites[CreationScreen.SpriteOldStats] = c.CardSprites[CreationScreen.SpriteStats];
                            CreationRules.RollCharacter(s);
                            c.CardSprites[CreationScreen.SpriteStats] = CreationCards.GrabStatPanel(c);
                            c.Cards[6].Old = c.Cards[6].Next;
                            c.Cards[8].Old = c.Cards[8].Next;
                            c.Cards[7].Old = c.Cards[7].Next;
                            c.Cards[7].Next ^= 1;
                            yield return Request.Call(CreationCards.FlipCards(c, 7, 8));
                            if (c.Left) yield break;
                            result = 1;
                            break;
                        case HitPanel:                                  // the stats card: keep or delete
                            yield return Request.Call(CreationCards.PickCardAnim(c, -1, -1, -1, -1));
                            if (c.Left) yield break;
                            yield return Request.Call(KeepOrDelete(c));
                            if (c.Left) yield break;
                            result = 2;
                            c.Step++;
                            break;
                        case HitLower:                                  // the edit card
                            c.Message = c.Text(l.MessageEdit);
                            DrawMessage(c);
                            yield return Request.Call(EditAttributes(c));
                            if (c.Left) yield break;
                            c.Message = c.Text(l.MessageClickAccept);
                            DrawMessage(c);
                            result = 1;
                            break;
                    }
                } while (result == 0);
            } while (--result == 0);                                    // 1: show the cards again, 2: leave the screen
            c.CardSprites[CreationScreen.SpriteOldStats] = default;
            c.CardSprites[CreationScreen.SpriteStats] = default;
        }

        // The message bar with the message on the draw page, copied to the page shown (gfx_draw_res(0, 5, 0, 0x2a, 7),
        // text_draw_centred, gfx_rect_copy(g_draw_page ^ 1, …, 0x14, 0x140)).
        static void DrawMessage(CreationScreen c)
        {
            CreationLayout l = c.L;
            c.DrawRes(l.MessageRow, l.MessageCol, l.MessageBar);
            c.TextCentred(l.MessageRow, l.MessageCol, l.MessageSpan, c.Message, l.MessageFont);
            c.CopyRect(l.MessageRow, l.MessageCol, l.MessageRows, l.MessageSpan);
        }

        /// <summary>
        /// The attribute editor of the review screen: the plus and minus cards beside the stat panel. A click on the panel
        /// selects the line under the pointer (CreationRules.StatLineAt); plus and minus (or the keypad's + and -) change
        /// it with the click's buttons (CreationRules.AdjustStat) and the panel is drawn anew; back leaves, and the panel
        /// becomes the stats card again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_edit_attributes")]
        public static IEnumerable<Request> EditAttributes(CreationScreen c)
        {
            CreationState s = c.S;
            CreationLayout l = c.L;
            for (int k = 6; k < 9; k++) c.Cards[k].Old = c.Cards[k].Next;
            c.Cards[6].Next = l.Plus;
            c.Cards[8].Next = l.Minus;
            c.Cards[CreationCards.CaptionBottom].Next = l.TextEditBack;
            yield return Request.Call(CreationCards.FlipCards(c, 6, 9));
            if (c.Left) yield break;
            c.SyncPages();
            s.StatSelected = -1;
            var choice = new Out<int>();
            bool done = false;
            do
            {
                yield return Request.Call(WaitChoice(c, choice));
                if (c.Left) yield break;
                if (choice.Value == 0) done = true;
                else if (choice.Value == HitRaise || choice.Value == HitLower)
                {
                    if (CreationRules.AdjustStat(s, choice.Value == HitRaise))
                    {
                        CreationCards.DrawStatPanel(c, l.PanelRow, l.PanelCol);
                        c.CopyRect(l.PanelRow, l.PanelCol, c.CardRows, c.CardCols);
                        yield return Request.Call(Released(c));
                        if (c.Left) yield break;
                    }
                }
                else if (choice.Value == HitPanel)
                {
                    s.StatSelected = CreationRules.StatLineAt(c.G.Input.PointerRow);
                    CreationCards.DrawStatPanel(c, l.PanelRow, l.PanelCol);
                    c.CopyRect(l.PanelRow, l.PanelCol, c.CardRows, c.CardCols);
                    yield return Request.Call(Released(c));
                    if (c.Left) yield break;
                }
            } while (!done);
            s.StatSelected = -1;
            var panel = CreationCards.GrabStatPanel(c);
            c.CardSprites[CreationScreen.SpriteStats] = panel;
            c.CardSprites[CreationScreen.SpriteOldStats] = panel;
            for (int k = 6; k < 9; k++) c.Cards[k].Old = c.Cards[k].Next;
            c.Cards[6].Next = l.Reroll;
            c.Cards[8].Next = l.Edit;
            c.Cards[CreationCards.CaptionBottom].Next = l.TextBackReview;
            yield return Request.Call(CreationCards.FlipCards(c, 6, 9));
        }

        /// <summary>
        /// "Keep this character?": the keep and delete cards (hit 3 and 4, the hit test of the first screens). Keep asks
        /// for the name and makes the member; delete marks it not made and gone.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_keep_or_delete")]
        public static IEnumerable<Request> KeepOrDelete(CreationScreen c)
        {
            CreationLayout l = c.L;
            c.Step++;
            yield return Request.Call(CreationCards.SetupScreen(c, 6, Cards(-1, -1, l.Keep, l.Delete), -1, -1, l.MessageKeep));
            c.Step--;
            if (c.Left) yield break;
            var choice = new Out<int>();
            for (;;)
            {
                int savedStep = c.Step;
                c.Step = StepMember;                                    // the hit test of cards 0 to 5
                yield return Request.Call(WaitChoice(c, choice));
                c.Step = savedStep;
                if (c.Left) yield break;
                if (choice.Value == HitFirst)
                {
                    yield return Request.Call(CreationCards.PickCardAnim(c, -1, -1, -1, -1));
                    if (c.Left) yield break;
                    yield return Request.Call(EnterName(c));
                    if (c.Left) yield break;
                    CreationRules.Keep(c.S);
                    yield break;
                }
                if (choice.Value == HitSecond)
                {
                    yield return Request.Call(CreationCards.PickCardAnim(c, -1, -1, -1, -1));
                    if (c.Left) yield break;
                    CreationRules.Discard(c.S);
                    yield break;
                }
            }
        }

        /// <summary>
        /// The name screen: the name field on card 7, the name entered, then the field with the name kept as the stats
        /// card's picture (the member cards show it) and the screen faded out.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_enter_name")]
        public static IEnumerable<Request> EnterName(CreationScreen c)
        {
            CreationLayout l = c.L;
            yield return Request.Call(CreationCards.SetupScreen(c, 6, Cards(-1, -1, -1, -1, -1, -1, -1, l.Frame, -1), -1, -1, l.MessageName));
            if (c.Left) yield break;
            c.DrawRes(l.PanelRow, l.PanelCol, l.Frame);
            yield return c.Flip();
            if (c.Left) yield break;
            yield return Request.Call(EditName(c, l.NameRow, l.NameMax));
            if (c.Left) yield break;
            c.DrawRes(l.PanelRow, l.PanelCol, l.Frame);
            c.TextCentred(l.NameRow, l.PanelCol, l.NameWidth, c.S.Current.Name, l.CardFont);
            c.CardSprites[CreationScreen.SpriteStats] = c.Grab(l.PanelRow, l.PanelCol, c.CardRows, c.CardCols);
            c.Cards[7].Old = NameCardOld;
            c.Cards[7].Next = NameCardNext;
            yield return Request.Call(CreationCards.PickCardAnim(c, -1, -1, -1, -1));
        }

        /// <summary>
        /// The name after key <paramref name="key"/> in the name's field (chargen_edit_name): Backspace takes the last
        /// character off; a capital letter, a digit or a space is added while the name is shorter than
        /// <paramref name="max"/> characters and the character's width plus the name's (<paramref name="charWidth"/>,
        /// <paramref name="textWidth"/>, font 0) stays below <paramref name="fieldWidth"/>; any other key changes nothing
        /// (Enter ends the field, its caller's part).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_edit_name")]
        public static string NameAfterKey(string name, int key, int max, int fieldWidth, Func<string, int> textWidth, Func<char, int> charWidth)
        {
            var line = new TextLine(name);
            TextEntry.Step(line, key, NameCharacter, max, (text, code) => charWidth((char)code) + textWidth(text) < fieldWidth);
            return line.Text;
        }

        // The characters a name takes: capitals, a space, digits (chargen_edit_name), and the German program's letters.
        static bool NameCharacter(int key) => key >= 'A' && key <= 'Z' || key == ' ' || key >= '0' && key <= '9' || TextEntry.IsUmlaut(key);

        /// <summary>
        /// The name typed into the field at row <paramref name="row"/> (chargen_edit_name): the member's name emptied, then
        /// each key until Enter: Backspace takes the last character off, a capital, a digit or a space goes on while the
        /// name is shorter than <paramref name="max"/> and fits the field (<see cref="NameAfterKey"/>); the field and the
        /// name are drawn again after each key. Between the keys the cursor right of the name blinks every
        /// <see cref="CreationLayout.NameBlinkTicks"/> ticks. Escape at a key's peek leaves the creation, as the original's
        /// quit check in its key readers does.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_edit_name")]
        [NotOriginal(NotOriginalKind.Addition, "the keys come through the simulation's text entry (TextEntry: on while the name is typed, off at every way out); the original's peek loop polls without pause, here once a tick")]
        public static IEnumerable<Request> EditName(CreationScreen c, int row, int max)
        {
            CreationLayout l = c.L;
            GameState g = c.G;
            bool blinkOn = true;
            int key = 0;
            string name = "";
            c.S.Current.Name = "";                                      // memset(name, 0, …)
            int col = l.PanelCol + l.NameWidth / 2;                     // text_set_pos(x, 0xa0): the field's middle
            var typed = new Out<int>();
            TextEntry.Begin(g);
            while (key != KeyEnter)
            {
                c.RectFill(row, col, 10, 1, l.NameCursorOn);
                uint deadline = g.Clock.Ticks + (uint)l.NameBlinkTicks;
                yield return c.FlipCopyRect(row, l.PanelCol, 10, l.NameWidth);
                if (c.Left) { TextEntry.End(g); yield break; }
                while (Keyboard.NextEvent(g, false) == 0)               // eng_next_event(&ev, ENG_EVENT_PEEK)
                {
                    yield return Request.Frame(1);
                    if (c.PollEscape()) { TextEntry.End(g); yield break; }
                    if ((int)(deadline - g.Clock.Ticks) >= 0) continue;
                    deadline = g.Clock.Ticks + (uint)l.NameBlinkTicks;
                    blinkOn = !blinkOn;
                    c.RectFill(row, col, 10, 1, blinkOn ? l.NameCursorOn : l.NameCursorOff);
                    yield return c.Flip();
                    if (c.Left) { TextEntry.End(g); yield break; }
                }
                if (c.PollEscape()) { TextEntry.End(g); yield break; }
                blinkOn = false;
                c.RectFill(row, col, 10, 1, l.NameCursorOff);
                yield return Request.Call(TextEntry.WaitKey(typed));    // eng_next_event(&ev, ENG_EVENT_WAIT)
                key = typed.Value;
                name = c.NameAfterKey(name, key);
                c.S.Current.Name = name;
                c.RectFill(row, l.PanelCol, 10, l.NameWidth, l.NameCursorOff);
                int width = c.TextWidth(name, l.CardFont);
                c.TextCentred(row, l.PanelCol, l.NameWidth, name, l.CardFont);
                col = l.PanelCol + ((l.NameWidth - width) >> 1) + width;  // text_get_col after text_draw_centred
            }
            TextEntry.End(g);
        }

        // The nine cards' pictures for SetupScreen: the ones given, -1 for the rest.
        static int[] Cards(params int[] first)
        {
            var cards = new int[9];
            for (int k = 0; k < cards.Length; k++) cards[k] = k < first.Length ? first[k] : -1;
            return cards;
        }
    }

    public sealed partial class CreationScreen
    {
        /// <summary>
        /// The mouse's buttons now after the quit check (cursor_poll_buttons: sys_poll_quit, then the driver's status):
        /// Escape pending leaves the creation (<see cref="Left"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/gfx/cursor.c", "cursor_poll_buttons")]
        public int PollButtons()
        {
            PollEscape();
            return Mouse.PollButtons(G);
        }

        /// <summary>The first portrait's picture number in the portraits' RES file (g_face_res_base, INIT entry 2); 0 without the game's files.</summary>
        public int FaceBase => G.Art != null && G.Art.PortraitBase >= 0 ? G.Art.PortraitBase : 0;

        /// <summary>The name after <paramref name="key"/> (<see cref="CharacterCreation.NameAfterKey"/>) in the layout's field and the cards' font.</summary>
        public string NameAfterKey(string name, int key) =>
            CharacterCreation.NameAfterKey(name, key, L.NameMax, L.NameWidth, s => TextWidth(s, L.CardFont), ch => CharWidth(ch, L.CardFont));
    }
}
