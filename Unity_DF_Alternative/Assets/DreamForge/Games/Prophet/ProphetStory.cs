// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's story: the deeds and the promises, what arriving somewhere starts, what comes of a figure's fall, and
// what is said at a wall. The addresses are the original program's (prophet-code2).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetStory
    {
        // ------------------------------------------------------------------ deeds and promises

        /// <summary>The flags of the ten deeds done and of the five promises broken; each counts once.</summary>
        const int DeedFlags = 0x40, Deeds = 10, BrokenFlags = 0x4b;

        /// <summary>Deed <paramref name="n"/> is done; the fifth also sets an item of template 1.</summary>
        [PortedFrom("prophet-code2", "0x0002e1e4")]
        public static void Deed(GameState g, ProphetHooks hooks, int n)
        {
            const int fifth = 4, companion = 1, place = 5, item = 0xb7;
            if (g.TestQuestFlag(DeedFlags + n) != 0) return;
            g.SetQuestFlag(DeedFlags + n);
            hooks.Deeds++;
            if (n == fifth && companion < g.NpcTemplates.Length && g.NpcTemplates[companion] != null) g.NpcTemplates[companion].Items[place] = item;
        }

        /// <summary>Promise <paramref name="n"/> is broken.</summary>
        [PortedFrom("prophet-code2", "0x0002e1e4")]
        public static void Broken(GameState g, ProphetHooks hooks, int n)
        {
            if (g.TestQuestFlag(BrokenFlags + n) != 0) return;
            g.SetQuestFlag(BrokenFlags + n);
            hooks.Deeds--;
        }

        [PortedFrom("prophet-code2", "0x0002df94")]
        public static bool AnyDeed(GameState g)
        {
            for (int n = 0; n < Deeds; n++) if (g.TestQuestFlag(DeedFlags + n) != 0) return true;
            return false;
        }

        /// <summary>The deed that makes up for each broken promise.</summary>
        static readonly int[] MakesUp = { 6, 7, 0, 1, 8 };

        [PortedFrom("prophet-code2", "0x0002e040")]
        public static bool AnyPromiseBroken(GameState g)
        {
            for (int n = 0; n < MakesUp.Length; n++) if (g.TestQuestFlag(BrokenFlags + n) != 0 && g.TestQuestFlag(DeedFlags + MakesUp[n]) == 0) return true;
            return false;
        }

        /// <summary>The reckoning of the five promises: which were given and not kept.</summary>
        [PortedFrom("prophet-code2", "0x0002f31c")]
        public static void Settle(GameState g, ProphetHooks hooks)
        {
            bool Flag(int n) => g.TestQuestFlag(n) != 0;
            if (Flag(0x5e)) Broken(g, hooks, 0);
            if (Flag(0x5d) && !Flag(0x51)) Broken(g, hooks, 1);
            if (Flag(0x30) && Flag(0x5c)) Broken(g, hooks, 2);
            if (Flag(0x2c) && !Flag(0x2b)) Broken(g, hooks, 3);
            if (Flag(0x3d) && !Flag(Kept)) Broken(g, hooks, 4);
        }

        /// <summary>The flag of the fifth promise kept.</summary>
        const int Kept = 0x5f;

        // ------------------------------------------------------------------ arriving

        /// <summary>The party has come to another level: the rules of companions 0 and 7, and the draughts against foul air.</summary>
        [PortedFrom("prophet-code2", "0x00033e24, 0x00033208")]
        [OriginalBug("DF-E522", "a party that had drunk five draughts or more found five more than it had drunk", "as many as were drunk (owner, 22 December 2026)", "0x00033208")]
        internal static IEnumerable<Request> Arrived(GameState g, ProphetHooks hooks)
        {
            const int draughtsLevel = 0xc, laidOut = 0x75, itsLevel = 4;
            if (g.Level == draughtsLevel && g.TestQuestFlag(laidOut) != 0)
            {
                ProphetFilmsRun.LayOutDraughts(g, hooks.CleanAirDrunk);
                hooks.CleanAirDrunk = 0;
            }
            if (g.Level == itsLevel && ProphetCompanions.Find(g, 0) >= 0) yield return Request.Call(Companion0OnLevel4(g, hooks));
            yield return Request.Call(Companion7Arrives(g, hooks));
        }

        [PortedFrom("prophet-code2", "0x00033e24")]
        static IEnumerable<Request> Companion0OnLevel4(GameState g, ProphetHooks hooks)
        {
            const int first = 0x8f, second = 0x93, lineAfter = 0x1aa;
            Deed(g, hooks, 5);
            PartyInventory.RemoveItem(g, first);
            g.PendingStoryEvent = 0x40;
            yield return Request.Call(g.Story.DispatchEvent());
            PartyInventory.RemoveItem(g, second);
            PartyInventory.RemoveItem(g, second);
            yield return Request.Call(ProphetCompanions.Says(g, 0, 0x1a9, 0x59, 0xe));
            yield return Request.Call(ProphetCompanions.Leaves(g, 0));
            foreach (int flag in new[] { 0xa, 0x20, 0x70 }) g.SetQuestFlag(flag);
            yield return Request.Call(ProphetEvents.Anyone(g, lineAfter));
        }

        /// <summary>The rule of companion 7 for level 0x28, one part of the desert, and any other level.</summary>
        [PortedFrom("prophet-code2", "0x00033cd4")]
        internal static IEnumerable<Request> Companion7Arrives(GameState g, ProphetHooks hooks)
        {
            const int who = 7, noHands = 0x2000, flag67 = 0x67;
            int slot = g.TestQuestFlag(who) == 0 ? -1 : ProphetCompanions.Find(g, who), col = g.PartyX >> 16, row = g.PartyY >> 16;
            if (slot < 0 || g.Party[slot].Status >= noHands) yield break;
            if (g.Level == 0x28 && row >= 0xc || g.Level == ProphetDesert.Level && col >= 0x87 && col <= 0xb3 && row >= 0x45 && row <= 0x72)
            {
                Deed(g, hooks, 3);
                yield return Request.Call(ProphetCompanions.Says(g, who, 0x376, 0x12e, 0xb));
                if (Array.Exists(g.Party[slot].Items, i => i != -1)) yield return Request.Call(ProphetCompanions.Says(g, who, 0x377, 0x12f, 0xc));
                yield return Request.Call(ProphetCompanions.Leaves(g, who));
                g.SetQuestFlag(flag67);
            }
            else if (g.Level != ProphetDesert.Level) yield return Request.Call(ProphetCompanions.Says(g, who, 0x374, 0x12c, 0xd));
        }

        // ------------------------------------------------------------------ figures

        const int Type15 = 0x15, Companion5 = 5;

        /// <summary>Figure <paramref name="m"/> lies there: types 0x17, 0x1f and 0x15 have rules of their own, and three send a last missile at the party.</summary>
        [PortedFrom("prophet-code2", "0x00036dd4, 0x00023880")]
        [OriginalBug("DF-E521", "the line that sets flag 0x5f after the fall of type 0x17 was never reached, so promise 4 always counted as broken",
                     "the flag is set (owner, 22 December 2026)", "0x00036dd4, 0x0002f31c")]
        [NotOriginal(NotOriginalKind.Addition, "session, 22 December 2026: the deed counts once, as all the others do, not for every figure of the type")]
        internal static IEnumerable<Request> Fell(GameState g, ProphetHooks hooks, PlacedObject m)
        {
            const int type17 = 0x17, itsLevel = 0xc, remarked = 0x1f, known = 0x7b;
            if (m.Type == type17)
            {
                m.Dead = false;
                m.Absent = true;
                g.FiguresChanged++;
                if (g.Level != itsLevel) yield break;
                g.SetQuestFlag(Kept);
                Deed(g, hooks, 8);
            }
            else if (m.Type == remarked && g.TestQuestFlag(known) != 0) g.PendingStoryEvent = 1;
            else if (m.Type == 7 || m.Type == 0xb || m.Type == 0x13)
                yield return Request.Call(ProphetMissiles.Launch(g, m.Type == 0xb ? 1 : 0, FigureWalk.Bearing(m.Row, m.Col, g.PartyY, g.PartyX) % 360, Missiles.CasterFigure, m.Row, m.Col));
            else if (m.Type == Type15 && g.TestQuestFlag(Companion5) != 0) yield return Request.Call(ProphetCompanions.Says(g, Companion5, 0x2ec, 0xf0, 7));
        }

        /// <summary>
        /// After scroll 0xa3 was read: the first figure of type 0x15 that lies near loses its <see cref="ProphetFigures.RisesBit"/>,
        /// a flag is set, and the rule of companion 5 runs.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00036f74")]
        [NotOriginal(NotOriginalKind.Addition, "asked once a frame for all the figures instead of in the step of each; with companion 5 dead nothing more happens, where the original looked at what lies before the party's records")]
        internal static IEnumerable<Request> WardingScrollRead(GameState g, ProphetHooks hooks)
        {
            const int near = 0x20000, sound = 0x55, scroll = 0xa3, flag2B = 0x2b, down = 0xD000;
            if (!hooks.WardingRead || g.Here == null || !g.Here.Monsters.Exists(f => f.Type == Type15 && !f.Absent)) yield break;
            hooks.WardingRead = false;
            var m = g.Here.Monsters.Find(f => f.Type == Type15 && !f.Absent && f.Dead && (f.Flags & ProphetFigures.RisesBit) != 0 && Math.Abs(f.Col - g.PartyX) <= near && Math.Abs(f.Row - g.PartyY) <= near);
            if (m == null) yield break;
            SoundQueue.Play(g, g.WorldSoundBase + sound);
            PartyInventory.RemoveItem(g, scroll);
            m.Flags &= ~ProphetFigures.RisesBit;
            CombatRules.AwardXp(g, g.TypeNumbered(m.Type).Xp * g.Combat.XpFactor);
            ProphetCombat.TellFall(g, m.Type);
            g.SetQuestFlag(flag2B);
            if (g.TestQuestFlag(Companion5) == 0 || ProphetCompanions.Find(g, Companion5) < 0) yield break;
            Deed(g, hooks, 1);
            Deed(g, hooks, 2);
            yield return Request.Call(ProphetClicks.SoundEnds(g));
            if (Array.Exists(g.Party, c => c != null && (c.Status & down) == 0 && c.Race != ProphetItems.DeadRace))
            {
                yield return Request.Call(ProphetCompanions.Says(g, Companion5, 0x2ed, 0xf1, 9));
                yield return Request.Call(ProphetCompanions.Leaves(g, Companion5));
            }
            else
            {
                yield return Request.Call(ProphetCompanions.Says(g, Companion5, 0x2ee, 0xf2, 8));
                yield return Request.Call(CombatFlow.Defeat(g));
            }
        }

        /// <summary>The first blow of a figure of type 0x1e: a line of companion 6 and one of speaker 0x60.</summary>
        [PortedFrom("prophet-code2", "0x0002229c")]
        internal static IEnumerable<Request> Struck(GameState g, PlacedObject figure)
        {
            const int type1E = 0x1e, once = 0x72, who = 6;
            if (figure.Type != type1E || g.TestQuestFlag(once) != 0) yield break;
            if (g.TestQuestFlag(who) != 0 && ProphetCompanions.Find(g, who) >= 0)
            {
                yield return Request.Call(ProphetCompanions.Says(g, who, 0x360, 0x122, 0x29));
                yield return Request.Call(PartySay.Say(g, Speaker60, 0x361, 0x123));
            }
            g.SetQuestFlag(once);
        }

        // ------------------------------------------------------------------ pictures of who speaks, and what the walls say

        /// <summary>The speakers' numbers that are no members: a changing picture of the script's, one with a portrait of its own, a wall's face, a picture that stands.</summary>
        const int Changing = 99, Speaker60 = 0x60, WallFace = 0x61, Standing = 0x62;

        [PortedFrom("prophet-code2", "0x000385c0, 0x000387f4, 0x00038bac")]
        internal static (int File, int Entry, int Turns)? SpeakerPicture(GameState g, int speaker)
        {
            int pictures = g.Dialogue.ResBase, portraits = g.Art.PortraitBase;
            switch (speaker)
            {
                case Changing: return (PicturePage.Group, pictures + 0x175, 4);
                case WallFace:
                    int set = g.Here?.Data.HeaderAt(g.PartyX >> 16, g.PartyY >> 16).WallSet ?? 0;
                    return (PicturePage.Group, pictures + (set == 3 ? 0x202 : set == 8 ? 0x206 : set == 5 ? 0x20a : 0x1fe), 4);
                case Standing: return (PicturePage.Group, pictures + 0x20e, 1);
                case Speaker60: return (1, portraits + 0x44, 1);
                default: return (1, portraits + speaker - PartySay.FirstStranger, 1);
            }
        }

        /// <summary>The wall with picture <paramref name="picture"/> speaks: a line and a voice of its own for each; several share a line with the one before.</summary>
        [PortedFrom("prophet-code2", "0x0003fbc4")]
        internal static IEnumerable<Request> WallSpoken(GameState g, int picture)
        {
            const int heard = 0x22, heardFlag = 0x58, voices = 0x184;
            int n = picture - ProphetScreen.Clicks.SpokenFrom;
            if (n == heard) g.SetQuestFlag(heardFlag);
            return PartySay.Say(g, WallFace, WallLine(n), n + voices);
        }

        public static int WallLine(int n) => ProphetInventoryLayout.PlayText + 0x8d + n - (n > 0 ? 1 : 0) - (n > 0xc ? 1 : 0) - (n > 0x1b ? 1 : 0) - (n > 0x30 ? 1 : 0);
    }
}
