// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the pictures of figures, fixtures and items in the view: which picture a figure's state and the angle
// it is seen at give, how high it stands, and how the light spreads.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoDrawList
    {
        /// <summary>
        /// The placement of M's pictures: a canvas of 192 rows as large as a wall row, its foot on the floor; what stands
        /// higher or lower is <see cref="DrawEntry.Raise"/>. Most fixtures and all items stand on row 128 of it, so theirs is -64.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0004b000, 0x0004fa30")]
        public static readonly SpriteLayout Sprites = new SpriteLayout
        {
            CanvasHeight = 192, PixelTexels = 1f, FootTexels = 0, TowardsCamera = 1f / 8f, Views = SpriteViewRule.Original,
            EmptyViewShowsNothing = true, Animate = true,
        };

        /// <summary>The least scale levels (size / 8) a floor item is clicked at (S: <see cref="DrawList.ClickMinScale"/>).</summary>
        [PortedFrom("menzo-code2", "0x00036d34")]
        public const int ItemClickMinScale = 0x2A;

        /// <summary>The fixture types drawn in two layers.</summary>
        [PortedFrom("menzo-code2", "0x00039400")]
        static readonly int[] TwoLayers = { 0x5a, 0x5b, 0x7d, 0x7e, 0x7f, 0x80, 0x9a, 0x9b, 0xdd };

        /// <summary>The hostile types that have all their views; the others show view 3 for views 2 and 4 (table at 0x78bf4).</summary>
        static readonly int[] AllViews = { 0, 5, 6, 7, 14, 15, 16, 18, 21, 22, 24, 25, 26 };

        /// <summary>The first type that is not hostile by nature; the type that shows one view; the type whose picture is any RES3 number.</summary>
        const int HostileBelow = 0x20, OneView = 0x11, AnyPicture = 0x26;

        /// <summary>The picture of a dead figure lying there (RES3), whatever it was.</summary>
        const int DeadPicture = 3;

        /// <summary>The type drawn sunk, and how deep; the lower layer of a two-layer fixture sinks and the upper one stands above it by.</summary>
        const int SunkType = 0xD, SunkBy = 0x20, LowerLayerSinks = 0x2B, UpperLayerLift = 0xBF;

        /// <summary>A fixture type with this height offset hangs from the ceiling: its height is the object's own.</summary>
        const int Hangs = 0xBF;
        /// <summary>How deep the canvas of a lying item is sunk; one in flight is not.</summary>
        const int ItemSinks = 0x40;

        /// <summary>Sets the game's numbers and rules of the draw list in <paramref name="t"/>.</summary>
        [PortedFrom("menzo-code2", "0x0004ad70, 0x00039388, 0x0004a420")]
        public static DrawTables Numbers(DrawTables t)
        {
            t.FigurePicture = FigurePicture;
            t.ViewForAngle = ViewForAngle;
            t.RaiseOf = RaiseOf;
            t.LightByDistance = true;
            t.TwoLayerTypes = TwoLayers;
            t.UpperLift = UpperLayerLift;
            t.MissileLayers = MissileLayers;
            t.FlickeringMissiles = new[] { 0, 3, 4, 0x10, 0x19 };
            t.FlickerPicture = 10;
            t.FigureMark = FigureMark;
            t.StateMark = StateMark;
            t.Shadow = Shadow;
            return t;
        }

        /// <summary>
        /// The picture of figure <paramref name="m"/> before its view: standing or walking its frame (through its sequence)
        /// times its views; attacking the pictures after those, three each for the two attacks, then the dying ones. Only
        /// the first turns with the view. A dead figure lies there with one picture for all.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0004a808, 0x0004b000")]
        static (int Image, bool Turns) FigurePicture(DrawTables t, MonsterType type, PlacedObject m)
        {
            if (m.Dead) return (DeadPicture, false);
            int state = m.Walk?.State ?? 0, frame = m.Walk?.Frame ?? m.Frame, first = t.SpriteBase[(int)SpriteKind.Monster];
            int walking = type.Frames * type.Views;
            switch (state)
            {
                case 0:
                    int row = (m.Flags & SequenceBit) != 0 && type.Sequence != null && frame < type.Sequence.Length ? type.Sequence[frame] : frame;
                    int image = type.ImageBase + type.Views * row;
                    if (m.Type == AnyPicture && type.Views < 2) return (image, false);
                    return m.Type == OneView ? (image + first, false) : (image, true);
                case 1: return (type.ImageBase + walking + frame + first, false);
                case 2: return (type.ImageBase + walking + 3 + frame + first, false);
                default: return (type.ImageBase + walking + 6 + frame + first, false);
            }
        }

        // The effects that mark figures: evil made out (one's own picture over every hostile figure), and what is made out near by (a missile type's four pictures).
        const int MarksEvil = 0x22, EvilPicture = 0x18, NearMissile = 0x1a, NearCells = 5, MarkSinks = 0x40;
        static readonly int[] MarksNear = { 0x2b, 0x2c };
        /// <summary>The types beside the hostile ones that are made out near by.</summary>
        const int FirstNear = 0x5a, LastNear = 0x62, NearToo = 0x41;

        /// <summary>The mark over a living figure while a member's spell makes it out, its foot above the figure's head.</summary>
        [PortedFrom("menzo-code2", "0x0004b000, 0x0004a590, 0x00038d54")]
        [NotOriginal(NotOriginalKind.Addition, "one mark at a time, the near one before the other; the original drew both over each other")]
        static (int Image, int Lift, int Lighter) FigureMark(GameState g, PlacedObject m)
        {
            if (m.Dead) return (-1, 0, 0);
            var type = g.TypeNumbered(m.Type);
            int lift = Math.Max(1, type.Height - MarkSinks);
            int away = Math.Min(Math.Abs((m.Col >> 16) - (g.PartyX >> 16)), Math.Abs((m.Row >> 16) - (g.PartyY >> 16)));
            if (away < NearCells && (type.Hostile || m.Type >= FirstNear && m.Type <= LastNear || m.Type == NearToo) && Array.Exists(MarksNear, effect => MenzoHelm.Works(g, effect)))
                return (g.DrawTables.SpriteBase[(int)SpriteKind.Missile] + DrawScene.TypeIn(g.DrawTables.MissileTypes, NearMissile).ShapeBase + (int)(g.Clock.Ticks / MenzoMainLoop.FrameTicks & 3), lift, DrawList.MarkLight);
            return type.Hostile && MenzoHelm.Works(g, MarksEvil) ? (EvilPicture, lift, 0) : (-1, 0, 0);
        }

        /// <summary>The missile types whose pictures stand over a held and over a confused figure, how many there are and that each shows for one frame.</summary>
        const int HeldMissile = 0x13, ConfusedMissile = 0x14, StatePictures = 3;

        /// <summary>The mark over a living figure that is held or confused, at half its height.</summary>
        [PortedFrom("menzo-code2", "0x0004b000, 0x00033500")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 23.12.2026: one mark at a time, the held one before the other; the original drew both over each other")]
        static (int Image, int Lift) StateMark(GameState g, PlacedObject m)
        {
            int missile = (m.Flags & FigureWalk.HeldBit) != 0 ? HeldMissile : (m.Flags & FigureWalk.ImmobileBit) != 0 ? ConfusedMissile : -1;
            if (m.Dead || missile < 0) return (-1, 0);
            int picture = (int)(g.Clock.Ticks / MenzoMainLoop.FrameTicks % StatePictures);
            return (g.DrawTables.SpriteBase[(int)SpriteKind.Missile] + DrawScene.TypeIn(g.DrawTables.MissileTypes, missile).ShapeBase + picture, -g.TypeNumbered(m.Type).Height / 2);
        }

        /// <summary>The figure types whose shadow is not the widest one on the floor: the picture (RES3, from 0 on; 9 none) and how many rows it is sunk (table at 0x78bf4).</summary>
        static readonly Dictionary<int, (int Picture, int Sunk)> Shadows = new Dictionary<int, (int, int)>
        {
            [0x00] = (0, 6), [0x01] = (0, 6), [0x03] = (0, 6), [0x04] = (0, 22), [0x06] = (1, 6), [0x07] = (1, 8), [0x08] = (1, 10), [0x09] = (0, 5),
            [0x0a] = (1, 0), [0x0b] = (NoShadow, 0), [0x0c] = (0, 9), [0x0d] = (1, -35), [0x0e] = (NoShadow, 0), [0x0f] = (NoShadow, 0),
            [0x10] = (1, 1), [0x11] = (NoShadow, 0), [0x12] = (2, 2), [0x13] = (NoShadow, 0), [0x14] = (0, 6), [0x15] = (2, 0), [0x16] = (1, 4), [0x17] = (0, -12),
            [0x18] = (0, 6), [0x19] = (2, 0), [0x1a] = (2, 11), [0x1b] = (1, 4), [0x1c] = (1, 2), [0x1d] = (1, 2), [0x1e] = (2, 0), [0x1f] = (2, 2),
            [0x22] = (NoShadow, 0), [0x23] = (2, 5), [0x24] = (NoShadow, 0), [0x32] = (2, 6), [0x33] = (2, 5), [0x34] = (NoShadow, 0), [0x36] = (0, 6), [0x37] = (2, 4),
            [0x38] = (2, 3), [0x39] = (NoShadow, 0), [0x3a] = (0, 15), [0x3b] = (1, 15), [0x3d] = (1, 8), [0x3e] = (1, 8), [0x3f] = (0, 15), [0x40] = (1, 10),
            [0x41] = (1, 1), [0x46] = (2, 5), [0x49] = (1, 7), [0x4a] = (2, 6), [0x50] = (2, 8), [0x52] = (2, 11), [0x53] = (1, 5), [0x54] = (2, 5),
            [0x55] = (2, 5), [0x56] = (2, 5), [0x57] = (2, 5), [0x58] = (2, 5), [0x59] = (2, 5),
        };
        const int NoShadow = 9;

        /// <summary>The shadow under a living figure: on the floor, however high the figure is.</summary>
        [PortedFrom("menzo-code2", "0x0004af8c")]
        static (int Image, int Raise) Shadow(PlacedObject m)
        {
            Shadows.TryGetValue(m.Type, out var shadow);
            return m.Dead || shadow.Picture == NoShadow ? (-1, 0) : (shadow.Picture, -shadow.Sunk);
        }

        /// <summary>The row of the small mark an item or a potion puts on every hostile figure in view: the middle of the wall at its distance, and lower the higher the party is above a wall's height (on the floor by 0x14 of 0xc0).</summary>
        [PortedFrom("menzo-code2", "0x0004af18")]
        internal static int LabelRow(GameState g, int distance)
        {
            const int middle = 4 + 0x80, wall = 0xc0;
            int size = Math.Max(2, distance / 8 * 2);
            return middle - size + (g.PartyHeight * size + wall / 2) / wall;
        }

        /// <summary>A figure's flag word: it has a frame sequence.</summary>
        const int SequenceBit = 0x08000000;

        /// <summary>
        /// The view of an object of <paramref name="views"/> views at <paramref name="angle"/>: 2 and 4 views take the eighth
        /// of the circle modulo their number, the others even steps around it, rounded. A hostile figure without all its
        /// views shows its back (3) beside it as well (2, 4), and a two-layer fixture knows only its front and view 2.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0004a5d0, 0x00038c74")]
        static int ViewForAngle(SpriteKind kind, PlacedObject o, int views, int angle)
        {
            if (views < 2) return 0;
            int step = 360 / views;
            int view = views == 2 || views == 4 ? Wrap(angle + 0x16) / 45 & (views - 1) : Wrap(angle + step / 2) / step & 7;
            if (kind == SpriteKind.Monster && (view == 2 || view == 4) && !o.Dead && o.Type < HostileBelow && Array.IndexOf(AllViews, o.Type) < 0) return 3;
            if (kind == SpriteKind.Fixture && view != 0 && Array.IndexOf(TwoLayers, o.Type) >= 0) return 2;
            return view;
        }

        static int Wrap(int a) => (a % 360 + 360) % 360;

        /// <summary>The two missile types drawn over both wall rows: the first shows a picture of its own on a level of one, the second its flight.</summary>
        const int TallMissile = 0xC, TallFlight = 1;

        [PortedFrom("menzo-code2", "0x0004b000")]
        static (int Lower, int Upper, int Lift) MissileLayers(int type, bool twoRows)
        {
            const int row = 0xC0;
            if (type == TallMissile) return twoRows ? (2, 0, row) : (1, 0, 0);
            return type == TallFlight && twoRows ? (5, 3, row) : (0, 0, 0);
        }

        /// <summary>
        /// How far above the floor the object's canvas is drawn: its own height; a fixture its type's height offset more,
        /// but for one that hangs; a two-layer fixture by the offset alone, its lower layer sunk; a lying item sunk.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0004b000, 0x0002ce24")]
        static int RaiseOf(DrawTables t, SpriteKind kind, PlacedObject o)
        {
            switch (kind)
            {
                case SpriteKind.Monster: return o.Type == SunkType && !o.Dead ? o.Raise - SunkBy : o.Raise;
                case SpriteKind.Fixture:
                    int offset = DrawScene.TypeIn(t.FixtureTypes, o.Type).HeightOffset;
                    if (offset == Hangs) offset = 0;
                    return t.IsTwoLayerFixture(o.Type) ? offset - LowerLayerSinks : o.Raise + offset;
                case SpriteKind.FloorItem: return o.Flying ? o.Raise : o.Raise - ItemSinks;
                default: return o.Raise;
            }
        }
    }
}
