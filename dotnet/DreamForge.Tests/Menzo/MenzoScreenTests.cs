// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's play screen: every picture the layout names is there in every set, the strip's members stand where
// their click areas are, and the pointer's row and panel rules are the game's own.
using System.Linq;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Simulation;
using DreamForge.Tests.Items;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.Menzo
{
    public class MenzoScreenTests
    {
        /// <summary>The second writing runs over the first row by row and stands there whole at the end.</summary>
        [Test]
        public void TheSecondWritingRunsOverTheFirst()
        {
            var g = new GameState();
            var page = g.Screen.OpenPage();
            page.Fill(1);
            var next = new IndexedCanvas(page.Width, page.Height);
            next.Fill(2);
            bool Row(int row, short colour) => Enumerable.Range(0, page.Width).All(x => page.Px[row * page.Width + x] == colour);
            bool mixed = false;
            int ticks = 0;
            foreach (var _ in DocumentPage.RunOver(g, page, next))
            {
                ticks++;
                mixed |= Enumerable.Range(0, page.Height).Any(row => page.Px[row * page.Width] == 2 && page.Px[(row + 1) * page.Width - 1] == 1);
            }
            Assert.That((mixed, Enumerable.Range(0, page.Height).All(row => Row(row, 2))), Is.EqualTo((true, true)));
            Assert.That(ticks, Is.InRange(12, 40), "about a second");
        }

        static readonly PlayScreenLayout Layout = MenzoScreen.Layout;

        static SpriteSheet Sheet(int group, int entry)
        {
            var res = ResFile.Open(GameData.Require("menzo", "RES" + group));
            return SpriteSheet.Decode(res.ReadEntry(res.Entries[entry]));
        }

        static (int, int) Size(int group, int entry)
        {
            var p = Picture.Of(Sheet(group, entry));
            return (p.Width, p.Height);
        }

        /// <summary>The five sets have the same pictures at the same places; INIT gives the base of the first.</summary>
        [Test]
        public void EverySetHasThePictures()
        {
            var init = System.IO.File.ReadAllBytes(GameData.Require("menzo", "INIT"));
            Assert.That(Layout.Entry, Is.EqualTo((init[12] | init[13] << 8) + 1), "INIT entry 6");
            var s = Layout.Strip;
            for (int set = 0; set < 5; set++)
            {
                int step = set * Layout.SetStride;
                Assert.That(Size(2, Layout.Entry + step), Is.EqualTo((320, 400)), $"frame {set}");
                Assert.That(Size(2, Layout.Compass.Entry + step).Item2, Is.EqualTo(14), $"compass {set}");
                for (int m = 0; m < 4; m++) Assert.That(Size(2, s.BackgroundEntry + m + step), Is.EqualTo(Size(2, s.BackgroundEntry)), $"background {set}.{m}");
                for (int icon = 0; icon < 9; icon++) Assert.That(Size(2, s.CasterEntry + icon + step), Is.EqualTo(Size(2, s.CasterEntry)), $"icon {set}.{icon}");
                Assert.That(Size(2, s.EmptyEntry + step), Is.EqualTo(Size(2, s.EmptyEntry)), $"empty slot {set}");
            }
        }

        /// <summary>Each member's bar, hands and portrait are drawn in the member's own rows, and the click areas lie on them.</summary>
        [Test]
        public void TheMembersStandInTheirRows()
        {
            var party = Enumerable.Range(0, 4).Select(_ => ItemWorld.Member(ItemRules.ClassFighter)).ToArray();
            var canvas = PlayScreen.Compose(Layout, 3, Sheet, party, _ => -1);
            for (int m = 0; m < 4; m++)
            {
                var box = Layout.PortraitBoxes[m];
                Assert.That(Enumerable.Range(0, 80 * 4).All(i => canvas.Px[(box.Y + i / 4) * 320 + box.X + 44 + i % 4] == Layout.Strip.BarColour), Is.True, $"bar {m}");
                foreach (var (x, y, action) in new[] { (box.X, box.Y, ScreenAction.Portrait), (box.X + 47, box.Y + 79, ScreenAction.Portrait),
                                                       (box.X, box.Y - 36, ScreenAction.Hand), (box.X + 16, box.Y - 36, ScreenAction.Caster), (box.X + 47, box.Y - 5, ScreenAction.Hand) })
                {
                    var area = Layout.Controls.AreaAt(x, y);
                    Assert.That((area.Action, area.Member), Is.EqualTo((action, m)), $"({x}, {y})");
                }
            }
        }

        /// <summary>The icon of each caster kind; both kinds of books together have the fifth (DF-E244).</summary>
        [Test]
        public void CasterIconsByKind() =>
            Assert.That(Layout.Strip.CasterIcons.Take(20), Is.EqualTo(new[] { -1, 1, 0, 4, 3, -1, -1, -1, 2, 6, 5, 8, 7, 7, 7, 8, 2, 6, 5, 8 }));

        /// <summary>The pointer's top row opens no menu here, and a held panel button keeps the pointer in this game's panel.</summary>
        [Test]
        public void ThePointerFollowsTheGamesControls()
        {
            var g = TestWorld.New();
            g.Controls = Layout.Controls;
            g.Input.PointerMode = 1;
            g.Input.PointerShown = true;
            Mouse.OnPointer(g, 0, 100, 0);
            Assert.That(g.MenuRequest, Is.EqualTo(0));

            Mouse.OnPointer(g, 1, 150, 300);
            g.Input.MovePanelActive = 1;
            Mouse.OnPointer(g, 1, 0, 399);
            Assert.That((g.Input.PointerCol, g.Input.PointerRow), Is.EqualTo((136, 365)));
        }
    }
}
