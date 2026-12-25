// SPDX-License-Identifier: GPL-3.0-only
// The saves on disk (docs/architecture.md, "Files"): the slots SAVE00 to SAVE10 as folders under one folder of the
// player's, as the original keeps them beside its program (revenloft-re src/res/slotdir.c). A second folder, the
// game's own, is only read: a slot the player's folder does not hold is read from there, so the game's start save
// shows until the player saves into its slot. Nothing is ever written there.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>The slots as folders on disk, written only under <see cref="Root"/>.</summary>
    [NotOriginal(NotOriginalKind.Addition, "the saves lie in the player's folder with the game's folder read as a fall-back (stage saves, Thomas, 19.12.2026); the original keeps them in the game's folder")]
    public sealed class FolderSaveStore : ISaveStore
    {
        /// <summary>The folder the slots are written to.</summary>
        public string Root { get; }
        /// <summary>The folder slots are read from when <see cref="Root"/> does not hold them; null for none. Never written.</summary>
        public string ReadOnlyFallback { get; }

        /// <summary>Slots written under <paramref name="root"/>, read from <paramref name="readOnlyFallback"/> when root lacks them; root may not lie in it.</summary>
        public FolderSaveStore(string root, string readOnlyFallback = null)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            ReadOnlyFallback = readOnlyFallback;
            if (readOnlyFallback != null && Inside(Root, readOnlyFallback))
                throw new ArgumentException("the saves' folder lies in the folder that is only read", nameof(root));
        }

        public bool Exists(int slot) => FindFile(SlotFolder(slot), SaveGames.SaveFile) != null;

        public DateTime? SavedAt(int slot)
        {
            string file = FindFile(SlotFolder(slot), SaveGames.SaveFile);
            return file != null ? File.GetLastWriteTime(file) : (DateTime?)null;
        }

        public byte[] ReadFile(int slot, string name)
        {
            string file = FindFile(SlotFolder(slot), name);
            try { return file != null ? File.ReadAllBytes(file) : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public IReadOnlyDictionary<string, byte[]> ReadSlot(int slot)
        {
            string folder = SlotFolder(slot);
            if (folder == null) return null;
            try
            {
                var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                foreach (string f in Directory.GetFiles(folder)) files[Path.GetFileName(f)] = File.ReadAllBytes(f);
                return files.Count > 0 ? files : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>
        /// Writes <paramref name="files"/> (names in upper case, as DOS writes them) into a new folder beside the slot's,
        /// then puts it in the slot's place and removes the old one; false, and the slot as it was, when a step before that
        /// fails. A slot is saved once the new folder has its place: an old folder that cannot be removed stays beside it
        /// and goes with the next save.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/slotdir.c", "res_slot_prepare")]
        [PortedFrom("revenloft-re", "src/res/slotdir.c", "res_slot_copy")]
        [OriginalBug("DF-E64", "the slot's folder was emptied before the copy, so a copy that failed lost the slot's save (the fork's find)",
                     "a new folder is written whole and only then takes the slot's place", "src/res/slotdir.c:49-53")]
        public bool ReplaceSlot(int slot, IReadOnlyDictionary<string, byte[]> files)
        {
            string name = SaveGames.SlotFolder(slot);
            string target = Path.Combine(Root, name), fresh = target + ".new", old = target + ".old";
            Recover(name);
            string existing = Find(Root, name);
            bool moved = false;
            try
            {
                Directory.CreateDirectory(Root);
                if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                Directory.CreateDirectory(fresh);
                foreach (var f in files) File.WriteAllBytes(Path.Combine(fresh, f.Key.ToUpperInvariant()), f.Value);
                if (existing != null)
                {
                    if (Directory.Exists(old)) Directory.Delete(old, true);
                    Directory.Move(existing, old);
                    moved = true;
                }
                Directory.Move(fresh, target);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException)
            {
                try
                {
                    if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
                    if (moved && !Directory.Exists(existing) && Directory.Exists(old)) Directory.Move(old, existing);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                return false;
            }
            try { if (moved) Directory.Delete(old, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return true;
        }

        // A replace cut off between its two moves (the program ended) leaves the old folder as name.old and none called
        // name: it takes its place again, so the slot keeps its save.
        void Recover(string name)
        {
            string old = Path.Combine(Root, name + ".old");
            try { if (Find(Root, name) == null && Directory.Exists(old)) Directory.Move(old, Path.Combine(Root, name)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Whether folder `folder` is `parent` or lies in it.
        static bool Inside(string folder, string parent)
        {
            string f = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string p = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return f.StartsWith(p, StringComparison.OrdinalIgnoreCase);
        }

        // The slot's folder: the player's if there is one, else the game's; null when neither holds it.
        string SlotFolder(int slot)
        {
            string name = SaveGames.SlotFolder(slot);
            Recover(name);
            return Find(Root, name) ?? (ReadOnlyFallback != null ? Find(ReadOnlyFallback, name) : null);
        }

        // Folder `name` in `parent`, found regardless of case; null when there is none.
        static string Find(string parent, string name)
        {
            try
            {
                if (!Directory.Exists(parent)) return null;
                foreach (string d in Directory.GetDirectories(parent))
                    if (string.Equals(Path.GetFileName(d), name, StringComparison.OrdinalIgnoreCase)) return d;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        // File `name` in `folder`, found regardless of case; null when there is none.
        static string FindFile(string folder, string name)
        {
            if (folder == null) return null;
            try
            {
                foreach (string f in Directory.GetFiles(folder))
                    if (string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase)) return f;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }
    }
}
