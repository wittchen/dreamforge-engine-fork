// SPDX-License-Identifier: GPL-3.0-only
// Puts the pictures of a game's HD package (Formats/HdPackage) into its HD folder, and tells whether they are there
// (docs/hd-textures.md, "Ready-made pictures"). Loading the package is the game list's part (Runtime/Launcher/HdDownload).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>A package a player can load for a game, on the fork's GitHub.</summary>
    [NotOriginal(NotOriginalKind.Addition, "HD pictures and German texts the player can load; the original has only its own")]
    public class PackageInfo
    {
        /// <summary>The tag of the GitHub release that holds the package, apart from the program's own releases.</summary>
        public string Release;
        /// <summary>The package's file name in that release.</summary>
        public string File;
        /// <summary>Its size in bytes.</summary>
        public long Size;
        /// <summary>Its SHA-256 in small hex digits; a file with another one is never unpacked.</summary>
        public string Sha256;
    }

    /// <summary>Which HD package belongs to a game; the values come from tools/hd_package.</summary>
    [NotOriginal(NotOriginalKind.Addition, "HD pictures the player can load; the original has only its own art")]
    public sealed class HdPackageInfo : PackageInfo
    {
        /// <summary>How many pictures it holds.</summary>
        public int Pictures;
    }

    /// <summary>What is in a game's HD folder, measured against its package.</summary>
    public sealed class HdPicturesStatus
    {
        /// <summary>Nothing is left to load: the package was unpacked here, or as many pictures as it holds are here anyway.</summary>
        public bool InPlace;
        /// <summary>How many of the package's pictures didn't fit this copy of the game when it was unpacked.</summary>
        public int NotMatching;
        public int Pictures;
    }

    public sealed class HdUnpackResult
    {
        public int Written;
        /// <summary>There already, whatever their content: they stay as they are.</summary>
        public int Kept;
        /// <summary>Locked with another original than this copy of the game (another edition), so left out.</summary>
        public int NotMatching;
    }

    [NotOriginal(NotOriginalKind.Addition, "HD pictures the player can load; the original has only its own art")]
    public static class HdInstall
    {
        /// <summary>The note left in the HD folder: whose pictures these are, and what was unpacked.</summary>
        public const string NoteName = "hd-pictures.txt";
        const string PartEnding = ".part";
        const string PackageKey = "package", EditionKey = "edition", NotMatchingKey = "not matching";

        /// <summary>
        /// Looks at the HD folder. In place are the pictures when there are as many as the package holds, less those the
        /// note of this very package says don't fit: so a folder made by hand counts, and one emptied later doesn't. Nor does
        /// one with the package still in it and no such note: a run was stopped there. What didn't fit another edition of
        /// <paramref name="game"/> than <see cref="Unpack"/> would read now may fit this one, so it doesn't count (null: it does).
        /// </summary>
        public static HdPicturesStatus Look(string hdFolder, HdPackageInfo package, string game = null)
        {
            var status = new HdPicturesStatus { Pictures = package.Pictures };
            bool unpacked = false;
            string note = Path.Combine(hdFolder, NoteName);
            if (File.Exists(note))
            {
                var map = DataPaths.Parse(File.ReadAllText(note));
                unpacked = map.TryGetValue(PackageKey, out string sha) && sha == package.Sha256;
                bool sameEdition = game == null || !map.TryGetValue(EditionKey, out string edition)     // no such line: an older note
                                   || string.Equals(edition, Edition(game), StringComparison.OrdinalIgnoreCase);
                if (unpacked && sameEdition && map.TryGetValue(NotMatchingKey, out string n) && int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out int not))
                    status.NotMatching = Math.Min(not, package.Pictures);
            }
            int there = 0;
            for (int res = 0; res <= 9; res++)
            {
                var folder = new DirectoryInfo(Path.Combine(hdFolder, "RES" + res));
                if (!folder.Exists) continue;
                foreach (var f in folder.EnumerateFiles())
                    if (HdPackage.IsPictureName(f.Name, out _) && IsThere(f)) there++;
            }
            status.InPlace = there >= package.Pictures - status.NotMatching && (unpacked || !File.Exists(Path.Combine(hdFolder, package.File + PartEnding)));
            return status;
        }

        /// <summary>The key of the edition whose originals <see cref="Unpack"/> reads.</summary>
        static string Edition(string game) => DataPaths.OwnKey(DataPaths.Load(out _), game);

        /// <summary>An empty file is what a power cut can leave of a picture, so it counts as missing; a link has no size of its own on Windows and counts.</summary>
        internal static bool IsThere(FileInfo f) => f.Exists && (f.Length > 0 || (f.Attributes & FileAttributes.ReparsePoint) != 0);

        /// <summary>
        /// Unpacks <paramref name="packageFile"/> into <paramref name="hdFolder"/> with the originals of <paramref name="game"/>.
        /// A picture that is there already stays, one that doesn't fit this copy of the game is left out and counted. Each file
        /// is written beside its place first and then renamed, so a stop leaves whole pictures only and the next run goes on.
        /// <paramref name="resFile"/> gives the path of a RES file by name ("RES3") or null (default: the game's own folders from
        /// data-path.txt, whatever edition is played: the package was made from the English one); <paramref name="progress"/>
        /// gets the pictures done and all of them. Throws what the disk or a broken package throws, and OperationCanceledException.
        /// </summary>
        public static HdUnpackResult Unpack(string packageFile, HdPackageInfo info, string game, string hdFolder,
                                            Action<int, int> progress = null, CancellationToken cancel = default, Func<string, string> resFile = null)
        {
            resFile ??= name => DataPaths.FindFile(DataPaths.OwnFolders(DataPaths.Load(out _), game), name);
            string edition = Edition(game);
            var result = new HdUnpackResult();
            var originals = new Dictionary<string, ResFile>();
            using var stream = new FileStream(packageFile, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
            var package = HdPackage.Open(stream);
            if (package.Game != game) throw new InvalidDataException($"the package is for {package.Game}, not for {game}");
            string partEnding = "." + Guid.NewGuid().ToString("N").Substring(0, 8) + PartEnding;   // of this run alone: a second DreamForge may be unpacking too
            int done = 0;
            foreach (var e in package.Entries)
            {
                cancel.ThrowIfCancellationRequested();
                progress?.Invoke(done++, package.Entries.Count);
                string folder = Path.Combine(hdFolder, e.ResName), target = Path.Combine(folder, e.Name);
                if (IsThere(new FileInfo(target))) { result.Kept++; continue; }
                if (!originals.TryGetValue(e.ResName, out var res))
                    originals[e.ResName] = res = resFile(e.ResName) is string path ? ResFile.Open(path) : null;
                var picture = res != null && e.Entry < res.Entries.Count && res.Entries[e.Entry].Kind != ResEntryKind.Invalid
                    ? package.Read(e, res.ReadEntry(res.Entries[e.Entry])) : null;
                if (picture == null) { result.NotMatching++; continue; }
                Directory.CreateDirectory(folder);
                string part = target + partEnding;
                try
                {
                    File.WriteAllBytes(part, picture.ToPng());
                    if (File.Exists(target) && !IsThere(new FileInfo(target))) File.Delete(target);
                    File.Move(part, target);   // refuses when the file has come in the meantime
                }
                catch (Exception problem)
                {
                    try { File.Delete(part); } catch (Exception) { }
                    if (problem is IOException && IsThere(new FileInfo(target))) { result.Kept++; continue; }
                    throw;
                }
                result.Written++;
            }
            progress?.Invoke(done, package.Entries.Count);
            WriteNote(hdFolder, info, package, edition, result);
            return result;
        }

        /// <summary>A package's notice as comment lines of a note that <see cref="DataPaths.Parse"/> reads.</summary>
        internal static string Commented(string notice)
        {
            var text = new StringBuilder();
            foreach (string line in notice.Replace("\r", "").TrimEnd('\n').Split('\n')) text.Append(("# " + line).TrimEnd()).Append('\n');
            return text.ToString();
        }

        static void WriteNote(string hdFolder, HdPackageInfo info, HdPackage package, string edition, HdUnpackResult result)
        {
            var text = new StringBuilder(Commented(package.Notice));
            text.Append($"#\n# Written by DreamForge, which reads the lines below to know that these pictures are in place.\n");
            text.Append($"release = {info.Release}\n{PackageKey} = {info.Sha256}\n{EditionKey} = {edition}\npictures = {package.Entries.Count}\n{NotMatchingKey} = {result.NotMatching}\n");
            Directory.CreateDirectory(hdFolder);
            string note = Path.Combine(hdFolder, NoteName), part = note + PartEnding;
            File.WriteAllText(part, text.ToString());
            if (File.Exists(note)) File.Delete(note);   // the engine's own file, from an earlier run
            File.Move(part, note);
        }
    }
}
