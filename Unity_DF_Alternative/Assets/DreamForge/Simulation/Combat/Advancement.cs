// SPDX-License-Identifier: GPL-3.0-only
// Levels of the party's members (revenloft-re src/game/party/advance.c): the most hit points a member can have, the
// level drain of undead touches and its hit points, THAC0 from the highest level, the hit points of a level gained.
// The class rules (hit die, constitution bonus, THAC0 steps) are GameState.Combat's; the experience table GameState.Items'.
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class Advancement
    {
        const int Constitution = 2;

        /// <summary>
        /// The constitution bonus to the hit points of a level of <paramref name="classCode"/> (warriors their own row). A
        /// constitution outside the table counts as its nearest end: raising the dead takes a member down to 0.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "a constitution of 0 has the bonus of 1; the original read the byte ahead of the table and went on")]
        static int ConBonus(GameState g, Character c, int classCode)
            => g.Combat.ConHpBonus[classCode / 3, System.Math.Clamp(c.Ability[Constitution] - 1, 0, g.Combat.ConHpBonus.GetLength(1) - 1)];

        /// <summary>
        /// The hit points a level <paramref name="level"/> of class <paramref name="classCode"/> brings, with <paramref name="roll"/>
        /// the hit die rolled: the die and the constitution bonus, or the bonus and a fixed gain past the class's die levels
        /// (+3 fighters, paladins, rangers after 9; +2 clerics after 9; +1 mages after 10; +2 thieves after 10).
        /// </summary>
        static int LevelHp(GameState g, int classCode, int level, int roll, int conBonus, int otherwise)
        {
            if (!g.Combat.FixedGainWithCon && level >= (classCode == ItemRules.ClassMage || classCode == ItemRules.ClassThief ? 11 : 10)) conBonus = 0;
            switch (classCode)
            {
                case ItemRules.ClassFighter: case ItemRules.ClassPaladin: case ItemRules.ClassRanger: return level < 10 ? roll + conBonus : conBonus + 3;
                case ItemRules.ClassMage: return level < 11 ? roll + conBonus : conBonus + 1;
                case ItemRules.ClassCleric: return level < 10 ? roll + conBonus : conBonus + 2;
                case ItemRules.ClassThief: return level < 11 ? roll + conBonus : conBonus + 2;
                default: return otherwise;
            }
        }

        /// <summary>
        /// The most hit points member <paramref name="member"/> can have: per class slot the hit die and constitution bonus
        /// of each of its levels, divided by the number of classes. Only the cap after a level drain.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/advance.c", "advance_max_hp")]
        [OriginalBugKept("B054", "Thomas, 17.12.2026: kept - the switch tests the class slot (0 to 2), not the class, so every class gets the fighter's rule", "src/game/party/advance.c:44-49")]
        public static int MaxHp(GameState g, int member)
        {
            var c = g.Party[member];
            int total = 0, k;
            for (k = 0; k != 3; k++)
            {
                int classCode = c.ClassIds[k];
                if (classCode == ItemRules.ClassNone) break;
                int hitDie = g.Combat.ClassHitDie[classCode];
                int conBonus = ConBonus(g, c, classCode);
                for (int lv = 1; lv <= c.Levels[k]; lv++)
                    total += lv < 10 ? hitDie + conBonus : (g.Combat.FixedGainWithCon ? conBonus : 0) + 3;     // B054: the rule of slot 0-2, the fighter's
            }
            return total / k;
        }

        /// <summary>
        /// Level drain, hit points: member <paramref name="member"/> loses the hit points of level <paramref name="oldLevel"/>
        /// of class <paramref name="classCode"/> (a roll of the hit die and the constitution bonus, or the fixed gain; at
        /// least 1). The maximum drops by that (not below 1, not above <see cref="MaxHp"/>), the hit points to the maximum.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/advance.c", "advance_drain_level_hp")]
        public static void DrainLevelHp(GameState g, int member, int classCode, int oldLevel)
        {
            var c = g.Party[member];
            int limit = MaxHp(g, member);
            int roll = Dice.Roll(g.Random, 1, g.Combat.ClassHitDie[classCode], 0, 0);
            int loss = LevelHp(g, classCode, oldLevel, roll, ConBonus(g, c, classCode), 0);
            if (loss < 1) loss = 1;
            c.MaxHitPoints -= loss;
            if (c.MaxHitPoints < 1) c.MaxHitPoints = 1;
            if (c.MaxHitPoints > limit) c.MaxHitPoints = limit;
            if (c.HitPoints > c.MaxHitPoints) c.HitPoints = c.MaxHitPoints;
        }

        /// <summary>
        /// Level drain on member <paramref name="member"/>: the class of the highest level loses one (a random one among the
        /// highest when they are equal), its experience goes to the middle of the new level's range, the message, the lost level's hit points
        /// (<see cref="DrainLevelHp"/>), and before the message the spell books fitted to the member's levels (a paladin's or
        /// a cleric's priest book, each mage class's mage book) and the member's open spell panel drawn again. A member at
        /// level 1 dies instead (hit points 0, level 0, dead, ailments cleared, its open spell panel closed).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/advance.c", "advance_drain_level")]
        [OriginalBug("DF-E720", "of three classes, two of them equally high, the lot fell among all three, so it could take the lowest, and a member whose lowest class was at level 1 died of it (the fork's find; Stone Prophet has the same)",
                     "Thomas, 23.12.2026: fixed - the lot falls only among the highest", "src/game/party/advance.c:96-101, prophet-code2 0x00021fd0")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portrait marked for redrawing (pnl->portrait_dirty) is the presentation's: it draws the party strip from the state")]
        public static void DrainLevel(GameState g, int member)
        {
            var c = g.Party[member];
            int slot;
            if (c.ClassIds[1] == ItemRules.ClassNone) slot = 0;
            else if (c.ClassIds[2] == ItemRules.ClassNone)
            {
                slot = g.Random.Next() * 2 >> 15;
                if (c.Levels[1] > c.Levels[0]) slot = 1;
                if (c.Levels[0] > c.Levels[1]) slot = 0;
            }
            else
            {
                int highest = System.Math.Max(c.Levels[0], System.Math.Max(c.Levels[1], c.Levels[2])), equals = 0;
                for (int k = 0; k < Character.Classes; k++) if (c.Levels[k] == highest) equals++;
                int lot = g.Random.Next() * equals >> 15;
                for (slot = 0; c.Levels[slot] != highest || lot-- > 0; slot++) { }      // DF-E720
            }
            int oldLevel = c.Levels[slot];
            if (oldLevel > 1)
            {
                int level = --c.Levels[slot];
                int cls = c.ClassIds[slot];
                var table = g.Items.XpTable;
                // the table holds the least experience of level L + 1 at [L]: the new level's range is [level - 1] .. [level]
                c.Experience[slot] = (uint)(table[cls, level - 1] * 1000 + (table[cls, level] - table[cls, level - 1]) * 1000 / 2);
                if (c.ClassIds[0] == ItemRules.ClassPaladin) SpellBooks.FitPriestSlots(g, member, c.Levels[0]);
                for (int k = 0; k < Character.Classes; k++)
                    if (c.ClassIds[k] == ItemRules.ClassMage) SpellBooks.FitMageSlots(g, member, c.Levels[k]);
                for (int k = 0; k < Character.Classes; k++)
                    if (c.ClassIds[k] == ItemRules.ClassCleric) SpellBooks.FitPriestSlots(g, member, c.Levels[k]);
                if (SpellPanels.Shows(g, member)) g.SpellPanelOpen[SpellPanels.Of(g, member)] = SpellPanels.Redraw;
                g.PostMessage(string.Format(g.Phrase(g.Combat.Texts.LosesLevel), c.Name));
                DrainLevelHp(g, member, cls, oldLevel);
                return;
            }
            if (oldLevel == 1)
            {
                c.HitPoints = 0;
                c.Levels[slot] = 0;
                c.Status |= CombatRules.StatusDead;
                c.Status &= ~(CombatRules.StatusDiseased | CombatRules.StatusPoisoned | CombatRules.StatusParalysed);
                SpellPanels.CloseFor(g, member);
            }
        }

        /// <summary>THAC0 of member <paramref name="member"/> from its highest class level: 20 less (level / the class's levels per step) times its points per step.</summary>
        [PortedFrom("revenloft-re", "src/game/party/advance.c", "advance_thac0")]
        [OriginalBugKept("B1061", "as revenloft-re: a member with class slot 1 empty and slot 2 filled may read the THAC0 steps at class -1, the hit dice of the mage and thief (no member of the game has such slots)",
                         "src/game/party/advance.c:143-155")]
        public static int Thac0(GameState g, int member)
        {
            var c = g.Party[member];
            int classCount = 1;
            if (c.ClassIds[1] != -1) classCount = 2;
            if (c.ClassIds[2] != -1) classCount++;
            int best = 0, bestSlot = 0;
            for (int k = 0; k < classCount; k++)
                if (c.Levels[k] > best) { best = c.Levels[k]; bestSlot = k; }
            int cls = c.ClassIds[bestSlot];
            // B1061: thac0[-1] is the last two bytes of class_hit_die in the original's table
            int points = cls >= 0 ? g.Combat.Thac0Points[cls] : g.Combat.ClassHitDie[4];
            int levels = cls >= 0 ? g.Combat.Thac0Levels[cls] : g.Combat.ClassHitDie[5];
            return 20 - best / levels * points;
        }

        /// <summary>
        /// The hit points of a level gained by member <paramref name="member"/> in class slot <paramref name="slot"/> (new
        /// level <paramref name="level"/>): the hit die (at least 1) and the constitution bonus, or the fixed gain; at least
        /// 1; half for two classes, a third for three. Added to the maximum and the hit points.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/advance.c", "advance_gain_level_hp")]
        [OriginalBugKept("B1063", "as revenloft-re: a slot without class gains what the original's register held, the new level", "src/game/party/advance.c:176")]
        [OriginalBugKept("B1062", "as revenloft-re: a slot without class rolls the hit die at class -1, the byte ahead of the table (2)", "src/game/party/advance.c:166-168")]
        public static void GainLevelHp(GameState g, int member, int slot, int level)
        {
            var c = g.Party[member];
            int cls = c.ClassIds[slot];
            // B1062: without a class the original reads class_hit_die[-1], the last byte of the constitution table's second row
            int roll = Dice.Roll(g.Random, 1, cls >= 0 ? g.Combat.ClassHitDie[cls] : g.Combat.ConHpBonus[1, 18], 0, 0);
            int conBonus = ConBonus(g, c, cls);
            if (roll < 1) roll = 1;
            bool undivided = g.Combat.ConUndivided;
            int gain = LevelHp(g, cls, level, roll, undivided ? 0 : conBonus, level);
            if (gain < 1) gain = 1;
            if (c.ClassIds[1] != ItemRules.ClassNone) gain /= c.ClassIds[2] != ItemRules.ClassNone ? 3 : 2;
            if (undivided) gain = System.Math.Max(1, System.Math.Max(1, gain) + LevelHp(g, cls, level, 0, conBonus, 0) - LevelHp(g, cls, level, 0, 0, 0));     // DF-E553
            c.MaxHitPoints += gain;
            c.HitPoints += gain;
        }
    }
}
