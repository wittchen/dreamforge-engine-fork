// SPDX-License-Identifier: GPL-3.0-only
// The search behind StrahdWaysTests: which cells of the levels the party can come to on foot, from where the opening
// leaves it. It has no movement rules of its own. A place is free when the game's collision test says so for the party
// (PartyMotion.CanStandAt, which also takes an exit, a mirror or a moving fixture); a door, a switch and a lock are used
// by a click of the game (WorldClicks.Click) from a place already reached, a lock only with a key already found; a
// floor marker runs its script (TriggerScripts) before the search goes past it; an item, a figure or a fixture counts as
// usable when the draw list shows it near enough to click from a place already reached. What the story does (a figure
// that takes an item and opens a wall) is not played: StrahdWaysTests names each such step, with what must be reached first.
// While it searches, the set of places only grows: a door shut again later does not take back what was reached while it stood
// open, and a door or wall opened from afar counts only when a way leads from the switch or marker to it as the level then
// stands, past no marker that would shut it. At the end KeepWhatStaysInReach drops every place that cannot be walked to
// from the start as all levels stand then, so what the tests ask does not lean on doors that were open at different times.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;

namespace DreamForge.Tests.Playthrough
{
    public sealed class StrahdWays
    {
        /// <summary>
        /// Places in a cell: a quarter of a cell apart where a fixture or a figure stands about (one may get past beside the
        /// middle), else only its middle, since there only walls count and the middle is where they block last.
        /// </summary>
        const int Grid = 4, Places = Grid * Grid, Middle = 2 * Grid + 2, PlaceShift = 14;
        /// <summary>Half the side of the box the collision test puts round a point (PartyMotion.CanStandAt).</summary>
        const int BoxHalf = 0x5800;
        /// <summary>The map bits of a wall: its type, a passable one (exit, door, switch), an illusion.</summary>
        const int WallType = 0x3f, Passable = 0x1000, Illusion = 0x800;
        const int StoryOperation = 11;
        /// <summary>The figure that blocks the way and takes no harm, the wall that is a figure, and Strahd.</summary>
        const int Gazer = 0xf, LivingWall = 0x21, StrahdHimself = 8;

        static readonly (int col, int row)[] Sides = { (0, 1), (0, -1), (1, 0), (-1, 0) };

        /// <summary>One level as far as the search knows it.</summary>
        sealed class Floor
        {
            public LevelState Here;
            public int Number;
            public bool[] Crowded, Reached, Entered;
            /// <summary>For each reached place the place before it (level * 2^20 + place), for the messages and the walk.</summary>
            public Dictionary<int, long> From = new Dictionary<int, long>();
            public Stack<int> Open = new Stack<int>();
            /// <summary>Steps that were blocked, by the cell they lead into (place * 4 + side), tried again when something changes there.</summary>
            public Dictionary<int, HashSet<int>> Blocked = new Dictionary<int, HashSet<int>>();
            /// <summary>Marked cells reached whose script has yet to run, with the places that wait there.</summary>
            public Dictionary<int, List<int>> Waiting = new Dictionary<int, List<int>>();
            public HashSet<int> MarkersRun = new HashSet<int>();
            /// <summary>Cells opened from afar without a proven way to them yet, with the place they were opened from.</summary>
            public Dictionary<int, int> Unproven = new Dictionary<int, int>();
            /// <summary>What each looked-at thing's surroundings were when last looked at (<see cref="NewView"/>).</summary>
            public Dictionary<(int cell, int what), int> Views = new Dictionary<(int, int), int>();
            /// <summary>Doors, switches and locks used.</summary>
            public HashSet<int> Used = new HashSet<int>();
            /// <summary>The exits taken, by the cell, and where they lead (level * 2^20 + place).</summary>
            public Dictionary<int, long> Exits = new Dictionary<int, long>();
            public int MirrorsTaken;
            /// <summary>Fixtures a step of the story took away, by type and cell.</summary>
            public HashSet<(int type, int cell)> Gone = new HashSet<(int, int)>();
            /// <summary><see cref="SignatureOf"/> when last looked at; whether something was reached or changed since the level's things were last tried.</summary>
            public long Signature;
            public bool Changed;
            public int Width => Here.Data.Width;
        }

        public readonly GameState G;
        readonly SortedDictionary<int, Floor> floors = new SortedDictionary<int, Floor>();
        /// <summary>The items found on the way or given by a step of the story.</summary>
        public readonly HashSet<int> Items = new HashSet<int>();
        /// <summary>What the search did, in order, for the messages.</summary>
        public readonly List<string> Log = new List<string>();
        /// <summary>How often the collision test was asked.</summary>
        public int Asked;

        public StrahdWays(GameState g) { G = g; }

        // ---- the search

        /// <summary>A step of the story the search takes as done once <see cref="Ready"/> holds: <see cref="Why"/> says what the game does there.</summary>
        public sealed class StoryStep
        {
            public string Why;
            public Func<StrahdWays, bool> Ready;
            public Action<StrahdWays> Done;
            public bool Taken;
        }

        /// <summary>From the party's place, until nothing new is reached and no step of the story is ready.</summary>
        public void Search(IReadOnlyList<StoryStep> story)
        {
            Arrive(-1, 0);
            PresenceAgain();
            for (bool more = true; more;)
            {
                Flood();
                more = floors.Values.ToList().Any(UseWhatIsThere) || floors.Values.ToList().Any(f => f.Unproven.Keys.ToList().Any(c => Prove(f, c)));
                if (more) continue;
                foreach (var step in story)
                {
                    if (step.Taken || !step.Ready(this)) continue;
                    step.Taken = more = true;
                    Log.Add($"story: {step.Why}");
                    step.Done(this);
                    PresenceAgain();
                    break;
                }
            }
        }

