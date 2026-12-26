// SPDX-License-Identifier: GPL-3.0-only
// The movement rules against revenloft-re tests/expected/code2/move2.txt (cases cs.*, pm.*, pmd.*, mot.*). The door
// state comes from the door record here (phase << 12, 0x8000 without one), where the original test stubs it per cell:
// its door cases are built with door records.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;
using NUnit.Framework;
using static DreamForge.Tests.World.TestWorld;

namespace DreamForge.Tests.World
{
    public class PartyMotionTests
    {
        const int Row = 5, Col = 6;

        // The five probes around C = (row 5, col 6) of the original test: centre, the box over cols 6-7, over rows 4-5,
        // over rows and cols 5-6, far away.
        static readonly int[] ProbeRow = { Fx(5, 0x8000), Fx(5, 0x8000), Fx(4, 0xB000), Fx(5, 0xC000), Fx(1, 0x8000) };
        static readonly int[] ProbeCol = { Fx(6, 0x8000), Fx(7, 0x3000), Fx(6, 0x8000), Fx(5, 0xC000), Fx(1, 0x8000) };

        static GameState Case(string name)
        {
            GameState g;
            switch (name)
            {
                case "empty": return New();
                case "wall": return New(lv => SetWord(lv, Row, Col, 5));
                case "pass_nomk": return New(lv => SetWord(lv, Row, Col, 0x1005));
                case "pass_k8": return New(lv => { SetWord(lv, Row, Col, 0x1005); Record(lv, Row, Col, 8, arg6: 4, arg7: 2, extra0: 3, extra1: 1); });
                case "pass_k1": return New(lv => { SetWord(lv, Row, Col, 0x1005); Record(lv, Row, Col, 1); });
                case "pass_k3": return New(lv => { SetWord(lv, Row, Col, 0x1005); Record(lv, Row, Col, 3, 4); });
                case "mark": return New(lv => SetWord(lv, Row, Col, 0x805));
                case "mark_lo0": return New(lv => { SetWord(lv, Row, Col, 0x1800); Record(lv, Row, Col, 3); });
                case "door_nomk": return New(lv => SetWord(lv, Row, Col, 0x80));
                case "door_k8": return New(lv => { SetWord(lv, Row, Col, 0x80); Record(lv, Row, Col, 8, 4); });
                case "door_open": return New(lv => { SetWord(lv, Row, Col, 0x80); Record(lv, Row, Col, 1, 0x04 | 0x80 | 0x38, arg6: 8); });
                case "door_a7": return New(lv => { SetWord(lv, Row, Col, 0x80); Record(lv, Row, Col, 1, 4, arg6: 8, arg7: 1); });
                case "door_off": return New(lv => { SetWord(lv, Row, Col, 0x80); Record(lv, Row, Col, 1, 0xB8, arg6: 8); });
                case "door_lock": return New(lv => { SetWord(lv, Row, Col, 0x80); Record(lv, Row, Col, 1, 0x44, arg6: 8); });
                case "door_s0": return New(lv => { SetWord(lv, Row, Col, 0x80); Record(lv, Row, Col, 3, 4); Record(lv, Row, Col, 1); });
                case "door_1": return New(lv => { SetWord(lv, Row, Col, 0x80); Record(lv, Row, Col, 1, arg6: 1); });   // the stub's state 1 as 0x1000: partly open as well
                case "door_4000": return New(lv => { SetWord(lv, Row, Col, 0x80); Record(lv, Row, Col, 1, 4, arg6: 4); });
                case "door_wall": return New(lv => { SetWord(lv, Row, Col, 0x85); Record(lv, Row, Col, 1, 4, arg6: 8); });
                case "door_pass8": return New(lv => { SetWord(lv, Row, Col, 0x1085); Record(lv, Row, Col, 8, 4, arg6: 4, arg7: 2, extra0: 3); });
                case "mon": g = New(); g.Here.Monsters[0] = Figure(Fx(5, 0x8000), Fx(6, 0x8000), 0); return g;
                case "mon_dead": g = New(); g.Here.Monsters[0] = Figure(Fx(5, 0x8000), Fx(6, 0x8000), 0, absent: true); return g;
                case "fix2": g = New(); g.Here.Fixtures.Add(Fixture(Fx(5, 0x8000), Fx(6, 0x8000), 2, 0)); return g;
                case "fix1": g = New(); g.Here.Fixtures.Add(Fixture(Fx(5, 0x8000), Fx(6, 0x8000), 1, 0)); return g;
                case "fix54": g = New(); g.Here.Fixtures.Add(Fixture(Fx(5, 0x8000), Fx(6, 0x8000), 0x54, 1)); g.Level = 0x17; return g;
                case "fix54_la": g = New(); g.Here.Fixtures.Add(Fixture(Fx(5, 0x8000), Fx(6, 0x8000), 0x54, 1)); g.Level = 0xA; return g;
                case "fix54_st0": g = New(); g.Here.Fixtures.Add(Fixture(Fx(5, 0x8000), Fx(6, 0x8000), 0x54, 0)); g.Level = 0x17; return g;
                case "near": g = New(); g.PartyX = Fx(6, 0x8000); g.PartyY = Fx(5, 0x8000); return g;
                case "tp": g = New(lv => SetWord(lv, Row, Col, 5)); g.PartyTeleported = true; return g;
                case "tp_mon": g = Case("mon"); SetWord(g.Here.Data, Row, Col, 5); g.PartyTeleported = true; return g;
                case "swap": return New(lv => SetWord(lv, Col, Row, 5));
                default: throw new System.ArgumentException(name);
            }
        }

