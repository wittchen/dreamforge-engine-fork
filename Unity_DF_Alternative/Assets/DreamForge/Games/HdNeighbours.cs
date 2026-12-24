// SPDX-License-Identifier: GPL-3.0-only
// Which wall pictures of RES4 meet in the levels of a game, for tools/hd_upscale.py --neighbours (docs/hd-textures.md,
// "Upscaling the exports"): enlarged beside what lies next to it in the game, a picture's edges fit there.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public sealed class HdNeighbours
    {
        const int Left = 0, Right = 1, Above = 2, Below = 3, None = -1;

        // How much a place counts: a wall that faces an open cell, the pictures of a door that opens, and a face of a wall
        // type of the level whether or not it is seen anywhere, which only decides where nothing else does.
        const int Seen = 1000, Door = 500, Type = 1;

        readonly Dictionary<(int Entry, int Side), Dictionary<int, int>> counts = new Dictionary<(int, int), Dictionary<int, int>>();
        readonly ArtUses exported;

        HdNeighbours(ArtUses exported) => this.exported = exported;

        /// <summary>
        /// For each of <paramref name="textures"/>, every level's RES4 entries (<see cref="LevelArt.Textures"/>), that stands in a
        /// wall: the entry most often left, right, above and below it as the party sees them, -1 for none. A wall of which only one side
        /// is known has the same on the other. An animated wall's further pictures have the neighbours of the one they take turns
        /// with. <paramref name="levels"/> and <paramref name="read"/> as for <see cref="LevelArt.Of"/>.
        /// </summary>
        public static SortedDictionary<int, int[]> Of(GameProfile profile, LevelsFile levels, Func<string, byte[]> read, ArtUses textures)
        {
            var n = new HdNeighbours(textures);
            var g = GameWorld.Create(profile, levels, read);
            var init = GameInit.Parse(read("INIT"), profile.Init);
            var res4 = ResFile.Parse(read("RES4"), "RES4");
            var placeholder = levels.Placeholders();
            for (int k = 0; k < levels.Count; k++)
            {
                if (placeholder[k]) continue;
                var lv = g.LevelSource(k);
                n.Collect(lv, LevelTextures.Of(res4, lv, init, profile.Textures));
            }
            return n.MostFrequent();
        }

        /// <summary>The list as hd_upscale.py reads it: "entry left right above below", tab-separated, "-" for none.</summary>
        public static string List(SortedDictionary<int, int[]> neighbours)
        {
            var sb = new StringBuilder("# entry left right above below\n");
            foreach (var (entry, around) in neighbours)
                sb.Append(string.Join("\t", around.Prepend(entry).Select(e => e == None ? "-" : e.ToString(CultureInfo.InvariantCulture)))).Append('\n');
            return sb.ToString();
        }

        void Collect(Level lv, LevelTextures textures)
        {
            bool Wall(int x, int y) => x >= 0 && y >= 0 && x < lv.Width && y < lv.Height && !lv.At(x, y).IsOpen;
            bool Open(int x, int y) => x >= 0 && y >= 0 && x < lv.Width && y < lv.Height && lv.At(x, y).IsOpen;
            var types = new HashSet<(LevelTextures, int)>();
            for (int y = 0; y < lv.Height; y++)
            for (int x = 0; x < lv.Width; x++)
            {
                var cell = lv.At(x, y);
                if (cell.IsOpen && !cell.DoorLeaf) continue;
                var own = textures.At(x, y);
                bool newType = types.Add((own, cell.WallType));
                for (int face = 0; face < 4; face++)
                {
                    if (newType) Face(own, cell.WallType, face, Type);
                    var (dx, dy) = DoorLeaves.Towards(face);
                    if (!Open(x + dx, y + dy)) continue;
                    Face(own, cell.WallType, face, Seen);
                    int band = Band(lv, own, x, y, face);
                    Pair(band, Below, Entry(own, cell.WallType, face, LevelTextures.Rows(own.Header) - 1, 0), Seen);
                    // The wall to the viewer's right: who looks towards y + 1 has x + 1 there (LevelGeometryBuilder). The one to
                    // the left finds this one as its own right.
                    int rx = x - dy, ry = y + dx;
                    if (!Wall(rx, ry) || !Open(rx + dx, ry + dy)) continue;
                    var right = textures.At(rx, ry);
                    for (int row = 0; row < Math.Min(LevelTextures.Rows(own.Header), LevelTextures.Rows(right.Header)); row++)
                        Pair(Entry(own, cell.WallType, face, row, own.TexturesAcrossFace - 1), Right, Entry(right, lv.At(rx, ry).WallType, face, row, 0), Seen);
                    Pair(band, Right, Band(lv, right, rx, ry, face), Seen);
                }
            }
            foreach (var own in textures.Regions)
                if (!textures.PlainFloorAndCeiling && own.Header.WallSet == lv.Layout.PictureDoorsWallSet)
                    for (int i = 1; i <= DoorLeaves.Pictures; i++)
                        Pair(own.WallSetStart + lv.Layout.PictureDoorLow + i, Right, own.WallSetStart + lv.Layout.PictureDoorHigh + i, Door);
        }

        /// <summary>The pictures of one face: its halves side by side, its rows on each other.</summary>
        void Face(LevelTextures own, int wallType, int face, int weight)
        {
            int rows = LevelTextures.Rows(own.Header);
            for (int row = 0; row < rows; row++)
            for (int half = 0; half < own.TexturesAcrossFace; half++)
            {
                int entry = Entry(own, wallType, face, row, half);
                if (half > 0) Pair(Entry(own, wallType, face, row, half - 1), Right, entry, weight);
                if (row > 0) Pair(Entry(own, wallType, face, row - 1, half), Above, entry, weight);
            }
        }

        static int Entry(LevelTextures own, int wallType, int face, int row, int half) => Entry(own.Resolve(wallType, face, row, half));

        static int Band(Level lv, LevelTextures own, int x, int y, int face) =>
            lv.At(x, y).UpperBand && own.BandTexels > 0 ? Entry(own.ResolveBand(lv.At(x, y).WallType, face)) : None;

        static int Entry(FaceTexture t) => t.Kind == FaceTextureKind.Wall || t.Kind == FaceTextureKind.Shape ? t.Entry : None;

        /// <summary><paramref name="other"/> lies on side <paramref name="side"/> of <paramref name="entry"/>, and so that one on the opposite side of it.</summary>
        void Pair(int entry, int side, int other, int weight)
        {
            if (!exported.ContainsKey(entry) || !exported.ContainsKey(other)) return;
            Add(entry, side, other);
            Add(other, side ^ 1, entry);

            void Add(int of, int at, int what)
            {
                if (!counts.TryGetValue((of, at), out var found)) counts[(of, at)] = found = new Dictionary<int, int>();
                found[what] = (found.TryGetValue(what, out int n) ? n : 0) + weight;
            }
        }

        SortedDictionary<int, int[]> MostFrequent()
        {
            var all = new SortedDictionary<int, int[]>();
            foreach (int entry in counts.Keys.Select(k => k.Entry).Distinct())
            {
                // of several as frequent: itself, else the lowest
                int Most(int side) => !counts.TryGetValue((entry, side), out var found) ? None :
                    found.OrderByDescending(f => f.Value).ThenByDescending(f => f.Key == entry).ThenBy(f => f.Key).First().Key;
                int left = Most(Left), right = Most(Right);
                if (left == None) left = right != None ? right : entry;
                if (right == None) right = left;
                all[entry] = new[] { left, right, Most(Above), Most(Below) };
            }
            foreach (var (entry, uses) in exported)
            {
                if (all.ContainsKey(entry)) continue;
                foreach (string use in uses)
                {
                    int at = use.IndexOf(LevelArt.InTurnWith, StringComparison.Ordinal);
                    int first = at < 0 ? None : int.Parse(use.Substring(at + LevelArt.InTurnWith.Length), CultureInfo.InvariantCulture);
                    if (!all.TryGetValue(first, out var around)) continue;
                    all[entry] = around.Select((e, side) => side <= Right && e == first ? entry : e).ToArray();
                    break;
                }
            }
            return all;
        }
    }
}
