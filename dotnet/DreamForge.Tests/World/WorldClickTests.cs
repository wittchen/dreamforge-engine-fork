// SPDX-License-Identifier: GPL-3.0-only
// Clicks while playing, after revenloft-re tests/game/world/t_inter2.c (t_switch, t_wallfar, t_click) and t_inter.c
// (interact_toggle_step_mode, door_play_sound), expected values from tests/expected/code2/inter2.txt and inter.txt. The
// original's switch table scan (B139, B900), its walks after the other button, a drop and a picture and its shifted walk column (B143) are
// fixed here; those cases check the fix. Sounds count from a world sound base of 300, as in the tests.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.World
{
    public class WorldClickTests
    {
        const int SoundBase = 300, Width = 40, Height = 24;

        sealed class Screens : IScreenFlows
        {
            public readonly List<int> Pictures = new List<int>();
            public IEnumerable<Request> MemberSays(int member, string text) { yield break; }
            public IEnumerable<Request> TextPage(string text) { yield break; }
            public IEnumerable<Request> ShowPicture(int picture) { Pictures.Add(picture); yield break; }
            public IEnumerable<Request> Panel(string text) { yield break; }
            public void Message(string text, int ticks) { }
        }

        /// <summary>A 40 x 24 level (40 columns: the tests' level width), the party at (5, 7) of t_inter2's click_reset, a view of 0x60 tiles.</summary>
        static GameState World(System.Action<Level> setup = null)
        {
            var g = TestWorld.New(lv =>
            {
                lv.Header.TextureTables = Enumerable.Range(0, 4).Select(_ => new short[64]).ToArray();
                setup?.Invoke(lv);
            }, Width, Height);
            var sintab = TestWorld.Sintab();
            sintab[ViewTables.ShadeCountsAt] = 0x60;
            g.View = ViewTables.Parse(sintab);
            g.Clicks = StrahdsPossession.Profile.Clicks;
            g.Controls = StrahdsPossession.Profile.Screen.Controls;
            g.WorldSoundBase = SoundBase;
            g.Screens = new Screens();
            g.PartyX = TestWorld.Fx(5, 0x1234);
            g.PartyY = TestWorld.Fx(7, 0x4321);
            g.Facing = 90;
            g.Rays.Columns = new ViewColumn[256];
            return g;
        }

        static void SetWord(GameState g, int row, int col, int word) => g.Here.Data.SetWordAt(row * Width + col, word);

        static List<GameEvent> Events(GameState g)
        {
            var list = new List<GameEvent>();
            while (g.Events.TryTake(out var e)) list.Add(e);
            return list;
        }

        static string Sounds(GameState g) =>
            string.Join(" ", Events(g).Where(e => e.Kind == GameEventKind.Sound).Select(e => $"{e.Value},{e.Member}"));

        static int Switch(GameState g, int row, int col, int texture, CellRecord sw)
        {
            var hit = new Out<int>();
            TestWorld.Run(WorldClicks.ClickSwitch(g, row, col, texture, sw, hit));
            return hit.Value;
        }

        // ---- interact_click_switch (inter2: sw.*)

        [Test]
        public void SwitchDisabled()
        {
            var g = World();
            var sw = TestWorld.Record(g.Here.Data, 0, 0, CellObjects.KindSwitch, flags: 0x03);
            Assert.That(Switch(g, 0x20, 0x20, 0x64, sw), Is.EqualTo(0), "sw.disabled -> 0");
            Assert.That(sw.Flags, Is.EqualTo(0x03));
            Assert.That(Events(g), Is.Empty);
        }

        [TestCase(0x64)]
        [TestCase(0x65)]
        public void SwitchGrid(int texture)
        {
            int[] rows = { 0x19, 0x1a, 0x25, 0x26 }, cols = { 0x1b, 0x1c, 0x27, 0x28 };
            var g = World();
            var sw = TestWorld.Record(g.Here.Data, 4, 3, CellObjects.KindSwitch);
            string s = "";
            foreach (int r in rows)
                foreach (int c in cols)
                {
                    sw.Flags = 0x04;
                    s += Switch(g, r, c, texture, sw);
                }
            Assert.That(s, Is.EqualTo("0000011001100000"), $"sw.grid tex={texture:x}");
            Assert.That(Sounds(g), Is.EqualTo("303,255 303,255 303,255 303,255"));
        }

        // sw.entry k: every entry's centre, texture id + (k & 1), the switch's cell of wall type stypes[k]: bits and sound.
        [TestCase(0, 0x64, 0x05, 303)] [TestCase(1, 0xd7, 0x04, 303)] [TestCase(2, 0x142, 0x07, 303)] [TestCase(3, 0x149, 0x06, 303)]
        [TestCase(4, 0x14d, 0x05, 303)] [TestCase(5, 0x153, 0x04, 303)] [TestCase(6, 0x155, 0x07, 303)] [TestCase(7, 0x16b, 0x06, 303)]
        [TestCase(8, 0x180, 0x05, 303)] [TestCase(9, 0x18e, 0x04, 303)] [TestCase(10, 0xd1, 0x07, 304)] [TestCase(11, 0x169, 0x06, 304)]
        [TestCase(12, 0x240, 0x05, 304)] [TestCase(13, 0x157, 0x04, 305)] [TestCase(14, 0x17e, 0x07, 305)] [TestCase(15, 0x189, 0x06, 305)]
        [TestCase(16, 0x1bd, 0x05, 305)] [TestCase(17, 0x99, 0x04, 303)]
        public void SwitchEntry(int k, int wallType, int bits, int sound)
        {
            var g = World(lv => lv.Header.TextureTables[0][9] = (short)wallType);
            SetWord(g, 5, 7, 0x40 | 9);
            var e = g.Clicks.SwitchHits[k % 17];
            var sw = TestWorld.Record(g.Here.Data, 5, 7, CellObjects.KindSwitch, flags: (byte)(0x04 | (k & 3)), trigger: (sbyte)k);
            int hit = Switch(g, (e.Row0 + e.Row1) / 2, (e.Col0 + e.Col1) / 2, e.Texture + (k & 1), sw);
            Assert.That((hit, sw.Flags), Is.EqualTo((1, (byte)bits)), $"sw.entry k={k}");
            Assert.That(Sounds(g), Is.EqualTo($"{sound},255"));
        }

        // sw.overrun: textures that are no switch. The original's scan ran past the end marker (B139, B900): 0xffff hit the
        // marker's area, 0x195 / 0x196 the door sound table behind it. Fixed: none is a switch.
        [TestCase(0xffff, 0xff, 0xff)] [TestCase(0xfffe, 0xff, 0xff)] [TestCase(0xffff, 0xfe, 0xff)] [TestCase(0x195, 0, 0x10)]
        [TestCase(0x196, 0, 0x0e)] [TestCase(0x195, 1, 0x10)] [TestCase(0x195, 0, 0x21)]
        public void SwitchTableEndIsNoSwitch(int texture, int row, int col)
        {
            var g = World();
            var sw = TestWorld.Record(g.Here.Data, 0, 0, CellObjects.KindSwitch, flags: 0x04);
            Assert.That(Switch(g, row, col, texture, sw), Is.EqualTo(0), $"sw.overrun tex={texture:x}");
            Assert.That(sw.Flags, Is.EqualTo(0x04));
            Assert.That(Events(g), Is.Empty);
        }

        // ---- interact_wall_hit_far (inter2: wallfar)

        [Test]
        public void WallHitFarSweep()
        {
            int[] sizes = { 0x2d, 0x40, 0x60, 0x80, 0x100, 0x200 };
            var wide = TestWorld.New(null, 128, 2);
            var narrow = TestWorld.New(null, 40, 2);
            foreach (var w in new[] { wide, narrow })
            {
                w.Rays.Columns = new ViewColumn[256];
                for (int c = 0; c < 256; c++) w.Rays.Columns[c] = new ViewColumn { Wall = 0x100 + c, Position = c * 37, Cell = c * 53 + 7, Height = 999 };
            }
            var values = new List<int>();
            int found = 0;
            var samples = new List<string>();
            for (int s = 0; s < 6; s++)
                for (int v = -40; v < 340; v += 3)
                {
                    int c = (v + 40) & 0xff;
                    var g = (s & 1) != 0 ? narrow : wide;
                    var p = WorldClicks.WallHitFar(g, sizes[s], v, c);
                    int row = p.Row < 0 ? -7777 : p.Row;      // the original leaves the row as it was (B143)
                    if (p.Row >= 0) found++;
                    values.AddRange(new[] { p.Texture, p.Position, row, p.CellX, p.CellY });
                    if (s == 0 && v == 122 || s == 1 && v == 62 || s == 3 && v == -40 || s == 5 && v == 338)
                        samples.Add($"{p.Texture:x} u={p.Position} row={row} cell={p.CellX},{p.CellY}");
                }
            Assert.That(found, Is.EqualTo(713), "wallfar.sweep found");
            Assert.That(Crc(values), Is.EqualTo(0x9c74bc71u), "wallfar.sweep crc");
            Assert.That(samples, Is.EqualTo(new[]
            {
                "1a2 u=93 row=42 cell=17,67", "166 u=58 row=14 cell=13,135", "100 u=0 row=6 cell=7,0", "17a u=70 row=61 cell=33,161",
            }));
        }

        static uint Crc(IEnumerable<int> values)
        {
            uint c = ~0u;
            foreach (int v in values)
                for (int b = 0; b < 4; b++)
                {
                    c ^= (byte)(v >> (8 * b));
                    for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320u : c >> 1;
                }
            return ~c;
        }

        // ---- interact_click in the view (inter2: click.view). x is the screen row, y the column; the column record is y - 0x20.

        const int ViewRow = 0x60, ViewCol = 0x80, Column = ViewCol - 0x20;

        static void Click(GameState g, int x, int y, int fl) => TestWorld.Run(WorldClicks.Click(g, x, y, fl));

        /// <summary>A press as the presentation sends it: the hit on floor item <paramref name="hit"/> (-1 none), the click into the ring, then the dispatch.</summary>
        static void Pressed(GameState g, int x, int y, int fl, int hit)
        {
            if (hit >= 0) { g.Input.SightKind = WorldClicks.SightFloorItem; g.Input.SightIndex = hit; }
            Mouse.ClickPush(g, x, y, fl);
            TestWorld.Run(WorldClicks.Dispatch(g));
        }

        static bool Walked(GameState g) => g.Input.ViewZoneActive != 0;

        [Test]
        public void ViewOtherButtonDoesNotWalk()
        {
            var g = World();
            Click(g, ViewRow, ViewCol, 2);
            Assert.That(Walked(g), Is.False, "click.view other-button: the original walks (B143)");
        }

        [Test]
        public void ViewDropDoesNotWalk()
        {
            var g = World();
            g.HeldItem = 0x12;
            g.HeldFlag = 1;
            Click(g, 0xc0, ViewCol, 1);
            Assert.That(Walked(g), Is.False, "click.view held x>bc (drop): the original walks (B143)");
            Assert.That((g.HeldItem, g.HeldFlag), Is.EqualTo((-1, 0)));
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(new[] { 0x12 }));
        }

        [Test]
        public void ViewNoWallWalks()
        {
            var g = World();
            Click(g, ViewRow, ViewCol, 1);
            Assert.That(Walked(g), Is.True, "click.view no wall (walk)");
        }

        /// <summary>
        /// The walk's first tick takes the click's own column: the original passes it on less 0x20, so a click at the
        /// view's left edge (column 32 to 48) did not walk and one at 203 to 234 went straight on instead of turning right (B143).
        /// </summary>
        [TestCase(40, 4, -1)]
        [TestCase(220, 4, 1)]
        public void AViewWalkTakesTheClicksColumn(int column, int intent, int sense)
        {
            var g = World();
            Click(g, 50, column, 1);
            Assert.That((g.Motion.IntentA, g.Motion.IntentB), Is.EqualTo((intent, sense)), "forward while turning, to the click's side");
        }

        [Test]
        public void ViewMissWithItemDropsIt()
        {
            var g = World();
            g.Rays.Columns[Column].Height = 0x2c * 8 + 7;
            g.HeldItem = 0x13;
            Click(g, ViewRow, ViewCol, 1);
            Assert.That(Walked(g), Is.False, "click.view wall 0x2c (miss, throw)");
            Assert.That(g.HeldItem, Is.EqualTo(-1));
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(new[] { 0x13 }));
        }

        [Test]
        public void ViewFloorItemHitTakesIt()
        {
            var g = World();
            g.Here.FloorItems.Add(new PlacedObject { Type = 0x20 });
            g.Here.FloorItems.Add(new PlacedObject { Type = 0x19 });
            Pressed(g, 100, ViewCol, 1, hit: 1);
            Assert.That(Walked(g), Is.False, "click.view sprite (floor item)");
            Assert.That(g.Here.FloorItems.Select(i => i.Type), Is.EqualTo(new[] { 0x20 }));
            Assert.That(g.SharedItems.Items, Is.EqualTo(new[] { 0x19 }));
        }

        [Test]
        public void AHitGoesOnlyWithItsOwnClick()
        {
            var g = World();
            g.Here.FloorItems.Add(new PlacedObject { Type = 0x20 });
            Pressed(g, 100, ViewCol, 2, hit: 0);        // the other button on the item: no take
            Pressed(g, 100, ViewCol, 1, hit: -1);       // then the main button where Unity hit nothing
            Assert.That(g.SharedItems.Items, Is.Empty, "the first click's hit stays with the first click");
            Assert.That(g.Here.FloorItems.Count, Is.EqualTo(1));
        }

        /// <summary>The far wall of t_click: column record at cell (5, 7), size 0x80 (0x60 tiles), texture column 0x20.</summary>
        static GameState Far(int texture, int texCol, System.Action<Level> setup)
        {
            var g = World(setup);
            g.Rays.Columns[Column] = new ViewColumn { Height = 0x80 * 8, Cell = 7 * Width + 5, Position = texCol << 6, Wall = texture };
            g.PartyX = TestWorld.Fx(1, 0x8000);         // away from the door cell: the doorway test is real here
            g.PartyY = TestWorld.Fx(1, 0x8000);
            return g;
        }

        [Test]
        public void FarNoObjectWalks()
        {
            var g = Far(0x15b, 0x20, null);
            Click(g, 0x80, ViewCol, 1);
            Assert.That(Walked(g), Is.True, "click.view far no object");
        }

        [Test]
        public void FarDoorOpens()
        {
            CellRecord door = null;
            var g = Far(0x15b, 0x20, lv => door = TestWorld.Record(lv, 7, 5, CellObjects.KindDoor, flags: 0x05));
            Click(g, 0x80, ViewCol, 1);
            Assert.That(Walked(g), Is.False, "click.view far door ok");
            Assert.That((door.Arg6, door.Arg7), Is.EqualTo(((byte)0, (byte)1)));
            Assert.That(Sounds(g), Is.EqualTo("314,64"), "door sound: wall type not in the table, 6 cells away");
        }

        [Test]
        public void FarDoorBlockedWalks()
        {
            CellRecord door = null;
            var g = Far(0x15b, 0x20, lv => door = TestWorld.Record(lv, 7, 5, CellObjects.KindDoor, flags: 0x01));
            Click(g, 0x80, ViewCol, 1);
            Assert.That(Walked(g), Is.True, "click.view far door blocked");
            Assert.That(door.Arg7, Is.EqualTo(0));
        }

        [Test]
        public void FarSwitchFlips()
        {
            CellRecord sw = null;
            var g = Far(0x64, 0x20, lv => sw = TestWorld.Record(lv, 7, 5, CellObjects.KindSwitch, flags: 0x04, trigger: 9));
            int walls = g.WallsChanged;
            Click(g, 67, ViewCol, 1);
            Assert.That(Walked(g), Is.False, "click.view far switch");
            Assert.That(sw.Flags, Is.EqualTo(0x05));
            Assert.That(g.WallsChanged, Is.EqualTo(walls + 1));
            Assert.That(Sounds(g), Is.EqualTo("303,255"));
        }

        [Test]
        public void FarSwitchMissWalks()
        {
            CellRecord sw = null;
            var g = Far(0x65, 0x10, lv => sw = TestWorld.Record(lv, 7, 5, CellObjects.KindSwitch, flags: 0x04, trigger: 9));
            Click(g, 67, ViewCol, 1);
            Assert.That(Walked(g), Is.True, "click.view far switch miss");
            Assert.That(sw.Flags, Is.EqualTo(0x04));
        }

        [TestCase(0x20, false)]
        [TestCase(0x30, true)]
        public void FarLock(int texCol, bool walks)
        {
            CellRecord lk = null;
            var g = Far(0x15b, texCol, lv => lk = TestWorld.Record(lv, 7, 5, CellObjects.KindLock, flags: 0x04, trigger: 0x11, arg6: 0x6a));
            Click(g, 0x80, ViewCol, 1);
            Assert.That(Walked(g), Is.EqualTo(walks), walks ? "click.view far lock miss" : "click.view far lock");
            Assert.That((lk.Flags, g.PendingStoryEvent), Is.EqualTo(((byte)0x04, 0)), "nothing held: nothing happens");
        }

        [Test]
        public void FarLockOpensWithTheKey()
        {
            CellRecord lk = null;
            var g = Far(0x15b, 0x20, lv => lk = TestWorld.Record(lv, 7, 5, CellObjects.KindLock, flags: 0x04, trigger: 0x11, arg6: 0x6a));
            g.HeldItem = 0x6a;
            Click(g, 0x80, ViewCol, 1);
            Assert.That(lk.Flags, Is.EqualTo(0x00), "the lock stays open");
            Assert.That(Sounds(g), Is.EqualTo("306,255"));
        }

        [Test]
        public void FarPictureShowsAndDoesNotWalk()
        {
            var g = Far(0x15b, 0x20, lv => TestWorld.Record(lv, 7, 5, CellObjects.KindPicture, extra1: 4));
            Click(g, 0x80, ViewCol, 1);
            Assert.That(((Screens)g.Screens).Pictures, Is.EqualTo(new[] { 4 }));
            Assert.That(Walked(g), Is.False, "click.view far picture: the original walks after it (B143)");
        }

        [Test]
        public void FarOtherKindDropsTheHeldItem()
        {
            var g = Far(0x15b, 0x20, lv => TestWorld.Record(lv, 7, 5, CellObjects.KindMarker));
            g.HeldItem = 0x12;
            Click(g, 0x80, ViewCol, 1);
            Assert.That(Walked(g), Is.False, "click.view far kind 3");
            Assert.That(g.HeldItem, Is.EqualTo(-1));
        }

        // ---- the other boxes (inter2: click.box, click.none)

        [Test]
        public void Boxes()
        {
            var g = World();
            Click(g, 0, 0, 1);
            Click(g, 0x190, 0x150, 1);
            Assert.That(Events(g), Is.Empty, "click.none");
            Click(g, 0x123, 0x0b, 1);      // box 1: member 0's first hand
            Click(g, 0x15f, 0x1b, 9);      // box 4: member 0's portrait
            Click(g, 0x123, 0x124, 1);     // box 14: member 3's spell panel button
            Click(g, 0x15f, 0x36, 1);      // box 17: the first spell panel
            Assert.That(Events(g).Select(e => (e.Kind, e.Value, e.Member)), Is.EqualTo(new[]
            {
                (GameEventKind.Click, 1, 0), (GameEventKind.Click, 4, 0), (GameEventKind.Click, 14, 3), (GameEventKind.Click, 17, -1),
            }));
            Click(g, 0x155, 0xa0, 1);      // box 20: the movement panel
            Assert.That(g.Input.MovePanelActive, Is.EqualTo(1), "click.box 20: mouse_click_move");
            Click(g, 0x11a, 0x9f, 1);      // box 19: step mode
            Assert.That((g.StepMovement, g.MessageText), Is.EqualTo((true, "Stepping Mode On")), "click.box 19");
        }

        // ---- interact_toggle_step_mode (inter: toggle_step_mode k, facing (k / 2) * 37, party at 0x1234, 0x4321)

        [TestCase(0, true, 0, 0x8000, 0x8000, "Stepping Mode On")]
        [TestCase(1, false, 0, 0x1234, 0x4321, "Stepping Mode Off")]
        [TestCase(4, true, 90, 0x8000, 0x8000, "Stepping Mode On")]
        [TestCase(5, false, 74, 0x1234, 0x4321, "Stepping Mode Off")]
        [TestCase(8, true, 180, 0x8000, 0x8000, "Stepping Mode On")]
        [TestCase(14, true, 270, 0x8000, 0x8000, "Stepping Mode On")]
        [TestCase(18, true, 0, 0x8000, 0x8000, "Stepping Mode On")]
        [TestCase(19, false, 333, 0x1234, 0x4321, "Stepping Mode Off")]
        public void ToggleStepMode(int k, bool step, int facing, int x, int y, string message)
        {
            var g = World();
            g.StepMovement = (k & 1) != 0;
            g.Facing = k / 2 * 37;
            g.PartyX = TestWorld.Fx(3, 0x1234);
            g.PartyY = TestWorld.Fx(5, 0x4321);
            WorldClicks.ToggleStepMode(g);
            Assert.That((g.StepMovement, g.Facing, g.PartyX, g.PartyY), Is.EqualTo((step, facing, TestWorld.Fx(3, x), TestWorld.Fx(5, y))));
            Assert.That((g.MessageText, g.MessagePending, g.MessageExpires), Is.EqualTo((message, 1, g.Clock.Ticks + GameState.MessageTicks)));
        }

        // ---- door_play_sound (inter: door_play_sound k, the party at row 10, column 20; door_play_sound.far)

        [TestCase(-5, -2, 3, 0, 0x195, "")]
        [TestCase(-4, -2, 8, 1, 0x20, "315,128")]
        [TestCase(-3, -2, 0, 1, 0x1c4, "317,159")]
        [TestCase(-2, -2, 8, 0, 0x1fe, "")]
        [TestCase(-1, -2, 3, 1, 0xfd, "")]
        [TestCase(0, -2, 8, 1, 0x15, "314,191")]
        [TestCase(5, -2, 0, 1, 0xfd, "321,96")]
        [TestCase(-5, -1, 8, 1, 0x15, "314,96")]
        [TestCase(7, 0, 8, 1, 0x15, "314,32")]
        [TestCase(0, 7, 8, 1, 0x15, "314,32")]
        [TestCase(8, 0, 8, 1, 0x15, "")]
        [TestCase(0, 12, 8, 1, 0x15, "")]
        public void DoorSound(int rows, int cols, int phase, int step, int wallType, string sound)
        {
            var g = World(lv => lv.Header.TextureTables[0][3] = (short)wallType);
            g.PartyY = TestWorld.Fx(10, 0x8000);
            g.PartyX = TestWorld.Fx(20, 0x8000);
            int row = 10 + rows, col = 20 + cols;
            SetWord(g, row, col, 3);
            var door = new CellRecord { Kind = CellObjects.KindDoor, Y = (byte)row, X = (byte)col, Arg6 = (byte)phase, Arg7 = (byte)step };
            WorldClicks.DoorSound(g, door);
            Assert.That(Sounds(g), Is.EqualTo(sound));
        }
    }
}
