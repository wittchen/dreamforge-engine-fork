// SPDX-License-Identifier: GPL-3.0-only
// What the rules read of a figure type (revenloft-re include/records.h, struct monster_type): its radius, hit dice,
// the flag word a new figure starts with, whether it opens doors, whether it passes through doors and fixtures (a
// ghost), whether it is hostile, its wait between actions and its frames; its pictures, combat values, immunities,
// special attacks and sounds. The game fills them from its type file (NPCS.DAT).
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public sealed class MonsterType
    {
        /// <summary>The bits of what the type can do as NPCS.DAT has them, for the game's own rules.</summary>
        public int Abilities;
        /// <summary>A type with every field 0, for type numbers the table does not hold.</summary>
        public static readonly MonsterType None = new MonsterType();

        /// <summary>Half the side of the figure's square, 16.16 (+0x16 in S).</summary>
        public int Radius;
        /// <summary>The height of its body (M: +0x16; <see cref="PartyMotion.SharesHeight"/>).</summary>
        public int Height;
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
        /// <summary>World steps between two of the figure's actions (+0x25, wait); in M clock ticks.</summary>
        public int Wait;
        /// <summary>Frames of its standing animation (+0x19, frames).</summary>
        public int Frames;

        /// <summary>Its name (+0x00), for the message line.</summary>
        public string Name = "";
        /// <summary>The first picture (+0x14, image_base) and the pictures per direction (+0x18, dir_frames).</summary>
        public int ImageBase, Views;
        /// <summary>The idle frame sequence (+0x29) when the flag word says it has one, else null.</summary>
        public byte[] Sequence;
        /// <summary>Pictures of the attack states (+0x1a), light it gives the view columns (+0x1b).</summary>
        public int AttackPictures, Light;
        /// <summary>The flee threshold (+0x1c): non-zero puts a hit figure in state 3 (also the pictures of state 3).</summary>
        public int Flee;
        /// <summary>The attack dice (+0x1e to +0x20): count d sides + add.</summary>
        public int AttackCount, AttackSides, AttackAdd;
        /// <summary>Armour class (+0x21, signed), to-hit value (+0x22), experience for its death (+0x23).</summary>
        public int ArmourClass, ToHit, Xp;
        /// <summary>Added to the shade index of its picture (+0x27).</summary>
        public int Shade;
        /// <summary>The step length per frame (+0x29, four values).</summary>
        public int[] Steps = new int[4];
        /// <summary>The immunity word (the dword at +0x31, MTYPE_WORD_31): <see cref="ImmuneBlunt"/>, <see cref="ImmuneEdged"/>, <see cref="ImmuneMagicLow"/>, <see cref="ImmuneMagicHigh"/>.</summary>
        public int Immunity;
        /// <summary>The attack word (the dword at +0x39, MTYPE_WORD_39): <see cref="AttackPoisons"/>, <see cref="AttackParalyses"/>.</summary>
        public int AttackBits;
        /// <summary>The kind flags (+0x3a): <see cref="DrainsLevel"/>, <see cref="DrainsStrength"/>, <see cref="Diseases"/>, <see cref="Undead"/>.</summary>
        public int KindFlags;
        /// <summary>Its sounds: growl (+0x3d), attack, hurt (from the monster sound base) and death (+0x3f to +0x43, from the world sound base; 0 none).</summary>
        public int Growl, AttackSound, HurtSound, DeathSound;
        /// <summary>
        /// M (NPCS.DAT): the number of its attacks (2: <see cref="SecondAttack"/> too); the first one's flags
        /// (<see cref="NpcAttack.Ranged"/>); the second attack; the resistance word.
        /// </summary>
        public int Attacks, AttackFlags;
        public NpcAttack SecondAttack = new NpcAttack();
        public int Resistance;
        /// <summary>M: half the reach of the first attack (16.16) and the picture it strikes in.</summary>
        public int AttackHalfReach, AttackStrikePicture;

        /// <summary>M: its attack <paramref name="number"/>, 1 or 2.</summary>
        public NpcAttack Attack(int number) => number == 2 ? SecondAttack : new NpcAttack
        {
            Count = AttackCount, Sides = AttackSides, Add = AttackAdd, Flags = AttackFlags, Pictures = AttackPictures,
            HalfReach = AttackHalfReach, StrikePicture = AttackStrikePicture,
        };

        // Bits of the immunity word, the attack word and the kind flags (revenloft-re src/game/combat/combat.c,
        // combrule.c; include/records.h).
        public const int ImmuneEdged = 0x4000, ImmuneBlunt = 0x8000, ImmuneMagicLow = 0x20000, ImmuneMagicHigh = 0x40000;
        public const int AttackPoisons = 0x01, AttackParalyses = 0x20;
        public const int DrainsLevel = 0x02, DrainsStrength = 0x04, Diseases = 0x10, Undead = 0x20;

        /// <summary>The kind flags say the type is undead (MTYPE_UNDEAD).</summary>
        public bool IsUndead => (KindFlags & Undead) != 0;
    }
}
