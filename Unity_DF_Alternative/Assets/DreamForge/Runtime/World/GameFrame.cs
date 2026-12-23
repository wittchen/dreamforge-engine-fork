// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DreamForge.Simulation;
using DreamForge.Formats;
using UnityEngine;
using UnityEngine.InputSystem;
// DreamForge.Simulation has its own Keyboard and Mouse (the original's input); here they are the Input System's.
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Mouse = UnityEngine.InputSystem.Mouse;

namespace DreamForge.World
{
    /// <summary>
    /// The game's own play screen around the 3D view (H toggles it). It holds the party portraits in its four
    /// portrait boxes and the 3D view in its viewport. What it is made of comes from the profile's
    /// <see cref="PlayScreenLayout"/>; without one, M's screen below.
    ///
    /// A frame in two halves or with a party strip (S, M with the simulation; docs/formats/images.md "The play screen (S)") is composed by
    /// <see cref="PlayScreen.Compose"/> with the party strip drawn in, in the level's palette, and
    /// composed again when the level's picture set or palette or the save changes. Only its viewport pixels in the see-through colour
    /// show the 3D view. It has no HD override and no labels.
    ///
    /// A layout with a <see cref="PlayScreenLayout.Compass"/> (S) gets the compass drawn over the composed frame as a
    /// texture of its own (<see cref="PlayScreen.Compass"/>, from the player's yaw by the profile's angle rule), redrawn
    /// when its band offset changes, as in the original. With an HD file for the band (HD folder\RES0\&lt;entry&gt;.png,
    /// docs/hd-textures.md) that file is used instead: placed by its share of the band width and shaded with one
    /// darkening factor per column, since an RGBA picture can't be shaded by palette index.
    ///
    /// M's frame is composed as well. That took the HD frame (HD folder\RES2\95.png), the HD portraits in it and the names
    /// over the portraits from M.
    ///
    /// Without a layout of the game (all three have one) RES2 entry 95 is the frame, with its HD override, the portraits drawn over its
    /// four boxes (docs/formats/images.md, "The play screen"), left to right in the party's order. The screen is shown on
    /// a 4:3 display, so a pixel is 5/3 as wide as it is tall, the wall texel shape.
    /// NOT FROM DATA: the names and hit points written over the bottom of each portrait there.
    /// </summary>
    [RequireComponent(typeof(LevelLoader))]
    public sealed class GameFrame : MonoBehaviour
    {
        [SerializeField] bool show = true;
        [Tooltip("Write each character's name and hit points over the bottom of the portrait (not from the game).")]
        [SerializeField] bool labels = true;
        [Tooltip("Colours 104-127 of the frame are shifted by this many palette entries. OBSERVED in the original " +
                 "(DOSBox, quick-start game): 48, which gives the purple frame; 0 gives the blue of palette 0.")]
        [SerializeField, Range(0, 128)] int frameColourShift = ObservedColourShift;

        /// <summary>
        /// OBSERVED in the original: its frame is purple. The frame's colours 104-127 show as palette 0's
        /// colours 152-175 (checked pixel by pixel against a DOSBox screenshot: mean error 80 -> 23 per pixel).
        /// Why (an interface colour option, the party, the area) is not known.
        /// </summary>
        public const int ObservedColourShift = 48, ShiftedFirst = 104, ShiftedLast = 127;

        /// <summary>M's play screen (RES2), the default layout's entry.</summary>
        public const int ScreenEntry = 95, Width = 320, Height = 400;
        public const float DisplayAspect = 4f / 3f;
        public static readonly RectInt Viewport = new RectInt(32, 4, 256, 256);

        static readonly PlayScreenLayout DefaultLayout = new PlayScreenLayout();
        PlayScreenLayout layout;
        RectInt[] portraitBoxes;

        /// <summary>The profile's play screen, or M's.</summary>
        public PlayScreenLayout Layout => layout ??= loader.Profile.Screen ?? DefaultLayout;
        /// <summary>Where party members 0-3's portraits are on the screen (320 x 400, top left origin).</summary>
        public RectInt[] PortraitBoxes => portraitBoxes ??= Array.ConvertAll(Layout.PortraitBoxes, b => new RectInt(b.X, b.Y, b.W, b.H));
        bool Composed => Layout.SecondHalfEntry >= 0 || Layout.Strip != null;