        void Flood()
        {
            for (bool more = true; more;)
            {
                more = false;
                foreach (var f in floors.Values.ToList())
                {
                    while (f.Open.Count > 0) { more = true; Leave(f, f.Open.Pop()); }
                    if (f.Waiting.Count == 0) continue;
                    more = true;
                    RunMarker(f, f.Waiting.Keys.First());
                }
            }
        }

        /// <summary>From place <paramref name="at"/> to the places beside it.</summary>
        void Leave(Floor f, int at)
        {
            if (Holds(f, at)) return;
            for (int side = 0; side < 4; side++) Step(f, at, side);
        }

        /// <summary>Whether the place waits for the script of its cell's marker.</summary>
        bool Holds(Floor f, int at)
        {
            int cell = at / Places;
            var r = f.Here.Objects.Find(cell % f.Width, cell / f.Width);
            if (r == null || r.Kind != CellObjects.KindMarker || !r.Enabled || f.MarkersRun.Contains(cell)) return false;
            if (!f.Waiting.TryGetValue(cell, out var waiting)) f.Waiting[cell] = waiting = new List<int>();
            waiting.Add(at);
            return true;
        }

        void Step(Floor f, int at, int side)
        {
            if (!Beside(f, at, side, out int to, out int x, out int y) || f.Reached[to]) return;
            int cell = to / Places;
            if (!f.Unproven.ContainsKey(cell))
            {
                bool free = Free(f, at, x, y, out bool moved);
                if (moved)
                {
                    TakenAway(f, at, ExitAt(f, x, y) ?? cell);
                    return;
                }
                if (free)
                {
                    var r = f.Here.Objects.Find(cell % f.Width, cell / f.Width);
                    if (r != null && r.Kind == CellObjects.KindTeleporter) WalkInto(f, at, x, y, cell);
                    else Reach(f, to, Global(f.Number, at));
                    return;
                }
            }
            if (!f.Blocked.TryGetValue(cell, out var steps)) f.Blocked[cell] = steps = new HashSet<int>();
            steps.Add(at * 4 + side);
        }

        static long Global(int level, int at) => (long)level << 20 | (uint)at;

        void Reach(Floor f, int to, long from)
        {
            if (f.Reached[to]) return;
            f.Reached[to] = f.Entered[to / Places] = true;
            f.From[to] = from;
            f.Open.Push(to);
            f.Changed = true;
        }

        /// <summary>The place one step to <paramref name="side"/> of <paramref name="at"/> and the point (16.16) the step asks for; false at the map's edge.</summary>
        static bool Beside(Floor f, int at, int side, out int to, out int x, out int y)
        {
            int cell = at / Places, col = cell % f.Width, row = cell / f.Width, px = at % Places % Grid, py = at % Places / Grid;
            var (dc, dr) = Sides[side];
            to = x = y = 0;
            if (f.Crowded[cell])
            {
                px += dc;
                py += dr;
                if (px >= 0 && px < Grid && py >= 0 && py < Grid)
                {
                    to = cell * Places + py * Grid + px;
                    (x, y) = Point(f, to);
                    return true;
                }
                px = (px + Grid) % Grid;
                py = (py + Grid) % Grid;
            }
            else
            {
                if (dc != 0) px = dc > 0 ? 0 : Grid - 1;
                if (dr != 0) py = dr > 0 ? 0 : Grid - 1;
            }
            col += dc;
            row += dr;
            if (col < 0 || row < 0 || col >= f.Width || row >= f.Here.Data.Height) return false;
            int next = row * f.Width + col;
            // Into a cell where only walls count the way in is asked for; from there the middle is always free.
            bool fromMiddle = !f.Crowded[cell] && !f.Crowded[next];
            to = next * Places + (f.Crowded[next] ? py * Grid + px : Middle);
            x = col << 16 | (fromMiddle ? 2 : px) << PlaceShift;
            y = row << 16 | (fromMiddle ? 2 : py) << PlaceShift;
            return true;
        }

        static (int x, int y) Point(Floor f, int place)
        {
            int cell = place / Places;
            return (cell % f.Width << 16 | place % Places % Grid << PlaceShift, cell / f.Width << 16 | place % Places / Grid << PlaceShift);
        }

        // ---- the game's rules

        /// <summary>The party at place <paramref name="at"/> of a level, as if it had walked there.</summary>
        void Put(Floor f, int at)
        {
            var (x, y) = Point(f, at);
            G.Level = f.Number;
            G.Here = f.Here;
            G.PartyX = G.Motion.PreviousX = x;
            G.PartyY = G.Motion.PreviousY = y;
            G.Motion.LastCol = x >> 16;
            G.Motion.LastRow = y >> 16;
            G.PartyTeleported = false;
        }

        /// <summary>Whether the party, at place <paramref name="at"/>, can stand at the point: the game's own test. <paramref name="moved"/>: it took the party elsewhere.</summary>
        bool Free(Floor f, int at, int x, int y, out bool moved)
        {
            moved = false;
            var lv = f.Here.Data;
            for (int col = x - BoxHalf >> 16; col <= x + BoxHalf >> 16; col++)
                for (int row = y - BoxHalf >> 16; row <= y + BoxHalf >> 16; row++)
                {
                    if (col < 0 || row < 0 || col >= lv.Width || row >= lv.Height) continue;
                    if (f.Exits.ContainsKey(row * lv.Width + col)) return false;      // taken before: whoever comes here is sent on
                    int word = lv.WordAt(row * lv.Width + col);
                    if ((word & WallType) == 0 || (word & (Passable | Illusion)) != 0) continue;
                    int mirror = StrahdMirrors.Kind(G.Here == f.Here ? G : At(f), word & WallType);
                    // A mirror that hurts is a wall; one that carries the party off does so the same from everywhere: once a level is enough.
                    if (mirror == StrahdMirrors.Hurt || mirror != StrahdMirrors.None && f.MirrorsTaken++ > 0) return false;
                }
            Put(f, at);
            Asked++;
            var result = new Out<int>();
            Run(PartyMotion.CanStandAt(G, y, x, PartyMotion.MoverParty, result));
            moved = G.PartyTeleported || G.Level != f.Number || result.Value == -1;
            return result.Value == 1 && !moved;
        }

