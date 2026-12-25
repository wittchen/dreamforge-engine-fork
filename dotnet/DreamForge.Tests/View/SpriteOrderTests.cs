// SPDX-License-Identifier: GPL-3.0-only
// The order of the sprites as cards in Unity's depth (Simulation/View/SpriteOrder.cs) against the draw list's, the original's.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Simulation;
using NUnit.Framework;

namespace DreamForge.Tests.View
{
    public class SpriteOrderTests
    {
        const int WallScale = 179200, Focal = 175;      // the three games' SINTAB

        /// <summary>
        /// Figures, fixtures, items and missiles crowded on a few cells, several on the same point, seen from all sides:
        /// of two in each other's way the nearer card is the one the original draws later.
        /// </summary>
        [Test]
        public void TheNearerCardIsTheOneTheOriginalDrawsLater()
        {
            var r = new Random(5);
            int samePoint = 0, wrongByDepth = 0;
            for (int view = 0; view < 200; view++)
            {
                var kinds = Enumerable.Range(0, 4).Select(_ => new List<PlacedObject>()).ToArray();
                for (int i = 0; i < 40; i++)
                    kinds[r.Next(4)].Add(new PlacedObject { Col = 20 * 65536 + r.Next(12) * 0x4000, Row = 20 * 65536 + r.Next(12) * 0x4000 + r.Next(3) * 0x200 });
                double angle = view * Math.PI / 100, sin = Math.Sin(angle), cos = Math.Cos(angle), away = 2 + r.Next(7);
                int eyeX = (int)((21.5 + away * sin) * 65536), eyeY = (int)((21.5 - away * cos) * 65536);
                var camera = new ViewCamera(eyeX, eyeY, Trig(sin), Trig(cos), 0x80, Focal, WallScale);
                var list = new DrawList();
                list.Build(new DrawScene
                {
                    Monsters = kinds[0], Fixtures = kinds[1], FloorItems = kinds[2], Missiles = kinds[3], MissileCount = kinds[3].Count,
                    InView = _ => true, Project = camera.Project,
                });

                var order = new SpriteOrder();
                (double Depth, double Across) Seen(PlacedObject o)
                {
                    double x = (o.Col - eyeX) / 65536.0, y = (o.Row - eyeY) / 65536.0;
                    return (y * cos - x * sin, y * sin + x * cos);
                }
                for (int kind = 3; kind >= 0; kind--)       // the cards come in no order
                    for (int i = 0; i < kinds[kind].Count; i++)
                        order.Add((SpriteKind)kind, i, Seen(kinds[kind][i]).Depth, Seen(kinds[kind][i]).Across, WallScale, list);
                order.Sort();

                for (int a = 0; a < list.Count; a++)
                    for (int b = 0; b < list.Count; b++)
                    {
                        if (list[a].Order >= list[b].Order) continue;
                        PlacedObject first = kinds[(int)list[a].Kind][list[a].Index], later = kinds[(int)list[b].Kind][list[b].Index];
                        if (Math.Abs(Seen(first).Across - Seen(later).Across) >= 1) continue;
                        if (first.Col == later.Col && first.Row == later.Row) samePoint++;
                        else if (Seen(first).Depth < Seen(later).Depth) wrongByDepth++;
                        double firstCard = Seen(first).Depth - order.NearerOf(list[a].Kind, list[a].Index), laterCard = Seen(later).Depth - order.NearerOf(list[b].Kind, list[b].Index);
                        Assert.That(firstCard - laterCard, Is.GreaterThan(SpriteOrder.Step * 0.99),
                                    $"view {view}: {list[a].Kind} {list[a].Index} (size {list[a].Distance}) before {list[b].Kind} {list[b].Index} (size {list[b].Distance})");
                    }
            }
            Assert.That((samePoint > 100, wrongByDepth > 100), Is.EqualTo((true, true)), $"both cases met: {samePoint} pairs on one point, {wrongByDepth} whose depth alone says otherwise");
        }

        /// <summary>
        /// Far away one size spans more than a third of a cell. A thing just before a crowd of the next smaller size is
        /// before all of it, also when the last of the crowd stands well behind the others.
        /// </summary>
        [Test]
        public void AThingBeforeAFarCrowdIsBeforeAllOfIt()
        {
            double at = 16;
            while (SpriteOrder.Size(at + 0.001, WallScale) == SpriteOrder.Size(16, WallScale)) at += 0.001;
            var order = new SpriteOrder();
            var depths = new[] { at + 0.001, at + 0.001, at + 0.3, at };
            for (int i = 0; i < 4; i++) order.Add(SpriteKind.Monster, i, depths[i], 0, WallScale, null);
            order.Sort();
            double Card(int i) => depths[i] - order.NearerOf(SpriteKind.Monster, i);
            Assert.That(Enumerable.Range(0, 3).Select(i => Card(i) - Card(3)), Is.All.GreaterThan(SpriteOrder.Step * 0.99));
        }

        /// <summary>A row of things beside each other, as deep as each other, stays where it is: a card set nearer could show before a wall.</summary>
        [Test]
        public void ThingsNotInEachOthersWayStay()
        {
            var order = new SpriteOrder();
            for (int i = 0; i < 10; i++) order.Add(SpriteKind.Fixture, i, 3, i * 2, WallScale, null);
            order.Add(SpriteKind.FloorItem, 0, 2.9, 0, WallScale, null);
            order.Sort();
            Assert.That(Enumerable.Range(0, 10).Select(i => order.NearerOf(SpriteKind.Fixture, i)).Append(order.NearerOf(SpriteKind.FloorItem, 0)), Is.All.Zero);
        }

        /// <summary>A sine as SINTAB holds it: sign and 16 bits.</summary>
        static int Trig(double v) => (int)Math.Min(0xffff, Math.Round(Math.Abs(v) * 65536)) | (v < 0 ? int.MinValue : 0);
    }
}
