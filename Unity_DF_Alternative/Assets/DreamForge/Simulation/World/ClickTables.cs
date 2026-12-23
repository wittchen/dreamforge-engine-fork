// SPDX-License-Identifier: GPL-3.0-only
// The tables a click in the view reads (revenloft-re src/game/world/swtables.c, interact_data.c, interact.c): where a
// switch texture can be hit, which sound a switch or a door makes on which wall type, where a lock's keyhole is, and the
// texts and item numbers the click rules name. They are the game's program data, so the game's profile fills them.
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Formats;

namespace DreamForge.Simulation
{
    /// <summary>A rectangle on a wall texture: texture rows Row0..Row1 and columns Col0..Col1, edges included.</summary>
    public readonly struct TextureArea
    {
        public readonly int Texture, Col0, Row0, Col1, Row1;

        public TextureArea(int texture, int col0, int row0, int col1, int row1)
        {
            Texture = texture; Col0 = col0; Row0 = row0; Col1 = col1; Row1 = row1;
        }

        public bool Contains(int row, int col) => row >= Row0 && row <= Row1 && col >= Col0 && col <= Col1;
    }

    public sealed class ClickTables
    {
        /// <summary>
        /// The clicks of the 3D view by M's rules: the right button picks up, puts down and throws, the left one uses and
        /// walks, and the area of a switch or lock is in its cell record (<see cref="RecordClicks"/>).
        /// </summary>
        public bool ByRecord;
        /// <summary>A click in the view below this screen row puts the held item down.</summary>
        public int DropRow = WorldClicks.DropRow;
        /// <summary>A wall drawn smaller than this (size / 8) is too far to use.</summary>
        public int NearWall = WorldClicks.NearWall;
        /// <summary>The scale levels (size / 8) from which on the pointer and a click find a sprite.</summary>
        public int PointerMinScale = WorldClicks.PointerMinScale, ClickMinScale = DrawList.ClickMinScale;
        /// <summary>Per switch texture the area a click must hit; the texture may be the entry's or the next one (the two positions) (swt->hit).</summary>
        public TextureArea[] SwitchHits = Array.Empty<TextureArea>();
        /// <summary>The switch sound per wall type of the switch's cell, and the sound of any other (swt->sound, SWITCH_SOUND_DEFAULT).</summary>
        public (int WallType, int Sound)[] SwitchSounds = Array.Empty<(int, int)>();
        public int SwitchSoundDefault;
        /// <summary>The door sound per wall type of the door's cell, and the sound of any other (swt->door_sound, DOOR_SOUND_DEFAULT).</summary>
        public (int WallType, int Sound)[] DoorSounds = Array.Empty<(int, int)>();
        public int DoorSoundDefault;
        /// <summary>P: what is done to a door that is clicked or opened, before it is asked whether it moves.</summary>
        public Action<GameState, CellRecord> DoorTouched;
        /// <summary>The sound of a lock that opens (snd_base_world + this).</summary>
        public int UnlockSound;
        /// <summary>What a click on a lock does by the game's own rule (P), in place of the shared one; null: none.</summary>
        public Func<GameState, CellRecord, IEnumerable<Request>> LockUsed;
        /// <summary>Lock textures with a keyhole of their own (the program's tests in interact_click_lock).</summary>
        public TextureArea[] Keyholes = Array.Empty<TextureArea>();
        /// <summary>The other lock textures (swt->lock_wall_types), which share one keyhole (<see cref="SharedKeyhole"/>, its Texture unused).</summary>
        public int[] SharedKeyholeTextures = Array.Empty<int>();
        public TextureArea SharedKeyhole;
        /// <summary>The thieves' tools (ITEM_THIEVES_TOOLS), which pick a lock instead of opening it as a key.</summary>
        public int ThievesTools = -1;
        /// <summary>The story event of a held item that is not the lock's key.</summary>
        public int WrongKeyEvent;
        /// <summary>The locks (their byte 6, the key) the thieves' tools can pick (interact_lock_key_pickable).</summary>
        public int[] PickableLocks = Array.Empty<int>();
        /// <summary>By M's rules (<see cref="ByRecord"/>) the locks the tools can pick go by the places of their doors, not by keys.</summary>
        public (int Level, int X, int Y)[] PickablePlaces = Array.Empty<(int, int, int)>();
        /// <summary>The items that cannot be put down or thrown, and the story event of an attempt.</summary>
        public int[] Undroppable = Array.Empty<int>();
        public int UndroppableEvent;
        /// <summary>The items that are switched on: put down or thrown they go out and become the item type one below.</summary>
        public int[] SwitchedOn = Array.Empty<int>();
        /// <summary>The story events of the tools on a lock they cannot pick, of a pick that failed and of tools that broke.</summary>
        public int NotPickableEvent, PickFailedEvent, ToolsBrokenEvent;
        /// <summary>The RES9 picture shown with a caption, and the caption's string (ui_show_picture: picture 4, string 0x36f); -1: none.</summary>
        public int CaptionedPicture = -1, PictureCaption = -1;
        /// <summary>The caption's font, and the font it is written in once more after a click for a party that reads it (<see cref="CaptionIsRead"/>); null: never.</summary>
        public int CaptionFont = 2, CaptionReadFont = 2;
        public Func<GameState, bool> CaptionIsRead;
        /// <summary>The picture whose record starts a conversation instead (M), and which; -1: none.</summary>
        public int StoryPicture = -1, StoryConversation = -1;
        /// <summary>The numbers from here on are texts spoken before the wall, no pictures (P); -1 none.</summary>
        public int SpokenFrom = -1;
        /// <summary>The message line's words before the name of an item picked up from the floor (g_msg_inventory_full.you_pick_up).</summary>
        public string PickUpMessage = "";
        /// <summary>The messages of step mode on and off (g_msg_stepping_on, g_msg_stepping_off).</summary>
        public string SteppingOn = "", SteppingOff = "";

