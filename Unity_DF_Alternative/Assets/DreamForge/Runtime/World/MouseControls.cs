// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Data;
using DreamForge.Formats;
using DreamForge.Player;
using DreamForge.Settings;
using DreamForge.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
// DreamForge.Simulation has its own Keyboard and Mouse (the original's input); here they are the Input System's.
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Mouse = UnityEngine.InputSystem.Mouse;

namespace DreamForge.World
{
    /// <summary>
    /// The pointer over the play screen: it goes to the game's simulation in the original's pixels, with its buttons
    /// (<see cref="SimulationPointer"/>), and the game's own rules walk, use, open and switch. The profile's
    /// <see cref="PlayScreenLayout.Controls"/> say which part of the screen is what: over something in reach to use, the
    /// cursor is the layout's use cursor (S: 1); while a view zone i is held, cursor 3 + i; the movement panel keeps the pointer.
    ///
    /// Mouse look, a player's option for every game (settings.json, presentation.mouseLook, switched in the game list;
    /// M switches it for the running game): the pointer is locked and the mouse turns the party and tilts the view
    /// (FirstPersonController). In step mode the mouse only tilts. The locked pointer stands for the centre of the 3D
    /// view, and a small crosshair marks it; over something a click takes or uses it shows the game's cursor for it instead.
    /// It forgives a near miss: with nothing to use in its middle, the item or figure nearest to it counts
    /// (Simulation.CrosshairReach). In the view the left button takes and uses, the right one puts down or throws, in every
    /// game; X selects the next hand; the crosshair's clicks never walk (Simulation.WorldClicks.Click). The left Alt
    /// (Option) key frees the pointer and locks it again; it is free also while a screen, the menu or a question of the
    /// game or the view from above is open, and after Esc until the next click (Simulation.MouseLookPointer).
    ///
    /// INFERRED from data (docs/formats/images.md, "Cursors and the play screen's controls"):
    /// - RES0 entry 58 holds the cursors (16 x 32, in the play screen's palette: PortraitEffects): 0 pointer, 1 talk, 2 attack (sword), 3 turn left,
    ///   4 forward, 5 turn right, 6 turn around left, 7 turn around right, 8 strafe left, 9 back, 10 strafe right,
    ///   11 hand. Other games name their entry in the profile's PlayScreenLayout.CursorEntry (S: RES0 62, 11
    ///   cursors, revenloft-re src/engine/gfx/cursor.c: 0 pointer, 1 use or talk, 2 attack, 3-10 the view zones).
    ///   A cursor the entry doesn't have shows as the pointer.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // before SimulationHost (-40) takes the pointer
    [RequireComponent(typeof(LevelLoader))]
    public sealed class MouseControls : MonoBehaviour
    {
        /// <summary>M's cursors (RES0), the default layout's entry.</summary>
        public const int CursorEntry = 58;   // RES0
        public const int PointerCursor = 0, HandCursor = 11;

        [Header("Developer")]
        [SerializeField] bool showZoneOutlines;

        LevelLoader loader;
        GameFrame frame;
        Texture2D[] cursors;
        Vector2Int cursorSize;
        PlayScreenControls controls;
        bool mouseLook;   // for this game: settings.json when the scene starts, then M
        float lookSensitivity = (float)PresentationSettings.DefaultLookSensitivity;
        readonly MouseLookPointer pointer = new MouseLookPointer();
        Texture2D crosshair;

        /// <summary>Mouse look for the running game (M switches it); settings.json sets it when the scene starts.</summary>
        public bool MouseLookOn { get => mouseLook; set => mouseLook = value; }
        /// <summary>The pointer is locked to the centre of the 3D view this frame.</summary>
        public bool PointerLocked => pointer.Locked;

        /// <summary>The mouse ray through GUI point <paramref name="p"/>, from the player's eye.</summary>
        public Ray RayAt(Vector2 p) => loader.Player.Eye.ScreenPointToRay(new Vector3(p.x, Screen.height - p.y, 0));

        void Awake()
        {
            loader = GetComponent<LevelLoader>();
            frame = GetComponent<GameFrame>();
        }

        /// <summary>The profile's play screen controls (all three games have them).</summary>
        public PlayScreenControls Controls => controls ??= loader.Profile.Screen?.Controls;

