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

Container capacities are in the program, not in the save. Level and position in the state block: `s32` level at 0x38, `s32` y at 0x3C, `s32` x at 0x40 (16.16), `s32` angle at 0x44.

- **Checked against data.** Both M sample saves hold level 1, y 4.5 and x 6.5 or 6.088 (grid units, as in spawns), and angle 180. Those positions are in the middle of the inn.
- **Angle *(likely)*.** The angle is taken as degrees, with the same convention as spawn facing (0 = towards y + 1, clockwise). 180 then faces the bar. Not checked in the game.

## *Stone Prophet*

The same, with a state block of 0x36EC bytes, effect records of 0x10 + 0x2C, and 8 bytes of version text at the end.

## *Strahd's Possession*

9,288 bytes if no missiles are in flight; each one adds 0x16. From revenloft-re (`include/save_fmt.h`, `src/res/save_fmt.c` `save_fmt_read`), checked against the shipped quick-start save `SAVE01` (`dotnet/DreamForge.Tests/StrahdSaveTests.cs`).

| Offset | Part | Size |
|---|---|---|
| 0x00 | Name | 50 |
| 0x32 | Plot flags | 32 |
| 0x52 | Level, x, y (16.16), angle | 4 × 4 |
| 0x62 | State | 2 + 2 + 4 + 2 |
| 0x6C | Ticks; time of day (16.16 hours, the hour is the high word) | 4 + 4 |
| 0x74 | Held item, a bit | 2 + 1 |
| 0x77 | Party | 4 × 0x248 |
| 0x997 | Missiles in flight: `s32 n`, then `n` records | 4 + n × 0x16 |
| | State, game time | 8 + 4 |
| | 62 containers, each `capacity` × `s16` items and 1 byte of slot bits | varies |
| | State; the charges | 4 + 4 + 15 |
| end − 16 − 10 × 0x248 | Built-in characters | 10 × 0x248 |
| end − 16 | State, 4 per member | 16 |

- **Position:** `s32` level at 0x52, then x (the column) at 0x56 before y (the row) at 0x5A, both 16.16 grid units, and the angle in degrees at 0x5E. The quick start holds level 22, (4.5, 4.5) and 270. The angle counts counterclockwise seen from above: 0 is towards y + 1, 90 towards x − 1, 180 towards y − 1, 270 towards x + 1, and turning left raises it (revenloft-re `src/game/party/move.c` `move_step_vector`, `party_motion_update`). The engine's yaw is 360 − angle. Checked in DOSBox: the quick start faces south, and its compass shows S at angle 270.
- **Containers:** one part per container type in type order, the capacities from the program (`StrahdItems`; 938 bytes in the quick start, ending where the ambient light is). Each slot holds an item number or −1; the byte after a type's slots marks the slots whose items are identified, bit *n* for slot *n*. The quick start holds the program's starting contents and no marks.
- **Charges:** 15 `u8` counters, one per charged item type's sub (the wands, the staff that holds a figure, the item that detects enemies); 12 each in the quick start.
- **Last 16 bytes:** the fourth byte of each member's four is the container open in its window (`s8`, −1 for none). It keeps only the item number's low byte; the engine takes the full number from hand 1, where the open container always is (DF-E4, `OpenContainer.Restore`).
- **Built-in characters** are found from the end of the file, as in M: the container capacities are only in the program. In the quick start they start at 9288 − 16 − 10 × 0x248 = 0xD68 (GLORIANNA … FHALKEN). They are the templates of the ten companions who join in conversations, in the order of the program's farewell table; loading a save takes them into the game state (`GameState.NpcTemplates`), and a companion who leaves is written back into its template with its items cleared. The original keeps its program's start values for a template whose block it could not read whole; the fork does not support saves without the block.
- **What saving will have to write after conversations** (the engine only reads saves so far): a companion who joined holds its template's whole record with status bit 0x80; a companion who leaves by the story (Vladislav, Irmgarde) goes back into its template, and its party slot becomes 0xFF in every byte with status 0x8000; the three who leave at the finale take neither step; scripts set plot flags. What conversations change in a level (figures sent away by op 22, items dropped by op 41, a hand-over or a farewell, the wall opened after conversation 0x1f, the fixture gone after 0x13) belongs in the level's work file (`LEVnnn.DAT`, [levels.md](levels.md)), which the engine keeps in memory only. A conversation's own state (counter, answers, timers, bases, speaker) is not in the save. Not checked: whether a newcomer takes over the open container of the member it replaces in the last 16 bytes (assumed not, since its hand 1 comes from the template).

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

