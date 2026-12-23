// SPDX-License-Identifier: GPL-3.0-only
// Character creation's rules without a screen (revenloft-re src/game/chargen/chargen.c, statedit.c, equipment.c): the
// classes a race may take and their order, the alignments, the roll of a new member (levels, age, abilities, hit points),
// the limits, the attribute editor, the hit test of the cards, the starting equipment and the finished records. The
// tables stand in the creation program, not in a data file (src/app/code1/main_data.c, src/game/chargen/cgrules.c,
// equipment_data.c); the game fills them (docs/architecture.md, "Games"). The member being made is a whole character
// record, as the original's g_chargen_party: what a step sets lands in the record's bytes, and the finished member is
// read back with Character.Parse. The screens (the cards, the animations, the name field) call these rules step by step.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>One row of the starting equipment (struct start_equipment): head, body armour, main hand, off hand and the first ten pack slots; -1 empty.</summary>
    public sealed class StartEquipment
    {
        /// <summary>What it wears, holds and carries (item types, -1: nothing); a pack shorter than ten leaves the rest empty.</summary>
        public readonly int Head, Body, Hand0, Hand1;
        public readonly int[] Pack;

        public StartEquipment(int head, int body, int hand0, int hand1, params int[] pack)
        {
            Head = head; Body = body; Hand0 = hand0; Hand1 = hand1; Pack = pack;
        }
    }

    /// <summary>
    /// The tables of character creation that stand in the creation program. The game fills them; the empty tables here
    /// let the rules be compiled without a game.
    /// </summary>
    public sealed class CreationTables
    {
        /// <summary>The experience points of a new member, shared by its classes (STARTING_XP).</summary>
        public int StartingXp;
        /// <summary>The unit of <see cref="ClassXp"/> (XP_TABLE_UNIT): the table holds thousands of points.</summary>
        public int XpUnit = 1000;
        /// <summary>The experience a level needs, in <see cref="XpUnit"/>, by class code and level 1-20 (g_class_xp_table).</summary>
        public int[,] ClassXp = new int[0, 20];
        /// <summary>The racial adjustment of each ability, by race and ability (g_race_ability_adjust).</summary>
        public int[,] RaceAbilityAdjust = new int[0, 6];
        /// <summary>The classes a race may take as its first class, by race and class code (g_race_class_allowed).</summary>
        public bool[,] RaceClassAllowed = new bool[0, 6];
        /// <summary>The second classes that go with a first class, by race, first and second class code (g_race_class2_allowed).</summary>
        public bool[,,] RaceClass2Allowed = new bool[0, 6, 6];
        /// <summary>The least score of an ability a class needs, by ability and column; the class code is the column (g_class_ability_min, 15 columns).</summary>
        public int[,] ClassAbilityMin = new int[6, 15];
        /// <summary>The hit die of each class, by class code (g_class_hit_die).</summary>
        public int[] ClassHitDie = Array.Empty<int>();
        /// <summary>The hit points per level of a constitution score 1-19, [row, score - 1]: row 0 the warrior classes (class / 3 = 0), row 1 the others (cgr->con_hp_adjust).</summary>
        public int[,] ConHpAdjust = new int[2, 19];
        /// <summary>The least and the most score of each ability, by race and ability, before the racial adjustment (cgr->race_ability).</summary>
        public int[,] RaceAbilityMin = new int[0, 6], RaceAbilityMax = new int[0, 6];
        /// <summary>The starting age by race: base plus <see cref="AgeDice"/> dice of <see cref="AgeSides"/> sides (cgr->age).</summary>
        public int[] AgeBase = Array.Empty<int>(), AgeDice = Array.Empty<int>(), AgeSides = Array.Empty<int>();
        /// <summary>The armour class adjustment of a dexterity score 1-19, [score - 1] (cgr->dex_ac_adjust).</summary>
        public int[] DexAcAdjust = new int[19];
        /// <summary>The starting equipment by class combination (<see cref="CreationRules.ClassCombo"/>, 15) and race (g_start_equipment).</summary>
        public StartEquipment[,] StartEquipment = new StartEquipment[15, 0];

        /// <summary>A strength of 18 gets and raises its percentile for a ranger or fighter in any class slot (P), else by <see cref="CreationRules.RollAbilities"/>' and <see cref="CreationRules.AdjustStat"/>'s own rules (S, M).</summary>
        public bool ExceptionalInAnyClass;
        /// <summary>A low constitution takes hit points away (P), else its loss counts 0 (S, M).</summary>
        public bool ConstitutionLossCounts;

        /// <summary>These tables with another starting equipment and other second classes, for a game whose creation differs in nothing else; the other tables are shared.</summary>
        public CreationTables With(StartEquipment[,] equipment, bool[,,] raceClass2Allowed)
        {
            var t = (CreationTables)MemberwiseClone();
            t.StartEquipment = equipment;
            t.RaceClass2Allowed = raceClass2Allowed;
            return t;
        }

        // The cards (g_card_pos): the nine cards of a screen, then the six panels of the sheet column. The original names
        // the screen row x and the column y; here they are named by what they are.
        /// <summary>The screen row and column of each card's corner.</summary>
        public int[] CardRow = Array.Empty<int>(), CardColumn = Array.Empty<int>();
        /// <summary>A card's size in screen rows (CARD_WIDTH in revenloft-re) and columns (CARD_HEIGHT).</summary>
        public int CardRows, CardColumns;
        /// <summary>The card at the foot of the sheet column, back or leave: rows <see cref="BackRow"/> to before <see cref="BackRowEnd"/>, columns likewise.</summary>
        public int BackRow, BackRowEnd, BackColumn, BackColumnEnd;
        /// <summary>The accept card of the class and portrait screens: the row of card <see cref="AcceptRowCard"/> and the column of card <see cref="AcceptColumnCard"/> (CARD_ACCEPT, CARD_ACCEPT_ROW).</summary>
        public int AcceptRowCard, AcceptColumnCard;
    }

    /// <summary>
    /// A member being made (struct party_member of the creation program): the whole character record, read and written
    /// field by field like the original's. The fields 0x00-0x69 lie alike in the three games (docs/formats/saves.md,
    /// "Character record"); the run-time part, its first fields and the caster byte come from the game's
    /// <see cref="SaveLayout"/>.
    /// </summary>
    public sealed class CreationMember
    {
        const int NameAt = 0x00, NameBytes = 0x10, StatusAt = 0x10, FaceAt = 0x12, SexAt = 0x13, RaceAt = 0x14, ClassAt = 0x15,
                  AgeAt = 0x18, AlignmentAt = 0x1A, ArmourClassAt = 0x1B, HitPointsAt = 0x1C, MaxHitPointsAt = 0x1E,
                  LevelAt = 0x20, ExperienceAt = 0x26, AbilityAt = 0x32, ItemAt = 0x40;

        readonly SaveLayout layout;

        /// <summary>The record as the game stores it (<see cref="SaveLayout.RecordSize"/> bytes).</summary>
        public readonly byte[] Record;

        public CreationMember(SaveLayout layout)
        {
            this.layout = layout;
            Record = new byte[layout.RecordSize];
        }

        /// <summary>The name, up to 16 bytes; setting it clears the 16 bytes first.</summary>
        public string Name
        {
            get
            {
                int n = 0;
                while (n < NameBytes && Record[NameAt + n] != 0) n++;
                return System.Text.Encoding.GetEncoding(28591).GetString(Record, NameAt, n);
            }
            set
            {
                Array.Clear(Record, NameAt, NameBytes);
                for (int i = 0; i < value.Length && i < NameBytes; i++) Record[NameAt + i] = (byte)value[i];
            }
        }

        /// <summary>The state bits (0x8000: slot empty or member deleted).</summary>
        public int Status { get => U16(StatusAt); set => W16(StatusAt, value); }
        /// <summary>The portrait index (read signed).</summary>
        public int Face { get => (sbyte)Record[FaceAt]; set => Record[FaceAt] = (byte)value; }
        public int Sex { get => Record[SexAt]; set => Record[SexAt] = (byte)value; }
        public int Race { get => Record[RaceAt]; set => Record[RaceAt] = (byte)value; }
        public int Age { get => U16(AgeAt); set => W16(AgeAt, value); }
        public int Alignment { get => Record[AlignmentAt]; set => Record[AlignmentAt] = (byte)value; }
        public int ArmourClassBase { get => (sbyte)Record[ArmourClassAt]; set => Record[ArmourClassAt] = (byte)value; }
        public int HitPoints { get => (short)U16(HitPointsAt); set => W16(HitPointsAt, value); }
        public int MaxHitPoints { get => (short)U16(MaxHitPointsAt); set => W16(MaxHitPointsAt, value); }
        /// <summary>The caster bits (1 priest, 2 mage, 4 paladin); 0 when the layout has no such byte.</summary>
        public int Caster
        {
            get => layout.CasterAt >= 0 ? Record[layout.CasterAt] : 0;
            set { if (layout.CasterAt >= 0) Record[layout.CasterAt] = (byte)value; }
        }

        /// <summary>The class code in class slot <paramref name="k"/> (0-2); -1 none.</summary>
        public int Class(int k) => (sbyte)Record[ClassAt + k];
        public void SetClass(int k, int value) => Record[ClassAt + k] = (byte)value;
        /// <summary>The level of class slot <paramref name="k"/>.</summary>
        public int Level(int k) => (short)U16(LevelAt + 2 * k);
        public void SetLevel(int k, int value) => W16(LevelAt + 2 * k, value);
        /// <summary>The experience points of class slot <paramref name="k"/>.</summary>
        public int Experience(int k) => BitConverter.ToInt32(Record, ExperienceAt + 4 * k);
        public void SetExperience(int k, int value) => W32(ExperienceAt + 4 * k, value);
        /// <summary>
        /// Ability <paramref name="k"/> (0-5 strength to charisma, 6 the exceptional strength percentile) in column
        /// <paramref name="col"/> (0 the rolled score, 1 the current score the game's rules read); a byte, so it wraps like the original's.
        /// </summary>
        public int Ability(int k, int col) => Record[AbilityAt + 2 * k + col];
        public void SetAbility(int k, int col, int value) => Record[AbilityAt + 2 * k + col] = (byte)value;
        /// <summary>The item in slot <paramref name="slot"/> (0-20, Character.SlotNames order); -1 empty.</summary>
        public int Item(int slot) => (short)U16(ItemAt + 2 * slot);
        public void SetItem(int slot, int value) => W16(ItemAt + 2 * slot, value);

        /// <summary>Sets every byte of the record (the original's memset).</summary>
        public void Fill(byte value)
        {
            for (int i = 0; i < Record.Length; i++) Record[i] = value;
        }

        /// <summary>Sets the s32 field at record offset <paramref name="at"/> of the layout to 0; nothing when the layout has no such field.</summary>
        public void ClearInt(int at)
        {
            if (at >= 0) W32(at, 0);
        }

        /// <summary>Clears the run-time part, from the hand cooldowns to the end of the record.</summary>
        public void ClearRunTime()
        {
            if (layout.HandCooldownAt >= 0) Array.Clear(Record, layout.HandCooldownAt, Record.Length - layout.HandCooldownAt);
        }

        /// <summary>The member as the game reads it: the record parsed with the game's layout.</summary>
        public Character ToCharacter() => Character.Parse(Record, 0, layout);

        internal SaveLayout Layout => layout;

        int U16(int at) => Record[at] | Record[at + 1] << 8;
        void W16(int at, int v) { Record[at] = (byte)v; Record[at + 1] = (byte)(v >> 8); }
        void W32(int at, int v) { Record[at] = (byte)v; Record[at + 1] = (byte)(v >> 8); Record[at + 2] = (byte)(v >> 16); Record[at + 3] = (byte)(v >> 24); }
    }

    /// <summary>
    /// The state of character creation the rules read and write (struct chargen_state and cgr->buttons): the four records,
    /// the member being made, which members are done, the hit point bounds of the last limit, the line of the stat panel
    /// selected, the buttons of the last click and the creation program's own random generator. The screens' state
    /// (step, cards, sprites, colour tables) is the screens' own.
    /// </summary>
    public sealed class CreationState
    {
        public readonly CreationTables Tables;
        /// <summary>The four records (g_chargen_party): members 0 and 1 are made, 2 and 3 stay empty.</summary>
        public readonly CreationMember[] Party = new CreationMember[4];
        /// <summary>The member being made, 0 or 1; -1 when the selection screen was left (g_chargen_slot).</summary>
        public int Slot = -1;
        /// <summary>Whether member 0 / 1 has been made (g_chargen_made).</summary>
        public readonly bool[] Made = new bool[2];
        /// <summary>The least and the most hit points of the member, left by <see cref="CreationRules.ApplyLimits"/> (g_hp_min, g_hp_max).</summary>
        public int HpMin, HpMax;
        /// <summary>The line of the stat panel selected: 0-5 the abilities, 10 the hit points, -1 none (g_stat_selected).</summary>
        public int StatSelected;
        /// <summary>The mouse buttons of the last click on a card, bit 0 the left button (cgr->buttons).</summary>
        public int Buttons;
        /// <summary>The creation program's random generator; the review screen seeds it with the clock (<see cref="CreationRules.BeginReview"/>).</summary>
        public readonly OriginalRandom Random = new OriginalRandom();

        public CreationState(CreationTables tables, SaveLayout layout)
        {
            Tables = tables;
            for (int i = 0; i < Party.Length; i++) Party[i] = new CreationMember(layout);
        }

        /// <summary>The member being made (<see cref="Slot"/>).</summary>
        public CreationMember Current => Party[Slot];
    }

    /// <summary>The rules of character creation, each a port of the original's function of the same task.</summary>
    public static class CreationRules
    {
        public const int RaceHuman = 0, RaceHalfElf = 1, RaceHalfling = 2, RaceGnome = 3, RaceDwarf = 4, RaceElf = 5;
        public const int ClassNone = -1, ClassFighter = 0, ClassPaladin = 1, ClassRanger = 2, ClassCleric = 3, ClassMage = 4, ClassThief = 5;
        public const int AlignLawfulGood = 0, AlignLawfulNeutral = 1, AlignNeutralGood = 2, AlignTrueNeutral = 3, AlignChaoticGood = 4, AlignChaoticNeutral = 5;
        public const int AbilityStrength = 0, AbilityDexterity = 1, AbilityConstitution = 2, AbilityStrengthPercent = 6;
        /// <summary>The columns of an ability: the rolled score and the current one.</summary>
        public const int Rolled = 0, Current = 1;
        /// <summary>The class combinations of the equipment table after the six single classes (COMBO_*).</summary>
        public const int ComboFighterThief = 6, ComboFighterCleric = 7, ComboFighterMage = 8, ComboClericThief = 9, ComboRangerCleric = 10,
                         ComboClericMage = 11, ComboMageThief = 12, ComboTripleThief = 13, ComboTriple = 14;
        /// <summary>The screens of the creation (g_chargen_step) the hit test tells apart.</summary>
        public const int StepClass = 3, StepPortrait = 5, StepReview = 6;
        /// <summary>The results of <see cref="HitTest"/> besides 1 + a card's index.</summary>
        public const int HitNone = -1, HitBack = 0, HitAccept = 0xFF;
        /// <summary>The stat panel's line of the hit points.</summary>
        public const int StatLineHitPoints = 10;
        public const int StatusGone = 0x8000;
        public const int CasterPriest = 1, CasterMage = 2;

        const int LevelsPerClass = 20, ArmourClassStart = 10, PackSlots = 10;
        const int SlotHand0 = 14, SlotHand1 = 15, SlotBody = 16, SlotHead = 17;
        const int ItemKindContainer = 1;

        /// <summary>
        /// Sets up the four records before the first screen: every byte 0xFF, every member gone, the hand cooldowns, the
        /// temporary hit points and the armour spell's absorption 0. The rest of chargen_init (palette, cursor, files,
        /// colour tables) belongs to the screens.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_init")]
        public static void Init(CreationState s)
        {
            foreach (var m in s.Party)
            {
                m.Fill(0xFF);
                m.Status |= StatusGone;
                SaveLayout l = m.Layout;
                if (l.HandCooldownAt >= 0) { m.ClearInt(l.HandCooldownAt); m.ClearInt(l.HandCooldownAt + 4); }
                m.ClearInt(l.TempHpAt);
                m.ClearInt(l.ArmourAbsorbAt);
            }
        }

        /// <summary>Starts member <paramref name="slot"/> (0 or 1), not yet made, from the selection screen: it becomes the member being made and its hand cooldowns are cleared.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_select_member")]
        public static void StartMember(CreationState s, int slot)
        {
            s.Slot = slot;
            SaveLayout l = s.Current.Layout;
            if (l.HandCooldownAt >= 0) { s.Current.ClearInt(l.HandCooldownAt); s.Current.ClearInt(l.HandCooldownAt + 4); }
        }

        /// <summary>
        /// Marks in <paramref name="allowed"/>[0..5] which classes the member being made may take in class slot
        /// <paramref name="slot"/> and returns whether there is any. Slot 0: the classes the race allows; slot 1: the second
        /// classes that go with the first; slot 2: only elves (fighter / mage / thief) and half-elves can have a third class,
        /// which completes the pair already chosen.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_allowed_classes")]
        [OriginalBug("DF-E80", "found in the fork's reading of revenloft-re, not in its list: a half-elf thief / fighter was offered the cleric as third class, " +
                     "and chargen_order_classes then made every triple with a thief fighter / mage / thief, so the cleric was lost and a mage came in",
                     "a half-elf thief / fighter is offered only the mage as third class, as a fighter / thief is (owner's decision of 19.12.2026); " +
                     "the equipment row half-elf cleric / thief stays data and stays unreachable",
                     "src/game/chargen/chargen.c:749-755, :688-690")]
        [OriginalBug("B002", "a class slot above 2 returned an unset value", "a slot above 2 offers nothing (no caller asks for one)", "src/game/chargen/chargen.c:701-765")]
        public static bool AllowedClasses(CreationState s, bool[] allowed, int slot)
        {
            CreationTables t = s.Tables;
            CreationMember member = s.Current;
            bool any = false;
            if (slot == 0)
            {
                for (int k = 0; k < 6; k++) allowed[k] = t.RaceClassAllowed[member.Race, k];
                for (int k = 0; k < 6; k++) if (allowed[k]) any = true;
            }
            else if (slot == 1)
            {
                for (int k = 0; k < 6; k++) allowed[k] = t.RaceClass2Allowed[member.Race, member.Class(0), k];
                for (int k = 0; k < 6; k++) if (allowed[k]) any = true;
            }
            else if (slot == 2)
            {
                for (int k = 0; k < 6; k++) allowed[k] = false;
                int c0 = member.Class(0), c1 = member.Class(1);
                if (member.Race == RaceElf)
                {
                    if (c0 == ClassFighter)
                    {
                        if (c1 == ClassMage) allowed[ClassThief] = true;
                        if (c1 == ClassThief) allowed[ClassMage] = true;
                    }
                    if (c0 == ClassMage)
                    {
                        if (c1 == ClassFighter) allowed[ClassThief] = true;
                        if (c1 == ClassThief) allowed[ClassFighter] = true;
                    }
                    if (c0 == ClassThief)
                    {
                        if (c1 == ClassMage) allowed[ClassFighter] = true;
                        if (c1 == ClassFighter) allowed[ClassMage] = true;
                    }
                }
                else if (member.Race == RaceHalfElf)
                {
                    if (c0 == ClassFighter)
                    {
                        if (c1 == ClassMage)
                        {
                            allowed[ClassThief] = true;
                            allowed[ClassCleric] = true;
                        }
                        if (c1 == ClassThief) allowed[ClassMage] = true;
                        if (c1 == ClassCleric) allowed[ClassMage] = true;
                    }
                    if (c0 == ClassMage)
                    {
                        if (c1 == ClassFighter)
                        {
                            allowed[ClassThief] = true;
                            allowed[ClassCleric] = true;
                        }
                        if (c1 == ClassThief) allowed[ClassFighter] = true;
                        if (c1 == ClassCleric) allowed[ClassFighter] = true;
                    }
                    if (c0 == ClassThief)
                    {
                        if (c1 == ClassMage) allowed[ClassFighter] = true;
                        if (c1 == ClassFighter) allowed[ClassMage] = true; // DF-E80: the original offered the cleric here too
                    }
                    if (c0 == ClassCleric)
                    {
                        if (c1 == ClassMage) allowed[ClassFighter] = true;
                        if (c1 == ClassFighter) allowed[ClassMage] = true;
                    }
                }
                for (int k = 0; k < 6; k++) if (allowed[k]) any = true;
            }
            return any;
        }

        /// <summary>
        /// Clears the three class slots of the member being made with their levels and experience, all as in a new record (-1;
        /// a level of 0 would count as drained away): the class screen on entry and when its back card starts the choice over.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_class")]
        [OriginalBug("DF-E732", "going back to the class screen cleared only the classes, so a member rolled with several classes and then made with fewer kept the levels and the experience of the classes given up, " +
                                "and its sheet and its saves showed them (the fork's find, in all three games)",
                     "Thomas, 23.12.2026: fixed - the levels and the experience go with the classes", "src/game/chargen/chargen.c:1113-1126, 0x000128d0, 0x00010c24, prophet-code1 0x00014730")]
        public static void ClearClasses(CreationState s)
        {
            for (int i = 0; i < 3; i++)
            {
                s.Current.SetClass(i, ClassNone);
                s.Current.SetLevel(i, -1);
                s.Current.SetExperience(i, -1);
            }
        }

        /// <summary>
        /// Puts the classes of the member being made into the order of a multi-class character: fighter first in fighter
        /// pairs, cleric first with a ranger, thief or mage, mage first with a thief; three classes become fighter / mage /
        /// thief (with a thief) or fighter / mage / cleric. The class screen calls it once the choice is taken.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_order_classes")]
        [OriginalBug("B005", "a class pair that matches no rule left the combination unassigned", "such a pair keeps its order (unreachable: every pair the class tables offer has a rule)",
                     "src/game/chargen/chargen.c:646-677")]
        public static void OrderClasses(CreationState s)
        {
            CreationMember member = s.Current;
            switch (Combination(member))
            {
                case ComboFighterThief: case ComboFighterCleric: case ComboFighterMage:
                    if (member.Class(0) != ClassFighter) SwapClasses(member);
                    break;
                case ComboClericThief: case ComboRangerCleric: case ComboClericMage:
                    if (member.Class(0) != ClassCleric) SwapClasses(member);
                    break;
                case ComboMageThief:
                    if (member.Class(0) != ClassMage) SwapClasses(member);
                    break;
                case ComboTripleThief:
                    member.SetClass(0, ClassFighter); member.SetClass(1, ClassMage); member.SetClass(2, ClassThief);
                    break;
                case ComboTriple:
                    member.SetClass(0, ClassFighter); member.SetClass(1, ClassMage); member.SetClass(2, ClassCleric);
                    break;
            }
        }

        // chargen_swap_bytes on the first two class slots.
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_swap_bytes")]
        static void SwapClasses(CreationMember m)
        {
            int c = m.Class(0);
            m.SetClass(0, m.Class(1));
            m.SetClass(1, c);
        }

        /// <summary>
        /// The class combination of <paramref name="member"/> (the row of the starting equipment): the class itself for one
        /// class, a pair's combination in either order, and for three classes the triple with or without the thief.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/equipment.c", "chargen_class_combo")]
        [OriginalBug("B011", "an unsupported class pair left the result unassigned", "such a pair gives its first class (unreachable: every pair the class tables offer has a combination)",
                     "src/game/chargen/equipment.c:15-47")]
        [OriginalBug("B220", "for an unsupported class pair the original returned the low byte of a register never set on that path",
                     "such a pair gives its first class (unreachable, as B011)", "src/game/chargen/equipment.c:15-47")]
        public static int ClassCombo(CreationMember member) => Combination(member);

        // The combination rule chargen_order_classes and chargen_class_combo share, line for line the same in both.
        static int Combination(CreationMember m)
        {
            int c0 = m.Class(0), c1 = m.Class(1), c2 = m.Class(2);
            int combo = -1;
            if (c1 == ClassNone) combo = c0;
            else if (c2 == ClassNone)
            {
                if (c0 == ClassFighter)
                {
                    if (c1 == ClassThief) combo = ComboFighterThief;
                    if (c1 == ClassCleric) combo = ComboFighterCleric;
                    if (c1 == ClassMage) combo = ComboFighterMage;
                }
                if (c0 == ClassThief)
                {
                    if (c1 == ClassFighter) combo = ComboFighterThief;
                    if (c1 == ClassCleric) combo = ComboClericThief;
                    if (c1 == ClassMage) combo = ComboMageThief;
                }
                if (c0 == ClassRanger) combo = ComboRangerCleric;
                if (c0 == ClassCleric)
                {
                    if (c1 == ClassFighter) combo = ComboFighterCleric;
                    if (c1 == ClassThief) combo = ComboClericThief;
                    if (c1 == ClassMage) combo = ComboClericMage;
                    if (c1 == ClassRanger) combo = ComboRangerCleric;
                }
                if (c0 == ClassMage)
                {
                    if (c1 == ClassFighter) combo = ComboFighterMage;
                    if (c1 == ClassCleric) combo = ComboClericMage;
                    if (c1 == ClassThief) combo = ComboMageThief;
                }
                if (combo == -1) combo = c0; // B005, B011, B220: unassigned in the original
            }
            else if (c0 == ClassThief || c1 == ClassThief || c2 == ClassThief) combo = ComboTripleThief;
            else combo = ComboTriple;
            return combo;
        }

        /// <summary>
        /// Marks in <paramref name="allowed"/>[0..5] which alignments the member being made may take: a paladin only lawful
        /// good; a thief in any class slot never lawful good; a ranger in the first or second slot never one of the three
        /// neutral alignments.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_allowed_alignments")]
        public static void AllowedAlignments(CreationState s, bool[] allowed)
        {
            CreationMember member = s.Current;
            for (int k = 0; k < 6; k++) allowed[k] = true;
            if (member.Class(0) == ClassPaladin)
            {
                for (int k = 0; k < 6; k++) allowed[k] = false;
                allowed[AlignLawfulGood] = true;
                return;
            }
            if (member.Class(0) == ClassThief || member.Class(1) == ClassThief || member.Class(2) == ClassThief) allowed[AlignLawfulGood] = false;
            if (member.Class(0) == ClassRanger || member.Class(1) == ClassRanger)
            {
                allowed[AlignLawfulNeutral] = false;
                allowed[AlignTrueNeutral] = false;
                allowed[AlignChaoticNeutral] = false;
            }
        }

        /// <summary>The number of classes of <paramref name="m"/>: 1, 2 with a second slot, one more with a third.</summary>
        static int ClassCount(CreationMember m)
        {
            int n = 1;
            if (m.Class(1) != ClassNone) n = 2;
            if (m.Class(2) != ClassNone) n++;
            return n;
        }

        /// <summary>
        /// Gives the member being made the starting experience, shared equally between its classes, and sets each class's
        /// level to the number of thresholds of the experience table the share has reached.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_set_start_levels")]
        public static void SetStartLevels(CreationState s)
        {
            CreationTables t = s.Tables;
            CreationMember member = s.Current;
            int classCount = ClassCount(member);
            for (int k = 0; k < classCount; k++)
            {
                member.SetExperience(k, t.StartingXp / classCount);
                int level;
                for (level = 0; level < LevelsPerClass; level++) if (member.Experience(k) / t.XpUnit < t.ClassXp[member.Class(k), level]) break;
                member.SetLevel(k, level);
            }
        }

        /// <summary>Rolls the starting age of the member being made: the race's base age plus its dice.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_roll_age")]
        public static void RollAge(CreationState s)
        {
            CreationTables t = s.Tables;
            CreationMember member = s.Current;
            int race = member.Race;
            member.Age = t.AgeBase[race] + Dice.Roll(s.Random, t.AgeDice[race], t.AgeSides[race], 0, 0);
        }

        /// <summary>
        /// Rolls the six ability scores of the member being made, 3d6 + 3 each, as the rolled scores; a strength of 18 or
        /// more rolls the exceptional strength percentile (d100) for a fighter, paladin or ranger first class or a fighter
        /// (with <see cref="CreationTables.ExceptionalInAnyClass"/> also a ranger) in a later slot, unless the member is a halfling. Both columns of the abilities are cleared first.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_roll_abilities")]
        [PortedFrom("prophet-code1", "0x000148d4")]
        public static void RollAbilities(CreationState s)
        {
            CreationMember member = s.Current;
            for (int k = 0; k < 7; k++) { member.SetAbility(k, Rolled, 0); member.SetAbility(k, Current, 0); }
            for (int k = 0; k < 6; k++) member.SetAbility(k, Rolled, Dice.Roll(s.Random, 3, 6, 0, 0) + 3);
            if (member.Ability(AbilityStrength, Rolled) >= 18 && member.Race != RaceHalfling
                && (member.Class(0) == ClassPaladin || member.Class(0) == ClassRanger || member.Class(0) == ClassFighter
                    || member.Class(1) == ClassFighter || member.Class(2) == ClassFighter || s.Tables.ExceptionalInAnyClass && ExceptionalStrength(member)))
                member.SetAbility(AbilityStrengthPercent, Rolled, Dice.Roll(s.Random, 1, 100, 0, 0));
        }

        /// <summary>
        /// Rolls the hit points of the member being made: for every class one die of the class's hit die per level,
        /// averaged over the classes, plus the constitution bonus per level by the same row and the same score as the
        /// upper bound of <see cref="ApplyLimits"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_roll_hit_points")]
        [OriginalBug("B008", "the constitution bonus was added once, not per level, while chargen_apply_limits counts it per level in the upper bound",
                     "the bonus counts per level of the highest class level, as in the upper bound (owner's decision of 19.12.2026, against the recommendation to keep it)",
                     "src/game/chargen/chargen.c:1222-1238, :1236")]
        [OriginalBug("B007", "the hit point bonus came from the row of the last class, the upper bound's from the first (or a ranger in the second slot)",
                     "the roll takes the upper bound's row (owner's decision of 19.12.2026, with B008)", "src/game/chargen/chargen.c:1231, :1236, :1204-1206")]
        [OriginalBug("B006", "the roll read the constitution before the racial limits (3d6 + 3, 6 to 21; 20 and 21 lie past the 19 entries of the table), the upper bound after them",
                     "the roll reads the score the limits leave (racial limits, class minimums) and, as the upper bound, counts a negative bonus as 0 (owner's decision of 19.12.2026, this reading confirmed by the owner the same day)",
                     "src/game/chargen/chargen.c:1236, :1168-1183, :1207-1208")]
        public static void RollHitPoints(CreationState s)
        {
            CreationTables t = s.Tables;
            CreationMember member = s.Current;
            int classCount = ClassCount(member);
            int hpSum = 0;
            for (int k = 0; k < classCount; k++)
            {
                int cls = member.Class(k);
                hpSum += Dice.Roll(s.Random, member.Level(k), t.ClassHitDie[cls], 0, 0);
            }
            hpSum /= classCount;
            // B006, B007, B008: once, from the last class's row and the score before the limits, in the original
            hpSum += ConBonusPerLevel(t, member, LimitedScore(t, member, AbilityConstitution)) * HighestLevel(member, classCount);
            member.MaxHitPoints = hpSum;
        }

        /// <summary>
        /// The constitution bonus per level the upper bound counts for <paramref name="member"/> with constitution
        /// <paramref name="con"/>: the row of the first class, or of the ranger as second class; a negative adjustment counts 0
        /// unless <see cref="CreationTables.ConstitutionLossCounts"/>.
        /// </summary>
        static int ConBonusPerLevel(CreationTables t, CreationMember member, int con)
        {
            int cls = member.Class(0);
            if (member.Class(1) == ClassRanger) cls = ClassRanger;
            int bonus = t.ConHpAdjust[cls / 3, con - 1];
            return bonus < 0 && !t.ConstitutionLossCounts ? 0 : bonus;
        }

        /// <summary>Whether strength 18 has a percentile for <paramref name="member"/>: a paladin as first class, a ranger or fighter in any slot (the limits of every game).</summary>
        static bool ExceptionalStrength(CreationMember member) =>
            member.Class(0) == ClassPaladin || member.Class(0) == ClassRanger || member.Class(1) == ClassRanger || member.Class(2) == ClassRanger
            || member.Class(0) == ClassFighter || member.Class(1) == ClassFighter || member.Class(2) == ClassFighter;

        // The score ability k will have after the limits: the racial least and most plus the racial adjustment, then the
        // least score of each class (the ability part of chargen_apply_limits, for one ability).
        static int LimitedScore(CreationTables t, CreationMember member, int k)
        {
            int race = member.Race, score = member.Ability(k, Rolled);
            int least = t.RaceAbilityMin[race, k] + t.RaceAbilityAdjust[race, k], most = t.RaceAbilityMax[race, k] + t.RaceAbilityAdjust[race, k];
            if (score < least) score = least;
            if (score > most) score = most;
            for (int j = 0; j < 3; j++)
                if (member.Class(j) != ClassNone && score < t.ClassAbilityMin[k, member.Class(j)]) score = t.ClassAbilityMin[k, member.Class(j)];
            return score;
        }

        static int HighestLevel(CreationMember member, int classCount)
        {
            int maxLevel = 0;
            for (int k = 0; k < classCount; k++) if (member.Level(k) > maxLevel) maxLevel = member.Level(k);
            return maxLevel;
        }

        /// <summary>
        /// Applies the racial limits and the class minimums to the member being made after a roll or an edit, then limits
        /// the hit points. Each ability is clamped to the race's least and most plus the racial adjustment; strength 18 gets
        /// at least 18/01; the percentile stays only for a paladin, ranger or fighter with strength 18 and is capped at 100;
        /// an ability below the minimum of one of the member's classes is raised to it. <see cref="CreationState.HpMax"/> is
        /// the most the member can have (the hit die times the level for every class, averaged over the classes, plus the
        /// constitution bonus per level), <see cref="CreationState.HpMin"/> the least (the lowest class level plus the same
        /// bonus); the maximum hit points are brought into that range and the armour class base is reset to 10.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_apply_limits")]
        [PortedFrom("prophet-code1", "0x00014a3c")]
        [OriginalBugKept("B003", "session's decision (stage title, menus and character creation, 19.12.2026): the table of class minimums keeps its 15 columns, of which only the six class codes are read",
                         "src/app/code1/main_data.c:123-129")]
        public static void ApplyLimits(CreationState s)
        {
            CreationTables t = s.Tables;
            CreationMember member = s.Current;
            int race = member.Race;
            for (int k = 0; k < 6; k++)
            {
                int least = t.RaceAbilityMin[race, k] + t.RaceAbilityAdjust[race, k], most = t.RaceAbilityMax[race, k] + t.RaceAbilityAdjust[race, k];
                if (member.Ability(k, Rolled) < least) member.SetAbility(k, Rolled, least);
                if (member.Ability(k, Rolled) > most) member.SetAbility(k, Rolled, most);
            }
            if (member.Ability(AbilityStrength, Rolled) == 18 && member.Ability(AbilityStrengthPercent, Rolled) == 0)
                member.SetAbility(AbilityStrengthPercent, Rolled, member.Ability(AbilityStrengthPercent, Rolled) + 1);
            if (member.Ability(AbilityStrength, Rolled) < 18 || !ExceptionalStrength(member))
                member.SetAbility(AbilityStrengthPercent, Rolled, 0);
            for (int k = 0; k < 6; k++)
                for (int j = 0; j < 3; j++)
                    if (member.Class(j) != ClassNone && member.Ability(k, Rolled) < t.ClassAbilityMin[k, member.Class(j)])
                        member.SetAbility(k, Rolled, t.ClassAbilityMin[k, member.Class(j)]);
            int classCount = ClassCount(member);
            s.HpMax = 0;
            s.HpMin = 99;
            for (int k = 0; k < classCount; k++)
            {
                int classId = member.Class(k), hpSum = 0;
                for (int j = 0; j < member.Level(k); j++)
                {
                    int die = t.ClassHitDie[classId];
                    if (die < 1) die = 1;
                    hpSum += die;
                }
                s.HpMax += hpSum;
                if (member.Level(k) < s.HpMin) s.HpMin = member.Level(k);
            }
            int maxLevel = HighestLevel(member, classCount);
            s.HpMax /= classCount;
            int conBonus = ConBonusPerLevel(t, member, member.Ability(AbilityConstitution, Rolled));
            s.HpMax += conBonus * maxLevel;
            s.HpMin += conBonus * maxLevel;
            if (s.HpMin < 1 && t.ConstitutionLossCounts) s.HpMin = 1;
            member.ArmourClassBase = ArmourClassStart;
            if (s.HpMax < s.HpMin) s.HpMax = s.HpMin;
            if (member.MaxHitPoints < s.HpMin) member.MaxHitPoints = s.HpMin;
            if (member.MaxHitPoints > s.HpMax) member.MaxHitPoints = s.HpMax;
            if (member.MaxHitPoints == 0) member.MaxHitPoints = 1;
            if (member.Ability(AbilityStrengthPercent, Rolled) > 100) member.SetAbility(AbilityStrengthPercent, Rolled, 100);
        }

        /// <summary>Rolls a whole new character for the member being made: starting levels, age, abilities and hit points, then the limits.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_roll_character")]
        public static void RollCharacter(CreationState s)
        {
            SetStartLevels(s);
            RollAge(s);
            RollAbilities(s);
            RollHitPoints(s);
            ApplyLimits(s);
        }

        /// <summary>
        /// The review screen's start: the random generator is seeded with the clock (<paramref name="ticks"/>, the
        /// original's clock_ticks) and the member is rolled. The reroll card calls <see cref="RollCharacter"/> again, unseeded.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_step_review")]
        public static void BeginReview(CreationState s, uint ticks)
        {
            s.Random.Seed(ticks);
            RollCharacter(s);
            s.StatSelected = -1;
        }

        /// <summary>The armour class the stat panel shows: the base plus the dexterity adjustment.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_draw_stat_panel")]
        public static int ArmourClassShown(CreationState s)
        {
            CreationMember member = s.Current;
            return member.ArmourClassBase + s.Tables.DexAcAdjust[member.Ability(AbilityDexterity, Rolled) - 1];
        }

        /// <summary>
        /// The line of the stat panel under the cursor's screen row <paramref name="row"/> (the original's x, which
        /// revenloft-re's statedit.c calls col): 0-5 the abilities, 10 the hit points, -1 none. The lines are 10 rows apart
        /// from row 0x60; a row above 0x60 by less than 10 still gives line 0.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/statedit.c", "chargen_stat_line_at")]
        public static int StatLineAt(int row)
        {
            int line = (row - 0x60) / 10;
            if (line >= 0 && line < 6 || line == StatLineHitPoints) return line;
            return -1;
        }

        /// <summary>
        /// A raise (<paramref name="raise"/> true) or lower of the selected line (<see cref="CreationState.StatSelected"/>)
        /// with the buttons of the click (<see cref="CreationState.Buttons"/>): the left button changes the score by one,
        /// another button sets it to the most (20; strength also percentile 100; hit points 1000) or to 0; a strength of
        /// 18 is raised in its percentile for a fighter, paladin or ranger first class and lowered in the percentile down
        /// to 1 before the score itself; then <see cref="ApplyLimits"/> brings everything back into range. Returns false
        /// when no line is selected.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/statedit.c", "chargen_stat_adjust")]
        [PortedFrom("prophet-code1", "0x0001561c")]
        [OriginalBugKept("DF-E94", "session's decision (stage title, menus and character creation, 19.12.2026; found in the fork's port, not in revenloft-re's list), reported to the lead: " +
                         "the left button's lower card does nothing on strength 18 of a member who is not a fighter, paladin or ranger - its percentile is 0, the lower takes it to 255 and the limits clear it again; another button still lowers it",
                         "src/game/chargen/statedit.c:39-40")]
        [OriginalBugKept("DF-E95", "session's decision (stage title, menus and character creation, 19.12.2026; found in the fork's port, not in revenloft-re's list), reported to the lead: " +
                         "a cleric / ranger with strength 18 keeps an exceptional strength of 01 (the limits give and keep it for the ranger in the second slot), which neither the roll nor the raise card changes, as both look at the first class only",
                         "src/game/chargen/statedit.c:39, src/game/chargen/chargen.c:1146-1147, :1174-1179")]
        public static bool AdjustStat(CreationState s, bool raise)
        {
            CreationMember member = s.Current;
            int sel = s.StatSelected;
            if (sel == -1) return false;
            bool left = (s.Buttons & 1) != 0;
            if (sel < 6)
            {
                if (sel == AbilityStrength)
                {
                    if (left)
                    {
                        if (member.Ability(sel, Rolled) == 18)
                        {
                            if (raise)
                            {
                                if (member.Class(0) == ClassPaladin || member.Class(0) == ClassRanger || member.Class(0) == ClassFighter
                                    || s.Tables.ExceptionalInAnyClass && ExceptionalStrength(member))
                                    member.SetAbility(AbilityStrengthPercent, Rolled, member.Ability(AbilityStrengthPercent, Rolled) + 1);
                            }
                            else if (member.Ability(AbilityStrengthPercent, Rolled) != 1)
                                member.SetAbility(AbilityStrengthPercent, Rolled, member.Ability(AbilityStrengthPercent, Rolled) - 1); // DF-E94: 0 becomes 255
                            else member.SetAbility(sel, Rolled, member.Ability(sel, Rolled) - 1);
                        }
                        else if (raise) member.SetAbility(sel, Rolled, member.Ability(sel, Rolled) + 1);
                        else member.SetAbility(sel, Rolled, member.Ability(sel, Rolled) - 1);
                    }
                    else
                    {
                        member.SetAbility(sel, Rolled, raise ? 20 : 0);
                        member.SetAbility(AbilityStrengthPercent, Rolled, raise ? 100 : 0);
                    }
                }
                else if (left) member.SetAbility(sel, Rolled, member.Ability(sel, Rolled) + (raise ? 1 : -1));
                else member.SetAbility(sel, Rolled, raise ? 20 : 0);
            }
            else if (sel == StatLineHitPoints)
            {
                if (left) member.MaxHitPoints = member.MaxHitPoints + (raise ? 1 : -1);
                else member.MaxHitPoints = raise ? 1000 : 0;
            }
            ApplyLimits(s);
            return true;
        }

        /// <summary>
        /// The hit code of screen row <paramref name="row"/>, column <paramref name="col"/> on screen <paramref name="step"/>:
        /// 1 + the index of the card (cards 0-5, or 6-8 on the review screen) that holds it, <see cref="HitBack"/> for the
        /// card at the foot of the sheet column, <see cref="HitAccept"/> for the accept card (class and portrait screens
        /// only) or <see cref="HitNone"/>. Where cards overlap the later test wins.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_hit_test")]
        public static int HitTest(CreationTables t, int step, int row, int col)
        {
            int hit = HitNone, card, cardEnd;
            if (step == StepReview) { card = 6; cardEnd = 9; }
            else { card = 0; cardEnd = 6; }
            for (; card < cardEnd; card++)
                if (row >= t.CardRow[card] && t.CardRow[card] + t.CardRows > row && col >= t.CardColumn[card] && t.CardColumn[card] + t.CardColumns > col) hit = card + 1;
            if (row >= t.BackRow && row < t.BackRowEnd && col >= t.BackColumn && col < t.BackColumnEnd) hit = HitBack;
            int acceptRow = t.CardRow[t.AcceptRowCard], acceptCol = t.CardColumn[t.AcceptColumnCard];
            if ((step == StepClass || step == StepPortrait) && row >= acceptRow && acceptRow + t.CardRows > row && col >= acceptCol && acceptCol + t.CardColumns > col)
                hit = HitAccept;
            return hit;
        }

        /// <summary>Keeps the member being made after its name is entered: it is made and its status cleared.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_keep_or_delete")]
        public static void Keep(CreationState s)
        {
            s.Made[s.Slot] = true;
            s.Current.Status = 0;
        }

        /// <summary>Discards the member being made: it is not made and its record is marked gone.</summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_keep_or_delete")]
        public static void Discard(CreationState s)
        {
            s.Made[s.Slot] = false;
            s.Current.Status |= StatusGone;
        }

        /// <summary>
        /// Gives both new members the starting equipment of their class combination and race: head, body, both hands and
        /// the first ten pack slots. If both have the same combination and race, the second loses the containers of its
        /// pack again (<paramref name="itemKind"/>: an item's kind, OBJECTS.DAT +0x2F; 1 is a container).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/equipment.c", "chargen_assign_start_equipment")]
        public static void AssignStartEquipment(CreationState s, Func<int, int> itemKind)
        {
            for (int member = 0; member < 2; member++)
            {
                CreationMember pm = s.Party[member];
                StartEquipment start = s.Tables.StartEquipment[ClassCombo(pm), pm.Race];
                pm.SetItem(SlotHand0, start.Hand0);
                pm.SetItem(SlotHand1, start.Hand1);
                pm.SetItem(SlotBody, start.Body);
                pm.SetItem(SlotHead, start.Head);
                for (int slot = 0; slot < PackSlots; slot++) pm.SetItem(slot, slot < start.Pack.Length ? start.Pack[slot] : -1);
            }
            if (ClassCombo(s.Party[0]) == ClassCombo(s.Party[1]) && s.Party[0].Race == s.Party[1].Race)
            {
                CreationMember pm = s.Party[1];
                for (int slot = 0; slot < PackSlots; slot++)
                    if (pm.Item(slot) >= 0 && itemKind(pm.Item(slot)) == ItemKindContainer) pm.SetItem(slot, -1);
            }
        }

        /// <summary>
        /// Finishes the two new members' records as the creation program leaves them: the run-time part cleared, armour
        /// class base 10, hit points at the maximum, the current scores the rolled ones, and the caster bits from the
        /// classes (cleric: priest, mage: mage).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_write_chars")]
        [NotOriginal(NotOriginalKind.Addition, "the records are not written to the file CHARS, the original's hand-over from the creation program to the game: the game takes them from the creation state")]
        public static void FinishRecords(CreationState s)
        {
            for (int member = 0; member < 2; member++)
            {
                CreationMember p = s.Party[member];
                p.ClearRunTime();
                p.ArmourClassBase = ArmourClassStart;
                p.HitPoints = p.MaxHitPoints;
                for (int k = 0; k < 7; k++) p.SetAbility(k, Current, p.Ability(k, Rolled));
                p.Caster = 0;
                if (p.Class(0) == ClassCleric || p.Class(1) == ClassCleric || p.Class(2) == ClassCleric) p.Caster |= CasterPriest;
                if (p.Class(0) == ClassMage || p.Class(1) == ClassMage || p.Class(2) == ClassMage) p.Caster |= CasterMage;
            }
        }

        /// <summary>
        /// Leaves the creation with both members made: the starting equipment, the finished records, and the four records
        /// as the game reads them (members 2 and 3 as <see cref="Init"/> left them). The screens call it only when both are made.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/chargen/chargen.c", "chargen_finish_and_exit")]
        [OriginalBug("B004", "the exit code 0xb, the same as 10 but leaving the devices open, is a dead branch", "not ported: this is the way of code 10 with both members made",
                     "src/game/chargen/chargen.c:1743-1758")]
        public static Character[] Finish(CreationState s, Func<int, int> itemKind)
        {
            AssignStartEquipment(s, itemKind);
            FinishRecords(s);
            var party = new Character[s.Party.Length];
            for (int i = 0; i < party.Length; i++) party[i] = s.Party[i].ToCharacter();
            return party;
        }
    }
}
