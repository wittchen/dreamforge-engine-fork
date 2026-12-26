// SPDX-License-Identifier: GPL-3.0-only
// Strahd's Possession's combat: the tables and texts of the program (revenloft-re src/game/combat/cmbtable.c,
// combat_data.c) and the game's rules for its own figure types, people and items where the combat rules ask
// (IStoryHooks): the gaze of type 0xf, Strahd's (type 8) missile, modes and death, Vladislav spared, the paralysis
// wards, the deaths with quest flags, drops and story events, the Living Wall, the spells in hand and the Rod of Smiting.
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class StrahdCombat
    {
        /// <summary>The combat tables of the program (g_combat_tables) and the message lines (combat_data.c).</summary>
        [PortedFrom("revenloft-re", "src/game/combat/cmbtable.c", "g_combat_tables")]
        [PortedFrom("revenloft-re", "src/game/combat/combat_data.c", "g_fmt_loses_level, g_fmt_monster_misses, g_fmt_gains_level, g_fmt_member_misses")]
        public static readonly CombatTables Tables = new CombatTables
        {
            ConHpBonus = new int[,]
            {
                { -3, -2, -2, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5 },
                { -3, -2, -2, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 2, 2, 2 },
            },
            ClassHitDie = new[] { 10, 10, 10, 8, 4, 6 },
            Thac0Points = new[] { 1, 1, 1, 2, 1, 1 },
            Thac0Levels = new[] { 1, 1, 1, 3, 3, 2 },
            StrengthHit = new[] { -5, -3, -3, -2, -2, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 3, 3, 4, 4, 5, 6, 7 },
            StrengthDamage = new[] { -4, -2, -1, -1, -1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 2, 7, 8, 9, 10, 11, 12, 14 },
            TargetByDirection = new[] { 5, 0, 5, 0, 5, 1, 5, 1 },
            SaveDeath = new int[,]
            {
                { 16, 14, 14, 13, 13, 11, 11, 10, 10, 8, 8, 7, 7, 5, 5, 4, 4, 3, 3, 3, 3, 3, 3 },
                { 16, 14, 14, 13, 13, 11, 11, 10, 10, 8, 8, 7, 7, 5, 5, 4, 4, 3, 3, 3, 3, 3, 3 },
                { 16, 14, 14, 13, 13, 11, 11, 10, 10, 8, 8, 7, 7, 5, 5, 4, 4, 3, 3, 3, 3, 3, 3 },
                { 10, 10, 10, 9, 9, 9, 7, 7, 7, 6, 6, 6, 5, 5, 5, 4, 4, 4, 2, 2, 2, 2, 2 },
                { 14, 14, 14, 14, 14, 13, 13, 13, 13, 13, 11, 11, 11, 11, 11, 10, 10, 10, 10, 10, 8, 8, 0 },
                { 13, 13, 13, 13, 12, 12, 12, 12, 11, 11, 11, 11, 10, 10, 10, 10, 9, 9, 9, 9, 8, 8, 0 },
            },
            SaveSpell = new int[,]
            {
                { 19, 17, 17, 16, 16, 14, 14, 13, 13, 11, 11, 10, 10, 8, 8, 7, 7, 6, 6, 6, 6, 6, 6 },
                { 19, 17, 17, 16, 16, 14, 14, 13, 13, 11, 11, 10, 10, 8, 8, 7, 7, 6, 6, 6, 6, 6, 6 },
                { 19, 17, 17, 16, 16, 14, 14, 13, 13, 11, 11, 10, 10, 8, 8, 7, 7, 6, 6, 6, 6, 6, 6 },
                { 15, 15, 15, 14, 14, 14, 12, 12, 12, 11, 11, 11, 10, 10, 10, 9, 9, 9, 7, 7, 7, 7, 7 },
                { 12, 12, 12, 12, 12, 10, 10, 10, 10, 10, 8, 8, 8, 8, 8, 6, 6, 6, 6, 6, 4, 4, 4 },
                { 15, 15, 15, 15, 13, 13, 13, 13, 11, 11, 11, 11, 9, 9, 9, 9, 7, 7, 7, 7, 5, 5, 5 },
            },
            TempHitPointItem = VampiricTouch,
            SparedMinHp = 10,
            Texts = new CombatTexts
            {
                LosesLevel = "{0} loses a level.",
                GainsLevel = "{0} gains a level.",
                MemberMisses = "{0} swings at {1} and misses.",
                FigureMisses = "{0} swings and misses.",
            },

            // The combat sequences' values.

            DefeatPicture = 0x5D,
            DefeatFrames = new[] { 0, 1, 0, 1, 0, 2, 3, 4, 5 },
            DefeatWipeStep = 6,
            DefeatMusic = 0x11,
            DefeatSound = 1,
            MissSound = 9,
            ShotMissile = 0,
            PoisonFeels = "{0} FEELS THE EFFECT OF POISON.",
            DiseaseFeels = "{0} FEELS THE EFFECT OF DISEASE.",
            EffectWearsOff = "{0}'s {1} wears off.",
            EffectNames = 0x24C,
            SpellItems = new[] { 0x7E, 0x7F, 0x80, 0x81, 0x82, 0x83, 0x84, 0x85, 0x86 },

            // (end of the combat sequences' values)

            // The figures' and missiles' values.
            // g_missile_dice (revenloft-re src/game/spells/cast_data.c:41): count, sides, add per die, times the caster's level.
            MissileDice = new[]
            {
                new MissileDie(1, 6, 0, true), new MissileDie(1, 6, 0, true), new MissileDie(2, 4, 0, false), new MissileDie(1, 4, 1, true),
                new MissileDie(4, 6, 0, false), new MissileDie(1, 4, 0, true), new MissileDie(1, 4, 0, true), new MissileDie(1, 4, 0, true),
                new MissileDie(1, 2, 0, false),
            },
            MissileSounds = new[] { 27, 54, 43, 13, 29, 58, 56, 56, 27 },                       // missile.c:42
            MissileImpactSounds = new[] { 0x1C, 0x37, -1, -1, 0x1E, -1, 0x39, -1, -1 },         // missile.c:255-260
            MissileImmunities = new[] { 0x21, 3, 9, 9, 0x21, 1, 1, 0, 0 },                      // missile.c:141-148
            TimedMissile = 8, TimedMissileLife = 0x14, TimedMissileSpread = 10,                  // missile.c:55, monster.c:476-483
            FirstStandingMissile = 8,                                                            // monster.c:460
            TrapMultiplier = 3, NobodyMultiplier = 5,                                            // missile.c:120, 197-198
            WanderRow = 0x2D, WanderRows = 14, WanderCol = 0x42, WanderCols = 12,                // monster.c:98-101
            WalkerEndRow = 7, WalkerEndCol = 0x18,                                               // monster.c:313, 363
            BurstingItem = 0x5A, BurstingDamage = 0x14, BurstingImmunity = 3, UndeadBaneItem = 0x58,   // missile.c:158-168
            ArrowDice = new MissileDie(1, 6, 0, false),                                          // DF-E739: the arrows' dice in M and P
            PlusInDice = new[] { (RodOfSmiting, 3), (0x57, 1), (0x59, 2), (0x68, 2), (0x69, 1) },   // DF-E743: OBJECTS.DAT gives them 1d8+3, 1d3+1, 1d3+2, 1d4+2, 1d8+1
            HarmlessMissileItems = new[] { 0x57, 0x59 },                                         // missile.c:204
            OilMissile = 8,                                                                      // spellpanel.c:317
            // (end of the figures' and missiles' values)
        };

        // The figure types the rules name.
        public const int GazeType = 0x0F, Strahd = 0x08, Assassin = 0x09, ParalysingType = 0x11, Type12 = 0x12, RisingType = 0x18,
                         LivingWall = 0x21, Type50 = 0x50, SmitingTypeA = 0x17, SmitingTypeB = 0x1F;
        // The items the rules name: the Rod of Smiting, the spells in hand (Vampiric Touch, the paralysis ward), the free action ring.
        public const int RodOfSmiting = 0x4A, VampiricTouch = 0x7F, ParalysisWardItem = 0x86, FreeActionRing = 0x45;
        const int RaceElf = 5, RisingLevel = 0x19;
        /// <summary>Strahd's mode (the figure's top bits): 1 drains strength, 2 shoots, 3 takes no harm from weapons.</summary>
        const int StrahdDrains = 1, StrahdShoots = 2, StrahdUntouchable = 3;

        /// <summary>Type 0xf slays with its gaze; Strahd in mode 2 shoots in the direction he faces.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_strike")]
        public static bool SpecialStrike(PlacedObject m, out MonsterStrike strike, out int angle)
        {
            angle = 0;
            strike = MonsterStrike.None;
            if (m.Type == GazeType) { strike = MonsterStrike.Slay; return true; }
            if (m.Type == Strahd && m.Top == StrahdShoots)
            {
                angle = (8 - m.Face) * 45;
                if (angle >= 360) angle -= 360;
                strike = MonsterStrike.Shoot;
                return true;
            }
            return false;
        }

        /// <summary>Vladislav takes no special attacks and is never brought to 10 hit points or below.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_strike")]
        public static bool Spared(GameState g, int member) => StrahdParty.FindNpc(g, "VLADISLAV") == member;

        /// <summary>Strahd drains strength only in mode 1; the other draining types always.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_afflict")]
        public static bool DrainsStrengthNow(PlacedObject m) => m.Type != Strahd || m.Top == StrahdDrains;

        /// <summary>An elf against type 0x11, a member with item 0x86 in a hand or wearing ring 0x45 is not paralysed.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_afflict")]
        public static bool ResistsParalysis(GameState g, PlacedObject m, int member)
        {
            var c = g.Party[member];
            if (m.Type == ParalysingType && c.Race == RaceElf) return true;
            if (c.Items[PartyInventory.SlotHand0] == ParalysisWardItem || c.Items[PartyInventory.SlotHand1] == ParalysisWardItem) return true;
            return GameClock.WearsRing(c, FreeActionRing);
        }

        /// <summary>
        /// Strahd takes no harm in mode 3; in the others he only loses hit points while above 10 and is put back to 10
        /// when they would drop to 0 or below (only a strike spell, outside this rule, brings him lower). Type 0xf takes no damage.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_take_damage")]
        public static int HitPointsAfter(PlacedObject m, int damage)
        {
            if (m.Type == Strahd)
            {
                int hp = m.Hp;
                if (m.Top != StrahdUntouchable && hp > 10)
                {
                    hp -= damage;
                    if (hp <= 0) hp = 10;
                }
                return hp;
            }
            return m.Type == GazeType ? m.Hp : m.Hp - damage;
        }

        /// <summary>
        /// The deaths of the types: type 0x18 on level 0x19 rises again with 1d3 hit points once (quest flag 0x3b) when it
        /// is the last of its kind; the Living Wall opens the wall behind it; 0x12 sets quest flag 0x20; the assassin drops
        /// four items and queues story event 1; 0x50 sets quest flag 0x43; Strahd sets quest flag 0x51 and drops an item.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "combat_monster_take_damage")]
        public static MonsterDamage Died(GameState g, PlacedObject m)
        {
            switch (m.Type)
            {
                case RisingType:
                    if (g.TestQuestFlag(0x3b) == 0 && g.Level == RisingLevel && !CombatRules.HasCompany(g, RisingType))
                    {
                        m.Hp = Dice.Roll(g.Random, 1, 3, 0, 0);
                        g.SetQuestFlag(0x3b);
                        return MonsterDamage.Revived;
                    }
                    break;
                case LivingWall:
                    OpenWallBehind(g, m);
                    break;
                case Type12:
                    g.SetQuestFlag(0x20);
                    break;
                case Assassin:
                    FloorItems.Drop(g, 0x6e, 0x88, 0, m.Col, m.Row, true, false);
                    FloorItems.Drop(g, 0x78, 0x87, 0, m.Col, m.Row, true, false);
                    FloorItems.Drop(g, 0x82, 0xe9, 0, m.Col, m.Row, true, false);
                    FloorItems.Drop(g, 0x8c, 0x74, 0, m.Col, m.Row, true, false);
                    g.PendingStoryEvent = 1;
                    break;
                case Type50:
                    g.SetQuestFlag(0x43);
                    break;
                case Strahd:
                    g.SetQuestFlag(0x51);
                    FloorItems.Drop(g, 0x80, 0x74, 0, m.Col, m.Row, true, false);
                    return MonsterDamage.DeadWithScripts;
            }
            return MonsterDamage.Dead;
        }

        /// <summary>
        /// The Living Wall dies: quest flag 0xb0, and the wall type of the cell behind it (its facing turned half a circle,
        /// 0 to 7 clockwise from north) is cleared, opening the passage.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "level_open_wall_by_monster")]
        public static void OpenWallBehind(GameState g, PlacedObject m)
        {
            int row = m.Row >> 16, col = m.Col >> 16, face = m.Face, index = g.Here.Monsters.IndexOf(m);
            var spawns = g.Style == PlayStyle.Original ? null : g.LevelSource?.Invoke(g.Level)?.NpcSpawns;
            if (spawns != null && index >= 0 && index < spawns.Length && spawns[index].Type == m.Type)     // DF-E741: an older save may have moved it
                (row, col, face) = (spawns[index].Y, spawns[index].X, spawns[index].Facing & 7);
            int dir = (8 - face + 4) % 8;
            g.SetQuestFlag(0xb0);
            switch (dir)
            {
                case 0: row++; break;
                case 1: row++; col--; break;
                case 2: col--; break;
                case 3: col--; row--; break;
                case 4: row--; break;
                case 5: row--; col++; break;
                case 6: col++; break;
                case 7: row++; col++; break;
            }
            g.Here.Data.SetWallType(col, row, 0);
            g.WallsChanged++;
        }

        /// <summary>
        /// The damage of the spells in hand on figure <paramref name="m"/> and their sound: 0x84 cuts the figure's hit
        /// points to its roll and does no damage itself; Vampiric Touch rolls 1d6 per two mage levels.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "spell_item_damage")]
        public static int SpellItemDamage(GameState g, int member, int item, PlacedObject m, out int sound)
        {
            sound = -1;
            int damage = 0;
            switch (item)
            {
                case 0x81: damage = Roll(g, 1, 8); break;
                case 0x82: damage = Roll(g, 2, 8, 1); sound = 9; break;
                case 0x83: damage = Roll(g, 3, 8, 3); sound = 9; break;
                case 0x7e: damage = Roll(g, 1, 4); break;
                case 0x85: damage = Roll(g, 1, 4, 4, 2); break;
                case 0x80: sound = 0xc; damage = Roll(g, 2, 6); break;
                case 0x84:
                    damage = Roll(g, 1, 4);
                    sound = 0x24;
                    if (m.Hp > damage) m.Hp = damage;
                    damage = 0;
                    break;
                case ParalysisWardItem: damage = Roll(g, 1, 10); break;
                case VampiricTouch: damage = Roll(g, CombatRules.ClassLevel(g, ItemRules.ClassMage, member) / 2 + 1, 6); break;
            }
            return damage;
        }

        /// <summary>
        /// The Rod of Smiting: against types 0x17 and 0x1f a rolled 20 with a charge left slays (the figure's hit points as
        /// damage, one charge spent), any other roll does 2d8+12 (6 on each die); against other figures a rolled 20 with a charge left
        /// triples the damage for one charge. Its hits take no immunities. A held or glowing figure is hit without a roll
        /// (<see cref="CombatRules.MemberAttackRoll"/>), so there the rod never slays or triples. Other weapons: false.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combrule.c", "party_attack_resolve")]
        [OriginalBug("B057", "the rod's tests compared the attack roll's result (0 or 1) with 20, so it never slew or tripled and spent no charge; against types 0x17 and 0x1f it always did 2d8+12",
                     "a rolled 20 with a charge left slays types 0x17 and 0x1f and triples the damage against others, for one charge", "src/game/combat/combrule.c:322-333")]
        public static bool WeaponHit(GameState g, int weapon, PlacedObject m, int roll, ref int damage)
        {
            if (weapon != RodOfSmiting) return false;
            int sub = g.ItemTypes[weapon].Sub;
            if (m.Type == SmitingTypeA || m.Type == SmitingTypeB)
            {
                if (roll == 20)
                {
                    if (g.ItemCharges[sub] != 0)
                    {
                        damage = m.Hp;
                        g.ItemCharges[sub]--;
                    }
                }
                else damage = Roll(g, 2, 8, 6);
            }
            else if (roll == 20 && g.ItemCharges[sub] != 0)
            {
                g.ItemCharges[sub]--;
                damage *= 3;
            }
            return true;
        }

        /// <summary>Irmgarde's death before she broke the wall (quest flag 0x46) queues story event 0x6a.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/damage.c", "combat_member_died")]
        public static void MemberDied(GameState g, int member)
        {
            if (member == StrahdParty.FindNpc(g, "IRMGARDE") && g.TestQuestFlag(0x46) == 0) g.PendingStoryEvent = 0x6a;
        }

        static int Roll(GameState g, int n, int d, int perDie = 0, int bonus = 0) => Dice.Roll(g.Random, n, d, perDie, bonus);

        // ------------------------------------------------------------------ the combat sequences' rules

        /// <summary>The encounter type 0x18 starts when it rises again.</summary>
        public const int RisingEncounter = 1;
        /// <summary>The trigger scripts Strahd's death runs, first and last.</summary>
        public const int StrahdDeathScriptFirst = 0x1F, StrahdDeathScriptLast = 0x21;

        /// <summary>Type 0x18 has risen again (its frame drawn): conversation 1 starts.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_damage_monster")]
        public static System.Collections.Generic.IEnumerable<Request> Revived(GameState g, PlacedObject m)
        {
            yield return Request.Call(StrahdStory.Conversation(g, RisingEncounter));    // dialogue_start_encounter(1)
        }

        /// <summary>
        /// Strahd is dead: trigger scripts 0x1f, 0x20 and 0x21 run, the music fades out, the fade is waited for, and the
        /// level's music fades in again; then the death goes on as any other.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_damage_monster")]
        public static System.Collections.Generic.IEnumerable<Request> DeathScripts(GameState g, PlacedObject m)
        {
            for (int script = StrahdDeathScriptFirst; script <= StrahdDeathScriptLast; script++)
                yield return Request.Call(TriggerScripts.Run(g, script));                  // script_run_trigger
            MusicPlayer.FadeOut(g, g.Music.FadeTime);                                       // snd_music_fade_out(0x9c4)
            yield return Request.Call(MusicPlayer.WaitFade(g));                             // snd_music_wait_fade
            MusicPlayer.PlayFade(g, g.Here.Data.Header.Music, MusicPlayer.LevelSong, g.Music.FadeTime);   // snd_music_play_fade(level music, 1, 0x9c4)
        }

        // (end of the combat sequences' rules)

        // ------------------------------------------------------------------ the figures' and missiles' rules

        /// <summary>The perched crow, the two flutterers that make a sound as they wake.</summary>
        public const int PerchedType = 0x51, WakingBat = 0x4B, WakingRat = 0x4C;
        const int BatWakeSound = 0x2E, RatWakeSound = 0x30;
        /// <summary>The ring and the effect bit that ward against missile type 0 (fire), the item in hand against type 1.</summary>
        public const int FireWardRing = 0x44, FireResistEffect = 0x80000, ShockWardItem = 0x67;
        const int FireMissile = 0, ShockMissile = 1;

        /// <summary>
        /// Strahd (type 8) stalks, type 0xf only gazes, the Assassin (type 9) walks his row, the Living Wall (0x21) never moves,
        /// the crow (0x51) sits.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_think")]
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_move")]
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_move_ambient")]
        public static FigureRole Role(int type)
        {
            switch (type)
            {
                case Strahd: return FigureRole.Stalker;
                case GazeType: return FigureRole.Gazer;
                case Assassin: return FigureRole.Walker;
                case LivingWall: return FigureRole.Wall;
                case PerchedType: return FigureRole.Perched;
                default: return FigureRole.Plain;
            }
        }

        /// <summary>The rat wakes with sound 0x30, the bat with 0x2e.</summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "mon_move_ambient")]
        public static int WakeSound(int type) => type == WakingRat ? RatWakeSound : type == WakingBat ? BatWakeSound : -1;

        /// <summary>Against fire (type 0) the ring 0x44 or the fire resistance effect wards, against type 1 item 0x67 in a hand.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/missile.c", "missile_hit_party")]
        public static bool MissileWarded(GameState g, int member, int missileType)
        {
            var c = g.Party[member];
            if (missileType == FireMissile) return GameClock.WearsRing(c, FireWardRing) || (c.Effects & FireResistEffect) != 0;
            if (missileType == ShockMissile) return c.Items[PartyInventory.SlotHand0] == ShockWardItem || c.Items[PartyInventory.SlotHand1] == ShockWardItem;
            return false;
        }

        // (end of the figures' and missiles' rules)
    }
}
