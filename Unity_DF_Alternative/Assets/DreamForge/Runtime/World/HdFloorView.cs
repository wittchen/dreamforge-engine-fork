// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// HD pictures of the floor's and the ceiling's tile in the eye's view: a quad each over its half of the picture behind
    /// the view (ViewBackdropView), whose shader finds every pixel's place on the tile as that picture does
    /// (FloorPlane) and darkens it as the original darkens the tile in that row (ShadedPicture). Drawn after that picture, whose
    /// floor or ceiling it covers, and before everything else. A tile without a file, or a half that shows no tile (sky, a
    /// colour), leaves the picture behind as it is. The quads go on beyond the window, for mouse look.
    /// </summary>
    public sealed class HdFloorView
    {
        /// <summary>One of the two halves; its row 0 is the window's edge, row 128 the horizon.</summary>
        sealed class Half
        {
            public GameObject Quad;
            public Mesh Mesh;
            public Material Material;
            public Texture2D Steps;
            public RowShade StepsOf;
        }

        static readonly int LinesId = Shader.PropertyToID("_Lines"), PlaceId = Shader.PropertyToID("_Place"), StepsId = Shader.PropertyToID("_RowSteps"),
                            IndexId = Shader.PropertyToID("_IndexTex"), PaletteId = Shader.PropertyToID("_PaletteTex");

        readonly Half floor, ceiling;
        /// <summary>The HD files by path, repeating.</summary>
        readonly Dictionary<string, Texture2D> tiles = new Dictionary<string, Texture2D>();
        /// <summary>The files that couldn't be read, left alone until the cache tries its own again (<see cref="LevelTextureCache.OverrideTries"/>).</summary>
        readonly HashSet<string> unread = new HashSet<string>();
        (LevelTextureCache Cache, int Tries) unreadOf;

        /// <param name="picture">The quad of the picture behind the view (ViewBackdropView.Picture), which fills the eye's view.</param>
        public HdFloorView(Transform picture)
        {
            var shader = Resources.Load<Shader>("HdFloor");
            if (shader == null)
            {
                Debug.LogWarning("[HD] shader HdFloor not found: floor and ceiling stay original");
                return;
            }
            floor = Make("HD floor", picture, shader, ceiling: false);
            ceiling = Make("HD ceiling", picture, shader, ceiling: true);
        }

        static Half Make(string name, Transform picture, Shader shader, bool ceiling)
        {
            const float horizon = FloorPlane.HorizonRow, beyond = -ViewShift.HalfWindow;     // rows from the window's edge
            float Y(float row) => ceiling ? 0.5f - row / ViewBackdrop.Size : row / ViewBackdrop.Size - 0.5f;
            float low = ceiling ? horizon : beyond, high = ceiling ? beyond : horizon;
            var half = new Half
            {
                Quad = new GameObject(name) { layer = ViewBackdropView.EyeOnlyLayer },
                Mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave },
                Material = new Material(shader) { name = name, hideFlags = HideFlags.DontSave },
                Steps = new Texture2D(FloorPlane.HorizonRow, 1, TextureFormat.R8, mipChain: false, linear: true)
                {
                    name = name + " row steps", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                },
            };
            half.Quad.transform.SetParent(picture, false);
            half.Quad.SetActive(false);
            half.Mesh.vertices = new[] { new Vector3(-0.5f, Y(low)), new Vector3(0.5f, Y(low)), new Vector3(0.5f, Y(high)), new Vector3(-0.5f, Y(high)) };
            half.Mesh.uv = new[] { new Vector2(0, low), new Vector2(ViewBackdrop.Size, low), new Vector2(ViewBackdrop.Size, high), new Vector2(0, high) };
            half.Mesh.triangles = new[] { 0, 3, 2, 0, 2, 1 };   // clockwise as the camera sees it
            half.Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);   // never culled
            half.Material.SetTexture(StepsId, half.Steps);
            half.Material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Background + 1;     // after the picture behind the view
            half.Quad.AddComponent<MeshFilter>().sharedMesh = half.Mesh;
            var r = half.Quad.AddComponent<MeshRenderer>();
            r.sharedMaterial = half.Material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return half;
        }

        /// <summary>
        /// Shows <paramref name="floorFile"/> and <paramref name="ceilingFile"/> (null: none) where <paramref name="scene"/>, the
        /// picture behind the view as last drawn, shows the tile they stand for.
        /// <paramref name="cache"/> has the original tiles <paramref name="floorKey"/> and <paramref name="ceilingKey"/> as palette
        /// indices, and the colours of the shade steps.
        /// </summary>
        public void Show(ViewBackdrop.Scene scene, LevelTextureCache cache, int floorKey, int ceilingKey, string floorFile, string ceilingFile)
        {
            if (floor == null) return;
            if (unreadOf != (cache, cache.OverrideTries))
            {
                unreadOf = (cache, cache.OverrideTries);
                unread.Clear();
            }
            Show(floor, HdFloor.DrawsFloor(scene) ? Tile(floorFile) : null, scene, cache, floorKey);
            Show(ceiling, HdFloor.DrawsCeiling(scene) ? Tile(ceilingFile) : null, scene, cache, ceilingKey);
        }

        void Show(Half half, Texture2D picture, ViewBackdrop.Scene scene, LevelTextureCache cache, int key)
        {
            bool on = picture != null;
            var shade = scene.Shade;
            if (half.Quad.activeSelf != on) half.Quad.SetActive(on);
            if (!on) return;
            if (half.StepsOf != shade)
            {
                half.StepsOf = shade;
                var steps = new byte[FloorPlane.HorizonRow];
                for (int i = 0; i < steps.Length; i++) steps[i] = (byte)(half == ceiling ? shade.CeilingRow(i) : shade.FloorRow(i));
                half.Steps.SetPixelData(steps, 0);
                half.Steps.Apply(false);
            }
            half.Material.mainTexture = picture;
            half.Material.SetTexture(IndexId, cache.IndexTexture(key, filled: true));
            half.Material.SetTexture(PaletteId, cache.PaletteTexture(forOverrides: true));
            var plane = new FloorPlane(scene, half == ceiling);
            half.Material.SetVector(LinesId, new Vector4((float)plane.LeftU, (float)plane.LeftV, (float)plane.StepU, (float)plane.StepV));
            // the tile repeats every cell: only the place's fraction, or the shader's numbers get coarse
            half.Material.SetVector(PlaceId, new Vector4((float)(plane.EyeU - System.Math.Floor(plane.EyeU)),
                                                         (float)(plane.EyeV - System.Math.Floor(plane.EyeV)), FloorPlane.HorizonRow, 0));
        }

        Texture2D Tile(string path)
        {
            if (path == null || unread.Contains(path)) return null;
            if (tiles.TryGetValue(path, out var t)) return t;
            // a copy of its own, which repeats; the texture cache's ends at its edges, as the 3D floor's faces need it
            t = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: true, linear: false)
            {
                name = $"{System.IO.Path.GetFileName(path)} (HD floor)", filterMode = FilterMode.Trilinear, anisoLevel = 8, hideFlags = HideFlags.DontSave,
            };
            if (!HdArt.Load(t, path, markNonReadable: true))
            {
                unread.Add(path);
                return null;
            }
            t.wrapMode = TextureWrapMode.Repeat;
            return tiles[path] = t;
        }

        /// <summary>Frees the quads and what they show. When the play mode ends, the quads may be gone with the eye camera already.</summary>
        public void Destroy()
        {
            foreach (var t in tiles.Values) if (t != null) Object.Destroy(t);
            tiles.Clear();
            foreach (var half in new[] { floor, ceiling })
            {
                if (half == null) continue;
                if (half.Quad != null) Object.Destroy(half.Quad);
                Object.Destroy(half.Mesh);
                Object.Destroy(half.Material);
                Object.Destroy(half.Steps);
            }
        }
    }
}