        void Start()
        {
            var fx = GetComponent<PortraitEffects>();
            int entry = loader.Profile.Screen?.CursorEntry ?? CursorEntry;
            cursorsIntensity = loader.PaletteIntensity;
            cursors = fx?.Frames(entry);
            if (fx != null) cursorSize = fx.OriginalSize(entry);
            var settings = EngineSettings.Load(UnityDataPaths.SettingsFile, line => Debug.Log("[MOUSE] " + line));
            mouseLook = settings.Presentation.MouseLook == MouseLook.Look;
            lookSensitivity = (float)settings.Presentation.LookSensitivity;
        }

        // ---- geometry (GUI coordinates: pixels, origin top left) ----

        /// <summary>The 3D view on screen: the play screen's viewport, or the whole screen without the frame.</summary>
        public Rect ViewRect() => frame != null && frame.Showing ? GameFrame.ToGui(GameFrame.Viewport) : new Rect(0, 0, Screen.width, Screen.height);

        /// <summary>
        /// The simulation shows a whole screen of its own (the inventory, the conversation, the spell book screens;
        /// ScreenOverlay) instead of the play screen, or its menu strip runs: the pointer is free and maps onto the screen's
        /// pixels (the strip lies on the screen's top rows also without the frame), and the 3D view under it (shown only
        /// under the conversation's see-through pixels and below the strip) takes no click.
        /// </summary>
        bool SimScreenOpen => loader.Host != null && loader.Host.State != null
                              && (loader.Host.State.Screen.FullOpen || loader.Host.State.UiScreen == WorldClicks.ScreenInventory
                                  || loader.Host.State.MenuOpen);

        /// <summary>
        /// The play screen pixel (320 x 400) under GUI point <paramref name="p"/>. Without the frame the 3D view fills
        /// the window, so a point in it maps onto the viewport's pixels.
        /// </summary>
        public Vector2Int ScreenPoint(Vector2 p)
        {
            if (frame != null && frame.Showing || SimScreenOpen || QuestionOpen) return GameFrame.FromGui(p);
            var v = ViewRect();
            var vp = GameFrame.Viewport;
            return new Vector2Int(vp.x + Mathf.FloorToInt((p.x - v.x) / v.width * vp.width), vp.y + Mathf.FloorToInt((p.y - v.y) / v.height * vp.height));
        }

        /// <summary>Mouse look is on and the game asks for a place on the screen (yes or no, which member): the pointer is free for it, as on the game's own screens.</summary>
        bool QuestionOpen => mouseLook && loader.Host?.State != null && loader.Host.State.Input.Asked == PointerQuestion.Place;

        // ---- input ----

        // A key beside the held left Alt makes it part of a shortcut (Alt+Tab, Alt+F4, Cmd+Alt+Esc); the keys that walk don't.
        static bool ShortcutKey(Keyboard kb)
        {
            if (kb.leftCommandKey.isPressed || kb.rightCommandKey.isPressed || kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) return true;
            foreach (var key in kb.allKeys)
                if (key != null && key.wasPressedThisFrame && key != kb.leftAltKey && !Walks(key.keyCode)) return true;
            return false;
        }

        static bool Walks(Key key) => key == Key.W || key == Key.A || key == Key.S || key == Key.D || key == Key.LeftShift
                                      || key == Key.UpArrow || key == Key.DownArrow || key == Key.LeftArrow || key == Key.RightArrow;

        void OnApplicationFocus(bool focus)
        {
            if (!focus) pointer.FocusLost();
        }

