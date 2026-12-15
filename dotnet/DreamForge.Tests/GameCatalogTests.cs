// SPDX-License-Identifier: GPL-3.0-only
// Smoke test of the game list's profiles (GameProfile.All), and Strahd's title picture from the user's files.
using System.Collections.Generic;
using System.Linq;
using DreamForge.Games;
using NUnit.Framework;

namespace DreamForge.Tests
{
    public class GameCatalogTests
    {
        [Test]
        public void EveryGameIsListedOnceWithItsValues()
        {
            var all = GameProfile.All;
            Assert.That(all.Select(p => p.Key), Is.EqualTo(new[] { "strahd", "menzo", "prophet" }));
            foreach (var p in all)
            {
                Assert.That(GameProfile.ForKey(p.Key), Is.SameAs(p), p.Key);
                Assert.That(p.Title, Is.Not.Empty, p.Key);
                Assert.That(p.LevelCount, Is.GreaterThan(0), p.Key);
            }
        }

        [Test]
        public void StrahdsTitlePictureIsAFullScreen()
        {
            GameData.Require("strahd", "RES0");
            byte[] rgba = StrahdsPossession.Profile.TitlePicture.Read("strahd", out int w, out int h, out string error);
            Assert.That(error, Is.Null);
            Assert.That((w, h), Is.EqualTo((320, 400)));
            Assert.That(rgba.Length, Is.EqualTo(320 * 400 * 4));
            Assert.That(Enumerable.Range(0, w * h).Select(i => rgba[i * 4] | rgba[i * 4 + 1] << 8 | rgba[i * 4 + 2] << 16).Distinct().Count(),
                        Is.GreaterThan(16), "a picture, not a filled area");
            // Size and colours let another full-screen picture or another palette through; the golden doesn't.
            var p = StrahdsPossession.Profile.TitlePicture;
            GameData.MatchGoldens("strahd title picture", new Dictionary<string, string>
            {
                [$"RES{p.Group} {p.Entry} palette {p.Palette}"] = GameData.Hash(rgba),
            });
        }
    }
}
