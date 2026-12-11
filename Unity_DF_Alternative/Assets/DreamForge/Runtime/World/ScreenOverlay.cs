// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// Shows the screens the simulation draws itself (GameState.Screen, Simulation/Screens): the picture over the 3D view
    /// (the mirror's flight), the message line and, while one is open, the page of a spoken sentence, a text, a picture or
    /// a placard, over the play screen in the same
    /// rectangle as GameFrame. Each layer becomes a texture again only when the layers' version or the palette set
    /// changes. Only shows; the simulation decides what stands there and when it goes.
    /// </summary>
    [RequireComponent(typeof(LevelLoader))]
    public sealed class ScreenOverlay : MonoBehaviour
    {
        /// <summary>The layers to show (set by SimulationHost with each new game); null shows nothing.</summary>
        public ScreenLayers Layers
        {
            get => layers;
            set { layers = value; version = -1; }   // a new game's layers count their versions from 0 again
        }
        ScreenLayers layers;
        /// <summary>The palette set they are drawn in (the state's current one).</summary>
        public int PaletteSet { get; set; }

        LevelLoader loader;
        GameFrame frame;
        ColorsFile colors;
        Texture2D view, message, page;
        int version = -1, set = -1;
        bool pageShown, viewShown;

        void Awake()
        {
            loader = GetComponent<LevelLoader>();
            frame = GetComponent<GameFrame>();
        }

        void LateUpdate()
        {
            if (Layers == null) return;
            if (Layers.Version == version && PaletteSet == set) return;
            if (colors == null)
            {
                string path = DataPaths.Resolve(loader.Game, "COLORS", loader.DataFolderOverride, out string error);
                if (path == null) { Debug.LogWarning($"[SCREENS] {error}"); Layers = null; return; }
                colors = ColorsFile.Open(path);
            }
            var palette = colors.Get(Mathf.Max(0, PaletteSet));
            viewShown = Layers.ShownViewPicture >= 0;
            if (viewShown) view = Fill(view, Layers.View, palette);
            message = Fill(message, Layers.Message, palette);
            pageShown = Layers.PageOpen;
            if (pageShown) page = Fill(page, Layers.Page, palette);
            version = Layers.Version;
            set = PaletteSet;
        }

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
            if (Layers == null || frame == null || !frame.Showing || message == null) return;
            GUI.depth = -5;   // over the play screen and the party panel, under the character sheet and the cursor
            var s = GameFrame.ScreenRect();
            if (viewShown && view != null) GUI.DrawTexture(s, view);   // the picture with the view frame's pieces over it
            GUI.DrawTexture(s, message);
            if (pageShown && page != null) GUI.DrawTexture(s, page);
        }

        void OnDestroy()
        {
            if (view != null) Destroy(view);
            if (message != null) Destroy(message);
            if (page != null) Destroy(page);
        }
    }
}
