// SPDX-License-Identifier: GPL-3.0-only
// The original's fixed-point helpers (revenloft-re src/engine/view/vmath.c, the C reference of src/thirdparty/ail/ail.asm):
// a 16.16 value times a sine table entry or a 16-bit fraction, and the absolute value.
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class FixedMath
    {
        /// <summary>
        /// |a| * (b &amp; 0xFFFF) >> 16 as the assembler's 16-bit limbs give it, negated when bit 31 of
        /// <paramref name="b"/> (the table entry's sign) or <paramref name="a"/>'s sign says so; bits 16 to 30 of b are ignored.
        /// </summary>
        [PortedFrom("revenloft-re", "src/engine/view/vmath.c", "fixed_mul_trig")]
        public static int MulTrig(int a, int b) => Mul((uint)a, (uint)b, (b & unchecked((int)0x80000000)) != 0);

        /// <summary>|a| * (b &amp; 0xFFFF) >> 16 with a's sign: b is an unsigned 16-bit fraction.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/vmath.c", "fixed_mul_frac")]
        public static int MulFrac(int a, int b) => Mul((uint)a, (uint)b, false);

        /// <summary>The absolute value; int.MinValue stays int.MinValue.</summary>
        [PortedFrom("revenloft-re", "src/engine/view/vmath.c", "math_abs")]
        public static int Abs(int v) => v < 0 ? unchecked((int)(0u - (uint)v)) : v;

        [PortedFrom("revenloft-re", "src/engine/view/vmath.c", "mul_trig")]
        static int Mul(uint a, uint b, bool neg)
        {
            unchecked
            {
                uint m = b & 0xFFFF;
                if ((a & 0x80000000u) != 0) { a = 0u - a; neg = !neg; }
                uint u = (a >> 16) * m + (((a & 0xFFFF) * m) >> 16);
                return (int)(neg ? 0u - u : u);
            }
        }
    }
}
