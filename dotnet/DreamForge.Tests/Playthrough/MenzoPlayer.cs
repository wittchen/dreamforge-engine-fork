// SPDX-License-Identifier: GPL-3.0-only
// The player of Menzoberranzan's playthrough test: the world of a new game run by its main loop, with the player's
// means: clicks with the presentation's sight hit, the arrow keys, the hands, the answers of a conversation, the world
// map. The party is put next to what it clicks or steps onto, where a way leads (Ways); what happens there goes
// through the game's rules.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Playthrough
{
    public sealed class MenzoPlayer
    {
        public static readonly GameProfile Menzo = Menzoberranzan.Profile;
        const int ViewCol = 152, ViewRow = 132;
        static readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
        static LevelsFile levels;

        public readonly GameState G;
        public readonly List<GameEvent> Events = new List<GameEvent>();
        /// <summary>The conversations held so far, in order.</summary>
        public readonly List<int> Talks = new List<int>();
        public string Section = "start";
        readonly SequenceRunner runner;
        Request last;

        MenzoPlayer(GameState g, IEnumerable<Request> main)
        {
            G = g;
            runner = new SequenceRunner(main, g);
            last = runner.Advance(0, null);
        }

        // The films lie in a folder of their own and have their own tests: a scene goes on without its film.
        static byte[] Read(string name)
        {
            if (name.IndexOf('/') >= 0) throw new FileNotFoundException(name);
            lock (Files) return Files.TryGetValue(name, out var b) ? b : Files[name] = File.ReadAllBytes(GameData.Require(Menzo.Key, name));
        }

        /// <summary>The world of a new game, as the title leaves it (<see cref="MenzoStory.Main"/>); the same figures' chance in every run.</summary>
        public static MenzoPlayer NewGame(uint bootTicks = 0x12345)
        {
            levels ??= LevelsFile.Open(GameData.Require(Menzo.Key, "LEVELS.DAT"));
            var g = GameWorld.Create(Menzo, levels, Read);
            g.Clock.BootTicksAtZero = bootTicks;
            IEnumerable<Request> StartThenLoop()
            {
                yield return Request.Call(GameWorld.Start(g, SaveGame.Open(GameData.RequireSave(Menzo.Key), Menzo.Saves)));
                g.PendingStoryEvent = 1;
                yield return Request.Call(Menzo.World.Loop(g));
            }
            var p = new MenzoPlayer(g, StartThenLoop());
            p.Settle();
            return p;
        }

        public bool Ended { get; private set; }

        /// <summary>The level number the exits onto the world map name.</summary>
        public const int WorldMap = 99;

        public MenzoBoat Boat => ((MenzoHooks)G.Story).Boat;

        void Advance(int ticks, params InputEvent[] input)
        {
            if (Ended) return;
            last = runner.Advance(ticks, input);
            Ended |= last.Kind == RequestKind.Done;
            while (G.Events.TryTake(out var e))
            {
                Events.Add(e);
                Ended |= e.Kind == GameEventKind.Exit || e.Kind == GameEventKind.Defeat;
            }
        }

        public void Frames(int n)
        {
            for (int k = 0; k < n && !Ended; k++)
            {
                Rest();
                Advance(MenzoMainLoop.FrameTicks);
            }
        }

        /// <summary>The party stands every blow and nothing holds it (on the state): the fights are the combat tests'.</summary>
        void Rest()
        {
            const int ailments = 0x10 | 0x3e00;
            foreach (var c in G.Party)
            {
                if (c == null || (c.Status & ItemRules.StatusGone) != 0 || c.MaxHitPoints <= 0) continue;
                c.Status &= ~(ailments | ItemRules.StatusDead);
                if (c.HitPoints < 500) c.HitPoints = 1000;
            }
        }

        public void Click(int col, int row, int kind = 0, int index = -1, int buttons = Mouse.ButtonLeft, int held = 3)
        {
            if (kind != 0) Advance(0, InputEvent.SightHit(kind, index), InputEvent.Pointer(buttons, col, row));
            else Advance(0, InputEvent.Pointer(buttons, col, row));
            Advance(held);
            Advance(0, InputEvent.Pointer(0, col, row));
        }

        string State() => $"{Section}: level {G.Level:x} ({G.PartyX >> 16}, {G.PartyY >> 16}) facing {G.Facing}, page {G.Screen.PageOpen}, screen {G.UiScreen}, event {G.PendingStoryEvent:x}, " +
                          $"waits {last.Kind} {last.WaitTicks}, held {G.HeldItem:x}, message '{G.MessageText}', events {string.Join(", ", Events.Skip(Math.Max(0, Events.Count - 8)))}";

        void Is(bool holds, string what) => Assert.That(holds, NUnit.Framework.Is.True, $"{what} ({State()})");

        // ---- pages, conversations, films

        bool Busy => !Ended && (G.Screen.PageOpen || G.UiScreen != WorldClicks.ScreenView && G.UiScreen != MenzoWorldMap.ScreenWorldMap || G.PendingStoryEvent != 0 || last.Kind == RequestKind.WaitInput || !WaitsIn(nameof(MenzoMainLoop.Loop)));

        /// <summary>What stands or waits run to its end: pages clicked away, conversations held (<see cref="Converse"/>), films watched.</summary>
        public void Settle()
        {
            int idle = 0;
            for (int f = 0; f < 60000 && !Ended && idle < 4; f++)
            {
                if (OnTheWorldMap && WaitsIn(nameof(MenzoWorldMap.Run))) return;
                if (!Busy) { idle++; Frames(1); continue; }
                idle = 0;
                if (G.UiScreen == Conversation.ScreenConversation) Converse();
                else Click(ViewCol, ViewRow);
                Frames(1);
            }
            if (!Ended) Is(!Busy, "the play screen comes back");
        }

        const int AnswerCol = 0x40, FieldRow = 100;

        /// <summary>
        /// The conversation that stands held to its end by a player who asks everything once: a click into the picture goes
        /// on after a line; of the answers shown the first that was not given yet is taken,
        /// the right button when none is left. A companion who has to go for a new one is the last that joined.
        /// </summary>
        void Converse()
        {
            var given = new HashSet<int>();
            var d = G.Dialogue;
            int id = d.Id;
            Talks.Add(id);
            for (int guard = 0; G.UiScreen == Conversation.ScreenConversation && !Ended; guard++)
            {
                Is(guard < 40000, $"conversation {id:x} ends");
                if (d.Id != id) { Talks.Add(id = d.Id); given.Clear(); }
                if (WaitsIn(nameof(DialogueScreen.AnswerMenu)))
                {
                    var fresh = Enumerable.Range(0, d.AnswerCount).Where(i => !given.Contains(d.Answers[i].TextId)).ToList();
                    if (fresh.Count == 0) Click(ViewCol, FieldRow, buttons: Mouse.ButtonRight);
                    else
                    {
                        int k = fresh[0];
                        int text = d.Answers[k].TextId, pc = d.Pc, said = Events.Count;
                        Click(AnswerCol, Enumerable.Range(0, 400).First(row => DialogueScreen.SlotAt(G, row, AnswerCol) == k) + 4);
                        // While the figure moves by itself no button is looked at: what matters is whether the script went on.
                        for (int t = 0; t < 200 && G.UiScreen == Conversation.ScreenConversation && Events.Count == said && !WaitsIn(nameof(DialogueScreen.AnswerMenu)); t++) Advance(1);
                        if (d.Pc != pc || Events.Count != said || G.UiScreen != Conversation.ScreenConversation) given.Add(text);
                    }
                }
                else if (WaitsIn(nameof(DialogueScreen.ChooseMemberToDrop))) Click(G.DialogueLayout.PortraitCols[Leaver()] + 10, G.DialogueLayout.PortraitRow + 10);
                else Click(ViewCol, FieldRow);
                Advance(1);
            }
        }

        /// <summary>Whether what waits for the player now is the sequence <paramref name="method"/> itself, not one it runs.</summary>
        bool WaitsIn(string method) => Sequences.Peek().GetType().Name.Contains("<" + method + ">");

        Stack<IEnumerator<Request>> Sequences =>
            (Stack<IEnumerator<Request>>)typeof(SequenceRunner).GetField("stack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(runner);

        int Leaver() => Math.Max(0, Array.FindLastIndex(G.Party, c => c != null && (c.Status & (MenzoSight.StatusCompanion | ItemRules.StatusGone)) == MenzoSight.StatusCompanion));

        // ---- places

        static readonly (int X, int Y)[] Ahead = { (0, 1), (-1, 0), (0, -1), (1, 0) };      // the facings 0, 90, 180, 270

        /// <summary>The cell a record's face looks at (<see cref="CellRecord.Face"/>).</summary>
        static readonly (int X, int Y)[] Sides = { (-1, 0), (0, 1), (1, 0), (0, -1) };

        bool OnTheMap(int x, int y) => x >= 0 && y >= 0 && x < G.Here.Data.Width && y < G.Here.Data.Height;

        static int Middle(int cell) => cell << 16 | PartyMotion.CellCentre;

        bool Free(int x, int y)
        {
            if (!OnTheMap(x, y)) return false;
            var on = G.Here.Objects.Find(x, y);
            if (on != null && on.Kind != 0 && on.Kind != CellObjects.KindDoor && on.Enabled) return false;
            return TestWorld.CanStandAt(G, Middle(y), Middle(x), PartyMotion.MoverProbe) != 0;
        }

        /// <summary>The party put into a cell of the current level, without what a step onto it starts.</summary>
        public void Put(int x, int y, int facing)
        {
            Is(WayTo(x, y), $"a way leads to ({x}, {y})");
            G.PartyX = Middle(x);
            G.PartyY = Middle(y);
            G.SetFacing(facing);
            G.Motion.LastCol = x;
            G.Motion.LastRow = y;
            put = (G.Level, y * G.Here.Data.Width + x);
            Frames(2);
        }

        (int level, int cell) put = (-1, 0);

        /// <summary>The places (level, cell) the party has stood on, by the game's own doing or on a way found before.</summary>
        readonly HashSet<(int level, int cell)> stood = new HashSet<(int level, int cell)>();
        /// <summary>Those of them the game itself brought it to: by a step, an exit, a scene, the world map.</summary>
        readonly HashSet<(int level, int cell)> brought = new HashSet<(int level, int cell)>();
        /// <summary>The levels as the game ships them, for those the party has not been to yet.</summary>
        readonly Dictionary<int, LevelState> shipped = new Dictionary<int, LevelState>();

        LevelState LevelOf(int level) =>
            G.Levels.TryGetValue(level, out var here) || shipped.TryGetValue(level, out here) ? here : shipped[level] = new LevelState(level, G.LevelSource(level), G.Numbers.Groups);

        /// <summary>Whether a way leads to cell (x, y) of the current level (<see cref="Ways"/>), past the fixtures too.</summary>
        bool WayTo(int x, int y)
        {
            var goal = (G.Level, y * G.Here.Data.Width + x);
            if (!Ways().Contains(goal) || !PastTheFixtures().Contains(goal)) return false;
            stood.Add(goal);
            return true;
        }

        /// <summary>The potion that leads through webs (<see cref="MenzoHeight.OpenWalls"/>); two spells do the same.</summary>
        const int WebPotion = 0x156;

        /// <summary>The scene that opens a gate, and the wall type of the gate's leaves (MenzoView.StartGate).</summary>
        const int GateScene = 0x1d, GateLeaf = 0x18;

        HashSet<(int level, int cell)> ways;
        (int, int, int, int, int) waysAsOf;

        /// <summary>
        /// The places a way leads to from where the party has been: over open cells and through exits, also of other levels,
        /// through doors that open by a click, and through what a switch opens whose face looks at the way, a marker on the way
        /// or a lock whose key the party has or finds there, each only while it is on or once a script has switched it on. What a
        /// script does is read from its list, not played, and what it takes back later is not looked at;
        /// that exits, doors and switches work at all is what the steps of the playthrough and the world's own tests show.
        /// </summary>
        HashSet<(int level, int cell)> Ways()
        {
            var here0 = (G.Level, (G.PartyY >> 16) * G.Here.Data.Width + (G.PartyX >> 16));
            stood.Add(here0);
            if (here0 != put) brought.Add(here0);
            var now = (G.Level, stood.Count, Events.Count, G.WallsChanged, G.Party.Sum(c => c?.Items.Sum(i => i + 1) ?? 0) + G.HeldItem);
            if (ways != null && now == waysAsOf) return ways;
            waysAsOf = now;
            var levels = new Dictionary<int, LevelState>();
            LevelState At(int level) => levels.TryGetValue(level, out var l) ? l : levels[level] = LevelOf(level);
            var reached = new HashSet<(int level, int cell)>(stood);
            var opened = new HashSet<(int level, int cell)>();      // doors
            var gone = new HashSet<(int level, int cell)>();        // walls
            var on = new HashSet<(int level, int cell)>();          // records a script switches on
            var off = new HashSet<(int level, int cell)>();         // records a script switches off: over such an exit the party walks
            var used = new HashSet<CellRecord>();
            var keys = new HashSet<int>();
            bool webs = Has(WebPotion);
            bool Open(int level, int c)
            {
                var lv = At(level).Data;
                int word = lv.WordAt(c);
                if ((word & 0x1000) == 0 && Array.IndexOf(G.Numbers.PassableOnlyLevels, level) >= 0) return false;
                if (opened.Contains((level, c)) || gone.Contains((level, c))) return true;
                var door = At(level).Objects.DoorAt(c % lv.Width, c / lv.Width);
                if ((word & 0x80) != 0 && door != null) return door.Arg6 == 0 || door.Enabled && !door.Locked;
                return (word & 0x3f) == 0 || (word & 0x800) != 0 || webs && Array.IndexOf(MenzoHeight.OpenWalls, (level, word & 0x3f)) >= 0;
            }
            bool On(int level, CellRecord r) => r.Enabled || on.Contains((level, r.Y * At(level).Data.Width + r.X));
            bool Near(int level, int c) => reached.Contains((level, c)) || Ahead.Any(a => reached.Contains((level, c + a.Y * At(level).Data.Width + a.X)));
            bool Faces(int level, CellRecord r)
            {
                var (dx, dy) = Sides[r.Face];
                return reached.Contains((level, (r.Y + dy) * At(level).Data.Width + r.X + dx));
            }
            for (bool more = true; more;)
            {
                more = false;
                var open = new Queue<(int level, int cell)>(reached);
                while (open.Count > 0)
                {
                    var (level, c) = open.Dequeue();
                    var here = At(level);
                    int w = here.Data.Width;
                    foreach (var (dx, dy) in Ahead)
                    {
                        int col = c % w + dx, row = c / w + dy;
                        if (col < 0 || row < 0 || col >= w || row >= here.Data.Height) continue;
                        var next = (level, cell: row * w + col);
                        if (reached.Contains(next)) continue;
                        var exit = here.Objects.Find(col, row);
                        if (here.Objects.IsExit(exit) && On(level, exit))
                        {
                            var to = ExitDestination.Of(exit, here.Data.Layout.ExitTarget);
                            if (to.Level != WorldMap)
                            {
                                var arrival = (to.Level, to.Y * At(to.Level).Data.Width + to.X);
                                if (reached.Add(arrival)) open.Enqueue(arrival);
                            }
                            if (!off.Contains(next)) continue;
                        }
                        if (!Open(level, next.cell)) continue;
                        reached.Add(next);
                        open.Enqueue(next);
                    }
                }
                if (!webs && keys.Contains(WebPotion)) webs = more = true;
                foreach (var (level, here) in levels.ToList())
                {
                    int w = here.Data.Width;
                    foreach (var item in here.FloorItems)
                        if (Near(level, (item.Row >> 16) * w + (item.Col >> 16))) more |= keys.Add(item.Type);
                    foreach (var m in here.Monsters)     // what a figure carries falls with it
                        if (m.Walk != null && Near(level, (m.Row >> 16) * w + (m.Col >> 16)))
                            foreach (int item in m.Walk.Carried) if (item != -1) more |= keys.Add(item);
                    if (!G.Levels.ContainsKey(level))
                        foreach (var item in here.Data.ItemSpawns)
                            if (Near(level, item.Y * w + item.X)) more |= keys.Add(item.Type);
                    foreach (var r in here.Data.Records)
                    {
                        int c = r.Y * w + r.X;
                        if (used.Contains(r) || !On(level, r)) continue;
                        if (!(r.Kind == CellObjects.KindMarker ? reached.Contains((level, c))
                            : r.Kind == CellObjects.KindSwitch ? Faces(level, r)
                            : r.Kind == CellObjects.KindLock && (Has(r.Arg6) || keys.Contains(r.Arg6)) && Faces(level, r))) continue;
                        used.Add(r);
                        foreach (int list in new[] { r.Trigger, r.Kind == CellObjects.KindMarker ? r.Trigger2 : -1 })
                            foreach (var a in list < 0 ? Array.Empty<TriggerAction>() : here.Data.TriggerLists[list].Actions)
                            {
                                var cell = (level, a.Y * w + a.X);
                                bool door = here.Objects.DoorAt(a.X, a.Y) != null;
                                if (door && (a.Operation == 0 || a.Operation == 2)) more |= opened.Add(cell);
                                else if (a.Operation == 0) more |= on.Add(cell);
                                else if (a.Operation == 1 && !door) more |= off.Add(cell);
                                else if (a.Operation == 4 && a.Argument == 0) more |= gone.Add(cell);
                                else if (a.Operation == 11 && a.Argument == GateScene)
                                    for (int gate = 0; gate < here.Data.Cells.Length; gate++)
                                        if (here.Data.Cells[gate].WallType == GateLeaf) more |= gone.Add((level, gate));
                            }
                    }
                }
            }
            return ways = reached;
        }

        HashSet<(int level, int cell)> past, pastWays;
        bool pastFlying;

        /// <summary>
        /// The places the ways (<see cref="Ways"/>) lead to past the fixtures (<see cref="PartyMotion.FixtureBlocks"/>) from
        /// where the game brought the party: its middle goes over eight places a cell side, where the box round it touches only
        /// cells of the ways or an exit (PartyMotion.CanStandAt) and the middle lies in no fixture's square. A party that flies
        /// goes on the floor or as high as it gets, whichever is free at a place.
        /// </summary>
        HashSet<(int level, int cell)> PastTheFixtures()
        {
            const int step = 0x2000, side = 8, box = 0x5800;
            var cells = Ways();
            if (past != null && brought.IsSubsetOf(past) && pastFlying == MenzoHeight.Flying(G) && (pastWays == cells || pastWays.SetEquals(cells))) return past;
            pastWays = cells;
            past = new HashSet<(int level, int cell)>();
            pastFlying = MenzoHeight.Flying(G);
            int height = G.PartyHeight;
            var levels = new Dictionary<int, (LevelState here, bool[] ways, bool[] places)>();      // places: blocked by a fixture or gone over
            (LevelState here, bool[] ways, bool[] places) Of(int level)
            {
                if (levels.TryGetValue(level, out var known)) return known;
                var here = LevelOf(level);
                int cols = here.Data.Width, w = cols * side, h = here.Data.Height * side;
                var ways = new bool[cols * here.Data.Height];
                for (int cell = 0; cell < ways.Length; cell++) ways[cell] = cells.Contains((level, cell));
                bool rises = pastFlying && here.Data.Header.TwoRowsFlag == 0;
                bool[] places = new bool[w * h], above = new bool[w * h];
                // A level the party has not been to has its fixtures in its data only: those that hang are over its head.
                var fixtures = G.Levels.ContainsKey(level)
                    ? here.Fixtures.Select(f => ((int)f.Type, f.Col, f.Row, f.Raise))
                    : here.Data.ObjectSpawns.Where(f => G.DrawTables.FixtureTypes[f.Type].HeightOffset != G.Numbers.HangingOffset)
                                            .Select(f => ((int)f.Type, f.X << 16 | f.XFraction, f.Y << 16 | f.YFraction, 0));
                foreach (var (type, col, row, raise) in fixtures)
                {
                    int radius = type < G.FixtureRadius.Length ? G.FixtureRadius[type] & 0xFFFF : 0;
                    if (radius <= 1) continue;
                    foreach (var (at, blocked) in new[] { (MenzoHeight.Floor, places), (MenzoHeight.Highest, above) })
                    {
                        G.PartyHeight = at;
                        if (!PartyMotion.SharesHeight(G, raise, G.FixtureHeight[type])) continue;
                        for (int y = Math.Max(0, (row - radius + step - 1) / step); y < h && y * step <= row + radius; y++)
                            for (int x = Math.Max(0, (col - radius + step - 1) / step); x < w && x * step <= col + radius; x++) blocked[y * w + x] = true;
                    }
                }
                if (rises) for (int at = 0; at < places.Length; at++) places[at] &= above[at];
                return levels[level] = (here, ways, places);
            }
            var open = new Queue<(int level, int x, int y)>();
            void Start(int level, int cell)
            {
                if (!cells.Contains((level, cell)) || !past.Add((level, cell))) return;
                int cols = LevelOf(level).Data.Width;
                open.Enqueue((level, cell % cols * side + side / 2, cell / cols * side + side / 2));
            }
            foreach (var (level, cell) in brought) Start(level, cell);
            while (open.Count > 0)
            {
                var (level, x, y) = open.Dequeue();
                var (here, ways, places) = Of(level);
                int cols = here.Data.Width, rows = here.Data.Height;
                foreach (var (dx, dy) in Ahead)
                {
                    int px = x + dx, py = y + dy, at = py * cols * side + px;
                    if (px < 0 || py < 0 || px >= cols * side || py >= rows * side || places[at]) continue;
                    bool free = true;
                    for (int col = px * step - box >> 16; col <= px * step + box >> 16; col++)
                        for (int row = py * step - box >> 16; row <= py * step + box >> 16; row++)
                        {
                            if (col >= 0 && row >= 0 && col < cols && row < rows && ways[row * cols + col]) continue;
                            free = false;
                            var exit = here.Objects.Find(col, row);
                            if (!here.Objects.IsExit(exit)) continue;
                            var to = ExitDestination.Of(exit, here.Data.Layout.ExitTarget);
                            if (to.Level != WorldMap) Start(to.Level, to.Y * LevelOf(to.Level).Data.Width + to.X);
                        }
                    if (!free) continue;
                    places[at] = true;
                    past.Add((level, py / side * cols + px / side));
                    open.Enqueue((level, px, py));
                }
            }
            G.PartyHeight = height;
            return past;
        }

        /// <summary>The party put near cell (x, y), at most two cells off, so that <paramref name="seen"/> holds; false when no place does.</summary>
        bool Near(int x, int y, Func<bool> seen)
        {
            foreach (int far in new[] { 1, 2, 0 })
                for (int k = 0; k < 4; k++)
                {
                    int c = x - far * Ahead[k].X, r = y - far * Ahead[k].Y;
                    if (!Free(c, r) || !WayTo(c, r)) continue;
                    Put(c, r, 90 * k);
                    if (Busy) Settle();
                    if ((G.PartyX >> 16, G.PartyY >> 16) == (c, r) && seen()) return true;
                }
            return false;
        }

        /// <summary>
        /// A step onto cell (x, y) from one beside it by the arrow key; what the cell starts runs to its end. The party is put
        /// onto a cell that starts nothing; where there is none beside (x, y) it steps onto one that does something first. False without a way.
        /// </summary>
        public bool TryStep(int x, int y, int before = 3)
        {
            for (int k = 0; k < 4; k++)
            {
                int c = x - Ahead[k].X, r = y - Ahead[k].Y;
                if (!Free(c, r) || !WayTo(c, r)) continue;
                Put(c, r, 90 * k);
                if (Forward(x, y)) return true;
            }
            for (int k = 0; k < 4 && before > 0; k++)
            {
                int c = x - Ahead[k].X, r = y - Ahead[k].Y, level = G.Level;
                if (!OnTheMap(c, r) || TestWorld.CanStandAt(G, Middle(r), Middle(c), PartyMotion.MoverProbe) == 0 || G.Here.Objects.Find(c, r)?.Kind == CellObjects.KindTeleporter) continue;
                if (!TryStep(c, r, before - 1)) continue;
                if (G.Level != level) return true;
                G.SetFacing(90 * k);
                if (Forward(x, y)) return true;
            }
            return false;
        }

        // The arrow key held until the party stands on (x, y), is taken elsewhere or something starts.
        bool Forward(int x, int y)
        {
            int level = G.Level, mark = Events.Count;
            bool There() => G.Level != level || (G.PartyX >> 16, G.PartyY >> 16) == (x, y) || Scene(mark) || G.WorldMapPending || OnTheWorldMap;
            Advance(0, InputEvent.KeyDown(Keyboard.ScanUp));
            for (int i = 0; i < 60 && !Ended && !There() && !Busy; i++) Frames(1);
            Advance(0, InputEvent.KeyUp(Keyboard.ScanUp));
            bool there = There() || Busy;
            Settle();
            return there;
        }

        const int JumpItem = 0x147, JumpSpell = 0x7d;

        /// <summary>From cell (x, y) in direction <paramref name="facing"/> over what stands in the way to cell (toX, toY): a jump, which an item gives for as long as the party stays in the level. It is cast on the state, the panel has its own tests.</summary>
        public void Jump(int x, int y, int facing, int toX, int toY)
        {
            if (G.Party[0].MageSpells[JumpSpell] != 0x11)
            {
                if (!Has(JumpItem)) Take(JumpItem);
                Use(JumpItem);
                Is(G.Party[0].MageSpells[JumpSpell] == 0x11, "the party can jump");
            }
            Put(x, y, facing);
            Sequences.Push(G.CastSpell(G, JumpSpell, 0, new Out<int>()).GetEnumerator());
            for (int f = 0; f < 40; f++) Frames(1);
            Settle();
            Is((G.PartyX >> 16, G.PartyY >> 16) == (toX, toY), $"the jump leads to ({toX}, {toY})");
        }

        /// <summary>
        /// The party runs from cell (x, y) in direction <paramref name="facing"/> to cell (toX, toY) past a fixture that fills the
        /// way: as in the original only the end of a frame's step is tested, and at full speed a step is longer than the
        /// fixture's square. Each try begins elsewhere in the cell, turned a little differently.
        /// </summary>
        public void RunPast(int x, int y, int facing, int toX, int toY)
        {
            var random = new Random(7);
            bool There() => (G.PartyX >> 16, G.PartyY >> 16) == (toX, toY);
            for (int tries = 0; tries < 20 && !There(); tries++)
            {
                Put(x, y, facing);
                if (Busy) Settle();
                G.PartyX = Middle(x) - 0x2800 + random.Next(0x5000);
                G.PartyY = Middle(y) - 0x2800 + random.Next(0x5000);
                G.SetFacing(facing - 15 + random.Next(31));
                for (int press = 0; press < 40 && !There(); press++)
                {
                    Advance(0, InputEvent.KeyDown(Keyboard.ScanUp));
                    for (int f = 1 + random.Next(18); f > 0 && !There(); f--) Frames(1);
                    Advance(0, InputEvent.KeyUp(Keyboard.ScanUp));
                    for (int f = 0; f < 12 && !There(); f++) Frames(1);
                }
            }
            Is(There(), $"the party gets through to ({toX}, {toY})");
        }

        /// <summary>Whether film or scene <paramref name="number"/> ran.</summary>
        public bool Shown(int number) => Events.Any(e => e.Kind == GameEventKind.Scene && e.Value == number);

        bool Scene(int mark) => Events.Skip(mark).Any(e => e.Kind == GameEventKind.Scene);

        public void Step(int x, int y) => Is(TryStep(x, y), $"the party steps onto ({x}, {y})");

        /// <summary>The way out of the current level into <paramref name="level"/>, by the exit on cell (x, y) or the first that lets the party through.</summary>
        public void Leave(int level, int x = -1, int y = -1)
        {
            int from = G.Level;
            var exits = G.Here.Data.Records.Where(r => r.Kind == CellObjects.KindTeleporter && r.Enabled && ExitDestination.Of(r, G.Here.Data.Layout.ExitTarget).Level == level && (x < 0 || (r.X, r.Y) == (x, y))).ToList();
            foreach (int before in new[] { 0, 3 })
                foreach (var r in exits)
                    if (TryStep(r.X, r.Y, before) && G.Level != from || OnTheWorldMap) return;
            Is(false, $"an exit leads from level {from:x} to {level:x}: " + string.Join(" ", exits.Select(r => $"({r.X}, {r.Y})")));
        }

        // ---- figures, items, fixtures

        public int Figure(int type) => G.Here.Monsters.FindIndex(m => m.Type == type && !m.Absent && !m.Dead);

        /// <summary>The figure of type <paramref name="type"/> clicked from beside it, and the conversation it starts held.</summary>
        public void Talk(int type)
        {
            int i = Figure(type), talks = Talks.Count;
            Is(i >= 0, $"figure {type:x} is there");
            var m = G.Here.Monsters[i];
            Is(Near(m.Col >> 16, m.Row >> 16, () => G.DrawList.ScaleOf(SpriteKind.Monster, i) >= G.Clicks.ClickMinScale), $"figure {type:x} at ({m.Col >> 16}, {m.Row >> 16}) is near enough to click");
            Click(ViewCol, ViewRow, WorldClicks.SightFigure, i);
            for (int f = 0; f < 60 && G.UiScreen != Conversation.ScreenConversation && !Busy; f++) Frames(1);
            Settle();
            Is(Talks.Count > talks, $"figure {type:x} talks");
            Stow();
        }

        // The hands of those who can act that hold a weapon or nothing.
        IEnumerable<(int Member, int Hand)> Armed() =>
            from m in Enumerable.Range(0, GameState.PartySize)
            from h in new[] { 0, 1 }
            where G.Party[m] != null && (G.Party[m].Status & ItemRules.StatusGone) == 0 && (G.Party[m].Items[PartyInventory.SlotHand0 + h] is int item && (item == -1 || ItemRules.IsWeapon(G, item))) && HandRules.Usable(G, m, h)
            select (m, h);

        // What a hand holds that is no weapon goes into the pack.
        void FreeHands()
        {
            for (int m = 0; m < GameState.PartySize; m++)
                for (int h = PartyInventory.SlotHand0; h <= PartyInventory.SlotHand0 + 1; h++)
                {
                    var c = G.Party[m];
                    if (c == null || (c.Status & ItemRules.StatusGone) != 0 || c.Items[h] == -1 || ItemRules.IsWeapon(G, c.Items[h])) continue;
                    int k = Array.FindIndex(c.Items, 0, PartyInventory.PackSlots, i => i == -1);
                    if (k < 0) continue;
                    int flag = PartyInventory.SlotIdentified(G, m, h);
                    PartyInventory.SlotStore(G, m, k, c.Items[h], flag);
                    PartyInventory.SlotStore(G, m, h, -1, 0);
                }
        }

        /// <summary>The figure of type <paramref name="type"/> falls: its hit points are 1 before each blow.</summary>
        public void StrikeDown(int type) => StrikeDown(type, Figure(type));

        /// <summary>As above, the figure of that type that carries item <paramref name="item"/>, which is then taken up from the floor.</summary>
        public void TakeFrom(int type, int item)
        {
            StrikeDown(type, G.Here.Monsters.FindIndex(m => m.Type == type && !m.Absent && !m.Dead && m.Walk != null && m.Walk.Carried.Contains(item)));
            Take(item);
        }

        void StrikeDown(int type, int i)
        {
            Is(i >= 0, $"figure {type:x} is there");
            var m = G.Here.Monsters[i];
            FreeHands();
            for (int k = 0; k < 200 && !m.Dead && !m.Absent && m.Type == type && !Ended; k++)
            {
                if (G.DrawList.ScaleOf(SpriteKind.Monster, i) < DrawList.AttackMinScale) Near(m.Col >> 16, m.Row >> 16, () => G.DrawList.ScaleOf(SpriteKind.Monster, i) >= DrawList.AttackMinScale);
                if (m.Hp > 1) m.Hp = 1;
                foreach (var (member, hand) in Armed()) Click(HandCols[member * 2 + hand] + 5, HandRows[member] + 10);
                Frames(6);
                if (Busy) Settle();
            }
            Is(Ended || m.Dead || m.Absent || m.Type != type, $"figure {type:x} is struck down");
            Settle();
        }

        public bool Has(int item) => PartyInventory.HasItem(G, item) || G.HeldItem == item;
        public int Count(int item) => PartyInventory.CountItem(G, item) + (G.HeldItem == item ? 1 : 0);
        public bool Flag(int flag) => G.TestQuestFlag(flag) != 0;

        /// <summary>The first floor item of type <paramref name="type"/> a way leads to clicked from beside it, and put into a pack.</summary>
        public void Take(int type)
        {
            var items = G.Here.FloorItems.Where(f => f.Type == type).ToList();
            int i = -1;
            Is(items.Any(f => Near(f.Col >> 16, f.Row >> 16, () => (i = G.Here.FloorItems.IndexOf(f)) >= 0 && G.DrawList.ScaleOf(SpriteKind.FloorItem, i) >= G.Clicks.ClickMinScale)),
               $"an item {type:x} is near enough to click: " + string.Join(" ", items.Select(f => $"({f.Col >> 16}, {f.Row >> 16})")));
            Click(ViewCol, ViewRow, WorldClicks.SightFloorItem, i, Mouse.ButtonRight);
            Frames(2);
            Is(G.HeldItem == type || Busy, $"item {type:x} is taken up");
            Settle();
            Stow();
        }

        /// <summary>Container <paramref name="type"/> taken up and item <paramref name="item"/> out of it, the latter on the state: the inventory has its own tests.</summary>
        public void TakeOutOf(int type, int item)
        {
            Take(type);
            var box = G.Containers.FirstOrDefault(c => c != null && c.Slots.Contains(item));
            Is(box != null, $"item {item:x} is in a container");
            box.Slots[Array.IndexOf(box.Slots, item)] = -1;
            G.SetHeldItem(item, 1);
            Stow();
        }

        /// <summary>The items the story asks for later; anything else in a pack makes room for them.</summary>
        public readonly HashSet<int> Keep = new HashSet<int>();

        /// <summary>The item on the cursor into a pack, on the state: the inventory has its own tests.</summary>
        public void Stow()
        {
            if (G.HeldItem == -1) return;
            foreach (bool replace in new[] { false, true })
                foreach (var (c, m) in G.Party.Select((c, m) => (c, m)))
                {
                    if (c == null || (c.Status & (ItemRules.StatusGone | MenzoSight.StatusCompanion)) != 0) continue;
                    for (int k = 0; k < PartyInventory.PackSlots; k++)
                    {
                        if (c.Items[k] != -1 && (!replace || Keep.Contains(c.Items[k]))) continue;
                        PartyInventory.SlotStore(G, m, k, G.HeldItem, G.HeldFlag);
                        G.SetHeldItem(-1, 0);
                        return;
                    }
                }
            Is(false, "a pack has room");
        }

        static readonly int[] HandCols = { 4, 36, 57, 89, 215, 247, 268, 300 }, HandRows = { 276, 265, 265, 276 };

        /// <summary>Item <paramref name="item"/> of the party used from a hand by a click; it is put there on the state.</summary>
        public void Use(int item)
        {
            Is(Has(item), $"item {item:x} is with the party");
            Stow();
            var (member, slot) = (from m in Enumerable.Range(0, GameState.PartySize)
                                  let c = G.Party[m]
                                  where c != null && (c.Status & ItemRules.StatusGone) == 0
                                  from k in Enumerable.Range(0, c.Items.Length)
                                  where c.Items[k] == item
                                  select (m, k)).First();
            int hand = PartyInventory.SlotHand0;
            if (slot != hand && slot != hand + 1)
            {
                int old = G.Party[member].Items[hand], known = PartyInventory.SlotIdentified(G, member, hand);
                int flag = PartyInventory.SlotIdentified(G, member, slot);
                PartyInventory.SlotStore(G, member, hand, item, flag);
                PartyInventory.SlotStore(G, member, slot, old, known);
            }
            else hand = slot;
            int h = hand - PartyInventory.SlotHand0;
            for (int f = 0; f < 400 && !HandRules.Usable(G, member, h); f++) Frames(1);
            Click(HandCols[member * 2 + h] + 5, HandRows[member] + 10);
            Frames(2);
            Settle();
        }

        /// <summary>The party put where a fixture of type <paramref name="type"/> is in sight.</summary>
        public void StandBeforeFixture(int type)
        {
            int i = G.Here.Fixtures.FindIndex(f => f.Type == type);
            Is(i >= 0, $"fixture {type:x} is here");
            var f = G.Here.Fixtures[i];
            Is(Near(f.Col >> 16, f.Row >> 16, () => G.DrawList.ScaleOf(SpriteKind.Fixture, i) >= G.Clicks.ClickMinScale), $"fixture {type:x} at ({f.Col >> 16}, {f.Row >> 16}) is in sight");
        }

        /// <summary>The party on cell (x, y), to which a way leads, turned to <paramref name="facing"/>; what waits there runs.</summary>
        public void Stand(int x, int y, int facing)
        {
            Put(x, y, facing);
            Settle();
        }

        /// <summary>A click on the wall in cell (x, y), a picture's or a switch's, until something starts; what it starts runs to its end.</summary>
        public void ClickWall(int x, int y)
        {
            int cell = y * G.Here.Data.Width + x;
            Is(Near(x, y, () =>
            {
                for (int row = MovePanel.ViewRow0 + 8; row < WorldClicks.DropRow; row += 12)
                    for (int col = 0; col < G.Rays.Columns.Length; col += 12)
                    {
                        if (G.Rays.Columns[col].Cell != cell) continue;
                        Click(col + WorldClicks.ViewColumn0, row);
                        Frames(1);
                        if (Busy) return true;
                    }
                return false;
            }), $"the wall ({x}, {y}) answers a click");
            Settle();
        }

        /// <summary>The party walks against the fixture of type <paramref name="type"/>; what that starts runs to its end.</summary>
        public void WalkInto(int type)
        {
            StandBeforeFixture(type);
            int level = G.Level, mark = Events.Count;
            Advance(0, InputEvent.KeyDown(Keyboard.ScanUp));
            for (int i = 0; i < 90 && !Ended && G.Level == level && !Scene(mark) && !Busy; i++) Frames(1);
            Advance(0, InputEvent.KeyUp(Keyboard.ScanUp));
            Settle();
        }

        /// <summary>Everything that is kept (<see cref="Keep"/>) taken up from this level's floor.</summary>
        public void TakeAll()
        {
            for (int n = 0, i; n < 60 && (i = G.Here.FloorItems.FindIndex(f => Keep.Contains(f.Type))) >= 0; n++) Take(G.Here.FloorItems[i].Type);
        }

        const int FirstBurning = 0x33, LastBurning = 0x3e, NearHeight = 0xc0;

        static bool Burns(int picture) => picture >= 90 && picture % 5 != 4;

        /// <summary>The party put before a burning wall; false when none burns any more.</summary>
        public bool StandBeforeFlames()
        {
            var lv = G.Here.Data;
            for (int y = 0; y < lv.Height; y++)
                for (int x = 0; x < lv.Width; x++)
                {
                    int cell = y * lv.Width + x, type = lv.At(x, y).WallType;
                    if (type < FirstBurning || type > LastBurning || !Array.Exists(lv.Header.WallTypes[type].Faces, f => Burns(f.LowerLeft) || Burns(f.LowerRight) || Burns(f.UpperLeft) || Burns(f.UpperRight))) continue;
                    if (Near(x, y, () => Array.Exists(G.Rays.Columns, c => c.Cell == cell && c.Height >= NearHeight))) return true;
                }
            return false;
        }

        // ---- the world map

        public bool OnTheWorldMap => G.UiScreen == MenzoWorldMap.ScreenWorldMap;

        /// <summary>A place of the world map clicked; <paramref name="arrives"/>: the party goes there.</summary>
        public void Travel(int col, int row, bool arrives = true)
        {
            Is(OnTheWorldMap, "the world map is up");
            Advance(3 * SpellBookScreen.FadeTicks, InputEvent.Pointer(0, col, row));     // the map fades in first
            int mark = Events.Count;
            Click(col, row);
            for (int f = 0; f < 400 && OnTheWorldMap && !Scene(mark); f++) Frames(1);
            Settle();
            Is(OnTheWorldMap != arrives, arrives ? "the party arrives" : "the world map is up again");
        }
    }
}
