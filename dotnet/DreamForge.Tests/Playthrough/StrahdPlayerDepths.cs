// SPDX-License-Identifier: GPL-3.0-only
// The player of the playthrough tests, further means: an item used from the hand where the party holds it, the
// inventory screen (a portrait's click, the pack's slots), an item laid on a given cell, a place from which given cells
// are in sight, a fixture's click, a push against a wall.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public sealed partial class StrahdPlayer
    {
        /// <summary>The portraits' middle columns and row; a click opens the inventory.</summary>
        static readonly int[] PortraitCols = { 28, 81, 239, 292 };
        const int PortraitRow = 350;
        /// <summary>The inventory's pack grid: a member's column width, the first slot's middle, the steps, the slots in a row.</summary>
        const int MemberWidth = 0x50, PackCol = 5 + 8, PackRow = 0x129 + 16, PackColStep = 0x12, PackRowStep = 0x22, PackSlotsInRow = 4;
        /// <summary>A row of the view below which a click lays the cursor's item down.</summary>
        const int LayRow = 220;

        /// <summary>
        /// As <see cref="Settle"/>, for what a used item opens: a conversation's answers are chosen by
        /// <paramref name="choose"/> (none given: the right button leaves them), the automap and a page that stays under
        /// the left button are left by the right one.
        /// </summary>
        public void SettleAll(Func<int, int> choose = null)
        {
            for (int k = 0; k < 600 && !Ended && Busy; k++)
            {
                if (G.UiScreen == Conversation.ScreenConversation) Converse(choose ?? (n => -1));
                else if (G.UiScreen == WorldClicks.ScreenAutomap) Click(NeutralCol, NeutralRow, buttons: 2);
                else if (G.Screen.PageOpen || last.Kind == RequestKind.WaitInput) Click(ViewCol, ViewRow, buttons: k % 3 == 2 ? 2 : 1);
                Frames(1);
            }
            Settle();
        }

        /// <summary>The answers in turn, then the right button: for a conversation that asks until it is left.</summary>
        public static Func<int, int> InTurn(params int[] answers)
        {
            int k = 0;
            return n => k < answers.Length ? answers[k++] : -1;
        }

        // ---- levels and places

        /// <summary>A free cell of each level the sections enter, where nothing starts.</summary>
        static readonly Dictionary<int, (int col, int row)> Entries = new Dictionary<int, (int, int)>
        {
            [0] = (19, 5), [1] = (12, 1), [2] = (1, 10), [3] = (25, 34), [4] = (25, 33), [5] = (21, 47), [8] = (9, 48), [0xb] = (2, 116), [0xf] = (9, 50),
            [0x10] = (38, 25), [0x11] = (4, 20), [0x12] = (5, 60), [0x17] = (9, 58), [0x18] = (26, 2), [0x1e] = (22, 11),
        };

        /// <summary>The party rested (<see cref="Recover"/>) in level <paramref name="level"/>, entered from another one (from itself by way of level 0x17).</summary>
        public void Visit(int level)
        {
            Recover();
            if (G.Level == level) Go(level == 0x17 ? 0 : 0x17, 9, 58, 0);
            var (col, row) = Entries.TryGetValue(level, out var e) ? e : (3, 3);
            Go(level, col, row, 0);
        }

        /// <summary>
        /// The party put on the nearest free cell, facing one of the four sides, from which every cell of
        /// <paramref name="cells"/> is in sight (the ray caster's mark).
        /// </summary>
        public void StandInSightOf(params (int col, int row)[] cells)
        {
            int c0 = cells[0].col, r0 = cells[0].row;
            const int Reach = 8;
            var places = from c in Enumerable.Range(c0 - Reach, 2 * Reach + 1)
                         from r in Enumerable.Range(r0 - Reach, 2 * Reach + 1)
                         where OnTheMap(c, r) && (c, r) != (c0, r0)
                         orderby Math.Abs(c - c0) + Math.Abs(r - r0)
                         select (c, r);
            foreach (var (c, r) in places)
            {
                if (!IsFree(c, r)) continue;
                foreach (int facing in new[] { 0, 90, 180, 270 })
                {
                    PutAt(c << 16 | PartyMotion.CellCentre, r << 16 | PartyMotion.CellCentre, facing);
                    if (!cells.All(x => G.Here.InSight(x.col, x.row))) continue;
                    Go(G.Level, c, r, facing);
                    return;
                }
            }
            Assert.Fail($"{Section}: no place shows {string.Join(" and ", cells)} of level {G.Level:x}");
        }

        /// <summary>
        /// Whether the party can stand at the point (16.16) and nothing (door, marker, teleporter) is on its cell. The game's
        /// probe asks (<see cref="PartyMotion.MoverProbe"/>); <see cref="CanStandAt"/> asks as the party, which a teleporter,
        /// a mirror or a moving fixture next to the point takes away at once.
        /// </summary>
        bool IsFreeAt(int x, int y)
        {
            if (G.Here.Objects.Find(x >> 16, y >> 16) != null) return false;
            var free = new Out<int>();
            RunToEnd(PartyMotion.CanStandAt(G, y, x, PartyMotion.MoverProbe, free));
            return free.Value == 1;
        }

        bool IsFree(int col, int row) => IsFreeAt(col << 16 | PartyMotion.CellCentre, row << 16 | PartyMotion.CellCentre);

        /// <summary>The party put at the point (16.16) of the current level for a look: two frames, no page closed.</summary>
        void PutAt(int x, int y, int facing)
        {
            G.PartyX = x;
            G.PartyY = y;
            G.Motion.LastCol = x >> 16;
            G.Motion.LastRow = y >> 16;
            G.SetFacing(facing);
            Frames(2);
        }

        /// <summary>
        /// The party in cell (<paramref name="col"/>, <paramref name="row"/>) walks forward, facing <paramref name="facing"/>,
        /// by the move panel's arrow held until <paramref name="done"/> holds.
        /// </summary>
        public void WalkUntil(int col, int row, int facing, Func<bool> done, string what)
        {
            Go(G.Level, col, row, facing);
            Advance(0, new[] { InputEvent.Pointer(1, 160, 340) });
            for (int i = 0; i < 300 && !Ended && !done(); i++) Frames(1);
            Advance(0, new[] { InputEvent.Pointer(0, 160, 340) });
            Assert.That(done(), Is.True, $"{Section}: {what} (party ({G.PartyX >> 16},{G.PartyY >> 16}) facing {G.Facing}, level {G.Level:x})");
        }

        /// <summary>A free cell of row <paramref name="row"/> with nothing on it (for a wall beside it).</summary>
        public int FreeColumn(int row)
        {
            for (int c = 1; c < G.Here.Data.Width - 1; c++)
                if (IsFree(c, row)) return c;
            Assert.Fail($"{Section}: no free cell in row {row} of level {G.Level:x}");
            return -1;
        }

        /// <summary>
        /// The place to give up when a companion joins: -1 while the party has a free one, else the last companion but
        /// Irmgarde (whom the wall of level 5 needs).
        /// </summary>
        public int PlaceToGiveUp()
        {
            int drop = -1;
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = G.Party[m];
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) return -1;
                if ((c.Status & Companions.Guest) != 0 && c.Name != "IRMGARDE") drop = m;
            }
            return drop;
        }

        /// <summary>The fixture of type <paramref name="type"/> at (<paramref name="col"/>, <paramref name="row"/>) clicked from the cell next to it, the pages it opens closed.</summary>
        public void ClickFixture(int type, int col, int row)
        {
            int i = G.Here.Fixtures.FindIndex(f => f.Type == type && f.Col >> 16 == col && f.Row >> 16 == row);
            Assert.That(i, Is.Not.EqualTo(-1), $"{Section}: fixture {type:x} stands at ({col}, {row}) of level {G.Level:x}");
            Approach(col, row, () => G.DrawList.ScaleOf(SpriteKind.Fixture, i) >= DrawList.ClickMinScale, $"fixture {type:x}");
            Click(ViewCol, ViewRow, WorldClicks.SightFixture, i);
            FramesUntil(() => G.Screen.PageOpen, 20, $"the click on fixture {type:x} opens a page");
            Settle();
        }

        // ---- the party's items

        /// <summary>Where the party holds item <paramref name="item"/>: member and slot (pack or hand).</summary>
        (int member, int slot) Find(int item)
        {
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = G.Party[m];
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                for (int k = 0; k < PartyInventory.PackSlots; k++) if (c.Items[k] == item) return (m, k);
                for (int h = 0; h < 2; h++) if (c.Items[PartyInventory.SlotHand0 + h] == item) return (m, PartyInventory.SlotHand0 + h);
            }
            Assert.Fail($"{Section}: the party holds item {item:x} in a pack or a hand");
            return default;
        }

        public int Count(int item) => PartyInventory.CountItem(G, item);

        void Exchange(int memberA, int slotA, int memberB, int slotB)
        {
            int a = G.Party[memberA].Items[slotA], ida = PartyInventory.SlotIdentified(G, memberA, slotA);
            int b = G.Party[memberB].Items[slotB], idb = PartyInventory.SlotIdentified(G, memberB, slotB);
            PartyInventory.SlotStore(G, memberA, slotA, b, idb);
            PartyInventory.SlotStore(G, memberB, slotB, a, ida);
        }

        /// <summary>
        /// Item <paramref name="item"/> kept for a later section: when a companion carries it, who drops the pack on leaving,
        /// it changes places in an own member's pack (on the state) with nothing or an item the story does not ask for, or else with anything
        /// the last sections do not ask for.
        /// </summary>
        public void Keep(int item)
        {
            var (holder, slot) = Find(item);
            if ((G.Party[holder].Status & Companions.Guest) == 0) return;
            foreach (var gives in new Func<int, bool>[] { x => x == -1 || !IsStoryItem(x), x => x != Sections.EndingItem && x != Sections.Rays && !Sections.EndingRelics.Contains(x) })
                for (int m = 0; m < GameState.PartySize; m++)
                {
                    var c = G.Party[m];
                    if (c == null || (c.Status & (Companions.Guest | Companions.Gone)) != 0) continue;
                    for (int k = 0; k < PartyInventory.PackSlots; k++)
                    {
                        if (!gives(c.Items[k])) continue;
                        Exchange(holder, slot, m, k);
                        return;
                    }
                }
            Assert.Fail($"{Section}: no place for item {item:x} with the party's own members");
        }

        /// <summary>
        /// Item <paramref name="item"/> of the party used from the first able member's first hand, with
        /// <paramref name="other"/> in the second when given: the items change places with what the hands held (on the
        /// state), the hand is clicked, the pages it opens are closed, a conversation's answers chosen by <paramref name="choose"/>, and the
        /// hands get back what they held.
        /// </summary>
        public void UseItem(int item, int other = -1, Func<int, int> choose = null)
        {
            int user = Able();
            int hand = PartyInventory.SlotHand0;
            var from = Find(item);
            if (from != (user, hand)) Exchange(from.member, from.slot, user, hand);
            (int member, int slot) otherFrom = default;
            if (other != -1)
            {
                otherFrom = Find(other);
                Exchange(otherFrom.member, otherFrom.slot, user, hand + 1);
            }
            FramesUntil(() => G.Party[user].HandCooldown[0] == 0, 400, $"hand 0 of member {user} is ready");
            Assert.That(G.Party[user].Items[hand], Is.EqualTo(item), $"{Section}: item {item:x} is in the hand");
            ClickHand(user, 0);
            SettleAll(choose);
            if (other != -1) Exchange(otherFrom.member, otherFrom.slot, user, hand + 1);
            if (from != (user, hand)) Exchange(from.member, from.slot, user, hand);
        }

        /// <summary>
        /// As <see cref="Take"/>, for an item among furniture, which shows near enough only from between the cells' middles:
        /// the places round it are tried in steps of 3/16 cell, the nearest first, in eight facings.
        /// </summary>
        public void TakeFromNook(int type)
        {
            int i = G.Here.FloorItems.FindIndex(f => f.Type == type);
            Assert.That(i, Is.Not.EqualTo(-1), $"{Section}: item {type:x} lies in level {G.Level:x}");
            var item = G.Here.FloorItems[i];
            const int Step = 0x3000, Reach = 12;
            var places = from a in Enumerable.Range(-Reach, 2 * Reach + 1)
                         from b in Enumerable.Range(-Reach, 2 * Reach + 1)
                         orderby a * a + b * b
                         select (x: item.Col + a * Step, y: item.Row + b * Step);
            foreach (var (x, y) in places)
            {
                if (!OnTheMap(x >> 16, y >> 16) || !IsFreeAt(x, y)) continue;
                for (int facing = 0; facing < 360; facing += 45)
                {
                    PutAt(x, y, facing);
                    if (G.DrawList.ScaleOf(SpriteKind.FloorItem, i) < DrawList.ClickMinScale) continue;
                    Click(ViewCol, ViewRow, WorldClicks.SightFloorItem, i);
                    Frames(1);
                    Assert.That(G.HeldItem, Is.EqualTo(type), $"{Section}: item {type:x} is on the cursor");
                    Settle();
                    Stow();
                    return;
                }
            }
            Assert.Fail($"{Section}: no place shows item {type:x} near enough to click");
        }

        /// <summary>Item <paramref name="item"/> of a pack taken to the cursor in the inventory, which is left again.</summary>
        void FromPackToCursor(int item)
        {
            OpenInventory();
            ClickPackItem(item);
            CloseInventory();
            Assert.That(G.HeldItem, Is.EqualTo(item), $"{Section}: item {item:x} is on the cursor");
        }

        /// <summary>The inventory opened by a click on member <paramref name="member"/>'s portrait.</summary>
        public void OpenInventory(int member = 0)
        {
            Click(PortraitCols[member], PortraitRow);
            FramesUntil(() => G.UiScreen == WorldClicks.ScreenInventory, 20, "the portrait's click opens the inventory");
        }

        /// <summary>The inventory left by the right button.</summary>
        public void CloseInventory()
        {
            Click(PackCol, PackRow, buttons: 2);
            FramesUntil(() => G.UiScreen == WorldClicks.ScreenView, 20, "the right button leaves the inventory");
        }

        /// <summary>A click on the pack slot that holds item <paramref name="item"/>, in the open inventory: it goes to the cursor, or takes the cursor's item by its own rule.</summary>
        public void ClickPackItem(int item)
        {
            var (member, slot) = Find(item);
            Assert.That(slot, Is.LessThan(PartyInventory.PackSlots), $"{Section}: item {item:x} is in a pack");
            Click(member * MemberWidth + PackCol + slot % PackSlotsInRow * PackColStep, PackRow + slot / PackSlotsInRow * PackRowStep);
            Frames(2);
        }

        /// <summary>
        /// Item <paramref name="item"/> of the party taken to the cursor in the inventory and laid on the floor of cell
        /// (<paramref name="col"/>, <paramref name="row"/>) by a click in the lower view, from a place where it falls there.
        /// </summary>
        public void LayOn(int item, int col, int row)
        {
            FromPackToCursor(item);
            for (int dc = -2; dc <= 2; dc++)
                for (int dr = -2; dr <= 2; dr++)
                {
                    int c = col + dc, r = row + dr;
                    if (!OnTheMap(c, r) || !IsFree(c, r)) continue;
                    foreach (int facing in new[] { 0, 90, 180, 270 })
                    {
                        PartyMotion.StepVector(G, FloorItems.DropDistance, facing, out int colStep, out int rowStep);
                        int x = (c << 16 | PartyMotion.CellCentre) + colStep, y = (r << 16 | PartyMotion.CellCentre) + rowStep;
                        if ((x >> 16, y >> 16) != (col, row) || !FloorItems.MissileFits(G, y, x)) continue;
                        Go(G.Level, c, r, facing);
                        if ((G.PartyX >> 16, G.PartyY >> 16) != (c, r)) continue;
                        Click(ViewCol, LayRow);
                        Frames(1);
                        Assert.That(G.HeldItem, Is.Not.EqualTo(item), $"{Section}: item {item:x} left the cursor");
                        Assert.That(G.Here.FloorItems.Any(f => f.Type == item && f.Col >> 16 == col && f.Row >> 16 == row), Is.True,
                                    $"{Section}: item {item:x} lies on ({col}, {row})");
                        return;
                    }
                }
            Assert.Fail($"{Section}: no place from which item {item:x} falls on ({col}, {row})");
        }
    }
}
