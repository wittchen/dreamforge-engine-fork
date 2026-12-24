// SPDX-License-Identifier: GPL-3.0-only
// Which sky pictures the levels of a game show and in which colours, for the export of the originals (docs/hd-textures.md,
// "Sky").
using System;
using System.Linq;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class HdSkyArt
    {
        /// <summary>
        /// The entries of the sky pictures' file (<see cref="ViewLayout.SkyPictures"/>) every level's sky can show at any hour,
        /// each in the palette sets of the levels, in a level of regions of the regions; empty for a game without a sky.
        /// <paramref name="levels"/> is a file opened for this, not a running game's, <paramref name="read"/> gives a file's
        /// bytes by name.
        /// </summary>
        public static ArtUses Uses(GameProfile profile, LevelsFile levels, Func<string, byte[]> read)
        {
            var uses = new ArtUses();
            var v = profile.View;
            if (v?.SkyPictures == null) return uses;
            var g = GameWorld.Create(profile, levels, read);
            var sets = GameInit.Parse(read("INIT"), profile.Init).SkySets;
            var file = ResFile.Parse(read(v.SkyPictures), v.SkyPictures);
            var placeholder = levels.Placeholders();
            for (int n = 0; n < levels.Count; n++)
            {
                if (placeholder[n]) continue;
                var lv = g.LevelSource(n);
                foreach (var h in lv.Regions ?? new[] { lv.Header })
                {
                    if (h.Sky >= sets.Length || h.CeilingColour == v.SkyColourCeiling) continue;     // none, or the sky colour
                    uses.InPaletteSet(LevelArt.PaletteSet(g, h, n));
                    Sky(sets[h.Sky], $"L{n}: ");
                }
            }
            return uses;

            void Sky(SkySet set, string prefix)
            {
                void Use(int entry, string what)
                {
                    var p = ViewSky.Read(file, v.SkyPictures, entry);
                    if (!p.IsEmpty) uses.Use(p.Entry, prefix + what);
                }
                for (int row = 0; row < (v.OneRowOfSkyTiles ? 1 : 3); row++)
                for (int k = 0; k < ViewSky.TileVariants; k++)
                    Use(set.TileBase + row * ViewSky.TileStep + k, $"cloud tile{(v.OneRowOfSkyTiles ? "" : row == 0 ? " by day" : row == 1 ? " at dusk" : " by night")}");
                Use(ViewSky.Entry(v, set, 0, v.SunPicture), "sun");
                for (int k = 0; k < SkyClock.NightPictures; k++) Use(ViewSky.Entry(v, set, 0, k), "moon");
                foreach (var o in set.Objects.Skip(1).TakeWhile(o => o.Picture != 0)) Use(ViewSky.Entry(v, set, 1, o.Picture), "mountain or cloud");
                for (int k = v.SkyFlashFirst; k >= 0 && k <= v.SkyFlashLast; k++) Use(k, "lightning");
            }
        }

        /// <summary>Whether a sky picture looks different in two palette sets of <paramref name="colors"/>.</summary>
        public static ArtColours Colours(ResFile file, string name, ColorsFile colors) => new ArtColours(colors, entry =>
        {
            var p = ViewSky.Read(file, name, entry);
            return Enumerable.Range(0, p.Width * p.Height).Where(i => p.Opaque(i % p.Width, i / p.Width)).Select(i => p.Pixels[p.Start + i]);
        });
    }
}
