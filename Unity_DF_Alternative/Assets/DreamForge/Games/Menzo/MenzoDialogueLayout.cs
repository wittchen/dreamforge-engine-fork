// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's conversation screen: one picture with the places for the speech and the answers in it, each answer with the
// name of who says it, a frame round each portrait, a button that writes the conversation down.
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoDialogueLayout
    {
        [PortedFrom("menzo-code2", "0x0002aa8c, 0x0002a50c, 0x00028850, 0x00028674, 0x0002a3fc, 0x0002a754, 0x00028e80")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the question whom to leave behind is the engine's own")]
        public static readonly DialogueLayout Layout = new DialogueLayout
        {
            Group = 9, PortraitGroup = 1, Font = 0, BackgroundPicture = 0x5a, ScreenGroup = 2,
            PictureRow = 8, PictureCol = 7,
            FieldRow = 8, FieldCol = 0, FieldRows = 200, FieldCols = 0x98,
            ClipRow0 = 8, ClipCol0 = 0xc, ClipRow1 = 0xcf, ClipCol1 = 0x9b,

            SpeechRow = 0x19, SpeechCol = 0xa8, SpeechTextRow = 0x1e, SpeechTextCol = 0xad, SpeechLineStep = 10, SpeechTextWidth = 0x86,
            SpeechShowRow = 0x19, SpeechShowCol = 0xa8, SpeechShowRows = 0xa6, SpeechShowCols = 0x90,

            AnswerRow = 0xde, AnswerCol = 0x18, AnswerShowRows = 0x4f, AnswerShowCols = 0x110,
            AnswersWithNames = true, AnswerTopRow = 0xde, AnswerGap = 2, AnswerTextCol = 0x1d, AnswerLineStep = 10, AnswerTextWidth = 0x106,
            AnswerCol0 = 0x18, AnswerCol1 = 0x128, TextColour = 0x17, HighlightColour = 0x46,

            NameRow = 0xe8, NameCol = 0, NameSpan = 0x140, SpokenRow = 0xf7, SpokenCol = 0x22, SpokenLineStep = 10, SpokenWidth = 0xfc,

            PortraitRow = 0x139, PortraitCols = new[] { 8, 86, 181, 259 },
            FramePictures = new[] { 0x5b, 0x5c, 0x5b, 0x5b }, FrameRow = 0x12f, FrameOffset = -8, DeadIsBlack = true,
            StripOffset = 0x31, StripRows = 0x50, StripCols = 5, StripColour = 0,
            BarOffset = 0x31, BarLength = 0x50, BarWidth = 4, BarOverColour = 0x17, BarColour = 0x43, BarLowColour = 0x57, BarLow = 0x14,

            PrintPicture = 0x5d, PrintRow = 0x13c, PrintCol = 0x89, PrintBox = new ScreenBox(0x93, 0x14c, 0x19, 0x25),

            DropFrameRow = 0x2d, DropFrameCol = 0x40, DropFrameRows = 0x32, DropFrameCols = 0xc0,
            DropTextRow = 0x32, DropTextCol = 0x46, DropLineStep = 0x12, DropTextWidth = 0xb4,
            DropPrompt = "The party is full. Who shall stay behind?",
            DropClickRow = 0x139, DropClickRows = 0x50, DropClickCols = 0x30,
        };
    }
}