        void Update()
        {
            var player = loader.Player;
            var host = loader.Host;
            if (player == null || host == null) return;
            var kb = SimulationKeys.TextEntry ? null : SystemKeys.EngineKeyboard;   // text entry: M, Esc and Alt are the game's text
            if (kb != null && kb.mKey.wasPressedThisFrame) mouseLook = !mouseLook;   // this game only; settings.json stays

            var mouse = Mouse.current;
            bool clicked = mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
            // The game's own screens and questions and the view from above (Tab) have the mouse.
            bool captured = host.Captured;   // the game's captured mouse locks the pointer as mouse look does
            var keys = Keyboard.current;   // not kb: Alt let go only while Cmd is held or text is typed would count as pressed anew
            bool alt = keys != null && keys.leftAltKey.isPressed;
            bool clickReaches = pointer.Update((mouseLook || captured) && mouse != null, !player.InputEnabled || SimScreenOpen || QuestionOpen,
                                               alt, alt && (SimulationKeys.TextEntry || ShortcutKey(keys)), kb != null && kb.escapeKey.wasPressedThisFrame, clicked);
            host.MouseLook = mouseLook;
            host.Crosshair = mouseLook && pointer.Locked;
            host.NextHand = mouseLook && player.InputEnabled && kb != null && kb.xKey.wasPressedThisFrame;
            player.MouseLook = mouseLook;
            player.PointerLocked = pointer.Locked;
            player.LookSensitivity = lookSensitivity;
            if (mouse == null)
            {
                // The mouse went away (unplugged) with a press held: the game gets the buttons let go at the pointer's last
                // point, so the party stops walking and a page waiting for the release goes on.
                simPressHeld = false;
                simViewZone = -1;
                simTarget = 0;
                host.Buttons = 0;
                host.Taps = 0;
                host.Repressed = 0;
                return;
            }
            // the locked pointer stands for the centre of the 3D view
            Vector2 p = pointer.Locked ? ViewRect().center : mouse.position.ReadValue();
            if (!pointer.Locked) p.y = Screen.height - p.y;   // to GUI coordinates
            SimulationPointer(host, player, mouse, p, clickReaches);
        }

        bool simPressHeld;   // a press that reached the game is held
        int simViewZone = -1;   // the view zone under a held press, for the cursor
        int simTarget;          // what the pointer is over in the view (WorldClicks.PointerTarget), for the cursor

        /// <summary>
        /// The pointer goes to the game in the play screen's pixels (320 x 400, held at its
        /// edges as the original's mouse is), with the buttons of a press that reached the game. Outside the window no
        /// press starts and, with no press held, the game keeps its place, on a spell book's list right of and below the
        /// window count as its edge (Simulation.Mouse.OutsideWindow). In the 3D view the
        /// point moves by mouse look's picture shift (ViewShift), so it names the original's pixel under it; a press
        /// there sends Unity's hit on a figure, fixture or floor item first, and what the pointer is over picks its
        /// shape. The game's own rules then walk, use, open the menu (S: at the top row) and switch step mode. Without the frame
        /// the window's top row (as high as one of the screen's rows) is the screen's top row.
        /// </summary>
        void SimulationPointer(SimulationHost host, FirstPersonController player, Mouse mouse, Vector2 p, bool clickReaches)
        {
            player.MouseTurns = host.State == null || !host.State.StepMovement;
            bool pressed = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;
            bool own = SimScreenOpen || QuestionOpen;
            // outside the window (the locked pointer stands at the view's centre) no press starts and the game keeps its place
            bool outside = p.x < 0 || p.y < 0 || p.x > Screen.width || p.y > Screen.height;
            host.Taps = 0;
            host.Repressed = 0;
            if (pressed && !outside) simPressHeld = clickReaches;   // outside a press neither starts nor ends one
            int buttons = !simPressHeld ? 0 : (mouse.leftButton.isPressed ? 1 : 0) | (mouse.rightButton.isPressed ? 2 : 0);   // Simulation.Mouse.ButtonLeft, ButtonRight
            // A button pressed and let go within this frame (a tap on the trackpad) ends with isPressed false; it goes to
            // the game as a press and its release (SimulationInput), as the original's interrupt sees every press
            int taps = !simPressHeld || !pressed ? 0 : (Tapped(mouse.leftButton) ? 1 : 0) | (Tapped(mouse.rightButton) ? 2 : 0);
            // A held button let go and pressed again within this frame (a quick double click) goes as its release and a press
            int repressed = !simPressHeld || !pressed ? 0 : (Repressed(mouse.leftButton) ? 1 : 0) | (Repressed(mouse.rightButton) ? 2 : 0);
            if (buttons == 0) simPressHeld = false;
            var s = ScreenPoint(p);
            // Without the frame the 3D view fills the window and its rows never reach the screen's top row, where the game
            // opens its menu: the window's top row stands for it (outside the window the game keeps its place).
            if ((frame == null || !frame.Showing) && !own && !outside && p.y <= Mathf.Max(1f, GameFrame.ScreenRect().height / GameFrame.Height))
                s.y = 0;
            s = new Vector2Int(Mathf.Clamp(s.x, 0, GameFrame.Width - 1), Mathf.Clamp(s.y, 0, GameFrame.Height - 1));
            var c = Controls;
            var area = c != null && !own ? c.AreaAt(s.x, s.y) : default;
            bool inView = area.Action == ScreenAction.View;
            if (inView && player.Eye != null)
            {
                int rows = Mathf.RoundToInt((float)ViewShift.Rows(player.Pitch, player.Eye.projectionMatrix.m11));
                s.y = Mathf.Clamp(s.y + rows, area.Box.Y, area.Box.Y + area.Box.H - 1);
            }
            if (outside && host.State != null)
            {
                int col = s.x, row = s.y;
                DreamForge.Simulation.Mouse.OutsideWindow(host.State, buttons, ref col, ref row);
                s = new Vector2Int(col, row);
            }
            host.Pointer = s;
            host.Buttons = buttons;
            host.Taps = taps;
            host.Repressed = repressed;
            int sightKind = 0, sightIndex = -1;
            if (inView) sightIndex = loader.SightAt(RayAt(p), out sightKind);
            var state = host.State;
            // the crosshair forgives a near miss, unless what is exactly in its middle can be used
            if (inView && host.Crosshair && state != null && WorldClicks.CrosshairTarget(state, sightKind, sightIndex) == 0
                && (state.Input.Asked == PointerQuestion.Figure || !WorldClicks.WallUsableAt(state, s.y, s.x)))
            {
                float pixel = ViewRect().width / GameFrame.Viewport.width;
                int near = loader.SightBeside((x, y) => RayAt(p + new Vector2(x, y) * pixel), (k, i) => WorldClicks.CrosshairTarget(state, k, i) != 0, out int nearKind);
                if (near >= 0) (sightKind, sightIndex) = (nearKind, near);
            }
            if (pressed && (buttons | taps) != 0 && inView)
            {
                host.SightKind = sightKind;
                host.SightIndex = sightIndex;
            }
            simTarget = state == null || own ? 0 : mouseLook ? WorldClicks.CrosshairTarget(state, sightKind, sightIndex) : WorldClicks.PointerTarget(state, sightKind, sightIndex);
            simViewZone = buttons != 0 && inView && !host.Crosshair ? PlayScreenControls.ZoneAt(c.ViewZones, s.x, s.y) : -1;
        }

