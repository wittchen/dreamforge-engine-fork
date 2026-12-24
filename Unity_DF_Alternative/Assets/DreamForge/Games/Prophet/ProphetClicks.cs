// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the locks and their thieves, the fixtures that are clicked, and trapped items. The addresses are the
// original program's (prophet-code2).
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetClicks
    {
        // ------------------------------------------------------------------ locks

        const int ThievesTools = 0x24, UnlockSound = 0x40, PickSound = 0x4a, BreakSound = 0x4b;
        /// <summary>The lines said at a lock: to a wrong key, to the tools where they are no use, by a thief who fails, and whose tools break.</summary>
        const int WrongKey = ProphetInventoryLayout.PlayText + 0x87, NoTools = WrongKey + 1, ThiefFails = WrongKey + 2, ToolsBreak = WrongKey + 3;

        /// <summary>
        /// What the item on the pointer does to a lock. The tools pick every lock but the two of the story: by percentage,
        /// and a thief who failed tries another lock before this one again. A lock that names no key opens to any item, any
        /// other to its key or what holds it. It stays a lock: the key locks again.
        /// </summary>
        [PortedFrom("prophet-code2", "0x0003e72c, 0x0003e48c, 0x0003e4c4")]
        [OriginalBug("DF-E344", "a thief was remembered at a lock only by the last one tried, so two locks in turn let him try both for ever",
                     "he remembers every lock he failed at until he goes up a level (owner, 22 December 2026)", "0x0003e4c4")]
        public static IEnumerable<Request> LockUsed(GameState g, CellRecord lk)
        {
            if (g.HeldItem == -1) yield break;
            if (g.HeldItem == ThievesTools)
            {
                if (g.Level == 2 && lk.X == 1 && lk.Y == 0x13 || g.Level == 0x14 && lk.X == 0x28 && lk.Y == 0xe)
                {
                    yield return Request.Call(ProphetEvents.Anyone(g, NoTools));
                    yield break;
                }
                var hooks = (ProphetHooks)g.Story;
                int cell = lk.Y * g.Here.Data.Width + lk.X;
                bool tried = FindThief(g, hooks, cell, out int member, out int level, out bool any);
                if (tried)
                {
                    if (Dice.Roll(g.Random, 1, 100, 0, 0) <= SkillChance(g.Party[member], level, LockSkill))
                    {
                        Sound(g, PickSound);
                        yield return Request.Call(TriggerScripts.Run(g, lk.Trigger));
                        yield break;
                    }
                    hooks.Failed(g.Party[member], level, g.Level, cell);
                }
                bool breaks = Dice.Roll(g.Random, 1, 20, 0, 0) <= 2;
                if (breaks)
                {
                    g.SetHeldItem(-1, 0);
                    Sound(g, BreakSound);
                }
                if (tried) yield return Request.Call(PartySay.Say(g, member, breaks ? ToolsBreak : ThiefFails));
                else g.PendingStoryEvent = breaks ? 0xa : any ? 0x68 : 0x64;
                yield break;
            }
            bool fits = lk.Arg6 == 0;
            if (!fits && (g.HeldItem == lk.Arg6 || HandUse.HasContents(g, g.HeldItem) && Containers.Holds(g, g.HeldItem, lk.Arg6)))
            {
                fits = true;
                Sound(g, UnlockSound);
            }
            yield return Request.Call(fits ? TriggerScripts.Run(g, lk.Trigger) : ProphetEvents.Anyone(g, WrongKey));
        }

        static void Sound(GameState g, int n) => SoundQueue.Queue(g, g.WorldSoundBase + n, SoundQueue.FullVolume, 1, 2);

        // The first thief who can act and has not failed at this lock; `any`: there is one who can act.
        static bool FindThief(GameState g, ProphetHooks hooks, int cell, out int member, out int level, out bool any)
        {
            any = false;
            for (member = 0; member < GameState.PartySize; member++)
            {
                var c = g.Party[member];
                if (c == null || (c.Status & PartyMotion.CannotAct) != 0) continue;
                for (int slot = 0; slot < Character.Classes; slot++)
                {
                    if (c.ClassIds[slot] != ItemRules.ClassThief) continue;
                    any = true;
                    if (hooks.HasFailed(c, c.Levels[slot], g.Level, cell)) continue;
                    level = c.Levels[slot];
                    return true;
                }
            }
            level = 0;
            return false;
        }

        /// <summary>The columns of the thieves' skills: opening a lock, hiding, finding the trap of an item, and a last one nobody has the skill for.</summary>
        internal const int LockSkill = 0, HideSkill = 1, TrapSkill = 2, LastSkill = 3;

        [PortedFrom("prophet-code2", "0x0003e5d8")]
        static readonly int[] SkillBase = { 25, 20, 20, 15 };
        [PortedFrom("prophet-code2", "0x00094fe4")]
        static readonly int[][] RaceChance = { new int[4], new[] { 0, 5, 0, 0 }, new[] { 5, 15, 5, -5 }, new[] { 5, 5, 10, 0 }, new[] { 10, 0, 15, -5 }, new[] { -5, 10, 0, 0 } };
        /// <summary>By dexterity: 9 and less, 10 to 18, 19 and more.</summary>
        [PortedFrom("prophet-code2", "0x00095094")]
        static readonly int[][] DexterityChance =
        {
            new[] { -10, -10, -10, 0 }, new[] { -5, -5, -10, 0 }, new[] { 0, 0, -5, 0 }, new int[4], new int[4], new int[4], new int[4],
            new[] { 5, 0, 0, 0 }, new[] { 10, 5, 0, 0 }, new[] { 15, 10, 5, 0 }, new[] { 20, 15, 10, 0 },
        };
        [PortedFrom("prophet-code2", "0x00095144, 0x00095154, 0x00095164")]
        static readonly int[] InElvenChain = { -5, -10, -5, 0 }, InHeavierArmour = { -10, -20, -10, 0 }, Unarmoured = { 0, 5, 0, 0 };

        /// <summary>The chance in a hundred of a thief of <paramref name="level"/> (0: no thief) in the skill of <paramref name="column"/>: none in armour that is not a thief's.</summary>
        [PortedFrom("prophet-code2", "0x0003e5d8, 0x00044998")]
        public static int SkillChance(Character c, int level, int column)
        {
            int armour = c.Items[PartyInventory.SlotBody], worn;
            if (armour == -1 || armour >= 0x77 && armour <= 0x7a || armour == 0x8b || armour >= 0x1c6 && armour <= 0x1ca || armour == 0x1cd) worn = Unarmoured[column];
            else if (armour == 0x81) worn = InElvenChain[column];
            else if (armour == 0x7c || armour == 0x1bd) worn = InHeavierArmour[column];
            else if (armour == 0x7b || armour == 0x1bb || armour == 0x1bc) worn = 0;
            else return 0;
            int race = c.Race < RaceChance.Length ? RaceChance[c.Race][column] : 0;
            return 8 * level + SkillBase[column] + race + DexterityChance[Math.Clamp(c.Ability[PartyInventory.Dexterity], 9, 19) - 9][column] + worn;
        }

        /// <summary>Whether member <paramref name="member"/> succeeds in the skill of <paramref name="column"/> this time; who is no thief has the chance of one without a level.</summary>
        [PortedFrom("prophet-code2", "0x0003e5d8, 0x0001ed0c")]
        internal static bool SkillWorks(GameState g, int member, int column)
        {
            var c = g.Party[member];
            int slot = Array.IndexOf(c.ClassIds, ItemRules.ClassThief);
            return Dice.Roll(g.Random, 1, 100, 0, 0) <= SkillChance(c, slot < 0 ? 0 : c.Levels[slot], column);
        }

        // ------------------------------------------------------------------ fixtures

        public const int Egg = 0x54, Chest = 0x55, Supply = 0x88;
        const int ChestPictures = 5, EggPictures = 9, Rations = 10, Ration = 0xcd;

        /// <summary>The pictures of the chest as it opens and of the egg as it hatches (<see cref="DrawTables.MorePoses"/>).</summary>
        internal static IEnumerable<(int State, int Frame)> MorePoses(int fixture)
        {
            int last = fixture == Chest ? ChestPictures : fixture == Egg ? EggPictures : 0;
            for (int i = 1; i <= last; i++) yield return (0, i);
        }

        /// <summary>Whether a click does something to fixture <paramref name="f"/> now.</summary>
        [PortedFrom("prophet-code2", "0x00040bb4")]
        internal static bool Clickable(PlacedObject f) => (f.Type == Egg || f.Type == Chest) && f.Frame == 0 || f.Type == Supply || f.Type == Keyhole;

        /// <summary>A right click on a fixture: an egg hatches and those around it with it, a chest opens, a supply gives food.</summary>
        [PortedFrom("prophet-code2", "0x000400f4")]
        public static IEnumerable<Request> Fixture(GameState g, ProphetHooks hooks, int index, Out<int> handled)
        {
            var f = g.Here.Fixtures[index];
            if (!Clickable(f)) yield break;
            handled.Value = 1;
            if (f.Type == Supply)
            {
                if (hooks.RationsTaken >= Rations)
                {
                    g.PendingStoryEvent = 0xc;
                    yield break;
                }
                hooks.RationsTaken++;
                g.SetHeldItem(Ration, 0);
            }
            else if (f.Type == Keyhole)
            {
                for (int i = 0; i < GameState.PartySize; i++)
                {
                    var c = g.Party[i];
                    if (c == null || c.Status > 0xfff) continue;
                    int hand = c.Items[PartyInventory.SlotHand0] == Key ? 0 : c.Items[PartyInventory.SlotHand1] == Key ? 1 : -1;
                    if (hand < 0) continue;
                    yield return Request.Call(Unlock(g));
                    HandUse.SetHandCooldown(g, i, hand, KeyCooldown);
                    break;
                }
            }
            else if (f.Type == Chest)
            {
                for (int i = 1; i <= ChestPictures; i++)
                {
                    f.Frame = i;
                    yield return Request.Call(ProphetMainLoop.Render(g));
                    yield return Request.Frame(1);
                }
                for (int i = 0; f.Holds != null && i < f.Holds.Length; i++)
                {
                    if (f.Holds[i] == -1) continue;
                    if (g.Here.FloorItems.Count >= FloorItems.Max) g.Here.FloorItems.RemoveAt(0);
                    g.Here.FloorItems.Add(new PlacedObject { Row = f.Row, Col = f.Col, Cell = f.Cell, Type = f.Holds[i] });
                    f.Holds[i] = -1;
                }
            }
            else yield return Request.Call(Hatch(g, f));
        }

        /// <summary>The fixture an item opens, the item, its sound, and how long the hand rests then.</summary>
        internal const int Keyhole = 0xba, Key = 0xce;
        const int KeySound = 0x45, KeyCooldown = 0x12;

        /// <summary>The sound of the item in its place, waited for, then what it opens (scene 0x17, which happens once).</summary>
        [PortedFrom("prophet-code2", "0x0003fcb4, 0x00046e7c")]
        internal static IEnumerable<Request> Unlock(GameState g)
        {
            SoundQueue.Queue(g, g.WorldSoundBase + KeySound, SoundQueue.FullVolume, 0, 1);
            SoundQueue.Flush(g);
            yield return Request.Call(SoundQueue.WaitEnd(g));
            yield return Request.Call(ProphetFilmsRun.Play(g, 0x17));
        }

        [PortedFrom("prophet-code2", "0x000400f4, 0x0001014c")]
        static IEnumerable<Request> Hatch(GameState g, PlacedObject egg)
        {
            yield return Request.Call(HatchOne(g, egg));
            for (;;)
            {
                var next = g.Here.Fixtures.Find(f => f.Type == Egg && f.Frame == 0 && Math.Abs((f.Row >> 16) - (egg.Row >> 16)) <= 2 && Math.Abs((f.Col >> 16) - (egg.Col >> 16)) <= 2);
                if (next == null) yield break;
                yield return Request.Call(HatchOne(g, next));
            }
        }

        static IEnumerable<Request> HatchOne(GameState g, PlacedObject egg)
        {
            const int hatched = 0x11;
            int growl = g.TypeNumbered(hatched).Growl;
            if (growl >= 0) SoundQueue.Queue(g, g.MonsterSoundBase + growl, SoundQueue.FullVolume, 0, 0);
            for (int i = 1; i <= EggPictures; i++)
            {
                egg.Frame = 1;
                egg.WideFrame = i;
                yield return Request.Call(ProphetMainLoop.Render(g));
                yield return Request.Frame(1);
            }
            g.Here.Fixtures.Remove(egg);
            var m = ProphetHooks.Create(g, hatched, egg.Col, egg.Row);
            for (int i = 0; m != null && egg.Holds != null && i < egg.Holds.Length; i++) m.Walk.Carried[i] = egg.Holds[i];
        }

        // ------------------------------------------------------------------ trapped items

        /// <summary>
        /// A floor item's bit: taking it sets off a trap. The original's is 0x10 of its own floor record, where the engine's
        /// record has the picture's direction, so here it lies above the sixteen bits of that record.
        /// </summary>
        public const int TrappedBit = 0x10000;
        const int WardEffect = 0x33;

        /// <summary>A trapped item: 1d7 to every member, unless one of them is warded; the ward is used up.</summary>
        [PortedFrom("prophet-code2", "0x0003fc3c")]
        [OriginalBug("DF-E345", "the ward against a trapped item was never used up, as in Menzoberranzan it is", "it goes with the first trap (owner, 22 December 2026)", "0x0003fc3c")]
        public static IEnumerable<Request> Trap(GameState g, PlacedObject item)
        {
            if ((item.StateBits & TrappedBit) == 0) yield break;
            item.StateBits &= ~TrappedBit;
            foreach (var c in g.Party)
                if (c != null && c.Status < 0x1000 && c.HasEffect(WardEffect))
                {
                    c.Effects2 &= ~(1 << WardEffect - Character.FirstWordEffects);
                    yield break;
                }
            for (int i = 0; i < GameState.PartySize; i++)
                if (g.Party[i] != null && g.Party[i].Status < CombatRules.StatusDead)
                    yield return Request.Call(CombatFlow.DamageMember(g, i, Dice.Roll(g.Random, 1, 7, 0, 0)));
        }
    }
}
