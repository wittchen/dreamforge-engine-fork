// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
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
    /// The original's mouse scheme: a visible game cursor, the 3D view split into movement zones (hold the left
    /// button to move or turn that way), and clickable screen parts: portraits open the character sheet, the
    /// menu button opens the game menu, and the play screen's arrow pad works like the zones.
    ///
    /// A profile with <see cref="PlayScreenLayout.Controls"/> (S) brings its own click areas and zones, ported from
    /// revenloft-re (Games/Strahd/StrahdsPossession.cs): the 3D view's zones in thirds (top corners move forward and
    /// turn, the middle sides turn), the movement panel's seven buttons, the compass window switching the original's
    /// step mode (snapping to 0, 90, 180 or 270 and to the cell's centre, "Stepping Mode On/Off" in the on-screen
    /// log), hands, caster icons and spell bars as areas that only report "not built yet", and the menu opening when
    /// the pointer reaches the screen's top row instead of a button. Over something in reach to use, the cursor is
    /// the layout's use cursor (S: 1); while a view zone i is held, cursor 3 + i; the movement panel keeps the pointer.
    /// With the simulation (S) the game takes the pointer and opens its own menu strip at the screen's top row
    /// (Simulation.GameMenu). M's play screen has areas for its options, its main menu and the load instead; a game without
    /// options of its own (P) opens the engine's menu there.
    /// Everything below describes the engine's own controls, used when the layout has none (P).
    ///
    /// Mouse look, a player's option for every game (settings.json, presentation.mouseLook, switched in the game list;
    /// M switches it for the running game): the pointer is locked and the mouse turns the party and tilts the view
    /// (FirstPersonController). In step mode the mouse only tilts. The locked pointer stands for the centre of the 3D
    /// view: a left click there is the left click above, and a small crosshair marks it; over something to use it shows
    /// the use cursor instead, by the same rule as the free pointer. The pointer is free, with everything above, while
    /// the left Alt (Option) key is held, while the menu, the character sheet or the view from above is open, and after
    /// Esc until the next click (Simulation.MouseLookPointer).
    ///
    /// INFERRED from data (docs/formats/images.md, "Cursors and the play screen's controls"):
    /// - RES0 entry 58 holds the cursors (16 x 32, palette 0): 0 pointer, 1 talk, 2 attack (sword), 3 turn left,
    ///   4 forward, 5 turn right, 6 turn around left, 7 turn around right, 8 strafe left, 9 back, 10 strafe right,
    ///   11 hand. Other games name their entry in the profile's PlayScreenLayout.CursorEntry (S: RES0 62, 11
    ///   cursors, revenloft-re src/engine/gfx/cursor.c: 0 pointer, 1 use or talk, 2 attack, 3-10 the view zones).
    ///   A cursor the entry doesn't have shows as the pointer.
    /// - The play screen's arrow pad (RES2 95) is a 3 x 3 grid: turn left / forward / turn right, turn around
    ///   left / forward / turn around right, strafe left / back / strafe right (its top middle button shows a
    ///   double arrow). The view zones follow the same grid; the middle does nothing (observed).
    /// - The menu button is the small bar at the top right of the play screen (M: also the one at the top left and the options button).
    /// - Over an item lying in reach, or a wall switch, lock or examine spot, the cursor is the hand (11); a
    ///   click picks the item up or uses the wall (E still does the same for what is in front).
    /// OBSERVED in the original (DOSBox, black-box; docs/formats/images.md "Observed in the original"): movement
    /// is smooth and continuous while a key is held, not stepped, so step mode is an option that is off (in M an
    /// inspector option of the engine; in S the original's own, on the compass).
    /// NOT FROM DATA: where the zone boundaries are, the speeds, the hand's reach, and each cursor's click
    /// point. They are live settings to dial in against the game. The attack cursor waits on combat.
    /// </summary>
    [DefaultExecutionOrder(-50)]   // before the player reads ExternalMove / ExternalTurn
    [RequireComponent(typeof(LevelLoader))]
    public sealed class MouseControls : MonoBehaviour
    {
        public enum Zone { None, TurnLeft, Forward, TurnRight, TurnAroundLeft, Use, TurnAroundRight, StrafeLeft, Back, StrafeRight, ForwardTurnLeft, ForwardTurnRight }

        /// <summary>The 3 x 3 grid, row by row from the top (as on the play screen's arrow pad).</summary>
        static readonly Zone[] Grid =
        {
            Zone.TurnLeft, Zone.Forward, Zone.TurnRight,
            Zone.TurnAroundLeft, Zone.Use, Zone.TurnAroundRight,
            Zone.StrafeLeft, Zone.Back, Zone.StrafeRight,
        };

        /// <summary>M's cursors (RES0), the default layout's entry.</summary>
        public const int CursorEntry = 58;   // RES0
        public const int PointerCursor = 0, TalkCursor = 1, AttackCursor = 2, HandCursor = 11;

        [Header("View zones (live; fractions of the 3D view)")]
        [SerializeField, Range(0.05f, 0.5f)] float leftColumnEnd = 0.3125f;   // OBSERVED in the original: 5/16
        [SerializeField, Range(0.5f, 0.95f)] float rightColumnStart = 0.6875f;   // OBSERVED: 11/16
        [SerializeField, Range(0.05f, 0.5f)] float topRowEnd = 0.3125f;   // OBSERVED: 5/16
        [SerializeField, Range(0.5f, 0.95f)] float bottomRowStart = 0.6875f;   // OBSERVED: 11/16
        [Header("Speeds (live)")]
        [Tooltip("Mouse-held movement speed, as a multiple of walking speed.")]
        [SerializeField, Range(0.1f, 3f)] float moveSpeed = 1f;
        [Tooltip("Turn-around zones: degrees per second while held. OBSERVED roughly (about 68).")]
        [SerializeField, Range(10f, 360f)] float turnAroundSpeed = 68f;
        [Tooltip("Turning speed in degrees per second (mouse and keys).")]
        [SerializeField, Range(10f, 360f)] float turnSpeed = 53f;   // OBSERVED in the original: about 53 degrees a second
        [Header("Movement style")]
        [Tooltip("Off (default): smooth, continuous movement while the button is held, as observed in the original. " +
                 "On: each click moves one cell or turns 90 degrees. In M a grid-crawler option, NOT what the original does; " +
                 "in S the original's step mode, which a click on the compass switches.")]
        [SerializeField] bool stepMovement;
        [Tooltip("Step mode: seconds per step.")]
        [SerializeField, Range(0.05f, 1f)] float stepSeconds = 0.3f;
        [Header("Developer")]
        [SerializeField] bool showZoneOutlines;

        /// <summary>Play screen regions (320 x 400 pixels), measured from RES2 95.</summary>
        public static readonly RectInt MenuButton = new RectInt(292, 3, 26, 15);
        public static readonly RectInt ArrowPad = new RectInt(134, 289, 52, 79);

        LevelLoader loader;
        PartyPanel party;
        GameFrame frame;
        Texture2D[] cursors;
        Vector2Int cursorSize;
        Zone held = Zone.None;
        PlayScreenControls controls;
        OnScreenLog screenLog;
        MoveZone[] heldZones;   // with controls: the table the held zone follows the pointer in
        int heldViewZone = -1;   // with controls: the held view zone's index (cursor 3 + index), -1 = none
        bool mouseLook;   // for this game: settings.json when the scene starts, then M
        float lookSensitivity = (float)PresentationSettings.DefaultLookSensitivity;
        readonly MouseLookPointer pointer = new MouseLookPointer();
        Texture2D crosshair;
        bool atMenuEdge;
        /// <summary>The engine's menu (M, P); with the simulation the game's menu strip is the menu and this stays closed.</summary>
        bool menuOpen;
        int engineMenuRequests;     // those of the game (GameState.EngineMenuRequests) already answered
        string menuMessage;
        List<string> saves;

        public bool MenuOpen => menuOpen;
        public string MenuMessage => menuMessage;
        public Zone Held => held;
        /// <summary>Mouse look for the running game (M switches it); settings.json sets it when the scene starts.</summary>
        public bool MouseLookOn { get => mouseLook; set => mouseLook = value; }
        /// <summary>The pointer is locked to the centre of the 3D view this frame.</summary>
        public bool PointerLocked => pointer.Locked;
        public bool StepMovement { get => stepMovement; set => stepMovement = value; }
        public bool Stepping => stepping;

        /// <summary>The mouse ray through GUI point <paramref name="p"/>, from the player's eye.</summary>
        public Ray RayAt(Vector2 p) => loader.Player.Eye.ScreenPointToRay(new Vector3(p.x, Screen.height - p.y, 0));

        /// <summary>Whether the hand cursor shows at <paramref name="p"/>: an item or usable wall in reach under it.</summary>
        public bool HandAt(Vector2 p) =>
            loader.Player != null && ViewRect().Contains(p) && loader.HandTarget(RayAt(p), out _, out _, out _);

        void Awake()
        {
            loader = GetComponent<LevelLoader>();
            party = GetComponent<PartyPanel>();
            frame = GetComponent<GameFrame>();
        }

        /// <summary>The profile's play screen controls, or null for the engine's controls of M.</summary>
        public PlayScreenControls Controls => controls ??= loader.Profile.Screen?.Controls;

        void Start()
        {
            screenLog = GetComponent<OnScreenLog>();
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

        /// <summary>The zone of the 3D view under <paramref name="p"/>, or None outside the view.</summary>
        public Zone ZoneAt(Vector2 p)
        {
            var v = ViewRect();
            if (!v.Contains(p)) return Zone.None;
            float fx = (p.x - v.x) / v.width, fy = (p.y - v.y) / v.height;
            int col = fx < leftColumnEnd ? 0 : fx < rightColumnStart ? 1 : 2;
            int row = fy < topRowEnd ? 0 : fy < bottomRowStart ? 1 : 2;
            return Grid[row * 3 + col];
        }

        /// <summary>The arrow pad button under <paramref name="p"/> (play screen only), or None.</summary>
        public Zone PadAt(Vector2 p)
        {
            if (frame == null || !frame.Showing) return Zone.None;
            var r = GameFrame.ToGui(ArrowPad);
            if (!r.Contains(p)) return Zone.None;
            int col = Mathf.Clamp((int)((p.x - r.x) / r.width * 3), 0, 2), row = Mathf.Clamp((int)((p.y - r.y) / r.height * 3), 0, 2);
            var z = Grid[row * 3 + col];
            return z == Zone.Use ? Zone.Forward : z;   // the pad's middle button is a forward arrow
        }

        /// <summary>The party slot whose portrait is under <paramref name="p"/>, or -1.</summary>
        public int PortraitAt(Vector2 p)
        {
            if (party == null || party.Save == null) return -1;
            for (int i = 0; i < SaveGame.PartySize; i++)
            {
                if (party.Save.Party[i].IsEmpty) continue;
                if (frame != null && frame.Showing) { if (GameFrame.ToGui(frame.PortraitBoxes[i]).Contains(p)) return i; }
                else if (party.PanelShowing && party.PanelSlotRect(i).Contains(p)) return i;
            }
            return -1;
        }

        public Rect MenuRect() => frame != null && frame.Showing ? GameFrame.ToGui(MenuButton) : new Rect(Screen.width - 76, 6, 70, 24);

        bool Busy => menuOpen || (party != null && party.SheetVisible && party.Selected >= 0);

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
            if (frame != null && frame.Showing || SimScreenOpen) return GameFrame.FromGui(p);
            var v = ViewRect();
            var vp = GameFrame.Viewport;
            return new Vector2Int(vp.x + Mathf.FloorToInt((p.x - v.x) / v.width * vp.width), vp.y + Mathf.FloorToInt((p.y - v.y) / v.height * vp.height));
        }

        /// <summary>
        /// Whether the pointer at <paramref name="p"/> asks for the menu: the layout's controls have a menu row, the
        /// frame shows, and the pointer is at or above that row within the screen's width, but inside the window (in
        /// the original the mouse stops at row 0; here the black bar above the screen counts too, the space outside
        /// the window does not).
        /// </summary>
        public bool WantsMenu(Vector2 p)
        {
            var c = Controls;
            if (c == null || c.MenuEdgeRow < 0 || frame == null || !frame.Showing || p.y < 0) return false;
            var s = GameFrame.FromGui(p);
            return s.y <= c.MenuEdgeRow && s.x >= 0 && s.x < GameFrame.Width;
        }

        void Log(string text)
        {
            if (screenLog == null) screenLog = GetComponent<OnScreenLog>();
            if (screenLog != null) screenLog.Add(text);
        }

        // ---- input ----

        /// <summary>What a left click at <paramref name="p"/> does without the simulation (also used to drive it from code).
        /// Returns what happened. With the simulation the game takes the clicks (SimulationPointer).</summary>
        public string Press(Vector2 p)
        {
            if (loader.Host != null) return "the game takes the clicks";
            if (menuOpen) return "menu open";
            var c = Controls;
            if (c != null) return PressOn(c, p);
            if (MenuRect().Contains(p)) { OpenMenu(); return "menu"; }
            if (Busy) return "busy";
            int slot = PortraitAt(p);
            if (slot >= 0) { party.OpenSheet(slot); return $"sheet {slot}"; }
            if (PadAt(p) == Zone.None && HandAt(p))
                return loader.HandClick(RayAt(p)) ? "hand: done" : "hand: nothing";
            var z = PadAt(p);
            if (z == Zone.None) z = ZoneAt(p);
            if (z == Zone.None) return "nothing";
            if (stepMovement && IsContinuous(z)) { StartStep(z); return "step " + z; }
            // OBSERVED in the original: the middle of the view shows the pointer and a click there neither moves
            // nor uses anything (items and switches are clicked with the hand cursor; E still uses).
            if (z == Zone.Use) return "middle: nothing";
            held = z;
            return z.ToString();
        }

        /// <summary>
        /// A click with the layout's controls: the first click area under the point decides. In the 3D view the hand
        /// target goes first (as items and wall objects do in the original), then the view's zones.
        /// </summary>
        string PressOn(PlayScreenControls c, Vector2 p)
        {
            // without the frame the engine's menu button stands in for the top row
            if ((frame == null || !frame.Showing) && MenuRect().Contains(p)) { OpenMenu(); return "menu"; }
            if (Busy) return "busy";
            var s = ScreenPoint(p);
            var area = c.AreaAt(s.x, s.y);
            switch (area.Action)
            {
                case ScreenAction.View:
                    if (HandAt(p)) return loader.HandClick(RayAt(p)) ? "hand: done" : "hand: nothing";
                    return Hold(c.ViewZones, s, true);
                case ScreenAction.MovePanel:
                    return Hold(c.PanelZones, s, false);
                case ScreenAction.Portrait:
                    if (party == null || party.Save == null || area.Member < 0 || area.Member >= party.Save.Party.Length || party.Save.Party[area.Member].IsEmpty)
                        return "portrait: empty";
                    party.OpenSheet(area.Member);
                    return $"sheet {area.Member}";
                case ScreenAction.StepToggle:
                    return ToggleStepMode();
                case ScreenAction.Hand:
                case ScreenAction.Caster:
                case ScreenAction.SpellBar:
                    string what = area.Action == ScreenAction.Hand ? $"hand {area.Index} of member {area.Member}"
                                : area.Action == ScreenAction.Caster ? $"spell panel of member {area.Member}" : $"spell bar {area.Index}";
                    Log($"{what}: not built yet");
                    return $"{what}: not built yet";
                default:
                    return "nothing";
            }
        }

        /// <summary>Starts moving by the zone of <paramref name="zones"/> under <paramref name="s"/> (a step in step mode).</summary>
        string Hold(MoveZone[] zones, Vector2Int s, bool view)
        {
            int i = PlayScreenControls.ZoneAt(zones, s.x, s.y);
            if (i < 0) return view ? "view: nothing" : "panel: nothing";
            var z = ToZone(zones[i].Move);
            if (stepMovement) { StartStep(z); return "step " + z; }
            held = z;
            heldZones = zones;
            heldViewZone = view ? i : -1;
            return z.ToString();
        }

        static Zone ToZone(Move m)
        {
            switch (m)
            {
                case Move.Forward: return Zone.Forward;
                case Move.Back: return Zone.Back;
                case Move.TurnLeft: return Zone.TurnLeft;
                case Move.TurnRight: return Zone.TurnRight;
                case Move.StrafeLeft: return Zone.StrafeLeft;
                case Move.StrafeRight: return Zone.StrafeRight;
                case Move.ForwardTurnLeft: return Zone.ForwardTurnLeft;
                case Move.ForwardTurnRight: return Zone.ForwardTurnRight;
                default: return Zone.None;
            }
        }

        /// <summary>
        /// The compass click (revenloft-re interact_toggle_step_mode): step mode on or off. Switching it on snaps the
        /// facing to 0, 90, 180 or 270 of the game's angle and puts the party on its cell's centre. The original also
        /// snaps the monsters to the grid; the engine's monsters don't move yet.
        /// </summary>
        public string ToggleStepMode()
        {
            stepMovement = !stepMovement;
            stepping = false;
            held = Zone.None;
            heldViewZone = -1;
            var player = loader.Player;
            if (stepMovement && player != null)
            {
                bool clockwise = loader.Profile.AnglesClockwise;
                var t = player.transform;
                int angle = Facing.SnapToQuarter(Facing.FromYaw(t.eulerAngles.y, clockwise));
                var cell = loader.WorldToCell(t.position);
                var centre = new Vector3((cell.x + 0.5f) * loader.CellSize, t.position.y, (cell.y + 0.5f) * loader.CellSize);
                player.Teleport(centre, Facing.ToYaw(angle, clockwise));
            }
            string text = stepMovement ? "Stepping Mode On" : "Stepping Mode Off";
            Log(text);
            return text;
        }

        public void Release()
        {
            held = Zone.None;
            heldViewZone = -1;
        }

        void Update()
        {
            var player = loader.Player;
            if (player == null) return;
            player.TurnSpeed = turnSpeed;
            player.ExternalMoveScale = moveSpeed;
            var kb = SimulationKeys.TextEntry ? null : SystemKeys.EngineKeyboard;   // text entry: M, Esc and Alt are the game's text
            if (kb != null && kb.mKey.wasPressedThisFrame) mouseLook = !mouseLook;   // this game only; settings.json stays
            if (kb != null && kb.escapeKey.wasPressedThisFrame && menuOpen) CloseMenu();

            var mouse = Mouse.current;
            bool clicked = mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame);
            // The menu, the sheet (M, P), the game's inventory (S) and the view from above (Tab) have the mouse.
            bool captured = loader.Host != null && loader.Host.Captured;   // the game's captured mouse locks the pointer as mouse look does
            bool clickReaches = pointer.Update((mouseLook || captured) && mouse != null, Busy || !player.InputEnabled || SimScreenOpen,
                                               kb != null && kb.leftAltKey.isPressed, kb != null && kb.escapeKey.wasPressedThisFrame, clicked);
            player.MouseLook = mouseLook;
            player.PointerLocked = pointer.Locked;
            player.MouseTurns = !stepMovement;
            player.LookSensitivity = lookSensitivity;
            if (mouse == null)
            {
                Release();
                // The mouse went away (unplugged) with a press held: the game gets the buttons let go at the pointer's last
                // point, so the party stops walking and a page waiting for the release goes on.
                if (loader.Host != null)
                {
                    simPressHeld = false;
                    simViewZone = -1;
                    simTarget = 0;
                    loader.Host.Buttons = 0;
                    loader.Host.Taps = 0;
                    loader.Host.Repressed = 0;
                }
                return;
            }
            // the locked pointer stands for the centre of the 3D view
            Vector2 p = pointer.Locked ? ViewRect().center : mouse.position.ReadValue();
            if (!pointer.Locked) p.y = Screen.height - p.y;   // to GUI coordinates
            if (loader.Host != null) { SimulationPointer(loader.Host, player, mouse, p, clickReaches); return; }
            // The original's right click in the view selects the next hand (revenloft-re interact.c interact_click); the
            // hands aren't built yet, so a right click does nothing, with the free pointer and in mouse look alike.
            // Later, when the simulation takes clicks in the original's pixels: a point of the 3D view at screen row y
            // is the original's row y + the picture's shift (Simulation.ViewShift, LevelLoader.ShiftPicture).
            // the layout's menu row: reaching it opens the menu, once until the pointer leaves it
            bool atEdge = !pointer.Locked && WantsMenu(p);
            if (atEdge && !atMenuEdge && !Busy && !stepping) OpenMenu();
            atMenuEdge = atEdge;
            if (stepping) { AdvanceStep(); return; }
            if (mouse.leftButton.wasPressedThisFrame && clickReaches) Press(p);
            if (!mouse.leftButton.isPressed) Release();
            else if (held != Zone.None && Controls != null)
            {
                // follow the pointer within the same table (view or movement panel) while the button is held
                var s = ScreenPoint(p);
                int i = PlayScreenControls.ZoneAt(heldZones, s.x, s.y);   // -1 for a null table
                if (i >= 0)
                {
                    held = ToZone(heldZones[i].Move);
                    if (heldViewZone >= 0) heldViewZone = i;
                }
            }
            else if (held != Zone.None)
            {
                // follow the cursor between the continuous zones while the button is held
                var z = PadAt(p);
                if (z == Zone.None) z = ZoneAt(p);
                if (IsContinuous(z)) held = z;
            }
            Drive(held);
        }

        // ---- with the simulation ----

        bool simPressHeld;   // a press that reached the game is held
        int simViewZone = -1;   // the view zone under a held press, for the cursor
        int simTarget;          // what the pointer is over in the view (WorldClicks.PointerTarget), for the cursor

        /// <summary>
        /// With the simulation: the pointer goes to the game in the play screen's pixels (320 x 400, held at its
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
            if (host.State != null) player.MouseTurns = !host.State.StepMovement;
            held = Zone.None;
            bool pressed = mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame;
            bool own = SimScreenOpen;
            // outside the window (the locked pointer stands at the view's centre) no press starts and the game keeps its place
            bool outside = p.x < 0 || p.y < 0 || p.x > Screen.width || p.y > Screen.height;
            host.Taps = 0;
            host.Repressed = 0;
            if (pressed && !outside) simPressHeld = clickReaches && !Busy;   // outside a press neither starts nor ends one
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
            // A game without its inventory screen yet (M): a left click on a portrait opens the engine's sheet instead of reaching the game.
            if (((buttons | taps) & 1) != 0 && mouse.leftButton.wasPressedThisFrame && area.Action == ScreenAction.Portrait && party != null && party.OpenOnState(area.Member))
            {
                simPressHeld = false;
                buttons = taps = repressed = 0;
            }
            // The game asked for the engine's menu (the menu entry "options" of a game without its own yet, P).
            if (host.State != null && host.State.EngineMenuRequests != engineMenuRequests)
            {
                engineMenuRequests = host.State.EngineMenuRequests;
                if (engineMenuRequests != 0) OpenMenu();
            }
            // A game without its own options or its own menu: a left click on their areas opens the engine's.
            if (((buttons | taps) & 1) != 0 && mouse.leftButton.wasPressedThisFrame && (area.Action is ScreenAction.Menu or ScreenAction.Load || area.Action == ScreenAction.Options && host.State?.OwnOptions == null)
                && host.State != null && PartyPanel.PlayScreenUp(host.State))
            {
                OpenMenu();
                if (area.Action == ScreenAction.Load) ListSaves();
                simPressHeld = false;
                buttons = taps = repressed = 0;
            }
            host.Pointer = s;
            host.Buttons = buttons;
            host.Taps = taps;
            host.Repressed = repressed;
            int sightKind = 0, sightIndex = -1;
            if (inView) sightIndex = loader.SightAt(RayAt(p), out sightKind);
            if (pressed && (buttons | taps) != 0 && inView)
            {
                host.SightKind = sightKind;
                host.SightIndex = sightIndex;
            }
            simTarget = host.State != null && !own ? WorldClicks.PointerTarget(host.State, sightKind, sightIndex) : 0;
            simViewZone = buttons != 0 && inView ? PlayScreenControls.ZoneAt(c.ViewZones, s.x, s.y) : -1;
        }

        /// <summary>The button went down and up again within this frame (Input System: the state at the frame's end is up).</summary>
        static bool Tapped(UnityEngine.InputSystem.Controls.ButtonControl b) => b.wasPressedThisFrame && !b.isPressed;

        /// <summary>The button was let go and pressed again within this frame (held at its end, released within it).</summary>
        static bool Repressed(UnityEngine.InputSystem.Controls.ButtonControl b) => b.wasReleasedThisFrame && b.isPressed;

        // ---- step mode (option, off by default) ----

        bool stepping;
        Vector3 stepTarget;
        float stepYaw, stepTime, stepStartYaw;
        Vector3 stepStart;

        void StartStep(Zone z)
        {
            var t = loader.Player.transform;
            float yaw = Mathf.Round(t.eulerAngles.y / 90f) * 90f;
            stepStart = t.position;
            stepStartYaw = t.eulerAngles.y;
            stepYaw = yaw;
            var cell = loader.WorldToCell(t.position);
            var centre = new Vector3((cell.x + 0.5f) * loader.CellSize, t.position.y, (cell.y + 0.5f) * loader.CellSize);
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward, right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
            switch (z)
            {
                case Zone.Forward:
                case Zone.ForwardTurnLeft:   // step mode: forward only
                case Zone.ForwardTurnRight: stepTarget = centre + fwd * loader.CellSize; break;
                case Zone.Back: stepTarget = centre - fwd * loader.CellSize; break;
                case Zone.StrafeLeft: stepTarget = centre - right * loader.CellSize; break;
                case Zone.StrafeRight: stepTarget = centre + right * loader.CellSize; break;
                case Zone.TurnLeft: stepTarget = t.position; stepYaw = yaw - 90f; break;
                case Zone.TurnRight: stepTarget = t.position; stepYaw = yaw + 90f; break;
                case Zone.TurnAroundLeft: stepTarget = t.position; stepYaw = yaw - 180f; break;
                case Zone.TurnAroundRight: stepTarget = t.position; stepYaw = yaw + 180f; break;
            }
            stepTime = 0;
            stepping = true;
        }

        void AdvanceStep()
        {
            var player = loader.Player;
            stepTime += Time.deltaTime / stepSeconds;
            float k = Mathf.Clamp01(stepTime);
            float yaw = Mathf.LerpAngle(stepStartYaw, stepYaw, k);
            player.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var want = Vector3.Lerp(stepStart, stepTarget, k) - player.transform.position;
            want.y = 0;
            if (want.sqrMagnitude > 1e-8f) player.Move(want);   // with collision: a wall ends the step early
            if (k >= 1f) stepping = false;
        }

        static bool IsContinuous(Zone z) => z == Zone.Forward || z == Zone.Back || z == Zone.TurnLeft || z == Zone.TurnRight ||
                                            z == Zone.StrafeLeft || z == Zone.StrafeRight ||
                                            z == Zone.TurnAroundLeft || z == Zone.TurnAroundRight ||
                                            z == Zone.ForwardTurnLeft || z == Zone.ForwardTurnRight;

        /// <summary>Feeds one frame of movement for zone <paramref name="z"/> to the player.</summary>
        public void Drive(Zone z)
        {
            var player = loader.Player;
            if (player == null || Busy) return;
            switch (z)
            {
                case Zone.Forward: player.ExternalMove = new Vector2(0, 1); break;
                case Zone.Back: player.ExternalMove = new Vector2(0, -1); break;
                case Zone.StrafeLeft: player.ExternalMove = new Vector2(-1, 0); break;
                case Zone.StrafeRight: player.ExternalMove = new Vector2(1, 0); break;
                case Zone.TurnLeft: player.ExternalTurn = -1; break;
                case Zone.TurnRight: player.ExternalTurn = 1; break;
                // S's top view corners: forward and turning at once (revenloft-re axis 4)
                case Zone.ForwardTurnLeft: player.ExternalMove = new Vector2(0, 1); player.ExternalTurn = -1; break;
                case Zone.ForwardTurnRight: player.ExternalMove = new Vector2(0, 1); player.ExternalTurn = 1; break;
                // OBSERVED in the original: holding a turn-around zone turns continuously (N to W in about 1.3 s)
                case Zone.TurnAroundLeft: player.TurnBy(-turnAroundSpeed * Time.deltaTime); break;
                case Zone.TurnAroundRight: player.TurnBy(turnAroundSpeed * Time.deltaTime); break;
            }
        }

        // ---- menu ----

        public void OpenMenu()
        {
            menuOpen = true;
            menuMessage = null;
            saves = null;
            held = Zone.None;
            if (loader.Player != null) loader.Player.MenuOpen = true;
        }

        void ListSaves()
        {
            saves = party != null ? party.ListSaves() : new List<string>();
            menuMessage = null;
        }

        public void CloseMenu()
        {
            menuOpen = false;
            saves = null;
            if (loader.Player != null) loader.Player.MenuOpen = false;
        }

        /// <summary>
        /// Loads the save at <paramref name="path"/> (the engine's menu): the party, then its level, position
        /// and facing; a game on the simulation starts anew from it, so nothing of the running game is left. A game
        /// with load screens of its own (Simulation.SaveScreens) has no way here.
        /// </summary>
        public bool LoadSave(string path)
        {
            if (loader.Host != null) return LoadOnSimulation(path);
            if (party == null || !party.Load(path)) { menuMessage = $"could not load: {party?.LoadError}"; return false; }
            var s = party.Save;
            bool ok = loader.LoadLevelAt(s.Level, new Vector2((float)s.X, (float)s.Y), loader.SaveAngleToYaw(s.Angle));
            menuMessage = ok ? $"loaded '{s.Title}'" : $"loaded the party, but level {s.Level} failed";
            Debug.Log($"[MENU] {menuMessage} from {Path.GetFileName(Path.GetDirectoryName(path))}");
            if (ok) CloseMenu();
            return ok;
        }

        bool LoadOnSimulation(string path)
        {
            SaveGame save;
            try { save = SaveGame.Open(path, loader.Profile.Saves); }
            catch (Exception ex)
            {
                menuMessage = $"could not load: {ex.GetType().Name}: {ex.Message}";
                return false;
            }
            if (!loader.StartSimulation(save, true)) { menuMessage = "could not load; see the console"; return false; }   // the running game stays
            if (party != null) party.Load(path, save);
            Debug.Log($"[MENU] loaded '{save.Title}' from {Path.GetFileName(Path.GetDirectoryName(path))}");
            CloseMenu();
            return true;
        }

        // ---- drawing ----

        void OnGUI()
        {
            GUI.depth = -100;   // over everything
            if ((frame == null || !frame.Showing) && loader.Host == null)   // with the simulation the game's strip is the menu
                if (GUI.Button(MenuRect(), "Menu") && !menuOpen) OpenMenu();
            if (menuOpen) DrawMenu();
            if (showZoneOutlines && !Busy) DrawZones();
            DrawCursor();
        }

        void DrawMenu()
        {
            float w = Mathf.Min(360, Screen.width - 20), h = Mathf.Min(saves != null ? 120 + saves.Count * 30 : 230, Screen.height - 20);
            var r = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            GUI.Box(r, "Menu");
            float y = r.y + 28, bx = r.x + 20, bw = w - 40;
            if (saves == null)
            {
                if (loader.Host?.State?.SaveScreen == null)     // else the game's own menu loads and saves
                {
                    if (GUI.Button(new Rect(bx, y, bw, 26), "Load")) ListSaves();
                    y += 32;
                    if (GUI.Button(new Rect(bx, y, bw, 26), "Save")) menuMessage = "Save: not built yet";
                    y += 32;
                }
                if (GUI.Button(new Rect(bx, y, bw, 26), "Options")) menuMessage = "Options: not built yet (the settings are on the LevelWalk object)";
                y += 32;
                if (GUI.Button(new Rect(bx, y, bw, 26), "Quit")) DreamForge.Launcher.GameStart.Leave(0);
                y += 32;
            }
            else
            {
                if (saves.Count == 0) { GUI.Label(new Rect(bx, y, bw, 26), "no saves found"); y += 30; }
                foreach (var path in saves)
                {
                    string label = $"{Path.GetFileName(Path.GetDirectoryName(path))}: {PartyPanel.SaveTitle(path) ?? "?"}";
                    if (GUI.Button(new Rect(bx, y, bw, 26), label)) LoadSave(path);
                    y += 30;
                }
                if (GUI.Button(new Rect(bx, y, bw, 26), "Back")) saves = null;
                y += 32;
            }
            if (menuMessage != null) GUI.Label(new Rect(bx, y, bw, 40), menuMessage);
            if (GUI.Button(new Rect(r.xMax - 30, r.y + 2, 26, 20), "X")) CloseMenu();
        }

        void DrawZones()
        {
            var v = ViewRect();
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, 0.35f);
            var c = Controls;
            if (c != null)
            {
                // the layout's zones, as outlines (only on the frame: their pixels are screen pixels)
                if (frame != null && frame.Showing)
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
                return;
            }
            foreach (float fx in new[] { leftColumnEnd, rightColumnStart })
                GUI.DrawTexture(new Rect(v.x + fx * v.width, v.y, 1, v.height), Texture2D.whiteTexture);
            foreach (float fy in new[] { topRowEnd, bottomRowStart })
                GUI.DrawTexture(new Rect(v.x, v.y + fy * v.height, v.width, 1), Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>The cursor picture for the zone under the mouse (the pointer elsewhere).</summary>
        public int CursorFor(Vector2 p)
        {
            if (Busy) return PointerCursor;
            // revenloft-re cursor_show: something to use or talk to shows shape 1, a hostile figure shape 2, a held item
            // the pointer with the item over it (DrawCursor), a held view zone its arrow, else the pointer; a floor item in
            // reach shows the use cursor, also with an item held (M)
            if (loader.Host != null)
                return simTarget == 3 ? Controls?.UseCursor ?? PointerCursor : simTarget == 2 ? 1 : simTarget == 1 ? 2 : HeldPicture >= 0 || simViewZone < 0 ? PointerCursor : 3 + simViewZone;
            var c = Controls;
            if (c != null)
            {
                // revenloft-re cursor_show: a held view zone i shows 3 + i (the movement panel keeps the pointer);
                // something in the view to use or talk to shows the use cursor
                if (held != Zone.None) return heldViewZone >= 0 ? 3 + heldViewZone : PointerCursor;
                return HandAt(p) ? c.UseCursor : PointerCursor;
            }
            if (MenuRect().Contains(p) || PortraitAt(p) >= 0) return HandCursor;
            // OBSERVED in the original: over the view the cursor stays the pointer until the button is held;
            // then it shows the arrow of the zone being driven.
            if (held == Zone.None) return PadAt(p) == Zone.None && HandAt(p) ? HandCursor : PointerCursor;
            switch (held)
            {
                case Zone.TurnLeft: return 3;
                case Zone.Forward: return 4;
                case Zone.TurnRight: return 5;
                case Zone.TurnAroundLeft: return 6;
                case Zone.TurnAroundRight: return 7;
                case Zone.StrafeLeft: return 8;
                case Zone.Back: return 9;
                case Zone.StrafeRight: return 10;
                default: return PointerCursor;
            }
        }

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
                int c = ours ? CursorFor(centre) : PointerCursor;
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
            int k = CursorFor(p);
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
        int HeldPicture => loader.Host?.State != null && !menuOpen ? loader.Host.State.CursorSprite : -1;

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
            GUI.DrawTexture(new Rect(p.x, p.y, size.x * s.width / GameFrame.Width, size.y * s.height / GameFrame.Height), t);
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
                    var t = loader.HdArt?.Texture("RES1", entry, 0, sheet.Count);
                    if (t == null)
                    {
                        byte[] rgba = sheet.ToRgba(0, ScreenPalettes.Brightened(itemColors.Get(Mathf.Max(0, set)), intensity)), flipped = new byte[rgba.Length];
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
            GUI.DrawTexture(new Rect(at.x, at.y, w, h), t);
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
                if (t != null && t.name.EndsWith("(held item)")) Destroy(t);
            itemPictures.Clear();
        }
    }
}
