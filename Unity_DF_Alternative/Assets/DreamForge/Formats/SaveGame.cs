// SPDX-License-Identifier: GPL-3.0-only
// SAVE.DAT party and built-in characters, from docs/formats/saves.md ("SAVE.DAT", "Character record", "Reading a
// character (M)"). Where the parts are comes from the game's SaveLayout; without one, M's. Cross-check: tools/save_dump.py.
using System;
using System.IO;
using System.Text;
using DreamForge.Core;

namespace DreamForge.Formats
{
    public sealed class Character
    {
        public const int RecordSize = 0x41C;
        public const int Classes = 3, Abilities = 6, ItemSlots = 21, BackpackSlots = 12;
        public const int StatusEmpty = 0x8000;

        /// <summary>Where the record starts in the save (for checks against the bytes).</summary>
        public int Offset;
        public string Name;
        public int Status, Portrait, Sex, Race, Alignment, BaseArmourClass, HitPoints, MaxHitPoints, Thac0;
        /// <summary>Which spells the character casts (bits: 1 priest, 2 mage, 4 paladin); 0 when the layout has no field.</summary>
        public int Caster;
        /// <summary>Temporary and extra hit points, counted with <see cref="HitPoints"/> for the health bar; 0 when not in the layout.</summary>
        public int TempHitPoints, AbsorbExtra;
        public int[] ClassIds = new int[Classes];
        public int[] Levels = new int[Classes];
        public uint[] Experience = new uint[Classes];
        public int[] BaseAbility = new int[Abilities];
        public int[] Ability = new int[Abilities];
        public int BaseExceptionalStrength, ExceptionalStrength;
        /// <summary>OBJECTS.DAT item types, -1 = empty, in <see cref="SlotNames"/> order.</summary>
        public int[] Items = new int[ItemSlots];

        // The run-time part (revenloft-re include/records.h, struct party_member +0x10b on); 0 when the layout has no field.
        /// <summary>Game tick until which hand 0 / 1 cannot be used, 0 = ready (+0x10b).</summary>
        public int[] HandCooldown = new int[2];
        /// <summary>Damage the armour spell still absorbs (+0x117); strength and dexterity added by spells 0x5e, 0x5f (+0x123, +0x127).</summary>
        public int ArmourAbsorb, StrengthBoost, DexBoost;
        /// <summary>Bit n: the item in slot n is identified (+0x12b).</summary>
        public int Identified;
        /// <summary>EFFECT_* bits, one per spell effect (+0x132), and the game tick at which effect n ends (+0x136), as many as the layout has.</summary>
        public int Effects;
        public int[] EffectTimer = new int[SaveLayout.EffectCountS];
        /// <summary>The effects <see cref="Effects"/> holds in a game with a second word.</summary>
        public const int FirstWordEffects = 26;
        /// <summary>The second word of effect bits (M): bit n - <see cref="FirstWordEffects"/> for effect n; 0 in a game with one word.</summary>
        public int Effects2;
        /// <summary>Whether effect <paramref name="n"/> works, whichever word holds its bit.</summary>
        public bool HasEffect(int n) => n < FirstWordEffects ? (Effects >> n & 1) != 0 : (Effects2 >> n - FirstWordEffects & 1) != 0;
        /// <summary>The armour value the bark skin gives while it works (M).</summary>
        public int BarkSkin;
        /// <summary>P: the hours the water lasts, and the level and cell of the lock tried last.</summary>
        public int Water, TriedLockLevel, TriedLockCell;
        /// <summary>P: the hours it is still blinded; 0 with the status: for good. The game tick at which it is dazed no more.</summary>
        public int BlindHours, DazedUntil;
        /// <summary>P: the days since its death, and the game tick at which a curse a spell holds off comes back; 0 none.</summary>
        public int DaysDead, CurseReturns;
        /// <summary>The bonus a spell gave the item in each slot (M); nothing sets it before the spells are there.</summary>
        public int[] SlotBonus = new int[ItemSlots];
        /// <summary>The face a disguised member shows (M), counted like <see cref="Portrait"/>.</summary>
        public int DisguisePortrait;
        /// <summary>Game tick at which hand 0 / 1 is ready again, [2] hurt until (+0x19e); last damage dealt per hand, [2] taken (+0x1aa).</summary>
        public int[] HandReady = new int[3];
        public int[] LastDamage = new int[3];
        /// <summary>Strength saved while item 0x54 is worn ([0], +0x1b6) and while giant strength lasts (+0x1be).</summary>
        public int[] ItemStrengthSaved = new int[2];
        public int GiantStrengthSaved;
        /// <summary>Bits of the effects of the spell items (S: nine, 0x7e..0x86; +0x1c2) and the tick each ends (+0x1c6), as many as the layout has.</summary>
        public int ItemEffects;
        public int[] ItemTimer = new int[SaveLayout.ItemEffectCountS];
        /// <summary>Game tick of the next strength drain recovery (+0x1ee).</summary>
        public int StrengthDrainTick;
        /// <summary>Game tick at which its paralysis ends (M); 0 none.</summary>
        public int ParalysedUntil;

