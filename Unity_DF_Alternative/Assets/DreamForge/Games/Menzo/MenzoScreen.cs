// SPDX-License-Identifier: GPL-3.0-only
// Menzoberranzan: the play screen and the clicks. The addresses are the original program's (menzo-code2).
using DreamForge.Core;
using DreamForge.Simulation;

namespace DreamForge.Games
{
    public static class MenzoScreen
    {
        /// <summary>The first picture set in RES2 (INIT entry 6), and how many pictures one set has.</summary>
        internal const int Set = 94, SetSize = 31;

        // A box by its first and last column and row.
        static ScreenBox Box(int x0, int y0, int x1, int y1) => new ScreenBox(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        static ClickArea Hand(int x, int y, int member, int hand) => new ClickArea(new ScreenBox(x, y, 16, 32), ScreenAction.Hand, member, hand);
        static ClickArea Caster(int x, int y, int member) => new ClickArea(new ScreenBox(x, y, 16, 32), ScreenAction.Caster, member);
        static ClickArea Portrait(int x, int y, int member) => new ClickArea(new ScreenBox(x, y, 48, 80), ScreenAction.Portrait, member);
        static MoveZone Zone(int x0, int y0, int x1, int y1, Move m, int intent, int sense) => new MoveZone(Box(x0, y0, x1, y1), m, intent, sense);

        /// <summary>
        /// The click areas in the original's order, and the movement zones. The area of the automap
        /// is not built yet: a click there does nothing.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00037800, 0x00038928")]
        [NotOriginal(NotOriginalKind.Placeholder, "the options open the engine's menu until the game's own screen is there")]
        static readonly PlayScreenControls Controls = new PlayScreenControls
        {
            Areas = new[]
            {
                new ClickArea(new ScreenBox(32, 4, 256, 256), ScreenAction.View),
                Hand(4, 276, 0, 0), Caster(20, 276, 0), Hand(36, 276, 0, 1), Portrait(4, 312, 0),
                Hand(57, 265, 1, 0), Caster(73, 265, 1), Hand(89, 265, 1, 1), Portrait(57, 301, 1),
                Hand(215, 265, 2, 0), Caster(231, 265, 2), Hand(247, 265, 2, 1), Portrait(215, 301, 2),
                Hand(268, 276, 3, 0), Caster(284, 276, 3), Hand(300, 276, 3, 1), Portrait(268, 312, 3),
                new ClickArea(Box(140, 266, 181, 279), ScreenAction.StepToggle),    // the compass
                new ClickArea(Box(136, 292, 183, 365), ScreenAction.MovePanel),
                new ClickArea(Box(112, 268, 127, 291), ScreenAction.Menu),          // the options
                new ClickArea(Box(112, 297, 127, 320), ScreenAction.QuickSave), new ClickArea(Box(112, 355, 127, 378), ScreenAction.QuickLoad),
                new ClickArea(Box(5, 6, 24, 15), ScreenAction.GameMenu), new ClickArea(Box(295, 6, 314, 15), ScreenAction.GameMenu)
            },
            PanelZones = new[]
            {
                Zone(136, 292, 150, 316, Move.ForwardTurnLeft, 4, -1), Zone(152, 292, 166, 316, Move.Forward, 3, -1), Zone(168, 292, 183, 316, Move.ForwardTurnRight, 4, 1),
                Zone(136, 318, 150, 340, Move.TurnLeft, 1, -1), Zone(152, 318, 166, 340, Move.Forward, 0, -1), Zone(168, 318, 183, 340, Move.TurnRight, 1, 1),
                Zone(136, 342, 150, 365, Move.StrafeLeft, 2, -1), Zone(152, 342, 166, 365, Move.Back, 0, 1), Zone(168, 342, 183, 365, Move.StrafeRight, 2, 1),
            },
            ViewZones = new[]
            {
                Zone(17, 4, 116, 88, Move.ForwardTurnLeft, 4, -1), Zone(117, 4, 202, 88, Move.Forward, 0, -1), Zone(203, 4, 287, 88, Move.ForwardTurnRight, 4, 1),
                Zone(17, 88, 116, 174, Move.TurnLeft, 1, -1), Zone(203, 88, 287, 174, Move.TurnRight, 1, 1),
                Zone(17, 175, 116, 259, Move.StrafeLeft, 2, -1), Zone(117, 175, 202, 259, Move.Back, 0, 1), Zone(203, 175, 287, 259, Move.StrafeRight, 2, 1),
            },
            DeferBelowRow = 0x109,
            MenuEdgeRow = -1,
            UseCursor = 11,
        };

        /// <summary>
        /// The caster icon per caster kind (bits 1 and 2 the two kinds of book, 4, 8 and 16 the three lesser ones): each
        /// alone has its icon, one of the lesser two together with another kind a double one.
        /// </summary>
        [PortedFrom("menzo-code2", "0x000378e0")]
        [OriginalBug("DF-E244", "a member who casts both kinds of spells and nothing else has no caster icon: the program compares where it should set the icon's number",
                     "the fifth icon, the one no other kind uses", "0x000378e0")]
        static int CasterIcon(int kinds)
        {
            if ((kinds & 0x18) != 0) return (kinds & 3) == 3 ? 8 : (kinds & 4) != 0 ? 7 : (kinds & 1) != 0 ? 6 : (kinds & 2) != 0 ? 5 : 2;
            switch (kinds)
            {
                case 1: return 1;
                case 2: return 0;
                case 3: return 4;
                case 4: return 3;
                default: return -1;
            }
        }

        static int[] CasterIcons()
        {
            var icons = new int[32];
            for (int kinds = 0; kinds < icons.Length; kinds++) icons[kinds] = CasterIcon(kinds);
            return icons;
        }

        // The tints of the hands, portraits and caster icons for the states 0 to 5, worked out by the rule the original's tables follow:
        // busy or dead 8 shades darker, 1 four shades darker, 2 as it is, and three states in one ramp of 24 colours each.
        [PortedFrom("menzo-code2", "0x000314f4, 0x0003218c")]
        static byte[] HandTints()
        {
            const int Ramp = 24;
            var t = new byte[6 * 256];
            for (int i = 0; i < 256; i++)
            {
                t[i] = (byte)System.Math.Max(i - 8, 0);
                t[256 + i] = (byte)System.Math.Max(i - 4, 0);
                t[2 * 256 + i] = (byte)i;
                t[3 * 256 + i] = (byte)(0x78 + i % Ramp);
                t[4 * 256 + i] = (byte)(i % Ramp);
                t[5 * 256 + i] = (byte)(0x60 + i % Ramp);
            }
            return t;
        }

        /// <summary>
        /// The play screen: a frame of one picture per set, the compass band, and the party strip, whose outer columns
        /// stand lower than the inner ones.
        /// </summary>
        [PortedFrom("menzo-code2", "0x00032a30, 0x00032e50, 0x000321f4, 0x0003cd4c, 0x00030724")]
        public static readonly PlayScreenLayout Layout = new PlayScreenLayout
        {
            Group = 2, Entry = Set + 1, SetStride = SetSize, ShiftColours = false,
            PortraitBoxes = new[]
            {
                new ScreenBox(4, 312, 48, 80), new ScreenBox(57, 301, 48, 80), new ScreenBox(215, 301, 48, 80), new ScreenBox(268, 312, 48, 80),
            },
            Strip = new PartyStripLayout
            {
                Columns = new[] { 0, 53, 211, 264 }, Tops = new[] { 275, 264, 264, 275 },
                Group = 2, SetStride = SetSize,
                EmptyEntry = Set + 0xd, BackgroundEntry = Set + 0x1a, BackgroundStep = 1,
                CasterEntry = Set + 0x11, CasterIconEntries = true, CasterIcons = CasterIcons(),
                BareHandEntry = 0x44, BareHandEntries = true, BareHandMask = new[] { 0x42028000, 0x8008 }, BareHandPlainBits = 0x80,
                EmptyAt = (4, 1), BackgroundAt = (2, 36), PortraitAt = (4, 37), CasterAt = (20, 1),
                PortraitWidth = 48, PortraitHeight = 80,
                EffectsFrameColour = 0x43, ConditionFrameColour = 0x53, ConditionBits = 0x1E10,
                HurtEntry = 51, HurtByWounds = true, HurtTextY = 36,
                BarFullColour = 0x17,
                HandX = new[] { 4, 36 },
                MirroredFirst = 0x7B, MirroredLast = 0x85,
                HandTints = HandTints(),
                ActiveHandColour = 0x43, ReadyEntry = 103, ReadyTextY = 12, DamageFont = 1,
            },
            CursorEntry = 58,
            Compass = new CompassLayout { Group = 2, Entry = Set, SetStride = SetSize, Window = new ScreenBox(140, 266, 40, 14), FixedCorners = false },
            Message = new MessageLineLayout { Box = new ScreenBox(0x38, 0x17f, 0xd0, 0x11), SavedRows = 0x11, TextRow = 0x17f, Font = 0, Centred = true },
            Controls = Controls,
            Own = MenzoHeight.Draw,
        };

        /// <summary>The click rules' numbers. The area of a switch or a lock is in its cell record.</summary>
        [PortedFrom("menzo-code2", "0x00035a3c, 0x00035d34, 0x000357a0, 0x00037328, 0x000364c0")]
        [OriginalBugKept("DF-E245", "The doors sound as in the original (Thomas, 22.12.2026): its table lists the doors of the game before, so nearly every door has the common sound", "0x000357a0")]
        [OriginalBugKept("DF-E246", "The switches sound as in the original (Thomas, 22.12.2026): its table lists the switches of the game before, so every switch has the common sound", "0x00035d34")]
        [NotOriginal(NotOriginalKind.Addition, "the wording of the messages (an item picked up, step mode on and off) is the engine's own")]
        public static readonly ClickTables Clicks = new ClickTables
        {
            ByRecord = true,
            // Figures and fixtures are clicked from 0x39 on; they get their own number with what a click on them does.
            ClickMinScale = MenzoDrawList.ItemClickMinScale, PointerMinScale = MenzoDrawList.ItemClickMinScale,
            SwitchSoundDefault = 3,
            DoorSounds = new[] { (0x20, 15), (0x24, 19), (0x2e, 17), (0x3c, 17) }, DoorSoundDefault = 14,
            UnlockSound = 6,
            ThievesTools = 0x32,
            WrongKeyEvent = 0x3e, NotPickableEvent = 0x3f, PickFailedEvent = 0x40, ToolsBrokenEvent = 0x41,
            PickablePlaces = new[] { (0x1b, 25, 9), (0x1b, 23, 29), (0x1b, 26, 29), (0x31, 28, 29), (0x31, 20, 29), (0x31, 12, 29), (0x32, 2, 14) },
            Undroppable = new[] { 0xa3, 0xa4, 0xa5, 0x15d, 0x15, 0x16, 0x78, 0xe0, 0xde }, UndroppableEvent = 8,
            SwitchedOn = new[] { 0x71, 0x5f, 0x61, 0x63, 0x14b, 0x14d, 0x14f, 0x151, 0x153, 0x155 },
            StoryPicture = 0x14, StoryConversation = MenzoConversations.OfPicture,
            PickUpMessage = "Picked up ",
            SteppingOn = "Step mode on",
            SteppingOff = "Step mode off",
        };
    }
}
