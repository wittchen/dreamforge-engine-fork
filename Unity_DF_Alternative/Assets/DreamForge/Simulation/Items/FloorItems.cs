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
        /// Item type <paramref name="type"/> as it lies on the floor or flies: a switched-on item goes out
        /// (<see cref="ClickTables.SwitchedOn"/>), any other stays what it is. What it did for the party ends with that, since
        /// the party's switched items are asked for among what it carries (<see cref="SwitchedItems"/>).
        /// </summary>
        [PortedFrom("menzo-code2", "0x000364c0, 0x000365e4")]
        public static int PutOut(GameState g, int type) => System.Array.IndexOf(g.Clicks.SwitchedOn, type) >= 0 ? type - 1 : type;

        // An angle in 0 to 359.
        internal static int Fold(int angle) => angle < 0 ? angle + 360 : angle >= 360 ? angle - 360 : angle;

        /// <summary>
        /// Lays item <paramref name="type"/> (identified flag <paramref name="identified"/>) on the floor of the current
        /// level: at (<paramref name="originCol"/>, <paramref name="originRow"/>), 16.16, or when
        /// <paramref name="thrown"/> 1.5 cells away along view column <paramref name="screenCol"/> (the facing less one
        /// degree per three columns right of <see cref="DropCentreColumn"/>; in M 7/8 of a cell, through the click's column); in step mode in the middle of its cell. A
        /// spot where a missile cannot stand gives the origin. With the list full the oldest item goes.
        /// <paramref name="redraw"/> empties the cursor. The game's check of the item (the seed puzzle) is
        /// <see cref="DropChecked"/>'s. Whether the player may put the item down at all is asked before
        /// (<see cref="Refuses"/>); an item without a free slot lies down whatever it is.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "floor_item_drop")]
        [PortedFrom("menzo-code2", "0x000365e4")]
        [OriginalBug("B144", "with the list full the new item went to entry 299 but the count still rose, to 301, so the next drop wrote behind the list",
                     "the list keeps 300 items", "src/game/world/interact.c:592-607")]
        [OriginalBug("DF-E8", "found in the fork's port, not in revenloft-re's list: the new item was written into a slot that could still hold the state bits " +
                              "(flying, thrower, range) of the item that lay there before",
                     "every dropped item gets a fresh record with its state bits clear", "src/game/world/interact.c:599-606")]
        [NotOriginal(NotOriginalKind.Addition, "the presentation hears of the item dropped (GameEventKind.ItemDropped) and redraws the floor items (FiguresChanged)")]
        [OriginalBug("DF-E297", "an item that cannot be put down was lost when it had to go to the floor because no slot was free (a companion replaced, an item given, a figure that dies with it)",
                     "owner, 22 December 2026: fixed - it lies on the floor", "0x000365e4")]
        public static void Drop(GameState g, int screenCol, int type, int identified, int originCol, int originRow, bool thrown, bool redraw)
        {
            int col = originCol, row = originRow;
            type = PutOut(g, type);
            if (thrown && g.Clicks.ByRecord)
            {
                int width = g.View.Columns, angle = Fold(g.Facing - (width / 2 + (screenCol - DropCentreColumn) * g.Numbers.DropFan) / width);
                for (int step = 0; step < 2; step++)
                {
                    PartyMotion.StepVector(g, g.Numbers.DropStep, angle, out int colStep, out int rowStep);
                    row += rowStep;
                    col += colStep;
                }
            }
            else if (thrown)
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

        /// <summary>Whether the player cannot put down or throw <paramref name="type"/> (<see cref="ClickTables.Undroppable"/>); its story event is pending then.</summary>
        [PortedFrom("menzo-code2", "0x0003978c")]
        internal static bool Refuses(GameState g, int type)
        {
            if (System.Array.IndexOf(g.Clicks.Undroppable, type) < 0) return false;
            g.PendingStoryEvent = g.Clicks.UndroppableEvent;
            return true;
        }

        /// <summary>
        /// What the game does at once for an item put down or thrown (<see cref="IStoryHooks.ItemDropped"/> up to its first
        /// frame or nested sequence), for the ways to the floor that are no sequences: M clears flags. When there is more to do
        /// (S's puzzle), the main loop does it (<see cref="CheckDropped"/>).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "session, 22 December 2026: the original's floor routine clears the flags itself on every way")]
        internal static void DroppedAtOnce(GameState g, int type)
        {
            if (g.Story == null) return;
            using (var part = g.Story.ItemDropped(type).GetEnumerator())
                if (part.MoveNext()) g.DropToCheck = type;
        }

        /// <summary>The game's check of an item that fell to the floor outside a sequence (<see cref="DroppedAtOnce"/>), at the main loop's next pass.</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "floor_item_drop")]
        [NotOriginal(NotOriginalKind.Addition, "the original's floor routine runs the check itself, at once; here it waits for the main loop, since it may show a film")]
        public static IEnumerable<Request> CheckDropped(GameState g)
        {
            int type = g.DropToCheck;
            g.DropToCheck = -1;
            if (type != -1 && g.Story != null) yield return Request.Call(g.Story.ItemDropped(type));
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
