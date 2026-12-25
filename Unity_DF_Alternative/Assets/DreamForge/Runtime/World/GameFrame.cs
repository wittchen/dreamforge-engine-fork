// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DreamForge.Simulation;
using DreamForge.Formats;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// The game's own play screen around the 3D view (H toggles it), with the 3D view in its viewport. What it is made of
    /// comes from the profile's <see cref="PlayScreenLayout"/> (docs/formats/images.md, "The play screen").
    ///
    /// It is composed by <see cref="PlayScreen.Compose"/> with the party strip drawn in, in the level's palette, and
    /// composed again when the level's picture set or palette or the save changes. Only its viewport pixels in the see-through colour
    /// show the 3D view. The screen is shown on a 4:3 display, so a pixel is 5/3 as wide
    /// as it is tall, the wall texel shape.
    ///
    /// Once a picture it shows has an HD file (docs/hd-textures.md) it is composed at four times the size with it
    /// (<see cref="HdFrameComposer"/>), and stays so; without any it is what it was, pixel for pixel.
    ///
    /// A layout with a <see cref="PlayScreenLayout.Compass"/> (S) gets the compass drawn over the composed frame as a
    /// texture of its own (<see cref="PlayScreen.Compass"/>, from the player's yaw by the profile's angle rule), redrawn
    /// when its band offset changes, as in the original. With an HD file for the band (HD folder\RES0\&lt;entry&gt;.png,
    /// docs/hd-textures.md) that file is used instead: placed by its share of the band width and shaded with one
    /// darkening factor per column, since an RGBA picture can't be shaded by palette index.
    /// </summary>
    [RequireComponent(typeof(LevelLoader))]
    public sealed class GameFrame : MonoBehaviour
    {
        [SerializeField] bool show = true;

        /// <summary>A play screen's size in pixels.</summary>
        public const int Width = 320, Height = 400;
        public const float DisplayAspect = 4f / 3f;
        public static readonly RectInt Viewport = new RectInt(32, 4, 256, 256);

        /// <summary>The profile's play screen (all three games have one).</summary>
        public PlayScreenLayout Layout => loader.Profile.Screen;

        LevelLoader loader;
        PartyPanel party;
        Texture2D frame;

        public bool Showing => show && frame != null && loader.Player != null && loader.Player.Eye.enabled;
        public bool Show { get => show; set => show = value; }
        public Texture2D Texture => frame;
        public string LoadError { get; private set; }

        void Awake()
        {
            loader = GetComponent<LevelLoader>();
            party = GetComponent<PartyPanel>();
        }

        void Start() => Load();

        public bool Load()
        {
            try
            {
                return LoadComposed();
            }
            catch (Exception ex)
            {
                LoadError = $"{ex.GetType().Name}: {ex.Message}";
                Debug.LogWarning($"[FRAME] {LoadError}");
                return false;
            }
        }

        ResFile res0, res1, res2;
        ColorsFile colors;
        readonly Dictionary<(int, int), SpriteSheet> sheets = new Dictionary<(int, int), SpriteSheet>();
        int composedSet = -1, composedPalette = -1;   // the set of the pictures, and the COLORS palette
        /// <summary>The option "Palette Intensity" the frame was composed with (LevelLoader.ArtIntensity).</summary>
        int composedIntensity, composedVersion;   // and LevelLoader.ArtVersion
        SaveGame composedSave;
        short[] composedPx;
        uint composedTick;

        /// <summary>The simulation's state when it runs the game and its party is complete (a developer's start without a
        /// save has none), else null: the strip then shows the save's party without the hands' state.</summary>
        GameState StripState
        {
            get
            {
                var g = loader.Host != null ? loader.Host.State : null;
                return g != null && Array.TrueForAll(g.Party, c => c != null) ? g : null;
            }
        }

        /// <summary>
        /// The frame for the current level's palette set, with the party strip: the
        /// simulation's party with its hands' state (tint, active hand, ready picture and damage) when the simulation runs
        /// the game, else the loaded save's. Viewport pixels in <see cref="PlayScreenLayout.SeeThroughColour"/> are made
        /// see-through. With <paramref name="onlyIfChanged"/> the texture is made again only when a pixel differs.
        /// </summary>
        bool LoadComposed(bool onlyIfChanged = false)
        {
            var l = Layout;
            composedSet = loader.PictureSet;
            composedPalette = loader.PaletteSet;
            composedIntensity = loader.ArtIntensity;
            if (composedVersion != loader.ArtVersion) hdFrame = null;     // the originals alone, or the HD pictures again
            composedVersion = loader.ArtVersion;
            composedSave = party != null ? party.Save : null;
            bool needs2 = l.Group == 2 || l.Strip?.Group == 2 || l.Compass?.Group == 2;
            if (res0 == null || res1 == null || colors == null || needs2 && res2 == null)
            {
                string p0 = DataPaths.Resolve(loader.Game, "RES0", loader.DataFolderOverride, out string e0);
                string p1 = DataPaths.Resolve(loader.Game, "RES1", loader.DataFolderOverride, out string e1);
                string pc = DataPaths.Resolve(loader.Game, "COLORS", loader.DataFolderOverride, out string e2);
                string e3 = null, p2 = needs2 ? DataPaths.Resolve(loader.Game, "RES2", loader.DataFolderOverride, out e3) : null;
                if (p0 == null || p1 == null || pc == null || needs2 && p2 == null) { LoadError = e0 ?? e1 ?? e2 ?? e3; Debug.LogWarning($"[FRAME] {LoadError}"); return false; }
                res0 ??= ResFile.Open(p0);
                res1 ??= ResFile.Open(p1);
                if (needs2) res2 ??= ResFile.Open(p2);
                colors ??= ColorsFile.Open(pc);
            }
            int top = l.Entry + composedSet * l.SetStride;
            if (Sheet(l.Group, top) == null) throw new InvalidOperationException($"RES{l.Group} entry {top} (play screen) is missing");
            var g = StripState;
            var canvas = PlayScreen.Compose(l, composedSet, Sheet, g != null ? g.Party : composedSave?.Party, ItemIcon, loader.Profile.Text, g);
            if (hdFrame == null && onlyIfChanged && frame != null && composedPx != null && SamePixels(canvas.Px, composedPx)) return true;
            string half = l.SecondHalfEntry >= 0 ? $", {l.SecondHalfEntry + composedSet * l.SetStride}" : "";
            string name = $"RES{l.Group} entries {top}{half} (play screen, set {composedSet})";
            if (hdFrame != null || HasHdFiles && HdFrameComposer.Overridden(canvas, HdPicture))
            {
                if (!ShowHd(canvas, name, onlyIfChanged)) return true;
                compassKey = int.MinValue;
                compassShade = null;
                LoadError = null;
                return true;
            }
            composedPx = canvas.Px;
            byte[] rgba = canvas.ToRgba(ComposedPalette(), true);   // bottom row first, for the texture
            for (int y = Viewport.yMin; y < Viewport.yMax; y++)
                for (int x = Viewport.xMin; x < Viewport.xMax; x++)
                    if (l.SeeThroughColour < 0 || canvas.Px[y * Width + x] == l.SeeThroughColour)
                        rgba[((Height - 1 - y) * Width + x) * 4 + 3] = 0;
            SetFrame(rgba, Width, Height, name);
            compassKey = int.MinValue;   // redraw the compass in the new palette
            compassShade = null;
            LoadError = null;
            return true;
        }

        // ---- the HD pictures ----

        /// <summary>The frame at four times the size, from the first HD picture on; null: the originals alone.</summary>
        HdFrameComposer hdFrame;

        /// <summary>
        /// The frame with the HD pictures: only what changed is composed anew, all of it unless <paramref name="onlyIfChanged"/>.
        /// Returns whether the texture changed.
        /// </summary>
        bool ShowHd(IndexedCanvas canvas, string name, bool onlyIfChanged)
        {
            var l = Layout;
            hdFrame ??= new HdFrameComposer(Width, Height, new ScreenBox(Viewport.x, Viewport.y, Viewport.width, Viewport.height), l.SeeThroughColour);
            composedPx = null;   // not read any more
            if (!onlyIfChanged) hdFrame.Forget();
            if (!hdFrame.Compose(canvas, ComposedPalette(), FilePalette(), HdPicture)) return false;
            if (frame == null || frame.width != hdFrame.Width)
            {
                if (frame != null) Destroy(frame);
                frame = new Texture2D(hdFrame.Width, hdFrame.Height, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            }
            frame.name = name + ", HD";
            frame.SetPixelData(hdFrame.Px, 0);
            frame.Apply(false, false);
            return true;
        }

        bool HasHdFiles => loader.HdArt.HasAny("RES0") || loader.HdArt.HasAny("RES1") || loader.HdArt.HasAny("RES2");

        HdPixels HdPicture(Picture p)
        {
            var img = loader.HdArt.Get(p.Res, p.Entry, p.Frame, p.Frames);
            return img == null ? default : new HdPixels(img.Width, img.Height, MemoryMarshal.Cast<Color32, uint>(img.Pixels));
        }

        /// <summary>The composed frame's palette, brightened by the palette's intensity (ScreenPalettes.Brightened).</summary>
        Palette ComposedPalette() => ScreenPalettes.Brightened(colors.Get(composedPalette), composedIntensity);

        /// <summary>The colours the originals of the HD files are exported in (HdFrameArt.PaletteSet).</summary>
        Palette FilePalette()
        {
            int common = loader.Profile.World?.Numbers?.WallSetPalette ?? -1;
            return colors.Get(common >= 0 ? common : composedPalette);
        }

        static bool SamePixels(short[] a, short[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// <summary>
        /// With the simulation the strip follows the state: composed again once per tick that passed (the hands' ready
        /// time runs against the clock), the texture made again only when the picture changed.
        /// </summary>
        void FollowState()
        {
            var g = StripState;
            if (g == null || frame == null || g.Clock.Ticks == composedTick) return;
            composedTick = g.Clock.Ticks;
            try { LoadComposed(onlyIfChanged: true); }
            catch (Exception ex)
            {
                LoadError = $"{ex.GetType().Name}: {ex.Message}";
                Debug.LogWarning($"[FRAME] {LoadError}");
            }
        }

        // ---- compass ----

        Texture2D compass;
        int compassKey = int.MinValue;
        float[] compassShade;

        /// <summary>
        /// Redraws the compass when what it shows changes: the band offset for the game's band (the original redraws
        /// only then), the whole-degree angle for an HD band.
        /// </summary>
        void UpdateCompass()
        {
            var c = Layout.Compass;
            if (c == null || loader.Player == null || colors == null) return;
            int angle = Facing.FromYaw(loader.Player.transform.eulerAngles.y, loader.Profile.AnglesClockwise);
            int set = loader.PictureSet, entry = c.Entry + set * c.SetStride;
            var art = loader.Host != null ? loader.Host.State?.Art : null;
            bool german = art?.HasPaintedWord(c.Group, entry) == true;      // the running game's band has O for E
            var hd = german ? null : loader.HdArt.Get("RES" + c.Group, entry, -1, 1);
            int key = (hd != null ? angle : PlayScreen.CompassOffset(angle)) + (german ? 1000 : 0);
            if (key == compassKey && compass != null) return;
            var band = german ? art.Sheet(c.Group, entry) : Sheet(c.Group, entry);
            if (band == null) return;
            compassKey = key;
            if (hd != null)
            {
                compassShade ??= ShadeFactors(c, band, ComposedPalette(), FilePalette());
                var px = CompassHd(c, hd, Picture.Of(band).Width, angle, compassShade, out int w);
                SetCompass(px, w, hd.Height, FilterMode.Bilinear, $"RES{c.Group} entry {entry} (compass, HD)");
            }
            else
            {
                var canvas = PlayScreen.Compass(c, band, angle, set);
                var rgba = canvas.ToRgba(ComposedPalette(), true);
                var px = new Color32[canvas.Width * canvas.Height];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]);
                SetCompass(px, canvas.Width, canvas.Height, FilterMode.Point, $"RES{c.Group} entry {entry} (compass)");
            }
        }

        /// <summary>Puts pixels (bottom row first) into the compass texture, reusing it while the size stays.</summary>
        void SetCompass(Color32[] bottomUp, int w, int h, FilterMode filter, string name)
        {
            if (compass == null || compass.width != w || compass.height != h)
            {
                if (compass != null) Destroy(compass);
                compass = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            }
            compass.name = name;
            compass.filterMode = filter;
            compass.SetPixels32(bottomUp);
            compass.Apply(false, false);
        }

        /// <summary>
        /// The edge shading as three factors per window column (red, green, blue), for an HD band: for each value v of the
        /// shading table, the sum of the original band's pixels after "index minus v" in <paramref name="shown"/> over their
        /// sum before in <paramref name="own"/>, the file's colours. So each column gets as dark, and of the hue, as the
        /// original makes it on average, its corners included. 1 where nothing is shaded and the colours are the file's.
        /// </summary>
        static float[] ShadeFactors(CompassLayout c, SpriteSheet band, Palette shown, Palette own)
        {
            var p = Picture.Of(band);
            var factors = new float[40 * 3];
            for (int at = 0; at < factors.Length; at++)
            {
                int v = c.ShadedEdges ? PlayScreen.CompassShade(at / 3) : 0;
                factors[at] = 1f;
                if (p.IsEmpty) continue;
                long before = 0, after = 0;
                for (int i = 0; i < p.Width * p.Height; i++)
                {
                    int k = p.Pixels[p.Start + i];
                    before += own.Rgb[k * 3 + at % 3];
                    after += shown.Rgb[(byte)(k - v) * 3 + at % 3];
                }
                if (before > 0) factors[at] = (float)after / before;
            }
            return factors;
        }

        /// <summary>
        /// The compass window from an HD band <paramref name="hd"/> (the original band is <paramref name="originalWidth"/>
        /// columns wide): the position is a share of the band's width, 192 x angle / 360 band columns exactly (not
        /// rounded to an original column), so the HD band moves in finer steps; each original window column is
        /// darkened by its three <paramref name="shade"/> factors. Bottom row first, <paramref name="outWidth"/> = the
        /// window's width at the band's scale, the band's height.
        /// </summary>
        static Color32[] CompassHd(CompassLayout c, HdArt.Image hd, int originalWidth, int angle, float[] shade, out int outWidth)
        {
            var win = c.Window;
            int width = hd.Width, height = hd.Height;
            float scale = (float)width / originalWidth;
            outWidth = Mathf.Max(1, Mathf.RoundToInt(win.W * scale));
            int f = (angle % 360 + 360) % 360;
            // the band column at the window's left edge (the original draws the band from 0xA0 - offset)
            double left = PlayScreen.CompassAtZero - PlayScreen.CompassPeriod * f / 360.0 - (PlayScreen.CompassBandAt - win.X);
            var o = new Color32[outWidth * height];
            for (int x = 0; x < outWidth; x++)
            {
                double u = (x + 0.5) / scale;   // in original window columns
                double b = left + u;
                b -= Math.Floor(b / PlayScreen.CompassPeriod) * PlayScreen.CompassPeriod;   // the band repeats
                int sx = Mathf.Min(width - 1, (int)(b * scale));
                int col = Mathf.Min(win.W - 1, (int)u);
                bool shaded = col * 3 < shade.Length;
                float red = shaded ? shade[col * 3] : 1f, green = shaded ? shade[col * 3 + 1] : 1f, blue = shaded ? shade[col * 3 + 2] : 1f;
                for (int y = 0; y < height; y++)
                {
                    var s = hd.Pixels[y * width + sx];   // top row first
                    o[(height - 1 - y) * outWidth + x] = new Color32((byte)Mathf.Min(255, s.r * red + 0.5f), (byte)Mathf.Min(255, s.g * green + 0.5f),
                                                                     (byte)Mathf.Min(255, s.b * blue + 0.5f), s.a);
                }
            }
            return o;
        }

        SpriteSheet Sheet(int group, int entry)
        {
            var res = group == 0 ? res0 : group == 1 ? res1 : group == 2 ? res2 : null;
            if (res == null || entry < 0 || entry >= res.Entries.Count) return null;
            if (sheets.TryGetValue((group, entry), out var s)) return s;
            try { s = SpriteSheet.Decode(res.ReadEntry(res.Entries[entry])); }
            catch (Exception) { s = null; }   // a header-only stub: nothing to draw
            sheets[(group, entry)] = s;
            return s;
        }

        int ItemIcon(int itemType) => loader.ItemTypes?[itemType]?.Icon ?? -1;

        /// <summary>Replaces the frame texture with RGBA pixels, bottom row first.</summary>
        void SetFrame(byte[] bottomUp, int w, int h, string name)
        {
            if (frame != null) Destroy(frame);
            frame = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            frame.SetPixelData(bottomUp, 0);
            frame.Apply(false, false);
        }

        /// <summary>Where the 320 x 400 screen sits on the display: the largest 4:3 box, centred (GUI coordinates).</summary>
        public static Rect ScreenRect()
        {
            float w = Screen.width, h = Screen.height;
            if (w / h > DisplayAspect) w = h * DisplayAspect; else h = w / DisplayAspect;
            return new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
        }

        /// <summary>A rectangle in screen pixels (320 x 400, top left origin) in GUI coordinates.</summary>
        public static Rect ToGui(RectInt r)
        {
            var s = ScreenRect();
            float kx = s.width / Width, ky = s.height / Height;
            return new Rect(s.x + r.x * kx, s.y + r.y * ky, r.width * kx, r.height * ky);
        }

        /// <summary>The screen pixel (320 x 400, top left origin) under GUI point <paramref name="p"/>; the reverse of
        /// <see cref="ToGui"/>. Outside the screen it is outside 0-319 / 0-399.</summary>
        public static Vector2Int FromGui(Vector2 p)
        {
            var s = ScreenRect();
            return new Vector2Int(Mathf.FloorToInt((p.x - s.x) * Width / s.width), Mathf.FloorToInt((p.y - s.y) * Height / s.height));
        }

        void Update()
        {
            var kb = SystemKeys.EngineKeyboard;
            if (kb != null && !SimulationKeys.TextEntry && kb.hKey.wasPressedThisFrame) show = !show;
            // The level's palette set picks the frame's pictures and palette; the save gives the party strip.
            if (loader.PictureSet != composedSet || loader.PaletteSet != composedPalette || loader.ArtIntensity != composedIntensity || loader.ArtVersion != composedVersion
                || (party != null ? party.Save : null) != composedSave)
                Load();
            else FollowState();
            UpdateCompass();
        }

        void LateUpdate()
        {
            if (loader.Player == null) return;
            var eye = loader.Player.Eye;
            if (show && frame != null)
            {
                var g = ToGui(Viewport);   // camera rects are normalised, origin bottom left
                eye.rect = new Rect(g.x / Screen.width, 1f - (g.y + g.height) / Screen.height, g.width / Screen.width, g.height / Screen.height);
            }
            else eye.rect = new Rect(0, 0, 1, 1);
        }

        void OnGUI()
        {
            if (!Showing) return;
            GUI.depth = 10;   // under the other panels
            var s = ScreenRect();
            var old = GUI.color;
            GUI.color = Color.black;   // letterbox
            if (s.x > 0) { GUI.DrawTexture(new Rect(0, 0, s.x, Screen.height), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(s.xMax, 0, Screen.width - s.xMax, Screen.height), Texture2D.whiteTexture); }
            if (s.y > 0) { GUI.DrawTexture(new Rect(0, 0, Screen.width, s.y), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(0, s.yMax, Screen.width, Screen.height - s.yMax), Texture2D.whiteTexture); }
            GUI.color = old;
            HdArt.Draw(s, frame);
            var compassLayout = Layout.Compass;
            if (compassLayout != null && compass != null)
            {
                var w = compassLayout.Window;
                HdArt.Draw(ToGui(new RectInt(w.X, w.Y, w.W, w.H)), compass);
            }
        }

        void OnDestroy()
        {
            if (frame != null) Destroy(frame);
            if (compass != null) Destroy(compass);
        }
    }
}
