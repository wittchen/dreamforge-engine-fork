// SPDX-License-Identifier: GPL-3.0-only
// The figures and missiles of a level on the simulation (docs/architecture.md, "Runtime"): one card per layer that stays
// for as long as the level is shown and follows the state, instead of all sprites being built again. The picture comes
// from the simulation (SightPictures: the draw list's entry, or the same rules seen from the camera for one the list does
// not hold); Unity only shows it.
using System.Collections.Generic;
using DreamForge.Core;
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
    }

    /// <summary>
    /// The figures and missiles of the shown level as cards: <see cref="Take"/> at each new scene (which figures and
    /// missiles there are and where), <see cref="Place"/> every frame (where they stand now, gliding or not). Each figure
    /// has three cards: its picture, the upper layer (the two-layer figure) and the glow; a missile has one.
    /// The eye shades the cards by their depth (Simulation.SpriteShade, shader mode 3): each card tells the shader what
    /// its figure's type adds to the shade index and how much smaller the two-layer figure's pictures are drawn
    /// (<see cref="ShadeOf"/>). The shader alternates the pair's two steps per screen column, as the option "Sprite
    /// Dithering" (GameOptions.SpriteDither) on does; off, the original alternates them per drawn picture column.
    /// </summary>
    [NotOriginal(NotOriginalKind.Placeholder, "the option Sprite Dithering is kept but not followed: the shade steps alternate per screen column (the option on); off, the original alternates them per drawn picture column (sprscale.c draw_run)")]
    public sealed class FigureCards
    {
        /// <summary>Card layers: the picture, the upper layer, the glow.</summary>
        public const int Picture = 0, Upper = 1, Halo = 2;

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
        }

        LevelTextureCache cache;
        Mesh quad;
        readonly Dictionary<long, Thing> things = new Dictionary<long, Thing>();
        readonly Dictionary<PlacedObject, long> missileKeys = new Dictionary<PlacedObject, long>();
        readonly List<(long Key, int X, int Y, int Scenes)> taken = new List<(long, int, int, int)>();
        readonly HashSet<long> present = new HashSet<long>();
        readonly HashSet<PlacedObject> stillFlying = new HashSet<PlacedObject>();
        readonly List<PlacedObject> landed = new List<PlacedObject>();
        readonly List<long> gone = new List<long>();
        long nextMissile;
        GameObject parent;
        GameState g;
        SpriteMeasures m;
        int upperLift;

        /// <summary>
        /// Forgets the cards (their parent went with the level's objects): the next <see cref="Take"/> builds them anew.
        /// The missiles keep their keys, so one in flight glides on.
        /// </summary>
        public void Forget()
        {
            if (parent != null) Object.Destroy(parent);
            parent = null;
            things.Clear();
        }

        /// <summary>
        /// A new scene of <paramref name="state"/>: a card for each present figure and each missile under
        /// <paramref name="root"/>, the others hidden, their pictures from <paramref name="sprites"/> on
        /// <paramref name="spriteQuad"/>. Returns each one's key, place (16.16) and the scenes its glide there takes for the
        /// in-between frames: a figure's until its next step (<see cref="SceneInBetween.ScenesToStep(GameState, PlacedObject)"/>), a missile's 1.
        /// </summary>
        public IReadOnlyList<(long Key, int X, int Y, int Scenes)> Take(GameState state, Transform root, SpriteMeasures measures,
                                                            LevelTextureCache sprites, Mesh spriteQuad)
        {
            taken.Clear();
            g = state;
            m = measures;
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
                if (!monsters[i].Absent) Add(i, SpriteKind.Monster, i, monsters[i], 3, SceneInBetween.ScenesToStep(state, monsters[i]));
            int missiles = System.Math.Min(state.MissileCount, state.Missiles.Count);
            stillFlying.Clear();
            for (int i = 0; i < missiles; i++)
            {
                var o = state.Missiles[i];
                stillFlying.Add(o);
                if (!missileKeys.TryGetValue(o, out long key)) missileKeys[o] = key = (1L << 32) + nextMissile++;
                Add(key, SpriteKind.Missile, i, o, 1, 1);
            }
            landed.Clear();
            foreach (var o in missileKeys.Keys) if (!stillFlying.Contains(o)) landed.Add(o);
            foreach (var o in landed) missileKeys.Remove(o);
            gone.Clear();
            foreach (var kv in things)
            {
                bool on = present.Contains(kv.Key);
                if (!on && kv.Value.Kind == SpriteKind.Missile) { gone.Add(kv.Key); continue; }   // a missile's key never comes back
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

        void Add(long key, SpriteKind kind, int index, PlacedObject o, int layers, int scenes)
        {
            if (!things.TryGetValue(key, out var t))
            {
                t = new Thing { Kind = kind, Cards = new FigureCard[layers] };
                for (int layer = 0; layer < layers; layer++)
                {
                    var go = new GameObject($"{(kind == SpriteKind.Missile ? "Missile" : "Figure")} {index} {(layer == Picture ? "" : layer == Upper ? "upper layer" : "glow")}".TrimEnd());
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
            taken.Add((key, o.Col, o.Row, scenes));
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

        /// <summary>The figures' cards a click can meet (picture and upper layer, shown ones), with the figure's number.</summary>
        public IEnumerable<(GameObject Card, int Index)> Clickable()
        {
            foreach (var t in things.Values)
            {
                if (!t.Present || t.Kind != SpriteKind.Monster) continue;
                for (int layer = Picture; layer <= Upper; layer++)
                    if (t.Cards[layer] != null && t.Cards[layer].Shown) yield return (t.Cards[layer].gameObject, t.Index);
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
            t.Picture = t.Kind == SpriteKind.Missile ? SightPictures.Missile(g, t.Index, eyeX, eyeY) : SightPictures.Figure(g, t.Index, eyeX, eyeY);
            t.PictureFrame = Time.frameCount;
            t.PictureCamera = cam;
            return t.Picture;
        }

        internal bool Drawn(int entry) => entry >= 0 && cache.IsDrawn(entry);

        /// <summary>
        /// What the shader needs for layer <paramref name="layer"/> of <paramref name="t"/> beyond the card's depth: what
        /// the figure's type adds to the shade index (type +0x27; 0 for a missile), and the size's numerator, rounding and
        /// denominator: the two-layer figure's picture and upper layer are drawn at the smaller size, its glow at the
        /// distance (view_draw_sprites).
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        internal Vector4 ShadeOf(Thing t, int layer, SpritePicture p)
        {
            int add = t.Kind == SpriteKind.Monster && g?.Here != null && t.Index < g.Here.Monsters.Count ? g.TypeOf(t.Index).Shade : 0;
            bool smaller = layer != Halo && p.Scale != 1;
            return smaller ? new Vector4(add, DrawList.TwoLayerScaleNum, DrawList.TwoLayerScaleRound, DrawList.TwoLayerScaleDen)
                           : new Vector4(add, 1, 0, 1);
        }
        internal Material MaterialOf(int entry) => cache.Material(entry);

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

        internal int UpperLift => upperLift;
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

        /// <summary>The thing's number in the state's list (figures) or missiles.</summary>
        public int Index => thing != null ? thing.Index : -1;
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

        public void FaceCamera(Camera cam)
        {
            if (this == null || owner == null) return;
            var parent = transform.parent;
            Vector3 eye = parent != null ? parent.InverseTransformPoint(cam.transform.position) : cam.transform.position;
            var p = owner.PictureOf(thing, cam, eye);
            int entry = layer == FigureCards.Picture ? p.Image : layer == FigureCards.Upper ? p.UpperImage : p.HaloImage;
            Entry = owner.Drawn(entry) ? entry : -1;
            if (Entry < 0)
            {
                meshRenderer.enabled = false;   // the original draws nothing for it
                return;
            }
            float size = layer == FigureCards.Halo ? 1f : (float)p.Scale;   // the glow is drawn at the figure's distance (view_draw_sprites)
            meshRenderer.enabled = true;
            meshRenderer.sharedMaterial = owner.MaterialOf(entry);
            shadeBlock ??= new MaterialPropertyBlock();
            shadeBlock.SetVector(SpriteShadeId, owner.ShadeOf(thing, layer, p));
            meshRenderer.SetPropertyBlock(shadeBlock);
            transform.localScale = owner.ScaleOf(entry, size);
            float top = owner.TopOf(size, layer == FigureCards.Upper ? owner.UpperLift : 0);
            var at = new Vector3(Anchor.x, top, Anchor.y);
            if (parent != null) at = parent.TransformPoint(at);
            // The original projects a sprite as if it stood 1/8 cell nearer (view_project_point), as SpriteViews does.
            bool faced = SpriteFacing.Facing(cam, out var r);
            if (faced) transform.rotation = r;
            Vector3 f = cam.transform.forward;
            f.y = 0;
            // the layers in the original's order: the upper layer, then the picture, then the glow over them
            float order = layer == FigureCards.Upper ? 0 : layer == FigureCards.Picture ? 1 : 2;
            transform.position = faced ? at - f.normalized * (owner.TowardsCamera + order * FigureCards.LayerStep * owner.CellSize) : at;
        }
    }
}
