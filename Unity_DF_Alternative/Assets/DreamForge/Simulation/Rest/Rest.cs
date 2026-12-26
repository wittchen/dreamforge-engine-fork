// SPDX-License-Identifier: GPL-3.0-only
// Resting (revenloft-re src/game/party/rest.c): where the party may rest, the wandering monster that ends a rest, and the
// rest itself, a sequence that runs the steps of RestRules in the original's order, asks the player (ConfirmDialog),
// deals poison and disease, lets the casters heal and announces the spells relearned. The rest's entry is the game menu's
// "rest" (GameMenu): it runs Rest.Party with yield return Request.Call while the game clock stands, as game_menu does.
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>
    /// A place with a fixed rest rule of the game (rest_blocked's level tests): on level <see cref="Level"/>, the party's
    /// cell within the columns and rows given (bounds inclusive), resting is refused or always allowed.
    /// </summary>
    public sealed class RestPlace
    {
        public int Level, ColFrom, ColTo = int.MaxValue, RowFrom, RowTo = int.MaxValue;
        /// <summary>True: resting is always allowed here; false: always refused.</summary>
        public bool Allowed;

        public bool Holds(int level, int col, int row) => level == Level && col >= ColFrom && col <= ColTo && row >= RowFrom && row <= RowTo;
    }

    public static class Rest
    {
        /// <summary>The step of the rays that test an enclosed space, in 16.16 map units.</summary>
        const int RayStep = 0x5000;
        // A cell's map word: the wall bits, the door bit; the door state of a shut door (level_door_open_state).
        const int WallBits = 0x3f, DoorBit = 0x80, DoorShut = 0x8000;
        // The key code of Escape (KEY_ESCAPE).
        const int KeyEscape = 0x1b;

        // ------------------------------------------------------------------ where

        /// <summary>
        /// Is the party in an enclosed space? A ray from the party for each of the 360 directions (step 0x5000 by the
        /// direction's sine and cosine, as <see cref="PartyMotion.StepVector"/> steps in free movement) runs until it meets a wall or a shut door; false as soon as a ray passes
        /// a point where a hostile figure stands (<see cref="PartyMotion.PointInHostile"/>), else true.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/rest.c", "rest_area_enclosed")]
        [PortedFrom("prophet-code2", "0x00014cf0")]
        [NotOriginal(NotOriginalKind.Inferred, "a ray that leaves the map stops as at a wall: the levels are closed by walls, and the original read the bytes beyond the map")]
        [OriginalBug("DF-E45", "the rays took their step from move_step_vector, which with step movement on gives one whole-cell step per 45-degree sector: the 360 rays were eight rays stepping whole cells, " +
                               "a hostile figure off those eight lines was not met, and the quick start allowed the rest in step movement with the assassin in view (the fork's find)",
                     "Thomas, 18.12.2026: fixed - the rays always step as in free movement; move_step_vector itself is unchanged", "src/game/party/rest.c:54, src/game/party/move.c:627-643")]
        public static bool AreaEnclosed(GameState g)
        {
            var lv = g.Here.Data;
            for (int angle = 0; angle < 360; angle++)
            {
                int col = g.PartyX, row = g.PartyY;
                int dRow = FixedMath.MulTrig(RayStep, g.View.Sine[angle + 90]);     // move_step_vector's free movement (DF-E45)
                int dCol = -FixedMath.MulTrig(RayStep, g.View.Sine[angle]);
                for (int step = 0; g.Spells.RestRaySteps == 0 || step < g.Spells.RestRaySteps; step++)
                {
                    col += dCol;
                    row += dRow;
                    int x = (short)(col >> 16), y = (short)(row >> 16);
                    if (x < 0 || y < 0 || x >= lv.Width || y >= lv.Height) break;
                    int word = lv.WordAt(y * lv.Width + x);
                    if ((word & WallBits) != 0)
                    {
                        if ((word & DoorBit) == 0) break;
                        if (g.Here.Objects.DoorState(x, y) == DoorShut) break;
                    }
                    if (PartyMotion.PointInHostile(g, row, col, -1)) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// May the party not rest here? True when resting is refused. The game's fixed places come first
        /// (<see cref="SpellTables.RestPlaces"/>); an enclosed space (<see cref="AreaEnclosed"/>) allows it; otherwise it is
        /// refused when a hostile figure present in the level stands in a cell in view, or within 14 cells of the party in
        /// both axes on a cell that has been seen.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/rest.c", "rest_blocked")]
        [PortedFrom("prophet-code2", "0x00014dac")]
        [NotOriginal(NotOriginalKind.Addition, "the fixed places (level 0x1d east of column 0x41 refused, the room of level 0xb allowed) are the game's table (SpellTables.RestPlaces); " +
                                               "g_rest_enclosed, which the original sets here, is read nowhere and is not kept")]
        public static bool Blocked(GameState g)
        {
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            foreach (var p in g.Spells.RestPlaces)
                if (p.Holds(g.Level, col, row)) return !p.Allowed;
            return !AreaEnclosed(g) && EnemyNear(g);
        }

        /// <summary>Whether a hostile figure stands in a cell in view, very near, or within 14 cells on a cell that has been seen (<see cref="Blocked"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/party/rest.c", "rest_blocked")]
        public static bool EnemyNear(GameState g)
        {
            int col = g.PartyX >> 16, row = g.PartyY >> 16;
            foreach (var m in g.Here.Monsters)
            {
                if (g.Spells.RestFears != null)
                {
                    if (!g.Spells.RestFears(g, m)) continue;
                }
                else if (m.Absent || m.Dead || !g.TypeNumbered(m.Type).Hostile) continue;     // in M the dead lie where they fell
                if (Monsters.InView(g, m.Cell)) return true;
                if (System.Math.Abs((m.Row >> 16) - row) < g.Spells.RestNearCells && System.Math.Abs((m.Col >> 16) - col) < g.Spells.RestNearCells) return true;
                if (System.Math.Abs((m.Row >> 16) - row) < 0xf && System.Math.Abs((m.Col >> 16) - col) < 0xf && Seen(g, m.Cell)) return true;
            }
            return false;
        }

        /// <summary>The cell's seen-once mark (map word bit 10).</summary>
        [NotOriginal(NotOriginalKind.Addition, "a cell off the map is not seen (the original read past its map), as Monsters.InView")]
        static bool Seen(GameState g, int cell)
        {
            var lv = g.Here.Data;
            return cell >= 0 && cell < lv.Width * lv.Height && (lv.WordAt(cell) & SeenBit) != 0;
        }

        // A cell's map word: seen once (bit 10).
        const int SeenBit = 0x400;

        // ------------------------------------------------------------------ the wandering monster

        /// <summary>
        /// While resting under a sky: for each of the level's three wandering types, a figure of that type present in the
        /// level, not in view and more than 10 cells from the party in both axes, is placed next to the party: one row
        /// below, one row above, one column to the left, one to the right, each only where it can stand
        /// (<see cref="Monsters.FigureFits"/>). The first figure that fits turns aggressive (behaviour 1) and true is returned;
        /// a figure that fits nowhere goes back. False when none came.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/rest.c", "rest_wandering_monster")]
        [PortedFrom("prophet-code2", "0x00014ef0")]
        [OriginalBug("B036", "the two column attempts took the party's row as the figure's column and kept the row of the attempt above, so the figure could land anywhere on the level and the rest still ended",
                     "Thomas, 18.12.2026: fixed - the left and right attempts stand on the party's row, one column beside the party's", "src/game/party/rest.c:137-141")]
        [OriginalBug("DF-E46", "the figure moved beside the party kept its old cell index, so the tests of its cell in view read the old cell until it moved (the fork's find)",
                     "Thomas, 18.12.2026: fixed - the cell index goes with the figure", "src/game/party/rest.c:128-153")]
        [NotOriginal(NotOriginalKind.Addition, "the presentation redraws the figures (FiguresChanged) after one came")]
        public static bool WanderingMonster(GameState g)
        {
            var header = g.Here.Data.Header;
            var monsters = g.Here.Monsters;
            for (int slot = 0; slot < header.RespawnTypes.Length; slot++)
            {
                int type = header.RespawnTypes[slot];
                for (int i = 0; i < monsters.Count; i++)
                {
                    var m = monsters[i];
                    if (m.Absent || m.Dead) continue;
                    if (Monsters.InView(g, m.Cell)) continue;
                    if (m.Type != type) continue;
                    if (System.Math.Abs((short)(m.Col >> 16) - (short)(g.PartyX >> 16)) <= 10 || System.Math.Abs((short)(m.Row >> 16) - (short)(g.PartyY >> 16)) <= 10) continue;
                    int oldRow = m.Row, oldCol = m.Col;
                    if (TryBeside(g, i, g.PartyY + 0x10000, g.PartyX) || TryBeside(g, i, g.PartyY - 0x10000, g.PartyX)
                        || TryBeside(g, i, g.PartyY, g.PartyX - 0x10000) || TryBeside(g, i, g.PartyY, g.PartyX + 0x10000))
                    {
                        m.Ai = 1;
                        m.Cell = (m.Row >> 16) * g.Here.Data.Width + (m.Col >> 16);
                        g.FiguresChanged++;
                        return true;
                    }
                    m.Row = oldRow;
                    m.Col = oldCol;
                }
            }
            return false;
        }

        // Puts figure i at (row, col) when it can stand there.
        static bool TryBeside(GameState g, int i, int row, int col)
        {
            var m = g.Here.Monsters[i];
            m.Row = row;
            m.Col = col;
            return Monsters.FigureFits(g, row, col, i);
        }

        // ------------------------------------------------------------------ the counts

        /// <summary>
        /// A member died of poison or disease during a rest: what it would still have recovered leaves the
        /// counts. For a mage caster every missing use of a known spell is taken off <see cref="RestState.MagePending"/>; a
        /// priest whose prayers are pending (its ready minute set) leaves <see cref="RestState.PriestPending"/> once.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/rest.c", "rest_count_unlearned")]
        [PortedFrom("prophet-code2", "0x000150c0")]
        [OriginalBug("DF-E42", "the caster slot was tested as a truth value (slot != 0), so a member whose casting class is in its first class slot (a pure mage or cleric) left nothing, while one without the class (slot -1) counted its cells; " +
                               "a pure caster who died of poison or disease kept the rest from ending by itself (the fork's find)",
                     "Thomas, 18.12.2026: fixed - a mage caster (slot 0 or more) leaves its missing uses", "src/game/party/rest.c:170-171")]
        [OriginalBug("DF-E44", "the priest count holds one per priest, but a dying priest took one off per cell with missing casts, so a priest with two or more such cells took it below 0 and the rest did not end by itself (the fork's find)",
                     "Thomas, 18.12.2026: fixed - a dying priest whose prayers are pending leaves the count once", "src/game/party/rest.c:171, src/game/party/restrule.c:65, :71, :299")]
        public static void CountUnlearned(GameState g, int member, RestState rs)
        {
            int mageSlot = SpellBooks.CasterSlot(g, SpellBooks.Mage, member);
            var m = g.Party[member];
            for (int i = 0; i < SpellTables.Levels * m.SpellsPerLevel; i++)
            {
                int memorised = SpellBooks.Memorised(m.MageSpells[i]), left = SpellBooks.Left(m.MageSpells[i]);
                if (mageSlot >= 0 && RestRules.Relearned(g, i / m.SpellsPerLevel) && memorised != SpellBooks.NotKnown && memorised != left && left < memorised) rs.MagePending -= memorised - left;
            }
            if (rs.PriestReadyMinute[member] != 0)
            {
                rs.PriestPending--;
                rs.PriestReadyMinute[member] = 0;
            }
        }

        /// <summary>
        /// During a rest member <paramref name="req"/>'s caster casts its healing cell on every living hurt member, one cast
        /// at a time, until the cell has no casts left or the target is at full hit points (<see cref="RestRules.CureCast"/>).
        /// For every spell but Lay on Hands the caster's relearn timer is armed once, if still 0: returns 1 when it was
        /// armed, else 0 (also at once for a cell not known or without casts left).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/rest.c", "rest_cast_cure")]
        [PortedFrom("prophet-code2", "0x00015208")]
        [NotOriginal(NotOriginalKind.Placeholder, "the party panels drawn after each cast (hud_draw_party_panels) are the presentation's: it draws the party strip from the state")]
        public static int CastCure(GameState g, RestState rs, RestCureRequest req)
        {
            if (req.Row < 0) return 0;
            var cure = new RestCure();
            if (!RestRules.CureBegin(g, cure, rs, req.Caster, req.Row, req.Index, req.Spell, req.TimerSlot)) return 0;
            while (RestRules.CureCast(g, cure)) RestRules.CureCastDone(g, cure);
            return cure.Armed;
        }

        // ------------------------------------------------------------------ the rest

        /// <summary>
        /// The rest (the game menu's "rest"). Refused with a message when <see cref="Blocked"/>. Otherwise rests in steps of
        /// 10 game minutes until nothing is left to recover or Escape is pressed: once at the start, when someone is hurt
        /// and a priest with a healing spell (or a paladin) is there, the player is asked whether the casters should heal;
        /// a game whose party thirsts asks too when no priest has prayed for water, and once when none is left;
        /// per step the effects expire, a wandering monster may end the rest at once, the first poisoning and the first
        /// disease ask whether to go on (no: the rest ends), poison and disease deal their damage, the casters heal, hit
        /// points come back by the day, and once the rest time is up each spell relearned is announced. At the end the open
        /// spell panels are rebuilt (when spells were to be relearned) and the time rested is reported. The game clock's hour
        /// mark is set to the clock, so the hours rested do not run through the clock's step afterwards. The caller stops the
        /// game clock first (game_menu does), so the rest's frames add no ticks to it.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/party/rest.c", "rest_party")]
        [PortedFrom("prophet-code2", "0x000154dc")]
        [OriginalBug("B035", "(a) the answer to the healing prompt was only set when the prompt was asked, otherwise read from an uninitialised local",
                     "Thomas, 18.12.2026: fixed - not asked means no healing", "src/game/party/rest.c:222, :241")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 18.12.2026: the rest shows one frame per 10-minute step (SpellTables.RestStepTicks, the scene captured so the sky follows the hours), " +
                                               "where the original ran all steps at the machine's pace; a key pressed during the frame ends its wait, and Escape then ends the rest as Escape peeked after it does")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 18.12.2026: each spell relearned stands a short while (SpellTables.RestLearnedTicks), where the original's announcements flashed by")]
        [NotOriginal(NotOriginalKind.Placeholder, "the party panels drawn after each step (hud_draw_party_panels) are the presentation's: it draws the party strip from the state")]
        public static IEnumerable<Request> Party(GameState g)
        {
            var t = g.Spells;
            if (Blocked(g))
            {
                g.PostMessage(g.Phrase(t.RestRefused));
                MessageLine.Draw(g);
                yield break;
            }
            var rs = new RestState();
            RestRules.Begin(g, rs);
            if (RestRules.HealPromptDue(g, rs))
            {
                var answer = new Out<int>();
                yield return Request.Call(Ask(g, t.RestHealPrompt, answer));
                rs.HealWanted = answer.Value;
            }
            if (RestRules.WaterPrayerMissing(g, rs))
            {
                var goOn = new Out<int>();
                yield return Request.Call(Ask(g, t.RestNoWaterPrayed, goOn));
                if (goOn.Value == 0) yield break;
            }
            var cure = new RestCureRequest();
            var learned = new RestLearned();
            var key = new Out<int>();
            bool escape = false;
            do
            {
                if (RestRules.Finished(rs)) break;
                while (RestRules.StepTime(g, rs))
                {
                    int living = RestRules.Living(g);
                    yield return Request.Call(t.RestHour(g, rs.HourBefore));
                    RestRules.HourDone(g, rs, living);
                    if (!RestRules.WaterGone(g, rs)) continue;
                    var goOn = new Out<int>();
                    yield return Request.Call(Ask(g, t.RestWaterGone, goOn));
                    if (goOn.Value == 0)
                    {
                        GameClock.Set(g, g.Clock.GameClock);
                        yield break;
                    }
                }
                MemberEffects.ExpireEffects(g);
                if (RestRules.StepWander(g, rs) == RestRules.Monster)
                {
                    GameClock.Set(g, g.Clock.GameClock);
                    yield break;
                }
                int ask;
                while ((ask = RestRules.StepAffliction(g, rs)) != RestRules.NoPrompt)
                {
                    if (ask == RestRules.Damage)
                    {
                        yield return Request.Call(CombatFlow.DamageMember(g, rs.Member, rs.Damage));
                        continue;
                    }
                    var goOn = new Out<int>();
                    yield return Request.Call(Ask(g, ask == RestRules.AskPoison ? t.RestPoisoned : ask == RestRules.AskHarm ? t.RestHarmed : t.RestDiseased, goOn));
                    if (goOn.Value == 0)
                    {
                        GameClock.Set(g, g.Clock.GameClock);
                        yield break;
                    }
                }
                if (rs.HealWanted != 0)
                    while (RestRules.HealNext(g, rs, cure)) RestRules.HealCured(rs, cure, CastCure(g, rs, cure));
                RestRules.StepWater(g, rs);
                RestRules.StepRecover(g, rs);
                if (rs.TimeUp != 0)
                {
                    while (RestRules.RelearnNext(g, rs, learned))
                    {
                        g.PostMessage(string.Format(g.Phrase(t.RestLearned), g.Party[learned.Member].Name) + SpellBooks.Name(g, learned.Spell));
                        MessageLine.Draw(g);            // hud_msg_draw: the main loop, which draws a posted message, stands during the rest
                        yield return Request.WaitInput(InputMask.Key, t.RestLearnedTicks, key);
                        if (key.Value == KeyEscape) escape = true;
                    }
                }
                g.Scene.Capture(g);
                yield return Request.WaitInput(InputMask.Key, t.RestStepTicks, key);
                if (key.Value == KeyEscape) escape = true;
            } while (!escape && Keyboard.NextEvent(g, false) != KeyEscape);
            if (Keyboard.NextEvent(g, false) != 0) Keyboard.NextEvent(g, true);
            if (rs.AnyPending != 0)
            {
                for (int panel = 0; panel < g.SpellPanelOpen.Length; panel++) SpellPanels.Rebuild(g, panel);
            }
            g.PostMessage(rs.Minute / RestRules.MinutesPerHour != 0
                ? string.Format(g.Phrase(t.RestHours), rs.Minute / RestRules.MinutesPerHour, rs.Minute % RestRules.MinutesPerHour)
                : string.Format(g.Phrase(t.RestMinutes), rs.Minute % RestRules.MinutesPerHour));
            MessageLine.Draw(g);
            GameClock.Set(g, g.Clock.GameClock);
        }

        /// <summary>One of the rest's questions, in the font of the save and load screens' (<see cref="SaveScreenLayout.QuestionFont"/>).</summary>
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: Menzoberranzan's questions are in the light font of its other questions, where the original wrote them " +
                                               "black on dark violet, and PlayStyle.Original still does; Stone Prophet's, black on dark green, likewise")]
        static IEnumerable<Request> Ask(GameState g, string question, Out<int> answer) =>
            ConfirmDialog.Ask(g, g.Phrase(question), answer,
                              textFont: g.Style == PlayStyle.Original ? ConfirmDialog.Font : g.SaveScreen?.QuestionFont ?? ConfirmDialog.Font);
    }
}
