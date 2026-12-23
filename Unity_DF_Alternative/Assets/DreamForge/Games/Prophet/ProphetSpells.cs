// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the tables of its spells (the slots and books, the messages, the pictures over the portraits) and what a
// member casts without a book. What each spell does is in ProphetSpellCasts, resting in ProphetRest, the window of the
// spells in ProphetSpellWindow. The addresses are the original program's.
using System;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetSpells
    {
        /// <summary>The peoples with a spell of their own, beside the elves.</summary>
        const int HalfElf = 1, Elf = 5, Seventh = 7, Eighth = 8;
        /// <summary>The place of the armour, and the weight from which on a ranger does without one of the spells.</summary>
        const int Body = 16, HeavyArmour = 0x33;

        public const int PriestBase = 0x90, LayHands = 0x74;
        /// <summary>The level of the mage's book that holds what is cast without one, counted from 0.</summary>
        internal const int UnreadLevel = 6;

        public static SpellTables Tables => tables ??= Build();
        static SpellTables tables;

        [PortedFrom("prophet-code2", "0x00027bb4, 0x00082bfb, 0x00082c1c, 0x00082ccc, 0x00082d6c, 0x00082e0c, 0x00082edc, 0x00082efc, 0x0001ed0c, 0x0001bde8, 0x0001e72c, 0x00083322")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the messages is the engine's own")]
        static SpellTables Build()
        {
            var strahd = StrahdSpells.Tables;       // the rule book's tables, the same bytes in the programs
            var menzo = MenzoSpells.Tables;
            var t = new SpellTables
            {
                MageSlots = strahd.MageSlots, ClericSlots = strahd.ClericSlots, PaladinSlots = strahd.PaladinSlots,
                MageMaxLevelByInt = strahd.MageMaxLevelByInt, PriestBonusByWis = strahd.PriestBonusByWis, MageMaxSpellsByInt = menzo.MageMaxSpellsByInt,
                PriestSpellsPerLevel = new[] { 11, 8, 7, 6, 5, 3, 0, 0 }, MageSpellsPerLevel = new[] { 12, 12, 13, 7, 4, 7, 0, 0 },
                PriestBase = PriestBase, NameBase = 0x47, TurnsUndead = false,

                MageScrollFirst = 0xdc, MageScrollLast = 0x112, ScribeMessageTicks = 0x36,
                ScrollRanges = new[] { new[] { 0xe7, 0xdc }, new[] { 0xf3, 0xe8 }, new[] { 0x100, 0xf4 }, new[] { 0x107, 0x101 }, new[] { 0x10b, 0x108 }, new[] { 0x112, 0x10c } },
                NotUnderstood = menzo.NotUnderstood, Scribed = menzo.Scribed, AlreadyKnown = menzo.AlreadyKnown,

                Casts = menzo.Casts, Attempts = "{0} tries ", Fails = menzo.Fails, Aborted = menzo.Aborted,
                CastWhere = menzo.CastWhere, NoCreatures = menzo.NoCreatures, PickCreature = menzo.PickCreature, PickMember = menzo.PickMember,
                Resurrected = menzo.Resurrected, NotResurrectable = menzo.NotResurrectable, NoResurrectElf = menzo.NoResurrectElf, StillAlive = menzo.StillAlive,
                CureLight = 0x93, CureSerious = 0xc7, CureSeriousMost = 0x11, CureCritical = 0xd9, Heal = 0xeb, CureDisease = 0xb4, NeutralizePoison = 0xca, RemoveParalysis = 0xb9, RaiseDead = 0xdb,
                LayOnHands = LayHands, SlowPoison = 0xa7, SlowPoisonEffect = 0x10,

                RaysStrikeOnce = true, DrivenOutKeepsMarks = true, ExplosionMissile = 10, DispelsBonus = true, TurnsNone = 4, HostileFigure = ProphetFigures.Hostile,
                SpellItemFirst = 0x4d, SpellItemLast = 0x57, BothHandsSpellItem = 0x51, AmmunitionSpellItem = 0x48,
                TurnUndeadTable = strahd.TurnUndeadTable,
                FxAnims = Portraits, FxFromMember = true, FxDrawnTwice = 5, FxSecondColumn = 0x20,
            };
            ProphetSpellCasts.Fill(t);
            ProphetSpellWindow.Fill(t);
            ProphetRest.Fill(t);
            return t;
        }

        /// <summary>The pictures over a member's portrait, in their order; one row for both hands.</summary>
        [PortedFrom("prophet-code2", "0x000831d8")]
        internal static readonly SpellFxAnim[] Portraits =
        {
            Pictures(66, 36, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 1, 5),
            Pictures(67, 36, 0, 1, 2, 3, 2, 4, 2, 3, 2, 4, 2, 3, 2, 4, 2, 1, 0),
            Pictures(68, 36, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0),
            Pictures(69, 36, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0),
            Pictures(70, 36, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0),
            Pictures(71, 0, 0, 1, 2, 3, 4, 5, 6, 7),
            Pictures(46, 36, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9),
            Pictures(43, 36, 0, 1, 2, 3, 4, 5),
            Pictures(44, 36, 0, 1, 2, 3, 4, 5),
            Pictures(45, 36, 0, 1, 2, 3, 4, 5),
        };

        static SpellFxAnim Pictures(int image, int row, params byte[] frames) => new SpellFxAnim(image, row, 4, frames.Length, frames);

        /// <summary>
        /// What class and people let <paramref name="c"/> cast without a book: the seventh level of the mage book holds it,
        /// once each; a paladin's first once more with every five levels.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00014b50")]
        public static void GiveInborn(GameState g, Character c)
        {
            const byte once = 0x11;
            const int unread = 8;
            int row = 6 * c.SpellsPerLevel;
            void Give(params int[] places)
            {
                foreach (int place in places) c.MageSpells[row + place] = once;
                c.Caster |= unread;
            }
            bool Has(int cls) => c.ClassIds[0] == cls || c.ClassIds[1] == cls || c.ClassIds[2] == cls;
            if (c.ClassIds[0] == ItemRules.ClassPaladin)
            {
                Give(3, 8, 12);
                CureDiseaseAgain(c);
            }
            if (Has(ItemRules.ClassCleric)) c.MageSpells[row + 12] = once;
            if (Has(ItemRules.ClassRanger))
            {
                Give(11);
                RangerHides(g, c, c.Items[Body]);
            }
            if (Has(ItemRules.ClassThief)) Give(5, 0, 6);
            if (c.Race == Elf || c.Race == HalfElf) Give(4);
            if (c.Race == Seventh) Give(7);
            if (c.Race == Eighth) Give(1);
        }

        /// <summary>A paladin's cures of disease for the week: one, and one more with every five levels.</summary>
        [PortedFrom("prophet-code2", "0x00014b50, 0x00055c44")]
        internal static void CureDiseaseAgain(Character c) => c.MageSpells[UnreadLevel * c.SpellsPerLevel + 2] = SpellBooks.Cell(1, (c.Levels[0] - 1) / 5 + 1);

        /// <summary>A ranger with <paramref name="armour"/> on the body can hide in light armour only, a thief among them too.</summary>
        [PortedFrom("prophet-code2", "0x00027e78")]
        [NotOriginal(NotOriginalKind.Inferred, "session, 23 December 2026: without armour the ranger counts as lightly clad; the original read the bytes before its item types there")]
        internal static void RangerHides(GameState g, Character c, int armour)
        {
            if (Array.IndexOf(c.ClassIds, ItemRules.ClassRanger) < 0) return;
            c.MageSpells[UnreadLevel * c.SpellsPerLevel + 6] = (g.ItemTypes?[armour]?.Weight ?? 0) < HeavyArmour ? (byte)0x11 : SpellBooks.Cell(0xf, 0xf);
        }
    }
}
