# Upstream

> This page records how this fork relates to the repository it was forked from, `mikemm81/dreamforge-engine`, and how knowledge from there may be used. Last upstream state reviewed: `a842fac` (11 December 2026).

## Relationship to the upstream repository

This fork branched from upstream at `6f5e08c`. Up to `a842fac` upstream has added 15 commits.

What upstream built since: an interaction and dialogue interface of its own (a line naming what is in front of the party, an examine card, a dialogue window driven by JSON files from an extractor outside the repository) and saves in the game's own format (`SAVE.DAT` and `LEVnnn.DAT` read and written, with floor items, doors, killed and moved NPCs and the automap bit). All of it is for *Menzoberranzan*, in Unity code under `Runtime/`, on top of the old walker `LevelPlay`. The file layouts were worked out by watching the DOS game from outside (save, change, save again, compare bytes), not from the program's code.

Nothing of it is merged:
- **Another layer.** Saving, quest flags, floor lists, doors and dead NPCs are Unity code over the walker there; here they belong in `Simulation/` on `GameState`, without Unity ([architecture.md](architecture.md)).
- **The old walker.** No game runs on `LevelPlay` any more (since 22 December 2026), and here it is gone since the day after.
- **Two ways for one thing.** A merge would put a second, Unity-bound path next to the simulation's own for taking items, the floor list, door state, the seen bit, reading saves, quest flags and clicks.
- **Observed, not ported.** The behaviour comes from watching the game, and the new code carries no provenance attributes, so `docs/ported.md` and its test can't see it.

What upstream found is still useful: where it describes the same thing as the disassembly, it is an independent check of our reading.

## How upstream observations are used

- **Ported code comes from the disassembly only** (revenloft-re, commit `10017b3`; paths below are relative to its root).
- **An upstream observation is a cross-check, never a source.**
  - Where it agrees with the disassembly, the finding counts as independently confirmed and goes into the table below.
  - Where it differs, the disassembly holds for Strahd, and the difference is noted under "Not adopted".
- **The observations come from *Menzoberranzan*.** For Strahd none of them holds unless Strahd's disassembly shows it itself; a match covers only what both sides show, not the sizes, offsets or record layouts around it.
- **No upstream code or text is copied.** This page and the format pages say things in their own words and point to upstream by commit and file.

## Confirmed for Strahd

Each finding below was read in the disassembly for Strahd. Upstream's commit and file are given in the state `a842fac`; upstream's code paths here and under "Not adopted" are relative to `Unity_DF_Alternative/Assets/DreamForge/`.

| Finding | Disassembly (revenloft-re, commit `10017b3`) | Upstream observation | Stage |
|---|---|---|---|
| Quest flags: 256 bits in 32 bytes of the save, flag *n* is bit *n* mod 8 of byte *n* / 8, lowest bit first | `src/game/story/events.c:34`, `:45` (`quest_flag_set`, `quest_flag_test`: bit *n* mod 32 of `int` *n* / 32, which on the little-endian 386 is bit *n* mod 8 of byte *n* / 8); `include/c2state.h:65`; `include/save_fmt.h:13` (`SAVE_QUEST_BYTES` 0x20); `src/game/save/save.c:59`, `:150` (copied to and from the save image as bytes) | `4c81edb`, `docs/formats/saves.md` ("Plot flags") | dialogue, saves |
| Doors go to a second set of column lists: reading a level from `LEVELS.DAT`, records of kind 1 leave their column's list and go, in file order, to the door list of the column their x byte names; the level file holds the wall-object lists, one byte "doors moving", then the door lists | `src/game/level/load.c:372-405` (`level_read`, from `LEVELS.DAT`), `:421-438` (from the work file), `:108-120` (`level_save_work`) | `7cfcca4`, `docs/formats/saves.md` ("Cell records and doors") | saves |
| Absence bit 0x02000000 in a figure's flag word: set when the level is loaded for a hostile type with hit points of 0 or less, and from the story state | `include/codes.h:162` (`MONSTER_ABSENT`); `include/records.h:146` (`absent`, byte +0x0B of the flag word at +8); `src/game/level/load.c:175-235` (`level_set_monster_presence`) | `3808202`, `docs/formats/saves.md` ("NPCs") | combat, saves |
| Cell bit 0x0400 (second byte, 0x04) marks a cell as seen for the automap; set on every cell a ray crosses, never cleared by that pass; the automap of the current level is drawn from it | `include/world.h:34` (`seen`, bit 10); `src/game/level/viewmark.c:16` (`level_apply_view_cells`, ORs 0x440); `src/game/ui/automap.c:972` (`automap_load_level`), `:422` (`automap_build_cells`) | `a842fac`, `docs/formats/saves.md` ("The automap"), `docs/formats/levels.md` | automap, saves |

