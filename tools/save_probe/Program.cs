// Save probe: writes a save of Strahd's Possession at a chosen place, for comparisons with the original (DOSBox) and for
// hand checks where the developer start's arguments (-level, -cell, -facing) are not enough, e.g. when a quest flag or the
// time of day matters. Only Strahd for now: Menzoberranzan and Stone Prophet need their save format built first.
// It takes the developer start's way (GameWorld.Start at the cell with the first save of the game folder as the party, the
// main loop until no page is open), sets the flags and the time, saves with SaveGames.Save (what the save screen calls)
// and loads the slot back into a fresh world with SaveGames.Load as the check.
//
// Usage: dotnet run --no-build --project tools/save_probe -- OUT SLOT NAME LEVEL COL ROW FACING [--flag N]... [--time HH:MM]
//   OUT     folder the slot folder SAVEnn goes into (required; never a game folder you play from)
//   SLOT    1..10; a slot already in OUT is never overwritten
//   NAME    the save's name, as the load screen shows it (at most 49 characters are kept)
//   LEVEL, COL, ROW, FACING  as the app's -level, -cell COL,ROW and -facing; the cell must be open floor
//   --flag  a quest flag to set before saving, repeatable; numbers take 0x for hex (also LEVEL)
//   --time  the time of day to save, 24-hour clock; without it the start's time stays
// The slot holds game data: keep OUT outside the repository.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests;

static class P
{
    static readonly GameProfile Strahd = StrahdsPossession.Profile;

    // ---------------------------------------------------------------- arguments

    static string Out, Name;
    static int Slot, Level, Col, Row, Facing;
    static readonly List<int> Flags = new List<int>();
    static int? Time;   // time of day in 16.16 hours (ClockState.TimeOfDay)

    // Fills the fields above; false, with the reason on stderr, for anything it can't take.
    static bool Parse(string[] args)
    {
        if (args.Length < 7)
        {
            Console.Error.WriteLine("usage: OUT SLOT NAME LEVEL COL ROW FACING [--flag N]... [--time HH:MM]  (see Program.cs)");
            return false;
        }
        try
        {
            Out = Path.GetFullPath(args[0]);
            Slot = Number(args[1]);
            Name = args[2];
            Level = Number(args[3]);
            Col = Number(args[4]);
            Row = Number(args[5]);
            Facing = Number(args[6]);
            for (int i = 7; i < args.Length; i++)
            {
                if (args[i] == "--flag" && i + 1 < args.Length) Flags.Add(Number(args[++i]));
                else if (args[i] == "--time" && i + 1 < args.Length) Time = TimeOfDay(args[++i]);
                else throw new FormatException($"unknown argument '{args[i]}'");
            }
        }
        catch (FormatException e)
        {
            Console.Error.WriteLine($"bad argument: {e.Message}");
            return false;
        }
        if (Slot < SaveGames.FirstSlot || Slot > SaveGames.LastSlot)
        {
            Console.Error.WriteLine($"SLOT must be {SaveGames.FirstSlot}..{SaveGames.LastSlot}");
            return false;
        }
        if (Name.Length == 0 || Name.Length > 49)
        {
            Console.Error.WriteLine("NAME must have 1..49 characters (SaveGames.Save keeps no more)");
            return false;
        }
        return true;
    }