        LevelLoader loader;
        PartyPanel party;
        PortraitEffects effects;
        Texture2D frame;
        GUIStyle small, shadow;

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
                if (Composed) return LoadComposed();
                var l = Layout;
                string resName = "RES" + l.Group;
                string resPath = DataPaths.Resolve(loader.Game, resName, loader.DataFolderOverride, out string e1);
                string colorsPath = DataPaths.Resolve(loader.Game, "COLORS", loader.DataFolderOverride, out string e2);
                if (resPath == null || colorsPath == null) { LoadError = e1 ?? e2; Debug.LogWarning($"[FRAME] {LoadError}"); return false; }
                if (LoadHd()) { LoadError = null; return true; }
                var res = ResFile.Open(resPath);
                var sheet = SpriteSheet.Decode(res.ReadEntry(res.Entries[l.Entry]));
                if (l.ShiftColours && frameColourShift != 0)
                    for (int i = 0; i < sheet.Pixels.Length; i++)
                        if (sheet.Pixels[i] >= ShiftedFirst && sheet.Pixels[i] <= ShiftedLast) sheet.Pixels[i] = (byte)Mathf.Min(255, sheet.Pixels[i] + frameColourShift);
                byte[] rgba = sheet.ToRgbaImage(ColorsFile.Open(colorsPath).Get(loader.PaletteSet), out int w, out int h);
                if (w != Width || h != Height) throw new InvalidOperationException($"{resName} entry {l.Entry} is {w}x{h}, expected {Width}x{Height}");
                // The viewport is see-through, so the 3D view shows in it.
                for (int y = Viewport.yMin; y < Viewport.yMax; y++)
                    for (int x = Viewport.xMin; x < Viewport.xMax; x++) rgba[(y * w + x) * 4 + 3] = 0;
                var flipped = new byte[rgba.Length];
                for (int y = 0; y < h; y++) Buffer.BlockCopy(rgba, y * w * 4, flipped, (h - 1 - y) * w * 4, w * 4);
                SetFrame(flipped, w, h, $"{resName} entry {l.Entry} (play screen)");
                LoadError = null;
                return true;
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
        int composedIntensity;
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
        /// The composed frame (<see cref="Composed"/>) for the current level's palette set, with the party strip: the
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
            if (onlyIfChanged && frame != null && composedPx != null && SamePixels(canvas.Px, composedPx)) return true;
            composedPx = canvas.Px;
            byte[] rgba = canvas.ToRgba(ComposedPalette(), true);   // bottom row first, for the texture
            for (int y = Viewport.yMin; y < Viewport.yMax; y++)
                for (int x = Viewport.xMin; x < Viewport.xMax; x++)
                    if (l.SeeThroughColour < 0 || canvas.Px[y * Width + x] == l.SeeThroughColour)
                        rgba[((Height - 1 - y) * Width + x) * 4 + 3] = 0;
            string half = l.SecondHalfEntry >= 0 ? $", {l.SecondHalfEntry + composedSet * l.SetStride}" : "";
            SetFrame(rgba, Width, Height, $"RES{l.Group} entries {top}{half} (play screen, set {composedSet})");
            compassKey = int.MinValue;   // redraw the compass in the new palette
            compassShade = null;
            LoadError = null;
            return true;
        }

