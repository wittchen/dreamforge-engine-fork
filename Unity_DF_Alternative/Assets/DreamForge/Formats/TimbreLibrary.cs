// SPDX-License-Identifier: GPL-3.0-only
// The global timbre library of the FM music (SAMPLE.AD): docs/formats/sound.md. After revenloft-re's
// src/platform/audio/pfa_parse.c (pfa_gtl_*), which reads it as the game's snd_music_find_timbre does.
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>
    /// A global timbre library: a directory of 6-byte entries (u8 patch, u8 bank, u32 offset of the timbre from the
    /// start of the file, little-endian), ended by an entry whose bank is 0xFF; each timbre starts with its u16 size
    /// (14: two operators, 25: four operators). The bytes are referenced, not copied.
    /// </summary>
    public sealed class TimbreLibrary
    {
        /// <summary>The library's bytes.</summary>
        public byte[] Data { get; }

        public TimbreLibrary(byte[] data) => Data = data;

        /// <summary>The number of directory entries; -1 when an entry points outside the file or the end mark is missing.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_parse.c", "pfa_gtl_count")]
        public int Count
        {
            get
            {
                int n;
                for (n = 0; (long)n * 6 + 2 <= Data.Length && Data[n * 6 + 1] != 0xFF; n++)
                    if (!Entry(n, out _, out _, out _)) return -1;
                return (long)n * 6 + 2 <= Data.Length ? n : -1;
            }
        }

        /// <summary>
        /// Entry <paramref name="index"/>: its bank, patch and where its timbre starts in <see cref="Data"/>; false past
        /// the end mark or when the timbre does not fit the file.
        /// </summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_parse.c", "pfa_gtl_entry")]
        public bool Entry(int index, out int bank, out int patch, out int timbreAt)
        {
            bank = patch = 0; timbreAt = -1;
            long at = (long)index * 6, size = Data.Length;
            if (index < 0 || at + 2 > size || Data[at + 1] == 0xFF || at + 6 > size) return false;
            long off = Data[at + 2] | (long)Data[at + 3] << 8 | (long)Data[at + 4] << 16 | (long)Data[at + 5] << 24;
            if (off > size || size - off < 2) return false;
            int tsize = Data[off] | Data[off + 1] << 8;
            if (tsize < 2 || tsize > size - off) return false;
            patch = Data[at]; bank = Data[at + 1]; timbreAt = (int)off;
            return true;
        }

        /// <summary>Where the timbre (<paramref name="bank"/>, <paramref name="patch"/>) starts in <see cref="Data"/>: the first matching entry; -1 when absent.</summary>
        [PortedFrom("revenloft-re", "src/platform/audio/pfa_parse.c", "pfa_gtl_find")]
        public int Find(int bank, int patch)
        {
            for (int n = 0; Entry(n, out int b, out int p, out int t); n++)
                if (b == bank && p == patch) return t;
            return -1;
        }
    }
}