        [TestCase("empty", "-1: 1 1 1 1 1")]
        [TestCase("wall", "-1: 0 0 0 0 1", "-2: 0 0 0 0 1", "400: 0 0 0 0 1")]
        [TestCase("pass_nomk", "-2: 1 1 1 1 1")]
        [TestCase("pass_k8", "-2: 0 0 0 0 1", "0: 1 1 1 1 1", "400: 0 0 0 0 1")]
        [TestCase("pass_k1", "-1: 1 1 1 1 1", "-2: 0 0 0 0 1")]
        [TestCase("pass_k3", "-1: 0 0 0 0 1")]
        [TestCase("mark", "-1: 1 1 1 1 1", "0: 0 0 0 0 1", "-2: 0 0 0 0 1")]
        [TestCase("mark_lo0", "-2: 1 1 1 1 1")]
        [TestCase("door_nomk", "0: 1 1 1 1 1")]
        [TestCase("door_k8", "-1: 1 1 1 1 1")]       // B110 kept: a teleporter record never lets the door block
        [TestCase("door_open", "-1: 0 0 0 0 1", "-2: 1 1 1 1 1", "0: 0 0 0 0 1", "1: 1 1 1 1 1", "2: 0 0 0 0 1", "3: 1 1 1 1 1", "400: 0 0 0 0 1")]       // B110 kept: the figure that opens the door passes in the same call
        [TestCase("door_a7", "1: 0 0 0 0 1", "-2: 1 1 1 1 1")]
        [TestCase("door_off", "1: 0 0 0 0 1")]
        [TestCase("door_lock", "1: 0 0 0 0 1")]
        [TestCase("door_4000", "-2: 0 0 0 0 1", "1: 0 0 0 0 1", "2: 1 1 1 1 1")]
        [TestCase("door_wall", "1: 0 0 0 0 1")]
        [TestCase("door_pass8", "0: 1 1 1 1 1", "-2: 0 0 0 0 1", "400: 0 0 0 0 1")]
        [TestCase("mon", "-1: 0 1 1 1 1", "-2: 1 1 1 1 1", "0: 1 1 1 1 1", "400: 0 1 1 1 1")]
        [TestCase("mon_dead", "-1: 1 1 1 1 1")]
        [TestCase("fix2", "-1: 0 1 1 1 1", "0: 0 1 1 1 1", "2: 1 1 1 1 1", "400: 1 1 1 1 1")]
        [TestCase("fix1", "-1: 1 1 1 1 1")]
        [TestCase("fix54", "0: 0 1 1 1 1")]
        [TestCase("fix54_st0", "-1: 1 1 1 1 1")]
        [TestCase("fix54_la", "-1: -1 1 1 1 1", "-2: 1 1 1 1 1")]
        [TestCase("door_s0", "-1: 1 1 1 1 1")]
        [TestCase("near", "-1: 1 1 1 1 1", "0: 0 1 1 1 1")]
        [TestCase("tp", "-1: 1 1 1 1 1", "0: 1 1 1 1 1")]
        [TestCase("tp_mon", "-1: 0 1 1 1 1")]
        [TestCase("swap", "-1: 1 1 1 0 1")]
        public void CanStandAtMatchesTheOriginal(string name, params string[] expected)
        {
            var results = expected.Select(e => int.Parse(e.Split(':')[0])).Select(who =>
                $"{who}: " + string.Join(" ", Enumerable.Range(0, 5).Select(p => CanStandAt(Case(name), ProbeRow[p], ProbeCol[p], who))));
            Assert.That(results, Is.EqualTo(expected), "mover: may it stand at the five points");
        }

        [Test]
        public void AFigureThatOpensDoorsStartsTheDoor()
        {
            var g = Case("door_open");
            g.Here.Objects.DoorAt(Col, Row).Flags = 0x04 | 0x01;
            Assert.That(CanStandAt(g, ProbeRow[0], ProbeCol[0], 1), Is.EqualTo(1));
            var door = g.Here.Objects.DoorAt(Col, Row);
            Assert.That((door.Arg7, g.Here.Doors.Moving, door.Flags), Is.EqualTo(((byte)0xFF, 1, (byte)0x05)), "the door starts opening, its flags kept");
        }

        [Test]
        public void ATeleporterOnAPassableWallSendsTheParty()
        {
            var g = Case("pass_k8");
            Assert.That(CanStandAt(g, ProbeRow[0], ProbeCol[0], PartyMotion.MoverParty), Is.EqualTo(1));
            Assert.That((g.PartyY, g.PartyX, g.Facing, g.Level, g.PartyTeleported), Is.EqualTo((Fx(3, 0x8000), Fx(2, 0x8000), 55, 4, true)));
        }

        [Test]
        public void TheFixtureOnLevel10TakesThePartyToLevel6()
        {
            var g = Case("fix54_la");
            Assert.That(CanStandAt(g, ProbeRow[0], ProbeCol[0], PartyMotion.MoverParty), Is.EqualTo(-1));
            Assert.That((g.PartyY, g.PartyX, g.Facing, g.Level), Is.EqualTo((Fx(0x3E, 0x8000), Fx(6, 0x8000), 180, 6)));
        }

        /// <summary>A step that takes the party to a smaller level: the left cell lies past the new map and is not touched.</summary>
        [Test]
        public void AStepIntoASmallerLevelLeavesTheCellPastItsMap()
        {
            var g = New(null, 20, 20);
            g.PartyY = Fx(15, 0x8000);
            g.PartyX = Fx(5, 0x8000);
            g.Motion.LastRow = 15;
            g.Motion.LastCol = 5;
            g.Here.Fixtures.Add(Fixture(Fx(16, 0x8000), Fx(5, 0x8000), 0x54, 1));
            g.Level = 0x17;
            Assert.That(Move(g, 0x10000, 0), Does.StartWith("000a8000,00038000 face=180 lvl=13"));
        }

        [Test]
        public void TheProbeIgnoresAMapEdge()
        {
            var g = New(lv => { for (int i = 0; i < W * H; i++) lv.SetWordAt(i, 5); });
            Assert.That(CanStandAt(g, Fx(-3, 0), Fx(4, 0), PartyMotion.MoverProbe), Is.EqualTo(1), "fully outside");
            Assert.That(CanStandAt(g, Fx(0, 0x2000), Fx(4, 0x8000), PartyMotion.MoverProbe), Is.EqualTo(0), "half inside");
        }

        // party_move: the party in the middle of (row 5, col 5), its last cell that one.
        static GameState At55(System.Action<Level> setup = null, int size = W)
        {
            var g = New(setup, size, size);
            g.PartyX = Fx(5, 0x8000);
            g.PartyY = Fx(5, 0x8000);
            g.Motion.LastCol = 5;
            g.Motion.LastRow = 5;
            return g;
        }

        static string Move(GameState g, int dRow, int dCol)
        {
            RunClicking(g, PartyMotion.Move(g, dRow, dCol));     // a member who spots a door says so and waits for a click
            return $"{g.PartyY:x8},{g.PartyX:x8} face={g.Facing} lvl={g.Level:x} last={g.Motion.LastRow},{g.Motion.LastCol} saved={g.Motion.SavedCellWord:x} tp={g.PartyTeleported}";
        }