        // The spell books and the spell panel (revenloft-re include/records.h, struct party_member +0x6a, +0x12f, +0x130, +0x1f2).
        /// <summary>Spell levels per book (rows of <see cref="MageSpells"/> and <see cref="PriestSpells"/>).</summary>
        public const int SpellLevels = 8;
        /// <summary>Spells per spell level in a book row (S: 10; M and P: 18, docs/formats/saves.md); from the layout.</summary>
        public int SpellsPerLevel = SaveLayout.SpellsPerLevelS;
        /// <summary>
        /// The spell cells of the mage and the priest book (+0x6a, +0xba in S), level by level: per cell the low four bits
        /// the times the spell is memorised (0xf: the spell is not in the book), the high four bits the casts left until the
        /// next rest. All 0xf when the layout has no books.
        /// </summary>
        public byte[] MageSpells = Unknown(SpellLevels * SaveLayout.SpellsPerLevelS), PriestSpells = Unknown(SpellLevels * SaveLayout.SpellsPerLevelS);
        /// <summary>The spell panel's level shown (+0x12f, s8) and its first line shown (+0x130, u8).</summary>
        public int SpellLevelShown, SpellFirstShown;
        /// <summary>The Stoneskin counter (+0x1f2, unk_1f2 in revenloft-re): raised by the spell, lowered when its effect ends.</summary>
        public int StoneskinCount;
        /// <summary>The whole record as stored (<see cref="SaveLayout.RecordSize"/> bytes), for the fields not read above.</summary>
        public byte[] Record;

        /// <summary>Status 0x8000: an empty slot (in M and P also a dead character).</summary>
        public bool IsEmpty => (Status & StatusEmpty) != 0;

        /// <summary>A copy of every field, its arrays and its record bytes included (the original copies the whole record with memmove).</summary>
        public Character Copy()
        {
            var c = (Character)MemberwiseClone();
            c.ClassIds = (int[])ClassIds.Clone();
            c.Levels = (int[])Levels.Clone();
            c.Experience = (uint[])Experience.Clone();
            c.BaseAbility = (int[])BaseAbility.Clone();
            c.Ability = (int[])Ability.Clone();
            c.Items = (int[])Items.Clone();
            c.HandCooldown = (int[])HandCooldown.Clone();
            c.EffectTimer = (int[])EffectTimer.Clone();
            c.SlotBonus = (int[])SlotBonus.Clone();
            c.HandReady = (int[])HandReady.Clone();
            c.LastDamage = (int[])LastDamage.Clone();
            c.ItemStrengthSaved = (int[])ItemStrengthSaved.Clone();
            c.ItemTimer = (int[])ItemTimer.Clone();
            c.MageSpells = (byte[])MageSpells.Clone();
            c.PriestSpells = (byte[])PriestSpells.Clone();
            c.Record = (byte[])Record?.Clone();
            return c;
        }

        /// <summary>Slot names, in record order from 0x40 (backpack 12, rings 2 (likely), hands 2, body (armour,
        /// cloak or robe: observed sharing one slot), head, neck (likely), shoulder (quiver), wrists).</summary>
        public static readonly string[] SlotNames =
        {
            "backpack 1", "backpack 2", "backpack 3", "backpack 4", "backpack 5", "backpack 6",
            "backpack 7", "backpack 8", "backpack 9", "backpack 10", "backpack 11", "backpack 12",
            "ring", "ring", "right hand", "left hand", "body", "head", "neck", "quiver", "wrists",
        };

