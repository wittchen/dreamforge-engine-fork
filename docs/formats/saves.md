# Saves (`SAVE.DAT`)

## *Menzoberranzan*

| Part | Size |
|---|---|
| Name | 50 |
| State block: plot flags first (32 bytes), later position, level and options | 0x2F2F |
| Ticks, clock | 4 + 4 |
| Item on the cursor | 4 |
| Party | 4 × 0x41C |
| Effects: `u32 n`, then `n` records of 0x10 + 0x24 | 4 + n × 0x34 |
| Game time | 4 |
| 94 containers, each `capacity` × `s16` items, 1 byte of slot bits, `capacity` extra bytes | varies |
| State | 0x14 |
| Built-in characters | 9 × 0x41C |
| State | 0x10 |

Container capacities are in the program, not in the save. Level and position in the state block: `s32` level at 0x38, `s32` y at 0x3C, `s32` x at 0x40 (16.16), `s32` angle at 0x44, counted from the block's start behind the 50 bytes of the name (the level is at 0x6A of the file). Counted from the start of the file: the ticks at 0x2F61, the time of day at 0x2F65 (16.16 hours, the hour is the high word) and the item on the cursor at 0x2F69 (−1 none).

Read from the program (22 December 2026), counted from the start of the file: how many members see illusions 0x52, detect enemies 0x56 and detect magic 0x5E, and the burnt time of the nine items that switch on, one byte each, from 0x2F4D. The game clock is the `u32` behind the effects list, without the two spell bar fields S has before it.

The game's own fields in the state block, read from the program (22 December 2026; `MenzoSaves`), from the start of the file:

| At | Type | Field |
|---|---|---|
| 0x5A, 0x62 | `s32` | how many members are under effect 0x22, and under 0x2B or 0x2C |
| 0x66 | `s32` | the view turns by itself |
| 0x7A, 0x7C | `u16` | the engine's own, in bytes the program never uses: the ticks left of the effects 0x2E and 0x32 put away with a helm that was taken off, 0 for none (DF-E684) |
| 0x2F0E | 4 × `u8` | the spell bars open |
| 0x2F12 | `u8` | the world map is to open |
| 0x2F1A | `s32` | the party's height, 212 on the floor |
| 0x2F22, 0x2F2A, 0x2F2E, 0x2F32, 0x2F36 | `s32` | the counters of darkness (effects 0x2D, 0x30 and the items switched on), light (1, 0x0A, the items, and light 0x33 in a hand), and of the effects 0x20 and 0x2A, 0x1E and 0x31, 0x1F |
| 0x2F3E, 0x2F40 | `s16`, flag | the boat ride's picture, and whether it runs |
| 0x2F44, 0x2F48 | `s32`, `u8` | the game clock at which the woken item 0x79 sleeps again, and the step of its blow, which goes back as read: after a load no blow is under way (`MenzoHooks.Loaded`) |
| 0x2F4A | `u16` | a bit for each area of the automap's map of the areas the party has been in |
| 0x2F4C | `u8` | a bit for each of the first eight items switched on |
| 0x2F4D | 9 × `u8` | the burnt time of the nine items that switch on |
| 0x2F56 | `u8` | the counter of the switched protection |
| 0x2F5C, 0x2F5D | `u8` | 1 while the effects 0x32 and 0x2E work: switches, the end of either on any member clears it |
| 0x2F6C | `u8` | the plus a spell gave the item on the cursor |

Quest flag 0xAA is the engine's own: the remark on an item left behind has been said (DF-E686).

The records of the effects list are the missiles and thrown items: the place and state of a level's objects (levels.md, "The work file (M)"). The extra bytes of a container are the plus a spell gave the item in each slot.

- **Writing.** The engine keeps the block as read and puts the fields it has over it, so what it does not know goes back unchanged. A counter keeps the distance it had from what the party had when the save was read. The strength a helm gave stands in the second of the record's two saved strengths; the original leaves 0 there, which counts as one point given, and the engine writes -1 for none.
- **Checked against the original** (22 December 2026): four slots written by the program, loaded and collected again by the engine, have the same bytes in `SAVE.DAT` and in every `LEVnnn.DAT`, but for two things meant so: the fixtures' pictures, which the view drawn after loading turns on, and one map cell of a level left (DF-E298). Two slots written by the engine (one played on, one with an open door, an item put down, a full container, a burning lantern and a levitating party) load in the program, which writes the same bytes again but for its step counter, clock rest, animation phases and the runtime fields of the current level.

