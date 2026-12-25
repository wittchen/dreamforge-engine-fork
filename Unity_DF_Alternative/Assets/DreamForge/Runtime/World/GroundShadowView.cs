// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// The soft shadows on the ground in the eye's view (Simulation.GroundShadow): a plane on the floor in front of the
    /// eye, which the shader GroundShadow darkens under the sprite cards of what stands there. They lie where the cards stand now,
    /// gliding or not. Only the eye sees them.
    /// </summary>
    public sealed class GroundShadowView
    {
        static readonly int LookId = Shader.PropertyToID("_Look"), CountId = Shader.PropertyToID("_Count"), SpotsId = Shader.PropertyToID("_Spots"), StrengthsId = Shader.PropertyToID("_Strengths");

        readonly GameObject plane;
        readonly Mesh mesh;
        readonly Material material;
        readonly List<ShadowSpot> spots = new List<ShadowSpot>();
        readonly HashSet<(SpriteKind, int)> seen = new HashSet<(SpriteKind, int)>();
        readonly Vector4[] sent = new Vector4[GroundShadow.Most];
        readonly float[] strengths = new float[GroundShadow.Most];

        /// <param name="parent">The level's object; its height is the floor's.</param>
        public GroundShadowView(Transform parent)
        {
            var shader = Resources.Load<Shader>("GroundShadow");
            if (shader == null)
            {
                Debug.LogWarning("[WALK] shader GroundShadow not found: no shadows on the ground");
                return;
            }
            const float reach = (float)GroundShadow.Reach;
            mesh = new Mesh { name = "Ground shadows", hideFlags = HideFlags.DontSave };
            mesh.vertices = new[] { new Vector3(-reach, 0, 0), new Vector3(-reach, 0, reach), new Vector3(reach, 0, reach), new Vector3(reach, 0, 0) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            material = new Material(shader) { name = "Ground shadows", hideFlags = HideFlags.DontSave };
            material.SetVector(LookId, new Vector4(reach, (float)GroundShadow.Fade, 0, 0));
            plane = new GameObject("Ground shadows") { layer = ViewBackdropView.EyeOnlyLayer };
            plane.transform.SetParent(parent, false);
            plane.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = plane.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void Hide()
        {
            if (plane != null && plane.activeSelf) plane.SetActive(false);
        }

        /// <summary>
        /// Lays the shadows for <paramref name="eye"/> under the cards of <paramref name="g"/>'s level, whose pictures
        /// <paramref name="sprites"/> has, drawn as <paramref name="layout"/> and <paramref name="m"/> say on walls of <paramref name="wallTexels"/> rows.
        /// </summary>
        public void Show(Camera eye, GameState g, LevelTextureCache sprites, SpriteLayout layout, SpriteMeasures m, int wallTexels)
        {
            if (plane == null) return;
            spots.Clear();
            seen.Clear();
            var level = plane.transform.parent;
            Vector3 from = eye.transform.position, right = eye.transform.right, local = level.InverseTransformPoint(from);
            if (g?.Here != null && g.DrawTables != null && sprites != null && SpriteFacing.Facing(eye, out var turn))
            {
                Vector3 ahead = turn * Vector3.forward;
                int eyeX = (int)(local.x / m.CellSize * 65536), eyeY = (int)(local.z / m.CellSize * 65536);
                double towards = m.TowardsCamera / m.CellSize, column = m.PixelTexels * m.TexelWidth / m.CellSize, height = (from.y - level.position.y) / (m.TexelHeight * wallTexels);
                foreach (var card in SpriteFacing.Cards)
                {
                    var (kind, index) = card.Shows;
                    if (kind == SpriteKind.Missile || !seen.Add((kind, index))) continue;     // a thing's layers share its shadow
                    Vector3 place = card.Place, d = (place - from) / m.CellSize;
                    double z = Vector3.Dot(d, ahead), x = Vector3.Dot(d, right);
                    // what is out of the view, which is less than a right angle wide, would only take the place of others
                    if (z <= 0 || z > GroundShadow.Reach || System.Math.Abs(x) > z + 1 || WallShadeView.Beyond(eye, place)) continue;
                    if (Foot(g, sprites, layout, wallTexels, kind, index, eyeX, eyeY, out var foot, out double above, out bool lies)) spots.Add(GroundShadow.Under(x, z, foot, column, towards, above, height, lies));
                }
                spots.Sort((a, b) => a.Ahead.CompareTo(b.Ahead));
                plane.transform.SetPositionAndRotation(new Vector3(from.x, level.position.y, from.z), turn);
                plane.transform.localScale = Vector3.one * m.CellSize;
            }
            int count = Mathf.Min(spots.Count, sent.Length);
            for (int i = 0; i < count; i++)
            {
                sent[i] = new Vector4((float)spots[i].Side, (float)spots[i].Ahead, (float)spots[i].HalfWidth, (float)(1 / spots[i].Seam));
                strengths[i] = (float)spots[i].Strength;
            }
            material.SetVectorArray(SpotsId, sent);
            material.SetFloatArray(StrengthsId, strengths);
            material.SetFloat(CountId, count);
            if (plane.activeSelf != count > 0) plane.SetActive(count > 0);
        }

        /// <summary>The foot of the picture that thing <paramref name="index"/> of <paramref name="kind"/> shows, how far above the floor it is drawn and whether the thing lies there; false when it has no shadow.</summary>
        static bool Foot(GameState g, LevelTextureCache sprites, SpriteLayout layout, int wallTexels, SpriteKind kind, int index, int eyeX, int eyeY,
                         out PictureFoot foot, out double above, out bool lies)
        {
            foot = default;
            above = 0;
            lies = false;
            var things = kind == SpriteKind.Monster ? g.Here.Monsters : kind == SpriteKind.Fixture ? g.Here.Fixtures : g.Here.FloorItems;
            if (index < 0 || index >= things.Count) return false;
            var o = things[index];
            var p = kind == SpriteKind.Monster ? SightPictures.Figure(g, index, eyeX, eyeY) : SightPictures.Placed(g, kind, index, eyeX, eyeY);
            if (!GroundShadow.Has(g.DrawTables, kind, o, p)) return false;
            foot = sprites.Foot(p.Image);
            var first = sprites.Foot(GroundShadow.FirstPicture(g.DrawTables, kind, o, kind == SpriteKind.Monster ? g.TypeOf(index) : null, p));
            if (first.Rows == 0) first = foot;
            above = GroundShadow.Above(layout, wallTexels, p.Raise, foot.Rows);
            lies = first.Lies;
            if (foot.Rows == 0 || !first.Stands && !lies) return false;
            if (kind == SpriteKind.Monster) return GroundShadow.OnGround(GroundShadow.Above(layout, wallTexels, p.Raise, first.Rows));
            bool on = GroundShadow.SetDown(g.DrawTables, layout, wallTexels, kind, o.Type, GroundShadow.ViewOf(g.DrawTables, kind, o, p.Image), p.Raise, sprites.FootRows, out double by);
            above -= by;
            return on && GroundShadow.OnGround(above);     // not the board of a table, which is set down with its legs
        }

        /// <summary>Frees the plane and what it shows. When the play mode ends, the plane may be gone with the level already.</summary>
        public void Destroy()
        {
            if (plane != null) Object.Destroy(plane);
            if (mesh != null) Object.Destroy(mesh);
            if (material != null) Object.Destroy(material);
        }
    }
}