        [TestCase("free", 0x10000, 0, "00068000,00058000 face=10 lvl=3 last=6,5 saved=2a tp=False")]
        [TestCase("slide_row", 0x10000, 0x10000, "00068000,00058000 face=10 lvl=3 last=6,5 saved=2a tp=False")]
        [TestCase("slide_col", 0x10000, 0x10000, "00058000,00068000 face=10 lvl=3 last=5,6 saved=2a tp=False")]
        [TestCase("stuck", 0x10000, 0x10000, "00058000,00058000 face=10 lvl=3 last=5,5 saved=2a tp=False")]
        [TestCase("tele_full", 0x10000, 0x10000, "00038000,00028000 face=55 lvl=3 last=3,2 saved=2a tp=False")]
        [TestCase("tele_row", 0x10000, 0x10000, "00038000,00028000 face=55 lvl=3 last=3,2 saved=2a tp=False")]
        [TestCase("monster", 0x10000, 0, "00058000,00058000 face=10 lvl=3 last=5,5 saved=2a tp=False")]
        [TestCase("enter_k8", 0, 0x10000, "00038000,00028000 face=55 lvl=4 last=5,6 saved=2a tp=False")]
        [TestCase("enter_k8same", 0, 0x10000, "00078000,00088000 face=10 lvl=3 last=5,6 saved=2a tp=False")]
        [TestCase("fix54", 0x10000, 0, "000a8000,00038000 face=180 lvl=13 last=10,3 saved=2a tp=False")]
        public void TheMoveMatchesTheOriginal(string name, int dRow, int dCol, string expected)
        {
            GameState g;
            switch (name)
            {
                case "free": g = At55(); break;
                case "slide_row": g = At55(lv => SetWord(lv, 6, 6, 5)); break;
                case "slide_col": g = At55(lv => { SetWord(lv, 6, 6, 5); SetWord(lv, 6, 5, 5); }); break;
                case "stuck": g = At55(lv => { SetWord(lv, 6, 6, 5); SetWord(lv, 6, 5, 5); SetWord(lv, 5, 6, 5); }); break;
                case "tele_full": g = At55(lv => { SetWord(lv, 6, 6, 0x1005); Record(lv, 6, 6, 8, arg6: 3, arg7: 2, extra0: 3, extra1: 1); }); break;
                case "tele_row": g = At55(lv => { SetWord(lv, 6, 6, 5); SetWord(lv, 6, 5, 0x1005); Record(lv, 6, 5, 8, arg6: 3, arg7: 2, extra0: 3, extra1: 1); }); break;
                case "monster": g = At55(); g.Here.Monsters[0] = Figure(Fx(6, 0x8000), Fx(5, 0x8000), 0); break;
                case "enter_k8": g = At55(lv => Record(lv, 5, 6, 8, arg6: 4, arg7: 2, extra0: 3, extra1: 1)); break;
                case "enter_k8same": g = At55(lv => Record(lv, 5, 6, 8, arg6: 3, arg7: 8, extra0: 7)); break;
                case "fix54": g = At55(); g.Here.Fixtures.Add(Fixture(Fx(6, 0x8000), Fx(5, 0x8000), 0x54, 1)); g.Level = 0x17; break;
                default: throw new System.ArgumentException(name);
            }
            Assert.That(Move(g, dRow, dCol), Is.EqualTo(expected));
        }

        [Test]
        public void AMarkedCellIsClearedOnEnteringAndGetsItsWallBackOnLeaving()
        {
            var g = At55(lv => SetWord(lv, 5, 6, 0x812));
            g.Motion.SavedCellWord = 0x2B;
            Move(g, 0, 0x10000);
            Assert.That((Word(g, 5, 6), g.Motion.SavedCellWord), Is.EqualTo((0x800, 0x12)), "entered");
            Move(g, 0, -0x10000);
            Assert.That((Word(g, 5, 6), g.Motion.SavedCellWord), Is.EqualTo((0x812, 0x12)), "left");
        }

        [Test]
        public void WithoutAPreviousCellNothingIsRestored()   // B106 fixed: the original restored the cell before the map
        {
            var g = At55(lv => SetWord(lv, 5, 5, 0x815));
            g.Motion.LastRow = -1;
            g.Motion.LastCol = 5 * W + 5 + W;
            Move(g, 0, 0x10000);
            Assert.That((Word(g, 5, 5), g.Motion.LastRow, g.Motion.LastCol), Is.EqualTo((0x815, 5, 6)));
        }

        [TestCase(5, 5, 4, 10, "", Description = "leave_k3on: the leaving script (byte 3)")]
        [TestCase(5, 5, 0xFB, 10, "-", Description = "leave_k3off: a disabled marker runs nothing")]
        [TestCase(5, 6, 4, 9, "", Description = "enter_k3on: the entering script (byte 2)")]
        [TestCase(5, 6, 0, 9, "-", Description = "enter_k3off")]
        public void AnEnabledTriggerMarkerRunsItsScript(int row, int col, int flags, int script, string none)
        {
            var g = At55(lv =>
            {
                Record(lv, row, col, 3, (byte)flags, trigger: 9, trigger2: 10);
                for (int s = 9; s <= 10; s++)
                    lv.TriggerLists[s].Actions = new[] { new TriggerAction { Operation = 8, Argument = (byte)(0x40 + s) } };
            });
            Move(g, 0, 0x10000);
            string ran = string.Concat(Enumerable.Range(9, 2).Where(s => g.TestQuestFlag(0x40 + s) != 0));
            Assert.That(ran, Is.EqualTo(none == "-" ? "" : script.ToString()));
        }

        [Test]
        public void ALeavingScriptRunsForTheLastCellWherePartyWas()
        {
            var g = At55(lv =>
            {
                Record(lv, 2, 3, 3, 4, trigger: 9, trigger2: 10);
                lv.TriggerLists[10].Actions = new[] { new TriggerAction { Operation = 8, Argument = 0x4A } };
            });
            g.Motion.LastCol = 3;
            g.Motion.LastRow = 2;
            Move(g, 0x1000, 0);
            Assert.That((g.TestQuestFlag(0x4A), g.Motion.LastRow, g.Motion.LastCol), Is.EqualTo((1, 5, 5)));
        }

        // move2.txt pm.leave_k6* and pm.enter_k6*: the spinner record (kind 6) at the cell left or entered.
        [TestCase(5, 5, 4, 1, 10, 1, 10, 0, Description = "leave_k6on_a6: leaving a spinning spinner stops the spin")]
        [TestCase(5, 5, 4, 0, 10, 1, 10, 1, Description = "leave_k6on: a turning spinner leaves the spin")]
        [TestCase(5, 5, 0, 1, 10, 1, 10, 1, Description = "leave_k6off")]
        [TestCase(5, 6, 4, 0, 300, 0, 120, 0, Description = "enter_k6on: turned round")]
        [TestCase(5, 6, 4, 0, 10, 0, 190, 0, Description = "enter_k6on_10")]
        [TestCase(5, 6, 4, 2, 10, 0, 10, 1, Description = "enter_k6on_a6: the spin starts")]
        [TestCase(5, 6, 0, 2, 10, 0, 10, 0, Description = "enter_k6off")]
        public void ASpinnerTurnsThePartyOrSpinsTheView(int row, int col, int flags, int arg6, int facing, int spin, int facingAfter, int spinAfter)
        {
            var g = At55(lv => Record(lv, row, col, CellObjects.KindSpinner, (byte)flags, arg6: (byte)arg6));
            g.Facing = facing;
            g.ViewSpin = spin;
            Move(g, 0, 0x10000);
            Assert.That((g.Facing, g.ViewSpin), Is.EqualTo((facingAfter, spinAfter)));
        }

        [Test]
        public void EnteringAndLeavingAMarkedCellPlaysTheWorldSound()
        {
            var g = At55(lv => SetWord(lv, 5, 6, 0x812));
            g.WorldSoundBase = 0x40;
            Move(g, 0, 0x10000);
            SoundQueue.Flush(g);     // as the main loop's frame does
            Move(g, 0, -0x10000);
            SoundQueue.Flush(g);
            var sounds = Events(g).Where(e => e.Kind == GameEventKind.PlaySample).Select(e => (e.Sound.Sample, e.Sound.Volume));
            Assert.That(sounds, Is.EqualTo(new[] { (0x4A, 0xFF), (0x4A, 0xFF) }));
        }

        static GameEvent[] Events(GameState g)
        {
            var list = new System.Collections.Generic.List<GameEvent>();
            while (g.Events.TryTake(out var e)) list.Add(e);
            return list.ToArray();
        }

