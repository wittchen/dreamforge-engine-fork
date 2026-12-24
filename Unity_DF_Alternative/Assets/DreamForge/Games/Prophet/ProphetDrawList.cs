// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the pictures of figures, fixtures, items and missiles in the view. The addresses are the original
// program's (prophet-code2).
using System;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetDrawList
    {
        /// <summary>Sets the game's numbers and rules of the draw list in <paramref name="t"/>.</summary>
        [PortedFrom("prophet-code2", "0x00057a00, 0x000577d4, 0x00056e84")]
        public static DrawTables Numbers(DrawTables t)
        {
            t.FigurePicture = FigurePicture;
            t.ViewForAngle = ViewForAngle;
            t.RaiseOf = RaiseOf;
            t.LightByDistance = true;
            t.TwoLayerTypes = Array.Empty<int>();
            t.MissileLayers = MissileLayers;
            t.FlickeringMissiles = new[] { 0, 3, 4, 0xc, 0x18, 0x19 };
            t.FlickerPicture = 10;
            t.ShadeIsLight = true;
            t.Hidden = m => !m.Dead && (m.Flags & ProphetFigures.HiddenBit) != 0;
            t.Unseen = Unseen;
            t.SeeThrough = SeeThrough;
            t.SeenAs = (m, seesHidden) => seesHidden && !m.Dead && Animal(m.Type) && (m.Flags & ProphetFigures.InvisibleBit) != 0 ? TrueShape : 0;
            t.FigureMark = FigureMark;
            t.FigureGlow = FigureGlow;
            t.MorePoses = (kind, o) => kind == SpriteKind.Monster ? ProphetFigures.MorePoses(o.Type) : kind == SpriteKind.Fixture ? ProphetClicks.MorePoses(o.Type)
                                     : kind == SpriteKind.Missile ? ProphetSpellCasts.MorePoses(o.Type) : Array.Empty<(int, int)>();
            return t;
        }

        const int SequenceBit = 0x08000000;

        /// <summary>The picture of a dead figure lying there (RES3), whatever it was.</summary>
        const int DeadPicture = 0;

        /// <summary>The picture of a figure before its view: walking, attacking in two ways, hurt and dying, and changing its shape, which is a picture of the first ones.</summary>
        [PortedFrom("prophet-code2", "0x000571dc")]
        static (int Image, bool Turns) FigurePicture(DrawTables t, MonsterType type, PlacedObject m)
        {
            if (m.Dead) return (DeadPicture, false);
            int state = m.Walk?.State ?? 0, frame = m.Walk?.Frame ?? m.Frame, first = t.SpriteBase[(int)SpriteKind.Monster];
            int still = type.ImageBase + first, walking = type.Frames * type.Views;
            switch (state)
            {
                case 1: return (still + walking + frame, false);
                case 2: return (still + walking + 3 + frame, false);
                case 3:
                case 4: return (still + walking + 6 + frame, false);
                case 5:
                case 6: return (still + frame, false);
                default:
                    int row = (m.Flags & SequenceBit) != 0 && type.Sequence != null && frame < type.Sequence.Length ? type.Sequence[frame] : frame;
                    return (type.ImageBase + type.Views * row, true);
            }
        }

        /// <summary>The hostile types drawn with a back seen from one side only; the fixtures that know only a front and view 2.</summary>
        static readonly int[] OneBack = { 5, 6, 8, 0xd, 0x14 }, FrontOrSide = { 0x93, 0x97, 0x9c, 0x9e };
        const int LastHostile = 0x20;

        /// <summary>The view of an object of <paramref name="views"/> views at <paramref name="angle"/>. Only a few enemies are ever seen from behind.</summary>
        [PortedFrom("prophet-code2", "0x00056f98")]
        static int ViewForAngle(SpriteKind kind, PlacedObject o, int views, int angle)
        {
            if (views < 2) return 0;
            int step = 360 / views;
            int view = views == 2 || views == 4 ? Wrap(angle + 0x16) / 45 & (views - 1) : Wrap(angle + step / 2) / step & 7;
            if (kind == SpriteKind.Fixture && view != 0 && Array.IndexOf(FrontOrSide, o.Type) >= 0) return 2;
            if (kind != SpriteKind.Monster || o.Dead) return view;
            if (o.Type >= 1 && o.Type <= LastHostile && (o.Flags & ProphetFigures.PeacefulBit) == 0 && Array.IndexOf(OneBack, o.Type) >= 0)
                return view == 2 || view == 4 ? 3 : view;
            return view == 2 ? 1 : view == 3 ? 0 : view == 4 ? 5 : view;
        }

        static int Wrap(int a) => (a % 360 + 360) % 360;

        /// <summary>The missile drawn over both wall rows.</summary>
        [PortedFrom("prophet-code2", "0x00057a00")]
        static (int Lower, int Upper, int Lift) MissileLayers(int type, bool twoRows) => type == 1 && twoRows ? (6, 3, 0xc0) : (0, 0, 0);

        const int TallFigure = 0x13, WallRow = 0xc0, SunkBy = 0x20, ItemSinks = 0x40, Hangs = 0xbf, WispLift = 0x100;

        /// <summary>
        /// The desert's obelisks, and the rows below their foot: empty where a face is seen straight on, the near corner where
        /// two are seen. Both pictures go down by as much, so the obelisk keeps its height when the party walks round it.
        /// </summary>
        static readonly int[] Obelisks = { 0xcb, 0xcc, 0xcd, 0xce, 0xcf, 0xd0, 0xd1, 0xd4 };
        const int ObeliskFoot = 0x10;

        /// <summary>How far above the floor the object's canvas is drawn.</summary>
        [PortedFrom("prophet-code2", "0x00057a00")]
        [OriginalBug("DF-E735", "a face of one of the desert's sixteen obelisks, seen straight on, ends 16 rows above its canvas' foot, and nothing took that back, so the obelisk hung in the air (the fork's find)",
                     "the owner, 24.12.2026: fixed - they stand on the sand", "0x00057a00")]
        static int RaiseOf(DrawTables t, SpriteKind kind, PlacedObject o)
        {
            switch (kind)
            {
                case SpriteKind.Monster:
                    if (o.Dead) return o.Raise;
                    return o.Type == TallFigure ? o.Raise + WallRow : (o.Flags & ProphetFigures.SmallBit) != 0 ? o.Raise - SunkBy : o.Raise;
                case SpriteKind.Fixture:
                    if (o.Type == 0x52 || o.Type == 0x53) return o.Raise + WallRow;
                    int offset = DrawScene.TypeIn(t.FixtureTypes, o.Type).HeightOffset;
                    if (offset == Hangs) offset = 0;
                    if (Array.IndexOf(Obelisks, o.Type) >= 0) offset -= ObeliskFoot;      // DF-E735
                    return Array.IndexOf(FrontOrSide, o.Type) >= 0 ? offset : o.Raise + offset;
                case SpriteKind.FloorItem: return o.Flying ? o.Raise : o.Raise - ItemSinks;
                default: return o.Type == ProphetMissiles.Wisp ? o.Raise + WispLift : o.Raise;
            }
        }

        /// <summary>The pictures over what the party senses: evil and undead (RES3).</summary>
        const int EvilPicture = 1, UndeadPicture = 2;
        /// <summary>How many pictures on an animal's true shape is; the missile type whose pictures are the glow of a held figure.</summary>
        const int TrueShape = 3, GlowMissile = 0x12;

        /// <summary>The picture over a living figure that a member's spell makes out, its foot above the figure's head.</summary>
        [PortedFrom("prophet-code2", "0x00057a00")]
        [NotOriginal(NotOriginalKind.Addition, "one at a time, the undead's before the evil's; the original drew both over each other")]
        static (int Image, int Lift, int Lighter) FigureMark(GameState g, PlacedObject m)
        {
            const int sinks = 0x40;
            if (m.Dead) return (-1, 0, 0);
            var type = g.TypeNumbered(m.Type);
            int lift = Math.Max(1, type.Height - sinks);
            if (g.DetectUndead != 0 && (type.Abilities & ProphetFigures.UndeadAbility) != 0 && (type.Resistance & DrawList.NoLabel) == 0 && ProphetFigures.Hostile(g, m))
                return (UndeadPicture, lift, 0);
            return ProphetFigures.Hostile(g, m) && MemberEffects.Works(g, ProphetSpellCasts.EvilEffect) ? (EvilPicture, lift, 0) : (-1, 0, 0);
        }

        /// <summary>The glow over a held figure: a picture after the other, at the middle of the figure.</summary>
        [PortedFrom("prophet-code2", "0x00057a00")]
        static (int Image, int Lift) FigureGlow(GameState g, PlacedObject m)
        {
            if (m.Dead) return (-1, 0);
            var glow = DrawScene.TypeIn(g.DrawTables.MissileTypes, GlowMissile);
            int frame = glow.Frames > 1 ? (int)(g.Clock.Ticks / ProphetMainLoop.FrameTicks % (uint)glow.Frames) : 0;
            return (g.DrawTables.SpriteBase[(int)SpriteKind.Missile] + glow.ShapeBase + frame, -(g.TypeNumbered(m.Type).Height / 2));
        }

        static bool Animal(int type) => type >= 0x62 && type <= 0x6b;

        /// <summary>A figure invisible to a party that does not see such things; the animals of the desert are seen as they are.</summary>
        [PortedFrom("prophet-code2", "0x00057a00")]
        static bool Unseen(PlacedObject m, bool sees) => !m.Dead && (m.Flags & ProphetFigures.InvisibleBit) != 0 && !sees && !Animal(m.Type);

        [PortedFrom("prophet-code2", "0x00057a00")]
        static bool SeeThrough(SpriteKind kind, PlacedObject o) =>
            kind == SpriteKind.Monster ? !o.Dead && (o.Type == 8 || o.Type == 0x17 || o.Type == 0x36 || (o.Flags & ProphetFigures.InvisibleBit) != 0 && !Animal(o.Type))
            : kind == SpriteKind.Missile && (o.Type == 5 || o.Type == 7 || o.Type == ProphetMissiles.Wisp);
    }
}
