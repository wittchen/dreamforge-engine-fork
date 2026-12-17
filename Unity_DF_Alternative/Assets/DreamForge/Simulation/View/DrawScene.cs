// SPDX-License-Identifier: GPL-3.0-only
// What the draw list reads, as the original's sprite pass reads it through its scene description (revenloft-re
// src/engine/view/sprites.c, g_view_scene): the figures, fixtures, floor items and missiles of the level, their type
// tables, the map's "in view" marks, the fog limit, the camera's projection and the random generator. DrawScene.Of takes
// them from the game state; tests fill a scene by hand (docs/architecture.md, "Simulation", View).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>The kinds of a draw list entry (sprites.c: 0 monster, 1 fixture, 2 floor item, 3 missile).</summary>
    public enum SpriteKind { Monster = 0, Fixture = 1, FloorItem = 2, Missile = 3 }

    /// <summary>
    /// Projects the world point (<paramref name="row"/>, <paramref name="col"/>, 16.16 cells) into the view: its screen
    /// column (left as it was when the point is not in front) and its size, 0 when it is behind or too near.
    /// </summary>
    public delegate void SpriteProjector(int row, int col, ref int column, out int size);

    /// <summary>
    /// The tables of the sprite pass that come from the game's files and program and do not change while it runs: the
    /// first picture of each kind (g_view_sprite_base, INIT entries 3 to 6), the fixture, floor item and missile types,
    /// the two-layer fixture types, and the figure types and pictures the original's code treats on their own.
    /// </summary>
    public sealed class DrawTables
    {
        /// <summary>The first RES3 picture of each <see cref="SpriteKind"/> (g_view_sprite_base[kind]).</summary>
        public readonly int[] SpriteBase = new int[4];
        /// <summary>Fixture, floor item and missile types by number: shape base, views (direction frames), light.</summary>
        public ObjectType[] FixtureTypes = Array.Empty<ObjectType>(), ItemTypes = Array.Empty<ObjectType>(), MissileTypes = Array.Empty<ObjectType>();
        /// <summary>The fixture types drawn in two layers (fixture_type_is_two_layer); none when first > last.</summary>
        public int TwoLayerFirst = 0, TwoLayerLast = -1;
        /// <summary>The figure type drawn in two layers with its own frames (type 8 in the original's code); -1 none.</summary>
        public int TwoLayerFigure = -1;
        /// <summary>The fluttering figure type whose picture row is its mode (type 0x51 in the original's code); -1 none.</summary>
        public int ModeRowFigure = -1;
        /// <summary>The figure type whose attack pictures do not turn with the view (type 0x21 in the original's code); -1 none.</summary>
        public int FixedAttackFigure = -1;
        /// <summary>The missile types that flicker (the flames: 0, 3, 4 and 7 in the original's code).</summary>
        public int[] FlickeringMissiles = Array.Empty<int>();
        /// <summary>The glow drawn over a glowing figure, counted from the missiles' first picture (0x41 in the original's code); -1 none.</summary>
        public int GlowPicture = -1;

        public bool IsTwoLayerFixture(int type) => type >= TwoLayerFirst && type <= TwoLayerLast;

        /// <summary>
        /// The tables from the game's files: the pictures' bases and the fixture types (INIT), the item types (OBJECTS.DAT),
        /// the missile types and their base, and the two-layer fixtures of <paramref name="layout"/>. The figure types and
        /// pictures the program treats on their own are the game's to set.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/gamedata.c", "g_view_sprite_base")]
        public static DrawTables From(GameInit init, SpriteLayout layout, ItemTypes items, ObjectType[] missileTypes, int missileBase)
        {
            var t = new DrawTables
            {
                FixtureTypes = init.ObjectTypes,
                MissileTypes = missileTypes ?? Array.Empty<ObjectType>(),
                TwoLayerFirst = layout?.TwoLayerFirst ?? 0,
                TwoLayerLast = layout?.TwoLayerLast ?? -1,
            };
            t.SpriteBase[(int)SpriteKind.Monster] = init.NpcShapeBase;
            t.SpriteBase[(int)SpriteKind.Fixture] = init.ObjectShapeBase;
            t.SpriteBase[(int)SpriteKind.FloorItem] = init.ItemShapeBase;
            t.SpriteBase[(int)SpriteKind.Missile] = Math.Max(0, missileBase);
            if (items != null)
            {
                t.ItemTypes = new ObjectType[items.Count];
                for (int i = 0; i < items.Count; i++)
                    t.ItemTypes[i] = new ObjectType { Index = i, ShapeBase = items[i].ShapeBase, Views = items[i].Views, Light = items[i].Light };
            }
            return t;
        }
    }

    /// <summary>One scene's input to the draw list (the original's g_view_scene while the sprite pass runs).</summary>
    public sealed class DrawScene
    {
        public DrawTables Tables = new DrawTables();
        public IReadOnlyList<PlacedObject> Monsters = Array.Empty<PlacedObject>(), Fixtures = Array.Empty<PlacedObject>(),
                                           FloorItems = Array.Empty<PlacedObject>(), Missiles = Array.Empty<PlacedObject>();
        /// <summary>The missiles in flight (gvr->missile_count).</summary>
        public int MissileCount;
        /// <summary>The figure types by number.</summary>
        public MonsterType[] MonsterTypes = Array.Empty<MonsterType>();
        /// <summary>The fixture each of the ten fixture groups takes its facing from (g_view_group_fixture), -1 none.</summary>
        public int[] GroupFixture = { -1, -1, -1, -1, -1, -1, -1, -1, -1, -1 };
        /// <summary>The map cell (row * width + column) was crossed by the last ray cast (map bit 6, in_view).</summary>
        public Func<int, bool> InView = _ => false;
        /// <summary>Sprites no larger than this are not drawn (g_view_fog_limit).</summary>
        public int FogLimit;
        /// <summary>The party's facing in degrees and the view's middle column (gvr->party_facing, g_sintab_param3).</summary>
        public int Facing, MiddleColumn;
        public SpriteProjector Project = (int r, int c, ref int column, out int size) => size = 0;
        /// <summary>The game's random generator and the raw tick count it is seeded from (pf_ticks).</summary>
        public OriginalRandom Random = new OriginalRandom();
        public Func<uint> Ticks = () => 0;

        /// <summary>The scene of the current level as the state holds it, projected from the party's place and facing.</summary>
        public static DrawScene Of(GameState g, DrawTables tables)
        {
            var here = g.Here;
            var map = here.Data;
            var camera = ViewCamera.Of(g);
            return new DrawScene
            {
                Tables = tables,
                Monsters = here.Monsters,
                Fixtures = here.Fixtures,
                FloorItems = here.FloorItems,
                Missiles = g.Missiles,
                MissileCount = Math.Min(g.MissileCount, g.Missiles.Count),
                MonsterTypes = g.MonsterTypes,
                GroupFixture = here.GroupFixture,
                InView = cell => cell >= 0 && cell < map.Cells.Length && map.Cells[cell].InView,
                FogLimit = g.FogLimit,
                Facing = g.Facing,
                MiddleColumn = g.View.MiddleColumn,
                Project = camera.Project,
                Random = g.Random,
                Ticks = () => g.Clock.Ticks,
            };
        }

        /// <summary>The type of figure type number <paramref name="type"/>, <see cref="MonsterType.None"/> for an unknown number.</summary>
        public MonsterType MonsterTypeOf(int type) =>
            type >= 0 && type < MonsterTypes.Length && MonsterTypes[type] != null ? MonsterTypes[type] : MonsterType.None;

        /// <summary>Object type <paramref name="type"/> of <paramref name="table"/>, an empty one for an unknown number.</summary>
        public static ObjectType TypeIn(ObjectType[] table, int type) =>
            type >= 0 && type < table.Length && table[type] != null ? table[type] : NoType;

        static readonly ObjectType NoType = new ObjectType();
    }

    /// <summary>
    /// The camera of the ray cast (the eye behind the party, the sine and cosine of the facing) and the original's
    /// projection of a point onto the 3D window (view_project_point).
    /// </summary>
    public readonly struct ViewCamera
    {
        public readonly int OriginX, OriginY, Sin, Cos, MiddleColumn, FocalColumns, WallScale;

        public ViewCamera(int originX, int originY, int sin, int cos, int middleColumn, int focalColumns, int wallScale)
        {
            OriginX = originX;
            OriginY = originY;
            Sin = sin;
            Cos = cos;
            MiddleColumn = middleColumn;
            FocalColumns = focalColumns;
            WallScale = wallScale;
        }

        /// <summary>The camera of the state's view: the eye the view tables' distance behind the party, as the ray cast places it.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "view_cast")]
        public static ViewCamera Of(GameState g)
        {
            var t = g.View;
            int sin = t.Sine[g.Facing], cos = t.Sine[g.Facing + 90];
            int originY = (int)((uint)g.PartyY - (uint)FixedMath.MulTrig(t.EyeBehind, cos));
            int originX = (int)((uint)g.PartyX + (uint)FixedMath.MulTrig(t.EyeBehind, sin));
            return new ViewCamera(originX, originY, sin, cos, t.MiddleColumn, t.FocalColumns, t.WallScale);
        }

        /// <summary>
        /// The point (row, col) relative to the eye: depth d = a' cos - b' sin - 0x2000, across l = a' sin + b' cos. Below
        /// 0x5800 (behind or too near) the size is 0 and the column is not written; else column = middle + focal * l / d
        /// (a 64-bit product and a truncating division, 16 bits kept) and size = wall scale / (d >> 8).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/vmath.c", "view_project_point, muldiv64")]
        [OriginalBugKept("B030", "as revenloft-re: the column stays as it was when the point is not in front; nothing reads it then, the size is 0", "src/engine/view/vmath.c:67")]
        [OriginalBug("B116", "the assembler's routine returns its entry eax instead of a result", "no result", "src/engine/view/vmath.c:62")]
        public void Project(int row, int col, ref int column, out int size)
        {
            int da = unchecked(row - OriginY), db = unchecked(col - OriginX);
            int d = unchecked(FixedMath.MulTrig(da, Cos) - FixedMath.MulTrig(db, Sin) - 0x2000);
            int l = unchecked(FixedMath.MulTrig(da, Sin) + FixedMath.MulTrig(db, Cos));
            if (d < 0x5800)
            {
                size = 0;
                return;
            }
            column = (short)(MiddleColumn + (int)((long)FocalColumns * l / d));
            size = (ushort)(WallScale / (d >> 8));
        }
    }
}
