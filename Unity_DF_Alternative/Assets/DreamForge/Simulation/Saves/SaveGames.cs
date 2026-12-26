// SPDX-License-Identifier: GPL-3.0-only
// Saving the game state into a slot and loading a slot into the running game (revenloft-re src/game/save/save.c:
// save_image_collect, save_write, save_read; src/game/level/load.c: level_save_work and the work file's branch of
// level_read). The slot screens, the quick save and the menu's entries call these (docs/architecture.md, "Saves of
// another game"). The levels live in GameState.Levels instead of a work folder: saving writes each one into the slot,
// loading reads the slot's levels into it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class SaveGames
    {
        /// <summary>The quick save's slot (SAVE00) and the save screen's ten slots (SAVE01 to SAVE10).</summary>
        public const int QuickSlot = 0, FirstSlot = 1, LastSlot = 10;
        /// <summary>The slots of the saves the game makes by itself (SAVE11 to SAVE13, <see cref="Autosave"/>), which the original's screens do not list.</summary>
        public const int FirstAuto = 11, LastAuto = 13;
        /// <summary>The save image's file in a slot.</summary>
        public const string SaveFile = "SAVE.DAT";
        /// <summary>The picture of the view the presentation puts beside a slot's files (PNG); no part of the game, a load passes it over, and older saves have none.</summary>
        [NotOriginal(NotOriginalKind.Addition, "shown in the menu over the play screen; the original's lists hold names only")]
        public const string PictureFile = "VIEW.PNG";

        /// <summary>The folder name of slot <paramref name="slot"/>: SAVE00 to SAVE13 (g_save_dir_template).</summary>
        public static string SlotFolder(int slot) => $"SAVE{slot:D2}";

        /// <summary>The file a visited level is kept in within a slot: LEV000.DAT to LEV031.DAT ("work\lev???.dat").</summary>
        public static string LevelFile(int level) => $"LEV{level:D3}.DAT";

        /// <summary>
        /// Writes the running game into slot <paramref name="slot"/> under <paramref name="name"/> (at most the first 49
        /// characters are kept): SAVE.DAT and one LEVnnn.DAT per visited level. True when the slot holds it; false, and the
        /// slot as it was, when it could not be written (save_write's 1).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_write")]
        public static bool Save(GameState g, ISaveStore store, int slot, string name)
        {
            if (g.SaveLayout == null) return false;
            Dictionary<string, byte[]> files;
            try { files = Files(g, name); }
            catch (Exception) { return false; }   // the state is as it was: a save that fails doesn't end the game that runs
            return store.ReplaceSlot(slot, files);
        }

        /// <summary>
        /// The files of a slot for the running game: SAVE.DAT (<see cref="Collect"/>) and each visited level's work file
        /// (<see cref="LevelState.ToWork"/>, its automap cells from <see cref="GameState.BuildAutomapCells"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_write")]
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_save_work")]
        [NotOriginal(NotOriginalKind.Addition, "the visited levels live in memory (GameState.Levels): saving writes each one's work file into the slot; the original wrote a level's work file when the party left it and the current one's before saving, and copied the work folder into the slot")]
        public static Dictionary<string, byte[]> Files(GameState g, string name)
        {
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase) { [SaveFile] = Collect(g, name).ToBytes(g.SaveLayout) };
            foreach (var level in g.Levels)
            {
                var work = level.Value.ToWork(g.BuildAutomapCells?.Invoke(g, level.Value), g.Numbers.Records);
                if (level.Value == g.Here) work.Map = MarkedCellRestored(g);
                files[LevelFile(level.Key)] = work.ToBytes();
            }
            return files;
        }

        // The cell (map bit 0x800) whose wall the party's motion took away while the party stands in it
        // (PartyMotion, g_party_cell_saved): the current level's map with that wall back, null when there is none.
        [OriginalBug("DF-E65", "found in the fork's review, not in revenloft-re's list: the party entering a marked cell (map bit 0x800) takes its wall type off the map and keeps it in g_party_cell_saved, " +
                               "which no save holds, so saving while standing there wrote the cell without its wall and after loading the cell stayed open",
                     "the work file of the current level holds the cell with its wall; loading takes it off again while the party stands there (Thomas, 19.12.2026: fix)",
                     "src/game/party/move.c:585-590, src/game/level/load.c:107")]
        static Cell[] MarkedCellRestored(GameState g)
        {
            var m = g.Motion;
            var lv = g.Here.Data;
            int cell = lv.Width * m.LastRow + m.LastCol;
            if (m.LastRow < 0 || m.LastCol < 0 || m.LastCol >= lv.Width || (uint)cell >= (uint)lv.Cells.Length) return null;
            int word = lv.WordAt(cell);
            if ((word & 0x800) == 0 || (word & 0x3F) != 0) return null;
            var map = (Cell[])lv.Cells.Clone();
            word |= m.SavedCellWord & 0x3F;
            map[cell] = new Cell((byte)word, (byte)(word >> 8));
            return map;
        }

        // After loading: the party has stood in its cell already when the save holds the level; a save without it (the game's
        // start) is of a party that has not, so its first step enters the cell, and so is one made on arriving where something waits (SaveGame.CellPending).
        [OriginalBug("DF-E299", "loading in play kept the last cell of the running game: the first step after it left that cell in the loaded level (a trigger there ran, a marked cell got the wall of the old game) " +
                                "and entered anew the cell the party stood in, whose trap or trigger ran again",
                     "the loaded cell is the last cell (owner, 22 December 2026, for both games)", "src/game/party/move.c:553-590, menzo-code2 0x00043bdc")]
        static void StandInLoadedCell(GameState g, bool entered)
        {
            PartyMotion.ForgetCell(g);
            g.Motion.SavedCellWord = 0;
            if (!entered) return;
            g.Motion.LastRow = (short)(g.PartyY >> 16);
            g.Motion.LastCol = (short)(g.PartyX >> 16);
        }

        // After loading: the party standing in a marked cell whose wall the save holds takes it off as entering it does
        // (PartyMotion), without the cell's triggers, so the party does not stand in a wall (DF-E65).
        [OriginalBug("DF-E65", "found in the fork's review, not in revenloft-re's list: see the save's side",
                     "a loaded party standing in a marked cell with its wall has the wall taken off and kept as when it entered (Thomas, 19.12.2026: fix)",
                     "src/game/party/move.c:585-590")]
        static void StandInMarkedCell(GameState g)
        {
            if (g.Here == null) return;
            var lv = g.Here.Data;
            int row = (short)(g.PartyY >> 16), col = (short)(g.PartyX >> 16);
            int cell = lv.Width * row + col;
            if (row < 0 || col < 0 || col >= lv.Width || (uint)cell >= (uint)lv.Cells.Length) return;
            int word = lv.WordAt(cell);
            if ((word & 0x800) == 0 || (word & 0x3F) == 0) return;
            g.Motion.SavedCellWord = word & 0x3F;
            lv.SetWordAt(cell, word & ~0x3F);
            g.Motion.LastRow = row;
            g.Motion.LastCol = col;
        }

        /// <summary>
        /// The save image of the running game under <paramref name="name"/> (save_image_collect): quest flags, level, position,
        /// facing, effect counters, ticks, time of day, the held item, the party, the missiles, the spell panel members, the
        /// game clock, every container type's slots and mask, ambient light and boost, the item charges, the companions'
        /// templates and the open containers.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_image_collect")]
        [NotOriginal(NotOriginalKind.Inferred, "the tick count is taken once: reading it runs no clock hook here, where the original read the timer between two collections and took the blocks behind it from the state after the read")]
        [OriginalBug("B1080", "a container type without a slot list wrote its capacity's bytes from address 0", "zeros (no type of the game is without its list)", "src/res/save_fmt.c:95")]
        public static SaveGame Collect(GameState g, string name)
        {
            var s = new SaveGame
            {
                Title = name ?? "", Layout = g.SaveLayout, Level = g.Level, X = g.PartyX / 65536.0, Y = g.PartyY / 65536.0, Angle = g.Facing,
                HasTimeOfDay = true, HasGameState = true,
                QuestFlags = new byte[g.QuestFlags.Length * 4],
                DetectUndead = g.DetectUndead, DetectEnemies = g.DetectEnemies, SeeIllusions = g.SeeIllusions, DetectMagic = g.DetectMagic,
                Ticks = g.Clock.Ticks, TimeOfDay = g.Clock.TimeOfDay, HeldItem = g.HeldItem, HeldFlag = g.HeldFlag,
                MissileCount = g.MissileCount, GameClock = g.Clock.GameClock, Ambient = g.Ambient, LightBoost = g.LightBoost,
                ItemCharges = SavedCharges(g),
                BuiltIn = Array.ConvertAll(g.NpcTemplates, c => c?.Copy()),
                OpenContainers = new int[4 * g.OpenContainers.Length],
            };
            for (int i = 0; i < g.QuestFlags.Length; i++) BitConverter.GetBytes(g.QuestFlags[i]).CopyTo(s.QuestFlags, 4 * i);
            for (int m = 0; m < GameState.PartySize; m++) s.Party[m] = g.Party[m];
            int missiles = Math.Max(0, Math.Min(g.MissileCount, g.Missiles.Count));
            s.Missiles = g.Numbers.Records.ToBytes(LifeKind.Missile, g.Missiles, missiles);
            s.SpellPanelMember[0] = g.SpellPanelMember[0];
            s.SpellPanelMember[1] = g.SpellPanelMember[1];
            int types = g.Items.Containers.Length;
            s.ContainerSlots = new int[types][];
            s.ContainerMasks = new int[types];
            for (int t = 0; t < types; t++)
            {
                var slots = new int[g.Items.Containers[t].Capacity];
                var have = t < g.Containers.Length ? g.Containers[t] : null;
                if (have != null) Array.Copy(have.Slots, slots, Math.Min(slots.Length, have.Slots.Length));
                s.ContainerSlots[t] = slots;
                s.ContainerMasks[t] = have?.Mask ?? 0;
            }
            s.HasContainers = types > 0;
            if (g.SaveLayout.ContainerBonus) s.ContainerBonus = Array.ConvertAll(g.Containers, c => c.Bonus);
            for (int m = 0; m < g.OpenContainers.Length; m++)
            {
                var c = g.OpenContainers[m];
                s.OpenContainers[4 * m] = c.Kind;
                s.OpenContainers[4 * m + 1] = c.Type;
                s.OpenContainers[4 * m + 2] = c.State;
                s.OpenContainers[4 * m + 3] = (sbyte)c.Item;      // DF-E4: the save keeps the low byte
            }
            s.CellPending = CellPending(g);
            g.Story?.Saving(s);
            return s;
        }

        // The item charges the file has room for.
        static int[] SavedCharges(GameState g)
        {
            var charges = new int[g.SaveLayout.EndBlocksFromEnd < 0 ? g.ItemCharges.Length : Math.Min(g.ItemCharges.Length, g.SaveLayout.Charges)];
            Array.Copy(g.ItemCharges, charges, charges.Length);
            return charges;
        }

        // Whether the party stands in a cell it has not entered yet, as after an exit, and something there happens on entering.
        [NotOriginal(NotOriginalKind.Addition, "the original's saves do not tell it (rest of DF-E299): saved at once after arriving, the trigger of the cell would be lost with the load; Strahd has about twenty such arrivals, Menzoberranzan two")]
        static bool CellPending(GameState g)
        {
            int row = (short)(g.PartyY >> 16), col = (short)(g.PartyX >> 16);
            if (g.Here == null || g.Motion.LastRow == row && g.Motion.LastCol == col) return false;
            var there = g.Here.Objects.Find(col, row);
            return there != null && (there.Kind == CellObjects.KindMarker || g.Here.Objects.IsExit(there) || there.Kind == CellObjects.KindSpinner
                                     || there.Kind == g.LevelLayout?.PushKind || there.Kind == g.LevelLayout?.PitKind);
        }

        /// <summary>
        /// Loads slot <paramref name="slot"/> into the running game as save_read does: options, step movement, the active
        /// hand and the random numbers stay; the slot's levels replace the visited ones; then the saved level is entered.
        /// The slot is read whole first: <paramref name="loaded"/> is false, and the game untouched, when the slot holds no
        /// readable save (DF-E60); <paramref name="gameFile"/> then gets what the game's own LEVELS.DAT threw when the save
        /// reads and only its level, which the slot does not hold, does not. A sequence: entering the level may say something.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_read")]
        [OriginalBug("DF-E60", "found in the fork's reading of the original, not in revenloft-re's list: loading emptied the work folder before it knew whether the slot held a save; " +
                               "on an empty or unreadable slot the game went on with every visited level coming back as in LEVELS.DAT (figures alive again, items twice)",
                     "the slot is read whole (SAVE.DAT and every level) before anything of the game changes; an empty or unreadable slot leaves the game as it was (Thomas, 19.12.2026)",
                     "src/game/save/save.c:367, :457")]
        public static IEnumerable<Request> Load(GameState g, ISaveStore store, int slot, Out<bool> loaded, Out<Exception> gameFile = null)
        {
            loaded.Value = false;
            bool reads = Read(g, store, slot, out var save, out var levels, out var problem);
            if (gameFile != null) gameFile.Value = problem;
            if (!reads) yield break;
            g.Levels.Clear();
            foreach (var level in levels) g.Levels[level.Number] = level;
            g.Here = null;
            yield return Request.Call(g.ReadSave(save));
            StandInLoadedCell(g, !save.CellPending && levels.Exists(l => l.Number == save.Level));
            if (!save.CellPending) StandInMarkedCell(g);
            g.Autosaving.Restart(g.Level);      // the area is not new: a load makes no save, which would take the place of an older one
            loaded.Value = true;
        }

        /// <summary>Whether slot <paramref name="slot"/> holds a save this game can load.</summary>
        public static bool Readable(GameState g, ISaveStore store, int slot) => Read(g, store, slot, out _, out _, out _);

        // The slot read whole: SAVE.DAT with the game's layout and every LEVnnn.DAT as a level; false when there is no
        // SAVE.DAT, a file (LEVELS.DAT too) does not read, the containers do not split by the game's capacities or the saved level is
        // neither in the slot nor in the game; gameFile then says what LEVELS.DAT threw.
        [NotOriginal(NotOriginalKind.Addition, "a slot whose container block does not split by the game's capacities or whose level the game does not have is not loaded " +
                                               "(the original read such a file over the game's values and entered a level outside LEVELS.DAT's table)")]
        static bool Read(GameState g, ISaveStore store, int slot, out SaveGame save, out List<LevelState> levels, out Exception gameFile)
        {
            save = null;
            gameFile = null;
            levels = new List<LevelState>();
            if (g.SaveLayout == null) return false;
            var files = store.ReadSlot(slot);
            if (files == null) return false;
            try
            {
                foreach (var f in files)
                {
                    if (string.Equals(f.Key, SaveFile, StringComparison.OrdinalIgnoreCase))
                        save = SaveGame.Parse(f.Value, g.SaveLayout);
                    else if (LevelNumber(f.Key) is int n)
                    {
                        if (g.LevelLayout == null) return false;
                        var work = LevelWork.Parse(f.Value, n, g.LevelLayout);
                        if (g.RegionData != null && g.LevelLayout.Regions?.Level == n) work.Level.ReadRegions(g.RegionData);
                        levels.Add(LevelState.FromWork(n, work, g.Numbers));
                    }
                }
                if (save == null || !save.HasGameState) return false;
                var capacities = Array.ConvertAll(g.Items.Containers, c => c.Capacity);
                if (capacities.Length > 0 && !save.ReadContainers(capacities)) return false;
                int saved = save.Level;
                if (levels.Exists(l => l.Number == saved)) return true;
            }
            catch (Exception) { return false; }   // whatever a damaged file makes the readers throw
            try { return g.LevelSource?.Invoke(save.Level) != null; }
            catch (Exception e)
            {
                gameFile = e;
                return false;
            }
        }

        // The level number of a work file's name, LEV000.DAT to LEV999.DAT (any case); null for another file.
        static int? LevelNumber(string name)
        {
            if (name.Length != 10 || !name.StartsWith("LEV", StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".DAT", StringComparison.OrdinalIgnoreCase))
                return null;
            int n = 0;
            for (int i = 3; i < 6; i++)
            {
                if (name[i] < '0' || name[i] > '9') return null;
                n = n * 10 + name[i] - '0';
            }
            return n;
        }

        /// <summary>The name saved in slot <paramref name="slot"/> (up to its zero byte), or "" when the slot holds no SAVE.DAT.</summary>
        [PortedFrom("revenloft-re", "src/res/fmtfile.c", "save_fmt_read_name")]
        public static string SlotName(ISaveStore store, int slot)
        {
            var b = store.ReadFile(slot, SaveFile);
            if (b == null) return "";
            int len = 0;
            while (len < SaveGame.TitleSize && len < b.Length && b[len] != 0) len++;
            return Encoding.GetEncoding(28591).GetString(b, 0, len);
        }
    }
}
