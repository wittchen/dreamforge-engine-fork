// SPDX-License-Identifier: GPL-3.0-only
// The 3D view's draw list without pixels (revenloft-re src/engine/view/sprites.c, view_draw_sprites and its
// collectors): which figure, fixture, floor item and missile stands where in the view, with which picture, how large,
// in which layers and in which order the original draws it; and the hand buttons' choice of target from it
// (src/game/combat/combat.c). The random numbers the collectors draw are drawn here, in the original's order, because
// the rolls after them depend on them. Presentation draws the entries; it never picks pictures itself
// (docs/architecture.md, "Principles" and "Simulation", View).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// One entry of the draw list (struct draw_entry without its click box): where and how large the object stands,
    /// its picture, what it is, and what the sprite pass draws for it.
    /// </summary>
    public struct DrawEntry
    {
        /// <summary>The screen column of its middle (16 bits, may lie left or right of the window) and its size (0 = not in front).</summary>
        public int Column, Distance;
        /// <summary>The RES3 picture (16 bits).</summary>
        public int Image;
        /// <summary>What it is and its number in the table of its kind.</summary>
        public SpriteKind Kind;
        public int Index;
        /// <summary>When it is drawn: 0 the farthest, Count - 1 the nearest (the draw pass's rank).</summary>
        public int Order;
        /// <summary>
        /// What the figure type adds to the shade index its picture is drawn with (type +0x27, shade_add of
        /// view_draw_scaled_sprite); 0 for the other kinds. revenloft-re's records.h calls it a vertical offset, wrongly.
        /// </summary>
        public int Shade;
        /// <summary>The size its picture is drawn at: its distance, smaller for the two-layer figure.</summary>
        public int Size;
        /// <summary>The cut its picture is drawn with: 0, or <see cref="SpriteFrames.FlyingItemCut"/> for a floor item in flight.</summary>
        public int Cut;
        /// <summary>The upper layer drawn before it at <see cref="Size"/> with <see cref="SpriteFrames.UpperLayerCut"/>; -1 none.</summary>
        public int UpperImage;
        /// <summary>The glow drawn after it at its distance, without a cut, or the mark of its state (<see cref="DrawTables.StateMark"/>), <see cref="HaloLift"/> rows higher (below 0 lower, <see cref="DrawTables.FigureGlow"/>); -1 none.</summary>
        public int HaloImage;
        public int HaloLift;
        /// <summary>The shadow drawn before it, unlit, and how many rows the foot of its canvas is above the floor (<see cref="DrawTables.Shadow"/>); -1 none.</summary>
        public int ShadowImage, ShadowRaise;
        /// <summary>
        /// How many rows the foot of its picture's canvas is above the floor, 0 on it (a standing figure), below 0 sunk (a
        /// picture that stands on a higher row of its canvas); and how many more the upper layer's. Only in a game whose objects have heights (<see cref="DrawTables.RaiseOf"/>, M), else 0.
        /// </summary>
        public int Raise, UpperLift;
        /// <summary>The shade steps the lights around it take off its shade (M, <see cref="DrawTables.LightByDistance"/>), else 0.</summary>
        public int Light;
        /// <summary>Its upper layer is a mark (<see cref="DrawTables.FigureMark"/>), which has a light of its own: <see cref="DrawList.MarkLight"/>.</summary>
        public bool Marked;
        /// <summary>It is drawn see-through (<see cref="DrawTables.SeeThrough"/>, P).</summary>
        public bool SeeThrough;
    }

    /// <summary>A light the collectors met: its strength (1 to 3) and its map cell (view_add_light_source).</summary>
    public readonly struct LightSource
    {
        public readonly int Strength, Cell;
        public LightSource(int strength, int cell) { Strength = strength; Cell = cell; }
    }

    /// <summary>
    /// The draw list of one scene. Build it exactly once per frame, after the world step, where the original runs its
    /// sprite pass (world_step_and_render), and never only to read it: building draws the game's random numbers. The list
    /// last built is the one on screen, which the hand buttons and the clicks read. Keep one list for the game: it also
    /// holds the column each fixture group's first piece was last drawn at.
    /// </summary>
    public sealed class DrawList
    {
        /// <summary>Entries of one page (DRAW_LIST_MAX).</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "DRAW_LIST_MAX")]
        public const int Max = 400;
        /// <summary>The bias the original adds to an entry's distance once it is drawn (DIST_DRAWN).</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        public const int DrawnBias = 0x7d00;
        /// <summary>
        /// Scale levels (size / 8): a sprite smaller than <see cref="ClickMinScale"/> cannot be clicked, a figure smaller
        /// than <see cref="AttackMinScale"/> cannot be attacked by a click (B101, the hostile pointer too), and a hand
        /// button only finds targets of at least <see cref="HandTargetMinScale"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "CLICK_MIN_SCALE, ATTACK_MIN_SCALE")]
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_find_target_on_side")]
        public const int ClickMinScale = 0x1e, AttackMinScale = 0x39, HandTargetMinScale = 0x3b;

        // One more than a page: at the cap the collectors write the next entry and do not count it. The original writes it
        // behind its page: on page 0 over entry 0 of page 1, on page 1 over g_view_group_dir and the first word of
        // g_view_group_fixture. Here it lands in this spare entry (marked at Build).
        readonly DrawEntry[] entries = new DrawEntry[Max + 1];
        readonly bool[] drawn = new bool[Max + 1];

        /// <summary>The entries in the list.</summary>
        public int Count { get; private set; }
        /// <summary>The column each fixture group's first piece was last drawn at (g_view_group_dir), kept from scene to scene.</summary>
        public short[] GroupColumn = new short[FixtureGroups.Default.Count];
        /// <summary>The lights the collectors met, in their order.</summary>
        public readonly List<LightSource> Lights = new List<LightSource>();

        public DrawEntry this[int i] => i >= 0 && i < Count ? entries[i] : throw new System.ArgumentOutOfRangeException(nameof(i));

        /// <summary>
        /// The sprite pass without drawing: collects the figures, fixtures, floor items and missiles in view, then gives
        /// each entry its rank (farthest first) and what is drawn for it.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        [OriginalBug("B630", "the list's page is cleared over 200 of its 400 entries, so a missile keeps an older frame's click box", "the list is written whole and keeps no click boxes", "src/engine/view/sprites.c:371")]
        [OriginalBug("B091", "only 0x1130 bytes of the page are cleared", "the list is written whole", "src/engine/view/sprites.c:371")]
        [NotOriginal(NotOriginalKind.Placeholder, "the walls and the Detect Undead and Detect Enemies labels over the figures (Labelled, LabelRow) are drawn by the presentation; " +
                                                  "no click boxes (view_sprite_screen_box), Unity's hit stands in")]
        [NotOriginal(NotOriginalKind.Addition, "at the cap the original's spare entry lands in the other page's list or the group state; here in a spare entry of its own. " +
                                               "Numbers outside the tables read as an empty type, figure and missile numbers outside the lists are skipped, a type without a frame sequence reads row 0")]
        public void Build(DrawScene s)
        {
            Count = 0;
            Lights.Clear();
            if (GroupColumn.Length < s.Tables.Groups.Count) System.Array.Resize(ref GroupColumn, s.Tables.Groups.Count);
            Count = CollectMonsters(s, Count);
            Count = CollectFixtures(s, Count);
            Count = CollectFloorItems(s, Count);
            Count = CollectMissiles(s, Count);
            foreach (var light in Lights)
                if (s.Tables.NoLights) break;
                else if (s.Tables.LightByDistance) AddLightByDistance(s, light);
                else AddLight(s.Columns, s.MapWidth, light);
            Rank(s);
        }

        /// <summary>
        /// M's light: the columns of the first wall and every object of the list get brighter by the light's strength less
        /// the distance of their cell, the larger one along the two axes, up to that strength. The light is taken off the
        /// shade (<see cref="SpriteShade.Pair"/>), so a column's <see cref="ViewColumn.Shade"/> is that light here. A see-through wall before the first one
        /// (<see cref="RayCastState.Near"/>) gets none, as in the original.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0004a420, 0x0004a2a0")]
        void AddLightByDistance(DrawScene s, LightSource light)
        {
            for (int i = 0; i < s.Columns.Length; i++)
                if (s.Columns[i].Height != 0) s.Columns[i].Shade += LightAt(light, s.Columns[i].Cell, s.MapWidth);
            for (int j = 0; j < Count; j++) entries[j].Light += LightAt(light, ObjectOf(s, entries[j]).Cell, s.MapWidth);
        }

        /// <summary>The light <paramref name="light"/> gives to <paramref name="cell"/> of a map <paramref name="width"/> cells wide.</summary>
        [PortedFrom("menzo-code2", "0x0004a2a0")]
        public static int LightAt(LightSource light, int cell, int width)
        {
            if (width <= 0) return 0;
            int dx = System.Math.Abs(cell % width - light.Cell % width), dy = System.Math.Abs(cell / width - light.Cell / width);
            return System.Math.Max(0, light.Strength - System.Math.Max(dx, dy));
        }

        static PlacedObject ObjectOf(DrawScene s, in DrawEntry e) =>
            (e.Kind == SpriteKind.Monster ? s.Monsters : e.Kind == SpriteKind.Fixture ? s.Fixtures : e.Kind == SpriteKind.FloorItem ? s.FloorItems : s.Missiles)[e.Index];

        // ==== Stage "missing functions", area E: lights in the view (begin) ====

        /// <summary>
        /// Adds a light the collectors met to the shade class of the view's columns (the walls are drawn after the
        /// collectors, with it): full strength on the columns whose wall cell is the light's cell, strength - 1 on the
        /// eight cells around it (strength 2 and more), and 1 more on the sixteen cells of the second ring for strength 3.
        /// The rings are cell index offsets by the map's width, so at the map's left and right edge they reach the row
        /// before or after, as in the original. The original adds each light as its collector meets it; the lights only
        /// add, so adding them after the collectors gives the same columns.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_add_light_source")]
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_init_neighbour_offsets")]
        public static void AddLight(ViewColumn[] columns, int width, LightSource light) =>
            AddLight(columns, Ring1(width), Ring2(width), light);

        /// <summary>The same with the rings given (the first eight of <paramref name="ring1"/> are read).</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_add_light_source")]
        public static void AddLight(ViewColumn[] columns, int[] ring1, int[] ring2, LightSource light)
        {
            if (columns == null) return;
            int strength = light.Strength, source = light.Cell;
            int lastCell = -1, shade = 0;
            for (int i = 0; i < columns.Length && i < ColumnRecords; i++)
            {
                if (lastCell != columns[i].Cell)
                {
                    lastCell = columns[i].Cell;
                    shade = columns[i].Shade;
                    if (lastCell == source) shade += strength;
                    else
                    {
                        if (strength > 1 && IsIn(ring1, 8, source, lastCell)) shade += strength - 1;
                        if (strength == 3 && IsIn(ring2, 16, source, lastCell)) shade++;
                    }
                }
                columns[i].Shade = shade;
            }
        }

        /// <summary>The column records the original runs over (0x100).</summary>
        const int ColumnRecords = 0x100;

        static bool IsIn(int[] ring, int count, int source, int cell)
        {
            for (int j = 0; j < count && j < ring.Length; j++) if (ring[j] + source == cell) return true;
            return false;
        }

        /// <summary>The eight cells around a cell (g_cell_ring1): west, east, north, south, then the diagonals.</summary>
        public static int[] Ring1(int w) => new[] { -1, 1, -w, w, w - 1, w + 1, -1 - w, 1 - w };

        /// <summary>The sixteen cells two away (g_cell_ring2).</summary>
        public static int[] Ring2(int w)
        {
            int w2 = w * 2;
            return new[] { -2, 2, -w2, w2, w2 - 2, w2 + 2, -2 - w2, 2 - w2, -1 - w2, 1 - w2, w2 - 1, w2 + 1, w - 2, w + 2, -2 - w, 2 - w };
        }

        // ==== Stage "missing functions", area E: lights in the view (end) ====

        // ---- collectors ----

        /// <summary>
        /// Adds the present figures on a cell in view whose size is above the fog limit, from entry <paramref name="count"/>
        /// on; returns the new count (at most <see cref="Max"/>). The picture follows the state: walking (the type's frame
        /// sequence, the fluttering mode-row type), attacking (state 1 and 2: the rows after the walking frames), hit (state 3:
        /// one of two pictures, drawn from the generator seeded with the figure's number, then reseeded from the ticks); the
        /// two-layer figure has its own frames and draws a random hit picture. Both draws happen for every figure in view,
        /// near or not.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_collect_monsters")]
        public int CollectMonsters(DrawScene s, int count)
        {
            var t = s.Tables;
            for (int i = 0; i < s.Monsters.Count; i++)
            {
                var m = s.Monsters[i];
                if (m.Absent || t.Hidden != null && t.Hidden(m)) continue;
                ref var e = ref entries[count];
                var type = s.MonsterTypeOf(m.Type);
                if (!s.InView(m.Cell)) continue;
                // the hit picture's coin, drawn where the original draws it: the two-layer figure's straight from the
                // generator, the others' after seeding it with the figure's number, which is seeded from the ticks again after
                int coin = 0;
                bool turns = m.State != 3;
                bool own = t.FigurePicture != null;                 // M's figures draw none
                if (!own && m.Type == t.TwoLayerFigure)
                {
                    if (m.Top != 3 && m.State == 3) coin = Coin(s.Random);
                }
                else if (!own && m.State == 3)
                {
                    s.Random.Seed((uint)i);
                    coin = Coin(s.Random);
                    s.Random.Seed(s.Ticks());
                }
                int image;
                if (own) (image, turns) = t.FigurePicture(t, type, m);
                else image = FigureImage(t, type, m, coin);
                int column = e.Column;
                s.Project(m.Row, m.Col, ref column, out int size);
                e.Column = column;
                e.Distance = size;
                e.Image = (ushort)image;
                if (size > s.FogLimit)
                {
                    e.Shade = t.ShadeIsLight ? 0 : type.Shade;
                    e.Light = t.ShadeIsLight ? type.Shade : 0;
                    if (size != 0)
                    {
                        if (count != Max) count++;
                        if (turns) e.Image = (ushort)(e.Image + SpriteFrames.PickFrame(s, GroupColumn, SpriteKind.Monster, m.Type, m, column, type.Views));
                        if (type.Light != 0) Lights.Add(new LightSource(type.Light, m.Cell));
                        e.Kind = SpriteKind.Monster;
                        e.Index = i;
                    }
                }
            }
            return count;
        }

        /// <summary>
        /// The picture of figure <paramref name="m"/> before its view (view_collect_monsters): the two-layer figure by its
        /// mode and state, a hit figure one of its two hit pictures by <paramref name="coin"/> (0 or 1, the first picture of
        /// the kind added), an attacking one its state's attack pictures, a standing one its frame (through its sequence or,
        /// for the mode-row figure in ambient mode, its mode's row).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_collect_monsters")]
        public static int FigureImage(DrawTables t, MonsterType type, PlacedObject m, int coin)
        {
            int image = type.ImageBase;
            if (m.Type == t.TwoLayerFigure)
            {
                if (m.Top == 3) image += m.Frame + 0xc;
                else switch (m.State)
                {
                    case 3: image += coin + 0xa; break;
                    case 1:
                    case 2: image += m.Top * 2 + 4 + (m.State - 1); break;
                    default: image += m.Frame; break;
                }
            }
            else if (m.State == 3)
            {
                image += type.Frames * type.Views;
                image += coin * (type.AttackPictures + 1);
                image += type.AttackPictures;
                image += t.SpriteBase[(int)SpriteKind.Monster];
            }
            else if (m.State != 0)
            {
                image += type.Frames * type.Views;
                image += (type.AttackPictures + type.Flee) * (m.State - 1);
            }
            else if ((m.Flags & SequenceBit) != 0) image += (type.Sequence != null ? type.Sequence[m.Frame] : 0) * type.Views;
            else if ((m.Flags & PlacedObject.AmbientBit) != 0 && m.Type == t.ModeRowFigure) image += type.Frames * m.Top + m.Frame;
            else image += type.Views * m.Frame;
            return image;
        }

        /// <summary>Adds the fixtures on a cell in view whose size is above the fog limit; the picture is the type's base plus frame times views, then the view.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_collect_fixtures")]
        public int CollectFixtures(DrawScene s, int count)
        {
            for (int i = 0; i < s.Fixtures.Count; i++)
            {
                var f = s.Fixtures[i];
                if (!s.InView(f.Cell)) continue;
                var type = DrawScene.TypeIn(s.Tables.FixtureTypes, f.Type);
                count = Collect(s, count, SpriteKind.Fixture, i, f, f.Type, type);
            }
            return count;
        }

        /// <summary>Adds the floor items on a cell in view whose size is above the fog limit (item type: picture base +0x28, views +0x2a, light +0x2b).</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_collect_floor_items")]
        public int CollectFloorItems(DrawScene s, int count)
        {
            for (int i = 0; i < s.FloorItems.Count; i++)
            {
                var f = s.FloorItems[i];
                if (!s.InView(f.Cell)) continue;
                var type = DrawScene.TypeIn(s.Tables.ItemTypes, f.Type);
                count = Collect(s, count, SpriteKind.FloorItem, i, f, f.Type, type);
            }
            return count;
        }

        /// <summary>
        /// Adds the missiles on a cell in view whose size is above the fog limit. The flickering types showing their fifth
        /// picture draw a number 0 to 9; above 5 they show picture 8 or 9 instead, drawn again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_collect_missiles")]
        public int CollectMissiles(DrawScene s, int count)
        {
            var t = s.Tables;
            int missileBase = t.SpriteBase[(int)SpriteKind.Missile];
            for (int i = 0; i < System.Math.Min(s.MissileCount, s.Missiles.Count); i++)
            {
                var m = s.Missiles[i];
                if (!s.InView(m.Cell)) continue;
                var type = DrawScene.TypeIn(t.MissileTypes, m.Type);
                ref var e = ref entries[count];
                count = Collect(s, count, SpriteKind.Missile, i, m, m.Type, type);
                if (e.Distance == 0 || e.Distance <= s.FogLimit) continue;   // not in front or in the fog
                if (System.Array.IndexOf(t.FlickeringMissiles, m.Type) >= 0 && e.Image == type.ShapeBase + 4 + missileBase)
                {
                    if ((int)((uint)s.Random.Next() * 10 >> 15) > 5)
                        e.Image = (ushort)(type.ShapeBase + t.FlickerPicture + missileBase + Coin(s.Random));
                }
            }
            return count;
        }

        // The part the fixture, floor item and missile collectors share: picture from frame and views, projection, and
        // for an entry in front and out of the fog the count, the view, the light, the kind and the number.
        int Collect(DrawScene s, int count, SpriteKind kind, int i, PlacedObject o, int typeNumber, ObjectType type)
        {
            ref var e = ref entries[count];
            e.Image = (ushort)(type.Views * o.Frame + type.ShapeBase);
            e.Shade = 0;
            e.Light = 0;
            int column = e.Column;
            s.Project(o.Row, o.Col, ref column, out int size);
            e.Column = column;
            e.Distance = size;
            if (size == 0 || size <= s.FogLimit) return count;
            if (count != Max) count++;
            e.Image = (ushort)(e.Image + SpriteFrames.PickFrame(s, GroupColumn, kind, typeNumber, o, column, type.Views));
            if (type.Light != 0) Lights.Add(new LightSource(type.Light, o.Cell));
            e.Kind = kind;
            e.Index = i;
            return count;
        }

        /// <summary>0 or 1 from the generator: (rng_next() * 2) >> 15.</summary>
        static int Coin(OriginalRandom r) => (int)((uint)r.Next() * 2 >> 15);

        /// <summary>A figure's flag word: it has a frame sequence (bit 3 of byte +0x0b).</summary>
        const int SequenceBit = 0x08000000;

        // ---- the draw pass ----

        /// <summary>
        /// The draw pass's order: each rank takes the undrawn entry of the smallest distance (the farthest; the first of
        /// equals), and records what the original draws for it: the two-layer figure smaller and in two layers (its upper
        /// picture 0x12 on), a two-layer fixture's upper picture 8 on, a floor item in flight lifted, a glowing figure's halo.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        [OriginalBug("B631", "an entry of distance 0x7d00 or more is never picked and leaves the pick index unassigned", "such entries get no rank and the ranks end there; the projection never gives such a distance", "src/engine/view/sprites.c:384-392")]
        void Rank(DrawScene s)
        {
            var t = s.Tables;
            for (int j = 0; j < Count; j++) drawn[j] = false;
            for (int rank = 0; rank < Count; rank++)
            {
                int best = DrawnBias, at = -1;
                for (int j = 0; j < Count; j++)
                    if (!drawn[j] && entries[j].Distance < best)
                    {
                        best = entries[j].Distance;
                        at = j;
                    }
                if (at < 0) break;
                ref var e = ref entries[at];
                e.Size = e.Distance;
                e.Cut = e.UpperLift = e.HaloLift = e.ShadowRaise = 0;
                e.UpperImage = e.HaloImage = e.ShadowImage = -1;
                e.Raise = t.RaiseOf != null ? t.RaiseOf(t, e.Kind, ObjectOf(s, e)) : 0;
                e.SeeThrough = t.SeeThrough != null && t.SeeThrough(e.Kind, ObjectOf(s, e));
                PlacedObject monster = e.Kind == SpriteKind.Monster && e.Index < s.Monsters.Count ? s.Monsters[e.Index] : null;
                if (monster != null && monster.Type == t.TwoLayerFigure)
                {
                    e.Size = (e.Distance * TwoLayerScaleNum + TwoLayerScaleRound) / TwoLayerScaleDen;
                    e.UpperImage = e.Image + TwoLayerFigureUpper;
                }
                else if (e.Kind == SpriteKind.Fixture && e.Index < s.Fixtures.Count && t.IsTwoLayerFixture(s.Fixtures[e.Index].Type))
                    e.UpperImage = UpperPicture(t, ref e.Image, out e.UpperLift);
                else if (e.Kind == SpriteKind.FloorItem && e.Index < s.FloorItems.Count && s.FloorItems[e.Index].Flying && t.RaiseOf == null)
                    e.Cut = SpriteFrames.FlyingItemCut;
                else if (e.Kind == SpriteKind.Missile && e.Index < s.Missiles.Count)
                    e.UpperImage = UpperMissile(t, s.Missiles[e.Index].Type, s.TwoRows, ref e.Image, out e.UpperLift);
                e.Marked = false;
                if (monster != null && s.FigureMark != null)
                {
                    int lighter;
                    (e.UpperImage, e.UpperLift, lighter) = s.FigureMark(monster);
                    e.Marked = e.UpperImage >= 0;
                    e.Light += lighter;
                }
                if (monster != null && (monster.Flags & PlacedObject.GlowBit) != 0 && s.FigureGlow != null) (e.HaloImage, e.HaloLift) = s.FigureGlow(monster);
                else if (monster != null && (monster.Flags & PlacedObject.GlowBit) != 0 && t.GlowPicture >= 0)
                    e.HaloImage = t.SpriteBase[(int)SpriteKind.Missile] + t.GlowPicture;
                if (monster != null && s.StateMark != null) (e.HaloImage, e.HaloLift) = s.StateMark(monster);
                if (monster != null && t.Shadow != null) (e.ShadowImage, e.ShadowRaise) = t.Shadow(monster);
                if (monster != null && t.SeenAs != null) e.Image += t.SeenAs(monster, s.SeesInvisible);
                if (monster != null && t.Unseen != null && t.Unseen(monster, s.SeesInvisible)) e.Image = -1;
                e.Order = rank;
                drawn[at] = true;
            }
        }

        /// <summary>The shade steps a figure's mark is lighter than its distance makes it.</summary>
        [PortedFrom("menzo-code2", "0x0004b000")]
        public const int MarkLight = 8;

        /// <summary>The upper layer's picture, counted from the lower one: the two-layer figure's and a two-layer fixture's.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        public const int TwoLayerFigureUpper = 0x12, TwoLayerFixtureUpper = 8;

        /// <summary>
        /// The upper layer's picture of a two-layer fixture showing <paramref name="image"/>, which becomes the lower one's, and
        /// how far above it stands (<see cref="DrawTables.UpperLift"/>; 0 in S, whose upper layer takes a cut instead).
        /// </summary>
        [PortedFrom("menzo-code2", "0x0004b000")]
        internal static int UpperPicture(DrawTables t, ref int image, out int lift)
        {
            lift = t.UpperLift;
            return lift != 0 ? image++ : image + TwoLayerFixtureUpper;
        }

        /// <summary>
        /// The upper layer's picture of a missile of <paramref name="type"/> showing <paramref name="image"/>, which becomes the
        /// lower one's, and how far above it stands (<see cref="DrawTables.MissileLayers"/>); -1 for one layer.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0004b000")]
        internal static int UpperMissile(DrawTables t, int type, bool twoRows, ref int image, out int lift)
        {
            lift = 0;
            if (t.MissileLayers == null) return -1;
            var (lower, upper, by) = t.MissileLayers(type, twoRows);
            int own = image;
            image = own + lower;
            lift = by;
            return by != 0 ? own + upper : -1;
        }

        /// <summary>The two-layer figure's size against its distance: (distance x 0x78 + 0x6c) / 0xd8.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        public const int TwoLayerScaleNum = 0x78, TwoLayerScaleRound = 0x6c, TwoLayerScaleDen = 0xd8;

        // ---- reading the list ----

        /// <summary>
        /// The scale level (size / 8) of the drawn entry of <paramref name="kind"/> number <paramref name="index"/>, as the
        /// clicks and the hand buttons compute it from the biased distance; -1 when it is not in the list.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click_sprites")]
        public int ScaleOf(SpriteKind kind, int index)
        {
            for (int j = 0; j < Count; j++)
                if (entries[j].Kind == kind && entries[j].Index == index && drawn[j]) return Scale(entries[j]);
            return -1;
        }

        /// <summary>Where the entry of <paramref name="kind"/> number <paramref name="index"/> stands in the list (0 .. Count - 1); -1 when it is not in it.</summary>
        public int Find(SpriteKind kind, int index)
        {
            for (int j = 0; j < Count; j++)
                if (entries[j].Kind == kind && entries[j].Index == index) return j;
            return -1;
        }

        /// <summary>The row of the Detect label over a figure drawn at <paramref name="distance"/> (view_label_row).</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_label_row")]
        public static int LabelRow(int distance)
        {
            int d = distance / 2;
            int row = 0x84 - d / 2 + d / 8;
            row += d / 2;
            return row;
        }

        /// <summary>The label stands this many columns right of the figure's column (entry->col + 0x18).</summary>
        public const int LabelColumnOffset = 0x18;
        /// <summary>The type bit (the dword at +0x31, MTYPE_NO_LABEL) of a figure Detect Undead does not label.</summary>
        public const int NoLabel = 0x01;

        /// <summary>
        /// Whether the Detect label (the game's <see cref="SpellTables.DetectLabelPicture"/>, at <see cref="LabelRow"/> and the
        /// figure's column + <see cref="LabelColumnOffset"/>) stands over entry <paramref name="e"/>: while a member detects
        /// undead or enemies, over a figure of a type below the game's <see cref="SpellTables.DetectLabelTypesBelow"/>; with
        /// Detect Undead alone only over a type without <see cref="NoLabel"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        public static bool Labelled(GameState g, in DrawEntry e)
        {
            if ((g.DetectUndead == 0 || g.Spells.DetectLabelEnemiesOnly) && g.DetectEnemies == 0 || g.Spells.DetectLabelPicture < 0) return false;
            if (e.Kind != SpriteKind.Monster || g.Here == null || e.Index < 0 || e.Index >= g.Here.Monsters.Count) return false;
            var m = g.Here.Monsters[e.Index];
            if (g.Spells.DetectLabelTypesBelow == 0) return !m.Dead && SpellRules.HostileFigure(g, m);
            if (m.Type >= g.Spells.DetectLabelTypesBelow) return false;
            return g.DetectEnemies != 0 || !CombatRules.Proof(g, g.TypeNumbered(m.Type), NoLabel);
        }

        /// <summary>A figure of the list is near enough for a click to attack it (ATTACK_MIN_SCALE).</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_click_sprites")]
        public bool InAttackReach(int monster) => ScaleOf(SpriteKind.Monster, monster) >= AttackMinScale;

        // (distance + bias) as 16 bits, minus the bias, in eighths
        static int Scale(in DrawEntry e) => ((ushort)(e.Distance + DrawnBias) - DrawnBias) >> 3;

        /// <summary>
        /// The figure a hand button of member <paramref name="member"/> attacks: the left column's members (even numbers)
        /// look at the left half of the view first, then the right; the right column's the other way round. -1 for none.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_pick_target")]
        public int PickTarget(IReadOnlyList<PlacedObject> monsters, int member, Func<PlacedObject, bool> strikeable = null)
        {
            int r;
            if ((member & 1) == 0)
            {
                r = FindTargetOnSide(monsters, 0, strikeable);
                if (r == -1) r = FindTargetOnSide(monsters, 1, strikeable);
            }
            else
            {
                r = FindTargetOnSide(monsters, 1, strikeable);
                if (r == -1) r = FindTargetOnSide(monsters, 0, strikeable);
            }
            return r;
        }

        /// <summary>
        /// The nearest figure on side <paramref name="side"/> (0 the left half, column up to 0x80; 1 the right) that is
        /// present, large enough (<see cref="HandTargetMinScale"/>) and hunts the party (behaviour bit 0): the entries are
        /// tried from the last drawn down. -1 for none.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_find_target_on_side")]
        [OriginalBug("DF-E11", "the column is read unsigned, so a figure whose middle lies left of the window counts as the right half", "the column is read signed: such a figure counts as the left half (Thomas, 17.12.2026)", "src/game/combat/combat.c:354-355")]
        public int FindTargetOnSide(IReadOnlyList<PlacedObject> monsters, int side, Func<PlacedObject, bool> strikeable = null)
        {
            for (int order = Count - 1; order >= 0; order--)
            {
                int at;
                for (at = 0; at < Count; at++)
                    if (drawn[at] && entries[at].Order == order) break;
                if (at == Count) continue;   // B631: no entry of this rank
                var d = entries[at];
                if (d.Kind != SpriteKind.Monster) continue;
                if (d.Index >= monsters.Count) continue;
                var m = monsters[d.Index];
                if (m.Absent || strikeable != null && !strikeable(m)) continue;
                if (side == 0 && (short)d.Column > 0x80) continue;    // DF-E11: signed
                if (side == 1 && (short)d.Column <= 0x80) continue;
                if (Scale(d) < HandTargetMinScale) continue;
                if ((m.Ai & 1) != 0) return d.Index;
            }
            return -1;
        }
    }
}
