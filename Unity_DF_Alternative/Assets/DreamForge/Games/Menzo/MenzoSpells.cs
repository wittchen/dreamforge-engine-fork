// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: what the shared spell, book, panel and rest code reads, the depths, item 0x147; the casts themselves are MenzoSpellCasts'.
using System;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoSpells
    {
        internal const int PriestBase = 0x90;

        /// <summary>What the shared spell code reads: slots, books, panels, casts and rest. The wording of every message is the engine's own.</summary>
        public static SpellTables Tables => tables ??= Build();
        static SpellTables tables;

        [PortedFrom("menzo-code2", "0x00023b34, 0x00016274, 0x00015994, 0x00037a44, 0x0001ce80, 0x00014df8")]
        [PortedFrom("menzo-code2", "0x0003b02c, 0x0001a870")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the messages is the engine's own")]
        [NotOriginal(NotOriginalKind.Addition, "a frame per rest step and a short stand for each spell relearned, as Thomas chose for Strahd's Possession on 18.12.2026")]
        [OriginalBug("DF-E444", "resting used up the paladin's laying on of hands without healing anyone: it cast a number no spell has", "Thomas, 22.12.2026: it heals", "0x0001553c")]
        [OriginalBug("DF-E449", "the eleventh and twelfth spell of a level could be read in the book but not chosen, their rows took no click", "session, confirmed by Thomas, 23.12.2026: every row takes clicks", "0x00015d5c")]
        static SpellTables Build()
        {
            var strahd = StrahdSpells.Tables;       // the rule book's tables, the same bytes in both programs
            return new SpellTables
            {
                MageSlots = strahd.MageSlots, ClericSlots = strahd.ClericSlots, PaladinSlots = strahd.PaladinSlots,
                MageMaxLevelByInt = strahd.MageMaxLevelByInt, PriestBonusByWis = strahd.PriestBonusByWis,
                PriestSpellsPerLevel = new[] { 9, 8, 6, 7, 5, 4, 0, 0 }, MageSpellsPerLevel = new[] { 11, 10, 12, 8, 5, 7, 0, 0 },
                PriestBase = PriestBase, NameBase = 0x45, TurnsUndead = false,

                MageScrollFirst = 0xe1, MageScrollLast = 0x116, ScribeMessageTicks = 0x36,
                ScrollRanges = new[] { new[] { 0xec, 0xe1 }, new[] { 0xf6, 0xed }, new[] { 0x102, 0xf7 }, new[] { 0x10a, 0x103 }, new[] { 0x10f, 0x10b }, new[] { 0x116, 0x110 } },
                RepeatedScroll = 0xe6,
                MageMaxSpellsByInt = new byte[] { 9, 6, 6, 6, 6, 6, 6, 6, 6, 6, 7, 7, 7, 9, 9, 11, 11, 14, 18, 18, 18 },
                NotUnderstood = "This spell is beyond the reader.", Scribed = " stands in the spell book now.", AlreadyKnown = "The spell book holds this spell already.",

                Casts = "{0} speaks ", Fails = "The words die away without effect.", Aborted = "The spell is kept.",
                CastWhere = "Click where the spell is to go.", NoCreatures = "There is no creature in sight.", PickCreature = "Click the creature. Escape keeps the spell.", PickMember = "Click the member it is for.",
                Resurrected = "{0} breathes again.", NotResurrectable = "Nothing brings {0} back.", NoResurrectElf = "No elf comes back from the dead.", StillAlive = "{0} is alive.",
                CureLight = 0x91, CureSerious = 0xc6, CureSeriousMost = 0x11, CureCritical = 0xd8, Heal = 0xea, CureDisease = 0xb5, NeutralizePoison = 0xc9, RemoveParalysis = 0xb9, RaiseDead = 0xdc,
                LayOnHands = MenzoSpellCasts.LayHands, SlowPoison = 0xa5, SlowPoisonEffect = 0x10, ArmourFreeRace = 7,

                Branches = MenzoSpellCasts.Branches(), EffectGiven = MenzoSpellCasts.EffectGiven, RaysStrikeOnce = true, DrivenOutKeepsMarks = true,
                ExplosionMissile = 10, RayWorldSoundKinds = new[] { 8, 0 }, RayWorldSound = 0x19, DarkeningEffects = new[] { 0x2d, 0x30 },
                SpellItemFirst = 0x7b, SpellItemLast = 0x86, BothHandsSpellItem = 0x80, AmmunitionSpellItem = 0x5d,
                FxAnims = new[]
                {
                    Pictures(0x42, 36, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 1, 5), Pictures(0x43, 36, 0, 1, 2, 3, 2, 4, 2, 3, 2, 4, 2, 3, 2, 4, 2, 1, 0),
                    Pictures(0x44, 36, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0), Pictures(0x45, 36, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0),
                    Pictures(0x46, 36, 0, 1, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 3, 4, 2, 1, 0), Pictures(0x47, 0, 0, 1, 2, 3, 4, 5, 6, 7),
                    Pictures(0x2e, 36, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9),
                },
                FxFromMember = true, FxDrawnTwice = 5, FxSecondColumn = 0x20,

                DetectLabelPicture = 0x46, DetectLabelGroup = 2, DetectLabelColumn = -2, DetectLabelRow = MenzoDrawList.LabelRow,

                Panel = new SpellPanelLayout
                {
                    PerMember = true, Sorted = true, UnreadLevel = UnreadLevel, Rows = new[] { 311, 300, 300, 311 }, Columns = new[] { 2, 55, 213, 266 },
                    Group = 2, PanelEntry = MenzoScreen.Set + 0xe, TabEntry = MenzoScreen.Set + 0xf, SetStride = MenzoScreen.SetSize,
                    TabStep = 7, LinesRow = 13, LineStep = 12, Visible = 5, NameWidth = 0x32, MageTint = 4, OwnerTint = 4,
                    ScrollRow = 0x48, ScrollRows = 10, ScrollCols = 0x19, TabsLast = 0xc, BusyTicks = 0x40,
                },
                Book = new SpellBookLayout
                {
                    PriestPicture = 0x30, MagePicture = 0x32, Buttons = 0x4a, PriestPalette = 5, MagePalette = 6,
                    ListRows = new[] { 15, 15, 15, 225, 225, 225 }, ListCols = new[] { 8, 110, 212, 8, 110, 212 }, ClickEnd = 0x2d + 12 * 0xc,
                    Done = "done", LevelFormat = "Level {0}", MaxFormat = "{0} at most", TextColours = new[] { (0x17, 0xfd) }, PointerColours = new[] { (0x17, 0xfd) },
                },

                RestRefused = "There are enemies too close to rest here.", RestHealPrompt = "Shall those who can heal see to the wounds?",
                RestPoisoned = "Poison is at work in the party. Rest on?", RestDiseased = "Sickness is at work in the party. Rest on?", RestHarmed = "The depths burn the party. Rest on?",
                RestLearned = "{0} is ready for ", RestHours = "{0} hours and {1} minutes of rest", RestMinutes = "{0} minutes of rest",
                RestStepTicks = MenzoMainLoop.FrameTicks, RestLearnedTicks = 0x12, RestNearCells = 2, RestHarm = DeepHarm,
                RestMinute = g =>
                {
                    MenzoHelm.ClockWentOn(g);
                    MenzoHelm.Refresh(g);
                },
            };
        }

        static SpellFxAnim Pictures(int image, int row, params byte[] frames) => new SpellFxAnim(image, row, 4, frames.Length, frames);

        /// <summary>The level of the mage's book that holds what is cast without one, counted from 0.</summary>
        internal const int UnreadLevel = 6;

        /// <summary>The first level whose depth harms, what it takes in half an hour, and the items that guard their bearer.</summary>
        const int FirstDeepLevel = 13, DeepDamage = 4;
        static readonly int[] GuardItems = { 0x0f, 0x0a, 0x11, 0xa5 };

        /// <summary>What the depth takes from member <paramref name="member"/>: nothing from the dead, the disguised, one companion and whoever carries a guarding item.</summary>
        [PortedFrom("menzo-code2", "0x00030e30, 0x000153b0")]
        public static int DeepHarm(GameState g, int member)
        {
            var c = g.Party[member];
            if (g.Level < FirstDeepLevel || c == null || (c.Status & (ItemRules.StatusGone | ItemRules.StatusDead | MenzoScenes.StatusDisguised)) != 0 || member == MenzoStory.FigurineOwnerIn(g)) return 0;
            return Array.Exists(GuardItems, item => PartyInventory.HasItem(g, item, member)) ? 0 : DeepDamage;
        }

        /// <summary>Item 0x147: every member can jump until the level is left or entered.</summary>
        const int JumpCell = 0x7d, JumpBit = 0x10, JumpFlag = 0x3e, ItemUsedFlag = 0x3d;

        [PortedFrom("menzo-code2", "0x0003b150")]
        public static void JumpBegins(GameState g)
        {
            g.SetQuestFlag(JumpFlag);
            g.SetQuestFlag(ItemUsedFlag);
            foreach (var c in g.Party)
            {
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                c.MageSpells[JumpCell] = 0x11;
                c.Caster |= JumpBit;
            }
        }

        [PortedFrom("menzo-code2", "0x0003b1c0")]
        public static void JumpEnds(GameState g)
        {
            g.ClearQuestFlag(JumpFlag);
            for (int member = 0; member < GameState.PartySize; member++)
            {
                var c = g.Party[member];
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                c.MageSpells[JumpCell] = 0xff;
                c.Caster &= ~JumpBit;
                SpellPanels.Changed(g, member);
            }
        }

        /// <summary>The people whose members have spells of their own, and whom a disguise makes of the others.</summary>
        internal const int OwnPeople = 8;

        /// <summary>
        /// What class and people let <paramref name="c"/> cast without a book: a paladin 2 spells, a thief 5, a ranger 1; dwarf, gnome and
        /// halfling one, elf and half-elf another, the people of the city 4.
        /// </summary>
        [PortedFrom("menzo-code2", "0x000143e8")]
        internal static void GiveInborn(Character c)
        {
            const int halfElf = 1, halfling = 2, gnome = 3, dwarf = 4, elf = 5;
            bool Has(int cls) => c.ClassIds[0] == cls || c.ClassIds[1] == cls || c.ClassIds[2] == cls;
            if (c.ClassIds[0] == ItemRules.ClassPaladin) CastsUnread(c, 4, 2);
            if (Has(ItemRules.ClassThief)) CastsUnread(c, 6, 5);
            if (Has(ItemRules.ClassRanger)) CastsUnread(c, 9, 1);
            if (c.Race == halfling || c.Race == gnome || c.Race == dwarf) CastsUnread(c, 11, 1);
            if (c.Race == halfElf || c.Race == elf) CastsUnread(c, 12, 1);
            if (c.Race == OwnPeople || (c.Status & MenzoScenes.StatusDisguised) != 0) CastsUnread(c, 13, 4);
        }

        /// <summary>The seventh level of a book holds what is cast without one: <paramref name="count"/> spells from place <paramref name="first"/> on.</summary>
        internal static void CastsUnread(Character c, int first, int count)
        {
            const int level = 6, ready = 0x11, casts = 8;
            int row = level * (c.MageSpells.Length / Character.SpellLevels);
            for (int k = 0; k < count; k++) c.MageSpells[row + first + k] = ready;
            c.Caster |= casts;
        }
    }
}
