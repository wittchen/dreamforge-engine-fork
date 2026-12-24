// SPDX-License-Identifier: GPL-3.0-only
// Which pictures of RES4 (walls, tiles, pictures on walls, doors) and RES3 (figures, fixtures, items, missiles) the levels
// of a game use, for the export of the originals (docs/hd-textures.md). Read from the game's files into a state of its
// own, by the rules the view draws with; a running game is neither read nor changed.
using System;
using System.Collections.Generic;
using System.Linq;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    /// <summary>The entries of one RES file in use, each with where it is used.</summary>
    public sealed class ArtUses : SortedDictionary<int, SortedSet<string>>
    {
        readonly HashSet<(int Entry, int Set)> here = new HashSet<(int, int)>();
        readonly Dictionary<(int Entry, int Set), SortedSet<string>> bySet = new Dictionary<(int, int), SortedSet<string>>();
        int paletteSet;

        /// <summary>
        /// The palette sets (COLORS) an entry is used in, those of the levels and in a level of regions of the regions, in the
        /// order they come up: the first one's colours are those of the file named after the entry alone (<see cref="Files"/>).
        /// </summary>
        public readonly Dictionary<int, List<int>> PaletteSets = new Dictionary<int, List<int>>();

        /// <summary>The entries the level now collected uses.</summary>
        public IEnumerable<int> Here => here.Select(h => h.Entry).Distinct();

        /// <summary>The uses of <paramref name="entry"/> in palette set <paramref name="set"/>, one of its <see cref="PaletteSets"/>.</summary>
        public IReadOnlyCollection<string> In(int entry, int set) => bySet[(entry, set)];

        /// <summary>From now on the uses are those of another level, shown in <paramref name="set"/>.</summary>
        public void BeginLevel(int set)
        {
            here.Clear();
            paletteSet = set;
        }

        /// <summary>From now on the uses are in a region of the level that is shown in <paramref name="set"/>.</summary>
        public void InPaletteSet(int set) => paletteSet = set;

        /// <summary>Entry <paramref name="entry"/> is used as <paramref name="what"/>; below 0 there is none.</summary>
        public void Use(int entry, string what)
        {
            if (entry < 0) return;
            here.Add((entry, paletteSet));
            if (!TryGetValue(entry, out var uses))
            {
                this[entry] = uses = new SortedSet<string>();
                PaletteSets[entry] = new List<int>();
            }
            uses.Add(what);
            if (!bySet.TryGetValue((entry, paletteSet), out var inSet))
            {
                bySet[(entry, paletteSet)] = inSet = new SortedSet<string>();
                PaletteSets[entry].Add(paletteSet);
            }
            inSet.Add(what);
        }

        /// <summary><see cref="Use"/> for an entry the level doesn't use yet in the present palette set.</summary>
        public void UseNew(int entry, string what)
        {
            if (!here.Contains((entry, paletteSet))) Use(entry, what);
        }

        /// <summary>
        /// The files an export of these uses writes, by entry: one named after the entry alone, in the colours of the first
        /// palette set that <paramref name="all"/>, every level's uses, has for it, and one (<see cref="LevelArt.FileName"/>)
        /// for each other set whose colours differ from those. So a file holds the same picture whichever export writes it.
        /// </summary>
        public IEnumerable<ArtFile> Files(ArtUses all, ArtColours colours)
        {
            foreach (int entry in Keys)
            {
                var files = new List<ArtFile>();
                int first = all.PaletteSets.TryGetValue(entry, out var sets) ? sets[0] : PaletteSets[entry][0];
                foreach (int set in PaletteSets[entry])
                {
                    string name = colours.Same(entry, first, set) ? $"{entry}" : LevelArt.FileName(entry, set);
                    var file = files.Find(f => f.Name == name);
                    if (file == null) files.Add(file = new ArtFile { Entry = entry, PaletteSet = set, Name = name });
                    file.Uses.UnionWith(In(entry, set));
                }
                foreach (var file in files) yield return file;
            }
        }
    }

    /// <summary>One picture an export writes (<see cref="ArtUses.Files"/>).</summary>
    public sealed class ArtFile
    {
        /// <summary>The entry, and the palette set (COLORS) its picture is written in.</summary>
        public int Entry, PaletteSet;
        /// <summary>The file's name without ".png".</summary>
        public string Name;
        /// <summary>Where the picture is seen in these colours.</summary>
        public readonly SortedSet<string> Uses = new SortedSet<string>();
    }

    /// <summary>Whether the pictures of RES4, RES3 or the sky look different in two palette sets of COLORS.</summary>
    public sealed class ArtColours
    {
        readonly ResFile res;
        readonly TextureLayout layout;
        readonly ColorsFile colors;
        readonly bool sprites;
        readonly Dictionary<int, bool[]> used = new Dictionary<int, bool[]>();
        readonly Dictionary<int, Palette> palettes = new Dictionary<int, Palette>();

        /// <param name="sprites">RES3: a column shape is written on its own canvas, not cut to a wall's.</param>
        public ArtColours(ResFile res, TextureLayout layout, ColorsFile colors, bool sprites)
        {
            this.res = res;
            this.layout = layout;
            this.colors = colors;
            this.sprites = sprites;
        }

        /// <summary>For pictures of another kind: <paramref name="drawn"/> gives the palette indices of an entry's pixels drawn.</summary>
        public ArtColours(ColorsFile colors, Func<int, IEnumerable<byte>> drawn)
        {
            this.colors = colors;
            this.drawn = drawn;
        }

        readonly Func<int, IEnumerable<byte>> drawn;

        /// <summary>Every pixel drawn of <paramref name="entry"/> has the same colour in both sets; transparent ones don't count.</summary>
        public bool Same(int entry, int set, int other)
        {
            if (set == other) return true;
            byte[] a = Rgb(set), b = Rgb(other);
            var shown = Used(entry);
            for (int k = 0; k < Palette.Colours; k++)
                if (shown[k] && (a[3 * k] != b[3 * k] || a[3 * k + 1] != b[3 * k + 1] || a[3 * k + 2] != b[3 * k + 2])) return false;
            return true;
        }

        byte[] Rgb(int set) => (palettes.TryGetValue(set, out var p) ? p : palettes[set] = colors.Get(set)).Rgb;

        /// <summary>The palette indices of the pixels drawn.</summary>
        bool[] Used(int entry)
        {
            if (used.TryGetValue(entry, out var indices)) return indices;
            used[entry] = indices = new bool[Palette.Colours];
            if (drawn != null)
            {
                foreach (byte k in drawn(entry)) indices[k] = true;
                return indices;
            }
            var e = res.Entries[entry];
            if (!layout.IsShape(e))
            {
                foreach (byte k in WallTexture.Decode(res, e, layout).Image.Pixels) indices[k] = true;
                return indices;
            }
            var r = ResCompression.Decode(res.ReadPayload(e), e.Compression, e.DecodedSize, out byte[] data);
            if (!r.Ok) throw new System.IO.InvalidDataException($"entry {entry}: {r.Message}");
            if (ColumnShape.IsStub(data)) return indices;
            var s = ColumnShape.Decode(data);
            int width = sprites ? s.Width : Math.Min(s.Width, WallTexture.WallWidth), height = sprites ? s.Height : Math.Min(s.Height, layout.WallHeight);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (s.Opaque[y * s.Width + x]) indices[s.Indices[y * s.Width + x]] = true;
            return indices;
        }
    }

    /// <summary>The pictures every level of a game uses.</summary>
    public sealed class LevelArt
    {
        /// <summary>RES4 and RES3 by entry. Uses begin with "L" and the level's number; a missile's have none, it flies in any level.</summary>
        public readonly ArtUses Textures = new ArtUses(), Sprites = new ArtUses();
        /// <summary>How many levels were read: all but the placeholders (LevelsFile.Placeholders).</summary>
        public int Levels { get; private set; }

        readonly GameProfile profile;
        readonly GameState g;
        readonly GameInit init;
        readonly byte[] initBytes;
        readonly ResFile res4, res3;

        LevelArt(GameProfile profile, LevelsFile levels, Func<string, byte[]> read)
        {
            this.profile = profile;
            g = GameWorld.Create(profile, levels, read);
            initBytes = read("INIT");
            init = GameInit.Parse(initBytes, profile.Init);
            res4 = ResFile.Parse(read("RES4"), "RES4");
            res3 = ResFile.Parse(read("RES3"), "RES3");
        }

        /// <summary>
        /// Every level's pictures, from the game's files alone. <paramref name="levels"/> is a file opened for this, not a
        /// running game's, and <paramref name="read"/> gives a file's bytes by name.
        /// </summary>
        public static LevelArt Of(GameProfile profile, LevelsFile levels, Func<string, byte[]> read)
        {
            var art = new LevelArt(profile, levels, read);
            var placeholder = levels.Placeholders();
            var sets = new List<int>();
            for (int n = 0; n < levels.Count; n++)
            {
                if (placeholder[n]) continue;
                var lv = art.g.LevelSource(n);
                art.g.Level = art.g.Rays.Level = n;     // the same: or the walls' animation starts anew with every frame
                art.g.Here = new LevelState(n, lv, art.g.Numbers.Groups);
                int set = PaletteSet(art.g, lv.Header, n);
                art.Textures.BeginLevel(set);
                art.Sprites.BeginLevel(set);
                art.CollectTextures(lv, $"L{n}: ");
                // in a level of regions the whole view has the colours of the one the party stands in, so its things are seen in each
                var here = (lv.Regions ?? new LevelHeader[0]).Select(h => PaletteSet(art.g, h, n)).Prepend(set).Distinct().ToList();
                foreach (int seen in here)
                {
                    art.Sprites.InPaletteSet(seen);
                    art.CollectSprites(lv, $"L{n}: ");
                }
                sets.AddRange(here.Except(sets).ToList());
                art.Levels++;
            }
            art.CollectMissiles(sets);
            return art;
        }

        /// <summary>
        /// The name, without ".png", of entry <paramref name="entry"/>'s picture in the colours of palette set
        /// <paramref name="set"/>, where they differ from those of the file named after the entry alone.
        /// </summary>
        public static string FileName(int entry, int set) => $"{entry}_p{set}";

        /// <summary>
        /// The name, without ".png", of the HD file drawn for <paramref name="entry"/> where the level shows palette set
        /// <paramref name="set"/>: the set's own if there is one, else the one named after the entry alone; null: neither.
        /// </summary>
        public static string Override(int entry, int set, Func<string, bool> exists)
        {
            foreach (string name in new[] { FileName(entry, set), $"{entry}" })
                if (exists(name)) return name;
            return null;
        }

        /// <summary>
        /// The palette set walls of <paramref name="h"/>, a level's or a region's header, are shown in, as LevelEntry sets
        /// it: the level's own, not the one a party that sees in the dark has (MenzoSight).
        /// </summary>
        public static int PaletteSet(GameState g, LevelHeader h, int level) =>
            g.Numbers.WallSetPalette >= 0 ? h.WallSet + g.Numbers.WallSetPalette : level < g.PaletteSetByLevel.Length ? g.PaletteSetByLevel[level] : 0;

        // ---- textures: what the export of one level lists too ----

        static readonly int[] StepX = { 0, 1, 0, -1 }, StepY = { 1, 0, -1, 0 };

        /// <summary>
        /// The RES4 entries of a level's wall faces that look into open cells, of its floor and ceiling tiles (M, P) and of
        /// <paramref name="overlays"/> (null: none), each in the palette set of <paramref name="g"/>'s game for its place.
        /// </summary>
        public static void Walls(ArtUses uses, GameState g, Level lv, LevelTextures textures, IEnumerable<WallOverlay> overlays, string prefix)
        {
            for (int y = 0; y < lv.Height; y++)
            for (int x = 0; x < lv.Width; x++)
            {
                var cell = lv.At(x, y);
                if (cell.IsOpen) continue;
                var own = textures.At(x, y);
                int rows = LevelTextures.Rows(own.Header), across = own.TexturesAcrossFace;
                uses.InPaletteSet(PaletteSet(g, own.Header, lv.Index));
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + StepX[k], ny = y + StepY[k];
                    if (nx < 0 || ny < 0 || nx >= lv.Width || ny >= lv.Height || !lv.At(nx, ny).IsOpen) continue;
                    int face = LevelTextures.FaceTowards(StepX[k], StepY[k]);
                    for (int row = 0; row < rows; row++)
                    for (int half = 0; half < across; half++)
                    {
                        var r = own.Resolve(cell.WallType, face, row, half);
                        if (r.Kind == FaceTextureKind.Missing || r.Kind == FaceTextureKind.Nothing) continue;
                        string where = (rows > 1 ? (row == 0 ? " lower row" : " upper row") : "") +
                                       (across > 1 ? (half == 0 ? " left half" : " right half") : "");
                        uses.Use(r.Entry, $"{prefix}wall type {cell.WallType} face {face}{where} (texture {r.Number}{(r.Kind == FaceTextureKind.Shape ? ", masked" : "")})");
                    }
                    if (cell.UpperBand && own.BandTexels > 0)
                    {
                        var band = own.ResolveBand(cell.WallType, face);
                        if (band.Kind == FaceTextureKind.Wall || band.Kind == FaceTextureKind.Shape)
                            uses.Use(band.Entry, $"{prefix}wall type {cell.WallType} face {face} upper band (texture {band.Number})");
                    }
                }
            }
            var h = lv.Header;
            uses.InPaletteSet(PaletteSet(g, h, lv.Index));
            if (!textures.PlainFloorAndCeiling)   // S: plain colours, no tiles
            {
                uses.Use(textures.TileEntry(h.FloorTile), $"{prefix}floor (tile {h.FloorTile})");
                if (h.CeilingTile >= 0) uses.Use(textures.TileEntry(h.CeilingTile), $"{prefix}ceiling (tile {h.CeilingTile})");
            }
            if (overlays != null)
                foreach (var o in overlays)
                {
                    uses.InPaletteSet(PaletteSet(g, textures.At(o.Wall.x, o.Wall.y).Header, lv.Index));
                    uses.Use(o.Entry, $"{prefix}overlay: {(o.DoorFrame ? "beside a door" : $"kind {o.Record.Kind}")} on wall ({o.Wall.x}, {o.Wall.y}) face {o.Face}");
                }
            uses.InPaletteSet(PaletteSet(g, h, lv.Index));
        }

        /// <summary>S: the floor's and the ceiling's texture in the picture behind the view, counted from <paramref name="textureBase"/>.</summary>
        public static void PictureBehind(ArtUses uses, LevelHeader h, int textureBase, bool floor, bool ceiling, string prefix)
        {
            if (floor) uses.Use(textureBase + h.FloorTexture, $"{prefix}floor in the picture behind the view (texture {h.FloorTexture})");
            if (ceiling) uses.Use(textureBase + h.CeilingTexture, $"{prefix}ceiling in the picture behind the view (texture {h.CeilingTexture})");
        }

        // ---- textures: what only the export of every level finds ----

        /// <summary>
        /// All of a level's RES4 entries: <see cref="Walls"/>, then what the view draws beside them or can come to draw from
        /// the level's data: faces towards doors and hidden ways, door frames, switches in both positions, leaves, a third
        /// row, pictures on floor and ceiling, walls a trigger list sets, and every picture of what is animated.
        /// </summary>
        void CollectTextures(Level lv, string prefix)
        {
            var textures = LevelTextures.Of(res4, lv, init, profile.Textures);
            var objects = g.Here.Objects;
            var leaves = DoorLeaves.Leaves(objects);
            var h = lv.Header;
            Walls(Textures, g, lv, textures, WallOverlays.Find(lv, textures, leaves.Keys, null), prefix);
            if (textures.PlainFloorAndCeiling)
            {
                int from = Decals.TextureBase(initBytes, profile.View.TextureBaseInitEntry);
                PictureBehind(Textures, h, from, IsTile(from + h.FloorTexture), !LevelTextures.HasSky(h) && IsTile(from + h.CeilingTexture), prefix);
            }
            else if (h.FloorTile >= profile.View.AnimatedFloorFirst && h.FloorTile <= profile.View.AnimatedFloorLast)
                for (int n = profile.View.AnimatedFloorFirst; n <= profile.View.AnimatedFloorLast; n++)
                    Textures.UseNew(textures.TileEntry(n), $"{prefix}animated floor (tile {n})");
            FacesTowardsDoorsAndHiddenWays(lv, textures, objects, prefix);
            Leaves(lv, textures, leaves, prefix);
            foreach (var action in lv.TriggerLists.SelectMany(t => t.Actions))
                if (action.Operation == 4 && action.X < lv.Width && action.Y < lv.Height && (action.Argument & 0x3F) != 0)
                    for (int face = 0; face < 4; face++)
                        Face(Region(lv, textures, action.X, action.Y), action.Argument & 0x3F, face, 0, lv.At(action.X, action.Y).UpperBand, $"{prefix}wall set by a trigger list");
            WallPictures(lv, textures, leaves.Keys, objects, prefix);     // after those: it opens walls
            Textures.InPaletteSet(PaletteSet(g, h, lv.Index));
            AnimatedWalls(lv, textures, prefix);
            FloorPictures(lv, objects, prefix);      // last: it changes the records
        }

        bool IsTile(int entry) => entry >= 0 && entry < res4.Entries.Count && profile.Textures.IsTile(res4.Entries[entry]);

        /// <summary>The textures cell (<paramref name="x"/>, <paramref name="y"/>) has, the uses from now on in its palette set.</summary>
        LevelTextures Region(Level lv, LevelTextures textures, int x, int y)
        {
            var own = textures.At(x, y);
            Textures.InPaletteSet(PaletteSet(g, own.Header, lv.Index));
            return own;
        }

        /// <summary>One face of a wall type in every row and half, with its band.</summary>
        void Face(LevelTextures own, int wallType, int face, int offset, bool band, string what)
        {
            void New(FaceTexture r)
            {
                if (r.Kind == FaceTextureKind.Wall || r.Kind == FaceTextureKind.Shape) Textures.UseNew(r.Entry, $"{what} (wall type {wallType} face {face}, texture {r.Number})");
            }
            for (int row = 0; row < LevelTextures.Rows(own.Header); row++)
            for (int half = 0; half < own.TexturesAcrossFace; half++)
                New(own.Resolve(wallType, face, row, half, offset));
            if (band && own.BandTexels > 0) New(own.ResolveBand(wallType, face, offset));
        }

        /// <summary>
        /// The faces the party can stand before: towards an open cell, a leaf, or a wall it can walk into (S, P an illusion,
        /// M a wall that vanishes; a passable one; one a trigger list opens), each with the texture it takes there (<see cref="DoorLeaves.Face"/>).
        /// </summary>
        void FacesTowardsDoorsAndHiddenWays(Level lv, LevelTextures textures, CellObjects objects, string prefix)
        {
            var opened = new HashSet<(int, int)>(OpenedWalls(lv));
            bool Entered(int x, int y) => lv.At(x, y) is var c && (c.IsOpen || c.DoorLeaf || c.Illusion || c.VanishingWall || c.Passable) || opened.Contains((x, y));
            for (int y = 0; y < lv.Height; y++)
            for (int x = 0; x < lv.Width; x++)
            {
                var cell = lv.At(x, y);
                if (cell.IsOpen || cell.DoorLeaf) continue;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + StepX[k], ny = y + StepY[k];
                    if (nx < 0 || ny < 0 || nx >= lv.Width || ny >= lv.Height || !Entered(nx, ny)) continue;
                    int face = LevelTextures.FaceTowards(StepX[k], StepY[k]);
                    var own = Region(lv, textures, x, y);
                    var src = textures.PlainFloorAndCeiling ? DoorLeaves.Face(objects, x, y, face) : new FaceSource { WallType = cell.WallType };
                    string what = prefix + (src.WallType != cell.WallType ? "door frame" : src.Offset != 0 ? "switch" : "wall by a door or a hidden way");
                    Face(own, src.WallType, face, src.Offset, cell.UpperBand, what);
                    if (textures.PlainFloorAndCeiling && cell.Passable && src.WallType == cell.WallType && objects.Find(x, y)?.Kind == CellObjects.KindSwitch)
                        Face(own, src.WallType, face, src.Offset ^ 1, cell.UpperBand, $"{prefix}switch, its other position");
                    Textures.UseNew(own.ThirdRowEntry(x, y), $"{prefix}third row of a wall");
                }
            }
        }

        /// <summary>The wall cells a trigger list of the level opens.</summary>
        static IEnumerable<(int x, int y)> OpenedWalls(Level lv) =>
            lv.TriggerLists.SelectMany(t => t.Actions).Where(a => a.Operation == 4 && a.X < lv.Width && a.Y < lv.Height && (a.Argument & 0x3F) == 0).Select(a => ((int)a.X, (int)a.Y));

        /// <summary>
        /// The pictures records put on walls once the switches that can be used are flipped (<see cref="WorldClicks.Flip"/>;
        /// enabled from the start or by a trigger list, so none for the many that only decorate a wall), and what the
        /// story turns them and the walls into (<see cref="WorldRules.StoryWalls"/>), in both positions; also those only
        /// seen from where a trigger list opens the wall. Leaves the level so changed.
        /// </summary>
        void WallPictures(Level lv, LevelTextures textures, ICollection<(int x, int y)> doorCells, CellObjects objects, string prefix)
        {
            var enabled = new HashSet<CellRecord>(lv.TriggerLists.SelectMany(t => t.Actions).Where(a => a.Operation == 0).Select(a => objects.Find(a.X, a.Y)));
            var switches = lv.Records.Where(r => r.Kind == CellObjects.KindSwitch && (r.Enabled || enabled.Contains(r))).ToList();
            void Flipped(string what)
            {
                foreach (var sw in switches) WorldClicks.Flip(g.Clicks, sw);
                Shown(what);
            }
            void Shown(string what)
            {
                foreach (var o in WallOverlays.Find(lv, textures, doorCells, null))
                {
                    Region(lv, textures, o.Wall.x, o.Wall.y);
                    Textures.UseNew(o.Entry, $"{prefix}{what} on wall ({o.Wall.x}, {o.Wall.y}) face {o.Face}");
                }
            }
            Flipped("switch, its other position,");
            Flipped("switch");      // back
            foreach (var (x, y) in OpenedWalls(lv).ToList()) lv.SetWallType(x, y, 0);
            Shown("picture seen through an opened wall");
            Flipped("switch, its other position,");
            Flipped("switch");
            if (profile.World.StoryWalls == null) return;
            profile.World.StoryWalls(g);
            var walls = new ArtUses();
            Walls(walls, g, lv, textures, null, prefix);
            foreach (int entry in walls.Keys)
                foreach (int set in walls.PaletteSets[entry])
                {
                    Textures.InPaletteSet(set);
                    Textures.UseNew(entry, $"{walls.In(entry, set).First()}, changed by the story");
                }
            Shown("picture changed by the story");
            Flipped("picture changed by the story, its other position,");
        }

        void Leaves(Level lv, LevelTextures textures, Dictionary<(int x, int y), LeafKind> leaves, string prefix)
        {
            foreach (var (at, kind) in leaves)
            {
                var own = Region(lv, textures, at.x, at.y);
                var cell = lv.At(at.x, at.y);
                var axis = DoorLeaves.Axis(lv, at.x, at.y);
                if (axis != LeafAxis.PassageY) Face(own, cell.WallType, DoorLeaves.TextureFace(lv, LeafAxis.PassageX), 0, cell.UpperBand, $"{prefix}door leaf");
                if (axis == LeafAxis.PassageY || axis == LeafAxis.Both) Face(own, cell.WallType, DoorLeaves.TextureFace(lv, LeafAxis.PassageY), 0, cell.UpperBand, $"{prefix}door leaf");
                if (kind != LeafKind.Door || own.Header.WallSet != lv.Layout.PictureDoorsWallSet) continue;
                for (int n = 1; n <= DoorLeaves.Pictures; n++)
                {
                    Textures.UseNew(own.WallSetStart + lv.Layout.PictureDoorLow + n, $"{prefix}door leaf opening, left half, picture {n}");
                    Textures.UseNew(own.WallSetStart + lv.Layout.PictureDoorHigh + n, $"{prefix}door leaf opening, right half, picture {n}");
                }
            }
        }

        /// <summary>In the uses of an animated wall's further pictures: before the entry the wall was built with.</summary>
        public const string InTurnWith = "in turn with entry ";

        /// <summary>The drawn frames after which every animated wall is back at its first picture.</summary>
        const int AnimationFrames = 24;

        /// <summary>The pictures the level's walls change to (<see cref="WorldRules.AnimateWalls"/>), found as the view finds them: by the texture a face was built with.</summary>
        void AnimatedWalls(Level lv, LevelTextures textures, string prefix)
        {
            var animate = profile.World.AnimateWalls;
            if (animate == null) return;
            var built = new HashSet<int>(Textures.Here);
            void Shown(int own, int now)
            {
                if (now != own && built.Contains(own) && now < res4.Entries.Count && (profile.Textures.IsWall(res4.Entries[now]) || profile.Textures.IsShape(res4.Entries[now])))
                    Textures.UseNew(now, $"{prefix}animated wall, {InTurnWith}{own}");
            }
            if (lv.Header.TextureTables.Length >= 4)
            {
                var before = WallTextureFrames.Copy(lv.Header.TextureTables);
                var shown = new Dictionary<int, int>();
                for (int frame = 0; frame < AnimationFrames; frame++)
                {
                    animate(g);
                    WallTextureFrames.Shown(before, lv.Header.TextureTables, shown);
                    foreach (var kv in shown) Shown(kv.Key, kv.Value);
                }
                return;
            }
            var rule = lv.Regions != null ? lv.Layout.Regions : null;
            for (int r = 0; r < textures.Regions.Count; r++)
            {
                if (rule != null)       // the party stands in the region
                {
                    g.PartyX = r / rule.RegionsAcross * rule.CellsAcross << 16;
                    g.PartyY = r % rule.RegionsAcross * rule.CellsAcross << 16;
                }
                var region = textures.Regions[r];
                Textures.InPaletteSet(PaletteSet(g, region.Header, lv.Index));
                g.WallSwaps = null;
                for (int frame = 0; frame < AnimationFrames; frame++)
                {
                    animate(g);
                    if (g.WallSwaps != null)
                        foreach (var kv in g.WallSwaps) Shown(region.WallSetStart + kv.Key, region.WallSetStart + kv.Value);
                }
            }
            Textures.InPaletteSet(PaletteSet(g, lv.Header, lv.Index));
        }

        /// <summary>The pictures on floor and ceiling, those too that only show once a record is switched on or a pit opens.</summary>
        void FloorPictures(Level lv, CellObjects objects, string prefix)
        {
            var rule = lv.Layout.Decals;
            if (rule == null) return;
            foreach (var r in lv.Records)
            {
                if ((r.Flags & rule.DecalFlag) == 0) continue;
                if (r.Kind == rule.KindNeedingFlag) r.Flags |= (byte)rule.KindFlag;
                if (r.Kind == rule.PitKind) r.Flags |= 5;
            }
            int from = Decals.TextureBase(initBytes, rule.TextureBaseInitEntry);
            foreach (var d in Decals.Find(objects, rule, from))
                if (IsTile(d.Entry)) Textures.UseNew(d.Entry, $"{prefix}picture on the {(d.Ceiling ? "ceiling" : "floor")} at ({d.X}, {d.Y})");
        }

        // ---- sprites ----

        readonly Dictionary<int, bool> drawn = new Dictionary<int, bool>();
        readonly Dictionary<(SpriteKind, int, int), List<(int Entry, string What)>> pictures = new Dictionary<(SpriteKind, int, int), List<(int, string)>>();

        /// <summary>RES3 entry <paramref name="entry"/> is a picture with something on it.</summary>
        bool Drawn(int entry)
        {
            if (drawn.TryGetValue(entry, out bool known)) return known;
            bool shape = entry >= 0 && entry < res3.Entries.Count && profile.Textures.IsShape(res3.Entries[entry]);
            if (shape)
            {
                var e = res3.Entries[entry];
                shape = ResCompression.Decode(res3.ReadPayload(e), e.Compression, e.DecodedSize, out byte[] data).Ok && !ColumnShape.IsStub(data);
            }
            return drawn[entry] = shape;
        }

        /// <summary>
        /// The pictures of the figures, fixtures and floor items the level is stored with, of the figures its trigger lists
        /// create (operation 13), and of what the story makes of them (<see cref="WorldRules.Becomes"/>).
        /// </summary>
        void CollectSprites(Level lv, string prefix)
        {
            foreach (var s in lv.NpcSpawns.GroupBy(s => s.Type).Select(same => same.First()))
                Add(SpriteKind.Monster, (ushort)s.Type, prefix, () =>
                {
                    var m = LevelEntry.PlaceMonster(g, lv, s);
                    g.Numbers.Records.Placed(g, LifeKind.Figure, m, s);
                    m.Absent = false;       // P's figures in the ground, too, until they come up
                    if (g.DrawTables.Hidden != null && g.DrawTables.Hidden(m)) m.Flags &= ~ProphetFigures.HiddenBit;
                    return m;
                });
            foreach (int type in lv.ObjectSpawns.Select(s => (int)(ushort)s.Type).Distinct())
                Add(SpriteKind.Fixture, type, prefix, () => new PlacedObject { Type = type });
            foreach (int type in lv.ItemSpawns.Select(s => (int)(ushort)SpriteFrames.FloorItemType(s.Type, profile.Sprites)).Distinct())
                Add(SpriteKind.FloorItem, type, prefix, () => new PlacedObject { Type = type });
            var created = lv.TriggerLists.SelectMany(t => t.Actions).Where(a => a.Operation == 13).Select(a => (int)a.Argument).Distinct().ToList();
            foreach (int type in created) Add(SpriteKind.Monster, type, prefix, () => Created(type));
            if (profile.World.Becomes == null) return;
            var all = lv.NpcSpawns.Select(s => (SpriteKind.Monster, (int)(ushort)s.Type)).Concat(lv.ObjectSpawns.Select(s => (SpriteKind.Fixture, (int)(ushort)s.Type)))
                        .Concat(created.Select(type => (SpriteKind.Monster, type))).Distinct();
            foreach (var (kind, type) in all)
                foreach (var shape in profile.World.Becomes(g, kind, type).ToList())
                    Add(shape.Kind, shape.Type, prefix, () => shape.Kind == SpriteKind.Monster ? Created(shape.Type) : new PlacedObject { Type = shape.Type }, shape.Passing);
        }

        /// <summary>A figure as the game creates one in a level (M, P; S creates none).</summary>
        PlacedObject Created(int type) => new PlacedObject { Type = type, Flags = g.TypeNumbered(type).Flags, Walk = new FigureWalkState() };

        /// <summary>The missiles' pictures, on a level of one wall row and of two, in all <paramref name="sets"/>: a missile flies in any level.</summary>
        void CollectMissiles(List<int> sets)
        {
            foreach (byte twoRows in new byte[] { 0, 1 })
            {
                g.Here.Data.Header.TwoRowsFlag = twoRows;
                pictures.Clear();
                foreach (int set in sets)
                {
                    Sprites.InPaletteSet(set);
                    for (int type = 0; type < g.DrawTables.MissileTypes.Length; type++)
                        Add(SpriteKind.Missile, type, "", () => new PlacedObject { Type = type });
                }
            }
        }

        void Add(SpriteKind kind, int type, string prefix, Func<PlacedObject> make, int passing = -1)
        {
            if (!pictures.TryGetValue((kind, type, passing), out var list))
            {
                int own = kind == SpriteKind.Monster ? g.TypeNumbered(type).ImageBase : 0;
                if (passing >= 0) g.TypeNumbered(type).ImageBase = passing;
                pictures[(kind, type, passing)] = list = PicturesOf(kind, make(), passing >= 0);
                if (passing >= 0) g.TypeNumbered(type).ImageBase = own;
            }
            foreach (var (entry, what) in list) Sprites.Use(entry, prefix + what);
        }

        /// <summary>The place an object is put at and how far from it the eye goes round it, in 16.16 cells; the number of steps shows every view of 16.</summary>
        const int Middle = 512 << 16, Away = 256 << 16, EyeSteps = 64;

        /// <summary>
        /// Every picture an object shows in any state and frame from any side, by the rules of the view for what its draw list
        /// does not hold (<see cref="SightPictures"/>); <paramref name="passing"/>: only standing, while an animation of the
        /// story runs through a figure's pictures.
        /// </summary>
        List<(int Entry, string What)> PicturesOf(SpriteKind kind, PlacedObject o, bool passing)
        {
            var list = new List<(int, string)>();
            var seen = new HashSet<int>();
            var t = g.DrawTables;
            void Shows(int entry, string what)
            {
                if (seen.Add(entry) && Drawn(entry)) list.Add((entry, what));
            }
            o.Row = o.Col = Middle;
            g.Here.Monsters.Clear();
            g.Here.Fixtures.Clear();
            g.Here.FloorItems.Clear();
            g.Missiles.Clear();
            (kind == SpriteKind.Monster ? g.Here.Monsters : kind == SpriteKind.Fixture ? g.Here.Fixtures : kind == SpriteKind.FloorItem ? g.Here.FloorItems : g.Missiles).Add(o);
            g.MissileCount = g.Missiles.Count;
            string name = kind switch
            {
                SpriteKind.Monster => $"Figure {o.Type} {g.TypeNumbered(o.Type).Name}",
                SpriteKind.Fixture => $"Object {o.Type}",
                SpriteKind.FloorItem => $"Item {o.Type} {(o.Type < g.ItemTypes.Count ? g.ItemTypes[o.Type].Name : "")}",
                _ => $"Missile {o.Type}",
            };
            int last = kind == SpriteKind.Monster ? LastPicture(o) : int.MaxValue;
            foreach (var (pose, own) in passing ? new[] { ("changing", true) } : kind == SpriteKind.Monster ? FigurePoses(o) : Frames(kind, o))
            {
                string what = $"{name}, {pose}";
                foreach (bool sees in new[] { false, true })
                {
                    g.Rays.SeesInvisible = sees;
                    for (int e = 0; e < EyeSteps; e++)
                    {
                        double at = e * 2 * Math.PI / EyeSteps;
                        int x = Middle + (int)(Away * Math.Sin(at)), y = Middle + (int)(Away * Math.Cos(at));
                        var p = kind == SpriteKind.Monster ? SightPictures.Figure(g, null, 0, x, y)
                              : kind == SpriteKind.Missile ? SightPictures.Missile(g, null, 0, x, y) : SightPictures.Placed(g, kind, 0, x, y);
                        if (own || p.Image <= last) Shows(p.Image, what);
                        if (own || p.UpperImage <= last) Shows(p.UpperImage, $"{what}, upper layer");
                        Shows(p.HaloImage, $"{name}, glow");
                        Shows(p.ShadowImage, $"{name}, shadow");
                    }
                    if (kind != SpriteKind.Monster) break;
                }
                if (kind == SpriteKind.Monster && t.FigurePicture == null && o.State == 3)       // the other of the two hit pictures (DrawList.CollectMonsters)
                {
                    int other = DrawList.FigureImage(t, g.TypeNumbered(o.Type), o, 1);
                    if (o.Type == t.TwoLayerFigure) Shows(other + DrawList.TwoLayerFigureUpper, $"{what}, upper layer");
                    if (own || other <= last) Shows(other, what);
                }
            }
            if (kind == SpriteKind.Missile && Array.IndexOf(t.FlickeringMissiles, o.Type) >= 0)
                for (int coin = 0; coin < 2; coin++)
                    Shows(t.SpriteBase[(int)kind] + DrawScene.TypeIn(t.MissileTypes, o.Type).ShapeBase + t.FlickerPicture + coin, $"{name}, flickering");
            return list;
        }

        /// <summary>The last picture before the next figure type's: a type without pictures for a state would show its neighbour's.</summary>
        int LastPicture(PlacedObject m)
        {
            int own = g.TypeNumbered(m.Type).ImageBase, first = g.DrawTables.SpriteBase[(int)SpriteKind.Monster];
            var after = g.MonsterTypes.Where(t => t != null && t.ImageBase > own).Select(t => first + t.ImageBase);
            int fixtures = g.DrawTables.SpriteBase[(int)SpriteKind.Fixture];
            return after.Append(fixtures > first + own ? fixtures : int.MaxValue).Min() - 1;
        }

        /// <summary>The frames of a fixture, item or missile, set one after the other in <paramref name="o"/>.</summary>
        IEnumerable<(string Pose, bool Own)> Frames(SpriteKind kind, PlacedObject o)
        {
            int frames = kind == SpriteKind.Fixture ? DrawScene.TypeIn(g.DrawTables.FixtureTypes, o.Type).Frames
                       : kind == SpriteKind.Missile ? DrawScene.TypeIn(g.DrawTables.MissileTypes, o.Type).Frames : 1;
            if (kind == SpriteKind.Fixture && o.Type == g.Numbers.SecretDoorFixture) frames = Math.Max(frames, 2);     // open
            var more = g.DrawTables.MorePoses?.Invoke(kind, o).Select(p => p.Frame) ?? Enumerable.Empty<int>();
            foreach (int f in Enumerable.Range(0, Math.Max(1, frames)).Union(more).ToArray())
            {
                o.Frame = f;
                if (f > 7 || f < 0) o.WideFrame = f;     // more than its bits hold, or pictures before its own
                yield return ($"frame {f}", true);
            }
        }

        /// <summary>
        /// The states and frames of a figure, set one after the other in <paramref name="m"/>; Own: the pictures are the type's
        /// for certain (standing and walking), not only up to <see cref="LastPicture"/>.
        /// </summary>
        IEnumerable<(string Pose, bool Own)> FigurePoses(PlacedObject m)
        {
            var t = g.DrawTables;
            var type = g.TypeNumbered(m.Type);
            int frames = Math.Max(1, type.Frames);
            m.Flags |= PlacedObject.GlowBit;
            if (m.Walk == null && m.Type == t.TwoLayerFigure)
            {
                // its modes and states share one row of pictures (DrawList.FigureImage), which its upper layer follows
                for (int top = 0; top < 4; top++)
                for (int state = 0; state < 4; state++)
                for (int f = 0; f < 6; f++)
                {
                    (m.Top, m.State, m.Frame) = (top, state, f);
                    yield return ($"mode {top}, state {state}", true);
                }
                yield break;
            }
            if (m.Walk == null)
            {
                bool rows = m.Type == t.ModeRowFigure;
                if (rows) m.Flags |= PlacedObject.AmbientBit;
                for (int row = 0; row < (rows ? 4 : 1); row++)
                for (int f = 0; f < frames; f++)
                {
                    (m.Top, m.Frame) = (row, f);
                    yield return ($"standing or walking, frame {f}", !rows);
                }
                (m.Top, m.Frame) = (0, 0);
                foreach (var (state, pose) in new[] { (1, "attacking"), (2, "after the attack"), (3, "hit") })
                {
                    m.State = state;
                    yield return (pose, false);
                }
                yield break;
            }
            for (int f = 0; f < frames; f++)
            {
                (m.Walk.State, m.Walk.Frame) = (0, f);
                yield return ($"standing or walking, frame {f}", true);
            }
            for (int attack = 1; attack <= 2; attack++)
                for (int f = 0; f < type.Attack(attack).Pictures; f++)
                {
                    (m.Walk.State, m.Walk.Frame) = (attack, f);
                    yield return ($"attack {attack}, picture {f}", false);
                }
            for (int f = 0; f < 4; f++)
            {
                (m.Walk.State, m.Walk.Frame) = (FigureWalkState.Dying, f);
                yield return ($"hit and dying, picture {f}", false);
            }
            foreach (var (state, f) in (t.MorePoses?.Invoke(SpriteKind.Monster, m) ?? Enumerable.Empty<(int, int)>()).ToArray())
            {
                (m.Walk.State, m.Walk.Frame) = (state, f);
                yield return ($"its own movement, picture {f}", false);
            }
            (m.Walk.State, m.Walk.Frame) = (0, 0);
            m.Dead = true;
            yield return ("dead", true);
            m.Dead = false;
        }
    }
}
