// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// Shows the screens the simulation draws itself (GameState.Screen, Simulation/Screens): the picture over the 3D view
    /// (the mirror's flight), the message line and, while one is open, the page of a spoken sentence, a text, a picture or
    /// a placard, over the play screen in the same
    /// rectangle as GameFrame. While the whole-screen layer is open (the inventory) it stands instead of the play screen,
    /// on black, also when the frame is hidden, with the page over it; the conversation's pages (ScreenLayers.FullOverPlay)
    /// lie over the standing play screen with its view picture and message line instead, with the window around the
    /// screen black when the frame is hidden. A spell book screen shows in its own palette, dimmed under its list
    /// (GameState.ScreenPalette, ScreenPaletteDimmed; <see cref="ScreenPalettes"/>), a film's pictures in the film's own
    /// palette (GameState.FilmPalette), redrawn with each new picture and each change of that palette, and the palette's fades between the
    /// screens darken the whole window (<see cref="PaletteFade"/>). The view picture (with the defeat's wipe) and the page
    /// (the game menu's strip too) show also while the frame is hidden (H), in the screen's place, since the game waits
    /// for a click on them; not in the view from above, where nothing is pumped; the message line shows with the frame.
    /// While a member detects undead or enemies, the Detect labels stand over the figures in the 3D view
    /// (<see cref="DrawDetectLabels"/>). Each layer becomes a texture again
    /// only when the layers' version, the whole-screen layer's calls or the palettes change, while a film runs also when the
    /// whole-screen layer's list starts again (IndexedCanvas.Resets: each new picture) or the film's palette changes, then the
    /// whole-screen layer alone, at the screen's size and never with HD overrides; with HD overrides the
    /// whole-screen layer is composed at <see cref="hdScale"/> times the size, its new calls drawn on what stands, and
    /// again from the start when its calls were replaced or taken out (IndexedCanvas.Resets: the conversation's pages).
    /// Only shows; the simulation decides what stands there and when it goes.
    /// </summary>
    [RequireComponent(typeof(LevelLoader))]
    public sealed class ScreenOverlay : MonoBehaviour
    {
        /// <summary>The layers to show (set by SimulationHost with each new game); null shows nothing.</summary>
        public ScreenLayers Layers
        {
            get => layers;
            set
            {
                layers = value;
                version = -1;   // a new game's layers count their versions from 0 again
                wipesSeen = value?.Wipes ?? 0;
                wiping = false;
                viewRaw = null;
                fade.Reset();
                labelFailedFor = (-1, -1);
            }
        }
        ScreenLayers layers;
        /// <summary>The game's clock in ticks (SimulationHost sets it every frame it pumps): the defeat's wipe plays on it.</summary>
        public double Clock { get; set; }
        /// <summary>The palette set they are drawn in (the state's current one).</summary>
        public int PaletteSet { get; set; }
        /// <summary>The COLORS entry the whole-screen layer is drawn in instead of the palette set, -1 for none, and whether it is dimmed (GameState.ScreenPalette, ScreenPaletteDimmed).</summary>
        public int ScreenPalette { get; set; } = -1;
        public bool ScreenPaletteDimmed { get; set; }
        /// <summary>The option "Palette Intensity" every palette here is brightened by (GameOptions.PaletteIntensity; ScreenPalettes.Brightened).</summary>
        public int PaletteIntensity { get; set; }
        /// <summary>The view rolls out of its window (<see cref="RolledView"/>): no Detect labels over it.</summary>
        public bool ViewRolls { get; set; }
        /// <summary>How many palette fades out and in the game ran (GameState.PaletteFadesOut, PaletteFadesIn).</summary>
        public int FadesOut { get; set; }
        public int FadesIn { get; set; }
        /// <summary>
        /// The film's palette while a film runs (GameState.FilmPalette: 768 bytes, 6 bits per component; null for none) and the
        /// count of its changes (FilmPaletteVersion): the whole-screen layer shows in it, without the palette's intensity and
        /// without dimming (<see cref="ScreenPalettes"/>), at the screen's own size, never composed with HD overrides.
        /// </summary>
        public byte[] FilmPalette { get; set; }
        public int FilmPaletteVersion { get; set; }

        [SerializeField, Range(1, 8)] int hdScale = 4;

        LevelLoader loader;
        GameFrame frame;
        ColorsFile colors;
        Texture2D view, message, page, full;
        int version = -1, set = -1, intensity, artVersion;   // LevelLoader.ArtVersion
        (int Palette, bool Dimmed) screenSet = (-1, false);
        readonly PaletteFade fade = new PaletteFade();
        bool pageShown, viewShown, fullShown;
        HdComposer fullHd;
        // The whole-screen layer as last drawn: its calls, the palette set, its count of replaced lists, and the last call
        // (a list started again tells by a differing call, fewer calls or a changed count).
        int fullOps, fullResets = -1;
        (int Set, int Palette, bool Dimmed, int Intensity) fullSet = (-1, -1, false, 0);
        IndexedCanvas.Op fullLast;
        // While a film runs: the film's palette version and the whole-screen layer's count of replaced lists as last drawn
        // (each film picture draws the layer anew), and whether the whole-screen layer last showed a film's picture.
        (bool On, int Version, int Resets) filmSeen = (false, 0, 0);
        bool fullFilm;
        // The defeat's wipe (ScreenLayers.WipeRandomRows): the view layer before and after it, the passes of its steps,
        // how long it has played; the view layer as last drawn (bottom row first).
        byte[] viewRaw, wipeFrom, wipeTo, wipeMix;
        ushort[] wipePass;
        int wipesSeen, wipePasses;
        double wipeStart;
        bool wiping;

        void Awake()
        {
            loader = GetComponent<LevelLoader>();
            frame = GetComponent<GameFrame>();
        }

        void LateUpdate()
        {
            if (Layers == null) return;
            Refresh();
            if (wiping && Layers != null) StepWipe();
        }

        void Refresh()
        {
            bool fullGrew = Layers.FullOpen && Layers.Full.Ops.Count != fullOps;
            bool film = FilmPalette != null;
            // A film draws each picture anew on the whole-screen layer (its list starts again: Full.Resets) and fades through
            // its palette alone (FilmPaletteVersion); neither counts the layers' version.
            var filmNow = (film, film ? FilmPaletteVersion : 0, film && Layers.FullOpen ? Layers.Full.Resets : 0);
            bool changed = Layers.Version != version || PaletteSet != set || (ScreenPalette, ScreenPaletteDimmed) != screenSet || PaletteIntensity != intensity
                           || loader.ArtVersion != artVersion;
            if (!changed && !fullGrew && filmNow == filmSeen) return;
            if (colors == null)
            {
                string path = DataPaths.Resolve(loader.Game, "COLORS", loader.DataFolderOverride, out string error);
                if (path == null) { Debug.LogWarning($"[SCREENS] {error}"); Layers = null; return; }
                colors = ColorsFile.Open(path);
            }
            if (loader.ArtVersion != artVersion) fullHd = null;     // composed from the start, when it shows HD pictures again
            artVersion = loader.ArtVersion;
            var palette = ScreenPalettes.Brightened(colors.Get(Mathf.Max(0, PaletteSet)), PaletteIntensity);
            if (changed || fullGrew)   // a film's new picture or palette alone redraws only the whole-screen layer
            {
                viewShown = Layers.ShownViewPicture != -1;
                if (viewShown) FillView(palette);
                else viewRaw = null;
                message = Fill(message, Layers.Message, palette);
                pageShown = Layers.PageOpen;
                if (pageShown) page = Fill(page, Layers.Page, palette);
            }
            bool opened = Layers.FullOpen && !fullShown;
            fullShown = Layers.FullOpen;
            if (fullShown) FillFull(ScreenPalettes.ForFull(colors.Count, colors.Get, palette, ScreenPalette, ScreenPaletteDimmed, PaletteIntensity, FilmPalette), opened);
            else fullOps = 0;
            filmSeen = filmNow;
            version = Layers.Version;
            set = PaletteSet;
            intensity = PaletteIntensity;
            screenSet = (ScreenPalette, ScreenPaletteDimmed);
        }

        /// <summary>
        /// The view layer anew; when a wipe ran since, it plays from the picture shown before (<see cref="StepWipe"/>).
        /// </summary>
        void FillView(Palette palette)
        {
            var raw = Layers.View.ToRgba(palette, true);
            bool wiped = Layers.Wipes != wipesSeen;
            wipesSeen = Layers.Wipes;
            wiping = wiped && viewRaw != null && viewRaw.Length == raw.Length && Layers.View.Height == ScreenLayers.WipeStrips;
            if (wiping)
            {
                wipeFrom = viewRaw;
                wipeTo = raw;
                wipeMix = wipeMix != null && wipeMix.Length == raw.Length ? wipeMix : new byte[raw.Length];
                wipePass = (ushort[])Layers.WipePass.Clone();
                wipePasses = Layers.WipePasses;
                wipeStart = Clock;
            }
            viewRaw = raw;
            view = Load(view, Layers.View.Width, Layers.View.Height, wiping ? wipeFrom : raw);
        }

        /// <summary>
        /// One frame of the defeat's wipe: each strip (a screen row) shows the picture after the wipe from the left edge
        /// to the steps whose pass has come, over <see cref="ScreenLayers.WipeTicks"/> of the game's ticks (<see cref="Clock"/>:
        /// it stands while the game stands).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the original's wipe copies its strips at the machine's pace; here the kept passes play over the 18 ticks the picture behind it stands")]
        void StepWipe()
        {
            double t = (Clock - wipeStart) / ScreenLayers.WipeTicks;
            int width = Layers.View.Width, height = Layers.View.Height;
            if (t >= 1)
            {
                wiping = false;
                view = Load(view, width, height, wipeTo);
                return;
            }
            double reached = t * wipePasses;
            System.Buffer.BlockCopy(wipeFrom, 0, wipeMix, 0, wipeMix.Length);
            for (int k = 0; k < ScreenLayers.WipeStrips; k++)
            {
                int steps = 0;
                while (steps < ScreenLayers.WipeSteps && wipePass[k * ScreenLayers.WipeSteps + steps] < reached) steps++;
                if (steps == 0) continue;
                int at = (height - 1 - k) * width * 4;   // bottom row first
                System.Buffer.BlockCopy(wipeTo, at, wipeMix, at, System.Math.Min(steps * 4, width) * 4);
            }
            view = Load(view, width, height, wipeMix);
        }

        static Texture2D Load(Texture2D t, int width, int height, byte[] rgba)
        {
            if (t == null)
                t = new Texture2D(width, height, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            t.LoadRawTextureData(rgba);
            t.Apply(false);
            return t;
        }

        /// <summary>Whether any whole-screen art has an HD override file.</summary>
        bool UsesHd => loader.HdArt != null && (loader.HdArt.HasAny("RES1") || loader.HdArt.HasAny("RES2") || loader.HdArt.HasAny("RES0"));

        [NotOriginal(NotOriginalKind.Addition, "a film's picture shows as each frame of the presentation finds it: when one frame spans several of the game's ticks (fewer than 18 frames a second), the film's pictures between are not shown")]
        void FillFull(Palette palette, bool opened)
        {
            var c = Layers.Full;
            bool film = FilmPalette != null;
            if (!UsesHd || film)
            {
                // A film's pictures have no HD overrides: at the screen's size, never composed at hdScale times it.
                if (full != null && (full.width != c.Width || full.filterMode != FilterMode.Point)) { Destroy(full); full = null; }
                full = Fill(full, c, palette);
                fullOps = c.Ops.Count;
                fullFilm = film;
                return;
            }
            int w = c.Width * hdScale, h = c.Height * hdScale;
            if (full != null && (full.width != w || full.filterMode != FilterMode.Bilinear)) { Destroy(full); full = null; }
            if (full == null)
                full = new Texture2D(w, h, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            if (fullHd == null || fullHd.Scale != hdScale) { fullHd = new HdComposer(c.Width, c.Height, hdScale); fullOps = 0; }
            var paletteNow = (PaletteSet, ScreenPalette, ScreenPaletteDimmed, PaletteIntensity);
            bool again = opened || fullFilm || paletteNow != fullSet || c.Ops.Count < fullOps || c.Resets != fullResets   // calls replaced or taken out (the conversation's pages)
                         || fullOps > 0 && !Same(c.Ops[fullOps - 1], fullLast);
            fullResets = c.Resets;
            fullFilm = false;
            // The files have the screen's own colours: the palette's intensity and the dimming move them.
            var files = ScreenPalettes.OfFiles(colors.Count, colors.Get, colors.Get(Mathf.Max(0, PaletteSet)), ScreenPalette, ScreenPaletteDimmed, PaletteIntensity);
            fullHd.Compose(c, palette, loader.HdArt, again ? 0 : fullOps, files);
            fullOps = c.Ops.Count;
            fullLast = c.Ops[fullOps - 1];
            fullSet = paletteNow;
            full.SetPixels32(fullHd.BottomUp());
            full.Apply(false);
        }

        static bool Same(IndexedCanvas.Op a, IndexedCanvas.Op b) =>
            a.What == b.What && a.X == b.X && a.Y == b.Y && a.W == b.W && a.H == b.H && a.Colour == b.Colour
            && a.Picture.Pixels == b.Picture.Pixels && a.Picture.Start == b.Picture.Start && a.Remap == b.Remap
            && a.Recolour == b.Recolour && a.Shade == b.Shade;

        static Texture2D Fill(Texture2D t, IndexedCanvas c, Palette palette)
        {
            if (t == null)
                t = new Texture2D(c.Width, c.Height, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            t.LoadRawTextureData(c.ToRgba(palette, true));   // bottom row first, for the texture
            t.Apply(false);
            return t;
        }

        void OnGUI()
        {
            if (Layers == null || frame == null || message == null) return;
            GUI.depth = -5;   // over the play screen and the party panel, under the character sheet and the cursor
            DrawLayers();
            DrawFade();
        }

        void DrawLayers()
        {
            var s = GameFrame.ScreenRect();
            if (fullShown && full != null)
            {
                // Instead of the play screen, the 3D view and the frame, whether the frame shows or not; the conversation's
                // pages lie over the standing play screen instead, as the original's pages hold it until one is shown.
                if (!Layers.FullOverPlay) Black(new Rect(0, 0, Screen.width, Screen.height));
                else if (frame.Showing)
                {
                    if (viewShown && view != null) GUI.DrawTexture(s, view);   // the play screen's own layers under the pages
                    GUI.DrawTexture(s, message);
                }
                else
                {
                    // Frame not showing (hidden with H, or the top-down view): the window around the 4:3 screen goes
                    // black as with the inventory, covering what is drawn there below this depth (the party strip, the
                    // on-screen log) (Thomas, 18.12.2026); the screen itself keeps the full-window 3D view under the
                    // pages' clear parts (a sentence's box before the first page is shown).
                    Black(new Rect(0, 0, s.x, Screen.height));
                    Black(new Rect(s.xMax, 0, Screen.width - s.xMax, Screen.height));
                    Black(new Rect(s.x, 0, s.width, s.y));
                    Black(new Rect(s.x, s.yMax, s.width, Screen.height - s.yMax));
                }
                HdArt.Draw(s, full);
                if (pageShown && page != null) GUI.DrawTexture(s, page);
                return;
            }
            if (!ViewRolls) DrawDetectLabels();   // part of the 3D view: under the view picture, the message line and the page
            // The pictures of the game's sequences (the view picture, the defeat's wipe, the page) show also when the frame
            // is hidden (H), in the screen's place: the game waits for a click on them. Not in the view from above: there
            // the eye is off, nothing is pumped and no click could close them; they show again when the view comes back.
            // The message line belongs to the frame.
            if (loader.Player == null || loader.Player.Eye == null || !loader.Player.Eye.enabled) return;
            if (viewShown && view != null) GUI.DrawTexture(s, view);   // the picture with the view frame's pieces over it
            if (frame.Showing) GUI.DrawTexture(s, message);
            if (pageShown && page != null) GUI.DrawTexture(s, page);
        }

        /// <summary>
        /// The palette's fades (pal_fade_out, pal_fade_in): the whole window darkened towards black by the share
        /// <see cref="PaletteFade"/> gives on the game's clock; black after a fade out until the next fade in. The pointer,
        /// drawn above, stays (the original's fade takes it too).
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the fade darkens the window by a black cover instead of the palette's entries, and leaves the pointer bright")]
        void DrawFade()
        {
            double level = fade.Level(FadesOut, FadesIn, Clock);
            if (level >= 1 || Event.current.type != EventType.Repaint) return;
            var colour = GUI.color;
            GUI.color = new Color(0, 0, 0, (float)(1 - level));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = colour;
        }

        // ---- the Detect labels ----

        /// <summary>The original's view: 256 x 256 pixels; its middle row (the horizon) is screen row 4 + 0x80.</summary>
        const int ViewPixels = 256, HorizonRow = 4 + 0x80;

        Texture2D label;
        int labelEntry = -1, labelSet = -1, labelIntensity;
        Vector2Int labelSize;
        /// <summary>The picture and palette set the label last failed to be read in; tried again with another one or a new game.</summary>
        (int Entry, int Set) labelFailedFor = (-1, -1);

        /// <summary>
        /// While a member detects undead or enemies, the label over each figure of the scene's draw list that
        /// <see cref="DrawList.Labelled"/> names (docs/formats/images.md, "Detect labels"): picture 0 of RES0 HUD base + the
        /// game's <see cref="SpellTables.DetectLabelPicture"/>, its top left <see cref="DrawList.LabelColumnOffset"/> columns
        /// right of the figure's middle and at <see cref="DrawList.LabelRow"/> of its distance, clipped to the 3D view (the
        /// original widens its clip to the view for them). One label pixel is one pixel of the original's view. The column
        /// and the horizon come from where the figure's card stands now (LevelLoader.FigurePoint), so the label follows the
        /// in-between frames' glide and mouse look's turn and tilt.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/sprites.c", "view_draw_sprites")]
        [NotOriginal(NotOriginalKind.Addition, "the label stands by the figure's card where it is shown now (in-between frames, mouse look); the original draws it at the scene's column and row. " +
                                               "All labels lie over the view's figures, while the original draws each right after its figure, farthest first, so a nearer figure covers a farther label")]
        void DrawDetectLabels()
        {
            var g = loader.Host != null ? loader.Host.State : null;
            if (g == null || (g.DetectUndead == 0 && g.DetectEnemies == 0) || g.Spells == null || g.Art == null) return;
            var cam = loader.Player != null ? loader.Player.Eye : null;
            if (cam == null || !cam.enabled || Event.current.type != EventType.Repaint) return;
            var picture = LabelPicture(g);
            if (picture == null) return;
            var pr = cam.pixelRect;   // screen pixels, origin bottom left
            float kx = pr.width / ViewPixels, ky = pr.height / ViewPixels;
            GUI.BeginGroup(new Rect(pr.x, Screen.height - pr.yMax, pr.width, pr.height));   // the clip: the 3D view
            var list = g.DrawList;
            for (int j = 0; j < list.Count; j++)
            {
                var e = list[j];
                if (!DrawList.Labelled(g, e) || !loader.FigurePoint(e.Index, cam, out var world)) continue;
                var at = cam.WorldToScreenPoint(world);
                if (at.z <= 0) continue;   // behind the camera
                float x = at.x - pr.x + g.Spells.DetectLabelColumn * kx;
                float y = pr.yMax - at.y + ((g.Spells.DetectLabelRow?.Invoke(g, e.Distance) ?? DrawList.LabelRow(e.Distance)) - HorizonRow) * ky;
                GUI.DrawTexture(new Rect(x, y, labelSize.x * kx, labelSize.y * ky), picture);
            }
            GUI.EndGroup();
        }

        /// <summary>The label's picture in the current palette set, made once per set; null when it can't be read.</summary>
        Texture2D LabelPicture(GameState g)
        {
            int own = g.Spells.DetectLabelGroup, entry = (own < 0 ? g.Art.HudBase : 0) + g.Spells.DetectLabelPicture;
            if (own < 0 && g.Art.HudBase < 0 || g.Spells.DetectLabelPicture < 0 || colors == null || labelFailedFor == (entry, PaletteSet)) return null;
            if (label != null && entry == labelEntry && PaletteSet == labelSet && PaletteIntensity == labelIntensity) return label;
            try
            {
                var p = g.Art.Sprite(own < 0 ? ViewPicture.HudGroup : own, entry, 0);
                if (p.IsEmpty) throw new System.InvalidOperationException("no picture 0");
                var c = new IndexedCanvas(p.Width, p.Height);
                c.Draw(p, 0, 0);
                if (label != null && (label.width != p.Width || label.height != p.Height)) { Destroy(label); label = null; }
                label = Fill(label, c, ScreenPalettes.Brightened(colors.Get(Mathf.Max(0, PaletteSet)), PaletteIntensity));
                labelSize = new Vector2Int(p.Width, p.Height);
                labelEntry = entry;
                labelSet = PaletteSet;
                labelIntensity = PaletteIntensity;
                return label;
            }
            catch (System.Exception ex)
            {
                labelFailedFor = (entry, PaletteSet);
                Debug.LogWarning($"[SCREENS] the Detect label (RES0 entry {entry}): {ex.GetType().Name}: {ex.Message}");
                return null;
            }
        }

        static void Black(Rect r)
        {
            if (r.width <= 0 || r.height <= 0) return;
            var colour = GUI.color;
            GUI.color = Color.black;   // blackTexture is see-through black, so the white one tinted
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = colour;
        }

        void OnDestroy()
        {
            if (view != null) Destroy(view);
            if (message != null) Destroy(message);
            if (page != null) Destroy(page);
            if (full != null) Destroy(full);
            if (label != null) Destroy(label);
        }
    }
}
