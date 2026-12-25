# Palettes, sprites, textures and shapes

## Palettes (`COLORS`)

`u8 count`, then `count` × 768 bytes: 256 RGB triples with 6 bits per component (0–63).

**Converting to 8 bits (a convention of this project, not part of the format).** The tools and the engine use `v × 255 / 63` with integer division, which covers the full range: 0 → 0, 63 → 255. The hardware-literal alternative, `v << 2`, tops out at 252. The two give different values, so anything that compares pixels must use the same one.

| Game | Palettes | Which to use |
|---|---|---|
| S | 15 | 0 for sprites, shapes and walls |
| M | 41 | 9 + the level's wall set for the 3D view and the play screen together; 24 the title, 25 the world map (read from the program). The sets 0, 1, 2, 4, 5 and 7 give palette 0's colours, the others differ from it in colours 225–255 at most. From 26 + the wall set on: the same for a party that sees in the dark (`MenzoSight`); 70 of the 256 colours differ (84 in wall set 13), black in the first sets and deep red here |
| P | 94 | 2 for common art; area = `wall_set + 4` (see [levels.md](levels.md)); examine picture + 65; dialogue scene = script number + 18 |

## Sprites (type 1)

Eight-byte header, then one continuous compressed stream:

| Type | Field |
|---|---|
| `s16` | number of sprites |
| `s16` | height |
| `u8` | width ÷ 8 |
| `u8` | transparent colour, `0xFF` = none |
| `u8` | compression |
| `u8` | flag |

Each sprite is `height × width` bytes, left to right and top to bottom. A large picture is stored as many sprites of height 1, one per row.

Type 2 has the same header, at the end of the data.

## Fonts (type 2)

In M the type 2 entries are `RES0` 0–10, and all are fonts. Checked on all 11; `tools/res_fonts.py` and the engine decode them identically.
- **Header length 136:** a 128-byte table, then the 8-byte sprite header above (128 sprites, height 11–15, width 8 or 16, transparent `0xFE`, LZSS).
- **The table holds each character code's width:** how far the pen moves after it. Space is 3, `A` is 4 in fonts 0 and 1.
- **Glyph *c* is sprite *c*.** The pixel stream is the same as type 1.
- **German letters:** in the fonts of S's German edition the sprites 25 to 31 are Ä, Ö, Ü, ä, ö, ü and ß (`GameFont.Glyph`); in the other fonts of the three games these have width 0. The engine fills them in M's and P's fonts itself (`UmlautGlyphs`).
- **On the character screen *(observed)*:** font 0 (white, 8 × 12) writes every text, with each character starting where the previous one's width ends. Font 1 (black) writes the number on the armour class shield.

## The character screen (M) *(observed)*

How it was observed: black-box. I ran the original in DOSBox with the quick-start save, clicked a portrait and took Ctrl+F5 screenshots of both views. Those are 640 × 400, each game pixel doubled across. Then I matched the decoded pictures and text against them pixel by pixel. The engine's version of both views matches those screenshots at every pixel (colour rounding ±1 aside).

- **Layout:**
  - The screen is 320 × 400, in four 80-pixel columns. Party slot *n* is column *n*.
  - An empty slot shows `RES2` 2 (a spider web, 80 × 400).
  - In the quick-start save the party is in slots 1 and 2, so webs fill columns 0 and 3.
- **Every column** draws `RES2` 0 (80 × 400, the statistics background). The paperdoll view draws only its first 114 rows. On top go:

  | What | Where (column-local) |
  |---|---|
  | name, font 0, centred: x = (80 − width) ÷ 2 | y 2 |
  | portrait (48 × 80) | (3, 16) |
  | hit point bar, colour 67, 4 wide, full = 80 tall | x 51, rows 16–95 |
  | `RES2` 6, gold shield; armour class in font 1 at (61, 22) | (56, 16) |
  | `RES2` 7 frame 0, a clock (5 frames, white to red) | (68, 16) |
  | switch box: `RES2` 5 in the paperdoll view; in the statistics view it is part of `RES2` 0 | (56, 67), 24 × 29 |

  Clicking the switch box flips that column between the two views. A right click closes the screen. Esc and clicking a portrait don't.
- **Paperdoll view:**
  - **The mannequin** (`RES2` 12–19, 80 × 182) is at (0, 114). The backpack grid (`RES2` 10, 80 × 104) is at (0, 296): 4 × 3 cells 18 × 34 apart, the item icon at (5, 1) in its cell.
  - **The mage spell book (item 52, icon 0)** shows as `RES2` 11, a gold book 24 × 35, over its whole cell.
  - **Worn pictures are `RES1` entry *icon* + 360, drawn at the mannequin's top left.** Seen for armour 560 and 550, helms 532 and 528, a long sword (400) and a mace (397), all matching pixel for pixel.
    - The left hand's picture (shield 391) is mirrored: pixel x lands on 78 − x.
    - The mannequin is drawn first, then the armour; the shield goes over the armour. The helm and the right hand's weapon overlap nothing else, so their order is not known.
    - *Inferred:* the +360 rule holds across the data. The 17 helm icons 163–179 line up with the 17 helm pictures 523–539, and ring icons 67–72 fall on the empty stubs 427–432 (rings have no figure picture).
- **Statistics view:**
  - **Font 0 throughout.** Class names are joined by `/`. Both value columns use two digits (`09`), and `18/39` for exceptional strength.

  | Line | y | x |
  |---|---|---|
  | classes; `LEVEL` + two spaces + levels joined by `/`; alignment; race and sex | 123, 136, 149, 162 | centred |
  | abilities (labels T 50–55) | 184 + 12 *i* | label 12; values right-aligned to 44 and 67 |
  | `A.C. n` | 260 | centred |
  | `H.P. cur/max` | 274 | centred, but one pixel right: x = (81 − width) ÷ 2 (both characters) |
  | `TOTAL XP`, `XP TO NEXT LEVEL` | 294, 347 | centred |
  | one row per class, 11 apart, centred on 320 (total) and 373 (to next); two classes: 314/325, 367/378 | | class name right-aligned to 34, number to 67 |

  The "to next level" values (14,498, 2,498 and 19,996) are the published AD&D 2nd edition experience tables. Those tables are not in the data.
- **Inferred, not observed:**
  - **Which mannequin each race and sex uses:**
    - 12: a man with a black panther, for drow (Drizzt and Guenhwyvar)
    - 13: a centaur, 80 × 286, which includes its own grid
    - 14: a kenku
    - 15 and 16: a tall man and woman
    - 17 and 18: a short man and woman, for halflings, gnomes and dwarves (19 is a copy of 18)

    The armour of the two quick-start characters hides whether they wear 15 or 16.
  - **Armour comes in pairs of pictures, a tall one and a short one.** The second of each pair starts 19 rows lower, and the short mannequins' heads are 19 rows lower and their fists 18. The engine uses the second picture on short mannequins and lowers helms by 19 rows and weapons by 18.
  - **The hit point bar shrinks from the top.**
  - **The left ability column is current, the right is the maximum.** They are equal in every screenshot.