- **Checked against data.** Both M sample saves hold level 1, y 4.5 and x 6.5 or 6.088 (grid units, as in spawns), and angle 180. Those positions are in the middle of the inn.
- **Time of day.** The sample save holds hour 21 and 783 ticks.
- **Angle.** Degrees, 0 towards y + 1, 90 towards x − 1, as in *Stone Prophet*; read from the program's movement (`0x43458`). 180 faces the bar.

## *Stone Prophet*

The same, with a state block of 0x36EC bytes, effect records of 0x10 + 0x2C, and 8 bytes of version text at the end.

Read from the program (22 December 2026), counted from the start of the file: the ticks at 0x371E, the time of day at 0x3722, the item on the cursor at 0x3726 with its identified byte at 0x3728, the party from 0x372A, the number of effects at 0x479A. The plot flags, the counters at 0x52, 0x56 and 0x5E and the position are where *Menzoberranzan* has them. A character record is *Menzoberranzan*'s up to 0x31E; from 0x31F on it holds fields that game does not have. The engine's layout is `ProphetSaves`. Checked on the save the game ships, `SAVE01/SAVE.DAT` in the installed folder (beside `CODE.2`, not beside `INIT`, which is on the disc): it gives the place, angle and hour of the program's own new game, and holds 150 effect records. The blocks add up to its length with the 686 places the program's own table gives the 94 containers.

Written and read by the engine (22 December 2026; `SaveLayout`, `ProphetSaves`, `StoneProphetSaveTests`). The shipped save read and written gives the same bytes from 0x32, and through a running game all but the bytes named here:

- **The last 8 bytes** name the version that wrote the file (`Ver 1.10`); neither program reads them. A save only read keeps its own, a running game writes `Ver 1.10`.
- **Effect records** are stored one after the other as 0x10 bytes of place and 0x2C of state each; the tick on the game clock at which one ends stands at 0x14 of the state. A bite in flight (type 0x18) holds who sent it at 0x18 of the state (DF-E702), under 0x5D in the top byte: the figure's type, and its attack's flags from bit 8 on. The program neither sets nor reads these four bytes; without the mark the bite only hurts.
- **Charges:** the file holds 20 of the 33. The engine puts the other 13 into 0x36A6–0x371D, which the program never refers to: their count, then one byte each (DF-E501). At 0x20 of the same range stands whether the one scroll that is read once was read (DF-E502). At 0x21 stands whether the rule of item 0x94 is still to come. From 0x22 on stand the locks each member has failed at as a thief (DF-E701): for each of the four members how many and the member's level as a thief, one byte each, then from 0x2A on two bytes for each lock, member after member, the level in the upper 5 bits and the cell in the lower 11; there is room for 39, the latest are kept. The original keeps these bytes and ignores them; a save without them brings the start's charges and only the last lock each thief tried.
- **Strength of the enemies** (0x3662, 0 to 3): the original computes it only for a new game and adds it to the figure types in memory, so a program started later forgot it. The engine sets the types from the save after every load (DF-E503). A save without a level file is a new game's: the first level entered computes it anew.
- **Further fields of the state block,** `s32` each: the party's height 0x3622, what pushes it 0x3646 (degrees), 0x364A (cells left) and 0x364E (on), the day of the week 0x366E and the days 0x369E, two counts of used items 0x3676 and 0x367A, rations taken 0x367E, the desert's edge 0x3682 and 0x3686, the deeds the story counts 0x3666, how often one item was used at its place 0x3672, a tick of figure type 0x36 0x369A, the game time of companion 5's rule 0x36A2, and the state of `ProphetFilmsEnd`: its number 0x368A, its start 0x368E, the last part of film 0x0b 0x3692, its hours 0x3696. The effect counters are 4 bytes wide.
- **A member,** past *Menzoberranzan*'s fields: water in hours at 0x327, the level and cell of the lock last tried at 0x337 and 0x33B; the tick until which it is paralysed is at 0x19B.

