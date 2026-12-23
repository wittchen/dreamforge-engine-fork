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
        static readonly int DecalRaiseId = Shader.PropertyToID("_DFDecalRaise");
        static readonly int ParamsId = Shader.PropertyToID("_DFWallShadeParams");
        static readonly int FocalId = Shader.PropertyToID("_DFWallShadeFocal");
        static readonly int ForwardId = Shader.PropertyToID("_DFWallShadeForward");
        static readonly int LightCellsId = Shader.PropertyToID("_DFWallLightCells");
        static readonly int LightId = Shader.PropertyToID("_DFWallLight");
        static readonly int LightSizeId = Shader.PropertyToID("_DFWallLightSize");
        static readonly int FaceLightId = Shader.PropertyToID("_DFWallFaceLight");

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
        (int light, int dark, int wallTextures, int darkness, int eye, bool fog) built = (-1, -1, 0, 0, 0, false);
        float cellsPerUnit;

        /// <summary>The cells a ray crosses at most (ViewLayout.RayCells); what lies beyond is not drawn. 0: no end.</summary>
        public int Sight { get; set; }

        static WallShadeView current;
        Vector3 mapOrigin;

        /// <summary>Whether <paramref name="cam"/> is the eye and <paramref name="world"/> lies beyond the cells its rays cross (<see cref="Sight"/>).</summary>
        public static bool Beyond(Camera cam, Vector3 world)
        {
            var v = current;
            if (v == null || v.Sight <= 0 || !v.On || cam != v.eye || v.cellsPerUnit <= 0f) return false;
            Vector3 a = (world - v.mapOrigin) * v.cellsPerUnit, b = (cam.transform.position - v.mapOrigin) * v.cellsPerUnit;
            return Mathf.Abs(Mathf.FloorToInt(a.x) - Mathf.FloorToInt(b.x)) + Mathf.Abs(Mathf.FloorToInt(a.z) - Mathf.FloorToInt(b.z)) > v.Sight;
        }

        /// <summary>True: the eye shades its walls (the picture behind the view is on).</summary>
        public bool On { get; set; }
        public Camera Eye => eye;

        public WallShadeView(Camera eye, ViewTables tables)
        {
            this.eye = eye;
            this.tables = tables;
            current = this;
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

        /// <summary>
        /// The pairs and row shades for <paramref name="light"/>, <paramref name="dark"/>, <paramref name="darkness"/> and walls of
        /// <paramref name="wallTextures"/> textures one above the other, seen from the tables' eye (built again only when they change).
        /// </summary>
        public void Refresh(int light, int dark, int[] lightLevelScale, float cellSize, int wallTextures, int darkness, bool fog = false, bool decalsAsFloor = false)
        {
            cellsPerUnit = 1f / cellSize;
            if (built == (light, dark, wallTextures, darkness, tables.Eye, fog)) return;
            var s = RowShade.Build(tables, lightLevelScale, light, dark, wallTextures, darkness, fog);
            var pairs = new byte[table.width * 4 * Classes];   // one row per shade class (view_add_light_source)
            for (int c = 0; c < Classes; c++) WallShade.Table(s, c).CopyTo(pairs, c * table.width * 4);
            table.SetPixelData(pairs, 0);
            table.Apply(false, false);
            for (int r = 0; r < rows.Length; r++) rows[r] = (byte)(decalsAsFloor ? s.DecalRowAsFloor(r) : s.DecalRow(r));
            rowTable.SetPixelData(rows, 0);
            rowTable.Apply(false, false);
            Shader.SetGlobalTexture(TableId, table);
            Shader.SetGlobalTexture(RowTableId, rowTable);
            Shader.SetGlobalFloat(DecalRaiseId, decalsAsFloor ? 0 : RowShade.DecalRaise);
            built = (light, dark, wallTextures, darkness, tables.Eye, fog);
        }

        /// <summary>
        /// The shade class each wall cell is drawn with in this frame (<paramref name="classes"/> by map cell, the rest 0) on
        /// a map of <paramref name="width"/> x <paramref name="height"/> cells whose cell (0, 0) starts at
        /// <paramref name="origin"/>; the wall shader reads the class of the cell just behind a wall's face.
        /// </summary>
        public void SetCells(int width, int height, System.Collections.Generic.IReadOnlyDictionary<int, int> classes, Vector3 origin, float cellSize)
        {
            if (width <= 0 || height <= 0) return;
            mapOrigin = origin;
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
            Shader.SetGlobalVector(LightSizeId, new Vector4(width, height, Sight, 0f));
        }

        /// <summary>
        /// What the way a wall faces adds to its cell's class (SceneFrame.FaceLight: the faces towards x - 1, y + 1, x + 1 and
        /// y - 1); all 0 in S.
        /// </summary>
        public void SetFaces(int[] faceLight) =>
            Shader.SetGlobalVector(FaceLightId, new Vector4(faceLight[0], faceLight[1], faceLight[2], faceLight[3]));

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
            if (current == this) current = null;
            Shader.SetGlobalVector(ParamsId, Vector4.zero);
            Shader.SetGlobalVector(LightId, Vector4.zero);
            Shader.SetGlobalVector(FaceLightId, Vector4.zero);
            if (cells != null) Object.Destroy(cells);
            Object.Destroy(table);
            Object.Destroy(rowTable);
        }
    }
}
