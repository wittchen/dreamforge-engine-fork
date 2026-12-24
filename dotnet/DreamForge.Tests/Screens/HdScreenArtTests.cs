// SPDX-License-Identifier: GPL-3.0-only
// The colours the screens' pictures are exported in (Games.HdScreenArt, docs/hd-textures.md, "Exporting all of it").
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.Screens
{
    public class HdScreenArtTests
    {
        static ColorsFile Colors(GameProfile p) => ColorsFile.Open(GameData.Require(p.Key, "COLORS"));
        static HdScreenArt Of(GameProfile p) => new HdScreenArt(p, Colors(p), name => File.ReadAllBytes(GameData.Require(p.Key, name)));

        static IEnumerable<TestCaseData> Shown()
        {
            TestCaseData Case(GameProfile p, string what, int palette, int group, params int[] entries) =>
                new TestCaseData(p, palette, group, entries).SetName($"{{m}}({p.Key}, {what})");
            var s = StrahdsPossession.Profile;
            var m = Menzoberranzan.Profile;
            var r = StoneProphet.Profile;
            yield return Case(s, "priest's book", 10, 0, 63, 64, 89);
            yield return Case(s, "mage's book", 11, 0, 65, 66, 90);
            yield return Case(s, "first cards", 14, 0, 93, 94, 95);
            yield return Case(s, "last card", 9, 0, 96);
            yield return Case(s, "title", 12, 0, 97, 98, 101, 102, 105);
            yield return Case(s, "credits", 13, 0, 116, 117);
            yield return Case(s, "creation", 8, 7, 0, 61);
            yield return Case(s, "play screen", 4, 0, 28, 35, 55);
            yield return Case(s, "over the play screen", 0, 0, 62, 67, 88, 91, 106);
            yield return Case(m, "title", 24, 0, 11, 12, 13, 14);
            yield return Case(m, "priest's book", 5, 0, 59, 60, 85);
            yield return Case(m, "mage's book", 6, 0, 61, 62, 86);
            yield return Case(m, "world map", 25, 0, 174);
            yield return Case(m, "over the play screen", 9, 0, 15, 58, 63, 84, 87, 173);
            yield return Case(m, "character screen", 9, 2, 0, 90, 95);
            yield return Case(r, "title", 3, 0, 12, 13, 14);
            yield return Case(r, "priest's book", 0, 0, 60, 61, 86);
            yield return Case(r, "mage's book", 1, 0, 62, 63);
            yield return Case(r, "creation", 2, 7, 0, 61);
            yield return Case(r, "conversation", 19, 2, 40);
            yield return Case(r, "over the play screen", 4, 0, 15, 59, 64, 87, 173);
            yield return Case(r, "character screen", 4, 2, 0, 39, 41, 93);
        }

        [TestCaseSource(nameof(Shown))]
        public void APictureHasThePaletteOfItsScreen(GameProfile p, int palette, int group, int[] entries)
        {
            var art = Of(p);
            Assert.That(entries.Select(e => art.PaletteSet(group, e)), Is.All.EqualTo(palette));
            var colours = Colors(p).Get(palette).Rgb;
            Assert.That(entries.Select(e => art.Colours(group, e).Rgb), Is.All.EqualTo(colours));
        }

        /// <summary>Menzoberranzan's creation has no palette of COLORS: its pictures show in the colours its first film brings.</summary>
        [Test]
        public void MenzoberranzansCreationHasItsFilmsColours()
        {
            var p = Menzoberranzan.Profile;
            GameData.Require(p.Key, "RES10");       // the films lie beside it
            var art = new HdScreenArt(p, Colors(p), name => File.ReadAllBytes(FilmFiles.Resolve(p.Key, name, null, out _)));
            var creation = art.Colours(7, 1).Rgb;
            var colors = Colors(p);
            Assert.That(Enumerable.Range(0, colors.Count).Select(k => colors.Get(k).Rgb), Has.None.EqualTo(creation));
            Assert.That(new[] { 0, 2 }.Select(e => art.Colours(7, e).Rgb), Is.All.EqualTo(creation));
            Assert.That(art.Colours(2, 1).Rgb, Is.EqualTo(colors.Get(9).Rgb));
        }

        /// <summary>
        /// Stone Prophet's conversations each have a palette: all but one show the screen's picture in the colours of the file.
        /// </summary>
        [Test]
        public void OneFileDoesForTheConversationsScreen()
        {
            var p = StoneProphet.Profile;
            var colors = Colors(p);
            var res = ResFile.Open(GameData.Require(p.Key, "RES2"));
            int entry = p.World.Dialogue.BackgroundPicture;
            var used = SpriteSheet.Decode(res.ReadEntry(res.Entries[entry])).Pixels.Distinct().ToList();
            var file = Of(p).Colours(2, entry);
            var rules = ProphetConversations.Rules();
            var g = GameWorld.Create(p, LevelsFile.Open(GameData.Require(p.Key, "LEVELS.DAT")), name => File.ReadAllBytes(GameData.Require(p.Key, name)));
            Assert.That(Enumerable.Range(1, 0x23).Where(id => !rules.OverView(id) && used.Any(k => Enumerable.Range(3 * k, 3).Any(i => colors.Get(rules.PaletteOf(g, id)).Rgb[i] != file.Rgb[i]))),
                        Is.EqualTo(new[] { 9 }));
        }
    }
}
