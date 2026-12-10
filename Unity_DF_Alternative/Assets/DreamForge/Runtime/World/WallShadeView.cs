// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace DreamForge.World
{
    /// <summary>
    /// The original's distance shading of walls (S): the shade pairs of WallShade.Table as a texture the wall shader reads
    /// (shader keyword _WALLSHADE_ON, LevelTextureCache.WallShading), and per camera the values it needs: only the eye
    /// shades (the view from above shows the walls as they are), the eye's view direction, its focal lengths (the
    /// original's 256 x 256 pixel grid for the dithering, from view space, so mouse look's shift of the picture moves the
    /// grid with the walls) and the projection's wall scale.
    /// </summary>
    public sealed class WallShadeView
    {
        static readonly int TableId = Shader.PropertyToID("_DFWallShadeTable");
        static readonly int ParamsId = Shader.PropertyToID("_DFWallShadeParams");
        static readonly int FocalId = Shader.PropertyToID("_DFWallShadeFocal");
        static readonly int ForwardId = Shader.PropertyToID("_DFWallShadeForward");

        readonly Camera eye;
        readonly ViewTables tables;
        readonly Texture2D table;
        (int light, int dark) built = (-1, -1);
        float cellsPerUnit;

        /// <summary>True: the eye shades its walls (the picture behind the view is on).</summary>
        public bool On { get; set; }
        public Camera Eye => eye;

        public WallShadeView(Camera eye, ViewTables tables)
        {
            this.eye = eye;
            this.tables = tables;
            table = new Texture2D(tables.ShadeMax + 3, 1, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "Wall shade pairs", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            Shader.SetGlobalTexture(TableId, table);
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        /// <summary>The pairs for <paramref name="light"/> and <paramref name="dark"/> (built again only when they change).</summary>
        public void Refresh(int light, int dark, int[] lightLevelScale, float cellSize)
        {
            cellsPerUnit = 1f / cellSize;
            if (built == (light, dark)) return;
            var s = RowShade.Build(tables, lightLevelScale, light, dark);
            table.SetPixelData(WallShade.Table(s, shadeClass: 0), 0);   // S's map has class 0 on every wall cell
            table.Apply(false, false);
            Shader.SetGlobalTexture(TableId, table);
            built = (light, dark);
        }

        void OnBeginCamera(ScriptableRenderContext context, Camera cam)
        {
            bool shade = On && cam == eye && eye != null;
            Shader.SetGlobalVector(ParamsId, new Vector4(shade ? 1f : 0f, tables.WallScale, ViewTables.OneCell * cellsPerUnit, tables.ShadeMax + 3));
            if (!shade) return;
            var m = cam.projectionMatrix;   // LevelLoader.ShiftPicture changes only m12; the focal lengths stay the original's
            Shader.SetGlobalVector(FocalId, new Vector4(m.m00, m.m11, 0f, 0f));
            Vector3 f = cam.transform.forward;
            f.y = 0;
            f = f.sqrMagnitude > 1e-8f ? f.normalized : Vector3.forward;
            Shader.SetGlobalVector(ForwardId, new Vector4(f.x, 0f, f.z, 0f));
        }

        public void Destroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            Shader.SetGlobalVector(ParamsId, Vector4.zero);
            Object.Destroy(table);
        }
    }
}