        /// <summary>The cell of the exit (a teleporter's wall) the box round the point touches.</summary>
        static int? ExitAt(Floor f, int x, int y)
        {
            for (int col = x - BoxHalf >> 16; col <= x + BoxHalf >> 16; col++)
                for (int row = y - BoxHalf >> 16; row <= y + BoxHalf >> 16; row++)
                    if (f.Here.Objects.Find(col, row) is { Kind: CellObjects.KindTeleporter }) return row * f.Width + col;
            return null;
        }

        /// <summary>Where the exit leads that was taken before and that the box round the point touches.</summary>
        static long? TakenExit(Floor f, int x, int y)
        {
            for (int col = x - BoxHalf >> 16; col <= x + BoxHalf >> 16; col++)
                for (int row = y - BoxHalf >> 16; row <= y + BoxHalf >> 16; row++)
                    if (col >= 0 && f.Exits.TryGetValue(row * f.Width + col, out long arrival)) return arrival;
            return null;
        }

        GameState At(Floor f)
        {
            G.Level = f.Number;
            G.Here = f.Here;
            return G;
        }

        /// <summary>The step into an exit on open ground: the game's move.</summary>
        void WalkInto(Floor f, int at, int x, int y, int cell)
        {
            Put(f, at);
            Run(PartyMotion.Move(G, y - G.PartyY, x - G.PartyX));
            var marker = G.Here.Objects.Find(G.PartyX >> 16, G.PartyY >> 16);
            if (marker != null && marker.Kind == CellObjects.KindMarker && marker.Enabled) FloorOf(G.Level).MarkersRun.Add((G.PartyY >> 16) * G.Here.Data.Width + (G.PartyX >> 16));
            TakenAway(f, at, cell);
        }

        void TakenAway(Floor f, int at, int cell)
        {
            f.Exits[cell] = -1;
            f.Entered[cell] = true;
            Log.Add($"level {f.Number:x} ({cell % f.Width}, {cell / f.Width}) leads to level {G.Level:x} ({G.PartyX >> 16}, {G.PartyY >> 16})");
            f.Exits[cell] = Arrive(f.Number, at);
        }

        /// <summary>The party stands where the game has put it; <paramref name="level"/> and <paramref name="at"/> are where it came from.</summary>
        public long Arrive(int level, int at)
        {
            var f = FloorOf(G.Level);
            DispatchStory();
            int cell = (G.PartyY >> 16) * f.Width + (G.PartyX >> 16);
            Reach(f, cell * Places + Middle, level < 0 ? -1 : Global(level, at));
            Refresh(f);
            return Global(f.Number, cell * Places + Middle);
        }

        Floor FloorOf(int level)
        {
            if (floors.TryGetValue(level, out var f)) return f;
            var here = G.Levels[level];
            int cells = here.Data.Width * here.Data.Height;
            floors[level] = f = new Floor { Number = level, Here = here, Crowded = new bool[cells], Reached = new bool[cells * Places], Entered = new bool[cells] };
            foreach (var x in here.Fixtures)
                if (x.Type < G.FixtureRadius.Length && (G.FixtureRadius[x.Type] & 0xffff) > 1) Crowd(f, x, G.FixtureRadius[x.Type] & 0xffff);
            foreach (var m in here.Monsters)
                if (!Falls(m.Type)) Crowd(f, m, G.TypeNumbered(m.Type).Radius + 1000);
            StrikeDown(f);
            f.Signature = SignatureOf(f);
            return f;
        }

        static void Crowd(Floor f, PlacedObject o, int half)
        {
            for (int row = o.Row - half >> 16; row <= o.Row + half >> 16; row++)
                for (int col = o.Col - half >> 16; col <= o.Col + half >> 16; col++)
                    if (col >= 0 && row >= 0 && col < f.Width && row < f.Here.Data.Height) f.Crowded[row * f.Width + col] = true;
        }

        /// <summary>The hostile figures the party can strike down as it goes: not the one that takes no harm, the living wall or Strahd, who are steps of their own.</summary>
        static bool Falls(int type) => StrahdHooks.IsHostileType(type) && type != Gazer && type != LivingWall && type != StrahdHimself;

        /// <summary>
        /// Strikes them down, and clears away the small animals (bats, rats, crows): theirs is a point 1/65 of a cell wide, which a
        /// party walks round but a place exactly there does not.
        /// </summary>
        void StrikeDown(Floor f)
        {
            foreach (var m in f.Here.Monsters)
                if (Falls(m.Type)) { m.Hp = 0; m.Absent = true; }
                else if (G.TypeNumbered(m.Type).Radius <= 1) m.Absent = true;
        }

        /// <summary>What besides walls and doors decides where the party can stand: which figures are there, which fixtures, and their frames.</summary>
        static long SignatureOf(Floor f)
        {
            long s = f.Here.Fixtures.Count;
            foreach (var m in f.Here.Monsters) s = s * 31 + (m.Absent ? 1 : 0);
            foreach (var x in f.Here.Fixtures) s = s * 31 + x.Frame;
            return s;
        }

        /// <summary>After an arrival or a step of the story: the hostile figures that came are struck down, and blocked steps are tried again when a figure or fixture changed.</summary>
        void Refresh(Floor f)
        {
            StrikeDown(f);
            long now = SignatureOf(f);
            if (now == f.Signature) return;
            f.Signature = now;
            foreach (int cell in f.Blocked.Keys.ToList()) TryAgain(f, cell);
            // A hidden door that opened sends on whoever stands in it; shut, it let the party stand there.
            foreach (var x in f.Here.Fixtures.Where(x => x.Type == TriggerScripts.SecretDoorFixture && x.Frame == 1).ToList())
            {
                int cell = (x.Row >> 16) * f.Width + (x.Col >> 16);
                if (f.Exits.ContainsKey(cell)) continue;
                for (int p = cell * Places; p < (cell + 1) * Places; p++)
                {
                    if (!f.Reached[p]) continue;
                    var (px, py) = Point(f, p);
                    Free(f, p, px, py, out bool moved);
                    if (!moved) continue;
                    TakenAway(f, p, cell);
                    break;
                }
            }
        }

