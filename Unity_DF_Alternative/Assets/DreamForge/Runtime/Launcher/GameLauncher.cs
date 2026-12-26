// SPDX-License-Identifier: GPL-3.0-only
// The game list, the first picture of a player build (issue #2, docs/data-setup.md, "Player builds"): a tile per game
// with its title picture from its own files, its state and Play; settings and the language below; at the bottom the first-time setup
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
using static DreamForge.Launcher.ProgramLook;
using static DreamForge.Settings.ProgramText;

namespace DreamForge.Launcher
{
    [NotOriginal(NotOriginalKind.Addition, "one engine program with a game list; the original starts each game with its own program")]
    public sealed class GameLauncher : MonoBehaviour
    {
        const float Left = 160, ListWidth = 1640, TileGap = 40, TileTop = 260, PictureHeight = 390, InfoHeight = 300;

        static readonly Color NoPicture = new Color(0.25f, 0.26f, 0.30f);

        sealed class Game
        {
            public GameProfile Profile;
            public GameCheckResult Check;
            public Texture2D Picture;
            /// <summary>The game's HD folder and what it holds, for "Get HD pictures"; null when the game can't start, has no package or no HD folder can be named.</summary>
            public string HdFolder;
            public HdPicturesStatus Hd;
            /// <summary>The folder of the game's German texts, for "Get German texts"; null when there is no package for it or nothing in it for this folder (TextInstall.Due).</summary>
            public string TextsFolder;
            /// <summary>The edition the language switch can set up (GameProfile.Edition): it lies in the launcher's catalog beside the one data-path.txt names; else null.</summary>
            public GameSource OtherEdition;
            /// <summary>How the edition in the chosen language stands.</summary>
            public EditionState Edition;
        }

        readonly List<Game> games = new List<Game>();
        /// <summary>The title pictures.</summary>
        readonly List<Texture2D> made = new List<Texture2D>();
        /// <summary>"-game" with a bad value: shown above the list.</summary>
        BothLanguages argumentError;
        /// <summary>Set when a data-path.txt was found but couldn't be read: why. The setup then stays off, so it can't write over that file.</summary>
        BothLanguages dataPathError;
        /// <summary>The data-path.txt read at the last check, or null: a game it names keeps the check's own message on its tile.</summary>
        Dictionary<string, string> dataPathMap;
        /// <summary>settings.json; the settings row changes it and writes it at once.</summary>
        EngineSettings engineSettings;
        /// <summary>Set when settings.json couldn't be read or written: shown in the settings row.</summary>
        BothLanguages settingsError;
        ProgramLook look;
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
            engineSettings = EngineSettings.Load(UnityDataPaths.SettingsFile, line => Debug.Log("[Launcher] " + line));
            settingsError = engineSettings.Problem;
            // Again, beside UnityDataPaths at the program's start: the language may have been chosen in the game this list comes back from.
            Use(engineSettings);
            DataPaths.Languages = engineSettings.GameLanguages();
            CheckGames();
            LookOnSteam();
            OfferEditions();
            AppUpdate.Updater?.Check();
            if (!Application.isEditor) NewsAfterUpdate();
        }

