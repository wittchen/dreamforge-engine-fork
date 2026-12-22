// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's own layouts of INIT, NPCS.DAT and T, checked on its data. Each of them was M's by default before; a field
// read at M's place would give a plausible but wrong value without any error. Ignored without the game's data.
using System;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class StoneProphetDataTests
    {
        static readonly GameProfile P = StoneProphet.Profile;

        [Test]
        public void InitReadsToTheLevelPictureSets()
        {
            var init = GameInit.Open(GameData.Require(P.Key, "INIT"), P.Init);
            Assert.That(init.Warnings, Is.Empty);
            Assert.That(init.LevelPictureSets, Has.Length.EqualTo(55));
            // The four picture sets M has as well; anything larger is read from the wrong place.
            Assert.That(init.LevelPictureSets.Max(), Is.LessThanOrEqualTo(4));
            Assert.That(init.ObjectTypes.Select(t => t.BlockRadius).Distinct(), Is.EquivalentTo(new[] { 1, 20000 }));
        }

        [Test]
        public void NpcTypesReadWithTheirOwnExperienceField()
        {
            var types = NpcTypes.Open(GameData.Require(P.Key, "NPCS.DAT"), P.NpcTypes);
            var all = Enumerable.Range(0, types.Count).Select(i => types[i]).ToArray();
            // The byte behind the experience belongs to something else: read with it, a type would give over 300,000.
            Assert.That(all.Max(t => t.Xp), Is.EqualTo(16000));
            Assert.That(all.Where(t => t.HasSequence).Select(t => t.Frames), Is.All.LessThanOrEqualTo(NpcTypeLayout.SequenceLength));
            // An attack is a count of dice with sides, or none: a shifted field would mix the two.
            Assert.That(all.Where(t => (t.AttackCount == 0) != (t.AttackSides == 0)), Is.Empty);
        }

        [Test]
        public void NamesAndPortraitsLieWhereTheLayoutSays()
        {
            var own = TextFile.Open(GameData.Require(P.Key, "T"));
            var m = TextFile.Open(GameData.Require(Menzoberranzan.Profile.Key, "T"));
            var mText = Menzoberranzan.Profile.Text ?? new CharacterTextLayout();
            var t = P.Text;
            void Same(int at, int mAt, int count, string list)
            {
                for (int i = 0; i < count; i++) Assert.That(own[at + i], Is.Not.Null.And.EqualTo(m[mAt + i]), $"{list} {i}");
            }
            Same(t.Race, mText.Race, 6, "race both games have");
            Same(t.Class, mText.Class, t.ClassCount, "class");
            Same(t.Sex, mText.Sex, t.SexCount, "sex");
            Same(t.Alignment, mText.Alignment, t.AlignmentCount, "alignment");
            Same(t.AbilityLabels, mText.AbilityLabels, 6, "ability label");
            Same(t.ArmourClassLabel, mText.ArmourClassLabel, 1, "armour class label");
            Same(t.HitPointsLabel, mText.HitPointsLabel, 1, "hit points label");
            Same(t.TotalXpLabel, mText.TotalXpLabel, 1, "experience label");

            byte[] init = File.ReadAllBytes(GameData.Require(P.Key, "INIT"));
            Assert.That(BitConverter.ToInt16(init, 10), Is.EqualTo(t.PortraitEntry), "the first portrait, as INIT gives it");
        }

        [Test]
        public void TheShippedSaveIsTheProgramsNewGame()
        {
            // The save lies in the installed folder, INIT on the disc: found by the program, not by GameData.RequireSave.
            string folder = Path.GetDirectoryName(GameData.Require(P.Key, P.ProgramFile));
            string path = Path.Combine(folder, "SAVE01", "SAVE.DAT");
            if (!File.Exists(path)) Assert.Ignore("SAVE01/SAVE.DAT is not beside the game's program.");
            byte[] b = File.ReadAllBytes(path);
            var save = SaveGame.Parse(b, P.Saves);
            // Where, which way and when the program's own new game starts (0x3dd04).
            Assert.That((save.Level, save.X, save.Y, save.Angle, save.TimeOfDay >> 16), Is.EqualTo((0x29, 232.5, 27.5, 45, 7)));
            Assert.That(save.HeldItem, Is.EqualTo(-1));
            var members = save.Party.Where(c => (c.Status & 0x8000) == 0).ToArray();
            Assert.That(members, Has.Length.EqualTo(2));
            Assert.That(members.Select(c => c.HitPoints), Is.EqualTo(members.Select(c => c.MaxHitPoints)).And.All.GreaterThan(0));
            Assert.That(members.Select(c => (int)c.Race), Is.All.InRange(0, P.Text.RaceCount - 1));
            Assert.That(members.Select(c => c.Effects), Is.All.Zero);
        }
    }
}