        /// <summary>The figures of every level visited set anew by the quest flags, as on the next visit.</summary>
        void PresenceAgain()
        {
            foreach (var f in floors.Values.ToList())
            {
                Run(At(f).Story.SetPresence());
                Refresh(f);
                f.Changed = true;
            }
        }

        void TryAgain(Floor f, int cell)
        {
            if (!f.Blocked.Remove(cell, out var steps)) return;
            foreach (int step in steps) Step(f, step / 4, step % 4);
        }

        /// <summary>A sequence of the game run to its end, each wait answered by a click.</summary>
        public void Run(IEnumerable<Request> sequence)
        {
            var r = new SequenceRunner(sequence, G);
            int waits = 0;
            for (var q = r.Advance(0, null); q.Kind != RequestKind.Done; q = r.Advance(10, null))
            {
                if (++waits > 5000) throw new InvalidOperationException($"a sequence never ends in level {G.Level:x}");
                G.Input.Buttons = waits % 2;
            }
            G.Input.Buttons = 0;
        }

        void DispatchStory()
        {
            if (G.PendingStoryEvent != 0) Run(G.Story.DispatchEvent());
            while (G.Events.TryTake(out _)) { }
        }

        /// <summary>
        /// Something done from place <paramref name="at"/> that may change walls and doors: the doors run to their end, and the
        /// steps into every cell that opened are tried again, those from afar only when a way leads there.
        /// </summary>
        void Act(Floor f, int at, Action act, string what)
        {
            var before = Closed(f);
            Put(f, at);
            act();
            At(f);
            while (f.Here.Doors.Moving > 0) f.Here.Doors.Step();
            DispatchStory();
            var after = Closed(f);
            var opened = new List<int>();
            for (int cell = 0; cell < before.Length; cell++)
                if (before[cell] && !after[cell]) opened.Add(cell);
            Refresh(f);
            foreach (int cell in opened)
            {
                Log.Add($"level {f.Number:x} {what} opens ({cell % f.Width}, {cell / f.Width})");
                f.Unproven[cell] = at;
                Prove(f, cell);
            }
            f.Changed = true;
        }

        /// <summary>Tries the steps into a cell opened from afar again, once a way leads to it as the level stands; false while none does.</summary>
        bool Prove(Floor f, int cell)
        {
            int col = cell % f.Width, row = cell / f.Width;
            if (Closed(f, cell) || !Sides.Any(s => col + s.col >= 0 && row + s.row >= 0 && col + s.col < f.Width && row + s.row < f.Here.Data.Height && f.Entered[(row + s.row) * f.Width + col + s.col])) return false;
            if (!WayFrom(f, f.Unproven[cell], cell)) return false;
            f.Unproven.Remove(cell);
            foreach (int near in Around(f, cell)) TryAgain(f, near);
            return f.Changed = true;
        }

        static IEnumerable<int> Around(Floor f, int cell, int cells = 1)
        {
            int col = cell % f.Width, row = cell / f.Width;
            for (int r = Math.Max(0, row - cells); r <= Math.Min(f.Here.Data.Height - 1, row + cells); r++)
                for (int c = Math.Max(0, col - cells); c <= Math.Min(f.Width - 1, col + cells); c++) yield return r * f.Width + c;
        }

        /// <summary>For each cell whether its wall or its door stands in the way.</summary>
        static bool[] Closed(Floor f)
        {
            var closed = new bool[f.Entered.Length];
            for (int cell = 0; cell < closed.Length; cell++) closed[cell] = Closed(f, cell);
            return closed;
        }

        static bool Closed(Floor f, int cell)
        {
            int word = f.Here.Data.WordAt(cell);
            return (word & 0x80) != 0 ? f.Here.Objects.DoorState(cell % f.Width, cell / f.Width) != 0 : (word & WallType) != 0 && (word & Illusion) == 0;
        }

        /// <summary>Whether the party can walk from <paramref name="at"/> to a place beside cell <paramref name="target"/> as the level stands now, past no marker that would shut it.</summary>
        bool WayFrom(Floor f, int at, int target)
        {
            int col = target % f.Width, row = target / f.Width;
            bool Shuts(int cell)
            {
                var r = f.Here.Objects.Find(cell % f.Width, cell / f.Width);
                if (r == null || r.Kind != CellObjects.KindMarker || !r.Enabled || cell == at / Places) return false;
                // Right before the door one steps off the marker and on again to turn it back.
                bool beside = Math.Abs(cell % f.Width - col) + Math.Abs(cell / f.Width - row) == 1;
                return new[] { r.Trigger, r.Trigger2 }.Where(s => s >= 0).SelectMany(s => f.Here.Data.TriggerLists[s].Actions)
                    .Any(a => a.X == col && a.Y == row && (a.Operation == 1 || a.Operation == 2 && !beside || a.Operation == 4 && a.Argument != 0));
            }
            Spread(f, at, (here, p) => here == f && Math.Abs(p / Places % f.Width - col) + Math.Abs(p / Places / f.Width - row) <= 1, (here, cell) => here == f && Shuts(cell), out long end);
            return end >= 0;
        }

