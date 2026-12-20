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
    /// The music's groups (RES5) and its timbre library come from the same game.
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
        readonly Dictionary<int, byte[]> groups = new Dictionary<int, byte[]>();
        TimbreLibrary timbres;
        bool timbresRead;
        string game, folderOverride;

        /// <summary>The RES file of the music (snd_music_set_res_type: 5).</summary>
        public const int MusicFile = 5;

        /// <summary>The FM music's timbre library, one name in every game (music.c snd_music_load_timbres).</summary>
        public const string TimbreFile = "SAMPLE.AD";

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
            groups.Clear();
            timbres = null;
            timbresRead = false;
        }

        /// <summary>
        /// The whole entry <paramref name="sample"/> of RES file <paramref name="file"/> when it is a digital sound (type
        /// 4), or null; a file that isn't there or can't be read is logged once and stays silent.
        /// </summary>
        public byte[] Read(int file, int sample)
        {
            var e = Entry(file, sample, 4, out var res);
            return e == null ? null : Guard(file, () => res.ReadEntry(e));
        }

        /// <summary>
        /// The XMIDI file of song group <paramref name="group"/> (an entry of RES5, type 3, its payload after the u32
        /// length), or null. The same group gives the same array until another game is named, so a caller can tell a
        /// group it has sent already by the reference.
        /// </summary>
        public byte[] ReadMusic(int group)
        {
            if (groups.TryGetValue(group, out byte[] known)) return known;
            var e = Entry(MusicFile, group, 3, out var res);
            if (e == null) return null;
            if (e.PayloadOffset < 0)
            {
                warn($"[SOUND] RES{MusicFile} entry {group}: {e.Problem ?? "no music data"}");
                return null;
            }
            byte[] data = Guard(MusicFile, () => res.ReadPayload(e));
            if (data != null) groups[group] = data;
            return data;
        }

        /// <summary>
        /// The game's timbre library (<see cref="TimbreFile"/>), read once per game; null when it isn't there or can't be
        /// read, logged once (the FM music then plays without timbres; the original stopped with "Timber file not found").
        /// </summary>
        public TimbreLibrary Timbres()
        {
            if (timbresRead) return timbres;
            timbresRead = true;
            string path = resolve(game, TimbreFile, folderOverride, out string error);
            if (path == null)
            {
                warn($"[SOUND] {TimbreFile} not found ({error}): the music has no timbres");
                return null;
            }
            try
            {
                var library = new TimbreLibrary(File.ReadAllBytes(path));
                if (library.Count < 0) warn($"[SOUND] {TimbreFile} is damaged: some timbres may be missing");
                return timbres = library;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                warn($"[SOUND] {TimbreFile} can't be read ({ex.Message}): the music has no timbres");
                return null;
            }
        }

        /// <summary>Entry <paramref name="index"/> of RES file <paramref name="file"/> when it is an "EH" entry of <paramref name="type"/>, or null.</summary>
        ResEntry Entry(int file, int index, int type, out ResFile res)
        {
            res = Guard(file, () => Open(file));
            if (res == null || index < 0 || index >= res.Entries.Count) return null;
            var e = res.Entries[index];
            return e.Kind == ResEntryKind.Eh && e.Type == type ? e : null;
        }

        /// <summary>RES file <paramref name="file"/>, opened once; null (and logged once) when it isn't there.</summary>
        ResFile Open(int file)
        {
            if (missing.Contains(file)) return null;
            if (files.TryGetValue(file, out var res)) return res;
            string path = resolve(game, "RES" + file, folderOverride, out string error);
            if (path == null)
            {
                missing.Add(file);
                warn($"[SOUND] RES{file} not found ({error}): its sounds stay silent");
                return null;
            }
            return files[file] = ResFile.Open(path);
        }

        /// <summary><paramref name="read"/> on file <paramref name="file"/>; a read error makes the file silent from then on, logged once.</summary>
        T Guard<T>(int file, Func<T> read) where T : class
        {
            if (missing.Contains(file)) return null;
            try
            {
                return read();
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
