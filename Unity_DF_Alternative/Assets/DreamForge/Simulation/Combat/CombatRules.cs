// SPDX-License-Identifier: GPL-3.0-only
// The combat resolution rules (revenloft-re src/game/combat/combrule.c, combat.c, damage.c; src/game/ui/spellpanel.c):
// a figure attacks a member (the strike, the attack roll, the afflictions, the ward), a member attacks a figure (the
// attack roll, the damage, the immunities, the hand's recovery), damage to figures (death, removal, coming back
// elsewhere) and to members (the absorption pools, death, the whole party down), the saving throws and the experience.
// The rules change the state and return what the caller shows; the sounds, messages of the figures, missiles and
// pictures are the callers' (sequences). The game's own figure types and people are IStoryHooks members; its tables
// and texts are GameState.Combat.
using System;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class CombatRules
    {
        // Member status bits (revenloft-re include/codes.h).
        public const int StatusDiseased = 0x0400, StatusPoisoned = 0x0800, StatusParalysed = 0x1000, StatusDead = 0x4000;
        /// <summary>P: cursed.</summary>
        public const int StatusCursed = 0x08;
        /// <summary>The status bits of a member who cannot act (MEMBER_CANNOT_ACT) and of one who is down (MEMBER_DOWN_MASK: gone, dead, paralysed, state 0x40).</summary>
        public const int StatusCannotAct = 0xF240, StatusDown = 0xD040;
        // Effect bits (revenloft-re include/codes.h; 0x800 a roll bonus of a spell, 0x4000 the ward).
        public const int EffectArmour = 0x01, EffectBlur = 0x08, EffectHaste = 0x10, EffectInvisible = 0x20, EffectStoneskin = 0x40,
                         EffectBless = 0x100, EffectInvisibleToUndead = 0x200, EffectRollBonus = 0x800, EffectWard = 0x4000, EffectSpeed = 0x01000000;
        /// <summary>The effect timers of the ward and of Invisibility to Undead.</summary>
        public const int WardTimer = 14, InvisibleToUndeadTimer = 9;
        /// <summary>A figure reaches the party only within this distance on both axes (16.16).</summary>
        public const int MissRange = 0x15000;
        /// <summary>Game clock ticks in ten hours, the unit of the strength drain's recovery (CLOCK_TICKS_PER_TEN_HOURS).</summary>
        public const int TicksPerTenHours = 0x2A30;
        /// <summary>The level header's sky byte of a level without sky (SKY_NONE).</summary>
        public const int NoSky = 0xFF;
        /// <summary>The ticks a member shows the hurt portrait after damage.</summary>
        public const int HurtTicks = 0x36;
        /// <summary>The least strength a drain leaves (B1104).</summary>
        public const int MinStrength = 1;
        const int StrengthExceptional = 18, StrengthIndex = 0;
        const int ItemClassBlunt = 9, ItemClassEdged = 10, ItemClassEnchanted = 11, GripTwoHanded = 2;
        const int RespawnTries = 3, RespawnMinDistance = 15;

        static Character Member(GameState g, int member) => g.Party[member];
        static int Roll(GameState g, int n, int d, int perDie = 0, int bonus = 0) => Dice.Roll(g.Random, n, d, perDie, bonus);
        public static bool NoSkyHere(GameState g) => g.Here.Data.Header.Sky == NoSky;

        // ------------------------------------------------------------------ a figure attacks

        /// <summary>
        /// Is member <paramref name="member"/> slain by a gaze? An active member who fails the saving throw is;
        /// <paramref name="damage"/> is then all it has left (hit points, the second absorption pool and the temporary hit points).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_slays")]
        public static bool MonsterSlays(GameState g, int member, out int damage)
        {
            var c = Member(g, member);
            damage = 0;
            if (c.Status >= StatusDead || SavingThrow(g, member)) return false;
            damage = c.HitPoints + c.AbsorbExtra + c.TempHitPoints;
            return true;
        }

        /// <summary>
        /// The attack roll of figure <paramref name="monster"/> (type <paramref name="type"/>) against member
        /// <paramref name="member"/>: 1d20, a 20 hits, a 1 misses; an active Stoneskin takes the blow; Invisible lowers the
        /// roll by 2, Bless by 1, Blur by 2; the roll must reach the type's to-hit value minus the member's armour class
        /// (4 more for a slow figure).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_hit_roll")]
        public static MonsterHit MonsterHitRoll(GameState g, int member, MonsterType type, PlacedObject monster)
        {
            int roll = Roll(g, 1, 20);
            int need = roll;
            if (roll == 20) return MonsterHit.Hit;
            if (roll == 1) return MonsterHit.Miss;
            int ac = PartyInventory.ArmourClass(g, member);
            int effects = Member(g, member).Effects;
            if ((effects & EffectStoneskin) != 0) return MonsterHit.Stoneskin;
            if ((effects & EffectInvisible) != 0) need = roll - 2;
            if ((effects & EffectBless) != 0) need--;
            if ((effects & EffectBlur) != 0) need -= 2;
            need += g.Story?.FigureRollChange(member) ?? 0;
            int toBeat = type.ToHit - ac - g.Combat.FigureHitBonus;
            if ((monster.Flags & PlacedObject.SlowBit) != 0) toBeat += 4;
            return need >= toBeat ? MonsterHit.Hit : MonsterHit.Miss;
        }

        /// <summary>
        /// The first part of a figure's attack: the game's attacks that are not blows (a gaze, a missile); out of reach
        /// beyond <see cref="MissRange"/>; the member aimed at by the figure's facing against the party's
        /// (<see cref="CombatTables.TargetByDirection"/>, the random picks after seeding from the clock), and when that one
        /// cannot be attacked the next in line (without sky only the front row or the other member of the column). The
        /// attack roll decides; a hit rolls the type's damage dice; the ward against undead strikes back; a member the
        /// game does not spare is drained of a level unless the ward stops it or the saving throw succeeds
        /// (<see cref="MonsterBlow.Drain"/>: the caller calls <see cref="Advancement.DrainLevel"/>, then <see cref="MonsterAfflicts"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_strike")]
        public static MonsterStrike Strike(GameState g, PlacedObject monster, MonsterType type, MonsterBlow blow)
        {
            if (g.Story.SpecialStrike(monster, out var special, out int angle))
            {
                blow.Angle = angle;
                return special;
            }
            if (Math.Abs(g.PartyX - monster.Col) > MissRange) return MonsterStrike.None;
            if (Math.Abs(g.PartyY - monster.Row) > MissRange) return MonsterStrike.None;
            int target = g.Combat.TargetByDirection[(g.Facing / 45 + monster.Face) & 7];
            g.Random.Seed(g.Clock.Ticks);
            switch (target)
            {
                case 5: case 7: target = g.Random.Next() * 2 >> 15; break;
                case 4: case 6: target = (g.Random.Next() * 2 >> 15) + 1; break;
            }
            int first = target;
            if (!NoSkyHere(g))
            {
                while (MemberUntargetable(g, target, type))
                {
                    target = (target + 3) % 4;
                    if (target == first) return MonsterStrike.Nobody;
                }
            }
            else
            {
                if (g.Party[0].Status >= StatusDead && g.Party[1].Status >= StatusDead && target < 2) target += 2;
                if (MemberUntargetable(g, target, type))
                {
                    int other = target ^ 1;
                    if (MemberUntargetable(g, other, type)) return MonsterStrike.Nobody;
                    target = other;
                }
            }
            blow.Target = target;
            blow.Spared = g.Story.SparedSpecialAttacks(target);
            switch (MonsterHitRoll(g, target, type, monster))
            {
                case MonsterHit.Miss: return MonsterStrike.Missed;
                case MonsterHit.Stoneskin: return MonsterStrike.Stoneskin;
            }
            var c = Member(g, target);
            blow.Damage = Roll(g, type.AttackCount, type.AttackSides, type.AttackAdd);
            blow.Retaliate = type.IsUndead && (c.Effects & EffectWard) != 0;
            blow.Drain = false;
            if (!blow.Spared && (type.KindFlags & MonsterType.DrainsLevel) != 0)
            {
                if ((c.Effects & EffectWard) != 0) blow.Retaliate = true;
                else if (!SavingThrow(g, target)) blow.Drain = true;
            }
            return MonsterStrike.Hit;
        }

        /// <summary>
        /// Strength drain of member <paramref name="target"/>: 1 point, back after 2d4 times ten hours, unless the ward
        /// stops it (the figure is struck back) or the saving throw succeeds. The dice come before the clock, as in the
        /// original's code. A member at strength 1 loses nothing and starts no recovery; the dice still fall.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "strength_drain")]
        [OriginalBug("B1104", "the drain took a point at any strength; the strength is an unsigned byte, so below 0 it became 255 and the attack read the tables far behind their end",
                     "a drain stops at strength 1 (other changes of strength as before)", "src/game/combat/combrule.c:139")]
        public static void StrengthDrain(GameState g, int target, MonsterBlow blow)
        {
            var c = Member(g, target);
            if ((c.Effects & EffectWard) != 0) blow.Retaliate = true;
            else if (!SavingThrow(g, target))
            {
                bool lost = PartyInventory.BaseStrength(g, target) > MinStrength && PartyInventory.AddStrength(g, target, -1) != 0;
                int recovery = Roll(g, 2, 4) * TicksPerTenHours;
                if (lost) c.StrengthDrainTick = g.Clock.GameClock + recovery;
            }
        }

        /// <summary>
        /// The second part of a hit (after the level drain): unless the game spares the target, the type's special
        /// attacks - strength drain (when the game says it works now), paralysis (unless the game says the member resists,
        /// or the saving throw succeeds; its open spell panel closes), poison and disease (not a paladin), each against a saving throw. Then
        /// <see cref="MonsterBlow.Wound"/>: the damage is applied, except that a spared member is never brought to
        /// <see cref="CombatTables.SparedMinHp"/> hit points or below.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_afflict")]
        public static void MonsterAfflicts(GameState g, PlacedObject monster, MonsterType type, MonsterBlow blow)
        {
            int target = blow.Target;
            var c = Member(g, target);
            if (!blow.Spared)
            {
                if ((type.KindFlags & MonsterType.DrainsStrength) != 0 && g.Story.DrainsStrengthNow(monster)) StrengthDrain(g, target, blow);
                if ((type.AttackBits & MonsterType.AttackParalyses) != 0 && !g.Story.ResistsParalysis(monster, target) && !SavingThrow(g, target))
                {
                    c.Status |= StatusParalysed;
                    SpellPanels.CloseFor(g, target);
                }
                if ((type.AttackBits & MonsterType.AttackPoisons) != 0 && !SavingThrow(g, target)) c.Status |= StatusPoisoned;
                if ((type.KindFlags & MonsterType.Diseases) != 0 && c.ClassIds[0] != ItemRules.ClassPaladin && !SavingThrow(g, target))
                    c.Status |= StatusDiseased;
            }
            blow.Wound = !blow.Spared || c.HitPoints - blow.Damage > g.Combat.SparedMinHp;
        }

        /// <summary>The ward strikes back: 2d6 points of damage to the figure.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_ward_damage")]
        public static int WardDamage(GameState g) => Roll(g, 2, 6);

        /// <summary>The ward of member <paramref name="member"/> is spent: its timer cleared, its effect bit off.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_ward_spent")]
        public static void WardSpent(GameState g, int member)
        {
            var c = Member(g, member);
            c.EffectTimer[WardTimer] = 0;
            c.Effects &= ~EffectWard;
        }

        /// <summary>
        /// Can a figure of type <paramref name="type"/> not attack member <paramref name="member"/>? Not when the member is
        /// dead or gone, Invisible, or Invisible to Undead against an undead type of <see cref="CombatTables.UndeadSightDice"/> hit dice or fewer.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_member_untargetable")]
        public static bool MemberUntargetable(GameState g, int member, MonsterType type)
        {
            var c = Member(g, member);
            if (c.Status >= StatusDead) return true;
            if ((c.Effects & EffectInvisible) != 0) return true;
            return (c.Effects & EffectInvisibleToUndead) != 0 && type.HitDice <= g.Combat.UndeadSightDice && type.IsUndead;
        }

        // ------------------------------------------------------------------ damage to a figure

        /// <summary>
        /// Figure <paramref name="monster"/> (type <paramref name="type"/>) takes <paramref name="damage"/>,
        /// <paramref name="fromParty"/> from the party's attack: the flee state when the type has a flee threshold, the
        /// hit reaction timer (2 from the party, else 1), the hit points the game's rule leaves; a hostile type turns
        /// aggressive. With hit points left <see cref="MonsterDamage.Hurt"/>; else what the game's death rule says.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_take_damage")]
        public static MonsterDamage TakeDamage(GameState g, PlacedObject monster, MonsterType type, int damage, bool fromParty)
        {
            if (type.Flee != 0) monster.State = 3;
            monster.Timer = fromParty ? 2 : 1;
            monster.Hp = g.Story.HitPointsAfter(monster, damage);
            if (type.Hostile) monster.Ai = 1;
            if (monster.Hp > 0) return MonsterDamage.Hurt;
            return g.Story.MonsterDied(monster);
        }

        /// <summary>
        /// Dead figure <paramref name="index"/> leaves: it comes back in a free cell when its type is one of the level
        /// header's three respawn types and a cell is found (<see cref="RespawnRandomCell"/>); otherwise it is absent.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_remove")]
        public static void RemoveMonster(GameState g, int index)
        {
            var monster = g.Here.Monsters[index];
            var respawn = g.Here.Data.Header.RespawnTypes;
            int k;
            for (k = 0; k < 3; k++)
                if (monster.Type == respawn[k] && RespawnRandomCell(g, index)) break;
            if (k == 3) monster.Absent = true;
        }

        /// <summary>
        /// Puts dead figure <paramref name="index"/> in a random cell, seeding the generator from the clock (from the
        /// BIOS counter when the clock's low word is 0): up to three tries, a cell not seen by the party, without a wall,
        /// at least 15 cells from the party on both axes and with no present figure. It comes back in the cell's middle
        /// with the type's hit dice in d6, its state, frame and timer cleared, its flag word the type's. False after three failed tries.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "mon_respawn_random_cell")]
        [PortedFrom("revenloft-re", "src/engine/gfx/draw.c", "rng_seed_from_ticks")]
        public static bool RespawnRandomCell(GameState g, int index)
        {
            var data = g.Here.Data;
            int width = data.Header.Width, height = data.Header.Height;
            uint seed = (ushort)g.Clock.Ticks;
            if (seed == 0) seed = (ushort)g.Clock.BootTicks;
            g.Random.Seed(seed);
            int col = 0, row = 0, cell = 0, tries;
            for (tries = 0; tries < RespawnTries; tries++)
            {
                col = (int)((uint)(g.Random.Next() * (width - 2)) >> 15) + 1;
                row = (int)((uint)(g.Random.Next() * (height - 2)) >> 15) + 1;
                cell = col + width * row;
                var at = data.At(col, row);
                if (at.InView) continue;
                if (at.WallType != 0) continue;
                if (Math.Abs(col - (short)(g.PartyX >> 16)) < RespawnMinDistance) continue;
                if (Math.Abs(row - (short)(g.PartyY >> 16)) < RespawnMinDistance) continue;
                bool taken = false;
                foreach (var other in g.Here.Monsters)
                    if (!other.Absent && other.Cell == cell) { taken = true; break; }
                if (!taken) break;
            }
            if (tries == RespawnTries) return false;
            var m = g.Here.Monsters[index];
            m.Col = col << 16 | 0x8000;
            m.Row = row << 16 | 0x8000;
            m.Cell = cell;
            var type = g.MonsterTypes[m.Type];
            m.Hp = Roll(g, type.HitDice, 6);
            m.State = 0;
            m.Frame = 0;
            m.Flags = type.Flags;
            m.Timer = 0;
            g.FiguresChanged++;
            return true;
        }

        /// <summary>More than one present figure of type <paramref name="type"/> is in the level: the dying one is not the last of its kind.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "mon_type18_has_company")]
        [NotOriginal(NotOriginalKind.Addition, "the type is a parameter; the original tests its one type")]
        public static bool HasCompany(GameState g, int type)
        {
            int count = 0;
            foreach (var m in g.Here.Monsters)
                if (!m.Absent && m.Type == type) count++;
            return count != 1;
        }

        // ------------------------------------------------------------------ a member attacks

        /// <summary>
        /// The to-hit adjustment of the member's strength: the table's, or for strength 18 with an exceptional percentile
        /// +1 (01-50), +2 (51-99), +3 (00).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "party_strength_hit_bonus")]
        public static int StrengthHitBonus(GameState g, int member)
        {
            var c = Member(g, member);
            int strength = c.Ability[StrengthIndex], pct = c.ExceptionalStrength;
            if (strength != StrengthExceptional || pct == 0) return g.Combat.StrengthHit[strength - 1];
            if (pct <= 50) return 1;
            if (pct <= 99) return 2;
            return 3;
        }

        /// <summary>
        /// Does member <paramref name="member"/> hit <paramref name="monster"/> with <paramref name="item"/> (-1 bare-handed)?
        /// A glowing figure always is. Otherwise 1d20 plus the roll bonus (Bless, effect 0x800, +3 for the strength gloves)
        /// against THAC0 minus the type's armour class, less the weapon's enchantment and the strength bonus (when
        /// <paramref name="useStrength"/>), more by the encumbrance (1, 2, 4 at levels 2, 3, 4), 4 less against a slow
        /// figure; a 20 or more always hits, a 1 always misses. <paramref name="roll"/> gets the d20 before its bonus (0 for a glowing figure).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_member_attack_roll")]
        [OriginalBug("DF-E9", "the weapon's enchantment was added to the number to beat, so an enchanted weapon hit worse",
                     "the enchantment lowers the number to beat; the damage: DF-E743", "src/game/combat/combat.c:85")]
        public static bool MemberAttackRoll(GameState g, int member, PlacedObject monster, MonsterType type, int item, bool useStrength, out int roll, int handBonus = 0)
        {
            roll = 0;
            if ((monster.Flags & PlacedObject.GlowBit) != 0) return true;
            if (Array.IndexOf(g.Combat.NeverHitTypes, monster.Type) >= 0) return false;
            int bonus = -handBonus, rollBonus = 0;
            if (item != -1) bonus -= g.ItemTypes[item].Enchantment;
            if (useStrength) bonus -= StrengthHitBonus(g, member);
            int encumbrance = PartyInventory.EncumbranceLevel(g, member);
            if (encumbrance == 2) bonus++;
            if (encumbrance == 3) bonus += 2;
            if (encumbrance == 4) bonus += 4;
            var c = Member(g, member);
            int need = c.Thac0 - type.ArmourClass + bonus;
            if ((monster.Flags & PlacedObject.SlowBit) != 0) need -= 4;
            if ((monster.Flags & g.Combat.UnseenBit) != 0) need += 4;
            if ((c.Effects & EffectBless) != 0) rollBonus++;
            if ((c.Effects & EffectRollBonus) != 0) rollBonus++;
            if (g.Combat.BackstabEffect >= 0 && c.HasEffect(g.Combat.BackstabEffect)) rollBonus += 4;
            if (c.Items[PartyInventory.SlotGloves] == g.Items.StrengthGloves && g.Items.StrengthGloves != -1) rollBonus += 3;
            foreach (var (status, change) in g.Combat.StatusRollChange) if ((c.Status & status) != 0) rollBonus += change;
            int result = Roll(g, 1, 20, rollBonus);
            roll = result - rollBonus;
            if (result >= 20) return true;
            if (result == 1) return false;
            return result >= need;
        }

        /// <summary>A figure type is proof against what one of the bits of <paramref name="mask"/> stands for; where a type keeps them differs (<see cref="CombatTables.MissileImmunityInResistance"/>).</summary>
        [PortedFrom("menzo-code2", "0x0001ba10, 0x0001c25c")]
        public static bool Proof(GameState g, MonsterType type, int mask) => ((g.Combat.MissileImmunityInResistance ? type.Resistance : type.Immunity) & mask) != 0;

        /// <summary>
        /// The type's immunities on <paramref name="damage"/> from <paramref name="item"/> (-1 bare hands, a blunt blow):
        /// a blunt or edged weapon does nothing against the matching immunity; an enchanted weapon counts as its own
        /// class, blocked up to +2 by <see cref="MonsterType.ImmuneMagicLow"/> and from +3 by
        /// <see cref="MonsterType.ImmuneMagicHigh"/>; what a spell added to the weapon (<paramref name="handBonus"/>, M)
        /// counts with it. The same bits of the type's resistance (M) halve what is left. At least <see cref="CombatTables.LeastDamage"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_apply_resistance")]
        [OriginalBug("B055", "the enchantment byte was compared unsigned with -2, so bit 0x20000 blocked every enchanted weapon and bit 0x40000 none",
                     "bit 0x20000 blocks enchanted weapons up to +2, bit 0x40000 those from +3; ordinary weapons still go by 0x8000 and 0x4000",
                     "src/game/combat/combat.c:122-125")]
        [PortedFrom("menzo-code2", "0x0001ef64")]
        public static int ApplyResistance(GameState g, int damage, MonsterType type, int item, int handBonus = 0)
        {
            int kind = ItemClassBlunt, enchantment = handBonus;
            if (item != -1)
            {
                var it = g.ItemTypes[item];
                kind = it.Kind;
                enchantment += it.Enchantment;
            }
            if (enchantment != 0) kind = ItemClassEnchanted;
            if (kind == ItemClassEnchanted && enchantment <= 2 && Array.IndexOf(g.Combat.HardToHurtGrowls, type.Growl) >= 0) return enchantment < 2 ? 0 : damage;
            int bit = 0;
            switch (kind)
            {
                case ItemClassBlunt: bit = g.Combat.BluntBits; break;
                case ItemClassEdged: bit = g.Combat.EdgedBits; break;
                case ItemClassEnchanted: bit = enchantment <= 2 ? MonsterType.ImmuneMagicLow : MonsterType.ImmuneMagicHigh; break;
            }
            if ((type.Immunity & bit) != 0) damage = 0;
            if ((type.Resistance & bit) != 0) damage /= 2;
            return Math.Max(damage, g.Combat.LeastDamage);
        }

        /// <summary>The damage bonus of exceptional strength for the warrior classes: +3 up to 75, +4 up to 90, +5 up to 99, +6 for 00.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "exceptional_damage_bonus")]
        public static int ExceptionalDamageBonus(int pct)
        {
            if (pct <= 75) return 3;
            if (pct <= 90) return 4;
            if (pct <= 99) return 5;
            return 6;
        }

        /// <summary>What a weapon's enchantment adds to its damage: all of it, in S less what the weapon's dice hold of it (<see cref="CombatTables.PlusInDice"/>).</summary>
        [OriginalBug("DF-E743", "the fork's find, from players' reports: in Strahd's Possession a weapon's enchantment adds nothing to the damage of its blow, so a long sword +2 strikes as a plain one; " +
                                "only the dice of the Rod of Smiting, the axe of hurling, the dagger of throwing, the Ba'al Verzi dagger and, by half, the ancient elven sword hold it",
                     "Thomas, 26.12.2026: fixed, but not in PlayStyle.Original: it adds to the damage as in the other two games, for those five only what their dice lack", "src/game/combat/combrule.c, party_attack_resolve; OBJECTS.DAT")]
        static int PlusDamage(GameState g, int weapon)
        {
            int plus = g.ItemTypes[weapon].Enchantment;
            if (g.Combat.PlusAddsDamage) return plus;
            if (g.Combat.PlusInDice == null || g.Style == PlayStyle.Original) return 0;
            foreach (var (item, part) in g.Combat.PlusInDice)
                if (item == weapon) return plus - part;
            return plus;
        }

        /// <summary>
        /// The first part of member <paramref name="member"/>'s attack with <paramref name="weapon"/> (-1 bare-handed) on
        /// figure <paramref name="target"/> (-1: <paramref name="pickTarget"/> picks one, -1 none): the attack breaks
        /// Invisibility; without sky a member of the rear row reaches a figure only with a two-handed weapon while one of the front row is alive
        /// (<see cref="MemberBlow.Monster"/> -1: nobody in reach). The attack roll gives the hit; a hit rolls the damage -
        /// bare hands 1d2, a spell in hand the game's dice and sound, a weapon its dice plus the strength damage bonus (the
        /// table's, or the exceptional strength steps for the paladin, thief, fighter and ranger) - then the weapon's own
        /// rule (the game's) or the figure's immunities.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "party_attack_resolve")]
        [OriginalBug("DF-E373", "found in the fork's reading of Menzoberranzan (0x000207dc), the same in both games: with the whole front row dead the rear row may use its hands, but every blow " +
                                "with bare hands or a one-handed weapon had no target",
                     "Thomas, 22.12.2026: fixed in both games - with nobody alive in the front row the rear row strikes as the front row does", "src/game/combat/combrule.c, party_attack_resolve")]
        public static void AttackResolve(GameState g, int member, int weapon, int target, MemberBlow blow, Func<int, int> pickTarget = null, int hand = 0)
        {
            if (target == -1) target = pickTarget?.Invoke(member) ?? -1;
            BreakInvisibility(g, member);
            if (NoSkyHere(g) && target != -1 && !ItemRules.MemberCanAct(g, member) && (weapon == -1 || g.ItemTypes[weapon].Grip != GripTwoHanded)) target = -1;
            blow.Monster = target;
            blow.Hit = false;
            blow.Roll = 0;
            blow.Damage = 0;
            blow.Sound = -1;
            if (target == -1) return;
            var monster = g.Here.Monsters[target];
            var type = g.MonsterTypes[monster.Type];
            var c = Member(g, member);
            int handBonus = c.SlotBonus[PartyInventory.SlotHand0 + hand];
            blow.Hit = MemberAttackRoll(g, member, monster, type, weapon, true, out blow.Roll, handBonus);
            if (!blow.Hit) return;
            int strengthDamage = StrengthDamageBonus(g, member);
            int damage;
            if (weapon == -1) damage = Roll(g, 1, 2, 0, g.Combat.FistsAddStrength ? strengthDamage : 0);
            else if (weapon >= g.Items.HandSpellFirst && weapon <= g.Items.HandSpellLast) damage = g.Story.SpellItemDamage(member, weapon, monster, out blow.Sound);
            else
            {
                var it = g.ItemTypes[weapon];
                strengthDamage += PlusDamage(g, weapon);
                damage = Array.IndexOf(g.Combat.LargeTypes, monster.Type) >= 0
                    ? Roll(g, it.LargeDice, it.LargeSides, it.LargeAdd, strengthDamage)
                    : Roll(g, it.DamageDice, it.DamageSides, it.DamageAdd, strengthDamage);
            }
            if (!g.Story.WeaponHit(member, weapon, monster, blow.Roll, ref damage)) damage = ApplyResistance(g, damage, type, weapon, handBonus);
            if (g.Combat.BackstabEffect >= 0 && c.HasEffect(g.Combat.BackstabEffect))
            {
                MemberEffects.Clear(c, g.Combat.BackstabEffect);
                damage *= (ClassLevel(g, ItemRules.ClassThief, member) - 1) / 4 + 1;
            }
            blow.Damage = damage;
        }

        /// <summary>
        /// The last part of the attack, after the damage or the miss: a hit with the game's life drain item gives the
        /// member its damage as temporary hit points; the hand's recovery is the weapon's speed times 9 ticks (18 bare-handed
        /// and for a spell in hand), halved under Haste or Speed; a hit stores the hand's ready time (half the recovery from
        /// now) and its damage. Returns the recovery (the hand's cooldown).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "party_attack_recovery")]
        [PortedFrom("prophet-code2", "0x00023b58")]
        public static int AttackRecovery(GameState g, int member, int hand, int weapon, MemberBlow blow)
        {
            var c = Member(g, member);
            if (blow.Hit && weapon == g.Combat.TempHitPointItem && weapon != -1) c.TempHitPoints = blow.Damage;
            if (g.Combat.BackstabEndsWithBlow) MemberEffects.Clear(c, g.Combat.BackstabEffect);
            int recovery = weapon == -1 || (weapon >= g.Items.HandSpellFirst && weapon <= g.Items.HandSpellLast) ? 0x12 : (g.Items.SpeedInOwnByte ? g.ItemTypes[weapon].SpeedByte : g.ItemTypes[weapon].Speed) * 9;
            if ((c.Effects & (EffectHaste | EffectSpeed)) != 0) recovery /= 2;
            if (blow.Hit)
            {
                c.HandReady[hand] = g.Clock.GameClock + recovery / 2;
                c.LastDamage[hand] = blow.Damage;
            }
            return recovery;
        }

        /// <summary>
        /// Attacking breaks Invisibility on the whole party and the attacker's Invisibility to Undead (its timer cleared; another
        /// effect in another game, <see cref="CombatTables.EndsOnAttack"/>);
        /// <paramref name="member"/> -1 (a missile of nobody) breaks only the first.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "party_break_invisibility")]
        [OriginalBug("B1103", "with no attacker (-1) it tested and wrote the record before the party's first member",
                     "-1 is nobody: only the party's Invisibility breaks", "src/game/combat/combat.c:557-567")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        public static void BreakInvisibility(GameState g, int member)
        {
            for (int k = 0; k < GameState.PartySize; k++)
            {
                if ((g.Party[k].Effects & EffectInvisible) == 0 || (g.Party[k].Status & g.Combat.KeepsInvisible) != 0) continue;
                EndSound(g, g.Combat.InvisibleEndSound);
                g.Party[k].Effects &= ~EffectInvisible;
            }
            if (member < 0) return;
            var c = Member(g, member);
            foreach (int ends in g.Combat.EndsOnAttack)
            {
                if (!c.HasEffect(ends)) continue;
                if (ends == InvisibleToUndeadTimer) EndSound(g, g.Combat.UndeadInvisibleEndSound);
                c.EffectTimer[ends] = 0;
                if (ends < Character.FirstWordEffects) c.Effects &= ~(1 << ends);
                else c.Effects2 &= ~(1 << ends - Character.FirstWordEffects);
            }
        }

        [PortedFrom("prophet-code2", "0x00023a78")]
        static void EndSound(GameState g, int sound)
        {
            if (sound >= 0) SoundQueue.Queue(g, g.CombatSoundBase + sound, SoundQueue.FullVolume, 0, 1);
        }

        /// <summary>The member's level in class <paramref name="classId"/> (one of its three class slots); 1 without the class.</summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "party_class_level")]
        public static int ClassLevel(GameState g, int classId, int member)
        {
            var c = Member(g, member);
            for (int k = 0; k < 3; k++)
                if (c.ClassIds[k] == classId) return c.Levels[k];
            return 1;
        }

        // ------------------------------------------------------------------ damage to a member

        /// <summary>
        /// Member <paramref name="member"/> takes <paramref name="damage"/> at game clock <paramref name="now"/>: the damage
        /// and the end of the hurt portrait are stored; the Armour spell's pool (ending Armour when used up), the second
        /// absorption pool and the temporary hit points absorb in turn, the rest comes off the hit points. At 0 or less the
        /// member dies (hit points 0, dead, disease, poison and paralysis cleared): true.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/damage.c", "combat_member_absorb_damage")]
        [NotOriginal(NotOriginalKind.Placeholder, "the member's portrait marked for redrawing (pnl->portrait_dirty) is the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        public static bool MemberAbsorbDamage(GameState g, int member, int damage, int now)
        {
            var c = Member(g, member);
            c.LastDamage[2] = damage;
            c.HandReady[2] = now + HurtTicks;
            if (c.ArmourAbsorb != 0)
            {
                c.ArmourAbsorb -= damage;
                if (c.ArmourAbsorb <= 0)
                {
                    c.ArmourAbsorb = 0;
                    c.Effects &= ~EffectArmour;
                }
            }
            if (c.AbsorbExtra != 0)
            {
                if (damage >= c.AbsorbExtra) { damage -= c.AbsorbExtra; c.AbsorbExtra = 0; }
                else { c.AbsorbExtra -= damage; damage = 0; }
            }
            if (c.TempHitPoints != 0)
            {
                if (damage >= c.TempHitPoints) { damage -= c.TempHitPoints; c.TempHitPoints = 0; }
                else { c.TempHitPoints -= damage; damage = 0; }
            }
            c.HitPoints -= damage;
            if (c.HitPoints > 0) return false;
            c.HitPoints = 0;
            c.Status |= StatusDead;
            c.Status &= g.Combat.DeathKeeps;
            return true;
        }

        /// <summary>After the death of member <paramref name="member"/> (its magic dispelled): its open spell panel closes, then the game's story of the death.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/damage.c", "combat_member_died")]
        public static void MemberDied(GameState g, int member)
        {
            SpellPanels.CloseFor(g, member);
            g.Story.MemberDied(member);
        }

        /// <summary>Is every member out of action (gone, dead, paralysed or in state 0x40)?</summary>
        [PortedFrom("revenloft-re", "src/game/combat/damage.c", "combat_party_all_down")]
        [NotOriginal(NotOriginalKind.Addition, "a party slot without a member (no save read) counts as up, so a world without a party never meets its defeat; the original always has its four records")]
        public static bool PartyAllDown(GameState g)
        {
            for (int k = 0; k < GameState.PartySize; k++)
                if (g.Party[k] == null || (g.Party[k].Status & g.Combat.DownStatus) == 0 && g.Party[k].Race != g.Combat.CompanionPeople) return false;
            return true;
        }

        // ------------------------------------------------------------------ saving throws and experience

        /// <summary>The saving throw against death, paralysis, poison and drain: 1d20 reaching the table's entry for the first class and its level; <paramref name="bonus"/> lowers the number to reach.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_saving_throw")]
        [OriginalBugKept("B056", "Thomas, 17.12.2026: kept - a member of several classes saves by its first class and level only", "src/game/combat/combat.c:248-252")]
        public static bool SavingThrow(GameState g, int member, int bonus = 0)
        {
            var c = Member(g, member);
            int target = g.Combat.SaveDeath[c.ClassIds[0], c.Levels[0]] - bonus - (g.Story?.SaveBonus(member, false) ?? 0);
            return Roll(g, 1, 20) >= target;
        }

        /// <summary>The saving throw against spells: like <see cref="SavingThrow"/> with the spell table; <paramref name="bonus"/> lowers the number to reach.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_saving_throw_spell")]
        [OriginalBugKept("B056", "Thomas, 17.12.2026: kept - a member of several classes saves by its first class and level only", "src/game/combat/combat.c:259-264")]
        [OriginalBug("DF-E371", "found in the fork's reading of Menzoberranzan (0x00019d70), the same in both games: the +2 of a member warded against a missile was added to the number to reach, so the ward made the throw harder",
                     "Thomas, 22.12.2026: fixed in both games - the ward's 2 lowers the number to reach", "src/game/combat/combat.c:259-264, src/game/combat/missile.c:219")]
        public static bool SavingThrowSpell(GameState g, int member, int bonus)
        {
            var c = Member(g, member);
            int target = g.Combat.SaveSpell[c.ClassIds[0], c.Levels[0]] - bonus - (g.Story?.SaveBonus(member, true) ?? 0);
            return Roll(g, 1, 20) >= target;
        }

        /// <summary>
        /// <paramref name="xp"/> shared among the members who can act (rounded, at least 1 each), and within a member among
        /// its classes; a class whose experience (in thousands) passes the table gains the levels, with the message and
        /// the hit points (<see cref="Advancement.GainLevelHp"/>); a member who casts priest spells first has its priest book opened
        /// for its cleric's (a paladin's: paladin) level (<see cref="SpellBooks.InitPaladin"/>, <see cref="SpellBooks.InitCleric"/>).
        /// Then each member's THAC0. Nobody can act: nobody gets any.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "party_award_xp")]
        [OriginalBug("B058", "with no member able to act it divided by zero", "nobody gets experience", "src/game/combat/combat.c:396")]
        [NotOriginal(NotOriginalKind.Addition, "a member with class slot 1 empty and slot 2 filled (no member of the game has such slots) makes the experience table read at class -1 throw; the original read the bytes ahead of the table (combat.c:405-412), which cannot be rebuilt")]
        [OriginalBug("DF-E29", "found in the fork's port, not in revenloft-re's list: the priest book was opened with the new level of whichever class rose, not with the cleric's own level, " +
                               "so a fighter / cleric's fighter level could open or close prayer levels",
                     "Thomas, 18.12.2026: fixed - the book is opened with the cleric's (a paladin's: the paladin's) own level", "src/game/combat/combat.c:412-415")]
        public static void AwardXp(GameState g, int xp)
        {
            bool Learns(Character p) => (p.Status & StatusCannotAct) == 0 && !(g.Combat.LearnsNothing?.Invoke(p) ?? false);
            int count = 0;
            for (int k = 0; k < GameState.PartySize; k++) if (Learns(g.Party[k])) count++;
            if (count == 0) return;
            int memberShare = ((count >> 1) + xp) / count;
            if (memberShare == 0) memberShare = 1;
            var table = g.Items.XpTable;
            for (int member = 0; member < GameState.PartySize; member++)
            {
                var c = Member(g, member);
                if (!Learns(c)) continue;
                int classCount = 1;
                if (c.ClassIds[1] != ItemRules.ClassNone) classCount = 2;
                if (c.ClassIds[2] != ItemRules.ClassNone) classCount++;
                for (int slot = 0; slot < classCount; slot++)
                {
                    int classShare = ((classCount >> 1) + memberShare) / classCount;
                    if (classShare == 0) classShare = 1;
                    if (c.Levels[slot] >= g.Combat.LastLevel) continue;
                    if (Excels(g, c, c.ClassIds[slot])) classShare += (classShare + 5) / 10;
                    c.Experience[slot] += (uint)classShare;
                    int level;
                    for (level = 0; level < 20; level++)
                        if ((uint)table[c.ClassIds[slot], level] > c.Experience[slot] / 1000) break;
                    if (c.Levels[slot] != level)
                    {
                        c.Levels[slot] = level;
                        if (c.ClassIds[slot] == ItemRules.ClassThief) c.TriedLockLevel = c.TriedLockCell = 0;      // P: the lock that was too hard can be tried again
                        int priestSlot = SpellBooks.CasterSlot(g, SpellBooks.Priest, member);
                        if (priestSlot >= 0)
                        {
                            if (c.ClassIds[0] == ItemRules.ClassPaladin) SpellBooks.InitPaladin(g, member, c.Levels[0]);     // DF-E29
                            else SpellBooks.InitCleric(g, member, c.Levels[priestSlot]);
                        }
                        g.PostMessage(string.Format(g.Phrase(g.Combat.Texts.GainsLevel), c.Name));
                        Advancement.GainLevelHp(g, member, slot, level);
                    }
                }
                c.Thac0 = Advancement.Thac0(g, member);
            }
        }

        /// <summary>What the strength of member <paramref name="member"/> adds to the damage of its blows; the fighting classes and thieves have more of 18 by its percentage.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "party_attack_resolve")]
        public static int StrengthDamageBonus(GameState g, int member)
        {
            var c = Member(g, member);
            int strength = c.Ability[StrengthIndex];
            bool exceptional = strength == StrengthExceptional && (ItemRules.HasClass(g, member, ItemRules.ClassPaladin) || ItemRules.HasClass(g, member, ItemRules.ClassThief)
                                                                   || ItemRules.HasClass(g, member, ItemRules.ClassFighter) || ItemRules.HasClass(g, member, ItemRules.ClassRanger));
            return exceptional ? ExceptionalDamageBonus(c.ExceptionalStrength) : g.Combat.StrengthDamage[strength - 1];
        }

        // All the abilities the class lives by are 16 or more.
        [PortedFrom("prophet-code2", "0x00044a14")]
        static bool Excels(GameState g, Character c, int classId) =>
            classId >= 0 && classId < g.Combat.PrimeAbilities.Length && Array.TrueForAll(g.Combat.PrimeAbilities[classId], a => c.Ability[a] >= 16);
    }
}
