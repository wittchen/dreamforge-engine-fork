// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// The picture behind the 3D view (S, #9): the floor and the ceiling or sky as the original draws them before the walls
    /// (ViewBackdrop, in the original's 256 x 256 pixels and row shading), on a quad that fills the eye camera's view
    /// behind everything else. The eye then doesn't see the level's floor and ceiling meshes (layer
    /// <see cref="MapOnlyLayer"/>: only the view from above shows them); the view from above doesn't see the quad
    /// (<see cref="EyeOnlyLayer"/>). The picture is drawn again only when the party's spot, the camera's
    /// facing (both also between the simulation's steps), the light, the level, the options Floors, Ceiling and Sky or the side mouse look tilts to change. While mouse look tilts the view, a second,
    /// taller quad behind the first shows the rows beyond the window (ViewBackdrop.DrawBeyond) on the side it tilts to;
    /// without a tilt it is hidden, so the window's picture reaches the screen exactly as it did without mouse look.
    /// </summary>
    public sealed class ViewBackdropView
    {
        /// <summary>Layers (ProjectSettings/TagManager.asset): meshes only the view from above shows, and the picture only the eye shows.</summary>
        public const string MapOnlyLayerName = "DF Map Only", EyeOnlyLayerName = "DF Eye Only";
        public static int MapOnlyLayer => LayerMask.NameToLayer(MapOnlyLayerName);
        public static int EyeOnlyLayer => LayerMask.NameToLayer(EyeOnlyLayerName);

        readonly GameObject quad, beyondQuad;
        readonly Mesh quadMesh, beyondMesh;
        readonly Material material, beyondMaterial;
        readonly Texture2D texture, beyondTexture;
        readonly Color32[] pixels = new Color32[ViewBackdrop.Size * ViewBackdrop.Size];
        /// <summary>Rows of the second quad's texture: the window and the rows beyond it on either side.</summary>
        const int BeyondRows = ViewBackdrop.Size + 2 * ViewShift.MaxRows;
        readonly Color32[] beyondPixels = new Color32[ViewBackdrop.Size * BeyondRows];
        readonly ViewBackdrop.Scene scene = new ViewBackdrop.Scene();
        readonly IndexedCanvas canvas = new IndexedCanvas(ViewBackdrop.Size, ViewBackdrop.Size);   // drawn into again, no garbage per frame
        readonly IndexedCanvas beyond = new IndexedCanvas(ViewBackdrop.Size, ViewShift.MaxRows);
        /// <summary>The side whose rows beyond the window <see cref="beyondPixels"/> holds (1 below, -1 above, 0 none).</summary>
        int beyondSide;
        (int light, int dark, int darkness) shaded = (-1, -1, 0);
        Palette palette;
        (int level, int x, int y, double facing, int light, int dark, int darkness, int tilt) drawn = (-1, 0, 0, 0, 0, 0, 0, 0);

        /// <summary>The quad that fills the eye's view and what its picture shows, for HD pictures laid over it (HdFloorView).</summary>
        public Transform Picture => quad.transform;
        public ViewBackdrop.Scene Scene => scene;

        public ViewBackdropView(Camera eye, Material baseMaterial)
        {
            texture = new Texture2D(ViewBackdrop.Size, ViewBackdrop.Size, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "View backdrop", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            material = new Material(baseMaterial) { name = "View backdrop", hideFlags = HideFlags.DontSave, mainTexture = texture };
            material.EnableKeyword("_ALPHATEST_ON");   // a pixel the original leaves alone (Clear) shows what the camera clears to
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_ZWrite", 0f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Background;
            quad = Quad("View backdrop", eye.transform, material, out quadMesh);

            // The rows beyond the window on a quad of their own, drawn before the window's (one queue earlier), which then
            // covers it. Its texture has the window's rows too, so a screen row at the seam that the window's quad leaves
            // to it shows the window's edge rather than the camera's clear colour.
            beyondTexture = new Texture2D(ViewBackdrop.Size, BeyondRows, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "View backdrop beyond", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            beyondMaterial = new Material(material) { name = "View backdrop beyond", hideFlags = HideFlags.DontSave, mainTexture = beyondTexture };
            beyondMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Background - 1;
            beyondQuad = Quad("View backdrop beyond", quad.transform, beyondMaterial, out beyondMesh);
            beyondQuad.transform.localScale = new Vector3(1f, (float)BeyondRows / ViewBackdrop.Size, 1f);
            beyondQuad.SetActive(false);
        }

        /// <summary>A unit quad facing the eye, child of <paramref name="parent"/>, on the eye's own layer.</summary>
        internal static GameObject Quad(string name, Transform parent, Material m, out Mesh mesh)
        {
            var go = new GameObject(name) { layer = EyeOnlyLayer };
            go.transform.SetParent(parent, false);
            mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 3, 2, 0, 2, 1 };   // clockwise as the camera sees it
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);   // never culled
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>
        /// The level's tables and textures: floor and ceiling tiles from RES4 (texture base + header numbers), the
        /// ceiling only without a sky; the sky set, its objects as the hours left them and its pictures on a level with a
        /// sky. Forces a redraw.
        /// </summary>
        public void SetLevel(ViewTables tables, LevelHeader header, IndexedImage floor, IndexedImage ceiling, Palette palette,
                             ViewLayout layout, SkySet sky, SkyObject[] skyObjects, System.Func<int, Picture> skyPicture)
        {
            scene.Tables = tables;
            scene.Header = header;
            scene.Floor = floor;
            scene.Ceiling = ceiling;
            scene.Layout = layout;
            scene.Sky = sky;
            scene.SkyPicture = skyPicture;
            scene.SkyObjects = skyObjects;
            this.palette = palette;
            drawn.level = -1;
            shaded = (-1, -1, 0);
        }

        HdSkyView hdSky;

        /// <summary>
        /// The sky's HD pictures (<see cref="HdSkyView"/>) in palette set <paramref name="set"/>, after <see cref="SetLevel"/>;
        /// nothing when <paramref name="art"/> has no file for them.
        /// </summary>
        public void SetHdSky(HdArt art, ColorsFile colors, int set)
        {
            string res = scene.Layout?.SkyPictures;
            if (res == null || !art.HasAny(res))     // also when the pictures are the original's from now on (HdArt.Off)
            {
                hdSky?.Destroy();
                hdSky = null;
                return;
            }
            hdSky ??= new HdSkyView(art, res, quad.transform, material);
            hdSky.SetColours(colors, set, palette);
        }

        byte[] colours;
        bool foggy;

        /// <summary>
        /// The colours of the shade steps (ShadeTables.Zone; null: a step takes one off the colour's number), the one colour of
        /// the ceiling and sky (-1: none) and the lightning in the sky; a change forces a redraw.
        /// </summary>
        public void SetColours(byte[] stepColours, int ceilingFill, SkyFlash flash)
        {
            if (colours == stepColours && scene.CeilingFill == ceilingFill && scene.Flash.Equals(flash)) return;
            if (colours != stepColours) shaded = (-1, -1, 0);   // its colour maps are the tables'
            colours = stepColours;
            scene.CeilingFill = ceilingFill;
            scene.Flash = flash;
            drawn.level = -1;
        }

        /// <summary>Another floor tile for the level shown (an animated one); forces a redraw.</summary>
        public void SetFloor(IndexedImage floor)
        {
            if (scene.Floor == floor) return;
            scene.Floor = floor;
            drawn.level = -1;
        }

        /// <summary>
        /// The original's options Floors, Ceiling and Sky (ViewBackdrop.Scene.FloorsOn, CeilingOn, SkyOn) and whether floor and
        /// ceiling lie as the original draws them (OriginalRows); a change forces a redraw.
        /// </summary>
        public void SetOptions(bool floors, bool ceiling, bool sky, bool originalRows)
        {
            if (scene.FloorsOn == floors && scene.CeilingOn == ceiling && scene.SkyOn == sky && scene.OriginalRows == originalRows) return;
            scene.OriginalRows = originalRows;
            scene.FloorsOn = floors;
            scene.CeilingOn = ceiling;
            scene.SkyOn = sky;
            drawn.level = -1;
        }

        /// <summary>
        /// Draws the picture for the party at (<paramref name="x"/>, <paramref name="y"/>) in cells, facing
        /// <paramref name="facing"/> (the game's degrees, also between whole ones), at <paramref name="light"/>, <paramref name="dark"/> and <paramref name="darkness"/>,
        /// with the rows beyond the window on the side mouse look tilts to (<paramref name="tilt"/>: 1 looking down,
        /// -1 up, 0 level), when any of them changed; places the quad to fill the view at <paramref name="projection"/>.
        /// </summary>
        public void Refresh(int level, double x, double y, double facing, int light, int dark, int darkness, int[] lightLevelScale,
                            ViewProjection projection, Camera eye, int tilt, bool fog = false)
        {
            int px = (int)System.Math.Round(x * 65536), py = (int)System.Math.Round(y * 65536);
            var now = (level, px, py, facing, light, dark, darkness, tilt);
            if (now != drawn || fog != foggy)
            {
                drawn = now;
                if (shaded != (light, dark, darkness) || fog != foggy) { scene.Shade = RowShade.Build(scene.Tables, lightLevelScale, light, dark, LevelTextures.Rows(scene.Header), darkness, fog); shaded = (light, dark, darkness); foggy = fog; }
                scene.Shade.Colours = colours;
                scene.PartyX = px;
                scene.PartyY = py;
                scene.Facing = facing;
                scene.EyeBehind = projection.EyeBehind;
                ViewBackdrop.Draw(scene, canvas);
                Copy(canvas, pixels, ViewBackdrop.Size, 0);
                texture.SetPixels32(pixels);
                texture.Apply(false);
                if (tilt != 0)
                {
                    Copy(canvas, beyondPixels, BeyondRows, ViewShift.MaxRows);
                    if (beyondSide != 0 && beyondSide != tilt)
                    {
                        beyond.Fill(IndexedCanvas.Clear);
                        Copy(beyond, beyondPixels, BeyondRows, BeyondTop(beyondSide));
                    }
                    ViewBackdrop.DrawBeyond(scene, beyond, below: tilt > 0);
                    Copy(beyond, beyondPixels, BeyondRows, BeyondTop(tilt));
                    beyondSide = tilt;
                    beyondTexture.SetPixels32(beyondPixels);
                    beyondTexture.Apply(false);
                }
                hdSky?.Refresh(canvas, tilt < 0 ? beyond : null);
            }
            if (beyondQuad.activeSelf != (tilt != 0)) beyondQuad.SetActive(tilt != 0);
            // Half the view at distance d is d / focal length across and down; close to the far plane, drawn first.
            float d = eye.farClipPlane * 0.9f;
            quad.transform.localPosition = new Vector3(0, 0, d);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(2f * d / (float)projection.FocalX, 2f * d / (float)projection.FocalY, 1f);
        }

        /// <summary>The row of the second quad's texture (counted from the top) where the rows beyond the window on the side of <paramref name="tilt"/> begin.</summary>
        static int BeyondTop(int tilt) => tilt > 0 ? ViewShift.MaxRows + ViewBackdrop.Size : 0;

        /// <summary>
        /// Copies <paramref name="c"/> into <paramref name="to"/>, a texture's pixels <paramref name="rows"/> high, from
        /// row <paramref name="top"/> (counted from the top) down.
        /// </summary>
        void Copy(IndexedCanvas c, Color32[] to, int rows, int top)
        {
            int n = c.Width;
            for (int row = 0; row < c.Height; row++)
            for (int col = 0; col < n; col++)
            {
                short k = c.Px[row * n + col];
                int p = k * 3;
                // Texture rows run bottom up, the canvas top down.
                to[(rows - 1 - top - row) * n + col] = k < 0 ? new Color32(0, 0, 0, 0)
                    : new Color32(palette.Rgb[p], palette.Rgb[p + 1], palette.Rgb[p + 2], 255);
            }
        }

        public void SetVisible(bool on) { if (quad.activeSelf != on) quad.SetActive(on); }
        public bool Visible => quad.activeSelf;

        /// <summary>
        /// Frees the quads, their meshes, materials and textures. When the play mode ends, the scene may have destroyed the
        /// quads with the eye camera already (they are its children); the meshes are held here, so they are freed either way.
        /// </summary>
        public void Destroy()
        {
            hdSky?.Destroy();
            UnityEngine.Object.Destroy(beyondMesh);
            UnityEngine.Object.Destroy(quadMesh);
            if (quad != null) UnityEngine.Object.Destroy(quad);   // and the second quad, its child
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(beyondMaterial);
            UnityEngine.Object.Destroy(texture);
            UnityEngine.Object.Destroy(beyondTexture);
        }
    }
}
