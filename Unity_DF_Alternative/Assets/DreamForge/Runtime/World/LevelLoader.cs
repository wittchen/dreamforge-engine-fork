// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DreamForge.Core;
using DreamForge.Settings;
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

        /// <summary>Whether the HD folder holds any picture, also while none is shown.</summary>
        public bool HasHdPictures => hdOverrides && System.IO.Directory.Exists(HdFolder)
                                     && System.IO.Directory.EnumerateDirectories(HdFolder, "RES*").Any(d => System.IO.Directory.EnumerateFiles(d, "*.png").Any());

        /// <summary>HD overrides of the 2D art (RES0, RES1, RES2, ...): screens, portraits, icons, cursors.</summary>
        public HdArt HdArt
        {
            get
            {
                if (hdArt == null) hdArt = new HdArt(hdOverrides ? HdFolder : null) { OverrideFonts = hdFonts, Originals = Profile.World?.Edition?.OwnPictures(ReadGameFile), Off = NoHd };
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

        /// <summary>The sky pictures every level shows, by palette set (Games.HdSkyArt), read anew from the game's files.</summary>
        internal ArtUses SkyUses() => levelsFile != null ? HdSkyArt.Uses(Profile, LevelsFile.Open(levelsFile.Path), ReadGameFile) : new ArtUses();

        /// <summary>RES4 entries drawn from HD override files so far this session.</summary>
        public IReadOnlyCollection<int> HdOverridden => textureCache != null ? (IReadOnlyCollection<int>)textureCache.Overridden : Array.Empty<int>();

        /// <summary>
        /// Writes the ORIGINAL RES4 textures the current level uses as PNGs to "HD folder\originals\RES4\&lt;entry&gt;.png",
        /// with a list (level NN textures.txt) saying where each is used. For upscaling: put the results in
        /// "HD folder\RES4\". The colours are the level's own, also while the party sees in the dark; one that has others in
        /// the level first using it goes to a file of its own (<see cref="ArtUses.Files"/>).
        /// The folder is outside the repository: never commit it. Returns the list's path.
        /// </summary>
        [ContextMenu("Export this level's textures for HD")]
        public string ExportLevelTextures()
        {
            if (hdFolder == null || parsedLevel == null || levelTextures == null || textureCache == null || !Simulated) { Debug.LogWarning("[HD] nothing to export"); return null; }
            var uses = new ArtUses();
            uses.BeginLevel(LevelArt.PaletteSet(host.State, parsedLevel.Header, currentLevel));
            CollectTextureUses(uses);
            var art = EveryLevel();
            return art == null ? null : WriteOriginals(res4, "RES4", uses, art.Textures, $"level {currentLevel:00} textures.txt", $"Level {currentLevel}: RES4 entries it uses", 6, false, out _);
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
            if (hdFolder == null || spriteCache == null || spritesParent == null || !Simulated) { Debug.LogWarning("[HD] no sprites to export"); return null; }
            var uses = new ArtUses();
            uses.BeginLevel(LevelArt.PaletteSet(host.State, parsedLevel.Header, currentLevel));
            CollectSpriteUses(uses);
            var art = EveryLevel();
            return art == null ? null : WriteOriginals(res3, "RES3", uses, art.Sprites, $"level {currentLevel:00} sprites.txt", $"Level {currentLevel}: RES3 sprite entries it draws", 4, true, out _);
        }

        [NonSerialized] LevelArt everyLevel;

        /// <summary>
        /// What every level uses, read anew from the game's files by the first export: which palette set comes first for an
        /// entry, and so the names of the files, one level alone doesn't tell. Null when the levels can't be read.
        /// </summary>
        LevelArt EveryLevel()
        {
            if (everyLevel != null) return everyLevel;
            try { return everyLevel = LevelArt.Of(Profile, LevelsFile.Open(levelsFile.Path), ReadGameFile); }
            catch (Exception ex)
            {
                Debug.LogError($"[HD] the levels could not be read: {ex.GetType().Name}: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Writes the ORIGINAL of every RES4 texture and RES3 sprite picture any level uses (Games.LevelArt) to
        /// "HD folder\originals\RES4" and "...\RES3", with a list of where each is used (all textures.txt, all sprites.txt),
        /// and for tools/hd_upscale.py which wall textures meet (neighbours.txt, Games.HdNeighbours). Reads the
        /// game's files anew: the running game, its level and its saves stay as they are. A picture that has other colours in
        /// levels of different palettes is written once for each (<see cref="ArtUses.Files"/>). Returns a summary.
        /// </summary>
        [ContextMenu("Export ALL HD originals (every level)")]
        public string ExportAllHdOriginals()
        {
            if (hdFolder == null || levelsFile == null || res4 == null || res3 == null || colors == null) { Debug.LogWarning("[HD] nothing to export"); return null; }
            var art = EveryLevel();
            if (art == null) return null;
            WriteOriginals(res4, "RES4", art.Textures, art.Textures, "all textures.txt", $"All {art.Levels} levels: RES4 entries used", 4, false, out int textures);
            System.IO.File.WriteAllText(System.IO.Path.Combine(hdFolder, "originals", "RES4", "neighbours.txt"),
                                        HdNeighbours.List(HdNeighbours.Of(Profile, LevelsFile.Open(levelsFile.Path), ReadGameFile, art.Textures)));
            WriteOriginals(res3, "RES3", art.Sprites, art.Sprites, "all sprites.txt", $"All {art.Levels} levels: RES3 sprite entries drawn", 3, true, out int sprites);
            string summary = $"{art.Levels} levels: {art.Textures.Count} RES4 textures in {textures} files, {art.Sprites.Count} RES3 sprite pictures in {sprites} files -> {System.IO.Path.Combine(hdFolder, "originals")}";
            Debug.Log($"[HD] {summary}");
            return summary;
        }

        /// <summary>
        /// The RES4 entries the current level draws: wall faces facing open cells, floor, ceiling, overlays (LevelArt.Walls),
        /// whatever else the built meshes draw (door frames, leaves) and S's tiles of the picture behind the view.
        /// </summary>
        void CollectTextureUses(ArtUses uses)
        {
            LevelArt.Walls(uses, host.State, parsedLevel, levelTextures, overlays, "");
            // What else the built geometry draws (S's door frames with their own wall type and offset, the leaves' sides):
            // the keys of this cache's materials on the meshes.
            if (root != null && textureCache != null)
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (textureCache.KeyOf(m, out int key) && key >= 0)
                        {
                            var region = levelTextures.Regions.FirstOrDefault(t => key >= t.WallSetStart && key < t.WallSetEnd) ?? levelTextures;
                            uses.InPaletteSet(LevelArt.PaletteSet(host.State, region.Header, currentLevel));
                            uses.UseNew(key, $"built geometry: {r.gameObject.name}");
                        }
            // S: the floor and ceiling tiles of the picture behind the view (BackdropTiles)
            if (levelTextures.PlainFloorAndCeiling && backdropOn)
                LevelArt.PictureBehind(uses, parsedLevel.Header, backdropTextureBase, backdropFloor != null, backdropCeiling != null, "");
        }

        /// <summary>The RES3 entries the current level's sprites draw (every view of multi-view sprites).</summary>
        void CollectSpriteUses(ArtUses uses)
        {
            void Use(Material m, string what)
            {
                var t = m != null ? m.mainTexture : null;
                var match = t != null ? System.Text.RegularExpressions.Regex.Match(t.name, @"entry (\d+)") : null;
                if (match != null && match.Success) uses.Use(int.Parse(match.Groups[1].Value), what);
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

        /// <summary>
        /// Writes the original PNGs (alpha kept) of <paramref name="uses"/>, entries of <paramref name="res"/>, and a list;
        /// returns the list's path. <paramref name="all"/>, every level's uses, gives the files their names (<see cref="ArtUses.Files"/>).
        /// The pictures come from caches of its own, one per palette set and freed when it is done: the shown level's stay as
        /// they are, and theirs may have other colours (LevelTextureCache.Recolour). They have COLORS' own brightness, not the
        /// option's, which an HD file would keep for good.
        /// </summary>
        string WriteOriginals(ResFile res, string sub, ArtUses uses, ArtUses all, string listName, string title, int perLine, bool sprites, out int written)
        {
            string outDir = System.IO.Path.Combine(hdFolder, "originals", sub);
            System.IO.Directory.CreateDirectory(outDir);
            var sb = new StringBuilder();
            sb.AppendLine($"# {title}. Original PNGs (transparency kept) are in this folder;");
            sb.AppendLine($"# upscaled files go in {System.IO.Path.Combine(hdFolder, sub)} with the same name. Never commit any of it.");
            sb.AppendLine("# <entry>_p<set>.png: the entry in the colours of palette set <set> (COLORS), where they are others than those of <entry>.png.");
            written = 0;
            var caches = new Dictionary<int, LevelTextureCache>();
            try
            {
                foreach (var file in uses.Files(all, new ArtColours(res, Profile.Textures, colors, sprites)))
                {
                    if (!caches.TryGetValue(file.PaletteSet, out var cache))
                        caches[file.PaletteSet] = cache = new LevelTextureCache(res, Profile.Textures, colors.Get(file.PaletteSet), material,
                                                                                spriteCanvas: sprites, spriteCanvasHeight: Sprites.CanvasHeight);
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(outDir, file.Name + ".png"), cache.OriginalPng(file.Entry, out var size));
                    written++;
                    var levels = file.Uses.Where(u => u.StartsWith("L") && u.Contains(": ")).Select(u => int.Parse(u.Substring(1, u.IndexOf(':') - 1))).Distinct().OrderBy(x => x).ToList();
                    string where = levels.Count > 0 ? $"levels {string.Join(",", levels)}; " : "";
                    sb.AppendLine($"{file.Name}.png ({size.x}x{size.y}{(cache.IsMasked(file.Entry) ? ", with transparency" : "")}): {where}" +
                                  $"{string.Join("; ", file.Uses.Take(perLine))}{(file.Uses.Count > perLine ? $" (+{file.Uses.Count - perLine} more)" : "")}");
                }
            }
            finally { foreach (var cache in caches.Values) cache.Dispose(); }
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

        [NonSerialized] Level parsedLevel;
        [NonSerialized] LevelTextures levelTextures;
        [NonSerialized] LevelTextureCache textureCache;

        LevelMeshes meshes;
        HashSet<Vector2Int> doorCells = new HashSet<Vector2Int>();
        readonly List<Mesh> doorMeshes = new List<Mesh>();
        int currentLevel = -1;
        Vector2Int playerCell;
        List<WallOverlay> overlays = new List<WallOverlay>();
        readonly List<string> overlaysSkipped = new List<string>();
        Mesh overlayMesh;
        OnScreenLog screenLog;
        GameObject root;
        GameObject illusionsPart;   // stops no click (WallAt)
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

        /// <summary>The simulation's host: the world of every game runs on it (GameProfile.World).</summary>
        public SimulationHost Host => host;
        SimulationHost host;
        /// <summary>The simulation has a state: the level, the party and what lies about come from it. False before the first start.</summary>
        bool Simulated => host != null && host.State != null;
        // The fixtures and floor items of the state's level, as sprites (FillFromState); the figures and missiles are
        // cards that follow the state (FigureCards).
        readonly FigureCards figures = new FigureCards();
        readonly List<ItemSpot> items = new List<ItemSpot>();
        readonly List<FixtureSpot> fixtures = new List<FixtureSpot>();

        /// <summary>A floor item of the state's level: its type, place (grid units), number in the state's list and the sprite built for it.</summary>
        sealed class ItemSpot
        {
            public int Type, Index;
            public Vector2 Position;
            public GameObject Sprite;
        }

        /// <summary>A fixture of the state's level as an <see cref="ItemSpot"/>, with its facing and its frame (an open secret door shows frame 1).</summary>
        sealed class FixtureSpot
        {
            public int Type, Index, Facing, Frame;
            public Vector2 Position;
            public GameObject Sprite, Upper;     // Upper: a two-layer type's upper layer, null for the others
        }

        public FirstPersonController Player => player;
        /// <summary>The level now shown (exits change it; the serialized start level stays as it is).</summary>
        public int CurrentLevel => currentLevel;
        /// <summary>The COLORS palette of the play screen on the level shown: its layout's table, or the level's own as the simulation has it (M).</summary>
        public int PaletteSet => Simulated && Profile.Screen?.PaletteSetByLevel == null ? paletteSet : PlayScreen.PaletteSet(Profile.Screen, currentLevel);
        /// <summary>The set the play screen's pictures come from on the level shown: M's own per level, else the palette set.</summary>
        public int PictureSet => Simulated && host.State.PictureSetByLevel.Length > 0 ? host.State.PictureSet : PaletteSet;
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
                Fail(BothLanguages.Same($"{ex.GetType().Name}: {ex.Message}"));
            }
        }

        void StartGame()
        {
            if (GameStart.Key != null) game = GameStart.Key;   // chosen in the game list or with -game
            try
            {
                string path = DataPaths.Resolve(game, "LEVELS.DAT", localFolderOverride, out string error);
                if (path == null) { Fail(new BothLanguages(error, $"Die Dateien des Spiels wurden nicht gefunden ({error}).")); return; }
                levelsFile = LevelsFile.Open(path);
            }
            catch (Exception ex)
            {
                Fail(new BothLanguages($"Failed to open LEVELS.DAT: {ex.GetType().Name}: {ex.Message}", $"LEVELS.DAT lässt sich nicht öffnen: {ex.GetType().Name}: {ex.Message}"));
                return;
            }

            if (material == null)
            {
                var shader = Shader.Find("DreamForge/LevelUnlit");
                if (shader == null) { Fail(BothLanguages.Same("No material set and shader DreamForge/LevelUnlit not found.")); return; }
                material = new Material(shader) { hideFlags = HideFlags.DontSave };
                ownMaterial = material;
            }

            screenLog = GetComponent<OnScreenLog>();
            if (screenLog == null) screenLog = gameObject.AddComponent<OnScreenLog>();
            DeriveCellSize();
            if (GetComponent<PartyPanel>() == null) gameObject.AddComponent<PartyPanel>();
            if (GetComponent<GameFrame>() == null) gameObject.AddComponent<GameFrame>();
            if (GetComponent<PortraitEffects>() == null) gameObject.AddComponent<PortraitEffects>();
            if (GetComponent<MouseControls>() == null) gameObject.AddComponent<MouseControls>();
            LoadTextures();
            var party = GetComponent<PartyPanel>();
            var save = party.Load() ? party.Save : null;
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
            if (save == null) { Fail(new BothLanguages("No save to take the party from: the game folder needs a SAVEnn folder with a SAVE.DAT.", "Es gibt keinen Spielstand, aus dem die Gruppe kommt: Im Ordner des Spiels fehlt ein Ordner SAVEnn mit einer SAVE.DAT.")); return; }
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
            if (!StartSimulation(save, atSave, title))
                Fail(host.StartProblem != null ? BothLanguages.Same(host.StartProblem) : new BothLanguages($"Level {levelNumber} can't be read.", $"Level {levelNumber} lässt sich nicht lesen."));
        }

        /// <summary>
        /// Starts the game anew: from <paramref name="save"/> when
        /// <paramref name="atSave"/>, else the developer's start in <see cref="levelNumber"/> at <see cref="spawnCell"/>
        /// (or the level's start cell) with the save's party; with <paramref name="title"/> the game's title first, a new
        /// game taking <paramref name="save"/>. The host then shows the state's level. False when the game's files can't
        /// be read.
        /// </summary>
        public bool StartSimulation(SaveGame save, bool atSave, bool title = false) => StartSimulation(save, atSave, title, false);

        /// <summary>Starts the game anew from the save chosen after a defeat (SimulationHost), without the title; false when it does not load.</summary>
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
            var shownBefore = shownLevelState;
            shownLevelState = null;
            visitedStates.Clear();
            // ==== Stage "title, menus and character creation", area 1: the title (begin) ====
            // The title has no level yet: the player (the camera and the pointer's way to the game) comes before it, standing
            // still until the first level is shown
            if (title && player == null) CreatePlayer(Vector2Int.zero, 0f);
            // ==== Stage "title, menus and character creation", area 1: the title (end) ====
            if (host.Begin(Profile, levelsFile, ReadGameFile, save, level, cell, spawnFacing, title, Saves(), quickSave)) return true;
            shownLevelState = shownBefore;      // the running game goes on
            return false;
        }

        internal byte[] ReadGameFile(string name)
        {
            string path = FilmFiles.Resolve(game, name, localFolderOverride, out string error);     // a film's name may have a folder before it
            if (path == null) throw new System.IO.FileNotFoundException(error);
            return System.IO.File.ReadAllBytes(path);
        }

        /// <summary>
        /// The game's slots: written in the player's folder (UnityDataPaths.SavesFolder), read from the game's folder (the
        /// one with the game's own SAVEnn: the one with INIT, or Stone Prophet's installed folder beside its disc) where the player's lacks a slot, so the start save shows in slot 1
        /// until the player saves there. Each save written gets a picture of the view (<see cref="SavePictures"/>).
        /// </summary>
        ISaveStore Saves() => SavesOf(game, localFolderOverride) is { } store ? new SavePictures(store, () => player != null ? player.Eye : null) : null;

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
            ShowOverridesOfPlace();
            levelTextures = res4 != null && init != null ? LevelTextures.Of(res4, parsedLevel, init, Profile.Textures) : null;
            doorCells = SimulationDoorCells();
            Build();
            var cell = new Vector2Int(host.State.PartyX >> 16, host.State.PartyY >> 16);
            if (player == null) CreatePlayer(cell, 0f);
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
        public IReadOnlyList<(long Key, int X, int Y, int Scenes)> TakeFigures()
        {
            if (!Simulated || root == null) return Array.Empty<(long, int, int, int)>();
            SpriteFacing.Of(host.State, cellSize);
            return figures.Take(host.State, root.transform, FigureMeasures(), spriteCache, spriteQuad);
        }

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
                Layout = sl, WallTexels = WallTexels,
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
            items.Clear();
            fixtures.Clear();
            for (int i = 0; i < here.FloorItems.Count; i++)
                items.Add(new ItemSpot { Type = here.FloorItems[i].Type, Position = At(here.FloorItems[i]), Index = i });
            for (int i = 0; i < here.Fixtures.Count; i++)
            {
                var o = here.Fixtures[i];
                fixtures.Add(new FixtureSpot { Type = o.Type, Position = At(o), Facing = (o.StateBits >> 3) & 7, Index = i, Frame = o.Frame });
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
            float wallDist = WallAt(ray);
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
            foreach (var o in fixtures)
            {
                Try(o.Sprite, WorldClicks.SightFixture, o.Index);
                Try(o.Upper, WorldClicks.SightFixture, o.Index);
            }
            foreach (var it in items) Try(it.Sprite, WorldClicks.SightFloorItem, it.Index);
            kind = found;
            return index;
        }

        const int MostHoles = 32;   // walls with holes one behind the other; a level is 64 cells wide

        /// <summary>
        /// How far <paramref name="ray"/> goes until it meets something solid. It goes on through a hole in the picture
        /// of a wall or a door's leaf and through a wall known as an illusion: the original's click asks no wall at all (M 0x36d34,
        /// P 0x3fcb4), here what is seen can be clicked.
        /// </summary>
        float WallAt(Ray ray)
        {
            const float Behind = 0.001f;
            float gone = 0;
            for (int i = 0; i < MostHoles; i++)
            {
                RaycastHit? solid = null;
                foreach (var h in Physics.RaycastAll(ray, 1000f))
                {
                    if (solid is RaycastHit nearest && h.distance >= nearest.distance) continue;
                    if (blockersParent != null && h.collider.transform.IsChildOf(blockersParent.transform)) continue;
                    if (illusionsPart != null && h.collider.gameObject == illusionsPart) continue;
                    if (h.collider.GetComponentInParent<FirstPersonController>() != null) continue;
                    solid = h;
                }
                if (!(solid is RaycastHit hit)) return float.MaxValue;
                if (!HoleAt(hit)) return gone + hit.distance;
                // All walls are one collider, and a ray meets a collider once: the next wall takes a new ray.
                gone += hit.distance + Behind;
                ray = new Ray(hit.point + ray.direction * Behind, ray.direction);
            }
            return gone;
        }

        /// <summary>Whether the picture shown now has a hole where <paramref name="hit"/> is, by the shader's own threshold (LevelUnlit).</summary>
        static bool HoleAt(RaycastHit hit)
        {
            if (!(hit.collider is MeshCollider collider) || !collider.TryGetComponent(out MeshRenderer renderer)) return false;
            var mesh = collider.sharedMesh;
            var materials = renderer.sharedMaterials;
            int index = hit.triangleIndex * 3;
            for (int s = 0; s < materials.Length; s++)
            {
                var part = mesh.GetSubMesh(s);
                if (index < part.indexStart || index >= part.indexStart + part.indexCount) continue;
                if (!materials[s].IsKeywordEnabled("_ALPHATEST_ON") || !(materials[s].mainTexture is Texture2D picture)) return false;
                var at = hit.textureCoord;
                return picture.GetPixel(Mathf.FloorToInt(at.x * picture.width), Mathf.FloorToInt(at.y * picture.height)).a < 0.5f;
            }
            return false;
        }

        readonly List<GameObject> wantedCards = new List<GameObject>();

        /// <summary>
        /// Mouse look's pointer forgives a near miss: the first sprite <paramref name="wanted"/> (by kind and number) that
        /// <see cref="SightAt"/> meets beside the pointer, the place nearest to it first
        /// (ClickReach.Offsets, whose rays <paramref name="rayAt"/> gives, null for one outside the view); so a wall or a sprite before it hides it as ever.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the owner, 24.12.2026: a click just beside an item or a figure takes it; the original's pointer has to hit it")]
        public int SightBeside(Func<int, int, Ray?> rayAt, Func<int, int, bool> wanted, out int kind)
        {
            kind = 0;
            if (!Simulated || player == null) return -1;
            wantedCards.Clear();   // only their pictures are looked at in every place
            foreach (var (card, what, i) in figures.Clickable())
                if (card != null && i >= 0 && wanted(what == SpriteKind.Monster ? WorldClicks.SightFigure : what == SpriteKind.Fixture ? WorldClicks.SightFixture : WorldClicks.SightFloorItem, i)) wantedCards.Add(card);
            foreach (var o in fixtures)
                if (o.Sprite != null && wanted(WorldClicks.SightFixture, o.Index)) wantedCards.Add(o.Sprite);
            foreach (var it in items)
                if (it.Sprite != null && wanted(WorldClicks.SightFloorItem, it.Index)) wantedCards.Add(it.Sprite);
            if (wantedCards.Count == 0) return -1;
            foreach (var (x, y) in ClickReach.Offsets)
            {
                if (!(rayAt(x, y) is Ray ray)) continue;
                bool hit = false;
                foreach (var card in wantedCards) hit |= SpriteHit(card.transform, ray, out _);
                if (!hit) continue;
                int index = SightAt(ray, out int found);
                if (index < 0 || !wanted(found, index)) continue;
                kind = found;
                return index;
            }
            return -1;
        }

        /// <summary>RES4 + COLORS + INIT. If any is missing the level still loads, in debug colours.</summary>
        void LoadTextures()
        {
            res4 = null;
            palette = null;
            init = null;
            everyLevel = null;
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
            bool hd = hdOverrides && hdFolder != null && !NoHd;
            if (hd) textureCache.OverrideFolder = System.IO.Path.Combine(hdFolder, "RES4");
            spriteCache = res3 != null ? new LevelTextureCache(res3, Profile.Textures, palette, material, spriteCanvas: true,
                                                               spriteCanvasHeight: Sprites.CanvasHeight) { WallShading = SpriteShadeMode } : null;
            if (spriteCache != null && hd) spriteCache.OverrideFolder = System.IO.Path.Combine(hdFolder, "RES3");
            shadeColours = null;
            shadeColoursOf = (-1, -1, null);
            ShowOverridesOfPlace();
        }

        /// <summary>
        /// The HD files are those of the level's palette set, in a level of regions of the one the scene frame's party stands
        /// in (<see cref="LevelArt.PaletteSet"/>), also while the party sees in the dark; the colours it sees then come when they are drawn.
        /// </summary>
        void ShowOverridesOfPlace()
        {
            if (!Simulated || parsedLevel == null || textureCache == null) return;
            var frame = host.State.Scene;
            int set = LevelArt.PaletteSet(host.State, parsedLevel.HeaderAt(frame.PartyX >> 16, frame.PartyY >> 16), currentLevel);
            textureCache.ShowOverridesOf(set, PaletteOf);
            hdFloorOf = default;     // the set may have other files
            spriteCache?.ShowOverridesOf(set, PaletteOf);
            Palette PaletteOf(int n) => colors != null && n >= 0 && n < colors.Count ? colors.Get(n) : null;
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
            ShowOverridesOfPlace();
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
        /// Whether <see cref="UseStyle"/> and <see cref="UsePaletteIntensity"/> can make the art anew now: no level is on show,
        /// or the state's, which they build again. The one before it can't be: its materials go with the caches, and its
        /// cards would be the new level's things (<see cref="TakeFigures"/>).
        /// </summary>
        public bool ArtCanChange => root == null || shownLevelState != null && shownLevelState == host.State.Here;

        /// <summary>The art is the original's alone (<see cref="UseStyle"/>).</summary>
        [NonSerialized] bool originalArt;
        /// <summary>The player has switched the HD pictures off (SimulationHost.HdPictures); all else stays as the style has it.</summary>
        [NonSerialized] bool hdOff;
        bool NoHd => originalArt || hdOff;

        /// <summary>Counts the changes between the original's art and the HD pictures: what keeps pictures it made makes them anew with another number.</summary>
        public int ArtVersion { get; private set; }

        /// <summary>
        /// Shows the game in <paramref name="style"/> from now on (SimulationHost, with every picture it takes over). In
        /// PlayStyle.Original no HD picture is shown and nothing is set down on the floor, without <paramref name="hdPictures"/>
        /// only the first; so the texture caches and the level shown are made anew, as with <see cref="UsePaletteIntensity"/>.
        /// </summary>
        public void UseStyle(PlayStyle style, bool hdPictures)
        {
            bool original = style == PlayStyle.Original, noHd = NoHd, same = original == originalArt;
            originalArt = original;
            hdOff = !hdPictures;
            if (same && NoHd == noHd) return;
            ArtVersion++;
            if (hdArt != null) hdArt.Off = NoHd;
            if (hdOff)      // what was read from the HD files goes; with the style alone it stays, as O soon brings it back
            {
                hdArt?.Dispose();
                hdFloor?.Destroy();
                hdFloor = null;
            }
            backdropChanged = true;     // the sky
            if (colors == null) return;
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
            backdrop.SetOptions(floors, ceiling, g.SkyOption, originalArt);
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

            // the view from above; not while the game shows a whole screen, which would hide it and stand still, nor in the menu, where Tab turns the options' pages
            var dev = SimulationKeys.TextEntry ? null : SystemKeys.DeveloperKeyboard;
            if (dev != null && dev.tabKey.wasPressedThisFrame && (topDown.enabled || !(Simulated && (host.State.Screen.FullOpen || host.State.Overlay.Page != OverlayPage.None))))
                SetTopDown(!topDown.enabled);
            StepSpriteAnimation();
        }

        void LateUpdate()
        {
            if (parsedLevel == null || root == null) return;
            UpdateBackdrop();
            ShowWallFrames();
            MoveDecalsTowardsCamera();
            ShowGroundShadows();
        }

        GroundShadowView groundShadows;

        /// <summary>The soft shadows on the ground under what stands on it, while the eye sees the floor in the picture behind the view.</summary>
        void ShowGroundShadows()
        {
            if (player == null || !Simulated || originalArt || backdrop == null || !backdrop.Visible) { groundShadows?.Hide(); return; }
            groundShadows ??= new GroundShadowView(transform);
            groundShadows.Show(player.Eye, host.State, spriteCache, Sprites, FigureMeasures(), WallTexels);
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
        /// Whether the level gets the picture behind the view (ViewBackdropView): the profile asks for it (ViewLayout.OriginalBackdrop), SINTAB,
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
            if (res8 != null)
                try { p = ViewSky.Read(res8, Profile.View.SkyPictures, entry); }
                catch (Exception ex) { Debug.LogWarning($"[WALK] sky picture {entry}: {ex.Message}"); }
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
                backdrop.SetHdSky(HdArt, colors, LevelArt.PaletteSet(state, h, currentLevel));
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
            double yaw = player.transform.eulerAngles.y, facing = Profile.AnglesClockwise ? yaw : 360 - yaw;     // the camera's, also between whole degrees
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
            ShowHdFloor();
        }

        HdFloorView hdFloor;
        /// <summary>The HD files of the floor's and the ceiling's tile (null: none), and the cache and the entries they were looked up for.</summary>
        string hdFloorFile, hdCeilingFile;
        [NonSerialized] (LevelTextureCache Cache, int Floor, int Ceiling) hdFloorOf;

        /// <summary>
        /// Lays the HD pictures of the floor's and the ceiling's tile, where there are files, over the picture behind the view.
        /// </summary>
        void ShowHdFloor()
        {
            int floor = backdropTextureBase + (animatedFloor.Count > 0 ? Profile.View.AnimatedFloorFirst + floorFrame : backdropFloorNumber);
            int ceiling = backdropCeiling != null ? backdropTextureBase + BackdropNumbers(parsedLevel.Header).Ceiling : -1;
            if (hdFloorOf != (textureCache, floor, ceiling))
            {
                hdFloorOf = (textureCache, floor, ceiling);
                hdFloorFile = textureCache.OverridePath(floor);
                hdCeilingFile = textureCache.OverridePath(ceiling);
            }
            if (hdFloor == null)
            {
                if (hdFloorFile == null && hdCeilingFile == null) return;
                hdFloor = new HdFloorView(backdrop.Picture);
            }
            hdFloor.Show(backdrop.Scene, textureCache, floor, ceiling, hdFloorFile, hdCeilingFile);
        }

        /// <summary>The header the picture behind was set up with: the party's region's.</summary>
        [NonSerialized] LevelHeader backdropHeader;

        /// <summary>
        /// The fixtures with more than one picture show the state's frame: the simulation's world step counts it (world_step).
        /// </summary>
        void StepSpriteAnimation()
        {
            var now = Simulated ? shownLevelState?.Fixtures : null;
            if (now == null) return;
            foreach (var sv in animatedSprites)
                if (sv != null && sv.Shows.Index < now.Count) sv.ShowFrame(now[sv.Shows.Index].Frame);
        }

        void OnDestroy()
        {
            meshes?.Destroy();
            foreach (var m in doorMeshes) if (m != null) Destroy(m);
            if (overlayMesh != null) Destroy(overlayMesh);
            textureCache?.Dispose();
            spriteCache?.Dispose();
            if (spriteQuad != null) Destroy(spriteQuad);
            hdFloor?.Destroy();
            groundShadows?.Destroy();
            backdrop?.Destroy();
            wallShade?.Destroy();
            hdArt?.Dispose();
            SpriteFacing.Of(null, 1);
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
            illusionsPart = settings.IllusionsHalfSeen ? Part("Illusions", meshes.Illusions, collide: true) : null;
            if (illusionsPart != null)
                illusionsPart.GetComponent<MeshRenderer>().sharedMaterials = meshes.Illusions.Keys.Select(textureCache.SeeThrough).ToArray();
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

        /// <summary>Parent of the current level's item and object sprites (diagnostics hide it to see the walls).</summary>
        public GameObject SpritesRoot => spritesParent;

        GameObject blockersParent;

        /// <summary>Parent of the current level's object colliders.</summary>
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

        /// <summary>A fixture type's block radius is in 1/65536ths of a cell (like spawn fractions).</summary>
        const float BlockRadiusUnit = 65536f;

        /// <summary>How the game draws sprites (its profile's SpriteLayout).</summary>
        SpriteLayout Sprites => Profile.Sprites;

        /// <summary>Cards of fixtures with more than one picture, which follow the state's frame (<see cref="StepSpriteAnimation"/>).</summary>
        readonly List<SpriteViews> animatedSprites = new List<SpriteViews>();

        /// <summary>
        /// A card with the original's rules (<see cref="SpriteLayout"/>): for each animation frame and
        /// picture the RES3 entry <paramref name="picture"/>(frame, picture), one sprite pixel = PixelTexels wall texels,
        /// the canvas' bottom FootTexels above the floor (raised by <paramref name="liftPixels"/> sprite pixels), centred
        /// on <paramref name="pos"/>. The view is measured from <paramref name="viewFrom"/> against
        /// <paramref name="facing"/>. Null when frame 0 has no drawn picture. <paramref name="layer"/> 1 is drawn over the
        /// card of layer 0 on the same spot (FigureCards.LayerStep).
        /// The card shows one of type <paramref name="type"/> of <paramref name="kind"/>, which is set down on the floor (GroundShadow.SetDown) unless it <paramref name="flies"/>.
        /// </summary>
        SpriteViews PlaceOriginal(string name, SpriteKind kind, int type, bool flies, Func<int, int, int> picture, int frames, int views, int facing, bool twoLayer,
                                  Vector2 pos, Vector2 viewFrom, int liftPixels, int layer = 0)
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
            var lowered = new float[per];
            bool onFloor = false;
            if (!flies && !originalArt)
                for (int p = 0; p < per; p++)
                {
                    onFloor = GroundShadow.SetDown(host.State.DrawTables, sl, WallTexels, kind, type, p, 0, spriteCache.FootRows, out double by);
                    lowered[p] = (float)by * rowHeight;
                }
            sv.Init(mats, scales, facing, views, twoLayer, go.transform.localPosition, new Vector3(from.x, top, from.z),
                            (sl.TowardsCamera + layer * FigureCards.LayerStep) * cellSize, sl.EmptyViewShowsNothing, onFloor, lowered);
            return sv;
        }

        /// <summary>Gives an item lying in the level its sprite. False if its type has no drawable shape.</summary>
        bool PlaceItem(ItemSpot it)
        {
            var type = itemTypes[it.Type];
            // An item loaded with the level faces y+1 (load.c sets its facing to 0); a thrown item
            // keeps the facing of its flight, landed or not (view_pick_sprite_frame), and in flight it is also lifted.
            int facing = 0, lift = 0;
            if (it.Index >= 0 && it.Index < shownLevelState.FloorItems.Count)
            {
                var o = shownLevelState.FloorItems[it.Index];
                facing = o.Face;
                if (o.Flying) lift = SpriteFrames.LayerLift(Sprites.CanvasHeight, SpriteFrames.FlyingItemCut);
            }
            var sv = type == null ? null : PlaceOriginal($"Item {it.Type} {type.Name}", SpriteKind.FloorItem, it.Type, lift != 0, (f, p) => SpriteFrames.ItemPicture(type, init.ItemShapeBase, p),
                                                         1, type.Views, facing, false, it.Position, it.Position, lift);
            if (sv == null) return false;
            sv.Shows = (SpriteKind.FloorItem, it.Index);
            it.Sprite = sv.gameObject;
            return true;
        }

        /// <summary>What <see cref="BuildSprites"/> drew in the current level (for tests and the summary).</summary>
        public string SpriteStats { get; private set; } = "";
        public int SpritesMissing { get; private set; }

        /// <summary>
        /// The state's fixtures and floor items as sprites, each with the view per number of views, standing on the layout's
        /// foot height, and the figures' cards (<see cref="TakeFigures"/>). Objects 2-31 take their group's view, two-layer
        /// objects get their upper layer. Items lie as the type the layout replaces them with. Visual only, plus blockers.
        /// </summary>
        void BuildSprites()
        {
            SpriteStats = "";
            SpritesMissing = 0;
            animatedSprites.Clear();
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
            spritesParent = new GameObject("Sprites");
            spritesParent.transform.SetParent(root.transform, false);
            blockersParent = new GameObject("Blockers");
            blockersParent.transform.SetParent(root.transform, false);
            var missing = new List<string>();
            FillFromState();

            var sl = Sprites;
            bool cards = FigureCards.HaveHeights(host.State);   // the fixtures and items are cards of FigureCards; here only what they block
            int itemsDrawn = 0, objects = 0;
            if (itemTypes != null && !cards)
                foreach (var it in items)
                {
                    it.Type = SpriteFrames.FloorItemType(it.Type, sl);   // as the level loads it (load.c); idempotent
                    if (!PlaceItem(it)) { missing.Add($"item {it.Type}"); continue; }
                    itemsDrawn++;
                }

            var objectTypes = fixtures.Select(o => o.Type).ToArray();
            SpriteFrames.ObjectGroups(objectTypes, out int[] positionFrom, out int[] facingFrom, Numbers.Groups);
            int lift = SpriteFrames.LayerLift(sl.CanvasHeight, SpriteFrames.UpperLayerCut);
            for (int i = 0; i < fixtures.Count; i++)
            {
                var o = fixtures[i];
                var type = o.Type >= 0 && o.Type < init.ObjectTypes.Length ? init.ObjectTypes[o.Type] : null;
                if (type == null) { missing.Add($"object {o.Type}"); continue; }
                if (cards) { Block(o, type); objects++; continue; }
                int typeFrames = sl.Animate ? Math.Max(1, type.Frames) : 1;
                // The original draws a fixture's state frame whatever its type's count (view_collect_fixtures): a secret
                // door, type 0x54 with one frame, shows frame 1 once trigger operation 0 opens it, so both are loaded.
                int frames = Math.Max(typeFrames, o.Frame + 1);
                if (o.Type == Numbers.SecretDoorFixture) frames = Math.Max(frames, 2);
                bool twoLayer = sl.IsTwoLayer(o.Type);
                int facing = fixtures[facingFrom[i]].Facing;
                var viewFrom = fixtures[positionFrom[i]].Position;
                var sv = PlaceOriginal($"Object {o.Type}", SpriteKind.Fixture, o.Type, false, (f, p) => SpriteFrames.ObjectPicture(type, init.ObjectShapeBase, f, p),
                                       frames, type.Views, facing, twoLayer, o.Position, viewFrom, 0, twoLayer ? 1 : 0);   // over its upper layer (view_draw_sprites)
                if (sv == null) { missing.Add($"object {o.Type}"); continue; }
                o.Sprite = sv.gameObject;
                Follow(sv, o, frames);
                if (twoLayer)
                {
                    var upper = PlaceOriginal($"Object {o.Type} upper layer", SpriteKind.Fixture, o.Type, false,
                                              (f, p) => SpriteFrames.ObjectPicture(type, init.ObjectShapeBase, f, p, upperLayer: true),
                                              frames, type.Views, facing, twoLayer, o.Position, viewFrom, lift);
                    if (upper != null)
                    {
                        o.Upper = upper.gameObject;
                        Follow(upper, o, frames);
                    }
                }
                Block(o, type);
                objects++;
            }

            // What stands on a fixture is set down with it.
            SpriteViews ViewsOf(GameObject sprite) => sprite != null ? sprite.GetComponent<SpriteViews>() : null;
            foreach (var o in fixtures)
                if (ViewsOf(o.Sprite) is SpriteViews sv && !sv.OnFloor)
                {
                    int under = GroundShadow.StandsOn(shownLevelState.Fixtures, shownLevelState.Fixtures[o.Index], i => ViewsOf(fixtures[i].Sprite) is SpriteViews u && u.OnFloor);
                    if (under >= 0) sv.StandsOn = ViewsOf(fixtures[under].Sprite);
                }

            // A sprite with more than one picture follows the state's frame (StepSpriteAnimation), also the secret door,
            // whose frame no rebuild looks at.
            void Follow(SpriteViews sv, FixtureSpot o, int frames)
            {
                sv.Shows = (SpriteKind.Fixture, o.Index);
                sv.ShowFrame(o.Frame);
                if (frames > 1) animatedSprites.Add(sv);
            }

            // The original tests the party's point against a square of the type's half side (move_fixture_blocks);
            // 1 or less blocks nothing. A layout without that field keeps the drawn width.
            void Block(FixtureSpot o, ObjectType type)
            {
                if (type.BlockRadius > 1) AddBlocker($"Object {o.Type}", o.Position, type.BlockRadius / BlockRadiusUnit * cellSize);
                else if (type.BlockRadius < 0) AddBlocker($"Object {o.Type}", o.Position, ObjectRadius(init.ObjectShapeBase + type.ShapeBase, type.Views));
            }

            SpritesMissing = missing.Count;
            SpriteStats = $"sprites: {itemsDrawn} items, {objects} objects; " +
                          $"animated {animatedSprites.Count}; missing shapes {missing.Count}; blockers {blockersParent.transform.childCount}";
            if (missing.Count > 0)
                Debug.LogWarning($"[WALK] level {currentLevel}: no drawable shape for {string.Join(", ", missing.Distinct())}");
            TakeFigures();
        }

        HashSet<(int x, int y)> DoorCellSet() => new HashSet<(int x, int y)>(doorCells.Select(d => (d.x, d.y)));

        /// <summary>Switch and lock pictures on their wall faces (textured mode only).</summary>
        void BuildOverlays(LevelGeometrySettings settings)
        {
            if (overlayMesh != null) Destroy(overlayMesh);
            overlayMesh = null;
            overlays = new List<WallOverlay>();
            overlaysSkipped.Clear();
            if (!(textured && levelTextures != null)) return;
            overlays = WallOverlays.Find(parsedLevel, levelTextures, DoorCellSet(), overlaysSkipped);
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
            var decals = Decals.Find(shownLevelState.Objects, rule, decalTextureBase);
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
            var faces = EmptyFaces.Find(new CellObjects(parsedLevel), levelTextures, DoorCellSet(), parsedLevel.Layout.EmptyFaces);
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
            var m = new Material[DoorLeaves.Pictures];
            for (int n = 1; n <= m.Length; n++) m[n - 1] = textureCache.Still(levelTextures.WallSetStart + from + n);
            return m;
        }

        /// <summary>
        /// The door leaves: every leaf cell gets its leaf; a door gets two halves that its Door slides apart,
        /// a fixed leaf one static piece that blocks (a teleporter leaf too, so walking into it
        /// takes the exit). The phase lives in the door record, so it survives rebuilds and level changes by itself.
        /// </summary>
        void BuildDoors(LevelGeometrySettings settings)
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
                // As thin as the leaf: what stands or lies before it in its cell can be clicked. Walking is the simulation's.
                g.AddComponent<MeshCollider>().sharedMesh = part.Mesh;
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
                    door.Init(cellSize, objectsHere.DoorAt(c.x, c.y), low.transform, high.transform, b - a);
                    if (tex != null && tex.At(c.x, c.y).Header.WallSet == parsedLevel.Layout.PictureDoorsWallSet)
                        door.InitPictures(DoorPictures(parsedLevel.Layout.PictureDoorLow), DoorPictures(parsedLevel.Layout.PictureDoorHigh));
                }
                else
                {
                    Piece($"Leaf ({c.x}, {c.y}) {kind}", LevelGeometryBuilder.BuildLeaf(parsedLevel, settings, tex, c.x, c.y, LevelGeometryBuilder.LeafPart.Whole), root.transform);
                }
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

        /// <summary>
        /// A trigger list changed wall types ("set wall"), or a switch flipped and its faces show another texture (S):
        /// rebuild the level's geometry from the changed cells.
        /// The whole level is rebuilt (doors keep their state); a cell that became open loses its door.
        /// </summary>
        public void RebuildWalls()
        {
            doorCells = SimulationDoorCells();
            Build();
        }

        void Rebuild()
        {
            // Keep the player at the same place in grid units.
            Vector3 p = player.transform.position;
            float oldCell = builtCell;
            Build();
            ConfigurePlayer();
            player.Place(new Vector3(p.x / oldCell * cellSize, 0.05f, p.z / oldCell * cellSize),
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
                    player.Place(at, player.transform.eulerAngles.y);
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
            player.Place(CellCentre(cell) + Vector3.up * 0.05f, yaw);   // yaw 0 = facing +Z = towards y+1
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
        void Fail(BothLanguages message)
        {
            Debug.LogError($"[WALK] {message}");
            var cam = new GameObject("FallbackCamera").AddComponent<Camera>();
            cam.transform.SetParent(transform, false);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = DebugPalette.Background;
            if (GetComponent<OnScreenLog>() == null) gameObject.AddComponent<OnScreenLog>();   // it draws the notice
            OnScreenLog.Announce(ProgramText.In($"{Profile.Title} can't start.", $"{Profile.Title} startet nicht.") + "\n" + ProgramText.In(message),
                                 ProgramText.In("to leave the game", "um das Spiel zu verlassen"), () => GameStart.Leave(1));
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
            sb.Append($"  spawn cell ({spawn.x}, {spawn.y}); doors {meshes.DoorCells}; items lying {items.Count}\n  {SpriteStats}\n");
            sb.Append("  controls: the original's clicks: hold the left button in the view to move or turn (zones), click an item to take it and the view to throw it, " +
                          "a portrait for the inventory (a right click leaves it, Delete drops the held item); the top right button for the menu; " +
                          "arrow keys, W/A/S/D and the keypad move, T, R, B, Q, Space and Shift go to the game as its keys; C and 1-4 click a portrait; " +
                          "M mouse look, X its next hand, O as the original, P party panel, H game screen frame, Esc release" +
                          (SystemKeys.DeveloperHelps ? "; in the editor only: L on-screen log, - = texel aspect, Tab top-down view\n" : "\n"));
            sb.Append("  wall-type legend (map char, index, debug RGB, cells):");
            foreach (var kv in meshes.WallTypeCells)
                sb.Append($"\n    {LevelReport.WallTypeChars[kv.Key]}  {kv.Key,2}  #{DebugPalette.Hex(DebugPalette.WallType(kv.Key))}  {kv.Value}");
            Debug.Log(sb.ToString());
        }
    }
}
