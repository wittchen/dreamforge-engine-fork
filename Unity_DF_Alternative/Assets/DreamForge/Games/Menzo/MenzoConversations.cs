// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan's own side of its conversations: which of them stand over the view, what a script's words mean beyond an
// item's number, the companions and their farewells, what follows a conversation. The interpreter, the screen and the
// companions' records are the simulation's.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoConversations
    {
        /// <summary>The conversation before the descent, which leaves the music alone, and the one on the way back to the world map, which has a song of its own and ends in the dark.</summary>
        internal const int Descent = 4, OnTheMap = 0x1a;
        /// <summary>The conversations with one who is healed, the one a carried item starts, those of a wall's picture and of a used item, and the one after which its figures go.</summary>
        public const int Healed = 7, OfItem = 0x21, OfPicture = 0x17, OfUsedItem = 0x32, Leavers = 0xe;

        /// <summary>The conversations that are remarks over the view, without a screen, music or answers.</summary>
        [PortedFrom("menzo-code2", "0x00068d34")]
        static readonly HashSet<int> OverView = new HashSet<int> { 1, 10, 14, 16, 17, 18, 19, 20, 21, 28, 29, 30, 32, 35, 36, 50 };

        [PortedFrom("menzo-code2", "0x0002ab28, 0x00029b18")]
        public static ConversationRules Rules() => new ConversationRules
        {
            Script = new ScriptForm { AnswersByCondition = true },
            MusicVolume = 0x4b, LevelMusicAfterSilence = true, SceneGoesOn = true, PageShownOnce = true, Palette = 3,
            OverView = OverView.Contains, StaysDark = id => id == OnTheMap,
            Print = new ConversationPrint { FileName = "Conversation.txt" },
        };

        /// <summary>The conversation with a figure of type <paramref name="type"/>: two types have one of an earlier figure.</summary>
        [PortedFrom("menzo-code2", "0x00036d34, 0x0002ab28")]
        public static IEnumerable<Request> With(GameState g, int type) =>
            Conversation.Start(g, type == 0x20 ? 1 : type == 0x21 ? 8 : type - 0x31);

        /// <summary>The figures one can talk to.</summary>
        [PortedFrom("menzo-code2", "0x00038cf0")]
        public static bool Talks(int type) =>
            type >= 0x20 && type < 0x56 && type != 0x22 && !(type >= 0x24 && type <= 0x26) && !(type >= 0x41 && type <= 0x43);

        // ------------------------------------------------------------------ what a script's words mean

        /// <summary>The item in parts, and how many of them the script asks for: 0xffff the ship's, 0xfffe the other's.</summary>
        const int ShipPart = 0xe, ShipParts = 4, OtherPart = 0x13, OtherParts = 2;
        const int MusicBox = 0x70, MusicBoxPlays = 0x71;

        [PortedFrom("menzo-code2", "0x000299f8, 0x00029970")]
        public static bool HasScriptItem(GameState g, int word, out bool has)
        {
            has = word switch
            {
                0xffff => PartyInventory.CountItem(g, ShipPart) >= ShipParts,
                0xfffe => PartyInventory.CountItem(g, OtherPart) >= OtherParts,
                MusicBox => PartyInventory.HasItem(g, MusicBox) || PartyInventory.HasItem(g, MusicBoxPlays),
                _ => false,
            };
            return word == 0xffff || word == 0xfffe || word == MusicBox;
        }

        /// <summary>The helm goes in whatever state it is; one number names the item below it; the music box also while it plays.</summary>
        [PortedFrom("menzo-code2", "0x00029b18")]
        public static bool RemoveScriptItem(GameState g, int word)
        {
            switch (word)
            {
                case 0xa3: foreach (int helm in g.Items.Helms) PartyInventory.RemoveItem(g, helm); return true;
                case 0x53: PartyInventory.RemoveItem(g, 0x52); return true;
                case MusicBox: PartyInventory.RemoveItem(g, PartyInventory.HasItem(g, MusicBoxPlays) ? MusicBoxPlays : MusicBox); return true;
                default: return false;
            }
        }

        /// <summary>Script op 6: onto the cursor, into a pack, or onto the floor; the helm, with the cursor full, beside the fixture it was locked in.</summary>
        [PortedFrom("menzo-code2", "0x000293f4, 0x00029308")]
        public static void GiveItem(GameState g, int item)
        {
            const int flagItem = 0x143, itemFlag = 0x40, helm = 0xa3, helmLevel = 1, helmFixture = 0xa4;
            if (item == flagItem) g.SetQuestFlag(itemFlag);
            var fixture = g.HeldItem != -1 && item == helm && g.Level == helmLevel ? g.Here?.Fixtures.Find(f => f.Type == helmFixture) : null;
            if (fixture != null) FloorItems.Drop(g, g.Numbers.AheadColumn, item, 0, fixture.Col, fixture.Row, false, false);
            else PartyInventory.Give(g, item);
        }

        /// <summary>The type that changes and the one that turns on the party, and what each is then.</summary>
        internal const int Changes = 0x39, Changed = 0x21, Turns = 0x4f, Turned = 0x1d;

        /// <summary>Script op 22: the figures of type <paramref name="word"/> leave; 0xffff names those that change their type, one type turns on the party.</summary>
        [PortedFrom("menzo-code2", "0x00029820")]
        public static void HideFigures(GameState g, int word)
        {
            const int turnedHp = 0x5a;
            if (g.Here == null) return;
            foreach (var m in g.Here.Monsters)
            {
                if (m.Absent) continue;
                if (word == 0xffff)
                {
                    if (m.Type == Changes) m.Type = Changed;
                }
                else if (m.Type != word) continue;
                else if (word == Turns)
                {
                    m.Type = Turned;
                    m.Flags = g.TypeNumbered(Turned).Flags & ~FigureCombat.AiBits | FigureCombat.AwakeBit;
                    m.Hp = turnedHp;
                    m.Raise = 0;
                    if (m.Walk != null)
                    {
                        m.Walk.State = m.Walk.Frame = 0;
                        m.Walk.ActsAt = 0;
                    }
                }
                else
                {
                    m.Hp = 0;
                    m.Absent = true;
                }
            }
            g.FiguresChanged++;
        }

        /// <summary>One voice of the game's has an answer of its own.</summary>
        [PortedFrom("menzo-code2", "0x00028850")]
        public static int ReplyVoice(GameState g, int voice) =>
            voice != DialogueState.VoiceNone && g.Dialogue.VoiceBase + voice == 1 ? 0xdf - g.Dialogue.VoiceBase : DialogueState.VoiceNone;

        /// <summary>Who heals says another line when one of the party is still held.</summary>
        [PortedFrom("menzo-code2", "0x00028850")]
        public static void LineSaid(GameState g, int conversation, ref int voice, ref int text)
        {
            if (conversation != Healed || text != 0x16) return;
            if (!Array.Exists(g.Party, c => c != null && (c.Status & (ItemRules.StatusGone | StatusHeld)) == StatusHeld)) return;
            text++;
            voice++;
        }

        internal const int StatusHeld = 0x10;

        // ------------------------------------------------------------------ the companions

        /// <summary>A companion: the quest flag of its being with the party, its farewell (a line of the game's strings), that one's voice.</summary>
        readonly struct Companion
        {
            public readonly string Name;
            public readonly int Flag, Line, Voice;
            public Companion(string name, int flag, int line, int voice) { Name = name; Flag = flag; Line = line; Voice = voice; }
        }

        /// <summary>From a companion's flag to the one of its death.</summary>
        const int DeadFlags = 10;
        public const string Dwarf = "BORENORAK", Halfling = "VLAKVERDLING", Companion7 = "AZARELL";
        const int Companion7Template = 7;

        [PortedFrom("menzo-code2", "0x00068d68, 0x00068d88")]
        static readonly Companion[] Named =
        {
            new Companion("BALDASSAR", 0, 408, 19), new Companion("VONAR", 3, 499, 59), new Companion(Dwarf, 5, 525, 68), new Companion("MANAHATH", 8, 726, 164),
            new Companion(MenzoStory.FigurineOwner, 1, 451, 39), new Companion("MAELDITHAR", 2, 478, 51), new Companion(Halfling, 4, 553, 81), new Companion(Companion7, 9, 739, 169),
        };

        /// <summary>The slot of the companion called <paramref name="name"/>, not of a member the player named so; -1 when there is none.</summary>
        [PortedFrom("menzo-code2", "0x00028b84")]
        public static int Find(GameState g, string name) =>
            Array.FindIndex(g.Party, c => c != null && c.Name == name && (c.Status & (MenzoSight.StatusCompanion | ItemRules.StatusGone)) == MenzoSight.StatusCompanion);

        /// <summary>Companion <paramref name="slot"/> leaves: it says so, or its death is noted; its flag goes.</summary>
        [PortedFrom("menzo-code2", "0x00028bc4")]
        public static IEnumerable<Request> SayFarewell(GameState g, int slot)
        {
            var c = g.Party[slot];
            int n = Array.FindIndex(Named, x => x.Name == c.Name);
            if (n < 0) yield break;
            g.ClearQuestFlag(Named[n].Flag);
            if ((c.Status & ItemRules.StatusDead) != 0) g.SetQuestFlag(Named[n].Flag + DeadFlags);
            else yield return Request.Call(PartySay.Say(g, slot, Named[n].Line, Named[n].Voice));
        }

        /// <summary>The farewell of companion <paramref name="slot"/>, whatever its state.</summary>
        internal static IEnumerable<Request> LastWords(GameState g, int slot)
        {
            var said = Array.Find(Named, x => x.Name == g.Party[slot].Name);
            return PartySay.Say(g, slot, said.Line, said.Voice);
        }

        /// <summary>What belongs to a companion by its race and goes with it, and what it has on when it comes back.</summary>
        [PortedFrom("menzo-code2", "0x00028c68")]
        static int[] Own(int race) => race switch
        {
            8 => new[] { 0x15, 0x16, MenzoStory.Figurine, MenzoStory.FigurineAwake, 0x15d },
            7 => new[] { 0xe0 },
            6 => new[] { 0xde },
            _ => Array.Empty<int>(),
        };

        /// <summary>The player has chosen companion <paramref name="slot"/> to stay behind.</summary>
        [PortedFrom("menzo-code2", "0x00028e80")]
        public static IEnumerable<Request> Leaves(GameState g, int slot)
        {
            yield return Request.Call(SayFarewell(g, slot));
            if ((g.Party[slot].Status & ItemRules.StatusDead) != 0) yield break;
            foreach (int item in Own(g.Party[slot].Race)) PartyInventory.RemoveItem(g, item);
        }

        /// <summary>It waits where it was met in the armour that is its own; template 7 has a rule of its own (<see cref="Companion7Leaves"/>).</summary>
        [PortedFrom("menzo-code2", "0x00028cdc, 0x00028d18")]
        public static IEnumerable<Request> Stored(GameState g, int slot, int template)
        {
            const int body = 16;
            var t = g.NpcTemplates[template];
            if ((t.Status & ItemRules.StatusDead) == 0 && (t.Race == 6 || t.Race == 7)) t.Items[body] = Own(t.Race)[0];
            if (template == Companion7Template) yield return Request.Call(Companion7Leaves(g));
        }

        /// <summary>A newcomer has no container open, a mage's book no more prepared than its level allows, and what its class and people can cast without a book; one comes with news.</summary>
        [PortedFrom("menzo-code2", "0x00028ac0, 0x00014188")]
        [OriginalBug("DF-E405", "a companion disguised with the party who was left behind and came back kept the disguise's mark, but lost its face and showed the first of all",
                     "session, confirmed by the owner, 22 December 2026: it comes back with the face it had", "0x00028ac0")]
        public static void Joined(GameState g, int slot, int template)
        {
            const int withNews = 1, newsFlag = 0x22;
            g.OpenContainers[slot] = OpenContainer.Closed;
            if ((g.Party[slot].Status & MenzoScenes.StatusDisguised) != 0) g.Party[slot].DisguisePortrait = g.NpcTemplates[template].DisguisePortrait;
            for (int k = 0; k < Character.Classes; k++)
                if (g.Party[slot].ClassIds[k] == ItemRules.ClassMage && g.Party[slot].Levels[k] > 0) SpellBooks.FitMageSlots(g, slot, g.Party[slot].Levels[k]);
            MenzoSpells.GiveInborn(g.Party[slot]);
            if (template == withNews && g.TestQuestFlag(newsFlag) != 0) g.PendingStoryEvent = 9;
        }

        /// <summary>
        /// Companion 7 leaves the party by a rule of its own: a flag, a figure before the party, and the pictures of scene 0x19
        /// (<see cref="MenzoScenes.Scene19Pictures"/>).
        /// </summary>
        [PortedFrom("menzo-code2", "0x00026698")]
        [NotOriginal(NotOriginalKind.Addition, "with no free cell in front of the party the figure stands beside it at the map's edge; the original went on searching past it. " +
                                               "In a conversation this runs behind the conversation's screen, which stays")]
        public static IEnumerable<Request> Companion7Leaves(GameState g)
        {
            const int leftFlag = 0x13;
            int slot = Find(g, Companion7);
            if (slot < 0) yield break;
            MemberEffects.DispelMagic(g, slot);
            SpellPanels.CloseFor(g, slot);
            if (g.UiScreen != Conversation.ScreenConversation)
            {
                PartyInventory.DropPack(g, slot, MenzoStory.KeptByLeaver);
                yield return Request.Call(SayFarewell(g, slot));
            }
            g.SetQuestFlag(leftFlag);
            g.Party[slot].Status = ItemRules.StatusGone;
            yield return Request.Call(CombatFlow.CheckAllDown(g));
            HandUse.SelectNextHand(g);
            g.Facing = 90;
            int col = (g.PartyX >> 16) - 1, row = g.PartyY >> 16;
            var free = new Out<int>();
            for (; col > 0; col--)
            {
                yield return Request.Call(PartyMotion.CanStandAt(g, row << 16 | PartyMotion.CellCentre, col << 16 | PartyMotion.CellCentre, PartyMotion.MoverMissile, free));
                if (free.Value != 0) break;
            }
            var figure = g.Here.Monsters.Find(m => m.Type == MenzoScenes.Companion7Figure);
            if (figure != null)
            {
                figure.Dead = figure.Absent = false;
                figure.Col = col << 16 | PartyMotion.CellCentre;
                figure.Row = row << 16 | PartyMotion.CellCentre;
                figure.Cell = row * g.Here.Data.Width + col;
                g.FiguresChanged++;
            }
            else if (g.Story is ITriggerHooks figures) yield return Request.Call(figures.CreateFigure(MenzoScenes.Companion7Figure, col, row));
            yield return Request.Call(MenzoScenes.Scene19Pictures(g));
        }

        // ------------------------------------------------------------------ after a conversation

        [PortedFrom("menzo-code2", "0x0002ab28")]
        public static void Ended(GameState g, int conversation, uint[] flagsAtStart)
        {
            const int leavers = 0x3f, leftFlag = 0x5b;
            if (OverView.Contains(conversation))
            {
                if (conversation == Leavers)
                {
                    HideFigures(g, leavers);
                    g.SetQuestFlag(leftFlag);
                }
            }
            else
            {
                bool New(int flag) => g.TestQuestFlag(flag) != 0 && (flagsAtStart[flag >> 5] >> (flag & 31) & 1) == 0;
                if (g.TestQuestFlag(3) != 0) g.PendingStoryEvent = 9;
                if (New(0x2d)) g.PendingStoryEvent = 0x1a;
                if (New(0x50)) g.PendingStoryEvent = 0x1b;
            }
            if (conversation == 0x15) g.PendingStoryEvent = 0x21;
            if (conversation == 0x14) g.PendingStoryEvent = 0x23;
        }
    }
}
