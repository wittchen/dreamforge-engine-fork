// SPDX-License-Identifier: GPL-3.0-only
// What the rules read of a figure type (revenloft-re include/records.h, struct monster_type): its radius, hit dice,
// the flag word a new figure starts with, whether it opens doors, whether it passes through doors and fixtures (a
// ghost), whether it is hostile, its wait between actions and its frames. The game fills them from its type file (NPCS.DAT).
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public sealed class MonsterType
    {
        /// <summary>A type with every field 0, for type numbers the table does not hold.</summary>
        public static readonly MonsterType None = new MonsterType();

        /// <summary>Half the side of the figure's square, 16.16 (+0x16 in S).</summary>
        public int Radius;
        /// <summary>Hit dice (+0x1d): a new figure rolls that many d8 when its flag word says so.</summary>
        public int HitDice;
        /// <summary>The flag word a new figure starts with (the dword at +0x35, MTYPE_MONSTER_FLAGS).</summary>
        public int Flags;
        /// <summary>Bit 6 of +0x39: the figure opens closed doors in its way.</summary>
        public bool OpensDoors;
        /// <summary>Bit 7 of +0x39: the figure passes through doors that are not fully closed and through fixtures.</summary>
        public bool Ghost;
        /// <summary>The game's own rule (mon_type_is_hostile): the figure counts for move_point_in_hostile.</summary>
        public bool Hostile;
        /// <summary>World steps between two of the figure's actions (+0x25, wait).</summary>
        public int Wait;
        /// <summary>Frames of its standing animation (+0x19, frames).</summary>
        public int Frames;
    }
}
