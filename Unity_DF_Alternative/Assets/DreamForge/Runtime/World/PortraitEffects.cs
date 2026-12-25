// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DreamForge.Simulation;
using DreamForge.Formats;
using DreamForge.Games;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// The frames of RES0 entries as textures: the play screen's cursors, in every game (<see cref="Frames"/>), and the entries
    /// that hold M's effects over a portrait (<see cref="Sets"/>), which the HD export names.
    ///
    /// INFERRED from data (docs/formats/saves.md, "Portraits"): RES0 entries 54-57 and 77-81 are sets of 48 x 80
    /// pictures, the portrait size, with a transparent colour: shrinking rings in blue, pink and green, coloured
    /// sparkles, golden swirls and floating bubbles. They look like spell effects shown on a portrait. Nothing here draws them.
    /// </summary>
    [RequireComponent(typeof(LevelLoader))]
    public sealed class PortraitEffects : MonoBehaviour
    {
        /// <summary>The RES0 entries that hold 48 x 80 effect sets in M.</summary>
        public static readonly int[] Sets = { 54, 55, 56, 57, 77, 78, 79, 80, 81 };

        LevelLoader loader;
        ResFile res0;
        HdScreenArt screens;
        /// <summary>The option "Palette Intensity" the frames were made with (LevelLoader.PaletteIntensity).</summary>
        int paletteIntensity, artVersion;   // and LevelLoader.ArtVersion
        readonly Dictionary<int, Texture2D[]> sets = new Dictionary<int, Texture2D[]>();

        public string LoadError { get; private set; }

        void Awake() => loader = GetComponent<LevelLoader>();

        readonly System.Collections.Generic.Dictionary<int, Vector2Int> sizes = new System.Collections.Generic.Dictionary<int, Vector2Int>();

        /// <summary>The original size of RES0 entry <paramref name="entry"/>'s pictures (an HD override may be larger).</summary>
        public Vector2Int OriginalSize(int entry) => Frames(entry) != null && sizes.TryGetValue(entry, out var s) ? s : Vector2Int.zero;

        /// <summary>The frames of RES0 entry <paramref name="entry"/> as textures, decoded once per palette intensity
        /// (LevelLoader.PaletteIntensity; another one makes them again), in the colours of the screen that shows them, for the
        /// cursors the play screen's (<see cref="HdScreenArt"/>). A frame with an HD
        /// override file (HD folder\RES0\&lt;entry&gt;_&lt;frame&gt;.png) uses it instead (docs/hd-textures.md).</summary>
        public Texture2D[] Frames(int entry)
        {
            int intensity = loader.PaletteIntensity;
            if (res0 != null && (intensity != paletteIntensity || loader.ArtVersion != artVersion))
            {
                ForgetFrames();
                artVersion = loader.ArtVersion;
                paletteIntensity = intensity;
            }
            if (sets.TryGetValue(entry, out var cached)) return cached;
            Texture2D[] frames = null;
            try
            {
                if (res0 == null)
                {
                    string resPath = DataPaths.Resolve(loader.Game, "RES0", loader.DataFolderOverride, out string e1);
                    string colorsPath = DataPaths.Resolve(loader.Game, "COLORS", loader.DataFolderOverride, out string e2);
                    if (resPath == null || colorsPath == null) throw new InvalidOperationException(e1 ?? e2);
                    screens = new HdScreenArt(loader.Profile, ColorsFile.Open(colorsPath), loader.ReadGameFile);
                    res0 = ResFile.Open(resPath);
                    paletteIntensity = intensity;
                    artVersion = loader.ArtVersion;
                }
                var sheet = SpriteSheet.Decode(res0.ReadEntry(res0.Entries[entry]));
                Palette own = screens.Colours(0, entry), palette = ScreenPalettes.Brightened(own, intensity);
                frames = new Texture2D[sheet.Count];
                int w = sheet.Width, h = sheet.Height, row = w * 4;
                sizes[entry] = new Vector2Int(w, h);
                var hd = loader.HdArt;
                for (int i = 0; i < sheet.Count; i++)
                {
                    var over = hd.Texture(Picture.Of(sheet, i, "RES0", entry), own, palette);
                    if (over != null) { frames[i] = over; continue; }
                    byte[] rgba = sheet.ToRgba(i, palette), flipped = new byte[rgba.Length];
                    for (int y = 0; y < h; y++) Buffer.BlockCopy(rgba, y * row, flipped, (h - 1 - y) * row, row);
                    var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
                    {
                        name = $"RES0 entry {entry} frame {i}", filterMode = FilterMode.Point,
                        wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                    };
                    t.SetPixelData(flipped, 0);
                    t.Apply(false, false);
                    frames[i] = t;
                }
            }
            catch (Exception ex)
            {
                LoadError = $"RES0 entry {entry}: {ex.Message}";
                Debug.LogWarning($"[EFFECTS] {LoadError}");
            }
            sets[entry] = frames;
            return frames;
        }

        void OnDestroy() => ForgetFrames();

        /// <summary>Frees the frames made from the game's pictures (HD overrides belong to HdArt) and forgets them all.</summary>
        void ForgetFrames()
        {
            foreach (var f in sets.Values)
                if (f != null) foreach (var t in f) if (t != null && !HdArt.IsOverride(t)) Destroy(t);
            sets.Clear();
        }
    }
}