        /// <summary>The button went down and up again within this frame (Input System: the state at the frame's end is up).</summary>
        static bool Tapped(UnityEngine.InputSystem.Controls.ButtonControl b) => b.wasPressedThisFrame && !b.isPressed;

        /// <summary>The button was let go and pressed again within this frame (held at its end, released within it).</summary>
        static bool Repressed(UnityEngine.InputSystem.Controls.ButtonControl b) => b.wasReleasedThisFrame && b.isPressed;

        // ---- drawing ----

        void OnGUI()
        {
            GUI.depth = -100;   // over everything
            if (showZoneOutlines) DrawZones();
            DrawCursor();
        }

        void DrawZones()
        {
            var c = Controls;
            if (c == null || frame == null || !frame.Showing) return;   // only on the frame: the zones' pixels are screen pixels
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, 0.35f);
            foreach (var zones in new[] { c.ViewZones, c.PanelZones })
                foreach (var z in zones)
                {
                    var r = GameFrame.ToGui(new RectInt(z.Box.X, z.Box.Y, z.Box.W, z.Box.H));
                    GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(r.x, r.yMax - 1, r.width, 1), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(r.x, r.y, 1, r.height), Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(r.xMax - 1, r.y, 1, r.height), Texture2D.whiteTexture);
                }
            GUI.color = old;
        }

        /// <summary>
        /// The cursor picture for what the pointer is over (revenloft-re cursor_show): something to use or talk to shows
        /// shape 1, a hostile figure shape 2, a held item the pointer with the item over it (DrawCursor), a held view zone
        /// its arrow, else the pointer; a floor item in reach shows the use cursor, also with an item held (M), and with mouse
        /// look in every game, but not with an item held, when a click takes none.
        /// </summary>
        int CursorNow() =>
            simTarget == 3 ? Controls?.UseCursor ?? PointerCursor : simTarget == 2 ? 1 : simTarget == 1 ? 2 : HeldPicture >= 0 || simViewZone < 0 ? PointerCursor : 3 + simViewZone;

        /// <summary>The option "Palette Intensity" the cursors were made with (LevelLoader.PaletteIntensity).</summary>
        int cursorsIntensity;

        /// <summary>Another palette intensity: the cursors made again in it (PortraitEffects makes its frames anew).</summary>
        void FollowCursorIntensity()
        {
            int intensity = loader.PaletteIntensity;
            if (intensity == cursorsIntensity || cursors == null) return;
            cursorsIntensity = intensity;
            cursors = GetComponent<PortraitEffects>()?.Frames(loader.Profile.Screen?.CursorEntry ?? CursorEntry);
        }

        void DrawCursor()
        {
            if (loader.Host?.State != null && loader.Host.State.FilmHidesPointer)
            {
                Cursor.visible = false;   // a film hides the pointer while it runs (GameState.FilmHidesPointer), the system's too
                return;
            }
            FollowCursorIntensity();
            bool locked = pointer.Locked;
            bool ours = cursors != null && cursors.Length > PointerCursor;
            Cursor.visible = !ours && !locked;
            if (Event.current.type != EventType.Repaint) return;
            if (locked)
            {
                // mouse look: the crosshair at the centre of the 3D view, or the cursor the free pointer would show there
                var centre = ViewRect().center;
                int c = ours ? CursorNow() : PointerCursor;
                if (c == PointerCursor || c >= cursors.Length) DrawCrosshair(centre);
                else DrawCursorPicture(c, centre);
                if (c == PointerCursor) DrawHeldItem(centre);   // the crosshair stands for the pointer's top left
                return;
            }
            if (!ours) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 p = mouse.position.ReadValue();
            p.y = Screen.height - p.y;
            int k = CursorNow();
            if (k >= cursors.Length) k = PointerCursor;   // an entry with fewer cursors
            DrawCursorPicture(k, p);
            if (k == PointerCursor) DrawHeldItem(p);
        }

        // ---- the held item on the pointer ----

        ResFile itemRes;
        ColorsFile itemColors;
        bool itemFilesMissing;
        readonly Dictionary<(int entry, int set), (Texture2D picture, Vector2Int size)> itemPictures =
            new Dictionary<(int, int), (Texture2D, Vector2Int)>();
        /// <summary>The option "Palette Intensity" the held items' pictures were made with (LevelLoader.PaletteIntensity).</summary>
        int itemIntensity;

        /// <summary>The RES1 entry of the item the simulation carries on the cursor (GameState.CursorSprite), or -1.</summary>
        int HeldPicture => loader.Host?.State != null ? loader.Host.State.CursorSprite : -1;

        /// <summary>
        /// revenloft-re cursor_show: with an item on the cursor its picture (RES1, the entry's first picture) stands over
        /// the pointer, both with their top left at <paramref name="p"/>; one picture pixel is one play screen pixel.
        /// </summary>
        void DrawHeldItem(Vector2 p)
        {
            int entry = HeldPicture;
            if (entry < 0 || loader.Host.State.UiScreen == Conversation.ScreenConversation && loader.Host.State.Dialogue.Rules.HidesHeldItem) return;
            var (t, size) = ItemPicture(entry, loader.Host.State.PaletteSet);
            if (t == null) return;
            var s = GameFrame.ScreenRect();
            HdArt.Draw(new Rect(p.x, p.y, size.x * s.width / GameFrame.Width, size.y * s.height / GameFrame.Height), t);
        }

        /// <summary>RES1 entry <paramref name="entry"/>'s first picture in palette set <paramref name="set"/> (an HD override
        /// in its place when there is one) and its original size, made once in the palette's intensity (LevelLoader.PaletteIntensity;
        /// another one frees the pictures made and makes them again); null when it can't be read.</summary>
        (Texture2D, Vector2Int) ItemPicture(int entry, int set)
        {
            int intensity = loader.PaletteIntensity;
            if (intensity != itemIntensity)
            {
                ForgetItemPictures();
                itemIntensity = intensity;
            }
            if (itemPictures.TryGetValue((entry, set), out var made)) return made;
            made = (null, Vector2Int.zero);
            try
            {
                if (itemRes == null && !itemFilesMissing)
                {
                    string resPath = DataPaths.Resolve(loader.Game, "RES1", loader.DataFolderOverride, out string e1);
                    string colorsPath = DataPaths.Resolve(loader.Game, "COLORS", loader.DataFolderOverride, out string e2);
                    if (resPath == null || colorsPath == null) { itemFilesMissing = true; Debug.LogWarning($"[MOUSE] {e1 ?? e2}"); }
                    else { itemRes = ResFile.Open(resPath); itemColors = ColorsFile.Open(colorsPath); }
                }
                if (itemRes != null && entry < itemRes.Entries.Count)
                {
                    var sheet = SpriteSheet.Decode(itemRes.ReadEntry(itemRes.Entries[entry]));
                    int w = sheet.Width, h = sheet.Height, row = w * 4;
                    Palette own = itemColors.Get(Mathf.Max(0, set)), shown = ScreenPalettes.Brightened(own, intensity);
                    var t = loader.HdArt?.Texture(Picture.Of(sheet, 0, "RES1", entry), own, shown);
                    if (t == null)
                    {
                        byte[] rgba = sheet.ToRgba(0, shown), flipped = new byte[rgba.Length];
                        for (int y = 0; y < h; y++) Buffer.BlockCopy(rgba, y * row, flipped, (h - 1 - y) * row, row);
                        t = new Texture2D(w, h, TextureFormat.RGBA32, false)
                        {
                            name = $"RES1 entry {entry} (held item)", filterMode = FilterMode.Point,
                            wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                        };
                        t.LoadRawTextureData(flipped);
                        t.Apply(false, true);
                    }
                    made = (t, new Vector2Int(w, h));
                }
            }
            catch (Exception ex) { Debug.LogWarning($"[MOUSE] RES1 entry {entry}: {ex.Message}"); }
            itemPictures[(entry, set)] = made;
            return made;
        }

        /// <summary>Cursor <paramref name="k"/> of the game's cursors, clicking at <paramref name="p"/>.</summary>
        void DrawCursorPicture(int k, Vector2 p)
        {
            var t = cursors[k];
            // one cursor pixel = one play screen pixel; the pointer clicks at its top left, arrows at their centre
            var s = GameFrame.ScreenRect();
            // sized from the original picture, so an HD cursor keeps the same size on screen
            int cw = cursorSize.x > 0 ? cursorSize.x : t.width, ch = cursorSize.y > 0 ? cursorSize.y : t.height;
            float w = cw * s.width / GameFrame.Width, h = ch * s.height / GameFrame.Height;
            bool atTopLeft = k == PointerCursor || k == HandCursor || (Controls != null && k == Controls.UseCursor);
            var at = atTopLeft ? p : p - new Vector2(w / 2, h / 2);
            HdArt.Draw(new Rect(at.x, at.y, w, h), t);
        }

        /// <summary>The crosshair, its middle pixel on <paramref name="p"/>, one of its pixels as large as a pixel of the play screen.</summary>
        void DrawCrosshair(Vector2 p)
        {
            if (crosshair == null) crosshair = MakeCrosshair();
            var s = GameFrame.ScreenRect();
            float w = crosshair.width * s.width / GameFrame.Width, h = crosshair.height * s.height / GameFrame.Height;
            GUI.DrawTexture(new Rect(p.x - w / 2, p.y - h / 2, w, h), crosshair);
        }

        /// <summary>
        /// Mouse look's crosshair, 9 x 9 pixels: a light cross 7 pixels across with a dark edge, so it shows on light and
        /// dark walls alike (the approved picture maussicht-kreuz.png).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "mouse look's crosshair; the original has a free pointer and no crosshair")]
        static Texture2D MakeCrosshair()
        {
            const int n = 9, mid = n / 2;
            var clear = new Color32(0, 0, 0, 0);
            var dark = new Color32(0, 0, 0, 255);
            var light = new Color32(255, 255, 255, 255);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool line = (x == mid && y >= 1 && y <= n - 2) || (y == mid && x >= 1 && x <= n - 2);
                bool edge = Mathf.Abs(x - mid) <= 1 || Mathf.Abs(y - mid) <= 1;
                px[y * n + x] = line ? light : edge ? dark : clear;   // symmetric, so the texture's rows running bottom up don't matter
            }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = "Mouse look crosshair", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            t.SetPixels32(px);
            t.Apply(false, true);
            return t;
        }

        void OnDisable() => Cursor.visible = true;

        void OnDestroy()
        {
            if (crosshair != null) Destroy(crosshair);
            ForgetItemPictures();
        }

        /// <summary>Frees the held items' pictures made from the game's pictures (HD overrides belong to HdArt) and forgets them all.</summary>
        void ForgetItemPictures()
        {
            foreach (var (t, _) in itemPictures.Values)
                if (t != null && !HdArt.IsOverride(t)) Destroy(t);
            itemPictures.Clear();
        }
    }
}