        /// <summary>
        /// Spreads from <paramref name="at"/> over reached places, past no cell to <paramref name="avoid"/>, as the levels stand now and
        /// through the exits already taken, until a place is the <paramref name="goal"/> (<paramref name="end"/>, else -1). For each
        /// place come to, the one before it and, when an exit lies between, the point (level, 16.16) where it is touched.
        /// </summary>
        Dictionary<long, (long place, (int level, int x, int y)? exit)> Spread(Floor f, int at, Func<Floor, int, bool> goal, Func<Floor, int, bool> avoid, out long end)
        {
            var from = new Dictionary<long, (long place, (int level, int x, int y)? exit)> { [Global(f.Number, at)] = (-1, null) };
            var queue = new Queue<long>(from.Keys);
            while (queue.Count > 0)
            {
                long place = queue.Dequeue();
                var here = floors[(int)(place >> 20)];
                int p = (int)(place & 0xfffff);
                if (goal(here, p)) { end = place; return from; }
                for (int side = 0; side < 4; side++)
                {
                    if (!Beside(here, p, side, out int to, out int x, out int y)) continue;
                    if (TakenExit(here, x, y) is long arrival)
                    {
                        if (arrival >= 0 && from.TryAdd(arrival, (place, (here.Number, x, y)))) queue.Enqueue(arrival);
                        continue;
                    }
                    long next = Global(here.Number, to);
                    if (from.ContainsKey(next) || !here.Reached[to] || avoid(here, to / Places) || !Free(here, p, x, y, out _) && !OpensInPassing(here, p, to)) continue;
                    from[next] = (place, null);
                    queue.Enqueue(next);
                }
            }
            end = -1;
            return from;
        }

        /// <summary>
        /// Lets go of every place that cannot be walked to from cell (<paramref name="col"/>, <paramref name="row"/>) of <paramref name="level"/>
        /// as the levels stand at the end of the search: what is left does not lean on a door that stood open only for a while.
        /// </summary>
        public void KeepWhatStaysInReach(int level, int col, int row)
        {
            var start = floors[level];
            var kept = Spread(start, NearestPlace(start, col, row), (here, p) => false, (here, cell) => false, out _).Keys.ToList();
            foreach (var f in floors.Values)
            {
                f.Reached = new bool[f.Reached.Length];
                f.Entered = new bool[f.Entered.Length];
            }
            foreach (long place in kept)
            {
                var f = floors[(int)(place >> 20)];
                int p = (int)(place & 0xfffff);
                f.Reached[p] = f.Entered[p / Places] = true;
            }
            foreach (var f in floors.Values)
                foreach (int exit in f.Exits.Keys.Where(e => Around(f, e).Any(c => f.Entered[c])).ToList()) f.Entered[exit] = true;
        }

        /// <summary>
        /// Whether the party on its way opens the door in the cell of <paramref name="to"/>, seen shut: by a click; because the marker it
        /// stands on opens or toggles it (stepping off and on again when it was the wrong turn); or by a switch at most two cells away
        /// that opens or toggles it and that the search has used.
        /// </summary>
        static bool OpensInPassing(Floor f, int from, int to)
        {
            int cell = to / Places, col = cell % f.Width, row = cell / f.Width, fromCol = from / Places % f.Width, fromRow = from / Places / f.Width;
            var door = f.Here.Objects.DoorAt(col, row);
            if (door == null || f.Here.Objects.DoorState(col, row) == 0) return false;
            if (door.Enabled && (door.Flags & 0x43) == 1) return true;
            bool Opens(CellRecord r) => r.Enabled && r.Trigger >= 0 && f.Here.Data.TriggerLists[r.Trigger].Actions.Any(a => a.X == col && a.Y == row && (a.Operation == 0 || a.Operation == 2));
            return f.Here.Data.Records.Any(r => (r.Kind == CellObjects.KindMarker && (r.X, r.Y) == (fromCol, fromRow) ||
                                                 r.Kind == CellObjects.KindSwitch && Math.Abs(r.X - fromCol) <= 2 && Math.Abs(r.Y - fromRow) <= 2 && f.Used.Contains(r.Y * f.Width + r.X)) && Opens(r));
        }

        /// <summary>
        /// The scripts of a marker on being entered and left. A story operation in them is no more than its effect: a film's
        /// is the game's (where it puts the party); Strahd's return and the possession are steps of the story.
        /// </summary>
        void RunMarker(Floor f, int cell)
        {
            var waiting = f.Waiting[cell];
            f.Waiting.Remove(cell);
            f.MarkersRun.Add(cell);
            var marker = f.Here.Objects.Find(cell % f.Width, cell / f.Width);
            int film = -1;
            Act(f, waiting[0], () =>
            {
                foreach (int script in new[] { marker.Trigger, marker.Trigger2 })
                {
                    if (script < 0) continue;
                    var actions = f.Here.Data.TriggerLists[script].Actions;
                    var story = actions.Where(a => a.Operation == StoryOperation && a.Argument != IrmgardesWall).Select(a => (int?)a.Argument).FirstOrDefault();
                    if (story == null) { Run(TriggerScripts.Run(G, script)); continue; }
                    foreach (var a in actions)
                        if (a.Operation != StoryOperation) G.Here.Objects.Apply(G, a);
                    if (story != StrahdReturns && story != Possession) film = story.Value;
                }
            }, $"marker ({cell % f.Width}, {cell / f.Width})");
            if (film >= 0) PlayFilm(f, waiting[0], film);
            foreach (int at in waiting) f.Open.Push(at);
        }

        const int IrmgardesWall = 13, StrahdReturns = 11, Possession = 12;

        /// <summary>What film <paramref name="film"/> does to the game, from place <paramref name="at"/>.</summary>
        void PlayFilm(Floor f, int at, int film)
        {
            Put(f, at);
            var before = Held();
            Run(StrahdStory.SceneEffect(G, film));
            Items.UnionWith(Held().Except(before));
            G.SetHeldItem(-1, 0);
            Log.Add($"level {f.Number:x} film {film} leads to level {G.Level:x} ({G.PartyX >> 16}, {G.PartyY >> 16})");
            Arrive(f.Number, at);
            PresenceAgain();
        }

