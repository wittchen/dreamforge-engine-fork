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
    /// (<see cref="EyeOnlyLayer"/>). The picture is drawn again only when the party's spot within its cell, its
    /// facing, the light, the level or the side mouse look tilts to change. The texture is taller than the window by
    /// <see cref="ViewShift.MaxRows"/> rows above and below: the rows a tilt shows beyond the window
    /// (ViewBackdrop.DrawBeyond), drawn only on the side the view tilts to and otherwise transparent.
    /// </summary>
    public sealed class ViewBackdropView
    {
        /// <summary>Layers (ProjectSettings/TagManager.asset): meshes only the view from above shows, and the picture only the eye shows.</summary>
        public const string MapOnlyLayerName = "DF Map Only", EyeOnlyLayerName = "DF Eye Only";
        public static int MapOnlyLayer => LayerMask.NameToLayer(MapOnlyLayerName);
        public static int EyeOnlyLayer => LayerMask.NameToLayer(EyeOnlyLayerName);

        readonly GameObject quad;
        readonly Material material;
        readonly Texture2D texture;
        /// <summary>Rows of the texture: the window and the rows beyond it on either side.</summary>
        const int Rows = ViewBackdrop.Size + 2 * ViewShift.MaxRows;
        readonly Color32[] pixels = new Color32[ViewBackdrop.Size * Rows];
        readonly ViewBackdrop.Scene scene = new ViewBackdrop.Scene();
        readonly IndexedCanvas canvas = new IndexedCanvas(ViewBackdrop.Size, ViewBackdrop.Size);   // drawn into again, no garbage per frame
        readonly IndexedCanvas beyond = new IndexedCanvas(ViewBackdrop.Size, ViewShift.MaxRows);
        (int light, int dark) shaded = (-1, -1);
        Palette palette;
        (int level, int subX, int subY, int facing, int light, int dark, int tilt) drawn = (-1, 0, 0, 0, 0, 0, 0);

        public ViewBackdropView(Camera eye, Material baseMaterial)
        {
            texture = new Texture2D(ViewBackdrop.Size, Rows, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "View backdrop", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            material = new Material(baseMaterial) { name = "View backdrop", hideFlags = HideFlags.DontSave, mainTexture = texture };
            material.EnableKeyword("_ALPHATEST_ON");   // a pixel the original leaves alone (Clear) shows what the camera clears to
            material.SetFloat("_AlphaClip", 1f);
            material.SetFloat("_ZWrite", 0f);
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Background;

            quad = new GameObject("View backdrop") { layer = EyeOnlyLayer };
            quad.transform.SetParent(eye.transform, false);
            var mesh = new Mesh { name = "View backdrop", hideFlags = HideFlags.DontSave };
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 3, 2, 0, 2, 1 };   // clockwise as the camera sees it
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);   // never culled
            quad.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = quad.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>
        /// The level's tables and textures: floor and ceiling tiles from RES4 (texture base + header numbers), the
        /// ceiling only without a sky; the sky set and its pictures and the hour (fixed from the save) on a level with a
        /// sky. Forces a redraw.
        /// </summary>
        public void SetLevel(ViewTables tables, LevelHeader header, IndexedImage floor, IndexedImage ceiling, Palette palette,
                             ViewLayout layout, SkySet sky, System.Func<int, Picture> skyPicture, int hour)
        {
            scene.Tables = tables;
            scene.Header = header;
            scene.Floor = floor;
            scene.Ceiling = ceiling;
            scene.Layout = layout;
            scene.Sky = sky;
            scene.SkyPicture = skyPicture;
            scene.Hour = hour;
            this.palette = palette;
            drawn.level = -1;
            shaded = (-1, -1);
        }

        /// <summary>
        /// Draws the picture for the party at (<paramref name="x"/>, <paramref name="y"/>) in cells, facing
        /// <paramref name="facing"/> (the original's degrees), at <paramref name="light"/> and <paramref name="dark"/>,
        /// with the rows beyond the window on the side mouse look tilts to (<paramref name="tilt"/>: 1 looking down,
        /// -1 up, 0 level), when any of them changed; places the quad to fill the view at <paramref name="projection"/>.
        /// </summary>
        public void Refresh(int level, double x, double y, int facing, int light, int dark, int[] lightLevelScale,
                            ViewProjection projection, Camera eye, int tilt)
        {
            int px = (int)System.Math.Round(x * 65536), py = (int)System.Math.Round(y * 65536);
            var now = (level, (px & 0xFFFF) >> 8, (py & 0xFFFF) >> 8, facing, light, dark, tilt);
            if (now != drawn)
            {
                int tiltDrawn = drawn.tilt;
                drawn = now;
                if (shaded != (light, dark)) { scene.Shade = RowShade.Build(scene.Tables, lightLevelScale, light, dark); shaded = (light, dark); }
                scene.PartyX = px;
                scene.PartyY = py;
                scene.Facing = facing;
                ViewBackdrop.Draw(scene, canvas);
                Copy(canvas, ViewShift.MaxRows);
                if (tiltDrawn != 0 && tiltDrawn != tilt)
                {
                    beyond.Fill(IndexedCanvas.Clear);
                    Copy(beyond, BeyondTop(tiltDrawn));
                }
                if (tilt != 0)
                {
                    ViewBackdrop.DrawBeyond(scene, beyond, below: tilt > 0);
                    Copy(beyond, BeyondTop(tilt));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false);
            }
            // Half the view at distance d is d / focal length across and down; close to the far plane, drawn first. The
            // texture's rows beyond the window reach past the view.
            float d = eye.farClipPlane * 0.9f;
            quad.transform.localPosition = new Vector3(0, 0, d);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(2f * d / (float)projection.FocalX,
                                                    2f * d / (float)projection.FocalY * Rows / ViewBackdrop.Size, 1f);
        }

        /// <summary>The texture row (counted from the top) where the rows beyond the window on the side of <paramref name="tilt"/> begin.</summary>
        static int BeyondTop(int tilt) => tilt > 0 ? ViewShift.MaxRows + ViewBackdrop.Size : 0;

        /// <summary>Copies <paramref name="c"/> into the texture's pixels from row <paramref name="top"/> (counted from the top) down.</summary>
        void Copy(IndexedCanvas c, int top)
        {
            int n = c.Width;
            for (int row = 0; row < c.Height; row++)
            for (int col = 0; col < n; col++)
            {
                short k = c.Px[row * n + col];
                int p = k * 3;
                // Texture rows run bottom up, the canvas top down.
                pixels[(Rows - 1 - top - row) * n + col] = k < 0 ? new Color32(0, 0, 0, 0)
                    : new Color32(palette.Rgb[p], palette.Rgb[p + 1], palette.Rgb[p + 2], 255);
            }
        }

        public void SetVisible(bool on) { if (quad.activeSelf != on) quad.SetActive(on); }

        public void Destroy()
        {
            UnityEngine.Object.Destroy(quad.GetComponent<MeshFilter>().sharedMesh);
            UnityEngine.Object.Destroy(quad);
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(texture);
        }
    }
}