In S the record also holds (revenloft-re `include/records.h`, `src/res/record_fmt.c`): temporary hit points `s32` at 0x113, the caster kind `u8` at 0x131 (bits: 1 priest, 2 mage, 4 paladin) and extra hit points `s32` at 0x1EA. The spell books at 0x6A (mage) and 0xBA (priest) are eight spell levels of ten cells each, one byte a cell: the low four bits are the times the spell is memorised (0xF: the spell is not in the book), the high four bits the casts left until the next rest; the cells [0][7] and [0][8] of the priest book are a paladin's Lay on Hands and the turning of the undead. The spell bar's level shown is an `s8` at 0x12F (read as an unsigned byte where the bar uses it) and its first line shown a `u8` at 0x130; the Stoneskin counter (revenloft-re `unk_1f2`) is an `s32` at 0x1F2. The engine reads all of them (`SaveLayout.SpellsAt`, `SpellLevelShownAt`, `SpellFirstShownAt`, `StoneskinAt`); a companion joining clears the three fields with the record's run-time part, the books stay. The party strip's health bar counts hit points plus both (see [images.md](images.md#the-play-screen-s)). Status bits in S (`StrahdParty`): 0x40 a possessed member who speaks (set by revenloft-re's `story_possessed_speaks`, cleared when the possession ends; known by its effect only: such a member does not speak an answer and cannot be dropped for a companion), 0x80 a companion, 0x100 possessed, 0x1000 paralysed, 0x4000 dead, 0x8000 gone.

**Reading a character (S).** Portraits are `RES1` 336 + 23 × sex + face, 46 later for a possessed member (status 0x100); `INIT` entry 2 holds 336. In `T` the race list starts at 15 as in M but has 6 races (0 human, 4 dwarf, 5 elf); the other lists start three entries earlier: class 21 + *c*, sex 27 + *s*, alignment 29 + *a*, the sheet labels STR–CHA at 47–52 and A.C., H.P., TOTAL XP at 54, 57, 58. The quick start's EHLIANNA reads as a female elf fighter/mage.

**A new character (S).** The creation program (CODE.1) hands the two new members to the game in the file `CHARS`: the four records, 4 × 0x248 = 2,336 bytes, in the party block's format (revenloft-re `src/game/chargen/chargen.c`, `chargen_init`, `chargen_write_chars`; the shipped data holds no `CHARS`). Every byte starts as 0xFF; members 2 and 3 stay so but for the hand cooldowns (0x10B), the temporary hit points (0x113) and the armour spell's absorption (0x117), which are 0. A made member gets name (the 16 bytes cleared first), status 0, portrait, sex, race, classes, age, alignment, armour class base 10, hit points at the maximum, a level and experience per class (35,004 points shared by the classes; the slots of missing classes keep what they held: 0xFF from the start, or the values of an earlier roll of the member, as the class screen clears only the classes), the six abilities and the exceptional strength with the current value equal to the base, the starting equipment (head, body, both hands and backpack slots 1–10; the other slots keep −1) and the caster bits (1 priest, 2 mage); its spell cells and THAC0 keep 0xFF and the run-time part from 0x10B is 0. The game completes the records when the new game starts (`party_init_new`: THAC0, spell books, the mage's spell book item). The engine does not write the file: `Simulation/Creation/CreationRules.Finish` returns the records for the new game (the hand-over to the new game is built with the creation's screens).

### Reading a character (M) *(checked against data)*

Checked with `tools/save_dump.py` on two saves of M, the shipped quick start and a quick save.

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
  - Women's portrait numbers point at men's faces that way. 768 + *portrait* gives two women, one of them an elf as the character is. So a woman's portrait is taken as 720 + 48 + *portrait*. Not checked in the game.
  - Later entries repeat the faces in another order, then hold NPC portraits.
  - `RES0` entries 54–57 and 77–81 are sets of 5 to 10 pictures of 48 × 80, with a transparent colour: shrinking rings (blue, pink, green: 54–56 have the same shape), coloured crescents (57), golden swirls (77), bubbles and sparkles (78–81). They are probably spell effects drawn over a portrait. Which spell or state uses which set, the frame rate and whether they loop are not known.