        /// <summary>A seed whose first two 1d6 match <paramref name="rolls"/>, so that the search's dice are known.</summary>
        static uint SeedRolling(System.Func<int, int, bool> rolls)
        {
            for (uint seed = 1; ; seed++)
            {
                var r = new DreamForge.Core.OriginalRandom();
                r.Seed(seed);
                int first = Dice.Roll(r, 1, 6, 0, 0);
                if (rolls(first, Dice.Roll(r, 1, 6, 0, 0))) return seed;
            }
        }

        static Character Member(int race, int status = 0) => new Character { Race = race, Status = status };

        // The party steps from (5,5) to (5,6) and searches around a hidden door (a marked cell). B105 fixed: the search
        // runs around the cell entered; the original searched around the cell left, so "east of the new cell" found
        // nothing there and "beside the old cell only" found the door.
        [TestCase(5, 7, -1, -1, "elf", "0", Description = "elf_new: the door east of the cell entered")]
        [TestCase(4, 4, -1, -1, "elf", "", Description = "beside the old cell only")]
        [TestCase(5, 7, 5, 8, "elf", "", Description = "the cell one further out is seen")]
        [TestCase(5, 7, 5, 9, "elf", "0", Description = "seen two further out does not count")]
        [TestCase(5, 7, -1, -1, "human", "", Description = "nobody who spots")]
        [TestCase(5, 7, -1, -1, "elf_cannot_act", "1", Description = "a member who cannot act is passed over, the dwarf behind rolls")]
        [TestCase(5, 7, -1, -1, "elf_fails", "1", Description = "the elf fails, the dwarf behind rolls and spots")]
        public void TheMembersSpotASecretDoorAroundTheCellEntered(int doorRow, int doorCol, int seenRow, int seenCol, string party, string sayer)
        {
            var g = At55(lv =>
            {
                SetWord(lv, doorRow, doorCol, 0x800);
                if (seenRow >= 0) SetWord(lv, seenRow, seenCol, 0x400);
            });
            switch (party)
            {
                case "elf": g.Party[0] = Member(PartyMotion.RaceElf); g.Random.Seed(SeedRolling((a, b) => a == 1)); break;
                case "human": g.Party[0] = Member(1); break;
                case "elf_cannot_act":
                    g.Party[0] = Member(PartyMotion.RaceElf, 0x40);
                    g.Party[1] = Member(PartyMotion.RaceDwarf);
                    g.Random.Seed(SeedRolling((a, b) => a <= 4));
                    break;
                case "elf_fails":
                    g.Party[0] = Member(PartyMotion.RaceElf);
                    g.Party[1] = Member(PartyMotion.RaceDwarf);
                    g.Random.Seed(SeedRolling((a, b) => a == 5 && b <= 4));     // the elf's 5 fails, the dwarf's roll spots
                    break;
            }
            Move(g, 0, 0x10000);
            var said = Events(g).Where(e => e.Kind == GameEventKind.PartySays).ToArray();
            Assert.That(string.Concat(said.Select(e => e.Member)), Is.EqualTo(sayer));
            Assert.That(said.All(e => e.Value == PartyMotion.SpottedLine));
        }

        /// <summary>The game's wall rule as a fixed answer (the mirrors themselves are the story's).</summary>
        sealed class WallRule : PlainStoryHooks
        {
            readonly int answer;
            public WallRule(int answer) { this.answer = answer; }
            public override IEnumerable<Request> TouchWall(int slot, Out<int> result) { result.Value = answer; yield break; }
        }

        [TestCase(0, 0, Description = "a wall the game does nothing with blocks")]
        [TestCase(1, 1, Description = "a wall that moved the party elsewhere counts as free")]
        [TestCase(2, 0, Description = "B109 fixed: a wall that only pushes the party back blocks")]
        public void ASolidWallTheGameMovesThePartyFromCountsAsFree(int answer, int free)
        {
            var g = New(lv => SetWord(lv, Row, Col, 6));
            g.Story = new WallRule(answer);
            Assert.That(CanStandAt(g, ProbeRow[0], ProbeCol[0], PartyMotion.MoverParty), Is.EqualTo(free));
        }

        [TestCase(false, 0, 0x8000, 32767, 0)]
        [TestCase(false, 45, 0x8000, 23130, -23130)]
        [TestCase(false, 90, 0x8000, 0, -32767)]
        [TestCase(false, 270, 0x8000, 0, 32767)]
        [TestCase(false, 359, 0x8000, 32762, 581)]
        [TestCase(false, -90, 0x8000, 0, 32767)]
        [TestCase(false, 400, 0x8000, 25057, -21031)]
        [TestCase(false, 30, 0xC000, 38965, -22527)]          // capped to 0xAFFF
        [TestCase(true, 45, 0x8000, 0x10000, -0x10000)]
        [TestCase(true, 135, 0x8000, -0x10000, -0x10000)]
        [TestCase(true, 359, 0x8000, 0x10000, 0x10000)]
        [TestCase(true, 400, 0x8000, 0x10000, 0)]
        public void TheStepVectorMatchesTheOriginal(bool steps, int ang, int dist, int row, int col)
        {
            var g = New();
            g.StepMovement = steps;
            PartyMotion.StepVector(g, dist, ang, out int colStep, out int rowStep);
            Assert.That((rowStep, colStep), Is.EqualTo((row, col)));
        }

        static string Motion(int turn, int acc, bool step, int facing, int strafe, int fwd, int calls = 1)
        {
            var g = At55(size: 320);      // the fastest moves go 150 cells
            g.PartyX = Fx(6, 0x8000);
            g.Motion.LastCol = 6;
            g.Motion.Turn = turn;
            g.Motion.TurnAccum = acc;
            g.StepMovement = step;
            g.Facing = facing;
            g.Motion.Strafe = strafe;
            g.Motion.Forward = fwd;
            int px = g.PartyX, py = g.PartyY;
            for (int k = 0; k < calls; k++) Run(PartyMotion.MotionUpdate(g));
            return $"face={g.Facing} acc={g.Motion.TurnAccum} fwd={g.Motion.Forward} d=({g.PartyY - py},{g.PartyX - px})";
        }

