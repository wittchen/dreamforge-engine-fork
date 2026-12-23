// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's conversation screen: one background, the figure's picture on a scroll as large as the picture is, the
// party's portraits black but for the one who speaks.
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetDialogueLayout
    {
        /// <summary>The one conversation whose answers stand in a narrower field further to the right.</summary>
        public const int Narrow = 0x1c;

        public static readonly DialogueLayout Layout = Build(0x18, 0x110, 10), NarrowLayout = Build(0xa0, 0x88, 0);

        [PortedFrom("prophet-code2", "0x0002f278, 0x0002c4e4, 0x0002c308, 0x0002ec80, 0x0002edcc, 0x0002eef8, 0x0002ca70")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the question whom to leave behind is the engine's own")]
        static DialogueLayout Build(int col, int cols, int spokenIndent) => new DialogueLayout
        {
            Group = 9, PortraitGroup = 1, Font = 0, BackgroundPicture = 0x28, ScreenGroup = 2,

            SpeechRow = 0x1e, SpeechCol = 0xac, SpeechTextRow = 0x1e, SpeechTextCol = 0xac, SpeechLineStep = 10, SpeechTextWidth = 0x80,
            SpeechShowRow = 0x1e, SpeechShowCol = 0xac, SpeechShowRows = 0xaa, SpeechShowCols = 0x80,

            AnswerRow = 0xde, AnswerCol = col, AnswerShowRows = 0x4f, AnswerShowCols = cols,
            AnswersWithNames = true, AnswerTopRow = 0xde, AnswerGap = 2, AnswerTextCol = col + 5, AnswerLineStep = 10, AnswerTextWidth = cols - 10,
            AnswerCol0 = col, AnswerCol1 = 0x128, TextColour = 0x0f, HighlightColour = 0xef,

            NameRow = 0xe8, NameCol = col, NameSpan = cols, SpokenRow = 0xf7, SpokenCol = col + spokenIndent, SpokenLineStep = 10, SpokenWidth = cols - 2 * spokenIndent,

            PortraitRow = 0x137, PortraitCols = new[] { 16, 93, 179, 256 }, BlackFrom = 0x2000,
            PrintPicture = 0x5d, PrintRow = 0x14b, PrintCol = 0x94, PrintBox = new ScreenBox(0x93, 0x14c, 0x19, 0x25),

            DropFrameRow = 0x2d, DropFrameCol = 0x40, DropFrameRows = 0x32, DropFrameCols = 0xc0,
            DropTextRow = 0x32, DropTextCol = 0x46, DropLineStep = 0x12, DropTextWidth = 0xb4,
            DropPrompt = "The party is full. Who shall stay behind?",
            DropClickRow = 0x137, DropClickRows = 0x50, DropClickCols = 0x30,
            Possessed = 0, State40 = 0,         // these bits keep nobody here
        };
    }
}