    // Decimal, or hex with 0x.
    static int Number(string s) =>
        s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? int.Parse(s.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : int.Parse(s, NumberStyles.Integer, CultureInfo.InvariantCulture);

    // "HH:MM" as 16.16 hours: the hour in the high word, the minutes in the low one at the rest's step a minute.
    static int TimeOfDay(string s)
    {
        var parts = s.Split(':');
        if (parts.Length != 2) throw new FormatException($"time '{s}' is not HH:MM");
        int h = Number(parts[0]), m = Number(parts[1]);
        if (h < 0 || h > 23 || m < 0 || m > 59) throw new FormatException($"time '{s}' is not HH:MM");
        return (h << 16) + m * RestRules.TimeOfDayPerMinute;
    }

    static string Clock(int timeOfDay) => $"{timeOfDay >> 16:00}:{((timeOfDay & 0xFFFF) * 60) >> 16:00}";

    // Exit 0: saved and loaded back as asked; 1: the start failed, not saved, or the loaded slot differs; 2: bad arguments or
    // a taken slot. Without game data it stops with the test project's message (GameData.Require).
    static int Main(string[] args)
    {
        if (!Parse(args)) return 2;
        string taken = Taken();
        if (taken != null)
        {
            Console.Error.WriteLine($"{taken} is already in OUT; it is never overwritten: choose another slot or folder");
            return 2;
        }
        try
        {
            levels = LevelsFile.Open(GameData.Require(Strahd.Key, "LEVELS.DAT"));
            read = name => File.ReadAllBytes(GameData.Require(Strahd.Key, name));
            var (g, r) = DevStart();
            int clicks = ClosePages(g, r);
            Console.WriteLine($"started at level {Level}, cell ({Col},{Row}), facing {Facing}; pages closed with {clicks} click(s)");
            SetFlagsAndTime(g);
            var store = new FolderSaveStore(Out);
            if (!SaveGames.Save(g, store, Slot, Name))
            {
                Console.Error.WriteLine("SaveGames.Save failed: the slot was not written");
                return 1;
            }
            var problems = LoadBack(store, out var loaded);
            Console.WriteLine(Result(loaded));
            foreach (string p in problems) Console.Error.WriteLine($"loaded back: {p}");
            return problems.Count == 0 ? 0 : 1;
        }
        catch (InvalidOperationException e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }

    // ---------------------------------------------------------------- start

    static LevelsFile levels;
    static Func<string, byte[]> read;

    // A world as SimulationHost.Begin creates it. Not taken over from the app: the options file (GAME.OPT is not part of
    // SAVE.DAT) and the automap's file folder (left empty, so no map file is written anywhere).
    static GameState NewWorld(ISaveStore store)
    {
        var g = GameWorld.Create(Strahd, levels, read);
        g.SaveStore = store;
        return g;
    }

    // The party the app takes for a -level start: the first SAVE*/SAVE.DAT of the game folder (DataPaths.SaveFiles),
    // read only.
    static SaveGame StartSave()
    {
        var list = DataPaths.SaveFiles(GameData.Require(Strahd.Key, "INIT"));
        if (list.Count == 0) throw new InvalidOperationException("the game folder has no SAVE*/SAVE.DAT to take the party from");
        return SaveGame.Open(list[0], Strahd.Saves);
    }

    static IEnumerable<Request> StartThenLoop(GameState g, SaveGame save)
    {
        yield return Request.Call(GameWorld.Start(g, save, Level, Col, Row, Facing));
        yield return Request.Call(Strahd.World.Loop(g));
    }

    // The developer start at LEVEL, COL, ROW, FACING. The app moves the party to the nearest open cell when the cell is
    // not open floor (LevelLoader.StartSimulation); here that is refused, as the save would not lie where it was asked.
    static (GameState g, SequenceRunner r) DevStart()
    {
        var lv = levels.ReadLevel(Level, Strahd.Levels);
        if (Col < 0 || Row < 0 || Col >= lv.Width || Row >= lv.Height || !lv.At(Col, Row).IsOpen)
            throw new InvalidOperationException($"cell ({Col},{Row}) of level {Level} is not open floor (level {lv.Width}x{lv.Height})");
        var g = NewWorld(null);
        var r = new SequenceRunner(StartThenLoop(g, StartSave()), g);
        r.Advance(0, Array.Empty<InputEvent>());
        return (g, r);
    }

    static void Ticks(SequenceRunner r, int n) { for (int i = 0; i < n; i++) r.Advance(1, null); }

    // A click in the middle of the screen through the runner, pressed for two ticks.
    static void Click(SequenceRunner r)
    {
        r.Advance(1, new[] { InputEvent.Pointer(1, 160, 100) });
        Ticks(r, 2);
        r.Advance(1, new[] { InputEvent.Pointer(0, 160, 100) });
        Ticks(r, 6);
    }

    // Closes the pages the arrival opens with clicks, as the player does, until no page is open and no story event waits
    // for 20 ticks. Returns the clicks; throws when the start does not settle.
    static int ClosePages(GameState g, SequenceRunner r)
    {
        int clicks = 0, settled = 0;
        for (int k = 0; k < 2000; k++)
        {
            if (g.Screen.PageOpen || g.Screen.FullOpen)
            {
                if (++clicks > 30) break;
                Click(r);
                settled = 0;
                continue;
            }
            if (g.PendingStoryEvent != 0) settled = 0;
            else if (++settled >= 20) return clicks;
            r.Advance(1, null);
        }
        throw new InvalidOperationException($"the start does not settle (after {clicks} clicks: page open {g.Screen.PageOpen}, " +
                                            $"full {g.Screen.FullOpen}, pending story event {g.PendingStoryEvent})");
    }

    // ---------------------------------------------------------------- save and load back

    // Sets the quest flags, then the time of day; at a new hour SkyClock.HourlyUpdate sets the sky and the ambient light as
    // the clock does, so the save holds the light of that hour.
    static void SetFlagsAndTime(GameState g)
    {
        foreach (int flag in Flags) g.SetQuestFlag(flag);
        if (Time == null) return;
        g.Clock.TimeOfDay = Time.Value;
        SkyClock.HourlyUpdate(g);
    }

    // The slot's folder or the store's leftovers of an interrupted write (SAVEnn.new, SAVEnn.old), any case, already in OUT.
    static string Taken()
    {
        if (!Directory.Exists(Out)) return null;
        string slot = SaveGames.SlotFolder(Slot);
        var names = new[] { slot, slot + ".new", slot + ".old" };
        return Directory.EnumerateFileSystemEntries(Out).Select(Path.GetFileName)
                        .FirstOrDefault(e => names.Any(n => string.Equals(n, e, StringComparison.OrdinalIgnoreCase)));
    }

    // The body of the test project's TestWorld.RunClicking (internal there): waits answered with Advance(10, null), the
    // mouse button toggled so that pages waiting for a click go on.
    static void RunClicking(GameState g, IEnumerable<Request> sequence)
    {
        var runner = new SequenceRunner(sequence);
        int waits = 0;
        for (var r = runner.Advance(0, null); r.Kind != RequestKind.Done; r = runner.Advance(10, null))
        {
            if (++waits > 2000) throw new InvalidOperationException("loading never ends");
            g.Input.Buttons = waits % 2;
        }
        g.Input.Buttons = 0;
    }

    // Loads the slot into a fresh world and compares it with what was asked; the problems found, empty when it matches.
    static List<string> LoadBack(FolderSaveStore store, out GameState g)
    {
        g = NewWorld(store);
        var loaded = new Out<bool>();
        RunClicking(g, SaveGames.Load(g, store, Slot, loaded));
        var problems = new List<string>();
        if (!loaded.Value) { problems.Add("SaveGames.Load failed"); return problems; }
        if (g.Level != Level) problems.Add($"level {g.Level}, asked {Level}");
        if (g.PartyX >> 16 != Col || g.PartyY >> 16 != Row) problems.Add($"cell ({g.PartyX >> 16},{g.PartyY >> 16}), asked ({Col},{Row})");
        if (g.Facing != Facing) problems.Add($"facing {g.Facing}, asked {Facing}");
        foreach (int flag in Flags)
            if (g.TestQuestFlag(flag) == 0) problems.Add($"quest flag 0x{flag:x} not set");
        if (Time != null && g.Clock.TimeOfDay != Time.Value) problems.Add($"time {Clock(g.Clock.TimeOfDay)}, asked {Clock(Time.Value)}");
        if (SaveGames.SlotName(store, Slot) != Name) problems.Add($"name '{SaveGames.SlotName(store, Slot)}', asked '{Name}'");
        return problems;
    }

    static string Result(GameState g)
    {
        string dir = Path.Combine(Out, SaveGames.SlotFolder(Slot));
        string files = string.Join(", ", Directory.GetFiles(dir).OrderBy(f => f, StringComparer.Ordinal)
                                                  .Select(f => $"{Path.GetFileName(f)} {new FileInfo(f).Length}"));
        string flags = Flags.Count == 0 ? "none set" : string.Join(" ", Flags.Select(f => $"0x{f:x}={g.TestQuestFlag(f)}"));
        return $"{SaveGames.SlotFolder(Slot)} '{Name}': level {g.Level} (0x{g.Level:x}), cell ({g.PartyX >> 16},{g.PartyY >> 16}), " +
               $"facing {g.Facing}, time {Clock(g.Clock.TimeOfDay)}, flags {flags}; files {files}";
    }
}