What each match covers, and what it doesn't:
- **Quest flags.** Covered: the count, the byte count and the bit order. Not covered: where the 32 bytes sit in the save; upstream's offset is *Menzoberranzan*'s.
- **Doors.** Covered: doors move to the second set on the first read, the byte between the two sets, and a level file read back keeps its lists as stored. Not covered: upstream's 16-byte record (Strahd's is 10 bytes, `include/world.h`), and the enabled flag upstream sees set on exits, which `level_read` doesn't set (the records are copied unchanged).
- **Absence bit.** Covered: the bit, that the game sets it while loading a level, that hit points of 0 or less cause it, and that the story state can cause it. Not covered: in Strahd only hostile types (`mon_type_is_hostile`, `src/game/monster/kinds.c:39`) are hidden for their hit points, the time of day hides some types too, and a killed figure is marked absent at once unless its type respawns elsewhere (`combat_monster_remove`, `src/game/combat/combrule.c:244-250`); upstream's record layout and its other flag bits are *Menzoberranzan*'s.
- **Cell bit 0x0400.** Covered: the bit's meaning, that the game sets and keeps it, and that the map of the current level is built from it. Not covered: for a level other than the current one Strahd's automap reads the class bytes stored in that level's work file (`automap_load_level`), so there the bytes do matter; upstream's check was made on the level the party stood on.

## Not adopted

Differences from the disassembly (Strahd follows the disassembly):
- **Hit points of a newly placed monster** (`3808202`, `Runtime/Formats/SaveFolder.cs`, `RollHitPoints`): upstream rolls twice the hit dice in d8, marked as guessed; Strahd rolls the hit dice in d8 once, only for types whose flag word has a bit of 0x30000000, and gives type 8 0x37 (`level_place_monster`, `src/game/level/load.c:458-475`).
- **Death as a state value and flag 0x800** (`3808202`, `docs/formats/saves.md`, "NPCs"): that is *Menzoberranzan*'s record; Strahd's figure record has 0x16 bytes, describes state 3 as fleeing (`include/records.h:151`) and marks a killed figure with the absence bit (`src/game/combat/combrule.c:244-250`).
- **Exits enabled when a level is first read** (`7cfcca4`, `docs/formats/saves.md`, "Cell records and doors"): not found in Strahd's `level_read` (`src/game/level/load.c:347`), which copies the cell records unchanged; open for Strahd.
- **"Not yet recorded" automap byte 0x80** (`a842fac`, `docs/formats/saves.md`, "The automap"): Strahd's class byte for a cell not shown is 0xFF (`src/game/ui/automap.c:40`); the meaning of the other class bytes comes from the same place (`:41-48`), not from upstream's partial reading.
- **Plural forms in dialogue text** (`16df0c6`, `Runtime/Interaction/DialogueData.cs`, marked as inferred): upstream counts the members in the party; Strahd takes the singular when exactly one member is neither dead nor gone (`dialogue_expand_alternatives`, `src/game/script/dialogue.c:71`).

*Menzoberranzan* only:
- **The layout of `SAVE.DAT` and `LEVnnn.DAT`**, its offsets, record sizes and run-time addresses, and how a fresh level file is built: they describe *Menzoberranzan*'s files. See upstream's `docs/formats/saves.md` in the state `a842fac`; nothing of it is copied here. Strahd's layout comes from the disassembly (`include/lev_fmt.h`, `include/save_fmt.h`).

Marked as an assumption upstream:
- **Dialogue portraits at `RES1` entry 720 + *N*** (`f9eff8e`, `Runtime/World/PartyPanel.cs`): the entry base was in the repository before the fork; that the extractor's "portrait *N*" points into it is marked as assumed in upstream's own code.