        [PortedFrom("revenloft-re", "src/res/record_fmt.c", "fmt_member_decode")]
        public static Character Parse(byte[] b, int o, SaveLayout layout = null)
        {
            layout ??= DefaultLayout;
            if (o < 0 || o + layout.RecordSize > b.Length) throw new InvalidDataException($"character at 0x{o:X} runs past the file");
            int len = 0;
            while (len < 16 && b[o + len] != 0) len++;
            var c = new Character
            {
                Offset = o,
                Name = Encoding.GetEncoding(28591).GetString(b, o, len),
                Status = U16(b, o + 0x10),
                Portrait = (sbyte)b[o + 0x12],
                Sex = b[o + 0x13],
                Race = b[o + 0x14],
                Alignment = b[o + 0x1A],
                BaseArmourClass = (sbyte)b[o + 0x1B],
                HitPoints = S16(b, o + 0x1C),
                MaxHitPoints = S16(b, o + 0x1E),
                BaseExceptionalStrength = b[o + 0x3E],
                ExceptionalStrength = b[o + 0x3F],
                Thac0 = b[o + layout.Thac0At],
                Caster = layout.CasterAt >= 0 ? b[o + layout.CasterAt] : 0,
                TempHitPoints = layout.TempHpAt >= 0 ? BitConverter.ToInt32(b, o + layout.TempHpAt) : 0,
                AbsorbExtra = layout.AbsorbAt >= 0 ? BitConverter.ToInt32(b, o + layout.AbsorbAt) : 0,
            };
            for (int i = 0; i < Classes; i++)
            {
                c.ClassIds[i] = (sbyte)b[o + 0x15 + i];
                c.Levels[i] = S16(b, o + 0x20 + 2 * i);
                c.Experience[i] = BitConverter.ToUInt32(b, o + 0x26 + 4 * i);
            }
            c.Record = new byte[layout.RecordSize];
            Array.Copy(b, o, c.Record, 0, layout.RecordSize);
            for (int i = 0; i < Abilities; i++)
            {
                c.BaseAbility[i] = b[o + 0x32 + 2 * i];
                c.Ability[i] = b[o + 0x33 + 2 * i];
            }
            for (int i = 0; i < ItemSlots; i++) c.Items[i] = S16(b, o + 0x40 + 2 * i);
            ReadInts(b, o, layout.HandCooldownAt, c.HandCooldown);
            c.ArmourAbsorb = S32(b, o, layout.ArmourAbsorbAt);
            c.StrengthBoost = S32(b, o, layout.StrengthBoostAt);
            c.DexBoost = S32(b, o, layout.DexBoostAt);
            c.Identified = S32(b, o, layout.IdentifiedAt);
            c.Effects = S32(b, o, layout.EffectsAt);
            c.EffectTimer = new int[layout.EffectCount];
            ReadInts(b, o, layout.EffectTimerAt, c.EffectTimer);
            c.Effects2 = S32(b, o, layout.Effects2At);
            c.BarkSkin = S32(b, o, layout.BarkSkinAt);
            c.DisguisePortrait = S32(b, o, layout.DisguisePortraitAt);
            c.Water = S32(b, o, layout.WaterAt);
            c.BlindHours = S32(b, o, layout.BlindHoursAt);
            c.DazedUntil = S32(b, o, layout.DazedUntilAt);
            c.DaysDead = S32(b, o, layout.DaysDeadAt);
            c.CurseReturns = S32(b, o, layout.CurseReturnsAt);
            c.TriedLockLevel = S32(b, o, layout.TriedLockLevelAt);
            c.TriedLockCell = S32(b, o, layout.TriedLockCellAt);
            if (layout.SlotBonusAt >= 0) for (int i = 0; i < ItemSlots; i++) c.SlotBonus[i] = b[o + layout.SlotBonusAt + i];
            ReadInts(b, o, layout.HandReadyAt, c.HandReady);
            ReadInts(b, o, layout.LastDamageAt, c.LastDamage);
            ReadInts(b, o, layout.ItemStrengthAt, c.ItemStrengthSaved);
            c.GiantStrengthSaved = S32(b, o, layout.GiantStrengthAt);
            c.ItemEffects = S32(b, o, layout.ItemEffectsAt);
            c.ItemTimer = new int[layout.ItemEffectCount];
            ReadInts(b, o, layout.ItemTimerAt, c.ItemTimer);
            c.StrengthDrainTick = S32(b, o, layout.StrengthDrainAt);
            c.ParalysedUntil = S32(b, o, layout.ParalysedUntilAt);
            if (layout.SpellsAt >= 0)
            {
                int cells = SpellLevels * layout.SpellsPerLevel;
                c.SpellsPerLevel = layout.SpellsPerLevel;
                c.MageSpells = new byte[cells];
                c.PriestSpells = new byte[cells];
                Array.Copy(b, o + layout.SpellsAt, c.MageSpells, 0, cells);
                Array.Copy(b, o + layout.SpellsAt + cells, c.PriestSpells, 0, cells);
            }
            if (layout.SpellLevelShownAt >= 0) c.SpellLevelShown = (sbyte)b[o + layout.SpellLevelShownAt];
            if (layout.SpellFirstShownAt >= 0) c.SpellFirstShown = b[o + layout.SpellFirstShownAt];
            c.StoneskinCount = S32(b, o, layout.StoneskinAt);
            return c;
        }

