// SPDX-License-Identifier: GPL-3.0-only
// The sequences of combat, the UI halves of the rules in CombatRules (revenloft-re src/game/combat/combat.c): damage to a
// member and to a figure with their sounds, messages and consequences, a figure's and a member's attack, the whole party
// down and the defeat. They are sequences because a death can draw frames and wait (the defeat, a figure that rises
// again, the game's death scripts, a missile); call them with yield return Request.Call(...) (docs/architecture.md,
// "Control flow").
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class CombatFlow
    {
        /// <summary>The ticks each step of the defeat stands.</summary>
        public const int DefeatStepTicks = 0x12;
        const int FullVolume = 0xff;

        /// <summary>
        /// Member <paramref name="member"/> takes <paramref name="damage"/> points (combat_damage_member): absorbed at the
        /// game clock's time; a member who dies has its magic dispelled and the game's story of the death; when the whole
        /// party is down the defeat follows.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_damage_member")]
        public static IEnumerable<Request> DamageMember(GameState g, int member, int damage)
        {
            if (CombatRules.MemberAbsorbDamage(g, member, damage, g.Clock.GameClock))
            {
                MemberEffects.DispelMagic(g, member);
                if (g.Story != null) yield return Request.Call(g.Story.MemberDies(member));
                CombatRules.MemberDied(g, member);
            }
            if (CombatRules.PartyAllDown(g)) yield return Request.Call(Defeat(g));
        }

        /// <summary>When every member is gone, dead, paralysed or in state 0x40, the defeat follows (party_check_all_down).</summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "party_check_all_down")]
        public static IEnumerable<Request> CheckAllDown(GameState g)
        {
            if (CombatRules.PartyAllDown(g)) yield return Request.Call(Defeat(g));
        }

        /// <summary>
        /// The defeat (game_over_sequence): the last frame of the world, then the game's steps
        /// (<see cref="CombatTables.DefeatFrames"/>), each a play screen picture over the view with the view frame,
        /// standing <see cref="DefeatStepTicks"/> ticks, the music at the first; after step
        /// <see cref="CombatTables.DefeatWipeStep"/> the next picture comes at once with a sound and the wipe. Then it
        /// waits for the buttons to be released and pressed, posts <see cref="GameEventKind.Defeat"/> and never returns:
        /// the presentation goes back to the title (SimulationHost loads the game's scene anew, which begins with it).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "game_over_sequence")]
        [NotOriginal(NotOriginalKind.Placeholder, "the party panels drawn twice and the pages shown (hud_draw_party_panels, gfx_page_show_back) " +
                                                  "and the pointer hidden over the wipe (cursor_hide, cursor_show) are the presentation's")]
        [NotOriginal(NotOriginalKind.Placeholder, "the picture behind the wipe stands one step long (18 ticks): the original's wipe takes no clock ticks, only the machine's time, " +
                                                  "and the step after it follows at once")]
        [NotOriginal(NotOriginalKind.Addition, "game_exit(0xc) becomes the Defeat event and a sequence that stands for good: the presentation loads the game's scene anew, which begins with the title, " +
                                               "where the original's starter started the program again; a wipe step that is the game's last step shows no next picture (the original's table always has one)")]
        [NotOriginal(NotOriginalKind.Addition, "the last frame of the world and the picture before the wipe stand one frame of the game's main loop (GameState.FrameTicks), " +
                                               "so the presentation shows them; the original went on as fast as the machine drew")]
        public static IEnumerable<Request> Defeat(GameState g)
        {
            var t = g.Combat;
            if (t.OwnDefeat != null)
            {
                yield return Request.Call(t.OwnDefeat(g));
                yield break;
            }
            yield return Request.Call(g.Story.WorldStepAndRender());
            SoundQueue.Flush(g);                                                    // snd_sfx_flush_queue, with the frame shown
            yield return Request.Frame(g.FrameTicks);                               // gfx_present_page
            for (int step = 0; step < t.DefeatFrames.Length; step++)
            {
                Ticks.FrameMark(g);
                ViewPicture.ShowHud(g, t.DefeatPicture + t.DefeatFrames[step]);    // gfx_draw_resource_picture(4, 0x20, hud + picture + frame, 0), hud_draw_view_frame
                if (step == 0 && t.DefeatMusic >= 0) MusicPlayer.Play(g, t.DefeatMusic, MusicPlayer.LevelSong);     // snd_music_play(0x11, 1)
                if (step == t.DefeatWipeStep && step + 1 < t.DefeatFrames.Length)
                {
                    yield return Request.Frame(g.FrameTicks);                       // gfx_present_page
                    ViewPicture.ShowHud(g, t.DefeatPicture + t.DefeatFrames[step + 1]);
                    if (t.DefeatSound >= 0) SoundQueue.Play(g, g.UiSoundBase + t.DefeatSound);
                    step++;
                    g.Screen.WipeRandomRows(g.Random);
                    yield return Request.Frame(DefeatStepTicks);                    // the wipe's own time (see NotOriginal)
                }
                else yield return Request.Frame(DefeatStepTicks);                   // gfx_present_page, clock_wait_ticks(0x12, 0)
            }
            while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
            while (Mouse.PollButtons(g) == 0) yield return Request.Frame(1);
            g.Events.Post(GameEventKind.Defeat);                                    // game_exit(0xc)
            for (;;) yield return Request.Frame(DefeatStepTicks);
        }

        /// <summary>
        /// Figure <paramref name="index"/> of the level takes <paramref name="damage"/> (combat_damage_monster);
        /// <paramref name="mode"/> 1 for a thrown item or an arrow, 0 otherwise (the figure's hit reaction:
        /// <see cref="CombatRules.TakeDamage"/> with fromParty = mode 0). With hit points left its pain sound; a figure that
        /// rises again draws a frame of the world (the world standing) and the game's encounter follows; at its death the
        /// game's death scripts when it has them, the death sound, it leaves (<see cref="CombatRules.RemoveMonster"/>) and
        /// the party gets its experience.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_damage_monster")]
        [NotOriginal(NotOriginalKind.Addition, "the frame of the world before a risen figure's encounter stands one frame of the game's main loop (GameState.FrameTicks), " +
                                               "so the presentation shows it; the original went on as fast as the machine drew")]
        public static IEnumerable<Request> DamageMonster(GameState g, int index, int damage, int mode)
        {
            if (g.Numbers.FiguresWalkFreely)
            {
                FigureCombat.Hurt(g, index, damage);
                yield break;
            }
            var monster = g.Here.Monsters[index];
            var type = g.TypeOf(index);
            switch (CombatRules.TakeDamage(g, monster, type, damage, mode == 0))
            {
                case MonsterDamage.Hurt:
                    SoundQueue.Queue(g, type.HurtSound + g.MonsterSoundBase, FullVolume, 0, 1);
                    yield break;
                case MonsterDamage.Revived:
                    g.WorldActive = 0;
                    yield return Request.Call(g.Story.WorldStepAndRender());
                    yield return Request.Frame(g.FrameTicks);                       // gfx_present_page
                    g.WorldActive = 1;
                    yield return Request.Call(g.Story.Revived(monster));          // dialogue_start_encounter
                    yield break;
                case MonsterDamage.DeadWithScripts:
                    yield return Request.Call(g.Story.DeathScripts(monster));
                    break;
            }
            var record = g.TypeNumbered(monster.Type);
            SoundQueue.Queue(g, record.DeathSound != 0 ? record.DeathSound + g.WorldSoundBase : g.WorldSoundBase, FullVolume, 0, 1);
            CombatRules.RemoveMonster(g, index);
            CombatRules.AwardXp(g, type.Xp);
        }

        /// <summary>
        /// Figure <paramref name="index"/> of the level attacks the party (combat_monster_attack): out of reach nothing; a
        /// gaze slays every member that fails its saving throw; a shot launches the game's missile
        /// (<see cref="CombatTables.ShotMissile"/>) in the blow's direction; nobody to attack is the miss sound; a miss (also
        /// on Stoneskin, which takes the blow and ends with its last, <see cref="MemberEffects.StoneskinBlow"/>) its line and the miss sound. A hit: the level drain, the afflictions, the damage, the
        /// ward striking back (2d6 to the figure, the ward spent), the attack sound, then the party-down check.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "combat_monster_attack")]
        [NotOriginal(NotOriginalKind.Placeholder, "the target's portrait marked for redrawing (pnl->portrait_dirty) is the presentation's: the presentation draws the party strip from the state (PlayScreen.Compose with the game state) and decides when")]
        public static IEnumerable<Request> MonsterAttack(GameState g, int index)
        {
            var monster = g.Here.Monsters[index];
            var type = g.TypeOf(index);
            var blow = new MonsterBlow();
            switch (CombatRules.Strike(g, monster, type, blow))
            {
                case MonsterStrike.None:
                    yield break;
                case MonsterStrike.Slay:
                    for (int k = 0; k < GameState.PartySize; k++)
                        if (CombatRules.MonsterSlays(g, k, out int slain)) yield return Request.Call(DamageMember(g, k, slain));
                    SoundQueue.Queue(g, type.AttackSound + g.MonsterSoundBase, FullVolume, 0, 1);
                    yield break;
                case MonsterStrike.Shoot:
                    yield return Request.Call(Missiles.Launch(g, g.Combat.ShotMissile, blow.Angle, -1, monster.Row, monster.Col));
                    yield break;
                case MonsterStrike.Stoneskin:
                    MemberEffects.StoneskinBlow(g, blow.Target);       // DF-E22: the target's Stoneskin took the blow; the original ended it at once
                    goto case MonsterStrike.Missed;
                case MonsterStrike.Missed:
                    g.PostMessage(string.Format(g.Phrase(g.Combat.Texts.FigureMisses), g.TypeNumbered(monster.Type).Name));
                    goto case MonsterStrike.Nobody;
                case MonsterStrike.Nobody:
                    if (g.Combat.MissSound >= 0) SoundQueue.Queue(g, g.WorldSoundBase + g.Combat.MissSound, FullVolume, 0, 1);
                    yield break;
            }
            if (blow.Drain) Advancement.DrainLevel(g, blow.Target);
            CombatRules.MonsterAfflicts(g, monster, type, blow);
            if (blow.Wound) yield return Request.Call(DamageMember(g, blow.Target, blow.Damage));
            if (blow.Retaliate)
            {
                yield return Request.Call(DamageMonster(g, index, CombatRules.WardDamage(g), 0));
                CombatRules.WardSpent(g, blow.Target);
            }
            SoundQueue.Queue(g, type.AttackSound + g.MonsterSoundBase, FullVolume, 0, 1);
            yield return Request.Call(CheckAllDown(g));
        }

        /// <summary>
        /// Member <paramref name="member"/> attacks with <paramref name="weapon"/> (-1 bare-handed) in hand
        /// <paramref name="hand"/> figure <paramref name="target"/> (-1: <paramref name="pickTarget"/> picks one, the
        /// game's choice by the draw list) (party_attack): a hit plays the spell in hand's sound and deals the damage
        /// (<see cref="DamageMonster"/>); a miss posts its line when a figure was in reach and plays the miss sound. Then
        /// the hand's recovery (<see cref="CombatRules.AttackRecovery"/>) becomes its cooldown. <paramref name="hit"/> gets
        /// 1 for a hit, else 0.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/combat/combat.c", "party_attack")]
        public static IEnumerable<Request> PartyAttack(GameState g, int member, int hand, int weapon, int target, Func<int, int> pickTarget = null, Out<int> hit = null)
        {
            var blow = new MemberBlow();
            CombatRules.AttackResolve(g, member, weapon, target, blow, pickTarget, hand);
            if (blow.Hit)
            {
                if (blow.Sound != -1) SoundQueue.Queue(g, g.CombatSoundBase + blow.Sound, FullVolume, 0, g.Combat.SpellSoundRank);
                else if (g.Combat.HitSound >= 0) SoundQueue.Queue(g, g.WorldSoundBase + g.Combat.HitSound, FullVolume, 1, 2);
                yield return Request.Call(DamageMonster(g, blow.Monster, blow.Damage, 0));
            }
            else
            {
                if (blow.Monster != -1)
                    g.PostMessage(string.Format(g.Phrase(g.Combat.Texts.MemberMisses), g.Party[member].Name, g.TypeNumbered(g.Here.Monsters[blow.Monster].Type).Name));
                if (g.Combat.MissSound >= 0) SoundQueue.Queue(g, g.WorldSoundBase + g.Combat.MissSound, FullVolume, 1, g.Combat.MissSoundRank);
            }
            HandUse.SetHandCooldown(g, member, hand, CombatRules.AttackRecovery(g, member, hand, weapon, blow));
            if (hit != null) hit.Value = blow.Hit ? 1 : 0;
        }
    }
}