Upstream's own interface:
- **Look line, examine card, dialogue window, its keys and its progress file** (`0fa02ff`, `16df0c6`, `0f3a74d`, `f4b5cd5`, `docs/interaction.md`): upstream says itself that none of it is the original's interface, and its dialogue follows the extractor's JSON format, while Strahd's conversations are script code from `RES9` (`dialogue_load_script`, `src/game/script/dialogue.c:61`; interpreter `script_step`, `:590`).

Approximations:
- **Automap marks on save** (`a842fac`, `Runtime/Interaction/ProgressSave.cs`): upstream marks each cell the party stood in and its eight neighbours, by its own account an approximation; Strahd marks the cells the view's rays cross each frame (`level_apply_view_cells`, `src/game/level/viewmark.c:16`).
- **Door open below position 4** (`7cfcca4`, `Runtime/Interaction/ProgressSave.cs`): a guessed threshold; Strahd's door motion is ported from the disassembly ([formats/levels.md](formats/levels.md), "Doors, leaves, switches, locks and decals (S)").

## Their method worth copying

Upstream accepts its save code only when reading and writing a real save gives the same bytes, and when a file it wrote loads in the DOS game and the game's next save keeps what was written (`042b7f7`, `5305701`, `a452488`; the method is described at the end of upstream's `docs/formats/saves.md`). The game runs on a copy of its folder, so the installed game is never touched. The saves here are checked the same two ways, for all three games: the same bytes after reading and writing, and slots of the engine's loaded in the original ([formats/saves.md](formats/saves.md)). Whether the original's next save keeps what was written was compared for *Menzoberranzan* and *Stone Prophet*.

## Leads for *Menzoberranzan*

Some of upstream's observations of *Menzoberranzan* fitted what *Strahd*'s disassembly shows and were kept here as leads. *Menzoberranzan* runs on the simulation since, and each has been read in its own program (`CODE.2`, addresses as in [architecture.md](architecture.md#provenance), "Provenance"; last checked on 23 December 2026). Upstream's commit and file are given in the state `a842fac`.

- **Automap class bytes** (`a842fac`, `docs/formats/saves.md`, "The automap"). *Observed upstream:* one floor byte on outdoor levels and another on indoor ones, small numbers for walls. *Read in M:* confirmed. Its rule is *Strahd*'s in the main: the floor byte goes by the sky, walls and doors have their classes, and a cell not shown is 0x80 (`0x00011870`, `0x00011554`; `MenzoAutomap.Classes`).
- **Hit points of a newly placed figure** (`3808202`, `Runtime/Formats/SaveFolder.cs`, `RollHitPoints`). *Observed upstream:* only even values in fresh level files. *Read in M:* confirmed, and M's own. Reading a level gives a figure twice the sum of its hit dice in d8 (`0x0002d068`), a figure created in play the sum alone; *Strahd* never doubles it (`WorldNumbers.HitPointFactor`).
- **Bits of a figure's flag word** (`3808202`, `docs/formats/saves.md`, "NPCs"). *Observed upstream:* bit 28 a fighting type, 29 a figure that has noticed the party, 30 a wandering one. *Read in M:* 30 is right. 28 and 29 are *Strahd*'s two states: 28 awake, which turns to the party and walks, 29 asleep, which waits until the party comes near (`0x0002fb00`; `FigureWalk`).
- **The floor list** (`a842fac`, `docs/formats/saves.md`, `Runtime/World/LevelPlay.cs`). *Observed upstream:* taking an item removes its entry, dropping one adds it at the end, and an entry has no fixed number. *Read in M:* confirmed. Taking (`0x00036388`) closes the gap, so the later entries move up by one (`0x0003402c`); dropping (`0x000365e4`) writes behind the last entry, and with 300 entries the first one goes before that. The engine's list has the same order (`FloorItems`).
- **Angle and compass** (`a842fac`, `docs/formats/saves.md`). *Observed upstream:* the compass at several stored angles. *Read in M:* settled from the program's movement (`0x00043458`): degrees, 0 towards y + 1, 90 towards x − 1 ([formats/saves.md](formats/saves.md#menzoberranzan)).

## Keeping track

Upstream's current state is fetched only when the owner says so; then only the commits since the last state reviewed are read, by the rule above. Each finding goes under "Confirmed for Strahd" or "Not adopted".

Last state reviewed: `a842fac` (11 December 2026).
