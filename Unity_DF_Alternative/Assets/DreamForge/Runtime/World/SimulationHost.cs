// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
// DreamForge.Simulation has its own Keyboard and Mouse (the original's input); here they are the Input System's.
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Mouse = UnityEngine.InputSystem.Mouse;

namespace DreamForge.World
{
    /// <summary>
    /// Pumps a game whose world runs on the simulation (docs/architecture.md, "Control flow"; GameProfile.World): every
    /// Unity frame the ticks that have passed (1193182 / 65536 a second) and the raw input (SimulationInput) go to the
    /// game's main loop through the SequenceRunner; then the presentation takes what the state shows. A new scene
    /// (SceneFrame.Version) moves the camera and the door leaves; a new level, wall or figure version rebuilds that part
    /// from the state. Events go to the on-screen log; a click on a portrait opens the character sheet. While the menu,
    /// the character sheet or the view from above is open nothing is pumped, so the clock stands as in the original's menu.
    /// The presentation never writes the state.
    /// </summary>
    [DefaultExecutionOrder(-40)]   // after MouseControls (-50) has set the pointer; before LevelLoader's LateUpdate
    [RequireComponent(typeof(LevelLoader))]
    public sealed class SimulationHost : MonoBehaviour
    {
        const double TicksPerSecond = 1193182.0 / 65536;
        /// <summary>The most ticks one Unity frame passes on, after a long pause (editor halted, window in the background).</summary>
        [NotOriginal(NotOriginalKind.Addition, "the original's clock runs on through such pauses")]
        const int MaxTicksPerFrame = 18;

        LevelLoader loader;
        OnScreenLog screenLog;
        GameState g;
        SequenceRunner runner;
        SimulationInput input;
        double tickRest;
        bool pumping;
        int sceneVersion = -1, wallsVersion, figuresVersion, shownLevel = -1;
        uint shownMessage;
        bool useRequested;
        readonly List<int> drops = new List<int>();

        /// <summary>The state the presentation shows (read only).</summary>
        public GameState State => g;
        /// <summary>The game has captured the mouse (Space): its motion walks and turns the party, so the pointer is locked and hidden (MouseControls).</summary>
        public bool Captured => g != null && g.Input.PointerMode == 0;
        /// <summary>The play screen point and buttons the pointer gives this frame (set by MouseControls).</summary>
        public Vector2Int Pointer { get; set; }
        public int Buttons { get; set; }
        /// <summary>Unity's floor item under a click in the view this frame, -1 for none (set by MouseControls).</summary>
        public int FloorItemHit { get; set; } = -1;

        void Awake()
        {
            loader = GetComponent<LevelLoader>();
            screenLog = GetComponent<OnScreenLog>();
        }

        /// <summary>
        /// Starts the game anew: the state from the game's files, then <paramref name="save"/> or, for a developer's start
        /// (<paramref name="level"/> 0 or more), the party in that level's cell <paramref name="cell"/>. False when the files
        /// can't be read (the old state stays).
        /// </summary>
        public bool Begin(GameProfile profile, LevelsFile levels, Func<string, byte[]> read, SaveGame save, int level, Vector2Int cell)
        {
            GameState next;
            try
            {
                next = GameWorld.Create(profile, levels, read);
                next.Screens = new LoggedScreens(this);
                GameWorld.Start(next, save, level, cell.x, cell.y);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SIM] the game could not start: {ex.GetType().Name}: {ex.Message}");
                return false;
            }
            g = next;
            runner = new SequenceRunner(profile.World.Loop(g), g);
            input = new SimulationInput();
            sceneVersion = -1;
            shownLevel = -1;
            tickRest = 0;
            runner.Advance(0, Array.Empty<InputEvent>());   // to the first frame
            Present();
            Debug.Log($"[SIM] started: level {g.Level} at ({g.PartyX / 65536.0:0.###}, {g.PartyY / 65536.0:0.###}), facing {g.Facing}, raw tick {g.Clock.Ticks}");
            return true;
        }

        /// <summary>The engine's use key (E), sent with the next frame's input.</summary>
        public void Use() => useRequested = true;

        /// <summary>The engine's drop key (G) on item <paramref name="index"/> of the shared inventory, sent with the next frame's input.</summary>
        public void Drop(int index) => drops.Add(index);