        [TestCase(19, 0, false, 10, 0, 0, 1, "face=10 acc=19 fwd=0 d=(0,0)")]
        [TestCase(41, 0, false, 10, 0, 0, 1, "face=8 acc=1 fwd=0 d=(0,0)")]
        [TestCase(-41, 0, false, 350, 0, 0, 1, "face=352 acc=-1 fwd=0 d=(0,0)")]
        [TestCase(300, 0, false, 10, 0, 0, 1, "face=355 acc=0 fwd=0 d=(0,0)")]
        [TestCase(-7, -15, false, 10, 0, 0, 3, "face=11 acc=-16 fwd=0 d=(0,0)")]
        [TestCase(25, 0, true, 45, 0, 0, 1, "face=315 acc=5 fwd=0 d=(0,0)")]
        [TestCase(5, 18, true, 180, 0, 0, 1, "face=90 acc=3 fwd=0 d=(0,0)")]
        [TestCase(0, 0, false, 0, 0, 1, 1, "face=0 acc=0 fwd=1 d=(-99,0)")]
        [TestCase(0, 0, false, 200, 0, 128, 1, "face=200 acc=0 fwd=128 d=(12019,-4392)")]
        [TestCase(0, 0, false, 270, 0, -128, 1, "face=270 acc=0 fwd=-128 d=(0,19199)")]
        [TestCase(0, 0, false, 0, 0, -32767, 1, "face=0 acc=0 fwd=-32767 d=(4914975,0)")]
        [TestCase(0, 0, false, 300, 128, -64, 1, "face=300 acc=0 fwd=128 d=(-11070,6400)")]      // B107 kept
        [TestCase(0, 0, false, 30, -128, 64, 1, "face=30 acc=0 fwd=128 d=(-6400,-11070)")]      // B107 kept
        [TestCase(0, 0, true, 90, 1, 0, 1, "face=90 acc=0 fwd=1 d=(65536,0)")]
        [TestCase(-40, 0, true, 0, -128, 0, 1, "face=90 acc=0 fwd=128 d=(-65536,0)")]
        [TestCase(100, 0, false, 10, 0, -128, 1, "face=5 acc=0 fwd=-128 d=(19125,-1695)")]
        public void TheMotionMatchesTheOriginal(int turn, int acc, bool step, int facing, int strafe, int fwd, int calls, string expected)
        {
            Assert.That(Motion(turn, acc, step, facing, strafe, fwd, calls), Is.EqualTo(expected));
        }

        static GameState Slanting(bool strafeAndForward)
        {
            var g = At55();
            g.Numbers = new WorldNumbers { StrafeAndForward = strafeAndForward };
            g.Facing = 0;
            return g;
        }

        // One frame with the keys held, the newest last, from the same place: the step towards the key along and towards the key across.
        static (int Along, int Across) SlantStep(GameState g, int along, int across, params int[] keys)
        {
            int rows = along == Keyboard.ScanUp ? 1 : -1, cols = across == Keyboard.ScanLeft ? -1 : 1;
            var (startRow, startCol) = (g.PartyY, g.PartyX);
            g.Input.HeldCount = 0;
            foreach (int k in keys) g.Input.Held[g.Input.HeldCount++] = (byte)k;
            (g.Motion.IntentA, g.Motion.IntentB) = keys[keys.Length - 1] == along ? (0, -rows) : (2, cols);
            g.Motion.Forward = g.Motion.Turn = g.Motion.Strafe = 0;
            PartyDrive.Accelerate(g);
            Run(PartyMotion.MotionUpdate(g));
            var step = ((g.PartyY - startRow) * rows, (g.PartyX - startCol) * cols);
            (g.PartyY, g.PartyX) = (startRow, startCol);
            return step;
        }

        /// <summary>
        /// The owner's pace in every game: 4 cells a second ahead, 80 % of it back and to either side, there in the second
        /// frame, and the party stands in the first frame without the key.
        /// </summary>
        [TestCase(Keyboard.ScanUp, 4.0)]
        [TestCase(Keyboard.ScanDown, 3.2)]
        [TestCase(Keyboard.ScanLeft, 3.2)]
        [TestCase(Keyboard.ScanRight, 3.2)]
        public void AKeyWalksAtTheOwnersPaceAtOnce(int key, double cellsPerSecond)
        {
            const double framesPerSecond = 1193182.0 / 65536 / 2;     // two clock ticks a frame
            foreach (bool strafeAndForward in new[] { false, true })
            {
                var g = Slanting(strafeAndForward);
                bool aside = key == Keyboard.ScanLeft || key == Keyboard.ScanRight;
                double Pace(params int[] held)
                {
                    int startRow = g.PartyY, startCol = g.PartyX;
                    if (held.Length > 0)
                    {
                        var (along, across) = SlantStep(g, aside ? Keyboard.ScanUp : key, aside ? key : Keyboard.ScanLeft, held);
                        return System.Math.Max(along, across) / 65536.0 * framesPerSecond;
                    }
                    g.Input.HeldCount = 0;
                    PartyDrive.Intent(g.Motion, -1, 0);
                    g.Motion.Forward = g.Motion.Turn = g.Motion.Strafe = 0;
                    PartyDrive.Accelerate(g);
                    Run(PartyMotion.MotionUpdate(g));
                    return (System.Math.Abs(g.PartyY - startRow) + System.Math.Abs(g.PartyX - startCol)) / 65536.0 * framesPerSecond;
                }
                Assert.That(Pace(key), Is.EqualTo(cellsPerSecond / 2).Within(0.01), "the first frame");
                for (int i = 0; i < 5; i++) Assert.That(Pace(key), Is.EqualTo(cellsPerSecond).Within(0.01), $"frame {i + 2}");
                Assert.That(Pace(), Is.Zero, "the key let go");
            }
        }

        // One frame with the captured mouse pushed as far as it goes.
        static int MouseStep(GameState g, int forward)
        {
            int start = g.PartyY;
            (g.Motion.IntentA, g.Motion.Forward, g.Motion.Turn, g.Motion.Strafe) = (-1, forward, 0, 0);
            PartyDrive.Accelerate(g);
            Run(PartyMotion.MotionUpdate(g));
            int step = System.Math.Abs(g.PartyY - start);
            g.PartyY = start;
            return step;
        }

        /// <summary>
        /// The player's walking pace: at 100 % the engine's own steps, at any other that share of them ahead, back, aside, at a
        /// slant and by the captured mouse, so back and aside stay 80 % of ahead. The slant is there and gone as fast.
        /// </summary>
        [TestCase(100, 28800, 23000)]
        [TestCase(50, 14400, 11500)]
        [TestCase(150, 43200, 34500)]
        public void TheWalkingPaceIsAShareOfEveryStep(int pace, int ahead, int other)
        {
            var g = Slanting(true);
            g.UseRules(pace, EnemyPace.Normal, false, false);
            (int Along, int Across) Third(int along, int across, params int[] keys)
            {
                for (int i = 0; i < 2; i++) SlantStep(g, along, across, keys);
                return SlantStep(g, along, across, keys);
            }
            Assert.That(Third(Keyboard.ScanUp, Keyboard.ScanLeft, Keyboard.ScanUp), Is.EqualTo((ahead, 0)).Using<(int, int)>(Near), "ahead");
            Assert.That(SlantStep(g, Keyboard.ScanUp, Keyboard.ScanLeft, Keyboard.ScanUp, Keyboard.ScanLeft).Across, Is.GreaterThan(0), "a slant");
            var slant = SlantStep(g, Keyboard.ScanUp, Keyboard.ScanLeft, Keyboard.ScanUp, Keyboard.ScanLeft);
            Assert.That(slant.Along, Is.EqualTo(slant.Across).Within(4), "45 degrees");
            Assert.That(System.Math.Sqrt(2) * slant.Along, Is.EqualTo(ahead).Within(6), "as fast as straight on");
            Assert.That(SlantStep(g, Keyboard.ScanUp, Keyboard.ScanLeft, Keyboard.ScanUp).Across, Is.Zero, "gone with the key");
            Assert.That(Third(Keyboard.ScanDown, Keyboard.ScanLeft, Keyboard.ScanDown), Is.EqualTo((other, 0)).Using<(int, int)>(Near), "back");
            Assert.That(Third(Keyboard.ScanUp, Keyboard.ScanLeft, Keyboard.ScanLeft), Is.EqualTo((0, other)).Using<(int, int)>(Near), "aside");
            g = Slanting(true);
            g.UseRules(pace, EnemyPace.Normal, false, false);
            Assert.That((MouseStep(g, -0xA0), MouseStep(g, 0xA0)), Is.EqualTo((ahead, other)).Using<(int, int)>(Near), "the mouse at its most");
            Assert.That(MouseStep(g, -0x10), Is.EqualTo(0x96 * 40 * pace / 100).Within(2), "the mouse a little");

            static bool Near((int, int) a, (int, int) b) => System.Math.Abs(a.Item1 - b.Item1) <= 2 && System.Math.Abs(a.Item2 - b.Item2) <= 2;
        }

