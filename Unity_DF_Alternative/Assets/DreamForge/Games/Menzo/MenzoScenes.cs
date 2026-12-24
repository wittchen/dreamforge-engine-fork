// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the scenes of the story that have a film's number but no file (0x00027964). They play in the view: pictures
// drawn over it, the party led a few steps, figures and doors moved.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoScenes
    {
        /// <summary>Whether <paramref name="number"/> is a scene and no film.</summary>
        [PortedFrom("menzo-code2", "0x00027ac8")]
        public static bool Is(int number) => number == 2 || number == 0xc || number == 0xd || number > 0x13;

        /// <summary>
        /// Plays scene <paramref name="number"/>. <paramref name="effect"/> holds the number whose effect on the game follows
        /// (<see cref="MenzoStory"/>); scene 13 changes it when it shows film 9 instead of its own.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00027964")]
        public static IEnumerable<Request> Run(GameState g, int number, Out<int> effect)
        {
            switch (number)
            {
                case 2: return Figurine(g);
                case 0xc: return Descent(g);
                case 0xd: return Departure(g, effect);
                case 0x14: g.Here.Data.SetWallType(0x36, 0x37, 0); g.WallsChanged++; break;
                case 0x15: g.Here.Data.SetWallType(0x38, 0x34, 0); g.WallsChanged++; break;
                case 0x16: g.Here.Data.SetWallType(0x15, 0x12, 0); g.WallsChanged++; break;
                case 0x17: g.Here.Data.SetWallType(0x1b, 0xf, 0); g.WallsChanged++; break;
                case 0x18: Disguise(g); break;
                case 0x19: return Scene19(g);
                case 0x1a: return Scene1A(g);
                case 0x1d: MenzoView.StartGate(g); break;
                case 0x1e: return Scene1E(g);
                case 0x1f: OpenDoor(g); break;
                case 0x20: return Scene20(g);
                case 0x21: return Scene21(g);
            }
            return Array.Empty<Request>();
        }

        /// <summary>The pictures over the view (RES9 from the view pictures' base): how far down and right of the view's corner each stands.</summary>
        [PortedFrom("menzo-code2", "0x00068940")]
        static readonly (int Row, int Col)[] PictureAt =
        {
            (187, 228), (70, 208), (74, 182), (70, 188), (74, 187), (72, 177), (70, 172), (74, 164), (75, 149), (75, 149), (75, 147),
            (0, 59), (0, 63), (0, 66), (0, 70), (0, 77), (0, 85), (0, 95), (16, 101), (35, 110), (55, 118), (81, 121), (112, 137), (143, 146),
            (149, 147), (151, 147), (149, 147), (167, 144), (166, 147), (122, 148), (124, 140), (161, 144), (160, 148), (160, 148), (160, 148),
            (123, 101), (115, 94), (107, 93), (98, 86), (84, 80), (66, 70), (66, 70), (66, 70), (66, 70), (66, 70), (63, 70), (43, 70), (21, 70), (15, 60),
            (103, 51), (103, 51), (103, 51), (103, 51), (103, 51), (103, 51),
        };

        /// <summary>How many pictures the scenes have.</summary>
        public static int PictureCount => PictureAt.Length;

        /// <summary>The first picture of the descent, of the figurine's scene and of the departure; the ticks each stands, and those of the two that stand longer.</summary>
        const int DescentPictures = 0, FigurinePictures = 0x23, DeparturePictures = 0x31, PictureTicks = 5, LongTicks = 0x24;

        /// <summary>The pictures from <paramref name="first"/> up to <paramref name="end"/> over the view, one after the other, while the world stands.</summary>
        [PortedFrom("menzo-code2", "0x0002607c, 0x0002629c, 0x00026c74")]
        static IEnumerable<Request> Pictures(GameState g, int first, int end, int soundAtFirst = -1)
        {
            for (int n = first; n < end; n++)
            {
                Ticks.FrameMark(g);
                ShowPicture(g, n);
                if (n == first && soundAtFirst >= 0) SoundQueue.Play(g, soundAtFirst);
                yield return Request.Frame(n == 10 || n == 0x22 ? LongTicks : PictureTicks);
            }
            ViewPicture.Show(g, -1);
        }

        static void ShowPicture(GameState g, int n) => ViewPicture.Show(g, n, ViewPicture.Row + PictureAt[n].Row, ViewPicture.Col + PictureAt[n].Col);

        /// <summary>One drawn frame of the world.</summary>
        [NotOriginal(NotOriginalKind.Addition, "the frame stands the main loop's ticks; the original showed it as long as the machine took for the next")]
        static IEnumerable<Request> Frame(GameState g)
        {
            Ticks.FrameMark(g);
            yield return Request.Call(MenzoMainLoop.WorldStepAndRender(g));
            yield return Request.Frame(g.FrameTicks);
        }

        /// <summary>The figurine wakes, over the view, with the sound of it.</summary>
        [PortedFrom("menzo-code2", "0x0002629c")]
        [NotOriginal(NotOriginalKind.Addition, "the original first widens a view the player has made smaller; here it always has its full size")]
        static IEnumerable<Request> Figurine(GameState g)
        {
            int active = g.WorldActive;
            g.WorldActive = 0;
            yield return Request.Call(Pictures(g, FigurinePictures, DeparturePictures, g.UiSoundBase + 0x1f));
            g.WorldActive = active;
        }

        /// <summary>The party turns to the south and is led to row 27, then what comes to meet it there.</summary>
        [PortedFrom("menzo-code2", "0x0002607c")]
        static IEnumerable<Request> Descent(GameState g)
        {
            int active = g.WorldActive;
            g.WorldActive = 0;
            g.PartyX = g.PartyX & ~0xFFFF | PartyMotion.CellCentre;
            g.PartyY = g.PartyY & ~0xFFFF | PartyMotion.CellCentre;
            MusicPlayer.PlayFade(g, 0x28, 0, g.Music.FadeTime);
            while (g.Facing != 180)
            {
                int off = 180 - g.Facing;
                g.Facing = Math.Abs(off) < 19 ? 180 : g.Facing + Math.Sign(off) * 18;
                yield return Request.Call(Frame(g));
            }
            while (g.PartyY >> 16 > 0x1b)
            {
                g.PartyY -= 0x10000;
                yield return Request.Call(Frame(g));
            }
            yield return Request.Call(Pictures(g, DescentPictures, FigurinePictures));
            g.WorldActive = active;
            yield return Request.Call(Conversation.Start(g, MenzoConversations.Descent));
        }

        /// <summary>
        /// Scene 13, once: with quest flag 0x42 (and 0x1c) through a scene in the view and film 9, with
        /// 0x43 with film 13. Four items are taken.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00026dac, 0x00026e68")]
        static IEnumerable<Request> Departure(GameState g, Out<int> effect)
        {
            bool first = g.TestQuestFlag(0x42) != 0;
            if (g.TestQuestFlag(MenzoStory.SeenFlag) != 0 || !first && g.TestQuestFlag(0x43) == 0 || first && g.TestQuestFlag(0x1c) == 0) yield break;
            g.SetQuestFlag(MenzoStory.SeenFlag);
            if (first)
            {
                effect.Value = 9;
                int active = g.WorldActive;
                g.WorldActive = 0;
                while (g.Facing != 90)
                {
                    g.Facing -= 15;
                    if (g.Facing < 90) g.Facing = 90;
                    yield return Request.Call(Frame(g));
                }
                yield return Request.Call(PartyMotion.Teleport(g, g.PartyX >> 16, g.PartyY >> 16, 10, 8, 0, 0x2a, keepMusic: true));
                ShowPicture(g, DeparturePictures);
                yield return Request.Call(Frame(g));
                yield return Request.Call(Pictures(g, DeparturePictures, PictureCount));
                g.WorldActive = active;
                yield return Request.Call(MenzoStory.ToBlack(g));
                yield return Request.Call(MenzoStory.Film(g, 9));
            }
            else
            {
                g.SetQuestFlag(0x39);
                yield return Request.Call(MenzoStory.Film(g, 0xd));
            }
            if (PartyInventory.HasItem(g, 0x7a)) yield return Request.Call(MenzoEvents.ItemLeft(g));
            foreach (int item in new[] { 0x7a, 0xa3, 0xa4, 0xa5 }) PartyInventory.RemoveItem(g, item);
        }

        /// <summary>Scene 0x1a: the type before and after it, its hit points; the type whose pictures it and scene 0x19 show, and their number; the type after scene 0x19.</summary>
        const int Before1A = 0x24, After1A = 0xb, After1AHp = 0x41, ChangePictures = 0x26, Changes = 10, After19 = 4;
        /// <summary>How many pictures scene 0x1a shows of the first type; the picture the change begins with there and in scene 0x19.</summary>
        const int Stirs = 8, First1A = 4, First19 = 0xe;
        /// <summary>The figure type of companion 7.</summary>
        public const int Companion7Figure = 0x4a;

        /// <summary>Scene 0x1a: a companion's line, eight pictures of the first figure of its type, and its new type.</summary>
        [PortedFrom("menzo-code2", "0x000267e4")]
        static IEnumerable<Request> Scene1A(GameState g)
        {
            int dwarf = MenzoConversations.Find(g, MenzoConversations.Dwarf);
            if (dwarf >= 0) yield return Request.Call(PartySay.Say(g, dwarf, 0x211, 0x48));
            var figure = g.Here.Monsters.Find(f => f.Type == Before1A);
            if (figure == null) yield break;
            var stirs = g.TypeNumbered(Before1A);
            for (int k = 0; k < Stirs; k++)
            {
                yield return Request.Call(Frame(g));
                stirs.ImageBase++;
            }
            stirs.ImageBase -= Stirs;
            yield return Request.Call(Becomes(g, figure, First1A, After1A));
        }

        /// <summary>Scene 0x19, at the end of a conversation: its screen goes, then <see cref="Scene19Pictures"/>.</summary>
        [PortedFrom("menzo-code2", "0x0002663c")]
        static IEnumerable<Request> Scene19(GameState g)
        {
            yield return Request.Call(MenzoStory.FadeOut(g));
            g.Screen.Pages.Close();
            g.ScreenPalette = SpellBookScreen.NoPalette;
            g.PaletteFadesIn = g.PaletteFadesOut;
            yield return Request.Call(Scene19Pictures(g));
        }

        /// <summary>The pictures of scene 0x19 on the first figure of <see cref="Companion7Figure"/>, with a sound, while the world stands.</summary>
        [PortedFrom("menzo-code2", "0x0002663c")]
        internal static IEnumerable<Request> Scene19Pictures(GameState g)
        {
            var figure = g.Here.Monsters.Find(f => f.Type == Companion7Figure);
            if (figure == null) yield break;
            int active = g.WorldActive;
            g.WorldActive = 0;
            yield return Request.Call(Becomes(g, figure, First19, After19));
            g.WorldActive = active;
        }

        /// <summary>Figure <paramref name="figure"/> goes through the pictures of the change from <paramref name="first"/> on and is then of type <paramref name="type"/>, facing the party, with nothing on it.</summary>
        [PortedFrom("menzo-code2", "0x00026528")]
        static IEnumerable<Request> Becomes(GameState g, PlacedObject figure, int first, int type)
        {
            figure.Type = ChangePictures;
            var changes = g.TypeNumbered(ChangePictures);
            for (int k = 0; k < Changes; k++)
            {
                changes.ImageBase = first + k;
                if (figure.Walk != null) figure.Walk.Frame = 0;
                g.FiguresChanged++;
                if (k == 0 && type == After19) SoundQueue.Play(g, 0x160);
                yield return Request.Call(Frame(g));
            }
            var becomes = g.TypeNumbered(type);
            figure.Type = type;
            figure.Flags = becomes.Flags;
            figure.Hp = type == After1A ? After1AHp : (short)Dice.Roll(g.Random, becomes.HitDice, 8, 0, 0);
            figure.Walk = new FigureWalkState { Angle = FigureWalk.Bearing(figure.Row, figure.Col, g.PartyY, g.PartyX) % 360 };
            g.FiguresChanged++;
        }

        /// <summary>What a figure of type <paramref name="type"/> goes through and is after scene 0x1a or 0x19.</summary>
        internal static IEnumerable<StoryShape> Becomes(GameState g, int type)
        {
            if (type != Before1A && type != Companion7Figure) yield break;
            bool stirs = type == Before1A;
            for (int k = 0; stirs && k < Stirs; k++) yield return new StoryShape(SpriteKind.Monster, type, g.TypeNumbered(type).ImageBase + k);
            for (int k = 0; k < Changes; k++) yield return new StoryShape(SpriteKind.Monster, ChangePictures, (stirs ? First1A : First19) + k);
            yield return new StoryShape(SpriteKind.Monster, stirs ? After1A : After19);
        }

        /// <summary>The bit of a disguised member's status.</summary>
        internal const int StatusDisguised = 0x20;

        /// <summary>
        /// Every member gets the face of another people (<see cref="Character.DisguisePortrait"/>), one of that people keeps
        /// its own, and four spells it can cast without a book.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00026bb0")]
        static void Disguise(GameState g)
        {
            const int firstMan = 0x24, firstWoman = 0x1e, flag = 0x23;
            int man = firstMan, woman = firstWoman;
            foreach (var c in g.Party)
            {
                if (c == null || (c.Status & ItemRules.StatusGone) != 0) continue;
                c.Status |= StatusDisguised;
                c.DisguisePortrait = c.Race == MenzoSpells.OwnPeople ? c.Portrait : c.Sex == 0 ? man++ : woman++;
                MenzoSpells.CastsUnread(c, 13, 4);
            }
            g.SetQuestFlag(flag);
        }

        /// <summary>Scene 0x1e: a remark and a voice over a dark view, the rule for one companion, and two flags.</summary>
        [PortedFrom("menzo-code2", "0x0002687c")]
        [OriginalBug("DF-E585", "the scene's voice was asked for by its bare number, without the place where the voices begin, which can be another line",
                     "it is counted from there as every other voice (Thomas, 23 December 2026)", "0x0002687c")]
        static IEnumerable<Request> Scene1E(GameState g)
        {
            if (g.TestQuestFlag(1) == 0) yield break;
            Ticks.FrameMark(g);
            ViewPicture.Black(g);
            yield return Request.Call(MenzoEvents.RemarkOfScene1E(g));
            SoundQueue.PlayVoice(g, g.Dialogue.VoiceSoundBase + 0x2c);
            yield return Request.Call(SoundQueue.WaitEnd(g));
            yield return Request.Frame(0x36);
            int member = MenzoStory.MemberNamed(g, MenzoStory.FigurineOwner);
            if (member >= 0) yield return Request.Call(MenzoStory.Leaves(g, member, 0x15, 0x16, MenzoStory.Figurine, MenzoStory.FigurineAwake));
            g.PendingStoryEvent = 7;
            ViewPicture.Show(g, -1);
            yield return Request.Call(Frame(g));
            g.ClearQuestFlag(1);
            g.SetQuestFlag(0xb);
        }

        /// <summary>With both items the party opens a door that is not otherwise to be opened.</summary>
        [PortedFrom("menzo-code2", "0x000269e0")]
        static void OpenDoor(GameState g)
        {
            const int col = 0x30, row = 0x23;
            if (g.TestQuestFlag(0x4d) != 0) return;
            if (!PartyInventory.HasItem(g, 0x8b) || !PartyInventory.HasItem(g, 0x76))
            {
                g.PendingStoryEvent = 0x15;
                return;
            }
            var door = g.Here.Objects.Find(col, row);
            if (door != null)
            {
                byte saved = door.Flags;
                door.Flags |= 0x04;
                if (g.Here.Doors.TryToggle(door, PartyMotion.DoorwayClear(g, col, row))) WorldClicks.DoorSound(g, door);
                door.Flags = (byte)(door.Flags & ~0x04 | saved & 0x04);
            }
            g.SetQuestFlag(0x4d);
        }

        /// <summary>Scene 0x20: an item on the floor, and the container it goes into.</summary>
        const int Item20 = 0xa4, Container20 = 24;

        /// <summary>Scene 0x20: an item goes from the floor into a container, and four figures are added.</summary>
        [PortedFrom("menzo-code2", "0x00026a74")]
        static IEnumerable<Request> Scene20(GameState g)
        {
            g.PendingStoryEvent = 0x25;
            int at = g.Here.FloorItems.FindIndex(i => i.Type == Item20);
            if (at >= 0)
            {
                g.Here.FloorItems.RemoveAt(at);
                g.FiguresChanged++;
            }
            if (Container20 < g.Containers.Length) g.Containers[Container20].Slots[0] = Item20;
            g.SetQuestFlag(0x4b);
            if (!(g.Story is ITriggerHooks figures)) yield break;
            yield return Request.Call(figures.CreateFigure(0x1e, 0x20, 2));
            yield return Request.Call(figures.CreateFigure(0x19, 0x22, 1));
            yield return Request.Call(figures.CreateFigure(0x19, 0x22, 2));
            yield return Request.Call(figures.CreateFigure(0x19, 0x1b, 1));
        }

        /// <summary>What each of the four figures of scene 0x21 carries, and drops when it dies.</summary>
        const int Item21 = 0x5a;

        /// <summary>Scene 0x21, once: four figures are added, each with an item.</summary>
        [PortedFrom("menzo-code2", "0x00026b00")]
        static IEnumerable<Request> Scene21(GameState g)
        {
            if (g.TestQuestFlag(0x52) != 0 || g.TestQuestFlag(0x4e) == 0 || !(g.Story is ITriggerHooks figures)) yield break;
            g.SetQuestFlag(0x52);
            foreach (var (col, row) in new[] { (0x1b, 6), (0x1d, 6), (0x1e, 5), (0x1b, 2) })
            {
                yield return Request.Call(figures.CreateFigure(0x19, col, row));
                foreach (var f in g.Here.Monsters)
                    if (f.Type == 0x19 && f.Walk != null && f.Col >> 16 == col && f.Row >> 16 == row) f.Walk.Carried[0] = Item21;
            }
        }
    }
}