**Checked against the original** (23 December 2026, set up as in [tools.md](../tools.md#menzoberranzan-and-stone-prophet)):
- **Its saves here.** Five slots written by the program, one of them with a level left, loaded and collected again by the engine, have the same bytes in `SAVE.DAT` from 0x32 and in every `LEVnnn.DAT`, but for three things meant so: the charges the original leaves out (DF-E501), the desert's music group, which changes with each arrival, and a hostile figure saved while it died, which is away after the load; the program sets the same bit when it loads that save. In a save made while the wind moved the party, the cells marked as in view are also those of the picture before, one cell off. The test is `StoneProphetSaveTests`, with the folder of such slots named by `DREAMFORGE_PROPHET_SAVES`; the slots stay the user's own.
- **The engine's saves there.** Two slots, the start and a changed game (a second level with an item with a trap and a fixture that holds items, a fire burning, changed charges and counts), load in the program at the same place, where the wind the second save holds pushes the party on. It writes the file of the level left with the same bytes. In `SAVE.DAT` it changes its picture counters, the clocks, the hour of water a load costs there, the music number, the bonus of an item no longer on the cursor, the push of the wind and what a fight brought, and it drops effect records that ended. In the current level the figures have moved on, cells came into view, and the header holds the walls of the region the party stands in, since the program copies a region's walls over it.

## *Strahd's Possession*

9,288 bytes if no missiles are in flight; each one adds 0x16. From revenloft-re (`include/save_fmt.h`, `src/res/save_fmt.c` `save_fmt_read`, `save_fmt_write`), checked against the shipped quick-start save `SAVE01` (`dotnet/DreamForge.Tests/StrahdSaveTests.cs`); the engine writes it back byte for byte from 0x32 (`StrahdSaveWriteTests`).

| Offset | Part | Size |
|---|---|---|
| 0x00 | Name: at most 49 characters and a zero; the engine puts 0xCE into the last byte (in M too) when the party has just arrived in a cell whose trigger, teleporter or spinner is still to happen | 50 |
| 0x32 | Plot flags | 32 |
| 0x52 | Level, x, y (16.16), angle | 4 × 4 |
| 0x62 | Effect counters: Detect Undead `s16`, Detect Enemies `s16`, See Illusions `s32`, Detect Magic `s16` | 2 + 2 + 4 + 2 |
| 0x6C | Ticks; time of day (16.16 hours, the hour is the high word) | 4 + 4 |
| 0x74 | Held item, a bit | 2 + 1 |
| 0x77 | Party | 4 × 0x248 |
| 0x997 | Missiles in flight: `s32 n`, then `n` records | 4 + n × 0x16 |
| | The member shown in each of the two spell bars (`s32` × 2), the game clock | 8 + 4 |
| | 62 containers, each `capacity` × `s16` items and 1 byte of slot bits | varies |
| | Ambient light `s32`, light boost `s32`; the charges | 4 + 4 + 15 |
| end − 16 − 10 × 0x248 | Built-in characters | 10 × 0x248 |
| end − 16 | Open containers, 4 per member: kind, type, state, item | 16 |

- **Position:** `s32` level at 0x52, then x (the column) at 0x56 before y (the row) at 0x5A, both 16.16 grid units, and the angle in degrees at 0x5E. The quick start holds level 22, (4.5, 4.5) and 270. The angle counts counterclockwise seen from above: 0 is towards y + 1, 90 towards x − 1, 180 towards y − 1, 270 towards x + 1, and turning left raises it (revenloft-re `src/game/party/move.c` `move_step_vector`, `party_motion_update`). The engine's yaw is 360 − angle. Checked in DOSBox: the quick start faces south, and its compass shows S at angle 270.
- **Containers:** one part per container type in type order, the capacities from the program (`StrahdItems`; 938 bytes in the quick start, ending where the ambient light is). Each slot holds an item number or −1; the byte after a type's slots marks the slots whose items are identified, bit *n* for slot *n*. The quick start holds the program's starting contents and no marks.
- **Charges:** 15 `u8` counters, one per charged item type's sub (the wands, the staff that holds a figure, the item that detects enemies); 12 each in the quick start.
- **Saves made for a comparison** (21.12.2026): the save probe (`tools/save_probe/`, [tools/README.md](../../tools/README.md#save-probe)), which references `dotnet/DreamForge.Tests`, makes a save at any place the way a start with `-level` does (`SimulationHost`): `GameWorld.Create`, `GameWorld.Start` with level, column, row and facing, the main loop run until no page is open (the arrival's pages closed by clicks), any flag the place needs set on the state (start options set none: the mirror's flight from level 0x12 needs quest flag 0x3E), then `SaveGames.Save` with a `FolderSaveStore` (the save screen's call) and, as a check, `SaveGames.Load` into a fresh world. Two such saves (levels 10 and 0x12, 9,288 bytes each) and one of level 9 written by the save screen loaded in the original in DOSBox without a message (roadmap item 42). The probe makes saves of S only.
- **Name:** the slot's name up to its zero; the game reads nothing behind it. The original wrote there what its path buffer held before (B150, the rest of `WORK\SAVE.DAT` and older paths); the engine writes zeros (Thomas, 19.12.2026), so a round trip is compared from 0x32 and the name up to its zero.
- **Last 16 bytes:** the fourth byte of each member's four is the container open in its window (`s8`, −1 for none). It keeps only the item number's low byte; the engine takes the full number from hand 1, where the open container always is (DF-E4, `OpenContainer.Restore`).
- **Built-in characters** are found from the end of the file, as in M: the container capacities are only in the program. In the quick start they start at 9288 − 16 − 10 × 0x248 = 0xD68 (GLORIANNA … FHALKEN). They are the templates of the ten companions who join in conversations, in the order of the program's farewell table; loading a save takes them into the game state (`GameState.NpcTemplates`), and a companion who leaves is written back into its template with its items cleared. The original keeps its program's start values for a template whose block it could not read whole; the fork does not support saves without the block.
- **What saving writes** (`SaveGames`, revenloft-re `save_image_collect`, `save_write`, `level_save_work`): a slot `SAVE00` (the quick save) to `SAVE10` holds `SAVE.DAT` and one work file `LEVnnn.DAT` per level visited ([levels.md](levels.md#the-work-file-s)). `SaveGames.Collect` takes every block from the game state (`GameState`: `QuestFlags`, `Level`, `PartyX`, `PartyY`, `Facing`, the four effect counters, `Clock.Ticks`, `Clock.TimeOfDay`, `HeldItem`, `HeldFlag`, `Party`, `MissileCount` and `Missiles`, `SpellPanelMember`, `Clock.GameClock`, `Containers`, `Ambient`, `LightBoost`, `ItemCharges`, `NpcTemplates`, `OpenContainers`); the original took the tick count between two such collections, because reading its timer could move the game clock, which the engine's clock never does there. A record is written from its bytes as read (`Character.Record`) with every field the engine knows put over them (`Character.Encode`), so the bytes it does not know (the age at 0x18, 8 bytes at 0x11B, 82 bytes from 0x1F6, the name's bytes behind its zero) go back as read; a record made new starts from zeros there. A companion who joined holds its template's record with status bit 0x80 and everything from 0x10B to the end cleared; a companion who leaves by the story (Vladislav, Irmgarde) goes back into its template, and its party slot becomes 0xFF in every byte with status 0x8000; the three who leave at the finale take neither step. A party standing in a marked cell (map bit 0x800) has had the cell's wall type taken off the map when it entered, kept only in memory (`MotionState.SavedCellWord`, revenloft-re `g_party_cell_saved`); the original saved the cell without it, so after loading in a new run the cell stayed open (DF-E65, a find of the fork; 47 such cells on 13 levels, none on the quick start's level): the engine writes the current level's work file with the cell's wall, and loading takes it off again while the party stands there (Thomas, 19.12.2026). A container type without a slot list would write its capacity's bytes from address 0 in the original (B1080; every type of the game has its list): the engine writes zeros. Loading (`SaveGames.Load`) reads the slot whole first and leaves the running game as it was when the slot holds no save or a file does not read (DF-E60; the original emptied its work folder before it knew); then the slot's levels replace the visited ones and the save is taken as `save_read` takes it, into the running game: the options (step movement, distance, sky), the active hand and the random numbers stay. A conversation's own state (counter, answers, timers, bases, speaker) is not in the save, and the original cannot save while one runs. Not checked: whether a newcomer takes over the open container of the member it replaces in the last 16 bytes (assumed not, since its hand 1 comes from the template).

## Character record

0x41C bytes in M and P, 0x248 in S. The first 0x6A bytes are the same in all three.

| Offset | Type | Field |
|---|---|---|
| 0x00 | `char[16]` | name |
| 0x10 | `u16` | status; 0x8000 = slot empty (M, P: or dead) |
| 0x12 | `s8` | portrait *(likely)* |
| 0x13 | `u8` | sex *(likely)* |
| 0x14 | `u8` | race |
| 0x15 | `s8[3]` | classes, −1 = none |
| 0x18 | `u16` | age in years (S: revenloft-re `include/records.h`, the creation program rolls it; M, P *likely*) |
| 0x1A | `u8` | alignment |
| 0x1B | `s8` | base armour class |
| 0x1C, 0x1E | `s16` ×2 | hit points, maximum |
| 0x20 | `s16[3]` | level in each class |
| 0x26 | `u32[3]` | experience in each class |
| 0x32 | `u8` ×12 | strength, dexterity, constitution, intelligence, wisdom, charisma: base and current value of each |
| 0x3E, 0x3F | `u8` ×2 | exceptional strength, base and current |
| 0x40 | `s16[12]` | backpack items, −1 = empty |
| 0x58 | `s16[2]` | rings *(likely)* |
| 0x5C | `s16[2]` | right and left hand |
| 0x60–0x68 | `s16` ×5 | body (armour, cloak or robe: they share it, *observed*), head, neck *(likely)*, shoulder (quiver), wrists (bracers, gauntlets) |
| 0x6A | 8 rows | mage spells, then 8 rows of cleric spells: 18 bytes a row, or 10 in S |

THAC0 is a `u8` at 0x18A (M, P) or 0x10A (S). After it come timers and lasting effects: 58 in M and P, 26 in S.

In M that part holds, read from the program (22 December 2026; `MenzoSaves.Layout`): the time each hand is still busy at 0x18B, temporary hit points at 0x193, the end of a paralysis at 0x19B, the strength and dexterity a spell adds at 0x1A3 and 0x1A7, the marks of the identified slots at 0x1AB, one byte per slot for the plus a spell gives a weapon at 0x1AF, the caster kind at 0x1C6, two words of effect bits at 0x1C7 and 0x1CB, the end of each of the 58 effects at 0x1CF, the 12 spells that can be held in a hand at 0x2DB with their ends at 0x2DF. The bytes in the shipped saves are zero there, so the places rest on the program alone.

In S the record also holds (revenloft-re `include/records.h`, `src/res/record_fmt.c`): temporary hit points `s32` at 0x113, the caster kind `u8` at 0x131 (bits: 1 priest, 2 mage, 4 paladin) and extra hit points `s32` at 0x1EA. The spell books at 0x6A (mage) and 0xBA (priest) are eight spell levels of ten cells each, one byte a cell: the low four bits are the times the spell is memorised (0xF: the spell is not in the book), the high four bits the casts left until the next rest; the cells [0][7] and [0][8] of the priest book are a paladin's Lay on Hands and the turning of the undead. The spell bar's level shown is an `s8` at 0x12F (read as an unsigned byte where the bar uses it) and its first line shown a `u8` at 0x130; the Stoneskin counter (revenloft-re `unk_1f2`) is an `s32` at 0x1F2. The engine reads and writes all of them (`SaveLayout.SpellsAt`, `SpellLevelShownAt`, `SpellFirstShownAt`, `StoneskinAt`); a companion joining clears the three fields with the record's run-time part, the books stay. The party strip's health bar counts hit points plus both (see [images.md](images.md#the-play-screen-s)). Status bits in S (`StrahdParty`): 0x40 a possessed member who speaks (set by revenloft-re's `story_possessed_speaks`, cleared when the possession ends; known by its effect only: such a member does not speak an answer and cannot be dropped for a companion), 0x80 a companion, 0x100 possessed, 0x1000 paralysed, 0x4000 dead, 0x8000 gone.

**Reading a character (S).** Portraits are `RES1` 336 + 23 × sex + face, 46 later for a possessed member (status 0x100); `INIT` entry 2 holds 336. In `T` the race list starts at 15 as in M but has 6 races (0 human, 4 dwarf, 5 elf); the other lists start three entries earlier: class 21 + *c*, sex 27 + *s*, alignment 29 + *a*, the sheet labels STR–CHA at 47–52 and A.C., H.P., TOTAL XP at 54, 57, 58. The quick start's EHLIANNA reads as a female elf fighter/mage.

**A new character (S).** The creation program (CODE.1) hands the two new members to the game in the file `CHARS`: the four records, 4 × 0x248 = 2,336 bytes, in the party block's format (revenloft-re `src/game/chargen/chargen.c`, `chargen_init`, `chargen_write_chars`; the shipped data holds no `CHARS`). Every byte starts as 0xFF; members 2 and 3 stay so but for the hand cooldowns (0x10B), the temporary hit points (0x113) and the armour spell's absorption (0x117), which are 0. A made member gets name (the 16 bytes cleared first), status 0, portrait, sex, race, classes, age, alignment, armour class base 10, hit points at the maximum, a level and experience per class (35,004 points shared by the classes; the slots of missing classes keep what they held: 0xFF from the start, or the values of an earlier roll of the member, as the class screen clears only the classes), the six abilities and the exceptional strength with the current value equal to the base, the starting equipment (head, body, both hands and backpack slots 1–10; the other slots keep −1) and the caster bits (1 priest, 2 mage); its spell cells and THAC0 keep 0xFF and the run-time part from 0x10B is 0. The game completes the records when the new game starts (`party_init_new`: THAC0, spell books, the mage's spell book item). The engine does not write the file: `Simulation/Creation/CreationRules.Finish` returns the records for the new game (the hand-over to the new game is built with the creation's screens).

### Reading a character (M) *(checked against data)*

Checked with `tools/save_dump.py` on two saves of M, the shipped quick start and a quick save, and on saves of P: the shipped one, one the original wrote and one of this engine's.

- **Where the records are.** The party is at 50 + 0x2F2F + 12 = 0x2F6D. The built-in characters are the 9 records just before the last 0x10 bytes of the file, so they can be found without the container capacities. The ninth built-in record is all zeros.
- **Empty party slot:** status 0x8000 and every other byte 0xFF.
- **Anchors that agree:**
  - Drizzt, built-in 4: race 8, class 2, level 15, 2,250,000 XP, abilities 13, 20, 15, 17, 17, 14, alignment 4.
  - The quick-start save, titled "elf fighter/mage, human cleric", holds a race 5 with classes 0 and 4 and a race 0 with class 3.
- **Names *(likely: each list is in the order that matches every anchor)*.** In the text file `T` (see [text.md](text.md)):
  - race *r* is entry 15 + *r*: human, half-elf, halfling, gnome, dwarf, elf, centaur, kenku, drow
  - class *c* is entry 24 + *c*: fighter, paladin, ranger, cleric, mage, thief
  - sex *s* is entry 30 + *s*: male, female
  - alignment *a* is entry 32 + *a*: lawful good, lawful neutral, neutral good, true neutral, chaotic good, chaotic neutral

  Drizzt comes out as a male chaotic good drow ranger. The built-ins' races match their portraits and gear: a kenku face, a centaur wearing centaur armour, a bearded dwarf and gnome. Dialogue tests number these lists differently (see [scripts.md](scripts.md#who-speaks)).
- **Sheet labels** in `T`: entries 50–55 are STR, DEX, CON, INT, WIS, CHA, then AGE, A.C., LEV, LEVS, H.P., TOTAL XP, XP TO NEXT LEVEL, LEVEL (56–63).
- **Item slots** hold `OBJECTS.DAT` item types: Drizzt holds the scimitars Icingdeath and Twinkle and carries the Guenhwyvar figurine, and a quiver slot holds a quiver.
- **Exceptional strength** is non-zero only with strength 18 (39, 50 and 52 in the samples).
- **Base armour class** is 10 in every sample. The AC from armour is not stored here.
- **THAC0 (0x18A)** is 15 and 16 for the party in the samples and 0 for every built-in character. It looks like it is worked out when a character joins.
- **Status** bits 0x08 and 0x10 are set on two built-ins; their meaning is unknown.
- **Portraits *(likely)*.** `RES1` entries 720 on are single 48 × 80 pictures (palette 0).
  - Entries 720–767 are men's faces (720 + 36 to 39 are drow, 760 a centaur, 761 a kenku), and 768–802 are women's.
  - Men's portrait numbers fit 720 + *portrait*: Drizzt 47 is a drow, the kenku 41 a kenku, the centaur 40 a centaur.
  - Women's portrait numbers point at men's faces that way. 768 + *portrait* gives two women, one of them an elf as the character is. So a woman's portrait is taken as 720 + 48 + *portrait*, which the original's opening screen confirms ([images.md](images.md), "Observed in the original").
  - Later entries repeat the faces in another order, then hold NPC portraits.
  - `RES0` entries 54–57 and 77–81 are sets of 5 to 10 pictures of 48 × 80, with a transparent colour: shrinking rings (blue, pink, green: 54–56 have the same shape), coloured crescents (57), golden swirls (77), bubbles and sparkles (78–81). 57 and 77–81 are the pictures of the spell animations over a portrait (`FxAnims` in `MenzoSpells`, which count from `RES0` 11). What 54–56 are for is not known.