        /// <summary>Step movement goes its whole cells and the original's style its own steps, whatever pace the player has set.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void StepMovementAndTheOriginalKnowNoWalkingPace(bool stepMovement)
        {
            string Walk(int pace)
            {
                var g = Slanting(true);
                g.StepMovement = stepMovement;
                if (!stepMovement) g.UseStyle(PlayStyle.Original);
                g.UseRules(pace, EnemyPace.Normal, false, false);
                return string.Join(" ", Enumerable.Range(0, 24).Select(i => SlantStep(g, Keyboard.ScanUp, Keyboard.ScanLeft, i < 12 ? Keyboard.ScanUp : Keyboard.ScanLeft) + $":{g.Motion.Forward}")) + $" mouse {MouseStep(g, -0x20)}";
            }
            Assert.That(Walk(50), Is.EqualTo(Walk(100)));
        }

        sealed class PushedParty : PlainStoryHooks
        {
            public override bool PartyPushed => true;
        }

        /// <summary>On a field that pushes a slower pace counts for nothing, else the party could not go against it; a faster one stays.</summary>
        [TestCase(50, 28800)]
        [TestCase(150, 43200)]
        public void AFieldThatPushesIsWalkedAtFullPaceAtLeast(int pace, int ahead)
        {
            var g = Slanting(true);
            g.Story = new PushedParty();
            g.UseRules(pace, EnemyPace.Normal, false, false);
            for (int i = 0; i < 2; i++) SlantStep(g, Keyboard.ScanUp, Keyboard.ScanLeft, Keyboard.ScanUp);
            Assert.That(SlantStep(g, Keyboard.ScanUp, Keyboard.ScanLeft, Keyboard.ScanUp).Along, Is.EqualTo(ahead).Within(2));
        }

        /// <summary>At the fastest pace the party sets foot on every cell of its way, wherever in the first one it starts: no trap is stepped over.</summary>
        [Test]
        public void TheFastestPaceStepsOnEveryCell()
        {
            const int first = 2, last = 9;
            for (int start = 0; start < 0x10000; start += 0x700)
            {
                var g = At55(lv =>
                {
                    for (int row = first; row <= last; row++)
                    {
                        Record(lv, row, 5, 3, 4, trigger: (sbyte)row);
                        lv.TriggerLists[row].Actions = new[] { new TriggerAction { Operation = 8, Argument = (byte)(0x40 + row) } };
                    }
                });
                (g.PartyY, g.Facing) = (Fx(1, start), 0);
                PartyMotion.ForgetCell(g);
                g.UseRules(150, EnemyPace.Normal, false, false);
                for (int frame = 0; frame < 40 && g.PartyY < Fx(last, 0x4000); frame++)
                {
                    (g.Motion.IntentA, g.Motion.IntentB) = (0, -1);
                    g.Motion.Forward = 0;
                    PartyDrive.Accelerate(g);
                    Run(PartyMotion.MotionUpdate(g));
                }
                Assert.That(Enumerable.Range(first, last - first + 1).Where(row => g.TestQuestFlag(0x40 + row) == 0), Is.Empty, $"cells passed over, from {start:x}");
            }
        }

        /// <summary>
        /// The switch while the party walks: the original's key starts slowly and gets faster than the fork's pace, and switched back
        /// the party walks at the fork's again, each from standing, not with the speed of the other.
        /// </summary>
        [Test]
        public void TheStyleSwitchesWhileThePartyWalks([Values] bool strafeAndForward)
        {
            var g = Slanting(strafeAndForward);
            int[] Steps(int frames)
            {
                var steps = new int[frames];
                for (int i = 0; i < frames; i++) steps[i] = SlantStep(g, Keyboard.ScanUp, Keyboard.ScanLeft, Keyboard.ScanUp).Along;
                return steps;
            }
            var modern = Steps(6);
            g.UseStyle(PlayStyle.Original);
            var original = Steps(20);
            Assert.That(original.Take(3), Is.EqualTo(new[] { 0x96 * 25, 0x96 * 50, 0x96 * 75 }).Within(2), "10 more of the speed a frame, times 20 / 8");
            Assert.That(original.Last(), Is.EqualTo(0xAFFF).Within(4), "the longest step a frame has");
            g.UseStyle(PlayStyle.Modern);
            Assert.That(Steps(6), Is.EqualTo(modern));
        }

        /// <summary>
        /// A key only tapped beside the other: in no frame does the party walk further than the longer of the two steps its
        /// speeds give alone, also while the key for forward is let go before full speed; and the sidestep ends in the frame
        /// after its key.
        /// </summary>
        [Test]
        public void AShortSlantRunsOutWithoutASpurtOrAJump([Values] bool strafeAndForward, [Values(3, 5, 8, 10)] int held)
        {
            var g = Slanting(strafeAndForward);
            void Frame(string when, params int[] keys)
            {
                var step = SlantStep(g, Keyboard.ScanUp, Keyboard.ScanLeft, keys);
                double alone = System.Math.Max(System.Math.Min(0x96 * -g.Motion.Forward, 0xAFFF), 0x64 * System.Math.Abs(g.Motion.Strafe));
                Assert.That(System.Math.Sqrt((double)step.Along * step.Along + (double)step.Across * step.Across), Is.LessThanOrEqualTo(alone + 4), when);
            }
            for (int i = 0; i < held; i++) Frame($"frame {i}", Keyboard.ScanUp, Keyboard.ScanLeft);
            for (int i = 0; i < 12; i++) Frame($"{i} frames after forward was let go", Keyboard.ScanLeft);

            g = Slanting(strafeAndForward);
            for (int i = 0; i < 20; i++) SlantStep(g, Keyboard.ScanUp, Keyboard.ScanLeft, Keyboard.ScanUp);
            for (int i = 0; i < held; i++) SlantStep(g, Keyboard.ScanUp, Keyboard.ScanLeft, Keyboard.ScanUp, Keyboard.ScanLeft);
            for (int i = 0; i < 3; i++) Assert.That(SlantStep(g, Keyboard.ScanUp, Keyboard.ScanLeft, Keyboard.ScanUp).Across, Is.Zero, $"{i} frames after the sidestep was let go");
        }

