// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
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
    /// The party from a save (with the simulation its party, which joins and replacements change, as the frame's
    /// strip): portraits, names and hit points along the bottom, and a character sheet (C toggles it, 1-4 pick the
    /// character). With the simulation (all three games) C and 1-4 click the first member's or that member's
    /// portrait instead, which opens the game's inventory (SimulationHost.OpenInventory); a game without an inventory
    /// screen (none of the three) would get this sheet on the simulation's party (<see cref="SheetOnState"/>).
    ///
    /// Data: SAVE.DAT (docs/formats/saves.md), names and labels from T, portraits from RES1 (in the palette of
    /// the level's palette set; 0 in M), item names from OBJECTS.DAT; where they are comes from the profile's
    /// SaveLayout and CharacterTextLayout. NOT FROM DATA: the layout; the game's own panel art isn't drawn yet.
    /// </summary>
    [RequireComponent(typeof(LevelLoader))]
    public sealed class PartyPanel : MonoBehaviour
    {
        [Tooltip("Save folder inside the game folder, e.g. SAVE01. Empty = the first SAVEnn folder with a SAVE.DAT.")]
        [SerializeField] string saveFolder = "";
        [SerializeField] bool sheetVisible;
        [SerializeField] bool panelVisible = true;

        static readonly CharacterTextLayout DefaultText = new CharacterTextLayout();

        LevelLoader loader;
        SaveGame save;
        TextFile text;
        ResFile res1;
        ColorsFile colors;
        Palette palette;
        /// <summary>The palette set the portraits and icons are in (docs/formats/images.md).</summary>
        int shownPalette;
        /// <summary>The option "Palette Intensity" the portraits and icons were made with (LevelLoader.ArtIntensity).</summary>
        int pictureIntensity;
        readonly Texture2D[] portraits = new Texture2D[SaveGame.PartySize];
        int selected = -1;
        GUIStyle label, small, shadow;
        Texture2D white;

        public SaveGame Save => save;
        public string SavePath { get; private set; }
        public string LoadError { get; private set; }
        public TextFile Text => text;
        public int Selected => selected;
        public bool SheetVisible { get => sheetVisible; set => sheetVisible = value; }
        public Texture2D Portrait(int slot) => slot >= 0 && slot < portraits.Length ? portraits[slot] : null;
        /// <summary>Where T keeps the names of character fields, and which RES1 entry is a portrait (the profile's, or M's).</summary>
        public CharacterTextLayout TextLayout => loader.Profile.Text ?? DefaultText;

        CharacterScreen screen;

        void Awake()
        {
            loader = GetComponent<LevelLoader>();
            // The game's own character screen draws instead of the sheet below when its art loads (V switches).
            // Only for games whose profile has that art; the others keep the sheet below.
            screen = GetComponent<CharacterScreen>();
            if (screen == null && loader.Profile.HasCharacterScreenArt) screen = gameObject.AddComponent<CharacterScreen>();
        }

        /// <summary>Whether the game's character screen is drawn instead of the engine's sheet.</summary>
        bool GameScreen => screen != null && screen.Showing;

        /// <summary>LevelLoader calls <see cref="Load"/> in its Awake, before the first level, so the save can
        /// choose where to start. Loads here only if that didn't happen.</summary>
        void Start() { if (save == null && LoadError == null) Load(); }

        /// <summary>Loads the save (and T, RES1, COLORS). Returns false and sets <see cref="LoadError"/> if it can't.</summary>
        public bool Load(string savePath = null) => Load(savePath, null);

        /// <summary>A save folder is chosen in the editor (else the game folder's first save is taken).</summary>
        public bool SaveChosen => !string.IsNullOrWhiteSpace(saveFolder);

        /// <summary>
        /// <see cref="Load(string)"/> with the save at <paramref name="savePath"/> read already (<paramref name="read"/>, the
        /// one the game started from), so the panel shows the same save; null reads the file.
        /// </summary>
        public bool Load(string savePath, SaveGame read)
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
                palette = colors != null ? ScreenPalettes.Brightened(colors.Get(shownPalette), pictureIntensity) : null;
                if (text == null || res1 == null || palette == null)
                    Debug.LogWarning($"[PARTY] no names or portraits: {e1 ?? e2 ?? e3}");

                savePath ??= FindSave(game, over);
                if (savePath == null) { LoadError = $"no SAVE.DAT found (save folder '{saveFolder}')"; Debug.LogWarning($"[PARTY] {LoadError}"); return false; }
                save = read ?? SaveGame.Open(savePath, loader.Profile.Saves);
                SavePath = savePath;
                MakePortraits();
                if (selected < 0 || selected >= SaveGame.PartySize || save.Party[selected].IsEmpty)
                    selected = Array.FindIndex(save.Party, c => !c.IsEmpty);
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

        /// <summary>The title stored in a save (its first 50 bytes), or null if it can't be read.</summary>
        public static string SaveTitle(string path)
        {
            try
            {
                var b = new byte[SaveGame.TitleSize];
                using (var f = File.OpenRead(path)) if (f.Read(b, 0, b.Length) < b.Length) return null;
                int n = Array.IndexOf(b, (byte)0);
                return System.Text.Encoding.GetEncoding(28591).GetString(b, 0, n < 0 ? b.Length : n).Trim();
            }
            catch (IOException) { return null; }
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

        /// <summary>
        /// The simulation when it runs a game without an inventory screen of its own (InventoryLayout; none of the three): the character
        /// sheet stands in for it, shows the simulation's party and moves items by its pointer; else null.
        /// </summary>
        public GameState SheetOnState
        {
            get
            {
                var g = loader.Host != null ? loader.Host.State : null;
                return g != null && g.InventoryLayout == null ? g : null;
            }
        }

        /// <summary>Opens member <paramref name="member"/>'s sheet in place of the inventory (<see cref="SheetOnState"/>), only
        /// from the play screen as the inventory; false when it did not.</summary>
        public bool OpenOnState(int member)
        {
            var g = SheetOnState;
            return g != null && PlayScreenUp(g) && OpenSheet(member);
        }

        /// <summary>The play screen takes the clicks: no page, whole screen or menu of the simulation is open.</summary>
        public static bool PlayScreenUp(GameState g) => g.UiScreen == WorldClicks.ScreenView && !g.Screen.FullOpen && !g.Screen.PageOpen && !g.MenuOpen;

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

        /// <summary>A level with another palette set, or another palette intensity, redraws the portraits and item icons in its palette.</summary>
        void FollowPaletteSet()
        {
            if (save == null || colors == null) return;
            int set = loader.PaletteSet, intensity = loader.ArtIntensity;
            if (set == shownPalette && intensity == pictureIntensity) return;
            shownPalette = set;
            pictureIntensity = intensity;
            palette = ScreenPalettes.Brightened(colors.Get(set), intensity);
            MakePortraits();
            foreach (var t in icons.Values) if (t != null && !HdArt.IsOverride(t)) Destroy(t);
            icons.Clear();
        }

        readonly System.Collections.Generic.Dictionary<int, Texture2D> icons = new System.Collections.Generic.Dictionary<int, Texture2D>();

        /// <summary>
        /// The inventory picture of an item type: RES1 entry = OBJECTS.DAT icon (+0x2D). INFERRED from data, not in
        /// docs: 13 of 14 items checked show what their names say (swords, armour, helms, bow, potion, figurine);
        /// the mage spell book has icon 0, a sack.
        /// </summary>
        public Texture2D ItemIcon(int itemType)
        {
            var t = loader.ItemTypes?[itemType];
            if (t == null) return null;
            if (!icons.TryGetValue(t.Icon, out var tex))
                icons[t.Icon] = tex = MakePicture(t.Icon, $"icon {t.Icon} of {t.Name}");
            return tex;
        }

        /// <summary>RES1 entry <paramref name="entry"/> as a texture: the HD override (HD folder\RES1\&lt;entry&gt;.png)
        /// when there is one, otherwise the decoded original. Callers draw it into a rectangle of the original's size.</summary>
        Texture2D MakePicture(int entry, string what)
        {
            if (res1 == null || palette == null || entry < 0 || entry >= res1.Entries.Count) return null;
            var hd = loader.HdArt.Texture("RES1", entry, -1, 1);
            if (hd != null) return hd;
            try
            {
                var sheet = SpriteSheet.Decode(res1.ReadEntry(res1.Entries[entry]));
                // A large picture is stored as one sprite per row (S's portraits: 80 sprites of 48 x 1, docs/formats/images.md);
                // all of them make the picture, as Picture.Of reads it. M's portraits and the item icons are one sprite.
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

        public string RaceName(Character c) => Title(CharacterText.Name(text, TextLayout.Race, TextLayout.RaceCount, c.Race));
        public string SexName(Character c) => Title(CharacterText.Name(text, TextLayout.Sex, TextLayout.SexCount, c.Sex));
        public string AlignmentName(Character c) => Title(CharacterText.Name(text, TextLayout.Alignment, TextLayout.AlignmentCount, c.Alignment));

        /// <summary>"Fighter 5 / Mage 4": each class the character has, with its level.</summary>
        public string ClassLine(Character c) => string.Join(" / ", Enumerable.Range(0, Character.Classes)
            .Where(i => c.ClassIds[i] >= 0)
            .Select(i => $"{Title(CharacterText.Name(text, TextLayout.Class, TextLayout.ClassCount, c.ClassIds[i]))} {c.Levels[i]}"));

        public string AbilityLabel(int i) => text?[TextLayout.AbilityLabels + i] ?? new[] { "STR", "DEX", "CON", "INT", "WIS", "CHA" }[i];

        /// <summary>18/39 for exceptional strength, otherwise the score.</summary>
        public static string AbilityValue(Character c, int i, bool current) =>
            i == 0 && (current ? c.Ability[0] : c.BaseAbility[0]) == 18 && (current ? c.ExceptionalStrength : c.BaseExceptionalStrength) > 0
                ? $"18/{(current ? c.ExceptionalStrength : c.BaseExceptionalStrength):00}"
                : (current ? c.Ability[i] : c.BaseAbility[i]).ToString();

        string ItemName(int type) => type < 0 ? null : Title(loader.ItemTypes != null ? loader.ItemTypes.Name(type) : $"item {type}");

        static string Title(string s) => string.IsNullOrEmpty(s) ? s : System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(s.ToLowerInvariant());

        string Summary(Character c) => $"{c.Name} ({RaceName(c)} {ClassLine(c)}, HP {c.HitPoints}/{c.MaxHitPoints})";

        // ---- input and drawing ----

        void Update()
        {
            FollowPaletteSet();
            var kb = SystemKeys.EngineKeyboard;   // none while Cmd is held: Cmd and a key is the system's
            var host = loader.Host;
            if (SimulationKeys.TextEntry) { FreeMouseWhileSheetOpen(); return; }   // the keys are the game's text
            if (kb != null && host != null && host.State != null)
            {
                // The engine's shortcut: C (the first member there) and 1-4 click a portrait; the game decides what it opens.
                int member = -1;
                if (kb.cKey.wasPressedThisFrame) member = Array.FindIndex(host.State.Party, c => c != null && !c.IsEmpty);
                var keys = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key };
                for (int i = 0; i < keys.Length; i++)
                    if (keys[i].wasPressedThisFrame) member = i;
                if (SheetOnState == null) { if (member >= 0) host.OpenInventory(member); }
                else if (sheetVisible && kb.cKey.wasPressedThisFrame) sheetVisible = false;
                else if (member >= 0) OpenOnState(member);
                if (kb.pKey.wasPressedThisFrame) panelVisible = !panelVisible;
                FreeMouseWhileSheetOpen();
                return;
            }
            if (kb == null || save == null) return;
            if (kb.cKey.wasPressedThisFrame) sheetVisible = !sheetVisible;
            if (kb.pKey.wasPressedThisFrame) panelVisible = !panelVisible;
            var digits = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key };
            for (int i = 0; i < digits.Length; i++)
                if (digits[i].wasPressedThisFrame && !Members[i].IsEmpty) { selected = i; sheetVisible = true; }
            FreeMouseWhileSheetOpen();
        }

        bool freedMouse;

        /// <summary>The sheet takes the mouse (to move items); walking and looking stop until it closes.</summary>
        void FreeMouseWhileSheetOpen()
        {
            var p = loader.Player;
            if (p == null) return;
            bool open = sheetVisible && selected >= 0;
            if (open && !freedMouse)
            {
                freedMouse = true;
                p.SheetOpen = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (!open && freedMouse)
            {
                freedMouse = false;
                p.SheetOpen = false;
                held = null;
            }
        }

        // ---- moving items (click an item, then where it goes) ----

        ItemPlace? held;
        int heldSharedVersion;      // the shared inventory's Version when one of its entries was picked
        string moveMessage;

        // A picked shared entry whose list has changed since (G in the InventoryPanel, a pick-up): its index may name another item or none.
        bool HeldSharedStale => held != null && held.Value.IsShared && (loader.Inventory == null || loader.Inventory.Version != heldSharedVersion);

        /// <summary>The item picked to move, if any.</summary>
        public ItemPlace? Held => held;
        public string MoveMessage => moveMessage;

        /// <summary>A click on backpack slot <paramref name="slot"/> of party member <paramref name="character"/>:
        /// picks its item (a second click on it lets go), or puts the picked item there if the slot is empty.</summary>
        public void ClickBackpack(int character, int slot)
        {
            if (SheetOnState != null) { ClickOnState(character, slot); return; }
            var c = save.Party[character];
            if (c.Items[slot] >= 0)
            {
                bool same = held != null && !held.Value.IsShared && held.Value.Character == character && held.Value.Slot == slot;
                held = same ? (ItemPlace?)null : new ItemPlace(character, slot);
                moveMessage = held != null ? $"moving {ItemName(c.Items[slot])} - pick a slot or Put" : null;
                return;
            }
            if (held != null) MoveHeld(new ItemPlace(character, slot));
        }

        /// <summary>
        /// A click on slot <paramref name="slot"/> of member <paramref name="member"/> with the simulation: the item on the
        /// pointer and the one there change places (PartyItems.SwapWithPointer). Returns why not, null when there is nothing to say.
        /// </summary>
        public string ClickOnState(int member, int slot, bool enforceClassRules = true)
        {
            PartyItems.SwapWithPointer(SheetOnState, member, slot, enforceClassRules, out moveMessage);
            return moveMessage;
        }

        /// <summary>A click on shared inventory entry <paramref name="index"/> picks it; index -1 (the Put box)
        /// puts the picked backpack item into the shared inventory.</summary>
        public void ClickShared(int index)
        {
            var shared = loader.Inventory;
            if (shared == null) return;
            if (index >= 0 && index < shared.Items.Count)
            {
                held = ItemPlace.InShared(index);
                heldSharedVersion = shared.Version;
                moveMessage = $"moving {ItemName(shared.Items[index])} - pick a backpack slot";
                return;
            }
            if (held != null && !held.Value.IsShared) MoveHeld(ItemPlace.InShared(-1));
        }

        void MoveHeld(ItemPlace to)
        {
            if (loader.Inventory == null) return;   // the engine's sheet belongs to the old walker; the games have their own inventory
            if (HeldSharedStale)
            {
                held = null;
                moveMessage = "the shared inventory has changed - pick the item again";
                return;
            }
            var from = held.Value;
            int item = from.IsShared ? loader.Inventory.Items[from.Slot] : save.Party[from.Character].Items[from.Slot];
            if (PartyItems.Move(save, loader.Inventory, from, to, out string error))
            {
                moveMessage = $"moved {ItemName(item)} to " + (to.IsShared ? "the shared inventory" : Title(save.Party[to.Character].Name));
                Debug.Log($"[PARTY] {moveMessage} ({from} -> {to})");
            }
            else moveMessage = error;
            held = null;
        }

        void OnGUI()
        {
            if (save == null) return;
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { wordWrap = false };
                small = new GUIStyle(label);
                shadow = new GUIStyle(label);
                white = Texture2D.whiteTexture;
            }
            label.fontSize = Mathf.Max(12, Screen.height / 48);   // each time: the window can be resized
            small.fontSize = SmallFontSize;
            GUI.depth = 0;   // over the game frame
            var frame = GetComponent<GameFrame>();
            bool framed = frame != null && frame.Showing;   // the frame shows the portraits itself
            if (panelVisible && !framed && !(sheetVisible && selected >= 0)) DrawPanel();   // the sheet covers the panel
            if (sheetVisible && selected >= 0 && !GameScreen) DrawSheet(Members[selected]);
        }

        void Draw(Rect r, string s, Color c, GUIStyle st)
        {
            shadow.font = st.font; shadow.fontSize = st.fontSize; shadow.alignment = st.alignment;
            shadow.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), s, shadow);
            st.normal.textColor = c;
            GUI.Label(r, s, st);
        }

        void Box(Rect r, Color c)
        {
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old;
        }

        /// <summary>Opens <paramref name="slot"/>'s character sheet (false for an empty slot).</summary>
        public bool OpenSheet(int slot)
        {
            if (save == null || slot < 0 || slot >= SaveGame.PartySize || Members[slot].IsEmpty) return false;
            selected = slot;
            sheetVisible = true;
            return true;
        }

        /// <summary>Whether the plain party panel is on screen (it is hidden under the game frame and the sheet).</summary>
        public bool PanelShowing
        {
            get
            {
                var frame = GetComponent<GameFrame>();
                return save != null && panelVisible && !(frame != null && frame.Showing) && !(sheetVisible && selected >= 0);
            }
        }

        /// <summary>The small font's size; it grows with the window.</summary>
        static int SmallFontSize => Mathf.Max(10, Screen.height / 60);

        /// <summary>
        /// The plain panel's geometry: portrait height and width, slot width, the portraits' top, and the height of the hit
        /// point bar and of the key hint below the slots (each a row of the small font, so the text fits at any window size).
        /// </summary>
        static void PanelGeometry(out float ph, out float pw, out float slotW, out float y, out float rowH)
        {
            ph = Mathf.Round(Screen.height * 0.16f);
            pw = Mathf.Round(ph * 48f / 80f);
            slotW = pw + 8 + Mathf.Max(110f, Screen.width * 0.09f);
            rowH = SmallFontSize + 6;
            y = Screen.height - rowH - 4 - rowH - 6 - ph;   // hint, gap, bar, gap, portrait from the bottom up
        }

        /// <summary>The whole slot of party member <paramref name="i"/> in the plain panel, in GUI coordinates.</summary>
        public Rect PanelSlotRect(int i)
        {
            PanelGeometry(out float ph, out _, out float slotW, out float y, out float rowH);
            return new Rect(10 + i * (slotW + 8) - 3, y - 3, slotW + 6, ph + 6 + rowH + 6);
        }

        void DrawPanel()
        {
            PanelGeometry(out float ph, out float pw, out float slotW, out float y, out float rowH);
            float x0 = 10;
            var members = Members;
            for (int i = 0; i < SaveGame.PartySize; i++)
            {
                var c = members[i];
                if (c != portraitOf[i]) MakePortraitFor(i, c);   // a companion joined or replaced a member
                float x = x0 + i * (slotW + 8);
                Box(new Rect(x - 3, y - 3, slotW + 6, ph + 6 + rowH + 6), i == selected && sheetVisible ? new Color(0.55f, 0.45f, 0.2f, 0.85f) : new Color(0, 0, 0, 0.55f));
                if (c.IsEmpty) { Draw(new Rect(x, y, slotW, rowH), $"{i + 1}  (empty)", Color.gray, small); continue; }
                if (portraits[i] != null) GUI.DrawTexture(new Rect(x, y, pw, ph), portraits[i]);
                GetComponent<PortraitEffects>()?.Draw(new Rect(x, y, pw, ph), i);
                float tx = x + pw + 8, tw = slotW - pw - 8;
                Draw(new Rect(tx, y, tw, label.fontSize + 6), $"{i + 1} {Title(c.Name)}", new Color(1, 0.88f, 0.6f), label);
                Draw(new Rect(tx, y + label.fontSize + 6, tw, small.fontSize + 6), ClassLine(c), new Color(0.85f, 0.85f, 0.8f), small);
                // hit point bar
                float frac = c.MaxHitPoints > 0 ? Mathf.Clamp01((float)c.HitPoints / c.MaxHitPoints) : 0;
                var bar = new Rect(x, y + ph + 6, slotW, rowH);
                Box(bar, new Color(0.2f, 0.05f, 0.05f, 0.9f));
                Box(new Rect(bar.x, bar.y, bar.width * frac, bar.height), Color.Lerp(new Color(0.8f, 0.15f, 0.1f), new Color(0.2f, 0.75f, 0.25f), frac));
                Draw(new Rect(bar.x + 4, bar.y, bar.width, rowH), $"{HpLabel} {c.HitPoints}/{c.MaxHitPoints}", Color.white, small);
            }
            Draw(new Rect(x0, Screen.height - rowH, Screen.width, rowH), "1-4 character   C sheet   P party", Color.gray, small);
        }

        string HpLabel => text?[TextLayout.HitPointsLabel] ?? "H.P.";

        void DrawSheet(Character c)
        {
            float w = Mathf.Min(Screen.width - 20, 680), h = Mathf.Min(Screen.height - 20, 600);
            float x = (Screen.width - w) / 2, y = (Screen.height - h) / 2, lh = label.fontSize + 6, sh = small.fontSize + 5;
            Box(new Rect(x, y, w, h), new Color(0.06f, 0.05f, 0.04f, 0.92f));
            float ph = Mathf.Min(160f, h * 0.36f), pw = ph * 48f / 80f;
            if (portraits[selected] != null) GUI.DrawTexture(new Rect(x + 12, y + 12, pw, ph), portraits[selected]);
            GetComponent<PortraitEffects>()?.Draw(new Rect(x + 12, y + 12, pw, ph), selected);
            float tx = x + 12 + pw + 14, tw = w - (tx - x) - 12, ty = y + 12;
            var gold = new Color(1, 0.88f, 0.6f); var pale = new Color(0.88f, 0.88f, 0.82f);
            void Row(string s, Color col, GUIStyle st, float step) { Draw(new Rect(tx, ty, tw, step), s, col, st); ty += step; }
            Row(Title(c.Name), gold, label, lh);
            Row($"{SexName(c)} {RaceName(c)}, {AlignmentName(c)}", pale, small, sh);
            Row(ClassLine(c), pale, small, sh);
            Row($"{HpLabel} {c.HitPoints}/{c.MaxHitPoints}    THAC0 {c.Thac0}", pale, small, sh);
            Row($"{text?[TextLayout.ArmourClassLabel] ?? "A.C."} {ArmourClass.Compute(c, loader.ItemTypes)}", pale, small, sh);
            string xp = string.Join(" / ", Enumerable.Range(0, Character.Classes).Where(i => c.ClassIds[i] >= 0).Select(i => c.Experience[i].ToString("N0")));
            Row($"{text?[TextLayout.TotalXpLabel] ?? "TOTAL XP"} {xp}", pale, small, sh);
            ty += 6;
            // abilities in two columns of three: STR DEX CON, then INT WIS CHA
            float colA = Mathf.Min(tw / 2, 170);
            for (int i = 0; i < Character.Abilities; i++)
            {
                string cur = AbilityValue(c, i, true), b = AbilityValue(c, i, false);
                Draw(new Rect(tx + (i / 3) * colA, ty + (i % 3) * sh, colA, sh),
                     $"{AbilityLabel(i)}  {cur}" + (cur != b ? $" (base {b})" : ""), pale, small);
            }
            ty += 3 * sh;

            // equipment, then the backpack, below the portrait
            float ey = Mathf.Max(ty, y + 12 + ph) + 10, colW = (w - 36) / 2;
            float lx = x + 12, rx = x + 24 + colW, ly = ey, ry = ey;
            Draw(new Rect(lx, ly, colW, lh), "Equipped", gold, label); ly += lh;
            Draw(new Rect(rx, ry, colW, lh), "Backpack", gold, label); ry += lh;
            for (int s = Character.BackpackSlots; s < Character.ItemSlots; s++)
            {
                string n = ItemName(c.Items[s]);
                Draw(new Rect(lx, ly, colW, sh), $"{Character.SlotNames[s]}: {n ?? "-"}", n != null ? pale : Color.gray, small); ly += sh;
            }
            // backpack: 12 slots, 6 x 2, each icon 16 x 32 pictures; the name of the one under the mouse below
            // then one row of the shared inventory, the same size, and a Put box
            float iw = Mathf.Floor(Mathf.Min((colW - 5 * 4) / 6, (h - (ry - y) - 3 * sh - 16) / 6)), ih = iw * 2;
            string hover = null;
            var ev = Event.current;
            bool click = ev.type == EventType.MouseDown && ev.button == 0;
            var heldColour = new Color(0.75f, 0.6f, 0.2f, 0.95f);
            for (int s = 0; s < Character.BackpackSlots; s++)
            {
                var cell = new Rect(rx + (s % 6) * (iw + 4), ry + (s / 6) * (ih + 4), iw, ih);
                bool isHeld = held != null && !held.Value.IsShared && held.Value.Character == selected && held.Value.Slot == s;
                Box(cell, isHeld ? heldColour : new Color(0.18f, 0.15f, 0.1f, 0.9f));
                bool inside = cell.Contains(ev.mousePosition);
                if (c.Items[s] >= 0)
                {
                    var icon = ItemIcon(c.Items[s]);
                    if (icon != null) GUI.DrawTexture(cell, icon);
                    if (inside) hover = ItemName(c.Items[s]);
                }
                if (click && inside) { ClickBackpack(selected, s); ev.Use(); }
            }
            ry += 2 * (ih + 4);
            if (SheetOnState == null) ry = DrawShared(rx, ry, colW, sh, iw, ih, click, heldColour, gold, pale, ref hover);
            int carried = c.Items.Take(Character.BackpackSlots).Count(i => i >= 0);
            Draw(new Rect(rx, ry, colW + 12, sh), hover ?? moveMessage ?? (carried == 0 ? "(empty)" : "click an item, then an empty slot; 1-4 switch"),
                 hover != null ? pale : moveMessage != null ? gold : Color.gray, small);
            var hint = new GUIStyle(small) { alignment = TextAnchor.UpperRight };
            Draw(new Rect(x, y + 8, w - 12, sh), "1-4 character   V game screen   C close", Color.gray, hint);
        }

        /// <summary>The first entries of the engine's shared inventory and the Put box under the backpack; returns the row below them.</summary>
        float DrawShared(float rx, float ry, float colW, float sh, float iw, float ih, bool click, Color heldColour, Color gold, Color pale, ref string hover)
        {
            var ev = Event.current;
            var shared = loader.Inventory;
            const int fit = 5;
            int count = shared?.Items.Count ?? 0, shown = Mathf.Min(fit, count);
            Draw(new Rect(rx, ry, colW, sh), $"Shared inventory ({count})" + (count > fit ? $", first {fit} shown" : ""), gold, small);
            ry += sh;
            for (int k = 0; k <= fit; k++)
            {
                var cell = new Rect(rx + k * (iw + 4), ry, iw, ih);
                bool inside = cell.Contains(ev.mousePosition);
                if (k == fit)
                {
                    Box(cell, new Color(0.3f, 0.24f, 0.12f, 0.9f));
                    Draw(new Rect(cell.x, cell.y + ih / 2 - sh / 2, iw + 20, sh), "Put", pale, small);
                    if (inside) hover = "put the picked backpack item in the shared inventory";
                    if (click && inside) { ClickShared(-1); ev.Use(); }
                    continue;
                }
                bool isHeld = held != null && held.Value.IsShared && held.Value.Slot == k && !HeldSharedStale;
                Box(cell, isHeld ? heldColour : new Color(0.12f, 0.12f, 0.14f, 0.9f));
                if (k >= shown) continue;
                var icon = ItemIcon(shared.Items[k]);
                if (icon != null) GUI.DrawTexture(cell, icon);
                if (inside) hover = ItemName(shared.Items[k]);
                if (click && inside) { ClickShared(k); ev.Use(); }
            }
            return ry + ih + 4;
        }

        void OnDestroy()
        {
            foreach (var t in portraits) if (t != null && !HdArt.IsOverride(t)) Destroy(t);
            foreach (var t in icons.Values) if (t != null && !HdArt.IsOverride(t)) Destroy(t);
        }
    }
}