        /// <summary>
        /// The record as stored, <see cref="SaveLayout.RecordSize"/> bytes: <see cref="Record"/> (zeros for a record made
        /// new) with every field <see cref="Parse"/> reads put over it at its place. The name goes in up to 16 bytes, with a
        /// zero behind it when shorter, as strcpy put it; the bytes no field names (the age at +0x18, +0x11b, +0x1f6 on, the
        /// name's bytes behind its zero) stay as <see cref="Record"/> holds them.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/record_fmt.c", "fmt_member_encode")]
        [NotOriginal(NotOriginalKind.Inferred, "the fields the port does not type (the age, unk_11b, unk_1f6, the name's bytes behind its zero) are written from the record as read; a record made new without one has zeros there")]
        public byte[] Encode(SaveLayout layout = null)
        {
            layout ??= DefaultLayout;
            var b = new byte[layout.RecordSize];
            if (Record != null) Array.Copy(Record, b, Math.Min(Record.Length, b.Length));
            var name = Encoding.GetEncoding(28591).GetBytes(Name ?? "");
            int len = Math.Min(name.Length, 16);
            Array.Copy(name, 0, b, 0, len);
            if (len < 16) b[len] = 0;
            Put16(b, 0x10, Status);
            b[0x12] = (byte)Portrait;
            b[0x13] = (byte)Sex;
            b[0x14] = (byte)Race;
            b[0x1A] = (byte)Alignment;
            b[0x1B] = (byte)BaseArmourClass;
            Put16(b, 0x1C, HitPoints);
            Put16(b, 0x1E, MaxHitPoints);
            for (int i = 0; i < Classes; i++)
            {
                b[0x15 + i] = (byte)ClassIds[i];
                Put16(b, 0x20 + 2 * i, Levels[i]);
                Put32(b, 0x26 + 4 * i, (int)Experience[i]);
            }
            for (int i = 0; i < Abilities; i++)
            {
                b[0x32 + 2 * i] = (byte)BaseAbility[i];
                b[0x33 + 2 * i] = (byte)Ability[i];
            }
            b[0x3E] = (byte)BaseExceptionalStrength;
            b[0x3F] = (byte)ExceptionalStrength;
            for (int i = 0; i < ItemSlots; i++) Put16(b, 0x40 + 2 * i, Items[i]);
            b[layout.Thac0At] = (byte)Thac0;
            if (layout.CasterAt >= 0) b[layout.CasterAt] = (byte)Caster;
            Put32(b, layout.TempHpAt, TempHitPoints);
            Put32(b, layout.AbsorbAt, AbsorbExtra);
            PutInts(b, layout.HandCooldownAt, HandCooldown);
            Put32(b, layout.ArmourAbsorbAt, ArmourAbsorb);
            Put32(b, layout.StrengthBoostAt, StrengthBoost);
            Put32(b, layout.DexBoostAt, DexBoost);
            Put32(b, layout.IdentifiedAt, Identified);
            Put32(b, layout.EffectsAt, Effects);
            PutInts(b, layout.EffectTimerAt, EffectTimer);
            Put32(b, layout.Effects2At, Effects2);
            Put32(b, layout.BarkSkinAt, BarkSkin);
            Put32(b, layout.DisguisePortraitAt, DisguisePortrait);
            Put32(b, layout.WaterAt, Water);
            Put32(b, layout.DaysDeadAt, DaysDead);
            Put32(b, layout.CurseReturnsAt, CurseReturns);
            Put32(b, layout.BlindHoursAt, BlindHours);
            Put32(b, layout.DazedUntilAt, DazedUntil);
            Put32(b, layout.TriedLockLevelAt, TriedLockLevel);
            Put32(b, layout.TriedLockCellAt, TriedLockCell);
            if (layout.SlotBonusAt >= 0) for (int i = 0; i < ItemSlots; i++) b[layout.SlotBonusAt + i] = (byte)SlotBonus[i];
            PutInts(b, layout.HandReadyAt, HandReady);
            PutInts(b, layout.LastDamageAt, LastDamage);
            PutInts(b, layout.ItemStrengthAt, ItemStrengthSaved);
            Put32(b, layout.GiantStrengthAt, GiantStrengthSaved);
            Put32(b, layout.ItemEffectsAt, ItemEffects);
            PutInts(b, layout.ItemTimerAt, ItemTimer);
            Put32(b, layout.StrengthDrainAt, StrengthDrainTick);
            Put32(b, layout.ParalysedUntilAt, ParalysedUntil);
            if (layout.SpellsAt >= 0)
            {
                int cells = SpellLevels * layout.SpellsPerLevel;
                Array.Copy(MageSpells, 0, b, layout.SpellsAt, cells);
                Array.Copy(PriestSpells, 0, b, layout.SpellsAt + cells, cells);
            }
            if (layout.SpellLevelShownAt >= 0) b[layout.SpellLevelShownAt] = (byte)SpellLevelShown;
            if (layout.SpellFirstShownAt >= 0) b[layout.SpellFirstShownAt] = (byte)SpellFirstShown;
            Put32(b, layout.StoneskinAt, StoneskinCount);
            return b;
        }

        static void Put16(byte[] b, int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); }

