// SPDX-License-Identifier: GPL-3.0-only
// The game list, the first picture of a player build (issue #2, docs/data-setup.md, "Player builds"): a tile per game
// with its title picture from its own files, its state, Play and, with two editions, the language; settings below; at the bottom the first-time setup
// (docs/first-time-setup.md), top right the update line (AppUpdate). "What's new" shows the releases in its place
// (NewsPage). "-game <key>" skips the list, and with it all of them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using DreamForge.Core;
using DreamForge.Data;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Settings;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.Launcher
{
    [NotOriginal(NotOriginalKind.Addition, "one engine program with a game list; the original starts each game with its own program")]
    public sealed class GameLauncher : MonoBehaviour
    {
        // Laid out on a 2560 x 1440 canvas and scaled to the window, as in the approved picture (launcher-b-grafik.png).
        const float CanvasWidth = 2560, CanvasHeight = 1440;
        const float Left = 160, ListWidth = 1640, TileGap = 40, TileTop = 260, PictureHeight = 390, InfoHeight = 300;

        static readonly Color Background = new Color(0.08f, 0.09f, 0.11f), Panel = new Color(0.14f, 0.15f, 0.19f);
        static readonly Color TextColour = new Color(0.92f, 0.92f, 0.92f), Dim = new Color(0.55f, 0.57f, 0.62f);
        static readonly Color ReadyColour = new Color(0.45f, 0.80f, 0.45f), WarningColour = new Color(0.95f, 0.75f, 0.30f);
        static readonly Color ButtonColour = new Color(0.30f, 0.42f, 0.70f), ButtonOff = new Color(0.22f, 0.23f, 0.27f);
        static readonly Color NoPicture = new Color(0.25f, 0.26f, 0.30f);

        sealed class Game
        {
            public GameProfile Profile;
            public GameCheckResult Check;
            public Texture2D Picture;
            /// <summary>The game's HD folder and what it holds, for "Get HD pictures"; null when the game can't start, has no package or no HD folder can be named.</summary>
            public string HdFolder;
            public HdPicturesStatus Hd;
            /// <summary>data-path.txt names the game's English files and those of its other edition (GameProfile.Edition): the tile has the language switch.</summary>
            public bool BothEditions;
            /// <summary>The edition the switch can set up: it lies in the launcher's catalog beside the one data-path.txt names; else null.</summary>
            public GameSource OtherEdition;
        }

        readonly List<Game> games = new List<Game>();
        readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        /// <summary>"-game" with a bad value: shown above the list.</summary>
        string argumentError;
        /// <summary>Set when a data-path.txt was found but couldn't be read: why. The setup then stays off, so it can't write over that file.</summary>
        string dataPathError;
        /// <summary>The data-path.txt read at the last check, or null: a game it names keeps the check's own message on its tile.</summary>
        Dictionary<string, string> dataPathMap;
        /// <summary>settings.json; the settings row changes it and writes it at once.</summary>
        EngineSettings engineSettings;
        /// <summary>Set when settings.json couldn't be read or written: shown in the settings row.</summary>
        string settingsError;
        GUIStyle heading, subheading, title, status, button, buttonOff, small, version, news, newsBar, newsThumb;
        /// <summary>The page "What's new"; it is shown in the list's place while <see cref="newsOpen"/>.</summary>
        NewsPage newsPage;
        bool newsOpen;

        void Awake()
        {
            if (!Application.isEditor)
            {
                string key = GameProfile.KeyFromArguments(Environment.GetCommandLineArgs(), out argumentError);
                if (key != null)
                {
                    GameStart.Begin(key);
                    return;
                }
                if (argumentError != null) Debug.LogError("[Launcher] " + argumentError);
            }
            // Not in the editor: there the repository's data-path.txt counts, and the setup's own file in persistentDataPath
            // would be read before it from then on, without a word (UnityDataPaths). A click test sets folders of its own.
            if (!Application.isEditor)
            {
                setupCdFolders = UnityDataPaths.SetupCdFolders;
                setupDataPathFile = UnityDataPaths.SetupDataPathFile;
            }
            // Back from a game in the same process (GameStart.Leave): its mouse look holds the pointer until its scene is gone.
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            AddCamera();
            CheckGames();
            LookOnSteam();
            AppUpdate.Updater?.Check();
            engineSettings = EngineSettings.Load(UnityDataPaths.SettingsFile, line => Debug.Log("[Launcher] " + line));
            settingsError = engineSettings.Problem;
            if (!Application.isEditor) NewsAfterUpdate();
        }

        /// <summary>
        /// Opens "What's new" once after an update (owner's choice, 25.12.2026). Only in a release build, whose version is
        /// the newest on the page, and only when settings.json could be written, or it would open at every start.
        /// </summary>
        void NewsAfterUpdate()
        {
            newsPage = OpenNews();
            string version = Application.version;
            if (version != newsPage.Newest || engineSettings.NewsShown == version) return;
            try
            {
                newsOpen = engineSettings.NewsDue(version, File.Exists(UnityDataPaths.SettingsFile) || dataPathMap != null, UnityDataPaths.SettingsFile);
                Debug.Log($"[Launcher] news of {version}: {(newsOpen ? "shown after the update" : "not shown, installed for the first time")}");
            }
            catch (Exception e) { Debug.LogWarning($"[Launcher] news of {version} not shown, {EngineSettings.FileName} can't be written: {e.Message}"); }
        }

        /// <summary>The list draws with IMGUI only; a camera clears the window (and keeps the editor's "No cameras rendering" away).</summary>
        void AddCamera()
        {
            var cam = gameObject.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            cam.cullingMask = 0;
        }

        /// <summary>
        /// Checks every game once. Nothing here may throw: an exception in Awake would leave the list empty and the
        /// window dark, so an unreadable data-path.txt or a broken title picture becomes a message instead.
        /// </summary>
        void CheckGames()
        {
            Dictionary<string, string> map = null;
            string used = null;
            try
            {
                map = DataPaths.Load(out used);
                Debug.Log(map == null ? $"[Launcher] no {DataPaths.FileName}; looked in: {string.Join("; ", DataPaths.Candidates())}"
                                      : $"[Launcher] {DataPaths.FileName}: {used}");
            }
            catch (Exception e)
            {
                dataPathError = $"{DataPaths.FileName} can't be read: {e.GetType().Name}: {e.Message}";
                Debug.LogError($"[Launcher] {dataPathError}");
            }
            dataPathMap = map;
            foreach (var profile in GameProfile.All)
            {
                var game = new Game
                {
                    Profile = profile,
                    Check = GameCheck.Check(map, profile.Key, profile.LevelCount, path => LevelsFile.Open(path).Count, dataPathError,
                                            profile.View?.SkyPictures,
                                            profile.World != null ? path => SaveGame.Open(path, profile.Saves) : (Action<string>)null),
                };
                if (game.Check.CanStart)
                {
                    try { game.Picture = LoadPicture(profile); }
                    catch (Exception e) { Debug.LogWarning($"[Launcher] {profile.Key}: no title picture: {e.GetType().Name}: {e.Message}"); }
                    try { LookForHdPictures(game); }
                    catch (Exception e) { Debug.LogWarning($"[HD] {profile.Key}: the HD folder can't be looked at: {e.GetType().Name}: {e.Message}"); }
                }
                LookForEditions(game);
                Debug.Log($"[Launcher] {profile.Key}: {game.Check.Readiness}" + (game.Picture != null ? ", title picture" : "")
                          + (game.BothEditions || game.OtherEdition != null ? $", played as {DataPaths.EditionKey(map, profile.Key)}" : ""));
                games.Add(game);
            }
        }

        Texture2D LoadPicture(GameProfile profile)
        {
            var p = profile.TitlePicture;
            if (p == null) return null;
            byte[] rgba = p.Read(profile.Key, out int w, out int h, out string error);
            if (rgba == null)
            {
                Debug.LogWarning($"[Launcher] {profile.Key}: no title picture: {error}");
                return null;
            }
            var flipped = new byte[rgba.Length];   // the texture wants the bottom row first
            for (int y = 0; y < h; y++) Buffer.BlockCopy(rgba, y * w * 4, flipped, (h - 1 - y) * w * 4, w * 4);
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = $"RES{p.Group} entry {p.Entry} (title picture)", filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            made.Add(texture);   // before loading: OnDestroy frees it also when loading throws
            texture.LoadRawTextureData(flipped);
            texture.Apply(false, true);
            return texture;
        }

        void OnDestroy()
        {
            setupCancel?.Cancel();   // a game started from the list: a setup still running stops between two pieces
            foreach (var job in hdJobs.Values) job.Cancel();   // and so do HD pictures being loaded; the next click goes on
            FolderDialog.Close();    // and a folder dialog of another program still open closes
            FreeMade();
        }

        void FreeMade()
        {
            foreach (var o in made)
                if (o != null) Destroy(o);
            made.Clear();
        }

        // ---- languages ----
        // The switch on the tile of a game that has two editions (GameProfile.Edition). It chooses whose files are played
        // (DataPaths.EditionKey, settings.json "languages"); an edition not set up yet is set up by the first click on it.

        /// <summary>The setup's line before a click on the switch set an edition up; it comes back when the edition is there. Else null.</summary>
        SetupView lineBeforeEdition;

        void LookForEditions(Game game)
        {
            var edition = game.Profile.Edition;
            string key = game.Profile.Key;
            if (edition == null || !FirstTimeSetup.Named(dataPathMap, key)) return;
            bool english = DataPaths.IsNamed(dataPathMap, key), other = DataPaths.IsNamed(dataPathMap, edition.Key(key));
            game.BothEditions = english && other;
            if (!game.BothEditions && game.Profile.SteamAppId != null && dataPathMap.TryGetValue((english ? key : edition.Key(key)) + ".install", out string install))
                game.OtherEdition = GameSetup.Beside(key, install, game.Profile.SteamAppId.Value, edition, !english, game.Profile.ProgramFile, GameCheck.RequiredFiles);
        }

        /// <summary>The switch in the corner of the title picture; off (<paramref name="idle"/> false) while something runs, as Play is.</summary>
        void DrawLanguages(Game game, Rect picture, bool idle)
        {
            var edition = game.Profile.Edition;
            if (!game.BothEditions && (game.OtherEdition == null || setupDataPathFile == null)) return;
            // The look on Steam hands its own line over when it ends: no setup starts meanwhile.
            if (!game.BothEditions && setup.Stage == SetupStage.Looking) idle = false;
            bool english = DataPaths.EditionKey(dataPathMap, game.Profile.Key) == game.Profile.Key;
            const float width = 150, height = 56, margin = 16;
            var at = new Rect(picture.xMax - margin - 2 * width, picture.y + margin, width, height);
            Side(at, SteamLauncherCatalog.English, english, null);
            Side(new Rect(at.x + width, at.y, width, height), edition.Name, !english, edition.Language);

            void Side(Rect r, string name, bool on, string language)
            {
                if (!idle && !on) GUI.Label(r, name, Colour(buttonOff, Dim));
                else if (GUI.Button(r, name, on ? button : buttonOff) && !on) mainThread.Enqueue(() => ChooseEdition(game, language));   // not while the tiles are drawn
            }
        }

        /// <summary>Plays the game in <paramref name="language"/> (null: English) from now on, or sets that edition up first.</summary>
        void ChooseEdition(Game game, string language)
        {
            if (game.BothEditions)
            {
                SetLanguage(game.Profile.Key, language);
                CheckAgain();
                return;
            }
            var scan = new SetupScan();
            var forSetup = ForSetup(game);
            forSetup.Title += $" ({game.OtherEdition.Language})";
            scan.Found.Add((forSetup, game.OtherEdition));
            lineBeforeEdition ??= setup;
            setup = new SetupView { Stage = SetupStage.Found, Scan = scan };
            StartSetup();
        }

        /// <summary>Writes the language a game is played in, or the news are read in (<see cref="NewsKey"/>), to settings.json; null: English.</summary>
        void SetLanguage(string key, string language)
        {
            var languages = engineSettings.Languages;
            languages.TryGetValue(key, out string now);
            if (now == language) return;
            string next = language;
            Toggle(() =>
            {
                languages.TryGetValue(key, out string was);
                if (next == null) languages.Remove(key);
                else languages[key] = next;
                next = was;
            }, () => $"{key} in {language ?? "English"}");
            DataPaths.Languages = new Dictionary<string, string>(languages);
        }

        /// <summary>Checks every game again, with its title picture.</summary>
        void CheckAgain()
        {
            FreeMade();
            games.Clear();
            tinted.Clear();
            heading = null;
            foreach (var ended in hdJobs.Where(j => !j.Value.Running).ToList()) hdJobs.Remove(ended.Key);     // what it left may be another folder's now
            CheckGames();
        }

        // ---- HD pictures ----
        // "Get HD pictures" on a tile loads the game's package and makes the pictures from it and the player's original
        // (HdPicturesJob, docs/hd-textures.md). Only a click goes on the network; one game at a time.

        /// <summary>The last run of each game since the list opened, by the game's key.</summary>
        readonly Dictionary<string, HdPicturesJob> hdJobs = new Dictionary<string, HdPicturesJob>();

        bool HdRunning => hdJobs.Values.Any(j => j.Running);

        static void LookForHdPictures(Game game)
        {
            var package = game.Profile.HdPictures;
            string folder = package != null ? DataPaths.HdFolder(game.Profile.Key, null) : null;
            if (folder == null) return;
            game.Hd = HdInstall.Look(folder, package, game.Profile.Key);
            game.HdFolder = folder;
            Debug.Log($"[HD] {game.Profile.Key}: {HdPicturesJob.Line(null, game.Hd, package)}; {folder}");
        }

        /// <summary>
        /// The tile's line on the HD pictures from <paramref name="top"/> down, its bar and its button right of Play. Without
        /// <paramref name="canStart"/> (another run, a setup, an update) the button of a game that isn't loading is off, as Play is.
        /// </summary>
        void DrawHdPictures(Game game, Rect info, float top, bool canStart)
        {
            if (game.HdFolder == null) return;
            string key = game.Profile.Key;
            var package = game.Profile.HdPictures;
            hdJobs.TryGetValue(key, out var job);
            var view = job?.Now;
            var there = view?.Status ?? game.Hd;
            bool running = view != null && (view.Stage == HdStage.Loading || view.Stage == HdStage.Writing), failed = view?.Stage == HdStage.Failed;
            var colour = running ? TextColour : failed ? WarningColour : !there.InPlace ? Dim : there.NotMatching == 0 ? ReadyColour : WarningColour;
            GUI.Label(new Rect(info.x + 24, top, info.width - 48, info.y + 200 - top), HdPicturesJob.Line(view, there, package), Colour(status, colour));
            var get = new Rect(info.x + 224, info.y + 200, info.width - 248, 76);
            if (running)
            {
                Bar(new Rect(info.x + 24, top + 40, info.width - 48, 12), view.Total > 0 ? (float)view.Done / view.Total : 0);
                if (GUI.Button(get, "Cancel", buttonOff)) job.Cancel();
            }
            else if (failed || !there.InPlace)
            {
                string text = failed ? "Try again" : "Get HD pictures";
                if (!canStart) GUI.Label(get, text, Colour(buttonOff, Dim));
                else if (GUI.Button(get, text, buttonOff))
                    hdJobs[key] = HdPicturesJob.Start(key, package, game.HdFolder, new HdDownload(), line => Debug.Log("[HD] " + line));
            }
        }

        // ---- first-time setup ----
        // Looking reads Steam's lists only and starts by itself; setting up writes (the CD images' parts, data-path.txt) and
        // starts on the player's click. Both run off the main thread and hand a new SetupView over for each change.

        enum SetupStage { None, Looking, Found, NothingFound, Choosing, FolderProblem, Running, Failed, Cancelled, Done }

        sealed class SetupView
        {
            public SetupStage Stage;
            public SetupScan Scan;
            public SetupRunProgress Progress;
            /// <summary>
            /// Failed: the sentence for the line. Done: a warning (another data-path.txt is read first), or null.
            /// FolderProblem: why nothing could be set up from the chosen folder.
            /// </summary>
            public string Message;
            /// <summary>The folder the player chose, when the games of <see cref="Scan"/> come from there; null: from Steam.</summary>
            public FolderScan Folder;
        }

        volatile SetupView setup = new SetupView { Stage = SetupStage.None };
        CancellationTokenSource setupCancel;
        /// <summary>Where a setup writes (UnityDataPaths: persistentDataPath/cd and persistentDataPath/data-path.txt); null in the editor, so no setup is offered there.</summary>
        string setupCdFolders, setupDataPathFile;
        /// <summary>Set by the setup's thread when it ends: the main thread checks the games again (Update).</summary>
        volatile bool setupEnded;

        /// <summary>What the setup looks for (FirstTimeSetup.Wanted): games that can't start, that Steam sells and that data-path.txt doesn't name.</summary>
        List<SetupGame> NotReady() => FirstTimeSetup.Wanted(GamesForSetup(), dataPathMap);

        List<(SetupGame Game, bool CanStart)> GamesForSetup() =>
            games.Select(g => (ForSetup(g), g.Check.CanStart)).ToList();

        static SetupGame ForSetup(Game g) => new SetupGame { Key = g.Profile.Key, Title = g.Profile.Title, SteamAppId = g.Profile.SteamAppId, ProgramFile = g.Profile.ProgramFile, Edition = g.Profile.Edition };

        void LookOnSteam()
        {
            // Not in the editor: there the repository's data-path.txt counts, and the setup's own file in persistentDataPath
            // would be read before it from then on, without a word (UnityDataPaths).
            if (Application.isEditor) return;
            var wanted = NotReady();
            if (wanted.Count == 0 || dataPathError != null) return;
            setup = new SetupView { Stage = SetupStage.Looking };
            var profiles = GameProfile.All.ToDictionary(p => p.Key);
            Task.Run(() =>
            {
                try
                {
                    IReadOnlyList<string> libraries = null;
                    try { libraries = SteamLibraries.Libraries(SteamLibraries.Candidates()); }
                    catch (Exception e) { Debug.LogWarning($"[Setup] Steam's libraries can't be read: {e.GetType().Name}: {e.Message}"); }
                    var scan = FirstTimeSetup.Look(wanted, g => SteamCollections.Find(profiles[g.Key], libraries));
                    foreach (var (g, source) in scan.Found) Debug.Log($"[Setup] {g.Key}: found, {source.Origin}" + (source.Warning != null ? $"; {source.Warning}" : ""));
                    foreach (var (g, detail, _) in scan.NotFound) Debug.Log($"[Setup] {g.Key}: not found: {detail}");
                    setup = new SetupView { Stage = scan.Found.Count > 0 ? SetupStage.Found : SetupStage.NothingFound, Scan = scan };
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    setup = new SetupView { Stage = SetupStage.None };
                }
            });
        }

        void StartSetup()
        {
            var view = setup;
            var scan = view.Scan;
            if (scan == null || scan.Found.Count == 0 || setupDataPathFile == null || view.Stage == SetupStage.Running) return;
            string cdFolders = setupCdFolders, dataPathFile = setupDataPathFile;
            var folder = view.Folder;
            setupCancel = new CancellationTokenSource();
            var token = setupCancel.Token;
            setup = new SetupView { Stage = SetupStage.Running, Scan = scan, Folder = folder };
            Debug.Log($"[Setup] setting up {string.Join(", ", scan.Found.Select(f => f.Game.Key))} into {cdFolders}, {dataPathFile}");
            Task.Run(() =>
            {
                try { RunSetup(scan, folder, cdFolders, dataPathFile, token); }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    setup = new SetupView { Stage = SetupStage.Failed, Scan = scan, Folder = folder, Message = $"The setup failed: {e.GetType().Name}: {e.Message}" };
                }
                finally { setupEnded = true; }
            });
        }

        void RunSetup(SetupScan scan, FolderScan folder, string cdFolders, string dataPathFile, CancellationToken token)
        {
            var run = FirstTimeSetup.Run(scan.Found, (source, progress, cancel) => GameSetup.Install(source, cdFolders, dataPathFile, progress, cancel),
                                         p => setup = new SetupView { Stage = SetupStage.Running, Scan = scan, Folder = folder, Progress = p }, token);
            foreach (var (g, r) in run.Done) Debug.Log($"[Setup] {g.Key}: {r.Message}" + (r.Warning != null ? $" Warning: {r.Warning}" : ""));
            if (run.Ok)
                setup = new SetupView { Stage = SetupStage.Done, Scan = scan, Folder = folder, Message = run.Done.Select(d => d.Result.Warning).FirstOrDefault(w => w != null) };
            else
            {
                Debug.Log($"[Setup] {run.StoppedAt.Key}: {run.Stop.Outcome}: {run.Stop.Message}");
                setup = run.Stop.Outcome == SetupOutcome.Cancelled
                    ? new SetupView { Stage = SetupStage.Cancelled, Scan = scan, Folder = folder }
                    : new SetupView { Stage = SetupStage.Failed, Scan = scan, Folder = folder, Message = $"{run.StoppedAt.Title} couldn't be set up: {run.Stop.Message}" };
            }
        }

        const string FolderTitle = "Choose the folder of a game: the one with its files or its CD image";

        /// <summary>
        /// Choose folder: offered while a game can't start and Steam has nothing (more) to set up (owner's choice,
        /// 21.12.2026: only when Steam has nothing), never in the editor (no setup there) and never while a data-path.txt
        /// can't be read (the setup could write over it).
        /// </summary>
        bool CanChoose(SetupStage stage) =>
            setupDataPathFile != null && dataPathError == null && FolderDialog.Available && games.Any(g => !g.Check.CanStart)
            && (stage == SetupStage.None || stage == SetupStage.NothingFound || stage == SetupStage.Done || stage == SetupStage.FolderProblem
                // A setup from a chosen folder that failed or was stopped: another folder is the way on.
                || (setup.Folder != null && (stage == SetupStage.Failed || stage == SetupStage.Cancelled)));

        /// <summary>Opens the system's folder dialog off the main thread; a folder chosen goes to <see cref="UseFolder"/>, a cancel brings the line back as it was.</summary>
        void ChooseFolder()
        {
            var before = setup;
            var forSetup = GamesForSetup();   // read on the main thread, as the window is
            IntPtr owner = FolderDialog.Owner();
            setup = new SetupView { Stage = SetupStage.Choosing, Scan = before.Scan, Folder = before.Folder };
            Task.Run(() =>
            {
                string folder = FolderDialog.Choose(FolderTitle, owner, out string error);
                if (folder != null) UseFolder(folder, forSetup, before);
                else if (error != null)
                {
                    Debug.LogWarning($"[Setup] {error}");
                    setup = new SetupView { Stage = SetupStage.FolderProblem, Scan = before.Scan, Message = $"No folder dialog: {error}. Name the game's folders in {DataPaths.FileName} by hand." };
                }
                else setup = before;
            });
        }

        /// <summary>
        /// Looks for the games that can't start in <paramref name="folder"/> (FirstTimeSetup.InFolder) and sets up the ones
        /// found at once, as from Steam; when none can be, the line says why and nothing is written. Off the main thread.
        /// </summary>
        void UseFolder(string folder, List<(SetupGame Game, bool CanStart)> forSetup, SetupView before)
        {
            try
            {
                var found = FirstTimeSetup.InFolder(forSetup, folder, (g, f) =>
                {
                    var source = GameSetup.FromFolder(g.Key, f, g.SteamAppId, g.ProgramFile, GameCheck.RequiredFiles, g.Edition);
                    // What Install would refuse is said before anything starts (a folder around the engine's own, such as the home folder).
                    string overlap = source.CanSetUp ? GameSetup.Overlap(source, Path.Combine(setupCdFolders, source.Key), setupDataPathFile) : null;
                    if (overlap != null)
                    {
                        Debug.Log($"[Setup] {g.Key}: {overlap}");
                        source.Problem = "DreamForge's own folder lies in there too; choose the game's own folder";
                    }
                    return source;
                });
                foreach (var (g, source) in found.Found)
                    if (DataPaths.IsNamed(dataPathMap, source.Key))
                        Debug.Log($"[Setup] {g.Key}: its lines in {DataPaths.FileName} are replaced; they were {string.Join(", ", dataPathMap.Where(e => e.Key == source.Key + ".install" || e.Key == source.Key + ".cd").Select(e => $"{e.Key} = {e.Value}"))}");
                foreach (var (g, detail) in found.Missing) Debug.Log($"[Setup] {g.Key}: not in {folder}: {detail}");
                foreach (var (g, source) in found.Found) Debug.Log($"[Setup] {g.Key}: found in {folder}: {source.InstallFolder}" + (source.Warning != null ? $"; {source.Warning}" : ""));
                foreach (var (g, problem) in found.Broken) Debug.Log($"[Setup] {g.Key}: in {folder}, but {problem}");
                foreach (var g in found.Ready) Debug.Log($"[Setup] {g.Key}: in {folder}, set up already");
                // The games Steam didn't find stay named on the line; those found in the folder leave that list.
                var scan = new SetupScan();
                scan.Found.AddRange(found.Found);
                if (before.Scan != null) scan.NotFound.AddRange(before.Scan.NotFound.Where(n => !found.Found.Any(f => f.Game.Key == n.Game.Key)));
                if (found.Found.Count == 0)
                {
                    Debug.Log($"[Setup] nothing to set up from {folder}");
                    setup = new SetupView { Stage = SetupStage.FolderProblem, Scan = scan, Message = found.Message };
                    return;
                }
                // The choice was the click: no Set up in between. Only this view is started, once.
                var chosen = new SetupView { Stage = SetupStage.Found, Scan = scan, Folder = found };
                setup = chosen;
                mainThread.Enqueue(() => { if (setup == chosen) StartSetup(); });
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                setup = new SetupView { Stage = SetupStage.FolderProblem, Scan = before.Scan, Message = $"{folder} can't be looked through: {e.GetType().Name}: {e.Message}" };
            }
        }

        /// <summary>Work for the main thread from a setup's thread, run in Update.</summary>
        readonly System.Collections.Concurrent.ConcurrentQueue<Action> mainThread = new System.Collections.Concurrent.ConcurrentQueue<Action>();

        void Update()
        {
            while (mainThread.TryDequeue(out var work)) work();
            if (setupEnded)
            {
                // Games set up so far start now: check every game again, with its title picture.
                setupEnded = false;
                var view = setup;
                // An edition set up is the one played: the player clicked its side of the switch or chose its folder.
                if (view.Stage == SetupStage.Done)
                    foreach (var (g, source) in view.Scan.Found.Where(f => f.Game.Edition != null))
                        SetLanguage(g.Key, source.Key == g.Key ? null : g.Edition.Language);
                CheckAgain();
                // The line names only what still can't start: a game set up before a stop or a failure is left out, and
                // Set up or Try again doesn't set it up once more.
                if (lineBeforeEdition != null && view.Stage != SetupStage.Failed && view.Message == null)
                {
                    setup = lineBeforeEdition;   // stopped: the switch goes on with it
                    lineBeforeEdition = null;
                }
                else if (view.Scan != null)
                {
                    if (view.Stage == SetupStage.Done) lineBeforeEdition = null;   // the message stays instead
                    var still = new HashSet<string>(games.Where(g => !g.Check.CanStart).Select(g => g.Profile.Key));
                    var left = new SetupScan();
                    left.Found.AddRange(view.Scan.Found.Where(f => still.Contains(f.Game.Key) || !DataPaths.IsNamed(dataPathMap, f.Source.Key)));
                    // A game Steam didn't have may start now, set up from a folder the player chose.
                    left.NotFound.AddRange(view.Scan.NotFound.Where(n => still.Contains(n.Game.Key)));
                    bool open = view.Stage == SetupStage.Cancelled || view.Stage == SetupStage.Failed;
                    setup = new SetupView { Stage = open && left.Found.Count == 0 ? SetupStage.Done : view.Stage, Scan = left, Folder = view.Folder,
                                            Message = open && left.Found.Count == 0 ? null : view.Message };
                }
            }
            var updater = AppUpdate.Updater;
            // Not while a setup runs or HD pictures are loaded: quitting would stop them without a word (it waits for their end).
            if (updater != null && !quitting && setup.Stage != SetupStage.Running && !HdRunning && updater.Status.Stage == UpdateStage.Restarting && updater.ApplyAndRestart())
            {
                quitting = true;
                Debug.Log("[Update] quitting, so that the update is applied");
                Application.Quit();
            }
        }

        bool quitting;

        /// <summary>A tile's line for a game that can't start: what the setup knows of it, or the check's own message when data-path.txt names the game.</summary>
        string NotReadyText(Game game)
        {
            string key = game.Profile.Key;
            var view = setup;
            var scan = view.Scan;
            var found = scan?.Found.FirstOrDefault(f => f.Game.Key == key) ?? default;
            // A game data-path.txt names shows its check's message, except while the folder chosen for it is being set up.
            if (FirstTimeSetup.Named(dataPathMap, key) && (found.Game == null || view.Folder == null || view.Stage == SetupStage.Done))
                return "Not set up: " + game.Check.Message;
            if (found.Game != null)
                return (view.Folder == null ? "Found on Steam, " : $"Found in \u201c{view.Folder.Name}\u201d, ")
                       + (view.Folder != null && view.Stage == SetupStage.Running ? "setting up \u2026" : "not set up yet")
                       + (Note(found.Source) is string note ? "\n" + note : "");
            var missing = scan?.NotFound.FirstOrDefault(n => n.Game.Key == key) ?? default;
            if (missing.Game != null) return missing.OnSteamBut != null ? "On Steam, but " + missing.OnSteamBut : FirstTimeSetup.NotOnSteam;
            return "Not set up";
        }

        /// <summary>What a player should know of a source that can be set up (GameSource.Warning), short; null when nothing.</summary>
        static string Note(GameSource source) =>
            source.Warning == null ? null : source.Image == null ? "No CD image: only the installed files are used" : source.Warning;

        static string Titles(IEnumerable<SetupGame> games) => FirstTimeSetup.Titles(games);

        static string Titles(IEnumerable<Game> games) => Titles(games.Select(g => new SetupGame { Title = g.Profile.Title }));

        const string SetupHint = "Set up unpacks the files they need from their CD images.";

        void DrawSetup()
        {
            var text = new Rect(Left, 1240, 1060, 110);
            var buttonRect = new Rect(Left + 1100, 1240, 220, 76);
            if (dataPathError != null)
            {
                GUI.Label(text, dataPathError, Colour(small, WarningColour));
                return;
            }
            var view = setup;
            // With Choose folder the text makes room for a second button, and may take four lines.
            bool choose = CanChoose(view.Stage);
            if (choose)
            {
                text = new Rect(Left, 1240, 800, 170);
                if (GUI.Button(new Rect(Left + 830, 1240, 250, 76), "Choose folder", button)) ChooseFolder();
            }
            var scan = view.Scan;
            // Games Steam doesn't have, and games Steam has but that can't be set up from there (their tiles say why).
            var absent = scan?.NotFound.Where(n => n.OnSteamBut == null).Select(n => n.Game).ToList() ?? new List<SetupGame>();
            var broken = scan?.NotFound.Where(n => n.OnSteamBut != null).Select(n => n.Game).ToList() ?? new List<SetupGame>();
            string missing = (absent.Count == 0 ? "" : $" {Titles(absent)} {(absent.Count == 1 ? "isn't" : "aren't")} installed in Steam.")
                           + (broken.Count == 0 ? "" : $" {Titles(broken)} can't be set up from Steam; {(broken.Count == 1 ? "its tile says" : "their tiles say")} why.");
            switch (view.Stage)
            {
                case SetupStage.Looking:
                    GUI.Label(text, "Looking for the games on Steam …", Colour(small, Dim));
                    break;
                case SetupStage.Found:
                case SetupStage.Cancelled:
                    string what = view.Stage == SetupStage.Cancelled
                        ? $"Stopped; what was unpacked is kept. Set up goes on with {Titles(scan.Found.Select(f => f.Game))}."
                        : view.Folder != null ? $"Found in \u201c{view.Folder.Name}\u201d: {Titles(scan.Found.Select(f => f.Game))}."
                        : $"Found on Steam: {Titles(scan.Found.Select(f => f.Game))}. {SetupHint}";
                    GUI.Label(text, what + missing, small);
                    if (GUI.Button(buttonRect, "Set up", button)) StartSetup();
                    break;
                case SetupStage.Running:
                    var p = view.Progress;
                    string where = p == null ? "Setting up …"
                                 : $"Setting up {p.Game.Title} ({p.GameNumber} of {p.GameCount})"
                                   + (p.File?.File != null ? $": {Path.GetFileName(p.File.File)}, {p.File.Bytes / Mb} of {p.File.TotalBytes / Mb} MB" : "");
                    GUI.Label(text, where, small);
                    float part = p?.File == null || p.File.TotalBytes == 0 ? 0 : (float)p.File.Bytes / p.File.TotalBytes;
                    Bar(new Rect(Left, 1310, 1060, 12), part);
                    if (GUI.Button(buttonRect, "Cancel", buttonOff)) setupCancel?.Cancel();
                    break;
                case SetupStage.NothingFound:
                    GUI.Label(text, $"{(games.Any(g => g.Check.CanStart) ? Titles(scan.NotFound.Select(n => n.Game)) + " not found" : "No game found")} in Steam on this computer. " +
                                    $"They come with {string.Join(" and ", SteamCollections.Names.Select(n => "\u201c" + n + "\u201d"))}. " +
                                    (choose ? "Install them in Steam and look again, or choose the folder of a copy you have." : "Install them in Steam, then look again."),
                              Colour(small, WarningColour));
                    if (GUI.Button(buttonRect, "Look again", button)) LookOnSteam();
                    break;
                case SetupStage.Choosing:
                    GUI.Label(text, "Choosing a folder \u2026", Colour(small, Dim));
                    break;
                case SetupStage.FolderProblem:
                    GUI.Label(text, view.Message, Colour(small, WarningColour));
                    if (NotReady().Count > 0 && GUI.Button(buttonRect, "Look again", button)) LookOnSteam();
                    break;
                case SetupStage.None:
                    // No look on Steam: every game that can't start is named in data-path.txt, or Steam doesn't sell it.
                    if (choose)
                    {
                        var stuck = games.Where(g => !g.Check.CanStart).ToList();
                        GUI.Label(text, $"{Titles(stuck)} can't start yet; {(stuck.Count == 1 ? "its tile says" : "their tiles say")} why. " +
                                        $"To set {(stuck.Count == 1 ? "it" : "them")} up, choose the folder of a copy you have.", Colour(small, Dim));
                    }
                    break;
                case SetupStage.Failed:
                    GUI.Label(text, view.Message, Colour(small, WarningColour));
                    if (GUI.Button(buttonRect, "Try again", button)) StartSetup();
                    break;
                case SetupStage.Done:
                    // What the setup or the sources want the player to know, then the games still missing, with Look again.
                    var notes = new List<string>();
                    if (view.Folder != null)
                    {
                        var set = games.Where(g => g.Check.CanStart && view.Folder.Found.Any(f => f.Game.Key == g.Profile.Key)).ToList();
                        if (set.Count > 0) notes.Add($"{Titles(set)} {(set.Count == 1 ? "is" : "are")} set up from \u201c{view.Folder.Name}\u201d.");
                    }
                    var stopped = view.Folder == null ? new List<Game>()
                        : games.Where(g => !g.Check.CanStart && view.Folder.Found.Any(f => f.Game.Key == g.Profile.Key)).ToList();
                    if (stopped.Count > 0)
                        notes.Add($"{Titles(stopped)} can't start from \u201c{view.Folder.Name}\u201d; {(stopped.Count == 1 ? "its tile says" : "their tiles say")} why.");
                    bool warn = view.Message != null || view.Folder?.Message != null || stopped.Count > 0;
                    if (view.Folder?.Message != null) notes.Add(view.Folder.Message);
                    if (view.Message != null) notes.Add("Set up, but " + view.Message + ".");
                    if (scan != null)
                        notes.AddRange(scan.Found.Where(f => Note(f.Source) != null).Select(f => $"{f.Game.Title}: {Note(f.Source)}."));
                    if (scan != null && scan.Found.Any(f => Note(f.Source) != null)) warn = true;
                    string done = string.Join(" ", notes) + missing;
                    if (done.Length > 0) GUI.Label(text, done.Trim(), Colour(small, warn ? WarningColour : Dim));
                    if (scan != null && scan.NotFound.Count > 0 && GUI.Button(buttonRect, "Look again", button)) LookOnSteam();
                    break;
            }
        }

        const long Mb = 1024 * 1024;

        // ---- update line ----

        void DrawUpdate()
        {
            var updater = AppUpdate.Updater;
            if (updater == null) return;
            var status = updater.Status;
            var line = new Rect(Left + 600, 150, ListWidth - 600, 40);
            var dim = Colour(version, Dim);
            switch (status.Stage)
            {
                case UpdateStage.Checking:
                    GUI.Label(line, "Looking for a new version …", dim);
                    break;
                case UpdateStage.Available:
                    GUI.Label(new Rect(line.x, line.y, line.width - 220, line.height), $"Version {status.Version} is out", Colour(version, ReadyColour));
                    if (GUI.Button(new Rect(Left + ListWidth - 200, 140, 200, 64), "Update", button)) updater.Download();
                    break;
                case UpdateStage.Downloading:
                    GUI.Label(line, $"Downloading {status.Version}: {status.Percent} %, then DreamForge starts again", dim);
                    Bar(new Rect(Left + ListWidth - 700, 200, 700, 12), status.Percent / 100f);
                    break;
                case UpdateStage.Restarting:
                    GUI.Label(line, $"Version {status.Version} is downloaded, DreamForge starts again …", dim);
                    break;
                case UpdateStage.Failed when status.Version == null:
                    GUI.Label(line, $"Couldn't look for a new version: {status.Problem}", dim);
                    break;
                case UpdateStage.Failed:
                    GUI.Label(new Rect(line.x, line.y, line.width - 220, line.height), $"Couldn't update to {status.Version}: {status.Problem}", dim);
                    if (GUI.Button(new Rect(Left + ListWidth - 200, 140, 200, 64), "Update", button)) updater.Download();
                    break;
            }
        }

        void Bar(Rect r, float part)
        {
            Fill(r, ButtonOff);
            Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(part), r.height), ButtonColour);
        }

        // ---- drawing ----

        void OnGUI()
        {
            if (games.Count == 0) return;   // starting a game from the command line
            if (heading == null) MakeStyles();
            float scale = Mathf.Min(Screen.width / CanvasWidth, Screen.height / CanvasHeight);
            var before = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - CanvasWidth * scale) / 2, (Screen.height - CanvasHeight * scale) / 2, 0),
                                       Quaternion.identity, new Vector3(scale, scale, 1));

            GUI.Label(new Rect(Left, 70, 1200, 100), "DreamForge", heading);
            // The player's version is the project's bundleVersion (PlayerSettings, set by the build: Editor/BuildVersion.cs).
            GUI.Label(new Rect(Left, 100, ListWidth, 40), "Version " + Application.version, version);
            DrawUpdate();
            if (newsOpen)
            {
                DrawNews();
                GUI.matrix = before;
                return;
            }
            GUI.Label(new Rect(Left, 175, 1200, 50), "Choose a game", subheading);
            if (argumentError != null) GUI.Label(new Rect(Left, 220, ListWidth, 36), argumentError, Colour(small, WarningColour));

            float tileWidth = (ListWidth - TileGap * (games.Count - 1)) / games.Count;
            for (int i = 0; i < games.Count; i++) DrawTile(games[i], new Rect(Left + i * (tileWidth + TileGap), TileTop, tileWidth, PictureHeight + InfoHeight));

            var settings = new Rect(Left, 966, ListWidth, 262);
            Fill(settings, Panel);
            GUI.Label(new Rect(settings.x + 40, settings.y + 8, 600, 40), "Settings", Colour(small, Dim));
            DrawSettings(new Rect(settings.x + 40, settings.y + 50, settings.width - 80, 202));

            DrawSetup();
            if (GUI.Button(new Rect(Left + ListWidth - 300, 1240, 300, 76), "Saves folder", buttonOff)) OpenSavesFolder();
            if (GUI.Button(new Rect(Left + ListWidth - 300, 1336, 300, 76), "What's new", buttonOff))
            {
                newsPage ??= OpenNews();
                newsPage.ToTop();
                newsOpen = true;
            }

            GUI.matrix = before;
        }

        /// <summary>The page's key in settings.json "languages", beside those of the games.</summary>
        const string NewsKey = "news";

        /// <summary>The page in the language it was read in last, at first in English.</summary>
        NewsPage OpenNews()
        {
            engineSettings.Languages.TryGetValue(NewsKey, out string language);
            return new NewsPage(language);
        }

        /// <summary>The page "What's new" under the list's heading, in English or German; Back or Escape leads to the list.</summary>
        void DrawNews()
        {
            GUI.Label(new Rect(Left, 175, 1200, 50), "What's new", subheading);
            Fill(new Rect(Left, TileTop, ListWidth, 950), Panel);
            newsPage.Draw(new Rect(Left + 40, TileTop + 36, ListWidth - 60, 950 - 72), Application.version, title, Colour(small, Dim), Colour(small, ReadyColour), news, newsBar, newsThumb);
            var e = Event.current;
            bool escape = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            if (escape) e.Use();
            if (GUI.Button(new Rect(Left, 1240, 220, 76), "Back", button) || escape) newsOpen = false;
            bool german = newsPage.German;
            Side(Left + ListWidth - 300, SteamLauncherCatalog.English, !german, null);
            Side(Left + ListWidth - 150, "Deutsch", german, "de");

            void Side(float x, string name, bool on, string language)
            {
                if (!GUI.Button(new Rect(x, 1240, 150, 76), name, on ? button : buttonOff) || on) return;
                newsPage = new NewsPage(language);
                SetLanguage(NewsKey, language);   // kept for the next time, if settings.json can be written
            }
        }

        void DrawTile(Game game, Rect r)
        {
            var picture = new Rect(r.x, r.y, r.width, PictureHeight);
            if (game.Picture == null) Fill(picture, NoPicture);
            else
            {
                Fill(picture, Color.black);
                // A full screen of the original (320 x 400 or 320 x 200) is shown 4:3, as the game shows it.
                bool fullScreen = game.Picture.width == 320 && (game.Picture.height == 400 || game.Picture.height == 200);
                GUI.DrawTexture(picture, game.Picture, fullScreen ? ScaleMode.StretchToFill : ScaleMode.ScaleToFit);
            }

            var info = new Rect(r.x, r.y + PictureHeight, r.width, InfoHeight);
            Fill(info, Panel);
            // Not while a setup runs, a folder is being chosen, HD pictures are loaded or an update downloads: a game started then would stop the setup or the pictures, or keep the update from being applied.
            var updateStage = AppUpdate.Updater?.Status.Stage ?? UpdateStage.None;
            bool idle = setup.Stage != SetupStage.Running && setup.Stage != SetupStage.Choosing && !HdRunning
                        && updateStage != UpdateStage.Downloading && updateStage != UpdateStage.Restarting;
            bool canStart = game.Check.CanStart && idle;
            DrawLanguages(game, picture, idle);
            GUI.Label(new Rect(info.x + 24, info.y + 14, info.width - 48, 44), game.Profile.Title, Colour(title, canStart ? TextColour : Dim));
            string state = game.Check.Readiness == GameReadiness.Ready ? "Ready"
                         : game.Check.Readiness == GameReadiness.Warning ? game.Check.Message
                         : NotReadyText(game);
            var colour = game.Check.Readiness == GameReadiness.Ready ? ReadyColour : game.Check.Readiness == GameReadiness.Warning ? WarningColour : Dim;
            var stateStyle = Colour(status, colour);
            // The HD line follows the state: at its place under "Ready", further down under a warning of several lines.
            float hdTop = game.HdFolder == null ? info.y + 190 : Mathf.Clamp(info.y + 76 + stateStyle.CalcHeight(new GUIContent(state), info.width - 48), info.y + 112, info.y + 148);
            GUI.Label(new Rect(info.x + 24, info.y + 70, info.width - 48, hdTop - info.y - 70), state, stateStyle);
            DrawHdPictures(game, info, hdTop, canStart);
            var play = new Rect(info.x + 24, info.y + 200, 180, 76);
            if (canStart)
            {
                if (GUI.Button(play, "Play", button)) GameStart.BeginFromList(game.Profile.Key);
            }
            else GUI.Label(play, "Play", Colour(buttonOff, Dim));
        }

        /// <summary>
        /// The settings rows, under their heading: the switch between the original's handling and look and the fork's
        /// (settings.json, presentation.style), mouse look (presentation.mouseLook) and the in-between frames (presentation.inBetweenFrames).
        /// </summary>
        void DrawSettings(Rect area)
        {
            var p = engineSettings.Presentation;
            bool original = p.Style == PlayStyle.Original;
            Row(0, "Original mode", original, "Its walking, fights, pointer and pictures, without the two below; O in play",
                () => p.Style = p.Style == PlayStyle.Original ? PlayStyle.Modern : PlayStyle.Original, () => $"style {p.Style}");
            Row(1, "Mouse look", p.MouseLook == MouseLook.Look, "In play: hold the right button to look around, M on or off, X next hand",
                () => p.MouseLook = p.MouseLook == MouseLook.Look ? MouseLook.Original : MouseLook.Look, () => $"mouse look {p.MouseLook}");
            Row(2, "In-between frames", p.InBetweenFrames, "The camera glides between the original's pictures",
                () => p.InBetweenFrames = !p.InBetweenFrames, () => $"in-between frames {(p.InBetweenFrames ? "on" : "off")}");

            void Row(int n, string name, bool on, string hint, Action flip, Func<string> what)
            {
                float y = area.y + n * 70;
                GUI.Label(new Rect(area.x, y + 7, 340, 52), name, title);
                if (GUI.Button(new Rect(area.x + 360, y, 140, 60), on ? "On" : "Off", on ? button : buttonOff)) Toggle(flip, what);
                bool problem = n == 0 && settingsError != null;
                GUI.Label(new Rect(area.x + 560, y + 12, area.width - 560, 52), problem ? settingsError : hint, Colour(small, problem ? WarningColour : Dim));
            }
        }

        /// <summary>Flips a switch with <paramref name="flip"/> and writes the file; when it can't be written, flips it back. <paramref name="what"/> names the new value for the log.</summary>
        void Toggle(Action flip, Func<string> what)
        {
            flip();
            try
            {
                engineSettings.Save(UnityDataPaths.SettingsFile);
                settingsError = null;
                Debug.Log($"[Launcher] {what()}, written to {UnityDataPaths.SettingsFile}");
            }
            catch (Exception e)
            {
                flip();   // the button shows what the game will start with: the file's value
                settingsError = $"can't write {EngineSettings.FileName}: {e.Message}";
                Debug.LogWarning("[Launcher] " + settingsError);
            }
        }

        /// <summary>Opens persistentDataPath, the folder of the games' saves (one folder per game), settings.json and the setup's data-path.txt.</summary>
        void OpenSavesFolder()
        {
            string folder = Application.persistentDataPath;
            try
            {
                Directory.CreateDirectory(folder);
                Application.OpenURL(new Uri(folder).AbsoluteUri);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Launcher] can't open the folder: {e.GetType().Name}: {e.Message}");
            }
        }

        static void Fill(Rect r, Color colour) => GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, colour, 0, 0);

        readonly Dictionary<(GUIStyle, Color), GUIStyle> tinted = new Dictionary<(GUIStyle, Color), GUIStyle>();

        GUIStyle Colour(GUIStyle style, Color colour)
        {
            if (!tinted.TryGetValue((style, colour), out var s))
            {
                s = new GUIStyle(style);
                s.normal.textColor = s.hover.textColor = s.active.textColor = colour;
                tinted[(style, colour)] = s;
            }
            return s;
        }

        void MakeStyles()
        {
            GUIStyle Text(int size) => new GUIStyle(GUI.skin.label)
            {
                fontSize = size, wordWrap = true, clipping = TextClipping.Clip, alignment = TextAnchor.UpperLeft,
                normal = { textColor = TextColour },
            };
            heading = Text(72);
            subheading = Colour(Text(34), Dim);
            title = Text(30);
            status = Text(24);
            small = Text(26);
            version = Colour(Text(26), Dim);
            version.alignment = TextAnchor.UpperRight;
            button = Button(ButtonColour, 34);
            buttonOff = Button(ButtonOff, 30);
            news = new GUIStyle(small) { richText = true };
            newsBar = new GUIStyle { normal = { background = Solid(ButtonOff) } };
            newsThumb = new GUIStyle { normal = { background = Solid(Dim) }, fixedWidth = 20 };
        }

        GUIStyle Button(Color colour, int size)
        {
            var style = new GUIStyle(GUI.skin.button) { fontSize = size, alignment = TextAnchor.MiddleCenter, border = new RectOffset() };
            style.normal.background = Solid(colour);
            style.hover.background = Solid(Color.Lerp(colour, Color.white, 0.12f));
            style.active.background = Solid(Color.Lerp(colour, Color.black, 0.15f));
            style.normal.textColor = style.hover.textColor = style.active.textColor = TextColour;
            return style;
        }

        Texture2D Solid(Color colour)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.DontSave };
            t.SetPixel(0, 0, colour);
            t.Apply();
            made.Add(t);
            return t;
        }
    }
}
