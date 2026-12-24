# Type tables

## Shape numbers

Every 3D object is drawn with a shape from `RES3`:

```
shape = kind_base + type_base + frame × views + view
```

`kind_base` values are `u16` in `INIT`:

| Kind | Offset (S) | S | Offset (M, P) | M | P |
|---|---|---|---|---|---|
| NPC | 0x06 | 0 | 0x0E | 25 | 3 |
| Object | 0x08 | 2169 | 0x10 | 1946 | 1565 |
| Item | 0x0A | 3316 | 0x12 | 2726 | 2110 |
| Effect | 0x0C | 4158 | 0x14 | 2976 | 2383 |

Shapes below the NPC base are shared effects.

## Wall sets and tiles in `RES4` (in `INIT`)

Checked in M. In P only one of the checks is made: read at the same offsets, P's table puts every face half of its 30 distinct levels on a wall texture or a column shape (8,216 halves: 7,522 walls, 694 shapes, none missing; `tools/level_dump.py prophet=DIR textures`, 21.12.2026, from the wall types in the level headers). The 16 regions of the desert, whose walls come from `LEVINFO`, have a line each there: 800 halves, 532 walls, 268 shapes, none missing (23.12.2026; without wall type 0x3F, which is not drawn; the same as the engine's `LevelTextures`). Not in official documentation: these fields were found in the game's own `INIT` and confirmed against the levels (see [levels.md](levels.md#drawing-a-wall-type-likely)).

| Offset (M) | Type | Field |
|---|---|---|
| 0x16 | `u16` | `RES4` entry of floor/ceiling tile 0 (M: 976) |
| 0x2A | `u16` × 15 | `RES4` entry where each wall set starts: sets 0–13, then the end of set 13 |

Wall set *s* is the block of entries from table entry *s* up to, but not including, table entry *s* + 1. The last value equals the tile start. M's values are 0, 130, 177, 227, 277, 317, 357, 427, 517, 657, 759, 819, 896, 946, 976. A block holds both wall textures (type 5) and column shapes (type 6). A level's wall-face texture numbers, and the overlays of its wall switches and locks, count from the start of its set's block.

- **Monsters, M and P:** 6 views. The walk block is 4 frames × 6 views, with views 2 and 4 empty (the back view, 3, is used instead). Attack and death frames follow.
- **Monsters, S:** 8 views, all drawn. The walk block is usually 4 frames, then 8 more.
- **Objects with 16 views** in S use 8 shapes.
- **Objects with 16 views in M also have only 8 pictures** *(inferred from data, not observed in game)*: view v uses picture v mod 8.
  - The bar's pictures turn through half a turn in 22.5° steps: 0 is end-on, 4 the full side, and 5–7 mirror 3–1.
  - A counter block looks the same after 180°.
  - Shapes 8–15 after a 16-view type's base belong to the next type: the bar's are the chair's.

## NPC types (`NPCS.DAT`)

`u32 count`, then records of 0x58 bytes (M, P) or 0x45 (S).

| Offset (M, P) | Offset (S) | Type | Field |
|---|---|---|---|
| 0x00 | 0x00 | `char[20]` | name |
| 0x14 | 0x14 | `u16` | shape base |
| 0x16 | – | `u16` | height *(likely)* |
| 0x18 | 0x16 | `u16` | collision radius, as a fraction of a cell |
| 0x1A | 0x18 | `u8` | views |
| 0x1B | 0x19 | `u8` | walk frames (S: idle frames) |
| 0x1D | – | `u8` | attacks: 1 or 2 |
| 0x1E | – | 9 bytes | first attack, see below; the second follows at 0x27 |
| – | 0x1E, 0x1F | `u8` ×2 | damage dice and sides |
| 0x30 | 0x1D | `u8` | hit dice |
| 0x31 | 0x21 | `s8` | armour class |
| 0x32 | 0x22 | `u8` | THAC0 |
| 0x33 | – | `u8` | ticks between two steps |
| 0x34 | 0x23 | `u32` | experience value |
| 0x40 | 0x31 | `u32` | resistances (half damage); S: one word for resistances and immunities |
| 0x44 | – | `u32` | immunities |
| 0x48 | 0x35 | `u32` | flags given to new NPCs |
| 0x50 | 0x3D | `u16[4]` | sounds *(likely)* |
| – | 0x25 | `s16` | wait: world steps between two animation or action steps |
| – | 0x27 | `u16` | added to the shade index when drawn (only type 3 has one) |
| – | 0x29 | `u8[8]` | idle frame sequence, when flag bit 27 is set |

