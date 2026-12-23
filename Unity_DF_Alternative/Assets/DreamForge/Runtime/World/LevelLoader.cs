// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DreamForge.Core;
using DreamForge.Simulation;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.Launcher;
using DreamForge.Player;
using UnityEngine;
using UnityEngine.InputSystem;
// DreamForge.Simulation has its own Keyboard and Mouse (the original's input); here they are the Input System's.
using Keyboard = UnityEngine.InputSystem.Keyboard;
using Mouse = UnityEngine.InputSystem.Mouse;
using UnityEngine.Serialization;

namespace DreamForge.World
{
    /// <summary>
    /// On Play, parses one level from the user's LEVELS.DAT, builds its geometry with collision (textured
    /// from RES4 and COLORS, or in debug colours), and spawns a first-person player. In the editor Tab switches to a
    /// top-down view of the whole map. Everything is generated in memory at run time; nothing derived
    /// from game data is saved in the project.
    /// </summary>
    public sealed class LevelLoader : MonoBehaviour
    {
        /// <summary>
        /// COLORS palette for 3D art in M (docs/formats/images.md), and in a game without a palette set per level. A game
        /// whose play screen has one (S) uses the level's set for the 3D view too, as the original's one VGA palette does.
        /// </summary>
        const int Palette3D = 0;

        [Header("Data")]
        [Tooltip("Game key in data-path.txt, one of GameProfile.All. The game chosen in the game list (or with \"-game <key>\" in a player build) replaces it.")]
        [SerializeField] string game = GameProfile.Default.Key;
        [Tooltip("Level number in LEVELS.DAT.")]
        [SerializeField, Min(0), FormerlySerializedAs("level")] int levelNumber = 1;
        [Tooltip("Optional local folder that replaces data-path.txt. Leave empty in anything you commit.")]
        [SerializeField] string localFolderOverride = "";

        [Header("Scale (live: changes rebuild the level; - and = step the texel aspect while walking)")]
        [Tooltip("Height of one row of wall texture (192 texels), in metres.")]
        [SerializeField, Min(0.25f)] float rowHeight = 3f;
        [Tooltip("Width / height of one wall texel. The cell (128 wall texels across) follows from it and the row " +
                 "height. 5/3: a 2:1 texel shown on a 320x200 4:3 screen; makes level 1's dartboard round.")]
        [SerializeField, Range(0.5f, 3f)] float texelAspect = DefaultTexelAspect;
        [Tooltip("Off: the cell size follows from row height and texel aspect. On: set it by hand.")]
        [SerializeField] bool manualCellSize;
        [Tooltip("Cell width in metres. Derived (and shown here) unless Manual Cell Size is on.")]
        [SerializeField, Min(0.25f)] float cellSize = 2f;

        /// <summary>
        /// INFERRED from data, confirmed by eye against the game in DOSBox (level 1's dartboard): a wall texel is
        /// shown 5/3 as wide as it is tall. The dartboard disc is 33 x 53 texels (round at 1.606); a texel twice
        /// as wide as tall in 320x200 pixels, on a 4:3 screen (pixel aspect 0.833), is 2 x 0.833 = 5/3.
        /// </summary>
        public const float DefaultTexelAspect = 5f / 3f;
        const float TexelAspectStep = 0.02f;

        /// <summary>Width / height of a wall texel now in use.</summary>
        public float TexelAspect => builtRow > 0 ? builtCell / WallFaceTexels / (builtRow / WallTexels) : texelAspect;

        /// <summary>Wall texels across one cell: the game's textures across a face (M, P two halves, S one) x 64.</summary>
        int WallFaceTexels => Profile.Textures.TexturesAcrossFace * WallTexture.WallWidth;

        void DeriveCellSize()
        {
            if (!manualCellSize) cellSize = rowHeight / WallTexels * texelAspect * WallFaceTexels;
        }

        void OnValidate() => DeriveCellSize();

        /// <summary>Sets the texel aspect (and so the cell size) at run time; the level rebuilds on the next frame.</summary>
        public void SetTexelAspect(float k)
        {
            texelAspect = Mathf.Clamp(k, 0.5f, 3f);
            manualCellSize = false;
            DeriveCellSize();
        }

        [Header("HD textures")]
        [Tooltip("Use upscaled wall, floor and ceiling textures from the HD folder's RES4 subfolder when present " +
                 "(docs/hd-textures.md). Takes effect when Play starts.")]
        [SerializeField] bool hdOverrides = true;

        [Tooltip("Also use HD files for the game's fonts (RES0 0-10). Off by default: fonts are small pixel art that " +
                 "upscalers make worse, so text is drawn from the original glyphs.")]
        [SerializeField] bool hdFonts = false;

        string hdFolder;
        HdArt hdArt;

        /// <summary>The HD folder (data-path.txt "game.hd", or the game folder + "_hd"), or null.</summary>
        public string HdFolder => hdFolder ?? DataPaths.HdFolder(game, localFolderOverride);

        /// <summary>HD overrides of the 2D art (RES0, RES1, RES2, ...): screens, portraits, icons, cursors.</summary>
        public HdArt HdArt
        {
            get
            {
                if (hdArt == null) hdArt = new HdArt(hdOverrides ? HdFolder : null) { OverrideFonts = hdFonts };
                return hdArt;
            }
        }

        /// <summary>
        /// Writes EVERY picture of RES0, RES1, RES2, RES7 and RES8 (the 2D art; RES3 and RES4 have their own
        /// export) as PNGs with transparency to "HD folder\originals\&lt;RES&gt;\", named like the override files,
        /// with a manifest per RES saying what each is. Fonts are exported but flagged. Returns a summary.
        /// </summary>
        [ContextMenu("Export ALL remaining art for HD (RES0, RES1, RES2, RES7, RES8)")]
        public string ExportAllUiArt() => HdArtExport.Run(this);
        /// <summary>RES4 entries drawn from HD override files so far this session.</summary>
        public IReadOnlyCollection<int> HdOverridden => textureCache != null ? (IReadOnlyCollection<int>)textureCache.Overridden : Array.Empty<int>();

        /// <summary>
        /// Writes the ORIGINAL RES4 textures the current level uses as PNGs to "HD folder\originals\RES4\&lt;entry&gt;.png",
        /// with a list (level NN textures.txt) saying where each is used. For upscaling: put the results in
        /// "HD folder\RES4\". The folder is outside the repository: never commit it. Returns the list's path.
        /// </summary>
        [ContextMenu("Export this level's textures for HD")]
        public string ExportLevelTextures()
        {
            if (hdFolder == null || parsedLevel == null || levelTextures == null || textureCache == null) { Debug.LogWarning("[HD] nothing to export"); return null; }
            var uses = new SortedDictionary<int, SortedSet<string>>();
            CollectTextureUses(uses, "");
            return WriteOriginals(textureCache, "RES4", uses, $"level {currentLevel:00} textures.txt", $"Level {currentLevel}: RES4 entries it uses", 6);
        }

        /// <summary>RES3 entries drawn from HD override files so far this session.</summary>
        public IReadOnlyCollection<int> HdSpritesOverridden => spriteCache != null ? (IReadOnlyCollection<int>)spriteCache.Overridden : Array.Empty<int>();

        /// <summary>
        /// Writes the ORIGINAL RES3 sprite pictures the current level draws (items, objects, NPCs; every view of
        /// a multi-view sprite) as PNGs with transparency to "HD folder\originals\RES3\&lt;entry&gt;.png", with a list
        /// (level NN sprites.txt) saying which thing and view each is. Upscaled files go in "HD folder\RES3\".
        /// Returns the list's path. With the simulation the figures and missiles, in M the objects and items too, are not listed: their cards
        /// (FigureCards) show whatever picture the game gives at the moment.
        /// </summary>
        [ContextMenu("Export this level's sprites for HD")]
        public string ExportLevelSprites()
        {
            if (hdFolder == null || spriteCache == null || spritesParent == null) { Debug.LogWarning("[HD] no sprites to export"); return null; }
            var uses = new SortedDictionary<int, SortedSet<string>>();
            CollectSpriteUses(uses, "");
            return WriteOriginals(spriteCache, "RES3", uses, $"level {currentLevel:00} sprites.txt", $"Level {currentLevel}: RES3 sprite entries it draws", 4);
        }

        /// <summary>
        /// Loads every level in turn and writes the ORIGINAL of every RES4 texture (walls, tiles, overlays) and RES3
        /// sprite picture (every drawn view of every item, object and NPC) any level uses, once each, to
        /// "HD folder\originals\RES4" and "...\RES3", with a manifest of where each is used (all textures.txt,
        /// all sprites.txt). Level state is reset and level 1 is loaded afterwards. Returns a summary.
        /// </summary>
        [ContextMenu("Export ALL HD originals (every level)")]
        public string ExportAllHdOriginals()
        {
            if (hdFolder == null || levelsFile == null || textureCache == null) { Debug.LogWarning("[HD] nothing to export"); return null; }
            // A game on the simulation shows the simulation's level: its doors and sprites are not the exported level's.
            if (Simulated) { Debug.LogWarning("[HD] the export of every level runs only for games on the old walker"); return null; }
            var tex = new SortedDictionary<int, SortedSet<string>>();
            var spr = new SortedDictionary<int, SortedSet<string>>();
            var placeholder = levelsFile.Placeholders();
            int levels = 0;
            ForgetVisitedLevels();
            for (int i = 0; i < levelsFile.Count; i++)
            {
                if (placeholder[i]) continue;
                if (!LoadLevel(i, null, 0f) || currentLevel != i) { Debug.LogWarning($"[HD] level {i} did not load; skipped"); continue; }
                levels++;
                CollectTextureUses(tex, $"L{i}: ");
                if (spriteCache != null && spritesParent != null) CollectSpriteUses(spr, $"L{i}: ");
            }
            ForgetVisitedLevels();
            LoadLevel(1, null, 0f);
            WriteOriginals(textureCache, "RES4", tex, "all textures.txt", $"All {levels} levels: RES4 entries used", 4);
            if (spriteCache != null) WriteOriginals(spriteCache, "RES3", spr, "all sprites.txt", $"All {levels} levels: RES3 sprite entries drawn", 3);
            string summary = $"{levels} levels: {tex.Keys.Count(k => k >= 0)} RES4 textures, {spr.Count} RES3 sprite pictures -> {System.IO.Path.Combine(hdFolder, "originals")}";
            Debug.Log($"[HD] {summary}");
            return summary;
        }

        static void AddUse(SortedDictionary<int, SortedSet<string>> uses, int entry, string what)
        {
            if (entry < 0) return;
            if (!uses.TryGetValue(entry, out var set)) uses[entry] = set = new SortedSet<string>();
            set.Add(what);
        }

        /// <summary>
        /// The RES4 entries the current level draws: wall faces facing open cells, floor, ceiling, overlays, whatever else
        /// the built meshes draw (door frames, leaves) and S's tiles of the picture behind the view.
        /// </summary>
        void CollectTextureUses(SortedDictionary<int, SortedSet<string>> uses, string prefix)
        {
            var listed = new HashSet<int>();   // this level's entries (the export of every level fills one list)
            void Use(int entry, string what)
            {
                if (entry >= 0) listed.Add(entry);
                AddUse(uses, entry, what);
            }
            var lv = parsedLevel; int rows = LevelTextures.Rows(lv.Header);
            int[] dx = { 0, 1, 0, -1 }, dy = { 1, 0, -1, 0 };
            for (int y = 0; y < lv.Height; y++)
            for (int x = 0; x < lv.Width; x++)
            {
                var cell = lv.At(x, y);
                if (cell.IsOpen) continue;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + dx[k], ny = y + dy[k];
                    if (nx < 0 || ny < 0 || nx >= lv.Width || ny >= lv.Height || !lv.At(nx, ny).IsOpen) continue;
                    int face = LevelTextures.FaceTowards(dx[k], dy[k]);
                    int across = levelTextures.TexturesAcrossFace;
                    for (int row = 0; row < rows; row++)
                    for (int half = 0; half < across; half++)
                    {
                        var r = levelTextures.Resolve(cell.WallType, face, row, half);
                        if (r.Kind == FaceTextureKind.Missing || r.Kind == FaceTextureKind.Nothing) continue;
                        string where = (rows > 1 ? (row == 0 ? " upper row" : " lower row") : "") +
                                       (across > 1 ? (half == 0 ? " left half" : " right half") : "");
                        Use(r.Entry, $"{prefix}wall type {cell.WallType} face {face}{where} (texture {r.Number}{(r.Kind == FaceTextureKind.Shape ? ", masked" : "")})");
                    }
                    if (cell.UpperBand && levelTextures.BandTexels > 0)
                    {
                        var band = levelTextures.ResolveBand(cell.WallType, face);
                        if (band.Kind == FaceTextureKind.Wall || band.Kind == FaceTextureKind.Shape)
                            Use(band.Entry, $"{prefix}wall type {cell.WallType} face {face} upper band (texture {band.Number})");
                    }
                }
            }
            var h = lv.Header;
            if (!levelTextures.PlainFloorAndCeiling)   // S: plain colours, no tiles
            {
                Use(levelTextures.TileEntry(h.FloorTile), $"{prefix}floor (tile {h.FloorTile})");
                if (h.CeilingTile >= 0) Use(levelTextures.TileEntry(h.CeilingTile), $"{prefix}ceiling (tile {h.CeilingTile})");
            }
            if (overlays != null)
                foreach (var o in overlays) Use(o.Entry, $"{prefix}overlay: {(o.DoorFrame ? "beside a door" : $"kind {o.Record.Kind}")} on wall ({o.Wall.x}, {o.Wall.y}) face {o.Face}");
            // What else the built geometry draws (S's door frames with their own wall type and offset, the leaves' sides):
            // the keys of this cache's materials on the meshes.
            if (root != null && textureCache != null)
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (textureCache.KeyOf(m, out int key) && key >= 0 && !listed.Contains(key))
                            Use(key, $"{prefix}built geometry: {r.gameObject.name}");
            // S: the floor and ceiling tiles of the picture behind the view (BackdropTiles)
            if (levelTextures.PlainFloorAndCeiling && backdropOn)
            {
                if (backdropFloor != null) Use(backdropTextureBase + h.FloorTexture, $"{prefix}floor in the picture behind the view (texture {h.FloorTexture})");
                if (backdropCeiling != null) Use(backdropTextureBase + h.CeilingTexture, $"{prefix}ceiling in the picture behind the view (texture {h.CeilingTexture})");
            }
        }

        /// <summary>The RES3 entries the current level's sprites draw (every view of multi-view sprites).</summary>
        void CollectSpriteUses(SortedDictionary<int, SortedSet<string>> uses, string prefix)
        {
            void Use(Material m, string what)
            {
                var t = m != null ? m.mainTexture : null;
                var match = t != null ? System.Text.RegularExpressions.Regex.Match(t.name, @"entry (\d+)") : null;
                if (match != null && match.Success) AddUse(uses, int.Parse(match.Groups[1].Value), prefix + what);
            }
            foreach (Transform t in spritesParent.transform)
            {
                string thing = System.Text.RegularExpressions.Regex.Replace(t.name, @" carrying .*$", "");
                var views = t.GetComponent<SpriteViews>();
                if (views != null)
                    for (int v = 0; v < views.Views.Count; v++) Use(views.Views[v], $"{thing}, view {v} of {views.Views.Count}");
                else Use(t.GetComponent<Renderer>()?.sharedMaterial, thing);
            }
        }

