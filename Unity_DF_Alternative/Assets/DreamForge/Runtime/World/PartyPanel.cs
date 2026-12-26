// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using DreamForge.Core;
using DreamForge.Simulation;
using DreamForge.Formats;
using DreamForge.Settings;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// The party from the save the game starts from, and the plain party strip: the portraits, names and hit points of the
    /// simulation's party along the bottom while the game's frame is off (P toggles it). C and 1-4 click the first
    /// member's or that member's portrait, which opens the game's inventory (SimulationHost.OpenInventory).
    ///
    /// Data: SAVE.DAT (docs/formats/saves.md), names and labels from T, portraits from RES1 (in the palette of
    /// the level's palette set; 0 in M); where they are comes from the profile's
    /// SaveLayout and CharacterTextLayout. NOT FROM DATA: the layout.
    /// </summary>
    [RequireComponent(typeof(LevelLoader))]
    public sealed class PartyPanel : MonoBehaviour
    {
        [Tooltip("Save folder inside the game folder, e.g. SAVE01. Empty = the first SAVEnn folder with a SAVE.DAT.")]
        [SerializeField] string saveFolder = "";
        [SerializeField] bool panelVisible = true;

        static readonly CharacterTextLayout DefaultText = new CharacterTextLayout();

        LevelLoader loader;
        SaveGame save;
        TextFile text;
        ResFile res1;
        ColorsFile colors;
        Palette palette;
        /// <summary>The palette set the portraits are in (docs/formats/images.md).</summary>
        int shownPalette;
        /// <summary>The option "Palette Intensity" the portraits were made with (LevelLoader.ArtIntensity).</summary>
        int pictureIntensity, pictureVersion;   // LevelLoader.ArtIntensity, ArtVersion
        readonly Texture2D[] portraits = new Texture2D[SaveGame.PartySize];
        GUIStyle label, small, shadow;
        Texture2D white;

        public SaveGame Save => save;
        public string SavePath { get; private set; }
        public string LoadError { get; private set; }
        /// <summary>Where T keeps the names of character fields, and which RES1 entry is a portrait (the profile's, or M's).</summary>
        public CharacterTextLayout TextLayout => loader.Profile.Text ?? DefaultText;

        /// <summary>The panel's size in percent, from settings.json and the menu; PlayStyle.Original goes by 100.</summary>
        public int DisplaySize { get; set; } = 100;

        void Awake() => loader = GetComponent<LevelLoader>();

        /// <summary>LevelLoader calls <see cref="Load"/> in its Awake, before the first level, so the save can
        /// choose where to start. Loads here only if that didn't happen.</summary>
        void Start() { if (save == null && LoadError == null) Load(); }

        /// <summary>A save folder is chosen in the editor (else the game folder's first save is taken).</summary>
        public bool SaveChosen => !string.IsNullOrWhiteSpace(saveFolder);

        /// <summary>Loads the save (and T, RES1, COLORS). Returns false and sets <see cref="LoadError"/> if it can't.</summary>
        public bool Load()
        {
            LoadError = null;
            if (loader == null) loader = GetComponent<LevelLoader>();
            try
            {
                string game = loader.Game, over = loader.DataFolderOverride;
                string tPath = DataPaths.Resolve(game, "T", over, out string e1);
                string resPath = DataPaths.Resolve(game, "RES1", over, out string e2);
                string colorsPath = DataPaths.Resolve(game, "COLORS", over, out string e3);
                text = tPath != null ? TextFile.Open(tPath) : null;
                res1 = resPath != null ? ResFile.Open(resPath) : null;
                colors = colorsPath != null ? ColorsFile.Open(colorsPath) : null;
                shownPalette = loader.PaletteSet;
                pictureIntensity = loader.ArtIntensity;
                pictureVersion = loader.ArtVersion;
                palette = colors != null ? ScreenPalettes.Brightened(colors.Get(shownPalette), pictureIntensity) : null;
                if (text == null || res1 == null || palette == null)
                    Debug.LogWarning($"[PARTY] no names or portraits: {e1 ?? e2 ?? e3}");

                string savePath = FindSave(game, over);
                if (savePath == null) { LoadError = $"no SAVE.DAT found (save folder '{saveFolder}')"; Debug.LogWarning($"[PARTY] {LoadError}"); return false; }
                save = SaveGame.Open(savePath, loader.Profile.Saves);
                SavePath = savePath;
                MakePortraits();
                Debug.Log($"[PARTY] {Path.GetFileName(Path.GetDirectoryName(savePath))}/SAVE.DAT '{save.Title}': " +
                          string.Join(", ", save.Party.Where(c => !c.IsEmpty).Select(Summary)));
                return true;
            }
            catch (Exception ex)
            {
                LoadError = $"{ex.GetType().Name}: {ex.Message}";
                Debug.LogWarning($"[PARTY] {LoadError}");
                return false;
            }
        }

        /// <summary>Every SAVE.DAT in the game folder's SAVEnn subfolders, in folder order.</summary>
        public System.Collections.Generic.List<string> ListSaves()
        {
            string init = DataPaths.Resolve(loader.Game, "INIT", loader.DataFolderOverride, out _);
            return init == null ? new System.Collections.Generic.List<string>() : DataPaths.SaveFiles(init, DataPaths.Folders(loader.Game, loader.DataFolderOverride));
        }

        string FindSave(string game, string over)
        {
            // Any top-level game file gives the game folder; saves are in its SAVEnn subfolders.
            string init = DataPaths.Resolve(game, "INIT", over, out _);
            if (init == null) return null;
            if (string.IsNullOrWhiteSpace(saveFolder)) return DataPaths.SaveFiles(init, DataPaths.Folders(game, over)).FirstOrDefault();   // as the game list checks
            return DataPaths.FindFile(new[] { Path.Combine(Path.GetDirectoryName(init), saveFolder.Trim()) }, "SAVE.DAT");
        }

        readonly Character[] portraitOf = new Character[SaveGame.PartySize];   // the member each portrait was made for

        /// <summary>
        /// The members the panel shows: with the simulation its party, which joins and replacements change (the same rule
        /// as the frame's strip, GameFrame.StripState), else the save's.
        /// </summary>
        public Character[] Members
        {
            get
            {
                var g = loader.Host != null ? loader.Host.State : null;
                return g != null && Array.TrueForAll(g.Party, c => c != null) ? g.Party : save.Party;
            }
        }

        void MakePortraits()
        {
            var members = Members;
            for (int i = 0; i < portraits.Length; i++) MakePortraitFor(i, members[i]);
        }

        void MakePortraitFor(int slot, Character c)
        {
            if (portraits[slot] != null && !HdArt.IsOverride(portraits[slot])) Destroy(portraits[slot]);
            portraits[slot] = c == null || c.IsEmpty ? null : MakePortrait(c);
            portraitOf[slot] = c;
        }

        Texture2D MakePortrait(Character c) => MakePicture(CharacterText.PortraitResEntry(c, TextLayout), $"portrait {c.Portrait} of {c.Name}");

        /// <summary>A level with another palette set, another palette intensity or other art (LevelLoader.ArtVersion) redraws the portraits in its palette.</summary>
        void FollowPaletteSet()
        {
            if (save == null || colors == null) return;
            int set = loader.PaletteSet, intensity = loader.ArtIntensity;
            if (set == shownPalette && intensity == pictureIntensity && loader.ArtVersion == pictureVersion) return;
            pictureVersion = loader.ArtVersion;
            shownPalette = set;
            pictureIntensity = intensity;
            palette = ScreenPalettes.Brightened(colors.Get(set), intensity);
            MakePortraits();
        }

        /// <summary>RES1 entry <paramref name="entry"/> as a texture: the HD override (HD folder\RES1\&lt;entry&gt;.png)
        /// when there is one, otherwise the decoded original. Callers draw it into a rectangle of the original's size.</summary>
        Texture2D MakePicture(int entry, string what)
        {
            if (res1 == null || palette == null || entry < 0 || entry >= res1.Entries.Count) return null;
            try
            {
                var sheet = SpriteSheet.Decode(res1.ReadEntry(res1.Entries[entry]));
                var hd = loader.HdArt.Texture(Picture.Of(sheet, 0, "RES1", entry), colors.Get(shownPalette), palette);
                if (hd != null) return hd;
                // A large picture is stored as one sprite per row (S's portraits: 80 sprites of 48 x 1, docs/formats/images.md);
                // all of them make the picture, as Picture.Of reads it. M's portraits are one sprite.
                bool rows = sheet.Height == 1 && sheet.Count > 1;
                byte[] rgba = rows ? sheet.ToRgbaImage(palette, out _, out _) : sheet.ToRgba(0, palette);
                int w = sheet.Width, h = rows ? sheet.Count : sheet.Height, row = w * 4;
                var flipped = new byte[rgba.Length];   // Unity textures start at the bottom row
                for (int y = 0; y < h; y++) Buffer.BlockCopy(rgba, y * row, flipped, (h - 1 - y) * row, row);
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    name = $"RES1 entry {entry} ({what})", filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                };
                t.SetPixelData(flipped, 0);
                t.Apply(false, false);
                return t;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PARTY] {what} (RES1 entry {entry}): {ex.Message}");
                return null;
            }
        }

        // ---- names ----

        // A word of the game's strings, as the running game shows it (ScreenArt.Words).
        string Word(int first, int count, int k) =>
            k >= 0 && k < count && loader.Host?.State?.Art?.Words is { } words && words.TryGetValue(first + k, out string word) ? word : CharacterText.Name(text, first, count, k);

        public string RaceName(Character c) => Title(Word(TextLayout.Race, TextLayout.RaceCount, c.Race));

        /// <summary>"Fighter 5 / Mage 4": each class the character has, with its level, which stays on its line.</summary>
        public string ClassLine(Character c) => string.Join(" / ", Enumerable.Range(0, Character.Classes)
            .Where(i => c.ClassIds[i] >= 0)
            .Select(i => $"{Title(Word(TextLayout.Class, TextLayout.ClassCount, c.ClassIds[i]))}\u00a0{c.Levels[i]}"));

        internal static string Title(string s) => string.IsNullOrEmpty(s) ? s : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(GameFont.Unicode(s).ToLowerInvariant());

        string Summary(Character c) => $"{c.Name} ({RaceName(c)} {ClassLine(c)}, HP {c.HitPoints}/{c.MaxHitPoints})";

        // ---- input and drawing ----

        void Update()
        {
            FollowPaletteSet();
            var kb = SystemKeys.EngineKeyboard;   // none while Cmd is held: Cmd and a key is the system's
            var host = loader.Host;
            if (SimulationKeys.TextEntry) return;   // the keys are the game's text
            if (kb == null) return;
            if (host != null && host.State != null)
            {
                // The engine's shortcut: C (the first member there) and 1-4 click a portrait; the game decides what it opens.
                int member = -1;
                if (kb.cKey.wasPressedThisFrame) member = Array.FindIndex(host.State.Party, c => c != null && !c.IsEmpty);
                var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key };
                for (int i = 0; i < keys.Length; i++)
                    if (keys[i].wasPressedThisFrame) member = i;
                if (member >= 0) host.OpenInventory(member);
            }
            if (kb.pKey.wasPressedThisFrame) panelVisible = !panelVisible;
        }

        void OnGUI()
        {
            if (save == null) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { wordWrap = false };
                small = new GUIStyle(label) { wordWrap = true };     // three classes take two lines in a narrow window
                shadow = new GUIStyle(label);
                white = Texture2D.whiteTexture;
            }
            GUI.depth = 0;   // over the game frame
            var frame = GetComponent<GameFrame>();
            bool framed = frame != null && frame.Showing;   // the frame shows the portraits itself
            if (panelVisible && !framed) DrawPanel();
        }

        void Draw(Rect r, string s, Color c, GUIStyle st)
        {
            shadow.font = st.font; shadow.fontSize = st.fontSize; shadow.alignment = st.alignment; shadow.wordWrap = st.wordWrap;
            shadow.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), s, shadow);
            st.normal.textColor = c;
            GUI.Label(r, s, st);
        }

        void Box(Rect r, Color c)
        {
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old;
        }

        /// <summary>
        /// The plain panel's geometry at <paramref name="percent"/>, and the fonts in it: portrait height and width, slot width,
        /// the portraits' top, and the height of the hit point bar and of the key hint below the slots (each a row of the small
        /// font, so the text fits at any window size). The slots are as wide as their widest text beside the portrait needs, as
        /// far as four of them fit the window. False when a name or a class would be cut off there: only a line of several
        /// classes can take a second row.
        /// </summary>
        bool PanelGeometry(Character[] members, int percent, out float ph, out float pw, out float slotW, out float y, out float rowH)
        {
            label.fontSize = Mathf.Max(12, Screen.height * percent / 4800);   // each time: the window can be resized
            small.fontSize = Mathf.Max(10, Screen.height * percent / 6000);
            float widest = 0, longest = 0;      // the text on one line, and what no line break can shorten
            for (int i = 0; i < SaveGame.PartySize; i++)
            {
                if (members[i].IsEmpty) continue;
                string classes = ClassLine(members[i]);
                float name = Width(label, NameLine(i, members[i]));
                widest = Mathf.Max(widest, name, Width(small, classes));
                longest = Mathf.Max(longest, name);
                foreach (string one in classes.Split('/')) longest = Mathf.Max(longest, Width(small, one.Trim(' ')));
            }
            ph = Mathf.Round(Screen.height * 0.16f * percent / 100);
            pw = Mathf.Round(ph * 48f / 80f);
            slotW = Mathf.Min(pw + 8 + Mathf.Max(110f * percent / 100, Screen.width * 0.09f * percent / 100, widest), (Screen.width - 10) / SaveGame.PartySize - 8);
            rowH = small.fontSize + 6;
            y = Screen.height - rowH - 4 - rowH - 6 - ph;   // hint, gap, bar, gap, portrait from the bottom up
            return pw + 8 + longest <= slotW;

            static float Width(GUIStyle style, string text) => style.CalcSize(new GUIContent(text)).x + 1;
        }

        void DrawPanel()
        {
            float x0 = 10;
            var members = Members;
            int percent = loader.Host != null && loader.Host.Style == PlayStyle.Original ? 100 : DisplaySize;
            float ph, pw, slotW, y, rowH;
            // In a narrow window it grows only as far as every name fits, never below the size it has without the setting.
            while (!PanelGeometry(members, percent, out ph, out pw, out slotW, out y, out rowH) && percent > 100) percent = Mathf.Max(100, percent - 5);
            for (int i = 0; i < SaveGame.PartySize; i++)
            {
                var c = members[i];
                if (c != portraitOf[i]) MakePortraitFor(i, c);   // a companion joined or replaced a member
                float x = x0 + i * (slotW + 8);
                Box(new Rect(x - 3, y - 3, slotW + 6, ph + 6 + rowH + 6), new Color(0, 0, 0, 0.55f));
                if (c.IsEmpty) { Draw(new Rect(x, y, slotW, rowH), $"{i + 1}  {ProgramText.In("(empty)", "(leer)")}", Color.gray, small); continue; }
                if (portraits[i] != null) HdArt.Draw(new Rect(x, y, pw, ph), portraits[i]);
                float tx = x + pw + 8, tw = slotW - pw - 8;
                Draw(new Rect(tx, y, tw, label.fontSize + 6), NameLine(i, c), new Color(1, 0.88f, 0.6f), label);
                Draw(new Rect(tx, y + label.fontSize + 6, tw, ph - label.fontSize - 6), ClassLine(c), new Color(0.85f, 0.85f, 0.8f), small);
                // hit point bar
                float frac = c.MaxHitPoints > 0 ? Mathf.Clamp01((float)c.HitPoints / c.MaxHitPoints) : 0;
                var bar = new Rect(x, y + ph + 6, slotW, rowH);
                Box(bar, new Color(0.2f, 0.05f, 0.05f, 0.9f));
                Box(new Rect(bar.x, bar.y, bar.width * frac, bar.height), Color.Lerp(new Color(0.8f, 0.15f, 0.1f), new Color(0.2f, 0.75f, 0.25f), frac));
                Draw(new Rect(bar.x + 4, bar.y, bar.width, rowH), $"{HpLabel} {c.HitPoints}/{c.MaxHitPoints}", Color.white, small);
            }
            Draw(new Rect(x0, Screen.height - rowH, Screen.width, rowH), ProgramText.In("1-4 character   C sheet   P party", "1-4 Figur   C Charakterbogen   P Gruppe"), Color.gray, small);
        }

        static string NameLine(int slot, Character c) => $"{slot + 1} {Title(c.Name)}";

        string HpLabel => text != null ? Word(TextLayout.HitPointsLabel, 1, 0) : "H.P.";

        void OnDestroy()
        {
            foreach (var t in portraits) if (t != null && !HdArt.IsOverride(t)) Destroy(t);
        }
    }
}
