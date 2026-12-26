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
    /// <see cref="PlayScreenLayout.Controls"/> say which part of the screen is what: over something in reach to take or use, the
    /// cursor is the layout's use cursor, a hand; over someone to talk to the speech bubble; while a view zone i is held, cursor 3 + i; the movement panel keeps the pointer.
    ///
    /// Mouse look, a player's option for every game (settings.json, presentation.mouseLook, switched in the game list;
    /// M switches it for the running game): the pointer stays free, and while the right button is held over the 3D view the
    /// mouse turns the party and tilts the view (FirstPersonController) and the pointer waits where it was. In step mode the
    /// mouse only tilts. In the view the left button takes and uses, a short right click puts down or throws
    /// (Simulation.MouseLookPointer), in every game; X selects the next hand. The pointer forgives a near miss: with nothing
    /// to use under it, the item or figure nearest to it counts (Simulation.ClickReach). A click while looking around never
    /// walks (Simulation.WorldClicks.Click).
    ///
    /// O switches the running game between the original's handling and look and the fork's (PlayStyle, SimulationHost.Style);
    /// in the original's there is no mouse look and M does nothing, and it comes back as it was.
    ///
    /// INFERRED from data (docs/formats/images.md, "Cursors"):
    /// - RES0 entry 58 holds the cursors (16 x 32, in the play screen's palette: PortraitEffects): 0 pointer, 1 talk, 2 attack (sword), 3 turn left,
    ///   4 forward, 5 turn right, 6 turn around left, 7 turn around right, 8 strafe left, 9 back, 10 strafe right,
    ///   11 hand. Other games name their entry in the profile's PlayScreenLayout.CursorEntry (S: RES0 62, 11
    ///   cursors, revenloft-re src/engine/gfx/cursor.c: 0 pointer, 1 use or talk, 2 attack, 3-10 the view zones).
    ///   S has no hand, so it gets HandPicture's. Another cursor the entry doesn't have shows as the pointer.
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
        Texture2D hand;   // HandPicture, for a game without one
        Vector2 kept;   // where the pointer waits while the mouse looks around (GUI coordinates)
        int putBack;    // frames left in which the system's pointer goes back there

        /// <summary>Mouse look for the running game (M switches it); settings.json sets it when the scene starts.</summary>
        public bool MouseLookOn { get => mouseLook && loader.Host?.Style != PlayStyle.Original; set => mouseLook = value; }
        /// <summary>Degrees per pixel of mouse movement; settings.json sets it when the scene starts, then the menu.</summary>
        public float LookSensitivity { get => lookSensitivity; set => lookSensitivity = value; }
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
            cursorsVersion = loader.ArtVersion;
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
        bool QuestionOpen => MouseLookOn && loader.Host?.State != null && loader.Host.State.Input.Asked == PointerQuestion.Place;

        // ---- input ----

        void OnApplicationFocus(bool focus)
        {
            if (!focus) pointer.FocusLost();
        }

        void Update()
        {
            var player = loader.Player;
            var host = loader.Host;
            if (player == null || host == null) return;
            var kb = SimulationKeys.TextEntry ? null : SystemKeys.EngineKeyboard;   // text entry: M, X and O are the game's text
            // for this game only; settings.json stays
            if (kb != null && kb.oKey.wasPressedThisFrame) host.Style = host.Style == PlayStyle.Original ? PlayStyle.Modern : PlayStyle.Original;
            if (kb != null && kb.mKey.wasPressedThisFrame && host.Style != PlayStyle.Original) mouseLook = !mouseLook;
            bool look = MouseLookOn;

            var mouse = Mouse.current;
            // The game's own screens and questions and the view from above (Tab) have the mouse.
            bool taken = !player.InputEnabled || SimScreenOpen || QuestionOpen;
            Vector2 p = mouse != null ? PointerAt(mouse) : kept;
            bool canLook = look && mouse != null && !taken && !host.Captured && !(host.State != null && host.State.Screen.PageOpen)
                           && (pointer.HasButton || OverView(p));
            bool looked = pointer.Looking;
            bool rightClick = pointer.Update(canLook, mouse != null && mouse.rightButton.wasPressedThisFrame, mouse != null && mouse.rightButton.isPressed,
                                             mouse != null ? mouse.delta.ReadValue().magnitude : 0, Time.unscaledDeltaTime);
            if (pointer.Looking) (kept, putBack) = (p, 0);
            else if (looked) putBack = 2;   // the lock left the system's pointer at the window's centre; it ends after this frame's Update
            else if (putBack > 0) putBack--;
            if (putBack > 0 && mouse != null) mouse.WarpCursorPosition(new Vector2(kept.x, Screen.height - kept.y));
            host.MouseLook = look;
            host.Looking = pointer.Looking;
            host.NextHand = look && player.InputEnabled && kb != null && kb.xKey.wasPressedThisFrame;
            player.MouseLook = look;
            player.PointerLocked = pointer.Looking || host.Captured && !taken;   // the game's captured mouse has no pointer either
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
            SimulationPointer(host, player, mouse, p, rightClick);
        }

        /// <summary>Where the pointer is, in GUI coordinates: where it waits while the mouse looks around and until the system's pointer is back there, else the mouse's place.</summary>
        Vector2 PointerAt(Mouse mouse)
        {
            if (pointer.Looking || putBack > 0) return kept;
            Vector2 p = mouse.position.ReadValue();
            p.y = Screen.height - p.y;
            return p;
        }

        /// <summary>GUI point <paramref name="p"/> lies in the window over the play screen's 3D view.</summary>
        bool OverView(Vector2 p)
        {
            if (Controls == null || p.x < 0 || p.y < 0 || p.x > Screen.width || p.y > Screen.height) return false;
            var s = ScreenPoint(p);
            return Controls.AreaAt(s.x, s.y).Action == ScreenAction.View;
        }

        bool simPressHeld;   // a press that reached the game is held
        int simViewZone = -1;   // the view zone under a held press, for the cursor
        int simTarget;          // what the pointer is over in the view (WorldClicks.PointerTarget), for the cursor

        /// <summary>
        /// The pointer goes to the game in the play screen's pixels (320 x 400, held at its
        /// edges as the original's mouse is), with the buttons of a press that reached the game: mouse look's right button only
        /// as the click it was in the end (<paramref name="rightClick"/>), pressed and let go at once. Outside the window no
        /// press starts and, with no press held, the game keeps its place, on a spell book's list right of and below the
        /// window count as its edge (Simulation.Mouse.OutsideWindow). In the 3D view the
        /// point moves by mouse look's picture shift (ViewShift), so it names the original's pixel under it; a press
        /// there sends Unity's hit on a figure, fixture or floor item first, and what the pointer is over picks its
        /// shape. The game's own rules then walk, use, open the menu (S: at the top row) and switch step mode. Without the frame
        /// the window's top row (as high as one of the screen's rows) is the screen's top row.
        /// </summary>
        void SimulationPointer(SimulationHost host, FirstPersonController player, Mouse mouse, Vector2 p, bool rightClick)
        {
            player.MouseTurns = host.State == null || !host.State.StepMovement;
            bool lookButton = pointer.HasButton || rightClick;
            bool pressed = mouse.leftButton.wasPressedThisFrame || rightClick || mouse.rightButton.wasPressedThisFrame && !lookButton;
            bool own = SimScreenOpen || QuestionOpen;
            // outside the window no press starts and the game keeps its place
            bool outside = p.x < 0 || p.y < 0 || p.x > Screen.width || p.y > Screen.height;
            host.Taps = 0;
            host.Repressed = 0;
            if (pressed && !outside) simPressHeld = true;   // outside a press neither starts nor ends one
            int buttons = !simPressHeld ? 0 : (mouse.leftButton.isPressed ? 1 : 0) | (mouse.rightButton.isPressed && !lookButton ? 2 : 0);   // Simulation.Mouse.ButtonLeft, ButtonRight
            // A button pressed and let go within this frame (a tap on the trackpad) ends with isPressed false; it goes to
            // the game as a press and its release (SimulationInput), as the original's interrupt sees every press
            int taps = !simPressHeld || !pressed ? 0 : (Tapped(mouse.leftButton) ? 1 : 0) | (rightClick || Tapped(mouse.rightButton) && !lookButton ? 2 : 0);
            // A held button let go and pressed again within this frame (a quick double click) goes as its release and a press
            int repressed = !simPressHeld || !pressed ? 0 : (Repressed(mouse.leftButton) ? 1 : 0) | (Repressed(mouse.rightButton) && !lookButton ? 2 : 0);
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
            // mouse look's pointer forgives a near miss, unless what is exactly under it can be used
            if (inView && MouseLookOn && state != null && WorldClicks.LookTarget(state, sightKind, sightIndex) == 0
                && (state.Input.Asked == PointerQuestion.Figure || !WorldClicks.WallUsableAt(state, s.y, s.x)))
            {
                var view = ViewRect();
                float pixel = view.width / GameFrame.Viewport.width;
                Ray? Beside(int x, int y)
                {
                    var at = p + new Vector2(x, y) * pixel;
                    return view.Contains(at) ? RayAt(at) : (Ray?)null;     // the eye's rays go on past the picture's edge
                }
                int near = loader.SightBeside(Beside, (k, i) => WorldClicks.LookTarget(state, k, i) != 0, out int nearKind);
                if (near >= 0) (sightKind, sightIndex) = (nearKind, near);
            }
            if (pressed && (buttons | taps) != 0 && inView)
            {
                host.SightKind = sightKind;
                host.SightIndex = sightIndex;
            }
            simTarget = state == null || own ? 0 : MouseLookOn ? WorldClicks.LookTarget(state, sightKind, sightIndex) : WorldClicks.PointerTarget(state, sightKind, sightIndex);
            simViewZone = buttons != 0 && inView && !pointer.Looking ? PlayScreenControls.ZoneAt(c.ViewZones, s.x, s.y) : -1;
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
        /// The cursor picture for what the pointer is over (revenloft-re cursor_show): someone to talk to shows
        /// shape 1, something to use the use cursor, a hostile figure shape 2, a held item the pointer with the item over it (DrawCursor), a held view zone
        /// its arrow, else the pointer; a floor item in reach shows the use cursor, with an item held only where the original
        /// does (M without mouse look), as a click takes none then.
        /// </summary>
        int CursorNow() =>
            simTarget == 3 ? Controls?.UseCursor ?? PointerCursor : simTarget == 2 ? 1 : simTarget == 1 ? 2 : HeldPicture >= 0 || simViewZone < 0 ? PointerCursor : 3 + simViewZone;

        /// <summary>The option "Palette Intensity" the cursors were made with (LevelLoader.PaletteIntensity).</summary>
        int cursorsIntensity, cursorsVersion;   // and LevelLoader.ArtVersion

        /// <summary>Another palette intensity: the cursors made again in it (PortraitEffects makes its frames anew).</summary>
        void FollowCursorIntensity()
        {
            int intensity = loader.PaletteIntensity;
            if (intensity == cursorsIntensity && loader.ArtVersion == cursorsVersion || cursors == null) return;
            cursorsVersion = loader.ArtVersion;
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
            bool ours = cursors != null && cursors.Length > PointerCursor;
            Cursor.visible = !ours && !loader.Player.PointerLocked;
            if (Event.current.type != EventType.Repaint || !ours) return;
            var mouse = Mouse.current;
            if (mouse == null || loader.Player.PointerLocked && !pointer.Looking) return;   // the game's captured mouse shows none
            Vector2 p = PointerAt(mouse);
            int k = CursorNow();
            if (k >= cursors.Length && k != Controls?.UseCursor) k = PointerCursor;   // an entry with fewer cursors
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
        int itemIntensity, itemVersion;   // and LevelLoader.ArtVersion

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
            if (intensity != itemIntensity || loader.ArtVersion != itemVersion)
            {
                ForgetItemPictures();
                itemVersion = loader.ArtVersion;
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
            var t = k < cursors.Length ? cursors[k] : hand != null ? hand : hand = HandPicture.Make();
            // one cursor pixel = one play screen pixel; the pointer clicks at its top left, arrows at their centre
            var s = GameFrame.ScreenRect();
            // sized from the original picture, so an HD cursor keeps the same size on screen
            int cw = cursorSize.x > 0 ? cursorSize.x : t.width, ch = cursorSize.y > 0 ? cursorSize.y : t.height;
            float w = cw * s.width / GameFrame.Width, h = ch * s.height / GameFrame.Height;
            bool atTopLeft = k == PointerCursor || k == HandCursor || (Controls != null && k == Controls.UseCursor);
            var at = atTopLeft ? p : p - new Vector2(w / 2, h / 2);
            HdArt.Draw(new Rect(at.x, at.y, w, h), t);
        }

        void OnDisable() => Cursor.visible = true;

        void OnDestroy()
        {
            if (hand != null) Destroy(hand);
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
