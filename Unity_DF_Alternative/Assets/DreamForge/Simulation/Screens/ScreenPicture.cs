// SPDX-License-Identifier: GPL-3.0-only
// One whole picture from a game's RES file with its palette, for screens of the engine such as the game list.
using System;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>A picture in a game's files: RES file number (RES0, RES1 ...), entry, and the COLORS palette it is shown with.</summary>
    public sealed class ScreenPicture
    {
        public int Group, Entry, Palette;

        /// <summary>
        /// Reads the picture from <paramref name="game"/>'s files (data-path.txt) as RGBA, top row first. Returns null and
        /// sets <paramref name="error"/> when a file is missing or the entry is no picture; never throws, and the error
        /// names files and entries, never their contents.
        /// </summary>
        public byte[] Read(string game, out int width, out int height, out string error)
        {
            width = height = 0;
            string resName = "RES" + Group;
            try
            {
                string resPath = DataPaths.Resolve(game, resName, null, out error);
                if (resPath == null) return null;
                string colorsPath = DataPaths.Resolve(game, "COLORS", null, out error);
                if (colorsPath == null) return null;
                var res = ResFile.Open(resPath);
                if (Entry < 0 || Entry >= res.Entries.Count)
                {
                    error = $"{resName} has no entry {Entry}";
                    return null;
                }
                var sheet = SpriteSheet.Decode(res.ReadEntry(res.Entries[Entry]));
                return sheet.ToRgbaImage(ColorsFile.Open(colorsPath).Get(Palette), out width, out height);
            }
            catch (Exception e)
            {
                error = $"{resName} entry {Entry}: {e.GetType().Name}: {e.Message}";
                return null;
            }
        }
    }
}
