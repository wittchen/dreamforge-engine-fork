// SPDX-License-Identifier: GPL-3.0-only
// What a game brings to the automap (docs/architecture.md, "The automap of another game"): the pictures past the HUD
// base, the click rectangles, the wall tile per neighbour mask, the printer characters, the legend, the strings of the
// legend and the level titles, the file name and the fixture types that get a symbol of their own (revenloft-re
// src/game/ui/amtables.c, src/game/ui/automap_data.c, src/game/ui/automap.c). The game fills it (WorldRules.Automap);
// without one the automap draws nothing.
namespace DreamForge.Simulation
{
    /// <summary>
    /// A click rectangle of the automap screen as the original keeps it (struct automap_button): its first and last row
    /// and column, both edges included. automap_click tests them with &lt;=, the note modes the last row and column with &lt;.
    /// </summary>
    public readonly struct AutomapButton
    {
        public readonly int Row0, Col0, Row1, Col1;

        public AutomapButton(int row0, int col0, int row1, int col1) { Row0 = row0; Col0 = col0; Row1 = row1; Col1 = col1; }
    }

    public sealed class AutomapLayout
    {
        /// <summary>
        /// The pictures past the HUD base: the cells' tiles and the symbols, the stones of the frame and the floor strip,
        /// the four scroll arrows, the two rails beside the buttons, the buttons (notes off and on, print, save, exit; each
        /// at rest and pressed), "KEY", the book with the level arrows, the quill (add a note), the arches over the window's
        /// top and bottom, the arches at its sides, the backdrop and the eraser (delete a note).
        /// </summary>
        public int CellPictures, Stones, Arrows, Rails, Buttons, Key, Book, Quill, Arches, SideArches, Backdrop, Eraser;

        /// <summary>The RES0 entry the pictures count from; -1: the HUD base.</summary>
        public int PictureBase = -1;

        /// <summary>The game's own part of the screen; null: the screen is S's.</summary>
        public OwnAutomap Own;

        /// <summary>The buttons of <see cref="ButtonBoxes"/> that add and delete a note.</summary>
        public int AddNoteButton = AutomapScreen.ButtonAddNote, DeleteNoteButton = AutomapScreen.ButtonDeleteNote;

        /// <summary>The title stays while a note is added.</summary>
        public bool TitleStays;

        /// <summary>A page of scrolling is ten steps of four cells, each with its own limit, and a held button goes on in single steps; else one jump of 40 cells.</summary>
        public bool PageInSteps;

        /// <summary>The colours floor is drawn in that is only remembered (<see cref="AutomapCells.Remembered"/>), one per palette index; null: as other floor.</summary>
        public byte[] RememberedColours;

        /// <summary>A note ends in CR LF in the text file; else its last line does, and the note in one more LF.</summary>
        public bool NoteEndsInCrLf;

        /// <summary>The twelve click rectangles in the original's order (AUTOMAP_BTN_*: 0-3 the scroll arrows west, east, north, south, 4 add a note, 5 delete a note, 6 and 7 the next and the previous level, 8 notes on or off, 9 print, 10 save, 11 exit).</summary>
        public AutomapButton[] ButtonBoxes = System.Array.Empty<AutomapButton>();

        /// <summary>The wall tile of a plain wall for each neighbour mask (west 1, north 2, south 4, east 8; amt->wall_tiles).</summary>
        public byte[] WallTiles = System.Array.Empty<byte>();

        /// <summary>The printer character of each tile from 0x20 on (amt->print_glyphs; the print reads it for 0x20 to 0x33) and of every other wall tile (amt->print_glyph_solid).</summary>
        public byte[] PrintGlyphs = System.Array.Empty<byte>();
        public byte PrintGlyphSolid;

        /// <summary>The legend's symbols, one string each from <see cref="LegendText"/> on (g_automap_legend_tiles).</summary>
        public byte[] LegendTiles = System.Array.Empty<byte>();
        /// <summary>The string of the legend's first label.</summary>
        public int LegendText;
        /// <summary>The legend entry shown only on some levels (the trees': the original shows it only on a level without a sky, DF-E102); -1 none.</summary>
        public int LegendTree = -1;

        /// <summary>The font of the legend, the title and the notes (a RES0 entry).</summary>
        public int Font;

        /// <summary>The string of level 0's title; level n's is this + n.</summary>
        public int TitleText;
        /// <summary>The highest level the next and previous level buttons go round (AUTOMAP_LAST_LEVEL).</summary>
        public int LastLevel;

        /// <summary>The fixture types drawn as a tree (first to last), the ones of those printed as '*' (first to <see cref="StarLast"/>), the exit's (teleporter) and the trap door's (the secret door's fixture).</summary>
        public int TreeFirst, TreeLast, StarLast, Teleporter, TrapDoor;

        /// <summary>The file the map is saved to, with three '?' for the level's digits (g_automap_file_name).</summary>
        public string FileName = "";
        /// <summary>The notice shown in the title's place after the print or the save button wrote the file (not the original's: it showed nothing); empty: none.</summary>
        public string SavedNotice = "";
        /// <summary>The tint (the hand tints' table) of the note buttons while their mode runs (g_status_tint_4).</summary>
        public int PressedTint;
    }
}
