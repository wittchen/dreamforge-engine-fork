// SPDX-License-Identifier: GPL-3.0-only
// Stone Prophet: the play screen and the clicks. The addresses are the original program's (prophet-code2).
using System;
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class ProphetScreen
    {
        /// <summary>The first picture set in RES2 (INIT entry 6), and how many pictures one set has.</summary>
        internal const int Set = 95, SetSize = 32;

        // A box by its first and last column and row.
        static ScreenBox Box(int x0, int y0, int x1, int y1) => new ScreenBox(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        static MoveZone Zone(int x0, int y0, int x1, int y1, Move m, int intent, int sense) => new MoveZone(Box(x0, y0, x1, y1), m, intent, sense);

        /// <summary>
        /// The click areas and the movement zones: Menzoberranzan's, with a movement panel and a menu area of its own. The
        /// zones share their edges; the first one counts.
        /// </summary>
        [PortedFrom("prophet-code2", "0x00040678, 0x0003610c, 0x000364a4")]
        [NotOriginal(NotOriginalKind.Placeholder, "the options open the engine's menu until the game's own screen is there; the quick save, the quick load and the automap come with their stages")]
        static PlayScreenControls Controls()
        {
            var m = MenzoScreen.Layout.Controls;
            return new PlayScreenControls
            {
                Areas = Areas(m.Areas),
                PanelZones = new[]
                {
                    Zone(136, 286, 152, 310, Move.ForwardTurnLeft, 4, -1), Zone(152, 286, 168, 310, Move.Forward, 3, -1), Zone(168, 286, 184, 310, Move.ForwardTurnRight, 4, 1),
                    Zone(136, 310, 152, 334, Move.TurnLeft, 1, -1), Zone(152, 310, 168, 334, Move.Forward, 0, -1), Zone(168, 310, 184, 334, Move.TurnRight, 1, 1),
                    Zone(136, 334, 152, 358, Move.StrafeLeft, 2, -1), Zone(152, 334, 168, 358, Move.Back, 0, 1), Zone(168, 334, 184, 358, Move.StrafeRight, 2, 1),
                },
                ViewZones = m.ViewZones, DeferBelowRow = m.DeferBelowRow, MenuEdgeRow = m.MenuEdgeRow, UseCursor = m.UseCursor,
            };
        }

        static ClickArea[] Areas(ClickArea[] menzo)
        {
            var kept = Array.FindAll(menzo, a => a.Action != ScreenAction.GameMenu && a.Action != ScreenAction.MovePanel && a.Action != ScreenAction.QuickSave && a.Action != ScreenAction.QuickLoad);
            var areas = new ClickArea[kept.Length + 2];
            kept.CopyTo(areas, 0);
            areas[kept.Length] = new ClickArea(Box(136, 285, 184, 358), ScreenAction.MovePanel);
            areas[kept.Length + 1] = new ClickArea(Box(145, 366, 176, 381), ScreenAction.GameMenu);
            return areas;
        }

        /// <summary>The peoples whose bare hands and caster icon are their own.</summary>
        const int Beast = 7, Changed = 8, Wrapped = 9;

        /// <summary>The picture of a bare hand of the peoples with their own ones, or -1.</summary>
        [PortedFrom("prophet-code2", "0x00040d9c")]
        static int OwnBareHand(DreamForge.Formats.Character c)
        {
            switch (c.Race)
            {
                case Beast: return 0x48;
                case Changed: return c.Portrait == 0x3a ? 0x44 : c.Portrait + 0xe;
                case Wrapped: return c.Items[PartyInventory.SlotBody] == -1 ? 0x46 : 0x47;
                default: return -1;
            }
        }

        // The tints of the hands and portraits for the states 0 to 6: 0 eight and 1 four shades darker within the ramp of 16
        // colours, 2 as it is, 3 to 6 everything in one ramp by its place in its own.
        [PortedFrom("prophet-code2", "0x0003ac70, 0x0003b9a4, 0x00040ec0")]
        [NotOriginal(NotOriginalKind.Inferred, "worked out by the rule the original's tables follow (0x0008e447); in its one-ramp tables a colour is up to two shades off this, and the mixed colours of ramp 0xe0, " +
                                               "which it gives to the nearest others, are grey here")]
        static byte[] HandTints()
        {
            const int Ramp = 16, Mixed = 0xe0;
            int[] ramps = { 0x70, 0, 0x90, 0x60 };
            var t = new byte[(3 + ramps.Length) * 256];
            for (int i = 0; i < 256; i++)
            {
                int at = i % Ramp, ramp = i - at;
                t[i] = (byte)(ramp == Mixed ? 2 : ramp + Math.Max(at - 8, 0));
                t[256 + i] = (byte)(ramp == Mixed ? 8 : ramp + Math.Max(at - 4, 0));
                t[2 * 256 + i] = (byte)i;
                for (int k = 0; k < ramps.Length; k++) t[(3 + k) * 256 + i] = (byte)(ramps[k] + (ramp == Mixed ? 11 : at));
            }
            return t;
        }

        /// <summary>The play screen: a frame of one picture per set, the compass band, and the party strip with a second bar for the water.</summary>
        [PortedFrom("prophet-code2", "0x0003c144, 0x00039fec, 0x0003be04, 0x0003dd04, 0x00040ec0")]
        public static readonly PlayScreenLayout Layout = new PlayScreenLayout
        {
            Group = 2, Entry = Set + 5, SetStride = SetSize, ShiftColours = false,
            PortraitBoxes = MenzoScreen.Layout.PortraitBoxes,
            Strip = new PartyStripLayout
            {
                Columns = new[] { 0, 53, 211, 264 }, Tops = new[] { 275, 264, 264, 275 },
                Group = 2, SetStride = SetSize,
                EmptyEntry = Set + 8, EmptyAt = (4, 37), BackgroundEntry = -1, EmptyHandsBlack = true,
                CasterEntry = Set + 0xa, CasterIconEntries = true, CasterIcons = MenzoScreen.Layout.Strip.CasterIcons, CasterAt = (20, 1),
                OwnCasterIcon = c => c.Race == Beast ? 2 : -1,
                BareHandEntry = 0x44, BareHandEntries = true, BareHandMask = new[] { 0x42088000, 0x00080100 }, BareHandMaskHigh = new[] { 0x2000, 0x0400 }, OwnBareHand = OwnBareHand,
                PortraitAt = (4, 37), PortraitWidth = 48, PortraitHeight = 80,
                EffectsFrameColour = 0x43, ConditionFrameColour = 0x53, ConditionBits = 0x1F18,
                HurtEntry = 12 + 0x28, HurtByWounds = true, HurtTextY = 36,
                BarFullColour = 0x0F, BarColour = 0xEF, BarLowColour = 0xB5,
                WaterBarAt = (47, 37), WaterFull = 48, WaterColour = 0xE4,
                HandX = new[] { 4, 36 },
                MirroredFirst = 0x4D, MirroredLast = 0x56,
                HandTints = HandTints(), ActiveHandColour = 0x43, ReadyEntry = 12 + 0x5C, ReadyTextY = 12, DamageFont = 1,
            },
            CursorEntry = 12 + 0x2F,
            Compass = new CompassLayout { Group = 2, Entry = Set + 4, SetStride = SetSize, Window = new ScreenBox(140, 266, 40, 14), FixedCorners = false, ShadedEdges = false },
            Message = new MessageLineLayout { Box = new ScreenBox(0x38, 0x17f, 0xd0, 0x11), SavedRows = 0x11, TextRow = 0x183, Font = 0, Centred = true },
            Controls = Controls(),
            Own = ProphetHeight.Draw,
        };

        /// <summary>The click rules' numbers. The area of a switch or a lock is in its cell record.</summary>
        [PortedFrom("prophet-code2", "0x0003e2a0, 0x0003e3f8, 0x0003e72c, 0x00040678, 0x0003f570, 0x0003fa44, 0x0003fbc4")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the messages (an item picked up, step mode on and off) is the engine's own; the hand shows only from the size on at which the click works")]
        [NotOriginal(NotOriginalKind.Placeholder, "the texts spoken before a wall come with the conversations")]
        public static readonly ClickTables Clicks = new ClickTables
        {
            ByRecord = true,
            ClickMinScale = MenzoDrawList.ItemClickMinScale, PointerMinScale = MenzoDrawList.ItemClickMinScale,
            SwitchSoundDefault = 1, DoorSoundDefault = 0x3C, UnlockSound = 0x40, ThievesTools = 0x24,
            LockUsed = ProphetClicks.LockUsed, DoorTouched = ProphetItemUse.DoorTouched,
            SpokenFrom = 0x1E,
            PickUpMessage = "Picked up ", SteppingOn = "Step mode on", SteppingOff = "Step mode off",
        };
    }
}
