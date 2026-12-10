// SPDX-License-Identifier: GPL-3.0-only
namespace DreamForge.Core
{
    /// <summary>
    /// The original's random generator: the Watcom C library's rand and srand, so that a sequence drawn from the same
    /// seed is the one the game draws (state × 1103515245 + 12345, bits 16 to 30 of the state; state 1 until seeded).
    /// </summary>
    [PortedFrom("revenloft-re", "src/core/rng.c", "rng_seed, rng_next")]
    public sealed class OriginalRandom
    {
        uint state = 1;

        public OriginalRandom() { }
        public OriginalRandom(uint seed) { state = seed; }

        public void Seed(uint seed) { state = seed; }

        /// <summary>The next number, 0 to 0x7FFF.</summary>
        public int Next()
        {
            state = unchecked(state * 1103515245u + 12345u);
            return (int)((state >> 16) & 0x7FFF);
        }
    }
}
