// SPDX-License-Identifier: GPL-3.0-only
// The helpers of revenloft-re's test drivers (tests/t.c, commit 10017b3) the spell tests rebuild cases with: the drivers'
// own random numbers (t_seed, t_rand, t_rand_n) and the checksums they print (t_crc, t_crc_long: CRC-32, polynomial
// 0xEDB88320, start and end inverted).
using System;
using System.Collections.Generic;

namespace DreamForge.Tests.Spells
{
    static class Template
    {
        /// <summary>The drivers' generator (t_seed, t_rand, t_rand_n), 32 bits.</summary>
        public sealed class Rand
        {
            uint state;
            public Rand(uint seed) { state = seed; }

            public uint Next()
            {
                state = state * 1103515245u + 12345u;
                uint hi = (state >> 16) & 0xffff;
                state = state * 1103515245u + 12345u;
                uint lo = (state >> 16) & 0xffff;
                return hi << 16 | lo;
            }

            public int Below(int n) => (int)(Next() % (uint)n);
        }

        static readonly uint[] Table = MakeTable();

        static uint[] MakeTable()
        {
            var t = new uint[256];
            for (uint k = 0; k < 256; k++)
            {
                uint v = k;
                for (int j = 0; j < 8; j++) v = (v & 1) != 0 ? (v >> 1) ^ 0xEDB88320u : v >> 1;
                t[k] = v;
            }
            return t;
        }

        /// <summary>t_crc: CRC-32 of <paramref name="bytes"/> continued from <paramref name="c"/>.</summary>
        public static uint Crc(uint c, IEnumerable<byte> bytes)
        {
            c = ~c;
            foreach (byte b in bytes) c = Table[(c ^ b) & 0xff] ^ (c >> 8);
            return ~c;
        }

        /// <summary>t_crc_long: the four bytes of <paramref name="v"/>, low first.</summary>
        public static uint CrcLong(uint c, int v) => Crc(c, BitConverter.GetBytes(v));
    }
}
