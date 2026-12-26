// SPDX-License-Identifier: GPL-3.0-only
// The presentation's input to the simulation that needs no Unity (Runtime/World/SimulationKeys.cs): the key table with
// the original's scan codes (revenloft-re src/engine/input/keystate_data.c, src/app/code2/main.c), the point a key's click on a portrait goes to, mouse look's turn in hundredths of a degree and the camera's yaw
// while the rules haven't taken the turn yet.
using System.Linq;
using DreamForge.Games;
using DreamForge.Settings;
using DreamForge.Simulation;
using DreamForge.World;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class SimulationKeysTests
    {
        static (string Key, int Scan)[] Table => SimulationKeys.Table(new KeyBindings());
        static int Scan(string key) => Table.Single(e => e.Key == key).Scan;

        /// <summary>The keys and codes as they were before the player could change them; the engine's own keys never go in.</summary>
        [Test]
        public void TheDefaultsAreTheOldKeys()
        {
            var old = new (string, int)[]
            {
                ("UpArrow", 0x48), ("DownArrow", 0x50), ("LeftArrow", 0x4B), ("RightArrow", 0x4D),
                ("Numpad7", 0x47), ("Numpad8", 0x48), ("Numpad9", 0x49), ("Numpad4", 0x4B), ("Numpad5", 0x4C), ("Numpad6", 0x4D),
                ("Numpad1", 0x4F), ("Numpad2", 0x50), ("Numpad3", 0x51),
                ("T", 0x14), ("R", 0x13), ("Escape", 0x01), ("Space", 0x39), ("LeftShift", 0x2A), ("RightShift", 0x36),
                ("W", 0x48), ("S", 0x50), ("A", 0x4B), ("D", 0x4D), ("B", 0x19), ("Q", 0x1F), ("Delete", 0x20),
                ("F1", 0x3B), ("F2", 0x3C), ("F3", 0x3D), ("F4", 0x3E), ("NumpadPlus", 0x4E), ("NumpadMinus", 0x4A),
            };
            Assert.That(Table.Where(e => e.Key != null), Is.EquivalentTo(old));
            var k = new KeyBindings();
            string Engine(params GameKey[] of) => string.Join(" ", of.Select(what => $"{k.Key(what)}{KeyBindings.Scan(what)}"));
            Assert.That(Engine(GameKey.MouseLook, GameKey.NextHand, GameKey.Inventory, GameKey.Inventory1, GameKey.Inventory2, GameKey.Inventory3, GameKey.Inventory4, GameKey.Frame, GameKey.PartyStrip, GameKey.OriginalMode),
                        Is.EqualTo("M0 X0 C0 Digit10 Digit20 Digit30 Digit40 H0 P0 O0"));
        }

        /// <summary>A key changed goes in as the code of its action, and every code keeps its place, so a key held meanwhile goes up.</summary>
        [Test]
        public void AChangedKeyGoesInAsItsAction()
        {
            var k = new KeyBindings();
            k.Set(GameKey.Pause, 0, "T");
            k.Set(GameKey.TurnLeft, 0, "Comma");
            var table = SimulationKeys.Table(k);
            int Of(string key) => table.Single(e => e.Key == key).Scan;
            Assert.That((Of("T"), Of("B"), Of("Comma")), Is.EqualTo((0x19, 0x14, 0x47)));
            Assert.That(table.Select(e => e.Scan), Is.EqualTo(Table.Select(e => e.Scan)));
        }

        /// <summary>Delete goes in as the original's D, whose code the inventory screen takes as its drop key (S).</summary>
        [Test]
        public void DeleteIsTheInventorysDropKey() =>
            Assert.That(DreamForge.Simulation.Keyboard.CodeTable[Scan("Delete")], Is.EqualTo(StrahdInventoryLayout.Layout.DropKey));

        /// <summary>
        /// A key's click on member k's portrait (C, 1 to 4) reaches the game's click case for that member's portrait,
        /// the one that opens the inventory (WorldClicks: case 4k + 4, HandUse.ClickMember).
        /// </summary>
        [Test]
        public void PortraitPointIsThatMembersPortraitCase()
        {
            var controls = StrahdsPossession.Profile.Screen.Controls;
            for (int k = 0; k < 4; k++)
            {
                var (col, row) = SimulationKeys.PortraitPoint(controls, k);
                int i = WorldClicks.CaseAt(controls, row, col);
                Assert.That(controls.Areas[i].Action, Is.EqualTo(ScreenAction.Portrait), $"member {k}");
                Assert.That((i - 1) / 4, Is.EqualTo(k), $"member {k}");
                Assert.That((i - 1) % 4, Is.EqualTo(3), $"member {k}: the portrait's case");
            }
            Assert.That(SimulationKeys.PortraitPoint(null, 0), Is.EqualTo((-1, -1)));
        }

        /// <summary>Whole hundredths go out, the rest waits; turning to the right counts down where angles grow counterclockwise (S).</summary>
        [Test]
        public void LookTurnSendsWholeHundredths()
        {
            var t = new LookTurn();
            Assert.That(t.Add(0.004, clockwise: true), Is.Zero, "0.4 hundredths wait");
            Assert.That(t.Add(0.007, clockwise: true), Is.EqualTo(1), "1.1 hundredths: one goes out");
            Assert.That(t.Add(0.009, clockwise: true), Is.EqualTo(1), "0.1 kept + 0.9");
            var s = new LookTurn();
            Assert.That(s.Add(1.0, clockwise: false), Is.EqualTo(-100), "S: a degree to the right lowers the facing");
            Assert.That(s.Add(-0.255, clockwise: false), Is.EqualTo(25));
        }

        [TestCase(270, 0, false, 90f)]
        [TestCase(0, 150, false, 358.5f)]
        [TestCase(10, 50, true, 10.5f)]
        [TestCase(359, 250, true, 1.5f)]
        public void CameraYawAddsTheTurnNotYetTaken(int facing, int pending, bool clockwise, float yaw) =>
            Assert.That(SimulationKeys.CameraYaw(facing, pending, clockwise), Is.EqualTo(yaw).Within(1e-4));

        /// <summary>
        /// Text entry: a typed character goes in as the code of the original's key that gives it (capitals only, the
        /// punctuation of its keyboard); others are not sent.
        /// </summary>
        [TestCase('a', 'A')]
        [TestCase('Z', 'Z')]
        [TestCase('0', '0')]
        [TestCase('-', '-')]
        [TestCase('!', 0)]
        [TestCase('ä', 0x8e)]
        [TestCase('ß', 0xe1)]
        public void TypedCharactersGoInAsTheOriginalsCodes(char c, int code) => Assert.That(SimulationKeys.TypedCode(c), Is.EqualTo(code));

        /// <summary>Backspace, Enter and Esc go in as the codes of the original's keys 0x0e, 0x1c and 0x01, which the line editors end and edit with.</summary>
        [Test]
        public void TextKeysAreTheOriginalsEditingKeys()
        {
            int Code(string key) => SimulationKeys.TextKeys.Single(e => e.Key == key).Code;
            var table = DreamForge.Simulation.Keyboard.CodeTable;
            Assert.That((Code("Backspace"), Code("Enter"), Code("NumpadEnter"), Code("Escape"), Code("Tab")), Is.EqualTo((table[0x0e], table[0x1c], table[0x1c], table[0x01], table[0x0f])));
            Assert.That((Code("Backspace"), Code("Enter"), Code("Escape")), Is.EqualTo((TextEntry.Backspace, TextEntry.Enter, TextEntry.Escape)));
        }

        /// <summary>
        /// When text entry ends with Esc still held (the key that ended the note), Esc goes in neither down nor up until
        /// it is let go, and pressed again it is the game's Esc; characters still waiting are dropped.
        /// </summary>
        [Test]
        public void AKeyHeldWhenTextEntryEndsStaysOutUntilLetGo()
        {
            int esc = Scan("Escape");
            var scans = Table.Select(e => e.Scan).ToArray();
            var down = new System.Collections.Generic.HashSet<int>();
            var swallowed = new System.Collections.Generic.HashSet<int>();
            var typed = new System.Collections.Generic.Queue<int>(new[] { (int)'X' });
            var events = new System.Collections.Generic.List<InputEvent>();
            System.Collections.Generic.HashSet<int> Held(params int[] s) => new System.Collections.Generic.HashSet<int>(s);
            string Frame(System.Collections.Generic.HashSet<int> held)
            {
                events.Clear();
                SimulationFrameInput.Keys(events, scans, down, swallowed, held, Held());
                return string.Join(" ", events);
            }
            SimulationFrameInput.Swallow(swallowed, down, new[] { esc }, typed);
            Assert.That(typed, Is.Empty, "the characters still waiting are dropped");
            Assert.That(Frame(Held(esc)), Is.EqualTo(""), "held on: not sent");
            Assert.That(Frame(Held()), Is.EqualTo(""), "let go: no release either");
            Assert.That(Frame(Held(esc)), Is.EqualTo($"KeyDown({esc})"), "pressed again: the game's Esc");
        }

        /// <summary>
        /// Cmd+Q (macOS quits the app) never reaches the game as Q, the quick save: neither held nor tapped within the frame,
        /// nor when Cmd is let go before Q; let go and pressed again, Q is the game's. A key the game already holds (W,
        /// walking) stays held, without a release.
        /// </summary>
        [Test]
        public void AKeyPressedWithTheCommandKeyNeverReachesTheGame()
        {
            int q = Scan("Q"), w = Scan("W");
            var scans = Table.Select(e => e.Scan).ToArray();
            var down = new System.Collections.Generic.HashSet<int> { w };
            var swallowed = new System.Collections.Generic.HashSet<int>();
            var events = new System.Collections.Generic.List<InputEvent>();
            System.Collections.Generic.HashSet<int> Set(params int[] s) => new System.Collections.Generic.HashSet<int>(s);
            string Frame(bool command, System.Collections.Generic.HashSet<int> held, System.Collections.Generic.HashSet<int> tapped,
                         System.Collections.Generic.HashSet<int> repressed = null)
            {
                events.Clear();
                SimulationFrameInput.Keys(events, scans, down, swallowed, held, tapped, repressed ?? Set(), command);
                return string.Join(" ", events);
            }
            Assert.That(Frame(true, Set(w), Set(q), Set(w)), Is.EqualTo(""), "Cmd and Q within the frame: not sent; W pressed again stays held");
            Assert.That(Frame(true, Set(w, q), Set()), Is.EqualTo(""), "Cmd and Q held: not sent");
            Assert.That(Frame(false, Set(w, q), Set()), Is.EqualTo(""), "Cmd let go first, Q still held: still not sent");
            Assert.That(Frame(false, Set(w), Set()), Is.EqualTo(""), "Q let go: no release either");
            Assert.That(Frame(false, Set(w, q), Set()), Is.EqualTo($"KeyDown({q})"), "pressed again without Cmd: the game's quick save");
            Assert.That(down, Is.EquivalentTo(new[] { w, q }), "W stayed held throughout");
        }

        /// <summary>Typed keys go in one a frame, in the order typed, and wait while the game has a key left unread.</summary>
        [Test]
        public void TypedKeysGoInOneAFrameWhenTheLastIsRead()
        {
            var typed = new System.Collections.Generic.Queue<int>(new[] { 'N', 'O' }.Select(c => (int)c));
            var events = new System.Collections.Generic.List<InputEvent>();
            SimulationFrameInput.Typed(events, typed, keyPending: false);
            SimulationFrameInput.Typed(events, typed, keyPending: true);
            Assert.That(events.Select(e => e.ToString()), Is.EqualTo(new[] { "Key(78)" }), "one a frame, none while one is unread");
            events.Clear();
            SimulationFrameInput.Typed(events, typed, keyPending: false);
            SimulationFrameInput.Typed(events, typed, keyPending: false);
            Assert.That(events.Select(e => e.ToString()), Is.EqualTo(new[] { "Key(79)" }), "the next, then none left");
        }
    }
}
