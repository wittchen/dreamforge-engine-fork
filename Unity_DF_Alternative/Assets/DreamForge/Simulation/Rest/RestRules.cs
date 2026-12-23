// SPDX-License-Identifier: GPL-3.0-only
// The rules of resting (revenloft-re src/game/party/restrule.c, include/c2rest.h): what a rest does to the party, the
// clocks and the books, as steps between which the rest's sequence (Rest.Party) asks, draws and announces in the
// original's order. A step that stops for the sequence keeps its place in RestState and goes on at the next call.
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>One healing cell a member casts during a 10-minute step (struct rest_cure_req).</summary>
    public sealed class RestCureRequest
    {
        /// <summary>The member and the cell [Row][Index] of its priest book holding <see cref="Spell"/>.</summary>
        public int Caster, Row, Index, Spell;
        /// <summary>The member whose relearn timer the cure arms (<see cref="RestState.PriestReadyMinute"/>), -1 for none (Lay on Hands).</summary>
        public int TimerSlot;
        /// <summary>A priest's cure: an armed timer counts as a pending priest.</summary>
        public bool Priest;
    }

    /// <summary>A spell relearned at the end of a step (struct rest_learned): the member and the spell's number (a mage's, or a priest's from <see cref="SpellTables.PriestBase"/>).</summary>
    public sealed class RestLearned
    {
        public int Member, Spell;
    }

    /// <summary>The state of one rest (rest_party's locals, struct rest_state).</summary>
    public sealed class RestState
    {
        /// <summary>Members to heal (also poisoned or diseased ones at full hit points).</summary>
        public int HurtCount;
        /// <summary>Per member whether it is still in <see cref="HurtCount"/>: counted at the start, taken off once (DF-E43).</summary>
        public readonly bool[] Hurt = new bool[GameState.PartySize];
        /// <summary>Mage spell uses to relearn.</summary>
        public int MagePending;
        /// <summary>Priests whose prayers are not back yet.</summary>
        public int PriestPending;
        /// <summary>Per member the rest minute after which a priest gets its prayers back, 0: none.</summary>
        public readonly int[] PriestReadyMinute = new int[GameState.PartySize];
        /// <summary>Per member the rest minute of a mage's last relearned use.</summary>
        public readonly int[] MageLastMinute = new int[GameState.PartySize];
        /// <summary>Minutes rested.</summary>
        public int Minute;
        /// <summary>The poison and the disease prompt were shown, and that of the place's own harm.</summary>
        public int ToldPoison, ToldDisease, ToldHarm;
        /// <summary>The minutes of the ten-minute step gone by (<see cref="RestRules.StepTime"/> stops after each for a game's <see cref="SpellTables.RestHour"/>), and the hour of the day before the last.</summary>
        public int StepMinutes, HourBefore;
        /// <summary>A living priest has memorised the spell of water; the question about the last of the water was asked.</summary>
        public bool WaterPrayed, ToldWater;
        /// <summary>Spells were to be relearned when the rest began (the open spell panels are rebuilt at its end).</summary>
        public int AnyPending;
        /// <summary>The answer to the healing prompt; 0 when it was not asked (B035 (a)).</summary>
        public int HealWanted;
        /// <summary>The rest's longest time is over: spells are relearned.</summary>
        public int TimeUp;
        /// <summary>The cursor of the step that stops for the sequence (poison and disease, healing, relearning).</summary>
        public int Member, Stage;
        /// <summary>The relearning: its phase and the next priest cell.</summary>
        public int LearnPhase, LearnCell;
        /// <summary><see cref="RestRules.Damage"/>: the damage member <see cref="Member"/> takes.</summary>
        public int Damage;
    }

    /// <summary>One cure cell cast on the hurt members in turn (struct rest_cure).</summary>
    public sealed class RestCure
    {
        public byte[] Book;
        public int Cell, Caster, Spell, Minute, Target, Casting, Armed;
        public RestState Rest;
        public int TimerSlot;
    }

    public static class RestRules
    {
        /// <summary>A rest lasts at most 8 hours, then spells are relearned (REST_MINUTES_MAX).</summary>
        public const int MinutesMax = 0x1e0;
        /// <summary>The rest minutes a priest needs to get its prayers back (PRIEST_RELEARN_MINUTES).</summary>
        public const int PriestRelearnMinutes = 720;
        /// <summary>A priest who healed gets its prayers back this many rest minutes later (CURE_TIMER_MINUTES).</summary>
        public const int CureTimerMinutes = 0xf0;
        /// <summary>The time of day's units of one minute: 0x10000 an hour (TIME_OF_DAY_PER_MINUTE).</summary>
        public const int TimeOfDayPerMinute = 0x445;
        public const int MinutesPerHour = 60, MinutesPerDay = 1440;

        /// <summary><see cref="StepWander"/>'s answers (REST_GO_ON, REST_MONSTER).</summary>
        public const int GoOn = 0, Monster = 1;
        /// <summary><see cref="StepAffliction"/>'s answers (REST_NO_PROMPT, REST_ASK_POISON, REST_ASK_DISEASE, REST_DAMAGE).</summary>
        public const int NoPrompt = 0, AskPoison = 1, AskDisease = 2, Damage = 3, AskHarm = 4;

        // struct rest_state.learn_phase
        const int LearnStart = 0, LearnPriests = 1, LearnMageTest = 2, LearnMages = 3, LearnDone = 4;
        // struct rest_state.stage in StepAffliction: is the member alive (then its poison), its disease, done, its poison or disease damage dealt
        const int AfflictAlive = 0, AfflictDisease = 1, AfflictDone = 2, AfflictPoisonDealt = 3, AfflictDiseaseDealt = 4, AfflictHarm = 5, AfflictHarmDealt = 6;
        // The caster bits of a member's record (revenloft-re include/codes.h CASTER_*).
        const int CasterPriest = 1, CasterMage = 2, CasterPaladin = 4;
        // The status bits (MEMBER_*).
        const int StatusGoneOrDead = ItemRules.StatusGone | CombatRules.StatusDead;

        // ------------------------------------------------------------------ the start

        /// <summary>
        /// The start of a rest: paralysis is lifted; then what needs recovering is counted - hurt members (also those at
        /// full hit points who are poisoned or diseased), mage spell uses to relearn, priests whose prayers are used up
        /// (ready after <see cref="PriestRelearnMinutes"/>); a cell holding more casts than memorised is cut back. The heal
        /// wish is not set (<see cref="HealPromptDue"/> decides whether it is asked).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_begin")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: it draws the party strip from the state")]
        public static void Begin(GameState g, RestState rs)
        {
            rs.TimeUp = 0;
            rs.PriestPending = rs.MagePending = rs.HurtCount = 0;
            for (int k = 0; k < GameState.PartySize; k++) rs.PriestReadyMinute[k] = 0;
            for (int k = 0; k < GameState.PartySize; k++)
                if ((g.Party[k].Status & CombatRules.StatusParalysed) != 0)
                {
                    g.Party[k].Status &= ~CombatRules.StatusParalysed;
                    g.Party[k].ParalysedUntil = 0;
                }
            rs.ToldPoison = rs.ToldDisease = rs.ToldHarm = 0;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                var m = g.Party[k];
                rs.Hurt[k] = false;
                bool recovers = (m.Status & StatusGoneOrDead) == 0 || DeadRecovers(g, k);
                if (recovers && m.HitPoints != m.MaxHitPoints) CountHurt(rs, k);
                if (m.HitPoints == m.MaxHitPoints && ((m.Status & (CombatRules.StatusPoisoned | CombatRules.StatusDiseased)) != 0 || HarmTo(g, k) != 0)) CountHurt(rs, k);
                if (recovers)
                {
                    for (int i = 0; i < SpellTables.Levels * m.SpellsPerLevel; i++)
                    {
                        if ((m.Caster & CasterMage) != 0 && Relearned(g, i / m.SpellsPerLevel)) CutOrCount(m.MageSpells, i, ref rs.MagePending, false);
                        if ((m.Caster & (CasterPriest | CasterPaladin)) != 0)
                        {
                            int used = 0;
                            CutOrCount(m.PriestSpells, i, ref used, true);
                            if (used != 0) rs.PriestReadyMinute[k] = PriestRelearnMinutes;
                        }
                    }
                }
                if (rs.PriestReadyMinute[k] != 0) rs.PriestPending++;
            }
            rs.AnyPending = rs.PriestPending | rs.MagePending;
            rs.Minute = 0;
            for (int k = 0; k < GameState.PartySize; k++) rs.MageLastMinute[k] = 0;
        }

        // Whether the rest goes on for member k, who lies dead.
        static bool DeadRecovers(GameState g, int k) => (g.Party[k].Status & StatusGoneOrDead) == CombatRules.StatusDead && (g.Spells.RestCountsDead?.Invoke(g, k) ?? false);

        // What the place does to member k in ten minutes; nothing to the dead and the gone.
        static int HarmTo(GameState g, int k) => (g.Party[k].Status & StatusGoneOrDead) != 0 ? 0 : g.Spells.RestHarm?.Invoke(g, k) ?? 0;

        /// <summary>Whether the spells of <paramref name="level"/> (from 0) come back by the mage's relearning.</summary>
        [OriginalBug("DF-E433", "a mage's cells of the seventh level, which are cast without the book, counted among the spells to relearn; the helm's come back by their own clocks, so the count never went " +
                                "back to 0 and the rest did not end by itself", "session, 22.12.2026: only the levels of the book count and are relearned", "0x00014df8")]
        internal static bool Relearned(GameState g, int level) => level != (g.Spells.Panel?.UnreadLevel ?? -1);

        // Member k joins the hurt count, marked (the two tests of Begin exclude each other by the hit points).
        static void CountHurt(RestState rs, int k)
        {
            rs.Hurt[k] = true;
            rs.HurtCount++;
        }

        /// <summary>Member <paramref name="k"/> leaves the hurt count, once: healed to its maximum or dying of poison or disease (DF-E43).</summary>
        [OriginalBug("DF-E43", "the hurt count went down each time a member reached its maximum or died of poison or disease, with no mark that it was counted, so a poisoned member healed twice took it below 0 and a rest whose count was not exactly 0 did not end by itself (the fork's find)",
                     "Thomas, 18.12.2026: fixed - a mark per member, taken off once", "src/game/party/restrule.c:104, :168-171, :271-274, :380")]
        public static void Healed(RestState rs, int k)
        {
            if (!rs.Hurt[k]) return;
            rs.Hurt[k] = false;
            rs.HurtCount--;
        }

        // A known cell whose casts left differ from the memorised count: more left are cut back to the memorised count;
        // fewer add the missing casts to the count (a mage) or mark it (a priest: 1).
        static void CutOrCount(byte[] book, int i, ref int count, bool mark)
        {
            int memorised = SpellBooks.Memorised(book[i]), left = SpellBooks.Left(book[i]);
            if (memorised == SpellBooks.NotKnown || memorised == left) return;
            if (left > memorised) SpellBooks.SetLeft(book, i, memorised);
            else if (mark) count = 1;
            else count += memorised - left;
        }

        /// <summary>
        /// Is the healing prompt to be shown? Only when someone is hurt: the first living member who casts priest spells
        /// and has one of the healing cells (Cure Light, Cure Serious, Cure Critical, Heal) memorised, or (not a priest
        /// caster) is a paladin.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_heal_prompt_due")]
        [OriginalBug("B035", "(b) the test of the Cure Serious, Cure Critical and Heal cells checked the Cure Light cell again in its second half, so a priest without Cure Light memorised was never asked",
                     "Thomas, 18.12.2026: fixed - each cell is tested by itself", "src/game/party/restrule.c:92-95")]
        public static bool HealPromptDue(GameState g, RestState rs)
        {
            if (rs.HurtCount == 0) return false;
            var t = g.Spells;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                var m = g.Party[k];
                if ((m.Status & StatusGoneOrDead) != 0) continue;
                if (SpellBooks.CasterSlot(g, SpellBooks.Priest, k) >= 0)
                {
                    if (Memorised(g, m, t.CureLight) || Memorised(g, m, t.CureSerious) || Memorised(g, m, t.CureCritical) || Memorised(g, m, t.Heal)) return true;
                }
                else if (ItemRules.HasClass(g, k, ItemRules.ClassPaladin)) return true;
            }
            return false;
        }

        // Whether member m's priest cell of the spell is known and memorised at least once.
        static bool Memorised(GameState g, Character m, int spell)
        {
            if (!PriestCell(g, m, spell, out int row, out int index)) return false;
            int memorised = SpellBooks.Memorised(m.PriestSpells[SpellBooks.At(m, row, index)]);
            return memorised != SpellBooks.NotKnown && memorised != 0;
        }

        /// <summary>
        /// The cell [<paramref name="row"/>][<paramref name="index"/>] of priest spell <paramref name="spell"/> in member
        /// <paramref name="m"/>'s book; false when the game has no such spell.
        /// </summary>
        [NotOriginal(NotOriginalKind.Addition, "the original names the cells of its cures as constants ([0][1], [3][0], [4][0], [5][0], [0][7]); here they come from the game's spell numbers, and a game without the spell has no cell")]
        public static bool PriestCell(GameState g, Character m, int spell, out int row, out int index)
        {
            row = index = 0;
            if (spell == SpellTables.NoSpell) return false;
            int n = spell - g.Spells.PriestBase;
            if (n < 0) n = spell;                       // cast without a book: the mage's seventh level
            if (n < 0 || n >= SpellTables.Levels * m.SpellsPerLevel) return false;
            row = n / m.SpellsPerLevel;
            index = n % m.SpellsPerLevel;
            return true;
        }

        /// <summary>Nothing left to recover: no one hurt, no spell to relearn.</summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_finished")]
        public static bool Finished(RestState rs) => rs.HurtCount == 0 && rs.MagePending == 0 && rs.PriestPending == 0;

        // ------------------------------------------------------------------ the steps

        /// <summary>
        /// Ten minutes of rest: each minute the game clock goes on a full clock hour and the time of day a minute (the sky
        /// follows); while the time of day's hour is 0 living paladins (first class) and priest casters get their daily
        /// abilities back (the Lay on Hands and the turning cell). Then the sequence lets the timed effects expire and calls
        /// <see cref="StepWander"/>. True after each minute in a game with its own hours (<see cref="SpellTables.RestHour"/>):
        /// the sequence runs them (<see cref="RestState.HourBefore"/>) and calls again; false when the ten minutes are over.
        /// At midnight what a spell added to a weapon ends.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_step_time")]
        [OriginalBugKept("DF-E25", "Thomas, 18.12.2026: kept (the fork's find) - each rest minute moves the game clock on a full hour (CLOCK_TICKS_PER_HOUR), so the effects' timers run out sixty times faster than the time of day: after 8 hours of rest every effect has ended",
                         "src/game/party/restrule.c:116")]
        [OriginalBug("DF-E722", "what a spell had added to a weapon ends at midnight, but only the clock's step ended it, not the rest, so a party that slept over midnight kept it until the next (the fork's find; Menzoberranzan and Stone Prophet)",
                     "Thomas, 23.12.2026: fixed - it ends at midnight of a rest too", "menzo-code2 0x00014d88, prophet-code2 0x00015470")]
        public static bool StepTime(GameState g, RestState rs)
        {
            while (rs.StepMinutes < 10)
            {
                rs.StepMinutes++;
                rs.HourBefore = g.Clock.TimeOfDay >> 16;
                rs.Minute++;
                g.Clock.GameClock += ClockState.TicksPerHour;
                g.Clock.TimeOfDay = unchecked(g.Clock.TimeOfDay + TimeOfDayPerMinute);
                SkyClock.HourlyUpdate(g);
                if (rs.HourBefore != 0 && g.Clock.TimeOfDay >> 16 == 0) GameClock.EndBonuses(g);     // DF-E722
                g.Spells.RestMinute?.Invoke(g);
                for (int k = 0; (g.Clock.TimeOfDay & unchecked((int)0xffff0000)) == 0 && k < GameState.PartySize; k++)
                {
                    var m = g.Party[k];
                    if ((m.Status & StatusGoneOrDead) != 0) continue;
                    if (m.ClassIds[0] == ItemRules.ClassPaladin) SpellBooks.LayOnHandsAgain(g, m);
                    if (g.Spells.TurnsUndead && SpellBooks.CasterSlot(g, SpellBooks.Priest, k) >= 0) m.PriestSpells[SpellBooks.At(m, 0, SpellBooks.TurnUndeadCell)] = SpellBooks.Cell(1, 1);
                }
                if (g.Spells.RestHour != null) return true;
            }
            rs.StepMinutes = 0;
            if (rs.Minute >= MinutesMax) rs.TimeUp = 1;
            return false;
        }

        /// <summary>The members alive now, a bit each, for <see cref="HourDone"/>.</summary>
        public static int Living(GameState g)
        {
            int living = 0;
            for (int k = 0; k < GameState.PartySize; k++) if ((g.Party[k].Status & StatusGoneOrDead) == 0) living |= 1 << k;
            return living;
        }

        /// <summary>
        /// After a game's own minute (<see cref="SpellTables.RestHour"/>): of the members <paramref name="living"/> before it
        /// whoever it killed leaves the counts, and whoever it healed to the maximum is hurt no more.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00055c44")]
        public static void HourDone(GameState g, RestState rs, int living)
        {
            for (int k = 0; k < GameState.PartySize; k++)
            {
                var m = g.Party[k];
                if ((living & 1 << k) != 0 && (m.Status & StatusGoneOrDead) != 0)
                {
                    DeadLeaves(g, rs, k);
                }
                else if (m.HitPoints == m.MaxHitPoints && (m.Status & (CombatRules.StatusPoisoned | CombatRules.StatusDiseased)) == 0) Healed(rs, k);
            }
        }

        // Member k, who died in this rest, leaves the counts.
        static void DeadLeaves(GameState g, RestState rs, int k)
        {
            var m = g.Party[k];
            int status = m.Status;
            m.Status = 0;               // the dead cast nothing, and so would leave nothing
            Healed(rs, k);
            Rest.CountUnlearned(g, k, rs);
            m.Status = status;
        }

        // ------------------------------------------------------------------ water

        /// <summary>Whether to ask before the rest: there are living priests, and none has memorised the spell of water. Whoever has it is noted (<see cref="RestState.WaterPrayed"/>).</summary>
        [PortedFrom("prophet-code2", "0x000154dc")]
        public static bool WaterPrayerMissing(GameState g, RestState rs)
        {
            if (g.Spells.WaterSpell == SpellTables.NoSpell) return false;
            bool priests = false;
            for (int k = 0; k < GameState.PartySize; k++)
            {
                if ((g.Party[k].Status & StatusGoneOrDead) != 0 || SpellBooks.CasterSlot(g, SpellBooks.Priest, k) < 0) continue;
                priests = true;
                rs.WaterPrayed |= Memorised(g, g.Party[k], g.Spells.WaterSpell);
            }
            return priests && !rs.WaterPrayed;
        }

        /// <summary>Whether to ask, once a rest, if it goes on without water: nobody has prayed for any, and there is none to drink.</summary>
        [PortedFrom("prophet-code2", "0x000154dc")]
        public static bool WaterGone(GameState g, RestState rs)
        {
            if (g.Spells.WaterSpell == SpellTables.NoSpell || rs.WaterPrayed || rs.ToldWater || PartyInventory.HasItem(g, g.Spells.WaterItem)) return false;
            return rs.ToldWater = true;
        }

        /// <summary>The first living priest with a cast of the spell of water left gives the party water when it lacks some; as after a cure, the prayers come back later.</summary>
        [PortedFrom("prophet-code2", "0x00015190, 0x000154dc")]
        [OriginalBug("DF-E665", "only the party's first priest was asked for water, so a second one's prayer was never used; and one cast went every ten minutes, whether anyone thirsted or not",
                     "Thomas, 23.12.2026: every priest, and only when a living member has no water", "0x00015190")]
        public static void StepWater(GameState g, RestState rs)
        {
            for (int k = 0; k < GameState.PartySize; k++)
            {
                var m = g.Party[k];
                if ((m.Status & StatusGoneOrDead) != 0 || SpellBooks.CasterSlot(g, SpellBooks.Priest, k) < 0 || !PriestCell(g, m, g.Spells.WaterSpell, out int row, out int index)) continue;
                int i = SpellBooks.At(m, row, index), left = SpellBooks.Left(m.PriestSpells[i]);
                if (SpellBooks.Memorised(m.PriestSpells[i]) == SpellBooks.NotKnown || left == 0) continue;
                if (!g.Spells.RestWater(g)) return;
                SpellBooks.SetLeft(m.PriestSpells, i, left - 1);
                if (rs.PriestReadyMinute[k] != 0) return;
                rs.PriestReadyMinute[k] = rs.Minute + CureTimerMinutes;
                rs.PriestPending++;
                return;
            }
        }

        /// <summary>
        /// The end of the ten minutes, after the effects expired: on a level with a sky a wandering monster may come (4 per
        /// cent, <see cref="Rest.WanderingMonster"/>): <see cref="Monster"/> ends the rest. The cursors of the step's later
        /// parts start again.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_step_wander")]
        public static int StepWander(GameState g, RestState rs)
        {
            if (g.Here.Data.Header.Sky != ViewLayout.NoSky && (int)((uint)(g.Random.Next() * 100) >> 15) > 0x5f && Rest.WanderingMonster(g)) return Monster;
            rs.Member = 0;
            rs.Stage = 0;
            rs.LearnPhase = LearnStart;
            return GoOn;
        }

        /// <summary>
        /// Poison and disease of the step, member by member: a poisoned member loses 1 hit point, a diseased one 3; a member
        /// who died of it leaves the counts (<see cref="Rest.CountUnlearned"/>) at the call after the damage. Returns <see cref="Damage"/> with the
        /// damage of member <see cref="RestState.Member"/> in <see cref="RestState.Damage"/> (the sequence deals it),
        /// <see cref="AskPoison"/> or <see cref="AskDisease"/> at the first poisoning or disease of the rest (the sequence
        /// asks whether to go on), <see cref="NoPrompt"/> when every member is done; each next call goes on behind the last.
        /// Whether a member is alive is decided once, before its poison.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_step_affliction")]
        [OriginalBug("DF-E721", "a member whose hit points the harm reached left the counts before the harm was dealt; one whom temporary hit points saved lived on and left them again each step, so the rest ended too early or not by itself " +
                                "(the fork's find; Menzoberranzan and Stone Prophet look after the damage)",
                     "Thomas, 23.12.2026: fixed - only a member who died leaves the counts", "src/game/party/restrule.c:168-171, :188-191")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: it draws the party strip from the state")]
        public static int StepAffliction(GameState g, RestState rs)
        {
            for (; rs.Member < GameState.PartySize; rs.Member++, rs.Stage = AfflictAlive)
            {
                var m = g.Party[rs.Member];
                if (rs.Stage == AfflictAlive)
                {
                    if (m.Status >= CombatRules.StatusDead) continue;
                    rs.Stage = AfflictHarm;
                    if ((m.Status & CombatRules.StatusPoisoned) != 0 && !System.Array.Exists(g.Combat.PoisonWards, m.HasEffect))
                    {
                        rs.Damage = MemberEffects.PoisonDamage;
                        rs.Stage = AfflictPoisonDealt;
                        return Damage;
                    }
                }
                if ((rs.Stage == AfflictPoisonDealt || rs.Stage == AfflictHarmDealt || rs.Stage == AfflictDiseaseDealt) && (m.Status & StatusGoneOrDead) != 0) DeadLeaves(g, rs, rs.Member);     // DF-E721
                if (rs.Stage == AfflictPoisonDealt)
                {
                    rs.Stage = AfflictHarm;
                    if (rs.ToldPoison == 0)
                    {
                        rs.ToldPoison = 1;
                        return AskPoison;
                    }
                }
                if (rs.Stage == AfflictHarm)
                {
                    rs.Stage = AfflictDisease;
                    int harm = HarmTo(g, rs.Member);
                    if (harm != 0)
                    {
                        rs.Damage = harm;
                        rs.Stage = AfflictHarmDealt;
                        return Damage;
                    }
                }
                if (rs.Stage == AfflictHarmDealt)
                {
                    rs.Stage = AfflictDisease;
                    if (rs.ToldHarm == 0)
                    {
                        rs.ToldHarm = 1;
                        return AskHarm;
                    }
                }
                if (rs.Stage == AfflictDisease)
                {
                    rs.Stage = AfflictDone;
                    if ((m.Status & CombatRules.StatusDiseased) != 0)
                    {
                        rs.Damage = MemberEffects.DiseaseDamage;
                        rs.Stage = AfflictDiseaseDealt;
                        return Damage;
                    }
                }
                if (rs.Stage == AfflictDiseaseDealt)
                {
                    rs.Stage = AfflictDone;
                    if (rs.ToldDisease == 0)
                    {
                        rs.ToldDisease = 1;
                        return AskDisease;
                    }
                }
            }
            rs.Member = 0;
            rs.Stage = 0;
            return NoPrompt;
        }

        /// <summary>
        /// The healing casts of the step (when the player wanted them), one cure cell at a time: every living priest caster
        /// casts from its Cure Light, Cure Serious and Cure Critical cells (Heal is asked about but never cast), and a
        /// paladin lays on hands (no timer). Returns true with <paramref name="req"/> to cast (<see cref="Rest.CastCure"/>,
        /// then <see cref="HealCured"/>), false when the casts are over.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_heal_next")]
        [OriginalBugKept("B035", "(c) Thomas, 18.12.2026: kept - Heal counts for the healing prompt but the rest never casts it", "src/game/party/restrule.c:223-225")]
        public static bool HealNext(GameState g, RestState rs, RestCureRequest req)
        {
            var t = g.Spells;
            for (; rs.Member < GameState.PartySize; rs.Member++, rs.Stage = 0)
            {
                if (rs.Stage == 0)
                {
                    if ((g.Party[rs.Member].Status & StatusGoneOrDead) != 0) continue;
                    rs.Stage = SpellBooks.CasterSlot(g, SpellBooks.Priest, rs.Member) >= 0 ? 1 : 4;
                }
                req.Caster = rs.Member;
                if (rs.Stage <= 3)
                {
                    req.Spell = rs.Stage == 1 ? t.CureLight : rs.Stage == 2 ? t.CureSerious : t.CureCritical;
                    req.TimerSlot = rs.Member;
                    req.Priest = true;
                    rs.Stage++;
                    if (!PriestCell(g, g.Party[rs.Member], req.Spell, out req.Row, out req.Index)) req.Row = -1;
                    return true;
                }
                if (rs.Stage == 4)
                {
                    rs.Stage = 5;
                    if (ItemRules.HasClass(g, rs.Member, ItemRules.ClassPaladin))
                    {
                        req.Spell = t.LayOnHands;
                        req.TimerSlot = -1;
                        req.Priest = false;
                        if (!PriestCell(g, g.Party[rs.Member], req.Spell, out req.Row, out req.Index)) req.Row = -1;
                        return true;
                    }
                }
            }
            rs.Member = 0;
            rs.Stage = 0;
            return false;
        }

        /// <summary>A priest's cure that armed its relearn timer makes the priest pending (Lay on Hands counts for nothing).</summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_heal_cured")]
        public static void HealCured(RestState rs, RestCureRequest req, int armed)
        {
            if (req.Priest) rs.PriestPending += armed;
        }

        /// <summary>
        /// The end of the step's recovery: on a full hour paladins (first class, not gone) get Lay on Hands back; on a full
        /// day each living hurt member gets 3 hit points back, twice that with the game's item for it (<see cref="SpellTables.RestHealingItem"/>) (and leaves the hurt count at the maximum).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_step_recover")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: it draws the party strip from the state")]
        public static void StepRecover(GameState g, RestState rs)
        {
            if (rs.Minute % MinutesPerHour == 0)
            {
                for (int k = 0; k < GameState.PartySize; k++)
                {
                    var m = g.Party[k];
                    if ((m.Status & ItemRules.StatusGone) == 0 && m.ClassIds[0] == ItemRules.ClassPaladin) SpellBooks.LayOnHandsAgain(g, m);
                }
            }
            if (rs.HurtCount != 0 && rs.Minute % MinutesPerDay == 0)
            {
                for (int k = 0; k < GameState.PartySize; k++)
                {
                    var m = g.Party[k];
                    if ((m.Status & StatusGoneOrDead) != 0 || m.HitPoints == m.MaxHitPoints) continue;
                    m.HitPoints += g.Spells.RestHealingItem != -1 && PartyInventory.HasItem(g, g.Spells.RestHealingItem, k) ? 6 : 3;
                    if (m.HitPoints >= m.MaxHitPoints)
                    {
                        m.HitPoints = m.MaxHitPoints;
                        Healed(rs, k);
                    }
                }
            }
        }

        /// <summary>
        /// Once the rest time is up, the spells come back, one announcement at a time: a living priest or paladin caster
        /// whose ready minute has passed gets every prayer back (each cell announced), then each living mage gets one spell
        /// use back per step, lowest spell level first, from the levels its rest since its last use allows (10 minutes a
        /// level). Returns true with <paramref name="out"/> (the member and the spell) to announce, false when the step's
        /// relearning is done.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_relearn_next")]
        public static bool RelearnNext(GameState g, RestState rs, RestLearned @out)
        {
            if (rs.LearnPhase == LearnStart)
            {
                rs.LearnPhase = rs.PriestPending != 0 ? LearnPriests : LearnMageTest;
                rs.Member = 0;
                rs.Stage = 0;
            }
            if (rs.LearnPhase == LearnPriests)
            {
                for (; rs.Member < GameState.PartySize; rs.Member++, rs.Stage = 0)
                {
                    var m = g.Party[rs.Member];
                    if (rs.Stage == 0)
                    {
                        if (!((m.Status & StatusGoneOrDead) == 0 && (m.Caster & (CasterPriest | CasterPaladin)) != 0
                              && rs.PriestReadyMinute[rs.Member] != 0 && rs.Minute > rs.PriestReadyMinute[rs.Member])) continue;
                        rs.PriestPending--;
                        rs.PriestReadyMinute[rs.Member] = 0;
                        rs.Stage = 1;
                        rs.LearnCell = 0;
                    }
                    while (rs.LearnCell < SpellTables.Levels * m.SpellsPerLevel)
                    {
                        int i = rs.LearnCell++;
                        int memorised = SpellBooks.Memorised(m.PriestSpells[i]);
                        if (memorised != SpellBooks.NotKnown && SpellBooks.Left(m.PriestSpells[i]) != memorised)
                        {
                            SpellBooks.SetLeft(m.PriestSpells, i, memorised);
                            @out.Member = rs.Member;
                            @out.Spell = g.Spells.PriestBase + i;
                            return true;
                        }
                    }
                }
                rs.LearnPhase = LearnMageTest;
            }
            if (rs.LearnPhase == LearnMageTest)
            {
                rs.LearnPhase = rs.MagePending != 0 ? LearnMages : LearnDone;
                rs.Member = 0;
            }
            if (rs.LearnPhase == LearnMages)
            {
                for (; rs.Member < GameState.PartySize; rs.Member++)
                {
                    var m = g.Party[rs.Member];
                    if (!((m.Status & StatusGoneOrDead) == 0 && (m.Caster & CasterMage) != 0)) continue;
                    int levelsReady = (rs.Minute - rs.MageLastMinute[rs.Member]) / 10;
                    for (int level = 0; level < levelsReady && level < SpellTables.Levels; level++)
                    {
                        if (!Relearned(g, level)) continue;
                        for (int k = 0; k < m.SpellsPerLevel; k++)
                        {
                            int i = SpellBooks.At(m, level, k);
                            int memorised = SpellBooks.Memorised(m.MageSpells[i]);
                            if (memorised == SpellBooks.NotKnown || SpellBooks.Left(m.MageSpells[i]) == memorised) continue;
                            SpellBooks.SetLeft(m.MageSpells, i, SpellBooks.Left(m.MageSpells[i]) + 1);
                            rs.MageLastMinute[rs.Member] = rs.Minute;
                            rs.MagePending--;
                            @out.Member = rs.Member;
                            @out.Spell = i;
                            rs.Member++;                // one use per mage and step: the next call goes on with the next member
                            return true;
                        }
                    }
                }
                rs.LearnPhase = LearnDone;
            }
            return false;
        }

        // ------------------------------------------------------------------ one cure cell

        /// <summary>
        /// The start of a cure from cell [<paramref name="row"/>][<paramref name="index"/>] of member
        /// <paramref name="caster"/>'s priest book: false when the cell is not known or has no casts left (nothing is cast).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_cure_begin")]
        public static bool CureBegin(GameState g, RestCure c, RestState rs, int caster, int row, int index, int spell, int timerSlot)
        {
            var m = g.Party[caster];
            c.Book = spell >= g.Spells.PriestBase ? m.PriestSpells : m.MageSpells;
            c.Cell = SpellBooks.At(m, row, index);
            if (SpellBooks.Memorised(c.Book[c.Cell]) == SpellBooks.NotKnown) return false;
            if (SpellBooks.Left(c.Book[c.Cell]) == 0) return false;
            c.Caster = caster;
            c.Spell = spell;
            c.TimerSlot = timerSlot;
            c.Rest = rs;
            c.Minute = rs.Minute;
            c.Armed = 0;
            c.Target = 0;
            c.Casting = 0;
            return true;
        }

        /// <summary>
        /// The next cast of the cure: on every living hurt member in turn, one cast at a time
        /// (<see cref="SpellCures.ApplyCure"/>) while the cell has casts left and the member is hurt; a member healed to the
        /// maximum leaves the hurt count. Returns true after a cast (then <see cref="CureCastDone"/>), false when the cure is over.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_cure_cast")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing (pnl->portrait_dirty) are the presentation's: it draws the party strip from the state")]
        public static bool CureCast(GameState g, RestCure c)
        {
            for (; c.Target < GameState.PartySize; c.Target++)
            {
                var m = g.Party[c.Target];
                if (c.Casting == 0)
                {
                    if ((m.Status & StatusGoneOrDead) != 0 || m.HitPoints == m.MaxHitPoints) continue;
                    c.Casting = 1;
                }
                if (SpellBooks.Left(c.Book[c.Cell]) != 0 && m.HitPoints < m.MaxHitPoints)
                {
                    SpellCures.ApplyCure(g, c.Spell, c.Target, c.Caster);
                    return true;
                }
                c.Casting = 0;
                if (m.HitPoints == m.MaxHitPoints) Healed(c.Rest, c.Target);
            }
            return false;
        }

        /// <summary>
        /// After a cast: one cast of the cell used; for every spell but Lay on Hands the caster's timer is armed once, to the
        /// rest minute + <see cref="CureTimerMinutes"/> (its prayers count as used from then on).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/restrule.c", "rest_cure_cast_done")]
        public static void CureCastDone(GameState g, RestCure c)
        {
            SpellBooks.SetLeft(c.Book, c.Cell, SpellBooks.Left(c.Book[c.Cell]) - 1);
            if (c.Spell != g.Spells.LayOnHands && c.Rest.PriestReadyMinute[c.TimerSlot] == 0)
            {
                c.Armed = 1;
                c.Rest.PriestReadyMinute[c.TimerSlot] = c.Minute + CureTimerMinutes;
            }
        }
    }
}
