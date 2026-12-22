// SPDX-License-Identifier: GPL-3.0-only
// The player of the playthrough tests: Strahd's world from the quick start, run by its main loop as SimulationHost runs
// it (GameWorldTests.AfterTheAssassinsRemarkAClickPicksUpHisPiece), with the player's means: clicks with the
// presentation's sight hit, the answers of a conversation, the hands, the pack, a step onto a cell. Where a section of
// the story starts is set on the state (the party put at a place); what happens there goes through the game's rules.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public sealed partial class StrahdPlayer
    {
        public static readonly GameProfile Strahd = StrahdsPossession.Profile;
        /// <summary>The 3D view's middle, where a click on a sprite is made (the sight hit names the sprite).</summary>
        public const int ViewCol = 160, ViewRow = 132;
        /// <summary>A place on the conversation screen above the answers: a click there goes on after a line and chooses nothing.</summary>
        const int NeutralCol = 160, NeutralRow = 100;
        /// <summary>Script op 14, which opens the answers, and op 7, which ends an answer's branch.</summary>
        const int OpenAnswers = 14, EndOfBranch = 7;
        /// <summary>The hand buttons' left columns (member 0 hand 0, hand 1, member 1 ...) and their middle row.</summary>
        static readonly int[] HandCols = { 4, 37, 57, 90, 215, 248, 268, 301 };
        const int HandRow = 292;

        static readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
        static LevelsFile levels;

        public readonly GameState G;
        readonly SequenceRunner runner;
        Request last;
        /// <summary>Every event the game posted since the start, in order.</summary>
        public readonly List<GameEvent> Events = new List<GameEvent>();
        /// <summary>The section that runs, for the messages; naming it notes the quest flags set before it (<see cref="AssertFlags(string, int[])"/>).</summary>
        public string Section
        {
            get => section;
            set { section = value; setBefore = new HashSet<int>(Enumerable.Range(0, 256).Where(Flag)); }
        }

        string section = "start";
        HashSet<int> setBefore = new HashSet<int>();

        StrahdPlayer(GameState g, IEnumerable<Request> main)
        {
            G = g;
            runner = new SequenceRunner(main, g);
            last = runner.Advance(0, Array.Empty<InputEvent>());
        }

        static byte[] Read(string name)
        {
            lock (Files)
            {
                if (!Files.TryGetValue(name, out var bytes)) Files[name] = bytes = File.ReadAllBytes(GameData.Require(Strahd.Key, name));
                return bytes;
            }
        }

        /// <summary>
        /// The quick start as SimulationHost begins it, its opening remark closed. The figures' chance follows the time the
        /// machine started (Monsters.Think), so <paramref name="bootTicks"/> fixes it: the same number, the same run.
        /// </summary>
        public static StrahdPlayer QuickStart(uint bootTicks = 0x12345)
        {
            levels ??= LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            var g = GameWorld.Create(Strahd, levels, Read);
            g.Clock.BootTicksAtZero = bootTicks;
            var save = SaveGame.Open(GameData.RequireSave(Strahd.Key), Strahd.Saves);
            IEnumerable<Request> StartThenLoop()
            {
                yield return Request.Call(GameWorld.Start(g, save));
                yield return Request.Call(Strahd.World.Loop(g));
            }
            var p = new StrahdPlayer(g, StartThenLoop());
            p.Frames(7);
            p.Settle();
            return p;
        }

        /// <summary>Whether the program has ended: the game posted its exit (the simulation stands from there on), or the main loop is done.</summary>
        public bool Ended => exited || last.Kind == RequestKind.Done;
        bool exited;

        void Advance(int ticks, IReadOnlyList<InputEvent> input)
        {
            if (Ended) return;
            last = runner.Advance(ticks, input);
            while (G.Events.TryTake(out var e))
            {
                Events.Add(e);
                exited |= e.Kind == GameEventKind.Exit;
            }
        }

        public void Frames(int n)
        {
            for (int i = 0; i < n && !Ended; i++)
            {
                if (unharmed) Shield();
                Advance(StrahdMainLoop.FrameTicks, null);
            }
        }

        /// <summary>A click at (column, row), held <paramref name="held"/> ticks; with a sight hit when <paramref name="kind"/> is not 0.</summary>
        public void Click(int col, int row, int kind = 0, int index = -1, int held = 3, int buttons = 1)
        {
            var press = new List<InputEvent>();
            if (kind != 0) press.Add(InputEvent.SightHit(kind, index));
            press.Add(InputEvent.Pointer(buttons, col, row));
            Advance(0, press);
            Advance(held, null);
            Advance(0, new[] { InputEvent.Pointer(0, col, row) });
        }

        /// <summary>The key with scan code <paramref name="scan"/> pressed and let go.</summary>
        public void Key(int scan)
        {
            Advance(0, new[] { InputEvent.KeyDown(scan) });
            Frames(2);
            Advance(0, new[] { InputEvent.KeyUp(scan) });
            Frames(2);
        }

        /// <summary>Frames until <paramref name="done"/> holds; fails after <paramref name="max"/> frames.</summary>
        public void FramesUntil(Func<bool> done, int max, string what)
        {
            for (int i = 0; i < max && !done(); i++) Frames(1);
            Assert.That(done(), Is.True, $"{Section}: {what} ({State()})");
        }

        /// <summary>
        /// The pages that stand (remarks, text pages, pictures, documents) closed by clicks and the story events that wait
        /// run, until for four frames in a row the play screen takes clicks and nothing waits.
        /// </summary>
        public void Settle(int maxFrames = 3000)
        {
            int idle = 0;
            for (int f = 0; f < maxFrames && !Ended && idle < 4; f++)
            {
                if (!Busy) { idle++; Frames(1); continue; }
                idle = 0;
                if (G.UiScreen == Conversation.ScreenConversation) Converse(Array.Empty<int>());
                else if (G.Screen.PageOpen || last.Kind == RequestKind.WaitInput) Click(ViewCol, ViewRow);
                Frames(1);
            }
            if (!Ended)
                Assert.That(Busy, Is.False, $"{Section}: the play screen comes back (page {G.Screen.PageOpen}, screen {G.UiScreen}, story event {G.PendingStoryEvent})");
        }

        /// <summary>Whether a page stands, another screen is up, a story event waits or a sequence of the story waits for the player (the main loop only waits for frames).</summary>
        bool Busy => G.Screen.PageOpen || G.UiScreen != WorldClicks.ScreenView || G.PendingStoryEvent != 0 || last.Kind == RequestKind.WaitInput;

        /// <summary>The time of day set (hour 0 to 23), as a wait would.</summary>
        public void SetHour(int hour)
        {
            G.Clock.TimeOfDay = hour << 16;
            SkyClock.HourlyUpdate(G);
            RunToEnd(StrahdWorld.SetPresence(G));
        }

        /// <summary>
        /// The party put at cell (<paramref name="col"/>, <paramref name="row"/>) of level <paramref name="level"/>,
        /// facing <paramref name="facing"/>; a level that is not the current one is entered (its arrival runs, its pages
        /// are closed).
        /// </summary>
        public void Go(int level, int col, int row, int facing)
        {
            G.PartyX = col << 16 | PartyMotion.CellCentre;
            G.PartyY = row << 16 | PartyMotion.CellCentre;
            G.Motion.LastCol = col;
            G.Motion.LastRow = row;
            G.SetFacing(facing);
            if (G.Level != level) RunToEnd(G.EnterLevel(level));
            Settle();
        }

        /// <summary>Runs a sequence of the game outside the main loop, each wait answered by a click (the level entry).</summary>
        void RunToEnd(IEnumerable<Request> sequence)
        {
            var r = new SequenceRunner(sequence, G);
            int waits = 0;
            for (var q = r.Advance(0, null); q.Kind != RequestKind.Done; q = r.Advance(10, null))
            {
                Assert.That(++waits, Is.LessThan(2000), $"{Section}: the sequence never ends");
                G.Input.Buttons = waits % 2;
            }
            G.Input.Buttons = 0;
            while (G.Events.TryTake(out var e)) Events.Add(e);
        }

        // ---- the places next to a sprite

        /// <summary>The facing that looks from a cell to its neighbour (row - 1: 180, row + 1: 0, column + 1: 270, column - 1: 90).</summary>
        static int FacingTo(int dCol, int dRow) => dRow < 0 ? 180 : dRow > 0 ? 0 : dCol > 0 ? 270 : 90;

        /// <summary>
        /// The party put on a free neighbour of cell (col, row) of the current level, facing it, so the sprite there is
        /// drawn near enough to click (<paramref name="visible"/> says so). The neighbours are tried in the order given.
        /// </summary>
        public void Approach(int col, int row, Func<bool> visible, string what)
        {
            var tried = TryApproach(col, row, visible);
            if (tried != null) Assert.Fail($"{Section}: no place next to {what} at ({col}, {row}) shows it near enough to click: {string.Join("; ", tried)}");
        }

        /// <summary>As <see cref="Approach"/>; null when a place was found, else what was tried.</summary>
        List<string> TryApproach(int col, int row, Func<bool> visible)
        {
            var tried = new List<string>();
            foreach (var (dc, dr) in new[] { (0, 1), (0, -1), (1, 0), (-1, 0), (0, 2), (0, -2), (2, 0), (-2, 0) })
            {
                int c = col + dc, r = row + dr;
                if (!OnTheMap(c, r)) continue;
                int stand = CanStandAt(c, r);
                if (stand != 1) { tried.Add($"({c},{r}) blocked {stand}"); continue; }
                Go(G.Level, c, r, FacingTo(-Math.Sign(dc), -Math.Sign(dr)));
                Frames(2);
                if (visible()) return null;
                tried.Add($"({c},{r}) facing {G.Facing} not near enough");
            }
            return tried;
        }

        /// <summary>
        /// Whether the party can stand in cell (col, row): 1 free, else not. The probe is asked first: asked as the party, a
        /// teleporter, a mirror or the finale's fixture there would take it along. The probe takes no doorway, so a door's
        /// cell is asked as the party at once.
        /// </summary>
        int CanStandAt(int col, int row)
        {
            bool door = G.Here.Objects.Find(col, row) is { Kind: CellObjects.KindDoor };
            int probe = door ? 1 : Ask(col, row, PartyMotion.MoverProbe);
            return probe == 1 ? Ask(col, row, PartyMotion.MoverParty) : probe;
        }

        int Ask(int col, int row, int who)
        {
            var result = new Out<int>();
            RunToEnd(PartyMotion.CanStandAt(G, row << 16 | PartyMotion.CellCentre, col << 16 | PartyMotion.CellCentre, who, result));
            return result.Value;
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
        /// The party steps onto cell (<paramref name="col"/>, <paramref name="row"/>) from a free cell beside it, where it is
        /// put, by the move panel's forward arrow held until it stands there: the cell's triggers run as they do for a walk.
        /// What they start runs to its end, a conversation's answers chosen by <paramref name="choose"/> (null: it must not ask).
        /// </summary>
        public void Step(int col, int row, Func<int, int> choose = null)
        {
            StandBeside(col, row);
            int level = G.Level, mark = Mark;
            Advance(0, new[] { InputEvent.Pointer(1, 160, 340) });
            for (int i = 0; i < 60 && !Ended && G.Level == level && (G.PartyX >> 16, G.PartyY >> 16) != (col, row) && !Busy; i++) Frames(1);
            Advance(0, new[] { InputEvent.Pointer(0, 160, 340) });
            Assert.That(G.Level != level || (G.PartyX >> 16, G.PartyY >> 16) == (col, row), Is.True,
                        $"{Section}: the party steps onto ({col}, {row}) of level {level:x} ({State()}; since: {string.Join(", ", Events.Skip(mark))})");
            if (choose == null) Settle();
            else SettleAll(choose);
        }

        /// <summary>As above, in level <paramref name="level"/>, which is entered when it is not the current one.</summary>
        public void Step(int level, int col, int row)
        {
            if (G.Level != level) Go(level, col, row, 0);
            Step(col, row);
        }

        public int Figure(int type) => G.Here.Monsters.FindIndex(m => m.Type == type && !m.Absent);

        /// <summary>As <see cref="Figure"/>, for a figure that must be there.</summary>
        int Present(int type)
        {
            int i = Figure(type);
            Assert.That(i, Is.Not.EqualTo(-1), $"{Section}: figure {type:x} is present in level {G.Level:x}");
            return i;
        }

        // ---- conversations

        /// <summary>
        /// A click on the figure of type <paramref name="type"/> (present in the level) and its conversation with the
        /// answers <paramref name="answers"/> (0 the first, -1 the right button, which leaves them) chosen in turn, every one
        /// used; <paramref name="drop"/> is the member given up when a companion joins a full party. What the conversation
        /// gives goes into a pack. Returns how many answers each choice had.
        /// </summary>
        public int[] Talk(int type, int[] answers, int drop = -1)
        {
            StartTalk(type);
            return TalkEnds(Converse(answers, drop));
        }

        /// <summary>As above, each answer chosen by <paramref name="choose"/> from the number shown.</summary>
        public int[] Talk(int type, Func<int, int> choose, int drop = -1)
        {
            StartTalk(type);
            return TalkEnds(Converse(choose, drop));
        }

        int[] TalkEnds(int[] shown)
        {
            Settle();
            Stow();
            return shown;
        }

        /// <summary>The figure of type <paramref name="type"/> clicked from the cell next to it, whether it answers or not.</summary>
        public void ClickFigure(int type)
        {
            int i = Present(type);
            var m = G.Here.Monsters[i];
            Approach(m.Col >> 16, m.Row >> 16, () => G.DrawList.ScaleOf(SpriteKind.Monster, i) >= DrawList.ClickMinScale, $"figure {type:x}");
            Click(ViewCol, ViewRow, WorldClicks.SightFigure, i);
        }

        void StartTalk(int type)
        {
            ClickFigure(type);
            FramesUntil(() => G.UiScreen == Conversation.ScreenConversation, 20, $"the click on figure {type:x} starts its conversation");
        }

        /// <summary>
        /// Whether the conversation waits in its answers: the menu is up and the instruction just behind the program
        /// counter opened it (op 14) or ended the branch an answer ran (op 7). Neither has operands, and a line's wait
        /// stands behind op 2's operands, so the word there is never the start of an instruction.
        /// </summary>
        bool InAnswers()
        {
            var d = G.Dialogue;
            if (!d.MenuActive || d.Pc <= 0 || d.Pc > d.Script.Length) return false;
            int op = d.Script[d.Pc - 1];
            if (op != OpenAnswers && op != EndOfBranch) return false;
            if (!ReferenceEquals(starts.script, d.Script)) starts = (d.Script, new HashSet<int>(DialogueScript.Instructions(d.Script)));
            return starts.set.Contains(d.Pc - 1);
        }

        (ushort[] script, HashSet<int> set) starts;

        /// <summary>The conversation on screen run to its end with <paramref name="answers"/>, each used; returns how many answers each choice had.</summary>
        public int[] Converse(int[] answers, int drop = -1)
        {
            int used = 0, id = G.Dialogue.Id;
            var shown = Converse(n =>
            {
                Assert.That(used, Is.LessThan(answers.Length), $"{Section}: conversation {id:x} asks again ({n} answers) after {used} answers");
                return answers[used++];
            }, drop);
            Assert.That(used, Is.EqualTo(answers.Length), $"{Section}: conversation {id:x} used every answer given");
            return shown;
        }

        /// <summary>The text number of the first answer at each choice of the last conversation.</summary>
        public readonly List<int> FirstAnswers = new List<int>();

        /// <summary>
        /// Runs the conversation on screen to its end: in its answers the one <paramref name="choose"/> names from the number
        /// shown is clicked (-1 the right button, which leaves them), a film at its end is watched, any other wait goes on with
        /// a click (on the portrait of <paramref name="drop"/>, when given). Returns how many answers each choice had.
        /// </summary>
        public int[] Converse(Func<int, int> choose, int drop = -1)
        {
            var shown = new List<int>();
            FirstAnswers.Clear();
            int id = G.Dialogue.Id, mark = Mark;
            for (int guard = 0; G.UiScreen == Conversation.ScreenConversation && !Ended; guard++)
            {
                Assert.That(guard, Is.LessThan(8000), $"{Section}: conversation {id:x} never ends");
                if (Since(mark, GameEventKind.Scene).Length > 0) { if (last.Kind == RequestKind.WaitInput) Click(NeutralCol, NeutralRow); }
                else if (InAnswers())
                {
                    int n = G.Dialogue.AnswerCount, k = choose(n);
                    Assert.That(k, Is.LessThan(n), $"{Section}: conversation {id:x} shows {n} answers");
                    shown.Add(n);
                    FirstAnswers.Add(G.Dialogue.Answers[0].TextId);
                    if (k < 0) Click(NeutralCol, NeutralRow, buttons: 2);
                    else Click(80, 0xdd + k * 0x16 + 2);
                }
                else if (drop >= 0) Click(drop * 0x50 + 0xd + 4, 0x136 + 4);
                else Click(NeutralCol, NeutralRow);
                Frames(1);
            }
            return shown.ToArray();
        }

        // ---- hands and items

        /// <summary>The first of the party's own members who can act: a section may leave one dead, as a fight may.</summary>
        public int Able()
        {
            int k = Array.FindIndex(G.Party, c => c != null && (c.Status & (Companions.Guest | PartyMotion.CannotAct)) == 0);
            Assert.That(k, Is.Not.EqualTo(-1), $"{Section}: one of the party's own members can act ({State()})");
            return k;
        }

        /// <summary>A click on hand <paramref name="hand"/> of member <paramref name="member"/>: its item is used, or swapped with the one on the cursor.</summary>
        public void ClickHand(int member, int hand)
        {
            Click(HandCols[member * 2 + hand] + 8, HandRow);
            Frames(2);
        }

        /// <summary>A right double click on hand <paramref name="hand"/> of member <paramref name="member"/>: the cursor's item and the hand's change places.</summary>
        public void SwapHand(int member, int hand)
        {
            int col = HandCols[member * 2 + hand] + 8;
            for (int k = 0; k < 2; k++)
            {
                Advance(0, new[] { InputEvent.Pointer(2, col, HandRow) });
                Advance(0, new[] { InputEvent.Pointer(0, col, HandRow) });
            }
            Frames(2);
        }

        /// <summary>
        /// The floor item of type <paramref name="type"/> picked up by a click from the cell next to it; it goes from the
        /// cursor into the pack (on the state), after the game's rules for the pick-up ran.
        /// </summary>
        public void Take(int type)
        {
            TakeLast(type);
            Assert.That(G.HeldItem, Is.EqualTo(type), $"{Section}: item {type:x} is on the cursor ({State()}, held {G.HeldItem:x})");
            Settle();
            Stow();
        }

        /// <summary>
        /// The floor item of type <paramref name="type"/> picked up and laid into hand <paramref name="hand"/> of member
        /// <paramref name="member"/> by a click on the hand button; what the hand held goes into the pack.
        /// </summary>
        public void TakeTo(int type, int member, int hand)
        {
            TakeLast(type);
            Assert.That(G.HeldItem, Is.EqualTo(type), $"{Section}: item {type:x} is on the cursor");
            Settle();
            SwapHand(member, hand);
            Assert.That(G.Party[member].Items[PartyInventory.SlotHand0 + hand], Is.EqualTo(type), $"{Section}: item {type:x} in hand {hand} of member {member}");
            Stow();
        }

        /// <summary>The item in hand <paramref name="hand"/> of member <paramref name="member"/> used by a click, the pages it opens closed.</summary>
        public void Use(int member, int hand)
        {
            ClickHand(member, hand);
            Settle();
        }

        /// <summary>The floor item of type <paramref name="type"/> clicked from the cell next to it, when the pick-up starts something of its own.</summary>
        public void TakeLast(int type)
        {
            int i = G.Here.FloorItems.FindIndex(f => f.Type == type);
            Assert.That(i, Is.Not.EqualTo(-1), $"{Section}: item {type:x} lies in level {G.Level:x}");
            var f = G.Here.FloorItems[i];
            Approach(f.Col >> 16, f.Row >> 16, () => G.DrawList.ScaleOf(SpriteKind.FloorItem, i) >= DrawList.ClickMinScale, $"item {type:x}");
            Click(ViewCol, 208, WorldClicks.SightFloorItem, i);
            Frames(1);
        }

        /// <summary>Frames until <paramref name="done"/> holds, every page that opens on the way closed by a click.</summary>
        public void PlayUntil(Func<bool> done, int max, string what)
        {
            for (int i = 0; i < max && !done() && !Ended; i++)
            {
                if (G.UiScreen == Conversation.ScreenConversation) Converse(Array.Empty<int>());
                else if (G.Screen.PageOpen || last.Kind == RequestKind.WaitInput) Click(ViewCol, ViewRow);
                Frames(1);
            }
            Assert.That(done(), Is.True, $"{Section}: {what} ({State()})");
        }

        /// <summary>
        /// The item on the cursor into the first free pack slot (on the state); with every pack full something the story does
        /// not ask for is laid down first (<see cref="MakeRoom"/>).
        /// </summary>
        public void Stow()
        {
            if (G.HeldItem == -1) return;
            if (FreePackSlots == 0) MakeRoom(1);
            int item = G.HeldItem, identified = G.HeldFlag;
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = G.Party[m];
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                for (int k = 0; k < PartyInventory.PackSlots; k++)
                {
                    if (c.Items[k] != -1) continue;
                    PartyInventory.SlotStore(G, m, k, item, identified);
                    G.SetHeldItem(-1, 0);
                    return;
                }
            }
            Assert.Fail($"{Section}: no free pack slot for item {item:x}");
        }

        public bool Has(int item) => PartyInventory.HasItem(G, item) || G.HeldItem == item;

        /// <summary>
        /// Item <paramref name="item"/>, which the party carries, moved into hand <paramref name="hand"/> of member
        /// <paramref name="member"/>; what the hand held goes into the pack (on the state: the inventory is not this test's).
        /// </summary>
        public void Hold(int item, int member, int hand)
        {
            int at = TakeAway(item);
            int slot = PartyInventory.SlotHand0 + hand, old = G.Party[member].Items[slot];
            PartyInventory.SlotStore(G, member, slot, item, 1);
            if (old != -1) { G.SetHeldItem(old, 1); Stow(); }
            Assert.That(at, Is.Not.EqualTo(-1), $"{Section}: item {item:x} was with the party");
        }

        /// <summary>Item <paramref name="item"/> taken from the party's slots (on the state); returns where it was (member * 100 + slot), -1 nowhere.</summary>
        public int TakeAway(int item)
        {
            for (int m = 0; m < GameState.PartySize; m++)
            {
                var c = G.Party[m];
                if (c == null) continue;
                for (int k = 0; k < c.Items.Length; k++)
                    if (c.Items[k] == item)
                    {
                        PartyInventory.SlotStore(G, m, k, -1, 0);
                        return m * 100 + k;
                    }
            }
            return -1;
        }

        /// <summary>Item <paramref name="item"/> put back where <see cref="TakeAway"/> found it.</summary>
        public void GiveBack(int item, int at) => PartyInventory.SlotStore(G, at / 100, at % 100, item, 1);

        // ---- what a section needs

        /// <summary>
        /// Whether the section runs alone, from a prepared state (its own test), rather than after the sections before it
        /// (the playthrough).
        /// </summary>
        public bool Alone;

        /// <summary>
        /// What a section needs from the ones before it: quest flags set, items with the party, companions in it (by
        /// name). Run alone, the section gets them on the state (a companion joins as a conversation's op 5 makes it,
        /// with its "in the party" flag); after the sections before it they must already be so.
        /// </summary>
        public void Needs(int[] flags = null, int[] items = null, string[] companions = null)
        {
            foreach (int f in flags ?? Array.Empty<int>())
            {
                if (Alone) { G.SetQuestFlag(f); setBefore.Add(f); }
                else Assert.That(Flag(f), Is.True, $"{Section}: needs quest flag {f:x} from an earlier section");
            }
            foreach (int item in items ?? Array.Empty<int>())
            {
                if (Alone && !Has(item)) { G.SetHeldItem(item, 1); Stow(); }
                else Assert.That(Has(item), Is.True, $"{Section}: needs item {item:x} from an earlier section");
            }
            foreach (string name in companions ?? Array.Empty<string>())
            {
                if (Alone && StrahdParty.FindNpc(G, name) == -1)
                {
                    int n = Array.FindIndex(StrahdConversations.Named, c => c.Name == name);
                    Assert.That(n, Is.Not.EqualTo(-1), $"{Section}: {name} is one of the ten companions");
                    G.Dialogue.Script = new[] { (ushort)n };
                    G.Dialogue.Pc = 0;
                    Assert.That(Companions.JoinFreeSlot(G), Is.True, $"{Section}: a free place for {name}");
                    G.SetQuestFlag(n + 4);
                    setBefore.Add(n + 4);
                }
                else Assert.That(StrahdParty.FindNpc(G, name), Is.Not.EqualTo(-1), $"{Section}: needs {name} in the party from an earlier section");
            }
        }

        /// <summary>The party put next to the figure of type <paramref name="type"/>, facing it within reach; one that moves off meanwhile is followed.</summary>
        public void Face(int type)
        {
            int i = Present(type);
            var m = G.Here.Monsters[i];
            for (int k = 0; k < 20; k++)
                if (TryApproach(m.Col >> 16, m.Row >> 16, () => G.DrawList.ScaleOf(SpriteKind.Monster, i) >= DrawList.AttackMinScale) == null) return;
            Assert.Fail($"{Section}: figure {type:x} at ({m.Col >> 16}, {m.Row >> 16}) cannot be brought within reach");
        }

        /// <summary>
        /// The living members rested (on the state): full hit points, no paralysis, poison, disease or the like (bits 0x200 to
        /// 0x2000). The way through the levels is not walked, so neither are the camps on it; the possession stays.
        /// </summary>
        public void Recover()
        {
            const int Ailments = 0x3e00;
            foreach (var c in G.Party)
            {
                if (c == null || (c.Status & (Companions.Dead | Companions.Gone)) != 0) continue;
                c.HitPoints = c.MaxHitPoints;
                c.Status &= ~Ailments;
            }
        }

        /// <summary>
        /// While set, the members living at that moment stand every blow, lose no level to a draining one (which kills on the
        /// last) and nothing holds them (on the state, before each frame); cleared, they are rested. A fight's outcome is the
        /// combat tests': the sections need its story.
        /// </summary>
        public bool Unharmed
        {
            get => unharmed;
            set
            {
                if (value) whole = G.Party.Select(c => c == null || (c.Status & (Companions.Gone | Companions.Dead)) != 0 ? default : ((int[])c.Levels.Clone(), c.MaxHitPoints)).ToArray();
                Shield();
                if (!value) Recover();
                unharmed = value;
            }
        }

        bool unharmed;
        (int[] levels, int maxHitPoints)[] whole;

        void Shield()
        {
            Recover();
            for (int k = 0; k < whole.Length; k++)
            {
                var c = G.Party[k];
                if (c == null || whole[k].levels == null || (c.Status & Companions.Gone) != 0) continue;
                whole[k].levels.CopyTo(c.Levels, 0);
                c.MaxHitPoints = whole[k].maxHitPoints;
                c.HitPoints = 1000;
                c.Status &= ~Companions.Dead;     // the last level drained kills at once
            }
        }

        /// <summary>
        /// The item in hand <paramref name="hand"/> of member <paramref name="member"/>, one that asks for a direction, sent
        /// straight ahead at the figure of type <paramref name="type"/>. The hand is clicked again when it was busy (a blow
        /// clicked before can still take its turn).
        /// </summary>
        public void Shoot(int member, int hand, int type)
        {
            for (int k = 0; k < 10 && !Asks; k++)
            {
                FramesUntil(() => HandRules.Usable(G, member, hand), 1000, $"hand {hand} of member {member} is ready again");
                Face(type);
                ClickHand(member, hand);
            }
            Assert.That(Asks, Is.True, $"{Section}: hand {hand} of member {member} asks for a direction ({State()}, hand item {G.Party[member].Items[PartyInventory.SlotHand0 + hand]:x})");
            Click(ViewCol, ViewRow);
            FramesUntil(() => !Asks, 40, "the direction is taken");
        }

        /// <summary>The state for a message: place, screen, what waits, the message line and the last events.</summary>
        string State() => $"level {G.Level:x} ({G.PartyX >> 16}, {G.PartyY >> 16}) facing {G.Facing}, page {G.Screen.PageOpen}, screen {G.UiScreen}, story event {G.PendingStoryEvent}, world {G.WorldActive}, " +
                          $"waits {last.Kind} {last.WaitTicks}, clicks {G.Input.ClickHead}/{G.Input.ClickTail}, " +
                          $"party {string.Join(" ", G.Party.Select(c => c == null ? "-" : $"{c.Status:x}:{c.HitPoints}"))}, message '{G.MessageText}', events {string.Join(", ", Events.Skip(Math.Max(0, Events.Count - 6)))}";

        /// <summary>Whether a question stands that looks for a click each tick (the main loop waits a whole frame).</summary>
        bool Asks => last.Kind == RequestKind.Frame && last.WaitTicks == 1;

        /// <summary>
        /// Clicks on the figure of type <paramref name="type"/> from the cell next to it, until <paramref name="done"/>
        /// holds, which is asked after every frame.
        /// </summary>
        public void Strike(int type, Func<bool> done, int blows = 60)
        {
            for (int k = 0; k < blows && !done(); k++)
            {
                Face(type);
                Click(ViewCol, ViewRow, WorldClicks.SightFigure, Figure(type));
                for (int f = 0; f < 6 && !done(); f++) Frames(1);
            }
            Assert.That(done(), Is.True, $"{Section}: {blows} blows at figure {type:x} do it");
        }

        // ---- the endings

        /// <summary>
        /// The ending's film watched to its end, the credits seen to scroll on by themselves, and left by a click, as the
        /// player must: they run until a button or a key, then the program ends.
        /// </summary>
        public void WatchTheEnding()
        {
            FramesUntil(() => G.ScreenPalette == StrahdCredits.Palette || Ended, 8000, "the film ends and the credits come up");
            Frames(200);
            Assert.That(Ended, Is.False, $"{Section}: the credits run until the player clicks");
            Click(ViewCol, ViewRow);
            FramesUntil(() => Ended, 400, "the click ends the credits and the program");
        }

        // ---- the flags

        public bool Flag(int flag) => G.TestQuestFlag(flag) != 0;        // 31 and 63 answer -1, as in the original

        /// <summary>The flags are set now and were not when the section began or was last asked about them.</summary>
        public void AssertFlags(string what, params int[] flags) => AssertFlags(what, true, flags);

        /// <summary>As above; with <paramref name="first"/> false an earlier section had set them already (what sets them here shows nothing new).</summary>
        public void AssertFlags(string what, bool first, params int[] flags)
        {
            foreach (int f in flags)
            {
                Assert.That(Flag(f), Is.True, $"{Section}: {what}: quest flag {f:x}");
                Assert.That(setBefore.Add(f), Is.EqualTo(first), $"{Section}: {what}: quest flag {f:x} set for the first time");
            }
        }

        public void AssertNotFlags(string what, params int[] flags)
        {
            foreach (int f in flags)
            {
                Assert.That(Flag(f), Is.False, $"{Section}: {what}: quest flag {f:x} not set");
                setBefore.Remove(f);
            }
        }
    }
}
