// SPDX-License-Identifier: GPL-3.0-only
// Items lying in the level (revenloft-re src/game/world/interact.c): taking one puts it on the cursor
// (floor_item_take), dropping one lays it on the floor, at a point or 1.5 cells away along a view column
// (floor_item_drop). The level state's floor items are the original's floor list; flying items are in it too.
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class FloorItems
    {
        /// <summary>The most items a level's floor list holds (FLOOR_ITEM_MAX); the oldest goes when a new one comes.</summary>
        public const int Max = 300;
        /// <summary>The view column floor_item_drop counts its direction from: one degree per three columns off it.</summary>
        public const int DropCentreColumn = 0xa0;
        /// <summary>How far a thrown drop lands, 1.5 cells (16.16).</summary>
        public const int DropDistance = 0x18000;
        /// <summary>The view column the party's own drops pass (member_give_item, the inventory's key): 10 degrees left of the facing.</summary>
        public const int PartyDropColumn = 0x80;

        /// <summary>
        /// Floor item <paramref name="index"/> of the current level goes to the cursor with its identified flag and leaves
        /// the floor list; the game raises its story event for it (<see cref="IStoryHooks.ItemTaken"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "floor_item_take")]
        [NotOriginal(NotOriginalKind.Addition, "the presentation hears of the item taken (GameEventKind.ItemTaken) and redraws the floor items (FiguresChanged)")]
        public static void Take(GameState g, int index)
        {
            var items = g.Here.FloorItems;
            var item = items[index];
            g.SetHeldItem(item.Type, item.Identified ? 1 : 0);
            items.RemoveAt(index);
            g.FiguresChanged++;
            g.Events.Post(GameEventKind.ItemTaken, item.Type);
            g.Story?.ItemTaken(item.Type);
        }

        /// <summary>
        /// Lays item <paramref name="type"/> (identified flag <paramref name="identified"/>) on the floor of the current
        /// level: at (<paramref name="originCol"/>, <paramref name="originRow"/>), 16.16, or when
        /// <paramref name="thrown"/> 1.5 cells away along view column <paramref name="screenCol"/> (the facing less one
        /// degree per three columns right of <see cref="DropCentreColumn"/>); in step mode in the middle of its cell. A
        /// spot where a missile cannot stand gives the origin. With the list full the oldest item goes.
        /// <paramref name="redraw"/> empties the cursor. The game's check of the item (the seed puzzle) is
        /// <see cref="DropChecked"/>'s.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "floor_item_drop")]
        [OriginalBug("B144", "with the list full the new item went to entry 299 but the count still rose, to 301, so the next drop wrote behind the list",
                     "the list keeps 300 items", "src/game/world/interact.c:592-607")]
        [OriginalBug("DF-E8", "found in the fork's port, not in revenloft-re's list: the new item was written into a slot that could still hold the state bits " +
                              "(flying, thrower, range) of the item that lay there before",
                     "every dropped item gets a fresh record with its state bits clear", "src/game/world/interact.c:599-606")]
        [NotOriginal(NotOriginalKind.Addition, "the presentation hears of the item dropped (GameEventKind.ItemDropped) and redraws the floor items (FiguresChanged)")]
        public static void Drop(GameState g, int screenCol, int type, int identified, int originCol, int originRow, bool thrown, bool redraw)
        {
            int col = originCol, row = originRow;
            if (thrown)
            {
                int angle = g.Facing - (screenCol - DropCentreColumn) / 3;
                if (angle < 0) angle += 360;
                if (angle >= 360) angle -= 360;
                PartyMotion.StepVector(g, DropDistance, angle, out int colStep, out int rowStep);
                row += rowStep;
                col += colStep;
            }
            if (g.StepMovement)
            {
                row = row & ~0xFFFF | PartyMotion.CellCentre;
                col = col & ~0xFFFF | PartyMotion.CellCentre;
            }
            if (!MissileFits(g, row, col))
            {
                row = originRow;
                col = originCol;
            }
            var items = g.Here.FloorItems;
            if (items.Count >= Max) items.RemoveAt(0);
            items.Add(new PlacedObject
            {
                Type = type,
                Row = row,
                Col = col,
                Cell = (row >> 16) * g.Here.Data.Width + (col >> 16),
                Identified = identified != 0,
            });
            g.FiguresChanged++;
            g.Events.Post(GameEventKind.ItemDropped, type);
            if (redraw) g.SetHeldItem(-1, 0);
        }

        /// <summary><see cref="Drop"/>, then the game's check of the item dropped (<see cref="IStoryHooks.ItemDropped"/>: the seed puzzle).</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "floor_item_drop")]
        public static IEnumerable<Request> DropChecked(GameState g, int screenCol, int type, int identified, int originCol, int originRow, bool thrown, bool redraw)
        {
            Drop(g, screenCol, type, identified, originCol, originRow, thrown, redraw);
            if (g.Story != null) yield return Request.Call(g.Story.ItemDropped(type));
        }

        /// <summary>
        /// Whether a missile can be at (<paramref name="row"/>, <paramref name="col"/>): move_can_stand_at for
        /// <see cref="PartyMotion.MoverMissile"/>, which never waits (no wall rule, teleport or fixture for a missile).
        /// </summary>
        public static bool MissileFits(GameState g, int row, int col)
        {
            var free = new Out<int>();
            foreach (var _ in PartyMotion.CanStandAt(g, row, col, PartyMotion.MoverMissile, free))
                throw new System.InvalidOperationException("move_can_stand_at waited for a missile");
            return free.Value != 0;
        }
    }
}
