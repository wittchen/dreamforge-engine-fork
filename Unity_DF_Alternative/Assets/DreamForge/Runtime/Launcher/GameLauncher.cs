// SPDX-License-Identifier: GPL-3.0-only
// The game list, the first picture of a player build (issue #2, docs/data-setup.md, "Player builds"): a tile per game
// with its title picture from its own files, its state and Play; settings below. "-game <key>" skips the list.
using System;
using System.Collections.Generic;
using System.IO;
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
        }

        readonly List<Game> games = new List<Game>();
        readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        /// <summary>"-game" with a bad value: shown above the list.</summary>
        string argumentError;
        /// <summary>Set when no data-path.txt was found: where the engine looked.</summary>
        string noDataPath;
        /// <summary>Set when a data-path.txt was found but couldn't be read: why.</summary>
        string dataPathError;
        /// <summary>The folder "Open folder" opens: the one of the data-path.txt in use, else persistentDataPath.</summary>
        string dataPathFolder;
        /// <summary>settings.json; the settings row changes it and writes it at once.</summary>
        EngineSettings engineSettings;
        /// <summary>Set when settings.json couldn't be read or written: shown in the settings row.</summary>
        string settingsError;
        GUIStyle heading, subheading, title, status, button, buttonOff, small, version;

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
            AddCamera();
            CheckGames();
            engineSettings = EngineSettings.Load(UnityDataPaths.SettingsFile, line => Debug.Log("[Launcher] " + line));
            settingsError = engineSettings.Problem;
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
                if (map == null) noDataPath = $"No {DataPaths.FileName} found. Looked in: {string.Join("; ", DataPaths.Candidates())}";
            }
            catch (Exception e)
            {
                dataPathError = $"{DataPaths.FileName} can't be read: {e.GetType().Name}: {e.Message}";
                Debug.LogError($"[Launcher] {dataPathError}");
            }
            dataPathFolder = used != null ? Path.GetDirectoryName(Path.GetFullPath(used)) : Application.persistentDataPath;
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
                }
                Debug.Log($"[Launcher] {profile.Key}: {game.Check.Readiness}" + (game.Picture != null ? ", title picture" : ""));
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
            foreach (var o in made)
                if (o != null) Destroy(o);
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
            GUI.Label(new Rect(Left, 175, 1200, 50), "Choose a game", subheading);
            if (argumentError != null) GUI.Label(new Rect(Left, 220, ListWidth, 36), argumentError, Colour(small, WarningColour));

            float tileWidth = (ListWidth - TileGap * (games.Count - 1)) / games.Count;
            for (int i = 0; i < games.Count; i++) DrawTile(games[i], new Rect(Left + i * (tileWidth + TileGap), TileTop, tileWidth, PictureHeight + InfoHeight));

            var settings = new Rect(Left, 980, ListWidth, 230);
            Fill(settings, Panel);
            GUI.Label(new Rect(settings.x + 40, settings.y + 12, 600, 40), "Settings", Colour(small, Dim));
            DrawSettings(new Rect(settings.x + 40, settings.y + 60, settings.width - 80, 156));

            if (GUI.Button(new Rect(Left, 1230, 300, 80), "Open folder", buttonOff)) OpenDataPathFolder();
            string help = dataPathError != null ? dataPathError + "\nHelp: docs/data-setup.md"
                        : noDataPath != null ? noDataPath + "\nPut data-path.txt there. Help: docs/data-setup.md"
                        : $"where {DataPaths.FileName} lives.  Help: docs/data-setup.md";
            bool warn = dataPathError != null || noDataPath != null;
            GUI.Label(new Rect(Left + 340, 1230, ListWidth - 340, 110), help, Colour(small, warn ? WarningColour : Dim));
            GUI.Label(new Rect(Left, 1320, ListWidth, 40), $"{GameProfile.GameOption} {GameProfile.Default.Key} on the command line skips this list", Colour(small, Dim));

            GUI.matrix = before;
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
            bool canStart = game.Check.CanStart;
            GUI.Label(new Rect(info.x + 24, info.y + 14, info.width - 48, 44), game.Profile.Title, Colour(title, canStart ? TextColour : Dim));
            string state = game.Check.Readiness == GameReadiness.Ready ? "Ready"
                         : game.Check.Readiness == GameReadiness.Warning ? game.Check.Message
                         : "Not set up: " + game.Check.Message;
            var colour = game.Check.Readiness == GameReadiness.Ready ? ReadyColour : game.Check.Readiness == GameReadiness.Warning ? WarningColour : Dim;
            GUI.Label(new Rect(info.x + 24, info.y + 70, info.width - 48, 120), state, Colour(status, colour));
            var play = new Rect(info.x + 24, info.y + 200, 180, 76);
            if (canStart)
            {
                if (GUI.Button(play, "Play", button)) GameStart.Begin(game.Profile.Key);
            }
            else GUI.Label(play, "Play", Colour(buttonOff, Dim));
        }

        /// <summary>
        /// The settings rows, under their heading: the mouse-look switch (settings.json, presentation.mouseLook) and the
        /// in-between frames switch (presentation.inBetweenFrames).
        /// </summary>
        void DrawSettings(Rect area)
        {
            var p = engineSettings.Presentation;
            bool on = p.MouseLook == MouseLook.Look;
            GUI.Label(new Rect(area.x, area.y + 10, 340, 56), "Mouse look", title);
            if (GUI.Button(new Rect(area.x + 360, area.y, 140, 64), on ? "On" : "Off", on ? button : buttonOff))
                Toggle(() => p.MouseLook = p.MouseLook == MouseLook.Look ? MouseLook.Original : MouseLook.Look, () => $"mouse look {p.MouseLook}");
            string hint = settingsError ?? "M switches it during play";
            GUI.Label(new Rect(area.x + 560, area.y + 14, area.width - 560, 56), hint, Colour(small, settingsError != null ? WarningColour : Dim));

            float row = area.y + 80;
            GUI.Label(new Rect(area.x, row + 10, 340, 56), "In-between frames", title);
            if (GUI.Button(new Rect(area.x + 360, row, 140, 64), p.InBetweenFrames ? "On" : "Off", p.InBetweenFrames ? button : buttonOff))
                Toggle(() => p.InBetweenFrames = !p.InBetweenFrames, () => $"in-between frames {(p.InBetweenFrames ? "on" : "off")}");
            GUI.Label(new Rect(area.x + 560, row + 14, area.width - 560, 56), "The camera glides between the original's pictures", Colour(small, Dim));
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

        void OpenDataPathFolder()
        {
            try
            {
                Directory.CreateDirectory(dataPathFolder);
                Application.OpenURL(new Uri(dataPathFolder).AbsoluteUri);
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
