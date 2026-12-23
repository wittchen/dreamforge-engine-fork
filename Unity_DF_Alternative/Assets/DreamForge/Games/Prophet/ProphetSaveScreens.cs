// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: its save and load screens' pictures and places, its game menu, its options and the question before a quick load. All of it
// is laid out as in Menzoberranzan (MenzoSaveScreens, MenzoMenu), with other pictures and colours. The words are the engine's own.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetSaveScreens
    {
        static readonly StoneTiles Stones = MenzoSaveScreens.StonesOf(0x10);

        [PortedFrom("prophet-code2", "0x000145dc, 0x00018688, 0x00018df0, 0x00018fe4, 0x00018a5c, 0x00019468, 0x000191d8")]
        public static readonly SaveScreenLayout Layout = new SaveScreenLayout
        {
            QuickBeep = true, Stones = Stones, SaveButtons = 0x41, LoadButtons = 0x64,
            ButtonCol = 0x14, FirstRow = 0x15, SlotRows = 0x25, ButtonRows = 0x19, ButtonCols = 0x48,
            NameCol = 100, NameRow = 0x1d, StripRows = 0xf, StripCols = 0xd8, Font = 0,
            MaxChars = 0x31, MaxWidth = 0xd2, Cursor = 0x7c,
            // the ornament stands on the sides of every frame (0x00039fec)
            Panel = new MessagePanelLayout { Row = 0x23, TextRow = 0x28, Font = 0, Frame = (canvas, art, random, row, col, rows, cols) => MenzoSaveScreens.Frame(Stones, 0, canvas, art, random, row, col, rows, cols) },
            Empty = "EMPTY", QuickName = "QUICKSAVE",
            RestoreFailed = "This place holds no game to load.", SaveFailed = "The game could not be saved. Is there room on the disk?",
            QuickSaveFailed = "The quick save failed", QuickRestoreFailed = "There is no quick save to load",
            QuickLoadQuestion = "Go back to the quick save?", QuestionFont = 0,
        };

        const int FirstColour = 0x70;
        static readonly byte[][] MenuColours = { MenzoMenu.Remap(FirstColour, 0x90), MenzoMenu.Remap(FirstColour, 0xa0), MenzoMenu.Remap(FirstColour, 0x70) };

        [PortedFrom("prophet-code2", "0x00019530, 0x000194d0")]
        [NotOriginal(NotOriginalKind.Placeholder, "rest, pray and memorize say that they are not there yet")]
        public static IEnumerable<Request> Menu(GameState g) => MenzoMenu.Run(g, MenuColours, null);

        /// <summary>The options screen, as in Menzoberranzan on this game's stones.</summary>
        [PortedFrom("prophet-code2", "0x00017154, 0x00017828, 0x00016f20")]
        [NotOriginal(NotOriginalKind.Addition, "the original's eleventh line, the size of the view's window, is left out: the view fills the window (Thomas, 23 December 2026)")]
        public static readonly OptionsLayout Options = MenzoMenu.OptionsOf(Stones, 0xfa);

        [PortedFrom("prophet-code2", "0x00016df0, 0x00017828")]
        public static IEnumerable<Request> RunOptions(GameState g) => MenzoMenu.RunOptions(g, Options);
    }
}