        /// <summary>
        /// Whether (row, col) of switch texture <paramref name="texture"/> is in its area: the first entry whose texture is
        /// <paramref name="texture"/> or one less decides; false for a texture that is no switch (the end of the table, B139).
        /// </summary>
        public bool InSwitchArea(int texture, int row, int col)
        {
            foreach (var e in SwitchHits)
                if (texture == e.Texture || texture == e.Texture + 1) return e.Contains(row, col);
            return false;
        }

        public int SwitchSound(int wallType) => Find(SwitchSounds, wallType, SwitchSoundDefault);

        public int DoorSound(int wallType) => Find(DoorSounds, wallType, DoorSoundDefault);

        /// <summary>Whether the thieves' tools can pick a lock whose key is <paramref name="lockType"/> (<see cref="PickableLocks"/>).</summary>
        [PortedFrom("revenloft-re", "src/game/world/interact.c", "interact_lock_key_pickable")]
        public bool Pickable(int lockType) => Array.IndexOf(PickableLocks, lockType) >= 0;

        /// <summary>Whether the thieves' tools can pick lock <paramref name="lk"/> of level <paramref name="level"/>: by its key (S) or by a listed door beside it (M).</summary>
        [PortedFrom("menzo-code2", "0x00035a3c")]
        [OriginalBug("DF-E261", "the fork's find: the seven places are the doors', the locks sit in the cells beside them, so the thieves' tools pick no lock of the game",
                     "a lock in one of the eight cells around a listed door can be picked, two at each door (Thomas, 22.12.2026: fix)", "0x00035a3c")]
        public bool Pickable(int level, CellRecord lk) =>
            ByRecord ? Array.Exists(PickablePlaces, p => p.Level == level && Math.Abs(p.X - lk.X) <= 1 && Math.Abs(p.Y - lk.Y) <= 1) : Pickable(lk.Arg6);

        /// <summary>Whether (row, col) of lock texture <paramref name="texture"/> is in its keyhole; false for a texture that is no lock.</summary>
        public bool InKeyhole(int texture, int row, int col)
        {
            foreach (var k in Keyholes)
                if (k.Texture == texture) return k.Contains(row, col);
            return Array.IndexOf(SharedKeyholeTextures, texture) >= 0 && SharedKeyhole.Contains(row, col);
        }

        static int Find((int WallType, int Sound)[] table, int wallType, int fallback)
        {
            foreach (var e in table)
                if (e.WallType == wallType) return e.Sound;
            return fallback;
        }
    }
}