M's attacks, read from the program (22 December 2026; `MenzoData.NpcTypes`, `FigureCombat`). An attack is 9 bytes: dice count, sides and the sum added (`u8` ×3), flags (`u16`), pictures (`u8`), half the reach in 1/65,536ths of a cell (`u16`), the picture it strikes in (`u8`). Flags: 0x01 turns to stone, 0x02 paralyses, 0x04 lightning and 0x08 a ball of fire from afar, 0x20 poisons, 0x40 corrodes armour. Every attack in the data has 3 pictures, a reach of one cell and strikes in picture 1. The experience at 0x34 counts three times. The bits of the resistances and immunities are S's; the byte at 0x41 also holds the kinds of missiles that do not hurt the type. The words at 0x4C and 0x4D that make a type drain, poison or bring disease by itself are 0 throughout.

S, from revenloft-re (`include/records.h`, `src/game/monster/monster.c`), checked against the data:

- **Flag word** (0x35). Byte 0x35 bit 7 (`0x80`): slow, waits three times as long. Byte 0x38 bit 1 (`0x02`): absent; bit 2 (`0x04`): ambient, flutters about (bat, rat, crow); bit 3 (`0x08`): has the frame sequence; bits 4–5 (`0x30`): AI; bit 6 (`0x40`): erratic.
- **Idle animation.** Each world step (one per main-loop frame, 2 ticks of the 18.2 Hz timer, about 110 ms) a standing NPC counts its timer down. At 0 it walks (AI or erratic), flutters (ambient) or moves to its next frame, then waits `wait` steps (× 3 when slow). The picture so changes every `wait` + 1 steps. Over the 32 levels: 1,066 spawns walk, 127 flutter, 43 animate in place, 22 have one frame. The engine moves them the same way (`Monsters`).
- **Combat fields** (revenloft-re `include/records.h` `struct monster_type`; read into `MonsterType` since the combat stage). 0x1A `u8`: pictures of the attack states; 0x1B `u8`: light it gives the view; 0x1C `u8`: flee threshold, non-zero puts a hit figure in state 3 (every hostile type but 0x21). 0x1E–0x20 `u8` ×3: attack dice count, sides and the sum added. 0x21 `s8`: armour class; 0x22 `u8`: to-hit value; 0x23 `u16`: experience for its death. 0x29 `u16[4]`: step length per frame, where the type has no frame sequence. 0x31 `u32`: immunities – `0x4000` edged, `0x8000` blunt weapons and bare hands, `0x20000` enchanted weapons up to +2, `0x40000` from +3 (B055 as decided; in the data PYRE ELEMENTAL, STRAHD and BANSHEE). 0x39 `u32` (overlapping the next): bit 0 poisons, bit 5 (`0x20`) paralyses. 0x3A `u32`: `0x02` drains a level, `0x04` strength, `0x10` brings disease, `0x20` undead. 0x3D `u16`: growl; 0x3F, 0x41 `u16`: attack and hurt sound (from INIT entry 10); 0x43 `u16`: death sound (from entry 11, 0 its first).
- **Picture.** `NPC base + shape base + row × views + view`, where `row` is the frame, or `sequence[frame]` with a sequence. The other states (revenloft-re `src/engine/view/sprites.c` `view_collect_monsters`, ported as `Simulation/View/DrawList`): states 1 and 2 (attacks next, recovers) count on from the end of the walk block (frames × views) by (0x1A + 0x1C) × (state − 1), plus a view step 0–2; state 3 (hit) shows picture 0x1A + coin × (0x1A + 1) after the walk block, without a view: the coin is drawn from the game's generator seeded with the figure's number, which is then seeded again from the tick count (so every present figure on a cell in view draws, even one behind the eye, too near or in the fog). An ambient figure of type 0x51 (crow) shows frames × mode (state bits 14–15) + frame, plus the view. Type 8 (Strahd) has a layout of its own: mode 3 frame + 12; otherwise hit 10 + coin (from the running generator), attacking mode × 2 + 4 + state − 1, standing the frame. It is drawn at (size × 120 + 108) / 216 in two layers, the upper one 0x12 pictures on and 88 sprite pixels higher. A glowing figure (flag bit 3) gets a halo, missile picture 0x41. The simulation's draw list holds all of this, and Presentation shows the figures' pictures from it (`FigureCards`, `SightPictures`).

## Item types (`OBJECTS.DAT`)

`u32 count`, then records of 0x41 bytes.

