// SPDX-License-Identifier: GPL-3.0-only
// The pictures the presentation shows for figures: the draw list's entry, and outside the list the same rules with the
// true direction from the eye (SightPictures), on the real quick start.
using DreamForge.Simulation;
using DreamForge.Tests.World;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class SightPicturesTests
    {
        static (GameState g, int assassin) QuickStart()
        {
            var g = TestWorld.QuickStart();
            return (g, g.Here.Monsters.FindIndex(m => m.Type == 9));
        }

        static void Build(GameState g)
        {
            RayCast.Cast(g);
            RayCast.ApplyViewCells(g);
            g.DrawList.Build(DrawScene.Of(g, g.DrawTables));
        }

        static SpritePicture Listed(GameState g, int i) => SightPictures.Figure(g, i, g.Rays.Camera.OriginX, g.Rays.Camera.OriginY);
        static SpritePicture Unlisted(GameState g, int i) => SightPictures.Figure(g, new DrawList(), i, g.Rays.Camera.OriginX, g.Rays.Camera.OriginY);

        [Test]
        public void AFigureInTheListShowsItsEntry()
        {
            var (g, a) = QuickStart();
            Build(g);
            var e = g.DrawList[g.DrawList.Find(SpriteKind.Monster, a)];
            var p = Listed(g, a);
            Assert.That((p.FromList, p.Image, p.UpperImage, p.HaloImage, p.Scale), Is.EqualTo((true, e.Image, -1, -1, 1.0)));
        }

        [Test]
        public void OutsideTheListTheTrueDirectionGivesTheListsView([Values(0, 1, 2, 3, 4, 5, 6, 7)] int face,
                                                                    [Values(0, 1)] int aside)
        {
            var (g, a) = QuickStart();
            var m = g.Here.Monsters[a];
            m.Face = face;
            if (aside == 1)
            {
                // two cells nearer and one to the side of the party's view, still in sight
                m.Row -= 0x20000;
                m.Col -= 0x10000;
                m.Cell = (m.Row >> 16) * g.Here.Data.Width + (m.Col >> 16);
            }
            Build(g);
            Assume.That(g.DrawList.Find(SpriteKind.Monster, a), Is.GreaterThanOrEqualTo(0), "the figure is in sight");
            Assert.That(Unlisted(g, a).Image, Is.EqualTo(Listed(g, a).Image), $"face {face}");
        }

        [Test]
        public void TheTwoLayerFigureOutsideTheListHasItsUpperLayerAndScale()
        {
            var (g, a) = QuickStart();
            g.Here.Monsters[a].Type = g.DrawTables.TwoLayerFigure;
            Build(g);
            var listed = Listed(g, a);
            var p = Unlisted(g, a);
            Assert.That((p.Image, p.UpperImage), Is.EqualTo((listed.Image, listed.Image + DrawList.TwoLayerFigureUpper)));
            Assert.That(p.Scale, Is.EqualTo(listed.Scale).Within(0.02), "the list's size against its distance");
            Assert.That(p.Scale, Is.LessThan(0.6));
        }

        [TestCase(0, 1, 0)]
        [TestCase(-1, 0, 90)]
        [TestCase(0, -1, 180)]
        [TestCase(1, 0, 270)]
        [TestCase(-1, 1, 45)]
        public void TheDirectionCountsAsTheFacing(int dx, int dy, int degrees) =>
            Assert.That(SightPictures.Direction(5 << 16, 5 << 16, (5 + dx) << 16, (5 + dy) << 16), Is.EqualTo(degrees));

        [Test]
        public void AnAbsentFigureShowsNothing()
        {
            var (g, a) = QuickStart();
            g.Here.Monsters[a].Absent = true;
            Assert.That(Unlisted(g, a).Image, Is.EqualTo(-1));
        }
    }
}
