// SPDX-License-Identifier: GPL-3.0-only
// The game's options file (GAME.OPT) as a file of the user's: where the host keeps it (Unity: the user's folder of the
// game, never the game's own folder), read and written whole.
using System;
using System.IO;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>
    /// An <see cref="IOptionsStore"/> over the file <see cref="Path"/>: reading gives null when there is none (or it can't
    /// be read); writing replaces it whole, makes its folder when there is none and gives false when it can't be written.
    /// The bytes go into a file beside it first, which then takes the file's place, so a write cut off halfway leaves the
    /// old file as it was.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "GAME.OPT is kept in the user's folder (the host names it), written through a file beside it that takes its place; the original wrote GAME.OPT in the game's folder in place (res_options_write)")]
    public sealed class FileOptionsStore : IOptionsStore
    {
        /// <summary>The options file's path.</summary>
        public string Path { get; }

        public FileOptionsStore(string path)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("the options file needs a path", nameof(path));
            Path = path;
        }

        public byte[] Read()
        {
            try { return File.Exists(Path) ? File.ReadAllBytes(Path) : null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public bool Write(byte[] bytes)
        {
            if (bytes == null) return false;
            string part = Path + ".part";
            try
            {
                string folder = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path));
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                File.WriteAllBytes(part, bytes);
                if (File.Exists(Path)) File.Replace(part, Path, null);
                else File.Move(part, Path);
                return true;
            }
            catch (IOException) { TryDelete(part); return false; }
            catch (UnauthorizedAccessException) { TryDelete(part); return false; }
            catch (NotSupportedException) { TryDelete(part); return false; }
        }

        static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
