// SPDX-License-Identifier: GPL-3.0-only
// The first-time setup: finds a game's files on Steam or in a folder the player chose, unpacks the parts that are only on
// its CD image into a folder of the engine's own and writes data-path.txt (docs/first-time-setup.md).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// The edition of a game in another language that the engine plays beside the English one (S: the German one). Its
    /// files stand in data-path.txt under a key of their own; saves, options and HD pictures are the game's.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "one engine for both editions of a game; the original's German edition is a program of its own")]
    public sealed class GameEdition
    {
        /// <summary>The language in settings.json and behind the game's key ("de": strahd-de.install).</summary>
        public string Language;
        /// <summary>The language's name in the Steam launcher's catalog and on the game's tile ("Deutsch").</summary>
        public string Name;
        /// <summary>The SHA-256 of the edition's CODE.2 in small hex digits: it tells the edition where no catalog does.</summary>
        public string ProgramSha256;

        public string Key(string game) => game + "-" + Language;

        /// <summary>True when the CODE.2 in <paramref name="install"/> is this edition's.</summary>
        public bool IsIn(string install)
        {
            using (var file = File.OpenRead(DataPaths.FindFile(new[] { install }, GameSetup.InstallMarker)))
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").Equals(ProgramSha256, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Where one game's files are, as <see cref="GameSetup.FindOnSteam"/> or <see cref="GameSetup.FromFolder"/> found them.</summary>
    public sealed class GameSource
    {
        /// <summary>The key in data-path.txt: the game's, or its other edition's (<see cref="GameEdition.Key"/>).</summary>
        public string Key;
        /// <summary>The installed game's folder, the one that holds CODE.2: data-path.txt's "key.install". Only ever read.</summary>
        public string InstallFolder;
        /// <summary>The game's CD image, or null when none was found; its parts go to data-path.txt's "key.cd".</summary>
        public string Image;
        /// <summary>
        /// The outermost folder the game was found in, which the setup never writes into: the Steam collection's folder,
        /// or the folder the player chose. Null: only the installed folder and the image's folder are kept free.
        /// </summary>
        public string ProtectedFolder;
        /// <summary>The game's language as the Steam launcher's catalog names it ("English"), or null when there is no catalog.</summary>
        public string Language;
        /// <summary>Where it was found, for the screen.</summary>
        public string Origin;
        /// <summary>Why the game can't be set up from here, or null when it can.</summary>
        public BothLanguages Problem;
        /// <summary>Something the player should know that doesn't stop the setup (another language than English, no CD image), or null.</summary>
        public BothLanguages Warning;
        /// <summary>
        /// Set by <see cref="GameSetup.FindOnSteam"/> when the game's own collection is installed and lists it, but the
        /// game can't be set up from it: why (the folder isn't there, no CD image readable, ...). Null when Steam simply
        /// doesn't have the game on this computer; the screen then says "not found" instead of this.
        /// </summary>
        public BothLanguages OnSteamBut;

        public bool CanSetUp => Problem == null;
    }

    public enum SetupOutcome { Done, Failed, Cancelled }

    /// <summary>How far <see cref="GameSetup.Install"/> is: the file it is on and the bytes of all files done so far. A new object for each report.</summary>
    public sealed class SetupProgress
    {
        /// <summary>The file's path in the CD image.</summary>
        public string File;
        /// <summary>The file's place among all files to unpack, from 1, and their count.</summary>
        public int FileNumber, FileCount;
        /// <summary>Bytes done of all files, those already there included, and of all.</summary>
        public long Bytes, TotalBytes;
    }

    /// <summary>What <see cref="GameSetup.Install"/> did. Never an exception: a failure is a value with its reason.</summary>
    public sealed class SetupResult
    {
        public SetupOutcome Outcome;
        /// <summary>One or two sentences for the screen.</summary>
        public BothLanguages Message;
        /// <summary>Something the player should know although the setup went through, or null.</summary>
        public BothLanguages Warning;
        /// <summary>The folder the CD's parts went to (data-path.txt's "key.cd"), or null when the game has no CD image.</summary>
        public string CdFolder;
        /// <summary>Files unpacked now, and files that were already there whole from an earlier run from the same image.</summary>
        public int FilesWritten, FilesKept;
        public long BytesWritten;

        public bool Ok => Outcome == SetupOutcome.Done;
    }

    /// <summary>
    /// The engine's first-time setup without a screen: the game list's setup screen calls only this. It never writes to
    /// the game's folders (the Steam or GOG install and the CD image are read); the CD's parts go to the folder the host
    /// passes for them, under the game's key, and the data-path.txt the host names gets the game's lines. Running it
    /// again keeps or repairs what it unpacked before and changes nothing else.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "the first-time setup; the original is installed from its disc by its own installer")]
    public static class GameSetup
    {
        /// <summary>docs/data-setup.md: "install" is the folder that holds CODE.2, "cd" the one that holds RES9.</summary>
        public const string InstallMarker = "CODE.2", CdMarker = "RES9";
        /// <summary>The folder in a Steam game's folder that holds its installed game (GAME/RLOFT, GAME/MENZO, ...).</summary>
        public const string GameFolderName = "GAME";
        /// <summary>The CD image's names: Steam's game.iso (any case), GOG's game.gog and gog.game. Else a folder's only *.iso.</summary>
        public static readonly string[] ImageNames = { "game.iso", "game.gog", "gog.game" };
        /// <summary>
        /// The setup's own list in a game's CD folder: the image it unpacked from and the files it wrote. A file in the
        /// folder that the list doesn't name stops the setup, so it can't take over a folder of the player's.
        /// </summary>
        public const string InventoryName = "setup-inventory.txt";

        /// <summary>
        /// The game with Steam app <paramref name="gameAppId"/> (its DLC, GameProfile.SteamAppId) in the first of the
        /// collections <paramref name="collectionAppIds"/> installed in a Steam library on this computer (or in
        /// <paramref name="steamPlaces"/>, Steam folders or libraries: <see cref="SteamLibraries.Libraries"/> once for
        /// all games, or tests and probes). The collection's launcher catalog names the game's folder per language; the
        /// English one is taken. Every collection carries the whole catalog, so the first collection that also holds the
        /// folder counts. Without the English folder the one of <paramref name="edition"/> is taken. Looks at the disks: call it off the main thread. Never null; see <see cref="GameSource.Problem"/>.
        /// </summary>
        public static GameSource FindOnSteam(string key, uint gameAppId, IEnumerable<uint> collectionAppIds, IEnumerable<string> steamPlaces = null, GameEdition edition = null)
        {
            try
            {
                var libraries = SteamLibraries.Libraries(steamPlaces ?? SteamLibraries.Candidates());
                if (libraries.Count == 0) return Fail(key, "no Steam library found on this computer");
                var problems = new List<string>();
                BothLanguages onSteamBut = null;
                foreach (uint collection in collectionAppIds ?? Array.Empty<uint>())
                {
                    string folder = SteamLibraries.AppFolder(libraries, collection, out string problem);
                    if (folder == null) { problems.Add(problem); continue; }
                    var games = SteamLauncherCatalog.Read(folder, out problem);
                    if (games == null) { problems.Add(problem); continue; }
                    var game = SteamLauncherCatalog.Find(games, gameAppId);
                    if (game == null) { problems.Add($"{folder} doesn't list app {gameAppId}"); continue; }
                    // Each collection carries the launcher's whole catalog, other collections' games included: a game whose
                    // folder isn't in this collection is looked for in the next one.
                    var source = FromCatalog(key, game, $"Steam ({folder})", folder, null, edition);
                    if (source.CanSetUp) return source;
                    problems.Add($"{folder}: {source.Problem}");
                    // Only the game's own collection counts: the others carry its entry in their catalog, not its folder.
                    if (game.ParentAppId == collection) onSteamBut = source.Problem;
                }
                var failed = Fail(key, problems.Count == 0 ? "no Steam collection to look in" : $"not found on Steam: {string.Join("; ", problems)}");
                failed.OnSteamBut = onSteamBut;
                return failed;
            }
            catch (Exception e) { return Fail(key, $"Steam can't be looked through: {e.GetType().Name}: {e.Message}"); }
        }

        /// <summary>
        /// The game in a folder the player chose: a Steam collection's folder (with Launcher/contents.json; needs
        /// <paramref name="gameAppId"/>), a game's folder (with GAME/&lt;name&gt;/CODE.2 and the CD image) or the
        /// installed game's folder itself. A catalog in the folders above names the language. With
        /// <paramref name="programFile"/> (the game's own program, GameProfile.ProgramFile) only an installed folder that
        /// holds it counts, so another game's folder is never taken for this one. With <paramref name="requiredFiles"/>
        /// (GameCheck.RequiredFiles) each of them has to be in the installed folder or in the CD image's data folder, else
        /// the source has a <see cref="GameSource.Problem"/> but keeps its <see cref="GameSource.InstallFolder"/>: the game
        /// is there, its copy is not whole. A copy of <paramref name="edition"/>, known by its program and not by a folder's
        /// name, gets that edition's key. Never null.
        /// </summary>
        public static GameSource FromFolder(string key, string folder, uint? gameAppId = null, string programFile = null, IEnumerable<string> requiredFiles = null,
                                            GameEdition edition = null)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return Fail(key, $"the folder {folder} isn't there");
                folder = WithoutTrailingSeparator(Path.GetFullPath(folder));
                if (gameAppId != null && SteamLauncherCatalog.FindFile(folder) != null)
                {
                    var games = SteamLauncherCatalog.Read(folder, out string problem);
                    if (games == null) return Fail(key, problem);
                    var game = SteamLauncherCatalog.Find(games, gameAppId.Value);
                    return game != null ? Whole(FromCatalog(key, game, $"the collection in {folder}", folder, programFile, edition), requiredFiles)
                                        : Fail(key, $"the collection in {folder} doesn't list app {gameAppId}");
                }
                var source = FromGameFolder(key, folder, $"the folder {folder}", folder, programFile);
                if (!source.CanSetUp) return source;
                source.Language = CatalogLanguage(source.InstallFolder, out string collection);
                if (collection != null) source.ProtectedFolder = collection;
                if (edition != null && edition.IsIn(source.InstallFolder)) As(source, edition);
                else if (source.Language != null && !string.Equals(source.Language, SteamLauncherCatalog.English, StringComparison.OrdinalIgnoreCase))
                    source.Warning = Join(source.Warning, new BothLanguages($"this is the {source.Language} version; the engine is written for the English one",
                                                                            $"das ist die Fassung „{source.Language}“; die Engine ist für die englische geschrieben"));
                return Whole(source, requiredFiles);
            }
            catch (Exception e) { return Fail(key, $"{folder} can't be looked through: {e.GetType().Name}: {e.Message}"); }
        }

        /// <summary>
        /// The edition of a game that isn't set up yet, beside the one that is: the catalog above
        /// <paramref name="install"/>, the folder of the edition that is, names the folder per language. Gives
        /// <paramref name="edition"/>, or with <paramref name="english"/> the English one; null when no catalog or no such
        /// folder is there, or the copy isn't whole (as for <see cref="FromFolder"/>). Reads a small list and the image's
        /// directory. Never throws.
        /// </summary>
        public static GameSource Beside(string key, string install, uint gameAppId, GameEdition edition, bool english, string programFile = null, IEnumerable<string> requiredFiles = null)
        {
            try
            {
                for (string at = install == null || !Directory.Exists(install) ? null : Parent(Path.GetFullPath(install)); at != null; at = Parent(at))
                {
                    if (SteamLauncherCatalog.FindFile(at) == null) continue;
                    var game = SteamLauncherCatalog.Find(SteamLauncherCatalog.Read(at, out _), gameAppId);
                    string language = english ? SteamLauncherCatalog.English : edition.Name;
                    if (game == null || !game.Folders.TryGetValue(language, out string folder) || folder == null) return null;
                    var source = Whole(FromGameFolder(key, folder, $"the collection in {at}", at, programFile), requiredFiles);
                    if (!source.CanSetUp) return null;
                    source.Language = language;
                    if (!english) As(source, edition);
                    return source;
                }
            }
            catch (Exception) { }                                       // a disc or list that can't be read: nothing is offered
            return null;
        }

        static GameSource As(GameSource source, GameEdition edition)
        {
            source.Key = edition.Key(source.Key);
            source.Language = edition.Name;
            return source;
        }

        // The source, or with a Problem when one of the required files is neither in its installed folder nor in its CD
        // image's data folder (the one with RES9, whose files the setup unpacks). Keeps InstallFolder: the game is there.
        static GameSource Whole(GameSource source, IEnumerable<string> requiredFiles)
        {
            if (requiredFiles == null || !source.CanSetUp) return source;
            var names = Names(source.InstallFolder);
            if (source.Image != null)
            {
                try
                {
                    using (var image = IsoImage.Open(source.Image))
                    {
                        var data = DataFolder(image);
                        if (data == null)
                        {
                            source.Problem = NoMarker(source.Image);
                            return source;
                        }
                        foreach (var c in data.Children)
                            if (!c.IsDirectory) names.Add(c.Name);
                    }
                }
                catch (Exception e)
                {
                    source.Problem = Unreadable(source.Image, e);
                    return source;
                }
            }
            var missing = new List<string>();
            foreach (string name in requiredFiles)
                if (!names.Contains(name)) missing.Add(name);
            if (missing.Count == 0) return source;
            string List(string and) => missing.Count == 1 ? missing[0] : string.Join(", ", missing.GetRange(0, missing.Count - 1)) + $" {and} " + missing[missing.Count - 1];
            source.Problem = new BothLanguages(
                $"{List("and")} {(missing.Count == 1 ? "is" : "are")} missing" + (source.Image == null ? ", and there is no CD image beside it" : " in the folder and in its CD image"),
                $"{List("und")} {(missing.Count == 1 ? "fehlt" : "fehlen")}" + (source.Image == null ? ", und daneben liegt kein CD-Abbild" : " im Ordner und in seinem CD-Abbild"));
            return source;
        }

        /// <summary>
        /// Sets the game up from <paramref name="source"/>: unpacks the files of its CD image that its installed folder
        /// lacks into <paramref name="cdFolders"/>/&lt;key&gt; and sets "key.install" and "key.cd" in the data-path.txt at
        /// <paramref name="dataPathFile"/>, keeping its other lines (a new file starts from the one the engine reads now).
        /// <paramref name="cdFolders"/> is a folder only for the discs' parts, never the player's own folder (the host:
        /// persistentDataPath/cd). A file unpacked before from the same image is kept when its size is right; files from
        /// another image are replaced; a file the setup didn't put there stops it. Each new file is written beside its
        /// place first and moved there when whole, so a stopped run leaves no half file. <paramref name="progress"/> hears
        /// about each piece on the setup's thread; <paramref name="cancel"/> stops between pieces. Refuses a folder in or
        /// around the game's folders. Never throws.
        /// </summary>
        public static SetupResult Install(GameSource source, string cdFolders, string dataPathFile, Action<SetupProgress> progress = null, CancellationToken cancel = default)
        {
            try { return InstallUnchecked(source, cdFolders, dataPathFile, progress, cancel); }
            catch (ProgressFailed e) { return Result(SetupOutcome.Failed, BothLanguages.Same(e.Message)); }
            catch (Exception e) { return Result(SetupOutcome.Failed, Broke(e)); }
        }

        static SetupResult InstallUnchecked(GameSource source, string cdFolders, string dataPathFile, Action<SetupProgress> progress, CancellationToken cancel)
        {
            if (source == null) return Result(SetupOutcome.Failed, BothLanguages.Same("nothing to set up"));
            if (!source.CanSetUp) return Result(SetupOutcome.Failed, source.Problem);
            if (!IsPlainName(source.Key)) return Result(SetupOutcome.Failed, BothLanguages.Same($"'{source.Key}' can't be a game's key"));
            if (string.IsNullOrWhiteSpace(cdFolders) || !Path.IsPathFullyQualified(cdFolders)) return Result(SetupOutcome.Failed, BothLanguages.Same($"the folder '{cdFolders}' is no full path"));
            if (string.IsNullOrWhiteSpace(dataPathFile) || !Path.IsPathFullyQualified(dataPathFile)) return Result(SetupOutcome.Failed, BothLanguages.Same($"'{dataPathFile}' is no full path for {DataPaths.FileName}"));
            string install = Path.GetFullPath(source.InstallFolder);
            string cdFolder = Path.GetFullPath(Path.Combine(cdFolders, source.Key));
            string dataPath = Path.GetFullPath(dataPathFile);
            var overlap = Overlap(source, cdFolder, dataPath);
            if (overlap != null) return Result(SetupOutcome.Failed, overlap);

            var report = new Reporter(progress);
            var result = Result(SetupOutcome.Done, null);
            var entries = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(source.Key + ".install", install) };
            if (source.Image != null)
            {
                var stopped = Unpack(source.Image, install, cdFolder, result, report, cancel);
                if (stopped != null) return stopped;
                result.CdFolder = cdFolder;
            }
            // Without an image a "key.cd" line from an earlier setup would mix another source's disc in: it goes.
            entries.Add(new KeyValuePair<string, string>(source.Key + ".cd", result.CdFolder));

            string inUse = null;
            try { DataPaths.Load(out inUse); }
            catch (Exception) { }
            if (!DataPaths.Save(dataPath, entries, out string error, inUse))
            {
                bool unpacked = result.FilesWritten + result.FilesKept > 0;
                return Result(SetupOutcome.Failed, new BothLanguages(error + (unpacked ? $" (the unpacked files stay in {cdFolder})" : ""),
                                                                     $"die Einrichtung lässt sich nicht speichern: {error}" + (unpacked ? $" (die entpackten Dateien bleiben in {cdFolder})" : "")));
            }
            string readNow = null;
            try { DataPaths.Load(out readNow); }
            catch (Exception) { }
            if (readNow != null && !SamePath(readNow, dataPath))
                result.Warning = new BothLanguages($"the engine reads {readNow} before {dataPath}, so it doesn't see this setup; remove or change that file",
                                                   $"DreamForge liest {readNow} vor {dataPath} und sieht diese Einrichtung deshalb nicht; entferne oder ändere diese Datei");
            result.Message = BothLanguages.Same(source.Image == null
                ? $"Set up from {source.Origin}; no CD image, so only the installed folder is used."
                : $"Set up from {source.Origin}: {result.FilesWritten} files unpacked ({result.BytesWritten / (1024 * 1024)} MB), {result.FilesKept} already there.");
            return result;
        }

        /// <summary>
        /// Why <see cref="Install"/> refuses to write <paramref name="source"/>'s game to <paramref name="cdFolder"/> (the
        /// game's own CD folder) and <paramref name="dataPath"/>: one of them lies in or around the game's folders. Null when
        /// neither does. Full paths.
        /// </summary>
        public static BothLanguages Overlap(GameSource source, string cdFolder, string dataPath)
        {
            var guarded = new List<string> { Path.GetFullPath(source.InstallFolder) };
            if (source.Image != null) guarded.Add(Path.GetDirectoryName(Path.GetFullPath(source.Image)));
            if (source.ProtectedFolder != null) guarded.Add(Path.GetFullPath(source.ProtectedFolder));
            foreach (string game in guarded)
            {
                if (IsInside(cdFolder, game) || IsInside(game, cdFolder))
                    return new BothLanguages($"{cdFolder} and the game's folder {game} overlap; the setup never writes to the game's folders",
                                             $"{cdFolder} und der Ordner des Spiels {game} überschneiden sich; die Einrichtung schreibt nie in die Ordner des Spiels");
                if (IsInside(dataPath, game))
                    return new BothLanguages($"{dataPath} is in the game's folder {game}; the setup never writes to the game's folders",
                                             $"{dataPath} liegt im Ordner des Spiels {game}; die Einrichtung schreibt nie in die Ordner des Spiels");
            }
            return null;
        }

        // Unpacks into cdFolder; null when it went through (counts in result), else the failed or cancelled result.
        static SetupResult Unpack(string imagePath, string install, string cdFolder, SetupResult result, Reporter report, CancellationToken cancel)
        {
            IsoImage image;
            try { image = IsoImage.Open(imagePath); }
            catch (Exception e) { return Result(SetupOutcome.Failed, Unreadable(imagePath, e)); }
            using (image)
            {
                var data = DataFolder(image);
                if (data == null) return Result(SetupOutcome.Failed, NoMarker(imagePath));
                var installed = Names(install);
                if (!data.Children.Exists(c => !c.IsDirectory && installed.Contains(c.Name)))
                    return Result(SetupOutcome.Failed, new BothLanguages($"the CD image {imagePath} shares no file with {install}: it doesn't look like this game's disc",
                                                                         $"das CD-Abbild {imagePath} hat keine Datei mit {install} gemeinsam: Es scheint nicht zu diesem Spiel zu gehören"));

                var plan = Plan(image, data, installed, cdFolder);
                var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in plan)
                {
                    if (!targets.Add(p.Relative)) return Result(SetupOutcome.Failed, new BothLanguages($"the CD image {imagePath} holds {p.Relative} twice",
                                                                                                   $"das CD-Abbild {imagePath} enthält {p.Relative} doppelt"));
                    if (!IsInside(Path.GetFullPath(p.Target), cdFolder) || SamePath(p.Target, cdFolder))
                        return Result(SetupOutcome.Failed, new BothLanguages($"{p.Entry.Path} would land outside {cdFolder}",
                                                                         $"{p.Entry.Path} würde außerhalb von {cdFolder} landen"));
                }

                // What is there already: only the setup's own files from this very image may be kept.
                var stamp = new Inventory { Image = Path.GetFullPath(imagePath), ImageSize = new FileInfo(imagePath).Length, Volume = image.VolumeId };
                var before = Inventory.Read(Path.Combine(cdFolder, InventoryName));
                bool sameImage = before != null && before.SameImage(stamp);
                if (Directory.Exists(cdFolder))
                {
                    if (HasLink(cdFolder)) return Result(SetupOutcome.Failed, new BothLanguages($"{cdFolder} holds a link to another folder; the setup writes only into a plain folder",
                                                                                              $"{cdFolder} enthält eine Verknüpfung zu einem anderen Ordner; die Einrichtung schreibt nur in einen gewöhnlichen Ordner"));
                    foreach (string f in Directory.EnumerateFiles(cdFolder, "*", SearchOption.AllDirectories))
                    {
                        string relative = Relative(cdFolder, f);
                        if (relative == InventoryName || relative.EndsWith(".part", StringComparison.OrdinalIgnoreCase)) continue;
                        if (before != null && before.Files.Contains(relative)) continue;
                        return Result(SetupOutcome.Failed, new BothLanguages($"{cdFolder} holds {relative}, which the setup didn't put there; give the discs' parts a folder of their own",
                                                                         $"in {cdFolder} liegt {relative}, das nicht von der Einrichtung stammt; gib den Teilen der CDs einen eigenen Ordner"));
                    }
                    if (before != null && !sameImage)
                        foreach (string own in before.Files)
                            TryDelete(Path.Combine(cdFolder, own));   // the setup's own files from another image
                }
                foreach (var p in plan) stamp.Files.Add(p.Relative);

                long total = 0, present = 0;
                foreach (var p in plan)
                {
                    total += p.Entry.Size;
                    if (sameImage && IsWhole(p.Target, p.Entry.Size)) present += p.Entry.Size;
                }
                long? free = FreeBytes(Path.GetDirectoryName(cdFolder));
                if (free != null && free.Value < total - present)
                    return Result(SetupOutcome.Failed, new BothLanguages($"{(total - present) / (1024 * 1024)} MB are needed in {cdFolder}, {free.Value / (1024 * 1024)} MB are free",
                                                                         $"in {cdFolder} werden {(total - present) / (1024 * 1024)} MB gebraucht, frei sind {free.Value / (1024 * 1024)} MB"));
                Directory.CreateDirectory(cdFolder);
                stamp.Write(Path.Combine(cdFolder, InventoryName));

                long done = 0;
                for (int i = 0; i < plan.Count; i++)
                {
                    var (entry, target, _) = plan[i];
                    int number = i + 1;
                    if (cancel.IsCancellationRequested) return Stopped(result, cdFolder);
                    if (sameImage && IsWhole(target, entry.Size))
                    {
                        result.FilesKept++;
                        done += entry.Size;
                        report.Send(entry.Path, number, plan.Count, done, total);
                        continue;
                    }
                    string part = target + ".part";
                    try
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(target));
                        long start = done;
                        using (var to = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            image.CopyTo(entry, to, n => report.Send(entry.Path, number, plan.Count, start + n, total), cancel);
                            to.Flush(true);
                        }
                        if (File.Exists(target)) File.Delete(target);
                        File.Move(part, target);
                    }
                    catch (OperationCanceledException)
                    {
                        TryDelete(part);
                        return Stopped(result, cdFolder);
                    }
                    catch (ProgressFailed)
                    {
                        TryDelete(part);
                        throw;
                    }
                    catch (Exception e)
                    {
                        TryDelete(part);
                        return Result(SetupOutcome.Failed, new BothLanguages($"{entry.Path} can't be unpacked to {target}: {e.GetType().Name}: {e.Message}",
                                                                             $"{entry.Path} lässt sich nicht nach {target} entpacken: {e.GetType().Name}: {e.Message}"));
                    }
                    result.FilesWritten++;
                    result.BytesWritten += entry.Size;
                    done += entry.Size;
                }
                if (plan.Count == 0) report.Send(null, 0, 0, 0, 0);
            }
            return null;
        }

        /// <summary>The image's folder that holds <see cref="CdMarker"/>, the nearest to the root (breadth first); null if none does.</summary>
        public static IsoEntry DataFolder(IsoImage image)
        {
            var queue = new Queue<IsoEntry>();
            queue.Enqueue(image.Root);
            while (queue.Count > 0)
            {
                var folder = queue.Dequeue();
                foreach (var c in folder.Children)
                    if (!c.IsDirectory && string.Equals(c.Name, CdMarker, StringComparison.OrdinalIgnoreCase)) return folder;
                foreach (var c in folder.Children)
                    if (c.IsDirectory) queue.Enqueue(c);
            }
            return null;
        }

        /// <summary>
        /// The files to unpack and where to: everything in the image's <paramref name="data"/> folder (a folder below it
        /// whole) whose name the installed folder's names <paramref name="installed"/> don't have, ignoring case. The
        /// engine looks in "install" before "cd", so a file of that name on the disc would never be read (Stone
        /// Prophet's RES9 differs on the disc, and the installed one counts). Relative is the path below the CD folder.
        /// </summary>
        public static List<(IsoEntry Entry, string Target, string Relative)> Plan(IsoImage image, IsoEntry data, ICollection<string> installed, string cdFolder)
        {
            var plan = new List<(IsoEntry, string, string)>();
            foreach (var c in data.Children)
            {
                if (installed.Contains(c.Name)) continue;
                if (!c.IsDirectory) { plan.Add((c, Path.Combine(cdFolder, c.Name), c.Name)); continue; }
                foreach (var e in image.Walk(c))
                {
                    if (e.IsDirectory) continue;
                    string relative = data.Path.Length == 0 ? e.Path : e.Path.Substring(data.Path.Length + 1);
                    plan.Add((e, Path.Combine(cdFolder, Path.Combine(relative.Split('/'))), relative));
                }
            }
            return plan;
        }

        // The game's English folder from the catalog, without one the edition's, then as FromGameFolder.
        static GameSource FromCatalog(string key, LauncherGame game, string origin, string collection, string programFile, GameEdition edition)
        {
            if (edition != null && (!game.Folders.TryGetValue(SteamLauncherCatalog.English, out string own) || own == null)
                && game.Folders.TryGetValue(edition.Name, out string other) && other != null)
            {
                var found = FromGameFolder(key, other, origin, collection, programFile);
                return found.CanSetUp ? As(found, edition) : found;
            }
            if (!game.Folders.TryGetValue(SteamLauncherCatalog.English, out string folder))
            {
                var languages = new List<string>(game.Folders.Keys);
                return Fail(key, new BothLanguages($"the Steam catalog lists no English version of {game.Title} (only: {string.Join(", ", languages)}); the engine is written for the English one",
                                                   $"der Steam-Katalog nennt keine englische Fassung von {game.Title} (nur: {string.Join(", ", languages)}); die Engine ist für die englische geschrieben"));
            }
            if (folder == null) return Fail(key, new BothLanguages($"the Steam catalog's folder of the English {game.Title} isn't there",
                                                                     $"der Ordner, den der Steam-Katalog für {game.Title} auf Englisch nennt, ist nicht da"));
            var source = FromGameFolder(key, folder, origin, collection, programFile);
            if (source.CanSetUp) source.Language = SteamLauncherCatalog.English;
            return source;
        }

        // The installed folder (with CODE.2) in or below a game's folder, and the CD image in it or above it.
        static GameSource FromGameFolder(string key, string folder, string origin, string protectedFolder, string programFile = null)
        {
            try { return FromGameFolderUnchecked(key, folder, origin, protectedFolder, programFile); }
            catch (Exception e)
            {
                return Fail(key, new BothLanguages($"{folder} can't be looked through: {e.GetType().Name}: {e.Message}", $"{folder} lässt sich nicht durchsuchen: {e.GetType().Name}: {e.Message}"));
            }
        }

        static GameSource FromGameFolderUnchecked(string key, string folder, string origin, string protectedFolder, string programFile)
        {
            string install = FindInstall(folder, programFile);
            if (install == null)
                return Fail(key, new BothLanguages($"no {InstallMarker}{(programFile != null ? " with " + programFile : "")} in {folder}, its {GameFolderName} folder or the folders in them: choose the game's folder",
                                                   $"weder {folder} noch sein Ordner {GameFolderName} noch die Ordner darin enthalten {InstallMarker}{(programFile != null ? " mit " + programFile : "")}: Wähle den Ordner des Spiels"));
            var source = new GameSource { Key = key, InstallFolder = install, Origin = origin, ProtectedFolder = protectedFolder };
            // From the installed folder up to the chosen one, and at least two folders up (Steam: <game>/GAME/<name>, the
            // image in <game>). Only there a folder's single *.iso counts; above the chosen folder only the known names.
            int up = 0;
            for (string at = install; at != null && (IsInside(at, folder) || up <= 2); at = Parent(at), up++)
            {
                source.Image = FindImage(at, IsInside(at, folder));
                if (source.Image != null) break;
            }
            if (source.Image == null) source.Warning = new BothLanguages($"no CD image found in {folder}: only the installed files are used", $"kein CD-Abbild in {folder} gefunden: Nur die installierten Dateien werden benutzt");
            return source;
        }

        // folder itself, then GAME, then GAME/*, then folder/*: the first that holds CODE.2, and programFile when it is given.
        static string FindInstall(string folder, string programFile)
        {
            bool Holds(string at) => DataPaths.FindFile(new[] { at }, InstallMarker) != null && (programFile == null || DataPaths.FindFile(new[] { at }, programFile) != null);
            if (Holds(folder)) return folder;
            var places = new List<string>();
            string game = SteamLibraries.FindChild(folder, GameFolderName, true);
            if (game != null)
            {
                places.Add(game);
                places.AddRange(Sorted(Directory.GetDirectories(game)));
            }
            places.AddRange(Sorted(Directory.GetDirectories(folder)));
            foreach (string p in places)
            {
                try { if (Holds(p)) return p; }
                catch (UnauthorizedAccessException) { }   // a folder beside the game's that may not be read (Windows: C:\Config.Msi)
            }
            return null;
        }

        static string FindImage(string folder, bool anyIso)
        {
            foreach (string name in ImageNames)
            {
                string f = DataPaths.FindFile(new[] { folder }, name);
                if (f != null) return f;
            }
            if (!anyIso) return null;
            string only = null;
            foreach (string f in Directory.EnumerateFiles(folder))
            {
                if (!f.EndsWith(".iso", StringComparison.OrdinalIgnoreCase)) continue;
                if (only != null) return null;
                only = f;
            }
            return only;
        }

        // The language that the nearest Steam catalog above the installed folder gives the game folder holding it, and
        // the catalog's collection folder; nulls without one.
        static string CatalogLanguage(string install, out string collection)
        {
            collection = null;
            for (string at = Parent(install); at != null; at = Parent(at))
            {
                if (SteamLauncherCatalog.FindFile(at) == null) continue;
                var games = SteamLauncherCatalog.Read(at, out _);
                if (games == null) return null;
                foreach (var g in games)
                    foreach (var lang in g.Folders)
                        if (lang.Value != null && IsInside(install, lang.Value))
                        {
                            collection = at;
                            return lang.Key;
                        }
                return null;
            }
            return null;
        }

        /// <summary>True when <paramref name="path"/> is <paramref name="folder"/> or lies below it (full paths; case ignored, to be safe on every file system).</summary>
        public static bool IsInside(string path, string folder)
        {
            string p = path.TrimEnd('/', '\\'), f = folder.TrimEnd('/', '\\');
            if (f.Length == 0) return true;   // the root of a Unix file system
            if (string.Equals(p, f, StringComparison.OrdinalIgnoreCase)) return true;
            return p.Length > f.Length && p.StartsWith(f, StringComparison.OrdinalIgnoreCase) && (p[f.Length] == '/' || p[f.Length] == '\\');
        }

        static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a).TrimEnd('/', '\\'), Path.GetFullPath(b).TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }

        // A full path without a separator at its end, unless it is a root ("/", "D:\").
        static string WithoutTrailingSeparator(string path)
        {
            string root = Path.GetPathRoot(path) ?? "";
            string trimmed = path.TrimEnd('/', '\\');
            return trimmed.Length < root.Length ? root : trimmed;
        }

        // A key that is one plain folder name and a valid data-path.txt key part.
        static bool IsPlainName(string key) =>
            !string.IsNullOrWhiteSpace(key) && key.Trim() == key && key != "." && key != ".." && key[0] != '#'
            && key.IndexOfAny(new[] { '/', '\\', ':', '=', '\n', '\r', '\0' }) < 0;

        static HashSet<string> Names(string folder)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string f in Directory.EnumerateFileSystemEntries(folder)) names.Add(Path.GetFileName(f));
            return names;
        }

        static string Relative(string folder, string file) =>
            file.Substring(folder.TrimEnd('/', '\\').Length + 1).Replace('\\', '/');

        // True when the folder or a folder below it is a link (symbolic link or junction) to somewhere else.
        static bool HasLink(string folder)
        {
            if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) return true;
            foreach (string d in Directory.EnumerateDirectories(folder, "*", SearchOption.AllDirectories))
                if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) return true;
            return false;
        }

        static bool IsWhole(string file, long size)
        {
            try { return File.Exists(file) && new FileInfo(file).Length == size; }
            catch (Exception) { return false; }
        }

        // Free bytes on the drive that holds folder (the longest drive root above it), or null when unknown.
        static long? FreeBytes(string folder)
        {
            long? free = null;
            int best = -1;
            try
            {
                foreach (var d in DriveInfo.GetDrives())
                {
                    try
                    {
                        string root = d.RootDirectory.FullName;
                        if (root.Length > best && IsInside(folder, root) && d.IsReady)
                        {
                            free = d.AvailableFreeSpace;
                            best = root.Length;
                        }
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { return null; }
            return free;
        }

        static string Parent(string path)
        {
            try { return Path.GetDirectoryName(path.TrimEnd('/', '\\')); }
            catch (Exception) { return null; }
        }

        static IEnumerable<string> Sorted(string[] folders)
        {
            Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
            return folders;
        }

        static void TryDelete(string file)
        {
            try { if (File.Exists(file)) File.Delete(file); }
            catch (Exception) { }
        }

        static BothLanguages Join(BothLanguages a, BothLanguages b) => a == null ? b : new BothLanguages(a.English + "; " + b.English, a.German + "; " + b.German);

        static BothLanguages NoMarker(string image) => new BothLanguages($"the CD image {image} has no {CdMarker}", $"im CD-Abbild {image} fehlt {CdMarker}");

        static BothLanguages Unreadable(string image, Exception e) =>
            new BothLanguages($"the CD image {image} can't be read: {e.GetType().Name}: {e.Message}", $"das CD-Abbild {image} lässt sich nicht lesen: {e.GetType().Name}: {e.Message}");

        internal static BothLanguages Broke(Exception e) =>
            new BothLanguages($"the setup failed: {e.GetType().Name}: {e.Message}", $"die Einrichtung ist fehlgeschlagen: {e.GetType().Name}: {e.Message}");

        static GameSource Fail(string key, BothLanguages problem) => new GameSource { Key = key, Problem = problem };

        // A game that isn't there: only the log gets the reason.
        static GameSource Fail(string key, string problem) => Fail(key, BothLanguages.Same(problem));

        static SetupResult Result(SetupOutcome outcome, BothLanguages message) => new SetupResult { Outcome = outcome, Message = message };

        static SetupResult Stopped(SetupResult so, string cdFolder) => new SetupResult
        {
            Outcome = SetupOutcome.Cancelled, FilesWritten = so.FilesWritten, FilesKept = so.FilesKept, BytesWritten = so.BytesWritten, CdFolder = cdFolder,
            Message = BothLanguages.Same($"Stopped; the {so.FilesWritten + so.FilesKept} whole files in {cdFolder} stay, and the next run goes on from there."),
        };

        // The host's progress handler; an exception from it ends the setup as a failure, not as an exception.
        sealed class Reporter
        {
            readonly Action<SetupProgress> handler;
            public Reporter(Action<SetupProgress> handler) { this.handler = handler; }

            public void Send(string file, int number, int count, long bytes, long total)
            {
                if (handler == null) return;
                try { handler(new SetupProgress { File = file, FileNumber = number, FileCount = count, Bytes = bytes, TotalBytes = total }); }
                catch (Exception e) { throw new ProgressFailed($"the progress handler failed: {e.GetType().Name}: {e.Message}"); }
            }
        }

        sealed class ProgressFailed : Exception
        {
            public ProgressFailed(string message) : base(message) { }
        }

        // The setup's list in a CD folder: "image", "size" and "volume" of the image, then one "file" line per file.
        sealed class Inventory
        {
            public string Image, Volume;
            public long ImageSize;
            public readonly HashSet<string> Files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public bool SameImage(Inventory other) =>
                string.Equals(Image, other.Image, StringComparison.OrdinalIgnoreCase) && ImageSize == other.ImageSize && Volume == other.Volume;

            public static Inventory Read(string file)
            {
                if (!File.Exists(file)) return null;
                var inv = new Inventory();
                foreach (string raw in File.ReadAllLines(file))
                {
                    int eq = raw.IndexOf('=');
                    if (raw.StartsWith("#") || eq <= 0) continue;
                    string key = raw.Substring(0, eq).Trim(), value = raw.Substring(eq + 1).Trim();
                    if (key == "image") inv.Image = value;
                    else if (key == "size") long.TryParse(value, out inv.ImageSize);
                    else if (key == "volume") inv.Volume = value;
                    else if (key == "file" && value.Length > 0) inv.Files.Add(value);
                }
                return inv;
            }

            public void Write(string file)
            {
                var sb = new StringBuilder("# DreamForge's first-time setup unpacked these files from this CD image; it changes only them.\n");
                sb.Append("image = ").Append(Image).Append('\n').Append("size = ").Append(ImageSize).Append('\n').Append("volume = ").Append(Volume).Append('\n');
                foreach (string f in Files) sb.Append("file = ").Append(f).Append('\n');
                File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
            }
        }
    }
}