        /// <summary>
        /// Two keys held together lead 45 degrees off the facing from the first frame on and no further a frame than the
        /// longer step alone, forward and back, in every game; the first key already at full speed, the slant is there in the
        /// second frame. The key for forward or back let go, the sidestep is never longer than it is alone or than
        /// the step that runs out beside it, and at the end it is the sidestep alone.
        /// </summary>
        [Test]
        public void TwoKeysTogetherWalkAt45Degrees([Values] bool strafeAndForward, [Values(Keyboard.ScanUp, Keyboard.ScanDown)] int along,
                                                   [Values(Keyboard.ScanLeft, Keyboard.ScanRight)] int across, [Values] bool fromFullSpeed)
        {
            const int own = 0x64 * PartyDrive.FullStrafe, full = 0x96 * PartyDrive.FullForward, top = 0x64 * PartyDrive.FullBack;
            var g = Slanting(strafeAndForward);
            (int Along, int Across) Step(params int[] keys) => SlantStep(g, along, across, keys);
            var last = (Along: 0, Across: 0);
            if (fromFullSpeed)
                for (int i = 0; i < 20; i++) last = Step(along);
            for (int i = 0; i < 30; i++)
            {
                var now = Step(along, across);
                Assert.That(System.Math.Sqrt((double)now.Along * now.Along + (double)now.Across * now.Across), Is.LessThanOrEqualTo(full + 4), $"frame {i}: no faster than straight on");
                if (!fromFullSpeed || i >= 1) Assert.That(now.Across, Is.EqualTo(now.Along).Within(4), $"frame {i}: 45 degrees");
                last = now;
            }
            Assert.That(System.Math.Sqrt(2) * last.Along, Is.EqualTo(along == Keyboard.ScanUp ? full : top).Within(6), "as fast as straight on");
            for (int i = 0; i < 20; i++)
            {
                var now = Step(across);
                Assert.That(now.Across, Is.InRange(0, System.Math.Max(own, last.Across) + 4), $"{i} frames after: not faster aside");
                last = now;
            }
            Assert.That(last.Across, Is.EqualTo(own).Within(2), "the sidestep alone");
            Assert.That(last.Along, Is.Zero);
        }

        /// <summary>A slant's sidestep into an exit: the party stands in the middle of the cell it leads to, without the step ahead that was still to come.</summary>
        [Test]
        public void ASlantIntoAnExitEndsWhereItLeads()
        {
            var g = At55(lv => Record(lv, 5, 6, 8, 4, arg6: 4, arg7: 2, extra0: 3));
            g.PartyX = Fx(5, 0xF000);
            (g.Motion.Forward, g.Motion.Strafe, g.Motion.BothAxes) = (-PartyDrive.FullForward, PartyDrive.FullStrafe, true);
            Run(PartyMotion.MotionUpdate(g));
            Assert.That((g.PartyY, g.PartyX), Is.EqualTo((Fx(3, 0x8000), Fx(2, 0x8000))));
        }

        /// <summary>
        /// Walking at a slant into a tree (fixture type 62, block radius 0xD9D8, the trees of level 22) with the contact
        /// 0.65 cells beside its middle, facing 264 at Forward -0x40: the full step is blocked, the row part alone passes,
        /// so the party slides along the tree's box in -row at sin 6 degrees of its speed (about 10.5 %) and not in the
        /// column, until the step clears the box's edge; then it walks on at full speed. The clicks in level 22 measured
        /// this (docs: the result of session 3, about 1.45 cells).
        /// </summary>
        [Test]
        public void ASlantedWalkIntoATreeSlidesAlongItsBox()
        {
            const int radius = 0xD9D8;
            int treeRow = Fx(6, 0x8000), treeCol = Fx(7, 0x8000);
            var g = New();
            g.FixtureRadius[62] = radius;
            g.Here.Fixtures.Add(Fixture(treeRow, treeCol, 62, 0));
            g.PartyY = treeRow + 0xA666;                 // 0.65 cells on the +row side of the middle
            g.PartyX = treeCol - radius - 0x1000;        // just outside the box
            g.Facing = 264;
            g.Motion.Forward = -0x40;
            int startRow = g.PartyY, slideFrames = 0, slideRows = 0;
            double free = 0x96 * 0x40;                   // the step's length in 16.16
            for (int frame = 0; frame < 200 && g.PartyX < treeCol; frame++)
            {
                int row = g.PartyY, col = g.PartyX;
                Run(PartyMotion.MotionUpdate(g));
                int dRow = g.PartyY - row, dCol = g.PartyX - col;
                if (dCol == 0)
                {
                    slideFrames++;
                    slideRows -= dRow;
                    Assert.That(-dRow / free, Is.EqualTo(System.Math.Sin(6 * System.Math.PI / 180)).Within(0.002), $"frame {frame}: the slide's share of the speed");
                }
                else Assert.That(dCol / free, Is.EqualTo(System.Math.Cos(6 * System.Math.PI / 180)).Within(0.002), $"frame {frame}: walking on at full speed");
            }
            double slid = (startRow - (treeRow - radius)) / 65536.0;
            Assert.That(slideFrames, Is.GreaterThan(80), "the party slid");
            Assert.That(g.PartyX, Is.GreaterThanOrEqualTo(treeCol), "and walked on past the tree");
            Assert.That(slideRows / 65536.0, Is.EqualTo(slid).Within(0.02), "it slid to the box's edge, about 1.5 cells");
        }

        /// <summary>
        /// A fixture in the middle of a passage one cell wide, or right behind a doorway: the original's party ran through
        /// it, for its step at full speed (0.69 cells) ended behind it. The slower walk still gets there, from wherever it
        /// starts, but neither through a fixture too wide for that step nor through one with a way round it; at the player's
        /// slowest and fastest pace as well, through a thin fixture too, which a short step meets late and a long one early.
        /// </summary>
        [TestCase(0x4000, 1, H - 2, true)]
        [TestCase(0x4000, 4, 4, true)]
        [TestCase(0x6000, 1, H - 2, false)]
        [TestCase(0x4000, 1, 0, false)]
        [TestCase(0x4000, 1, H - 2, true, 50)]
        [TestCase(0x2800, 1, H - 2, true, 50)]
        [TestCase(0x6000, 1, H - 2, false, 50)]
        [TestCase(0x5000, 1, H - 2, true, 150)]
        [TestCase(0x6000, 1, H - 2, false, 150)]
        public void AFixtureThatFillsAPassageLetsAWalkingPartyThroughAsTheOriginalDid(int radius, int firstWall, int lastWall, bool through, int pace = 100)
        {
            for (int start = 0; start < 0x7000; start += 0x380)
            {
                var g = New(lv => { for (int row = firstWall; row <= lastWall; row++) { SetWord(lv, row, 4, 5); SetWord(lv, row, 6, 5); } });
                g.FixtureRadius[62] = radius;
                g.Here.Fixtures.Add(Fixture(Fx(5, 0x6800), Fx(5, 0x8000), 62, 0));
                (g.PartyY, g.PartyX, g.Facing) = (Fx(3, 0x8000) + start, Fx(5, 0x8000), 0);
                PartyMotion.ForgetCell(g);
                g.UseRules(pace, EnemyPace.Normal, false, false);
                for (int frame = 0; frame < 24 && g.PartyY < Fx(6, 0x8000); frame++)
                {
                    g.Motion.Forward = -PartyDrive.FullForward * pace / 100;
                    Run(PartyMotion.MotionUpdate(g));
                }
                Assert.That(g.PartyY > Fx(5, 0x8000), Is.EqualTo(through), $"behind it, from {start:x}");
                if (!through) Assert.That(g.PartyY, Is.Not.EqualTo(Fx(5, 0x6800) - radius - 1), $"not drawn up to it either, from {start:x}");
            }
        }