| Offset | Type | Field |
|---|---|---|
| 0x00 | `char[40]` | name |
| 0x28 | `u16` | shape base |
| 0x2A | `u8` | views |
| 0x2B | `u8` | light the item gives (S: revenloft-re `include/records.h` `struct item_type`) |
| 0x2D | `u16` | inventory icon: `RES1` entry *(likely)* |
| 0x2F | `u8` | kind (see [Equipping](#equipping-m)) |
| 0x30 | `u8` | weight, in half-pounds *(observed)* |
| 0x31 | `s8` | sub: a container's container type; in S also the slot of a charged item's charges (the wands) |
| 0x32 | `s16` | magic: non-zero for a magic item (S) |
| 0x34 | `s8` | armour class change when worn *(likely)* |
| 0x35 | `u8` | grip, bits 0–1: 2 = two-handed *(likely)*: the quarterstaff, two-handed sword, halberd, composite bow and javelin of lightning. In S revenloft-re reads a `u16` here: grip in bits 0–1, speed in bits 2–5 |
| 0x36 | `u8` | M: speed *(likely)*. S: the high byte of the `u16` at 0x35, 0 for every item |
| 0x37 | `u8` | magic plus (enchantment); S has none from 0x80 on, so the combat rules take it as positive (DF-E9, B055) |
| 0x38–0x3A | `u8` ×3 | damage: dice, sides, bonus |
| 0x3B–0x3D | `u8` ×3 | the same against large creatures *(the bonus is unconfirmed)* |

**Armour class *(likely)*.** Byte 0x34 (`s8`) is non-zero only on armour (35 items), shields (6), three helms and the protection items (a ring, bracers, gauntlets, cloaks).
- Its values match the published AD&D table: leather and padded −2 (AC 8), ring mail −3, chain and elven chain −5, banded and bronze plate −6, plate −7, shield −1. The exception is scale mail, −5 here and AC 6 in the rules.
- The magic plus (0x37) appears to make armour and shields better. Drizzt's chain mail (item 349) is −5 with +4, as in his published mithral chain mail +4.
- **The plus counts for any item with a non-zero 0x34** *(observed for a cloak)*. The cloak of protection (−1, plus 2) counts −3 in the original: a cleric with DEX 9 and a shield went from AC 7 to 6 when it replaced his padded armour, and the elf with DEX 18 went from 1 to 3 when it replaced her elven chain mail. The ring of protection has a plus of 0, so it is the same either way.
- **Two-handed items** *(observed)*. While one hand holds an item with 0x35 = 2, the other hand's item doesn't count. A shield next to the composite bow left the elf at AC 1, and taking the bow away made it 0. The manual says items in the other hand are "unavailable". This was seen with the bow in the right hand only.
- The published dexterity adjustment, which is not from the data files, fits every AC seen: −4 at DEX 18, 0 at DEX 9. The engine takes the adjustment and the rule from the program (`PartyInventory`, `MenzoItems`).

The inventory icon is a `RES1` entry, a 16 × 32 picture *(likely)*. 13 of 14 items checked show what their names say: swords (Twinkle glowing blue), armour, helms, shield, bow, potion, the Guenhwyvar figurine.
- **The mage spell book (item 52)** has icon 0, a sack. The original shows it as `RES2` 11, a gold book *(observed)*.
- **In S** the icon is the picture on the hand buttons, on the cursor and in the inventory's pack (revenloft-re); the paper doll takes its pictures from the base `INIT` entry 1 names, except the rings (see [images.md](images.md#the-inventory-screen-s)).
- **Picture on the character's figure:** `RES1` entry *icon* + 360 (see [images.md](images.md#the-character-screen-m-observed)). Armour has two pictures, *icon* + 360 and the next entry, for tall and short figures *(inferred)*.
- **Weight (+0x30) is in half-pounds** *(observed)*. The original's message bar shows half the value: long sword 8 "WEIGHT:4", mace 20 "10", cloak 2 "1", mage scroll 1 "0.5".

### Equipping (M)

**Read from the program (22 December 2026).** `ItemRules`, `HandRules` and `PartyInventory` follow these rules with the numbers in `MenzoItems`; where the observations and guesses further down differ, this list holds.
- **Weapons by class.** Fighters and paladins, also as one of several classes: everything. A ranger alone: everything, but the lists of a mage or thief class beside it still hold. A cleric without a second class: no weapon of kind 10 and none of the items 0x19, 0x1C, 0x1D, 0x30. Mages and thieves have a list each; a mage/thief may use both, and a thief who is also a cleric is free of the thieves' list.
- **Rear rank.** On a level without a sky, while someone stands in front: only two-handed items, throwing weapons, and the items 0x19 and 0x7D.
- **Two weapons.** A two-handed item locks the other hand. Without a fighter, paladin, ranger or thief class the heavier hand is locked; with one, two daggers are always free, and otherwise grip and weight decide.
- **Armour.** A pure mage wears none. A thief, also as one of several classes, wears only 0xBC, 0xBE, 0xC8, 0xE0, 0x1D2, 0x1D4 and 0x1DE. A centaur wears only 0xDE, a kenku only 0xE0, which nobody else wears; others may wear 0xDE. Neither of the two wears a cloak, and a kenku neither helm nor quiver.
- **Slot 19** takes exactly 6, 0x19B–0x1A3 and 0x202–0x20A.
- **Load.** Five limits per strength (rows for 18/01 up to 18/00 between 18 and 19); the weight carried counts the contents of containers. A centaur counts half. The load changes the armour class (+1 and +3 in the two highest steps), the hit roll and the display; it slows nobody down.
- **Items that switch on** (0x5E, 0x60 and 0x62 among them) become the next number while they burn and last eight half hours.

**How the original was observed:** in DOSBox, the quick-start save, by moving items with the mouse on the character screen and reading the screen. The party is an elf fighter/mage and a human cleric. Nothing was decompiled.

**Kinds and slots** *(from data)*. `OBJECTS.DAT` has no class or race mask. The kind byte (0x2F) says where an item is worn:

| Kind | Items | Slot |
|---|---|---|
| 2 | shields | a hand |
| 3 | helms | head (17) |
| 4 | armour | body (16) |
| 5 | rings | rings (12, 13) |
| 6 | necklaces | neck (18) *(likely)* |
| 7 | bracers and gauntlets | wrists (20); a built-in character wears bracers there |
| 8 | cloaks and robes | body (16) *(observed)* |
| 9 | mace, quarterstaff, warhammer: exactly the blunt weapons | a hand |
| 10, 11 | edged and throwing weapons | a hand |
| 13, 15 | sling stones, arrows and bolts | a hand |
| 1 | containers; the two named QUIVER | shoulder (19); built-in characters wear them there |

Kind 0 holds everything else. That includes the bows, crossbow, slings, pick axe and javelin, which have damage dice.

**Seen in the original:**
- **Hands take anything.** A long sword went into the cleric's hand and was drawn there, swapping out his mace. A mage scroll went into a hand.
- **Armour and cloaks share the body slot.** A cloak dropped on the body swapped out the armour. So save slot 18 is not a cloak slot. The manual's areas are head, neck, hands, wrists, shoulder, body and two rings, which fits 18 being the neck.
- **Where on the figure doesn't matter for worn items.** A cloak dropped on the head went to the body, and armour dropped over a hand went to the body.
- **An item that isn't worn goes to the hand it is dropped on, or else the right hand.** A shield dropped on the empty left fist went to the left hand. A shield, then a scroll, dropped on the head each went to the right hand, the second one swapping out the first.
- **A shield is accepted next to a two-handed bow**, but it doesn't count (see above).

**From the manual** (the class pages and "Character Mannequins"):
- Clerics use mace, flail, staff, sling and war hammer.
- Mages use dagger and staff, and cannot wear armour.
- Fighters, paladins, rangers and thieves use all weapons.
- A centaur wears only centaur armour, and a kenku only kenku armour. No other race can wear kenku armour.
- Up to two rings go on the hand pictures. The neck takes amulets.
- A weapon a class can't use is held "in hand" but not "ready".

**From AD&D 2nd edition** *(inferred; neither the data nor the manual says)*:
- Mages and thieves use no shields.
- Thieves wear only leather, padded or elven chain armour.

**`EquipRules`** holds the observations and the manual's rules as code from before the program was read. The game no longer asks it; it uses only its slot and kind numbers, and the rules in play are those at the top of this section.
- It routes drops as observed.
- It checks the rules above. A multi-class character may use what any of their classes may.
- It refuses a class-illegal equip; the item stays where it was.
- **Fork:** the original was seen to *accept* the cleric's long sword. A setting (`enforceClassRules`) turns the class checks off, which gives the original's behaviour for hands. Whether the original refuses armour on a mage was not seen: the quick start has no pure mage.
- Matching items to the manual's weapon lists (DAGGER, STAFF, SLING, FLAIL, MACE, HAMMER; LEATHER, PADDED, ELVEN CHAIN; CENTAUR, KENKU) uses the item names, because the data has no such field.

Kind 12 is a key *(likely)*: all 18 kind-12 items in M are named "… KEY", and every lock's key item is one of them.

An item lying on the floor is drawn with shape *item base* + *shape base* (view 0) from `RES3`. Item and object shapes stand on row 127 of the 192-row shape space *(likely)*: 203 of M's 248 item shapes have row 127 as their lowest drawn row. NPC shapes stand on row 191.

## Object types (in `INIT`)

| | M, P | S |
|---|---|---|
| Count (`u16`) at | 0x5C | 0x24 |
| Record | 10 bytes | 7 bytes |
| Shape base (`u16`) | +0 | +0 |
| Views (`u8`) | +4 | +4 |
| Frames (`u8`, 0 = static) | +5 | +5 |
| Stacking height (`u8`) | +7 | – |
| Height offset (`s16`; M: 0xBF hangs from the ceiling) | +8 | – |
| Block half side (`u16`, 1/65,536 cell; ≤ 1 blocks nothing) | +2 | +2 |
| Light (`u8`) | +6 | +6 |

In S the sprite bases are INIT entries 3–5 (`u16` at 0x06, 0x08, 0x0A; see "Shape numbers"), and INIT has no tile start or wall-set table: the levels carry their textures in their headers. Entry 6 is the missiles' sprite base; entry 8 (`u16` at 0x10, 49 in S) the distance from the FM song groups in `RES5` to their MT-32 and General MIDI versions, which music devices 3 and 4 add (`alt_music_offset`, revenloft-re `src/res/gamedata.c`; see [sound.md](sound.md)); entries 9, 10, 11 and 12 the first sounds of the screens, the figures, the world and combat (`WorldRules`, read into `GameState`). For conversations, entry 13 is the first of the scripts' sounds, 15 the conversation screen's first picture in `RES9`, 16 the first speech and 17 the first script behind the pictures (see [scripts.md](scripts.md)); the sounds and voices of entries 13 and 16 play since the sound stage (roadmap item 45).

## Sky sets (in `INIT`)

After the object types come the missile types (`u16` count, 7-byte records laid out as the object types': shape base +0, block radius +2, views +4, frames +5, light +6; 12 types from byte 0x4F1, read as `GameInit.MissileTypes`) and then the sky sets (revenloft-re `src/res/gamedata.c` `res_load_sky_sets`): a `u16` set count, then per set a `u16` tile base (the `RES8` entry of its first cloud tile), a `u16` object count and that many 8-byte objects: `s16` picture, compass angle (the game's degrees), width in pixels and screen row of its top. A picture from 8 on counts from the tile base; 0–7 are the night pictures. The list is ended by picture 0; object 0 is the sun or moon, which the hour moves. A level's sky byte (header 0x290) picks its set. The engine reads them with `GameInit.SkySets` (`GameInitLayout.HasSkySets`) and draws them with `Simulation.ViewSky` ([sintab.md](sintab.md#sky)). In M and P one byte per level follows, for levels 0 to 54: the set its play screen's pictures come from (`GameInit.LevelPictureSets`; [images.md](images.md)).

S has two sets, tile bases 8 and 45, with 37 and 26 objects before the closing picture 0 (the sun first); levels 22 and 11 draw them. In `RES8` a cloud tile is 8 × 128 pixels (seven variants, then seven darker ones at +8 and +16), the sun 32 × 41, the night pictures 48 × 67, the mountains up to 128 wide. M has one row of seven cloud tiles for every light level, and there the tile base counts for every object but the first: the sun is `RES8` entry 8 itself, the mountains and clouds count from the base whatever their number (its program 0x47754; `ViewLayout.OneRowOfSkyTiles`).

### Drawing sprites in S

From revenloft-re (`src/engine/view/sprites.c`, `sprscale.c`, `vmath.c`, `src/game/level/load.c`); the numbers are checked in `dotnet/DreamForge.Tests/StrahdSpriteTests.cs`. The engine takes them from the game's `SpriteLayout`.

- **Canvas and scale.** Shapes are 128 rows; one sprite pixel is 7/8 of a wall texel across and down. The canvas' bottom edge stands 2 wall texels above the floor, so a sprite reaches 114 texels up. There is no height offset per type: hanging things are drawn high in the picture itself.
- **Depth.** A sprite is projected as if it stood 1/8 cell nearer the viewer. The engine moves the card 1/8 cell towards the camera along the camera's view.
- **View.** `a` = 45° × facing − direction from the sprite to the viewer, both clockwise from y + 1. The picture per number of views: 8 views ⌊(a + 22) / 45⌋ mod 8; 4 views ⌊a / 90⌋; 2 views ⌊(a + 22) / 45⌋ mod 2 (the even or odd eighth, not front and back); 1 view 0; 16 views ⌊(a + 11) × 10 / 225⌋ mod 16, then mod 8. Every view is a picture of its own, none is mirrored. An empty view (placeholder shape) shows nothing: figures stand with that side to a wall. The original takes the angle from the screen column ((127 − column) / 8 degrees); so does the simulation's draw list (`SpriteFrames.PickFrame`), from which Presentation takes figures and missiles, while S's fixtures and floor items use the true direction (`SpriteFrames.ViewAngle`). With 2 or 16 views every state takes the view as above. With 1, 4 or 8 views a figure in an attack state shows ⌊e / (8 / views)⌋ mod 5 mod 3 instead (type 0x21 adds nothing), where e = ⌊(a + 44 − (8 / views) × 22) / 45⌋ mod 8; a hit figure takes no view.
- **Items** always face y + 1, so their view depends only on where the viewer stands. Item type 0x54 lies on the floor as 0x58.
- **Object groups.** Types 2–31 form ten groups of three pieces (group (type − 2) / 3). Pieces 1 and 2 measure their view from the group's piece 0 and take the facing of the group's last loaded piece, so a long counter shows one view from all its parts.
- **Two-layer objects.** Types 0x3C–0x43 get an upper layer: the picture 8 on, the same size, 88 sprite pixels higher (cut 0x58 / 256 × twice the rows).
- **Animation.** Objects step to their next frame every world step, except type 0x54 (a hidden door whose frame a trigger sets).

Drawing objects and NPCs *(likely)*:
- **Object height offset.** This is inferred from M's data and checked only in renders. The offset (+8) appears to be how many rows the shape is lowered, negated.
  - 163 types have −64. Their shapes end on row 127, so −64 puts them on the floor.
  - 20 types have 0, and their shapes end on row 191 already.
  - 17 types have 191, and their shapes start at row 0. These hang from the ceiling (stalactites, lamps). On two-row levels they hang from the top of the upper row.
- **NPC placement.** An NPC's 104-wide canvas is centred on its spawn and stands on row 191. Flyers are drawn higher in the shape itself.
- **NPC types with no body.** Five types have 0 views or radius 0, are spawned in M, and are left undrawn: Drizzt, Matron Mother, Galeb Duhr and two priestesses. They look like script characters.
- **Views and facing.** A spawn's facing (0–7) appears to be a heading of facing × 45°, clockwise from y + 1. Views are evenly spaced, view 0 is the front, and the view number rises clockwise seen from above. The view shown is the angle between the heading and the direction to the viewer, divided by 360° ÷ views and rounded.
  - **Evidence for facing:** 11 of the 14 NPCs standing against exactly one wall face away from it.
  - **Evidence for the view order:** a Gnoll's six views show it facing the viewer, facing the viewer's left, a three-quarter back view facing left, its back, then the same on the right.
  - **Checked in renders:** level 1's bar and bench are rows of 16-view pieces. They come out whole from the front and from the side. With the opposite rotation, the bar shows its back to the stools.
- **Empty views.** The pattern varies among six-view NPC types in M:
  - 18 draw all six views.
  - 13 leave views 2 and 4 empty, as above.
  - 18 draw only views 0, 1 and 5.

  Spider Mage draws only views 2–4. In the program 13 types have all their views, and every other hostile type shows view 3 for views 2 and 4; an empty view shows nothing (`MenzoDrawList`).
- **Facing checked in the game (level 1).** The innkeeper faces you from everywhere you can stand: the bar blocks the way behind it. He is one of the types that draw only views 0, 1 and 5, so he never shows a back. Sprites are not plain billboards: the 16-view bar pieces only join into one counter when each piece turns with its facing.
- **Collision.** Checked in the game: the bar, tables, chairs and other objects block the player.
  - **NPCs:** the radius at 0x18 is taken as 1/65,536ths of a cell (like spawn fractions). 80 of M's types have 28,466 (0.43 of a cell); the rest have 0.
  - **Objects:** a square of the type's half side (+2 in the table above) around the object; 1 or less blocks nothing.

Object types have no names. Effect types are 7-byte records: shape base at +0, views at +4, frames at +5.
