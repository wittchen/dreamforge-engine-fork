// SPDX-License-Identifier: GPL-3.0-only
// The options of the game menu's options screen (revenloft-re src/game/ui/menu.c, main_data.c g_opt_*) that the state
// does not hold elsewhere, and where the game's options file (GAME.OPT) is kept. The double-click speed, the sky, the
// distancing and the step movement are InputState.DoubleClickSpeed, GameState.SkyOption, GameState.Distancing and
// GameState.StepMovement. The presentation reads the rest from here (floors, ceiling, the figures' dithering, the
// palette's intensity); sound and music are only kept until the sound comes.
using System;

namespace DreamForge.Simulation
{
    /// <summary>Where the options file is read from and written to; the simulation never names a path.</summary>
    public interface IOptionsStore
    {
        /// <summary>The file's bytes; null when there is none (the defaults stay).</summary>
        byte[] Read();
        /// <summary>Replaces the file with <paramref name="bytes"/>; false when it cannot be written.</summary>
        bool Write(byte[] bytes);
    }

    public sealed class GameOptions
    {
        /// <summary>The options file's length (RES_OPTIONS_BYTES): the option bytes from the double-click speed on, in memory order.</summary>
        public const int FileBytes = 14;
        /// <summary>Floors, ceiling, the figures' dithering, sound, music: 1 on, 0 off; the palette's intensity 0 to 14 (the original's defaults).</summary>
        public int Floors = 1, Ceiling = 1, SpriteDither = 1, Sound = 1, Music = 1, PaletteIntensity;
        /// <summary>The bytes after the step movement in the file (g_opt_tail, B260), kept as read.</summary>
        public byte[] Tail = new byte[3];
        /// <summary>Where the options file is kept; null: none (nothing is read or written).</summary>
        public IOptionsStore Store;
        /// <summary>Counts each change of an option the presentation shows, so it takes them over once per change.</summary>
        public int Version;
    }
}
