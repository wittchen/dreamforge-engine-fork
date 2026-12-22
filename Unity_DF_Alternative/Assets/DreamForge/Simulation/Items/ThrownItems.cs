// SPDX-License-Identifier: GPL-3.0-only
// Thrown items (revenloft-re src/game/ui/spellpanel.c): a thrown item is a floor item in flight. It moves 0.75 cells a
// step until its range is used up or it meets something it cannot pass, where it hits the party and the figures
// (Missiles) and the fiery oil bursts; a returning weapon turns round and comes back to the thrower's hands.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class ThrownItems
    {
        /// <summary>How far a thrown item moves in a step (16.16).</summary>
        public const int StepDistance = 0xc000;
        /// <summary>The range of arrows and bullets: unlimited.</summary>
        public const int Unlimited = 0x7fff;
        /// <summary>Half of a picture direction's 45 degrees (ANGLE_HALF_SECTOR), so the direction is the nearest.</summary>
        const int HalfSector = 0x16;

        /// <summary>
        /// Member <paramref name="thrower"/> (-1: nobody, the cursor) throws <paramref name="item"/> from the party towards
        /// view column <paramref name="screenCol"/> (<see cref="WorldNumbers.AheadColumn"/>: along the facing; in M along that column's ray). A sequence
        /// (<see cref="Launch"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "thrown_item_throw")]
        [PortedFrom("menzo-code2", "0x00034330")]
        public static IEnumerable<Request> Throw(GameState g, int item, int identified, int screenCol, int thrower)
        {
            int angle = g.Clicks.ByRecord
                ? (g.Facing * 10 + g.View.ColumnAngles[Math.Min(Math.Max(screenCol, 0), g.View.ColumnAngles.Length - 1)]) / 10     // through the column's ray
                : g.Facing - (screenCol - g.Numbers.AheadColumn) / 3;
            angle = FloorItems.Fold(angle);
            yield return Request.Call(Launch(g, item, identified, angle, thrower, g.PartyY, g.PartyX));
        }

        /// <summary>
        /// <paramref name="item"/> flies from (<paramref name="row"/>, <paramref name="col"/>) in direction
        /// <paramref name="angle"/> degrees, thrown by member <paramref name="thrower"/> (-1: nobody): a new floor item in
        /// flight (the oldest goes when the list is full) with its range (<see cref="Range"/>, unlimited for arrows and
        /// bullets) and its picture direction (turned round for <see cref="ItemTables.ReversedInFlight"/> and arrows). It
        /// steps while it is near the party (<see cref="Step"/>, not from a world step: it hits the figures there, not the
        /// party); an item that ended at once leaves the list. The throw sound plays. It flies as high as the party is above
        /// the floor. An item that cannot be put down is not thrown either (<see cref="FloorItems.Refuses"/>). A sequence: a hit can draw frames and
        /// wait.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "thrown_item_launch")]
        [PortedFrom("menzo-code2", "0x000340f8")]
        [PortedFrom("prophet-code2", "0x000382a4")]
        [NotOriginal(NotOriginalKind.Addition, "the presentation redraws the floor items (FiguresChanged)")]
        [OriginalBug("DF-E242", "Menzoberranzan ended the program with a message when an item was thrown while 300 lay on the floor", "the oldest goes, as when one is put down", "0x000340f8")]
        [OriginalBug("DF-E243", "Menzoberranzan compared the item's number, not its class, with the classes of arrows and bullets, so they flew no farther than any item",
                     "arrows and bullets fly without limit, as in Strahd's Possession", "0x000340f8")]
        [OriginalBug("DF-E7", "found in the fork's port, not in revenloft-re's list: a step that ended the item removed the last floor record, not the item's; " +
                              "when a returning weapon came back to a thrower with full hands and pack, the weapon dropped at the party was the last record, " +
                              "so it went and the weapon stayed where its flight ended",
                     "the item's own record leaves the list: the weapon lies at the party", "src/game/ui/spellpanel.c:386-388")]
        public static IEnumerable<Request> Launch(GameState g, int item, int identified, int angle, int thrower, int row, int col)
        {
            if (FloorItems.Refuses(g, item)) yield break;
            int thrown = item;
            var items = g.Here.FloorItems;
            if (items.Count >= FloorItems.Max) items.RemoveAt(0);
            item = FloorItems.PutOut(g, item);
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
                Raise = g.PartyHeight - g.Numbers.HeightOnFloor,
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
            var done = new Out<bool>();
            do
            {
                if (!PartyMotion.PointNearParty(g, e.Row, e.Col)) break;
                yield return Request.Call(Step(g, e, false, done));
                if (done.Value)
                {
                    items.Remove(e);
                    break;
                }
            } while (e.Flying);
            g.FiguresChanged++;
            SoundQueue.Queue(g, g.WorldSoundBase + t.ThrowSound, SoundQueue.FullVolume, 1, 3);
            FloorItems.DroppedAtOnce(g, thrown);
        }

        /// <summary>
        /// The party is about to leave the level: the returning weapons still in flight go back to their throwers now
        /// (<see cref="PartyInventory.MemberGive"/>). One without a thrower stays where it is (B1102).
        /// </summary>
        [PortedFrom("menzo-code2", "0x0002d5c8")]
        [NotOriginal(NotOriginalKind.Placeholder, "the spell item that comes back to its hand like a weapon comes with the spells")]
        public static void ReturnToThrowers(GameState g)
        {
            if (!g.Items.ReturnBeforeLeaving || g.Here == null) return;
            foreach (var item in g.Here.FloorItems.ToArray())
            {
                if (!item.Flying || item.Owner >= GameState.PartySize || Array.IndexOf(g.Items.ReturningWeapons, item.Type) < 0) continue;
                g.Here.FloorItems.Remove(item);
                PartyInventory.MemberGive(g, item.Type, item.Identified ? 1 : 0, item.Owner);
                g.FiguresChanged++;
            }
        }

        /// <summary>
        /// The range of <paramref name="item"/> in steps: 30 less its weight rounded down to tens, halved, at least 0; times
        /// the strength of member <paramref name="thrower"/> / 18, rounded, when there is a thrower.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "thrown_item_launch")]
        public static int Range(GameState g, int item, int thrower)
        {
            if (g.Items.ReturningRange != -1 && Array.IndexOf(g.Items.ReturningWeapons, item) >= 0) return g.Items.ReturningRange;     // prophet-code2 0x000382a4
            int weight = g.ItemTypes?[item]?.Weight ?? 0;
            int count = (0x1e - weight / 10 * 10) / 2;
            if (count < 0) count = 0;
            if (thrower != -1) count = (count * g.Party[thrower].Ability[PartyInventory.Strength] + 9) / 0x12;
            return count;
        }

        /// <summary>
        /// Thrown item <paramref name="item"/> moves one step (<see cref="StepDistance"/>) along its direction, using up one
        /// step of range; out of range it stops flying. Where a missile cannot be it hits what is there: from a world step
        /// (<paramref name="fromWorldStep"/>) the party unless it is a returning weapon (<see cref="Missiles.HitParty"/>);
        /// while it still flies the figures (<see cref="Missiles.HitMonsters"/>), and a hit breaks the thrower's
        /// Invisibility and ends its flight; a wall stops it in front of the wall; the fiery oil bursts into the game's
        /// <see cref="CombatTables.OilMissile"/> in a world step or on a hit. A returning weapon that stopped on its way
        /// out turns round with a new range and flies back; on its way back it goes to the thrower's hands
        /// (<see cref="PartyInventory.MemberGive"/>). <paramref name="done"/> gets true when the item is done and leaves the
        /// floor list. A sequence: a hit can draw frames and wait.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "thrown_item_step")]
        [PortedFrom("menzo-code2", "0x00033d98")]
        [PortedFrom("prophet-code2", "0x00037f28")]
        [OriginalBug("B1102", "a returning weapon thrown from the cursor (no thrower, stored as 7) took its range back from the strength of a member 7 " +
                              "behind the four and was given to that member at the end, writing into other data",
                     "a returning weapon without a thrower flies like any item, does not come back and stays where it lands; thrown from a hand it " +
                     "comes back to the thrower", "src/game/ui/spellpanel.c:331-343")]
        [OriginalBug("DF-E14", "found in the fork's port, not in revenloft-re's list: an item thrown from the cursor (no thrower, stored as 7) that hit a figure broke " +
                               "Invisibility to Undead of a member 7 behind the party's four, testing and writing the bytes there",
                     "a thrower that is not a member is nobody: only the party's Invisibility breaks, as for -1 (B1103); forced, since C# cannot write past the party",
                     "src/game/ui/spellpanel.c:303")]
        [OriginalBug("DF-E379", "in Menzoberranzan a returning weapon turned round at the first figure in its way without hurting it, unless that stood right before the party",
                     "session, confirmed by the owner, 22.12.2026, after the owner's word that missiles meet what they reach: on its way out it hurts the figure and then turns round, as in Strahd's Possession", "0x00033d98")]
        [NotOriginal(NotOriginalKind.Placeholder, "the thrower's portrait marked for redrawing (portrait_dirty) is the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        public static IEnumerable<Request> Step(GameState g, PlacedObject item, bool fromWorldStep, Out<bool> done)
        {
            var t = g.Items;
            bool result = false;
            if (t.ThrowsOneStepOn ? item.Count >= 0 : item.Count != 0)
            {
                Advance(g, item, out int dRow, out int dCol);
                if (!FloorItems.MissileFits(g, item.Row, item.Col))
                {
                    bool hit = false;
                    if (t.ReturnEndsAtOnce && item.Top == 0 && Array.IndexOf(t.ReturningWeapons, item.Type) >= 0) item.Flying = false;
                    if (g.Numbers.FiguresFight && fromWorldStep && Array.IndexOf(t.ReturningWeapons, item.Type) < 0) yield return Request.Call(Missiles.HitParty(g, item, false));
                    if (g.Numbers.FiguresFight && item.Flying)
                    {
                        var missed = new Out<int>();
                        yield return Request.Call(Missiles.HitMonsters(g, item, false, missed));
                        hit = missed.Value == 0;
                        if (hit)
                        {
                            CombatRules.BreakInvisibility(g, item.Owner < GameState.PartySize ? item.Owner : -1);
                            item.Flying = false;
                        }
                    }
                    StopAtWall(g, item, dRow, dCol);
                    if ((fromWorldStep || hit) && item.Type == t.FieryOil)
                    {
                        result = true;
                        item.Flying = false;
                        if (t.OilBursts != null) t.OilBursts(g, item);
                        else if (g.Combat.OilMissile >= 0) yield return Request.Call(Missiles.Launch(g, g.Combat.OilMissile, 0, -1, item.Row, item.Col));
                    }
                    if (EndsOnHit(g, item, hit)) result = true;
                }
                item.Count--;
            }
            else item.Flying = false;
            if (t.ReturningReach != -1 && Array.IndexOf(t.ReturningWeapons, item.Type) >= 0
                && (Math.Abs((item.Row >> 16) - (g.PartyY >> 16)) > t.ReturningReach || Math.Abs((item.Col >> 16) - (g.PartyX >> 16)) > t.ReturningReach)) item.Flying = false;
            if (Return(g, item)) result = true;
            if (!item.Flying) item.Raise = 0;
            done.Value = result;
        }

        // The step along the item's direction.
        static void Advance(GameState g, PlacedObject item, out int dRow, out int dCol)
        {
            PartyMotion.StepVector(g, StepDistance, item.Direction, out dCol, out dRow);
            item.Row += dRow;
            item.Col += dCol;
            item.Cell = CellOf(g, item.Row, item.Col);
        }

        // A wall in the item's cell: it goes back in front of the wall and stops flying.
        static void StopAtWall(GameState g, PlacedObject item, int dRow, int dCol)
        {
            if (!Wall(g, item.Cell)) return;
            item.Row -= dRow;
            item.Col -= dCol;
            item.Flying = false;
            item.Cell = CellOf(g, item.Row, item.Col);
        }

        // The game's items that are done when they hit something (0x00033d98), some only on their way out (spellpanel.c:319-322).
        static bool EndsOnHit(GameState g, PlacedObject item, bool hit)
        {
            if (hit && Array.IndexOf(g.Items.GoneOnHit, item.Type) >= 0) return true;
            if (Array.IndexOf(g.Items.HitEndsFlight, item.Type) < 0 || !hit || item.Top != 1) return false;
            item.Top = 0;
            return true;
        }

        // A returning weapon of a member that stopped: on its way out it turns round with a new range and flies back, on
        // its way back it goes to the thrower's hands (true: done).
        static bool Return(GameState g, PlacedObject item)
        {
            if (Array.IndexOf(g.Items.ReturningWeapons, item.Type) < 0 || item.Flying || item.Owner >= GameState.PartySize) return false;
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
                return false;
            }
            PartyInventory.MemberGive(g, item.Type, item.Identified ? 1 : 0, item.Owner);
            return true;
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
