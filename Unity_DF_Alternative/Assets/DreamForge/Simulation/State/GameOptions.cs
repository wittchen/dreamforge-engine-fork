// SPDX-License-Identifier: GPL-3.0-only
// The options of the game menu's options screen (revenloft-re src/game/ui/menu.c, main_data.c g_opt_*) that the state
// does not hold elsewhere, and where the game's options file (GAME.OPT) is kept. The double-click speed, the sky, the
// distancing and the step movement are InputState.DoubleClickSpeed, GameState.SkyOption, GameState.Distancing and
// GameState.StepMovement. The presentation reads the rest from here (floors, ceiling, the figures' dithering, the
// palette's intensity); sound is handed to the effects' switch (SoundQueue.SetEnabled), music is only kept until the music comes.
using System;
using DreamForge.Core;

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
        /// <summary>Floors, ceiling, the figures' dithering, sound, music: 1 on, 0 off; the palette's intensity 0 to its largest (OptionsLayout.PaletteMax); the original's defaults.</summary>
        public int Floors = 1, Ceiling = 1, SpriteDither = 1, Sound = 1, Music = 1, PaletteIntensity;
        /// <summary>The file holds the music's and the sound's volume after the step movement and is two bytes longer (Menzoberranzan).</summary>
        [PortedFrom("menzo-code2", "0x000164a0, 0x00016510")]
        public bool Volumes;
        /// <summary>How long this game's file is.</summary>
        public int FileLength => FileBytes + (Volumes ? 2 : 0);
        /// <summary>The bytes after the options in the file (g_opt_tail, B260; Menzoberranzan's window size and dissolves), kept as read.</summary>
        public byte[] Tail = new byte[3];
        /// <summary>Where the options file is kept; null: none (nothing is read or written).</summary>
        public IOptionsStore Store;
        /// <summary>Counts each change of an option the presentation shows, so it takes them over once per change.</summary>
        public int Version;
    }

    /// <summary>The options file (GAME.OPT): its bytes read into the state and written from it.</summary>
    public static class OptionsFile
    {
        /// <summary>
        /// The 14 bytes in the original's memory order: double-click speed, floors, ceiling, sky, the figures' dithering,
        /// distancing, sound, music, the view's fog limit (no option), the palette's intensity, step movement, in a game with
        /// them (<see cref="GameOptions.Volumes"/>) the music's and the sound's volume, then three bytes kept as read (B260).
        /// </summary>
        public static byte[] ToBytes(GameState g)
        {
            var o = g.Options;
            var b = new byte[o.FileLength];
            b[0] = (byte)g.Input.DoubleClickSpeed;
            b[1] = (byte)o.Floors;
            b[2] = (byte)o.Ceiling;
            b[3] = (byte)(g.SkyOption ? 1 : 0);
            b[4] = (byte)o.SpriteDither;
            b[5] = (byte)g.Distancing;
            b[6] = (byte)o.Sound;
            b[7] = (byte)o.Music;
            b[8] = (byte)g.FogLimit;
            b[9] = (byte)o.PaletteIntensity;
            b[10] = (byte)(g.StepMovement ? 1 : 0);
            if (o.Volumes)
            {
                b[11] = (byte)g.Music.PlayerVolume;
                b[12] = (byte)g.Sound.PlayerVolume;
            }
            Array.Copy(o.Tail, 0, b, o.FileLength - 3, 3);
            return b;
        }

        /// <summary>Takes the bytes <paramref name="b"/> (<see cref="ToBytes"/>'s order) into the state; the fog limit too, which the next level's entry sets again.</summary>
        [OriginalBugKept("B260", "the file holds the view's fog limit and three bytes after the options; they are read and written as the original does, and entering a level sets the fog limit again", "src/res/gamefile.c:24-41")]
        public static void FromBytes(GameState g, byte[] b)
        {
            var o = g.Options;
            g.Input.DoubleClickSpeed = b[0];
            o.Floors = b[1];
            o.Ceiling = b[2];
            g.SkyOption = b[3] != 0;
            o.SpriteDither = b[4];
            g.Distancing = b[5];
            o.Sound = b[6];
            o.Music = b[7];
            g.FogLimit = b[8];
            o.PaletteIntensity = b[9];
            g.StepMovement = b[10] != 0;
            if (o.Volumes)
            {
                MusicPlayer.SetPlayerVolume(g, Math.Min(b[11], (byte)100));
                SoundQueue.SetPlayerVolume(g, Math.Min(b[12], (byte)100));
            }
            Array.Copy(b, o.FileLength - 3, o.Tail, 0, 3);
            o.Version++;
        }

        /// <summary>
        /// options_load: the file's bytes into the state when the store has a whole file (the palette's intensity shows at
        /// once, the presentation taking <see cref="GameOptions.Version"/>), the sound option switches the effects
        /// (SoundQueue.SetEnabled) and the music option the music (MusicPlayer.SetEnabled); false when there is none and the
        /// defaults stay.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "options_load")]
        [PortedFrom("revenloft-re", "src/res/gamefile.c", "res_options_read")]
        [NotOriginal(NotOriginalKind.Addition, "a file shorter than the options counts as none; the original read what it held over the defaults")]
        public static bool Load(GameState g)
        {
            var b = g.Options.Store?.Read();
            if (b == null || b.Length < g.Options.FileLength) return false;
            FromBytes(g, b);
            SoundQueue.SetEnabled(g, g.Options.Sound != 0);
            MusicPlayer.SetEnabled(g, g.Options.Music != 0);       // stage "sound", area "music in the simulation"
            return true;
        }

        /// <summary>options_save: the bytes written through the store; false when they could not be written.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/menu.c", "options_save")]
        [PortedFrom("revenloft-re", "src/res/gamefile.c", "res_options_write")]
        public static bool Save(GameState g) => g.Options.Store != null && g.Options.Store.Write(ToBytes(g));
    }
}
