// SPDX-License-Identifier: GPL-3.0-only
// The pictures the presentation shows for figures and missiles: the draw list's entry when the object is in it (the
// original's picture for the scene), else the same rules with the true direction from the eye, without the random
// numbers the list draws, for what the original never draws but a free camera can see (mouse look turned away, the
// view from above, beyond the list's limits).
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>What the presentation draws for one figure or missile: its pictures and the scale they are drawn at.</summary>
    public struct SpritePicture
    {
        /// <summary>The RES3 picture; -1 for none.</summary>
        public int Image;
        /// <summary>The upper layer (drawn <see cref="UpperLift"/> higher, or with <see cref="SpriteFrames.UpperLayerCut"/> where that is 0), the glow drawn over it; -1 none.</summary>
        public int UpperImage, HaloImage;
        /// <summary>How much higher than the picture the glow stands (below 0 lower); the shadow under it (-1 none) and how far above the floor its canvas is (<see cref="DrawEntry.HaloLift"/>, <see cref="DrawEntry.ShadowImage"/>).</summary>
        public int HaloLift, ShadowImage, ShadowRaise;
        /// <summary>
        /// The size of its pictures against an ordinary sprite's at the same distance: 1, smaller for the two-layer
        /// figure (view_draw_sprites: (distance x 0x78 + 0x6c) / 0xd8).
        /// </summary>
        public double Scale;
        /// <summary>How far above the floor the foot of the canvas is, the upper layer above the lower one, and the light on them (<see cref="DrawEntry.Raise"/>, <see cref="DrawEntry.UpperLift"/>, <see cref="DrawEntry.Light"/>).</summary>
        public int Raise, UpperLift, Light;
        /// <summary>The upper layer is a mark (<see cref="DrawEntry.Marked"/>).</summary>
        public bool Marked;
        /// <summary>Taken from the draw list.</summary>
        public bool FromList;
    }

    public static class SightPictures
    {
        /// <summary>
        /// The direction from (<paramref name="fromX"/>, <paramref name="fromY"/>) to (<paramref name="toX"/>,
        /// <paramref name="toY"/>) (16.16) in whole degrees 0-359, counted as the party's facing counts: 0 towards y+1,
        /// 90 towards x-1 (the ray cast's eye stands at x + sin, y - cos of the facing behind the party).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the true direction for objects the original's list does not hold; the list's own angle takes (middle - column) / 8 off the facing")]
        public static int Direction(int fromX, int fromY, int toX, int toY)
        {
            double dx = (double)toX - fromX, dy = (double)toY - fromY;
            if (dx == 0 && dy == 0) return 0;
            double a = Math.Atan2(-dx, dy) * (180.0 / Math.PI);
            int d = (int)Math.Round(a);
            return ((d % 360) + 360) % 360;
        }

        /// <summary>
        /// Figure <paramref name="index"/> of <paramref name="g"/>'s level: the list's entry when it holds the figure,
        /// else its picture seen from (<paramref name="eyeX"/>, <paramref name="eyeY"/>) by the list's rules, a hit figure
        /// with its first hit picture. Image -1 for an absent figure.
        /// </summary>
        public static SpritePicture Figure(GameState g, int index, int eyeX, int eyeY) => Figure(g, g.DrawList, index, eyeX, eyeY);

        /// <summary><see cref="Figure(GameState, int, int, int)"/> with the draw list <paramref name="list"/> (null: none).</summary>
        [NotOriginal(NotOriginalKind.Addition, "a figure the draw list does not hold, which the original never draws: the list's rules seen from the camera, a hit figure with its first hit picture")]
        public static SpritePicture Figure(GameState g, DrawList list, int index, int eyeX, int eyeY)
        {
            var none = new SpritePicture { Image = -1, UpperImage = -1, HaloImage = -1, ShadowImage = -1, Scale = 1 };
            var t = g.DrawTables;
            var monsters = g.Here?.Monsters;
            if (t == null || monsters == null || index < 0 || index >= monsters.Count || monsters[index].Absent
                || t.Hidden != null && t.Hidden(monsters[index])) return none;
            int j = list != null ? list.Find(SpriteKind.Monster, index) : -1;
            if (j >= 0) return FromEntry(list[j]);
            var m = monsters[index];
            var type = m.Type >= 0 && m.Type < g.MonsterTypes.Length && g.MonsterTypes[m.Type] != null ? g.MonsterTypes[m.Type] : MonsterType.None;
            var (image, turns) = t.FigurePicture != null ? t.FigurePicture(t, type, m) : (DrawList.FigureImage(t, type, m, 0), m.State != 3);
            if (turns) image += SpriteFrames.AddForAngle(t, SpriteKind.Monster, m.Type, m, Angle(eyeX, eyeY, m), type.Views);
            if (t.SeenAs != null) image += t.SeenAs(m, g.Rays.SeesInvisible);
            var p = new SpritePicture { Image = (ushort)image, UpperImage = -1, HaloImage = -1, ShadowImage = -1, Scale = 1, Raise = t.RaiseOf?.Invoke(t, SpriteKind.Monster, m) ?? 0 };
            if (m.Type == t.TwoLayerFigure)
            {
                p.UpperImage = p.Image + DrawList.TwoLayerFigureUpper;
                p.Scale = (double)DrawList.TwoLayerScaleNum / DrawList.TwoLayerScaleDen;
            }
            if (t.FigureMark != null) (p.UpperImage, p.UpperLift, p.Light) = t.FigureMark(g, m);
            p.Marked = t.FigureMark != null;
            if ((m.Flags & PlacedObject.GlowBit) != 0 && t.FigureGlow != null) (p.HaloImage, p.HaloLift) = t.FigureGlow(g, m);
            else if ((m.Flags & PlacedObject.GlowBit) != 0 && t.GlowPicture >= 0) p.HaloImage = t.SpriteBase[(int)SpriteKind.Missile] + t.GlowPicture;
            if (t.StateMark != null) (p.HaloImage, p.HaloLift) = t.StateMark(g, m);
            if (t.Shadow != null) (p.ShadowImage, p.ShadowRaise) = t.Shadow(m);
            if (t.Unseen != null && t.Unseen(m, g.Rays.SeesInvisible)) p.Image = -1;
            return p;
        }

        /// <summary>
        /// Missile <paramref name="index"/>: the list's entry when it holds it, else its frame's picture seen from
        /// (<paramref name="eyeX"/>, <paramref name="eyeY"/>), without the flicker. Image -1 past the missiles.
        /// </summary>
        public static SpritePicture Missile(GameState g, int index, int eyeX, int eyeY) => Missile(g, g.DrawList, index, eyeX, eyeY);

        /// <summary><see cref="Missile(GameState, int, int, int)"/> with the draw list <paramref name="list"/> (null: none).</summary>
        [NotOriginal(NotOriginalKind.Addition, "a missile the draw list does not hold, which the original never draws: its frame seen from the camera, without the flicker")]
        public static SpritePicture Missile(GameState g, DrawList list, int index, int eyeX, int eyeY)
        {
            var none = new SpritePicture { Image = -1, UpperImage = -1, HaloImage = -1, ShadowImage = -1, Scale = 1 };
            var t = g.DrawTables;
            if (t == null || index < 0 || index >= Math.Min(g.MissileCount, g.Missiles.Count)) return none;
            int j = list != null ? list.Find(SpriteKind.Missile, index) : -1;
            if (j >= 0) return FromEntry(list[j]);
            var m = g.Missiles[index];
            var type = DrawScene.TypeIn(t.MissileTypes, m.Type);
            int image = type.Views * m.Frame + type.ShapeBase + SpriteFrames.AddForAngle(t, SpriteKind.Missile, m.Type, m, Angle(eyeX, eyeY, m), type.Views);
            image = (ushort)image;
            int upper = DrawList.UpperMissile(t, m.Type, g.Here != null && LevelTextures.Rows(g.Here.Data.Header) == 2, ref image, out int lift);
            return new SpritePicture { Image = image, UpperImage = upper, UpperLift = lift, HaloImage = -1, ShadowImage = -1, Scale = 1, Raise = t.RaiseOf?.Invoke(t, SpriteKind.Missile, m) ?? 0 };
        }

        /// <summary>
        /// Fixture or floor item <paramref name="index"/> of <paramref name="g"/>'s level: the list's entry when it holds it,
        /// else its picture seen from (<paramref name="eyeX"/>, <paramref name="eyeY"/>) by the list's rules; a piece of a
        /// group is then seen on its own. Image -1 past the objects.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "an object the draw list does not hold, which the original never draws: the list's rules seen from the camera")]
        public static SpritePicture Placed(GameState g, SpriteKind kind, int index, int eyeX, int eyeY)
        {
            var p = new SpritePicture { Image = -1, UpperImage = -1, HaloImage = -1, ShadowImage = -1, Scale = 1 };
            var t = g.DrawTables;
            var objects = kind == SpriteKind.Fixture ? g.Here?.Fixtures : g.Here?.FloorItems;
            if (t == null || objects == null || index < 0 || index >= objects.Count) return p;
            int j = g.DrawList.Find(kind, index);
            if (j >= 0) return FromEntry(g.DrawList[j]);
            var o = objects[index];
            var type = DrawScene.TypeIn(kind == SpriteKind.Fixture ? t.FixtureTypes : t.ItemTypes, o.Type);
            p.Image = (ushort)(type.Views * o.Frame + type.ShapeBase + SpriteFrames.AddForAngle(t, kind, o.Type, o, Angle(eyeX, eyeY, o), type.Views));
            if (kind == SpriteKind.Fixture && t.IsTwoLayerFixture(o.Type)) p.UpperImage = DrawList.UpperPicture(t, ref p.Image, out p.UpperLift);
            p.Raise = t.RaiseOf?.Invoke(t, kind, o) ?? 0;
            return p;
        }

        /// <summary>A draw list entry's pictures and scale.</summary>
        public static SpritePicture FromEntry(in DrawEntry e) => new SpritePicture
        {
            Image = e.Image,
            UpperImage = e.UpperImage,
            HaloImage = e.HaloImage,
            HaloLift = e.HaloLift,
            ShadowImage = e.ShadowImage,
            ShadowRaise = e.ShadowRaise,
            Scale = e.Distance > 0 && e.Size != e.Distance ? (double)e.Size / e.Distance : 1,
            Raise = e.Raise,
            UpperLift = e.UpperLift,
            Light = e.Light,
            Marked = e.Marked,
            FromList = true,
        };

        // The list's angle with the true direction: from the eye to the object, minus 180, plus 45 per step of its facing.
        static int Angle(int eyeX, int eyeY, PlacedObject o) => Direction(eyeX, eyeY, o.Col, o.Row) - 0xb4 + SpriteFrames.Turn(o);
    }
}