        // An s32 field of the record, nothing when the layout has none (at < 0); an array of them likewise.
        static void Put32(byte[] b, int at, int v)
        {
            if (at < 0) return;
            b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); b[at + 2] = (byte)(v >> 16); b[at + 3] = (byte)(v >> 24);
        }

        static void PutInts(byte[] b, int at, int[] from)
        {
            if (at < 0) return;
            for (int i = 0; i < from.Length; i++) Put32(b, at + 4 * i, from[i]);
        }

        // A book of cells all 0xf: no spell known (a record without books in its layout).
        static byte[] Unknown(int cells)
        {
            var b = new byte[cells];
            for (int i = 0; i < cells; i++) b[i] = 0xFF;
            return b;
        }

        // An s32 field of the record, 0 when the layout has none (at < 0); an array of them likewise.
        static int S32(byte[] b, int o, int at) => at < 0 ? 0 : BitConverter.ToInt32(b, o + at);

        static void ReadInts(byte[] b, int o, int at, int[] into)
        {
            if (at < 0) return;
            for (int i = 0; i < into.Length; i++) into[i] = BitConverter.ToInt32(b, o + at + 4 * i);
        }

        static int U16(byte[] b, int o) => b[o] | b[o + 1] << 8;
        static int S16(byte[] b, int o) => (short)(b[o] | b[o + 1] << 8);

        internal static readonly SaveLayout DefaultLayout = new SaveLayout();
    }

    public sealed class SaveGame
    {
        public const int TitleSize = 50, StateBlock = 0x2F2F, PartySize = 4, BuiltIns = 9, Tail = 0x10;
        /// <summary>Name, state block, ticks and clock, item on the cursor.</summary>
        public const int PartyOffset = TitleSize + StateBlock + 4 + 4 + 4;

        public string Title { get; set; }
        /// <summary>
        /// The party has just come to its cell and what lies there (a trigger, a teleporter, a spinner) is still to happen with its
        /// next step. Kept as <see cref="ArrivedMark"/> in the last byte of the name's 50, which no name reaches and neither original reads.
        /// </summary>
        public bool CellPending { get; set; }
        const byte ArrivedMark = 0xCE;
        /// <summary>The layout the save was read with (<see cref="Parse"/>), or is to be written with.</summary>
        public SaveLayout Layout { get; set; }
        public Character[] Party { get; } = new Character[PartySize];
        /// <summary>Found from the end of the file: the containers before them have capacities from the program.</summary>
        public Character[] BuiltIn { get; set; }
        public int Length { get; set; }

        /// <summary>s32 level (docs/formats/saves.md; in M at state block +0x38).</summary>
        public int Level { get; set; }
        /// <summary>s32 x and y in 16.16 fixed point, grid units (cell + fraction); in M at state block +0x40 and +0x3C.</summary>
        public double X { get; set; }
        public double Y { get; set; }
        /// <summary>s32 angle (in M at state block +0x44). Degrees, 0 = y+1, clockwise (INFERRED, see LevelLoader).</summary>
        public int Angle { get; set; }
        /// <summary>
        /// s32 time of day in 16.16 hours (<see cref="SaveLayout.TimeOfDayAt"/>), as saved: it can be negative (hour 0xFFFF).
        /// Only read when <see cref="HasTimeOfDay"/>.
        /// </summary>
        public int TimeOfDay { get; set; }
        /// <summary>True when the game's layout has the time of day (<see cref="SaveLayout.TimeOfDayAt"/>).</summary>
        public bool HasTimeOfDay { get; set; }
        /// <summary>True when the layout names the game state blocks (<see cref="SaveLayout.QuestFlagsAt"/> and the ones after it) and they were read.</summary>
        public bool HasGameState { get; set; }
        /// <summary>256 quest flags, bit i in byte i / 8 (low bit first); null without <see cref="HasGameState"/>.</summary>
        public byte[] QuestFlags { get; set; }
        /// <summary>Spell effect counters.</summary>
        public int DetectUndead { get; set; }
        public int DetectEnemies { get; set; }
        public int SeeIllusions { get; set; }
        public int DetectMagic { get; set; }
        /// <summary>The raw timer tick count when the game was saved.</summary>
        public uint Ticks { get; set; }
        /// <summary>The item held by the cursor (-1: none) and its identified flag.</summary>
        public int HeldItem { get; set; }
        public int HeldFlag { get; set; }
        /// <summary>Flying missiles: their count and their records as stored, <see cref="SaveLayout.MissileSize"/> bytes each.</summary>
        public int MissileCount { get; set; }
        public byte[] Missiles { get; set; }
        /// <summary>The member shown in each of the two spell panels.</summary>
        public int[] SpellPanelMember { get; } = new int[2];
        /// <summary>The game clock (ticks it has run).</summary>
        public int GameClock { get; set; }
        /// <summary>Ambient light and light boost; read only when <see cref="SaveLayout.AmbientFromEnd"/> is set.</summary>
        public int Ambient { get; set; }
        public int LightBoost { get; set; }
        /// <summary>
        /// The container block as stored, between the game clock and the ambient light (null when the layout has no
        /// missiles or no end blocks); <see cref="ReadContainers"/> splits it by the program's capacities.
        /// </summary>
        public byte[] ContainerBlock { get; set; }
        /// <summary>Where <see cref="ContainerBlock"/> starts in the file.</summary>
        public int ContainersAt { get; set; }
        /// <summary>True when <see cref="ReadContainers"/> split the block.</summary>
        public bool HasContainers { get; set; }
        /// <summary>Per container type: the item type in each slot (-1 empty), as many as its capacity; and its identified mask byte.</summary>
        public int[][] ContainerSlots { get; set; }
        public int[] ContainerMasks { get; set; }
        /// <summary>Per container type a byte for each slot, the bonus of the item in it; only with <see cref="SaveLayout.ContainerBonus"/>.</summary>
        public byte[][] ContainerBonus { get; set; }
        /// <summary>The bytes in front of the party as read, or to be written; only with <see cref="SaveLayout.KeepsFront"/>.</summary>
        public byte[] Front { get; set; }
        /// <summary>The item charges (unsigned bytes) in front of the built-in characters; null when the layout has no end blocks.</summary>
        public int[] ItemCharges { get; set; }
        /// <summary>The open container records, <see cref="SaveLayout.Tail"/> bytes behind the built-in characters: kind, type, state, item per member, each a signed byte; null when the layout has no end blocks.</summary>
        public int[] OpenContainers { get; set; }
        /// <summary>The version text at the file's end as read; null: the layout's own is written (<see cref="SaveLayout.Version"/>).</summary>
        public byte[] Version { get; set; }
        /// <summary>M's level offset, the default of <see cref="SaveLayout.LevelAt"/>.</summary>
        public const int PositionOffset = TitleSize + 0x38;

        public static SaveGame Open(string path, SaveLayout layout = null) => Parse(File.ReadAllBytes(path), layout);

        /// <summary>
        /// Reads the name, position, party and built-in characters. The facing stays as stored, also outside 0 to 359, which
        /// the original can write (B108); GameState.SetFacing wraps it. The parts in between (effects or missiles,
        /// containers) are skipped: the built-in characters are found from the end of the file.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/save_fmt.c", "save_fmt_read, block_code")]
        public static SaveGame Parse(byte[] b, SaveLayout layout = null)
        {
            layout ??= Character.DefaultLayout;
            int size = layout.RecordSize;
            int builtInStart = b.Length - layout.BehindBuiltIns - layout.BuiltIns * size;
            if (builtInStart < layout.PartyOffset + PartySize * size)
                throw new InvalidDataException($"SAVE.DAT: {b.Length} bytes is too short");
            int len = 0;
            while (len < TitleSize && b[len] != 0) len++;
            var s = new SaveGame
            {
                Title = Encoding.GetEncoding(28591).GetString(b, 0, len), Length = b.Length, CellPending = len < TitleChars && b[TitleChars] == ArrivedMark,
                Level = BitConverter.ToInt32(b, layout.LevelAt),
                Y = BitConverter.ToInt32(b, layout.YAt) / 65536.0,
                X = BitConverter.ToInt32(b, layout.XAt) / 65536.0,
                Angle = BitConverter.ToInt32(b, layout.AngleAt),
                HasTimeOfDay = layout.TimeOfDayAt >= 0,
                TimeOfDay = layout.TimeOfDayAt < 0 ? 0 : BitConverter.ToInt32(b, layout.TimeOfDayAt),
                BuiltIn = new Character[layout.BuiltIns],
                Layout = layout,
            };
            for (int i = 0; i < PartySize; i++) s.Party[i] = Character.Parse(b, layout.PartyOffset + i * size, layout);
            for (int i = 0; i < layout.BuiltIns; i++) s.BuiltIn[i] = Character.Parse(b, builtInStart + i * size, layout);
            if (layout.KeepsFront)
            {
                s.Front = new byte[layout.PartyOffset];
                Array.Copy(b, s.Front, s.Front.Length);
            }
            if (layout.Version.Length > 0)
            {
                s.Version = new byte[layout.Version.Length];
                Array.Copy(b, b.Length - s.Version.Length, s.Version, 0, s.Version.Length);
            }
            if (layout.QuestFlagsAt >= 0) ReadGameState(s, b, layout);
            return s;
        }

        /// <summary>
        /// The game state blocks of <see cref="SaveLayout"/> that save_read copies into the game: quest flags, effect
        /// counters, raw ticks, the held item, the missiles, the spell panel members, the game clock, ambient light and
        /// boost. The level, position, facing, time of day and party are read by <see cref="Parse"/> as before.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/save/save.c", "save_read")]
        [OriginalBug("B151", "a missile count above 150 read past the missile table",
                     "a count outside 0 to the table size rejects the file with a message (the party panel shows no such save either)", "src/game/save/save.c:138")]
        static int Counter(byte[] b, int at, int bytes) => bytes == 4 ? BitConverter.ToInt32(b, at) : BitConverter.ToInt16(b, at);

        [NotOriginal(NotOriginalKind.Inferred, "ambient light and boost are read from the end of the file, behind the built-in characters; a save without the optional charges, templates and open containers would give other bytes")]
        [NotOriginal(NotOriginalKind.Addition, "a missile count whose missiles, spell panel members and game clock reach into the block found from the file's end rejects the file with a message " +
                                               "(review finding N24, 18.12.2026); the original reads the file in order and would take those bytes as its missiles")]
        static void ReadGameState(SaveGame s, byte[] b, SaveLayout layout)
        {
            s.QuestFlags = new byte[layout.QuestFlagBytes];
            Array.Copy(b, layout.QuestFlagsAt, s.QuestFlags, 0, layout.QuestFlagBytes);
            if (layout.DetectUndeadAt >= 0) s.DetectUndead = Counter(b, layout.DetectUndeadAt, layout.DetectBytes);
            if (layout.DetectEnemiesAt >= 0) s.DetectEnemies = Counter(b, layout.DetectEnemiesAt, layout.DetectBytes);
            if (layout.SeeIllusionsAt >= 0) s.SeeIllusions = BitConverter.ToInt32(b, layout.SeeIllusionsAt);
            if (layout.DetectMagicAt >= 0) s.DetectMagic = Counter(b, layout.DetectMagicAt, layout.DetectBytes);
            if (layout.TicksAt >= 0) s.Ticks = BitConverter.ToUInt32(b, layout.TicksAt);
            s.HeldItem = layout.HeldItemAt >= 0 ? BitConverter.ToInt16(b, layout.HeldItemAt) : (short)-1;
            if (layout.HeldFlagAt >= 0) s.HeldFlag = b[layout.HeldFlagAt];
            if (layout.MissileCountAt >= 0)
            {
                int n = BitConverter.ToInt32(b, layout.MissileCountAt);
                if (n < 0 || n > layout.MissilesMax)
                    throw new InvalidDataException($"SAVE.DAT: {n} flying missiles, the game has room for {layout.MissilesMax}: the file is damaged");
                int at = layout.MissileCountAt + 4;
                int clockAt = at + n * layout.MissileSize + 4 * layout.SpellPanelMembers;
                if (clockAt + 4 > b.Length) throw new InvalidDataException($"SAVE.DAT: {n} flying missiles reach past the end of the file: the file is damaged");
                s.MissileCount = n;
                s.Missiles = new byte[n * layout.MissileSize];
                Array.Copy(b, at, s.Missiles, 0, s.Missiles.Length);
                for (int k = 0; k < layout.SpellPanelMembers; k++) s.SpellPanelMember[k] = BitConverter.ToInt32(b, clockAt - 4 * (layout.SpellPanelMembers - k));
                s.GameClock = BitConverter.ToInt32(b, clockAt);
                s.ContainersAt = clockAt + 4;
            }
            if (layout.EndBlocksFromEnd >= 0)
            {
                int at = b.Length - layout.EndBlocksFromEnd;
                if (layout.MissileCountAt >= 0 && s.ContainersAt > at)
                    throw new InvalidDataException($"SAVE.DAT: {s.MissileCount} flying missiles reach into the end of the file: the file is damaged");
                int chargesAt = at;
                if (layout.AmbientFromEnd >= 0)
                {
                    s.Ambient = BitConverter.ToInt32(b, at);
                    s.LightBoost = BitConverter.ToInt32(b, at + 4);
                    chargesAt += 8;
                }
                s.ItemCharges = new int[layout.Charges];
                for (int i = 0; i < s.ItemCharges.Length; i++) s.ItemCharges[i] = b[chargesAt + i];
                s.OpenContainers = new int[layout.Tail];
                for (int i = 0; i < s.OpenContainers.Length; i++) s.OpenContainers[i] = (sbyte)b[b.Length - layout.BehindBuiltIns + i];
                if (layout.MissileCountAt >= 0 && at >= s.ContainersAt)
                {
                    s.ContainerBlock = new byte[at - s.ContainersAt];
                    Array.Copy(b, s.ContainersAt, s.ContainerBlock, 0, s.ContainerBlock.Length);
                }
            }
            s.HasGameState = true;
        }

        /// <summary>
        /// Splits <see cref="ContainerBlock"/> by the capacity of each container type (the program's, not in the file): per
        /// type that many s16 item types, then the identified mask byte (block_code's two calls per type) and, with
        /// <see cref="SaveLayout.ContainerBonus"/>, a bonus byte per slot. False, and
        /// nothing split, when the capacities don't fill the block exactly.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/save_fmt.c", "block_code (SAVE_CONTAINERS)")]
        [NotOriginal(NotOriginalKind.Inferred, "the block is found between the game clock and the ambient light read from the end of the file; capacities that don't fill it exactly mean another layout, so nothing is taken")]
        public bool ReadContainers(int[] capacities)
        {
            if (ContainerBlock == null || capacities == null) return false;
            bool bonus = Layout?.ContainerBonus ?? false;
            int need = 0;
            foreach (int c in capacities) need += (bonus ? 3 : 2) * c + 1;
            if (need != ContainerBlock.Length) return false;
            var b = ContainerBlock;
            ContainerSlots = new int[capacities.Length][];
            ContainerMasks = new int[capacities.Length];
            ContainerBonus = bonus ? new byte[capacities.Length][] : null;
            int at = 0;
            for (int t = 0; t < capacities.Length; t++)
            {
                var slots = new int[capacities[t]];
                for (int i = 0; i < slots.Length; i++) slots[i] = BitConverter.ToInt16(b, at + 2 * i);
                at += 2 * slots.Length;
                ContainerSlots[t] = slots;
                ContainerMasks[t] = b[at++];
                if (!bonus) continue;
                ContainerBonus[t] = new byte[slots.Length];
                Array.Copy(b, at, ContainerBonus[t], 0, slots.Length);
                at += slots.Length;
            }
            HasContainers = true;
            return true;
        }

        /// <summary>The longest name the save's name block holds: 0x31 characters and the zero behind them.</summary>
        public const int TitleChars = TitleSize - 1;

        /// <summary>
        /// The file as save_fmt_write writes it, block by block: the name (at most <see cref="TitleChars"/> characters, one less
        /// when <see cref="CellPending"/> puts its mark behind the name's zero; zeros behind it), the quest flags, level, position, facing, effect counters, ticks, time of day and held item at the
        /// layout's places, the party, the missile count and missiles, the spell panel members, the game clock, the
        /// containers (each type's slots and mask when split, else <see cref="ContainerBlock"/> as read), ambient light,
        /// boost, the item charges, the built-in characters and the open containers (each value's low byte). Needs a layout
        /// that names the game state blocks. With <see cref="SaveLayout.KeepsFront"/> what lies in front of the party is
        /// <see cref="Front"/> with the named fields put over it (a block the layout does not name goes back as read); the
        /// spell panel members, the light at the end and the containers' bonus bytes only where the game has them.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/save_fmt.c", "save_fmt_write, block_code")]
        [OriginalBug("B150", "the name block held what the path buffer held before behind the name's zero (the rest of WORK\\SAVE.DAT, older paths)",
                     "zeros behind the name (Thomas, 19.12.2026); the round trip compares from byte 0x32 and the name up to its zero", "src/game/save/save.c:100")]
        public byte[] ToBytes(SaveLayout layout = null)
        {
            layout ??= Layout ?? Character.DefaultLayout;
            if (layout.QuestFlagsAt < 0 || layout.MissileCountAt < 0 || layout.EndBlocksFromEnd < 0 || layout.TimeOfDayAt < 0)
                throw new InvalidOperationException("the game's save layout does not name the game state blocks: the file cannot be written");
            if (Version != null && Version.Length != layout.Version.Length) throw new InvalidOperationException($"the version text has {Version.Length} bytes, the layout {layout.Version.Length}");
            int charges = layout.Charges;
            if ((ItemCharges?.Length ?? 0) != charges || (BuiltIn?.Length ?? 0) != layout.BuiltIns || (OpenContainers?.Length ?? 0) != layout.Tail
                || Array.Exists(Party, c => c == null) || Array.Exists(BuiltIn, c => c == null))
                throw new InvalidOperationException($"the save's end blocks do not fit the layout ({charges} charges, {layout.BuiltIns} built-in characters, {layout.Tail} bytes of open containers) or a record is missing");
            var o = new MemoryStream();
            var front = new byte[layout.PartyOffset];
            if (layout.KeepsFront && Front != null)
            {
                if (Front.Length != front.Length) throw new InvalidOperationException($"the bytes in front of the party are {Front.Length}, the layout has {front.Length}");
                Array.Copy(Front, TitleSize, front, TitleSize, front.Length - TitleSize);
            }
            var name = Encoding.GetEncoding(28591).GetBytes(Title ?? "");
            Array.Copy(name, front, Math.Min(name.Length, CellPending ? TitleChars - 1 : TitleChars));
            if (CellPending) front[TitleChars] = ArrivedMark;
            Array.Copy(QuestFlags ?? new byte[layout.QuestFlagBytes], 0, front, layout.QuestFlagsAt, layout.QuestFlagBytes);
            Put(front, layout.LevelAt, Level, 4);
            Put(front, layout.XAt, checked((int)Math.Round(X * 65536.0)), 4);
            Put(front, layout.YAt, checked((int)Math.Round(Y * 65536.0)), 4);
            Put(front, layout.AngleAt, Angle, 4);
            if (layout.DetectUndeadAt >= 0) Put(front, layout.DetectUndeadAt, DetectUndead, layout.DetectBytes);
            Put(front, layout.DetectEnemiesAt, DetectEnemies, layout.DetectBytes);
            Put(front, layout.SeeIllusionsAt, SeeIllusions, 4);
            Put(front, layout.DetectMagicAt, DetectMagic, layout.DetectBytes);
            Put(front, layout.TicksAt, (int)Ticks, 4);
            Put(front, layout.TimeOfDayAt, TimeOfDay, 4);
            Put(front, layout.HeldItemAt, HeldItem, 2);
            front[layout.HeldFlagAt] = (byte)HeldFlag;
            o.Write(front, 0, front.Length);
            foreach (var c in Party) Write(o, c.Encode(layout));
            if (MissileCount < 0 || MissileCount > layout.MissilesMax || (Missiles?.Length ?? 0) != MissileCount * layout.MissileSize)
                throw new InvalidOperationException($"{MissileCount} missiles with {Missiles?.Length ?? 0} bytes of records cannot be written");
            WriteInt(o, MissileCount);
            if (MissileCount > 0) Write(o, Missiles);
            for (int k = 0; k < layout.SpellPanelMembers; k++) WriteInt(o, SpellPanelMember[k]);
            WriteInt(o, GameClock);
            if (HasContainers)
                for (int t = 0; t < ContainerSlots.Length; t++)
                {
                    foreach (int item in ContainerSlots[t]) { o.WriteByte((byte)item); o.WriteByte((byte)(item >> 8)); }
                    o.WriteByte((byte)ContainerMasks[t]);
                    if (layout.ContainerBonus) for (int k = 0; k < ContainerSlots[t].Length; k++) o.WriteByte(ContainerBonus?[t]?[k] ?? 0);
                }
            else if (ContainerBlock != null) Write(o, ContainerBlock);
            if (layout.AmbientFromEnd >= 0)
            {
                WriteInt(o, Ambient);
                WriteInt(o, LightBoost);
            }
            foreach (int charge in ItemCharges) o.WriteByte((byte)charge);
            foreach (var c in BuiltIn) Write(o, c.Encode(layout));
            foreach (int v in OpenContainers) o.WriteByte((byte)v);
            Write(o, Version ?? Encoding.ASCII.GetBytes(layout.Version));
            return o.ToArray();
        }

        static void Put(byte[] b, int at, int v, int bytes)
        {
            for (int i = 0; i < bytes; i++) b[at + i] = (byte)(v >> 8 * i);
        }

        static void Write(Stream o, byte[] b) => o.Write(b, 0, b.Length);
        static void WriteInt(Stream o, int v) => Write(o, BitConverter.GetBytes(v));
    }

    /// <summary>
    /// Names and pictures for character fields. INFERRED from data (docs/formats/saves.md, "Reading a
    /// character"): the lists in T are in the stored order, and portraits are 48 x 80 pictures in RES1.
    /// </summary>
    public static class CharacterText
    {
        public const int Race = 15, Class = 24, Sex = 30, Alignment = 32, AbilityLabels = 50;
        public const int RaceCount = 9, ClassCount = 6, SexCount = 2, AlignmentCount = 6;

        /// <summary>RES1 entry of the first portrait. Women's portraits start 48 entries later (likely).</summary>
        public const int PortraitEntry = 720, WomenPortraitOffset = 48;

        static readonly CharacterTextLayout DefaultLayout = new CharacterTextLayout();

        /// <summary>The RES1 entry of a character's portrait: first portrait + the sex's offset + face, and the
        /// layout's offset when its status bit is set. -1 without a face.</summary>
        public static int PortraitResEntry(Character c, CharacterTextLayout layout = null)
        {
            layout ??= DefaultLayout;
            if (c.Portrait < 0) return -1;
            if ((c.Status & layout.DisguisedBit) != 0) return layout.PortraitEntry + c.DisguisePortrait + (c.Sex == 1 ? layout.PortraitPerSex : 0);
            return layout.PortraitEntry + c.Portrait + (c.Sex == 1 ? layout.PortraitPerSex : 0)
                 + ((c.Status & layout.PossessedBit) != 0 ? layout.PossessedOffset : 0);
        }

        public static string Name(TextFile t, int listStart, int count, int value) =>
            value >= 0 && value < count && t?[listStart + value] != null ? t[listStart + value] : $"#{value}";
    }
}
