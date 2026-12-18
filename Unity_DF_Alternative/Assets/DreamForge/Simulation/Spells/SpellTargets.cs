// SPDX-License-Identifier: GPL-3.0-only
// The target choice of a cast (revenloft-re src/game/spells/cast.c, target.c): the direction or view column the player
// clicks, the hostile figure clicked (Thomas, 18.12.2026, W4: "Unity wie beim Angriff": the presentation's hit under the
// click, as WorldClicks.Sprites takes it, with the original's rules for the figure), the member whose portrait is clicked,
// and the spell panels hidden meanwhile. Sequences: they wait for the player's clicks while clock and world stand.
// Coordinates are the original's: the row (its x), then the column (its y).
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    public static class SpellTargets
    {
        /// <summary>The Escape key's code.</summary>
        public const int KeyEscape = 0x1b;

        /// <summary>
        /// Asks for a direction: with step movement off the message line asks where to cast and the sequence waits for a
        /// click in the view (<see cref="SpellRules.DirectionOfClick"/>: mode 1 a bearing in degrees, mode 0 the view
        /// column); with step movement on nothing is asked (<see cref="SpellRules.DirectionDefault"/>).
        /// <paramref name="direction"/> gets it.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_pick_direction")]
        [NotOriginal(NotOriginalKind.Placeholder, "the shown page (gfx_page_show_back) is the presentation's: it shows the message line from the state")]
        public static IEnumerable<Request> PickDirection(GameState g, int mode, Out<int> direction)
        {
            int bearing;
            if (!g.StepMovement)
            {
                g.PostMessage(g.Spells.CastWhere);
                MessageLine.Draw(g);
                do
                {
                    while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                    while (Mouse.PollButtons(g) == 0) yield return Request.Frame(1);
                    bearing = SpellRules.DirectionOfClick(g, mode, g.Input.PointerRow, g.Input.PointerCol);
                } while (bearing == -1);
                MessageLine.Expire(g);
                WorldClicks.Flush(g);
            }
            else bearing = SpellRules.DirectionDefault(g, mode);
            direction.Value = bearing;
        }

        /// <summary>
        /// The hostile figure a click at screen row <paramref name="row"/>, column <paramref name="col"/> picks: -1 when the
        /// click lies outside the view (the game's view click area, CLICK_AREA_*; none without controls), else the figure under
        /// it (<see cref="MonsterAtPoint"/>).
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/target.c", "spell_monster_at_click")]
        public static int MonsterAtClick(GameState g, int row, int col, int sightKind, int sightIndex)
        {
            if (!SpellRules.ViewArea(g, out var view) || !view.Contains(col, row)) return -1;
            return MonsterAtPoint(g, row, col - view.X, sightKind, sightIndex);
        }

        /// <summary>
        /// The figure under a point of the view: the figure the presentation's hit names (<paramref name="sightKind"/>
        /// <see cref="WorldClicks.SightFigure"/>, number <paramref name="sightIndex"/>) when the last frame's draw list shows
        /// it and its type is hostile; else -1.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_monster_at_point")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 18.12.2026 (W4, Unity as for the attack): the presentation's hit under the click names the figure instead of the " +
                                               "draw list's screen boxes searched from the nearest down; the original's rules stay: a figure of the list (a box from scale 0 on) and a hostile type")]
        public static int MonsterAtPoint(GameState g, int row, int col, int sightKind, int sightIndex)
        {
            if (sightKind != WorldClicks.SightFigure || g.Here == null || sightIndex < 0 || sightIndex >= g.Here.Monsters.Count) return -1;
            if (g.DrawList.ScaleOf(SpriteKind.Monster, sightIndex) < 0) return -1;      // in the list, view_sprite_screen_box(ent, 0)
            if (!g.TypeOf(sightIndex).Hostile) return -1;                               // mon_type_is_hostile
            return sightIndex;
        }

        /// <summary>
        /// Lets the player pick a figure: without a figure in the last frame's draw list (<see cref="SpellRules.ViewHasMonster"/>)
        /// the message line says so and <paramref name="picked"/> is -1 at once; else it asks and waits for clicks until one
        /// hits a hostile figure (<see cref="MonsterAtClick"/>); Escape or the right button gives up with -1.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_pick_monster")]
        [NotOriginal(NotOriginalKind.Placeholder, "the shown page (gfx_page_show_back) is the presentation's: it shows the message line from the state")]
        [NotOriginal(NotOriginalKind.Addition, "Thomas, 18.12.2026 (W4): the figure is the presentation's hit the press put into the click ring (the entry it added); " +
                                               "the original read the pointer's place only and searched the draw list's boxes; a press that added no entry picks nothing, " +
                                               "and the ring is dropped after each press (the original dropped it at the end), so a full ring cannot keep a stale hit")]
        public static IEnumerable<Request> PickMonster(GameState g, Out<int> picked)
        {
            var t = g.Spells;
            if (!SpellRules.ViewHasMonster(g))
            {
                g.PostMessage(t.NoCreatures);
                MessageLine.Draw(g);
                picked.Value = -1;
                yield break;
            }
            g.PostMessage(t.PickCreature);
            picked.Value = -1;
            bool cancelled = false;
            MessageLine.Draw(g);
            do
            {
                int buttons;
                while (Mouse.PollButtons(g) != 0)
                {
                    if (Keyboard.Peek(g) == KeyEscape) { cancelled = true; break; }
                    yield return Request.Frame(1);
                }
                if (cancelled) break;
                int head = g.Input.ClickHead;
                while ((buttons = Mouse.PollButtons(g)) == 0)
                {
                    if (Keyboard.Peek(g) == KeyEscape) { cancelled = true; break; }
                    yield return Request.Frame(1);
                }
                if (cancelled) break;
                if ((buttons & Mouse.ButtonRight) != 0) break;
                NewestHit(g, head, out int kind, out int index);
                picked.Value = MonsterAtClick(g, g.Input.PointerRow, g.Input.PointerCol, kind, index);
                WorldClicks.Flush(g);
            } while (picked.Value == -1);
            MessageLine.Expire(g);
            WorldClicks.Flush(g);
        }

        // The presentation's hit of the newest click in the ring, when the press just polled added it (the head moved on from
        // <paramref name="head"/>); none otherwise.
        static void NewestHit(GameState g, int head, out int kind, out int index)
        {
            var s = g.Input;
            kind = 0;
            index = -1;
            if (s.ClickHead == head) return;
            var e = s.ClickRing[(s.ClickHead + InputState.ClickRingSize - 1) % InputState.ClickRingSize];
            kind = e.SightKind;
            index = e.SightIndex;
        }

        /// <summary>
        /// The two spell panels close for a while (their state kept in <paramref name="left"/> and <paramref name="right"/>,
        /// the original's g_ui_saved_panel_left and _right): the portraits show under them.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "ui_hide_side_panels")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing and hud_draw_party_panels are the presentation's: it draws the party strip from the state")]
        public static void HidePanels(GameState g, out int left, out int right)
        {
            left = g.SpellPanelOpen[0];
            g.SpellPanelOpen[0] = SpellPanels.Closed;
            right = g.SpellPanelOpen[1];
            g.SpellPanelOpen[1] = SpellPanels.Closed;
        }

        /// <summary>The panels hidden by <see cref="HidePanels"/> open again, drawn anew.</summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "ui_restore_side_panels")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing and hud_draw_party_panels are the presentation's: it draws the party strip from the state")]
        public static void RestorePanels(GameState g, int left, int right)
        {
            g.SpellPanelOpen[0] = left;
            g.SpellPanelOpen[1] = right;
            if (g.SpellPanelOpen[0] != SpellPanels.Closed) g.SpellPanelOpen[0] = SpellPanels.Redraw;
            if (g.SpellPanelOpen[1] != SpellPanels.Closed) g.SpellPanelOpen[1] = SpellPanels.Redraw;
        }

        /// <summary>
        /// Asks which member gets the spell and gives it: the panels hidden, the message line asks, and each click on a
        /// portrait (<see cref="SpellRules.MemberAtClick"/>) of a member who may take it (<see cref="SpellRules.MemberTargetable"/>)
        /// plays <paramref name="sound"/> (from the combat sounds, -1 none) and animation <paramref name="anim"/>, then sets
        /// the effect (<see cref="SpellRules.MemberEffectApply"/>) or cures (<see cref="SpellCures.ApplyCure"/>; also without an
        /// animation) and ends the cast (<see cref="SpellRules.MemberCastEnd"/>). The right button gives up. The panels come
        /// back. <paramref name="result"/>: 1 given, <see cref="SpellCast.Aborted"/> given up (B045 c), or the cure's result.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_cast_on_member")]
        [OriginalBug("B045", "(c) giving up the choice of member returned 0, a failed cast, so the spell was used up",
                     "giving up returns -1, aborted, and nothing is used, as when the choice of a figure is given up (Thomas, 18.12.2026: fix)", "src/game/spells/cast.c:526-528")]
        [NotOriginal(NotOriginalKind.Placeholder, "the portraits marked for redrawing, hud_draw_party_panels and the sound queue are the presentation's: it draws the party strip from the state")]
        public static IEnumerable<Request> CastOnMember(GameState g, int effectMask, int spellOrEffect, int anim, int duration, int sound, int caster, bool isCure, int tickUnit,
                                                        Out<int> result)
        {
            int savedPanel0 = g.SpellPanelOpen[0];
            g.SpellPanelOpen[0] = SpellPanels.Closed;
            int savedPanel1 = g.SpellPanelOpen[1];
            g.SpellPanelOpen[1] = SpellPanels.Closed;
            g.PostMessage(g.Spells.PickMember);
            MessageLine.Draw(g);
            bool done = false;
            result.Value = 1;
            while (!done)
            {
                int buttons;
                while (Mouse.PollButtons(g) != 0) yield return Request.Frame(1);
                while ((buttons = Mouse.PollButtons(g)) == 0) yield return Request.Frame(1);
                if ((buttons & Mouse.ButtonRight) != 0)
                {
                    result.Value = SpellCast.Aborted;           // B045 (c): the original returned 0
                    done = true;
                }
                else
                {
                    int target = SpellRules.MemberAtClick(g, g.Input.PointerRow, g.Input.PointerCol);
                    if (target != -1 && SpellRules.MemberTargetable(g, spellOrEffect, target))
                    {
                        if (sound >= 0) g.Events.Post(GameEventKind.Sound, g.CombatSoundBase + sound, 0xFF);   // snd_sfx_queue(sound, 0xff, 0, 1)
                        if (anim >= 0)
                        {
                            yield return Request.Call(SpellFx.PlayFx(g, target, anim, false));
                            if (!isCure) SpellRules.MemberEffectApply(g, effectMask, spellOrEffect, duration, caster, tickUnit, target);
                            else result.Value = SpellCures.ApplyCure(g, spellOrEffect, target, caster);
                        }
                        else result.Value = SpellCures.ApplyCure(g, spellOrEffect, target, caster);
                        SpellRules.MemberCastEnd(g, spellOrEffect, target, caster);
                        done = true;
                    }
                }
            }
            MessageLine.Expire(g);
            g.SpellPanelOpen[0] = savedPanel0;
            g.SpellPanelOpen[1] = savedPanel1;
            if (g.SpellPanelOpen[0] != SpellPanels.Closed) g.SpellPanelOpen[0] = SpellPanels.Redraw;
            if (g.SpellPanelOpen[1] != SpellPanels.Closed) g.SpellPanelOpen[1] = SpellPanels.Redraw;
            WorldClicks.Flush(g);
        }
    }
}