        /// <summary>Writes each entry's original PNG (alpha kept) and a list; returns the list's path.</summary>
        string WriteOriginals(LevelTextureCache cache, string sub, SortedDictionary<int, SortedSet<string>> uses, string listName, string title, int perLine)
        {
            string outDir = System.IO.Path.Combine(hdFolder, "originals", sub);
            System.IO.Directory.CreateDirectory(outDir);
            var sb = new StringBuilder();
            sb.AppendLine($"# {title}. Original PNGs (transparency kept) are in this folder;");
            sb.AppendLine($"# upscaled files go in {System.IO.Path.Combine(hdFolder, sub)} with the same name. Never commit any of it.");
            int written = 0;
            foreach (var kv in uses)
            {
                if (kv.Key == LevelTextures.Placeholder) continue;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(outDir, kv.Key + ".png"), cache.OriginalPng(kv.Key));
                written++;
                var size = cache.Size(kv.Key);
                var levels = kv.Value.Where(u => u.StartsWith("L") && u.Contains(": ")).Select(u => int.Parse(u.Substring(1, u.IndexOf(':') - 1))).Distinct().OrderBy(x => x).ToList();
                string where = levels.Count > 0 ? $"levels {string.Join(",", levels)}; " : "";
                sb.AppendLine($"{kv.Key}.png ({size.x}x{size.y}{(cache.IsMasked(kv.Key) ? ", with transparency" : "")}): {where}" +
                              $"{string.Join("; ", kv.Value.Take(perLine))}{(kv.Value.Count > perLine ? $" (+{kv.Value.Count - perLine} more)" : "")}");
            }
            string list = System.IO.Path.Combine(outDir, listName);
            System.IO.File.WriteAllText(list, sb.ToString());
            Debug.Log($"[HD] wrote {written} original {sub} pictures to {outDir}");
            return list;
        }

        [Header("Look (live)")]
        [Tooltip("Real wall, floor and ceiling textures; off = the debug colours by wall type.")]
        [SerializeField] bool textured = true;
        [Tooltip("Base material; its shader must be DreamForge/LevelUnlit (texture x vertex colour).")]
        [SerializeField] Material material;
        Material ownMaterial;   // made in Awake when the inspector sets none: destroyed with the loader (DontSave)
        [SerializeField] bool tintVanishingWalls = true;

        [Header("Camera (live)")]
        [Tooltip("Eye height as a fraction of one row, for a game whose profile has no view from SINTAB (M). " +
                 "NOT FROM DATA: observed 0.6. S takes 5/8 from the original's view code.")]
        [SerializeField, Range(0.1f, 0.9f)] float eyeHeight = DefaultEyeHeight;
        [Tooltip("Vertical field of view in degrees, used only when Original Projection is off. NOT FROM DATA.")]
        [SerializeField, Range(30f, 100f)] float verticalFov = 60f;
        [Tooltip("On: the original's projection over the 3D view whatever its shape on screen: from SINTAB where the " +
                 "profile says so (S), else View Angle across and down (M, OBSERVED). Off: an ordinary camera with Vertical Fov, " +
                 "and floor and ceiling as flat 3D faces instead of the picture behind the view.")]
        [SerializeField] bool originalProjection = true;
        [Tooltip("View angle across and down the 3D view, in degrees (Original Projection), for a game whose profile has " +
                 "no view from SINTAB (M). OBSERVED: about 82. S takes its angles from SINTAB.")]
        [SerializeField, Range(40f, 120f)] float viewAngle = ObservedViewAngle;
        [Tooltip("Where the eye sits in a game with a view from SINTAB (S). Original: behind the party, as in the " +
                 "original. In Party: on the party's position (modern; near things look larger).")]
        [SerializeField] EyePlacement eyePlacement = EyePlacement.Original;

        /// <summary>
        /// OBSERVED in the original (DOSBox screenshot of the quick-start view compared with ours at the same spot,
        /// in the same pixel layout): at equal width its view is about 0.66 as tall as an ordinary 60-degree camera's
        /// (walls 85 vs 128 pixels), and the painting is 1.11 times as wide. Both fit one angle of about 82 degrees
        /// across and down the 256 x 256 viewport, which the 4:3 display then stretches 5/3 wide. Sprites need no
        /// change of their own.
        /// </summary>
        public const float ObservedViewAngle = 82f;

        /// <summary>Applies the projection to the player's camera (each frame: other code may reset it).</summary>
        void ApplyProjection()
        {
            var cam = player?.Eye;
            if (cam == null) return;
            if (!originalProjection) { cam.ResetProjectionMatrix(); cam.fieldOfView = verticalFov; ShiftPicture(cam); return; }
            var view = OriginalView;
            if (view.HasValue)
            {
                // Perspective sets m11 = cot(fov / 2) and m00 = m11 / aspect: the two focal lengths of the original.
                float fy = (float)view.Value.FocalY, fx = (float)view.Value.FocalX;
                cam.projectionMatrix = Matrix4x4.Perspective(2f * Mathf.Atan(1f / fy) * Mathf.Rad2Deg, fy / fx, cam.nearClipPlane, cam.farClipPlane);
                ShiftPicture(cam);
                return;
            }
            cam.projectionMatrix = Matrix4x4.Perspective(viewAngle, 1f, cam.nearClipPlane, cam.farClipPlane);
            ShiftPicture(cam);
        }

        /// <summary>
        /// Mouse look's tilt (FirstPersonController.Pitch) as a shift of the picture: the camera stays level, and the
        /// whole picture moves by ViewShift.Rows rows of the 256-row window (m12 smaller: the picture moves up, the view
        /// looks down). The floor and ceiling picture behind the view (ViewBackdropView) hangs on the eye and goes through
        /// the same matrix, so it moves with the walls; the rows the original never draws, which the shift brings into
        /// the view at the bottom or the top, it draws beyond the window (ViewBackdrop.DrawBeyond, from UpdateBackdrop).
        /// </summary>
        void ShiftPicture(Camera cam)
        {
            int slide = host?.State?.ViewSlide ?? 0;       // the ground shakes: the picture some columns to the right
            if (player.Pitch == 0 && slide == 0) return;
            var m = cam.projectionMatrix;
            m.m12 -= (float)ViewShift.MatrixOffset(ViewShift.Rows(player.Pitch, m.m11));
            m.m02 -= (float)ViewShift.MatrixOffset(slide);
            cam.projectionMatrix = m;
        }

        /// <summary>
        /// The game's own projection from SINTAB for the world's present cell and row size, or null: the profile has no
        /// view from SINTAB (M), or the file couldn't be read; then View Angle and Eye Height hold.
        /// </summary>
        public ViewProjection? OriginalView =>
            viewTables != null ? ViewProjection.FromTables(viewTables, cellSize, rowHeight, eyePlacement) : (ViewProjection?)null;

        /// <summary>Where the eye camera sits relative to the party's feet: up by the eye height, back by the eye distance.</summary>
        Vector3 EyeLocalPosition()
        {
            var view = OriginalView;
            if (!view.HasValue) return new Vector3(0, rowHeight * eyeHeight, 0);
            return new Vector3(0, rowHeight * (float)view.Value.EyeHeight, -cellSize * (float)view.Value.EyeBehind);
        }

        public const float DefaultEyeHeight = 0.6f;   // OBSERVED: the painting in the quick-start view lines up at 0.6 (with the original projection)

        [Header("Player")]
        [Tooltip("When the party's save loads, start in its level, position and facing instead of Level Number.")]
        [SerializeField] bool startAtSavedPosition = true;
        [Tooltip("Objects and NPCs stop the player (checked in the game: the bar, tables and chairs block).")]
        [SerializeField] bool spritesBlock = true;
        [Tooltip("Cell to start in; (-1, -1) = the open cell nearest the middle with the most open neighbours.")]
        [SerializeField] Vector2Int spawnCell = new Vector2Int(-1, -1);
        [Tooltip("The game's facing for a start in that cell on the simulation, in degrees (0 to 359; -facing on the command line).")]
        [SerializeField, Range(0, 359)] int spawnFacing;

        // Parsed at run time from the user's game data; never serialized.
        [NonSerialized] LevelsFile levelsFile;
        [NonSerialized] ResFile res4;
        [NonSerialized] Palette palette;
        [NonSerialized] ColorsFile colors;
        /// <summary>The COLORS palette the textures are converted with now (<see cref="UsePaletteSet"/>).</summary>
        int paletteSet = Palette3D;
        /// <summary>The option "Palette Intensity" the textures are converted with now (<see cref="UsePaletteIntensity"/>).</summary>
        int paletteIntensity;
        [NonSerialized] GameInit init;
        [NonSerialized] ViewTables viewTables;
        [NonSerialized] int backdropTextureBase = int.MinValue;
        ViewBackdropView backdrop;
        /// <summary>The level built has its floor and ceiling in the picture behind the view (S with SINTAB, textured).</summary>
        bool backdropOn;
        IndexedImage backdropFloor, backdropCeiling;
        bool backdropChanged;
        /// <summary>The scene frame's hour the picture's sky objects were read at.</summary>
        int backdropHour = -1;
        [NonSerialized] ResFile res8;
        WallShadeView wallShade;
        readonly Dictionary<int, Picture> skyPictures = new Dictionary<int, Picture>();
        [NonSerialized] ResFile res3;
        [NonSerialized] ItemTypes itemTypes;
        [NonSerialized] NpcTypes npcTypes;
        [NonSerialized] LevelTextureCache spriteCache;
        readonly Inventory inventory = new Inventory();

        /// <summary>
        /// INFERRED from data, not in docs: item and object shapes stand on row 127 of the 192-row shape space
        /// (the lowest drawn row of 203 of 248 item shapes in M; NPC shapes stand on row 191).
        /// </summary>
        const int ItemFloorRow = 127;
        /// <summary>NOT FROM DATA: how far in front of the player (in cells) E reaches for an item.</summary>
        const float ItemReach = 1.0f;
        [NonSerialized] Level parsedLevel;
        [NonSerialized] LevelTextures levelTextures;
        [NonSerialized] LevelTextureCache textureCache;

        LevelMeshes meshes;
        HashSet<Vector2Int> doorCells = new HashSet<Vector2Int>();
        readonly List<Mesh> doorMeshes = new List<Mesh>();
        LevelPlay play;
        int currentLevel = -1;
        Vector2Int playerCell;
        ExitTarget? pendingExit;
        List<WallOverlay> overlays = new List<WallOverlay>();
        readonly List<string> overlaysSkipped = new List<string>();
        Mesh overlayMesh;
        OnScreenLog screenLog;
        GameObject root;
        FirstPersonController player;
        Camera topDown;
        float builtCell, builtRow;
        bool builtTint, builtTextured, builtProjection;

        /// <summary>For diagnostics (FacePixelCheck): the level and how it was built.</summary>
        public Level ParsedLevel => parsedLevel;
        public LevelTextures Textures => levelTextures;
        public LevelTextureCache TextureCache => textureCache;
        public LevelMeshes Meshes => meshes;
        /// <summary>Wall overlays (switch and lock pictures) drawn in the current level.</summary>
        public IReadOnlyList<WallOverlay> Overlays => overlays;
        public float CellSize => builtCell;
        public float RowHeight => builtRow;
        public bool IsTextured => builtTextured && levelTextures != null;
        /// <summary>Doors, triggers and exits of the current level.</summary>
        public LevelPlay Play => play;

        /// <summary>The host of a game whose world runs on the simulation (GameProfile.World, all three); null for the old walker, which no game uses any more.</summary>
        public SimulationHost Host => host;
        SimulationHost host;
        /// <summary>The world runs on the simulation: the level, the party and what lies about come from its state.</summary>
        bool Simulated => host != null && host.State != null;
        // With the simulation: the fixtures and floor items of the state's level, as sprites (FillFromState); the
        // figures and missiles are cards that follow the state (FigureCards), so no NPC is built as a sprite.
        readonly FigureCards figures = new FigureCards();
        readonly List<WorldItem> simItems = new List<WorldItem>();
        readonly List<WorldObject> simObjects = new List<WorldObject>();
        IReadOnlyList<WorldItem> Items => Simulated ? simItems : play.Items;
        IReadOnlyList<WorldObject> Objects => Simulated ? simObjects : play.Objects;
        IReadOnlyList<WorldNpc> Npcs => Simulated ? Array.Empty<WorldNpc>() : play.Npcs;
        public FirstPersonController Player => player;
        /// <summary>The level now loaded (exits change it; the serialized start level stays as it is).</summary>
        public int CurrentLevel => currentLevel;
        /// <summary>The COLORS palette of the play screen on the level shown: its layout's table, or the level's own as the simulation has it (M).</summary>
        public int PaletteSet => Simulated && Profile.Screen?.PaletteSetByLevel == null ? paletteSet : PlayScreen.PaletteSet(Profile.Screen, currentLevel);
        /// <summary>The set the play screen's pictures come from on the level shown: M's own per level, else the palette set.</summary>
        public int PictureSet => Simulated && host.State.PictureSetByLevel.Length > 0 ? host.State.PictureSet : PaletteSet;
        /// <summary>Items carried, kept across levels, on the old walker; null while the game runs on the simulation (its items are the members' own).</summary>
        public Inventory Inventory => Simulated ? null : inventory;
        public ItemTypes ItemTypes => itemTypes;
        /// <summary>Game key in data-path.txt (GameProfile.Key).</summary>
        public string Game => game;
        /// <summary>What the loaded game sets: level sizes, texture layout (DreamForge.Games).</summary>
        public GameProfile Profile => GameProfile.ForKey(game);
        WorldNumbers Numbers => Profile.World?.Numbers ?? DefaultNumbers;
        static readonly WorldNumbers DefaultNumbers = new WorldNumbers();
        int WallTexels => Profile.Textures.WallHeight;
        /// <summary>The inspector's local data folder, or empty for data-path.txt.</summary>
        public string DataFolderOverride => localFolderOverride;
        public Vector2Int PlayerCell => playerCell;

        // Everything is set up in Awake, before the first frame is rendered, so the scene (which holds no
        // camera of its own) has the player's camera from frame one on an ordinary Play.
        void Awake()
        {
            try { StartGame(); }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                Fail($"{ex.GetType().Name}: {ex.Message}");
            }
        }

        void StartGame()
        {
            if (GameStart.Key != null) game = GameStart.Key;   // chosen in the game list or with -game
            try
            {
                string path = DataPaths.Resolve(game, "LEVELS.DAT", localFolderOverride, out string error);
                if (path == null) { Fail(error); return; }
                levelsFile = LevelsFile.Open(path);
            }
            catch (Exception ex)
            {
                Fail($"Failed to open LEVELS.DAT: {ex.GetType().Name}: {ex.Message}");
                return;
            }

            if (material == null)
            {
                var shader = Shader.Find("DreamForge/LevelUnlit");
                if (shader == null) { Fail("No material set and shader DreamForge/LevelUnlit not found."); return; }
                material = new Material(shader) { hideFlags = HideFlags.DontSave };
                ownMaterial = material;
            }

            screenLog = GetComponent<OnScreenLog>();
            if (screenLog == null) screenLog = gameObject.AddComponent<OnScreenLog>();
            DeriveCellSize();
            if (GetComponent<InventoryPanel>() == null) gameObject.AddComponent<InventoryPanel>();
            if (GetComponent<PartyPanel>() == null) gameObject.AddComponent<PartyPanel>();
            if (GetComponent<GameFrame>() == null) gameObject.AddComponent<GameFrame>();
            if (GetComponent<PortraitEffects>() == null) gameObject.AddComponent<PortraitEffects>();
            if (GetComponent<MouseControls>() == null) gameObject.AddComponent<MouseControls>();
            LoadTextures();
            var party = GetComponent<PartyPanel>();
            var save = party.Load() ? party.Save : null;
            if (Profile.World != null)
            {
                host = GetComponent<SimulationHost>() ?? gameObject.AddComponent<SimulationHost>();
                host.SoundOutput = DreamForge.Audio.SoundOutput.Attach(gameObject, game, localFolderOverride);   // the sound commands to Unity's audio (-mute: logged only)
                bool atSave = startAtSavedPosition && save != null;
                if (GameProfile.StartFromArguments(Environment.GetCommandLineArgs(), out int startLevel, out int startX, out int startY, out string startError))
                {
                    levelNumber = startLevel;                       // -level and -cell: the developer's start, in a player build too
                    spawnCell = new Vector2Int(startX, startY);
                    var args = Environment.GetCommandLineArgs();
                    if (GameProfile.FacingFromArguments(args, out int startFacing, out string facingError)) spawnFacing = startFacing;
                    else if (facingError != null) Debug.LogWarning($"[SIM] {facingError}; facing {spawnFacing}");
                    atSave = false;
                    Debug.Log($"[SIM] start given on the command line: level {startLevel}, cell ({startX}, {startY}), facing {spawnFacing}");
                }
                else if (startError != null) Debug.LogWarning($"[SIM] {startError}; starting as the scene says");
                // -rest-step, -rest-learned, -spell-fx, -spell-busy: the paces set in the game's own spell tables, which every
                // start of this program takes, the load from the menu included; the command line stays the same, so a start
                // after a defeat sets the same values again
                var paces = GameProfile.SpellPaceFromArguments(Environment.GetCommandLineArgs(), Profile.World.Spells, out var paceErrors);
                foreach (string pace in paces) Debug.Log($"[SIM] pace given on the command line: {pace}");
                foreach (string paceError in paceErrors) Debug.LogWarning($"[SIM] {paceError}");
                // ==== Stage "title, menus and character creation", area 4: the cards' pace (begin) ====
                // -card-pace: the stand of each picture of the creation's card animations, set in the game's own creation
                // screens as the spell paces are
                var cardPace = GameProfile.CreationPaceFromArguments(Environment.GetCommandLineArgs(), Profile.World.Creation, out var cardPaceErrors);
                foreach (string pace in cardPace) Debug.Log($"[SIM] pace given on the command line: {pace}");
                foreach (string paceError in cardPaceErrors) Debug.LogWarning($"[SIM] {paceError}");
                // ==== Stage "title, menus and character creation", area 4: the cards' pace (end) ====
                // ==== Stage "sound", area "music in the simulation": the fades' time (begin) ====
                // -music-fade: the time of every music fade and of the waits for them, set in the game's world rules
                var musicFade = GameProfile.MusicFadeFromArguments(Environment.GetCommandLineArgs(), Profile.World, out var musicFadeErrors);
                foreach (string fade in musicFade) Debug.Log($"[SIM] given on the command line: {fade}");
                foreach (string fadeError in musicFadeErrors) Debug.LogWarning($"[SIM] {fadeError}");
                // ==== Stage "sound", area "music in the simulation": the fades' time (end) ====
                // -film: films by number, or the credits, instead of the intro
                var films = GameProfile.FilmsFromArguments(Environment.GetCommandLineArgs(), Profile.World, out string filmError);
                if (films != null) Debug.Log($"[SIM] given on the command line: {GameProfile.FilmOption} {string.Join(",", films)} instead of the intro ({ProgramConfig.Credits}: the credits)");
                if (filmError != null) Debug.LogWarning($"[SIM] {filmError}");
                SimulationHost.ShowFilms(films);
                save ??= StartSave(party);
                if (save == null) { Fail("No save to take the party from: the game folder needs a SAVEnn folder with a SAVE.DAT."); return; }
                // ==== Stage "title, menus and character creation", area 1: the title (begin) ====
                // The game's title, with its quick start save for a new game, unless the start is a developer's: a level and
                // cell given (-level, -cell, or this component's start without the save) or a save chosen in the editor
                bool title = atSave && !party.SaveChosen && Profile.World.Main != null;
                if (title && Profile.World.Title != null)
                {
                    // a new game's save: the game copy's own, else its quick start's folder by name (TitleScreen.FindStartSave);
                    // a folder that can't be searched or a save that can't be read leaves the first save folder's
                    var titleLayout = Profile.World.Title;
                    string start = null;
                    try
                    {
                        start = TitleScreen.FindStartSave(game, localFolderOverride, titleLayout);
                        if (start == null) Debug.LogWarning($"[SIM] the game copy has no start save ({titleLayout.StartSaveFile} of its own or in {titleLayout.StartSaveFolder}); a new game takes the first save folder's");
                        else save = SaveGame.Open(start, Profile.Saves);
                    }
                    catch (Exception ex) { Debug.LogWarning($"[SIM] the start save is not readable ({ex.GetType().Name}); a new game takes the first save folder's"); }
                }
                // ==== Stage "title, menus and character creation", area 1: the title (end) ====
                if (!StartSimulation(save, atSave, title)) Fail(host.StartProblem ?? $"Level {levelNumber} can't be read.");
                return;
            }
            if (startAtSavedPosition && save != null && LoadLevelAt(save.Level, new Vector2((float)save.X, (float)save.Y), SaveAngleToYaw(save.Angle)))
                Debug.Log($"[WALK] started where the save is: level {save.Level} at ({save.X:0.###}, {save.Y:0.###}), angle {save.Angle}");
            else
                LoadLevel(levelNumber, spawnCell.x >= 0 ? spawnCell : (Vector2Int?)null, 0f);
        }

        /// <summary>
        /// Starts a game whose world runs on the simulation anew: from <paramref name="save"/> when
        /// <paramref name="atSave"/>, else the developer's start in <see cref="levelNumber"/> at <see cref="spawnCell"/>
        /// (or the level's start cell) with the save's party; with <paramref name="title"/> the game's title first, a new
        /// game taking <paramref name="save"/>. The host then shows the state's level. False when the game's files can't
        /// be read.
        /// </summary>
        public bool StartSimulation(SaveGame save, bool atSave, bool title = false) => StartSimulation(save, atSave, title, false);

        /// <summary>Starts the game anew from its quick save, without the title; false when it does not load.</summary>
        public bool StartFromQuickSave() => StartSimulation(null, true, false, true);

        bool StartSimulation(SaveGame save, bool atSave, bool title, bool quickSave)
        {
            int level = -1;
            var cell = Vector2Int.zero;
            if (!quickSave && (!atSave || save == null))
            {
                level = levelNumber;
                try
                {
                    var lv = levelsFile.ReadLevel(level, Profile.Levels);
                    cell = spawnCell.x >= 0 ? spawnCell : PickSpawn(lv);
                    bool inMap = cell.x >= 0 && cell.y >= 0 && cell.x < lv.Width && cell.y < lv.Height;
                    if (!inMap || !lv.At(cell.x, cell.y).IsOpen) cell = NearestOpen(lv, cell);
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[SIM] level {level} not readable: {ex.GetType().Name}: {ex.Message}");
                    return false;
                }
            }
            byte[] Read(string name)
            {
                string path = FilmFiles.Resolve(game, name, localFolderOverride, out string error);     // a film's name may have a folder before it
                if (path == null) throw new System.IO.FileNotFoundException(error);
                return System.IO.File.ReadAllBytes(path);
            }
            var shownBefore = shownLevelState;
            shownLevelState = null;
            visitedStates.Clear();
            // ==== Stage "title, menus and character creation", area 1: the title (begin) ====
            // The title has no level yet: the player (the camera and the pointer's way to the game) comes before it, standing
            // still until the first level is shown
            if (title && player == null)
            {
                CreatePlayer(Vector2Int.zero, 0f);
                player.Driven = true;
            }
            // ==== Stage "title, menus and character creation", area 1: the title (end) ====
            if (host.Begin(Profile, levelsFile, Read, save, level, cell, spawnFacing, title, Saves(), quickSave)) return true;
            shownLevelState = shownBefore;      // the running game goes on
            return false;
        }

        /// <summary>
        /// The game's slots: written in the player's folder (UnityDataPaths.SavesFolder), read from the game's folder (the
        /// one with the game's own SAVEnn: the one with INIT, or Stone Prophet's installed folder beside its disc) where the player's lacks a slot, so the start save shows in slot 1
        /// until the player saves there.
        /// </summary>
        ISaveStore Saves() => SavesOf(game, localFolderOverride);

        /// <summary>The slots of game <paramref name="game"/> as its own load screen shows them.</summary>
        internal static ISaveStore SavesOf(string game, string localFolderOverride)
        {
            string init = DataPaths.Resolve(game, "INIT", localFolderOverride, out _);
            string gameFolder = init != null ? System.IO.Path.GetDirectoryName(init) : null;
            var own = init != null ? DataPaths.SaveFiles(init, DataPaths.Folders(game, localFolderOverride)) : null;
            if (own != null && own.Count > 0) gameFolder = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(own[0]));
            try { return new FolderSaveStore(DreamForge.Data.UnityDataPaths.SavesFolder(game), gameFolder); }
            catch (Exception ex)                        // a saves folder inside the game's folder, or a path the system refuses: the game starts without saves
            {
                Debug.LogWarning($"[SIM] no saving: {ex.Message}");
                return null;
            }
        }

        LevelState shownLevelState;

        /// <summary>
        /// The party for a start without the chosen save (none found in the save folder, or not readable): the first
        /// readable save of the game folder's SAVEnn folders, the one the game starts from; the developer's start then
        /// takes its party at its own level and cell. Null when there is none, so the simulation never runs without a party.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the engine's developer start: without the chosen save the party comes from the game's start save; the original never plays without a party")]
        SaveGame StartSave(PartyPanel party)
        {
            foreach (var path in party.ListSaves())
            {
                try
                {
                    var save = SaveGame.Open(path, Profile.Saves);
                    Debug.Log($"[SIM] no save chosen: the party of {System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path))}/SAVE.DAT");
                    return save;
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[SIM] {path} not readable: {ex.GetType().Name}: {ex.Message}");
                }
            }
            return null;
        }

        /// <summary>
        /// With the simulation: builds the state's level <paramref name="here"/> (geometry, doors, decals, sprites) in
        /// palette set <paramref name="paletteSet"/>, and makes the player the simulation's camera.
        /// </summary>
        public void ShowSimulationLevel(LevelState here, int paletteSet)
        {
            bool returning = shownLevelState != null && visitedStates.Contains(here.Number);
            shownLevelState = here;
            visitedStates.Add(here.Number);
            parsedLevel = here.Data;
            currentLevel = here.Number;
            UsePaletteSet(paletteSet);
            levelTextures = res4 != null && init != null ? LevelTextures.Of(res4, parsedLevel, init, Profile.Textures) : null;
            doorCells = SimulationDoorCells();
            pendingExit = null;
            Build();
            var cell = new Vector2Int(host.State.PartyX >> 16, host.State.PartyY >> 16);
            if (player == null) CreatePlayer(cell, 0f);
            player.Driven = true;
            playerCell = cell;
            screenLog.Add($"{(returning ? "returned to" : "entered")} level {currentLevel} at ({cell.x}, {cell.y})");
            LogSummary(cell);
        }

        readonly HashSet<int> visitedStates = new HashSet<int>();

        /// <summary>With the simulation: the door leaf cells (map bit 0x80) of the state's level.</summary>
        HashSet<Vector2Int> SimulationDoorCells()
        {
            var set = new HashSet<Vector2Int>();
            foreach (var kv in DoorLeaves.Leaves(shownLevelState.Objects)) set.Add(new Vector2Int(kv.Key.x, kv.Key.y));
            return set;
        }

        /// <summary>With the simulation: puts the camera on the party's spot (16.16 cells) facing <paramref name="yaw"/>.</summary>
        public void PlaceParty(int x, int y, float yaw)
        {
            if (player == null) return;
            player.Place(LevelGeometryBuilder.GridToWorld(x / 65536f, y / 65536f, cellSize), yaw);
            playerCell = WorldToCell(player.transform.position);
        }

        /// <summary>
        /// With the simulation: the figures and missiles of the state's level now as cards (a card for each new one, the
        /// others hidden); each one's key, place (16.16) and the scenes its glide there takes for the in-between frames
        /// (a figure's until its next step, <see cref="SceneInBetween.ScenesToStep(GameState, PlacedObject)"/>).
        /// </summary>
        public IReadOnlyList<(long Key, int X, int Y, int Scenes)> TakeFigures() =>
            Simulated && root != null ? figures.Take(host.State, root.transform, FigureMeasures(), spriteCache, spriteQuad)
                                      : Array.Empty<(long, int, int, int)>();

        /// <summary>With the simulation: puts the figures' and missiles' cards where they stand now (gliding with <paramref name="between"/>).</summary>
        public void PlaceFigures(SceneInBetween between) => figures.Place(between);

        /// <summary>
        /// With the simulation: figure <paramref name="monster"/>'s point at <paramref name="cam"/>'s height where its card
        /// stands now, set towards the camera as its picture is (world space); false when it has no card (ScreenOverlay's
        /// Detect labels).
        /// </summary>
        public bool FigurePoint(int monster, Camera cam, out Vector3 world) => figures.EyeLevelPoint(monster, cam, out world);

        SpriteMeasures FigureMeasures()
        {
            var sl = Sprites;
            return new SpriteMeasures
            {
                CellSize = cellSize, TexelWidth = cellSize / WallFaceTexels, TexelHeight = rowHeight / WallTexels,
                PixelTexels = sl.PixelTexels, FootTexels = sl.FootTexels, CanvasRows = sl.CanvasHeight,
                TowardsCamera = sl.TowardsCamera * cellSize,
            };
        }

        /// <summary>
        /// With the simulation: the fixtures and floor items of the state's level, rebuilt as sprites when what they show
        /// changed (a figure that walks or a missile that flies changes nothing of them); the figures' cards stay.
        /// </summary>
        public void RebuildSprites()
        {
            if (root == null) return;
            if (Simulated && shownLevelState != null && !SpritesChanged(shownLevelState)) return;
            foreach (var go in new[] { spritesParent, blockersParent })
                if (go != null) { go.SetActive(false); Destroy(go); }
            BuildSprites();
        }

        // what the sprites were last built from (FillFromState)
        readonly List<(int Type, int Col, int Row, int Facing, bool Flying)> builtSprites = new List<(int, int, int, int, bool)>();
        readonly List<(int Type, int Col, int Row, int Facing, bool Flying)> nowSprites = new List<(int, int, int, int, bool)>();

        /// <summary>
        /// Everything the sprites are built from in <paramref name="here"/> but the fixtures' frames (a fixture with more
        /// than one picture follows the state's frame in <see cref="StepSpriteAnimation"/>): the floor items' types,
        /// places, facings and whether they fly (lifted), then the fixtures' types, places and facings.
        /// </summary>
        static void SpritesFrom(LevelState here, List<(int Type, int Col, int Row, int Facing, bool Flying)> into)
        {
            into.Clear();
            foreach (var o in here.FloorItems) into.Add((o.Type, o.Col, o.Row, o.Face, o.Flying));
            foreach (var o in here.Fixtures) into.Add((o.Type, o.Col, o.Row, (o.StateBits >> 3) & 7, false));
        }

        bool SpritesChanged(LevelState here)
        {
            SpritesFrom(here, nowSprites);
            if (nowSprites.Count != builtSprites.Count) return true;
            for (int i = 0; i < nowSprites.Count; i++) if (nowSprites[i] != builtSprites[i]) return true;
            return false;
        }

        /// <summary>
        /// The state's fixtures and floor items as the sprite lists: positions from 16.16, facing from bits 3-5 of the
        /// state word; each keeps its number in the state's list, a fixture its frame. The figures are cards of their own
        /// (<see cref="TakeFigures"/>).
        /// </summary>
        void FillFromState()
        {
            var here = shownLevelState;
            SpritesFrom(here, builtSprites);
            Vector2 At(PlacedObject o) => new Vector2(o.Col / 65536f, o.Row / 65536f);
            simItems.Clear();
            simObjects.Clear();
            for (int i = 0; i < here.FloorItems.Count; i++)
                simItems.Add(new WorldItem { Type = here.FloorItems[i].Type, Position = At(here.FloorItems[i]), Index = i });
            for (int i = 0; i < here.Fixtures.Count; i++)
            {
                var o = here.Fixtures[i];
                simObjects.Add(new WorldObject { Type = o.Type, Position = At(o), Facing = (o.StateBits >> 3) & 7, Index = i, Frame = o.Frame });
            }
        }

        /// <summary>
        /// With the simulation: the figure, fixture or floor item whose sprite <paramref name="ray"/> meets first, before
        /// any wall, as its number in the state's list and its <paramref name="kind"/> (WorldClicks.SightFigure,
        /// SightFixture, SightFloorItem); -1 and 0 for none. Unity's hit stands in for the original's picture hit test
        /// (interact_click_sprites, view_target_at_cursor), which looks through the draw list front to back.
        /// </summary>
        public int SightAt(Ray ray, out int kind)
        {
            kind = 0;
            if (!Simulated || player == null) return -1;
            float wallDist = float.MaxValue;
            foreach (var h in Physics.RaycastAll(ray, 1000f).OrderBy(h => h.distance))
            {
                if (blockersParent != null && h.collider.transform.IsChildOf(blockersParent.transform)) continue;
                if (h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                wallDist = h.distance;
                break;
            }
            float best = float.MaxValue;
            int index = -1;
            int found = 0;   // a local function can't set an out parameter
            void Try(GameObject sprite, int k, int i)
            {
                if (sprite == null || i < 0 || !SpriteHit(sprite.transform, ray, out float d) || d > wallDist || d >= best) return;
                best = d;
                index = i;
                found = k;
            }
            foreach (var (card, what, i) in figures.Clickable())
                Try(card, what == SpriteKind.Monster ? WorldClicks.SightFigure : what == SpriteKind.Fixture ? WorldClicks.SightFixture : WorldClicks.SightFloorItem, i);   // a moving or gliding figure where it is shown; the two-layer figure's upper layer too
            foreach (var o in simObjects) Try(o.Sprite, WorldClicks.SightFixture, o.Index);
            foreach (var it in simItems) Try(it.Sprite, WorldClicks.SightFloorItem, it.Index);
            kind = found;
            return index;
        }

        /// <summary>
        /// The yaw for a save's facing angle, by the profile's rule (<see cref="GameProfile.AnglesClockwise"/>,
        /// <see cref="Facing.ToYaw"/>). S counts counterclockwise (yaw = 360 - angle): its quick start, angle 270,
        /// faces south as in DOSBox. M: INFERRED from data, NOT verified in the game: the save's angle (state block
        /// +0x44) counts clockwise like spawn facing and the player's yaw (0 = towards y+1). Both sample saves hold
        /// 180 in the inn at (6.5, 4.5) and (6.09, 4.5), which faces the bar; 180 gives 180 either way.
        /// </summary>
        public float SaveAngleToYaw(int angle) => Facing.ToYaw(angle, Profile.AnglesClockwise);

        /// <summary>
        /// Loads <paramref name="number"/> with the player at grid position <paramref name="pos"/> (cell + fraction,
        /// as in saves and spawns) facing <paramref name="yaw"/>. Returns false if the level can't be loaded.
        /// </summary>
        public bool LoadLevelAt(int number, Vector2 pos, float yaw)
        {
            var cell = new Vector2Int(Mathf.FloorToInt(pos.x), Mathf.FloorToInt(pos.y));
            if (!LoadLevel(number, cell, yaw) || currentLevel != number) return false;
            if (playerCell == cell)   // not moved to another cell because the saved one is closed
            {
                player.Teleport(LevelGeometryBuilder.GridToWorld(pos.x, pos.y, cellSize) + Vector3.up * 0.05f, yaw);
                ClearOfBlockers();
            }
            return true;
        }

        /// <summary>
        /// Loads level <paramref name="number"/> and puts the player in <paramref name="cell"/> (null = the
        /// automatic choice) facing <paramref name="yaw"/> degrees (0 = towards y+1). Returns false if the
        /// level can't be read (the current one stays).
        /// </summary>
        /// <summary>
        /// Every level entered this session, as the player left it. Documented: the game saves each level's
        /// state separately (docs/formats/levels.md, "Saved levels"), so a level is read from LEVELS.DAT only
        /// on the first visit. Cleared when Play stops (nothing is written to disk).
        /// </summary>
        readonly Dictionary<int, LevelPlay> visited = new Dictionary<int, LevelPlay>();

        /// <summary>Levels kept with their state (for tests).</summary>
        public int VisitedLevels => visited.Count;

        /// <summary>Forgets every visited level's state, so each is read afresh on its next visit.</summary>
        public void ForgetVisitedLevels() => visited.Clear();

        public bool LoadLevel(int number, Vector2Int? cell, float yaw)
        {
            Level next;
            // Keep the level being left as it is now (doors, walls, records, items) for when the player returns.
            play?.SaveDoorStates();
            bool returning = visited.TryGetValue(number, out var kept);
            try
            {
                if (returning) next = kept.Level;
                else
                {
                    next = levelsFile.ReadLevel(number, GameProfile.ForKey(game).Levels);
                    foreach (var w in next.Warnings) Debug.LogWarning($"[WALK] level {number}: {w}");
                }
            }
            catch (Exception ex)
            {
                if (parsedLevel == null) Fail($"Failed to read level {number}: {ex.GetType().Name}: {ex.Message}");
                else Debug.LogError($"[WALK] failed to read level {number}: {ex.GetType().Name}: {ex.Message}");
                return false;
            }

            parsedLevel = next;
            currentLevel = number;
            UsePaletteSet(PlayScreen.PaletteSet(Profile.Screen, number));
            levelTextures = res4 != null && init != null ? LevelTextures.Of(res4, parsedLevel, init, Profile.Textures) : null;
            var ignored = new List<string>();
            doorCells = LevelPlay.DoorCells(parsedLevel, ignored);
            foreach (var w in ignored) Debug.LogWarning($"[WALK] level {number}: {w}");
            if (returning) play = kept;
            else
            {
                play = new LevelPlay(parsedLevel, inventory, itemTypes);
                play.ExitTaken += t => pendingExit = t;
                play.ItemTaken += it => { if (it.Sprite != null) it.Sprite.SetActive(false); };
                play.Said += screenLog.Add;
                play.WallChanged += _ => wallsChanged = true;
                play.ItemDropped += it => ItemSprite(it);
                visited[number] = play;
            }
            pendingExit = null;
            Build();

            var spawn = cell ?? PickSpawn(parsedLevel);
            if (!InMap(spawn) || !parsedLevel.At(spawn.x, spawn.y).IsOpen)
            {
                var near = NearestOpen(parsedLevel, spawn);
                Debug.LogWarning($"[WALK] level {number}: cell {spawn} is not an open cell; using {near}.");
                spawn = near;
            }
            if (player == null) CreatePlayer(spawn, yaw);
            else player.Teleport(CellCentre(spawn) + Vector3.up * 0.05f, yaw);
            ClearOfBlockers();
            playerCell = spawn;   // arriving doesn't fire the cell's floor trigger or exit
            screenLog.Add($"{(returning ? "returned to" : "entered")} level {number} at ({spawn.x}, {spawn.y})");
            LogSummary(spawn);
            return true;
        }

        /// <summary>RES4 + COLORS + INIT. If any is missing the level still loads, in debug colours.</summary>
        void LoadTextures()
        {
            res4 = null;
            palette = null;
            init = null;
            try
            {
                string resPath = DataPaths.Resolve(game, "RES4", localFolderOverride, out string e1);
                string colorsPath = DataPaths.Resolve(game, "COLORS", localFolderOverride, out string e2);
                string initPath = DataPaths.Resolve(game, "INIT", localFolderOverride, out string e3);
                if (resPath == null || colorsPath == null || initPath == null)
                    Debug.LogWarning($"[WALK] no textures, using debug colours: {e1 ?? e2 ?? e3}");
                else
                {
                    res4 = ResFile.Open(resPath);
                    colors = ColorsFile.Open(colorsPath);
                    foreach (var w in colors.Warnings) Debug.LogWarning($"[WALK] COLORS: {w}");
                    paletteSet = Palette3D;
                    palette = ScreenPalettes.Brightened(colors.Get(paletteSet), paletteIntensity);
                    init = GameInit.Open(initPath, Profile.Init);
                    foreach (var w in init.Warnings) Debug.LogWarning($"[WALK] INIT: {w}");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[WALK] no textures, using debug colours: {ex.GetType().Name}: {ex.Message}");
                res4 = null;
                palette = null;
                colors = null;
                init = null;
            }
            LoadViewTables();
            // Items and NPCs are optional: a file that doesn't fit the profile's layout costs only the sprites.
            try
            {
                string res3Path = DataPaths.Resolve(game, "RES3", localFolderOverride, out string e4);
                string objectsPath = DataPaths.Resolve(game, "OBJECTS.DAT", localFolderOverride, out string e5);
                if (res3Path != null && palette != null) res3 = ResFile.Open(res3Path);
                else Debug.LogWarning($"[WALK] no item sprites: {e4 ?? "no palette"}");
                if (objectsPath != null) itemTypes = ItemTypes.Open(objectsPath);
                else Debug.LogWarning($"[WALK] no item names: {e5}");
                string npcsPath = DataPaths.Resolve(game, "NPCS.DAT", localFolderOverride, out string e6);
                if (npcsPath != null) npcTypes = NpcTypes.Open(npcsPath, Profile.NpcTypes);
                else Debug.LogWarning($"[WALK] no NPC sprites: {e6}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[WALK] no item or NPC sprites: {ex.GetType().Name}: {ex.Message}");
                res3 = null;
                itemTypes = null;
                npcTypes = null;
            }
            hdFolder = DataPaths.HdFolder(game, localFolderOverride);
            CreateTextureCaches();
        }

        /// <summary>The wall and sprite texture caches for the present palette (RES4 and RES3, with their HD folders).</summary>
        void CreateTextureCaches()
        {
            textureCache?.Dispose();
            spriteCache?.Dispose();
            textureCache = new LevelTextureCache(res4, Profile.Textures, palette, material) { WallShading = WallShadeMode, WallsByIndex = shadeTables != null };
            if (hdOverrides && hdFolder != null) textureCache.OverrideFolder = System.IO.Path.Combine(hdFolder, "RES4");
            spriteCache = res3 != null ? new LevelTextureCache(res3, Profile.Textures, palette, material, spriteCanvas: true,
                                                               spriteCanvasHeight: Sprites.CanvasHeight) { WallShading = SpriteShadeMode } : null;
            if (spriteCache != null && hdOverrides && hdFolder != null) spriteCache.OverrideFolder = System.IO.Path.Combine(hdFolder, "RES3");
            shadeColours = null;
            shadeColoursOf = (-1, -1, null);
        }

        /// <summary>The game's shade tables (ViewLayout.ShadeTables, P); null: a shade step takes one off the colour's number.</summary>
        [NonSerialized] ShadeTables shadeTables;
        /// <summary>The colours of the shade steps in use, and the palette set, the zone (SceneFrame.ShadeZone) and the palette they are for.</summary>
        [NonSerialized] byte[] shadeColours;
        [NonSerialized] (int Set, int Zone, Palette Of) shadeColoursOf;

        /// <summary>Draws the level in the colour tables of the party's wall set and the frame's zone; only when either changed.</summary>
        void UseShadeColours(SceneFrame frame)
        {
            if (shadeTables == null || shadeColoursOf == (paletteSet, frame.ShadeZone, palette)) return;
            int wallSet = paletteSet - host.State.Numbers.WallSetPalette;
            if (wallSet < 0 || wallSet >= shadeTables.Count) return;
            shadeColoursOf = (paletteSet, frame.ShadeZone, palette);
            shadeColours = shadeTables.Zone(wallSet, frame.ShadeZone);
            textureCache.Recolour(palette, shadeColours);
            spriteCache?.Recolour(palette, shadeColours);
        }

        /// <summary>
        /// Converts the 3D art with COLORS palette <paramref name="set"/> from now on (the level's palette set, revenloft-re
        /// src/game/level/levelenv.c): new texture caches when it changes; the next Build uses them.
        /// </summary>
        void UsePaletteSet(int set)
        {
            if (colors == null || set == paletteSet) return;
            if (set < 0 || set >= colors.Count) { Debug.LogWarning($"[WALK] palette set {set} not in COLORS ({colors.Count}); keeping {paletteSet}"); return; }
            paletteSet = set;
            palette = ScreenPalettes.Brightened(colors.Get(set), paletteIntensity);
            if (shadeTables == null || textureCache == null) CreateTextureCaches();
            else backdropChanged = true;   // the pictures keep, their colours change (UseShadeColours)
        }

        /// <summary>The level on show in palette set <paramref name="set"/>: the colours of a party that has lost or found its light (M). Whether it built the walls anew.</summary>
        public bool ShowPaletteSet(int set)
        {
            int before = paletteSet;
            UsePaletteSet(set);
            if (paletteSet == before || root == null || shadeTables != null) return false;
            RebuildWalls();
            return true;
        }

        // ==== Stage "title, menus and character creation", area 2: the options (begin) ====

        /// <summary>
        /// The option "Palette Intensity" as the game has it now: the simulation's (GameOptions.PaletteIntensity), 0 without
        /// one. What stays in sight over the options screen, the pointer and the held item, brightens by this at once
        /// (ScreenPalettes.Brightened), as every palette load of the original does (pal_load); the screens get it from
        /// SimulationHost.
        /// </summary>
        public int PaletteIntensity => Simulated ? host.State.Options.PaletteIntensity : 0;

        /// <summary>
        /// The option "Palette Intensity" the 3D art is converted with now (<see cref="UsePaletteIntensity"/>); the frame and
        /// the party panel follow it. It lags <see cref="PaletteIntensity"/> while the whole-screen layer, which hides them,
        /// stands (SimulationHost).
        /// </summary>
        public int ArtIntensity => paletteIntensity;

        /// <summary>
        /// Converts the 3D art with the palette's intensity <paramref name="intensity"/> from now on (SimulationHost, once the
        /// whole-screen layer is closed): new texture caches when it changes, and the level shown built again with them
        /// when it is the state's (its doors keep their state, as with <see cref="RebuildWalls"/>), so the walls, figures,
        /// floor items, decals and the picture behind the view show it; a level still to be shown (a new state, another
        /// level) is built with them by <see cref="ShowSimulationLevel"/>.
        /// </summary>
        public void UsePaletteIntensity(int intensity)
        {
            if (intensity == paletteIntensity) return;
            paletteIntensity = intensity;
            if (colors == null) return;
            palette = ScreenPalettes.Brightened(colors.Get(paletteSet), intensity);
            CreateTextureCaches();
            if (root != null && Simulated && shownLevelState == host.State.Here) RebuildWalls();
        }

        /// <summary>
        /// The options Floors, Ceiling, Sky and Sprite Dithering in the eye's view (revenloft-re src/engine/view/frame.c view_render_scene,
        /// decal.c): the picture behind the view fills a half whose option is off with the level's colour
        /// (ViewBackdrop.FillRows), and the floor or ceiling pictures (decals) of that half go to the view from above only.
        /// Only with the picture behind (the original's projection); the engine's 3D floor and ceiling show whatever the options.
        /// </summary>
        void ApplyViewOptions()
        {
            var g = host.State;
            bool floors = g.Options.Floors != 0, ceiling = g.Options.Ceiling != 0;
            backdrop.SetOptions(floors, ceiling, g.SkyOption);
            int eyeAndMap = 0, mapOnly = ViewBackdropView.MapOnlyLayer;
            if (decalPart != null && decalPart.layer != (floors ? eyeAndMap : mapOnly)) decalPart.layer = floors ? eyeAndMap : mapOnly;
            if (ceilingDecalPart != null && ceilingDecalPart.layer != (ceiling ? eyeAndMap : mapOnly)) ceilingDecalPart.layer = ceiling ? eyeAndMap : mapOnly;
            Shader.SetGlobalFloat(SpriteDitherId, g.Options.SpriteDither != 0 ? 1f : 0f);   // SpriteShade.Swapped in the level shader
        }

        static readonly int SpriteDitherId = Shader.PropertyToID("_DFSpriteDither");

        // ==== Stage "title, menus and character creation", area 2: the options (end) ====

        /// <summary>SINTAB, where the profile takes the view from it (S). Without it the view falls back to View Angle.</summary>
        void LoadViewTables()
        {
            viewTables = null;
            shadeTables = null;
            if (Profile.View?.ShadeTables != null)
            {
                try
                {
                    string tables = DataPaths.Resolve(game, Profile.View.ShadeTables, localFolderOverride, out string missing);
                    if (tables == null) Debug.LogWarning($"[WALK] no {Profile.View.ShadeTables}, the shades take from the colour's number: {missing}");
                    else shadeTables = ShadeTables.Open(tables);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[WALK] {Profile.View.ShadeTables} not read, the shades take from the colour's number: {ex.GetType().Name}: {ex.Message}");
                }
            }
            if (Profile.View == null || !Profile.View.ProjectionFromSintab) return;
            try
            {
                string path = DataPaths.Resolve(game, "SINTAB", localFolderOverride, out string error);
                if (path == null) Debug.LogWarning($"[WALK] no SINTAB, the view uses View Angle {viewAngle}: {error}");
                else viewTables = ViewTables.Read(System.IO.File.ReadAllBytes(path), Profile.View.AngleTablesOnly);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[WALK] SINTAB not read, the view uses View Angle {viewAngle}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        void Update()
        {
            if (parsedLevel == null || root == null) return;

            var keys = SimulationKeys.TextEntry ? null : SystemKeys.DeveloperKeyboard;   // the keys are the game's text
            if (keys != null && player.InputEnabled && (keys.minusKey.wasPressedThisFrame || keys.equalsKey.wasPressedThisFrame))
            {
                SetTexelAspect(texelAspect + (keys.equalsKey.wasPressedThisFrame ? TexelAspectStep : -TexelAspectStep));
                screenLog.Add($"texel aspect {texelAspect:0.00}: cell {cellSize:0.00} m, row {rowHeight:0.00} m " +
                              $"(dartboard width/height {texelAspect * 33f / 53f:0.00})");
            }
            DeriveCellSize();
            if (Simulated && viewTables != null && viewTables.SetEye(host.State.PartyHeight)) backdropChanged = true;     // the eye, the floor and sky, the shades (M)
            if (player != null && ((player.Eye.transform.localPosition - EyeLocalPosition()).sqrMagnitude > 1e-8f ||
                                   !Mathf.Approximately(player.Eye.fieldOfView, verticalFov)))
                ConfigurePlayer();
            ApplyProjection();
            if (!Mathf.Approximately(cellSize, builtCell) || !Mathf.Approximately(rowHeight, builtRow) ||
                tintVanishingWalls != builtTint || textured != builtTextured || originalProjection != builtProjection)
                Rebuild();
            if (wallsChanged) RebuildWalls();

            var kb = SimulationKeys.TextEntry ? null : SystemKeys.EngineKeyboard;   // the keys are the game's text
            // the view from above; not while the game shows a whole screen, which would hide it and stand still
            var dev = SimulationKeys.TextEntry ? null : SystemKeys.DeveloperKeyboard;
            if (dev != null && dev.tabKey.wasPressedThisFrame && (topDown.enabled || !(Simulated && host.State.Screen.FullOpen)))
                SetTopDown(!topDown.enabled);
            // E uses what the party faces on the old walker; with the simulation (every game) it does nothing, the game's
            // own clicks use things.
            if (kb != null && kb.eKey.wasPressedThisFrame && player.InputEnabled && !Simulated) UseFacing();
            StepSpriteAnimation();
        }

        void LateUpdate()
        {
            if (parsedLevel == null || root == null) return;
            UpdateBackdrop();
            ShowWallFrames();
            MoveDecalsTowardsCamera();
        }

        // ==== Stage "missing functions", area E: wall texture frames (begin) ====

        int wallClassesVersion = -1;   // the scene frame whose wall classes the wall shade shows
        int wallFramesVersion = -1;    // the scene frame whose wall textures the faces show
        static readonly Dictionary<int, int> NoClasses = new Dictionary<int, int>();

        short[][] builtTables;          // the level's texture tables when its faces were built
        LevelTextureCache framesCache;  // the cache whose materials the frames below were put on
        readonly Dictionary<int, int> shownTextures = new Dictionary<int, int>(), appliedTextures = new Dictionary<int, int>();

        /// <summary>
        /// A level's faces are about to be built: the materials show their own textures again, and the level's texture
        /// tables are kept to compare the frames with (<see cref="ShowWallFrames"/>).
        /// </summary>
        void BeginWallFrames()
        {
            if (framesCache == textureCache && textureCache != null)
                foreach (var kv in appliedTextures)
                    if (kv.Value != kv.Key) textureCache.Show(kv.Key, kv.Key);
            appliedTextures.Clear();
            framesCache = textureCache;
            wallFramesVersion = -1;
            var t = parsedLevel.Header.TextureTables;
            builtTables = t.Length >= 4 ? WallTextureFrames.Copy(t) : null;
        }

        /// <summary>
        /// The wall textures the scene frame draws otherwise than the level's faces were built show on those faces
        /// (level_animate_wall_textures: the mirrors and their kin, the swapped textures; in M the frame's WallSwaps), by
        /// changing the textures of the built keys' materials.
        /// </summary>
        void ShowWallFrames()
        {
            if (textureCache == null || !IsTextured || !Simulated || host.State == null) return;
            if (framesCache != textureCache) { appliedTextures.Clear(); framesCache = textureCache; wallFramesVersion = -1; }
            var frame = host.State.Scene;
            if (frame.Version == wallFramesVersion || frame.Level != currentLevel) return;
            if (builtTables != null)
            {
                if (frame.WallTextures == null) return;
                WallTextureFrames.Shown(builtTables, frame.WallTextures, shownTextures);
            }
            else
            {
                // walls from a wall set (M): the frame names the swapped textures; one no longer named shows its own again
                shownTextures.Clear();
                foreach (var k in appliedTextures.Keys) shownTextures[k] = k;
                if (frame.WallSwaps != null)
                {
                    var own = levelTextures.At(frame.PartyX >> 16, frame.PartyY >> 16);
                    foreach (var region in levelTextures.Regions)
                        foreach (var kv in frame.WallSwaps)
                            if (region.WallSetStart == own.WallSetStart || kv.Key < Profile.View.SwapsInEverySet)
                                shownTextures[region.WallSetStart + kv.Key] = region.WallSetStart + kv.Value;
                }
            }
            wallFramesVersion = frame.Version;
            foreach (var kv in shownTextures)
            {
                int was = appliedTextures.TryGetValue(kv.Key, out int w) ? w : kv.Key;
                if (was == kv.Value) continue;
                textureCache.Show(kv.Key, kv.Value);
                appliedTextures[kv.Key] = kv.Value;
            }
        }

        // ==== Stage "missing functions", area E: wall texture frames (end) ====

        /// <summary>
        /// The decals as the original projects them (DecalRule.TowardsCamera, revenloft-re src/engine/view/vmath.c
        /// view_project_point: every depth less 1/8 cell): the whole part moves towards the camera along its level view,
        /// as the sprites do (SpriteViews).
        /// </summary>
        void MoveDecalsTowardsCamera()
        {
            float towards = parsedLevel.Layout.Decals != null ? parsedLevel.Layout.Decals.TowardsCamera : 0f;
            if (decalPart == null || player == null || towards == 0f) return;
            Vector3 f = player.Eye.transform.forward;
            f.y = 0;
            if (f.sqrMagnitude < 1e-8f) return;
            decalPart.transform.position = root.transform.position - f.normalized * (towards * cellSize);
        }

        /// <summary>
        /// Whether the level gets the picture behind the view (ViewBackdropView): the profile asks for it (S), SINTAB,
        /// the textures and INIT's texture base are there, and the two layers exist in the project.
        /// </summary>
        bool BackdropAvailable()
        {
            var view = Profile.View;
            if (view == null || !view.OriginalBackdrop || viewTables == null || !textured || res4 == null || palette == null) return false;
            if (ViewBackdropView.MapOnlyLayer < 0 || ViewBackdropView.EyeOnlyLayer < 0)
            {
                Debug.LogWarning($"[WALK] no picture behind the view: layers '{ViewBackdropView.MapOnlyLayerName}' and " +
                                 $"'{ViewBackdropView.EyeOnlyLayerName}' missing in the project's tags and layers");
                return false;
            }
            if (backdropTextureBase == int.MinValue)
            {
                string initPath = DataPaths.Resolve(game, "INIT", localFolderOverride, out string error);
                backdropTextureBase = initPath != null ? Decals.TextureBase(System.IO.File.ReadAllBytes(initPath), view.TextureBaseInitEntry) : -1;
                if (backdropTextureBase < 0) Debug.LogWarning($"[WALK] no picture behind the view: INIT entry {view.TextureBaseInitEntry} not readable {error}");
            }
            if (backdropTextureBase < 0) return false;
            if (res8 == null && view.SkyPictures != null)
            {
                string path = DataPaths.Resolve(game, view.SkyPictures, localFolderOverride, out string error);
                if (path != null) res8 = ResFile.Open(path);
                else Debug.LogWarning($"[WALK] no sky pictures: {error}");
            }
            return true;
        }

        /// <summary>How the eye shades the wall texture <paramref name="key"/> (LevelTextureCache.WallShading): WallShade.Mode.</summary>
        int WallShadeMode(int key) => WallShade.Mode(Profile.View, backdropOn, backdropTextureBase, key);

        /// <summary>How the eye shades the sprite <paramref name="key"/> (LevelTextureCache.WallShading): WallShade.SpriteMode.</summary>
        int SpriteShadeMode(int key) => WallShade.SpriteMode(Profile.View, backdropOn);

        /// <summary>A sky picture (cloud tile, sun, moon, mountain) from the sky pictures' file, or empty.</summary>
        Picture SkyPicture(int entry)
        {
            if (skyPictures.TryGetValue(entry, out var p)) return p;
            p = default;
            if (res8 != null && entry >= 0 && entry < res8.Entries.Count)
            {
                // An entry of no length stands where the next one does, and the original reads from there without asking for
                // its length (0x00050ca0): P's fifth cloud tile shows as its sixth.
                int read = entry;
                while (read + 1 < res8.Entries.Count && res8.Entries[read].Size == 0) read++;
                try { p = Picture.Of(SpriteSheet.Decode(res8.ReadEntry(res8.Entries[read])), 0, Profile.View.SkyPictures, entry); }
                catch (Exception ex) { Debug.LogWarning($"[WALK] sky picture {entry}: {ex.Message}"); }
            }
            skyPictures[entry] = p;
            return p;
        }

        /// <summary>RES4 entry texture base + <paramref name="number"/> as a palette picture, or null when it isn't a tile.</summary>
        IndexedImage BackdropTile(int number)
        {
            int entry = backdropTextureBase + number;
            if (number < 0 || entry >= res4.Entries.Count) return null;
            var t = WallTexture.Decode(res4, res4.Entries[entry], Profile.Textures);
            return t.Kind == WallTextureKind.Tile ? t.Image : null;
        }

        /// <summary>The header's floor and ceiling numbers, counted from the texture base: S's textures, M's tiles.</summary>
        static (int Floor, int Ceiling) BackdropNumbers(LevelHeader h) =>
            h.Format == LevelHeaderFormat.TextureTables ? (h.FloorTexture, h.CeilingTexture) : (h.FloorTile, h.CeilingTile);

        /// <summary>The level's animated floor (ViewLayout.AnimatedFloorFirst on), empty for a still one; the picture shown and the scene it was taken for.</summary>
        readonly List<IndexedImage> animatedFloor = new List<IndexedImage>();
        int floorFrame, floorScene = -1;
        /// <summary>The floor's number <see cref="BackdropTiles"/> read last.</summary>
        int backdropFloorNumber = -1;

        /// <summary>Reads the level's floor tile and, without a sky, its ceiling tile; false when one isn't a tile.</summary>
        bool BackdropTiles(LevelHeader h)
        {
            var (floor, ceiling) = BackdropNumbers(h);
            backdropFloorNumber = floor;
            backdropFloor = BackdropTile(floor);
            backdropCeiling = LevelTextures.HasSky(h) ? null : BackdropTile(ceiling);
            animatedFloor.Clear();
            floorScene = -1;
            var view = Profile.View;
            if (view.AnimatedFloorFirst >= 0 && floor >= view.AnimatedFloorFirst && floor <= view.AnimatedFloorLast)
            {
                for (int n = view.AnimatedFloorFirst; n <= view.AnimatedFloorLast; n++) animatedFloor.Add(BackdropTile(n) ?? backdropFloor);
                floorFrame = floor - view.AnimatedFloorFirst;
            }
            if (backdropFloor != null && (backdropCeiling != null || LevelTextures.HasSky(h))) return true;
            Debug.LogWarning($"[WALK] level {currentLevel}: floor {floor} or ceiling {ceiling} is no RES4 tile; " +
                             "no picture behind the view");
            return false;
        }

        /// <summary>
        /// Shows the floor and ceiling of the level in the picture behind the view, drawn for the party's spot and
        /// facing, with the light and the sky of the game state's scene frame (the sky's objects read again when the hour
        /// changes); hides the level's floor and ceiling meshes from the eye. Only a game on the simulation has one.
        /// </summary>
        void UpdateBackdrop()
        {
            var eye = player != null ? player.Eye : null;
            if (eye == null) return;
            int mapOnly = ViewBackdropView.MapOnlyLayer;
            if (!backdropOn || !OriginalView.HasValue || !Simulated)
            {
                backdrop?.SetVisible(false);
                if (wallShade != null) wallShade.On = false;
                if (mapOnly >= 0) eye.cullingMask |= 1 << mapOnly;
                if (Simulated && host.State != null && textureCache != null) UseShadeColours(host.State.Scene);
                return;
            }
            var h = parsedLevel.HeaderAt(host.State.Scene.PartyX >> 16, host.State.Scene.PartyY >> 16);
            if (h != backdropHeader) { backdropHeader = h; backdropChanged = true; }
            if (BackdropNumbers(parsedLevel.Header).Floor != backdropFloorNumber && BackdropTiles(parsedLevel.Header)) backdropChanged = true;     // changed by a film (P)
            if (backdrop == null) backdrop = new ViewBackdropView(eye, material);
            var state = host.State;
            var frame = state.Scene;
            if (animatedFloor.Count > 0 && frame.Version != floorScene)   // one picture on with every scene drawn (0x31e7c)
            {
                floorScene = frame.Version;
                floorFrame = (floorFrame + 1) % animatedFloor.Count;
                backdropFloor = animatedFloor[floorFrame];
                backdrop.SetFloor(backdropFloor);
            }
            if (backdropChanged || frame.Hour != backdropHour)
            {
                var sets = init != null ? init.SkySets : Array.Empty<SkySet>();
                var sky = h.Sky < sets.Length && res8 != null ? sets[h.Sky] : null;
                var objects = sky != null && h.Sky < state.SkyObjects.Length ? (SkyObject[])state.SkyObjects[h.Sky].Clone() : null;
                backdrop.SetLevel(viewTables, h, backdropFloor, backdropCeiling, palette, Profile.View, sky, objects, SkyPicture);
                backdropHour = frame.Hour;
                backdropChanged = false;
            }
            UseShadeColours(frame);
            bool plainSky = shadeColours != null && frame.ShadeZone == Profile.View.PlainSkyZone;
            backdrop.SetColours(shadeColours, plainSky ? shadeColours[(ShadeTables.Steps - 1) << 8] : -1, frame.Flash);
            eye.cullingMask &= ~(1 << mapOnly);
            if (topDown != null) topDown.cullingMask &= ~(1 << ViewBackdropView.EyeOnlyLayer);
            backdrop.SetVisible(true);
            ApplyViewOptions();
            var p = player.transform.position / cellSize;
            int facing = Facing.FromYaw(player.transform.eulerAngles.y, Profile.AnglesClockwise);
            int light = frame.Ambient, dark = frame.LightBoost + frame.PartyLight;     // shade_build_table(ambient, party light + boost)
            if (Profile.View.ShadeWalls)
            {
                if (wallShade == null || wallShade.Eye != eye) { wallShade?.Destroy(); wallShade = new WallShadeView(eye, viewTables); wallClassesVersion = -1; }
                wallShade.On = true;
                wallShade.Sight = Profile.View.RayCells;
                wallShade.Refresh(light, dark, Profile.View.LightLevelScale, cellSize, LevelTextures.Rows(h), frame.PartyDarkness, frame.Fog, parsedLevel.Layout.Decals?.ShadedAsFloor ?? false);
                if (frame.Version != wallClassesVersion)   // the frame's lights on the walls (view_add_light_source)
                {
                    var none = (System.Collections.Generic.IReadOnlyDictionary<int, int>)NoClasses;
                    wallShade.SetCells(parsedLevel.Width, parsedLevel.Height, frame.Level == currentLevel ? frame.WallClasses : none, transform.position, cellSize);
                    wallShade.SetFaces(frame.FaceLight);
                    wallClassesVersion = frame.Version;
                }
            }
            backdrop.Refresh(currentLevel, p.x, p.z, facing, light, dark, frame.PartyDarkness, Profile.View.LightLevelScale, OriginalView.Value, eye,
                             System.Math.Sign(player.Pitch), frame.Fog);
        }

        /// <summary>The header the picture behind was set up with: the party's region's.</summary>
        [NonSerialized] LevelHeader backdropHeader;

        /// <summary>
        /// Runs the original's world steps for the sprites that animate: one per main-loop frame of the original
        /// (SpriteFrames.WorldStepSeconds, about 110 ms), at most <see cref="MaxWorldStepsPerFrame"/> per Unity frame.
        /// </summary>
        void StepSpriteAnimation()
        {
            if (animatedSprites.Count == 0) return;
            if (Simulated && host.State != null)
            {
                // With the simulation its world step counts the frames (world_step); the fixtures show the state's (the
                // figures are FigureCards).
                var fixtures = shownLevelState?.Fixtures;
                if (fixtures == null) return;
                foreach (var sv in animatedSprites)
                    if (sv != null && sv.StateKind == WorldClicks.SightFixture && sv.StateIndex >= 0 && sv.StateIndex < fixtures.Count)
                        sv.ShowFrame(fixtures[sv.StateIndex].Frame);
                return;
            }
            worldStepClock += Time.deltaTime;
            int steps = 0;
            while (worldStepClock >= SpriteFrames.WorldStepSeconds && steps < MaxWorldStepsPerFrame)
            {
                worldStepClock -= (float)SpriteFrames.WorldStepSeconds;
                steps++;
                foreach (var sv in animatedSprites) if (sv != null) sv.WorldStep();
            }
            if (steps == MaxWorldStepsPerFrame) worldStepClock = 0f;
        }

        void OnDestroy()
        {
            meshes?.Destroy();
            foreach (var m in doorMeshes) if (m != null) Destroy(m);
            if (overlayMesh != null) Destroy(overlayMesh);
            textureCache?.Dispose();
            spriteCache?.Dispose();
            if (spriteQuad != null) Destroy(spriteQuad);
            backdrop?.Destroy();
            wallShade?.Destroy();
            hdArt?.Dispose();
            if (ownMaterial != null) Destroy(ownMaterial);
        }

        // ---- geometry ----

        void Build()
        {
            meshes?.Destroy();
            foreach (var m in doorMeshes) if (m != null) Destroy(m);
            doorMeshes.Clear();
            figures.Forget();   // its cards go with the root
            if (root != null)
            {
                root.SetActive(false);   // Destroy waits for the end of the frame; hide its renderers and colliders now
                Destroy(root);
            }

            var settings = new LevelGeometrySettings
            {
                CellSize = cellSize, RowHeight = rowHeight, TintVanishingWalls = tintVanishingWalls,
                FloorColour = PaletteColour(parsedLevel.Header.FloorColour),
                CeilingColour = PaletteColour(parsedLevel.Header.CeilingColour),
            };
            // The picture behind fits only the original projection; without it floor and ceiling are 3D faces.
            backdropOn = originalProjection && BackdropAvailable() && BackdropTiles(parsedLevel.Header);
            backdropChanged = true;
            settings.PictureBehind = backdropOn;
            settings.CeilingBehind = backdropOn && !LevelTextures.HasSky(parsedLevel.Header);
            settings.OpenEdge = backdropOn && Simulated && Profile.View.RayCells > 0;
            settings.IllusionsHalfSeen = Simulated && Profile.View.IllusionsHalfSeen && host.State.Rays.SeesHidden;
            BeginWallFrames();
            meshes = LevelGeometryBuilder.Build(parsedLevel, settings, textured ? levelTextures : null, doorCells);
            builtCell = cellSize;
            builtRow = rowHeight;
            builtTint = tintVanishingWalls;
            builtTextured = textured;
            builtProjection = originalProjection;

            root = new GameObject($"Level {currentLevel} (generated)");
            root.transform.SetParent(transform, false);
            var floor = Part("Floor", meshes.Floor, collide: true);
            var ceiling = Part("Ceiling", meshes.Ceiling, collide: false);
            if (backdropOn) floor.layer = ViewBackdropView.MapOnlyLayer;   // the eye sees the floor in the picture behind
            if (settings.CeilingBehind) ceiling.layer = ViewBackdropView.MapOnlyLayer;
            Part("Walls", meshes.Walls, collide: true);
            if (settings.IllusionsHalfSeen)
                Part("Illusions", meshes.Illusions, collide: true).GetComponent<MeshRenderer>().sharedMaterials = meshes.Illusions.Keys.Select(textureCache.SeeThrough).ToArray();
            Part("WallTops", meshes.WallTops, collide: false);   // only visible from above
            BuildEmptyFaces(settings);
            BuildDoors(settings);
            BuildOverlays(settings);
            BuildSprites();
            PlaceTopDownCamera();

            if (IsTextured)
            {
                foreach (var w in levelTextures.Warnings) Debug.LogWarning($"[WALK] level {currentLevel}: {w}");
                foreach (var w in textureCache.Warnings.Distinct()) Debug.LogWarning($"[WALK] level {currentLevel}: {w}");
                if (spriteCache != null && spriteCache.Overridden.Count > 0)
                    Debug.Log($"[HD] {spriteCache.Overridden.Count} sprite(s) from {spriteCache.OverrideFolder}: {string.Join(", ", spriteCache.Overridden.OrderBy(k => k))}");
                if (textureCache.Overridden.Count > 0)
                    Debug.Log($"[HD] {textureCache.Overridden.Count} texture(s) from {textureCache.OverrideFolder}: {string.Join(", ", textureCache.Overridden.OrderBy(k => k))}");
                textureCache.Warnings.Clear();
            }
        }

        /// <summary>Colour <paramref name="index"/> of the 3D palette (sRGB), or grey without a palette.</summary>
        Color PaletteColour(byte index)
        {
            if (palette == null) return Color.grey;
            int p = index * 3;
            return new Color32(palette.Rgb[p], palette.Rgb[p + 1], palette.Rgb[p + 2], 255);
        }

        Mesh spriteQuad;
        GameObject spritesParent;

        /// <summary>Parent of the current level's item, object and NPC sprites (diagnostics hide it to see the walls).</summary>
        public GameObject SpritesRoot => spritesParent;

        GameObject blockersParent;

        /// <summary>Parent of the current level's object and NPC colliders.</summary>
        public GameObject BlockersRoot => blockersParent;

        /// <summary>
        /// A vertical capsule of <paramref name="radius"/> metres at grid position <paramref name="pos"/> that
        /// stops the player. It spans the level's full height, so the player can't step over it.
        /// </summary>
        void AddBlocker(string name, Vector2 pos, float radius)
        {
            if (!spritesBlock || radius <= 0f) return;
            var go = new GameObject(name);
            go.transform.SetParent(blockersParent.transform, false);
            var at = LevelGeometryBuilder.GridToWorld(pos.x, pos.y, cellSize);
            go.transform.localPosition = new Vector3(at.x, 0f, at.z);
            var c = go.AddComponent<CapsuleCollider>();
            c.radius = radius;
            c.height = meshes.WallHeight + 2f * radius;
            c.center = new Vector3(0f, meshes.WallHeight / 2f, 0f);
        }

        /// <summary>
        /// INFERRED from data, not in docs: an object's footprint is a circle as wide as its widest drawn view
        /// (frame 0). Object types have no size field. A bar piece is a thin slice from the front and the
        /// bar's full depth from the side, so the row of pieces makes one solid counter.
        /// </summary>
        float ObjectRadius(int first, int views)
        {
            int widest = 0;
            for (int v = 0; v < Math.Max(1, views); v++) widest = Math.Max(widest, spriteCache.DrawnWidth(first + v));
            return widest * (cellSize / WallFaceTexels) / 2f;
        }

        /// <summary>NPCS.DAT +0x18, documented as a fraction of a cell; INFERRED: in 1/65536ths (like spawn fractions).</summary>
        const float NpcRadiusUnit = 65536f;

        GameObject PlaceSprite(string name, int entry, Vector2 pos, float topY)
        {
            float texW = cellSize / WallFaceTexels, texH = rowHeight / WallTexels;
            var size = spriteCache.Size(entry);
            var go = new GameObject(name);
            go.transform.SetParent(spritesParent.transform, false);
            var at = LevelGeometryBuilder.GridToWorld(pos.x, pos.y, cellSize);
            go.transform.localPosition = new Vector3(at.x, topY, at.z);
            go.transform.localScale = new Vector3(size.x * texW, size.y * texH, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = spriteQuad;
            go.AddComponent<MeshRenderer>().sharedMaterial = spriteCache.Material(entry);
            go.AddComponent<Billboard>();
            return go;
        }

        /// <summary>
        /// Swaps a sprite's <see cref="Billboard"/> for <see cref="SpriteViews"/> when its type has more than one
        /// view (frame 0: entries first .. first + views - 1). See SpriteViews for the inferred facing rules.
        /// </summary>
        /// <summary>
        /// The picture (from the type's first shape) drawn for view <paramref name="v"/> of <paramref name="views"/>.
        /// INFERRED from data, not observed in game: 16-view objects have only 8 pictures, and view v uses picture
        /// v mod 8. The bar's 8 pictures (RES3 1966-1973) turn through half a turn in 22.5-degree steps (0 end-on,
        /// 4 the full side, 5-7 mirroring 3-1), and a counter block looks the same after 180 degrees. Reading 16
        /// pictures from the first shape took the next type's pictures instead (the bar showed the chair's from
        /// behind). Other view counts use one picture per view.
        /// </summary>
        public static int PictureForView(int v, int views) => views == 16 ? v % 8 : v;

        void AddViews(GameObject go, int first, int views, int facing)
        {
            if (views < 2) return;
            float texW = cellSize / WallFaceTexels, texH = rowHeight / WallTexels;
            var mats = new Material[views];
            var scales = new Vector3[views];
            for (int v = 0; v < views; v++)
            {
                int entry = first + PictureForView(v, views);
                if (!spriteCache.IsDrawn(entry)) continue;
                var size = spriteCache.Size(entry);
                mats[v] = spriteCache.Material(entry);
                scales[v] = new Vector3(size.x * texW, size.y * texH, 1f);
            }
            Destroy(go.GetComponent<Billboard>());
            go.AddComponent<SpriteViews>().Init(mats, scales, facing * SpawnFacingDegrees);
        }

        /// <summary>INFERRED from data (see <see cref="SpriteViews"/>): one step of a spawn's facing, clockwise from y+1.</summary>
        const float SpawnFacingDegrees = 45f;

        static readonly SpriteLayout DefaultSprites = new SpriteLayout();
        /// <summary>How the game draws sprites (its profile's SpriteLayout; the defaults draw M as before).</summary>
        SpriteLayout Sprites => Profile.Sprites ?? DefaultSprites;
        bool OriginalSprites => Sprites.Views == SpriteViewRule.Original;

        /// <summary>Cards whose picture <see cref="SpriteViews.WorldStep"/> moves on (NPC idle animation, object frames).</summary>
        readonly List<SpriteViews> animatedSprites = new List<SpriteViews>();
        float worldStepClock;
        /// <summary>NOT FROM DATA: world steps caught up in one Unity frame at most, so a hitch doesn't run the animation on.</summary>
        const int MaxWorldStepsPerFrame = 4;

        /// <summary>
        /// A card with the original's rules (<see cref="SpriteLayout"/>, Views = Original): for each animation frame and
        /// picture the RES3 entry <paramref name="picture"/>(frame, picture), one sprite pixel = PixelTexels wall texels,
        /// the canvas' bottom FootTexels above the floor (raised by <paramref name="liftPixels"/> sprite pixels), centred
        /// on <paramref name="pos"/>. The view is measured from <paramref name="viewFrom"/> against
        /// <paramref name="facing"/>. Null when frame 0 has no drawn picture.
        /// </summary>
        SpriteViews PlaceOriginal(string name, Func<int, int, int> picture, int frames, int views, int facing, bool twoLayer,
                                  Vector2 pos, Vector2 viewFrom, int liftPixels)
        {
            var sl = Sprites;
            float texW = cellSize / WallFaceTexels, texH = rowHeight / WallTexels;
            int per = SpriteFrames.PicturesPerFrame(views);
            var mats = new Material[frames][];
            var scales = new Vector3[frames][];
            Material first = null;
            Vector3 firstScale = Vector3.one;
            for (int f = 0; f < frames; f++)
            {
                mats[f] = new Material[per];
                scales[f] = new Vector3[per];
                for (int p = 0; p < per; p++)
                {
                    int entry = picture(f, p);
                    if (!spriteCache.IsDrawn(entry)) continue;
                    var size = spriteCache.Size(entry);
                    mats[f][p] = spriteCache.Material(entry);
                    scales[f][p] = new Vector3(size.x * sl.PixelTexels * texW, size.y * sl.PixelTexels * texH, 1f);
                    if (f == 0 && first == null) { first = mats[f][p]; firstScale = scales[f][p]; }
                }
            }
            if (first == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(spritesParent.transform, false);
            float top = (sl.FootTexels + (sl.CanvasHeight + liftPixels) * sl.PixelTexels) * texH;
            var at = LevelGeometryBuilder.GridToWorld(pos.x, pos.y, cellSize);
            var from = LevelGeometryBuilder.GridToWorld(viewFrom.x, viewFrom.y, cellSize);
            go.transform.localPosition = new Vector3(at.x, top, at.z);
            go.transform.localScale = firstScale;
            go.AddComponent<MeshFilter>().sharedMesh = spriteQuad;
            go.AddComponent<MeshRenderer>().sharedMaterial = first;
            var sv = go.AddComponent<SpriteViews>();
            sv.InitOriginal(mats, scales, facing, views, twoLayer, go.transform.localPosition, new Vector3(from.x, top, from.z),
                            sl.TowardsCamera * cellSize, sl.EmptyViewShowsNothing);
            return sv;
        }


        /// <summary>Gives an item lying in the level its sprite. False if its type has no drawable shape.</summary>
        bool ItemSprite(WorldItem it)
        {
            if (spriteCache == null || init == null || itemTypes == null || spritesParent == null) return false;
            var type = itemTypes[it.Type];
            if (OriginalSprites)
            {
                // An item loaded with the level faces y+1 (load.c sets its facing to 0); with the simulation a thrown item
                // keeps the facing of its flight, landed or not (view_pick_sprite_frame), and in flight it is also lifted.
                int facing = 0, lift = 0;
                var here = Simulated ? shownLevelState : null;
                if (here != null && it.Index >= 0 && it.Index < here.FloorItems.Count)
                {
                    var o = here.FloorItems[it.Index];
                    facing = o.Face;
                    if (o.Flying) lift = SpriteFrames.LayerLift(Sprites.CanvasHeight, SpriteFrames.FlyingItemCut);
                }
                var sv = type == null ? null : PlaceOriginal($"Item {it.Type} {type.Name}", (f, p) => SpriteFrames.ItemPicture(type, init.ItemShapeBase, p),
                                                             1, type.Views, facing, false, it.Position, it.Position, lift);
                if (sv == null) return false;
                it.Sprite = sv.gameObject;
                return true;
            }
            int entry = type == null ? -1 : init.ItemShapeBase + type.ShapeBase;
            if (!spriteCache.IsDrawn(entry)) return false;
            it.Sprite = PlaceSprite($"Item {it.Type} {type.Name}", entry, it.Position,
                                    (ItemFloorRow + 1) * rowHeight / WallTexels);
            return true;
        }

        /// <summary>
        /// NOT FROM DATA: drops inventory entry <paramref name="index"/> half a cell in front of the player,
        /// or at their feet if that spot is in a wall. Returns false if there is no such entry.
        /// </summary>
        public bool DropItem(int index)
        {
            if (Simulated || play == null || player == null) return false;
            var p = player.transform.position / cellSize;
            var f = player.transform.forward;
            var at = new Vector2(p.x, p.z) + new Vector2(f.x, f.z).normalized * 0.5f;
            if (play.Blocks(new Vector2Int(Mathf.FloorToInt(at.x), Mathf.FloorToInt(at.y)))) at = new Vector2(p.x, p.z);
            return play.Drop(index, at) != null;
        }

        /// <summary>
        /// INFERRED from data, not in docs: an object type's height offset (INIT, +8) is how many rows its
        /// shape is lowered, negated. The 163 types with -64 have shapes ending on row 127 (2,694 of their
        /// spawns), which -64 puts on the floor (row 191); the 20 with 0 end on row 191 already. The value 191
        /// (17 types, shapes starting at row 0) is taken as "hangs from the ceiling". With the simulation
        /// the game's own rule stands instead (DrawTables.RaiseOf).
        /// </summary>
        const int ObjectHangsFromCeiling = 191;

        /// <summary>What <see cref="BuildSprites"/> drew in the current level (for tests and the summary).</summary>
        public string SpriteStats { get; private set; } = "";
        public int SpritesMissing { get; private set; }

        /// <summary>
        /// <see cref="BuildSprites"/> with the original's rules (SpriteLayout, Views = Original): every NPC, object and item
        /// at its spawn with the view per number of views, standing on the layout's foot height. NPCs that neither walk
        /// nor flutter play their idle animation and objects step through their frames (when the layout animates); walkers
        /// and the bats, rats and crows stand still on frame 0. Objects 2-31 take their group's view, two-layer objects
        /// get their upper layer. Items lie as the type the layout replaces them with. Visual only, plus blockers.
        /// </summary>
        void BuildSpritesOriginal(List<string> missing)
        {
            var sl = Sprites;
            bool cards = Simulated && FigureCards.HaveHeights(host.State);   // the fixtures and items are cards of FigureCards; here only what they block
            int items = 0, objects = 0, npcs = 0, noBody = 0;
            if (itemTypes != null && !cards)
                foreach (var it in Items)
                {
                    if (it.Taken) continue;
                    it.Type = SpriteFrames.FloorItemType(it.Type, sl);   // as the level loads it (load.c); idempotent
                    if (!ItemSprite(it)) { missing.Add($"item {it.Type}"); continue; }
                    items++;
                }

            var objectTypes = Objects.Select(o => o.Type).ToArray();
            SpriteFrames.ObjectGroups(objectTypes, out int[] positionFrom, out int[] facingFrom, Numbers.Groups);
            int lift = SpriteFrames.LayerLift(sl.CanvasHeight, SpriteFrames.UpperLayerCut);
            for (int i = 0; i < Objects.Count; i++)
            {
                var o = Objects[i];
                var type = o.Type >= 0 && o.Type < init.ObjectTypes.Length ? init.ObjectTypes[o.Type] : null;
                if (type == null) { missing.Add($"object {o.Type}"); continue; }
                if (cards) { Block(o, type); objects++; continue; }
                int typeFrames = sl.Animate ? Math.Max(1, type.Frames) : 1;
                // The original draws a fixture's state frame whatever its type's count (view_collect_fixtures): a secret
                // door, type 0x54 with one frame, shows frame 1 once trigger operation 0 opens it, so both are loaded.
                int frames = Math.Max(typeFrames, o.Frame + 1);
                if (o.Type == Numbers.SecretDoorFixture) frames = Math.Max(frames, 2);
                bool twoLayer = sl.IsTwoLayer(o.Type);
                int facing = Objects[facingFrom[i]].Facing;
                var viewFrom = Objects[positionFrom[i]].Position;
                var sv = PlaceOriginal($"Object {o.Type}", (f, p) => SpriteFrames.ObjectPicture(type, init.ObjectShapeBase, f, p),
                                       frames, type.Views, facing, twoLayer, o.Position, viewFrom, 0);
                if (sv == null) { missing.Add($"object {o.Type}"); continue; }
                o.Sprite = sv.gameObject;
                sv.FollowState(WorldClicks.SightFixture, o.Index);
                sv.ShowFrame(o.Frame);
                // With the simulation a sprite with more than one picture follows the state's frame (StepSpriteAnimation),
                // also the secret door, whose frame no rebuild looks at.
                if (typeFrames > 1) { sv.AnimateObject(o.Type, type, sl); animatedSprites.Add(sv); }
                else if (Simulated && frames > 1) animatedSprites.Add(sv);
                if (twoLayer)
                {
                    var upper = PlaceOriginal($"Object {o.Type} upper layer",
                                              (f, p) => SpriteFrames.ObjectPicture(type, init.ObjectShapeBase, f, p, upperLayer: true),
                                              frames, type.Views, facing, twoLayer, o.Position, viewFrom, lift);
                    upper?.FollowState(WorldClicks.SightFixture, o.Index);
                    upper?.ShowFrame(o.Frame);
                    if (upper != null && typeFrames > 1) { upper.AnimateObject(o.Type, type, sl); animatedSprites.Add(upper); }
                    else if (upper != null && Simulated && frames > 1) animatedSprites.Add(upper);
                }
                Block(o, type);
                objects++;
            }

            // The original tests the party's point against a square of the type's half side (move_fixture_blocks);
            // 1 or less blocks nothing. A layout without that field keeps the drawn width.
            void Block(WorldObject o, ObjectType type)
            {
                if (type.BlockRadius > 1) AddBlocker($"Object {o.Type}", o.Position, type.BlockRadius / NpcRadiusUnit * cellSize);
                else if (type.BlockRadius < 0) AddBlocker($"Object {o.Type}", o.Position, ObjectRadius(init.ObjectShapeBase + type.ShapeBase, type.Views));
            }

            if (npcTypes != null)
                foreach (var n in Npcs)
                {
                    var type = npcTypes[n.Type];
                    if (type == null) { missing.Add($"npc {n.Type}"); continue; }
                    if (type.Views == 0 || type.Radius == 0) { noBody++; continue; }   // as for M: script characters
                    bool animated = sl.Animate && SpriteFrames.Classify(type) == IdleKind.Animated;
                    int frames = !animated ? 1 : type.Sequence != null ? Math.Min(type.Frames, type.Sequence.Length) : type.Frames;
                    string carried = n.Carried.Count > 0 ? $" carrying {string.Join(", ", n.Carried)}" : "";
                    var sv = PlaceOriginal($"NPC {n.Type} {type.Name}{carried}", (f, p) => SpriteFrames.NpcPicture(type, init.NpcShapeBase, f, p),
                                           frames, type.Views, n.Facing, false, n.Position, n.Position, 0);
                    if (sv == null) { missing.Add($"npc {n.Type}"); continue; }
                    n.Sprite = sv.gameObject;
                    sv.FollowState(WorldClicks.SightFigure, n.Index);
                    if (frames > 1) { sv.AnimateNpc(type); animatedSprites.Add(sv); }
                    // Radius 1 (bats, rats, crows) blocks nothing here, like an object's block size of 1 or less.
                    if (type.Radius > 1) AddBlocker($"NPC {n.Type}", n.Position, type.Radius / NpcRadiusUnit * cellSize);
                    npcs++;
                }
            SpritesMissing = missing.Count;
            SpriteStats = $"sprites: {items} items, {objects} objects, {npcs} NPCs ({noBody} with no body); " +
                          $"animated {animatedSprites.Count}; missing shapes {missing.Count}; blockers {blockersParent.transform.childCount}";
            if (missing.Count > 0)
                Debug.LogWarning($"[WALK] level {currentLevel}: no drawable shape for {string.Join(", ", missing.Distinct())}");
        }

        /// <summary>
        /// Items, objects and NPCs, as sprites that turn to face the camera: shape view 0 (frame 0) from RES3,
        /// one texel per wall texel, the canvas centred on the spawn position. Vertical placement: items stand
        /// on <see cref="ItemFloorRow"/>, objects follow their type's height offset
        /// (<see cref="ObjectHangsFromCeiling"/>), NPCs stand on row 191 (documented). Visual only.
        /// With the original's rules (the profile's SpriteLayout) see <see cref="BuildSpritesOriginal"/>.
        /// </summary>
        void BuildSprites()
        {
            SpriteStats = "";
            SpritesMissing = 0;
            animatedSprites.Clear();
            worldStepClock = 0f;
            if (spriteCache == null || init == null) return;
            if (spriteQuad == null)
            {
                // Unit quad: x -0.5..0.5, y -1..0, so the object's position is the top centre of the canvas.
                spriteQuad = new Mesh { name = "Sprite quad", hideFlags = HideFlags.DontSave };
                spriteQuad.SetVertices(new[] { new Vector3(-0.5f, -1, 0), new Vector3(0.5f, -1, 0),
                                               new Vector3(0.5f, 0, 0), new Vector3(-0.5f, 0, 0) });
                spriteQuad.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
                spriteQuad.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
                spriteQuad.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
                spriteQuad.RecalculateBounds();
            }
            float texH = rowHeight / WallTexels;
            spritesParent = new GameObject("Sprites");
            spritesParent.transform.SetParent(root.transform, false);
            blockersParent = new GameObject("Blockers");
            blockersParent.transform.SetParent(root.transform, false);
            var missing = new List<string>();
            if (Simulated) FillFromState();
            GameObject Place(string name, int entry, Vector2 pos, float topY) => PlaceSprite(name, entry, pos, topY);

            int items = 0, objects = 0, npcs = 0, noBody = 0;
            if (OriginalSprites)
            {
                BuildSpritesOriginal(missing);
                if (Simulated) TakeFigures();
                return;
            }
            if (itemTypes != null)
                foreach (var it in Items)
                {
                    if (it.Taken) continue;
                    if (!ItemSprite(it)) { missing.Add($"item {it.Type}"); continue; }
                    items++;
                }
            foreach (var o in Objects)
            {
                var type = o.Type >= 0 && o.Type < init.ObjectTypes.Length ? init.ObjectTypes[o.Type] : null;
                int entry = type == null ? -1 : init.ObjectShapeBase + type.ShapeBase;
                if (!spriteCache.IsDrawn(entry)) { missing.Add($"object {o.Type}"); continue; }
                float top = type.HeightOffset == ObjectHangsFromCeiling ? meshes.WallHeight
                          : (WallTexels + type.HeightOffset) * texH;
                o.Sprite = Place($"Object {o.Type}", entry, o.Position, top);
                AddViews(o.Sprite, init.ObjectShapeBase + type.ShapeBase, type.Views, o.Facing);
                if (type.HeightOffset != ObjectHangsFromCeiling)
                    AddBlocker($"Object {o.Type}", o.Position, ObjectRadius(init.ObjectShapeBase + type.ShapeBase, type.Views));
                objects++;
            }
            if (npcTypes != null)
                foreach (var n in Npcs)
                {
                    var type = npcTypes[n.Type];
                    if (type == null) { missing.Add($"npc {n.Type}"); continue; }
                    // INFERRED from data, not in docs: NPC types with no views or no collision radius (Drizzt,
                    // Matron Mother, Galeb Duhr, two priestesses) are script characters with no body of their own.
                    if (type.Views == 0 || type.Radius == 0) { noBody++; continue; }
                    // View 0 of frame 0; if that is an empty stub (Spider Mage draws only views 2-4), the first
                    // drawn view of frame 0.
                    int entry = -1;
                    for (int v = 0; v < Math.Max(1, type.Views) && entry < 0; v++)
                        if (spriteCache.IsDrawn(init.NpcShapeBase + type.ShapeBase + v)) entry = init.NpcShapeBase + type.ShapeBase + v;
                    if (entry < 0) { missing.Add($"npc {n.Type}"); continue; }
                    string carried = n.Carried.Count > 0 ? $" carrying {string.Join(", ", n.Carried)}" : "";
                    n.Sprite = Place($"NPC {n.Type} {type.Name}{carried}", entry, n.Position, WallTexels * texH);
                    AddViews(n.Sprite, init.NpcShapeBase + type.ShapeBase, type.Views, n.Facing);
                    AddBlocker($"NPC {n.Type}", n.Position, type.Radius / NpcRadiusUnit * cellSize);
                    npcs++;
                }
            SpritesMissing = missing.Count;
            SpriteStats = $"sprites: {items} items, {objects} objects, {npcs} NPCs ({noBody} with no body); missing shapes {missing.Count}; blockers {blockersParent.transform.childCount}";
            if (missing.Count > 0)
                Debug.LogWarning($"[WALK] level {currentLevel}: no drawable shape for {string.Join(", ", missing.Distinct())}");
        }

        /// <summary>Switch and lock pictures on their wall faces (textured mode only).</summary>
        void BuildOverlays(LevelGeometrySettings settings)
        {
            if (overlayMesh != null) Destroy(overlayMesh);
            overlayMesh = null;
            overlays = new List<WallOverlay>();
            overlaysSkipped.Clear();
            if (!(textured && levelTextures != null)) return;
            overlays = WallOverlays.Find(parsedLevel, levelTextures, doorCells, overlaysSkipped);
            var part = LevelGeometryBuilder.BuildOverlays(parsedLevel, settings, overlays);
            overlayMesh = part.Mesh;
            Part("Overlays", part, collide: false);
            BuildDecals(settings);
        }

        /// <summary>RES4 entry the decal pictures count from (INIT entry of the level layout's decal rule); read once.</summary>
        int decalTextureBase = int.MinValue;
        /// <summary>Floor and ceiling pictures drawn in the current level.</summary>
        public int DecalCount { get; private set; }
        GameObject decalPart;

        /// <summary>
        /// Floor and ceiling pictures of the level layout's decal rule (Simulation.Decals), textured mode only. The mesh
        /// goes with the door meshes, which every rebuild and OnDestroy free.
        /// </summary>
        void BuildDecals(LevelGeometrySettings settings)
        {
            DecalCount = 0;
            var rule = parsedLevel.Layout.Decals;
            if (rule == null) return;
            if (decalTextureBase == int.MinValue)
            {
                string initPath = DataPaths.Resolve(game, "INIT", localFolderOverride, out string error);
                decalTextureBase = initPath != null ? Decals.TextureBase(System.IO.File.ReadAllBytes(initPath), rule.TextureBaseInitEntry) : -1;
                if (decalTextureBase < 0) Debug.LogWarning($"[WALK] no decal pictures: INIT entry {rule.TextureBaseInitEntry} not readable {error}");
            }
            if (decalTextureBase < 0) return;
            var decals = Decals.Find(Simulated ? shownLevelState.Objects : new CellObjects(parsedLevel), rule, decalTextureBase);
            // The floor's and the ceiling's pictures apart, so the options Floors and Ceiling can take either from the eye
            // (ApplyViewOptions); the ceiling's part is a child of the floor's, which MoveDecalsTowardsCamera moves.
            var part = LevelGeometryBuilder.BuildDecals(parsedLevel, settings, levelTextures, decals.FindAll(d => !d.Ceiling));
            doorMeshes.Add(part.Mesh);
            decalPart = Part("Decals", part, collide: false);
            var ceilingPart = LevelGeometryBuilder.BuildDecals(parsedLevel, settings, levelTextures, decals.FindAll(d => d.Ceiling));
            doorMeshes.Add(ceilingPart.Mesh);
            ceilingDecalPart = Part("Ceiling decals", ceilingPart, collide: false);
            ceilingDecalPart.transform.SetParent(decalPart.transform, false);
            DecalCount = decals.Count;
        }

        /// <summary>The ceiling's decals, a child of <see cref="decalPart"/> (the floor's).</summary>
        GameObject ceilingDecalPart;

        /// <summary>Faces that draw nothing in the current level, under the level layout's EmptyFaces rule (S; none in M, P).</summary>
        public int EmptyFaceCount { get; private set; }

        /// <summary>
        /// Unity's default far clip plane, which the eye camera keeps (FirstPersonController sets only the near plane).
        /// Used for the horizon planes when the level is built before the player exists.
        /// </summary>
        const float DefaultFarClip = 1000f;

        /// <summary>
        /// Faces that draw nothing under the level layout's EmptyFaces rule (Simulation.EmptyFaces), textured mode only:
        /// open ground to the horizon (LevelGeometryBuilder.BuildHorizon, reaching the eye camera's far clip plane past
        /// every map edge) and an invisible blocker on each face, a collider without a renderer. The meshes go with the
        /// door meshes, which every rebuild and OnDestroy free. RebuildWalls runs this again, so a wall set at run time
        /// follows.
        /// </summary>
        void BuildEmptyFaces(LevelGeometrySettings settings)
        {
            EmptyFaceCount = 0;
            if (!(textured && levelTextures != null)) return;
            var cells = new HashSet<(int x, int y)>(doorCells.Select(d => (d.x, d.y)));
            var faces = EmptyFaces.Find(new CellObjects(parsedLevel), levelTextures, cells, parsedLevel.Layout.EmptyFaces);
            if (faces.Count == 0) return;
            float reach = player != null ? player.Eye.farClipPlane : DefaultFarClip;
            var horizon = LevelGeometryBuilder.BuildHorizon(parsedLevel, settings, levelTextures, reach);
            doorMeshes.Add(horizon.Mesh);
            var horizonPart = Part("Horizon", horizon, collide: false);
            if (backdropOn) horizonPart.layer = ViewBackdropView.MapOnlyLayer;   // the picture behind draws floor and sky to the horizon
            var blockers = LevelGeometryBuilder.BuildEmptyFaceBlockers(parsedLevel, settings, levelTextures, faces);
            doorMeshes.Add(blockers.Mesh);
            var go = new GameObject("EmptyFaceBlockers");
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshCollider>().sharedMesh = blockers.Mesh;
            EmptyFaceCount = faces.Count;
        }

        /// <summary>
        /// The pictures 1 to 4 of one half of a door that changes its picture, the wall set's from <paramref name="from"/> + 1
        /// on, themselves whatever the walls' animation shows for them (0x492b4 takes the numbers, not a wall type's).
        /// </summary>
        Material[] DoorPictures(int from)
        {
            var m = new Material[Door.Pictures];
            for (int n = 1; n <= m.Length; n++) m[n - 1] = textureCache.Still(levelTextures.WallSetStart + from + n);
            return m;
        }

        /// <summary>
        /// One moving piece per door cell. A rebuild keeps each door's open/closed state.
        /// Split-sideways doors (S): every leaf cell gets its leaf; a door gets two halves that its Door slides apart,
        /// a fixed leaf one static piece that blocks unless passable (a teleporter leaf blocks, so walking into it
        /// takes the exit). The phase lives in the door record, so it survives rebuilds and level changes by itself.
        /// </summary>
        void BuildDoors(LevelGeometrySettings settings)
        {
            if (parsedLevel.Layout.Doors == DoorStyle.SplitSideways && Simulated)
            {
                var objectsHere = shownLevelState.Objects;
                var tex = textured ? levelTextures : null;
                GameObject Piece(string name, MeshPart part, Transform parent)
                {
                    doorMeshes.Add(part.Mesh);
                    var g = new GameObject(name);
                    g.transform.SetParent(parent, false);
                    g.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                    g.AddComponent<MeshRenderer>().sharedMaterials = part.Keys.Select(textureCache.Material).ToArray();
                    return g;
                }
                foreach (var c in doorCells)
                {
                    var kind = DoorLeaves.KindAt(objectsHere, c.x, c.y);
                    if (kind == LeafKind.Door)
                    {
                        var go = new GameObject($"Door ({c.x}, {c.y})");
                        go.transform.SetParent(root.transform, false);
                        var low = Piece("Low half", LevelGeometryBuilder.BuildLeaf(parsedLevel, settings, tex, c.x, c.y, LevelGeometryBuilder.LeafPart.LowHalf), go.transform);
                        var high = Piece("High half", LevelGeometryBuilder.BuildLeaf(parsedLevel, settings, tex, c.x, c.y, LevelGeometryBuilder.LeafPart.HighHalf), go.transform);
                        var axis = DoorLeaves.Axis(parsedLevel, c.x, c.y);
                        LevelGeometryBuilder.LeafEnds(c.x, c.y, cellSize, axis == LeafAxis.PassageY ? LeafAxis.PassageY : LeafAxis.PassageX,
                                                      out var a, out var b, out _);
                        var door = go.AddComponent<Door>();
                        door.Init(c, cellSize, meshes.WallHeight);
                        door.InitSplit(objectsHere.DoorAt(c.x, c.y), low.transform, high.transform, b - a);
                        if (tex != null && tex.At(c.x, c.y).Header.WallSet == parsedLevel.Layout.PictureDoorsWallSet)
                            door.InitPictures(DoorPictures(parsedLevel.Layout.PictureDoorLow), DoorPictures(parsedLevel.Layout.PictureDoorHigh));
                    }
                    else
                    {
                        var go = Piece($"Leaf ({c.x}, {c.y}) {kind}", LevelGeometryBuilder.BuildLeaf(parsedLevel, settings, tex, c.x, c.y, LevelGeometryBuilder.LeafPart.Whole), root.transform);
                        if (kind != LeafKind.FixedPassable)
                        {
                            // As thin as the leaf: a figure that stands before it in its cell can be clicked. Walking is the simulation's.
                            var leaf = go.GetComponent<MeshFilter>().sharedMesh.bounds;
                            var box = go.AddComponent<BoxCollider>();
                            box.center = leaf.center;
                            box.size = Vector3.Max(leaf.size, Vector3.one * 0.02f);
                        }
                    }
                }
                return;
            }
            var was = new Dictionary<Vector2Int, bool>(play.SavedDoorStates);
            foreach (var kv in play.Doors) if (kv.Value != null) was[kv.Key] = kv.Value.WantsOpen;
            play.ClearDoors();
            foreach (var c in doorCells)
            {
                var part = LevelGeometryBuilder.BuildDoor(parsedLevel, settings, textured ? levelTextures : null, c.x, c.y, doorCells);
                doorMeshes.Add(part.Mesh);
                var go = new GameObject($"Door ({c.x}, {c.y})");
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = part.Keys.Select(textureCache.Material).ToArray();
                var door = go.AddComponent<Door>();
                door.Init(c, cellSize, meshes.WallHeight);
                var cc = c;
                door.Occupied = () => playerCell == cc;
                if (was.TryGetValue(c, out bool open) && open) { door.SetOpen(true); door.Finish(); }
                play.AddDoor(door);
            }
        }

        GameObject Part(string name, MeshPart part, bool collide)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = part.Keys.Select(textureCache.Material).ToArray();
            if (collide && part.Mesh.vertexCount > 0) go.AddComponent<MeshCollider>().sharedMesh = part.Mesh;
            return go;
        }

        bool wallsChanged;

        /// <summary>
        /// A trigger list changed wall types ("set wall"), or a switch flipped and its faces show another texture (S):
        /// rebuild the level's geometry from the changed cells.
        /// The whole level is rebuilt (doors keep their state, taken items stay taken); a cell that became open
        /// loses its door. Public so tests can apply it straight away.
        /// </summary>
        public void RebuildWalls()
        {
            wallsChanged = false;
            doorCells = Simulated ? SimulationDoorCells() : LevelPlay.DoorCells(parsedLevel);
            Build();
            if (!Simulated && !parsedLevel.At(playerCell.x, playerCell.y).IsOpen)
                Debug.LogWarning($"[WALK] level {currentLevel}: a wall was set on the player's cell ({playerCell.x}, {playerCell.y})");
        }

        void Rebuild()
        {
            // Keep the player at the same place in grid units.
            Vector3 p = player.transform.position;
            float oldCell = builtCell;
            Build();
            ConfigurePlayer();
            player.Teleport(new Vector3(p.x / oldCell * cellSize, 0.05f, p.z / oldCell * cellSize),
                            player.transform.eulerAngles.y);
            ClearOfBlockers();
            Debug.Log($"[WALK] rebuilt: {(IsTextured ? "textured" : "debug colours")}, cell {cellSize} m, " +
                      $"row height {rowHeight} m x {meshes.Rows} row(s)");
        }

        /// <summary>
        /// NOT FROM DATA: if the player arrives inside an object or NPC (an exit landing on a monster's spawn,
        /// or our own start cell on a chair), moves them to the nearest clear spot in the same cell.
        /// </summary>
        void ClearOfBlockers()
        {
            if (player == null || root == null || blockersParent == null || blockersParent.transform.childCount == 0) return;
            Physics.SyncTransforms();
            var cc = player.GetComponent<CharacterController>();
            bool Free(Vector3 feet)
            {
                var hits = Physics.OverlapCapsule(feet + Vector3.up * (cc.radius + 0.1f), feet + Vector3.up * (cc.height - cc.radius), cc.radius);
                foreach (var h in hits)
                    if (h.transform.IsChildOf(root.transform)) return false;   // ignores a level still being destroyed
                return true;
            }
            Vector3 start = player.transform.position;
            if (Free(start)) return;
            var cell = WorldToCell(start);
            float step = cellSize * 0.05f;
            for (int ring = 1; ring <= 10; ring++)
                for (int a = 0; a < 16; a++)
                {
                    float ang = a * Mathf.PI / 8f;
                    var at = start + new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * (ring * step);
                    if (WorldToCell(at) != cell || !Free(at)) continue;
                    player.Teleport(at, player.transform.eulerAngles.y);
                    Physics.SyncTransforms();
                    return;
                }
            Debug.LogWarning($"[WALK] level {currentLevel}: the player is inside an object or NPC in cell {cell} with no clear spot in the cell");
        }

        // ---- player and cameras ----

        void CreatePlayer(Vector2Int cell, float yaw)
        {
            var go = new GameObject("Player");
            go.AddComponent<CharacterController>();
            player = go.AddComponent<FirstPersonController>();
            ConfigurePlayer();
            player.Eye.clearFlags = CameraClearFlags.SolidColor;
            player.Eye.backgroundColor = DebugPalette.Background;
            player.Teleport(CellCentre(cell) + Vector3.up * 0.05f, yaw);   // yaw 0 = facing +Z = towards y+1
            player.Moved += OnPlayerMoved;
            player.Hit += OnPlayerHit;
        }

        void ConfigurePlayer()
        {
            // Sized from one row so two-row levels don't make a giant player.
            float height = rowHeight * 0.8f;
            float radius = rowHeight / 6f;   // 0.5 m at the default row height, whatever the cell width
            player.Configure(height, radius, EyeLocalPosition());
            player.Eye.fieldOfView = verticalFov;
            ApplyProjection();
        }

        void PlaceTopDownCamera()
        {
            if (topDown == null)
            {
                var go = new GameObject("TopDownCamera");
                go.transform.SetParent(transform, false);
                topDown = go.AddComponent<Camera>();
                topDown.orthographic = true;
                topDown.clearFlags = CameraClearFlags.SolidColor;
                topDown.backgroundColor = DebugPalette.Background;
                topDown.enabled = false;
            }
            float w = parsedLevel.Width * cellSize, h = parsedLevel.Height * cellSize, top = meshes.WallHeight;
            float aspect = topDown.aspect > 0 ? topDown.aspect : 16f / 9f;
            topDown.orthographicSize = Mathf.Max(h / 2f, w / 2f / aspect) * 1.05f;
            topDown.nearClipPlane = 0.1f;
            topDown.farClipPlane = top * 4f + 10f;
            // Looking straight down with +Z (y+1) at the top of the screen and x to the right: the true view
            // from above, which is the ASCII map (y going down) flipped vertically.
            topDown.transform.SetPositionAndRotation(new Vector3(w / 2f, top * 2f + 5f, h / 2f),
                                                     Quaternion.Euler(90f, 0f, 0f));
        }

        void SetTopDown(bool on)
        {
            topDown.enabled = on;
            player.Eye.enabled = !on;   // and with the eye the player's input (FirstPersonController.InputEnabled)
            if (on) PlaceTopDownCamera();   // refit to the current window aspect
        }

        /// <summary>
        /// Logs the error and tells the player, whose key or click then leaves the game (back to the game list, GameStart.Leave);
        /// a plain camera, so a failed load never leaves the Game view camera-less.
        /// </summary>
        void Fail(string message)
        {
            Debug.LogError($"[WALK] {message}");
            var cam = new GameObject("FallbackCamera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = DebugPalette.Background;
            if (GetComponent<OnScreenLog>() == null) gameObject.AddComponent<OnScreenLog>();   // it draws the notice
            OnScreenLog.Announce($"{Profile.Title} can't start.\n{message}", "to leave the game", () => GameStart.Leave(1));
        }

        // ---- play ----

        void OnPlayerMoved()
        {
            if (play == null) return;
            var c = WorldToCell(player.transform.position);
            if (c != playerCell)
            {
                var from = playerCell;
                playerCell = c;
                play.LeaveCell(from);
                play.EnterCell(c);
            }
            if (pendingExit.HasValue)
            {
                var t = pendingExit.Value;
                pendingExit = null;
                TakeExit(t);
            }
        }

        void OnPlayerHit(ControllerColliderHit h)
        {
            if (play == null || Mathf.Abs(h.normal.y) > 0.5f) return;   // floor or ceiling
            if (blockersParent != null && h.collider.transform.parent == blockersParent.transform) return;   // object or NPC
            var c = WorldToCell(h.point - h.normal * 0.05f);
            if (c != playerCell) play.Bump(c);
        }

        /// <summary>
        /// Takes an exit to its level and cell. The exit's turn (0x08 high byte, steps of 45 degrees) is added to
        /// the heading you walk in with, the way the game adds it to its angle (<see cref="Facing.TurnYaw"/>): in S
        /// counterclockwise like its angle (revenloft-re party_teleport). M: INFERRED from data, NOT verified:
        /// clockwise (turn 0 keeps the heading: every turn-0 link, such as the inn door and the 18/21 edges, then has
        /// you facing on into the new level). Turns 0 and 4 don't depend on the direction; turns 2, 6 and 7 (six
        /// exits in M) do.
        /// </summary>
        void TakeExit(ExitTarget t)
        {
            if (t.Level == LevelPlay.WorldMapLevel)
            {
                Debug.Log("[PLAY] exit to the world map (level 99): not implemented; staying here");
                screenLog.Add("exit to the world map (level 99): not implemented");
                return;
            }
            if (t.Level < 0 || t.Level >= levelsFile.Count)
            {
                Debug.LogWarning($"[PLAY] exit to level {t.Level}: LEVELS.DAT has {levelsFile.Count} levels; staying here");
                return;
            }
            float yaw = Facing.TurnYaw(player.transform.eulerAngles.y, t.Turn, Profile.AnglesClockwise);
            LoadLevel(t.Level, t.Cell, yaw);
        }

        /// <summary>How far the hand cursor reaches, in cells from the player (horizontal). NOT FROM DATA.</summary>
        public const float HandReach = 1.5f;

        /// <summary>
        /// What the mouse <paramref name="ray"/> points at within <see cref="HandReach"/>: the nearest item lying in
        /// the level (its sprite), or a wall face with a switch, lock or examine spot. A wall in front of an item
        /// hides it. Returns false if neither.
        /// </summary>
        public bool HandTarget(Ray ray, out WorldItem item, out Vector2Int cell, out int face)
        {
            item = null; cell = default; face = -1;
            if (play == null || player == null) return false;
            float reach = HandReach * cellSize;
            float wallDist = float.MaxValue;
            bool wallHit = false;
            foreach (var h in Physics.RaycastAll(ray, reach * 2f).OrderBy(h => h.distance))
            {
                if (blockersParent != null && h.collider.transform.IsChildOf(blockersParent.transform)) continue;   // not objects
                if (h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                wallDist = h.distance;
                if (Mathf.Abs(h.normal.y) <= 0.5f && HorizontalDistance(h.point) <= reach)
                {
                    cell = WorldToCell(h.point - h.normal * 0.05f);
                    face = LevelTextures.FaceTowards(Mathf.RoundToInt(h.normal.x), Mathf.RoundToInt(h.normal.z));
                    wallHit = play.CanUse(cell, face);
                }
                break;
            }
            float best = float.MaxValue;
            foreach (var it in play.Items)
            {
                if (it.Taken || it.Sprite == null) continue;
                if (!SpriteHit(it.Sprite.transform, ray, out float d) || d > wallDist || d >= best) continue;
                if (HorizontalDistance(it.Sprite.transform.position) > reach) continue;
                best = d;
                item = it;
            }
            if (item != null) return true;
            if (!wallHit) { face = -1; return false; }
            return true;
        }

        /// <summary>
        /// Whether <paramref name="ray"/> meets a drawn (not transparent) pixel of a sprite card. A sprite that shows
        /// nothing (inactive, or its renderer off: the original draws nothing from this side) takes no click, as the
        /// original makes click boxes only for what it draws.
        /// </summary>
        static bool SpriteHit(Transform t, Ray ray, out float dist)
        {
            dist = 0;
            var renderer = t.GetComponent<Renderer>();
            if (!t.gameObject.activeInHierarchy || renderer == null || !renderer.enabled) return false;
            var plane = new Plane(t.forward, t.position);
            if (!plane.Raycast(ray, out dist)) return false;
            var local = t.InverseTransformPoint(ray.GetPoint(dist));   // the quad is x -0.5..0.5, y -1..0
            float u = local.x + 0.5f, v = local.y + 1f;
            if (u < 0 || u > 1 || v < 0 || v > 1) return false;
            var tex = renderer.sharedMaterial?.mainTexture as Texture2D;
            if (tex == null || !tex.isReadable) return true;
            return tex.GetPixel((int)(u * tex.width), (int)(v * tex.height)).a > 0.1f;
        }

        float HorizontalDistance(Vector3 p)
        {
            var d = p - player.transform.position;
            d.y = 0;
            return d.magnitude;
        }

        /// <summary>The hand cursor clicked along <paramref name="ray"/>: picks up the item or uses the wall it points at.</summary>
        public bool HandClick(Ray ray)
        {
            if (!HandTarget(ray, out var item, out var cell, out int face)) return false;
            if (item != null) return play.Take(item);
            return play.Use(cell, face);
        }

        /// <summary>Uses the wall face the player looks at, if it is within reach (E).</summary>
        public bool UseFacing()
        {
            if (play == null) return false;
            // A wall in reach first (switches, locks, examine spots), then an item in front of the player.
            var eye = player.Eye.transform;
            string wall = null;
            float behind = -eye.localPosition.z;   // the reach counts from the party, not from an eye behind it
            // The eye behind the party sees the player's own capsule first: skip it, as HandTarget does.
            var hits = Physics.RaycastAll(eye.position, eye.forward, cellSize * 1.25f + behind)
                              .Where(h => h.collider.GetComponentInParent<FirstPersonController>() == null)
                              .OrderBy(h => h.distance).Take(1).ToArray();
            if (hits.Length == 1 && Mathf.Abs(hits[0].normal.y) <= 0.5f)
            {
                var hit = hits[0];
                var c = WorldToCell(hit.point - hit.normal * 0.05f);
                int face = LevelTextures.FaceTowards(Mathf.RoundToInt(hit.normal.x), Mathf.RoundToInt(hit.normal.z));
                if (play.Use(c, face)) return true;
                wall = $"wall ({c.x}, {c.y}) face {face}";
            }
            var p = player.transform.position / cellSize;
            var f = player.transform.forward;
            if (play.PickUp(new Vector2(p.x, p.z), new Vector2(f.x, f.z), ItemReach) != null) return true;
            Debug.Log($"[PLAY] nothing to use{(wall != null ? " on " + wall : "")}");
            screenLog.Add("nothing to use here");
            return false;
        }

        // ---- helpers ----

        public Vector2Int WorldToCell(Vector3 p) =>
            new Vector2Int(Mathf.FloorToInt(p.x / cellSize), Mathf.FloorToInt(p.z / cellSize));

        static Vector2Int NearestOpen(Level lv, Vector2Int c)
        {
            var best = PickSpawn(lv);
            int bestD = int.MaxValue;
            for (int y = 0; y < lv.Height; y++)
            for (int x = 0; x < lv.Width; x++)
            {
                if (!lv.At(x, y).IsOpen) continue;
                int d = (x - c.x) * (x - c.x) + (y - c.y) * (y - c.y);
                if (d < bestD) { bestD = d; best = new Vector2Int(x, y); }
            }
            return best;
        }

        Vector3 CellCentre(Vector2Int c) => LevelGeometryBuilder.GridToWorld(c.x + 0.5f, c.y + 0.5f, cellSize);

        bool InMap(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < parsedLevel.Width && c.y < parsedLevel.Height;

        /// <summary>The open cell with the most open neighbours, nearest the middle of the map on ties.</summary>
        public static Vector2Int PickSpawn(Level lv)
        {
            var best = new Vector2Int(-1, -1);
            int bestOpen = -1;
            float bestDist = float.MaxValue;
            float cx = (lv.Width - 1) / 2f, cy = (lv.Height - 1) / 2f;
            for (int y = 0; y < lv.Height; y++)
            for (int x = 0; x < lv.Width; x++)
            {
                if (!lv.At(x, y).IsOpen) continue;
                int open = 0;
                if (x > 0 && lv.At(x - 1, y).IsOpen) open++;
                if (x + 1 < lv.Width && lv.At(x + 1, y).IsOpen) open++;
                if (y > 0 && lv.At(x, y - 1).IsOpen) open++;
                if (y + 1 < lv.Height && lv.At(x, y + 1).IsOpen) open++;
                float d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                if (open > bestOpen || (open == bestOpen && d < bestDist))
                {
                    best = new Vector2Int(x, y); bestOpen = open; bestDist = d;
                }
            }
            return best;
        }

        void LogSummary(Vector2Int spawn)
        {
            var h = parsedLevel.Header;
            var sb = new StringBuilder();
            sb.Append($"[WALK] level {currentLevel}: {parsedLevel.Width}x{parsedLevel.Height}, cell {cellSize:0.###} m, " +
                      $"row height {rowHeight} m x {meshes.Rows} row(s), texel aspect {TexelAspect:0.###} = walls {meshes.WallHeight} m\n");
            sb.Append($"  open cells {meshes.OpenCells} (floor + ceiling quads), wall cells {meshes.WallCells}, " +
                      $"wall faces {meshes.WallFaces} (of them map edge {meshes.EdgeFaces}), vanishing walls {meshes.VanishingCells}\n");
            if (IsTextured)
            {
                bool sky = LevelTextures.HasSky(h);
                string floorAndCeiling;
                if (levelTextures.PlainFloorAndCeiling && backdropOn)
                    floorAndCeiling = $"texture tables, palette {paletteSet}; floor and ceiling in the picture behind the view " +
                                      $"(RES4 {backdropTextureBase} + floor {h.FloorTexture}, " +
                                      $"{(!sky ? $"ceiling {h.CeilingTexture}" : h.CeilingColour == Profile.View.SkyColourCeiling ? "sky colour" : $"sky set {h.Sky} from {Profile.View.SkyPictures}")}, " +
                                      "row shading as the original); " +
                                      $"upper band {levelTextures.BandTexels} texels; ";
                else if (levelTextures.PlainFloorAndCeiling)
                    floorAndCeiling = $"texture tables, palette {paletteSet}; floor colour {h.FloorColour}, ceiling " +
                                      $"{(sky ? $"sky {h.Sky} (none drawn)" : $"colour {h.CeilingColour}")} (flat: no picture behind the view); " +
                                      $"upper band {levelTextures.BandTexels} texels; ";
                else
                {
                    string ceil = sky ? "sky (none drawn)" : $"tile {h.CeilingTile} -> RES4 {levelTextures.TileEntry(h.CeilingTile)}";
                    floorAndCeiling = $"wall set {h.WallSet}, palette {paletteSet}; floor tile {h.FloorTile} -> RES4 " +
                                      $"{levelTextures.TileEntry(h.FloorTile)}, ceiling {ceil} (tile axes match DOSBox; mirror/180 unknown); ";
                }
                sb.Append($"  textured: {floorAndCeiling}" +
                          $"wall textures {meshes.Walls.Keys.Count(k => k >= 0)} (masked {meshes.Walls.Keys.Count(textureCache.IsMasked)}, " +
                          $"{meshes.MaskedWallCells} masked wall cells get floor + ceiling); " +
                          $"placeholder quads {meshes.PlaceholderQuads}\n");
                sb.Append($"  wall overlays (switch and lock pictures, door frames) {overlays.Count}, skipped {overlaysSkipped.Count}" +
                          (overlaysSkipped.Count > 0 ? ": " + string.Join("; ", overlaysSkipped.Take(4)) + (overlaysSkipped.Count > 4 ? "; ..." : "") : "") + "\n");
            }
            else
                sb.Append($"  debug colours; ceiling: {(LevelTextures.HasSky(h) ? "sky (grey)" : "tile " + h.CeilingTile)}\n");
            sb.Append($"  spawn cell ({spawn.x}, {spawn.y}); doors {meshes.DoorCells}; items lying {Items.Count} " +
                      $"(carried by NPCs {(Simulated ? 0 : play.CarriedItems)}); inventory {Inventory?.Items.Count ?? 0}\n  {SpriteStats}\n");
            if (Simulated)
                sb.Append("  controls: the original's clicks: hold the left button in the view to move or turn (zones), click an item to take it and the view to throw it, " +
                          "a portrait for the inventory (a right click leaves it, Delete drops the held item); the top right button for the menu; " +
                          "arrow keys, W/A/S/D and the keypad move, T, R, B, Q, Space and Shift go to the game as its keys; C and 1-4 click a portrait; " +
                          "M free mouse look, P party panel, H game screen frame, Esc release" +
                          (SystemKeys.DeveloperHelps ? "; in the editor only: L on-screen log, - = texel aspect, Tab top-down view\n" : "\n"));
            else
                sb.Append("  controls: hold the left button in the view to move or turn (zones), click portraits for the sheet and the top right button for the menu; W/S/up/down move, A/D and left/right strafe, keypad 7/9 turn (keypad like the arrow pad), Shift to run, M free mouse look (dev), E use (wall switches, locks) or pick up an item, I inventory ([ ] select, G drop), L on-screen log, - = texel aspect, 1-4 / C character sheet, P party panel, H game screen frame, O test portrait effect, Tab top-down view, Esc release\n");
            sb.Append("  wall-type legend (map char, index, debug RGB, cells):");
            foreach (var kv in meshes.WallTypeCells)
                sb.Append($"\n    {LevelReport.WallTypeChars[kv.Key]}  {kv.Key,2}  #{DebugPalette.Hex(DebugPalette.WallType(kv.Key))}  {kv.Value}");
            Debug.Log(sb.ToString());
        }
    }
}