- **Read from the program** (December 2026; `MenzoInventoryLayout`, `InventoryScreen.DrawDoll`), which the engine follows; where it differs from the inferences above, this holds:
  - **Mannequin:** 15 + sex, 2 further for the small races. A centaur has 13, a kenku 14, and a drow 12 while item 0x79 is in a hand.
  - **Clock picture:** the load's step, 0 to 4 ("Load" in [types.md](types.md#equipping-m)).
  - **Order:** quiver, body, neck, head, wrists (twice, the second mirrored), the rings, right hand, left hand (mirrored). On small figures the quiver stands 21 rows lower, the neck 19, the head 20, wrists and hands 18; the body's item takes its second picture.
  - **Rings** show their icons in two boxes at row 0xF8, columns 3 and 0x3D. They have no figure picture: `RES1` 427–432 are header-only.
  - The equip rules are in [types.md](types.md#equipping-m).

**Header-only entries (M).** Eight type 1 entries in `RES1` (427–432, 481, 583) end right after the 8-byte header and hold no pixels. A decoder that keeps reading takes the next entry's data. Checked: the engine's decoder and `tools/res_sprites.py` agree on all 972 type 1 entries in M's `RES0`, `RES1`, `RES2`, `RES7` and `RES8`, and both skip these eight.

## The play screen and character screen (M) *(likely)*

Found by looking at the pictures with palette 0, and measured from their own black areas.

- **`RES2` entry 95 is the play screen**, the first of five versions 31 entries apart. The level picks its version by a byte in `INIT` ([types.md](types.md)), its palette by the wall set (above). It is 320 × 400 pixels, stored as 400 rows. It has:
  - a black 256 × 256 viewport at (32, 4) for the 3D view
  - four black 48 × 80 boxes, the size of a portrait, at (4, 312), (57, 301), (215, 300) and (268, 312)
  - an arrow pad and command buttons
- **The pixel shape agrees with the walls.** On a 4:3 display a 320 × 400 pixel is 5/3 as wide as it is tall, the same texel shape found on level 1's dartboard (see [levels.md](levels.md)). The title screen (`RES0` 11) is also 320 × 400.
- **Party strip:** party slots fill the boxes from left to right; the hit points are a bar beside the portrait, and no names are written (`MenzoScreen.Layout`; observed, below).
- **Controls on the play screen** (read from the program, `CODE.2` 0x37800 and 0x38928; `MenzoScreen.Controls`):
  - **Arrow pad:** a 3 × 3 grid at (136, 292)–(183, 365).

    | | Left | Middle | Right |
    |---|---|---|---|
    | Top | forward and turn left | forward with a faster start (double arrow) | forward and turn right |
    | Middle | turn left | forward | turn right |
    | Bottom | strafe left | back | strafe right |

  - **Left of the pad:** a column of four buttons: a list (the options), an arrow into a figure (quick save), a parchment marked N (the automap) and an arrow out of a figure (quick load).
  - **Top corners:** each has a small framed bar above a web emblem. Both open the game menu.
- **Cursors *(likely)*.** `RES0` entry 58 holds 14 pictures of 16 × 32:

  | Picture | Looks like |
  |---|---|
  | 0 | a pointer |
  | 1 | a speech bubble with "?" (talk) |
  | 2 | a sword (attack) |
  | 3, 4, 5 | forward and turn left, forward, forward and turn right |
  | 6, 7 | turn left, turn right |
  | 8, 9, 10 | strafe left, back, strafe right |
  | 11 | a golden hand (over something to use) |
  | 12, 13 | two small figures (not identified) |

  The movement arrows are the arrow pad's eight. The view's movement zones are in the program, not in the data: the thirds of S's view ("View zones" below). S keeps its cursors elsewhere (see "The play screen (S)").
- **Observed in the original (DOSBox, black-box).** I drove the game with synthetic key and mouse input and found the cursor in screenshots by template matching against `RES0` 58.
  - **Movement is smooth and continuous** while a key or the mouse button is held: frames 140 ms apart show the room receding gradually, with no whole-cell jumps.
  - **Hovering over the 3D view always shows the pointer.** The arrow cursor appears only while the left button is held.
  - **The held zones are a 3 × 3 grid**, the same layout as the arrow pad: forward and turn left / forward / forward and turn right; turn left / pointer / turn right; strafe left / back / strafe right. Boundaries were seen at 5/16 and 11/16 of the view in both directions (±1/32); the program has them at the thirds ("View zones" below).
  - **Turning is about 53° per second**, measured on the compass strip. Holding a turn zone turns continuously.
  - **The compass:** W is our yaw 180, N is yaw 270, E is yaw 0.
  - **The opening screen confirms:** the women's portrait offset (+48), and that party slots fill the portrait boxes left to right. HP is a vertical orange bar beside each portrait, with no names. Hand-slot icons sit above each portrait.
  - **The play-screen frame is purple** in the original's start level: its version there is the fourth (entry 188), a picture of its own.
  - **Projection *(observed)*.** First I made a fair comparison: our view rendered at 5:3, in the same pixel layout as the DOSBox screenshot (pixels doubled across), from the save's spot.
    - At equal width the original's whole view was about 0.66 as tall as ours: walls 85 vs 128 pixels, and the painting and chairs the same. It was not only the sprites.
    - The painting was 1.11 times as wide in the original.
    - Both fit one angle of about 82° across and down the 256 × 256 viewport, which the 4:3 display stretches 5/3 wide.
    - With that projection, the painting's height on screen puts the eye at 0.6 of a row (with an eye height of 0.5 it sits 3–5 pixels high).
    - **Settled by the program** (December 2026): 72.4° across and down with the eye 0.34 cells behind the party, and 0.604 of a storey high. The 82° above came from measuring with the eye on the party. See [sintab.md](sintab.md), "*Menzoberranzan*".
    - This holds for M only. S's projection is read from its `SINTAB` (72.4° across, 47.4° down, eye at 5/8 of a wall and 0.34 cells behind the party; [sintab.md](sintab.md)).
  - **Keys:** the left/right arrows strafe (the compass stays put while the view slides), keypad 9 turns right and the up arrow walks.
  - **Movement speed (rough):** strafing about 2.3 cells in 1.5 s, roughly 1.5 cells (5 m) a second. Measured by matching the view against our renders from known spots. The engine moves by the program's own motion since M runs on the simulation (`PartyDrive`, `PartyMotion`).
  - **Outside the inn at night (level 0), a drow fighter attacks at once.** The party could not move toward the buckets of water two cells south of the door. The view was dark red there (probably the palettes of a party that sees in the dark, "Palettes" above), and a green splat with the damage number showed on the portrait that was hit.
  - **Pickup was not observed.** No item could be reached. The engine takes an item as the program does, by a click that puts it on the cursor (`CODE.2` 0x36388).
- **`RES2` entry 90 is *not* the character screen.** It has a black 150 × 203 box at (4, 7) and stone text panels. The real character screen is built from 80-pixel columns: see "The character screen" above.

## The play screen (S)

From revenloft-re (`src/app/code2/main.c` `view_redraw_screen`, `src/game/ui/hud.c`, `src/game/ui/spellpanel.c`), counted on the shipped data. The engine composes it with `Simulation/Screens/PlayScreen.cs` from the profile's `PlayScreenLayout`; `dotnet/DreamForge.Tests/StrahdScreenTests.cs` checks it. It has not been compared with the running original.

S has no play screen in `RES2` (38 entries). The screen is 320 × 400 in two halves of 320 × 200 in `RES0`, in five versions, the **palette sets** 0–4. Entries count from the HUD base, `INIT` entry 0 (15).

- **Palette set per level** (revenloft-re `src/game/level/levelenv.c`, levels 0–32): `4 4 4 2 2 3 3 2 4 2 3 3 2 2 2 4 4 4 3 4 3 3 4 3 3 4 4 3 2 0 3 4 4`. The start level 22 uses set 4. The same number picks the `COLORS` palette, for the whole screen as in the original, the 3D view included (`LevelLoader` converts the 3D art with the level's set). Palettes 0–4 differ only in colours 246–253, which no wall texture, shape, floor or ceiling tile or `RES8` sky picture uses, so the 3D view can differ from palette 0 only where shading takes a colour below 0 (the subtraction wraps).
- **Frame:** top half `RES0` 16 + 3 × set at (0, 0), bottom half 17 + 3 × set at (0, 200): 200 rows of 320 × 1 each, no transparent colour.
- **See-through:** every free part of the frame has colour 254: the 256 × 256 viewport at (32, 4), the compass window (140, 276), 40 × 14 (548 pixels), and the four portrait boxes at (4, 312), (57, 312), (215, 312), (268, 312), 48 × 80. Only the viewport's 254 pixels show the 3D view.
- **View pieces:** `RES0` 18 + 3 × set holds 12 pictures of 32 × 21 (transparent 254), drawn over the frame at (32, 4), (32, 62), (32, 93), (32, 182), (32, 199), (32, 256), (256, 4), (283, 55), (285, 93), (285, 181), (286, 199), (275, 255). They are corner ornaments that reach into the 3D view (657 or 660 pixels inside it).
- **Party strip:** one column per member at x = 0, 53, 211, 264, from row 275 (`hud_draw_party_panels`). Positions below are from the column's left edge and row 275. No names or numbers: the original shows none.
  - An empty slot (status 0x8000): `RES0` 31 + set at (2, 0), 56 × 120, and nothing else.
  - Otherwise the portrait background `RES0` 51 + set at (1, 35), then the portrait (`RES1` 336 + 23 × sex + face, 46 on when possessed; see [saves.md](saves.md#character-record)) at (4, 37), 48 × 80, through the status tint r (`party_status_icon`: 0 dead, else 4 paralysed, else 1 for status 0x40, else 3 poisoned, else 5 diseased, else 2, which leaves the colours as they are; the tables of the hand buttons below).
  - Alive (status below 0x4000): a health bar of 4 × 80 at (48, 37), over the portrait's right four columns, as the code has it. Its height is (hit points + temporary + extra) × 80 / maximum, rounded, shrinking from the top; colour 0x1B above 80 rows, 0x43 above 20, else 0x57.
  - While an effect lasts a one-pixel frame in colour 0x43 around the portrait, 48 × 80; with status 0x1E00 (held, diseased, poisoned, paralysed) one in 0x53 one pixel inside it, 46 × 78.
  - With the game state, while a member's hurt time runs (set to the game clock + 54 by the damage, cleared by `party_expire_hand_timers`), `RES0` 106 (HUD base + 0x5B) lies over the portrait with the damage in font 0, 36 rows down, centred over its 48 columns.
  - The caster icon, `RES0` 46 + set, at (21, 0): picture 0 mage, 1 priest, 2 both, 3 paladin. With the game state it is drawn through the member's status tint, and through tint 4 for the member whose spell bar is open (`hud_draw_caster_icon`).
  - Two hand buttons at (4, 1) and (37, 1), 16 × 32, cleared to colour 0: the held item's `RES1` picture (its `OBJECTS.DAT` icon; items 0x7E–0x85 mirrored in the first hand), or a bare hand, `RES0` 60 picture 0 or 1 (1 for the faces in a per-sex mask), mirrored for the second hand.
  - **Spell bars** (`spellpanel_draw`, `PlayScreen.Compose` with the game state): one per pair of members, open over members 0 and 1 or 2 and 3. While one is open, the pair's portrait parts are not drawn (an empty slot keeps its picture's top 0x23 rows), the caster icons and hand buttons are. The bar is `RES0` 36 + set (HUD base + 0x15), 112 × 85, at (2, 310) or (213, 310) on the screen; the level tab's marker `RES0` 41 + set (HUD base + 0x1A, one picture per level shown, 0–5) at (bar + 8 + 16 × level, 313); up to six spell names in font 1 from (bar + 10, 327), 11 rows apart, from the first line shown: mage spells through tint 3, every name through tint 0 while the bar is greyed (0x40 ticks of the game clock after a cast). Its clicks: the strip at the bar's columns 0–6 scrolls six lines up (rows up to 351) or down; the tab row 310–326 shows level (column − bar − 10) / 16; a line casts its spell.
  - **Spell animations** (`spell_play_fx`, `cast_data.c` `g_spell_fx_anims`; `ScreenLayers.Fx`, drawn by `PlayScreen.Compose`): animations 0–4 are `RES0` 81–85 (HUD base + 0x42 … + 0x46), 48 × 80, over the portrait at (column + 4, 312); animation 5 is `RES0` 86 (HUD base + 0x47), 16 × 32, over both hand buttons at (column + 4, 276) and (column + 37, 276). They run 15, 17, 17, 17, 17 and 8 pictures, 3 ticks each, over the caster's or every living member's column.
  - **Detect labels** (`src/engine/view/sprites.c`, `DrawList.Labelled`): while Detect Undead or Detect Enemies lasts, picture 0 of `RES0` 87 (HUD base + 0x48) stands over each figure it detects, at the row `view_label_row` gives for the figure's distance and 0x18 columns right of the figure's column in the view. The presentation draws it (`ScreenOverlay`) in the current palette set, clipped to the 3D view, at these offsets from where the figure's card stands now (its column and the horizon's row, 0x84 on the screen); all labels lie over the view's figures, while the original draws each right after its figure, farthest first.
  - With the game state (`PlayScreen.Compose(…, g)`, `hud_draw_hand_button`) each hand is drawn through its state's tint, a 256-entry colour map (0 busy or unable, 1 no action, 2 ready, 5 a magic item while detect magic lasts; `HandTints` in the profile, also the inventory's status tints); the active hand gets a one-pixel frame in colour 0x43; while a hand's ready time runs, `RES0` 107 lies over it with the last damage in font 0, 12 rows down, centred.
- **Cursors:** `RES0` 62 (HUD base + 0x2F) holds 11 pictures of 16 × 32, transparent colour 187. With an item on the cursor, the arrow shows with the item's `RES1` picture (its icon) over it, both with their top left at the point (`src/engine/gfx/cursor.c` `cursor_show`), unless the pointer is over something to use or a hostile monster. Picture 0 is the arrow; 1 shows over something in the view to click or talk to, 2 over a hostile monster; while view zone i is held, picture 3 + i (`src/engine/gfx/cursor.c` `cursor_show`, `src/game/ui/pointer.c`). The movement panel keeps the arrow. `RES0` 58 is a stone picture of 80 × 55 in S.
- **Compass** (`src/engine/gfx/misc.c` `view_draw_compass`, `compass_shade`; drawn by `PlayScreen.Compass`):
  - `RES0` 59 (HUD base + 0x2C): 14 rows of 232 × 1, a band of 232 × 14, no transparency, colours 8–189. Column c and c + 192 are the same: 192 columns are a full turn (1.875° each). Labels every 24 columns: SW 19, W 43, NW 67, N 91, NE 115, E 139, SE 163, S 187, SW 211. S and E are read in DOSBox screenshots; the others follow from width and spacing.
  - The band column at the window's centre: `off = 0x8C − (192 × angle + 180) / 360` (whole degrees, rounded), plus 192 when it is 19 or less, minus 192 above 211. So 192 positions, with positions between the directions while turning: angle 0 → 140, 90 → 92, 180 → 44, 270 → 188.
  - The window is (140, 276), 40 × 14 (the clip rounds the original's 142 to whole groups of four columns). The band is drawn at column 160 − off and 192 further right, so it covers every pixel; then the edges are shaded per window column by `8 6 5 4 3 2 2 1 1 1`, 20 × 0, `1 1 1 2 2 3 4 5 6 8`: the palette index minus that value, except that columns with 8 get colour 0x0D in their top and bottom rows and 0x50 in the next, and columns with 6 get 0x50 in their top and bottom rows.
  - Checked against DOSBox: the quick start shows S in the middle (angle 270, mean error 4.5 per colour channel); after a left turn E stands left and SE right (angle 339–340, error 4.6). The window is drawn over the frame as a picture of its own, so the composed frame keeps its 548 see-through pixels there.
- **Click areas** (`src/game/world/interact_data.c` `g_click_boxes`, used by `interact_click`; revenloft-re writes them as row, column). The first that contains the point wins, edges included. In the engine: `PlayScreenControls` in the profile. revenloft-re names the screen parameters of its drawing routines `x, y, w, h`, but they are row, column, rows, columns (`ui_draw_stone_frame`, `gfx_draw_text_wrapped`, `gfx_draw_res`, `ui_show_picture`). `IndexedCanvas` takes column then row, so swap them when porting.

  | Areas | Columns x | Rows y | What a click does |
  |---|---|---|---|
  | 3D view | 32–287 | 4–259 | figures and wall objects (door, switch, lock, picture), otherwise the view zones |
  | hand 0, caster icon, hand 1 of member 0–3 | 4–19, 21–35, 37–52; 57–72, 74–88, 90–105; 215–230, 232–246, 248–263; 268–283, 285–299, 301–316 | 276–307 | use the hand; open or close the spell bar |
  | portraits | 4–51, 57–104, 215–262, 268–315 | 312–391 | the inventory; a double click puts the held item away; with the pair's spell bar open the bar takes the click |
  | spell bars 0, 1 | 52–56, 263–267 | 312–391 | the strip between a pair's portraits, only while its bar is open: the bar takes the click |
  | compass window | 140–179 | 275–289 | step mode on or off |
  | movement panel | 126–195 | 292–391 | its zones |

  - **Step mode** (`interact_toggle_step_mode`): switching it on snaps the angle to 0, 90, 180 or 270 (`((angle / 45 + 1) % 8 / 2) × 90`), puts the party on its cell's centre and the monsters on the grid, and shows "Stepping Mode On" ("Off" when switched off). In step mode a step is one cell and a turn 90° (`src/game/party/move.c`).
  - **Movement panel** (`src/engine/input/mouse_data.c` `g_move_panel_zones`): forward with a faster start (double arrow) 149–171 × 292–324; turn left 126–148 × 309–341; turn right 172–194 × 309–341; forward 149–171 × 325–357; strafe left 126–148 × 342–373; strafe right 172–194 × 342–373; back 149–171 × 358–389. The rest of the panel does nothing.
  - **View zones** (`g_view_click_zones`, `src/game/ui/movepanel.c` `mouse_click_move`), thirds of the view, used when a click in the view hit nothing to use:

    | | columns 17–116 | 117–202 | 203–287 |
    |---|---|---|---|
    | rows 4–88 | forward and turn left | forward | forward and turn right |
    | rows 88–174 | turn left | nothing | turn right |
    | rows 175–259 | strafe left | back | strafe right |

    Row 88 belongs to the top row (the first zone wins). The left column starts at 17 because a held pointer may slide over the frame. A held view zone limits the speed by the pointer's distance from the view's edge (`move_set_limit`, `MovePanel.ClickMove`).
  - **Menu:** there is no menu button. When the pointer reaches row 0 the menu bar opens (`src/engine/input/mouse.c`, `src/game/ui/menu.c` `game_menu`).
- **Text colour:** `text_draw_char` recolours through `g_text_colour` only when it is non-zero. Every caller of `text_set_colour` (inventory, spell book, dialogue, spell panel, use) sets it back to 0 afterwards, so the message line and a member's spoken sentence are drawn with the font's own colours.
- **View picture `RES0` 138** (HUD base + 0x7B): while the relics' scene runs (`g_view_overlay_mode` 1), a redraw of the screen puts it over the view (`view_redraw_screen`; `StrahdRelics.RedrawPicture`). The double arrow of the movement panel drives its own forward axis, which speeds up by 0x14 a frame against the forward axis's 10 (`g_move_accel`, `MotionState`).

## The spell book screens, the menu bar and the rest's question (S)

From revenloft-re (`src/game/spells/book.c`, `src/game/ui/menu.c`, `menu_data.c`). The engine draws them with `Simulation/Spells/SpellBookScreen.cs`, `Simulation/Screens/GameMenu.cs` and `Simulation/Screens/ConfirmDialog.cs`; the book's and the menu's values come from `Games/Strahd/StrahdSpells.cs` (`SpellBookLayout`, `GameMenuLayout`), the question's are constants in `ConfirmDialog`. Entries count from the HUD base, `INIT` entry 0 (15); sizes measured on the shipped data. Not compared with the running original.

- **Spell book screens** (memorize, pray): a whole screen of 320 × 400 in two halves of 320 × 200, the priest's `RES0` 63 and 64 (HUD base + 0x30, + 0x31), the mage's 65 and 66 (+ 0x32, + 0x33). Each has a palette of its own, `COLORS` 10 for the priest's and 11 for the mage's; both differ from the palette sets 0–4 in 255 of 256 entries. While a list stands the palette's entries 0 to 0xEB are dimmed to 6/8 of their 6-bit values; with no button held and the pointer on column 319 or row 399 the bare picture shows in the bright palette. The members' buttons are `RES0` 89 for the priests and 90 for the mages (+ 0x4A, + 0x4B), two pictures of 48 × 14 each (0 up, 1 chosen), in a row along the top from column 5, 0x42 columns apart, the "done" button last (constants in `SpellBookScreen`). The six spell levels' lists start at rows 0x0F (levels 1–3) and 0xE1 (levels 4–6), columns 8, 0x6E and 0xD4, each with "LEVEL n", "(n MAX)" and per known spell [-], [+], the count and the name in font 1.
- **Menu bar** (`game_menu`): eight entries of 0x28 columns from column 0, each `RES0` 88 (+ 0x49), three pictures of 40 × 64: 0 up, 1 under the pointer, 2 pressed. The words (rest, pray, memorize, automap, load, save, quit, options) stand at row 0x1B in font 1; the bar stays while the pointer is in rows 0 to 0x3F.
- **The rest's question** (`ui_confirm_dialogue`): a frame of stone tiles over the view, rows 0xA0 to 0xEF and columns 0x20 to 0x11F, from `RES0` 68 (+ 0x35), 20 pictures of 8 × 16 (four fill pictures, then edges and corners), each chosen by the game's random numbers (228 of them, in the original's order); the question centred at row 0xAA in font 1; two buttons from `RES0` 114 (+ 0x63), four pictures of 48 × 25 (up and pressed), at row 0xC8, columns 0x60 (no, answer 0) and 0xB0 (yes, answer 1).

## The automap (S)

From revenloft-re (`src/game/ui/automap.c`, `amtables.c`, `automap_data.c`). The engine draws it with `Simulation/Automap/AutomapScreen.cs` on the original's two video pages; every value of the game comes from `Games/Strahd/StrahdAutomap.cs` (`AutomapLayout`). Entries count from the HUD base, `INIT` entry 0 (15); sizes measured on the shipped data. Places are (column, row) of the 320 × 400 screen; revenloft-re names a screen row x. Not compared with the running original; that north is up and east to the right is worked out from the facing and the compass, not seen.

- **Pictures:** `RES0` 67 (+ 0x34), 64 pictures of 8 × 8: 0x00–0x0F the wall pieces (40 opaque pixels each, one cell of 5 × 8), 0x20–0x23 the insets of a door without a record, 0x28–0x2B the doors, 0x2E outdoor floor ('.'), 0x2F indoor floor ('/'), 0x30 trap door (the secret door's fixture 0x54), 0x31 teleporter (the exit 0xAD), 0x32 floor item, 0x33 illusion, 0x34 the party, 0x35 tree (fixtures 0x3C–0x43), 0x36 hostile figure, 0x37 ally, 0x38 any other fixture; 0x10–0x1F and 0x39–0x3F are empty. 68 (+ 0x35), 20 stones of 8 × 16 (0–3 the floor strip, 4–19 the border); 69 (+ 0x36) the four scroll arrows, 16 × 14 (up, down, left, right); 70 (+ 0x37) two rails of 16 × 115; 71 (+ 0x38) the buttons TEXT (0 notes off, 1 on), PRINT (2, 3 pressed), SAVE (4, 5), EXIT (6, 7), 48 × 25; 72 (+ 0x39) "KEY", 80 × 18; 73 (+ 0x3A) the book with the level arrows, 24 × 83; 74 (+ 0x3B) the quill, 40 × 63; 75 and 76 (+ 0x3C, + 0x3D) the arches over the window's top, bottom and sides; 77 (+ 0x3E) the backdrop, one picture of 96 × 200, opaque; 78 (+ 0x3F) the eraser, 40 × 26. See-through is colour 254. The screen loads no palette: it shows in the level's palette set, and none of these pictures uses the colours 246–253 that the sets change.
- **Window:** columns 4–239, rows 6–393, 48 map columns down by 47 map rows across; map cell (x, y) at column (y − origin y) × 5 + 4, row (x − origin x) × 8 + 6. The origin centres the party (its cell − 24, not below −40). A symbol stands in its cell by its position's fractions (row + column fraction / 0x2000 − 1, column + row fraction / 0x3333); the party's picture two rows above its place and a line in colour 0xFF of 8 steps of its facing, drawn only when its end lies on the screen.
- **What is drawn where** (`automap_draw_cell_objects`, `AutomapScreen.DrawCellObjects`): on a cell shown (class byte not 0xFF) its fixtures and, on the party's level, its floor items, secret doors and allies; on the party's level, on any cell, the hostile figures present: all while Detect Enemies runs, the undead while Detect Undead runs, and those whose cell is in view now (map bit 0x40) within 10 cells of the party on both axes (the original dropped these while Detect Undead ran, DF-E100); then the party's marker. Another level shows only its cells, its fixtures and its notes (the original drew the party level's allies over it, DF-E103); notes are added and deleted on the party's level only.
- **Scrolling** (`automap_scroll`, `AutomapCells.ScrollOrigin`): an arrow moves the origin 4 cells, with the right button a page of 40. A step up or left is taken while the origin is above −40, so it can end at −43 (revenloft-re `tests/expected/code2/amap4.txt`, scroll from −39); a page stops at −40. A step right (map rows, y) is taken while the origin is below the height − 43 or below −4, a step down (map columns, x) while below the width − 44 or below −4; a page right stops at the height − 47, a page down at the width − 48. So steps can leave up to 7 empty cells past the level's end where pages leave none (DF-E108, kept). 47 and 48 are the window's rows and columns and 43 and 44 four less, but the original writes them as numbers *(inferred: another window moves these limits with it)*.
- **Frame:** the backdrop at columns 0, 96, 192 and rows 0 and 200; the floor strip, columns 240–319, of stones 0–3 drawn by the game's random numbers (seeded from the clock); the legend, 13 symbols (6, 0x22, 0x2A, 0x2F, 0x30–0x38) at column 246 from row 26, 10 rows apart, their labels (`T` 0xE2–0xEE: WALL, INSET, DOOR, FLOOR, TRAP DOOR, TELEPORTER, OBJECT, ILLUSIONARY WALL, THE PARTY, TREE, CREATURE, NPC, FURNITURE) at column 255 in font 1; TREE only on a level with a sky (the original showed it only without one, DF-E102). The stone border (seeded again): pieces 9/10 along the top, 5/6 along the bottom, 12/13 down the left, 18/19 down the divider at column 240, 14/15 down the right, corners 8, 11, 4, 7 and 16, 17. Rails at (240, 285) and (304, 285); the buttons at column 256, rows 282, 310, 338, 366; "KEY" (243, 3), the book (288, 174), the quill (248, 168), the eraser (245, 243). Over the window: the arches at (103, 0), (103, 368), (0, 164), (228, 164), the arrows at (117, 8), (117, 378), (4, 192), (233, 192); the level's title (`T` 0x26D + level) centred over columns 4–239 at row 38 in font 1.
- **Click rectangles** (first row, first column, last row, last column, as the original keeps them): the arrows (180, 3, 218, 12), (180, 231, 218, 240), (6, 110, 24, 132), (375, 110, 394, 132); add a note (168, 248, 229, 281); delete a note (243, 245, 270, 286); next level (174, 292, 187, 302); previous level (243, 292, 256, 302); TEXT (282, 256, 306, 303); PRINT (310, 256, 334, 303); SAVE (338, 256, 362, 303); EXIT (366, 256, 390, 303).
- **Notes** are drawn in font 1, kept to the window; a line break starts the next line at the note's first column, 12 rows below the line before. In the note mode a click in rows 8–392 and columns 4–206 opens the input with (392 − the click's row) / 12 lines, at most 4 (none when that is 0); a character goes on only while the text's width plus the click's column stays below 227, so a note begun near the window's right side takes few characters (`automap_note_mode`, `automap_edit_note`). The input's end (Escape, or Enter on the last line) also ends the note mode in the engine, as the quill clicked again does (the owner's decision, 20.12.2026; the original's mode went on until the quill was clicked again).

## The automap (M, P)

Read from the program (23 December 2026; `MenzoAutomap`, `MenzoAutomapScreen`). The entries count from `RES0` 112, which `INIT` entry 1 names; sizes measured on the shipped data. Places are (column, row). The window, the cell pictures' numbers and the wall tile of each neighbour mask are S's.

- **Frame:** the backdrop + 0x15 (200 pictures of 96 × 1, one per row) six times; the stones + 0x0E (16 of 8 × 16: 0 to 3 the corners, 4 to 6 the divider and the right edge, 7 to 9 the left edge, 10 to 12 the top, 13 to 15 the bottom), each one of three by a random number from one seed; over them the arches with the arrows + 0x0A (top and bottom, 40 × 27), + 0x0B (right) and + 0x0C (left, 16 × 71), the ends of the divider + 0x0D, the panel + 0 (72 × 374) at (0xF4, 0x14) and the word KEY + 3 at (0xF0, 0).
- **Buttons,** pressed and up (+ 1 and + 6 40 × 34, + 2 and + 7 40 × 42, + 4 and + 8 24 × 38, + 5 and + 9 24 × 34; after a press 39 rows of 40 columns are copied to the shown page): + 1 and + 6 add a note, notes on or off, delete a note, print, write the file; + 2 and + 7 the way out, to the areas, back from them; + 4 and + 8 the level before and after; + 5 and + 9 keep the memory, show the memory.
- **Legend:** 13 entries from text 357 on, 10 rows apart from row 0x1A, the symbol in column 0xF6, the text in column 0xFF. The title is text 885 + the level.
- **Cells:** + 0x14, 64 pictures of 8 × 8. Floor that is only remembered goes through a colour map: colour *i* becomes 24 + *i* mod 24.
- **Map of the areas:** + 0x1E (248 × 400) in the window's place with the panel + 0x3D; for each of the 15 areas + 0x1F on, lit, and + 0x2E on, plain, all of them stored one row per picture. An area visited is drawn lit and plain over it, the one under the pointer lit on top.
- **P** (`ProphetAutomap`, `ProphetAutomapScreen`) counts from `RES0` 113, which its INIT entry 1 names, with the same pictures up to + 0x15. Its way out has a place of its own, (263, 310), and is drawn with the frame; after a press 42 rows are copied. The legend's texts start at 359, the titles at 1163. The symbols 0x35 (cells that harm) and 0x2E are the same picture.
- **World map** (+ 0x3E, `RES0` 174, COLORS entry 25): the name of the open place under the pointer in font 0, its colour 0x17 as 0xFD, two rows below the place's rectangle and centred on it, or at the right edge where there is no room below.

## The intro and the title (S)

From revenloft-re (`src/game/ui/frontend.c`, `frontend_data.c`, `menu_data.c`). The engine draws them with `Simulation/Screens/TitleScreen.cs`; the values come from `Games/Strahd/StrahdTitle.cs` (`TitleLayout`). Entries count from the HUD base, `INIT` entry 0 (15); places as (column, row). Not compared with the running original.

- **Intro:** after the films 0 and 12 (Esc in a film skips what follows of the intro; placards when the films' files are missing) and 0x78 ticks, three cards, each faded in and standing from its drawing: `RES0` 94 (+ 0x4F) at (40, 143) in `COLORS` 14 for 0x78 ticks, `RES0` 95 (+ 0x50) at (36, 138) in 14 for 0x6A ticks, `RES0` 96 (+ 0x51) at (0, 0) in `COLORS` 9 for 0x79 ticks; then the title's background `RES0` 97 (+ 0x52) in `COLORS` 12 for 0x37 ticks. The original names the first cards' palette `COLORS.` (B072), the same file. Escape in a card or on the background goes to the title at once. Before the intro the title keeps the sound and music options and switches both on; only a load from the title puts them back, so after a new game or the creation both are on.
- **Logo:** four pieces `RES0` 98 to 101 (+ 0x53 to + 0x56) fly in 14 steps from (85, −70), (−240, 79), (0, 400), (320, 341) to (85, 7), (0, 79), (0, 200), (143, 341), each along its one axis by (distance × step + 7) / 14; the engine shows each step for one frame of the main loop. The third piece, at (0, 200), is the menu's panel.
- **Title menu:** the background, the pieces at their end places and the version text "Ver 1.2a" at (0, 0) in font 1. The entry under the pointer is picked by the screen row alone: up to row 285 "Show Introduction", 300 "Continue Game", 317 "Create Characters", 399 "Quit Game" (DF-E84 kept: the whole picture above the panel lights the intro). The lit entry is the panel drawn again with `RES0` 102 to 105 (+ 0x57 + n) at (33, 270), (47, 287), (39, 302), (64, 319). The original recolours the pointer's shapes for `COLORS` 12; the engine draws its pointer in its own colours.
- **Options screen** (`options_screen`, `Simulation/Screens/OptionsScreen.cs`, values in `StrahdSpells`): a whole screen of stone tiles `RES0` 68 (+ 0x35) chosen by the game's random numbers (1122 of them, the fill tiles row after row, then the edges), in the level's palette; ten lines 30 rows apart from row 15, labels at column 15 in font 1, controls from column 0x78 in `RES0` 79 (+ 0x40: 0 handle, 1 handle dragged, 2 off, 3 on); three framed slider tracks in colour 0x3D (lines 0, 5 and 8, 0x89, 0xAF and 0xBB columns wide) with MIN at column 0x7C and MAX right-aligned at 0xFC, 0x122 and 0x12D; a check box takes a click only left of column 0xA8; the right button leaves. The options are written to `GAME.OPT` (`g_game_opt_name`).
- **The game menu's quit question:** "do you wish to quit?" (`g_quit_prompt`, `GameMenuLayout.QuitPrompt` from `StrahdSpells`) in the two-button question above.

## The credits (S)

From revenloft-re (`src/game/ui/credits.c`, `credits_data.c`), after the endings' film (`credits_run`). The engine draws them with `Games/Strahd/StrahdCredits.cs` on the original's two video pages (`ScreenPages`). Entries count from the HUD base (15).

- **Pictures:** `RES0` 116 (+ 0x65) at (0, 0) and 117 (+ 0x66) at (0, 200), 320 × 200 each, stored as 200 rows of 320 × 1, with no see-through pixel; in the palette `COLORS` 13, faded in with the interface sound + 0x11.
- **Lines:** 192, the game's strings 0x371 + n from `T`, in font 5, each centred on column 160, 16 rows apart. A heading (`g_credits_underline`: 168 entries in the original, the rest 0) is underlined 12 rows below its top in colour 0x1b, as wide as the text and one more.
- **Window and pace:** only rows 82 to 317 reach the page shown, so the lines appear and go at those rows. The lines move up 2 rows a tick, from position 0xaf0 (an empty screen, line 0 coming in from below) to the wrap at 0xc00 (192 × 16 rows), about 84 s a round, until a click or a key.

## The character creation (S)

From revenloft-re (`src/game/chargen/chargen.c`, `state.c`, `src/app/code1/main_data.c`; the scaled blit `src/engine/gfx/scaleblt.c`, the colour match `colormatch.c`). The engine draws it with `Simulation/Creation/CreationCards.cs` and `CharacterCreation.cs` on the two pages of `CreationScreen`; the values come from `Games/Strahd/StrahdCreation.cs` (`Layout`, a `CreationLayout`; the cards' places in `Tables`). Pictures are entries of `RES7`, portraits entries of `RES1` from `INIT` entry 2 (336, 23 per sex); places as (column, row). The whole creation is shown in `COLORS` 8, brightened by the options' palette intensity before its colour tables are built; the cards' texts and the stat panel are in font 0, the message bar in font 1. Not compared with the running original.

- **Title animation** (`chargen_title_animation`): the upper half `RES7` 0x1B at row 0 and the lower half 0x1C at row 200; the swinging sign at row 229 (the fixed part 0x3B at column 0, the swinging part 0x3C between columns −2 and 22, mirrored while it rises, 0x3D at the turning points); the piece 0x31 at (116, 351). Two passes of 10 logo pictures (0x36, 0x37, 0x38, 0x34, 0x35, then 0x36 to 0x3A, two pictures each, at (140, 150)) and 0x19 band pictures (0x32 at (149, 351) in the first pass, 0x33 at (178, 351) in the second), each standing 2 ticks; the palette fades in with music 0x18 at the first picture, sound effect base + 0xD (`INIT` entry 11) at the second of each pass, + 0xC at band picture 16 of the first.
- **Every screen:** the background, `RES7` 0x18 at row 0 (redrawn only on the member screen) and 0x19 at row 200; the message bar 0x2A at (0, 5) with its text centred over 320 columns; the nine empty card places `RES7` 0x1E + k at the cards' places (cards 0 to 5: (3, 13), (56, 67), (109, 91), (162, 91), (215, 67), (268, 13); the review screen's 6 to 8: (83, 91), (136, 91), (189, 91)); a card is 48 columns by 122 rows. The sheet along the foot at row 276: sex (column 3), race (56), the classes (109, each further class 0x14 rows higher and one column left), alignment (162), the portrait frame 0x14 with the face 0x15 rows into it and the name (215), the stat panel (268). The two caption cards (`RES7` 0x1A with the words of a text of `T` side by side, 10 rows apart) lie on the sheet's last two places: the back card at (268, 276) and the accept or more card at (215, 276).
- **Member:** cards 2 and 3 are the two members, grabbed as pictures: a member not made is a caption card with `T` 0, a made one the frame 0x14 with its face and name; back card `T` 2, or 1 when both are made (with both, the back card starts the game). **Sex:** 0x0C and 0x0D on cards 2 and 3, `T` 8, message `T` 0x26. **Race:** `RES7` 0 to 5 on cards 0 to 5, `T` 9, message 0x27. **Class:** 6 + class on cards 0 to 5, a class not allowed as the empty card 0x15; `T` 0x0A, from the second class `T` 0x0B and the accept card `T` 3; message 0x28. **Alignment:** 0x0E + alignment, not allowed as 0x15, `T` 0x0C, message 0x29. **Portrait:** six faces a page, three pages (`T` 4 turns the page), each the frame 0x14 with the face 0x15 rows into it, grey through the grey table and in colour under the pointer; face 17 is never offered (DF-E86, kept), nor the face the other made member of the same sex has; `T` 0x0D, message 0x2A. **Review:** card 6 the reroll card 0x16, card 7 the stat panel (the frame 0x14 with, from 4 rows down, 10 rows a line, the labels `T` 0x2F onwards at column 1 and the values right-aligned at column 0x2F: the six abilities (strength 18 as "18/xx"), age, armour class, level or levels, hit points; the line selected in colour 0x5A), card 8 the edit card 0x2E; message "CLICK ON ATTRIBUTE CARD TO ACCEPT" (the program's own string, not `T` 0x2B), `T` 0x0E. **Editor:** cards 6 and 8 become 0x2C (plus) and 0x2D (minus), `T` 3, message `T` 0x2C. **Keep or delete:** 0x2F and 0x30 on cards 2 and 3, message 0x2D. **Name:** the field is the frame 0x14 at (136, 91), the name in font 0 at row 0x93 centred over 48 columns, a cursor of one column by 10 rows right of it blinking every 9 ticks between colour 0 and the field's 0x5F; message 0x2E.
- **Dealing** (`chargen_deal_cards`): after the background on both pages, a flyer crosses to each card place in use in 12 steps from (160, −56) to the card's middle (+24 columns, +61 rows), its pictures 0x15, 0x27, 0x28, 0x29, 0x28, 0x27 twice (the fifth, sixth, eleventh and twelfth mirrored), the screen under it saved and put back per page; then the empty card 0x15 on both pages.
- **Turning** (`chargen_flip_cards`): each card runs through phases 0 to 11, one card more each picture: phase 0 the old card, 1 to 5 the old card squeezed across its columns to 5/10 … 1/10 about its middle line (the frame and the face of a portrait each), 6 the middle line alone in fade table 4's colour 0 (B800), 7 to 11 the new card opened to 1/6 … 5/6, then whole. In the first two pictures the captions are redrawn and the sheet's rows 0xEC to 0x18F are copied to the other page.
- **Fading and sliding** (`chargen_pick_card_anim`, `chargen_slide_card`): the cards not picked through the fade tables 0 to 4 (a face through the grey tables) in 5 pictures, then their empty places from fade table 4 back to 0 in 5 more; a picked card slides in 9 pictures to its panel on the sheet (by (distance × step + 4) / 8), and the class screen slides a class picked before the next one is offered by an eighth of the distance a picture, nine pictures.
- **Pace:** the original shows each picture of the dealing, turning, fading and sliding as fast as it draws it; the engine stands each `CreationLayout.FrameTicks` (S: 1 tick, the owner's decision of 20.12.2026), which the start option `-card-pace <ticks>` changes. The title animation keeps the original's 2 ticks.
- **Colour tables:** five fade tables, each colour of `COLORS` 8 lightened by 0 to 4 quarters towards white and matched to the nearest colour by the original's colour match (range 0x0F; not an exact nearest colour); five grey tables, each colour's luminance (30 % red, 59 % green, 11 % blue) on the grey ramp of entries 0 to 27, lightened by 0 to 4 quarters.
- **DF-E97 (fixed):** the original's scaled blit reads a picture as it lies in memory (the key colour at byte 8, the pixels from byte 9, stepping back the size less one after four columns), so a card with a key colour squeezed to its first four columns over its whole width and a grabbed card was read one byte late; the engine squeezes the picture's own columns (the owner's decision of 19.12.2026).

## The save and load screens (S)

From revenloft-re (`src/game/save/save.c`, `src/game/ui/menu.c`, `menu_data.c`). The engine draws them with `Simulation/Saves/SaveScreens.cs` and `Simulation/Screens/MessagePanel.cs`; the places, pictures and words come from `Games/Strahd/StrahdSaves.cs` (`SaveScreenLayout`), the message panel's frame and text places are constants in `MessagePanel`. Entries count from the HUD base, `INIT` entry 0 (15); sizes measured on the shipped data. Not compared with the running original.

- **Slot screens** (save, load; `save_draw_slot_screen`): a whole screen of 320 × 400 in the level's palette (no palette of their own), covered with stone tiles from `RES0` 68 (+ 0x35, 20 pictures of 8 × 16): the fill pictures 0–3 every 16 rows and 8 columns, the top edge 9/10 at row 0 and the bottom edge 5/6 at row 0x180 from column 8 to 0x130, the left edge 0xC/0xD at column 0 and the right edge 0xE/0xF at column 0x138 from row 0x10 to 0x170, the corners 8, 0xB, 4 and 7; each fill and edge tile chosen by the game's random numbers, 1122 of them in the original's order. Ten buttons from `RES0` 80 (+ 0x41, save) or 115 (+ 0x64, load), 20 pictures of 72 × 25 with the words "Save Game n" or "Load Game n" in the picture (slot × 2 up, slot × 2 + 1 pressed), at column 0x14, row 0x15 + 0x25 × slot. A slot's name stands at column 0x64, row 0x1D + 0x25 × slot in font 1: the first bytes of its `SAVE.DAT` up to the zero byte, "EMPTY" for a slot without one. A click counts on a button's 72 columns and its 25 rows and the row below (not below the last button); the right button leaves.
- **Name editor** (`save_edit_slot_name`): the 216 × 15 pixels under the name put back, the name and a `|` (character 0x7C) after it; at most 49 characters, and a key is taken only while the name is narrower than 210 pixels. The first key clears the suggested name (B037, kept).
- **Message panel** (`ui_msg_panel`): the stone frame of the speech bubble (`StoneFrame`, `RES0` 56 to 58) called for rows 0x0F to 0x40 and columns 0x40 to 0xFF, which it widens to rows 0x0F to 0x4E with its border around them, with the text wrapped from row 0x14, column 0x46, 0xB4 wide, 0x12 rows a line, in font 1, over the screen on show (from the menu over the slot screen). It says "Could not restore game." or "Game not saved ... check to make sure you have enough disk space."; it stands until a click (DF-E61; the original's went at once).

## The inventory screen (S)

From revenloft-re (`src/game/ui/inventory.c`, `inventory_data.c`; documents and the magnifying glass `src/game/items/use.c`). The engine draws it with `Simulation/Screens/InventoryScreen.cs` into the whole-screen layer, every value from `Games/Strahd/StrahdInventoryLayout.cs` (the original's function named at each group).

- **Whole screen:** 320 × 400 instead of the play screen, four columns of 0x50 pixels, one per member (an empty slot shows its own picture). The pieces come from `RES2` (portrait box, buttons, pack grid, paper doll, container lid and box, the description bar, the effects and load pages), the item pictures from `RES1`: the icons (`OBJECTS.DAT` 0x2D), and on the paper doll the item pictures from the base `INIT` entry 1 names (`res_base_item_icons`; the two rings show their icons in their boxes).
- **A column:** name and portrait with the status tint and health bar, the AC badge and the load icon; below it either the pack side (the paper doll with the open container's window, and the pack grid, 12 slots of 16 × 32 in 3 rows of 4) or the character sheet; the button switches.
- **Clicks:** in the original's order: the open container's window, the name strip above a portrait (then a click on another column swaps the two members), the portrait, the button, the pack, the paper doll, the load, ailments and effects icons; a right click leaves. The key D (the engine's Delete) drops the held item to the floor as if at screen column 0x80. Each click draws over what is there, so the layer's list of calls grows until the screen closes.
- **Documents** lie on the page over the play screen: the picture centred at row 0x84, column 0xA0 from `RES9`, a caption in font 3 (4 for captions 2 and 5), the map with a mark per quest flag 0–3. The magnifying glass shows the black page with a tinted second page behind it through a lens of 40 rows by 100 columns (its column rounded down to 4), framed by HUD + 0x4C, until a click.

## Walls and tiles (`RES4`)

| | Walls | Floor/ceiling tiles |
|---|---|---|
| M, P (type 5) | `u16 192`, then 64 columns of 192 bytes, top to bottom | 64 × 64 bytes (see the note below) |
| S (type 6) | 64 columns of 128 bytes | 64 × 64 bytes |

Tell them apart by unpacked size: 12,290 and 4,098 bytes (M, P), or 8,192 and 4,096 (S). Tiles are read row by row.

How a level picks its textures is covered in [levels.md](levels.md#drawing-a-wall-type-likely). That includes which wall type face uses which texture, where wall set 0 starts, and which entry a tile number means. All of it is *likely*: inferred from M's data and tested on level 1. The axes of the floor and ceiling tiles are confirmed in the game, but whether a tile is also mirrored or turned 180° is not.

**Tile size in M and P.** The header gives 4,098 as the unpacked size, but each entry's data decodes to only 64 × 64 = 4,096 bytes. The other 2 bytes aren't stored in the entry. A decoder that keeps going to 4,098 reads past the end of the entry into the next entry's header, and on the last tile, which has nothing after it, the data runs out. That is the `RES4` entry that "doesn't decode" in [resources.md](resources.md). Stop decoding a tile after 4,096 bytes, and don't read past the end of an entry. Checked against every tile in M's `RES4` (85 tiles, all LZSS); P not yet checked.

**Wall size in M and P: the 2 extra bytes here are real.** A wall's 12,290 bytes are 64 × 192 = 12,288 pixels plus 2 more, just as a tile's stated 4,098 is 4,096 plus 2. The two cases are different. A wall's extra 2 bytes are stored: they are the leading `u16`, which is 192, the column height. A wall decodes to all 12,290 bytes, with that height first and then the pixels. A tile's extra 2 bytes are the over-count described above and aren't stored. Checked against every wall in M's `RES4` (474 walls, all LZSS, all starting with 192).

## Column shapes (type 6 in M and P, type 7 in S)

Creatures, objects, items and masked wall overlays. Only drawn pixels are stored, as vertical runs.

| Offset | Type | Field |
|---|---|---|
| 0x00 | `u16` | canvas width |
| 0x02 | `u16` | first column present |
| 0x04 | `u16` | last column present |
| 0x06 | `u16` | first row |
| 0x08 | `u16` | last row (about one past the end) |
| 0x0A | `u16[last − first + 1]` | offset of each column's run list, from the start of the shape |

A run list is a series of `u16 end × 2`, `s16 source`, `u16 start × 2`, and ends when the first value is 0. For rows `start` to `end − 1`, the pixel is the byte at `source + row`.

Rows are in a space 192 high (M, P) or 128 high (S, *likely*), the same as the walls. Shapes of 16 bytes or less are empty placeholders.
