// SPDX-License-Identifier: GPL-3.0-only
// Guard for M: SAVE01/SAVE.DAT read without a SaveLayout (the defaults) gives what the reader gave before games had
// layouts. Values read with that reader on the shipped quick-start save.
using DreamForge.Formats;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class SaveGameTests
    {
        [Test]
        public void MenzoQuickStartReadsAsBefore()
        {
            var s = SaveGame.Open(GameData.RequireSave("menzo"));
            Assert.That(s.Length, Is.EqualTo(27959), "length");
            Assert.That(s.Title, Is.EqualTo("QUICK START  [ELF FIGHTER/MAGE - HUMAN CLERIC]"), "title");
            Assert.That((s.Level, s.X, s.Y, s.Angle), Is.EqualTo((1, 6.5, 4.5, 180)), "(level, x, y, angle)");

            var d = s.Party[1];
            Assert.That((d.Name, d.Portrait, d.Sex, d.HitPoints, d.MaxHitPoints, d.Thac0), Is.EqualTo(("DULCINEAO", 18, 1, 17, 17, 15)), "member 1");
            Assert.That(CharacterText.PortraitResEntry(d), Is.EqualTo(786), "member 1 portrait");
            var a = s.Party[2];
            Assert.That((a.Name, a.Portrait, a.Sex, a.HitPoints, a.MaxHitPoints, a.Thac0), Is.EqualTo(("ALDICOW", 10, 0, 20, 20, 16)), "member 2");
            Assert.That(CharacterText.PortraitResEntry(a), Is.EqualTo(730), "member 2 portrait");

            Assert.That((s.Party[0].IsEmpty, s.Party[3].IsEmpty), Is.EqualTo((true, true)), "slots 0 and 3 empty");
            Assert.That(s.BuiltIn[0].Name, Is.EqualTo("BALDASSAR"), "first built-in character");
        }
    }
}
