// SPDX-License-Identifier: GPL-3.0-only
// Writing a save without the game's data: the party record field by field (revenloft-re src/res/record_fmt.c,
// fmt_member_encode), SAVE.DAT with 0, 1 and 150 missiles (tests/game/save/t_save4.c: one record of 0x16 bytes more per
// missile), the name block (B150), a container type without a slot list (B1080) and an open container's item (DF-E4).
// The quick start's round trip: StrahdSaveWriteTests.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.State
{
    public class SaveGamesTests
    {
        static readonly SaveLayout L = StrahdsPossession.Profile.Saves;

        static Character Zeroed(SaveLayout layout) => Character.Parse(new byte[layout.RecordSize], 0, layout);

        // A state with Strahd's layouts and item tables, four members and ten templates of zeros: enough to be saved.
        static GameState Bare() => Bare(StrahdsPossession.Profile);

        // The same with another game's layouts and tables.
        static GameState Bare(GameProfile game)
        {
            var g = new GameState { SaveLayout = game.Saves, LevelLayout = game.Levels, SaveScreen = game.World.SaveScreen, Numbers = game.World.Numbers ?? new WorldNumbers() };
            g.SetItemTables(game.World.Items);
            for (int m = 0; m < GameState.PartySize; m++) g.Party[m] = Zeroed(game.Saves);
            g.NpcTemplates = Enumerable.Range(0, game.Saves.BuiltIns).Select(_ => Zeroed(game.Saves)).ToArray();
            return g;
        }

        // Every field Character.Parse reads, by name: a field the writer forgets keeps the record's old value here.
        static (string, object)[] Fields(Character c) => new (string, object)[]
        {
            ("name", c.Name), ("status", c.Status), ("portrait", c.Portrait), ("sex", c.Sex), ("race", c.Race), ("alignment", c.Alignment),
            ("ac", c.BaseArmourClass), ("hp", c.HitPoints), ("hp max", c.MaxHitPoints), ("classes", c.ClassIds), ("levels", c.Levels),
            ("xp", c.Experience), ("base abilities", c.BaseAbility), ("abilities", c.Ability), ("base exc. strength", c.BaseExceptionalStrength),
            ("exc. strength", c.ExceptionalStrength), ("items", c.Items), ("thac0", c.Thac0), ("caster", c.Caster), ("temp hp", c.TempHitPoints),
            ("absorb extra", c.AbsorbExtra), ("hand cooldown", c.HandCooldown), ("armour absorb", c.ArmourAbsorb), ("strength boost", c.StrengthBoost),
            ("dex boost", c.DexBoost), ("identified", c.Identified), ("effects", c.Effects), ("effect timers", c.EffectTimer),
            ("hand ready", c.HandReady), ("last damage", c.LastDamage), ("item strength", c.ItemStrengthSaved), ("giant strength", c.GiantStrengthSaved),
            ("item effects", c.ItemEffects), ("item timers", c.ItemTimer), ("strength drain", c.StrengthDrainTick), ("mage spells", c.MageSpells),
            ("priest spells", c.PriestSpells), ("level shown", c.SpellLevelShown), ("first shown", c.SpellFirstShown), ("stoneskin", c.StoneskinCount),
        };

        /// <summary>
        /// Risk 2 of the stage: every typed field changed, written and read again comes back changed, at its place; the bytes
        /// no field names (the age, +0x11b, +0x1f6 on) come from the record as read; a name of 16 letters fills its bytes
        /// without a zero, a shorter one gets its zero and keeps the bytes behind it.
        /// </summary>
        [Test]
        public void EveryFieldOfARecordIsWrittenAtItsPlace()
        {
            var raw = new byte[L.RecordSize];
            for (int i = 0; i < raw.Length; i++) raw[i] = (byte)(i * 7 + 3);
            var c = Character.Parse(raw, 0, L);
            c.Name = "SIXTEEN LETTERS!";
            c.Status = 0x4101; c.Portrait = -3; c.Sex = 1; c.Race = 4; c.Alignment = 5; c.BaseArmourClass = -2;
            c.HitPoints = -7; c.MaxHitPoints = 300; c.ClassIds = new[] { 2, -1, 4 }; c.Levels = new[] { 9, 0, 12 };
            c.Experience = new uint[] { 123456, 0, 4000000000 };
            for (int i = 0; i < Character.Abilities; i++) { c.BaseAbility[i] = 3 + i; c.Ability[i] = 18 - i; }
            c.BaseExceptionalStrength = 55; c.ExceptionalStrength = 99;
            for (int i = 0; i < Character.ItemSlots; i++) c.Items[i] = i * 31 - 1;
            c.Thac0 = 17; c.Caster = 6; c.TempHitPoints = 11; c.AbsorbExtra = 12; c.HandCooldown = new[] { 13, 14 };
            c.ArmourAbsorb = 15; c.StrengthBoost = 16; c.DexBoost = 17; c.Identified = 0x1FFFFF; c.Effects = 0x2000001;
            for (int i = 0; i < c.EffectTimer.Length; i++) c.EffectTimer[i] = 1000 + i;
            c.HandReady = new[] { 21, 22, 23 }; c.LastDamage = new[] { 24, 25, 26 }; c.ItemStrengthSaved = new[] { 27, 28 };
            c.GiantStrengthSaved = 29; c.ItemEffects = 0x1FF;
            for (int i = 0; i < c.ItemTimer.Length; i++) c.ItemTimer[i] = 2000 + i;
            c.StrengthDrainTick = 30;
            for (int i = 0; i < c.MageSpells.Length; i++) { c.MageSpells[i] = (byte)(i ^ 0x5A); c.PriestSpells[i] = (byte)(i ^ 0xA5); }
            c.SpellLevelShown = -1; c.SpellFirstShown = 200; c.StoneskinCount = 33;
            var expected = Fields(c);

            var b = c.Encode(L);
            var back = Character.Parse(b, 0, L);
            var got = Fields(back);
            for (int i = 0; i < expected.Length; i++) Assert.That(got[i].Item2, Is.EqualTo(expected[i].Item2), expected[i].Item1);
            foreach (var (from, to) in new[] { (0x18, 0x1A), (0x11B, 0x123), (0x1F6, L.RecordSize) })
                Assert.That(b.Skip(from).Take(to - from), Is.EqualTo(raw.Skip(from).Take(to - from)), $"bytes 0x{from:x} to 0x{to:x} as read");

            c.Name = "ABC";
            b = c.Encode(L);
            Assert.That((b[3], b[4], b[15]), Is.EqualTo(((byte)0, raw[4], raw[15])), "a short name: its zero, then the bytes as read");
        }

        /// <summary>
        /// SAVE.DAT is 9288 bytes with no missile and one record of 0x16 bytes longer per missile (t_save4.c write.1/.2: 0,
        /// 1, 150); the missiles read back as written; 151 missiles do not fit the game's table, so the save fails and the
        /// slot stays as it was.
        /// </summary>
        [Test]
        public void TheSaveGrowsByOneRecordPerMissile()
        {
            foreach (int n in new[] { 0, 1, 150 })
            {
                var g = Bare();
                for (int i = 0; i < n; i++) g.Missiles.Add(new PlacedObject { Row = i << 16, Col = 3 << 16, Type = 2, Timer = (short)i, StateBits = 0x8001 });
                g.MissileCount = n;
                var b = SaveGames.Collect(g, "MISSILES").ToBytes();
                Assert.That(b.Length, Is.EqualTo(9288 + n * PlacedObject.Size), $"{n} missiles: length");
                var s = SaveGame.Parse(b, L);
                Assert.That(s.MissileCount, Is.EqualTo(n), $"{n} missiles: count");
                if (n > 0)
                {
                    var last = PlacedObject.Parse(s.Missiles, (n - 1) * PlacedObject.Size);
                    Assert.That((last.Row, last.Timer, last.StateBits), Is.EqualTo(((n - 1) << 16, n - 1, 0x8001)), $"{n} missiles: the last");
                }
                Assert.That(SaveGame.Parse(b, L).ToBytes(), Is.EqualTo(b), $"{n} missiles: read and written again");
            }

            var full = Bare();
            for (int i = 0; i < 151; i++) full.Missiles.Add(new PlacedObject());
            full.MissileCount = 151;
            var store = new MemorySaveStore();
            Assert.That(SaveGames.Save(full, store, 2, "TOO MANY"), Is.False, "151 missiles");
            Assert.That(store.Exists(2), Is.False, "the slot stays empty");
        }

        /// <summary>
        /// B150: behind the name's zero the block holds zeros, also when the file read held other bytes there, and a name of
        /// more than 49 characters is cut to 49 with its zero. B1080: a container type without a slot list writes zeros.
        /// DF-E4: an open container keeps its item's low byte.
        /// </summary>
        [Test]
        public void TheNameBlockContainersAndOpenContainersAreWrittenAsTheGameReadsThem()
        {
            var g = Bare();
            g.Containers[5].Slots = System.Array.Empty<int>();
            g.OpenContainers[1] = new OpenContainer { Kind = 1, Type = 2, State = 0, Item = 0x1A3 };
            var b = SaveGames.Collect(g, "NAME").ToBytes();
            b[20] = 0x58;
            var s = SaveGame.Parse(b, L);
            var again = s.ToBytes();
            Assert.That(again.Take(SaveGame.TitleSize).Skip(4), Is.All.EqualTo(0), "zeros behind the name (B150)");
            Assert.That(s.Title, Is.EqualTo("NAME"));

            var capacities = StrahdItems.Tables.Containers.Select(c => c.Capacity).ToArray();
            Assert.That(s.ReadContainers(capacities), Is.True);
            Assert.That(s.ContainerSlots[5], Is.EqualTo(new int[capacities[5]]), "type 5 without its list: zeros (B1080)");
            Assert.That(s.OpenContainers.Skip(4).Take(4), Is.EqualTo(new[] { 1, 2, 0, unchecked((sbyte)0xA3) }), "member 1's open container, the item's low byte (DF-E4)");

            var longName = new string('X', 60);
            var c = SaveGame.Parse(SaveGames.Collect(g, longName).ToBytes(), L);
            Assert.That(c.Title, Is.EqualTo(new string('X', SaveGame.TitleChars)), "49 characters");
        }

        /// <summary>
        /// The title's load of a slot without its level (the shipped start save of M and P), with the game's LEVELS.DAT gone
        /// since the start: what the file threw comes out, for the notice that names it (SimulationHost.BrokeOff); before,
        /// the title came again without a word. In play the same slot leaves the game as it was: SaveEntriesTests.AReaderThatThrowsLeavesTheGame.
        /// </summary>
        [TestCase("strahd")]
        [TestCase("menzo")]
        [TestCase("prophet")]
        public void TheTitlesLoadSaysThatTheGamesLevelsAreGone(string game)
        {
            var g = Bare(GameProfile.All.First(p => p.Key == game));
            g.Level = 3;
            g.SaveStore = new MemorySaveStore();
            g.SaveStore.ReplaceSlot(1, new Dictionary<string, byte[]> { [SaveGames.SaveFile] = SaveGames.Collect(g, "START").ToBytes() });
            g.LevelSource = _ => throw new FileNotFoundException("Could not find file 'LEVELS.DAT'.");
            var loaded = new Out<int>();
            var runner = new SequenceRunner(GameLoad.Run(g, loaded), g);
            runner.Advance(0, null);
            (g.Input.PointerRow, g.Input.PointerCol, g.Input.Buttons) = (g.SaveScreen.FirstRow + 2, g.SaveScreen.ButtonCol + 4, 1);
            var e = Assert.Throws<IOException>(() =>
            {
                for (int k = 0; k < 100; k++, g.Input.Buttons = 0) runner.Advance(1, null);
            });
            Assert.That((e.Message.Contains("Could not find file 'LEVELS.DAT'"), g.Level), Is.EqualTo((true, 3)));
        }
    }
}
