// SPDX-License-Identifier: GPL-3.0-only
// The missiles in flight (revenloft-re src/game/combat/missile.c, src/game/ui/spellpanel.c missile_step): launched by
// figures, traps, items and spells, stepped by the world step, hitting the party and the figures. GameState.Missiles
// holds them; launching, removing and the level entry keep GameState.MissileCount equal to its count. What hurts is a
// sequence: damage to the party can end the game, damage to a figure can draw frames (CombatFlow).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>The dice of a missile type (struct missile_dice): count d sides, plus add per die, times the caster's multiplier when <see cref="Multiply"/>.</summary>
    public readonly struct MissileDie
    {
        public readonly int Count, Sides, Add;
        public readonly bool Multiply;

        public MissileDie(int count, int sides, int add, bool multiply)
        {
            Count = count;
            Sides = sides;
            Add = add;
            Multiply = multiply;
        }
    }

    public static class Missiles
    {
        /// <summary>At most this many missiles fly at once (MISSILE_MAX).</summary>
        public const int Max = 150;
        /// <summary>The caster of a trap's or a figure's missile (the trigger scripts' owner 4), and of nobody's (-1, kept as 7 in the 3-bit field).</summary>
        public const int CasterTrap = 4, CasterNobody = 7;
        /// <summary>The caster of a figure's missile in M; it counts as nobody's.</summary>
        public const int CasterFigure = 5;
        /// <summary>How far a missile flies in a step (16.16): 0.75 cell.</summary>
        public const int StepDistance = 0xC000;
        /// <summary>A missile hurts the party within this distance on both axes (PARTY_HIT_RADIUS).</summary>
        public const int PartyHitRadius = 0x8FA0;
        /// <summary>Half of a picture direction's 45 degrees (ANGLE_HALF_SECTOR), so the picture's direction is the nearest.</summary>
        const int HalfSector = 0x16;
        /// <summary>A missile is heard from this many cells on both axes.</summary>
        const int HearingCells = 10;
        /// <summary>The effect timers missile_launch clears for a member caster: Invisibility and Invisibility to Undead.</summary>
        const int InvisibleTimer = 5;

        /// <summary>
        /// Launches a missile of type <paramref name="type"/> from (<paramref name="row"/>, <paramref name="col"/>), 16.16,
        /// heading <paramref name="angle"/> degrees, by <paramref name="caster"/> (0 to 3 a member, 4 a trap or figure, -1
        /// nobody). Casting breaks Invisibility; the missile takes the next of <see cref="Max"/> records (none when all are
        /// taken), the timed type gets its life in frames; its sound plays when a member cast it, its cell is in view or it
        /// starts within 10 cells of the party. A missile other than the timed type steps on until it is clear of the party;
        /// one that hit something on the way draws one frame with the clock and the world stopped. A member caster loses
        /// Invisibility and Invisibility to Undead. A spell's missile whose life ends by the clock gets <paramref name="life"/>
        /// game ticks (-1: the table's), and <paramref name="raise"/> lifts it. In M (<see cref="CombatTables.MissilesClearFigures"/>) a figure's or a
        /// trap's steps on until it is clear of the figures, hurting only the party on its way.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/missile.c", "missile_launch")]
        [PortedFrom("menzo-code2", "0x000385ec")]
        [OriginalBug("DF-E376", "Menzoberranzan left one figure out as it brought a missile clear of the figures, not the shooter but always the sixth of the level, whose own missile could hit it; " +
                                "a thrown item (0x00033d98) likewise passed by the figure whose number in the list was its own",
                     "Thomas, 22.12.2026: a missile is brought clear of every figure and meets every one, and so does a thrown item", "0x000385ec, 0x00033d98")]
        [OriginalBug("B450", "the audibility compared the raw 16.16 distances with 10, so a missile of a trap or figure out of view was heard only when it started within 10/65536 of the party",
                     "within 10 cells on both axes, as missile_play_sound counts", "src/game/combat/missile.c:58")]
        [OriginalBug("DF-E13", "found in the fork's port, not in revenloft-re's list: a trap's missile (caster 4) broke Invisibility to Undead of a fifth member, a record behind the party's four, " +
                               "testing and writing the bytes there", "a caster that is not a member is nobody: only the party's Invisibility breaks, as for -1 (B1103); forced, since C# cannot write past the party, and open for Thomas whether a trap's missile should do more", "src/game/combat/missile.c:43")]
        [NotOriginal(NotOriginalKind.Addition, "a missile type the sound table does not hold plays no launch sound; the original read past its table")]
        [NotOriginal(NotOriginalKind.Placeholder, "the member caster's portrait marked for redrawing (portrait_dirty) is the presentation's; the view frame's pieces (hud_draw_view_frame) stand in the screen layers")]
        [NotOriginal(NotOriginalKind.Addition, "the frame drawn after a hit on the way stands one frame of the game's main loop (GameState.FrameTicks), " +
                                               "so the presentation shows it; the original went on as fast as the machine drew")]
        public static IEnumerable<Request> Launch(GameState g, int type, int angle, int caster, int row, int col, int life = -1, int raise = 0, bool strikesAtOnce = false)
        {
            if (g.Numbers.MissileLaunch != null)
            {
                yield return Request.Call(g.Numbers.MissileLaunch(g, type, angle, caster, row, col, life));
                yield break;
            }
            var t = g.Combat;
            bool member = caster >= 0 && caster < GameState.PartySize;
            if (member || !t.MissilesClearFigures) CombatRules.BreakInvisibility(g, member ? caster : -1);
            if (g.Missiles.Count >= Max) yield break;
            var m = new PlacedObject
            {
                Row = row,
                Col = col,
                Direction = angle,
                Cell = unchecked((ushort)((row >> 16) * g.Here.Data.Width + (col >> 16))),
                Type = type,
                Timer = 0,
                Raise = (member ? g.PartyHeight - g.Numbers.HeightOnFloor : 0) - (member && Array.IndexOf(t.MissilesNotSunk, type) >= 0 ? 0 : t.MissileSinks) + raise,
            };
            m.Frame = 0;
            m.Flying = false;
            m.Owner = caster;
            if (type == t.ReturningMissile) m.Top = 1;      // on its way out
            if (t.ClockedMissiles != null) m.Count = Array.IndexOf(t.ClockedMissiles, type) >= 0 ? g.Clock.GameClock + (life >= 0 ? life : t.TimedMissileLife) : 0;
            else if (type == t.TimedMissile) m.Count = (int)(unchecked((uint)g.Random.Next() * (uint)t.TimedMissileSpread) >> 15) + t.TimedMissileLife;
            g.Missiles.Add(m);
            g.MissileCount = g.Missiles.Count;
            m.State = 0;
            if (member || Monsters.InView(g, m.Cell)
                || (Math.Abs((m.Row >> 16) - (g.PartyY >> 16)) < HearingCells && Math.Abs((m.Col >> 16) - (g.PartyX >> 16)) < HearingCells))
            {
                if (type >= 0 && type < t.MissileSounds.Length)
                    SoundQueue.Queue(g, g.CombatSoundBase + t.MissileSounds[type], SoundQueue.FullVolume, 0, 1);    // snd_sfx_queue(sound, 0xff, 0, 1)
            }
            angle += HalfSector;
            if (angle >= 360) angle -= 360;
            if (angle < 0) angle += 360;
            m.Face = 8 - angle / 45;
            bool placed = type == t.TimedMissile || Array.IndexOf(t.MissilesPlaced, type) >= 0;
            if (strikesAtOnce) yield return Request.Call(HitMonsters(g, m, true, new Out<int>()));
            else if (!placed && !member && t.MissilesClearFigures)
            {
                while (PartyMotion.HitsMonster(g, m.Row, m.Col, PartyMotion.MoverMissile))
                {
                    yield return Request.Call(Step(g, m, true, false));
                    if (m.State != 0) break;
                }
            }
            else if (!placed)
            {
                while (PartyMotion.PointNearParty(g, m.Row, m.Col))
                {
                    yield return Request.Call(Step(g, m, false));
                    if (m.State != 0) break;
                }
            }
            if (m.State != 0 && (member || !t.MissilesClearFigures))
            {
                Ticks.Push(g, 0);
                int worldActive = g.WorldActive;
                g.WorldActive = 0;
                if (g.Story != null) yield return Request.Call(g.Story.WorldStepAndRender());
                yield return Request.Frame(g.FrameTicks);      // hud_draw_view_frame, gfx_present_page
                g.WorldActive = worldActive;
                Ticks.Pop(g);
            }
            if (member)
            {
                var c = g.Party[caster];
                c.EffectTimer[InvisibleTimer] = 0;
                c.Effects &= ~CombatRules.EffectInvisible;
                if (!t.MissilesClearFigures)
                {
                    c.EffectTimer[CombatRules.InvisibleToUndeadTimer] = 0;
                    c.Effects &= ~CombatRules.EffectInvisibleToUndead;
                }
            }
            if (m.State != 0 && t.MissilesClearFigures) RemoveRecord(g, m, 0);
        }

        /// <summary>Takes missile <paramref name="index"/> out of the list; an index past the list is the original's fatal error.</summary>
        [PortedFrom("revenloft-re", "src/game/combat/missile.c", "missile_remove")]
        public static void Remove(GameState g, int index)
        {
            if (index >= g.Missiles.Count) throw new InvalidOperationException("missile unload error");      // sys_fatal(g_missile_unload_error)
            g.Missiles.RemoveAt(index);
            g.MissileCount = g.Missiles.Count;
        }

        /// <summary>
        /// Missile <paramref name="missile"/> moves 0.75 cell along its direction (a cell in step mode). Where a missile cannot
        /// be it ends: from the world step (<paramref name="hitsParty"/>) it first hurts the party; it hits the figures there
        /// (state 1 when it overlapped one, always from the world step; the piercing one, M, flies on through them) unless it
        /// is just being brought clear of them (<paramref name="hitsFigures"/>), and its impact sound plays.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/ui/spellpanel.c", "missile_step")]
        [PortedFrom("menzo-code2", "0x00038290")]
        [OriginalBug("DF-E451", "thrown slantwise the returning hand was still over the party after its first step, was taken for one on its way back and struck nobody",
                     "session, confirmed by Thomas, 23.12.2026, after Thomas' rule that no spell is spent for nothing: only a figure or the end of its way turns it", "0x00038290")]
        public static IEnumerable<Request> Step(GameState g, PlacedObject missile, bool hitsParty, bool hitsFigures = true)
        {
            var t = g.Combat;
            PartyMotion.StepVector(g, StepDistance, missile.Direction, out int dCol, out int dRow);
            missile.Row += dRow;
            short rowOffset = unchecked((short)((missile.Row >> 16) * g.Here.Data.Width));
            missile.Col += dCol;
            missile.Cell = unchecked((ushort)(rowOffset + (short)(missile.Col >> 16)));
            if (FloorItems.MissileFits(g, missile.Row, missile.Col)) yield break;
            bool returns = missile.Type == t.ReturningMissile;
            if (returns && hitsParty && missile.Top == 0)
            {
                missile.State = 1;
                BackInHand(g, missile.Owner);
                yield break;
            }
            if (hitsParty && !returns) yield return Request.Call(HitParty(g, missile, true));
            var none = new Out<int> { Value = 1 };
            if (hitsFigures) yield return Request.Call(HitMonsters(g, missile, true, none));
            bool hit = none.Value == 0;
            missile.State = hit && missile.Type == t.PiercingMissile ? 0 : hit || hitsParty ? 1 : 0;
            PlaySound(g, missile);
            if (missile.Top == 0 || !hit && !hitsParty) yield break;
            missile.Top = 0;
            if (missile.State == 0) yield break;
            missile.State = 0;
            missile.Direction = (missile.Direction + 180) % 360;
            missile.Face = (missile.Face + 4) & 7;
        }

        /// <summary>The hand that threw the returning missile has it back: it is ready again a little later.</summary>
        [PortedFrom("menzo-code2", "0x00038290, 0x0002d5c8")]
        [OriginalBug("DF-E434", "the hand's busy time was set to the moment 0x5a of the game's clock instead of that many ticks from now, long past, so the next throw went at once",
                     "session, confirmed by Thomas, 23.12.2026: the hand rests 0x5a ticks from the return on", "0x00038290")]
        public static void BackInHand(GameState g, int member)
        {
            const int rest = 0x5a;
            if (member < 0 || member >= GameState.PartySize) return;
            var c = g.Party[member];
            for (int hand = 0; hand < 2; hand++)
                if (c.Items[PartyInventory.SlotHand0 + hand] == g.Combat.ReturningMissileItem && c.HandCooldown[hand] == int.MaxValue) c.HandCooldown[hand] = g.Clock.GameClock + rest;
        }

        /// <summary>
        /// Missile or thrown item <paramref name="missile"/> against the present hostile figures whose square (their type's
        /// radius) holds it. A spell or arrow (<paramref name="isSpell"/>): a figure whose immunity covers the missile type's
        /// kind is spared, any other takes the type's dice, times the caster's multiplier when the dice say so (the trap
        /// multiplier for a trap, nobody's for nobody, a member's mage level, 1 without a mage class). A thrown item (its
        /// type is the item): the bursting item does its dice and, unless the figure is immune to it, the bursting damage
        /// and ends its flight; another throwable item with damage dice does its dice plus its enchantment, the undead bane
        /// slays an undead figure and ends its flight. <paramref name="result"/> gets 0 as soon as a figure's square held it, else 1.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/missile.c", "missile_hit_monsters")]
        [PortedFrom("menzo-code2", "0x00019980")]
        [OriginalBug("B043", "the multiplier of a member caster without a mage class stayed unset (a leftover value)", "the multiplier is 1", "src/game/combat/missile.c:119-125")]
        [OriginalBug("B221", "the unset multiplier of B043, pinned: the original's value is whatever the register held, which C# cannot keep", "the multiplier is 1", "src/game/combat/missile.c:119-125")]
        [OriginalBug("DF-E10", "found in the fork, not in revenloft-re's list: nobody's missile (caster -1, kept as 7) read the mage level of a member 7 behind the party's four, " +
                               "so a figure hit by it took a random multiple", "nobody's missile has the multiplier missile_hit_party gives it (CombatTables.NobodyMultiplier)", "src/game/combat/missile.c:119-125")]
        [NotOriginal(NotOriginalKind.Addition, "a missile type the dice table does not hold hurts no figure; the original read past its table. Owners 5 (a figure, M) and 6, which nothing launches, count as nobody")]
        public static IEnumerable<Request> HitMonsters(GameState g, PlacedObject missile, bool isSpell, Out<int> result)
        {
            var t = g.Combat;
            result.Value = 1;
            var dice = default(MissileDie);
            bool hasDice = false;
            int levelMult = 1;
            if (isSpell)
            {
                hasDice = missile.Type >= 0 && missile.Type < t.MissileDice.Length;
                if (hasDice) dice = t.MissileDice[missile.Type];
                hasDice = dice.Count != 0;
                int caster = missile.Owner;
                if (caster == CasterTrap) levelMult = t.TrapMultiplierOnFigures != 0 ? t.TrapMultiplierOnFigures : t.TrapMultiplier;
                else if (caster > CasterTrap) levelMult = t.NobodyMultiplierOnFigures != 0 ? t.NobodyMultiplierOnFigures : t.NobodyMultiplier;
                else if (caster < GameState.PartySize) levelMult = MageLevel(g, caster);
            }
            var monsters = g.Here.Monsters;
            for (int i = 0; i < monsters.Count; i++)
            {
                var mon = monsters[i];
                if (mon.Absent || mon.Dead || mon.Walk?.State == FigureWalkState.Dying) continue;
                var type = g.TypeNumbered(mon.Type);
                if (!type.Hostile || (mon.Flags & t.PeacefulBit) != 0) continue;        // the story's hostile types only
                if (!InSquare(missile.Row, missile.Col, mon.Row, mon.Col, type.Radius)) continue;
                if (isSpell)
                {
                    int mask = missile.Type >= 0 && missile.Type < t.MissileImmunities.Length ? t.MissileImmunities[missile.Type] : 0;
                    bool affected = (Immunity(g, type) & mask) == 0;
                    bool hurts = affected && hasDice;
                    int amount = hurts ? Dice.Roll(g.Random, dice.Count, dice.Sides, dice.Add, 0) : 0;
                    if (dice.Multiply) amount *= levelMult;
                    if (t.MissileOnFigure != null)
                    {
                        amount = t.MissileOnFigure(g, missile.Type, mon, type, amount);
                        hurts |= amount != 0;
                    }
                    if (hurts) yield return Request.Call(CombatFlow.DamageMonster(g, i, amount, 0));
                    result.Value = 0;
                }
                else
                {
                    var item = g.ItemTypes?[missile.Type];
                    result.Value = 0;
                    int own = t.ItemOnFigure?.Invoke(g, missile, i) ?? -1;
                    if (own >= 0)
                    {
                        if (own > 0) yield return Request.Call(CombatFlow.DamageMonster(g, i, own, 1));
                    }
                    else if (missile.Type == t.BurstingItem)
                    {
                        int amount = Dice.Roll(g.Random, item?.DamageDice ?? 0, item?.DamageSides ?? 0, item?.DamageAdd ?? 0, 0);
                        yield return Request.Call(CombatFlow.DamageMonster(g, i, amount, 1));
                        if ((Immunity(g, type) & t.BurstingImmunity) == 0) yield return Request.Call(CombatFlow.DamageMonster(g, i, t.BurstingDamage, 0));
                        missile.Top = 1;
                    }
                    else if (ItemRules.IsThrowable(g, missile.Type) && item != null && ItemDice(g, missile.Type, item) is var hit && hit.Count != 0)
                    {
                        int amount = Dice.Roll(g.Random, hit.Count, hit.Sides, hit.Add, item.Enchantment);
                        if (t.ThrownMeetsImmunity) amount = CombatRules.ApplyResistance(g, amount, type, missile.Type);
                        amount += t.ThrowersBonus?.Invoke(g, missile) ?? 0;
                        if (missile.Type == t.UndeadBaneItem && type.IsUndead)
                        {
                            missile.Top = 1;
                            amount = mon.Hp;
                        }
                        yield return Request.Call(CombatFlow.DamageMonster(g, i, amount, 1));
                    }
                }
            }
        }

        /// <summary>The damage dice of <paramref name="item"/> in flight: its own, for one without any the game's <see cref="CombatTables.MissingDice"/> or, an arrow, <see cref="CombatTables.ArrowDice"/>, but not in <see cref="PlayStyle.Original"/>.</summary>
        [OriginalBug("DF-E739", "the fork's find, from players' reports: the item file of Strahd's Possession gives its three arrows (57, 88, 292) no damage dice, and an item without dice does a figure " +
                                "nothing, so a bow never hurt anybody and the arrow of slay undead slew nobody",
                     "Thomas, 25.12.2026: fixed, but not in PlayStyle.Original: 1d6 and the arrow's enchantment, as the arrows of the other two games; the arrow of slay undead slays the undead",
                     "OBJECTS.DAT; src/game/combat/missile.c, missile_hit_monsters")]
        [OriginalBug("DF-E745", "the fork's find: the item file of Menzoberranzan gives its crossbow bolt (23), its sling stone (92) and its magical stone (93) no damage dice, nor Stone Prophet's its crossbow bolt (10), so they did a figure nothing",
                     "Thomas, 26.12.2026: fixed, but not in PlayStyle.Original: 1d6 for the bolts, 1d4 and 1d4+1 for the stones, after the like items of the three games", "OBJECTS.DAT; 0x00019d70")]
        static MissileDie ItemDice(GameState g, int type, ItemType item)
        {
            if (item.DamageDice != 0 || g.Style == PlayStyle.Original) return new MissileDie(item.DamageDice, item.DamageSides, item.DamageAdd, false);
            foreach (var (missing, dice) in g.Combat.MissingDice)
                if (missing == type) return dice;
            return item.Kind == ItemClass.Arrow ? g.Combat.ArrowDice : default;
        }

        /// <summary>
        /// Missile or thrown item <paramref name="missile"/> against the party: nothing unless it is within
        /// <see cref="PartyHitRadius"/> of the party on both axes. A spell hurts every member who can act and whom the game
        /// does not spare: the type's dice, times the caster's multiplier when the dice say so; a member warded against the
        /// type rolls a die of two sides less, always times the multiplier, and saves with +2; a saved throw halves it. A
        /// thrown item hurts each such member for its damage dice (1d2 without) and ends its flight; the game's harmless
        /// items end their flight at once without harm.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/missile.c", "missile_hit_party")]
        [PortedFrom("menzo-code2", "0x00019d70")]
        [OriginalBug("B043", "the multiplier of a member caster without a mage class stayed unset (a leftover value)", "the multiplier is 1", "src/game/combat/missile.c:199-203")]
        [OriginalBug("B221", "the unset multiplier of B043, pinned: the original's value is whatever the register held, which C# cannot keep", "the multiplier is 1", "src/game/combat/missile.c:195-203")]
        [NotOriginal(NotOriginalKind.Addition, "a missile type the dice table does not hold hurts nobody; the original read past its table. Owners 5 (a figure, M) and 6, which nothing launches, count as nobody")]
        public static IEnumerable<Request> HitParty(GameState g, PlacedObject missile, bool isSpell)
        {
            var t = g.Combat;
            var dice = default(MissileDie);
            int levelMult = 1;
            if (isSpell)
            {
                if (missile.Type < 0 || missile.Type >= t.MissileDice.Length) yield break;
                dice = t.MissileDice[missile.Type];
                if (dice.Count == 0) yield break;
                int owner = missile.Owner;
                if (owner == CasterTrap) levelMult = t.TrapMultiplier;
                else if (owner > CasterTrap) levelMult = t.NobodyMultiplier;
                else if (owner < GameState.PartySize) levelMult = MageLevel(g, owner);
            }
            else if (Array.IndexOf(t.HarmlessMissileItems, missile.Type) >= 0)
            {
                missile.Flying = false;
                yield break;
            }
            if (!InSquare(missile.Row, missile.Col, g.PartyY, g.PartyX, PartyHitRadius)) yield break;
            for (int member = 0; member < GameState.PartySize; member++)
            {
                var c = g.Party[member];
                if ((c.Status & CombatRules.StatusCannotAct) != 0) continue;
                if (g.Story != null && g.Story.MissileSpares(member)) continue;
                if (isSpell)
                {
                    int saveBonus = 0;
                    int damage = Dice.Roll(g.Random, dice.Count, dice.Sides, dice.Add, 0);
                    if (dice.Multiply) damage = levelMult * damage;
                    if (g.Story != null && g.Story.MissileWarded(member, missile.Type))
                    {
                        damage = levelMult * Dice.Roll(g.Random, dice.Count, dice.Sides - 2, dice.Add, 0);
                        saveBonus = 2;
                    }
                    if (CombatRules.SavingThrowSpell(g, member, saveBonus)) damage /= 2;
                    if (damage != 0) yield return Request.Call(CombatFlow.DamageMember(g, member, damage));
                }
                else
                {
                    var item = g.ItemTypes?[missile.Type];
                    var hit = item != null ? ItemDice(g, missile.Type, item) : default;
                    int damage = hit.Count != 0
                        ? Dice.Roll(g.Random, hit.Count, hit.Sides, hit.Add, 0)
                        : Dice.Roll(g.Random, 1, 2, 0, 0);
                    yield return Request.Call(CombatFlow.DamageMember(g, member, damage));
                    missile.Flying = false;
                }
            }
        }

        /// <summary>
        /// The impact sound of <paramref name="missile"/>'s type (some types are silent), from the combat sounds; silent for
        /// a missile of a trap, a figure or nobody in a cell out of view and 10 or more cells away on either axis.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/missile.c", "missile_play_sound")]
        public static void PlaySound(GameState g, PlacedObject missile)
        {
            var t = g.Combat;
            int dy = Math.Abs((missile.Row >> 16) - (g.PartyY >> 16));
            int dx = Math.Abs((missile.Col >> 16) - (g.PartyX >> 16));
            int sound = missile.Type >= 0 && missile.Type < t.MissileImpactSounds.Length ? t.MissileImpactSounds[missile.Type] : -1;
            if (missile.Owner >= CasterTrap && !Monsters.InView(g, missile.Cell) && (dy >= HearingCells || dx >= HearingCells)) return;
            if (sound != -1) SoundQueue.Queue(g, g.CombatSoundBase + sound, SoundQueue.FullVolume, 1, 1);      // snd_sfx_queue(sound, 0xff, 1, 1)
        }

        /// <summary>
        /// The missiles' part of a world step: while the world is active a flying missile (a type below the standing ones)
        /// steps and hurts what it meets, and one that is done leaves the list; a standing missile hits the party and the
        /// figures while its place is blocked (the timed type only in its frame 0), the timed type leaves when its life is
        /// up; a standing missile takes its next frame also while the world stands. A game may move them its own way
        /// (<see cref="WorldNumbers.MissileStep"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/monster/monster.c", "world_step")]
        [PortedFrom("menzo-code2", "0x00038438")]
        [NotOriginal(NotOriginalKind.Addition, "a missile that is done leaves the list by its own record, wherever it now is (the original removed the record at its index, " +
                                               "which a nested world step during a hit could have moved); a missile type without frames keeps its frame (the original divides by 0)")]
        public static IEnumerable<Request> WorldStep(GameState g)
        {
            var t = g.Combat;
            var list = g.Missiles;
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                if (g.Numbers.MissileStep != null)
                {
                    var done = new Out<bool>();
                    yield return Request.Call(g.Numbers.MissileStep(g, m, done));
                    if (done.Value) i = RemoveRecord(g, m, i);
                    continue;
                }
                int frames = m.Type >= 0 && m.Type < g.MissileTypes.Length ? g.MissileTypes[m.Type].Frames : 0;
                if (t.FlyingMissiles != null ? Array.IndexOf(t.FlyingMissiles, m.Type) >= 0 : m.Type < t.FirstStandingMissile)
                {
                    if (g.WorldActive != 0) yield return Request.Call(Step(g, m, true));
                    if (g.WorldActive != 0 && m.State != 0)
                    {
                        i = RemoveRecord(g, m, i);
                        continue;
                    }
                    if (t.FlyingMissiles == null) continue;    // S's fly with one picture
                    if (g.WorldActive != 0 && Expired(g, m))
                    {
                        i = RemoveRecord(g, m, i);
                        continue;
                    }
                }
                else if (g.WorldActive != 0)
                {
                    if (!FloorItems.MissileFits(g, m.Row, m.Col) && (m.Type != t.TimedMissile || m.Frame == 0))
                    {
                        yield return Request.Call(HitParty(g, m, true));
                        yield return Request.Call(HitMonsters(g, m, true, new Out<int>()));
                    }
                    if (t.ClockedMissiles != null)
                    {
                        if (Expired(g, m))
                        {
                            i = RemoveRecord(g, m, i);
                            continue;
                        }
                    }
                    else if (m.Type == t.TimedMissile)
                    {
                        if (m.Count == 0)
                        {
                            i = RemoveRecord(g, m, i);
                            continue;
                        }
                        m.Count--;
                    }
                }
                if (frames != 0) m.Frame = (m.Frame + 1) % frames;
            }
        }

        // A missile whose life the clock counts has passed its end.
        static bool Expired(GameState g, PlacedObject m) =>
            g.Combat.ClockedMissiles != null && Array.IndexOf(g.Combat.ClockedMissiles, m.Type) >= 0 && m.Count < g.Clock.GameClock;

        // The missile's own record leaves the list; the loop goes on with the record after it.
        public static int RemoveRecord(GameState g, PlacedObject m, int i)
        {
            int at = g.Missiles.IndexOf(m);
            // Not reached as long as the world steps nested in a hit run with the world stopped (a launch's frame, a figure
            // rising again) or never come back (the defeat). One with the world running could come only from the game's
            // death scripts (a trigger script's story operation that draws a world step, as a game's story operation may); should a
            // level's scripts do that, the record after this one must be remembered before the step, since the list has
            // moved on and i would skip one.
            if (at < 0) return i;
            Remove(g, at);
            return at - 1;
        }

        // A member's mage level: the level of the last of its class slots that holds the mage class; 1 without one (B043, B221).
        public static int MageLevel(GameState g, int member)
        {
            var c = g.Party[member];
            int mult = 1;
            for (int k = 0; k < 3; k++)
                if (c.ClassIds[k] == ItemRules.ClassMage) mult = c.Levels[k];
            return mult;
        }

        // The figure type's immunity bits as missile.c reads them: the dword at +0x32 (MonsterType.Immunity is the one at +0x31); M's lie in its resistance.
        static int Immunity(GameState g, MonsterType type) => g.Combat.MissileImmunityInResistance ? type.Resistance >> 8 : (int)(((uint)type.Immunity >> 8) | ((uint)type.Flags << 24));

        // The original's box test: the bounds and the point compared as unsigned numbers.
        public static bool InSquare(int row, int col, int centreRow, int centreCol, int half)
        {
            unchecked
            {
                uint colLo = (uint)centreCol - (uint)half, colHi = (uint)centreCol + (uint)half;
                uint rowLo = (uint)centreRow - (uint)half, rowHi = (uint)centreRow + (uint)half;
                return (uint)col >= colLo && (uint)col <= colHi && (uint)row >= rowLo && (uint)row <= rowHi;
            }
        }
    }
}
