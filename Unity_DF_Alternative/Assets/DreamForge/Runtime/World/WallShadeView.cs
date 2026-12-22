// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace DreamForge.World
{
    /// <summary>
    /// The original's distance shading of walls, decals and sprites (S): the shade pairs of WallShade.Table (one row per
    /// shade class, which the frame's lights raise per wall cell) and the decals'
    /// row shade (RowShade.DecalRow) as textures the level shader reads (shader keyword _WALLSHADE_ON,
    /// LevelTextureCache.WallShading), and per camera the values it needs: only the eye
    /// shades (the view from above shows the walls as they are), the eye's view direction, its focal lengths (the
    /// original's 256 x 256 pixel grid for the dithering, from view space, so mouse look's shift of the picture moves the
    /// grid with the walls) and the projection's wall scale.
    /// </summary>
    public sealed class WallShadeView
    {
        static readonly int TableId = Shader.PropertyToID("_DFWallShadeTable");
        static readonly int RowTableId = Shader.PropertyToID("_DFRowShadeTable");
        static readonly int ParamsId = Shader.PropertyToID("_DFWallShadeParams");
        static readonly int FocalId = Shader.PropertyToID("_DFWallShadeFocal");
        static readonly int ForwardId = Shader.PropertyToID("_DFWallShadeForward");
        static readonly int LightCellsId = Shader.PropertyToID("_DFWallLightCells");
        static readonly int LightId = Shader.PropertyToID("_DFWallLight");
        static readonly int LightSizeId = Shader.PropertyToID("_DFWallLightSize");

        /// <summary>
        /// The shade classes the table has a row for: a wall cell's class (the map's plus the frame's lights) is kept below
        /// this. WallShade.Pair gives every class from 9 to 127 the same pair as 15 (S's tables, every light level, darkness
        /// and size; data probe 21.12.2026); 128 would need some 26 of the strongest lights on one cell.
        /// </summary>
        public const int Classes = 16;

        readonly Camera eye;
        readonly ViewTables tables;
        readonly Texture2D table, rowTable;
        Texture2D cells;          // the shade class of each map cell, in r (SceneFrame.WallClasses)
        byte[] cellBytes;
        readonly byte[] rows = new byte[RowShade.WindowRows];
        (int light, int dark) built = (-1, -1);
        float cellsPerUnit;

        /// <summary>True: the eye shades its walls (the picture behind the view is on).</summary>
        public bool On { get; set; }
        public Camera Eye => eye;

        public WallShadeView(Camera eye, ViewTables tables)
        {
            this.eye = eye;
            this.tables = tables;
            table = new Texture2D(tables.ShadeMax + 3, Classes, TextureFormat.RGBA32, mipChain: false, linear: true)
            {
                name = "Wall shade pairs", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            rowTable = new Texture2D(RowShade.WindowRows, 1, TextureFormat.R8, mipChain: false, linear: true)
            {
                name = "Decal row shade", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            Shader.SetGlobalTexture(TableId, table);
            Shader.SetGlobalTexture(RowTableId, rowTable);
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        /// <summary>The pairs and row shades for <paramref name="light"/> and <paramref name="dark"/> (built again only when they change).</summary>
        public void Refresh(int light, int dark, int[] lightLevelScale, float cellSize)
        {
            cellsPerUnit = 1f / cellSize;
            if (built == (light, dark)) return;
            var s = RowShade.Build(tables, lightLevelScale, light, dark);
            var pairs = new byte[table.width * 4 * Classes];   // one row per shade class (view_add_light_source)
            for (int c = 0; c < Classes; c++) WallShade.Table(s, c).CopyTo(pairs, c * table.width * 4);
            table.SetPixelData(pairs, 0);
            table.Apply(false, false);
            for (int r = 0; r < rows.Length; r++) rows[r] = (byte)s.DecalRow(r);
            rowTable.SetPixelData(rows, 0);
            rowTable.Apply(false, false);
            Shader.SetGlobalTexture(TableId, table);
            Shader.SetGlobalTexture(RowTableId, rowTable);
            built = (light, dark);
        }

        /// <summary>
        /// The shade class each wall cell is drawn with in this frame (<paramref name="classes"/> by map cell, the rest 0) on
        /// a map of <paramref name="width"/> x <paramref name="height"/> cells whose cell (0, 0) starts at
        /// <paramref name="origin"/>; the wall shader reads the class of the cell just behind a wall's face.
        /// </summary>
        public void SetCells(int width, int height, System.Collections.Generic.IReadOnlyDictionary<int, int> classes, Vector3 origin, float cellSize)
        {
            if (width <= 0 || height <= 0) return;
            if (cells == null || cells.width != width || cells.height != height)
            {
                if (cells != null) Object.Destroy(cells);
                cells = new Texture2D(width, height, TextureFormat.R8, mipChain: false, linear: true)
                {
                    name = "Wall shade classes", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                };
                cellBytes = new byte[width * height];
            }
            System.Array.Clear(cellBytes, 0, cellBytes.Length);
            foreach (var kv in classes)
                if (kv.Key >= 0 && kv.Key < cellBytes.Length) cellBytes[kv.Key] = (byte)Mathf.Clamp(kv.Value, 0, Classes - 1);
            cells.SetPixelData(cellBytes, 0);
            cells.Apply(false, false);
            Shader.SetGlobalTexture(LightCellsId, cells);
            Shader.SetGlobalVector(LightId, new Vector4(origin.x, origin.z, 1f / cellSize, 1f));
            Shader.SetGlobalVector(LightSizeId, new Vector4(width, height, 0f, 0f));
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
            Shader.SetGlobalVector(LightId, Vector4.zero);
            if (cells != null) Object.Destroy(cells);
            Object.Destroy(table);
            Object.Destroy(rowTable);
        }
    }
}
