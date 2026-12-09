// SPDX-License-Identifier: GPL-3.0-only
// What one game sets; the layers below take these values as parameters (docs/architecture.md, "Layers").
using System;
using DreamForge.Formats;

namespace DreamForge.Games
{
    public sealed class GameProfile
    {
        /// <summary>The game's key in data-path.txt: strahd, menzo or prophet.</summary>
        public string Key;
        /// <summary>Sizes of the parts of one level in LEVELS.DAT.</summary>
        public LevelLayout Levels;
        /// <summary>How RES4 stores walls, tiles and column shapes.</summary>
        public TextureLayout Textures;

        public static GameProfile ForKey(string key)
        {
            switch (key?.Trim().ToLowerInvariant())
            {
                case "strahd": return StrahdsPossession.Profile;
                case "menzo": return Menzoberranzan.Profile;
                case "prophet": return StoneProphet.Profile;
                default: throw new ArgumentException($"unknown game '{key}'");
            }
        }
    }
}
