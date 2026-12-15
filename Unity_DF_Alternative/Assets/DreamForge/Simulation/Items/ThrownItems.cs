// SPDX-License-Identifier: GPL-3.0-only
// Thrown items (revenloft-re src/game/ui/spellpanel.c): a thrown item is a floor item in flight. It moves 0.75 cells a
// step until its range is used up or it meets something it cannot pass, and a returning weapon turns round and comes
// back to the thrower's hands. What a thrown item hits (the party, the figures, the fiery oil's burst) comes with combat.
using System;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class ThrownItems
    {
        /// <summary>The view column of a throw straight ahead (THROW_DIR_AHEAD): one degree per three columns off it.</summary>
        public const int StraightAhead = 0x80;
        /// <summary>How far a thrown item moves in a step (16.16).</summary>
        public const int StepDistance = 0xc000;
        /// <summary>The range of arrows and bullets: unlimited.</summary>
        public const int Unlimited = 0x7fff;
        /// <summary>Half of a picture direction's 45 degrees (ANGLE_HALF_SECTOR), so the direction is the nearest.</summary>
        const int HalfSector = 0x16;

        /// <summary>
        /// Member <paramref name="thrower"/> (-1: nobody, the cursor) throws <paramref name="item"/> from the party towards
        /// view column <paramref name="screenCol"/> (<see cref="StraightAhead"/>: along the facing).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "thrown_item_throw")]
        public static void Throw(GameState g, int item, int identified, int screenCol, int thrower)
        {
            int angle = g.Facing - (screenCol - StraightAhead) / 3;
            if (angle < 0) angle += 360;
            if (angle >= 360) angle -= 360;
            Launch(g, item, identified, angle, thrower, g.PartyY, g.PartyX);
        }

        /// <summary>
        /// <paramref name="item"/> flies from (<paramref name="row"/>, <paramref name="col"/>) in direction
        /// <paramref name="angle"/> degrees, thrown by member <paramref name="thrower"/> (-1: nobody): a new floor item in
        /// flight (the oldest goes when the list is full) with its range (<see cref="Range"/>, unlimited for arrows and
        /// bullets) and its picture direction (turned round for <see cref="ItemTables.ReversedInFlight"/> and arrows). It
        /// steps while it is near the party; an item that ended at once leaves the list. The throw sound plays.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "thrown_item_launch")]
        [NotOriginal(NotOriginalKind.Addition, "the presentation redraws the floor items (FiguresChanged)")]
        [OriginalBugKept("DF-E7", "as the original until the Leitung decides (found in this area's port, not in revenloft-re's list): a step that ends the item removes " +
                                  "the last floor record, not the item's; when a returning weapon comes back to a thrower with full hands and pack, the weapon dropped " +
                                  "at the party is the last record, so it goes and the weapon stays where its flight ended (world_step likewise removes by index " +
                                  "after a drop into a full list)",
                         "src/game/ui/spellpanel.c:386-388, src/game/monster/monster.c:451-455")]
        public static void Launch(GameState g, int item, int identified, int angle, int thrower, int row, int col)
        {
            var items = g.Here.FloorItems;
            if (items.Count >= FloorItems.Max) items.RemoveAt(0);
            var t = g.Items;
            var e = new PlacedObject
            {
                Row = row,
                Col = col,
                Cell = CellOf(g, row, col),
                Direction = angle,
                Type = item,
                Identified = identified != 0,
                Owner = thrower,
                Top = Array.IndexOf(t.ReturningWeapons, item) >= 0 ? 1 : 0,
            };
            e.Count = Range(g, item, thrower);
            int kind = g.ItemTypes?[item]?.Kind ?? -1;
            if (kind == ItemClass.Arrow || kind == ItemClass.Bullet) e.Count = Unlimited;
            items.Add(e);
            angle += HalfSector;
            e.Flying = true;
            if (angle >= 360) angle -= 360;
            e.Face = 8 - angle / 45;
            if (Array.IndexOf(t.ReversedInFlight, item) >= 0 || kind == ItemClass.Arrow) e.Face = (e.Face + 4) & 7;
            do
            {
                if (!PartyMotion.PointNearParty(g, e.Row, e.Col)) break;
                if (Step(g, e, false))
                {
                    items.RemoveAt(items.Count - 1);
                    break;
                }
            } while (e.Flying);
            g.FiguresChanged++;
            g.Events.Post(GameEventKind.Sound, g.WorldSoundBase + 1, 0xff);
        }

        /// <summary>
        /// The range of <paramref name="item"/> in steps: 30 less its weight rounded down to tens, halved, at least 0; times
        /// the strength of member <paramref name="thrower"/> / 18, rounded, when there is a thrower.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "thrown_item_launch")]
        public static int Range(GameState g, int item, int thrower)
        {
            int weight = g.ItemTypes?[item]?.Weight ?? 0;
            int count = (0x1e - weight / 10 * 10) / 2;
            if (count < 0) count = 0;
            if (thrower != -1) count = (count * g.Party[thrower].Ability[PartyInventory.Strength] + 9) / 0x12;
            return count;
        }

        /// <summary>
        /// Thrown item <paramref name="item"/> moves one step (<see cref="StepDistance"/>) along its direction, using up one
        /// step of range; out of range it stops flying. Where a missile cannot be it hits what is there (combat): a wall
        /// stops it in front of the wall; the fiery oil bursts in a world step (<paramref name="fromWorldStep"/>). A
        /// returning weapon that stopped on its way out turns round with a new range and flies back; on its way back it
        /// goes to the thrower's hands (<see cref="PartyInventory.MemberGive"/>). True when the item is done and leaves
        /// the floor list.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "thrown_item_step")]
        [OriginalBug("B1102", "a returning weapon thrown from the cursor (no thrower, stored as 7) took its range back from the strength of a member 7 " +
                              "behind the four and was given to that member at the end, writing into other data",
                     "a returning weapon without a thrower flies like any item, does not come back and stays where it lands; thrown from a hand it " +
                     "comes back to the thrower", "src/game/ui/spellpanel.c:331-343")]
        [NotOriginal(NotOriginalKind.Placeholder, "what a thrown item hits comes with combat: missile_hit_party, missile_hit_monsters (with party_break_invisibility) " +
                                                  "and the fiery oil's burst (missile_launch 8); it hurts nobody and hits no figure, and the oil just ends")]
        [NotOriginal(NotOriginalKind.Placeholder, "the thrower's portrait marked for redrawing (portrait_dirty) is the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        public static bool Step(GameState g, PlacedObject item, bool fromWorldStep)
        {
            var t = g.Items;
            bool result = false;
            if (item.Count != 0)
            {
                PartyMotion.StepVector(g, StepDistance, item.Direction, out int dCol, out int dRow);
                item.Row += dRow;
                item.Col += dCol;
                item.Cell = CellOf(g, item.Row, item.Col);
                if (!FloorItems.MissileFits(g, item.Row, item.Col))
                {
                    bool hit = false;       // missile_hit_party (from a world step, not a returning weapon); missile_hit_monsters
                    if (Wall(g, item.Cell))
                    {
                        item.Row -= dRow;
                        item.Col -= dCol;
                        item.Flying = false;
                        item.Cell = CellOf(g, item.Row, item.Col);
                    }
                    if ((fromWorldStep || hit) && item.Type == t.FieryOil)
                    {
                        result = true;
                        item.Flying = false;   // missile_launch(8, 0, -1, row, col)
                    }
                    if (Array.IndexOf(t.HitEndsFlight, item.Type) >= 0 && hit && item.Top == 1)
                    {
                        result = true;
                        item.Top = 0;
                    }
                }
                item.Count--;
            }
            else item.Flying = false;
            if (Array.IndexOf(t.ReturningWeapons, item.Type) >= 0 && !item.Flying && item.Owner < GameState.PartySize)
            {
                if (item.Top != 0)
                {
                    int facing = (item.Direction + 180) % 360;
                    item.Direction = facing;
                    item.Top = 0;
                    facing += HalfSector;
                    if (facing >= 360) facing -= 360;
                    item.Face = 8 - facing / 45;
                    item.Count = Range(g, item.Type, item.Owner);
                    item.Flying = true;
                }
                else
                {
                    PartyInventory.MemberGive(g, item.Type, item.Identified ? 1 : 0, item.Owner);
                    result = true;
                }
            }
            return result;
        }

        static int CellOf(GameState g, int row, int col) => (row >> 16) * g.Here.Data.Width + (col >> 16);

        // The cell's wall bits (struct map_cell wall, bits 0-5).
        [NotOriginal(NotOriginalKind.Addition, "a cell off the map counts as a wall (the original read past its map)")]
        static bool Wall(GameState g, int cell)
        {
            var lv = g.Here.Data;
            return cell < 0 || cell >= lv.Width * lv.Height || (lv.WordAt(cell) & 0x3F) != 0;
        }
    }
}
