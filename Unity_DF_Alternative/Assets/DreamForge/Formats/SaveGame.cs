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
        /// <summary>EFFECT_* bits, one per spell effect (+0x132), and the game tick at which effect bit n ends (+0x136).</summary>
        public int Effects;
        public int[] EffectTimer = new int[26];
        /// <summary>Game tick at which hand 0 / 1 is ready again, [2] hurt until (+0x19e); last damage dealt per hand, [2] taken (+0x1aa).</summary>
        public int[] HandReady = new int[3];
        public int[] LastDamage = new int[3];
        /// <summary>Strength saved while item 0x54 is worn ([0], +0x1b6) and while giant strength lasts (+0x1be).</summary>
        public int[] ItemStrengthSaved = new int[2];
        public int GiantStrengthSaved;
        /// <summary>Bits of the nine effects of the spell items 0x7e..0x86 (+0x1c2) and the tick each ends (+0x1c6).</summary>
        public int ItemEffects;
        public int[] ItemTimer = new int[9];
        /// <summary>Game tick of the next strength drain recovery (+0x1ee).</summary>
        public int StrengthDrainTick;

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
            ReadInts(b, o, layout.EffectTimerAt, c.EffectTimer);
            ReadInts(b, o, layout.HandReadyAt, c.HandReady);
            ReadInts(b, o, layout.LastDamageAt, c.LastDamage);
            ReadInts(b, o, layout.ItemStrengthAt, c.ItemStrengthSaved);
            c.GiantStrengthSaved = S32(b, o, layout.GiantStrengthAt);
            c.ItemEffects = S32(b, o, layout.ItemEffectsAt);
            ReadInts(b, o, layout.ItemTimerAt, c.ItemTimer);
            c.StrengthDrainTick = S32(b, o, layout.StrengthDrainAt);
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

        public string Title { get; private set; }
        public Character[] Party { get; } = new Character[PartySize];
        /// <summary>Found from the end of the file: the containers before them have capacities from the program.</summary>
        public Character[] BuiltIn { get; private set; }
        public int Length { get; private set; }

        /// <summary>s32 level (docs/formats/saves.md; in M at state block +0x38).</summary>
        public int Level { get; private set; }
        /// <summary>s32 x and y in 16.16 fixed point, grid units (cell + fraction); in M at state block +0x40 and +0x3C.</summary>
        public double X { get; private set; }
        public double Y { get; private set; }
        /// <summary>s32 angle (in M at state block +0x44). Degrees, 0 = y+1, clockwise (INFERRED, see LevelLoader).</summary>
        public int Angle { get; private set; }
        /// <summary>
        /// s32 time of day in 16.16 hours (<see cref="SaveLayout.TimeOfDayAt"/>), as saved: it can be negative (hour 0xFFFF).
        /// Only read when <see cref="HasTimeOfDay"/>.
        /// </summary>
        public int TimeOfDay { get; private set; }
        /// <summary>True when the game's layout has the time of day (<see cref="SaveLayout.TimeOfDayAt"/>).</summary>
        public bool HasTimeOfDay { get; private set; }
        /// <summary>True when the layout names the game state blocks (<see cref="SaveLayout.QuestFlagsAt"/> and the ones after it) and they were read.</summary>
        public bool HasGameState { get; private set; }
        /// <summary>256 quest flags, bit i in byte i / 8 (low bit first); null without <see cref="HasGameState"/>.</summary>
        public byte[] QuestFlags { get; private set; }
        /// <summary>Spell effect counters.</summary>
        public int DetectUndead { get; private set; }
        public int DetectEnemies { get; private set; }
        public int SeeIllusions { get; private set; }
        public int DetectMagic { get; private set; }
        /// <summary>The raw timer tick count when the game was saved.</summary>
        public uint Ticks { get; private set; }
        /// <summary>The item held by the cursor (-1: none) and its identified flag.</summary>
        public int HeldItem { get; private set; }
        public int HeldFlag { get; private set; }
        /// <summary>Flying missiles: their count and their records as stored, <see cref="SaveLayout.MissileSize"/> bytes each.</summary>
        public int MissileCount { get; private set; }
        public byte[] Missiles { get; private set; }
        /// <summary>The member shown in each of the two spell panels.</summary>
        public int[] SpellPanelMember { get; } = new int[2];
        /// <summary>The game clock (ticks it has run).</summary>
        public int GameClock { get; private set; }
        /// <summary>Ambient light and light boost; read only when <see cref="SaveLayout.AmbientFromEnd"/> is set.</summary>
        public int Ambient { get; private set; }
        public int LightBoost { get; private set; }
        /// <summary>
        /// The container block as stored, between the game clock and the ambient light (null when the layout has no
        /// missiles or no ambient light); <see cref="ReadContainers"/> splits it by the program's capacities.
        /// </summary>
        public byte[] ContainerBlock { get; private set; }
        /// <summary>Where <see cref="ContainerBlock"/> starts in the file.</summary>
        public int ContainersAt { get; private set; }
        /// <summary>True when <see cref="ReadContainers"/> split the block.</summary>
        public bool HasContainers { get; private set; }
        /// <summary>Per container type: the item type in each slot (-1 empty), as many as its capacity; and its identified mask byte.</summary>
        public int[][] ContainerSlots { get; private set; }
        public int[] ContainerMasks { get; private set; }
        /// <summary>The item charges (unsigned bytes) between the light boost and the built-in characters; null without ambient light.</summary>
        public int[] ItemCharges { get; private set; }
        /// <summary>The open container records, the file's last <see cref="SaveLayout.Tail"/> bytes: kind, type, state, item per member, each a signed byte; null without ambient light.</summary>
        public int[] OpenContainers { get; private set; }
        /// <summary>M's level offset, the default of <see cref="SaveLayout.LevelAt"/>.</summary>
        public const int PositionOffset = TitleSize + 0x38;

        public static SaveGame Open(string path, SaveLayout layout = null) => Parse(File.ReadAllBytes(path), layout);

        /// <summary>
        /// Reads the name, position, party and built-in characters. The parts in between (effects or missiles,
        /// containers) are skipped: the built-in characters are found from the end of the file.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/save_fmt.c", "save_fmt_read, block_code")]
        public static SaveGame Parse(byte[] b, SaveLayout layout = null)
        {
            layout ??= Character.DefaultLayout;
            int size = layout.RecordSize;
            int builtInStart = b.Length - layout.Tail - layout.BuiltIns * size;
            if (builtInStart < layout.PartyOffset + PartySize * size)
                throw new InvalidDataException($"SAVE.DAT: {b.Length} bytes is too short");
            int len = 0;
            while (len < TitleSize && b[len] != 0) len++;
            var s = new SaveGame
            {
                Title = Encoding.GetEncoding(28591).GetString(b, 0, len), Length = b.Length,
                Level = BitConverter.ToInt32(b, layout.LevelAt),
                Y = BitConverter.ToInt32(b, layout.YAt) / 65536.0,
                X = BitConverter.ToInt32(b, layout.XAt) / 65536.0,
                Angle = BitConverter.ToInt32(b, layout.AngleAt),
                HasTimeOfDay = layout.TimeOfDayAt >= 0,
                TimeOfDay = layout.TimeOfDayAt < 0 ? 0 : BitConverter.ToInt32(b, layout.TimeOfDayAt),
                BuiltIn = new Character[layout.BuiltIns],
            };
            for (int i = 0; i < PartySize; i++) s.Party[i] = Character.Parse(b, layout.PartyOffset + i * size, layout);
            for (int i = 0; i < layout.BuiltIns; i++) s.BuiltIn[i] = Character.Parse(b, builtInStart + i * size, layout);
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
        [NotOriginal(NotOriginalKind.Inferred, "ambient light and boost are read from the end of the file, behind the built-in characters; a save without the optional charges, templates and open containers would give other bytes")]
        [NotOriginal(NotOriginalKind.Addition, "a missile count whose missiles, spell panel members and game clock reach into the block found from the file's end rejects the file with a message " +
                                               "(review finding N24, 18.12.2026); the original reads the file in order and would take those bytes as its missiles")]
        static void ReadGameState(SaveGame s, byte[] b, SaveLayout layout)
        {
            s.QuestFlags = new byte[layout.QuestFlagBytes];
            Array.Copy(b, layout.QuestFlagsAt, s.QuestFlags, 0, layout.QuestFlagBytes);
            s.DetectUndead = BitConverter.ToInt16(b, layout.DetectUndeadAt);
            s.DetectEnemies = BitConverter.ToInt16(b, layout.DetectEnemiesAt);
            s.SeeIllusions = BitConverter.ToInt32(b, layout.SeeIllusionsAt);
            s.DetectMagic = BitConverter.ToInt16(b, layout.DetectMagicAt);
            s.Ticks = BitConverter.ToUInt32(b, layout.TicksAt);
            s.HeldItem = BitConverter.ToInt16(b, layout.HeldItemAt);
            s.HeldFlag = b[layout.HeldFlagAt];
            if (layout.MissileCountAt >= 0)
            {
                int n = BitConverter.ToInt32(b, layout.MissileCountAt);
                if (n < 0 || n > layout.MissilesMax)
                    throw new InvalidDataException($"SAVE.DAT: {n} flying missiles, the game has room for {layout.MissilesMax}: the file is damaged");
                int at = layout.MissileCountAt + 4;
                int clockAt = at + n * layout.MissileSize + 8;
                s.MissileCount = n;
                s.Missiles = new byte[n * layout.MissileSize];
                Array.Copy(b, at, s.Missiles, 0, s.Missiles.Length);
                s.SpellPanelMember[0] = BitConverter.ToInt32(b, clockAt - 8);
                s.SpellPanelMember[1] = BitConverter.ToInt32(b, clockAt - 4);
                s.GameClock = BitConverter.ToInt32(b, clockAt);
                s.ContainersAt = clockAt + 4;
            }
            if (layout.AmbientFromEnd >= 0)
            {
                int at = b.Length - layout.AmbientFromEnd;
                if (layout.MissileCountAt >= 0 && s.ContainersAt > at)
                    throw new InvalidDataException($"SAVE.DAT: {s.MissileCount} flying missiles reach into the end of the file: the file is damaged");
                s.Ambient = BitConverter.ToInt32(b, at);
                s.LightBoost = BitConverter.ToInt32(b, at + 4);
                int builtInStart = b.Length - layout.Tail - layout.BuiltIns * layout.RecordSize;
                s.ItemCharges = new int[Math.Max(0, builtInStart - (at + 8))];
                for (int i = 0; i < s.ItemCharges.Length; i++) s.ItemCharges[i] = b[at + 8 + i];
                s.OpenContainers = new int[layout.Tail];
                for (int i = 0; i < s.OpenContainers.Length; i++) s.OpenContainers[i] = (sbyte)b[b.Length - layout.Tail + i];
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
        /// type that many s16 item types, then the identified mask byte (block_code's two calls per type). False, and
        /// nothing split, when the capacities don't fill the block exactly.
        /// </summary>
        [PortedFrom("revenloft-re", "src/res/save_fmt.c", "block_code (SAVE_CONTAINERS)")]
        [NotOriginal(NotOriginalKind.Inferred, "the block is found between the game clock and the ambient light read from the end of the file; capacities that don't fill it exactly mean another layout, so nothing is taken")]
        public bool ReadContainers(int[] capacities)
        {
            if (ContainerBlock == null || capacities == null) return false;
            int need = 0;
            foreach (int c in capacities) need += 2 * c + 1;
            if (need != ContainerBlock.Length) return false;
            var b = ContainerBlock;
            ContainerSlots = new int[capacities.Length][];
            ContainerMasks = new int[capacities.Length];
            int at = 0;
            for (int t = 0; t < capacities.Length; t++)
            {
                var slots = new int[capacities[t]];
                for (int i = 0; i < slots.Length; i++) slots[i] = BitConverter.ToInt16(b, at + 2 * i);
                at += 2 * slots.Length;
                ContainerSlots[t] = slots;
                ContainerMasks[t] = b[at++];
            }
            HasContainers = true;
            return true;
        }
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
            return layout.PortraitEntry + c.Portrait + (c.Sex == 1 ? layout.PortraitPerSex : 0)
                 + ((c.Status & layout.PossessedBit) != 0 ? layout.PossessedOffset : 0);
        }

        public static string Name(TextFile t, int listStart, int count, int value) =>
            value >= 0 && value < count && t?[listStart + value] != null ? t[listStart + value] : $"#{value}";
    }
}
