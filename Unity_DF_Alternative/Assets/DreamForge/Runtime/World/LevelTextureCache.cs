// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DreamForge.Formats;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// Decodes RES4 textures on demand into in-memory Texture2Ds (point filtered, sRGB, no mipmaps) and
    /// one material per texture. Nothing is saved: everything is HideFlags.DontSave and destroyed with the cache.
    /// Keys: RES4 entry index, <see cref="White"/> (untextured), or <see cref="LevelTextures.Placeholder"/>.
    /// </summary>
    public sealed class LevelTextureCache : IDisposable
    {
        public const int White = -1;
        /// <summary>A key whose material writes depth but no colour: what lies behind it is hidden, the picture behind the level shows.</summary>
        public const int DepthOnly = -2;
        /// <summary>As <see cref="DepthOnly"/>, but drawn before the walls, so that none drawn earlier shows through (M's wall type that ends the view).</summary>
        public const int ViewEnd = -4;

        readonly ResFile res;
        readonly TextureLayout layout;
        Palette palette;
        byte[] colours;
        readonly Material baseMaterial;
        readonly Dictionary<int, Texture2D> textures = new Dictionary<int, Texture2D>();
        // by texture and wall shading (WallShading's answer, which follows the level: a level with the picture behind shades its walls)
        readonly Dictionary<(int Key, int Shading), Material> materials = new Dictionary<(int, int), Material>();
        readonly Dictionary<(int Key, int Shading), Material> stills = new Dictionary<(int, int), Material>();
        readonly HashSet<int> stubs = new HashSet<int>();
        readonly bool spriteCanvas;
        readonly int spriteCanvasHeight;

        /// <param name="res4">RES4; may be null when only White is needed (debug colours).</param>
        /// <param name="layout">How the game stores walls and column shapes (its profile's Textures).</param>
        /// <param name="spriteCanvas">
        /// True for sprites (RES3): a column shape keeps its own canvas (NPCs are 104 texels wide) instead of
        /// being cut to the wall size of a masked wall.
        /// </param>
        /// <param name="spriteCanvasHeight">Rows of a sprite's canvas (the profile's SpriteLayout.CanvasHeight).</param>
        public LevelTextureCache(ResFile res4, TextureLayout layout, Palette palette, Material baseMaterial, bool spriteCanvas = false,
                                 int spriteCanvasHeight = ColumnShape.CanvasHeight)
        {
            this.layout = layout;
            this.spriteCanvas = spriteCanvas;
            this.spriteCanvasHeight = spriteCanvasHeight;
            res = res4;
            this.palette = palette;
            this.baseMaterial = baseMaterial;
        }

        /// <summary>
        /// HD override folder for these entries (docs/hd-textures.md), e.g. "...\menzo_hd\RES4", or null. When a
        /// file "&lt;entry&gt;.png" is there, it is used instead of the decoded original, with bilinear filtering and
        /// mipmaps. Its size is free; the same UVs map it onto the same face. Entries without a file stay original.
        /// </summary>
        public string OverrideFolder { get; set; }

        /// <summary>
        /// Which entries the original darkens and how (Simulation.WallShade.Mode, SpriteMode): -1 not, 0 by the wall's
        /// drawn size, 1 with the nearest shade always (the textures the original leaves unshaded), 2 by the row (decals),
        /// 3 by the sprite card's depth. Null: none. A wall's material (0, 1) gets its shade steps 0 to WallShade.MostSteps
        /// as a texture array (_ShadeTex); a decal's or sprite's (2, 3) its palette indices and the palette (_IndexTex,
        /// _PaletteTex, Simulation.PaletteShade), from which the shader draws any step. Keyword _WALLSHADE_ON; the shader
        /// picks the step (WallShadeView). HD overrides are not shaded.
        /// </summary>
        public Func<int, int> WallShading { get; set; }

        /// <summary>
        /// Walls are shaded from their palette indices too, as decals and sprites are, so that other colours (<see cref="Recolour"/>)
        /// cost one small texture and no wall is built again (P, whose colours change from cell to cell).
        /// </summary>
        public bool WallsByIndex { get; set; }

        /// <summary>
        /// Draws everything shaded from now on in <paramref name="newPalette"/> with the shade steps' <paramref name="newColours"/>
        /// (Simulation.PaletteShade.Steps). Only with <see cref="WallsByIndex"/>; what a material draws as decoded is decoded again.
        /// </summary>
        public void Recolour(Palette newPalette, byte[] newColours)
        {
            bool other = newPalette != palette;
            palette = newPalette;
            colours = newColours;
            if (paletteTexture != null)
            {
                paletteTexture.SetPixelData(DreamForge.Simulation.PaletteShade.Steps(palette, colours), 0);
                paletteTexture.Apply(false, false);
            }
            if (!other) return;
            foreach (int key in textures.Keys)
            {
                if (key < 0 || originals.ContainsKey(key)) continue;
                if (plain.Contains(key)) DecodeAgain(key); else stale.Add(key);
            }
        }

        void DecodeAgain(int key)
        {
            var fresh = Decode(key);
            Graphics.CopyTexture(fresh, textures[key]);
            UnityEngine.Object.Destroy(fresh);
        }

        readonly Dictionary<int, Texture2DArray> shadeSteps = new Dictionary<int, Texture2DArray>();
        readonly Dictionary<int, Texture2D> indexTextures = new Dictionary<int, Texture2D>();
        Texture2D paletteTexture;
        readonly HashSet<int> plain = new HashSet<int>();     // the keys a material draws as decoded, not from indices
        readonly HashSet<int> stale = new HashSet<int>();     // the keys whose decoded texture is in an earlier palette; nothing draws them

        /// <summary>Entries loaded from the override folder so far.</summary>
        public System.Collections.Generic.HashSet<int> Overridden { get; } = new System.Collections.Generic.HashSet<int>();

        /// <summary>Path of the override file for <paramref name="key"/> (whether or not it exists), or null.</summary>
        public string OverridePath(int key) =>
            string.IsNullOrEmpty(OverrideFolder) || key < 0 ? null : System.IO.Path.Combine(OverrideFolder, key + ".png");

        Texture2D LoadOverride(int key)
        {
            string path = OverridePath(key);
            if (path == null || !System.IO.File.Exists(path)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, mipChain: true, linear: false)
            {
                name = $"{(spriteCanvas ? "RES3" : "RES4")} entry {key} (HD override)", filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, hideFlags = HideFlags.DontSave,
            };
            if (!t.LoadImage(System.IO.File.ReadAllBytes(path), markNonReadable: false))
            {
                Warnings.Add($"HD override {path} could not be read; using the original");
                UnityEngine.Object.Destroy(t);
                return null;
            }
            t.wrapMode = TextureWrapMode.Clamp;
            Overridden.Add(key);
            return t;
        }

        /// <summary>
        /// The original texture of <paramref name="key"/> as PNG and its size (the override is ignored), for exporting:
        /// decoded anew in the cache's palette, since the texture kept may be in an earlier one (<see cref="Recolour"/>).
        /// </summary>
        public byte[] OriginalPng(int key, out Vector2Int size)
        {
            var t = Decode(key);
            size = new Vector2Int(t.width, t.height);
            try { return ImageConversion.EncodeToPNG(t); }
            finally { UnityEngine.Object.Destroy(t); }
        }

        /// <summary>Problems met while decoding (e.g. a shape whose canvas is not 64 x 192).</summary>
        public System.Collections.Generic.List<string> Warnings { get; } = new System.Collections.Generic.List<string>();

        /// <summary>True when the key is a column shape drawn as a masked (cut-out) wall.</summary>
        public bool IsMasked(int key) =>
            key >= 0 && res != null && key < res.Entries.Count && layout.IsShape(res.Entries[key]);

        public Material Material(int key)
        {
            int shading = key >= 0 && WallShading != null ? WallShading(key) : -1;
            if (materials.TryGetValue((key, shading), out var m)) return m;
            m = new Material(baseMaterial) { name = $"Level texture {key}", hideFlags = HideFlags.DontSave };
            if (key == DepthOnly || key == ViewEnd) m.SetFloat("_ColorMask", 0f);
            Dress(m, key, shading);
            materials[(key, shading)] = m;
            return m;
        }

        readonly Dictionary<int, Material> seeThrough = new Dictionary<int, Material>();

        /// <summary>
        /// The material of sprite <paramref name="key"/> drawn see-through, half of it and half of what is behind: the original
        /// looks both colours up in a table of 256 by 256 (TABLES), which differs from that by two of 63 steps on average.
        /// </summary>
        [DreamForge.Core.NotOriginal(DreamForge.Core.NotOriginalKind.Placeholder, "half and half; the original takes the nearest colour of the palette from its mixing table")]
        public Material SeeThrough(int key)
        {
            if (seeThrough.TryGetValue(key, out var m)) return m;
            m = new Material(baseMaterial) { name = $"Level texture {key} (see-through)", hideFlags = HideFlags.DontSave };
            Dress(m, key, WallShading != null ? WallShading(key) : -1);
            m.SetFloat("_Cover", 0.5f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return seeThrough[key] = m;
        }

        readonly Dictionary<int, Material> shadows = new Dictionary<int, Material>();

        /// <summary>The material of a figure's shadow <paramref name="key"/>: drawn after floor and walls and before every other sprite, and in no one's way.</summary>
        public Material Shadow(int key)
        {
            if (shadows.TryGetValue(key, out var m)) return m;
            m = new Material(baseMaterial) { name = $"Level texture {key} (shadow)", hideFlags = HideFlags.DontSave };
            Dress(m, key, WallShading != null ? WallShading(key) : -1);
            m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest - 1;
            return shadows[key] = m;
        }

        /// <summary>A material of its own for <paramref name="key"/> that always draws it, whatever <see cref="Show"/> shows on the level's faces of that key.</summary>
        public Material Still(int key)
        {
            int shading = WallShading != null ? WallShading(key) : -1;
            if (stills.TryGetValue((key, shading), out var m)) return m;
            m = new Material(baseMaterial) { name = $"Level texture {key}", hideFlags = HideFlags.DontSave };
            Dress(m, key, shading);
            stills[(key, shading)] = m;
            return m;
        }

        // Gives a material everything that depends on the picture it draws: the texture (an HD file's when there is one), the
        // shade steps or palette indices (an HD picture is not shaded) and the cut-out of a masked wall.
        void Dress(Material m, int key, int shading)
        {
            m.mainTexture = key < 0 ? Texture2D.whiteTexture : Texture(key);
            if (shading >= 0 && key != LevelTextures.Placeholder && !originals.ContainsKey(key) && res != null && palette != null)
            {
                if (shading >= DreamForge.Simulation.WallShade.ByRow || WallsByIndex)
                {
                    m.SetFloat("_ShadeIndexed", 1f);
                    m.SetTexture("_IndexTex", IndexTexture(key));
                    m.SetTexture("_PaletteTex", PaletteTexture());
                }
                else
                    m.SetTexture("_ShadeTex", ShadeSteps(key));
                m.SetFloat("_ShadeFixed", shading);
                m.EnableKeyword("_WALLSHADE_ON");
                if (spriteCanvas && IsMasked(key))
                {
                    // the picture's half width, first column and the texture's width, for SpriteShade.Swapped in the shader
                    var shape = SpriteShape(key);
                    if (shape != null) m.SetVector("_SpriteColumns", new Vector4(shape.CanvasWidth >> 1, shape.FirstColumn, shape.Width, 0));
                }
            }
            else
            {
                m.DisableKeyword("_WALLSHADE_ON");
                if (key >= 0 && plain.Add(key) && stale.Remove(key)) DecodeAgain(key);
            }
            bool masked = IsMasked(key);
            if (masked) m.EnableKeyword("_ALPHATEST_ON"); else m.DisableKeyword("_ALPHATEST_ON");
            m.SetFloat("_AlphaClip", masked ? 1f : 0f);
            m.renderQueue = masked ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : baseMaterial.renderQueue - (key == ViewEnd ? 1 : 0);
        }

        /// <summary>
        /// Draws the faces of <paramref name="key"/> as those of <paramref name="shown"/>: a level's faces keep the keys they
        /// were built with while the original changes their wall textures every frame (level_animate_wall_textures,
        /// Simulation.WallTextureFrames). <paramref name="shown"/> equal to <paramref name="key"/> draws its own again.
        /// </summary>
        public void Show(int key, int shown)
        {
            if (key < 0 || shown < 0 || res == null || shown >= res.Entries.Count) return;
            foreach (var kv in materials)
                if (kv.Key.Key == key) Dress(kv.Value, shown, kv.Key.Shading);
        }

        /// <summary>The texture key of a material this cache made (<see cref="Material"/>); false for any other material.</summary>
        public bool KeyOf(Material m, out int key)
        {
            foreach (var kv in materials)
                if (kv.Value == m) { key = kv.Key.Key; return true; }
            key = -1;
            return false;
        }

        /// <summary>
        /// The texture drawn for <paramref name="key"/>: the HD override when there is one, otherwise the decoded
        /// original. The original is always decoded too: sizes, stubs and drawn widths come from it, so an HD
        /// file of any size changes only the detail, never a sprite's size or collision.
        /// </summary>
        public Texture2D Texture(int key)
        {
            if (textures.TryGetValue(key, out var t)) return t;
            t = Decode(key);
            var hd = LoadOverride(key);
            if (hd != null) { originals[key] = t; textures[key] = hd; return hd; }
            textures[key] = t;
            return t;
        }

        readonly Dictionary<int, Texture2D> originals = new Dictionary<int, Texture2D>();

        /// <summary>
        /// The decoded original of <paramref name="key"/> (also when an override is drawn), for its size and which of its
        /// texels are drawn: its colours may be those of an earlier palette (<see cref="Recolour"/>).
        /// </summary>
        Texture2D Original(int key)
        {
            var t = Texture(key);
            return originals.TryGetValue(key, out var o) ? o : t;
        }

        Texture2D Decode(int key)
        {
            Texture2D t;
            if (key == LevelTextures.Placeholder || res == null || palette == null)
                t = Make(2, 2, new byte[] { 255, 0, 255, 255, 40, 0, 40, 255, 40, 0, 40, 255, 255, 0, 255, 255 }, "placeholder");
            else if (IsMasked(key) && spriteCanvas)
            {
                byte[] rgba = SpriteRgba(key, out int w, out int h);
                t = Make(w, h, rgba, $"RES3 entry {key} (sprite)");
            }
            else if (IsMasked(key))
                t = Make(WallTexture.WallWidth, layout.WallHeight, MaskedWallRgba(key), $"RES4 entry {key} (masked)");
            else
            {
                var img = WallTexture.Decode(res, res.Entries[key], layout).Image;
                t = Make(img.Width, img.Height, img.ToRgba(palette), $"RES4 entry {key}");
            }
            return t;
        }

        /// <summary>
        /// The entry drawn darker by 0 to WallShade.MostSteps steps: each palette index less the step, as the original
        /// subtracts the shade from the index (its palettes are ordered in ramps). Transparent texels stay transparent.
        /// The entry is decoded once; only the palette changes per step.
        /// </summary>
        Texture2DArray ShadeSteps(int key)
        {
            if (shadeSteps.TryGetValue(key, out var a)) return a;
            var size = Size(key);
            a = new Texture2DArray(size.x, size.y, DreamForge.Simulation.WallShade.MostSteps + 1, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = $"RES4 entry {key} (shade steps)", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0, hideFlags = HideFlags.DontSave,
            };
            Func<Palette, byte[]> rgbaOf;
            if (IsMasked(key))
            {
                var shape = MaskedWallShape(key, warn: false);
                rgbaOf = colours => MaskedWallRgba(shape, colours);
            }
            else
                rgbaOf = WallTexture.Decode(res, res.Entries[key], layout).Image.ToRgba;
            for (int step = 0; step <= DreamForge.Simulation.WallShade.MostSteps; step++)
                a.SetPixelData(BottomUp(rgbaOf(Darker(step)), size.x, size.y), 0, step);
            a.Apply(false, makeNoLongerReadable: true);
            shadeSteps[key] = a;
            return a;
        }

        /// <summary>
        /// The entry's palette indices and cover (Simulation.PaletteShade.Pack), two bytes a texel, the same size and
        /// orientation as its texture: a sprite on its own canvas, a masked wall on the wall canvas, else the decoded image.
        /// </summary>
        Texture2D IndexTexture(int key)
        {
            if (indexTextures.TryGetValue(key, out var t)) return t;
            var size = Size(key);
            byte[] packed;
            if (IsMasked(key) && spriteCanvas)
            {
                var shape = SpriteShape(key);
                packed = shape != null ? DreamForge.Simulation.PaletteShade.Pack(shape.Indices, shape.Opaque) : new byte[2];
            }
            else if (IsMasked(key))
                packed = MaskedWallPacked(MaskedWallShape(key, warn: false));
            else
                packed = DreamForge.Simulation.PaletteShade.Pack(WallTexture.Decode(res, res.Entries[key], layout).Image.Pixels, null);
            t = new Texture2D(size.x, size.y, TextureFormat.RG16, mipChain: false, linear: true)
            {
                name = $"{(spriteCanvas ? "RES3" : "RES4")} entry {key} (palette indices)", filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp, anisoLevel = 0, hideFlags = HideFlags.DontSave,
            };
            t.SetPixelData(BottomUp(packed, size.x, size.y, 2), 0);
            t.Apply(false, makeNoLongerReadable: true);
            return indexTextures[key] = t;
        }

        /// <summary>A masked wall's indices and cover on the wall canvas from the top-left, as MaskedWallRgba places it.</summary>
        byte[] MaskedWallPacked(ColumnShape s)
        {
            int w = WallTexture.WallWidth, h = layout.WallHeight;
            var o = new byte[w * h * 2];
            if (s == null) return o;
            byte[] src = DreamForge.Simulation.PaletteShade.Pack(s.Indices, s.Opaque);
            for (int y = 0; y < Math.Min(h, s.Height); y++)
                Buffer.BlockCopy(src, y * s.Width * 2, o, y * w * 2, Math.Min(w, s.Width) * 2);
            return o;
        }

        /// <summary>The palette's colours at every shade step, a row each, for the shader (sRGB, as the textures are).</summary>
        Texture2D PaletteTexture()
        {
            if (paletteTexture != null) return paletteTexture;
            paletteTexture = new Texture2D(Palette.Colours, DreamForge.Simulation.WallShade.MostSteps + 1, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = "Level palette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            paletteTexture.SetPixelData(DreamForge.Simulation.PaletteShade.Steps(palette, colours), 0);
            paletteTexture.Apply(false, makeNoLongerReadable: false);
            return paletteTexture;
        }

        readonly Dictionary<int, Palette> darkerPalettes = new Dictionary<int, Palette>();

        /// <summary>The palette whose index k shows colour k - <paramref name="step"/> (wrapping as a byte).</summary>
        Palette Darker(int step)
        {
            if (darkerPalettes.TryGetValue(step, out var p)) return p;
            var rgb = new byte[Palette.Colours * 3];
            for (int k = 0; k < Palette.Colours; k++)
                Buffer.BlockCopy(palette.Rgb, ((k - step) & 0xFF) * 3, rgb, k * 3, 3);
            return darkerPalettes[step] = new Palette(rgb);
        }

        /// <summary>True when the key is a column shape with drawn pixels (not an empty stub). Decodes it.</summary>
        public bool IsDrawn(int key)
        {
            if (!IsMasked(key)) return false;
            Texture(key);
            return !stubs.Contains(key);
        }

        /// <summary>Texture size in texels (decodes the entry).</summary>
        public Vector2Int Size(int key)
        {
            var t = Original(key);
            return new Vector2Int(t.width, t.height);
        }

        /// <summary>Width in texels from the first to the last column with a drawn pixel (0 for a stub).</summary>
        public int DrawnWidth(int key)
        {
            if (drawnWidths.TryGetValue(key, out int w)) return w;
            w = 0;
            if (IsDrawn(key))
            {
                var t = Original(key);
                var px = t.GetPixels32();
                int min = int.MaxValue, max = -1;
                for (int y = 0; y < t.height; y++)
                    for (int x = 0; x < t.width; x++)
                        if (px[y * t.width + x].a != 0) { if (x < min) min = x; if (x > max) max = x; }
                w = max >= min ? max - min + 1 : 0;
            }
            drawnWidths[key] = w;
            return w;
        }

        readonly System.Collections.Generic.Dictionary<int, int> drawnWidths = new System.Collections.Generic.Dictionary<int, int>();

        /// <summary>A column shape on its own canvas (at least the sprite canvas height), top row first.</summary>
        byte[] SpriteRgba(int key, out int w, out int h)
        {
            var s = SpriteShape(key);
            if (s == null) { stubs.Add(key); w = h = 1; return new byte[4]; }
            w = s.Width;
            h = s.Height;
            return s.ToRgba(palette);
        }

        /// <summary>The column shape of sprite <paramref name="key"/> on its own canvas, or null for an empty stub.</summary>
        ColumnShape SpriteShape(int key)
        {
            var e = res.Entries[key];
            var r = ResCompression.Decode(res.ReadPayload(e), e.Compression, e.DecodedSize, out byte[] data);
            if (!r.Ok) throw new System.IO.InvalidDataException($"entry {key}: {r.Message}");
            return ColumnShape.IsStub(data) ? null : ColumnShape.Decode(data, spriteCanvasHeight);
        }

        /// <summary>
        /// A column shape as a 64 x 192 wall image with alpha: the shape's canvas from its top-left corner,
        /// which shares the walls' 192-row space. Pixels outside the canvas are transparent.
        /// </summary>
        byte[] MaskedWallRgba(int key) => MaskedWallRgba(MaskedWallShape(key, warn: true), palette);

        /// <summary>The column shape of the masked wall <paramref name="key"/>, or null for an empty stub.</summary>
        ColumnShape MaskedWallShape(int key, bool warn)
        {
            var e = res.Entries[key];
            var r = ResCompression.Decode(res.ReadPayload(e), e.Compression, e.DecodedSize, out byte[] data);
            if (!r.Ok) throw new System.IO.InvalidDataException($"entry {key}: {r.Message}");
            if (ColumnShape.IsStub(data)) { if (warn) Warnings.Add($"masked wall {key} is an empty stub"); return null; }
            var s = ColumnShape.Decode(data);
            int w = WallTexture.WallWidth, h = layout.WallHeight;
            if (warn && (s.Width != w || s.Height != h))
                Warnings.Add($"masked wall {key}: canvas {s.Width}x{s.Height}, drawn as {w}x{h} from the top-left");
            return s;
        }

        /// <summary>A masked wall's shape on the wall canvas from the top-left (all transparent for a stub, null).</summary>
        byte[] MaskedWallRgba(ColumnShape s, Palette colours)
        {
            int w = WallTexture.WallWidth, h = layout.WallHeight;
            var o = new byte[w * h * 4];
            if (s == null) return o;
            byte[] src = s.ToRgba(colours);
            for (int y = 0; y < Math.Min(h, s.Height); y++)
                Buffer.BlockCopy(src, y * s.Width * 4, o, y * w * 4, Math.Min(w, s.Width) * 4);
            return o;
        }

        /// <summary>Our images are top row first; Unity textures start at the bottom row.</summary>
        static Texture2D Make(int w, int h, byte[] rgbaTopDown, string name)
        {
            var bottomUp = BottomUp(rgbaTopDown, w, h);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mipChain: false, linear: false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 0,
                hideFlags = HideFlags.DontSave,
            };
            t.SetPixelData(bottomUp, 0);
            t.Apply(false, makeNoLongerReadable: false);
            return t;
        }

        static byte[] BottomUp(byte[] rgbaTopDown, int w, int h, int bytesPerTexel = 4)
        {
            var bottomUp = new byte[rgbaTopDown.Length];
            int row = w * bytesPerTexel;
            for (int y = 0; y < h; y++)
                Buffer.BlockCopy(rgbaTopDown, y * row, bottomUp, (h - 1 - y) * row, row);
            return bottomUp;
        }

        public void Dispose()
        {
            foreach (var a in shadeSteps.Values) UnityEngine.Object.Destroy(a);
            shadeSteps.Clear();
            foreach (var t in indexTextures.Values) UnityEngine.Object.Destroy(t);
            indexTextures.Clear();
            if (paletteTexture != null) UnityEngine.Object.Destroy(paletteTexture);
            paletteTexture = null;
            foreach (var m in materials.Values) UnityEngine.Object.Destroy(m);
            foreach (var t in textures.Values) UnityEngine.Object.Destroy(t);
            foreach (var t in originals.Values) UnityEngine.Object.Destroy(t);
            materials.Clear();
            foreach (var m in stills.Values) UnityEngine.Object.Destroy(m);
            stills.Clear();
            foreach (var m in seeThrough.Values) UnityEngine.Object.Destroy(m);
            seeThrough.Clear();
            foreach (var m in shadows.Values) UnityEngine.Object.Destroy(m);
            shadows.Clear();
            textures.Clear();
            originals.Clear();
            plain.Clear();
            stale.Clear();
        }
    }
}
