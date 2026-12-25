// SPDX-License-Identifier: GPL-3.0-only
// The figures and missiles of a level on the simulation, in M its fixtures and floor items too (docs/architecture.md,
// "Presentation"): one card per layer that stays for as long as the level is shown and follows the state, instead of all sprites being built again. The picture comes
// from the simulation (SightPictures: the draw list's entry, or the same rules seen from the camera for one the list does
// not hold); Unity only shows it.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>How big a sprite pixel is in the world and where the canvas stands (from the profile's SpriteLayout).</summary>
    public struct SpriteMeasures
    {
        /// <summary>World units of a cell; of a wall texel across and up.</summary>
        public float CellSize, TexelWidth, TexelHeight;
        /// <summary>Wall texels of a sprite pixel, the canvas' bottom above the floor, the canvas' rows.</summary>
        public float PixelTexels, FootTexels, CanvasRows;
        /// <summary>World units the card is set towards the camera (view_project_point's 1/8 cell).</summary>
        public float TowardsCamera;
        /// <summary>The game's layout the measures are of, and the rows of its walls (Simulation.GroundShadow.SetDown).</summary>
        public SpriteLayout Layout;
        public int WallTexels;
    }

    /// <summary>
    /// The figures and missiles of the shown level as cards: <see cref="Take"/> at each new scene (which figures and
    /// missiles there are and where), <see cref="Place"/> every frame (where they stand now, gliding or not). Each figure
    /// has three cards: its picture, the upper layer (the two-layer figure) and the glow, in M the shadow too; a missile has one. In a game whose
    /// objects have heights (M, DrawTables.RaiseOf) the fixtures and floor items are cards too, and they and the missiles
    /// have two: the picture and the upper layer.
    /// The eye shades the cards by their depth (Simulation.SpriteShade, shader mode 3): each card tells the shader what
    /// its figure's type adds to the shade index and how much smaller the two-layer figure's pictures are drawn
    /// (<see cref="ShadeOf"/>). The option "Sprite Dithering" (GameOptions.SpriteDither) swaps the pair per screen column
    /// (on) or per drawn picture column (off), SpriteShade.Swapped.
    /// </summary>
    public sealed class FigureCards
    {
        /// <summary>Card layers: the picture, the upper layer, the glow, the shadow.</summary>
        public const int Picture = 0, Upper = 1, Halo = 2, Shadow = 3;

        /// <summary>
        /// The horizon's row on the canvas as a part of its height from the top, the point a smaller drawn picture shrinks
        /// towards. view_draw_scaled_sprite draws a picture of size s with t = (s >> 3) - (s >> 3) / 8 tiles over
        /// rows = 4t screen rows, its top at 0x80 - (s >> 3) x 17/16: 17/16 of 3.5 parts, so 17/56 of its height
        /// above the horizon.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprscale.c", "view_draw_scaled_sprite")]
        public const float HorizonFromTop = 17f / 56f;

        /// <summary>
        /// Cells each layer is set nearer the camera than the one drawn before it, so the layers overlap in the
        /// original's order (view_draw_sprites: the upper layer, the picture, the glow) and not by the depth buffer's chance.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the original draws a figure's layers one after the other; here they are cards a hair apart towards the camera")]
        public const float LayerStep = 0.001f;

        internal sealed class Thing
        {
            public SpriteKind Kind;
            public int Index;
            public FigureCard[] Cards;
            public Vector2 Target;   // cells, the scene's place
            public bool Present;
            // the pictures for one camera in one Unity frame, which its layers share
            public int PictureFrame = -1;
            public Camera PictureCamera;
            public SpritePicture Picture;
            public float Lowered;   // how far they are set down on the floor, world units
            public int[] Below;   // the fixtures on its place, looked for again when it or a fixture has moved
            public (int Col, int Row, long Fixtures) BelowAt;
        }

        LevelTextureCache cache;
        Mesh quad;
        readonly Dictionary<long, Thing> things = new Dictionary<long, Thing>();
        // the keys of the missiles and floor items, each object its own for as long as it is there
        readonly Dictionary<PlacedObject, long> objectKeys = new Dictionary<PlacedObject, long>();
        readonly List<(long Key, int X, int Y, int Scenes)> taken = new List<(long, int, int, int)>();
        readonly HashSet<long> present = new HashSet<long>();
        readonly HashSet<PlacedObject> stillThere = new HashSet<PlacedObject>();
        readonly List<PlacedObject> left = new List<PlacedObject>();
        readonly List<long> gone = new List<long>();
        long nextObject;
        // the keys of the missiles and floor items and of the fixtures, above the figures' (their numbers)
        const long ObjectKeys = 1L << 32, FixtureKeys = 2L << 32;
        GameObject parent;
        GameState g;
        SpriteMeasures m;
        int upperLift;
        // what GroundShadow.SetDown says of each picture, while the pictures are the same
        readonly Dictionary<(SpriteKind Kind, int Type, int View, int Raise), (bool On, double By)> setDown = new Dictionary<(SpriteKind, int, int, int), (bool, double)>();
        long fixturePlaces;   // tells whether a fixture has moved, come or gone since the last scene

        /// <summary>
        /// Forgets the cards (their parent went with the level's objects): the next <see cref="Take"/> builds them anew.
        /// The missiles and floor items keep their keys, so one in flight glides on.
        /// </summary>
        public void Forget()
        {
            if (parent != null) Object.Destroy(parent);
            parent = null;
            things.Clear();
            setDown.Clear();
        }

        /// <summary>
        /// A new scene of <paramref name="state"/>: a card for each present figure and each missile under
        /// <paramref name="root"/>, the others hidden, their pictures from <paramref name="sprites"/> on
        /// <paramref name="spriteQuad"/>. Returns each one's key, place (16.16) and the scenes its glide there takes for the
        /// in-between frames: a figure's until its next step (<see cref="SceneInBetween.ScenesToStep(GameState, PlacedObject)"/>), a missile's and
        /// a floor item's 1 (a thrown item flies as one).
        /// </summary>
        public IReadOnlyList<(long Key, int X, int Y, int Scenes)> Take(GameState state, Transform root, SpriteMeasures measures,
                                                            LevelTextureCache sprites, Mesh spriteQuad)
        {
            taken.Clear();
            g = state;
            m = measures;
            if (cache != sprites) setDown.Clear();
            cache = sprites;
            quad = spriteQuad;
            upperLift = SpriteFrames.LayerLift((int)m.CanvasRows, SpriteFrames.UpperLayerCut);
            if (root == null || state?.Here == null || cache == null || quad == null) return taken;
            if (parent == null)
            {
                things.Clear();
                parent = new GameObject("Figures");
                parent.transform.SetParent(root, false);
            }
            present.Clear();
            var monsters = state.Here.Monsters;
            for (int i = 0; i < monsters.Count; i++)
                if (!monsters[i].Absent) Add(i, SpriteKind.Monster, i, monsters[i], state.DrawTables?.Shadow != null ? 4 : 3, SceneInBetween.ScenesToStep(state, monsters[i]));
            int missiles = System.Math.Min(state.MissileCount, state.Missiles.Count);
            stillThere.Clear();
            for (int i = 0; i < missiles; i++)
            {
                var o = state.Missiles[i];
                Add(KeyOf(o), SpriteKind.Missile, i, o, HaveHeights(state) ? 2 : 1, 1);
            }
            if (HaveHeights(state))
            {
                fixturePlaces = state.Here.Fixtures.Count;
                foreach (var o in state.Here.Fixtures) fixturePlaces = unchecked((fixturePlaces * 31 + o.Col) * 31 + o.Row);
                for (int i = 0; i < state.Here.Fixtures.Count; i++) Add(FixtureKeys + i, SpriteKind.Fixture, i, state.Here.Fixtures[i], 2, 0);
                for (int i = 0; i < state.Here.FloorItems.Count; i++) Add(KeyOf(state.Here.FloorItems[i]), SpriteKind.FloorItem, i, state.Here.FloorItems[i], 2, 1);
            }
            left.Clear();
            foreach (var o in objectKeys.Keys) if (!stillThere.Contains(o)) left.Add(o);
            foreach (var o in left) objectKeys.Remove(o);
            gone.Clear();
            foreach (var kv in things)
            {
                bool on = present.Contains(kv.Key);
                if (!on && kv.Key >= ObjectKeys && kv.Key < FixtureKeys) { gone.Add(kv.Key); continue; }   // such a key never comes back
                kv.Value.Present = on;
                foreach (var c in kv.Value.Cards) if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
            }
            foreach (var key in gone)
            {
                foreach (var c in things[key].Cards) if (c != null) Object.Destroy(c.gameObject);
                things.Remove(key);
            }
            return taken;
        }

        /// <summary>The game's objects have heights and its own rule of views (M): its fixtures and floor items are cards here, not SpriteViews.</summary>
        public static bool HaveHeights(GameState state) => state?.DrawTables?.RaiseOf != null;

        // A missile's or floor item's key; its number in the list is another one's when one before it goes.
        long KeyOf(PlacedObject o)
        {
            stillThere.Add(o);
            if (!objectKeys.TryGetValue(o, out long key)) objectKeys[o] = key = ObjectKeys + nextObject++;
            return key;
        }

        void Add(long key, SpriteKind kind, int index, PlacedObject o, int layers, int scenes)
        {
            if (!things.TryGetValue(key, out var t))
            {
                t = new Thing { Kind = kind, Cards = new FigureCard[layers] };
                for (int layer = 0; layer < layers; layer++)
                {
                    var go = new GameObject($"{(kind == SpriteKind.Monster ? "Figure" : kind.ToString())} {index} {(layer == Picture ? "" : layer == Upper ? "upper layer" : layer == Halo ? "glow" : "shadow")}".TrimEnd());
                    go.transform.SetParent(parent.transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = quad;
                    var r = go.AddComponent<MeshRenderer>();
                    r.enabled = false;
                    t.Cards[layer] = go.AddComponent<FigureCard>();
                    t.Cards[layer].Init(this, t, layer, r);
                }
                things[key] = t;
            }
            t.Index = index;
            t.Target = new Vector2(o.Col / 65536f, o.Row / 65536f);
            present.Add(key);
            if (scenes > 0) taken.Add((key, o.Col, o.Row, scenes));
        }

        /// <summary>Puts every present card where its thing stands now: gliding with <paramref name="between"/>, else at the scene's place.</summary>
        public void Place(SceneInBetween between)
        {
            foreach (var kv in things)
            {
                var t = kv.Value;
                if (!t.Present) continue;
                var at = t.Target;
                if (between != null && between.ThingAt(kv.Key, out double x, out double y)) at = new Vector2((float)(x / 65536), (float)(y / 65536));
                var world = LevelGeometryBuilder.GridToWorld(at.x, at.y, m.CellSize);
                foreach (var c in t.Cards) if (c != null) c.Anchor = new Vector2(world.x, world.z);
            }
        }

        /// <summary>
        /// Figure <paramref name="monster"/>'s point at the height of <paramref name="cam"/> where it stands now (gliding or
        /// not), set towards the camera as its picture card is (view_project_point's 1/8 cell), in world space: it projects
        /// to the figure's column and to the horizon's row. False when the figure has no card in the scene.
        /// </summary>
        public bool EyeLevelPoint(int monster, Camera cam, out Vector3 world)
        {
            world = default;
            if (parent == null || cam == null || !things.TryGetValue(monster, out var t) || !t.Present || t.Kind != SpriteKind.Monster) return false;
            var card = t.Cards[Picture];
            if (card == null) return false;
            world = parent.transform.TransformPoint(new Vector3(card.Anchor.x, 0, card.Anchor.y));
            Vector3 f = cam.transform.forward;
            f.y = 0;
            if (f.sqrMagnitude > 1e-8f) world -= f.normalized * m.TowardsCamera;   // as FigureCard.FaceCamera sets the picture
            world.y = cam.transform.position.y;
            return true;
        }

        /// <summary>The cards a click can meet (picture and upper layer, shown ones; no missile's, and no mark over a figure that is not seen), with the thing's kind and number.</summary>
        public IEnumerable<(GameObject Card, SpriteKind Kind, int Index)> Clickable()
        {
            foreach (var t in things.Values)
            {
                if (!t.Present || t.Kind == SpriteKind.Missile || t.Picture.Image < 0) continue;
                for (int layer = Picture; layer <= Upper; layer++)
                    if (t.Cards[layer] != null && t.Cards[layer].Shown) yield return (t.Cards[layer].gameObject, t.Kind, t.Index);
            }
        }

        /// <summary>
        /// The pictures of <paramref name="t"/> seen by <paramref name="cam"/> from <paramref name="eyeLocal"/> (the
        /// level's local space), once per camera and Unity frame for all its layers.
        /// </summary>
        internal SpritePicture PictureOf(Thing t, Camera cam, Vector3 eyeLocal)
        {
            if (t.PictureFrame == Time.frameCount && t.PictureCamera == cam) return t.Picture;
            int eyeX = (int)(eyeLocal.x / m.CellSize * 65536), eyeY = (int)(eyeLocal.z / m.CellSize * 65536);
            t.Picture = t.Kind == SpriteKind.Missile ? SightPictures.Missile(g, t.Index, eyeX, eyeY)
                      : t.Kind == SpriteKind.Monster ? SightPictures.Figure(g, t.Index, eyeX, eyeY)
                      : SightPictures.Placed(g, t.Kind, t.Index, eyeX, eyeY);
            t.Lowered = LoweredBy(t, eyeX, eyeY);
            t.PictureFrame = Time.frameCount;
            t.PictureCamera = cam;
            return t.Picture;
        }

        // A fixture or floor item that ends just above the floor is set down on it, its upper layer with it, and what stands on a fixture as far as that.
        float LoweredBy(Thing t, int eyeX, int eyeY)
        {
            if (g.Style == PlayStyle.Original || t.Picture.Image < 0 || t.Kind != SpriteKind.Fixture && t.Kind != SpriteKind.FloorItem) return 0;
            var o = (t.Kind == SpriteKind.Fixture ? g.Here.Fixtures : g.Here.FloorItems)[t.Index];
            if (t.Kind == SpriteKind.FloorItem && o.Flying) return 0;
            bool SetDown(SpriteKind kind, PlacedObject what, SpritePicture p, out double down)
            {
                var key = (kind, what.Type, GroundShadow.ViewOf(g.DrawTables, kind, what, p.Image), p.Raise);
                if (!setDown.TryGetValue(key, out var told))
                {
                    told.On = GroundShadow.SetDown(g.DrawTables, m.Layout, m.WallTexels, kind, what.Type, key.Item3, p.Raise, cache.FootRows, out told.By);
                    setDown[key] = told;
                }
                down = told.By;
                return told.On;
            }
            if (!SetDown(t.Kind, o, t.Picture, out double by))
            {
                if (t.Below == null || t.BelowAt != (o.Col, o.Row, fixturePlaces)) (t.Below, t.BelowAt) = (GroundShadow.FixturesAt(g.Here.Fixtures, o), (o.Col, o.Row, fixturePlaces));
                foreach (int i in t.Below)
                    if (SetDown(SpriteKind.Fixture, g.Here.Fixtures[i], SightPictures.Placed(g, SpriteKind.Fixture, i, eyeX, eyeY), out by)) break;
            }
            return (float)by * m.WallTexels * m.TexelHeight;
        }

        internal bool Drawn(int entry) => entry >= 0 && cache.IsDrawn(entry);

        /// <summary>
        /// What the shader needs for layer <paramref name="layer"/> of <paramref name="t"/> beyond the card's depth: what
        /// the figure's type adds to the shade index (type +0x27; 0 for the other kinds), and the size's numerator, rounding and
        /// denominator: the two-layer figure's picture and upper layer are drawn at the smaller size, its glow at the
        /// distance (view_draw_sprites).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        internal Vector4 ShadeOf(Thing t, int layer, SpritePicture p)
        {
            if (layer == Shadow) return new Vector4(0, 1, 0, 1);
            int add = t.Kind == SpriteKind.Monster && g?.Here != null && t.Index < g.Here.Monsters.Count ? g.TypeOf(t.Index).Shade : 0;
            bool smaller = layer != Halo && p.Scale != 1;
            return smaller ? new Vector4(add, DrawList.TwoLayerScaleNum, DrawList.TwoLayerScaleRound, DrawList.TwoLayerScaleDen)
                           : new Vector4(add, 1, 0, 1);
        }

        internal Material MaterialOf(int entry) => cache.Material(entry);
        internal Material SeeThroughOf(int entry) => cache.SeeThrough(entry);
        internal Material ShadowOf(int entry) => cache.Shadow(entry);

        /// <summary>Whether <paramref name="t"/> is drawn see-through (<see cref="DrawTables.SeeThrough"/>, P).</summary>
        internal bool IsSeeThrough(Thing t)
        {
            var rule = g?.DrawTables?.SeeThrough;
            if (rule == null || g.Here == null) return false;
            var list = t.Kind == SpriteKind.Monster ? g.Here.Monsters : t.Kind == SpriteKind.Missile ? g.Missiles
                     : t.Kind == SpriteKind.Fixture ? g.Here.Fixtures : g.Here.FloorItems;
            return t.Index >= 0 && t.Index < list.Count && rule(t.Kind, list[t.Index]);
        }

        /// <summary>
        /// The card's scale for picture <paramref name="entry"/> drawn <paramref name="size"/> times an ordinary sprite's size.
        /// </summary>
        internal Vector3 ScaleOf(int entry, float size)
        {
            var px = cache.Size(entry);
            return new Vector3(px.x * m.PixelTexels * m.TexelWidth * size, px.y * m.PixelTexels * m.TexelHeight * size, 1f);
        }

        /// <summary>
        /// The canvas' top above the floor for a picture drawn <paramref name="size"/> times an ordinary sprite's size,
        /// raised by <paramref name="liftPixels"/> sprite pixels of that size: it shrinks towards the horizon
        /// (<see cref="HorizonFromTop"/>).
        /// </summary>
        internal float TopOf(float size, int liftPixels)
        {
            float canvas = m.CanvasRows * m.PixelTexels * m.TexelHeight;
            float top = (m.FootTexels + m.CanvasRows * m.PixelTexels) * m.TexelHeight;
            float horizon = top - canvas * HorizonFromTop;
            return horizon + (canvas * HorizonFromTop + liftPixels * m.PixelTexels * m.TexelHeight) * size;
        }

        /// <summary>Picture rows the upper layer is raised above the picture: the picture's own (M), else the original's cut (S).</summary>
        internal int UpperLiftOf(SpritePicture p) => p.UpperLift != 0 ? p.UpperLift : upperLift;
        internal float TowardsCamera => m.TowardsCamera;
        internal float CellSize => m.CellSize;
    }

    /// <summary>
    /// One layer of a figure's or missile's card (<see cref="FigureCards"/>): billboarded to each camera, with the
    /// picture the simulation gives for it from that camera.
    /// </summary>
    public sealed class FigureCard : MonoBehaviour, ICameraFacing
    {
        FigureCards owner;
        FigureCards.Thing thing;
        int layer;
        MeshRenderer meshRenderer;
        MaterialPropertyBlock shadeBlock;
        static readonly int SpriteShadeId = Shader.PropertyToID("_DFSpriteShade");
        /// <summary>The shader's shade class of a sprite card, the steps the lights take off (SpritePicture.Light); unset: 0.</summary>
        static readonly int SpriteClassId = Shader.PropertyToID("_DFSpriteClass");

        /// <summary>The thing's kind and its number in the state's list of that kind.</summary>
        public (SpriteKind Kind, int Index) Shows => thing != null ? (thing.Kind, thing.Index) : (SpriteKind.Monster, -1);
        public Vector3 Place => transform.parent != null ? transform.parent.TransformPoint(new Vector3(Anchor.x, 0, Anchor.y)) : new Vector3(Anchor.x, 0, Anchor.y);
        /// <summary>Where the thing stands, in the level's local space (x, z).</summary>
        public Vector2 Anchor;
        /// <summary>The picture shown for the last camera; false when it showed nothing.</summary>
        public bool Shown => meshRenderer != null && meshRenderer.enabled;
        /// <summary>The RES3 picture shown for the last camera, -1 for none.</summary>
        public int Entry { get; private set; } = -1;

        internal void Init(FigureCards cards, FigureCards.Thing cardThing, int cardLayer, MeshRenderer renderer)
        {
            owner = cards;
            thing = cardThing;
            layer = cardLayer;
            meshRenderer = renderer;
        }

        void OnEnable() => SpriteFacing.Add(this);
        void OnDisable() => SpriteFacing.Remove(this);

        public void FaceCamera(Camera cam, float nearer)
        {
            if (this == null || owner == null) return;
            var parent = transform.parent;
            Vector3 eye = parent != null ? parent.InverseTransformPoint(cam.transform.position) : cam.transform.position;
            var p = owner.PictureOf(thing, cam, eye);
            int entry = layer == FigureCards.Picture ? p.Image : layer == FigureCards.Upper ? p.UpperImage : layer == FigureCards.Halo ? p.HaloImage : p.ShadowImage;
            Entry = owner.Drawn(entry) ? entry : -1;
            if (Entry < 0 || WallShadeView.Beyond(cam, Place))
            {
                meshRenderer.enabled = false;   // the original draws nothing for it
                return;
            }
            float size = layer == FigureCards.Halo ? 1f : (float)p.Scale;   // the glow is drawn at the figure's distance (view_draw_sprites)
            meshRenderer.enabled = true;
            bool shadow = layer == FigureCards.Shadow;
            meshRenderer.sharedMaterial = shadow ? owner.ShadowOf(entry) : owner.IsSeeThrough(thing) ? owner.SeeThroughOf(entry) : owner.MaterialOf(entry);
            shadeBlock ??= new MaterialPropertyBlock();
            shadeBlock.SetVector(SpriteShadeId, owner.ShadeOf(thing, layer, p));
            shadeBlock.SetFloat(SpriteClassId, shadow ? 0 : layer == FigureCards.Upper && p.Marked ? DrawList.MarkLight : p.Light);
            meshRenderer.SetPropertyBlock(shadeBlock);
            transform.localScale = owner.ScaleOf(entry, size);
            float top = owner.TopOf(size, shadow ? p.ShadowRaise : p.Raise + (layer == FigureCards.Upper ? owner.UpperLiftOf(p) : layer == FigureCards.Halo ? p.HaloLift : 0)) - thing.Lowered;
            var at = new Vector3(Anchor.x, top, Anchor.y);
            if (parent != null) at = parent.TransformPoint(at);
            // The original projects a sprite as if it stood 1/8 cell nearer (view_project_point), as SpriteViews does.
            bool faced = SpriteFacing.Facing(cam, out var r);
            if (faced) transform.rotation = r;
            Vector3 f = cam.transform.forward;
            f.y = 0;
            // the layers in the original's order: the upper layer, then the picture, then the glow over them (the shadow's material is drawn before them all)
            float order = layer == FigureCards.Upper ? 0 : layer == FigureCards.Picture ? 1 : 2;
            transform.position = faced ? at - f.normalized * (owner.TowardsCamera + order * FigureCards.LayerStep * owner.CellSize) : at;
            if (faced) SpriteFacing.Nearer(transform, cam, nearer);
        }
    }
}
