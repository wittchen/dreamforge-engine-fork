// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession: the quick-start SAVE01/SAVE.DAT read with the game's SaveLayout, and the portraits and T names
// of its party with the game's CharacterTextLayout. Expected values come from the block list of revenloft-re
// (include/save_fmt.h, src/res/save_fmt.c, include/records.h; commit 10017b3), counted against the shipped save.
using DreamForge.Formats;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StrahdSaveTests
    {
        static readonly GameProfile Strahd = StrahdsPossession.Profile;

        static SaveGame QuickStart() => SaveGame.Open(GameData.RequireSave(Strahd.Key), Strahd.Saves);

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