        /// <summary>The items on the cursor and in the party's slots.</summary>
        List<int> Held() => G.Party.Where(c => c != null && (c.Status & Companions.Gone) == 0).SelectMany(c => c.Items).Append(G.HeldItem).Where(i => i != -1).ToList();

        // ---- doors, switches, locks, living walls, items

        /// <summary>Uses what a level has within reach that was not used yet; true when something was.</summary>
        bool UseWhatIsThere(Floor f)
        {
            if (!f.Changed) return false;
            f.Changed = false;
            foreach (var r in f.Here.Data.Records)
            {
                int cell = r.Y * f.Width + r.X;
                if (r.Kind == CellObjects.KindMarker && r.Enabled && f.Entered[cell] && !f.MarkersRun.Contains(cell))
                {
                    f.Waiting[cell] = new List<int> { NearestPlace(f, r.X, r.Y) };      // enabled after the search went past it
                    return f.Changed = true;
                }
                if (f.Used.Contains(cell) || !r.Enabled) continue;
                if (r.Kind == CellObjects.KindDoor ? f.Here.Objects.DoorState(r.X, r.Y) == 0 || (r.Flags & 0x40) != 0
                    : r.Kind == CellObjects.KindLock ? !Items.Contains(r.Arg6) : r.Kind != CellObjects.KindSwitch || OnlyShuts(f, r.Trigger)) continue;
                if (!NewView(f, cell) || !ClickWall(f, r)) continue;
                f.Used.Add(cell);
                return f.Changed = true;
            }
            for (int i = 0; i < f.Here.Monsters.Count; i++)
            {
                var m = f.Here.Monsters[i];
                if (m.Type != LivingWall || m.Absent || !NewView(f, (m.Row >> 16) * f.Width + (m.Col >> 16), -1) || !Near(f, SpriteKind.Monster, i, DrawList.AttackMinScale, out int at)) continue;
                Act(f, at, () => { G.Story.MonsterDied(m); m.Hp = 0; m.Absent = true; }, $"the living wall ({m.Col >> 16}, {m.Row >> 16})");
                return f.Changed = true;
            }
            for (int i = 0; i < f.Here.FloorItems.Count; i++)
            {
                int type = f.Here.FloorItems[i].Type;
                if (Items.Contains(type) || !NewView(f, (f.Here.FloorItems[i].Row >> 16) * f.Width + (f.Here.FloorItems[i].Col >> 16), type) || !Near(f, SpriteKind.FloorItem, i, DrawList.ClickMinScale, out _)) continue;
                Items.Add(type);
                foreach (var other in floors.Values) other.Changed = true;      // it may be a key
            }
            return false;
        }

        /// <summary>
        /// Whether a script would shut doors that stand open and open nothing: the party leaves such a switch alone (many doors have
        /// one on either side, and each turns the door over).
        /// </summary>
        static bool OnlyShuts(Floor f, int script)
        {
            if (script < 0) return false;
            bool shuts = false;
            foreach (var a in f.Here.Data.TriggerLists[script].Actions)
            {
                var door = f.Here.Objects.DoorAt(a.X, a.Y);
                if (a.Operation == 4 || a.Operation == 0 && door == null) return false;
                if (door == null || a.Operation > 2) continue;
                bool open = f.Here.Objects.DoorState(a.X, a.Y) == 0;
                if (!open && a.Operation != 1) return false;
                shuts |= open && a.Operation != 0;
            }
            return shuts;
        }

        /// <summary>
        /// A click on the door, switch or lock <paramref name="r"/> from a reached place at most two cells away, straight at it or
        /// turned a little (from close by the view shows only a part of the wall), at the first point of the view that uses it;
        /// true when it took the click.
        /// </summary>
        bool ClickWall(Floor f, CellRecord r)
        {
            int x = r.X << 16 | PartyMotion.CellCentre, y = r.Y << 16 | PartyMotion.CellCentre;
            // With the key on the cursor a click low in the view would lay it down.
            int rowEnd = r.Kind == CellObjects.KindLock ? WorldClicks.DropRow : MovePanel.ViewRowEnd;
            foreach (int at in PlacesNear(f, x, y))
                foreach (int turn in new[] { 0, 25, -25 })
                {
                    Look(f, at, x, y, turn);
                    for (int row = MovePanel.ViewRow0; row < rowEnd; row += 2)
                        for (int col = 0; col < G.Rays.Columns.Length; col += 2)
                        {
                            int size = G.Rays.Columns[col].Height / 8;
                            if (size < WorldClicks.NearWall || G.Rays.Columns[col].Cell != r.Y * f.Width + r.X) continue;
                            var p = size >= G.View.TileCount ? WorldClicks.WallHitFar(G, size, row, col) : RayCast.PickWallPoint(G, size, row, col);
                            if (p.Position < 0) continue;
                            if (r.Kind == CellObjects.KindSwitch && !G.Clicks.InSwitchArea(p.Texture, p.Row, p.Position)) continue;
                            if (r.Kind == CellObjects.KindLock && !G.Clicks.InKeyhole(p.Texture, p.Row, p.Position)) continue;
                            return ClickAt(f, at, r, row, col + WorldClicks.ViewColumn0);
                        }
                }
            return false;
        }

        bool ClickAt(Floor f, int at, CellRecord r, int row, int col)
        {
            string what = r.Kind == CellObjects.KindDoor ? "click on the door" : r.Kind == CellObjects.KindLock ? $"key {r.Arg6:x} in the lock" : "switch";
            int flags = r.Flags, facing = G.Facing;
            bool took = false;
            Act(f, at, () =>
            {
                G.SetFacing(facing);
                G.SetHeldItem(r.Kind == CellObjects.KindLock ? r.Arg6 : -1, 0);
                Run(WorldClicks.Click(G, row, col, 1));
                G.SetHeldItem(-1, 0);
                took = r.Kind == CellObjects.KindDoor ? f.Here.Doors.Moving > 0 : r.Flags != flags;
            }, $"{what} ({r.X}, {r.Y})");
            return took;
        }