        void Update()
        {
            var player = loader.Player;
            if (runner == null || player == null) return;
            bool on = player.InputEnabled;
            if (on != pumping)
            {
                // the clock stands while nothing is pumped: the raw tick counter before and after (the first cut's check)
                Debug.Log($"[SIM] {(on ? "runs" : "stops")} at raw tick {g.Clock.Ticks}");
                pumping = on;
                tickRest = 0;
                if (on) input.Swallow(Keyboard.current);   // a key that closed the menu or the sheet stays with them
            }
            if (!on) { useRequested = false; drops.Clear(); return; }
            tickRest += Time.unscaledDeltaTime * TicksPerSecond;
            int ticks = (int)tickRest;
            tickRest -= ticks;
            if (ticks > MaxTicksPerFrame) ticks = MaxTicksPerFrame;
            bool clockwise = loader.Profile.AnglesClockwise;
            var captured = Captured && Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;
            float lookTurn = Captured ? 0 : player.TakeLookTurn();   // the captured motion turns the party already; mouse look would turn it twice
            var events = input.Collect(Keyboard.current, Pointer, Buttons, FloorItemHit, captured, lookTurn, clockwise, useRequested, drops);
            useRequested = false;
            FloorItemHit = -1;
            var r = runner.Advance(ticks, events);
            if (r.Kind == RequestKind.Done)
            {
                Debug.Log("[SIM] the game's main loop ended");
                runner = null;
            }
            Present();
        }

        /// <summary>Takes over what the state shows: level, walls, figures, doors and camera, then the events and the message.</summary>
        void Present()
        {
            var s = g.Scene;
            if (s.Version != sceneVersion && g.Levels.TryGetValue(s.Level, out var here))
            {
                if (s.Level != shownLevel)
                {
                    loader.ShowSimulationLevel(here, s.PaletteSet);
                    shownLevel = s.Level;
                    wallsVersion = s.WallsVersion;
                    figuresVersion = s.FiguresVersion;
                }
                if (s.WallsVersion != wallsVersion) { loader.RebuildWalls(); wallsVersion = s.WallsVersion; }
                if (s.FiguresVersion != figuresVersion) { loader.RebuildSprites(); figuresVersion = s.FiguresVersion; }
                sceneVersion = s.Version;
            }
            if (shownLevel >= 0)
                loader.PlaceParty(s.PartyX, s.PartyY, SimulationKeys.CameraYaw(g.Facing, g.Input.TurnHundredths, loader.Profile.AnglesClockwise));
            while (g.Events.TryTake(out var e)) Take(e);
            if (g.MessageExpires != shownMessage && g.MessageExpires > g.Clock.Ticks && g.MessageText.Length > 0)
            {
                shownMessage = g.MessageExpires;
                Log(g.MessageText);
            }
        }

        void Take(GameEvent e)
        {
            switch (e.Kind)
            {
                case GameEventKind.Click:
                    Click(e.Value);
                    break;
                case GameEventKind.OpenMenu:
                    GetComponent<MouseControls>()?.OpenMenu();
                    break;
                case GameEventKind.ItemTaken:
                    Log($"picked up the {ItemName(e.Value)} (item {e.Value})");
                    break;
                case GameEventKind.ItemDropped:
                    Log($"dropped the {ItemName(e.Value)} (item {e.Value})");
                    break;
                case GameEventKind.Sound:
                    Log($"sound {e.Value} at volume {e.Member}");
                    break;
                default:
                    Log($"{e.Kind} {e.Value}{(e.Member >= 0 ? $" (member {e.Member})" : "")}");
                    break;
            }
        }

        /// <summary>Click case <paramref name="i"/> (1 to 18, StrahdControls' areas): a portrait opens the sheet; the rest is not built yet.</summary>
        void Click(int i)
        {
            var areas = g.Controls?.Areas;
            if (areas == null || i < 0 || i >= areas.Length) return;
            var a = areas[i];
            if (a.Action == ScreenAction.Portrait)
            {
                var party = GetComponent<PartyPanel>();
                if (party != null && !party.OpenSheet(a.Member)) Log($"portrait {a.Member}: empty");
                return;
            }
            Log(a.Action == ScreenAction.Hand ? $"hand {a.Index} of member {a.Member}: not built yet"
              : a.Action == ScreenAction.Caster ? $"spell panel of member {a.Member}: not built yet" : $"spell bar {a.Index}: not built yet");
        }

        string ItemName(int type) => loader.ItemTypes != null ? loader.ItemTypes.Name(type).ToLowerInvariant() : $"item {type}";

        void Log(string text)
        {
            Debug.Log("[SIM] " + text);
            if (screenLog == null) screenLog = GetComponent<OnScreenLog>();
            screenLog?.Add(text);
        }

        /// <summary>
        /// The screens the rules show, until the screen ports come: each goes to the log and returns at once (a picture on
        /// the wall names its number, as the walker did).
        /// </summary>
        sealed class LoggedScreens : IScreenFlows
        {
            readonly SimulationHost host;
            public LoggedScreens(SimulationHost host) { this.host = host; }
            public IEnumerable<Request> MemberSays(int member, string text) { host.Log($"member {member}: {text}"); yield break; }
            public IEnumerable<Request> TextPage(string text) { host.Log(text); yield break; }
            public IEnumerable<Request> ShowPicture(int picture) { host.Log($"picture {picture} (not shown yet)"); yield break; }
            public IEnumerable<Request> Panel(string text) { host.Log(text); yield break; }
            public void Message(string text, int ticks) => host.Log(text);
        }
    }
}
