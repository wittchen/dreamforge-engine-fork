// SPDX-License-Identifier: GPL-3.0-only
// What one game sets; the layers below take these values as parameters (docs/architecture.md, "Layers").
using System;
using DreamForge.Formats;
using DreamForge.Simulation;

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
        /// <summary>Where the fields of an NPCS.DAT record sit; null = M and P.</summary>
        public NpcTypeLayout NpcTypes;
        /// <summary>Where INIT keeps sprite bases, object types and wall sets; null = M.</summary>
        public GameInitLayout Init;
        /// <summary>How sprites are drawn (canvas, scale, placement, views, animation); null = the engine's drawing of M.</summary>
        public SpriteLayout Sprites;
        /// <summary>Where SAVE.DAT keeps its parts and a character record its fields; null = M.</summary>
        public SaveLayout Saves;
        /// <summary>Where T keeps the names of character fields, and which RES1 entry is a portrait; null = M.</summary>
        public CharacterTextLayout Text;
        /// <summary>The play screen: frame pictures, palette sets, portrait boxes, party strip, cursors; null = M.</summary>
        public PlayScreenLayout Screen;
        /// <summary>
        /// True: the character screen and the portrait effects are drawn from M's RES2 and RES0 pictures. False: the
        /// engine's plain sheet and no portrait effects (the game's own pictures for them are not mapped yet).
        /// </summary>
        public bool HasCharacterScreenArt = true;
        /// <summary>
        /// Which way the game counts its facing angle (saves, exits, compass, step mode; <see cref="Facing"/>).
        /// True: clockwise seen from above, the engine's yaw (M; inferred from its two saves, which both hold 180).
        /// False: counterclockwise, yaw = 360 - angle (S).
        /// </summary>
        public bool AnglesClockwise = true;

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