        /// <summary>Whether anything about cell <paramref name="cell"/> changed since it was last looked at: the places reached near it, the walls and doors there.</summary>
        bool NewView(Floor f, int cell, int what = 0)
        {
            int view = 0;
            foreach (int near in Around(f, cell, 2))
                view = view * 31 + (f.Entered[near] ? 1 + Enumerable.Range(near * Places, Places).Count(p => f.Reached[p]) : 0) + 100 * (f.Here.Data.WordAt(near) & WallType) + 7000 * (f.Here.Objects.DoorState(near % f.Width, near / f.Width) >> 12);
            if (f.Views.TryGetValue((cell, what), out int old) && old == view) return false;
            f.Views[(cell, what)] = view;
            return true;
        }

        /// <summary>The reached places in the cells at most two away from the point, the nearest first.</summary>
        static IEnumerable<int> PlacesNear(Floor f, int x, int y)
        {
            int col = x >> 16, row = y >> 16;
            return from r in Enumerable.Range(row - 2, 5)
                   from c in Enumerable.Range(col - 2, 5)
                   where c >= 0 && r >= 0 && c < f.Width && r < f.Here.Data.Height && f.Entered[r * f.Width + c]
                   from k in Enumerable.Range(0, Places)
                   let p = (r * f.Width + c) * Places + k
                   where f.Reached[p]
                   let q = Point(f, p)
                   orderby Math.Max(Math.Abs(q.x - x), Math.Abs(q.y - y)), p
                   select p;
        }

        /// <summary>The view from place <paramref name="at"/> towards the point: the ray cast and the frame's draw list, as the main loop makes them.</summary>
        void Look(Floor f, int at, int x, int y, int turn = 0)
        {
            Put(f, at);
            double angle = Math.Atan2(-(double)(x - G.PartyX), y - G.PartyY) * 180 / Math.PI;
            G.SetFacing(((int)Math.Round(angle) + turn + 360) % 360);
            RayCast.Cast(G);
            RayCast.ApplyViewCells(G);
            G.DrawList.Build(DrawScene.Of(G, G.DrawTables));
        }

        /// <summary>
        /// Whether a sprite can be clicked from a reached place at most two cells away: the draw list shows it at scale
        /// <paramref name="scale"/> or more. A figure that is away counts as standing there.
        /// </summary>
        bool Near(Floor f, SpriteKind kind, int index, int scale, out int at)
        {
            var list = kind == SpriteKind.Monster ? f.Here.Monsters : kind == SpriteKind.Fixture ? f.Here.Fixtures : f.Here.FloorItems;
            var o = list[index];
            bool absent = kind == SpriteKind.Monster && o.Absent;
            if (absent) o.Absent = false;
            try
            {
                foreach (int p in PlacesNear(f, o.Col, o.Row))
                {
                    Look(f, p, o.Col, o.Row);
                    if (G.DrawList.ScaleOf(kind, index) < scale) continue;
                    at = p;
                    return true;
                }
            }
            finally { if (absent) o.Absent = true; }
            at = -1;
            return false;
        }

        // ---- what the tests and the story's steps ask

        /// <summary>The levels reached and, for each, the number of cells entered.</summary>
        public IEnumerable<(int level, int cells)> Levels => floors.Values.Select(f => (f.Number, f.Entered.Count(e => e)));

        public bool Entered(int level, int col, int row) => floors.TryGetValue(level, out var f) && f.Entered[row * f.Width + col];

        /// <summary>Whether the door, switch or lock in the cell was used.</summary>
        public bool Used(int level, int col, int row) => floors.TryGetValue(level, out var f) && f.Used.Contains(row * f.Width + col);

        public bool ExitTaken(int level, int col, int row) => Entered(level, col, row) && floors[level].Exits.ContainsKey(row * floors[level].Width + col);

        /// <summary>Whether a figure of the type can be clicked from a reached place; only one that is there now unless <paramref name="orAway"/>.</summary>
        public bool Figure(int level, int type, bool orAway = false) => Find(level, SpriteKind.Monster, type, orAway) >= 0;

        public bool Fixture(int level, int type) => Find(level, SpriteKind.Fixture, type, true) >= 0;

        /// <summary>As <see cref="Usable"/> for a fixture that a step of the story may have taken away: then the step's own condition has answered.</summary>
        public bool WasUsable(int level, int type, int col, int row) =>
            Usable(level, SpriteKind.Fixture, type, col, row) || floors.TryGetValue(level, out var f) && f.Gone.Contains((type, row * f.Width + col));

        /// <summary>Whether every floor item of the type in the level can be taken.</summary>
        public bool AllItems(int level, int type) => OutOfReach(level, type)?.Count == 0;

        /// <summary>The cells of the floor items of the type that cannot be taken; null when none lies in the level.</summary>
        public List<(int col, int row)> OutOfReach(int level, int type)
        {
            if (!floors.TryGetValue(level, out var f) || !f.Here.FloorItems.Any(i => i.Type == type)) return null;
            return Enumerable.Range(0, f.Here.FloorItems.Count).Where(i => f.Here.FloorItems[i].Type == type && !Near(f, SpriteKind.FloorItem, i, DrawList.ClickMinScale, out _))
                .Select(i => (f.Here.FloorItems[i].Col >> 16, f.Here.FloorItems[i].Row >> 16)).ToList();
        }

        int Find(int level, SpriteKind kind, int type, bool orAway)
        {
            if (!floors.TryGetValue(level, out var f)) return -1;
            var list = kind == SpriteKind.Monster ? f.Here.Monsters : f.Here.Fixtures;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Type == type && (orAway || !list[i].Absent) && Near(f, kind, i, DrawList.ClickMinScale, out _)) return i;
            return -1;
        }

