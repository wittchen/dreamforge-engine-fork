// SPDX-License-Identifier: GPL-3.0-only
// Items lying in the level (the level state's floor items) until the original's item rules are ported: taking one puts
// it into the shared inventory, dropping one lays it on the floor near the party. The rules are the walker's (NOT FROM
// DATA), moved here so the presentation only reads the floor items.
using System;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class FloorItems
    {
        /// <summary>How far E reaches for an item, in 16.16 cells.</summary>
        public const int Reach = 0x10000;
        /// <summary>Closer than this an item counts as at the party's feet, whatever the facing (0.35 cells).</summary>
        public const int AtFeet = 0x5999;
        /// <summary>Where a dropped item lands: half a cell in front of the party.</summary>
        public const int DropAhead = 0x8000;

        /// <summary>
        /// Takes floor item <paramref name="index"/> of the current level into the shared inventory and tells the
        /// presentation (<see cref="GameEventKind.ItemTaken"/>). False when there is no such item.
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "floor_item_take: the original puts the item on the cursor and has its own rules per item; " +
                                                  "until items port, any item goes into the shared inventory")]
        public static bool Take(GameState g, int index)
        {
            var items = g.Here?.FloorItems;
            if (items == null || index < 0 || index >= items.Count) return false;
            int type = items[index].Type;
            items.RemoveAt(index);
            g.SharedItems.Add(type);
            g.FiguresChanged++;
            g.Events.Post(GameEventKind.ItemTaken, type);
            return true;
        }

        /// <summary>
        /// E: takes the nearest floor item within <see cref="Reach"/> that lies in front of the party (within 60 degrees
        /// of the facing) or at its feet. False when there is none.
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the original takes items with the cursor only; E picks up the nearest item in front of the party")]
        public static bool PickUp(GameState g)
        {
            var items = g.Here?.FloorItems;
            if (items == null) return false;
            Ahead(g.Facing, out double dx, out double dy);
            int best = -1;
            double bestDist = double.MaxValue;
            for (int i = 0; i < items.Count; i++)
            {
                double cx = (items[i].Col - g.PartyX) / 65536.0, cy = (items[i].Row - g.PartyY) / 65536.0;
                double dist = Math.Sqrt(cx * cx + cy * cy);
                if (dist > Reach / 65536.0) continue;
                if (dist > AtFeet / 65536.0 && (cx * dx + cy * dy) / dist < 0.5) continue;
                if (dist < bestDist) { bestDist = dist; best = i; }
            }
            return best >= 0 && Take(g, best);
        }

        /// <summary>
        /// Lays <paramref name="type"/> on the floor of the current level at (<paramref name="col"/>, <paramref name="row"/>)
        /// in 16.16 cells and tells the presentation (<see cref="GameEventKind.ItemDropped"/>).
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "floor_item_drop: the original's drop and throw come with items and combat")]
        public static void Drop(GameState g, int type, int col, int row)
        {
            var lv = g.Here.Data;
            int x = col >> 16, y = row >> 16;
            g.Here.FloorItems.Add(new PlacedObject { Row = row, Col = col, Type = (ushort)type, Cell = (ushort)(y * lv.Width + x) });
            g.FiguresChanged++;
            g.Events.Post(GameEventKind.ItemDropped, type);
        }

        /// <summary>
        /// G: drops entry <paramref name="index"/> of the shared inventory half a cell in front of the party, or at its feet
        /// when that spot is not an open cell. False when there is no such entry or no level.
        /// </summary>
        [NotOriginal(NotOriginalKind.Placeholder, "the original drops the item on the cursor into the view; G drops from the shared inventory")]
        public static bool DropShared(GameState g, int index)
        {
            if (g.Here == null || index < 0 || index >= g.SharedItems.Items.Count) return false;
            int type = g.SharedItems.Items[index];
            g.SharedItems.RemoveAt(index);
            Ahead(g.Facing, out double dx, out double dy);
            int col = g.PartyX + (int)Math.Round(dx * DropAhead), row = g.PartyY + (int)Math.Round(dy * DropAhead);
            if (!OpenCell(g, col >> 16, row >> 16)) { col = g.PartyX; row = g.PartyY; }
            Drop(g, type, col, row);
            return true;
        }

        /// <summary>The held item goes to the floor at the party's feet and leaves the cursor.</summary>
        [NotOriginal(NotOriginalKind.Placeholder, "floor_item_drop and thrown_item_throw (with B1102): until items and combat port, the held item lands at the party's feet")]
        public static void DropHeld(GameState g)
        {
            if (g.HeldItem == -1 || g.Here == null) return;
            int type = g.HeldItem;
            g.HeldItem = -1;      // cursor_set_held_item(-1, 0)
            g.HeldFlag = 0;
            Drop(g, type, g.PartyX, g.PartyY);
        }

        // The step of the facing in cells: angle 0 towards row + 1, 90 towards column - 1 (the game counts anticlockwise).
        static void Ahead(int facing, out double col, out double row)
        {
            double a = facing * Math.PI / 180.0;
            col = -Math.Sin(a);
            row = Math.Cos(a);
        }

        static bool OpenCell(GameState g, int x, int y)
        {
            var lv = g.Here.Data;
            return x >= 0 && y >= 0 && x < lv.Width && y < lv.Height && lv.At(x, y).IsOpen;
        }
    }
}
