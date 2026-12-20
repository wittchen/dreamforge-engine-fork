// SPDX-License-Identifier: GPL-3.0-only
// The sound output's access to the RES files of the game that plays, Unity-free.
using System;
using System.Collections.Generic;
using System.IO;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Audio
{
    /// <summary>
    /// The sound entries of the game that plays: RES files opened once and kept, a file that isn't there or can't be read
    /// logged once and silent from then on. The sound output lasts the whole run of the program, across the scenes of
    /// several games, so <see cref="Use"/> names the game whose files count; another game (or data folder) starts afresh.
    /// Only the main thread calls it.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the engine's file access for the sound output; the original read its sound resources through res_get from its one game folder")]
    public sealed class SoundFiles
    {
        /// <summary>Finds the full path of file <paramref name="name"/> of game <paramref name="game"/> (DataPaths.Resolve), or null with an <paramref name="error"/>.</summary>
        public delegate string Resolve(string game, string name, string folderOverride, out string error);

        readonly Resolve resolve;
        readonly Action<string> warn;
        readonly Dictionary<int, ResFile> files = new Dictionary<int, ResFile>();
        readonly HashSet<int> missing = new HashSet<int>();
        string game, folderOverride;

        /// <summary>Files found through <paramref name="resolve"/>; <paramref name="warn"/> takes the warnings.</summary>
        public SoundFiles(Resolve resolve, Action<string> warn)
        {
            this.resolve = resolve ?? throw new ArgumentNullException(nameof(resolve));
            this.warn = warn ?? (_ => { });
        }

        /// <summary>The game whose files count from now on; a game or data folder other than the last forgets the files opened.</summary>
        public void Use(string gameKey, string dataFolderOverride)
        {
            if (gameKey == game && dataFolderOverride == folderOverride) return;
            game = gameKey;
            folderOverride = dataFolderOverride;
            files.Clear();
            missing.Clear();
        }

        /// <summary>
        /// The whole entry <paramref name="sample"/> of RES file <paramref name="file"/> when it is a digital sound (type
        /// 4), or null; a file that isn't there or can't be read is logged once and stays silent.
        /// </summary>
        public byte[] Read(int file, int sample)
        {
            if (missing.Contains(file)) return null;
            try
            {
                if (!files.TryGetValue(file, out var res))
                {
                    string path = resolve(game, "RES" + file, folderOverride, out string error);
                    if (path == null)
                    {
                        missing.Add(file);
                        warn($"[SOUND] RES{file} not found ({error}): its sounds stay silent");
                        return null;
                    }
                    files[file] = res = ResFile.Open(path);
                }
                if (sample < 0 || sample >= res.Entries.Count) return null;
                var e = res.Entries[sample];
                return e.Kind == ResEntryKind.Eh && e.Type == 4 ? res.ReadEntry(e) : null;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException)
            {
                missing.Add(file);
                warn($"[SOUND] RES{file} can't be read ({ex.Message}): its sounds stay silent");
                return null;
            }
        }
    }
}
