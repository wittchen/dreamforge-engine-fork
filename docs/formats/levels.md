# Levels (`LEVELS.DAT`)

`u32 count`, then `count` × `u32` offsets. Levels: S 32, M 56 (21 of them identical placeholders, 12 × 12), P 43 (13 of them identical placeholders, 1 × 1; counted with `tools/level_dump.py prophet=DIR check`, 21.12.2026).

## Parts of a level, in order

| Part | Size |
|---|---|
| Prefix: `u8 0` and seven `u32` section offsets. **Ignore it**: in M it is out of date for 21 levels | 0x1D |
| Header | 0x824 (S: 0x2A4) |
| Map cells | width × height × 2 |
| For each map column: `s16 n`, then `n` cell records | 2 + n × 16 (S: n × 10) |
| NPC spawns, object spawns, item spawns | 11 each |
| Trigger lists | 50 × 26 |
| `s16 width`, `s16 height` again | 4 |
| Automap | width × height |
| `u32 n`, then automap notes | 4 + n |

Read the parts in sequence.

## Header

| Offset (M, P) | Offset (S) | Type | Field |
|---|---|---|---|
| 0x001 | 0x001 | `s16` | width |
| 0x003 | 0x003 | `s16` | height |
| 0x005 | | `s16` | ceiling tile, −1 = sky |
| 0x007 | | `s16` | floor tile |
| | 0x005 | `s16` | S: ceiling texture, counted from the texture base (`INIT` entry 7); read only without a sky |
| | 0x007 | `s16` | S: floor texture, counted likewise |
| 0x009 | | `u8` | 0 = walls are two rows high |
| | 0x009 | `u8` | S: wall height class, the height of the upper band in texel rows (all 32 levels: 96) |
| 0x00A | | 64 × 0x20 | wall types |
| | 0x00A | 4 × 64 `s16` | S: four texture tables, indexed by wall type, of absolute `RES4` entry numbers (0x93 = nothing) |
| | 0x20A | 64 × 2 `u8` | S: two colours per wall type; the automap puts them in the sprite colours, which no drawer reads (DF-E109); 0xB1 and 0xB5 in every entry of all 32 levels (counted by the automap stage's data probe, not checked in) |
| 0x80A | 0x28A | `s16` | number of NPCs |
| 0x80C | 0x28C | `s16` | number of **items** |
| 0x80E | 0x28E | `s16` | number of **objects** |
| 0x810 | 0x290 | `u8` | sky, `0xFF` = indoors |
| 0x811 | | `u8` | wall set |
| 0x818, 0x819 | 0x298, 0x299 | `u8` ×2 | plain ceiling and floor colours (palette indexes) |
| 0x81A | 0x29A | `s16` | light *(likely)*; S: the view distance of the ray cast (`fog_range`) |
| 0x81C | 0x29C | `u8` | music (S: `u16`) |

S also has, at 0x292, three `s16` monster types that come back elsewhere when killed. Its sky byte is 0xFF on 21 of the 32 levels and 0 or 1 on the others.

The counts are in the order NPC, item, object, but the spawn lists are in the order NPC, object, item.

A wall type (M, P) has four faces. Each has four `s16` texture numbers, counted from the start of the wall set: left and right half of the lower row, then of the upper row *(the order within a face is likely)*.

### Drawing a wall type *(likely)*

Nothing in this section has been traced in the game. It was inferred from M's data and then tested on level 1. Built this way, level 1 is a coherent room: two-texture pictures such as a double door and a fireplace come out whole and the right way round. Each face of that room was rendered square-on and compared pixel for pixel with the decoded textures.

- **Which face is which.** Face 0 is the wall cell's side facing x − 1, face 1 faces y + 1, face 2 faces x + 1 and face 3 faces y − 1. Evidence: records that sit on a wall face (decals, wall switches, things to examine) carry a face number, byte 0x0E. On wall cells with exactly one open neighbour, that number matches the open side in 207 of 219 cases.
- **Halves and rows.** A face is two textures wide. The left half is on the left as seen from the open cell, looking at the face. One row is one wall texture, 192 pixels high, so a face is 128 × 192 texels per row. When the header byte 0x009 is 0 there are two rows, with the upper row on top of the lower. The upper-row order is supported only by how well the two textures join (288 of 388 lower/upper pairs join better this way round). Level 1 has one row, so it doesn't test it.
- **Wall set start (confirmed).** Texture numbers count from the start of the level's wall set (header 0x811) in `RES4`. The starts come from a table in `INIT` (see [types.md](types.md#wall-sets-and-tiles-in-res4-in-init)). That table is the game's own data, not official documentation. Four independent checks agree with it:
  - the starts the levels had already pinned down: set 0 at 0, set 7 at 427, set 8 at 517
  - every set's block holds all the numbers its levels use
  - every face number lands on a wall texture or a column shape, and every wall-switch or lock overlay on a column shape. Across all 35 real levels that is 7,680 face halves: 6,338 walls, 1,342 shapes, none missing.
  - the textures of each wall type form coherent pictures

  A face whose number lands on a column shape (type 6) is a masked wall. Most of these shapes cover the full 64 × 192 canvas; some have a ragged top.
- **Texel shape.** This was inferred from data, then confirmed by eye against the game in DOSBox on level 1's dartboard. A wall texel is shown about 5/3 as wide as it is tall.
  - The dartboard disc (overlay 43) is 33 texels wide and 53 tall, so it is round only when a texel is 1.61× as wide as tall.
  - 5/3 is a texel twice as wide as tall in 320 × 200 pixels, shown on a 4:3 screen, where a pixel is 0.833 as wide as it is tall.
  - With square texels a face is 2 : 3 (narrow) and the dartboard a tall oval. At 5/3 a face is 10 : 9.
  - Sprites use the same texel shape as walls.
  - Floor tiles are square in their plane, one per cell, so they are unaffected.
- **Floor and ceiling tiles (confirmed).** Tile number *n* is `RES4` entry *tile start* + *n*. The tile start is in `INIT` (M: 976), and every tile number used in M lands on a tile entry. A tile's top row lies towards y − 1 and its left column towards x − 1. Only the axes are confirmed, by level 1 in the game: facing y + 1, the floor boards (along the tile's rows) run left to right and the ceiling boards (along the tile's columns) run towards and away. Whether a tile is also mirrored or turned 180° is not known.
- **Handedness.** Checked in the game on level 1: facing y + 1, x − 1 is on the left. Standing in the inn facing the door at (6, 6), the fireplace at x = 1 is on the left. Seen from above with x to the right, y therefore increases upwards, so a map printed with y going down is the level's mirror image.

### Drawing a wall type (S)

Ported from revenloft-re (commit 10017b3, the decompiled game); file and line refer to that repository. The engine draws it in `LevelTextures` and `LevelGeometryBuilder`.

- **Tables.** A wall cell's type *t* is the map word `& 0x3f`. Faces towards x − 1 and x + 1 (faces 0 and 2) take table 0 for the wall and table 1 for the upper band; faces towards y − 1 and y + 1 (faces 1 and 3) take table 2 and table 3. The caster's x loop steps the ray row by row, so it meets the faces towards y ∓ 1 and fills them from tables 3 and 2 (`hit_x`); the y loop steps column by column and fills the faces towards x ∓ 1 from tables 1 and 0 (`hit_y`) (`src/engine/view/raycast.c:90, 112, 143-145, 217-221, 254-258`). Until 15.12.2026 the engine drew the two the other way round; the switches showed it (see Switches below). The number in the table is the `RES4` entry itself, not counted from a wall set; `INIT` is not used. In all 32 levels every used number is a 64 × 128 wall or 0x93.
- **One texture per face.** A face is one wall texture wide, 64 texel columns per cell (`raycast.c:75, 96`), and one row high: all 128 texel rows over the wall height, row 0 at the top (`raycast.c:445-461`). Column 0 is at the viewer's left on every face (`raycast.c:76, 97-98`).
- **0x93 draws no wall** (`raycast.c:372, 470`), but the ray still ends at the cell (`raycast.c:204, 213-214`) and the cell blocks the party like any wall. A face with it sets the frame's depth limit to 0 (`raycast.c:66`), so floor and ceiling, or the sky, cover the whole half of the view down to the horizon (`src/engine/view/frame.c:79-85`, `src/res/sintab.c:55`): in its columns you see open ground up to the horizon and nothing behind the cell. Across the 32 levels, 36 faces of used wall types (counted once per level, type and face) have it; as the engine places faces, that is 101 faces on 9 levels (8, 11, 18, 22–26, 31), all on levels with a sky and all with the map edge right behind the wall cell: level 22's whole border and single edge cells next to teleporter arrivals on the others.
- **Engine choice, not from the original (0x93):** the profile selects `LevelLayout.EmptyFaces = GroundToHorizon`. The face gets no quad; on a level with such faces a floor plane in the floor colour lies just under the floor (and on a level with a ceiling a ceiling plane just over the ceiling), reaching past the map edges as far as the camera's far clip plane, so the floor runs on almost to the horizon. Where the profile draws floor and sky in the picture behind the view (S, `ViewLayout.OriginalBackdrop`), that picture already reaches the horizon: the eye doesn't see the plane, which then serves only the view from above. Each face gets an invisible blocker, a collider without a renderer, because the engine stops the party only at wall colliders. The plane is visible from above (Tab, in the editor only). `Simulation/World/EmptyFaces.cs` finds the faces; `StrahdTests.EmptyFacesShowGroundToTheHorizon` checks the counts.
- **Upper band.** Only on cells whose map word has bit 0x200 (`raycast.c:65, 559`): a second quad directly on top of the wall, as tall as *wall height class* texel rows of the wall (header byte 0x009), showing texel rows 0 to *class* − 1 of the band texture (`raycast.c:323-333, 490-513`). The wall itself keeps its height. Class 0 means no band. 15 of the 32 levels have band cells, among them indoor levels.
- **Floor and ceiling** are textured: the `RES4` tiles named at 0x007 and 0x005, drawn per screen row behind the walls with the original's row shading (`src/engine/view/frame.c`, `floor.c`; formats/sintab.md, "Floor and ceiling rows"). With a sky there is no ceiling. The plain colours at 0x299 and 0x298 are drawn only with the game's textured floors switched off (`GAME.OPT`, which the engine treats as on). The engine draws the picture behind the 3D view (`ViewBackdropView`); its 3D floor and ceiling faces are seen only from above (Tab, in the editor only), in the plain colours.
- **Engine choice, not from the original:** on a level with band cells and a ceiling, the ceiling is raised to the band's top for the whole level. Faces without a band get a strip up to it that writes depth only, so the picture behind shows there, as in the original, and no wall further back shows through. Without the picture (debug colours) the strip has the ceiling colour.
- **Mirrors.** Every mirror cell of levels 0x12, 0x17 and 0x18 (wall types 60 to 62, textures 0x242 to 0x244, second layer 0x248 to 0x24A) lies on the map's border: 141 on 0x12, 188 on 0x17, 93 on 0x18 (counted by a data probe, 21.12.2026, not recounted). Without quest flag 0x3E each one hurts the party; with it each one starts the flight to level 0x11 (`StrahdMirrors`, which takes a wall type whose table 0 holds a texture from 0x242 to 0x247 for a mirror).
- **Wall textures that change every frame** (revenloft-re `src/game/level/rules.c` `level_animate_wall_textures`, run at the start of each 3D frame; the engine's `StrahdMainLoop.AnimateWallTextures`). In tables 0 and 2 of wall types 0 to 62 a texture of the program's swap table goes to its partner once a frame (`g_wall_tex_swap`, `src/app/code2/main_data.c`: 0x15C → 0x15D → 0x15E → 0x15C, 0xAA ↔ 0xAB, 0x11B → 0x11C → 0x11D → 0x11B, 0x101 ↔ 0x102; tables 1 and 3 keep theirs), and a texture of the groups 0x242–0x244 and 0x245–0x247 steps to the next of its group, its second layer (tables 1 and 3) following 6 on. In S the groups are the wall types 60 to 62 of the levels 0x10, 0x11, 0x12, 0x17, 0x18, 0x19, 0x1A and 0x1F (93 to 223 cells each; the mirrors of 0x12, 0x17 and 0x18 among them), the swap table's textures are on the levels 5, 7, 0x18, 0x1B and 0x1E (wall types used by 0 to 333 cells); no texture goes two ways in any frame, and none of the 1845 faces that add a number to their type's texture (a door frame 1, a switch its position) starts from or lands on one of these textures, so the presentation need not follow those. The second layer holds wall + 6 in 40 of the 48 entries of the groups and another number of the same group in the other 8 (levels 0x10, 0x11 and 0x17), which the first frame sets right (data probes, 21.12.2026, not checked in). The tables are written into a saved level as they stand. The presentation builds a level's faces once and puts the frame's texture on the materials of the textures they were built with (`WallTextureFrames`, `LevelLoader.ShowWallFrames`).

### Doors, leaves, switches, locks and decals (S)

Ported from revenloft-re like the section above. The engine keeps the rules in `Simulation/World` (`CellObjects`, `DoorLeaves`, `LevelDoors`, `Decals`) and draws them in `LevelGeometryBuilder` and `Door`; the Strahd profile selects them through `LevelLayout.Doors`, `ObjectRules`, `ExitTarget` and `Decals`. Counts are over the 32 levels; `dotnet/DreamForge.Tests/StrahdDoorTests.cs` checks them.

- **Leaf cells.** Map bit 0x80 puts a leaf in the middle of the cell. With a door record (kind 1) on the cell it is a door (313). Without one it is a fixed leaf that always stands closed (`level_door_open_state` gives 0x8000): 149 carry a teleporter record and send the party away when it walks in, 2 are passable (0x1000) without a record (the original let the party through; here they block, B110 below), 281 block. A door record on a cell without the bit (11, levels 12–14) is never drawn or walked as a door (`src/engine/view/raycast.c`, `src/game/party/move.c:414-460`).
- **Which way a leaf stands.** The ray caster tests the leaf at the half step of the loop that enters the cell, so a leaf stands across the passage: 151 doors have the passage along x, 161 along y, 1 is open on one side only, none on both axes.
- **Leaf texture.** Table 0 of the leaf cell's wall type, with table 1 as the band on band cells, on both sides and whichever way the leaf stands (`raycast.c`, `hit_door`). The texture columns run with the map axis, so from one side the picture reads like a wall (looking towards x − 1 for a passage along x, towards y + 1 for one along y) and from the other it is mirrored. Until 22.12.2026 the engine drew every leaf and every frame the other way round: the two loops of the caster had been taken for each other, as with the tables above.
- **Door frames.** A wall cell with map bit 0x100 shows, on its face towards a leaf cell, the leaf cell's wall type + 1 from the face's own table, with its columns running with the map axis (mirrored on faces 0 and 1). `StrahdDoorTests.LeavesAndFramesReadAsTheRayCasterDrawsThem` compares leaves and frames with the ray caster. All 1841 such faces are wall textures; 4 more faces lie between two leaf cells and are never met by a ray.
- **Phases.** Record byte 6 is the door's phase, **8 closed, 0 open** (revenloft-re's constant names in `src/game/world/interact.c:35-36` say the opposite). At phase *p* each half of the leaf covers *p*/16 of the cell from its edge and carries its piece of the picture: the left half shows texture columns 0.5 − *p*/16 … 0.5, the right one 0.5 … 0.5 + *p*/16 (`door_meets`, `hit_door`). So the leaf splits in the middle and both halves slide sideways into the walls. A door can be walked through only at phase 0.
- **Motion.** `door_try_toggle` needs flag 4 (enabled), not flag 0x40, no motion (byte 7 = 0) and nobody in the doorway (the party within 0x8FA0 of the cell's middle). Mode (flag bits 0–1) 1 closes an open door and opens any other from phase 8; mode 2 only opens; mode 0 never moves. `door_anim_step` adds byte 7 to the phase once per frame of the main loop (2 ticks of 18.2 Hz, about 110 ms) until 0 or 8; when no door moves any more, every door that is not fully closed is set fully open. A full motion takes 8 steps, about 0.88 s.
- **Who opens a door.** A click on a door cell starts `door_try_toggle` (99 doors are enabled for that). Trigger operations 0–2 force the enabled flag for the call: open acts only on a closed door, close only on an open one, toggle always. 224 of the other 225 door records are the target of such an operation, in lists run by switches, locks and floor markers. A figure whose type opens doors pushes a closed door open on its way (`PartyMotion.CanStandAt`; counted under B110 below). A click never closes a fully open door: at phase 0 `door_meets` reports no hit (revenloft-re `src/engine/view/raycast.c:139`), so the click's ray runs on to the wall or the frame behind it (`view_pick_wall_point`) and `door_try_toggle` is not called; while a door moves it refuses every click (byte 7 ≠ 0). The fork does the same (`RayCast.DoorMeets`, `LevelDoors.TryToggle`), kept as the original (owner, 20.12.2026); of an open door only the frame is drawn (`raycast.c:82-86`).
- **B110** (revenloft-re `src/game/party/move.c:405-460`), kept as the original (Thomas, 10.12.2026) but for the two leaves without a record named below. A door cell (map bit 0x80) checks the door state only when it has a record that is not a teleporter (kind 8). Count over the 32 levels of S (LEVELS.DAT, NPCS.DAT): 745 door cells: 313 with a door record (312 closed at the start; 88 of them can be pushed open by a figure: enabled, not bit6, `Arg7 == 0`), 281 without a record on a wall (no effect), 2 without a record but with the walkable bit 0x1000 (level 0x0f, cells (30,0) and (32,0), in the outer wall at the map's edge: in the original the party walks through the leaf drawn closed and out of the map; here it blocks, `OriginalBug` DF-E736, the owner, 24 December 2026), 149 teleporter records on a walkable wall (figures walk in; the party is teleported either way): level 0x01: 1, 0x08: 15, 0x0a: 19, 0x0b: 19, 0x0c: 1, 0x0f: 15, 0x12: 1, 0x14: 1, 0x15: 2, 0x18: 1, 0x1b: 1. Figure types that open doors: 4 of 83 (0, 1, 4, 0x18, byte +0x39 bit 0x40 of NPCS.DAT). Push-open doors and door-opening figures meet only on levels 0x0a (6 figures), 0x0d (9), 0x1c (27), 0x1d (8). A fix would change nothing for the party.
- **Switches.** A wall with map bit 0x1000 adds the position (flag bits 0–1) of its record to its faces' texture numbers (`level_cell_object_facing`), so a switch shows texture + 0 or + 1, from the face's own table (above: table 0 towards x ∓ 1, table 2 towards y ∓ 1). On a face towards an open cell, 172 of the 175 switches show a texture of the click tables' switch list and all 43 locks a lock texture; with the tables the other way round it was 18 and 23, and, for example, level 0x17's switch at (12, 42) showed its wall without the lever (`StrahdDoorTests.SwitchAndLockFacesShowTheirClickTextures`). The three others are level 12 (0x0c) at (20, 28) and level 0x0d at (39, 10) and (40, 10). A click on an enabled switch flips its position and runs its list (`interact_click_switch`), but only inside the rectangle the program's `g_switch_tables` gives its texture (revenloft-re `src/game/world/swtables.c`; the engine keeps them in S's profile, `ClickTables`). The original's scan ran past the end of that table (B139, B900); the engine stops there. Counted over all 32 levels: 175 switch records, 174 show a listed switch texture on at least one face, none fires only through a phantom row the scan reads inside the tables. The one unlisted switch, level 12 at (20, 28) (texture 0x151, script 5), and 14 back faces of ordinary switches depended in the original on memory behind the table; with the fix a click there does nothing. Level 12 has a second switch at (22, 28) with script 5. The lever is often away from the middle of the view: level 0x17's at (12, 42), seen from (11, 42), is at texture rows 26–37, columns 28–39 of 0x142, screen rows 61–99.
- **Locks** (kind 4): a click with the key item (byte 6, an `OBJECTS.DAT` index) runs the lock's list and clears its enabled flag, so it opens once (`interact_click_lock`). It wants the key, or a container holding it, in hand (`WorldClicks.ClickLock`). With the thieves' tools in hand the first member who can act and is a thief tries to pick the lock (B081).
- **Toggle on other records** (`script_trigger_op`): operation 2 flips the position bit of a switch (its picture changes) and the enabled flag of a spinner (kind 6); open and close set and clear the enabled flag. Open on a cell without a record opens a secret-door fixture there (`TriggerScripts.OpenDoorFixture`).
- **Teleporters** (kind 8): target level in byte 6, column in byte 7, row in byte 8, turn in byte 9 × 45° (`party_teleport`), added to the facing angle, so counterclockwise like the angle itself (see [saves.md](saves.md)). All but one of the 311 targets are cells the party can stand in; level 7's teleporter at (40, 41) lands in the wall (92, 9) of level 10, next to the open cell (93, 9), and the original doesn't check either.
- **Decals.** (M's: "Floor pictures" below.) A record with flag 0x10 lays a picture over its whole cell, on the floor, or on the ceiling with flag 0x20; records of kind 3 need flag 0x08 as well (`src/engine/view/decal.c`). The picture is `RES4` entry `INIT` entry 7 (600) + byte 9, a 64 × 64 texture drawn without transparency. 361 are drawn: kind 0 on the floor 357, on the ceiling 1, kind 5 and kind 7 on the floor 1 and 2; 2 records of kind 3 lack the flag. The engine lays one quad just above the floor or below the ceiling, in the floor tiles' orientation. The original projects the corners as if they lay 1/8 cell nearer (`src/engine/view/vmath.c` `view_project_point` takes 0x2000 off every depth, as for sprites); the engine moves the decals 1/8 cell towards the camera along its level view (`DecalRule.TowardsCamera`).

## Map cells

Two bytes per cell, row by row: cell (x, y) starts at byte 2 × (y × width + x).

| Byte | Bits | Meaning |
|---|---|---|
| 0 | 0x3F | wall type, 0 = open |
| 0 | 0x40 | seen this frame (run time) |
| 0 | 0x80 | has a blocking record. S: a door leaf (door or fixed leaf) |
| 1 | 0x01 | S: door frame, a wall beside a leaf |
| 1 | 0x02 | S: upper band |
| 1 | 0x04 | seen, mapped. S: set by `level_apply_view_cells` in every 3D frame (`world_step_and_render`, also each step of Wizard Eye) and never cleared; read by the automap, the spotting of secret doors (a marked neighbour counts only while the cell beyond it is unseen, `party_spot_secret_door`) and the rest (a hostile figure on a seen cell less than 15 cells away on both axes forbids it, `rest_blocked`) |
| 1 | 0x08 | M: wall that vanishes while you stand in it, an illusion on the automap until bit 0x02 says that it was seen through. S: illusion (rays pass while the party sees illusions; the party walks through); revenloft-re calls it `mark`, the automap draws such a wall as the illusion between two floors |
| 1 | 0x10 | S: passable wall (doors, teleporters); its faces add the record's position to their texture |
| 1 | 0x20 | P: hazard |
| 1 | 0xC0 | S: shade class |

### The automap section (S)

After the trigger lists the size comes again, then one class byte per cell (width × height) and the notes. In `LEVELS.DAT` all 32 levels hold 0xFF in every class byte (not shown) and no notes; the original builds the class bytes from the map words when it shows a map (`automap_build_cells`) and writes them into a saved level when it leaves it (`level_save_work`). The engine builds them when it shows a level, from the map words of the level kept in memory, and keeps no class bytes; a save writes them into each level's work file, built from the same map words when the save is written (`Simulation/Automap/AutomapCells.cs`, `ForWork`), so the original shows a level of the engine's saves on its map. Before 21.12.2026 the engine wrote the class bytes as it had read them, 0xFF for a level never saved by the original. `LEVELS.DAT` itself sets the seen bit 0x400 in one open cell of levels 12, 13 and 14 (word 0x2400 at (44, 34)), so that cell and its wall neighbours are on the map before the party comes near (counted by the automap stage's data probe, not checked in; M and P not counted).

- **Class bytes:** 0xFF not shown; 1 wall; 2 a door (bit 0x80) with a door record that is not closed; 3 a door without a record; 4 a door whose open state is 0x8000 (closed, or a record that is no door); 5 a wall with bit 0x800; '/' (0x2F) open floor on a level without a sky, '.' (0x2E) with one. The party's cell and every seen open cell are floor; a seen wall is 1 to 5 by its bits and record, unless its wall texture (table 0) is `RES4` 0x93, "nothing", which counts as floor also unseen; an unseen wall is 1 only when one of its eight neighbours is a seen open cell. A wall-like cell's picture follows the classes of its four neighbours (x − 1: 1, y − 1: 2, y + 1: 4, x + 1: 8; [images.md](images.md#the-automap-s)). A neighbour counts in the wall mask when its class byte is below 0x20 and in the floor mask when it is '/' or '.' (`automap_pick_wall_tile`, `AutomapCells.PickWallTile`): class 1 takes the game's wall tile of the wall mask (S: a permutation of 0–15, revenloft-re `amtables.c`); 2 and 4 take the wall mask itself as the tile, not the game's, but 0x29 and 0x28 for mask 6 (walls at y − 1 and y + 1) and 0x2B and 0x2A for mask 9 (at x − 1 and x + 1); 3 takes 0x21, 0x23, 0x22 or 0x20 for floor at x − 1, y − 1, y + 1 or x + 1 alone, else 0x20 with floor at x − 1 or x + 1, 0x22 with floor at y − 1 or y + 1, else the wall mask; 5 is 0x33 with floor on two opposite sides, else as class 1.
- **Notes:** `u32` length, then a chain of records of x, y (map pixels: 8 per map column, 5 per map row, the window's margin included) and the text length (three `s16`) followed by the text, a carriage return (0x0D) between lines; a record of length 0 ends the chain. The original keeps them in a buffer of 0x800 bytes, starts a note or adds a character only while the chain is below 0x7EE bytes, and reads a level's chain back only when its length is below 0x7FF; the engine keeps each level's buffer in `LevelState.Notes` and writes and reads it with the level's work file (`LevelState.ToWork`, `FromWork`).

### The automap's text file (S)

The automap's SAVE button writes the map shown as text to `AUTOMAPS\AUTOnnn.MAP` (an existing file is replaced; `src/game/ui/automap.c` `automap_save_file`); its PRINT button printed the same text, each line's three layers (cell characters, fixture marks, labels) over each other with bare carriage returns, in narrow type (0x0F) for a level higher than 80 rows, ended by a form feed; with no printer ready it beeped and printed nothing (`automap_print`; revenloft-re's native platform always answers not ready). Both buttons act only while the party's own level is shown, in the engine too (`automap_click`, `AutomapScreen.Click`). The engine writes the file for both buttons, in the game's own folder beside `settings.json`, named by the game's key (`<key>/AUTOMAPS/AUTOnnn.MAP`, the folders made when missing; so the three games' files stay apart; `Simulation/Automap/AutomapPrint.cs`). When the file is written, the engine shows the layout's notice (S: `MAP SAVED`) in the title's place for about a second (18 ticks; the owner's decision, 20.12.2026; the original showed nothing); when it cannot be written the game beeps and writes nothing.

- **Name:** `nnn` is the level's number. The original writes its digits hundreds, units, tens, so level 12 becomes `AUTO021.MAP` (B033); the engine writes them in order (`AUTO012.MAP`).
- **Map:** the map turned: each map column (x) is one line of one character per map row (y), ended by CR LF. A cell not shown is a space; a wall-like cell prints its wall tile's character, a floor or other class its class's (the printer characters of the tiles 0x20 to 0x33: 0xDF, 0xDC, 0xDD, 0xDE, 0xDF, 0xDC, 0xDD, 0xDE, 0xCD, 0xCD, 0xBA, 0xBA, 0xFA, 0xFA, 0xFA, 0xFA, 0xE9, 0xB0, 0x09, 0xB2; every other wall tile 0xDB; a class above 0x33 a space). A fixture on a shown cell replaces it with '*' (types 0x3C to 0x41, trees) or 0xFE (any other type). A note's two-letter label (below) replaces both, from the cell x / 8, y / 5 of its map pixel, which still holds the window's margin, so a label can stand a cell beside its note (DF-E105). After a label the original's line cursor runs two places ahead of the row, so a second label in the same map column stands two rows lower per label before it (DF-E115, kept).
- **Notes:** then one block per note, in chain order: a line of 79 characters, the label, ':' and the text from column 4, ended by CR LF; a carriage return in the text ends the line and starts the next at column 4 (a text ending in one adds no further line). A bare LF ends each note, CR LF the list. The labels run `A ` to `Z `, then `AA` to `ZA`, `AB` and so on (the first letter fastest).
- **Characters:** the original wrote the bytes of the DOS code page 437 (0xB2 ▓, 0xDB █, 0xDC ▄, 0xDF ▀, 0xFA ·, 0xFE ■). The engine writes UTF-8 without a byte order mark: each byte from 0x80 on as the code page's character, the rest as ASCII; the line ends are the original's.

## Cell records (M, P)

| Offset | Type | Field |
|---|---|---|
| 0x00 | `u8` | kind |
| 0x01 | `u8` | flags: 4 enabled, 0x10 drawn, 0x40 locked, low two bits door type or state |
| 0x02 | `s8` | trigger list to run, −1 = none |
| 0x03 | `s8` | floor trigger: list to run on leaving. Lock: difficulty |
| 0x04, 0x05 | `u8` ×2 | y, x |
| 0x06 | `u8` | door: position 0–8. Lock: key item. Exit: target level. Spinner: 0 = turn 180° |
| 0x07 | `u8` | door: speed. Exit: target x |
| 0x08 | `s16` | wall overlay (`RES4`). Exit: low byte target y, high byte turn × 45°. Examine: high byte picture |
| 0x0A | `u8` | switch and lock: top texture row of the clickable area. Exit: not 0 = the party arrives in the upper row of walls |
| 0x0B–0x0D | `u8` ×3 | clickable area: left texture column, rows, columns |
| 0x0E | `u8` | wall face 0–3 |
| 0x0F | `u8` | half of the face: 0 upper left, 1 upper right, 2 lower left, 3 lower right, as the viewer sees it |

**Doors (M).** As S's: the leaf stands in the middle of its cell and parts sideways. In wall set 6 it stands still and shows one of four pictures per half as it opens. A wall next to a door (map bit 0x100) gets a frame picture over its face towards the door in some wall sets. Exits need flag 4, which the program sets on all of them when a level is loaded.

**Clickable area (M).** Read from the program: texture rows and columns of the picture under the pointer, a half face being 64 columns wide. A click counts when the wall's texture is the record's and the point lies in the area. The level 21 switch at (21, 42) with 43, 24, 17, 13 starts at row 43, column 24 and is 17 rows by 13 columns. The one exit of M that arrives above (level 50) leads to its own level, where the original changes nothing.

S has the first eight bytes the same and two more arguments (next section).

## Cell records (S)

10 bytes (revenloft-re `include/world.h:41-55`). Per map column an `s16` count, then the records. When loading, the original puts kind 1 into door lists by the record's column byte and everything else into the column's wall-object list; a wall-object list ends at a record of kind 0 without flag 0x10. A cell's record is found in the wall-object list first, then in the door list (`level_find_cell_object`). No cell has two records.

| Offset | Type | Field |
|---|---|---|
| 0x00 | `u8` | kind |
| 0x01 | `u8` | flags: bits 0–1 switch position or door mode, 4 enabled, 8 decal of kind 3 drawn, 0x10 decal, 0x20 decal on the ceiling, 0x40 door barred |
| 0x02 | `s8` | trigger list, −1 = none |
| 0x03 | `s8` | floor marker (kind 3): list on leaving |
| 0x04, 0x05 | `u8` ×2 | y, x |
| 0x06 | `u8` | door: phase (8 closed, 0 open). Lock: key item. Teleporter: target level. Spinner: 0 = turn 180° |
| 0x07 | `u8` | door: step while moving (1 closing, 0xFF opening). Teleporter: target x |
| 0x08 | `u8` | teleporter: target y |
| 0x09 | `u8` | decal or picture number. Teleporter: turn × 45° |

Kinds: 0 decal, 1 door, 2 switch, 3 floor marker, 4 lock, 6 spinner, 8 teleporter, 10 picture; 5 and 7 occur only as decals. Over the 32 levels: 1659 records, kinds 0: 358, 1: 324, 2: 175, 3: 381, 4: 43, 5: 1, 6: 55, 7: 2, 8: 311, 10: 9.

| Kind | M | P |
|---|---|---|
| 0 | decal | decal |
| 1 | door | door |
| 2 | wall switch | wall switch |
| 3 | floor trigger | floor trigger |
| 4 | lock | lock |
| 6 | spinner | spinner |
| 7 | – | forced movement |
| 8 | exit (also S) | pit |
| 9 | – | exit |
| 10 | examine | – |
| 11 | used up | examine |

Target level 99 in M is the world map. In P all 275 exits (kind 9) land inside their target level on an open cell, with the target in the same bytes as M's (`tools/level_dump.py prophet=DIR check`, 21.12.2026).

## Spawns

`s16 type`, `s16 x`, `u16 x fraction`, `s16 y`, `u16 y fraction`, `u8 facing` (0–7).

An item placed at exactly an NPC's position is carried by that NPC (M).

## Trigger lists

`u8 count` (0–5), then five actions of five bytes: `u8 operation`, `u8 y`, `u8 x`, `u8 argument`, `u8 argument 2`.

| Op | Action | Op | Action |
|---|---|---|---|
| 0 | open or enable | 7 | show text |
| 1 | close or disable | 8 | set plot flag |
| 2 | toggle | 9 | clear plot flag |
| 3 | fire an effect | 10 | toggle plot flag |
| 4 | set wall | 11 | cutscene |
| 5 | sound | 12 | raise an event |
| 6 | music | 13 | spawn an NPC |

Script numbers: the original checks only for −1 (`src/game/script/trigger.c:138`) and would read before the script table for any other negative number. The shipped data never does: over all 32 levels the 599 marker, switch and lock records hold 980 script numbers, 376 × −1 and 604 in range, none outside the table. The −2 case exists only in revenloft-re's test (`tests/game/world/t_inter2.c:702` sets the byte to 0xFE). The port throws there instead of reading memory. Operation 7 (show text) appears in no level script of S's `LEVELS.DAT` (all 32 levels scanned; the same scan finds operations 11 and 12). The port handles it, but the shipped levels never reach it. Counted over S's 32 levels (394 lists with actions, 657 actions): operation 0 67 times, 1 111, 2 188, 3 42, 4 44, 5 20, 6 2, 8 4, 11 6, 12 71; 7, 9, 10 and 13 never. Operation 11 starts a film by its argument (films 7, 9 and 2, see [cutscenes.md](cutscenes.md#what-starts-a-film-s)) or, with argument 11, 12 or 13, Strahd's return, the possession and Irmgarde's wall; each of the six lists is run by one floor trigger, and a film ends its list. S runs every operation its original knows, 0 to 12 (`CellObjects.Apply` after `script_trigger_op`, `TriggerScripts.Run` after `script_run_trigger`): 0 to 2 the cell's record, 3 a trap's missile, 4 the wall type, 5 a sound effect queued and 6 the music faded out, waited for and a group played (both since the sound stage, roadmap item 45), 7 a text page, 8 to 10 the quest flags, 11 the story, 12 the pending story event; 13 has no case in S's original and does nothing. M's and P's levels run through the same two functions, with 11 the game's own scenes (`TriggerStory`); 13 creates a figure in a game that has the operation, and such a game may aim 3 its own way (`ITriggerHooks`).

### Doors, triggers and exits at run time *(likely)*

Most of this was inferred from M's data, built that way, and walked through in the Unity engine on levels 1 and 18. Since 22 December 2026 the engine follows M's own program; where that settles a point below, the point says so.

- **Doors.** A door is a record of kind 1 on a wall cell: 257 of the 261 in M are on wall cells with the blocking bit set, and all start at position 8, taken as closed. The other four, all in level 0, sit on open cells. The door cell's wall type gives its faces. Nothing suggests a door opens when you walk into it. All but 8 records are the target of a trigger list: 233 by toggle, 19 by open and 1 by toggle and set wall.
- **Floor triggers.** An enabled floor trigger (flag 4) runs its list (0x02) when you step onto its cell, and its second list (0x03, if not −1) when you step off. Level 18 puts one on each side of most doors, each toggling the door: one opens it on the way in, the other closes it behind you.
- **Open, close and toggle.** Trigger operations 0–2 open, close or toggle a door. On any other cell they set or clear the enabled flag of the records there. Level 18 uses this to disable a floor trigger after it has fired once.
- **Set wall.** Operation 4 gives the target cell the wall type in its first argument; 0 makes it open. The second argument is 0 in all 26 uses in M.
  - 21 uses set 0. Fourteen of these are on level 30's type-13 walls, each next to the switch that runs it, so they work as secret passages.
  - Level 10's pairs put the cell's own type back: 1 at (6, 10), 2 at (12, 11).
  - Level 35 closes an open cell (type 1 or 4) in the same list that spawns an NPC. Another floor trigger opens it again.
  - Level 24's lock (0, 43) opens wall (1, 42), behind which (1, 41) is an exit to (1, 39) in the same level.
  - The engine rebuilds the level's geometry when a wall changes. The level 30 targets also have the 0x80 cell bit set although no record is on them, so that bit is not only "has a blocking record".
- **Operations M doesn't use.** No trigger list in M's 35 real levels uses operations 5 (sound), 7 (show text) or 8–10 (plot flags). Operation 12 (raise an event) is used 11 times, with argument 2–42 and cell (0, 0). Examine records (kind 10) carry only a picture number, in the high byte of 0x08 (2–20).
- **Wall switches and locks.** A wall switch with flag 4 runs its list when used on its face (0x0E). Switches without flag 4 are pictures only, for example level 1's banners. A lock (kind 4) is mounted on a wall face. It holds a key item (0x06) and a list that toggles its door.
- **Floor pictures.** (M) A record with flag 0x10 puts a picture on its cell's floor, or on the ceiling with flag 0x20; records of kind 3 need flag 0x08 as well, as in S. The picture is the high byte of 0x08, counted from `INIT` entry 11 in `RES4`, and it covers the middle three eighths of the cell (`CODE.2` 0x4C630, 0x4C7FC; `DecalRule`). It is shaded like the floor beside it and lies in the floor's rows (0x4C4C4; [sintab.md](sintab.md), "Sprites and decals"). 343 in the levels, one on a ceiling. P does the same (`CODE.2` 0x5A6BC, 0x5A4F0, 0x5A37C), with the picture in the record's last byte (0x0F), and a pit (kind 8) shows its picture only while it is open or half open and has flag 0x04: 126 in the levels as they begin, none on a ceiling.
- **Wall overlays.** (M, P; S's records carry no face, overlay or row, its switches and locks are wall textures, see Switches under S above.) A wall switch (kind 2) or lock (kind 4) shows a picture on its face (0x0E). The overlay number at 0x08 counts from the start of the wall set, like face texture numbers. It lands on a 64 × 192 column shape in 874 of 877 switches and all 35 locks; the other three have overlay 0, face 0 and position 0. The shape covers one half-row of the face. Position 0–1 is the upper row, 2–3 the lower; an even position is the left half, which the program's click test confirms (`CODE.2` 0x35B5C, 0x35D34; `RecordClicks.Hit`). Switches without flag 4, such as level 1's dart board and pictures, are drawn but do nothing. The clickable area (0x0A–0x0D) is the shape's drawn bounds: top row, left column, height, width. Kind 0 records (called decals above) have face 0 and position 0 throughout: they are the floor pictures.
- **Items and keys.** An item spawn's type is an `OBJECTS.DAT` index. Its position is the cell plus the `u16` fraction ÷ 65,536. A lock's key item (0x06) is an `OBJECTS.DAT` index too: all 11 key values in M are items of kind 12, named "… KEY". Ten of them are spawned as items in a level with their lock, or the level next to it. 142 is carried by an NPC and 148 is never spawned. Items are picked up with the mouse and lie on the cursor (the save's "item on the cursor"). Read from the program (`CODE.2` 0x35B5C; `WorldClicks.ClickLock`): a click on the lock with the key in hand, or with a container that holds it, runs the lock's list; the key is not used up, and the lock stays enabled, so the key locks again.
- **Exits.** 189 of M's 208 exits are on wall cells and are taken by walking into the wall, for example the inn's door in level 1 and the edges of the outdoor maps. The rest are on open cells and are taken by stepping onto them. The target cell (0x06 level, 0x07 x, low byte of 0x08 y) is an open cell in all but a few cases: some of level 44's exits to cells in the same level. The turn (high byte of 0x08, × 45°) fits a turn relative to your heading: with turn 0, links such as the inn door and the edges between levels 18 and 21 leave you facing on into the new level. The turn is added to the party's angle, so it goes counterclockwise like the angle itself (`CODE.2` 0x43458; `PartyMotion.TakeExit`).

## Extra files in *Stone Prophet*

- **`LEVINFO`**: 16 records of 0x801 bytes, each the "walls two rows high" byte and 64 wall types, for the 4 × 4 regions of the 256 × 256 level (64 cells each way; `Level.ReadRegions`). A record's wall set is not in it: the program holds the 16 numbers itself. `tools/level_dump.py prophet=DIR textures` resolves the regions' walls one by one.
- **`TABLES`**: 15 records of 0x12400 bytes, one per wall set: four shading tables of 0x900 bytes (nine steps of 256 colour numbers each, one table for each zone: 0 plain, 1 the desert's edge, 2 hazard cells, 3 not used by the world; `ShadeTables`) and one table of 0x10000 bytes, the colour number for each pair of a see-through figure's colour and the one behind it.

## Saved levels (`LEVnnn.DAT`)

The same order, with these differences (M):

- the section offsets are correct;
- the cell records come in two sets of per-column lists, with a byte (moving doors) between them;
- live NPCs, objects and items replace the spawns. Each kind is stored as all its 16-byte positions, then all its state records: 0x2E bytes per NPC, 0x24 per object or item. A `u16` count precedes the objects.

State records in P are 0x32 and 0x2C bytes. In S a live NPC, object, item or effect is one 0x16-byte record.

### The work file (M)

As in S (below), with these differences, read from the program and checked against files it wrote (22 December 2026; `LevelWork`, `MenzoRecords`):

- The header and the map words are M's, and a wall object has M's 16 bytes.
- **Figures, fixtures and floor items** stand in two parts each: first the places of all of the kind, 0x10 bytes each (`s32` x, `s32` y, two pointers of the program that mean nothing in a file), then their states, 0x2E bytes for a figure and 0x24 for the others.
- **A state,** from its start: `s16` angle, `s16` cell, `s16` type, `s16` picture, at 0x08 the `u32` tick a figure acts at, at 0x0C a byte of bits, at 0x12 the `s16` height (0xD4 on the floor, 0x114 for an item, smaller is higher). A figure: flags at 0x0E, the ticks until which it stays turned, slowed, held and paralysed at 0x14, 0x18, 0x1C and 0x20, its state at 0x24, hit points at 0x26, three carried items from 0x28. A fixture: its height offset at 0x20. An item: its range at 0x0E; the bits are flying (1), identified (2), found a way out (4) and the thrower (from 0x20 on).
- **Automap cells** are classed by M's own rule (`MenzoAutomap.ForWork`): 0x80 not shown; an unseen wall of type 0x3F is floor; walls of type 0xF in level 0x21, and doors of type 0xD without a record in level 0x1E, are closed doors.

### The automap's memory (M, P)

`GSR\AUTOnnn.MAP`, one byte per map cell, row by row: 1 where the cell was ever seen, in whatever game. The original adds to the level's file when the automap opens, when one of its two buttons is pressed and whenever it writes the level's work file; no new game and no save empties it. The automap shows a cell known only from there with bit 0x40 in its class byte, while the other button is down. The engine keeps the files in the game's own folder beside `settings.json` (`<key>/GSR/`), never in the original's (`MenzoAutomap.Remember`, `Memory`). P's is the same, added to when the automap opens, by the button, on leaving a level and on saving.

M's text file (`AUTOMAPS\AUTOnnn.MAP`) is S's but for three things: only the fixture types 0x5C to 0x5E are '*', a remembered cell is a space, and each note ends in one CR LF without the bare LF.

### The work file (P)

As M's, with these differences, read from the program (22 December 2026; `ProphetRecords`). No file the original wrote was at hand to compare.

- **States** are 0x32 bytes for a figure and 0x2C for the others. A figure has a further tick at 0x24, until which it is poisoned; its state, hit points and carried items follow 4 bytes later than in M. A fixture holds two items at 0x28 and 0x2A (−1 none). An item has its trap in bit 0x10 of the bits at 0x0C and a bonus at 0x1C.
- **Up to 250 figures and 256 columns** (`LevelLayout.MaxFigures`, `MaxWidth`).
- **The desert is one file.** Its header carries the wall table of the region loaded last; the program loads the party's region again after reading, and the engine lays all sixteen over the level (`Level.ReadRegions`).
- **Automap cells** by P's own rule (`ProphetAutomap.Classes`): floor is 0x2D at the desert's edge, 0x2E on a hazard cell and otherwise as in M; a wall not seen counts when it borders on a cell seen; the walls of illusions have a value of their own.

### The work file (S)

From revenloft-re (`src/game/level/load.c` `level_save_work` and the work file's branch of `level_read`, `src/res/level_fmt.c`), checked against the quick start's `SAVE01/LEV022.DAT` (6,028 bytes), which the engine reads and writes back byte for byte from byte 1 (`LevelWork`, `StrahdSaveWriteTests`). The original writes a level's work file into its folder `WORK` when the party leaves it, and the current level's just before saving, and copies `WORK` into a slot; the engine keeps the visited levels in memory (`GameState.Levels`) and writes each one's work file into the slot when saving (`SaveGames`).

| Part | Size |
|---|---|
| Byte 0: never written by the original (B152; 0xDF in the quick start), 0 from the engine | 1 |
| Seven `u32` section offsets: header, column lists, figures, fixtures, floor items, trigger lists, automap | 28 |
| Header, as in `LEVELS.DAT`, with the live counts | 0x2A4 |
| Map words, row by row, with the run-time bits 0x40 (in view) and 0x400 (seen) | 2 × width × height |
| Per column: `s16` count, then the wall objects (10-byte cell records; the list ends at the first record of kind 0 without flag 0x10) | varies |
| Doors moving (`g_doors_moving`) | 1 |
| Per column: `s16` count, then the doors (kind 1, put in the list of their column byte when read from `LEVELS.DAT`) | varies |
| Figures: header count × 0x16-byte live records, no count word | n × 0x16 |
| `s16` fixture count, then the fixtures | 2 + n × 0x16 |
| Floor items, no count word | n × 0x16 |
| The 50 trigger lists, as stored | 0x514 |
| `s16` width, `s16` height | 4 |
| Automap cells, one class byte per map cell | width × height |
| `u32` notes length, then the notes | 4 + n |

- **What is read.** The reader starts at 0x1D and does not use the offsets. The header's counts say how many figures, fixtures and floor items follow; the count word before the fixtures is read and not used (B153, kept); the engine rejects a file whose counts exceed the game's tables (100 figures, 450 fixtures, 300 floor items) or whose width exceeds 128 (B151), and a file cut short. Notes of 0x7FF bytes or more are not read. A level read from its work file does not place its figures again (their hit points come as stored) and takes the moving doors from the byte; the original did not set its table of composed fixtures (`g_view_group_fixture`) for such a level, so it kept the last level read from `LEVELS.DAT`'s (DF-E62): the engine finds them from the level's own fixtures.
- **Automap cells.** `automap_build_cells` builds them while the file is written (the party's cell and every seen open cell floor, a seen wall a wall, a marked wall or a door, an unseen wall a wall only next to a seen open cell, a wall whose texture is 0x93 floor, seen or not); the engine builds them the same way when a save is written (`GameState.BuildAutomapCells`, `AutomapCells.ForWork`). The quick start's `LEV022.DAT` holds 41 of its 450 cells otherwise than that rule gives (revenloft-re `tests/integ/save1.txt`, "cause not yet read"; counted by a data probe of the saves stage against the rule, not checked in): the 33 unseen walls of texture 0x93 that touch no seen open cell are 0xFF and the 7 that do are walls (1), where the rule says floor, and the party's cell (4, 4), unseen in the stored map, is 0xFF where the rule says floor. Without those two branches (the party's cell, the unseen 0x93 wall) the rule gives all 450 stored cells. So the quick start's file was most likely written by a build of the game without those branches *(inferred: the shipped program has them, revenloft-re's lock-step run of it gives the same 41 differences)*. The original never shows these cells while the level is the current one (it builds them anew); only its automap of another level reads them.
