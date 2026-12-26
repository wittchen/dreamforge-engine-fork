// SPDX-License-Identifier: GPL-3.0-only
// Puts the German texts of a game's package (Formats/TextPackage) beside the game as texte.txt, and tells whether they are
// to be offered (docs/translation.md, "The package"). Loading the package is the game list's part (Runtime/Launcher/HdDownload).
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    [NotOriginal(NotOriginalKind.Addition, "German texts the player can load; the original has them in English only")]
    public static class TextInstall
    {
        /// <summary>The tag of the GitHub release that holds the text packages (the owner, 26 December 2026: they go out with 0.7.0). Null: the game list offers nothing.</summary>
        public static readonly string Release = "texts-1";

        /// <summary>The note left beside texte.txt: what the translation is, and which file was written.</summary>
        public const string NoteName = "texte-hinweis.txt";
        const string PackageKey = "package", TextsKey = "texts";

        /// <summary>
        /// Whether the package has something for <paramref name="folder"/>: no texte.txt is there, or one that was written here
        /// from another package and not changed since. Any other texte.txt is the player's own and stays.
        /// </summary>
        public static bool Due(string folder, PackageInfo package)
        {
            string texts = Path.Combine(folder, GameTranslation.FileName), note = Path.Combine(folder, NoteName);
            if (!HdInstall.IsThere(new FileInfo(texts))) return true;
            if (!File.Exists(note)) return false;
            var map = DataPaths.Parse(File.ReadAllText(note));
            return map.TryGetValue(PackageKey, out string from) && from != package.Sha256
                   && map.TryGetValue(TextsKey, out string written) && written == Sha256(File.ReadAllBytes(texts));
        }

        /// <summary>
        /// Opens <paramref name="packageFile"/> with the player's files of <paramref name="game"/> and writes texte.txt into
        /// <paramref name="folder"/>, whole or not at all, and only while it is <see cref="Due"/>. Null when the texts are
        /// there, else why the package doesn't open. <paramref name="resFile"/> as in <see cref="HdInstall.Unpack"/>. Throws
        /// what the disk or a broken package throws, and OperationCanceledException.
        /// </summary>
        public static BothLanguages Install(string packageFile, PackageInfo info, string game, string folder, CancellationToken cancel = default, Func<string, string> resFile = null)
        {
            resFile ??= name => DataPaths.FindFile(DataPaths.OwnFolders(DataPaths.Load(out _), game), name);
            var package = TextPackage.Open(File.ReadAllBytes(packageFile));
            if (package.Game != game) throw new InvalidDataException($"the package is for {package.Game}, not for {game}");
            var originals = new byte[package.Entries.Count][];
            foreach (var group in package.Entries.Select((e, i) => (e.Entry, Name: "RES" + e.Res, At: i)).GroupBy(e => e.Name))
            {
                string path = resFile(group.Key);
                if (path == null) return new BothLanguages($"your copy of the game has no {group.Key}.", $"deiner Kopie des Spiels fehlt {group.Key}.");
                try
                {
                    var res = ResFile.Open(path);
                    foreach (var e in group) originals[e.At] = res.ReadEntry(res.Entries[e.Entry]);
                }
                catch (Exception e) when (e is InvalidDataException || e is EndOfStreamException || e is ArgumentException)     // cut off or another file
                {
                    return new BothLanguages($"{group.Key} of your copy isn't the original's.", $"{group.Key} deiner Kopie ist nicht die des Originals.");
                }
            }
            byte[] texts = package.Read(originals);
            if (texts == null) return new BothLanguages("they only open with the original's files; those of your copy differ.", "sie gehen nur mit den Dateien des Originals auf; die deiner Kopie weichen ab.");

            string note = HdInstall.Commented(package.Notice) + "#\n# Written by DreamForge, which reads the lines below to know its own texte.txt from one of yours.\n"
                          + $"release = {info.Release}\n{PackageKey} = {info.Sha256}\n{TextsKey} = {Sha256(texts)}\n";
            string target = Path.Combine(folder, GameTranslation.FileName), noteTarget = Path.Combine(folder, NoteName);
            string ending = "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".part";     // of this run alone, as in HdInstall
            Directory.CreateDirectory(folder);
            try
            {
                // Both beside their places first: a full disk shows here, before anything changes.
                Write(target + ending, texts);
                Write(noteTarget + ending, new UTF8Encoding(false).GetBytes(note));
                cancel.ThrowIfCancellationRequested();
                if (!Due(folder, info)) return null;      // the player's own has come in the meantime
                Put(target + ending, target);
                Put(noteTarget + ending, noteTarget);
            }
            finally
            {
                foreach (string part in new[] { target + ending, noteTarget + ending })
                    try { File.Delete(part); } catch (Exception) { }
            }
            return null;
        }

        static void Write(string path, byte[] bytes)
        {
            using var to = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            to.Write(bytes, 0, bytes.Length);
            to.Flush(true);
        }

        static void Put(string part, string target)
        {
            if (File.Exists(target)) File.Replace(part, target, null);
            else File.Move(part, target);     // refuses when a file has come in the meantime
        }

        static string Sha256(byte[] bytes)
        {
            using var sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2")));
        }
    }
}
