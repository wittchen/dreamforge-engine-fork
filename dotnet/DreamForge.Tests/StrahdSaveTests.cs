// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession: the quick-start SAVE01/SAVE.DAT read with the game's SaveLayout, and the portraits and T names
// of its party with the game's CharacterTextLayout. Expected values come from the block list of revenloft-re
// (include/save_fmt.h, src/res/save_fmt.c, include/records.h; commit 10017b3), counted against the shipped save.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StrahdSaveTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        static SaveGame QuickStart() => SaveGame.Open(GameData.RequireSave(Strahd.Key), Strahd.Saves);

        /// <summary>
        /// Review N24: a made-up file in the game's layout with 40 bytes of containers between the game clock and the block
        /// found from the end reads with no missiles; with a damaged count of 150 its missiles would reach into that block,
        /// so the file is rejected instead of read with the containers and templates as missiles.
        /// </summary>
        [Test]
        public void AMissileCountReachingTheEndBlockRejectsTheFile()
        {
            var l = Strahd.Saves;
            int clockEnd = l.MissileCountAt + 4 + 8 + 4;
            var b = new byte[clockEnd + 40 + l.AmbientFromEnd];
            Assert.That(SaveGame.Parse(b, l).ContainerBlock.Length, Is.EqualTo(40), "no missiles: the containers are read");
            System.BitConverter.GetBytes(150).CopyTo(b, l.MissileCountAt);
            Assert.Throws<InvalidDataException>(() => SaveGame.Parse(b, l), "N24");
        }

        /// <summary>
        /// Title, position (x before y), the two quick-start members at 0x77 (0x248-byte records), two empty slots,
        /// and the ten built-in characters found from the end of the file. M's layout finds the file too short.
        /// </summary>
        [Test]
        public void QuickStartSaveReadsWithTheGamesLayout()
        {
            var s = QuickStart();
            Assert.That(s.Title, Is.EqualTo("QUICK START PARTY; ELVEN F/M - DWARVEN F/C"), "title");
            Assert.That(s.Length, Is.EqualTo(9288), "length");
            Assert.That((s.Level, s.X, s.Y, s.Angle), Is.EqualTo((22, 4.5, 4.5, 270)), "(level, x, y, angle)");

            var e = s.Party[0];
            Assert.That((e.Name, e.Status, e.Portrait, e.Sex, e.Race), Is.EqualTo(("EHLIANNA", 0, 13, 1, 5)), "member 0 (name, status, face, sex, race)");
            Assert.That(e.ClassIds, Is.EqualTo(new[] { 0, 4, -1 }), "member 0 classes");
            Assert.That((e.Levels[0], e.Levels[1]), Is.EqualTo((5, 4)), "member 0 levels");
            Assert.That((e.HitPoints, e.MaxHitPoints, e.Thac0, e.Caster), Is.EqualTo((38, 38, 15, 2)), "member 0 (HP, max, THAC0, caster)");
            Assert.That((e.Items[0], e.Items[14], e.Items[16]), Is.EqualTo((166, 252, 10)), "member 0 items (backpack 1, hand, body)");

            var a = s.Party[1];
            Assert.That((a.Name, a.Portrait, a.Sex, a.Race), Is.EqualTo(("ANVIL DAWN", 1, 0, 4)), "member 1 (name, face, sex, race)");
            Assert.That((a.HitPoints, a.MaxHitPoints, a.Thac0, a.Caster), Is.EqualTo((55, 55, 15, 1)), "member 1 (HP, max, THAC0, caster)");
            Assert.That((a.Items[14], a.Items[16], a.Items[17]), Is.EqualTo((256, 14, 30)), "member 1 items (hand, body, head)");

            Assert.That((s.Party[2].IsEmpty, s.Party[3].IsEmpty), Is.EqualTo((true, true)), "slots 2 and 3 empty");
            Assert.That(s.BuiltIn.Length, Is.EqualTo(10), "built-in characters");
            Assert.That((s.BuiltIn[0].Name, s.BuiltIn[9].Name), Is.EqualTo(("GLORIANNA", "FHALKEN")), "first and last built-in character");
        }

        /// <summary>
        /// The game state blocks of the quick start (revenloft-re include/save_fmt.h): no quest flag set (so the welcome
        /// remark of story event 9999 shows), no effect counters, nothing held, no missiles; the raw ticks, the game clock
        /// behind them, and 14:00 as the time of day the view used before.
        /// </summary>
        [Test]
        public void QuickStartSaveHasTheGameState()
        {
            var s = QuickStart();
            Assert.That(s.HasGameState, Is.True, "game state read");
            Assert.That(s.QuestFlags, Is.EqualTo(new byte[0x20]), "quest flags");
            Assert.That((s.DetectUndead, s.DetectEnemies, s.SeeIllusions, s.DetectMagic), Is.EqualTo((0, 0, 0, 0)), "effect counters");
            Assert.That((s.Ticks, s.GameClock, s.TimeOfDay), Is.EqualTo((1899u, 1735, 0xE0000)), "(ticks, game clock, time of day)");
            Assert.That((s.HeldItem, s.HeldFlag, s.MissileCount), Is.EqualTo((-1, 0, 0)), "(held item, its flag, missiles)");
            Assert.That((s.Ambient, s.LightBoost), Is.EqualTo((0, 0)), "(ambient, boost)");
        }

        /// <summary>
        /// save_read takes the quick start over: position 4.5 / 4.5 as 16.16, facing 270, level 22 entered, story event
        /// 9999 pending, the clock and ticks, and the caster bits recomputed from the classes (fighter/mage: mage,
        /// fighter/cleric: priest, as saved). Step movement puts the party in the middle of its cell and snaps the facing.
        /// </summary>
        [Test]
        public void QuickStartFillsTheGameState()
        {
            var g = new GameState();
            DreamForge.Tests.World.TestWorld.RunClicking(g, g.ReadSave(QuickStart()));
            Assert.That((g.Level, g.PartyX, g.PartyY, g.Facing), Is.EqualTo((22, 0x48000, 0x48000, 270)), "(level, x, y, facing)");
            Assert.That((g.PendingStoryEvent, g.Clock.Ticks, g.Clock.GameClock, g.Clock.TimeOfDay >> 16), Is.EqualTo((9999, 1899u, 1735, 14)), "(story event, ticks, clock, hour)");
            Assert.That((g.Party[0].Caster, g.Party[1].Caster, g.Party[2].IsEmpty), Is.EqualTo((2, 1, true)), "caster bits, empty slot");
            Assert.That((g.ViewSpin, g.Clock.HourMark), Is.EqualTo((0, 1735)), "no level read, no spin; the hour counts from the clock");
        }

        /// <summary>
        /// A changed copy of the quick start: step movement puts the party in the middle of its cell and snaps 100 degrees
        /// to 90; the caster bits are recomputed, not taken; ambient and boost come from the end, kept within 0..10 and 0..8.
        /// </summary>
        [Test]
        public void ReadSaveAppliesTheGamesRules()
        {
            var b = File.ReadAllBytes(GameData.RequireSave(Strahd.Key));
            System.BitConverter.GetBytes(0x44000).CopyTo(b, Strahd.Saves.XAt);
            System.BitConverter.GetBytes(100).CopyTo(b, Strahd.Saves.AngleAt);
            int end = b.Length - Strahd.Saves.AmbientFromEnd;
            System.BitConverter.GetBytes(7).CopyTo(b, end);
            System.BitConverter.GetBytes(20).CopyTo(b, end + 4);
            var save = SaveGame.Parse(b, Strahd.Saves);
            Assert.That((save.Ambient, save.LightBoost), Is.EqualTo((7, 20)), "read from the end");
            save.Party[0].Caster = 0;
            save.Party[1].Caster = 0;
            var g = new GameState { StepMovement = true };
            DreamForge.Tests.World.TestWorld.RunClicking(g, g.ReadSave(save));
            Assert.That((g.PartyX, g.PartyY, g.Facing), Is.EqualTo((0x48000, 0x48000, 90)), "cell middle, quarter turn");
            Assert.That((g.Party[0].Caster, g.Party[1].Caster), Is.EqualTo((2, 1)), "caster bits from the classes");
            Assert.That((g.Ambient, g.LightBoost), Is.EqualTo((7, 8)), "boost kept within 0..8");
        }

        static int[] Capacities()
        {
            var c = new int[StrahdItems.Tables.Containers.Length];
            for (int t = 0; t < c.Length; t++) c[t] = StrahdItems.Tables.Containers[t].Capacity;
            return c;
        }

        /// <summary>
        /// The item blocks of the quick start (revenloft-re src/res/save_fmt.c, src/game/save/save.c): the container block
        /// between the game clock and the ambient light holds the program's 62 capacities exactly (2 x 438 + 62 = 938
        /// bytes); its contents and masks are the program's start (inventory_data.c), the charges the start of
        /// cmbtable.c (12 each), all four containers closed (-1). Written back the way block_code writes them, the
        /// values give the file's bytes again.
        /// </summary>
        [Test]
        public void QuickStartItemBlocksAreTheProgramsStartAndReadBackToTheBytes()
        {
            var bytes = File.ReadAllBytes(GameData.RequireSave(Strahd.Key));
            var s = SaveGame.Parse(bytes, Strahd.Saves);
            Assert.That(s.ContainerBlock.Length, Is.EqualTo(938), "container block between clock and ambient light");
            Assert.That(s.ReadContainers(Capacities()), Is.True, "the capacities fill the block");
            for (int t = 0; t < 62; t++)
            {
                Assert.That(s.ContainerSlots[t], Is.EqualTo(StrahdItems.Tables.Containers[t].StartSlots), $"type {t} contents");
                Assert.That(s.ContainerMasks[t], Is.EqualTo(StrahdItems.Tables.Containers[t].StartMask), $"type {t} mask");
            }
            Assert.That(s.ItemCharges, Is.EqualTo(Enumerable.Repeat(12, 15)), "charges");
            Assert.That(s.OpenContainers, Is.EqualTo(Enumerable.Repeat(-1, 16)), "open containers");

            var written = new List<byte>();
            for (int t = 0; t < 62; t++)
            {
                foreach (int v in s.ContainerSlots[t]) written.AddRange(System.BitConverter.GetBytes((short)v));
                written.Add((byte)s.ContainerMasks[t]);
            }
            Assert.That(written.ToArray(), Is.EqualTo(bytes.Skip(s.ContainersAt).Take(938).ToArray()), "containers written back");
            int ambientAt = bytes.Length - Strahd.Saves.AmbientFromEnd;
            Assert.That(s.ItemCharges.Select(v => (byte)v).ToArray(), Is.EqualTo(bytes.Skip(ambientAt + 8).Take(15).ToArray()), "charges written back");
            Assert.That(s.OpenContainers.Select(v => (byte)v).ToArray(), Is.EqualTo(bytes.Skip(bytes.Length - 16).ToArray()), "open containers written back");
        }

        /// <summary>
        /// save_read takes the item blocks over: a changed copy of the quick start puts item 0x3F into slot 1 of container
        /// type 0 with mask 2, spends a charge of slot 3 and opens member 1's container (kind 2, type 9, state 3, item
        /// 0x10C, stored as the signed byte 0x0C). Capacities that do not fill the block take nothing.
        /// </summary>
        [Test]
        public void ReadSaveTakesTheItemBlocks()
        {
            var b = File.ReadAllBytes(GameData.RequireSave(Strahd.Key));
            var first = SaveGame.Parse(b, Strahd.Saves);
            System.BitConverter.GetBytes((short)0x3F).CopyTo(b, first.ContainersAt + 2);
            b[first.ContainersAt + 8] = 2;
            int ambientAt = b.Length - Strahd.Saves.AmbientFromEnd;
            b[ambientAt + 8 + 3] = 11;
            int open = b.Length - 16 + 4;
            b[open] = 2; b[open + 1] = 9; b[open + 2] = 3; b[open + 3] = 0x0C;
            var g = new GameState();
            g.SetItemTables(StrahdItems.Tables);
            DreamForge.Tests.World.TestWorld.RunClicking(g, g.ReadSave(SaveGame.Parse(b, Strahd.Saves)));
            Assert.That((g.Containers[0].Slots[1], g.Containers[0].Mask), Is.EqualTo((0x3F, 2)), "container type 0");
            Assert.That(g.Containers[1].Slots, Is.EqualTo(StrahdItems.Tables.Containers[1].StartSlots), "type 1 as saved");
            Assert.That((g.ItemCharges[3], g.ItemCharges[4]), Is.EqualTo((11, 12)), "charges");
            var o = g.OpenContainers[1];
            Assert.That((o.Kind, o.Type, o.State, o.Item), Is.EqualTo((2, 9, 3, 0x0C)), "member 1's open container");
            Assert.That(g.OpenContainers[0].Kind, Is.EqualTo(-1), "member 0's closed");

            var odd = SaveGame.Parse(b, Strahd.Saves);
            Assert.That(odd.ReadContainers(new[] { 4, 8 }), Is.False, "two capacities don't fill the block");
            Assert.That(odd.HasContainers, Is.False);
        }

        /// <summary>B151: a missile count past the table rejects the file instead of reading past it.</summary>
        [Test]
        public void ADamagedMissileCountRejectsTheSave()
        {
            var b = new byte[9288];
            System.BitConverter.GetBytes(151).CopyTo(b, 0x997);
            var e = Assert.Throws<InvalidDataException>(() => SaveGame.Parse(b, Strahd.Saves));
            Assert.That(e.Message, Does.Contain("151 flying missiles"));
            System.BitConverter.GetBytes(150).CopyTo(b, 0x997);
            Assert.That(Assert.Throws<InvalidDataException>(() => SaveGame.Parse(b, Strahd.Saves)).Message, Does.Contain("reach into the end"),
                        "150 missiles reach into the block found from the end of a file of the quick start's size (review N24)");
            var longer = new byte[9288 + 150 * 0x16];
            System.BitConverter.GetBytes(150).CopyTo(longer, 0x997);
            Assert.That(SaveGame.Parse(longer, Strahd.Saves).MissileCount, Is.EqualTo(150), "a full table read where the file has room for it");
            System.BitConverter.GetBytes(2).CopyTo(b, 0x997);
            Assert.That(SaveGame.Parse(b, Strahd.Saves).MissileCount, Is.EqualTo(2), "two missiles read");
        }

        /// <summary>
        /// Portrait = INIT entry 2 (336) + 23 per sex + face (hud_draw_party_panels): RES1 372 and 337. The T lists
        /// start three entries earlier than in M: EHLIANNA is an elf fighter/mage, female.
        /// </summary>
        [Test]
        public void PortraitsAndNamesWithTheGamesText()
        {
            var s = QuickStart();
            var t = TextFile.Open(GameData.Require(Strahd.Key, "T"));
            var l = Strahd.Text;
            Assert.That(CharacterText.PortraitResEntry(s.Party[0], l), Is.EqualTo(372), "member 0 portrait");
            Assert.That(CharacterText.PortraitResEntry(s.Party[1], l), Is.EqualTo(337), "member 1 portrait");
            var e = s.Party[0];
            Assert.That(CharacterText.Name(t, l.Race, l.RaceCount, e.Race), Is.EqualTo("ELF"), "race");
            Assert.That(CharacterText.Name(t, l.Class, l.ClassCount, e.ClassIds[0]), Is.EqualTo("FIGHTER"), "first class");
            Assert.That(CharacterText.Name(t, l.Class, l.ClassCount, e.ClassIds[1]), Is.EqualTo("MAGE"), "second class");
            Assert.That(CharacterText.Name(t, l.Sex, l.SexCount, e.Sex), Is.EqualTo("FEMALE"), "sex");
        }
    }
}
