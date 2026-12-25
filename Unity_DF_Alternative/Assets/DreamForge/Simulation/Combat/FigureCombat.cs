// SPDX-License-Identifier: GPL-3.0-only
// The figures' side of the fight in a game whose figures walk freely (M): when one attacks, its blow or missile, and what
// being hit and dying does to it. The attack's pictures run in FigureWalk.Step; the rolls are CombatRules'.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    public static class FigureCombat
    {
        /// <summary>The reach of an attack from afar, and of any other in step movement (16.16).</summary>
        const int RangedReach = 0xB0000, StepReach = 0x10000;
        /// <summary>A figure that attacks from afar shoots when a number below 100 is above this.</summary>
        const int HoldsFire = 70;
        const int LightningMissile = 1, FireMissile = 0;
        /// <summary>What dying takes off the flag word: turned, held, dazed, slow, paralysed.</summary>
        const int EndsWithLife = 0x4C9;
        public const int AwakeBit = 0x10000000, AiBits = 0x30000000;

        /// <summary>
        /// The attack figure <paramref name="m"/> begins now, 1 or 2; 0 none: the party must be at its height and within the
        /// attack's reach on both axes. Of two attacks the one that reaches less far comes first, of two that reach alike either.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0002fb00, 0x0002fa1c")]
        public static int Choose(GameState g, PlacedObject m, MonsterType type)
        {
            if (type.Attacks < 1 || !PartyMotion.SharesHeight(g, m.Raise, type.Height)) return 0;
            int first = Reach(g, type.Attack(1));
            if (type.Attacks < 2) return Within(g, m, first) ? 1 : 0;
            int second = Reach(g, type.Attack(2));
            if (first == second) return Within(g, m, first) ? Monsters.Below(g, 2) + 1 : 0;
            int near = first < second ? 1 : 2;
            return Within(g, m, Math.Min(first, second)) ? near : Within(g, m, Math.Max(first, second)) ? 3 - near : 0;
        }

        static int Reach(GameState g, NpcAttack attack) => (attack.Flags & g.Combat.FarFlags) != 0 ? RangedReach : NearReach(g, attack);

        /// <summary>The reach of the blow of <paramref name="attack"/>, also of one that can shoot.</summary>
        public static int NearReach(GameState g, NpcAttack attack) => g.StepMovement || (attack.Flags & g.Combat.TouchFlags) != 0 ? StepReach : 2 * attack.HalfReach;

        public static bool Within(GameState g, PlacedObject m, int reach) => Math.Abs(m.Col - g.PartyX) <= reach && Math.Abs(m.Row - g.PartyY) <= reach;

        /// <summary>
        /// Figure <paramref name="index"/> strikes, in the picture of its attack for it. From afar it only sometimes shoots
        /// its missile at the party's place. Else the party must still be at its height and in reach; the blow falls on the member
        /// its direction gives (<see cref="Target"/>), and the attack roll decides (<see cref="CombatRules.MonsterHitRoll"/>).
        /// A hit rolls the attack's dice, does what the game has for its flags (<see cref="IStoryHooks.FigureHits"/>), then the damage.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001f8b4")]
        [OriginalBug("DF-E372", "the blow landed when the party was in reach on one of the two axes only, and that of an attack with a special effect at any distance",
                     "Thomas, 22.12.2026: a blow lands only in reach on both axes", "0x0001f8b4")]
        [NotOriginal(NotOriginalKind.Addition, "session, 22.12.2026: the type's own bits for a drain of strength, paralysis, poison and disease are not read: no figure type of the game has any")]
        public static IEnumerable<Request> Blow(GameState g, int index)
        {
            var figure = g.Here.Monsters[index];
            var type = g.TypeNumbered(figure.Type);
            // The attack may have ended with this picture: FigureWalk.Step names it by the state it was in.
            var attack = type.Attack(figure.Walk.Attack);
            if (!PartyMotion.SharesHeight(g, figure.Raise, type.Height)) yield break;
            if ((attack.Flags & NpcAttack.Ranged) != 0)
            {
                int missile = (attack.Flags & NpcAttack.Lightning) != 0 ? LightningMissile : FireMissile;
                if (Monsters.Below(g, 100) <= HoldsFire) yield break;
                if ((figure.Flags & BacklashBit) != 0) yield return Request.Call(StruckByOwn(g, index, missile));
                else
                    yield return Request.Call(Missiles.Launch(g, missile,
                                                              FigureWalk.Bearing(figure.Row, figure.Col, g.PartyY, g.PartyX) % 360, Missiles.CasterFigure, figure.Row, figure.Col));
                yield break;
            }
            if (!Within(g, figure, Reach(g, attack))) yield break;
            int target = Target(g, figure, type);
            var hit = target < 0 ? MonsterHit.Miss : CombatRules.MonsterHitRoll(g, target, type, figure);
            if (hit != MonsterHit.Hit)
            {
                if (hit == MonsterHit.Stoneskin) MemberEffects.StoneskinBlow(g, target);
                if (target >= 0) g.PostMessage(string.Format(g.Phrase(g.Combat.Texts.FigureMisses), type.Name));
                if (g.Combat.MissSound >= 0) SoundQueue.Queue(g, g.WorldSoundBase + g.Combat.MissSound, SoundQueue.FullVolume, 0, 1);
                yield break;
            }
            int damage = Dice.Roll(g.Random, attack.Count, attack.Sides, attack.Add, 0);
            if (g.Story != null) damage = g.Story.FigureHits(figure, target, attack.Flags, damage);
            SoundQueue.Queue(g, type.AttackSound + g.MonsterSoundBase, SoundQueue.FullVolume, 0, 1);
            if (damage != 0)
            {
                yield return Request.Call(CombatFlow.DamageMember(g, target, damage));
                if (g.Story != null) yield return Request.Call(g.Story.BlowLanded(figure, target));
            }
            yield return Request.Call(CombatFlow.CheckAllDown(g));
        }

        /// <summary>A figure with this bit is struck by the next missile it launches itself, which takes the bit.</summary>
        public const int BacklashBit = 2;

        // The missile's dice, times nobody's multiplier.
        [PortedFrom("menzo-code2", "0x0001f850")]
        static IEnumerable<Request> StruckByOwn(GameState g, int index, int missile)
        {
            var dice = g.Combat.MissileDice[missile];
            g.Here.Monsters[index].Flags &= ~BacklashBit;
            yield return Request.Call(CombatFlow.DamageMonster(g, index, Dice.Roll(g.Random, dice.Count, dice.Sides, dice.Add, 0) * g.Combat.NobodyMultiplier, 0));
        }

        /// <summary>
        /// The member the blow of <paramref name="figure"/> falls on: by its direction against the party's one of the front
        /// row, or either (<see cref="CombatTables.TargetByDirection"/>). One it cannot attack gives way to the other of the
        /// same side, then to the other side; under the sky to the next around. -1: nobody can be attacked.
        /// </summary>
        [PortedFrom("menzo-code2", "0x0001f8b4, 0x0001f7fc")]
        [OriginalBug("DF-E375", "without sky a blow at two members who cannot be attacked was lost, but for one pair looked at too late, so the others were safe behind their dead",
                     "Thomas, 22.12.2026: the blow then falls on the other two", "0x0001f8b4")]
        [OriginalBug("DF-E377", "the two directions were added, not taken from each other, so which of the members in front was hit changed with the party's facing, and half of the sums read past the table of eight",
                     "session, confirmed by the owner, 22.12.2026: their difference, as in Strahd's Possession; which of the members in front is hit then depends on the side the figure stands on", "0x0001f8b4")]
        public static int Target(GameState g, PlacedObject figure, MonsterType type)
        {
            int target = g.Combat.TargetByDirection[(g.Facing - figure.Walk.Angle + 360) / 45 & 7];
            g.Random.Seed(g.Clock.Ticks);
            if (target >= 4) target = (target & 1) != 0 ? Monsters.Below(g, 2) : Monsters.Below(g, 2) + 1;
            target = (target + 1) % GameState.PartySize;
            bool sky = !CombatRules.NoSkyHere(g);
            for (int k = 0; k < GameState.PartySize; k++)
            {
                int member = sky ? (target + 3 * k) % GameState.PartySize : target ^ k;
                if (!CombatRules.MemberUntargetable(g, member, type) && !(g.Story?.HiddenFrom(member, figure) ?? false)) return member;
            }
            return -1;
        }

        /// <summary>Whether the party can strike <paramref name="figure"/>: not one that is away, dead or dying, nor one at another height.</summary>
        [PortedFrom("menzo-code2", "0x0001fdf0, 0x00036d34")]
        public static bool Strikeable(GameState g, PlacedObject figure) =>
            !figure.Absent && (figure.Flags & g.Combat.PeacefulBit) == 0 && (!g.Numbers.FiguresWalkFreely || !figure.Dead && figure.Walk?.State != FigureWalkState.Dying && PartyMotion.SharesHeight(g, figure.Raise, g.TypeNumbered(figure.Type).Height));

        /// <summary>The figure member <paramref name="member"/> strikes with a hand's button: the nearest in reach on its side that can be struck; -1 none.</summary>
        public static int PickTarget(GameState g, int member) => g.DrawList.PickTarget(g.Here.Monsters, member, m => Strikeable(g, m));

        /// <summary>
        /// Figure <paramref name="index"/> of the level takes <paramref name="damage"/>: standing or walking it shows that it was hit,
        /// a hostile one wakes. With hit points left its pain sound; else what it carries falls down, it begins to die
        /// (<see cref="FigureWalk.Step"/> lets it fall) and the party gets its experience.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00020534")]
        [OriginalBug("DF-E374", "a figure still falling could be hit again, and each such blow gave its experience once more", "Thomas, 22.12.2026: the dying take no more blows and count once", "0x00020534")]
        public static void Hurt(GameState g, int index, int damage)
        {
            var m = g.Here.Monsters[index];
            var type = g.TypeNumbered(m.Type);
            var w = m.Walk;
            if (m.Dead || w.State == FigureWalkState.Dying) return;
            if (w.State == 0)
            {
                w.State = FigureWalkState.Hit;
                w.Frame = m.Hp / 10 < damage ? 1 : 0;
            }
            m.Hp = (short)(m.Hp - damage);
            if (type.Hostile && (m.Flags & g.Combat.PeacefulBit) == 0) m.Flags = m.Flags & ~AiBits | AwakeBit;
            g.FiguresChanged++;
            bool quiet = g.Combat.FiguresDieInSight;
            if (m.Hp > 0)
            {
                if (!quiet) SoundQueue.Queue(g, type.HurtSound + g.MonsterSoundBase, SoundQueue.FullVolume, 0, 1);
                g.Combat.FigureHurt?.Invoke(g, index, false);
                return;
            }
            m.Flags &= ~EndsWithLife;
            g.Story?.MonsterDied(m);
            if (FigureWalk.DropCarried(g, m, false) && g.Combat.LootEvent != 0) g.PendingStoryEvent = g.Combat.LootEvent;
            if (!quiet || type.DeathSound != 0 && InSight(g, index)) SoundQueue.Queue(g, type.DeathSound == 0 ? g.WorldSoundBase : type.DeathSound + g.MonsterSoundBase, SoundQueue.FullVolume, 0, 1);
            w.State = FigureWalkState.Dying;
            w.Frame = 0;
            if ((m.Flags & g.Combat.NoExperienceBit) == 0) CombatRules.AwardXp(g, type.Xp * g.Combat.XpFactor);
            g.Combat.FigureHurt?.Invoke(g, index, true);
        }

        /// <summary>The figure was drawn in the last picture; the original asks for a size as well, but every drawn entry passes.</summary>
        [PortedFrom("prophet-code2", "0x00044258")]
        public static bool InSight(GameState g, int index) => g.DrawList.ScaleOf(SpriteKind.Monster, index) >= 0;
    }
}
