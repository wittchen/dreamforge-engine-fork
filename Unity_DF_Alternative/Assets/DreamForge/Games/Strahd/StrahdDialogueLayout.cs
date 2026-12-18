// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's conversation screen layout (revenloft-re src/game/script/dialogue.c): the places, pictures,
// colours and the question of the conversation's screen functions, in the order they appear there.
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdDialogueLayout
    {
        /// <summary>The game's conversation screen layout.</summary>
        public static readonly DialogueLayout Layout = new DialogueLayout
        {
            // res_get(..., 9), the portraits res_get(..., 1), every text in font 1
            Group = 9, PortraitGroup = 1, Font = 1,
            TopPicture = 0, BottomPicture = 1, AnswerPicture = 2, SpeechPicture = 3, EmptySlotPicture = 4, CornerPicture = 5, MiddlePicture = 6,

            // dialogue_start_encounter: the background
            TopRow = 0, TopCol = 0, BottomRow = 0xc8, BottomCol = 0,

            // dialogue_draw_frame_corners; script_step op 17 (the field shown) and op 38 (gfx_set_clip(8, 0xc, 0xcf, 0x9b))
            CornerRows = new[] { 8, 8, 0xa6, 0xa6 }, CornerCols = new[] { 0xc, 0x74, 0xc, 0x74 },
            FieldRow = 8, FieldCol = 0xc, FieldRows = 0xc8, FieldCols = 0x90,
            ClipRow0 = 8, ClipCol0 = 0xc, ClipRow1 = 0xcf, ClipCol1 = 0x9b,

            // dialogue_say_line
            SpeechRow = 0x1e, SpeechCol = 0xac, SpeechTextRow = 0x20, SpeechTextCol = 0xaf, SpeechLineStep = 0xc, SpeechTextWidth = 0x7b,
            SpeechShowRow = 8, SpeechShowCol = 0xa0, SpeechShowRows = 0xd2, SpeechShowCols = 0xa0,

            // dialogue_draw_answers, dialogue_answer_menu
            AnswerRow = 0xdc, AnswerCol = 0, AnswerShowRows = 0x50, AnswerShowCols = 0x140,
            AnswerTopRow = 0xdd, AnswerStep = 0x16, AnswerNumberCol = 0x17, AnswerTextCol = 0x1f, AnswerLineStep = 10, AnswerTextWidth = 0x10a,
            AnswerNumberMark = ':', AnswerBottomRow = 0x12a, AnswerCol0 = 0x17, AnswerCol1 = 0x129,

            // dialogue_speak_answer
            NameRow = 0xe7, NameCol = 0, NameSpan = 0x140, NameMark = ':', SpokenRow = 0xf6, SpokenCol = 0x1f, SpokenLineStep = 0xa, SpokenWidth = 0x10a,

            // dialogue_draw_party_panel
            PortraitRow = 0x136, PortraitCol = 0xd, PortraitStep = 0x50, RightPairShift = 1,
            StripOffset = 0x30, StripRows = 0x50, StripCols = 6, StripColour = 0,
            BarOffset = 0x31, BarLength = 0x50, BarWidth = 4, BarOverColour = 0x1b, BarColour = 0x43, BarLowColour = 0x57, BarLow = 0x14,
            MiddleRow = 0x136, MiddleCol = 0x8e, EmptyRow = 0x134, EmptyCol = 0xb,

            // dialogue_choose_member_to_drop, g_drop_member_prompt
            DropFrameRow = 0xf, DropFrameCol = 0x40, DropFrameRows = 0x32, DropFrameCols = 0xc0,
            DropTextRow = 0x14, DropTextCol = 0x46, DropLineStep = 0x12, DropTextWidth = 0xb4,
            DropPrompt = "You need to drop one of your party members.  Who will it be?",
            DropClickRow = 0x136, DropClickRows = 0x30, DropClickCols = 0x20,
        };
    }
}
