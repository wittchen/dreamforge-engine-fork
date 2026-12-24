// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet's own side of its conversations: how they start and which refuse to, the row of several figures who speak
// by turns, what a script's own words do, what follows a conversation. The interpreter and the screen are the simulation's.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetConversations
    {
        /// <summary>The figure types that speak are numbered from the first conversation's on.</summary>
        const int FirstType = 0x31;
        /// <summary>The scripts' flags: it is night; two conversations that follow another one, each while its flag is on.</summary>
        const int Night = 0x7f, FirstFollows = 0x2d, SecondFollows = 0x33;
        const int FirstFollower = 0x1f, SecondFollower = 0xe;
        /// <summary>The song group that goes on through everything.</summary>
        const int Group3D = ProphetMusic.EndGroup;

        [PortedFrom("prophet-code2", "0x0002f50c, 0x0002e1e4, 0x0002ef6c, 0x0002bcfc")]
        public static ConversationRules Rules() => new ConversationRules
        {
            Script = new ScriptForm { AnswersByCondition = true, ConditionEnd = Anyone, StoryOps = true },
            MusicVolume = 0x32, MusicSong = 0, LevelMusicAfterSilence = true, SceneGoesOn = true, PageShownOnce = true, Palette = 0, PaletteOf = Palette,
            OverView = OverView, HidesHeldItem = true, RightClickLeaves = id => id != ProphetDialogueLayout.Narrow,
            Holds = Holds, SilentRace = 9, Refuses = ProphetCompanions.Refuses,
            OpenField = ProphetDialogueScroll.Open, CloseField = ProphetDialogueScroll.Close,
            Print = new ConversationPrint { FileName = "Conversation.txt" },
        };

        /// <summary>The conversations that are lines over the view, without a screen, music or answers.</summary>
        [PortedFrom("prophet-code2", "0x00085ac4")]
        static bool OverView(int id) => id >= 0x24 && id <= 0x2d || IsAnimal(id);

        static bool IsAnimal(int id) => id >= 0x31 && id <= 0x3a;

        internal static bool IsAnimalType(int type) => IsAnimal(type - FirstType);

        /// <summary>The palette the conversations' count from; all but two have the same colours for the screen's picture, those of conversation 1.</summary>
        const int FirstPalette = 0x12;
        internal static readonly ScreenPictures Pictures = new ScreenPictures { Group = ProphetDialogueLayout.Layout.ScreenGroup, First = ProphetDialogueLayout.Layout.BackgroundPicture, Palette = FirstPalette + 1 };

        [PortedFrom("prophet-code2", "0x0002f43c")]
        static int Palette(GameState g, int id)
        {
            if (g.TestQuestFlag(Night) != 0)
                switch (id)
                {
                    case 0xb: return 0x36;
                    case 0xc: return 0x37;
                    case 5: return 0x38;
                    case 0x15: return 0x39;
                }
            return id + FirstPalette;
        }

        // ------------------------------------------------------------------ what a script's words mean

        const int Anyone = 0x26;

        /// <summary>The conditions up to 0x18 are the other games'; then four peoples, the classes, the sexes, and one companion.</summary>
        [PortedFrom("prophet-code2", "0x0002bcfc")]
        static bool Holds(GameState g, Character m, int condition)
        {
            bool Class(int c) => Array.IndexOf(m.ClassIds, c) >= 0;
            if (condition <= 0x18) return DialogueRules.Holds(m, condition);
            switch (condition)
            {
                case 0x19: case 0x1a: case 0x1b: case 0x1c: return m.Race == condition - 0x19 + 6;
                case 0x1e: return Class(EquipRules.ClassFighter);
                case 0x1f: return Class(EquipRules.ClassRanger);
                case 0x20: return Class(EquipRules.ClassPaladin);
                case 0x21: return Class(EquipRules.ClassMage);
                case 0x22: return Class(EquipRules.ClassCleric);
                case 0x23: return Class(EquipRules.ClassThief);
                case 0x24: return m.Sex == 0;
                case 0x25: return m.Sex == 1;
                case 0x27: return ProphetCompanions.Find(g, 0) is int slot && slot >= 0 && g.Party[slot] == m;
                default: return false;
            }
        }

        const int HeadSlot = 17, UnderstandsWriting = 0x80, WritingHelm = 0x8e;
        /// <summary>The effects of the priest's spell and of the ranger's skill that let the party understand foreign tongues.</summary>
        const int TonguesSpell = 0x20, TonguesSkill = 0x32;

        /// <summary>One flag of the jumps asks whether the party understands foreign tongues.</summary>
        [PortedFrom("prophet-code2", "0x0002df54, 0x000444ac")]
        [OriginalBug("DF-E666", "one mark stood for the spell and the skill: the end of either took it from the other, and after the spell had ended once, neither the skill nor another priest helped any more",
                     "Thomas, 23.12.2026: who is under the spell or uses the skill is asked", "0x00019fe5")]
        public static bool ScriptFlag(GameState g, int flag, out bool set)
        {
            set = flag == UnderstandsWriting
                && (MemberEffects.Works(g, TonguesSpell) || MemberEffects.Works(g, TonguesSkill) || DialogueRules.ItemInSlot(g, WritingHelm, HeadSlot) || g.Party[0]?.Items[HeadSlot] == WritingHelm);
            return flag == UnderstandsWriting;
        }

        /// <summary>Script ops 48 to 53: a promise broken, a deed done, a companion leaves; jumps by the deeds and the promises.</summary>
        [PortedFrom("prophet-code2", "0x0002e1e4")]
        public static IEnumerable<Request> ScriptOp(GameState g, ProphetHooks hooks, int op, Out<int> handled)
        {
            const int enoughDeeds = 5;
            var d = g.Dialogue;
            int word = DialogueRules.Next(g);
            handled.Value = 1;
            switch (op)
            {
                case DialogueScript.BreakPromise: ProphetStory.Broken(g, hooks, word); break;
                case DialogueScript.DoDeed: ProphetStory.Deed(g, hooks, word); break;
                case DialogueScript.CompanionLeaves: yield return Request.Call(ProphetCompanions.Leaves(g, word)); break;
                case DialogueScript.IfDeeds: if (hooks.Deeds >= enoughDeeds) d.Pc = word; break;
                case DialogueScript.IfAnyDeed: if (ProphetStory.AnyDeed(g)) d.Pc = word; break;
                case DialogueScript.IfPromiseBroken: if (ProphetStory.AnyPromiseBroken(g)) d.Pc = word; break;
                default:
                    d.Pc--;
                    handled.Value = 0;
                    break;
            }
        }

        /// <summary>Script op 22: the figures of a type leave.</summary>
        [PortedFrom("prophet-code2", "0x0002d328")]
        public static void HideFigures(GameState g, int type)
        {
            if (g.Here == null) return;
            foreach (var m in g.Here.Monsters)
            {
                if (m.Type != type || m.Dead || m.Absent) continue;
                m.Hp = 0;
                m.Absent = true;
            }
            g.FiguresChanged++;
        }

        [PortedFrom("prophet-code2", "0x0002e1e4")]
        public static bool SkipsMusic(GameState g) => g.Music.Group == Group3D || g.Dialogue.ChainPlace >= 2;

        // ------------------------------------------------------------------ several figures by turns

        /// <summary>The figures who speak by turns once two flags are on and they stand together; the places are counted from 1.</summary>
        [PortedFrom("prophet-code2", "0x00085b88")]
        static readonly int[] Meeting = { 7, 0x1d, 7, 0xe, 0x16, 0x1d, 0x16, 0xe, 0x1d, 0x16, 7 };

        [PortedFrom("prophet-code2", "0x0002f50c")]
        static bool Meets(GameState g, ProphetHooks hooks, int id) =>
            (id == 7 || id == 0xe || id == 0x16 || id == 0x1d) && hooks.SpeakerCol >= 0x19 && hooks.SpeakerCol <= 0x1c && hooks.SpeakerRow >= 0x1c && hooks.SpeakerRow <= 0x1f
            && g.TestQuestFlag(0x2e) != 0 && g.TestQuestFlag(0x37) != 0;

        /// <summary>The next one of the meeting who is there; after that, and after every other conversation, the one a flag asks for.</summary>
        [PortedFrom("prophet-code2", "0x0002f50c, 0x0002f4d4")]
        [OriginalBug("DF-E526", "a conversation that follows another one takes its flag back itself; held a second time it does not, and began anew without end",
                     "it never follows itself", "0x0002f50c")]
        public static int Next(GameState g, int id)
        {
            var d = g.Dialogue;
            if (d.ChainPlace > 0)
            {
                while (++d.ChainPlace <= Meeting.Length)
                {
                    int next = Meeting[d.ChainPlace - 1];
                    if (next == 0x16 && g.TestQuestFlag(0x67) == 0 || next == 0x1d && g.TestQuestFlag(0x31) != 0) continue;
                    return next;
                }
                d.ChainPlace = 0;
            }
            int follower = g.TestQuestFlag(FirstFollows) != 0 && id != FirstFollower ? FirstFollower
                : g.TestQuestFlag(SecondFollows) != 0 && id != SecondFollower ? SecondFollower : -1;
            if (follower >= 0 && g.Music.Group != Group3D) MusicPlayer.FadeOut(g, g.Music.FadeTime);
            return follower;
        }

        // ------------------------------------------------------------------ from the start to the end

        /// <summary>The figures one can talk to.</summary>
        [PortedFrom("prophet-code2", "0x00043768")]
        public static bool Speaks(int type) =>
            type >= 0x32 && type <= 0x6d && !(type >= 0x41 && type <= 0x43 || type == 0x5f || type == 0x60 || type == 0x6c || type == 0x6d);

        /// <summary>Whether the party understands animals: it does as long as it sees the invisible.</summary>
        [PortedFrom("prophet-code2", "0x000444fc, 0x0002f50c, 0x00056a80")]
        public static bool UnderstandsAnimals(GameState g) => PartyInventory.SeesInvisible(g);

        /// <summary>Whether a click on figure type <paramref name="type"/> gets an answer, as the pointer shows it.</summary>
        [PortedFrom("prophet-code2", "0x00056a80")]
        public static bool WouldAnswer(GameState g, int type) =>
            Speaks(type) && !(type == FirstType + FirstFollower && g.TestQuestFlag(0x30) != 0) && (!IsAnimal(type - FirstType) || UnderstandsAnimals(g));

        /// <summary>The conversation with figure <paramref name="figure"/>, when it does not refuse.</summary>
        [PortedFrom("prophet-code2", "0x0003fcb4")]
        public static IEnumerable<Request> With(GameState g, ProphetHooks hooks, PlacedObject figure)
        {
            hooks.SpeakerCol = figure.Col >> 16;
            hooks.SpeakerRow = figure.Row >> 16;
            return Start(g, hooks, figure.Type - FirstType);
        }

        /// <summary>Conversation <paramref name="id"/>, and those that follow it, when what it asks for is there; then what comes of the last one.</summary>
        [PortedFrom("prophet-code2", "0x0002f50c")]
        [OriginalBugKept("DF-E527", "kept: a step after one conversation never runs, as its test reads what another function returned; nothing depends on it", "0x0002f50c")]
        public static IEnumerable<Request> Start(GameState g, ProphetHooks hooks, int id)
        {
            const int flag30 = 0x30, news = 0x53, withCompanion = 9;
            int hour = g.Clock.TimeOfDay >> 16;
            if (hour >= 4 && hour < 21) g.ClearQuestFlag(Night);        // by the table of the light, 0x0009769c
            else g.SetQuestFlag(Night);
            bool Flag(int flag) => g.TestQuestFlag(flag) != 0;
            bool hadNews = Flag(news), hadFlag30 = Flag(flag30);
            switch (id)
            {
                case 3: if (Flag(0x5b)) yield break; break;
                case 4: ProphetStory.Settle(g, hooks); break;
                case 5: if (g.Music.Group != 0x31 && !hooks.MusicBoxPlays) yield break; break;
                case withCompanion: if (Flag(8) || Flag(0x12)) g.ClearQuestFlag(flag30); break;
                case 0x19: if (Flag(0x65)) yield break; break;
                case FirstFollower: if (hadFlag30) yield break; break;
            }
            if (IsAnimal(id) && !UnderstandsAnimals(g)) yield break;

            bool meeting = Meets(g, hooks, id);
            var layout = g.DialogueLayout;
            if (id == ProphetDialogueLayout.Narrow) g.DialogueLayout = ProphetDialogueLayout.NarrowLayout;
            yield return Request.Call(Conversation.Start(g, meeting ? Meeting[0] : id, meeting ? 1 : 0));
            g.DialogueLayout = layout;

            switch (g.Dialogue.Id)
            {
                case 5: if (Flag(0x6b)) g.PendingStoryEvent = 0x45; break;
                case withCompanion: if (hadFlag30) g.SetQuestFlag(flag30); break;
                case 0xa:
                    yield return Request.Call(ProphetCompanions.Says(g, 3, 0x2b6, 0xd3, 0x32));
                    if (Flag(0x6c)) g.PendingStoryEvent = 0x46;
                    break;
                case 0xf: if (Flag(news) && !hadNews) yield return Request.Call(ProphetCompanions.Says(g, 5, 0x2f0, 0xf3, 0x35)); break;
                case 0x15: if (Flag(6)) g.PendingStoryEvent = Flag(0xaf) ? 0x48 : 0x47; break;
                case 0x16: g.SetQuestFlag(0x7b); break;
                case 0x19:
                    if (Flag(0x65)) g.PendingStoryEvent = 0x4a;
                    else if (Flag(0x6d)) g.PendingStoryEvent = 0x49;
                    break;
                case 0x1b: if (Flag(0x6e)) g.PendingStoryEvent = 0x4b; break;
            }
        }

        /// <summary>The conversation screen is gone: the flags of what follows go, and group 0x3d goes on.</summary>
        [PortedFrom("prophet-code2", "0x0002f50c")]
        public static void Ended(GameState g, int id, Out<int> musicBack)
        {
            musicBack.Value = g.Music.Group == Group3D ? 0 : 1;
            if (OverView(id)) return;
            g.ClearQuestFlag(FirstFollows);
            g.ClearQuestFlag(SecondFollows);
        }
    }
}