        /// <summary>
        /// DF-E744: two fixtures that fill a passage side by side let a walking party over them too, from every start: a slit
        /// between them is no way round, a lane is one; and where they overlap and one stands a little farther, both are
        /// stepped over at once, but not when a figure stands on them. In the original's style some starts stay stopped.
        /// </summary>
        [TestCase("slit", 50, true)]
        [TestCase("slit", 100, true)]
        [TestCase("slit", 120, true)]
        [TestCase("lane", 100, false)]
        [TestCase("staggered", 50, true)]
        [TestCase("staggered", 100, true)]
        [TestCase("staggered", 120, true)]
        [TestCase("original", 100, false)]
        [TestCase("figure on them", 100, false)]
        public void TwoFixturesThatFillAPassageLetAWalkingPartyThrough(string what, int pace, bool through)
        {
            int stopped = 0, starts = 0;
            for (int start = 0; start < 0xF800; start += 0x380, starts++)
            {
                var g = New(lv => { for (int row = 1; row < H - 1; row++) { SetWord(lv, row, 4, 5); SetWord(lv, row, 6, 5); } });
                g.UseRules(pace, EnemyPace.Normal, false, false);
                if (what == "original") g.UseStyle(PlayStyle.Original);
                g.FixtureRadius[62] = 0x4240;
                bool beside = what == "slit" || what == "lane";
                var one = Fixture(Fx(5, 0x8000), Fx(5, 0x4000), 62, 0);
                var two = Fixture(Fx(5, beside ? 0x8000 : 0x8800), Fx(5, 0x4000) + 2 * 0x4240 + (what == "lane" ? 0x1000 : beside ? 0x350 : -0x1400), 62, 0);
                g.Here.Fixtures.Add(one);
                g.Here.Fixtures.Add(two);
                if (what == "figure on them") g.Here.Monsters[0] = Figure(Fx(5, 0x8000), Fx(5, 0x8000), 0);
                (g.PartyY, g.PartyX, g.Facing) = (Fx(4, 0x4000) + start, Fx(5, 0x7800), 0);
                PartyMotion.ForgetCell(g);
                for (int frame = 0; frame < 24 && g.PartyY < Fx(6, 0x8000); frame++)
                {
                    g.Motion.Forward = -PartyDrive.FullForward * pace / 100;
                    Run(PartyMotion.MotionUpdate(g));
                }
                if (g.PartyY < Fx(5, 0xC000)) stopped++;
            }
            if (through) Assert.That(stopped, Is.Zero, $"of {starts} starts");
            else Assert.That(stopped, Is.Positive, $"of {starts} starts");
        }

        /// <summary>
        /// DF-E740: in step movement the party steps onto a fixture on the middle of a passage's cell and off it behind, a cell
        /// a step, but not in the original's style, not backwards, not onto one too wide or with a way round it, and
        /// what else is on the way counts as ever: a figure, a door, a trigger, a wall behind it.
        /// </summary>
        [TestCase("chest", 6, 7)]
        [TestCase("mark", 6, 7, Description = "both cells are marks to walk through, as in Stone Prophet's level 0x17")]
        [TestCase("original", 5, 5)]
        [TestCase("backwards", 5, 5)]
        [TestCase("wide", 5, 5)]
        [TestCase("no passage", 5, 5)]
        [TestCase("figure on it", 5, 5)]
        [TestCase("figure behind", 6, 6, Description = "near enough to fight it")]
        [TestCase("wall behind", 5, 5)]
        [TestCase("fixture behind", 5, 5)]
        [TestCase("closed door", 5, 5)]
        [TestCase("closed door behind", 6, 6)]
        [TestCase("teleporter", 8, 9)]
        [TestCase("map's edge", 10, 10)]
        public void InStepMovementThePartyStepsOntoAFixtureInAPassage(string what, int first, int second)
        {
            int start = what == "map's edge" ? H - 2 : 5, bar = start + 1, behind = start + 2;
            var g = At55(lv =>
            {
                for (int row = 1; row < H; row++)
                    if (what != "no passage") { SetWord(lv, row, 4, 5); SetWord(lv, row, 6, 5); }
                switch (what)
                {
                    case "mark": SetWord(lv, bar, 5, 0xa16); SetWord(lv, behind, 5, 0xa16); break;
                    case "wall behind": SetWord(lv, behind, 5, 5); break;
                    case "closed door": SetWord(lv, bar, 5, 0x80); Record(lv, bar, 5, 1, 4, arg6: 8); break;
                    case "closed door behind": SetWord(lv, behind, 5, 0x80); Record(lv, behind, 5, 1, 4, arg6: 8); break;
                    case "teleporter": Record(lv, bar, 5, 8, 4, arg6: 3, arg7: 5, extra0: 8); break;
                }
            });
            if (what == "original") g.UseStyle(PlayStyle.Original);
            (g.StepMovement, g.Facing, g.PartyY) = (true, what == "backwards" ? 180 : 0, Fx(start, 0x8000));
            PartyMotion.ForgetCell(g);
            g.FixtureRadius[62] = what == "wide" ? 0x5800 : 0x4e20;
            g.Here.Fixtures.Add(Fixture(Fx(bar, 0x7000), Fx(5, 0x7000), 62, 0));
            if (what == "fixture behind") g.Here.Fixtures.Add(Fixture(Fx(behind, 0x8000), Fx(5, 0x8000), 62, 0));
            if (what.StartsWith("figure")) g.Here.Monsters[0] = Figure(Fx(what == "figure on it" ? bar : behind, 0x8000), Fx(5, 0x8000), 0);
            foreach (int rowAfter in new[] { first, second })
            {
                g.Motion.Forward = what == "backwards" ? PartyDrive.FullForward : -PartyDrive.FullForward;
                Run(PartyMotion.MotionUpdate(g));
                Assert.That((g.PartyY, g.PartyX), Is.EqualTo((Fx(rowAfter, 0x8000), Fx(5, 0x8000))));
            }
        }

        [Test]
        public void TheFacingWrapsFullyAndTheWholeSpeedCounts()   // B108 fixed
        {
            Assert.That(Motion(7300, 0, false, 0, 0, 0), Does.StartWith("face=355 "), "the original left -5");
            Assert.That(Motion(-7300, 0, false, 359, 0, 0), Does.StartWith("face=4 "), "the original left 364");
            Assert.That(Motion(0, 0, false, 0, 0, -0x10000), Does.EndWith("d=(9830250,0)"), "the original did not move");
            Assert.That(Motion(0, 0, false, 0, 0, -0x8000), Does.EndWith("d=(4915125,0)"), "the original walked back");
        }
    }
}
