// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// HD overrides for the 2D art (RES0, RES1, RES2 and the rest; docs/hd-textures.md): the character screen,
    /// play screen, portraits, item icons and worn pictures, mannequins, cursors and portrait effects. A file
    /// "HD folder\&lt;RES&gt;\&lt;name&gt;.png" replaces one picture, where the name is <see cref="FileName"/>:
    /// "&lt;entry&gt;" for an entry holding one picture, "&lt;entry&gt;_&lt;frame&gt;" for each picture of an entry
    /// holding several (cursors, clock, effects, font glyphs). Partial sets work: everything without a file
    /// stays original. Fonts (RES0 0-10) are never overridden unless <see cref="OverrideFonts"/> is on, because
    /// an upscaler that invents detail makes small pixel text worse.
    /// </summary>
    public sealed class HdArt
    {
        /// <summary>RES0 entries 0-10 are the fonts (type 2).</summary>
        public const int FirstFont = 0, LastFont = 10;

        /// <summary>An override picture: its texture and its pixels (top row first) for compositing.</summary>
        public sealed class Image
        {
            public int Width, Height;
            public Color32[] Pixels;   // top row first
            public Texture2D Texture;

            /// <summary>
            /// The override of <paramref name="p"/> in other colours than its file's: each pixel moves as the original's there do
            /// (<see cref="HdFrameComposer.Show"/>), so the palette's entries that a dimmed screen leaves bright stay bright. The
            /// image itself when the picture has the same colours in both; else a new one without a texture.
            /// </summary>
            public Image Shown(Picture p, Palette files, Palette shown)
            {
                if (ReferenceEquals(files, shown) || !HdFrameComposer.ShownInOthers(p, null, files, shown)) return this;
                var made = new Image { Width = Width, Height = Height, Pixels = (Color32[])Pixels.Clone() };
                HdFrameComposer.Show(MemoryMarshal.Cast<Color32, uint>(made.Pixels), Width, Height, p, null, files, shown);
                return made;
            }
        }

        readonly string folder;
        readonly Dictionary<string, Image> cache = new Dictionary<string, Image>();
        readonly Dictionary<string, bool> folderHasFiles = new Dictionary<string, bool>();

        /// <summary>Use HD glyphs for the fonts too (off by default).</summary>
        public bool OverrideFonts { get; set; }
        /// <summary>The entries of each RES file ("RES0") shown from the original although a file is there: the game's files are another edition's than the HD pictures' (Games.LanguageEdition.OwnPictures); null: none.</summary>
        public IReadOnlyDictionary<string, int[]> Originals { get; set; }
        /// <summary>The HD folder, or null when overrides are off.</summary>
        public string Folder => folder;
        /// <summary>"RES2/7_0" style keys of the overrides loaded so far.</summary>
        public SortedSet<string> Used { get; } = new SortedSet<string>(StringComparer.Ordinal);

        public HdArt(string hdFolder) { folder = hdFolder; }

        /// <summary>No picture is overridden (PlayStyle.Original, or the player's setting); the files loaded so far stay until <see cref="Dispose"/>.</summary>
        public bool Off { get; set; }

        /// <summary>Whether a texture is a shared HD override (owned by <see cref="HdArt"/>: callers must not destroy it).</summary>
        public static bool IsOverride(Texture t) => t != null && t.name.EndsWith("(HD override)", StringComparison.Ordinal);

        public static bool IsFont(string res, int entry) => res == "RES0" && entry >= FirstFont && entry <= LastFont;

        bool StaysOriginal(string res, int entry) =>
            (IsFont(res, entry) && !OverrideFonts) || (Originals != null && Originals.TryGetValue(res, out var own) && Array.IndexOf(own, entry) >= 0);

        /// <summary>"&lt;entry&gt;" or "&lt;entry&gt;_&lt;frame&gt;" (frame &lt; 0, or an entry of one picture: no suffix).</summary>
        public static string FileName(int entry, int frame, int frames) => frame < 0 || frames <= 1 ? entry.ToString() : $"{entry}_{frame}";

        /// <summary>Whether any override file exists for <paramref name="res"/> (fonts don't count unless allowed).</summary>
        public bool HasAny(string res)
        {
            if (folder == null || Off) return false;
            if (folderHasFiles.TryGetValue(res, out bool has)) return has;
            has = false;
            string dir = Path.Combine(folder, res);
            if (Directory.Exists(dir))
                foreach (var f in Directory.EnumerateFiles(dir, "*.png"))
                {
                    string n = Path.GetFileNameWithoutExtension(f);
                    int us = n.IndexOf('_');
                    if (!int.TryParse(us < 0 ? n : n.Substring(0, us), out int e)) continue;
                    if (StaysOriginal(res, e)) continue;
                    has = true; break;
                }
            folderHasFiles[res] = has;
            return has;
        }

        /// <summary>The override for one picture, or null (none, a font while fonts are off, one of <see cref="Originals"/>, or unreadable).</summary>
        public Image Get(string res, int entry, int frame, int frames)
        {
            if (folder == null || Off || entry < 0 || StaysOriginal(res, entry)) return null;
            return Named(res, FileName(entry, frame, frames));
        }

        /// <summary>
        /// The override for the only picture of an entry shown in palette set <paramref name="set"/> (the sky's), or null: the
        /// set's own file, else the one named after the entry alone (Games.LevelArt.Override).
        /// </summary>
        public Image InPaletteSet(string res, int entry, int set)
        {
            if (folder == null || Off || entry < 0) return null;
            string name = DreamForge.Games.LevelArt.Override(entry, set, n => File.Exists(Path.Combine(folder, res, n + ".png")));
            return name != null ? Named(res, name) : null;
        }

        Image Named(string res, string name)
        {
            string key = res + "/" + name;
            if (cache.TryGetValue(key, out var img)) return img;
            img = null;
            string path = Path.Combine(folder, res, name + ".png");
            if (File.Exists(path))
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = $"{res} {name} (HD override)", filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                };
                if (Load(t, path, markNonReadable: false))
                {
                    t.wrapMode = TextureWrapMode.Clamp;
                    var bottomUp = t.GetPixels32();
                    var px = new Color32[bottomUp.Length];
                    for (int y = 0; y < t.height; y++) Array.Copy(bottomUp, y * t.width, px, (t.height - 1 - y) * t.width, t.width);
                    img = new Image { Width = t.width, Height = t.height, Pixels = px, Texture = t };
                    Used.Add(key);
                    Debug.Log($"[HD] {res} {name} from {path} ({t.width} x {t.height})");
                }
            }
            cache[key] = img;
            return img;
        }

        /// <summary>
        /// Fills <paramref name="t"/> with the picture file <paramref name="path"/>. One that can't be read (another program holds
        /// it, it has just gone, it is no picture) is logged, <paramref name="t"/> is destroyed, and the caller draws the original.
        /// </summary>
        public static bool Load(Texture2D t, string path, bool markNonReadable)
        {
            string problem = "it is no picture";
            try { if (t.LoadImage(File.ReadAllBytes(path), markNonReadable)) return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { problem = e.Message; }
            Debug.LogWarning($"[HD] {path} could not be read; using the original: {problem}");
            UnityEngine.Object.Destroy(t);
            return false;
        }

        /// <summary>
        /// The override texture for <paramref name="p"/> in the colours <paramref name="shown"/> instead of its file's
        /// (<see cref="Image.Shown"/>), or null: the file's own texture where nothing changes, else one that belongs to the
        /// caller (no <see cref="IsOverride"/>), who keeps it for as long as those colours are shown.
        /// </summary>
        public Texture2D Texture(Picture p, Palette files, Palette shown)
        {
            var img = Get(p.Res, p.Entry, p.Frame, p.Frames);
            if (img == null || img.Texture == null) return null;
            var made = img.Shown(p, files, shown);
            if (made == img) return img.Texture;
            var bottomUp = new Color32[made.Pixels.Length];
            for (int y = 0; y < made.Height; y++) Array.Copy(made.Pixels, y * made.Width, bottomUp, (made.Height - 1 - y) * made.Width, made.Width);
            var t = new Texture2D(made.Width, made.Height, TextureFormat.RGBA32, false)
            {
                name = img.Texture.name + " in other colours", filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            t.SetPixels32(bottomUp);
            t.Apply(false, false);
            return t;
        }

        static Material sharp;

        /// <summary>
        /// Draws a picture in OnGUI as GUI.DrawTexture does; an HD one, which has a smooth filter, enlarged with sharp pixels
        /// (shader HdPicture). Not inside a GUI group, whose clip the shader doesn't know, nor tinted by GUI.color.
        /// </summary>
        public static void Draw(Rect at, Texture picture)
        {
            if (picture.filterMode != FilterMode.Point && sharp == null)
            {
                var shader = Resources.Load<Shader>("HdPicture");
                if (shader != null) sharp = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
            if (picture.filterMode == FilterMode.Point || sharp == null) GUI.DrawTexture(at, picture);
            else if (Event.current.type == EventType.Repaint) Graphics.DrawTexture(at, picture, sharp);
        }

        /// <summary>
        /// Destroys the override textures loaded so far (made with HideFlags.DontSave, so no scene change unloads them)
        /// and forgets them, to read them again when asked; the owner calls it when it goes or the player wants no HD pictures.
        /// </summary>
        public void Dispose()
        {
            foreach (var img in cache.Values)
                if (img?.Texture != null) UnityEngine.Object.Destroy(img.Texture);
            cache.Clear();
            Used.Clear();
        }

        // ---- export ----

        /// <summary>RGBA (top row first) of one picture of a sheet; transparent colour -> alpha 0.</summary>
        public static byte[] PictureRgba(Picture p, Palette palette)
        {
            var o = new byte[p.Width * p.Height * 4];
            for (int i = 0; i < p.Width * p.Height; i++)
            {
                byte k = p.Pixels[p.Start + i];
                if (p.Transparent != SpriteSheet.NoTransparency && k == p.Transparent) continue;
                o[i * 4] = palette.Rgb[k * 3]; o[i * 4 + 1] = palette.Rgb[k * 3 + 1]; o[i * 4 + 2] = palette.Rgb[k * 3 + 2]; o[i * 4 + 3] = 255;
            }
            return o;
        }

        /// <summary>A PNG of RGBA pixels given top row first.</summary>
        public static byte[] Png(byte[] rgbaTopDown, int w, int h)
        {
            var flipped = new byte[rgbaTopDown.Length];
            for (int y = 0; y < h; y++) Buffer.BlockCopy(rgbaTopDown, y * w * 4, flipped, (h - 1 - y) * w * 4, w * 4);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixelData(flipped, 0);
            t.Apply(false, false);
            byte[] png = t.EncodeToPNG();
            UnityEngine.Object.Destroy(t);
            return png;
        }

        /// <summary>The pictures of a decoded sheet as (frame, picture): one whole picture (frame -1) for a large
        /// picture stored a row per sprite or a sheet of one; otherwise each sprite.</summary>
        public static IEnumerable<(int frame, Picture pic)> Pictures(SpriteSheet s)
        {
            if (s == null) yield break;
            if ((s.Height == 1 && s.Count > 1) || s.Count == 1) { yield return (-1, Picture.Of(s, 0)); yield break; }
            for (int i = 0; i < s.Count; i++) yield return (i, Picture.Of(s, i));
        }

        public static bool AllTransparent(Picture p)
        {
            if (p.IsEmpty) return true;
            if (p.Transparent == SpriteSheet.NoTransparency) return false;
            for (int i = 0; i < p.Width * p.Height; i++) if (p.Pixels[p.Start + i] != p.Transparent) return false;
            return true;
        }
    }
}
