// SPDX-License-Identifier: GPL-3.0-only
// The automap screen that Menzoberranzan and Stone Prophet share: the frame of stones, the panel with its legend, the
// buttons and the memory's two. Each game adds its places, its legend's rule, its class bytes and what stands on a cell.
// Rows come before columns, as in the originals.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public abstract class MemoryAutomapScreen : OwnAutomap
    {
        /// <summary>The buttons of the layout's table; 0 to 3 are the arrows, 12 is Menzoberranzan's own.</summary>
        public const int ButtonPreviousLevel = 4, ButtonNextLevel = 5, ButtonAddNote = 6, ButtonToggleNotes = 7, ButtonDeleteNote = 8, ButtonPrint = 9, ButtonSaveFile = 10,
                         ButtonExit = 11, ButtonKeepMemory = 13, ButtonShowMemory = 14;

        // The pictures past the layout's base.
        const int Panel = 0, TopBottom = 0x0A, RightSide = 0x0B, LeftSide = 0x0C, Divider = 0x0D;

        // ==== What each game brings ====

        /// <summary>The class bytes of a level by the game's own rule; with <paramref name="memory"/> the cells it marks with 1 as remembered.</summary>
        protected abstract byte[] Classes(GameState g, LevelState level, byte[] memory);

        /// <summary>Whether the legend has its entry <paramref name="entry"/> now; the entries below move up.</summary>
        protected abstract bool LegendHas(GameState g, int entry);

        /// <summary>Where the buttons' pictures lie, by <see cref="Picture"/>.</summary>
        protected abstract (int Row, int Col)[] Places { get; }

        /// <summary>The rows of the screen shown anew when a button changes.</summary>
        protected abstract int ButtonRows { get; }

        // ==== What the screen shows ====

        [PortedFrom("menzo-code2", "0x00013dfc")]
        [PortedFrom("prophet-code2", "0x00014378")]
        public override void Opening(GameState g)
        {
            g.Automap.ShowMemory = false;
            MenzoAutomap.Remember(g, g.Here);
        }

        [PortedFrom("menzo-code2", "0x00011870")]
        [PortedFrom("prophet-code2", "0x00011b30")]
        [OriginalBug("DF-E481", "the memory's button, pressed on another level, showed the cells of the party's own level under the other one's title, mixed with the other's memory; after turning to another level the memory was missing or a wrong one",
                     "each level shows its own cells and its own memory, for as long as the button is down (the owner's choice, 23.12.2026)", "M 0x000134d3, 0x00012c7c; P 0x00013570, 0x00012fdc")]
        public override byte[] Cells(GameState g, LevelState level)
        {
            var cells = Classes(g, level, g.Automap.ShowMemory ? MenzoAutomap.Memory(g, level) : null);
            for (int i = 0; i < cells.Length; i++) if (cells[i] == MenzoAutomap.None) cells[i] = AutomapCells.None;
            return cells;
        }

        public override bool HidesWindow(GameState g) => false;

        public override void Pass(GameState g) { }

        /// <summary>The object stands on map cell (<paramref name="x"/>, <paramref name="y"/>).</summary>
        protected static bool On(PlacedObject o, int x, int y) => o.Col >> 16 == x && o.Row >> 16 == y;

        // A piece of stone, one of three pictures.
        static void Stone(GameState g, int first, int row, int col) =>
            AutomapScreen.Res(g, g.Automap.Layout.Stones, first + (int)((uint)g.Random.Next() * 3 >> 15), row, col);

        [PortedFrom("menzo-code2", "0x000119c4")]
        [PortedFrom("prophet-code2", "0x00011cbc")]
        public override void DrawFrame(GameState g)
        {
            var a = g.Automap;
            var l = a.Layout;
            for (int col = 0; col < 3 * 0x60; col += 0x60)
                for (int row = 0; row <= 200; row += 200) AutomapScreen.Res(g, l.Backdrop, 0, row, col);
            a.BorderSeed = unchecked((int)g.Clock.Ticks);
            AutomapScreen.SeedFromTicks(g, a.BorderSeed);
            for (int col = 8; col < 0x138; col += 8)
            {
                Stone(g, 10, 0, col);
                Stone(g, 13, 0x180, col);
            }
            for (int row = 0x10; row < 0x180; row += 0x10)
            {
                Stone(g, 7, row, 0);
                Stone(g, 4, row, 0xEC);
                Stone(g, 4, row, 0x138);
            }
            AutomapScreen.Res(g, l.Stones, 0, 0, 0);
            AutomapScreen.Res(g, l.Stones, 1, 0x180, 0);
            AutomapScreen.Res(g, l.Stones, 2, 0, 0x138);
            AutomapScreen.Res(g, l.Stones, 3, 0x180, 0x138);
            DrawPanel(g);
            DrawDivider(g);
            DrawSwitches(g);
            AutomapScreen.Res(g, l.Key, 0, 0, 0xF0);
        }

        /// <summary>Draws the panel on the right with the legend, and the pieces over the window.</summary>
        protected virtual void DrawPanel(GameState g)
        {
            var l = g.Automap.Layout;
            AutomapScreen.Res(g, Panel, 0, 0x14, 0xF4);
            var font = g.Art?.Font(l.Font);
            for (int k = 0, row = 0x1A; k < l.LegendTiles.Length; k++)
            {
                if (!LegendHas(g, k)) continue;
                AutomapScreen.Res(g, l.CellPictures, l.LegendTiles[k], row, 0xF6);
                if (font != null) g.Screen.Pages.Draw.Text(font, g.Art.Text(l.LegendText + k), 0xFF, row);
                row += 10;
            }
            DrawOverlay(g);
        }

        /// <summary>Draws the buttons that show whether something is on.</summary>
        protected virtual void DrawSwitches(GameState g)
        {
            Draw(g, Picture.Notes, g.Automap.ShowNotes);
            Draw(g, Picture.ShowMemory, g.Automap.ShowMemory);
        }

        static void DrawDivider(GameState g)
        {
            AutomapScreen.Res(g, Divider, 0, 0, 0xE4);
            AutomapScreen.Res(g, Divider, 1, 0x17B, 0xE4);
        }

        /// <summary>The stones of the border's left part and of the divider, from the seed they were first drawn with.</summary>
        [PortedFrom("menzo-code2", "0x00012064")]
        [PortedFrom("prophet-code2", "0x0001232c")]
        [OriginalBugKept("DF-E104", "kept as in S: fewer pieces are drawn before the left edge than the first time, so many stones there and on the divider change their picture with a note mode", "M 0x00012064; P 0x0001232c")]
        public override void DrawBorder(GameState g)
        {
            AutomapScreen.SeedFromTicks(g, g.Automap.BorderSeed);
            for (int col = 8; col < 0xB8; col += 8)
            {
                Stone(g, 10, 0, col);
                Stone(g, 13, 0x180, col);
            }
            for (int row = 0x10; row < 0x180; row += 0x10)
            {
                Stone(g, 7, row, 0);
                Stone(g, 4, row, 0xEC);
            }
            AutomapScreen.Res(g, g.Automap.Layout.Stones, 0, 0, 0);
            AutomapScreen.Res(g, g.Automap.Layout.Stones, 1, 0x180, 0);
            DrawDivider(g);
        }

        [PortedFrom("menzo-code2", "0x00011130")]
        [PortedFrom("prophet-code2", "0x00011398")]
        public override void DrawOverlay(GameState g)
        {
            AutomapScreen.Res(g, TopBottom, 0, 0x175, 0x65);
            AutomapScreen.Res(g, TopBottom, 1, 0, 0x65);
            AutomapScreen.Res(g, RightSide, 0, 0xA3, 0xE4);
            AutomapScreen.Res(g, LeftSide, 0, 0xA3, 0);
            AutomapScreen.Res(g, g.Automap.Layout.Stones, 0, 0, 0);
            AutomapScreen.Res(g, g.Automap.Layout.Stones, 1, 0x180, 0);
            DrawDivider(g);
        }

        // ==== The buttons ====

        /// <summary>A button's picture, in the order of the originals' table; Menzoberranzan's way to the areas and back share a place.</summary>
        protected enum Picture { AddNote, Notes, DeleteNote, Print, SaveFile, Exit, Areas, Back, PreviousLevel = 9, NextLevel, KeepMemory, ShowMemory }

        /// <summary>The columns of a button's part of the screen.</summary>
        const int ButtonCols = 40;

        [PortedFrom("menzo-code2", "0x00010750, 0x000107f0")]
        [PortedFrom("prophet-code2", "0x000107e0, 0x00010880")]
        protected void Draw(GameState g, Picture button, bool pressed)
        {
            int b = (int)button;
            var (row, col) = Places[b];
            var (down, up, first) = b < 5 ? (1, 6, 0) : b < 9 ? (2, 7, 5) : b < 11 ? (4, 8, 9) : (5, 9, 11);
            AutomapScreen.Res(g, pressed ? down : up, b - first, row, col);
        }

        void Show(GameState g, Picture button, bool pressed)
        {
            Draw(g, button, pressed);
            var (row, col) = Places[(int)button];
            AutomapScreen.CopyToShown(g, row, col, ButtonRows, ButtonCols);
        }

        /// <summary>A button that works at once stands pressed for a tick.</summary>
        protected IEnumerable<Request> Press(GameState g, Picture button)
        {
            Show(g, button, true);
            yield return Request.Frame(1);
            Show(g, button, false);
        }

        /// <summary>The button a click means, or -1: the right one leaves everywhere but on an arrow.</summary>
        protected static int ButtonAt(GameState g, int row, int col, int buttons)
        {
            int button = Array.FindIndex(g.Automap.Layout.ButtonBoxes, b => row >= b.Row0 && row <= b.Row1 && col >= b.Col0 && col <= b.Col1);
            return (buttons & Mouse.ButtonRight) != 0 && (button < 0 || button >= ButtonPreviousLevel) ? ButtonExit : button;
        }

        /// <summary>
        /// A click. The right button scrolls by ten steps on an arrow and leaves everywhere else. The notes' two modes, the
        /// print and the file work on the party's level only, the modes only while the notes show.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00012f8c")]
        [PortedFrom("prophet-code2", "0x00013570")]
        [NotOriginal(NotOriginalKind.Addition, "print writes the same text file as the file's button, and both show the notice that it is written (the owner's decisions for S, 19. and 20.12.2026); " +
                                               "a button that works at once stands pressed for a tick, in the original as long as its work took")]
        public override IEnumerable<Request> Click(GameState g, int row, int col, int buttons)
        {
            var a = g.Automap;
            int button = ButtonAt(g, row, col, buttons);
            if (button >= 0 && button < ButtonPreviousLevel)
            {
                a.ScrollCommand = 1 << ((buttons & Mouse.ButtonRight) != 0 ? button + 4 : button);
                yield break;
            }
            switch (button)
            {
                case ButtonPreviousLevel:
                case ButtonNextLevel:
                    yield return Request.Call(Press(g, button == ButtonNextLevel ? Picture.NextLevel : Picture.PreviousLevel));
                    AutomapScreen.ShowLevel(g, a.Level, button == ButtonNextLevel ? 1 : -1);
                    AutomapScreen.ShowWindow(g);
                    break;
                case ButtonAddNote:
                case ButtonDeleteNote:
                    if (!a.ShowNotes || !a.Live) break;
                    var mode = button == ButtonAddNote ? Picture.AddNote : Picture.DeleteNote;
                    Show(g, mode, true);
                    yield return Request.Call(button == ButtonAddNote ? AutomapScreen.NoteMode(g) : AutomapScreen.DeleteNoteMode(g));
                    Show(g, mode, false);
                    break;
                case ButtonToggleNotes:
                    a.ShowNotes = !a.ShowNotes;
                    Show(g, Picture.Notes, a.ShowNotes);
                    AutomapScreen.ShowWindow(g);
                    break;
                case ButtonPrint:
                case ButtonSaveFile:
                    if (!a.Live) break;
                    yield return Request.Call(Press(g, button == ButtonPrint ? Picture.Print : Picture.SaveFile));
                    if (AutomapPrint.SaveFile(g, g.Level)) AutomapScreen.ShowSaved(g);
                    break;
                case ButtonExit:
                    Show(g, Picture.Exit, true);
                    yield return Request.Call(AutomapScreen.Leave(g));
                    break;
                case ButtonKeepMemory:
                    yield return Request.Call(Press(g, Picture.KeepMemory));
                    if (a.Live) MenzoAutomap.Remember(g, g.Here);
                    break;
                case ButtonShowMemory:
                    a.ShowMemory = !a.ShowMemory;
                    Show(g, Picture.ShowMemory, a.ShowMemory);
                    AutomapCells.Load(g, a.Level);
                    AutomapScreen.ShowWindow(g);
                    break;
            }
        }
    }
}
