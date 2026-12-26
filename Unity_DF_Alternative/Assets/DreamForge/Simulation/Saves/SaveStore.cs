// SPDX-License-Identifier: GPL-3.0-only
// Where the saves of a game lie (docs/architecture.md, "Files"): the slots SAVE00 to SAVE13 as sets of files, each a
// SAVE.DAT and one LEVnnn.DAT per level visited (revenloft-re src/res/slotdir.c, the folders of the original). The
// simulation reads and writes them only through ISaveStore; one implementation in memory for tests, one with System.IO
// for the game.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The slots of a game's saves: slot 0 the quick save, 1 to 10 the ten slots of the save screen, 11 to 13 the saves the game makes by itself. A slot is a set of
    /// files by name (upper case as DOS writes them; looked up regardless of case).
    /// </summary>
    public interface ISaveStore
    {
        /// <summary>Whether slot <paramref name="slot"/> holds a SAVE.DAT (save_list_slots: else the slot shows "EMPTY").</summary>
        bool Exists(int slot);

        /// <summary>When slot <paramref name="slot"/>'s SAVE.DAT was written, in local time; null when the slot holds none.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the menu over the play screen shows it beside the name; the save itself holds only the game's time")]
        DateTime? SavedAt(int slot);

        /// <summary>The bytes of file <paramref name="name"/> in slot <paramref name="slot"/>, null when there is no such file.</summary>
        byte[] ReadFile(int slot, string name);

        /// <summary>Every file of slot <paramref name="slot"/> by name, read whole; null when the slot holds no file.</summary>
        IReadOnlyDictionary<string, byte[]> ReadSlot(int slot);

        /// <summary>
        /// Makes <paramref name="files"/> the whole content of slot <paramref name="slot"/>: files the slot held and
        /// <paramref name="files"/> does not name are gone. All or nothing: false, and the slot as it was, when it cannot
        /// be written (DF-E64: the original emptied the slot first).
        /// </summary>
        bool ReplaceSlot(int slot, IReadOnlyDictionary<string, byte[]> files);
    }

    /// <summary>The slots in memory, for tests: nothing touches a disk.</summary>
    [NotOriginal(NotOriginalKind.Addition, "the saves in memory for tests (docs/architecture.md, Files: one implementation in memory)")]
    public sealed class MemorySaveStore : ISaveStore
    {
        readonly Dictionary<int, Dictionary<string, byte[]>> slots = new Dictionary<int, Dictionary<string, byte[]>>();

        /// <summary>When set, <see cref="ReplaceSlot"/> fails and leaves the slot as it was (a full disk, for tests).</summary>
        public bool Full;

        public bool Exists(int slot) => ReadFile(slot, SaveGames.SaveFile) != null;

        /// <summary>The time a save gets: a minute after the one before, unless a test sets it.</summary>
        public DateTime Now = DateTime.UnixEpoch;
        readonly Dictionary<int, DateTime> times = new Dictionary<int, DateTime>();

        public DateTime? SavedAt(int slot) => Exists(slot) ? times[slot] : (DateTime?)null;

        public byte[] ReadFile(int slot, string name)
        {
            if (!slots.TryGetValue(slot, out var files)) return null;
            foreach (var f in files)
                if (string.Equals(f.Key, name, StringComparison.OrdinalIgnoreCase)) return (byte[])f.Value.Clone();
            return null;
        }

        public IReadOnlyDictionary<string, byte[]> ReadSlot(int slot)
        {
            if (!slots.TryGetValue(slot, out var files) || files.Count == 0) return null;
            var copy = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files) copy[f.Key] = (byte[])f.Value.Clone();
            return copy;
        }

        public bool ReplaceSlot(int slot, IReadOnlyDictionary<string, byte[]> files)
        {
            if (Full) return false;
            var copy = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files) copy[f.Key] = (byte[])f.Value.Clone();
            slots[slot] = copy;
            times[slot] = Now;
            Now = Now.AddMinutes(1);
            return true;
        }
    }
}