        /// <summary>The composed frame's palette, brightened by the palette's intensity (ScreenPalettes.Brightened).</summary>
        Palette ComposedPalette() => ScreenPalettes.Brightened(colors.Get(composedPalette), composedIntensity);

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
            var hd = loader.HdArt.Get("RES" + c.Group, entry, -1, 1);
            int key = hd != null ? angle : PlayScreen.CompassOffset(angle);
            if (key == compassKey && compass != null) return;
            var band = Sheet(c.Group, entry);
            if (band == null) return;
            compassKey = key;
            if (hd != null)
            {
                compassShade ??= ShadeFactors(band, ComposedPalette());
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
        /// The edge shading as one brightness factor per window column, for an HD band: for each value v of the
        /// shading table, the summed RGB of the original band's pixels after "index minus v" over their summed RGB
        /// before (in <paramref name="palette"/>). So each column is darkened as much as the original darkens it on
        /// average, its corners included. 1 where nothing is shaded.
        /// </summary>
        static float[] ShadeFactors(SpriteSheet band, Palette palette)
        {
            var p = Picture.Of(band);
            var factors = new float[40];
            for (int col = 0; col < factors.Length; col++)
            {
                int v = PlayScreen.CompassShade(col);
                factors[col] = 1f;
                if (v == 0 || p.IsEmpty) continue;
                long before = 0, after = 0;
                for (int i = 0; i < p.Width * p.Height; i++)
                {
                    int k = p.Pixels[p.Start + i], d = (byte)(k - v);
                    before += palette.Rgb[k * 3] + palette.Rgb[k * 3 + 1] + palette.Rgb[k * 3 + 2];
                    after += palette.Rgb[d * 3] + palette.Rgb[d * 3 + 1] + palette.Rgb[d * 3 + 2];
                }
                if (before > 0) factors[col] = (float)after / before;
            }
            return factors;
        }

        /// <summary>
        /// The compass window from an HD band <paramref name="hd"/> (the original band is <paramref name="originalWidth"/>
        /// columns wide): the position is a share of the band's width, 192 x angle / 360 band columns exactly (not
        /// rounded to an original column), so the HD band moves in finer steps; each original window column is
        /// darkened by its <paramref name="shade"/> factor. Bottom row first, <paramref name="outWidth"/> = the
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
                float k = col < shade.Length ? shade[col] : 1f;
                for (int y = 0; y < height; y++)
                {
                    var s = hd.Pixels[y * width + sx];   // top row first
                    o[(height - 1 - y) * outWidth + x] = new Color32((byte)Mathf.Min(255, s.r * k + 0.5f), (byte)Mathf.Min(255, s.g * k + 0.5f),
                                                                     (byte)Mathf.Min(255, s.b * k + 0.5f), s.a);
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

        /// <summary>
        /// The HD override of the play screen (HD folder\RES2\95.png, docs/hd-textures.md), if there is one: drawn
        /// over the same 320 x 400 area. It is used as it is (export it with the colour shift, as the export does);
        /// the viewport's share of it is made see-through so the 3D view shows.
        /// </summary>
        bool LoadHd()
        {
            var img = loader.HdArt.Get("RES2", ScreenEntry, -1, 1);
            if (img == null) return false;
            int w = img.Width, h = img.Height;
            var px = new Color32[w * h];   // bottom row first, for the texture
            for (int y = 0; y < h; y++) Array.Copy(img.Pixels, y * w, px, (h - 1 - y) * w, w);
            int x0 = Mathf.RoundToInt(Viewport.xMin * (float)w / Width), x1 = Mathf.RoundToInt(Viewport.xMax * (float)w / Width);
            int y0 = Mathf.RoundToInt(Viewport.yMin * (float)h / Height), y1 = Mathf.RoundToInt(Viewport.yMax * (float)h / Height);
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++) px[(h - 1 - y) * w + x].a = 0;
            frame = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = $"RES2 entry {ScreenEntry} (play screen, HD)", filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
            };
            frame.SetPixels32(px);
            frame.Apply(false, false);
            Debug.Log($"[FRAME] play screen from the HD folder ({w} x {h})");
            return true;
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
            if (Composed && (loader.PictureSet != composedSet || loader.PaletteSet != composedPalette || loader.ArtIntensity != composedIntensity
                             || (party != null ? party.Save : null) != composedSave))
                Load();
            else if (Composed) FollowState();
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
            GUI.depth = 10;   // under the character sheet and the other panels
            var s = ScreenRect();
            var old = GUI.color;
            GUI.color = Color.black;   // letterbox
            if (s.x > 0) { GUI.DrawTexture(new Rect(0, 0, s.x, Screen.height), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(s.xMax, 0, Screen.width - s.xMax, Screen.height), Texture2D.whiteTexture); }
            if (s.y > 0) { GUI.DrawTexture(new Rect(0, 0, Screen.width, s.y), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(0, s.yMax, Screen.width, Screen.height - s.yMax), Texture2D.whiteTexture); }
            GUI.color = old;
            GUI.DrawTexture(s, frame);
            var compassLayout = Layout.Compass;
            if (compassLayout != null && compass != null)
            {
                var w = compassLayout.Window;
                GUI.DrawTexture(ToGui(new RectInt(w.X, w.Y, w.W, w.H)), compass);
            }
            if (Layout.Strip != null) return;   // the party strip is part of the composed frame
            if (party == null || party.Save == null) return;
            if (small == null)
            {
                small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerCenter, wordWrap = false, clipping = TextClipping.Overflow };
                shadow = new GUIStyle(small);
                shadow.normal.textColor = Color.black;
            }
            small.fontSize = shadow.fontSize = Mathf.Max(9, Mathf.RoundToInt(s.height / 400f * 9f));
            for (int i = 0; i < PortraitBoxes.Length && i < party.Save.Party.Length; i++)
            {
                var c = party.Save.Party[i];
                if (c.IsEmpty) continue;
                var r = ToGui(PortraitBoxes[i]);
                var tex = party.Portrait(i);
                if (tex != null) GUI.DrawTexture(r, tex);
                if (effects == null) effects = GetComponent<PortraitEffects>();
                effects?.Draw(r, i);
                if (!labels) continue;
                string text = $"{c.Name}\n{c.HitPoints}/{c.MaxHitPoints}";
                GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height - 2), text, shadow);
                small.normal.textColor = c.HitPoints * 2 < c.MaxHitPoints ? new Color(1f, 0.5f, 0.4f) : Color.white;
                GUI.Label(new Rect(r.x, r.y, r.width, r.height - 2), text, small);
            }
        }

        void OnDestroy()
        {
            if (frame != null) Destroy(frame);
            if (compass != null) Destroy(compass);
        }
    }
}
