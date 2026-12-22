// SPDX-License-Identifier: GPL-3.0-only
// The picture a sprite shows, without pixels: view per number of views, picture number per kind, the idle animation
// and the original's vertical placement (docs/architecture.md, "Simulation", View). Presentation draws what this picks.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>How an NPC spends its world steps when it stands still.</summary>
    public enum IdleKind { Walks, Ambient, Animated, Still }

    /// <summary>Frame and timer of one NPC's idle animation (both 0 when a level loads).</summary>
    public struct IdleState
    {
        public int Frame, Timer;
    }

    public static class SpriteFrames
    {
        // ---- view ----

        /// <summary>
        /// The angle (whole degrees, 0-359) a sprite with <paramref name="facing"/> (0-7, 45 degrees each, clockwise
        /// from y+1) is seen at from a viewer in direction <paramref name="toViewerDegrees"/> (clockwise from y+1,
        /// measured from the sprite): 0 means the viewer is in front of it.
        /// </summary>
        [NotOriginal(NotOriginalKind.Inferred, "the true direction to the viewer; the original takes (127 - screen column) / 8 degrees off the view axis (about 16 instead of 36 at the edge). Clockwise counting inferred from data (empty views face walls)")]
        public static int ViewAngle(int facing, double toViewerDegrees)
        {
            double a = (45.0 * facing - toViewerDegrees) % 360.0;
            if (a < 0) a += 360.0;
            return Math.Min(359, (int)Math.Floor(a));
        }

        /// <summary>
        /// The picture (0 .. <see cref="PicturesPerFrame"/> - 1) a sprite with <paramref name="dirFrames"/> views shows
        /// at <paramref name="angle"/> degrees: 8 views rounded to 45 degrees, 4 not rounded (90 each), 2 the even or
        /// odd eighth, 1 always 0, 16 in steps of 22.5 degrees on 8 pictures (two-layer objects mirror the second
        /// half). Standing sprites only (state 0).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_pick_sprite_frame")]
        public static int PictureOffset(int angle, int dirFrames, bool twoLayer = false)
        {
            if (dirFrames == 16)
            {
                int a16 = Wrap(angle + 0x16 - 16 / dirFrames * 0xb);
                int w = a16 * 10 / 0xe1 % 16;
                return twoLayer && w >= 8 ? 7 - w % 8 : w % 8;
            }
            if (dirFrames == 2)
                return Wrap(angle + 0x16) / 0x2d % 8 % 2;
            if (dirFrames < 1 || dirFrames > 8) return 0;   // the original divides by 8 / dirFrames: no such type is drawn
            int a = Wrap(angle + 0x2c - 8 / dirFrames * 0x16);
            return a / 0x2d % 8 / (8 / dirFrames);
        }

        /// <summary>
        /// What the original adds to a draw list entry's picture for the angle the party sees the object at, in every
        /// state, and the first picture of its kind (view_pick_sprite_frame). The angle is (middle column - the entry's
        /// column) / 8 degrees off the view axis, plus the party's facing, minus 180, plus 45 per step of the object's
        /// facing. Pieces 1 and 2 of a fixture group take the column the group's piece 0 was last drawn at and the facing
        /// of the group's fixture; piece 0 stores its column in <paramref name="groupColumn"/>, which keeps it from frame
        /// to frame. 16 views run in steps of 22.5 degrees (two-layer fixtures count the second half down) and 2 views take
        /// the even or odd eighth, in every state. With 1, 4 or 8 views a figure in state 1 or 2 adds its view step instead
        /// (the view % 5 % 3, none for the scene's fixed attack type), in state 3 nothing.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_pick_sprite_frame")]
        [OriginalBugKept("B103", "as revenloft-re: types 0 and 1 divide negative numbers (group 0, piece -2 or -1), truncated towards zero as in C", "src/engine/view/sprites.c:99-100")]
        [PortedFrom("menzo-code2", "0x0004a5d0")]
        [OriginalBug("DF-E221", "in M the entry's column is read unsigned, so an object whose middle lies left of the window shows another view than it should", "read signed in M", "0x0004a5d0")]
        [NotOriginal(NotOriginalKind.Addition, "a type with 0 or 9 to 15 views divides by 0 in the original; here it counts as one view. A fixture group without a fixture takes the piece's own facing (the original reads fixture 0)")]
        public static int PickFrame(DrawScene s, short[] groupColumn, SpriteKind kind, int type, PlacedObject obj, int column, int dirFrames)
        {
            bool inGroup = s.Tables.Groups.Of(type, out int group, out int piece);
            int angle;
            if (kind == SpriteKind.Fixture && inGroup && piece > 0)
            {
                int from = s.GroupFixture[group];
                int face = from >= 0 && from < s.Fixtures.Count ? s.Fixtures[from].Face : obj.Face;   // no such fixture: its own (the original reads fixture 0)
                angle = OffAxis(s, groupColumn[group]) + s.Facing - 0xb4 + face * 0x2d;
            }
            else angle = OffAxis(s, s.Tables.ViewForAngle != null ? (short)column : (ushort)column) + s.Facing - 0xb4 + Turn(obj);   // S reads the entry's column unsigned here, the group's signed
            if (kind == SpriteKind.Fixture && inGroup && piece == 0) groupColumn[group] = (short)column;
            return AddForAngle(s.Tables, kind, type, obj, angle, dirFrames);
        }

        /// <summary>The degrees a window column lies left of the view's middle: an eighth of the columns between, in M 16 per half window, rounded.</summary>
        static int OffAxis(DrawScene s, int column) =>
            s.Tables.ViewForAngle == null ? (s.MiddleColumn - column) / 8
                                          : ((s.MiddleColumn >> 1) + (s.MiddleColumn - column) * 16) / Math.Max(1, s.MiddleColumn);

        /// <summary>What an object's own direction adds to the angle it is seen at: 45 degrees per step of its facing; M's figures face an angle that counts the other way.</summary>
        public static int Turn(PlacedObject o) => o.Walk != null ? -o.Walk.Angle : o.Face * 0x2d;

        /// <summary>
        /// The second half of <see cref="PickFrame"/>: what the original adds to a picture for <paramref name="angle"/>
        /// (degrees, any range: the direction from the eye to the object, minus 180, plus 45 per step of the object's facing),
        /// and the first picture of its kind.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_pick_sprite_frame")]
        public static int AddForAngle(DrawTables t, SpriteKind kind, int type, PlacedObject obj, int angle, int dirFrames)
        {
            int k = (int)kind, add = 0;
            if (t.ViewForAngle != null) return t.ViewForAngle(kind, obj, dirFrames, angle) + t.SpriteBase[k];
            if (dirFrames == 16)
            {
                angle = Wrap(angle + 0x16 - 16 / dirFrames * 0xb) * 10 / 0xe1 % 16;
                if (kind == SpriteKind.Fixture && t.IsTwoLayerFixture(type)) add = angle < 8 ? angle % 8 : 7 - angle % 8;
                else add = angle % 8;
            }
            else if (dirFrames == 2) add = Wrap(angle + 0x16) / 0x2d % 8 % 2;
            else
            {
                int views = dirFrames >= 1 && dirFrames <= 8 ? 8 / dirFrames : 8;   // 0 or 9 to 15 views: the original divides by 0 (no type of the data has them); one view here
                angle = Wrap(angle + 0x2c - views * 0x16) / 0x2d % 8;
                if (obj.State == 1 || obj.State == 2)
                {
                    if (kind != SpriteKind.Monster || obj.Type != t.FixedAttackFigure) add = angle / views % 5 % 3;
                }
                else if (obj.State == 0) add = angle / views;
            }
            return add + t.SpriteBase[k];
        }

        /// <summary>How many pictures one frame of a sprite with <paramref name="dirFrames"/> views has.</summary>
        public static int PicturesPerFrame(int dirFrames) => dirFrames == 16 ? 8 : Math.Max(1, dirFrames);

        /// <summary>0x168 = 360 degrees: the original's while loops bring the angle into 0-359.</summary>
        static int Wrap(int a)
        {
            a %= 0x168;
            return a < 0 ? a + 0x168 : a;
        }

        // ---- picture numbers ----

        /// <summary>
        /// RES3 entry of a standing NPC (state 0) in animation frame <paramref name="frame"/>, picture
        /// <paramref name="offset"/>: the type's sequence picks the picture row when it has one. Not for the type the
        /// original draws in two layers (Strahd: DrawList.FigureImage).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_collect_monsters")]
        public static int NpcPicture(NpcType type, int npcBase, int frame, int offset)
        {
            int row = type.Sequence != null ? type.Sequence[frame] : frame;
            return npcBase + type.ShapeBase + row * type.Views + offset;
        }

        /// <summary>RES3 entry of an object (fixture) in <paramref name="frame"/>, picture <paramref name="offset"/>; the upper layer of a two-layer type is 8 on.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_collect_fixtures, view_draw_sprites")]
        public static int ObjectPicture(ObjectType type, int objectBase, int frame, int offset, bool upperLayer = false) =>
            objectBase + type.ShapeBase + type.Views * frame + offset + (upperLayer ? 8 : 0);

        /// <summary>RES3 entry of an item lying on the floor (frame 0), picture <paramref name="offset"/>.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_collect_floor_items")]
        public static int ItemPicture(ItemType type, int itemBase, int offset) => itemBase + type.ShapeBase + offset;

        /// <summary>The type an item spawn lies on the floor as (the game's replaced type becomes its replacement).</summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_place_floor_item")]
        public static int FloorItemType(int spawnType, SpriteLayout layout) =>
            layout != null && spawnType == layout.FloorItemReplaced && layout.FloorItemReplaced >= 0 ? layout.FloorItemReplacement : spawnType;

        /// <summary>
        /// For each object of a level (in spawn order): the object whose position its view is measured from, and the
        /// object whose facing it takes. Pieces 1 and 2 of a group take the position of the group's (last) piece 0 and
        /// the facing of the group's last loaded piece, so a long piece (a counter, a fence) shows one view from all its
        /// parts. Every other object uses its own.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/level/load.c", "level_place_fixture")]
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_pick_sprite_frame")]
        public static void ObjectGroups(IReadOnlyList<int> types, out int[] positionFrom, out int[] facingFrom, FixtureGroups groups = null)
        {
            groups ??= FixtureGroups.Default;
            int n = types.Count;
            positionFrom = new int[n];
            facingFrom = new int[n];
            var lastPiece = groups.NoFixtures();     // g_view_group_fixture: the last loaded piece of each group
            var lastFirst = groups.NoFixtures();     // the piece 0 whose column g_view_group_dir holds
            for (int i = 0; i < n; i++)
            {
                if (!groups.Of(types[i], out int g, out int piece)) continue;
                lastPiece[g] = i;   // types 0 and 1 register too (group 0, negative piece), as in the original
                if (piece == 0) lastFirst[g] = i;
            }
            for (int i = 0; i < n; i++)
            {
                positionFrom[i] = facingFrom[i] = i;
                if (!groups.Of(types[i], out int g, out int piece) || piece <= 0) continue;
                if (lastFirst[g] >= 0) positionFrom[i] = lastFirst[g];   // no piece 0: the original reads a stale column; own position
                facingFrom[i] = lastPiece[g];
            }
        }

        // ---- idle animation ----

        /// <summary>
        /// The original's main loop waits 2 ticks of the 18.2 Hz timer per frame, and world_step runs once per frame:
        /// about 110 ms per world step at full speed.
        /// </summary>
        [PortedFrom("revenloft-re", "src/app/code2/main.c", "main loop")]
        public const double WorldStepSeconds = 2 * 65536.0 / 1193182.0;

        /// <summary>What an NPC does with its world steps while standing (state 0): walk, flutter, animate, or nothing.</summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "world_step")]
        public static IdleKind Classify(NpcType type) =>
            type.Moves ? IdleKind.Walks : type.Ambient ? IdleKind.Ambient : type.Frames > 1 ? IdleKind.Animated : IdleKind.Still;

        /// <summary>
        /// One world step of a standing NPC: the timer counts down; at 0 the frame moves on (types that neither walk nor
        /// flutter) and the timer is set to the type's wait (x3 when slow). The picture so changes every wait + 1 steps.
        /// Returns true when the frame changed.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "world_step")]
        [NotOriginal(NotOriginalKind.Addition, "for the level viewer without the simulation (games M and P): walking and fluttering are the simulation's (WorldStep), so here such NPCs stay on frame 0 at their spawn")]
        public static bool StepIdle(ref IdleState s, NpcType type)
        {
            if (s.Timer != 0)
            {
                s.Timer = (short)(s.Timer - 1);
                return false;
            }
            int before = s.Frame;
            if (Classify(type) != IdleKind.Walks && Classify(type) != IdleKind.Ambient && type.Frames != 0)
                s.Frame = (s.Frame + 1) % type.Frames;
            s.Timer = type.Wait;
            if (type.Slow) s.Timer = (short)(s.Timer * 3);
            return s.Frame != before;
        }

        /// <summary>One world step of an object: the next of its type's frames, except for the layout's still type.</summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "world_step")]
        public static int StepObject(int frame, int objectType, ObjectType type, SpriteLayout layout)
        {
            if (objectType == layout.StillObjectType || type.Frames <= 0) return frame;   // 0 frames: the original divides by 0
            return (frame + 1) % type.Frames;
        }

        // ---- placement ----
        // A sprite and a wall column of the same apparent size, in rows of the 256-row view window. The tests compare the
        // two to check SpriteLayout's scale and foot height against the original.

        /// <summary>
        /// Rows of a sprite drawn at apparent size <paramref name="size"/> (the projected wall height): its 128 picture
        /// rows land on <paramref name="rows"/> screen rows from <paramref name="top"/>. Not for pictures 0x117-0x13a
        /// (drawn lower) or with a cut; <paramref name="tileCount"/> is the scaler table's size.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprscale.c", "view_draw_scaled_sprite")]
        public static void SpriteRowSpan(int size, out int top, out int rows, int tileCount = int.MaxValue)
        {
            int t = size >> 3;
            if (t > tileCount) t = tileCount;
            int half = t >> 2, rowOffset = half;
            t -= half >> 1;
            rows = t << 2;
            top = rowOffset + ((0x100 - rows) >> 1) + (rows >> 3);
        }

        /// <summary>Rows of a wall column of projected height <paramref name="height"/>: its 128 texels on <paramref name="rows"/> rows from <paramref name="top"/>.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/raycast.c", "draw_run, scale_direct")]
        public static void WallRowSpan(int height, out int top, out int rows)
        {
            rows = (height & 0xfff8) >> 1;
            top = ((0x100 - rows) >> 1) + (rows >> 3);
        }

        /// <summary>The cut a two-layer object's upper layer is drawn with, in 1/256 of twice the sprite's rows.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        public const int UpperLayerCut = 0x58;

        /// <summary>The cut a floor item in flight is drawn with instead of 0, in the same unit: it stands that much above the floor.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        public const int FlyingItemCut = 0x3c;

        /// <summary>How many rows a sprite of <paramref name="rows"/> rows drawn with <paramref name="cut"/> is lifted (rounded).</summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprscale.c", "view_draw_scaled_sprite (mul_round8)")]
        public static int LayerLift(int rows, int cut) => (int)(((long)(rows << 1) * cut + 0x40) >> 8);
    }
}