        /// <summary>
        /// Opens "What's new" once after an update (owner's choice, 25.12.2026). Only in a release build, whose version is
        /// the newest on the page, and only when settings.json could be written, or it would open at every start.
        /// </summary>
        void NewsAfterUpdate()
        {
            newsPage = new NewsPage();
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
                dataPathError = new BothLanguages($"{DataPaths.FileName} can't be read: {e.GetType().Name}: {e.Message}",
                                                  $"{DataPaths.FileName} lässt sich nicht lesen: {e.GetType().Name}: {e.Message}");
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
                    try { LookForTexts(game); }
                    catch (Exception e) { Debug.LogWarning($"[Texts] {profile.Key}: the folder of the German texts can't be looked at: {e.GetType().Name}: {e.Message}"); }
                }
                LookForEditions(game);
                Debug.Log($"[Launcher] {profile.Key}: {game.Check.Readiness}" + (game.Picture != null ? ", title picture" : "")
                          + (profile.Edition != null ? $", played as {DataPaths.EditionKey(map, profile.Key)}" : ""));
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
            look?.Free();
        }

        void FreeMade()
        {
            foreach (var o in made)
                if (o != null) Destroy(o);
            made.Clear();
        }

        // ---- languages ----
        // The switch English | Deutsch: the program's own texts (ProgramText) and the edition a game is played in, where it has
        // one in that language (DataPaths.EditionKey). An edition not set up yet is set up when its language is chosen here, and
        // offered while it is the chosen one: after a stop, or a choice made in a game's menu.

        /// <summary>The setup's line before an edition took it; it comes back when the edition is there. Else null.</summary>
        SetupView lineBeforeEdition;

        void LookForEditions(Game game)
        {
            LookForOtherEdition(game);
            game.Edition = FirstTimeSetup.Edition(dataPathMap, game.Profile.Key, engineSettings.EditionWanted(game.Profile), game.OtherEdition);
        }

        void LookForOtherEdition(Game game)
        {
            var edition = game.Profile.Edition;
            string key = game.Profile.Key;
            if (edition == null || !FirstTimeSetup.Named(dataPathMap, key)) return;
            bool english = DataPaths.IsNamed(dataPathMap, key), other = DataPaths.IsNamed(dataPathMap, edition.Key(key));
            if (english != other && game.Profile.SteamAppId != null && dataPathMap.TryGetValue((english ? key : edition.Key(key)) + ".install", out string install))
                game.OtherEdition = GameSetup.Beside(key, install, game.Profile.SteamAppId.Value, edition, !english, game.Profile.ProgramFile, GameCheck.RequiredFiles);
        }

        /// <summary>The switch; off (<paramref name="idle"/> false) while something runs, as Play is.</summary>
        void DrawLanguage(Rect r, bool idle)
        {
            // The look on Steam hands its own line over when it ends: no setup starts meanwhile.
            if (setup.Stage == SetupStage.Looking && games.Any(g => g.OtherEdition != null)) idle = false;
            string chosen = look.LanguageSwitch(r, idle);
            if (chosen != null) mainThread.Enqueue(() => ChooseLanguage(chosen));   // not while the tiles are drawn
        }

        /// <summary>Speaks <paramref name="language"/> from now on and plays the editions in it; one that is there but not set up is set up first.</summary>
        void ChooseLanguage(string language)
        {
            if (!Write(() => Choose(engineSettings, language, UnityDataPaths.SettingsFile), () => $"language {language}")) return;
            DataPaths.Languages = engineSettings.GameLanguages();
            if (newsPage != null) newsPage = new NewsPage();
            if (lineBeforeEdition != null)
            {
                setup = lineBeforeEdition;   // an edition that was stopped or failed is offered again only by its own language
                lineBeforeEdition = null;
            }
            CheckAgain();
            if (SetUpEditions()) newsOpen = false;      // its progress and Cancel are on the list
        }

        /// <summary>Sets up the editions in the chosen language that lie beside the ones set up; false when there are none.</summary>
        bool SetUpEditions()
        {
            if (!ShowEditions()) return false;
            StartSetup();
            return true;
        }

        /// <summary>Offers those editions with Set up, when the line has no games of Steam's to set up: after those they follow by themselves.</summary>
        void OfferEditions()
        {
            if (setup.Stage == SetupStage.None || setup.Stage == SetupStage.NothingFound) ShowEditions();
        }

        bool ShowEditions()
        {
            if (setupDataPathFile == null) return false;
            var scan = new SetupScan();
            foreach (var game in games.Where(g => g.Edition == EditionState.Found))
            {
                var forSetup = ForSetup(game);
                forSetup.Title += $" ({game.OtherEdition.Language})";
                scan.Found.Add((forSetup, game.OtherEdition));
            }
            if (scan.Found.Count == 0) return false;
            if (setup.Scan != null) scan.NotFound.AddRange(setup.Scan.NotFound);      // they stay named on the line and their tiles
            lineBeforeEdition ??= setup;
            setup = new SetupView { Stage = SetupStage.Found, Scan = scan };
            return true;
        }

        /// <summary>Checks every game again, with its title picture.</summary>
        void CheckAgain()
        {
            FreeMade();
            games.Clear();
            foreach (var ended in hdJobs.Where(j => !j.Value.Running).ToList()) hdJobs.Remove(ended.Key);     // what it left may be another folder's now
            CheckGames();
        }

        // ---- HD pictures and German texts ----
        // "Get HD pictures" on a tile loads the game's package and makes the pictures from it and the player's original
        // (HdPicturesJob, docs/hd-textures.md); "Get German texts" does the same with texte.txt while the program speaks
        // German (docs/translation.md). Only a click goes on the network; one of them at a time.

        /// <summary>The last run of each game since the list opened, by the game's key; of its German texts by <see cref="TextsKey"/>.</summary>
        readonly Dictionary<string, HdPicturesJob> hdJobs = new Dictionary<string, HdPicturesJob>();
        HdDownload download = new HdDownload();

        static string TextsKey(Game game) => game.Profile.Key + "-texts";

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

        static void LookForTexts(Game game)
        {
            var package = game.Profile.GermanTexts;
            string folder = package?.Release != null ? DataPaths.GermanFolder(game.Profile.Key, null) : null;
            if (folder != null && TextInstall.Due(folder, package)) game.TextsFolder = folder;
        }

        /// <summary>
        /// The tile's lines on the HD pictures and the German texts from <paramref name="top"/> down, and their buttons right of
        /// Play, one above the other when both have one. A run, and why it failed, has the room of both lines. Without
        /// <paramref name="canStart"/> (another run, a setup, an update) the button of a game that isn't loading is off, as Play is.
        /// </summary>
        void DrawPackages(Game game, Rect info, float top, bool canStart)
        {
            hdJobs.TryGetValue(game.Profile.Key, out var hdJob);
            hdJobs.TryGetValue(TextsKey(game), out var textsJob);
            var get = new Rect(info.x + 224, info.y + 200, info.width - 248, 76);
            bool texts = game.TextsFolder != null && German, textsButton = texts && textsJob?.Now.Stage != HdStage.Done;
            bool hd = game.HdFolder != null, hdButton = hd && !(hdJob?.Now.Status ?? game.Hd).InPlace;
            bool textsAlone = texts && textsJob != null && (textsJob.Running || textsJob.Now.Stage == HdStage.Failed && hdJob?.Running != true);
            bool hdAlone = !textsAlone && hdJob != null && (hdJob.Running || hdJob.Now.Stage == HdStage.Failed);
            var upper = hdButton && textsButton ? new Rect(get.x, get.y, get.width, 36) : get;
            var lower = hdButton && textsButton ? new Rect(get.x, get.y + 40, get.width, 36) : get;
            if (hd) DrawHdPictures(game, info, textsAlone ? (float?)null : top, upper, canStart);
            if (!texts) return;
            if (hd && !textsAlone) top += look.Status.CalcHeight(new GUIContent(HdPicturesJob.Line(hdJob?.Now, hdJob?.Now.Status ?? game.Hd, game.Profile.HdPictures)), info.width - 48);
            bool room = top <= info.y + 170;      // for a line at least; none under a long warning
            DrawTexts(game, info, hdAlone || !room ? (float?)null : top, lower, canStart);
        }

        /// <summary>The line and the button of the German texts; <paramref name="top"/> null: no line.</summary>
        void DrawTexts(Game game, Rect info, float? top, Rect get, bool canStart)
        {
            hdJobs.TryGetValue(TextsKey(game), out var job);
            var view = job?.Now;
            bool failed = view?.Stage == HdStage.Failed, done = view?.Stage == HdStage.Done, running = view != null && job.Running;
            var colour = running ? TextColour : failed ? WarningColour : done ? ReadyColour : Dim;
            if (top is float y) GUI.Label(new Rect(info.x + 24, y, info.width - 48, info.y + 200 - y), HdPicturesJob.TextsLine(view), look.Colour(look.Status, colour));
            if (done) return;
            string text = running ? In("Cancel", "Abbrechen") : failed ? In("Try again", "Noch einmal") : In("Get German texts", "Deutsche Texte laden");
            if (!running && !canStart) GUI.Label(get, text, look.Colour(PackageButton(get), Dim));
            else if (GUI.Button(get, text, PackageButton(get)))
            {
                if (running) job.Cancel();
                else hdJobs[TextsKey(game)] = HdPicturesJob.StartTexts(game.Profile.Key, game.Profile.GermanTexts, game.TextsFolder, download, line => Debug.Log("[Texts] " + line));
            }
        }

        /// <summary>A button's style, with smaller letters where two share the room of one.</summary>
        GUIStyle PackageButton(Rect r) => r.height < 76 ? look.ButtonLow : look.ButtonOff;

        /// <summary>The line on the HD pictures, its bar and its button; <paramref name="top"/> null: neither line nor bar.</summary>
        void DrawHdPictures(Game game, Rect info, float? top, Rect get, bool canStart)
        {
            string key = game.Profile.Key;
            var package = game.Profile.HdPictures;
            hdJobs.TryGetValue(key, out var job);
            var view = job?.Now;
            var there = view?.Status ?? game.Hd;
            bool running = view != null && (view.Stage == HdStage.Loading || view.Stage == HdStage.Writing), failed = view?.Stage == HdStage.Failed;
            var colour = running ? TextColour : failed ? WarningColour : !there.InPlace ? Dim : there.NotMatching == 0 ? ReadyColour : WarningColour;
            if (top is float y) GUI.Label(new Rect(info.x + 24, y, info.width - 48, info.y + 200 - y), HdPicturesJob.Line(view, there, package), look.Colour(look.Status, colour));
            if (running)
            {
                if (top is float line) Bar(new Rect(info.x + 24, line + 40, info.width - 48, 12), view.Total > 0 ? (float)view.Done / view.Total : 0);
                if (GUI.Button(get, In("Cancel", "Abbrechen"), PackageButton(get))) job.Cancel();
            }
            else if (failed || !there.InPlace)
            {
                string text = failed ? In("Try again", "Noch einmal") : In("Get HD pictures", "HD-Bilder laden");
                if (!canStart) GUI.Label(get, text, look.Colour(PackageButton(get), Dim));
                else if (GUI.Button(get, text, PackageButton(get)))
                    hdJobs[key] = HdPicturesJob.Start(key, package, game.HdFolder, download, line => Debug.Log("[HD] " + line));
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
            public BothLanguages Message;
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
            lineBeforeEdition = null;       // an edition offered meanwhile is offered again after the look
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
                mainThread.Enqueue(OfferEditions);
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
                    setup = new SetupView { Stage = SetupStage.Failed, Scan = scan, Folder = folder,
                                             Message = new BothLanguages($"The setup failed: {e.GetType().Name}: {e.Message}", $"Die Einrichtung ist fehlgeschlagen: {e.GetType().Name}: {e.Message}") };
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
                    : new SetupView { Stage = SetupStage.Failed, Scan = scan, Folder = folder,
                                       Message = new BothLanguages($"{run.StoppedAt.Title} couldn't be set up: {run.Stop.Message.English}",
                                                                   $"{run.StoppedAt.Title} ließ sich nicht einrichten: {run.Stop.Message.German}") };
            }
        }

        static string FolderTitle => In("Choose the folder of a game: the one with its files or its CD image", "Ordner eines Spiels: der mit seinen Dateien oder seinem CD-Abbild");

        /// <summary>
        /// Choose folder: offered while a game can't start and Steam has nothing (more) to set up (owner's choice,
        /// 21.12.2026: only when Steam has nothing), never in the editor (no setup there) and never while a data-path.txt
        /// can't be read (the setup could write over it). An edition offered beside a game that starts takes neither this nor
        /// Look again away (<see cref="EditionOffered"/>).
        /// </summary>
        bool CanChoose(SetupStage stage) =>
            setupDataPathFile != null && dataPathError == null && FolderDialog.Available && games.Any(g => !g.Check.CanStart)
            && (stage == SetupStage.None || stage == SetupStage.NothingFound || stage == SetupStage.Done || stage == SetupStage.FolderProblem
                // A setup from a chosen folder that failed or was stopped: another folder is the way on.
                || (setup.Folder != null && (stage == SetupStage.Failed || stage == SetupStage.Cancelled))
                || EditionOffered(stage));

        /// <summary>The line offers an edition (<see cref="ShowEditions"/>) in place of what it said about the games that can't start.</summary>
        bool EditionOffered(SetupStage stage) =>
            lineBeforeEdition != null && (stage == SetupStage.Found || stage == SetupStage.Failed || stage == SetupStage.Cancelled);

        /// <summary>Opens the system's folder dialog off the main thread; a folder chosen goes to <see cref="UseFolder"/>, a cancel brings the line back as it was.</summary>
        void ChooseFolder()
        {
            var before = setup;
            var forSetup = GamesForSetup();   // read on the main thread, as the window is
            IntPtr owner = FolderDialog.Owner();
            setup = new SetupView { Stage = SetupStage.Choosing, Scan = before.Scan, Folder = before.Folder };
            Task.Run(() =>
            {
                string folder = FolderDialog.Choose(FolderTitle, owner, out var error);
                if (folder != null) UseFolder(folder, forSetup, before);
                else if (error != null)
                {
                    Debug.LogWarning($"[Setup] {error}");
                    setup = new SetupView { Stage = SetupStage.FolderProblem, Scan = before.Scan,
                                             Message = new BothLanguages($"No folder dialog: {error.English}. Name the game's folders in {DataPaths.FileName} by hand.",
                                                                         $"Keine Ordnerwahl: {error.German}. Trag die Ordner des Spiels von Hand in {DataPaths.FileName} ein.") };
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
            lineBeforeEdition = null;       // the line is the folder's now; an edition offered before follows its setup (Update)
            try
            {
                var found = FirstTimeSetup.InFolder(forSetup, folder, (g, f) =>
                {
                    var source = GameSetup.FromFolder(g.Key, f, g.SteamAppId, g.ProgramFile, GameCheck.RequiredFiles, g.Edition);
                    // What Install would refuse is said before anything starts (a folder around the engine's own, such as the home folder).
                    var overlap = source.CanSetUp ? GameSetup.Overlap(source, Path.Combine(setupCdFolders, source.Key), setupDataPathFile) : null;
                    if (overlap != null)
                    {
                        Debug.Log($"[Setup] {g.Key}: {overlap}");
                        source.Problem = new BothLanguages("DreamForge's own folder lies in there too; choose the game's own folder", "auch der eigene Ordner von DreamForge liegt darin; wähle den Ordner des Spiels selbst");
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
                setup = new SetupView { Stage = SetupStage.FolderProblem, Scan = before.Scan,
                                         Message = new BothLanguages($"{folder} can't be looked through: {e.GetType().Name}: {e.Message}", $"{folder} lässt sich nicht durchsuchen: {e.GetType().Name}: {e.Message}") };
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
                CheckAgain();
                // The line names only what still can't start: a game set up before a stop or a failure is left out, and
                // Set up or Try again doesn't set it up once more.
                if (lineBeforeEdition != null && view.Stage == SetupStage.Done && view.Message == null)
                {
                    setup = lineBeforeEdition;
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
                // Steam's games are set up in English first: the edition in the chosen language follows. Not after a warning:
                // another data-path.txt is read first, so what is set up never shows and would be set up again and again.
                if (view.Stage == SetupStage.Done && view.Message == null) SetUpEditions();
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
                return In("Not set up: ", "Nicht eingerichtet: ") + In(game.Check.Message);
            if (found.Game != null)
                return (view.Folder == null ? In("Found on Steam, ", "Auf Steam gefunden, ") : In($"Found in \u201c{view.Folder.Name}\u201d, ", $"In „{view.Folder.Name}“ gefunden, "))
                       + (view.Folder != null && view.Stage == SetupStage.Running ? In("setting up \u2026", "wird eingerichtet …") : In("not set up yet", "noch nicht eingerichtet"))
                       + (Note(found.Source) is string note ? "\n" + note : "");
            var missing = scan?.NotFound.FirstOrDefault(n => n.Game.Key == key) ?? default;
            if (missing.Game != null) return missing.OnSteamBut != null ? In("On Steam, but ", "Auf Steam, aber ") + In(missing.OnSteamBut) : In(FirstTimeSetup.NotOnSteam);
            return In("Not set up", "Nicht eingerichtet");
        }

        /// <summary>What a player should know of a source that can be set up (GameSource.Warning), short; null when nothing.</summary>
        static string Note(GameSource source) =>
            source.Warning == null ? null : source.Image == null ? In("No CD image: only the installed files are used", "Kein CD-Abbild: Nur die installierten Dateien werden benutzt") : In(source.Warning);

        static string Titles(IEnumerable<SetupGame> games) => FirstTimeSetup.Titles(games, In("and", "und"));

        static string Titles(IEnumerable<Game> games) => Titles(games.Select(g => new SetupGame { Title = g.Profile.Title }));

        static string SetupHint => In("Set up unpacks the files they need from their CD images.", "Einrichten entpackt die nötigen Dateien aus ihren CD-Abbildern.");

        void DrawSetup()
        {
            var text = new Rect(Left, 1240, 1060, 110);
            var buttonRect = new Rect(Left + 1100, 1240, 220, 76);
            if (dataPathError != null)
            {
                GUI.Label(text, In(dataPathError), look.Colour(look.Small, WarningColour));
                return;
            }
            var view = setup;
            // With Choose folder the text makes room for a second button, and may take four lines.
            bool choose = CanChoose(view.Stage);
            if (choose)
            {
                text = new Rect(Left, 1240, 800, 170);
                if (GUI.Button(new Rect(Left + 830, 1240, 250, 76), In("Choose folder", "Ordner wählen"), look.Button)) ChooseFolder();
            }
            // Beside an offered edition's button, which stands where Look again does otherwise: below it.
            if (EditionOffered(view.Stage) && NotReady().Count > 0 && GUI.Button(new Rect(buttonRect.x, 1336, buttonRect.width, 76), In("Look again", "Neu suchen"), look.Button)) LookOnSteam();
            var scan = view.Scan;
            // Games Steam doesn't have, and games Steam has but that can't be set up from there (their tiles say why).
            var absent = scan?.NotFound.Where(n => n.OnSteamBut == null).Select(n => n.Game).ToList() ?? new List<SetupGame>();
            var broken = scan?.NotFound.Where(n => n.OnSteamBut != null).Select(n => n.Game).ToList() ?? new List<SetupGame>();
            string missing = (absent.Count == 0 ? "" : " " + In($"{Titles(absent)} {(absent.Count == 1 ? "isn't" : "aren't")} installed in Steam.",
                                                                $"{Titles(absent)} {(absent.Count == 1 ? "ist" : "sind")} in Steam nicht installiert."))
                           + (broken.Count == 0 ? "" : " " + In($"{Titles(broken)} can't be set up from Steam; {(broken.Count == 1 ? "its tile says" : "their tiles say")} why.",
                                                                $"{Titles(broken)} {(broken.Count == 1 ? "lässt" : "lassen")} sich nicht aus Steam einrichten; warum, steht {(broken.Count == 1 ? "auf der Kachel" : "auf den Kacheln")}."));
            switch (view.Stage)
            {
                case SetupStage.Looking:
                    GUI.Label(text, In("Looking for the games on Steam …", "Suche die Spiele auf Steam …"), look.Colour(look.Small, Dim));
                    break;
                case SetupStage.Found:
                case SetupStage.Cancelled:
                    string found = Titles(scan.Found.Select(f => f.Game));
                    string what = view.Stage == SetupStage.Cancelled
                        ? In($"Stopped; what was unpacked is kept. Set up goes on with {found}.", $"Angehalten; was entpackt ist, bleibt. Einrichten macht weiter mit {found}.")
                        : view.Folder != null ? In($"Found in \u201c{view.Folder.Name}\u201d: {found}.", $"In „{view.Folder.Name}“ gefunden: {found}.")
                        : lineBeforeEdition != null ? In($"Not set up yet: {found}. ", $"Noch nicht eingerichtet: {found}. ") + SetupHint
                        : In($"Found on Steam: {found}. ", $"Auf Steam gefunden: {found}. ") + SetupHint;
                    GUI.Label(text, what + missing, look.Small);
                    if (GUI.Button(buttonRect, In("Set up", "Einrichten"), look.Button)) StartSetup();
                    break;
                case SetupStage.Running:
                    var p = view.Progress;
                    string where = p == null ? In("Setting up …", "Wird eingerichtet …")
                                 : In($"Setting up {p.Game.Title} ({p.GameNumber} of {p.GameCount})", $"{p.Game.Title} wird eingerichtet ({p.GameNumber} von {p.GameCount})")
                                   + (p.File?.File != null ? $": {Path.GetFileName(p.File.File)}, {p.File.Bytes / Mb} {In("of", "von")} {p.File.TotalBytes / Mb} MB" : "");
                    GUI.Label(text, where, look.Small);
                    float part = p?.File == null || p.File.TotalBytes == 0 ? 0 : (float)p.File.Bytes / p.File.TotalBytes;
                    Bar(new Rect(Left, 1310, 1060, 12), part);
                    if (GUI.Button(buttonRect, In("Cancel", "Abbrechen"), look.ButtonOff)) setupCancel?.Cancel();
                    break;
                case SetupStage.NothingFound:
                    bool some = games.Any(g => g.Check.CanStart), single = some && scan.NotFound.Count == 1;     // one game comes with one of the collections
                    string titles = Titles(scan.NotFound.Select(n => n.Game));
                    GUI.Label(text, In($"{(some ? titles + " not found" : "No game found")} in Steam on this computer. " +
                                       $"{(single ? "It comes" : "They come")} with {string.Join(single ? " or " : " and ", SteamCollections.Names.Select(n => "\u201c" + n + "\u201d"))}. " +
                                       $"Install {(single ? "it" : "them")} in Steam" + (choose ? " and look again, or choose the folder of a copy you have." : ", then look again."),
                                       $"{(some ? titles + " nicht" : "Kein Spiel")} in Steam auf diesem Rechner gefunden. " +
                                       $"Enthalten {(single ? "ist es" : "sind sie")} in {string.Join(single ? " oder " : " und ", SteamCollections.Names.Select(n => "„" + n + "“"))}. " +
                                       $"Installiere {(single ? "es" : "sie")} in Steam und such " + (choose ? "neu, oder wähle den Ordner einer Kopie, die du hast." : "dann neu.")),
                              look.Colour(look.Small, WarningColour));
                    if (GUI.Button(buttonRect, In("Look again", "Neu suchen"), look.Button)) LookOnSteam();
                    break;
                case SetupStage.Choosing:
                    GUI.Label(text, In("Choosing a folder \u2026", "Ordner wird gewählt …"), look.Colour(look.Small, Dim));
                    break;
                case SetupStage.FolderProblem:
                    GUI.Label(text, In(view.Message), look.Colour(look.Small, WarningColour));
                    if (NotReady().Count > 0 && GUI.Button(buttonRect, In("Look again", "Neu suchen"), look.Button)) LookOnSteam();
                    break;
                case SetupStage.None:
                    // No look on Steam: every game that can't start is named in data-path.txt, or Steam doesn't sell it.
                    if (choose)
                    {
                        var stuck = games.Where(g => !g.Check.CanStart).ToList();
                        bool one = stuck.Count == 1;
                        GUI.Label(text, In($"{Titles(stuck)} can't start yet; {(one ? "its tile says" : "their tiles say")} why. " +
                                           $"To set {(one ? "it" : "them")} up, choose the folder of a copy you have.",
                                           $"{Titles(stuck)} {(one ? "startet" : "starten")} noch nicht; warum, steht {(one ? "auf der Kachel" : "auf den Kacheln")}. " +
                                           "Zum Einrichten wähle den Ordner einer Kopie, die du hast."), look.Colour(look.Small, Dim));
                    }
                    break;
                case SetupStage.Failed:
                    GUI.Label(text, In(view.Message), look.Colour(look.Small, WarningColour));
                    if (GUI.Button(buttonRect, In("Try again", "Noch einmal"), look.Button)) StartSetup();
                    break;
                case SetupStage.Done:
                    // What the setup or the sources want the player to know, then the games still missing, with Look again.
                    var notes = new List<string>();
                    if (view.Folder != null)
                    {
                        var set = games.Where(g => g.Check.CanStart && view.Folder.Found.Any(f => f.Game.Key == g.Profile.Key)).ToList();
                        if (set.Count > 0)
                            notes.Add(In($"{Titles(set)} {(set.Count == 1 ? "is" : "are")} set up from \u201c{view.Folder.Name}\u201d.",
                                         $"{Titles(set)} {(set.Count == 1 ? "ist" : "sind")} aus „{view.Folder.Name}“ eingerichtet."));
                    }
                    var stopped = view.Folder == null ? new List<Game>()
                        : games.Where(g => !g.Check.CanStart && view.Folder.Found.Any(f => f.Game.Key == g.Profile.Key)).ToList();
                    if (stopped.Count > 0)
                        notes.Add(In($"{Titles(stopped)} can't start from \u201c{view.Folder.Name}\u201d; {(stopped.Count == 1 ? "its tile says" : "their tiles say")} why.",
                                     $"{Titles(stopped)} {(stopped.Count == 1 ? "startet" : "starten")} nicht aus „{view.Folder.Name}“; warum, steht {(stopped.Count == 1 ? "auf der Kachel" : "auf den Kacheln")}."));
                    bool warn = view.Message != null || view.Folder?.Message != null || stopped.Count > 0;
                    if (view.Folder?.Message != null) notes.Add(In(view.Folder.Message));
                    if (view.Message != null) notes.Add(In("Set up, but ", "Eingerichtet, aber ") + In(view.Message) + ".");
                    if (scan != null)
                        notes.AddRange(scan.Found.Where(f => Note(f.Source) != null).Select(f => $"{f.Game.Title}: {Note(f.Source)}."));
                    if (scan != null && scan.Found.Any(f => Note(f.Source) != null)) warn = true;
                    string done = string.Join(" ", notes) + missing;
                    if (done.Length > 0) GUI.Label(text, done.Trim(), look.Colour(look.Small, warn ? WarningColour : Dim));
                    if (scan != null && scan.NotFound.Count > 0 && GUI.Button(buttonRect, In("Look again", "Neu suchen"), look.Button)) LookOnSteam();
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
            var dim = look.Colour(look.Version, Dim);
            switch (status.Stage)
            {
                case UpdateStage.Checking:
                    GUI.Label(line, In("Looking for a new version …", "Suche nach einer neuen Fassung …"), dim);
                    break;
                case UpdateStage.Available:
                    GUI.Label(new Rect(line.x, line.y, line.width - 220, line.height), In($"Version {status.Version} is out", $"Fassung {status.Version} ist da"), look.Colour(look.Version, ReadyColour));
                    if (GUI.Button(new Rect(Left + ListWidth - 200, 140, 200, 64), "Update", look.Button)) updater.Download();
                    break;
                case UpdateStage.Downloading:
                    GUI.Label(line, In($"Downloading {status.Version}: {status.Percent} %, then DreamForge starts again", $"{status.Version} wird geladen: {status.Percent} %, dann startet DreamForge neu"), dim);
                    Bar(new Rect(Left + ListWidth - 700, 200, 700, 12), status.Percent / 100f);
                    break;
                case UpdateStage.Restarting:
                    GUI.Label(line, In($"Version {status.Version} is downloaded, DreamForge starts again …", $"Fassung {status.Version} ist geladen, DreamForge startet neu …"), dim);
                    break;
                case UpdateStage.Failed when status.Version == null:
                    GUI.Label(line, In("Couldn't look for a new version: ", "Keine Suche nach einer neuen Fassung möglich: ") + In(status.Problem), dim);
                    break;
                case UpdateStage.Failed:
                    GUI.Label(new Rect(line.x, line.y, line.width - 220, line.height), In($"Couldn't update to {status.Version}: ", $"Update auf {status.Version} nicht möglich: ") + In(status.Problem), dim);
                    if (GUI.Button(new Rect(Left + ListWidth - 200, 140, 200, 64), "Update", look.Button)) updater.Download();
                    break;
            }
        }

        // ---- drawing ----

        void OnGUI()
        {
            if (games.Count == 0) return;   // starting a game from the command line
            look ??= new ProgramLook();
            var before = GUI.matrix;
            GUI.matrix = Canvas();

            GUI.Label(new Rect(Left, 70, 1200, 100), "DreamForge", look.Heading);
            // The player's version is the project's bundleVersion (PlayerSettings, set by the build: Editor/BuildVersion.cs).
            GUI.Label(new Rect(Left, 100, ListWidth, 40), In("Version ", "Fassung ") + Application.version, look.Version);
            DrawUpdate();
            if (newsOpen)
            {
                DrawNews();
                GUI.matrix = before;
                return;
            }
            GUI.Label(new Rect(Left, 175, 1200, 50), In("Choose a game", "Wähle ein Spiel"), look.Subheading);
            if (argumentError != null) GUI.Label(new Rect(Left, 220, ListWidth, 36), In(argumentError), look.Colour(look.Small, WarningColour));

            float tileWidth = (ListWidth - TileGap * (games.Count - 1)) / games.Count;
            for (int i = 0; i < games.Count; i++) DrawTile(games[i], new Rect(Left + i * (tileWidth + TileGap), TileTop, tileWidth, PictureHeight + InfoHeight));

            var settings = new Rect(Left, 966, ListWidth, 262);
            Fill(settings, Panel);
            GUI.Label(new Rect(settings.x + 40, settings.y + 8, 600, 40), In("Settings", "Einstellungen"), look.Colour(look.Small, Dim));
            DrawLanguage(new Rect(settings.xMax - 340, settings.y + 10, 300, 48), Idle);
            DrawSettings(new Rect(settings.x + 40, settings.y + 50, settings.width - 80, 202));

            DrawSetup();
            if (GUI.Button(new Rect(Left + ListWidth - 300, 1240, 300, 76), In("Saves folder", "Spielstände"), look.ButtonOff)) OpenSavesFolder();
            if (GUI.Button(new Rect(Left + ListWidth - 300, 1336, 300, 76), In("What's new", "Neuigkeiten"), look.ButtonOff))
            {
                newsPage ??= new NewsPage();
                newsPage.ToTop();
                newsOpen = true;
            }

            GUI.matrix = before;
        }

        /// <summary>The page "What's new" under the list's heading; Back or Escape leads to the list.</summary>
        void DrawNews()
        {
            GUI.Label(new Rect(Left, 175, 1200, 50), In("What's new", "Neuigkeiten"), look.Subheading);
            Fill(new Rect(Left, TileTop, ListWidth, 950), Panel);
            newsPage.Draw(new Rect(Left + 40, TileTop + 36, ListWidth - 60, 950 - 72), Application.version, look.Title, look.Colour(look.Small, Dim), look.Colour(look.Small, ReadyColour), look.Page, look.PageBar, look.PageThumb);
            var e = Event.current;
            bool escape = e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape;
            if (escape) e.Use();
            if (GUI.Button(new Rect(Left, 1240, 220, 76), In("Back", "Zurück"), look.Button) || escape) newsOpen = false;
            DrawLanguage(new Rect(Left + ListWidth - 300, 1240, 300, 76), Idle);
        }

        /// <summary>
        /// Not while a setup runs, a folder is being chosen, HD pictures are loaded or an update downloads: a game started
        /// then would stop the setup or the pictures, or keep the update from being applied.
        /// </summary>
        bool Idle
        {
            get
            {
                var updateStage = AppUpdate.Updater?.Status.Stage ?? UpdateStage.None;
                return setup.Stage != SetupStage.Running && setup.Stage != SetupStage.Choosing && !HdRunning
                       && updateStage != UpdateStage.Downloading && updateStage != UpdateStage.Restarting;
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
            bool canStart = game.Check.CanStart && Idle;
            GUI.Label(new Rect(info.x + 24, info.y + 14, info.width - 48, 44), game.Profile.Title, look.Colour(look.Title, canStart ? TextColour : Dim));
            string state = game.Check.Readiness == GameReadiness.Ready ? In("Ready", "Bereit")
                         : game.Check.Readiness == GameReadiness.Warning ? In(game.Check.Message)
                         : NotReadyText(game);
            // Only the two languages' own editions can miss, so each text names the one it is written in.
            if (game.Check.CanStart && game.Edition == EditionState.Missing) state += In(". Starts in German: no English edition found", ". Startet auf Englisch: keine deutsche Ausgabe gefunden");
            var colour = game.Check.Readiness == GameReadiness.Ready ? ReadyColour : game.Check.Readiness == GameReadiness.Warning ? WarningColour : Dim;
            var stateStyle = look.Colour(look.Status, colour);
            // The packages' lines follow the state: at its place under "Ready", further down under a warning of several lines.
            bool texts = game.TextsFolder != null && German;      // their line under that of the HD pictures needs the room it keeps below the state
            float hdTop = game.HdFolder == null && !texts ? info.y + 190 : Mathf.Clamp(info.y + 76 + stateStyle.CalcHeight(new GUIContent(state), info.width - 48), info.y + (texts ? 102 : 112), info.y + 148);
            GUI.Label(new Rect(info.x + 24, info.y + 70, info.width - 48, hdTop - info.y - 70), state, stateStyle);
            DrawPackages(game, info, hdTop, canStart);
            var play = new Rect(info.x + 24, info.y + 200, 180, 76);
            if (canStart)
            {
                if (GUI.Button(play, In("Play", "Spielen"), look.Button)) GameStart.BeginFromList(game.Profile.Key);
            }
            else GUI.Label(play, In("Play", "Spielen"), look.Colour(look.ButtonOff, Dim));
        }

        /// <summary>
        /// The settings rows, under their heading: the switch between the original's handling and look and the fork's
        /// (settings.json, presentation.style), mouse look (presentation.mouseLook) and the in-between frames (presentation.inBetweenFrames).
        /// </summary>
        void DrawSettings(Rect area)
        {
            var p = engineSettings.Presentation;
            bool original = p.Style == PlayStyle.Original;
            string Key(GameKey what) => World.SystemKeys.Label(engineSettings.Keys, what);
            Row(0, "Original mode", original, In($"Its walking, fights, pointer and pictures, without the two below; {Key(GameKey.OriginalMode)} in play", $"Laufen, Kampf, Zeiger und Bilder wie damals, ohne die zwei unten; Taste {Key(GameKey.OriginalMode)}"),
                () => p.Style = p.Style == PlayStyle.Original ? PlayStyle.Modern : PlayStyle.Original, () => $"style {p.Style}");
            Row(1, "Mouse look", p.MouseLook == MouseLook.Look, In($"In play: hold the right button to look around, {Key(GameKey.MouseLook)} on or off, {Key(GameKey.NextHand)} next hand", $"Im Spiel: rechte Maustaste zum Umsehen halten, {Key(GameKey.MouseLook)} an/aus, {Key(GameKey.NextHand)} nächste Hand"),
                () => p.MouseLook = p.MouseLook == MouseLook.Look ? MouseLook.Original : MouseLook.Look, () => $"mouse look {p.MouseLook}");
            Row(2, In("Smooth camera", "Weiche Kamera"), p.InBetweenFrames, In("The camera glides between the original's pictures", "Die Kamera gleitet zwischen den Bildern des Originals"),
                () => p.InBetweenFrames = !p.InBetweenFrames, () => $"in-between frames {(p.InBetweenFrames ? "on" : "off")}");

            void Row(int n, string name, bool on, string hint, Action flip, Func<string> what)
            {
                float y = area.y + n * 70;
                GUI.Label(new Rect(area.x, y + 7, 340, 52), name, look.Title);
                if (GUI.Button(new Rect(area.x + 360, y, 140, 60), on ? In("On", "An") : In("Off", "Aus"), on ? look.Button : look.ButtonOff)) Toggle(flip, what);
                bool problem = n == 0 && settingsError != null;
                GUI.Label(new Rect(area.x + 560, y + 12, area.width - 560, 52), problem ? In(settingsError) : hint, look.Colour(look.Small, problem ? WarningColour : Dim));
            }
        }

        /// <summary>Flips a switch with <paramref name="flip"/> and writes the file; when it can't be written, flips it back. <paramref name="what"/> names the new value for the log.</summary>
        void Toggle(Action flip, Func<string> what)
        {
            flip();
            if (!Write(() => engineSettings.Save(UnityDataPaths.SettingsFile), what)) flip();   // the button shows what the game will start with: the file's value
        }

        /// <summary>Writes settings.json with <paramref name="save"/>; when it can't, false, and the settings say why.</summary>
        bool Write(Action save, Func<string> what)
        {
            try
            {
                save();
                settingsError = null;
                Debug.Log($"[Launcher] {what()}, written to {UnityDataPaths.SettingsFile}");
                return true;
            }
            catch (Exception e)
            {
                settingsError = engineSettings.Problem ?? new BothLanguages($"can't write {EngineSettings.FileName}: {e.Message}", $"{EngineSettings.FileName} lässt sich nicht schreiben: {e.Message}");
                Debug.LogWarning("[Launcher] " + settingsError);
                return false;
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
    }
}
