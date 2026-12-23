// SPDX-License-Identifier: GPL-3.0-only
// What a game's automap draws and does in a way of its own (docs/architecture.md, "The automap of another game"). The
// loop of the screen, the window with its cells and notes, the note modes and the text file stay the shared ones.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>A game's own part of the automap (<see cref="AutomapLayout.Own"/>). It keeps no state: one object serves every <see cref="GameState"/>.</summary>
    public abstract class OwnAutomap
    {
        /// <summary>The screen opens: before the party's level is loaded and drawn.</summary>
        public abstract void Opening(GameState g);

        /// <summary>The class bytes of <paramref name="level"/> as the screen shows them (<see cref="AutomapCells"/>), row by row.</summary>
        public abstract byte[] Cells(GameState g, LevelState level);

        /// <summary>Draws everything but the window on the draw page.</summary>
        public abstract void DrawFrame(GameState g);

        /// <summary>Draws the part of the border again that a note mode draws anew.</summary>
        public abstract void DrawBorder(GameState g);

        /// <summary>Draws the pieces over the window's edges.</summary>
        public abstract void DrawOverlay(GameState g);

        /// <summary>Draws what stands on map cell (<paramref name="x"/>, <paramref name="y"/>), whose top left is at (<paramref name="col"/>, <paramref name="row"/>).</summary>
        public abstract void DrawCellObjects(GameState g, int x, int y, int row, int col);

        /// <summary>Something else than a fixture stands on the cell that the text file marks like one.</summary>
        public virtual bool HasMark(GameState g, int x, int y) => false;

        /// <summary>Something else stands in the window's place, so the window is not drawn.</summary>
        public abstract bool HidesWindow(GameState g);

        /// <summary>Runs in each pass of the screen's loop, before the clicks.</summary>
        public abstract void Pass(GameState g);

        /// <summary>A click at screen row <paramref name="row"/>, column <paramref name="col"/> with button bits <paramref name="buttons"/> (2 the right button).</summary>
        public abstract IEnumerable<Request> Click(GameState g, int row, int col, int buttons);
    }
}
