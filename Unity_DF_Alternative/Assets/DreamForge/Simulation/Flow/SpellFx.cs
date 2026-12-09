// SPDX-License-Identifier: GPL-3.0-only
// The spell effect animation over the party portraits: the first sequence ported onto the resumable control flow.
// It moves to the spells system when that is ported; the services below become the HUD, drawing, sound and party systems.
using System;
using System.Collections.Generic;
using DreamForge.Core;

namespace DreamForge.Simulation
{
    /// <summary>One spell effect animation (the original's <c>struct spell_fx_anim</c>): HUD picture, position, frame sequence.</summary>
    public sealed class SpellFxAnim
    {
        public int Image { get; }
        public int X { get; }
        public int Y { get; }
        public int FrameCount { get; }
        public IReadOnlyList<byte> Frames { get; }

        public SpellFxAnim(int image, int x, int y, int frameCount, IReadOnlyList<byte> frames)
        {
            Image = image;
            X = x;
            Y = y;
            FrameCount = frameCount;
            Frames = frames ?? throw new ArgumentNullException(nameof(frames));
        }
    }

    /// <summary>What <see cref="SpellFx"/> calls in systems that are not ported yet; each member names the original it stands for.</summary>
    public interface ISpellFxServices
    {
        /// <summary><c>gd->res_base_hud</c>: the first HUD picture resource.</summary>
        int ResBaseHud { get; }
        /// <summary><c>g->party[member].status</c>: the unsigned 16-bit state bits.</summary>
        int MemberStatus(int member);
        /// <summary><c>pnl->portrait_dirty[member] = 1</c>.</summary>
        void MarkPortraitDirty(int member);
        /// <summary><c>hud_draw_party_panels(flip)</c>.</summary>
        void DrawPartyPanels(int flip);
        /// <summary><c>gfx_draw_res(sprite_no, row, col, res_id, res_group)</c>.</summary>
        void DrawRes(int spriteNo, int row, int col, int resId, int resGroup);
        /// <summary><c>gfx_page_copy_region(g_draw_page, x, y, w, h)</c>: the region of the draw page to the shown page.</summary>
        void CopyRegion(int x, int y, int w, int h);
        /// <summary><c>snd_sfx_flush_queue()</c>.</summary>
        void FlushSoundQueue();
    }

    /// <summary>Spell effect animations over the party portraits.</summary>
    public sealed class SpellFx
    {
        /// <summary>The original's MEMBER_DEAD: a member whose status is below it is alive.</summary>
        public const int MemberDead = 0x4000;

        readonly ISpellFxServices fx;
        readonly IReadOnlyList<SpellFxAnim> anims;

        public SpellFx(ISpellFxServices services, IReadOnlyList<SpellFxAnim> animations)
        {
            fx = services ?? throw new ArgumentNullException(nameof(services));
            anims = animations ?? throw new ArgumentNullException(nameof(animations));
        }

        /// <summary>
        /// Plays animation <paramref name="animIndex"/> over the portrait of member <paramref name="who"/>, or over every
        /// living member when <paramref name="allMembers"/> is set, one frame per three ticks; animation 5 is drawn twice,
        /// the second copy 0x21 lower. NOTE (original behaviour): with all members, the closing copy uses the panel of the
        /// last living member, not of <paramref name="who"/>.
        /// </summary>
        [PortedFrom("revenloft-re", "src/game/spells/cast.c", "spell_play_fx")]
        public IEnumerable<Request> PlayFx(int who, int animIndex, bool allMembers)
        {
            SpellFxAnim anim; int frame, frameAll, framePtr; int panelY = 0, step, stepAll, member;   // panel_y: uninitialised in the original
            anim = anims[animIndex];
            frame = 0;
            if (!allMembers) {
                panelY = who % 2 * 0x35 + who / 2 * 0xd3;
                for (step = 0; step < anim.FrameCount; step++) {
                    // clock_frame_mark(): the wait below counts from here
                    fx.MarkPortraitDirty(who);
                    fx.DrawPartyPanels(0);
                    fx.DrawRes(anim.Frames[frame], anim.X, panelY + anim.Y, fx.ResBaseHud + anim.Image, 0);
                    if (animIndex == 5) fx.DrawRes(anim.Frames[frame], anim.X, panelY + 0x21 + anim.Y, fx.ResBaseHud + anim.Image, 0);
                    fx.CopyRegion(0x113, panelY, 0x7d, 0x35);
                    fx.FlushSoundQueue();
                    frame++;
                    yield return Request.Frame(3);   // clock_wait_ticks(3, 0)
                }
            } else {
                for (stepAll = 0, frameAll = frame; stepAll < anim.FrameCount; frameAll++, stepAll++) {
                    // clock_frame_mark()
                    framePtr = frameAll;
                    for (member = 0; member < 4; member++) {
                        if (fx.MemberStatus(member) < MemberDead) {
                            panelY = member % 2 * 0x35 + member / 2 * 0xd3;
                            fx.MarkPortraitDirty(member);
                            fx.DrawPartyPanels(0);
                            fx.DrawRes(anim.Frames[framePtr], anim.X, panelY + anim.Y, fx.ResBaseHud + anim.Image, 0);
                            if (animIndex == 5) fx.DrawRes(anim.Frames[framePtr], anim.X, panelY + 0x21 + anim.Y, fx.ResBaseHud + anim.Image, 0);
                        }
                    }
                    fx.CopyRegion(0x113, 0, 0x7d, 0x140);
                    fx.FlushSoundQueue();
                    yield return Request.Frame(3);   // clock_wait_ticks(3, 0)
                }
            }
            fx.MarkPortraitDirty(who);
            fx.DrawPartyPanels(0);
            fx.CopyRegion(0x113, panelY, 0x7d, 0x35);
        }
    }
}
