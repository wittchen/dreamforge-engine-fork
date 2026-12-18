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
    /// screen black when the frame is hidden. Each layer becomes a texture again
    /// only when the layers' version, the whole-screen layer's calls or the palette set change; with HD overrides the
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
            }
        }
        ScreenLayers layers;
        /// <summary>The game's clock in ticks (SimulationHost sets it every frame it pumps): the defeat's wipe plays on it.</summary>
        public double Clock { get; set; }
        /// <summary>The palette set they are drawn in (the state's current one).</summary>
        public int PaletteSet { get; set; }

        [SerializeField, Range(1, 8)] int hdScale = 4;

        LevelLoader loader;
        GameFrame frame;
        ColorsFile colors;
        Texture2D view, message, page, full;
        int version = -1, set = -1;
        bool pageShown, viewShown, fullShown;
        HdComposer fullHd;
        // The whole-screen layer as last drawn: its calls, the palette set, its count of replaced lists, and the last call
        // (a list started again tells by a differing call, fewer calls or a changed count).
        int fullOps, fullSet = -1, fullResets = -1;
        IndexedCanvas.Op fullLast;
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
            if (Layers.Version == version && PaletteSet == set && !fullGrew) return;
            if (colors == null)
            {
                string path = DataPaths.Resolve(loader.Game, "COLORS", loader.DataFolderOverride, out string error);
                if (path == null) { Debug.LogWarning($"[SCREENS] {error}"); Layers = null; return; }
                colors = ColorsFile.Open(path);
            }
            var palette = colors.Get(Mathf.Max(0, PaletteSet));
            viewShown = Layers.ShownViewPicture >= 0;
            if (viewShown) FillView(palette);
            else viewRaw = null;
            message = Fill(message, Layers.Message, palette);
            pageShown = Layers.PageOpen;
            if (pageShown) page = Fill(page, Layers.Page, palette);
            bool opened = Layers.FullOpen && !fullShown;
            fullShown = Layers.FullOpen;
            if (fullShown) FillFull(palette, opened);
            else fullOps = 0;
            version = Layers.Version;
            set = PaletteSet;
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

        void FillFull(Palette palette, bool opened)
        {
            var c = Layers.Full;
            if (!UsesHd)
            {
                full = Fill(full, c, palette);
                fullOps = c.Ops.Count;
                return;
            }
            int w = c.Width * hdScale, h = c.Height * hdScale;
            if (full != null && full.width != w) { Destroy(full); full = null; }
            if (full == null)
                full = new Texture2D(w, h, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            if (fullHd == null || fullHd.Scale != hdScale) { fullHd = new HdComposer(c.Width, c.Height, hdScale); fullOps = 0; }
            bool again = opened || PaletteSet != fullSet || c.Ops.Count < fullOps || c.Resets != fullResets   // calls replaced or taken out (the conversation's pages)
                         || fullOps > 0 && !Same(c.Ops[fullOps - 1], fullLast);
            fullResets = c.Resets;
            fullHd.Compose(c, palette, loader.HdArt, again ? 0 : fullOps);
            fullOps = c.Ops.Count;
            fullLast = c.Ops[fullOps - 1];
            fullSet = PaletteSet;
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
                GUI.DrawTexture(s, full);
                if (pageShown && page != null) GUI.DrawTexture(s, page);
                return;
            }
            if (!frame.Showing) return;
            if (viewShown && view != null) GUI.DrawTexture(s, view);   // the picture with the view frame's pieces over it
            GUI.DrawTexture(s, message);
            if (pageShown && page != null) GUI.DrawTexture(s, page);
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
        }
    }
}
