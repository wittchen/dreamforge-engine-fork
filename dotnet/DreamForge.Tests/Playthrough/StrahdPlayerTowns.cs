// SPDX-License-Identifier: GPL-3.0-only
// What the player of the playthrough tests needs in the sections of SectionsTowns: remarks heard, answers counted, a
// companion taken in with another given up, the way through a level's exit, a figure that starts a conversation when it
// is struck, room in the packs.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public sealed partial class StrahdPlayer
    {
        // ---- figures and remarks

        /// <summary>The figures of these types are in the current level.</summary>
        public void AssertHere(string what, params int[] types)
        {
            foreach (int t in types) Assert.That(Figure(t), Is.Not.EqualTo(-1), $"{Section}: {what}: figure {t:x} is in level {G.Level:x}");
        }

        /// <summary>The figures of these types are not in the current level.</summary>
        public void AssertGone(string what, params int[] types)
        {
            foreach (int t in types) Assert.That(Figure(t), Is.EqualTo(-1), $"{Section}: {what}: figure {t:x} is not in level {G.Level:x}");
        }

        /// <summary>The place in <see cref="Events"/> from which <see cref="Said"/> looks.</summary>
        public int Mark => Events.Count;

        /// <summary>The first line of the story's remarks in the game's strings; a remark's number counts from it.</summary>
        public const int RemarkLines = 0x292;

        /// <summary>The remarks the party made since <paramref name="mark"/>, by their numbers.</summary>
        public int[] Said(int mark) =>
            Events.Skip(mark).Where(e => e.Kind == GameEventKind.PartySays).Select(e => e.Value - RemarkLines).ToArray();

        public void AssertSaid(int mark, string what, params int[] remarks)
        {
            foreach (int r in remarks) Assert.That(Said(mark), Does.Contain(r), $"{Section}: {what}: remark {r} (level {G.Level:x}, at {G.PartyX >> 16}, {G.PartyY >> 16})");
        }

        // ---- conversations

        /// <summary>The text number of the first answer at each choice of the last <see cref="TalkCounting"/>.</summary>
        public readonly List<int> FirstAnswers = new List<int>();

        /// <summary>
        /// As <see cref="Talk(int, int[], int)"/>, a film at its end watched and what the conversation gives stowed away;
        /// returns how many answers each choice had, in turn.
        /// </summary>
        public int[] TalkCounting(int type, int[] answers, int drop = -1)
        {
            var shown = new List<int>();
            FirstAnswers.Clear();
            StartTalk(type);
            int start = Events.Count, frames = 0;
            while (G.UiScreen == Conversation.ScreenConversation && !Ended)
            {
                Assert.That(++frames, Is.LessThan(8000), $"{Section}: the conversation with {type:x} never ends");
                if (Events.Skip(start).Any(e => e.Kind == GameEventKind.Scene)) { if (last.Kind == RequestKind.WaitInput) Click(NeutralCol, NeutralRow); }
                else if (InAnswers())
                {
                    int n = G.Dialogue.AnswerCount;
                    Assert.That(shown.Count, Is.LessThan(answers.Length), $"{Section}: the conversation with {type:x} asks again ({n} answers) after {shown.Count} answers");
                    int k = answers[shown.Count];
                    Assert.That(k, Is.LessThan(n), $"{Section}: the conversation with {type:x} shows {n} answers");
                    shown.Add(n);
                    FirstAnswers.Add(G.Dialogue.Answers[0].TextId);
                    if (k < 0) Click(NeutralCol, NeutralRow, buttons: 2);
                    else Click(80, 0xdd + k * 0x16 + 2);
                }
                else if (drop >= 0) Click(drop * 0x50 + 0xd + 4, 0x136 + 4);
                else Click(NeutralCol, NeutralRow);
                Frames(1);
            }
            Assert.That(shown.Count, Is.EqualTo(answers.Length), $"{Section}: the conversation with {type:x} used every answer given");
            Settle();
            Stow();
            return shown.ToArray();
        }

        /// <summary>
        /// The figure of type <paramref name="type"/> joins at the end of the answers: with four in the party in the place of
        /// the first of <paramref name="leaving"/> who is in it. Returns who left, null when there was a free place.
        /// </summary>
        public string Join(int type, int[] answers, string name, params string[] leaving)
        {
            string left = null;
            if (G.Party.All(m => m != null && (m.Status & Companions.Gone) == 0))
            {
                left = leaving.FirstOrDefault(n => StrahdParty.FindNpc(G, n) != -1);
                Assert.That(left, Is.Not.Null, $"{Section}: the party is full and none of {string.Join(", ", leaving)} is in it");
            }
            MakeRoom(6);
            TalkCounting(type, answers, left == null ? -1 : StrahdParty.FindNpc(G, left));
            Assert.That(StrahdParty.FindNpc(G, name), Is.Not.EqualTo(-1), $"{Section}: {name} is in the party");
            if (left != null) Assert.That(StrahdParty.FindNpc(G, left), Is.EqualTo(-1), $"{Section}: {left} has left the party");
            return left;
        }

        /// <summary>
        /// The figure of type <paramref name="type"/> struck by clicks from the cell next to it until it falls, or until the
        /// blow starts a conversation, which gets <paramref name="answers"/>. Its hit points are 1 before each blow and the
        /// party is healed: the fight itself is the combat tests'. True when a conversation came.
        /// </summary>
        public bool StrikeDown(int type, params int[] answers) => StrikeDown(Figure(type), type, answers);

        /// <summary>As above, the figure of that type in cell (<paramref name="col"/>, <paramref name="row"/>).</summary>
        public bool StrikeDownAt(int type, int col, int row)
        {
            int i = G.Here.Monsters.FindIndex(m => m.Type == type && !m.Absent && m.Col >> 16 == col && m.Row >> 16 == row);
            return StrikeDown(i, type, Array.Empty<int>());
        }

        bool StrikeDown(int i, int type, int[] answers)
        {
            Assert.That(i, Is.Not.EqualTo(-1), $"{Section}: figure {type:x} is present");
            var m = G.Here.Monsters[i];
            for (int k = 0; k < 120 && !m.Absent; k++)
            {
                if (G.DrawList.ScaleOf(SpriteKind.Monster, i) < DrawList.AttackMinScale || k % 8 == 0)
                    Approach(m.Col >> 16, m.Row >> 16, () => CloseIn(i), $"figure {type:x}");
                m.Hp = 1;
                Click(ViewCol, ViewRow, WorldClicks.SightFigure, i);
                for (int f = 0; f < 6 && G.UiScreen != Conversation.ScreenConversation; f++) Frames(1);
                Heal();
                if (G.UiScreen != Conversation.ScreenConversation) continue;
                Converse(answers);
                Settle();
                return true;
            }
            Assert.That(m.Absent, Is.True, $"{Section}: figure {type:x} is struck down");
            Settle();
            return false;
        }

        /// <summary>Whether figure <paramref name="i"/> is in reach of a blow, after walking up to it when it is only in sight.</summary>
        bool CloseIn(int i)
        {
            if (G.DrawList.ScaleOf(SpriteKind.Monster, i) >= DrawList.AttackMinScale) return true;
            if (G.DrawList.ScaleOf(SpriteKind.Monster, i) <= 0) return false;
            Advance(0, new[] { InputEvent.Pointer(1, 160, 340) });
            for (int f = 0; f < 12 && G.DrawList.ScaleOf(SpriteKind.Monster, i) < DrawList.AttackMinScale; f++) Frames(1);
            Advance(0, new[] { InputEvent.Pointer(0, 160, 340) });
            return G.DrawList.ScaleOf(SpriteKind.Monster, i) >= DrawList.AttackMinScale;
        }

        /// <summary>Every living member at full hit points (on the state, as a rest would).</summary>
        public void Heal()
        {
            foreach (var c in G.Party)
                if (c != null && (c.Status & (Companions.Gone | Companions.Dead)) == 0) c.HitPoints = c.MaxHitPoints;
        }

        // ---- ways

        /// <summary>The party steps onto the current level's exit to level <paramref name="level"/> and arrives there.</summary>
        public void Leave(int level)
        {
            var exit = G.Here.Data.Records.FirstOrDefault(r => r.Kind == CellObjects.KindTeleporter && r.Arg6 == level);
            Assert.That(exit, Is.Not.Null, $"{Section}: level {G.Level:x} has an exit to level {level:x}");
            Walk(exit.X, exit.Y);
            Assert.That(G.Level, Is.EqualTo(level), $"{Section}: the exit at ({exit.X}, {exit.Y}) leads there");
        }

        bool OnTheMap(int col, int row) => col >= 0 && row >= 0 && col < G.Here.Data.Width && row < G.Here.Data.Height;

        /// <summary>The party put into a free cell beside (<paramref name="col"/>, <paramref name="row"/>), facing it.</summary>
        void StandBeside(int col, int row)
        {
            foreach (var (dc, dr) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
            {
                if (!OnTheMap(col + dc, row + dr) || CanStandAt(col + dc, row + dr) != 1) continue;
                Go(G.Level, col + dc, row + dr, FacingTo(-dc, -dr));
                Frames(1);
                return;
            }
            Assert.Fail($"{Section}: no free cell beside ({col}, {row}) of level {G.Level:x}");
        }

        /// <summary>
        /// The party walks onto cell (<paramref name="col"/>, <paramref name="row"/>) of the current level from a free cell beside it,
        /// the move panel's forward arrow held; what the cell starts runs to its end.
        /// </summary>
        public void Walk(int col, int row)
        {
            StandBeside(col, row);
            int level = G.Level;
            Advance(0, new[] { InputEvent.Pointer(1, 160, 340) });
            for (int i = 0; i < 60 && !Ended && G.Level == level && (G.PartyX >> 16 != col || G.PartyY >> 16 != row) && !G.Screen.PageOpen; i++) Frames(1);
            Advance(0, new[] { InputEvent.Pointer(0, 160, 340) });
            Assert.That(G.Level != level || (G.PartyX >> 16, G.PartyY >> 16) == (col, row), Is.True,
                        $"{Section}: the party walks onto ({col}, {row}) of level {level:x}: it stands at ({G.PartyX >> 16}, {G.PartyY >> 16}) facing {G.Facing}, page {G.Screen.PageOpen}");
            Settle();
        }

        /// <summary>The party walks onto cell (<paramref name="col"/>, <paramref name="row"/>) of level <paramref name="level"/>.</summary>
        public void Walk(int level, int col, int row)
        {
            if (G.Level != level) Go(level, col, row, 0);
            Walk(col, row);
        }

        /// <summary>Whether the hidden door fixture in cell (<paramref name="col"/>, <paramref name="row"/>) is shut.</summary>
        public bool HiddenDoorShut(int col, int row)
        {
            var door = G.Here.Fixtures.FirstOrDefault(f => f.Type == TriggerScripts.SecretDoorFixture && f.Col >> 16 == col && f.Row >> 16 == row);
            Assert.That(door, Is.Not.Null, $"{Section}: a hidden door in ({col}, {row}) of level {G.Level:x}");
            return (door.StateBits >> 6 & 7) == 0;
        }

        /// <summary>The closed door in cell (<paramref name="col"/>, <paramref name="row"/>) opened by a click from the cell beside it.</summary>
        public void OpenDoor(int col, int row)
        {
            StandBeside(col, row);
            if (G.Here.Objects.DoorState(col, row) == 0) return;
            Click(ViewCol, ViewRow);
            FramesUntil(() => G.Here.Objects.DoorState(col, row) == 0, 200, $"the door ({col}, {row}) opens");
        }

        /// <summary>
        /// The lock in cell (<paramref name="col"/>, <paramref name="row"/>) opened with item <paramref name="key"/> of the
        /// party, on the cursor, by a click into its keyhole; the key goes back into a pack.
        /// </summary>
        public void Unlock(int col, int row, int key)
        {
            StandBeside(col, row);
            Assert.That(Has(key), Is.True, $"{Section}: the key {key:x} is with the party");
            if (G.HeldItem != key)
            {
                Assert.That(G.HeldItem, Is.EqualTo(-1), $"{Section}: nothing on the cursor before the key");
                foreach (var c in G.Party.Where(c => c != null && (c.Status & Companions.Gone) == 0))
                {
                    int slot = Array.IndexOf(c.Items, key);
                    if (slot == -1) continue;
                    c.Items[slot] = -1;
                    G.SetHeldItem(key, 1);
                    break;
                }
            }
            var target = G.Here.Objects.Find(col, row);
            ClickWall(col, row, G.Clicks.InKeyhole, "keyhole");
            Assert.That(target.Enabled, Is.False, $"{Section}: the key {key:x} opens the lock ({col}, {row})");
            Settle();
            Stow();
        }

        /// <summary>The switch in cell (<paramref name="col"/>, <paramref name="row"/>) flipped by a click from the cell beside it.</summary>
        public void Flip(int col, int row)
        {
            StandBeside(col, row);
            int position = G.Here.Objects.Find(col, row).Position;
            ClickWall(col, row, G.Clicks.InSwitchArea, "switch");
            Assert.That(G.Here.Objects.Find(col, row).Position, Is.Not.EqualTo(position), $"{Section}: the switch ({col}, {row}) flips");
            Settle();
        }

        /// <summary>
        /// A click on the first point of the view that lies in the <paramref name="area"/> (texture, its row, its column) of
        /// the wall of cell (<paramref name="col"/>, <paramref name="row"/>).
        /// </summary>
        void ClickWall(int col, int row, Func<int, int, int, bool> area, string what)
        {
            for (int y = 0x18; y < 0xb8; y += 2)
                for (int x = 0x22; x < 0x11e; x += 2)
                {
                    int column = x - WorldClicks.ViewColumn0, size = G.Rays.Columns[column].Height / 8;
                    if (size < WorldClicks.NearWall) continue;
                    var at = size >= G.View.TileCount ? WorldClicks.WallHitFar(G, size, y, column) : RayCast.PickWallPoint(G, size, y, column);
                    if ((at.CellX, at.CellY) != (col, row) || !area(at.Texture, at.Row, at.Position)) continue;
                    Click(x, y);
                    Frames(2);
                    return;
                }
            Assert.Fail($"{Section}: the {what} of ({col}, {row}) is not in the view from ({G.PartyX >> 16}, {G.PartyY >> 16}) facing {G.Facing}");
        }

        /// <summary>
        /// Whether the party could walk from the cell it stands in to cell (<paramref name="col"/>, <paramref name="row"/>):
        /// cells free for it, doors taken as open, side by side (triggers and figures are left alone).
        /// </summary>
        public bool WayTo(int col, int row)
        {
            var data = G.Here.Data;
            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            queue.Enqueue((G.PartyY >> 16) * data.Width + (G.PartyX >> 16));
            while (queue.Count > 0)
            {
                int cell = queue.Dequeue(), c = cell % data.Width, r = cell / data.Width;
                if ((c, r) == (col, row)) return true;
                foreach (var (dc, dr) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0) })
                {
                    int nc = c + dc, nr = r + dr;
                    if (nc < 0 || nr < 0 || nc >= data.Width || nr >= data.Height || !seen.Add(nr * data.Width + nc)) continue;
                    if ((data.WordAt(nr * data.Width + nc) & 0x3f) == 0 || G.Here.Objects.DoorAt(nc, nr) != null) queue.Enqueue(nr * data.Width + nc);
                }
            }
            return false;
        }

        // ---- items

        /// <summary>What the story asks for later; everything else in a pack may be laid down.</summary>
        static bool IsStoryItem(int item) =>
            item >= 0x61 && item <= 0xa6 || item >= 0xe5 && item <= 0xeb || item >= 0x113 && item <= 0x115 ||
            new[] { 0x35, 0x38, 0x49, 0x4b, 0x52, 0x5c, 0x5f, 0x126, 0x128 }.Contains(item);

        int FreePackSlots => G.Party.Where(c => c != null && (c.Status & Companions.Gone) == 0).Sum(c => c.Items.Take(PartyInventory.PackSlots).Count(k => k == -1));

        /// <summary>
        /// Items the story does not ask for are laid down at the party's feet until <paramref name="slots"/> pack slots are
        /// free; at the end (<paramref name="atTheEnd"/>) everything but what the last sections ask for may go.
        /// </summary>
        public void MakeRoom(int slots, bool atTheEnd = false)
        {
            bool Stays(int item) => atTheEnd ? item == Sections.EndingItem || item == Sections.Rays || Sections.EndingRelics.Contains(item) : IsStoryItem(item);
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = G.Party[m];
                if (c == null || (c.Status & Companions.Gone) != 0) continue;
                for (int k = 0; k < PartyInventory.PackSlots && FreePackSlots < slots; k++)
                {
                    int item = c.Items[k];
                    if (item == -1 || Stays(item) || PartyInventory.IsContainer(G, item)) continue;
                    PartyInventory.SlotStore(G, m, k, -1, 0);
                    FloorItems.Drop(G, FloorItems.PartyDropColumn, item, 0, G.PartyX, G.PartyY, true, false);
                }
            }
            Assert.That(FreePackSlots, Is.GreaterThanOrEqualTo(slots), $"{Section}: {slots} free pack slots");
        }

        /// <summary>
        /// Item <paramref name="item"/> used by a click from the first member's first hand, the other empty, the pages it
        /// opens closed; then the hands get back what they held (on the state). An item in a pack stays there.
        /// </summary>
        public void UseOnce(int item)
        {
            var c = G.Party[0];
            var held = new int[2];
            var identified = new int[2];
            for (int h = 0; h < 2; h++)
            {
                held[h] = c.Items[PartyInventory.SlotHand0 + h];
                identified[h] = PartyInventory.SlotIdentified(G, 0, PartyInventory.SlotHand0 + h);
                c.HandCooldown[h] = 0;
            }
            PartyInventory.SlotStore(G, 0, PartyInventory.SlotHand0 + 1, -1, 0);
            Use(0, 0, item);
            for (int h = 0; h < 2; h++) PartyInventory.SlotStore(G, 0, PartyInventory.SlotHand0 + h, held[h], identified[h]);
        }

        /// <summary>Every floor item of type <paramref name="type"/> of the current level picked up.</summary>
        public void TakeAll(int type)
        {
            while (G.Here.FloorItems.Any(f => f.Type == type)) Take(type);
        }
    }
}
