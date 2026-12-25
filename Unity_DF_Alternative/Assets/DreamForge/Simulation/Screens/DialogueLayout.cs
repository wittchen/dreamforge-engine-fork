// SPDX-License-Identifier: GPL-3.0-only
// The conversation screen's layout as data in the original's pixels (docs/architecture.md, "Screens"): the game gives its
// own (Games/<game>/...DialogueLayout). Places are given as the original gives them, a row (0 .. 399) and a column
// (0 .. 319); the pictures as offsets from the conversations' RES entry (DialogueState.ResBase).
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>Where the conversation screen draws and takes clicks, and which pictures, colours and texts it uses.</summary>
    public sealed class DialogueLayout
    {
        /// <summary>A copy to change a few places in (<see cref="ScreenArt.Phrases"/>: an edition in another language).</summary>
        public DialogueLayout Copy() => (DialogueLayout)MemberwiseClone();

        // ---- the pictures (offsets from DialogueState.ResBase in RES file Group)
        /// <summary>The RES file of the screen's pictures and of the scripts' pictures; the RES file of the portraits; the font of every text.</summary>
        public int Group = -1, PortraitGroup = -1, Font = -1;
        /// <summary>The two halves of the background, the answer field, the speech box, an empty party slot, the four corners (frames 0 to 3), the middle piece of the party panel.</summary>
        public int TopPicture, BottomPicture, AnswerPicture, SpeechPicture, EmptySlotPicture, CornerPicture, MiddlePicture;

        /// <summary>
        /// A game whose screen is one picture: its entry in RES file <see cref="ScreenGroup"/>, counted from no base. The
        /// speech box and the answer field are then the parts of it that are shown. -1: the pictures above.
        /// </summary>
        public int BackgroundPicture = -1, ScreenGroup = -1;

        // ---- the background
        /// <summary>Where the background's halves go.</summary>
        public int TopRow, TopCol, BottomRow, BottomCol;

        // ---- the picture field (the figure's pictures)
        /// <summary>The four corners' places: rows and columns, in the order of their frames.</summary>
        public int[] CornerRows = new int[4], CornerCols = new int[4];
        /// <summary>The field's part of the screen that is shown after the answer menu came up: row, column, rows, columns.</summary>
        public int FieldRow, FieldCol, FieldRows, FieldCols;
        /// <summary>What is added to the row and column of every picture a script draws.</summary>
        public int PictureRow, PictureCol;
        /// <summary>The clip window of a picture drawn in strips (script op 38): first and last row and column, both included (the column bounds as the original's clip window keeps them, on 4-pixel steps).</summary>
        public int ClipRow0, ClipCol0, ClipRow1, ClipCol1;

        // ---- the speech box (the figure's line)
        /// <summary>The speech box's picture's place; its text's first row and column, rows per line and width.</summary>
        public int SpeechRow, SpeechCol, SpeechTextRow, SpeechTextCol, SpeechLineStep, SpeechTextWidth;
        /// <summary>The speech box's part of the screen that is shown when the figure speaks: row, column, rows, columns.</summary>
        public int SpeechShowRow, SpeechShowCol, SpeechShowRows, SpeechShowCols;

        // ---- the answer field
        /// <summary>The answer field's picture's place; its part of the screen shown when the highlight moves: rows and columns.</summary>
        public int AnswerRow, AnswerCol, AnswerShowRows, AnswerShowCols;
        /// <summary>The first answer's row, the rows between two answers, the number's column, the text's column, rows per line and width.</summary>
        public int AnswerTopRow, AnswerStep, AnswerNumberCol, AnswerTextCol, AnswerLineStep, AnswerTextWidth;
        /// <summary>The character after an answer's number.</summary>
        public char AnswerNumberMark = ':';
        /// <summary>Each answer begins with the name of who says it and stands below the one before, however many lines that has; the rows left between two.</summary>
        public bool AnswersWithNames;
        public int AnswerGap;
        /// <summary>What stands between the name and the answer.</summary>
        public string NameSeparator = ": ";
        /// <summary>The text's colour, and the one the answer under the pointer has instead.</summary>
        public byte TextColour = DialogueState.TextRemapHighlight, HighlightColour = DialogueState.HighlightColour;
        /// <summary>The answer menu's pointer test: the row below the last answer's place, and the columns the original means to test (left, right).</summary>
        public int AnswerBottomRow, AnswerCol0, AnswerCol1;

        // ---- the spoken answer
        /// <summary>The speaker's name: its row, centred over the columns from <see cref="NameCol"/> on, <see cref="NameSpan"/> wide; the answer's text: first row, column, rows per line, width.</summary>
        public int NameRow, NameCol, NameSpan, SpokenRow, SpokenCol, SpokenLineStep, SpokenWidth;
        /// <summary>The character after the speaker's name.</summary>
        public char NameMark = ':';

        // ---- the party panel
        /// <summary>The portraits' row; the first one's column, the columns between two, the extra column of the right pair (members 2 and 3).</summary>
        public int PortraitRow, PortraitCol, PortraitStep, RightPairShift;
        /// <summary>The portraits' columns, where they do not lie at even steps; null: the steps.</summary>
        public int[] PortraitCols;
        /// <summary>A frame of its own round each portrait (RES file <see cref="ScreenGroup"/>): its row and its column from the portrait's; null: none. The middle piece and the empty slots are then part of the background.</summary>
        public int[] FramePictures;
        public int FrameRow, FrameOffset;
        /// <summary>The panel is the portraits alone: black for who does not speak now and for every status from this one on; 0: with bars and frames.</summary>
        public int BlackFrom;
        /// <summary>A dead member's portrait is black.</summary>
        public bool DeadIsBlack;
        /// <summary>The button that writes the conversation into a file (<see cref="ConversationPrint"/>), its frames off and on: its picture (RES file <see cref="ScreenGroup"/>), its place, its click box; -1: none.</summary>
        public int PrintPicture = -1, PrintRow, PrintCol;
        public ScreenBox PrintBox;
        /// <summary>The black strip beside a portrait: its column after the portrait's, its rows and columns, its colour.</summary>
        public int StripOffset, StripRows, StripCols;
        public byte StripColour;
        /// <summary>The health bar in the strip: its column after the portrait's, its length (rows when full) and width.</summary>
        public int BarOffset, BarLength, BarWidth;
        /// <summary>The bar's colour when fuller than full, above <see cref="BarLow"/>, and up to it.</summary>
        public byte BarOverColour, BarColour, BarLowColour;
        public int BarLow;
        /// <summary>The middle piece's place.</summary>
        public int MiddleRow, MiddleCol;
        /// <summary>An empty slot's picture: its row; its column is <see cref="EmptyCol"/> + member x <see cref="PortraitStep"/> + member / 2.</summary>
        public int EmptyRow, EmptyCol;

        // ---- the member who leaves (a full party)
        /// <summary>The question's stone frame: row, column, rows, columns; its text: first row, column, rows per line, width.</summary>
        public int DropFrameRow, DropFrameCol, DropFrameRows, DropFrameCols, DropTextRow, DropTextCol, DropLineStep, DropTextWidth;
        /// <summary>The question (the program's own text, not one of the game's strings).</summary>
        public string DropPrompt = "";
        /// <summary>The click box of a portrait: rows from <see cref="DropClickRow"/>, <see cref="DropClickRows"/> of them; columns from the portrait's column without the right pair's extra column, <see cref="DropClickCols"/> of them.</summary>
        public int DropClickRow, DropClickRows, DropClickCols;

        /// <summary>The first column of member <paramref name="k"/>'s portrait.</summary>
        public int ColOf(int k) => PortraitCols != null ? PortraitCols[k] : k * PortraitStep + PortraitCol + (k >= 2 ? RightPairShift : 0);

        // ---- member status bits
        /// <summary>Status bits: gone (an empty slot, and every status at or above it), dead, paralysed, possessed, state 0x40, a companion who joined.</summary>
        public int Gone = 0x8000, Dead = 0x4000, Paralysed = 0x1000, Possessed = 0x100, State40 = 0x40, Guest = 0x80;
    }
}