        /// <summary>Whether the sprite of this type in the cell can be clicked from a reached place (a figure also while it is away).</summary>
        public bool Usable(int level, SpriteKind kind, int type, int col, int row)
        {
            if (!floors.TryGetValue(level, out var f)) return false;
            var list = kind == SpriteKind.Monster ? f.Here.Monsters : kind == SpriteKind.Fixture ? f.Here.Fixtures : f.Here.FloorItems;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Type == type && list[i].Col >> 16 == col && list[i].Row >> 16 == row && Near(f, kind, i, DrawList.ClickMinScale, out _)) return true;
            return false;
        }

        /// <summary>The reached place nearest to the middle of the cell.</summary>
        static int NearestPlace(Floor f, int col, int row) =>
            f.From.Keys.Where(p => f.Reached[p]).OrderBy(p => { var (x, y) = Point(f, p); return Math.Abs((long)x - (col << 16 | 0x8000)) + Math.Abs((long)y - (row << 16 | 0x8000)); }).First();

        /// <summary>A step of the story done in a level, the party at the nearest reached place that has the cell in sight, looking at it.</summary>
        public void InLevel(int level, int col, int row, Action act, string what)
        {
            var f = floors[level];
            int x = col << 16 | PartyMotion.CellCentre, y = row << 16 | PartyMotion.CellCentre;
            int at = PlacesNear(f, x, y).FirstOrDefault(p => { Look(f, p, x, y); return f.Here.InSight(col, row); }, NearestPlace(f, col, row));
            var fixtures = f.Here.Fixtures.ToList();
            Act(f, at, () =>
            {
                Look(f, at, x, y);
                act();
            }, what);
            foreach (var gone in fixtures.Except(f.Here.Fixtures)) f.Gone.Add((gone.Type, (gone.Row >> 16) * f.Width + (gone.Col >> 16)));
        }

        /// <summary>Every blocked step tried again: the mirrors have changed.</summary>
        public void TryAllAgain()
        {
            foreach (var f in floors.Values.ToList())
                foreach (int cell in f.Blocked.Keys.ToList()) TryAgain(f, cell);
        }

        /// <summary>The party taken elsewhere by the story (<paramref name="act"/>), from the reached cell nearest to (<paramref name="col"/>, <paramref name="row"/>).</summary>
        public void Transport(int level, int col, int row, Action act)
        {
            var f = floors[level];
            int at = NearestPlace(f, col, row);
            Put(f, at);
            act();
            Log.Add($"level {level:x} the story leads to level {G.Level:x} ({G.PartyX >> 16}, {G.PartyY >> 16})");
            Arrive(level, at);
        }

        /// <summary>
        /// A way over reached places from the middle of one cell to another, through exits too, as points (16.16) to walk to one after
        /// the other: how the search says one gets there.
        /// </summary>
        public List<(int level, int x, int y)> Way((int level, int col, int row) from, (int level, int col, int row) to)
        {
            var f = floors[from.level];
            if (!floors[to.level].Entered[to.row * floors[to.level].Width + to.col]) return null;
            int end = NearestPlace(floors[to.level], to.col, to.row);
            var before = Spread(f, NearestPlace(f, from.col, from.row), (here, p) => here.Number == to.level && p == end, (here, cell) => false, out long last);
            if (last < 0) return null;
            var way = new List<(int, int, int)>();
            for (long q = last; q >= 0; q = before[q].place)
            {
                var (x, y) = Point(floors[(int)(q >> 20)], (int)(q & 0xfffff));
                way.Add(((int)(q >> 20), x, y));
                if (before[q].exit != null) way.Add(before[q].exit.Value);
            }
            way.Reverse();
            return way;
        }

        /// <summary>For a message: the reached cell nearest to (<paramref name="col"/>, <paramref name="row"/>) and what stands between.</summary>
        public string Nearest(int level, int col, int row)
        {
            if (!floors.TryGetValue(level, out var f)) return $"level {level:x} is never entered";
            if (!f.Entered.Contains(true)) return $"level {level:x} was entered, but is out of reach as the levels stand at the end";
            int best = Enumerable.Range(0, f.Entered.Length).Where(c => f.Entered[c]).OrderBy(c => Math.Abs(c % f.Width - col) + Math.Abs(c / f.Width - row)).First();
            int bc = best % f.Width, br = best / f.Width;
            return $"nearest reached cell ({bc}, {br}); from there {Between(f, bc, br, col, row)}";
        }

        string Between(Floor f, int bc, int br, int col, int row)
        {
            var between = new List<string>();
            for (int c = bc, r = br; (c, r) != (col, row) && between.Count < 4;)
            {
                if (Math.Abs(col - c) > Math.Abs(row - r)) c += Math.Sign(col - c);
                else r += Math.Sign(row - r);
                between.Add($"({c}, {r}) {What(f, c, r)}");
            }
            return string.Join(", ", between);
        }

        string What(Floor f, int col, int row)
        {
            int word = f.Here.Data.WordAt(row * f.Width + col);
            var r = f.Here.Objects.Find(col, row);
            string s = (word & WallType) == 0 ? "open" : $"wall {word & WallType:x}{((word & Passable) != 0 ? " passable" : "")}{((word & Illusion) != 0 ? " illusion" : "")}";
            if ((word & 0x80) != 0) s += $" leaf state {f.Here.Objects.DoorState(col, row):x}";
            if (r != null) s += $" record kind {r.Kind} flags {r.Flags:x} key/target {r.Arg6:x}";
            if (f.Unproven.ContainsKey(row * f.Width + col)) s += " opened from afar, no way proven";
            foreach (var x in f.Here.Fixtures.Where(x => x.Col >> 16 == col && x.Row >> 16 == row)) s += $" fixture {x.Type:x}";
            foreach (var m in f.Here.Monsters.Where(m => !m.Absent && m.Col >> 16 == col && m.Row >> 16 == row)) s += $" figure {m.Type:x}";
            return s;
        }
    }
}
