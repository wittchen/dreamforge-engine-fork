# HD texture overrides

The engine can draw your own upscaled art in place of the originals: walls, doors and the pictures on walls, floor and ceiling, sprites (figures, furniture and objects, items, missiles), the sky, and the 2D art of the screens (portraits, item icons, the paperdoll, the character and play screens, cursors). A finished set for each of the three games comes with a click in the game list ([Ready-made pictures](#ready-made-pictures)); your own pictures are for personal use. **The HD folder holds game art: it lives outside this repository and must never be committed.** Don't upload it to third-party services either (see [Third-party services and your data](#third-party-services-and-your-data)).

## Where the folder is

- **If `data-path.txt` has a `<game>.hd` line, that folder is used**, for example:

  ```
  menzo.hd = D:\Games\menzo_hd
  ```

- **Otherwise it is the game folder's name plus `_hd`, next to it.** For example, `menzo.install = D:\Games\menzo` gives `D:\Games\menzo_hd`.

The Unity console shows the folder in use on the `[HD]` line when overrides load. In the inspector, **LevelWalk → HD textures → Hd Overrides** switches them off.

## Ready-made pictures

A game that is set up has the button **Get HD pictures** beside *Play* in the game list, with the size of what it loads. It is there until the pictures are, and only for a game with a package.

- **What a click does:** it loads the game's package from the fork's GitHub release `hd-1` (its own release, apart from the program's; [distribution.md](distribution.md#hd-pictures)) and makes the pictures from it and your own copy of the game. The tile shows the megabytes, then the pictures written. *Play* is off meanwhile, for every game, and only one game's pictures are loaded at a time.
- **Without the original nothing comes out:** each picture is locked with a key made from the bytes of the very entry of your `RES` file it replaces (see [Package format](#package-format)). Another edition of the game opens only the pictures whose entries are the same; the tile says how many don't fit, and the game shows the original there.
- **The German edition of *Strahd's Possession*** shares the HD folder with the English one, whose pictures the package holds. The 88 entries of `RES0`, `RES7` and `RES9` that differ (`StrahdGerman.Edition`) are drawn from the German original, whatever the folder holds, files of your own included. *Get HD pictures* reads the English originals when they are there; with the German edition alone it leaves the differing pictures out and makes the rest, and is offered again for them once the English edition is set up.
- **Menzoberranzan and Stone Prophet in German:** the pictures with a word in them (buttons, *Stone Prophet*'s cards, the title menus' panels, the compass band) are painted by the engine in the original's pixels and have no HD picture while German is played (architecture.md, "Words in pictures").
- **Your own files stay:** a picture that is there already is never overwritten, whatever it is; only an empty file, as a power cut can leave one, counts as missing. The package does add files for single palette sets (`<entry>_p<palette set>.png`, 298 in *Menzoberranzan*, 40 in *Stone Prophet*), and in the levels with that set these come before your own `<entry>.png`.
- **Cancel, no connection, a full disk:** whole pictures and the part of the package that has arrived stay in the HD folder, and the next click goes on from there. The package is deleted once its pictures are written.
- **When the button is gone:** when the HD folder holds as many pictures as the package (less those that don't fit), however they came there, and no stopped run has left its package there. Delete the HD folder's `RES` folders to have it back.
- **`hd-pictures.txt`** in the HD folder names the models the pictures were made with and their licences, and holds what the game list reads to know how many didn't fit, and which edition of the game.
- **Terms:** the pictures are free of charge and not for commercial use. `4x-Fatal-Pixels` by twittman, the model for figures, items, paperdolls and cursors, is under [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/), so the packages are passed on under the same terms, with its author named and apart from the program (GPL-3.0). The games' art belongs to its rights holders.

| Game | Pictures | Package | As PNG files |
|---|---|---|---|
| *Strahd's Possession* | 5,301 | 23.1 MB | 29.3 MB |
| *Menzoberranzan* | 4,632 | 31.8 MB | 38.6 MB |
| *Stone Prophet* | 4,156 | 38.4 MB | 43.5 MB |

The tile counts 1,048,576 bytes as a megabyte, so it shows 23, 31 and 37 MB.

The pictures are those `hd_upscale.py` makes ([Upscaling the exports](#upscaling-the-exports)), the heads of people drawn by EPX (`--heads`), in *Strahd's Possession* with one face redrawn by an image model in four pictures ([The finished set](#the-finished-set)). In *Stone Prophet* 14 wall and floor pictures (`RES4` 1040 to 1045, 1051, 1053, 1058, 1105 to 1108 and 1335) are enlarged without a model instead (`epx`, twice the size), as the owner chose; the tool does not pick them by itself. Fonts are left out.

## Layout and names

```
<HD folder>\
  originals\RES4\   exported originals, to upscale from (the engine never reads these)
     10.png  11.png  ...  996.png
     level 01 textures.txt    where each entry is used
  RES4\             your upscaled files: the engine reads these
     19.png  ...
  originals\RES3\   exported sprite originals (with transparency)
     1048.png  ...  level 01 sprites.txt
  RES3\             your upscaled sprites: the engine reads these
```

- **One file per `RES4` entry,** named `<entry number>.png` with no leading zeros, e.g. `19.png` or `996.png`.
- **A second file where the colours change from level to level:** `<entry number>_p<palette set>.png`, e.g. `1008_p15.png`, is drawn instead of `1008.png` in the levels shown in that palette set of `COLORS`. The export writes these files where they are needed, and its lists say for which levels. Without one, `<entry number>.png` is drawn in every level, so an HD folder that has only those works as before. See [Exporting the levels](#exporting-the-levels), "Palette".
- **Any size works.** Keep the original's shape: walls are 64 × 192 (one half of a face), tiles 64 × 64. The engine maps the file onto the same face with the same coordinates.
- **Pixels stay sharp:** drawn larger than it is, every override, 2D art and sky included, shows its own pixels with hard edges, smoothed over one screen pixel only (`Shaders/SharpPixels.hlsl`). So a file two or three times the original's size looks like finer pixel art. Drawn smaller, as walls, sprites and floors in the distance are, it is smoothed with mipmaps and doesn't flicker.
- **Keep transparency** in masked walls and overlays (dartboard, banners), which are drawn with cut-out transparency.
- **Partial sets work.** Only entries with a file in `RES4\` change; everything else stays original.
- **Changes need a restart:** new files are picked up when Play starts.
- **A file that can't be read** (another program holds it, it is no PNG) leaves the original on show, with a warning on the `[HD]` line. Walls, figures and floors try it again at the next level, 2D art when Play starts.

## Sprites (`RES3`)

- **One file per `RES3` entry,** named `<entry number>.png` in `RES3\`, and for some a further one per palette set, `<entry number>_p<palette set>.png`, as for `RES4` (*Menzoberranzan*'s `2203.png` is a chair as levels 21, 24 and 27 show it, brown; `2203_p20.png` the red one of level 44, `2203_p22.png` the violet one of levels 45 and 46). Keep the transparency.
- **Multi-view sprites:** every view of a sprite is its own entry. An NPC has 6 views, chairs and tables 8, the bar pieces 16, and each view is a separate picture. The export's list says which thing and view each file is ("NPC 50 INNKEEPER, view 0 of 6"). View 0 is the front, and views go clockwise seen from above.
- **Shared entries:** one entry can serve several things, so replacing it changes all of them. The list shows every user.
- **Size:** any. A sprite keeps its original size in the world, collision and click area, all worked out from the original picture. The HD file only adds detail.
- **What's drawn:** every frame: figures standing, walking, attacking, hit and dying, and objects and missiles that move. Each frame is an entry of its own, so a figure with only some of its files changes between HD and original as it moves.
- **Export:** see [Exporting the levels](#exporting-the-levels).

Level 1 of *Menzoberranzan* uses 113 sprite pictures (counted from the export of every level), among them:

| Entries | What |
|---|---|
| 1048, 1049, 1053 | the innkeeper, first frame (front and two three-quarter views; his other views are empty); 27 pictures in all |
| 1958–1965 | a table (object 78, 8 views) |
| 1966–1981 | the bar pieces (16 views) |
| 2577–2592 | object types 181 and 182 (8 views each) |

## Screens, portraits, icons and cursors (`RES0`, `RES1`, `RES2`)

Everything the interface draws from game art can be overridden the same way, one picture per file:

```
<HD folder>\
  RES0\   cursors, portrait effects, S's play screen (fonts only if switched on, see below)
  RES1\   item icons, pictures worn on the paperdoll, portraits
  RES2\   character screen parts, mannequins, M's and P's play screen
```

**Names:**
- **An entry that holds one picture:** `<entry>.png`, e.g. `RES1\40.png` (the long sword's icon) or `RES2\6.png` (the AC shield).
- **An entry that holds several pictures:** `<entry>_<frame>.png`, counting from 0. This covers the cursors (`RES0\58_0.png` is the pointer, `58_11.png` the hand), the clock (`RES2\7_0.png` … `7_4.png`), the portrait effects (`RES0\54_0.png` …) and font glyphs.

The export's manifests use the same names.

**What uses what:**

| Where | Pictures |
|---|---|
| Character screen | `RES2` 0 (statistics column and top of the paperdoll view), 2 (empty slot, spider web), 5 (switch box), 6 (AC shield), 7 (clock), 10 (backpack grid), 11 (spell book), 12–18 (mannequins); `RES1` portraits, item icons and worn pictures |
| Paperdoll | worn picture = `RES1` *icon* + 360. Armour, cloaks and robes have a second picture (*icon* + 361) for short figures |
| Portraits | `RES1` 720–767 (men), 768–802 (women) |
| Cursors | `RES0` 58, frames 0–11 (*Strahd's Possession*: `RES0` 62, frames 0–10; *Stone Prophet*: `RES0` 59, frames 0–11); the levels don't draw frame 12 of *Menzoberranzan* and *Stone Prophet* |
| Play screen (*Strahd's Possession*), *s* = palette set 0–4 | `RES0` 16 + 3 *s* and 17 + 3 *s* (the frame's upper and lower half), 18 + 3 *s* (twelve pieces over the 3D view's edges, `18_0` … `18_11`), 31 + *s* (empty place), 51 + *s* (member's background), 46 + *s* (caster icons), 60 (bare hands), 107 (hand that has hit), 106 (hurt member), 36 + *s* and 41 + *s* (spell panel, its level tabs) |
| Play screen (*Menzoberranzan*), *s* = palette set | `RES2` 95 + 31 *s* (the frame) and the other pictures of that group of 31; `RES2` 68 and up (bare hands), `RES0` 51–53 (hurt member), 103 (hand that has hit) |
| Play screen (*Stone Prophet*), *s* = palette set | `RES2` 100 + 32 *s* (the frame) and the other pictures of that group of 32; `RES2` 68 and up (bare hands), `RES0` 52–54 (hurt member), 104 (hand that has hit) |
| Play screen, all games | `RES1` portraits and the icons of the items in the hands |
| Compass | the band of 232 × 14 that scrolls under the compass window: `RES0` 59 (S), `RES2` 94 + 31 *s* (M), 99 + 32 *s* (P) |
| Spell effects over the portraits | `RES0` 81–86 (*Strahd's Possession*), 57 and 77–82 (*Menzoberranzan*), 55–58 and 78–83 (*Stone Prophet*), one file per frame |

**How overrides are drawn:**
- **Any size works.** Each picture keeps its original place and size on screen, and its click area comes from the original. The HD file only adds detail.
- **Partial sets work.** Only pictures that have a file change.
- **Keep the transparency** for icons, worn pictures, mannequin parts and cursors.
- **The character screen** is composed at 4 × 320 × 400 once any of its art has an override (**ScreenOverlay → Hd Scale**). Pictures without a file are drawn as blocks of their original pixels, so they look exactly as before.
- **At these 4 ×** files 1, 2 or 4 times the original's size keep their pixels as even blocks. With a file 3 times the size, of every four drawn pixels the two in the middle lie over two of the file's and get a mix of both.
- **The play screen** of all three games is composed at 4 × 320 × 400 from the moment it shows a picture that has an override (`Simulation/Screens/HdFrame.cs`). Bars, areas, frames around a member, numbers and texts stay original pixels, and so do the pictures without a file. Without any file nothing changes.
  - **States of portraits and hands** (dead, busy, poisoned, paralysed …) are colour maps from one palette number to another. On an override each pixel gets the mapped colours of the original's pixels at its place and around it, weighted by how near they are to its own colour, and keeps its own light and dark. A file in the original's very colours gets exactly the original's mapped ones.
  - **The window of the 3D view** comes from the original, pixel for pixel, whatever the file has there; the click areas don't move. Only *Strahd's Possession*'s twelve pieces over the window's edges have the file's own outline, so keep their transparency.
  - **While a picture stands over the 3D view** (*Strahd's Possession*), the pieces of the frame over its edges are original pixels.
  - **Sight in the dark** (*Menzoberranzan*) and the option Brightness change overrides as they change the originals: each pixel moves as the original's pixels at its place and around it. The sight in the dark changes only black there, to a very dark red (8, 0, 0).
- **Under a dimmed list** (the spell books of *Strahd's Possession* and *Menzoberranzan*) overrides are dimmed as their originals are, each pixel as the original's pixels at its place and around it (`HdComposer`). *Stone Prophet* doesn't dim its lists. The option Brightness changes the overrides of every whole screen, of the mouse pointers and of the item on the pointer in the same way.
- **The compass band** (one picture, entries in the table above) replaces the whole band. Keep its shape: 232 wide to 14 high at any scale, with the first 40 columns repeated at the right end as in the original (columns c and c + 192 are the same). The window shows the band's middle part for the facing, placed by its share of the band's width, so a larger band moves in finer steps than the original's 192 positions. The edges are darkened by one factor for red, green and blue each per window column, the same darkening and hue the original's palette shading gives on average; the original's fixed corner colours are not applied (*Menzoberranzan*: 1.2 of 255 off on average, 3.9 to 6.9 at a high step of Brightness). *Stone Prophet*'s compass has no dark edges, with a file neither. The window is drawn at its place in the 320 × 400 screen and scales with it. Without the file the compass is the original, pixel for pixel.
- **Films have no overrides.** While a film runs (*Strahd's Possession*'s `CINEnn.ANM`), the whole screen shows its pictures at 320 × 400 in the film's own palette, also when other whole-screen art has overrides.
- **New files are picked up when Play starts.**

### Fonts are not overridden by default

`RES0` 0–10 are the game's fonts, 8 to 12 pixels high. An upscaler that invents detail makes them look worse, so **the engine always draws text from the original glyphs**:
- The export still writes them, one file per glyph (`RES0\0_65.png` is "A" of font 0). The manifest flags each one as `FONT … FLAGGED`.
- Files for them in `RES0\` are ignored unless you switch on **LevelWalk → HD textures → Hd Fonts**.
- **More letters:** `RES0` 11–14 in *Strahd's Possession* and 11 in *Stone Prophet* are fonts too, but neither the manifest nor *Hd Fonts* knows them (`HdArt.IsFont` goes by 0–10), and the tables below don't count them as glyphs. `hd_upscale.py` leaves them out by their picture numbers; a file put there by hand would be drawn (read in the code, not tried).

### Exporting all of it

In Play mode, right-click **LevelLoader** and choose **Export ALL remaining art for HD (RES0, RES1, RES2, RES7, RES8)**. Every picture goes to `originals\<RES>\` as PNG with transparency, in the colours the game shows it in: *Strahd's Possession*'s play-screen pictures in the palette of their own set (*s* above), *Menzoberranzan*'s and *Stone Prophet*'s `RES1`, `RES2` and play-screen entries of `RES0` in the first palette of the walls (9 and 4), the screens with colours of their own in theirs (table below), the sky (`RES8`) in the colours of its levels (see [Sky](#sky-res8)). Everything else lies over the play screen and has its colours: palette 0 in *Strahd's Possession*, 9 and 4 in the other two. **Pictures exported before 24 December 2026 can have other colours and have to be exported again:** the entries of the table below, *Stone Prophet*'s `RES0`, `RES1` and `RES2`, *Menzoberranzan*'s `RES2\95.png` and *Strahd's Possession*'s play-screen pictures of the sets 1–4. A few item icons (three in *Strahd's Possession*, three in *Stone Prophet*) have 1 to 8 pixels that differ between a game's sets; the file has the first set's. The frame of *Strahd's Possession* is see-through where the 3D view shows. Each folder gets a `manifest.txt` listing, for each file: size, transparency, whether the engine draws it, and what it is (item names, portrait numbers, cursor names, character-screen parts). These descriptions are *Menzoberranzan*'s for all three games (`HdArtExport`): in the other two many a picture that is shown says "not drawn by the engine", and names of parts and cursors don't fit. The files, their names and colours and the sky's notes are right. Blank pictures (empty font cells, empty frames) are skipped.

Screens with colours of their own (`Games/HdScreenArt.cs`), with the palette of `COLORS`:

| Screen | *Strahd's Possession* | *Menzoberranzan* | *Stone Prophet* |
|---|---|---|---|
| Title | `RES0` 97–105: 12; the cards before it 93–95: 14, 96: 9 | `RES0` 11–14: 24 | `RES0` 12–14: 3 |
| Credits | `RES0` 116, 117: 13 | the title's | the title's |
| Priest's spell book | `RES0` 63, 64, 89: 10 | `RES0` 59, 60, 85: 5 | `RES0` 60, 61, 86: 0 |
| Mage's spell book | `RES0` 65, 66, 90: 11 | `RES0` 61, 62, 86: 6 | `RES0` 62, 63 (and 86, the same colours): 1 |
| Character creation | `RES7`: 8 | `RES7`: the colours of its first film (`CGEN50.DFA`) | `RES7`: 2 |
| World map | – | `RES0` 174: 25 | – |
| Conversation | the level's | 3, the same colours as 9 | `RES2` 40: 19 |

A screen's picture has one file, whatever palettes it is shown in: `<entry>_p<palette set>.png` works for the levels' pictures and the sky only. It matters in three places. *Stone Prophet* has a palette for each conversation; the background's colours are the same in all but one (27, conversation 9), where they are hardly to be told apart. And *Strahd's Possession* shows its closing pictures (`RES0` 118–139) in the level's palette set, in which six colours of single sparks are others than in the file. Its portraits (`RES1`) are shown by the character creation in palette set 8, where the original's colours are 8 to 11 of 255 off the file's on average: the file has the play screen's.

*Menzoberranzan*:

| File | Entries | Pictures | Size | Notes |
|---|---|---|---|---|
| `RES0` | 109 | 1,231 | 1.1 MB | 896 of them are font glyphs (flagged); 560 blank pictures skipped |
| `RES1` | 629 | 629 | 1.1 MB | 8 entries are header-only and have no picture |
| `RES2` | 207 | 415 | 0.8 MB | 24 blank pictures skipped |
| `RES7` | 3 | 10 | 20 KB | the character creation's dice and panel; shown in a film's colours, so an override isn't drawn |
| `RES8` | 27 | 27 | 60 KB | the sky (see [Sky](#sky-res8)) |

All three games, entries / pictures, and how many of the pictures are font glyphs:

| Game | `RES0` | `RES1` | `RES2` | `RES7` | `RES8` | Font glyphs |
|---|---|---|---|---|---|---|
| *Strahd's Possession* | 141 / 1,747 | 405 / 405 | 38 / 47 | 62 / 62 | 73 / 73 | 955 |
| *Menzoberranzan* | 109 / 1,231 | 629 / 629 | 207 / 415 | 3 / 10 | 27 / 27 | 896 |
| *Stone Prophet* | 95 / 1,169 | 595 / 594 | 223 / 503 | 62 / 62 | 30 / 30 | 787 |

`RES3` and `RES4` have their own export (below).

## Sky (`RES8`)

The clouds, sun, moon and mountains of all three games, one file per `RES8` entry in `RES8\`: `<entry number>.png`, or `<entry number>_p<palette set>.png` for one palette set only, as for `RES4`.

- **Export:** with the remaining art (above). The entries a level shows are written in that level's colours, with a file for each palette set in which they differ; `manifest.txt` says what each is and which levels show it. In all three games one file per entry is enough: *Strahd's Possession* shows 65 entries, *Menzoberranzan* 26, *Stone Prophet* 29. **Exports of *Stone Prophet*'s `RES8` made with release 0.3.0 or older have the wrong colours** (palette 0, which no level with a sky uses): export again.
- **What it is:**

| | *Strahd's Possession* | *Menzoberranzan* | *Stone Prophet* |
|---|---|---|---|
| Moon | 0–7 | 0–7 | 0–7 |
| Sun | 32 (level 11), 69 (level 22) | 8 | 8 |
| Cloud tiles, by day | 8–14, 45–51 | 9–15 | 9–16 (13 has no picture, its place shows 14) |
| at dusk, by night | 16–22 and 24–30, 53–59 and 61–67 | the same, darkened | the same, darkened |
| Mountains and clouds | the others | the others | the others |
| Lightning | – | – | 27–30 |

- **Any size works;** the engine draws the sky at 4 × the original's pixels, where files 1, 2 or 4 times the size keep their pixels as even blocks. Keep the shape and the transparency. Of a cloud tile only the first 128 rows show.
- **Cloud tiles go side by side in any order:** 32 of them, 8 pixels wide, each one of seven at random. Enlarged one by one, their edges show as upright lines. Lay all seven beside each other several times in changing order, enlarge that picture and cut the tiles out of it; the left and right edges have to fit every other tile.
- **Give the colours of full daylight.** The engine darkens the files by the hour as the original darkens its pictures: every colour of the original picture leads to the colour the shade makes of it, and a colour between them goes where its neighbours go (`Simulation.HdSky`). Sun, moon and lightning keep to the original's rules too: the sun takes half the shade, the others none.
- **What follows the original:** place, order, the edge of the window, clouds that change as the party turns, and the rows above the window that mouse look shows.
- **Partial sets work.** What has no file stays the original's own pixels.
- **Draw them at brightness 0.** The option Brightness and *Menzoberranzan*'s sight in the dark change the sky's overrides as they change its originals, in the same step as the hour's shade.
- **Levels without these pictures:** 9 of the 11 levels with a sky in *Strahd's Possession* show one flat colour, no picture; so does the desert's edge in *Stone Prophet*.

## Exporting the levels

`RES4` and `RES3` are exported level by level: in Play mode, on the level, right-click **LevelLoader** and choose **Export this level's textures for HD** and **Export this level's sprites for HD**. Textures and sprites already exported are kept, so the folders fill up as you go; each level adds its own two lists. The first export after the start reads all levels, as the export of every level does: only then is it known which colours a file is to have, and both exports write the same picture under the same name. The texture export takes the level as it is at the moment, a switch in the position it has. The sprite export leaves out the figures and missiles, in *Menzoberranzan* and *Stone Prophet* the objects and items too, so there it writes nothing: they show whatever picture the game gives at the moment. The export of every level below has all of them.

**Export ALL HD originals (every level)** in the same menu writes them for every level at once, the figures, objects, items and missiles included, to the same two folders, each picture once, or once for each of its colours ("Palette" below). `all textures.txt` and `all sprites.txt` say for each file in which levels it is used and as what; `neighbours.txt` beside the textures says which of them meet in a wall (see [Upscaling the exports](#upscaling-the-exports)). It reads the game's files anew, so the running game, its level and its saves stay as they are. That gives:

| Game | Levels | `RES4` textures | `RES3` sprite pictures | Further files in other colours, `RES4` / `RES3` |
|---|---|---|---|---|
| *Strahd's Possession* | 32 | 574 | 3,703 | none |
| *Menzoberranzan* | 35 | 693 | 2,230 | 1 / 297 (of 1 / 113 entries) |
| *Stone Prophet* | 30 | 891 | 1,720 | 0 / 40 (of 24 entries) |

With the remaining art (above) an export takes 14 to 19 seconds a game in a throttled editor and writes 6,619, 5,541 and 5,017 files, lists included.

- **Textures:** walls, floor and ceiling tiles, pictures on walls, floor and ceiling, door frames and leaves, every picture of an animated wall, the walls a level's own triggers set and those that show once a trigger opens the wall before them. Switches are there in both positions, if the game lets anyone use them; many pictures of switches only decorate a wall and never change. Two items of the story change walls, and those pictures are there too: the embers of the fires put out (*Menzoberranzan*) and the walls that take an item (*Stone Prophet*).
- **Sprites:** every figure, object and item a level is stored with, from all sides, in all frames, attacking, hit and dying, the figures a level's own triggers create, what the story turns a level's figures and objects into, and all missiles. A missile has no level in the list, since it flies in any.
- **Palette:** both exports write the level's own colours, also while the party sees in the dark (*Menzoberranzan*). `<entry>.png` has the colours of the first level that uses the picture. For every other palette set the picture is used in, there is a `<entry>_p<palette set>.png` if a pixel drawn has another colour there; transparent pixels don't count. In *Menzoberranzan* that is furniture for the most part (chairs that are brown, red or violet), two pictures of a figure and one on the floor; in *Stone Prophet* the differences are hardly to be seen. Two of these files can hold the same colours, since each is named after its palette set: 130 of the 297 in *Menzoberranzan* and 12 of the 40 in *Stone Prophet* look like another one of the same entry.
- **Which file is drawn** follows the level, in *Stone Prophet*'s level of regions (41) the region the party stands in; its figures, objects and items therefore count as used in the colours of all its regions, and missiles, which fly in any level, in those of all levels. A party that sees in the dark has no files of its own: the engine takes the level's to its deep red colours (see [Notes](#notes)).
- **Brightness:** both exports write the pictures at brightness 0, whatever the option Brightness (*Palette Intensity* in *Strahd's Possession*) is set to, as the export of the remaining art does. The play view, its frame, the compass, the whole screens (title, character creation, character screen, spell books, map and the rest), the mouse pointers, the item on the pointer and the plain party strip shown without the frame take the overrides to the brightness chosen when they draw them.
- **Left out**, since no level's data names it: figures and walls that only the story brings (in *Menzoberranzan* the gate that opens, in *Stone Prophet* walls of the desert), items that only a conversation, a scene or the party leaves on the floor, and the marks spells put over figures (unless a level uses the same picture otherwise). Their overrides work all the same: a file named after the entry alone is enough.

## Upscaling the exports

`tools/hd_upscale.py` turns the exported originals into override files in one run:

```
python tools/hd_upscale.py <HD folder> --models <folder with the model files>
```

It enlarges each picture with an AI model and then goes back to a pixel grid finer than the original's, in the original's own colours. The pictures stay pixel art: hard edges, no colour the original doesn't have.

- **What it reads and writes:** every `originals\RES<n>\*.png` in the HD folder, to `RES<n>\` with the same name, so the engine picks them up. `RES4` comes out at exactly 3 × the original (speckled surfaces at 2 ×, see below), everything else at 2 ×. Alpha is 0 or 255.
- **What is left out:** fonts (every file a `manifest.txt` flags, and entries of `RES0` whose first picture has number 33 or more: letters, not all of them flagged) and pictures with no visible pixel (in `RES4` *Menzoberranzan*'s 145, 151, 206, 396 and 860, *Stone Prophet*'s 467, 769 and 1189). `upscale_skipped.txt` lists them, written anew by each run.
- **Resumable:** files whose output already exists are skipped; `--force` redoes them. A file that fails is reported at the end and the run goes on (exit code 1); an interrupted run ends with 130.
- **The game** is read from the folder's name (`menzo_hd`) or given with `--game`; it only decides which `RES2` entries are paperdolls.
- **Needs** a GPU with PyTorch, plus `spandrel`, `numpy` and `Pillow`. This is the only tool that is not standard library only.
- **Models are not included.** Download these three from [OpenModelDB](https://openmodeldb.info/) and check each one's licence: `1x-DitherDeleterV3-Smooth.pth`, `4x-Fatal-Pixels.pth`, `4x-PBRify_UpscalerV4.pth`.
- **Speed:** measured on a Radeon RX 7900 XTX with ten worker processes: *Strahd's Possession* 5,223 pictures in 13 minutes, *Menzoberranzan* 4,604 in 21, *Stone Prophet* 3,843 in 20 (54 minutes in all). The results take 85 to 106 MB per game.
- **`--smooth`** writes the models' smooth 4 × pictures instead, without the way back to pixels.

What it does with each kind of picture:

| Pictures | 4 × model | Result | Tied to the original |
|---|---|---|---|
| walls, floors, ceilings, doors, pictures on walls (`RES4`) | PBRify | 3 × | by half |
| speckled floors, ceilings and walls (`RES4`: grass, sand, earth) | none, EPX alone | 2 × | only original pixels |
| sky (`RES8`) | PBRify | 2 × | by half |
| portraits (`RES1`, 48 × 80), frames, panels, screens (`RES0`, `RES2`), the character creation (`RES7`) | PBRify | 2 × | wholly, EPX where the model strays |
| figures and objects (`RES3`), item icons and items as worn (`RES1`), paperdolls (`RES2`), cursors (`RES0`) | Fatal Pixels | 2 × | wholly, EPX where the model strays |

How it goes, per picture:
1. **Surroundings.** Enlarged alone, a wall gets edges that don't meet the next wall. So `RES4` pictures are enlarged with 16 pixels of what lies beside them in the game: a tile beside itself on all sides, a wall between the pictures it meets most often (see "Which walls meet" below). The compass band is enlarged as the ring it is, the 8 pixels wide cloud tiles in rows of changing order (each tile is the mean of four such rows). Only the picture itself is kept.
2. **Colour under transparent pixels** := the nearest visible colour, so the model does not pull black into the edges.
3. **Models:** the clean-up model takes the dither away, then the 4 × model. The mask goes through the 4 × model on its own and is kept within half an original pixel of the original outline.
4. **Back to pixels:** averaged to 2 × or 3 ×; each original pixel's block is shifted towards that pixel's colour (the "tie"); then every pixel takes the nearest colour the original picture has, measured in Oklab. An original pixel of which nothing is left, such as a spark, comes back as it was.
5. **EPX:** where the enlarged picture strays too far from the original (small faces above all), the place is drawn by EPX (Scale2x) instead, a rule that only copies original pixels.
6. **Colour under transparent pixels** is filled in again, so that smaller mip levels get no seams.

**Speckled surfaces:** a model makes worms and scratches of a surface that is nothing but dots. The tool measures every `RES4` picture without transparent pixels: how much of its dots' contrast is left when they are averaged over 3 × 3 pixels and along stretches of 7 pixels in four directions (light and dark patches taken out first, 1 = pure noise). At most 2.75 and 2.12, it is speckled; so is one of short strokes that all run one way, such as blades of grass (2.2, 2.7, and 1.2 in the second strongest direction). Anything with joints, cracks or a pattern lies above that and goes through the model. A picture that meets one that isn't speckled goes through the model too, so a wall never changes its look half way. In the three games 46 pictures are speckled, all of them floors or ceilings: 29 in *Strahd's Possession* (605, 610, 617–619, 628, 630–634, 643–658, 665, 666), 10 in *Menzoberranzan* (980, 981, 984, 985, 987–989, 997, 1022, 1059) and 7 in *Stone Prophet* (1315, 1319, 1321, 1323, 1326, 1331, 1358).

**Heads:** a face of six pixels gives a model too little to go by, and it may come out distorted. `--heads <file>` has such places drawn by EPX instead. One line per picture, in the original's pixels, or the whole picture:

```
RES3/12.png 10 0 28 19
RES3/13.png whole
```

The numbers are left, top, right and bottom; the box ends before the last two. The cut leaves the box by up to 3 pixels where the two versions differ less there, so it doesn't show at the neck. Give all of a figure's pictures, or its head changes its look as it moves. The option is for the pictures of 2 ×, not for `RES4` and `RES8`; the repository holds no such list ([The finished set](#the-finished-set) names the pictures drawn wholly by EPX).

With `--smooth` neither applies.

**Which walls meet:** the export of every level writes `originals\RES4\neighbours.txt` (`Games/HdNeighbours.cs`): for every picture that stands in a wall the one most often left, right, above and below it, as the party sees them in the levels. The tool takes that file by itself; `--neighbours <file>` names another. One line per entry, `entry left right above below`, tab-separated, `-` for none; pictures that aren't in it (tiles, pictures on walls) are enlarged beside themselves. Without either file the tool pairs the halves of a wall face as `all textures.txt` lists them. That list is shortened, so for some pictures no partner is found.

**Exports made before 24 December 2026** have no such list, and their title, credits, spell book, world map, conversation and character creation pictures are in the wrong colours (see [Exporting all of it](#exporting-all-of-it)). An override shows its own colours, so export again and enlarge those anew.

### The finished set

What the ready-made pictures (`hd-1`, 24 December 2026) hold beyond a plain run of the tool, how they were checked, and what a later set could do better.

- **Heads:** every figure with a human face has its head drawn by EPX, from all sides and in all movements: 649 pictures in *Strahd's Possession*, 588 in *Menzoberranzan*, 267 in *Stone Prophet*. Animals, monsters, undead without a human face and statues went through the model as they are. The boxes are not in the repository.
- **Whole pictures by EPX**, where a head can't be boxed (lying, falling apart, changing shape, hanging), in `RES3`:
  - *Strahd's Possession* (55): 294–296, 312–314, 1460, 1468, 1476, 1484, 1595, 1721–1760, 1833, 1834, 1841, 1842
  - *Menzoberranzan* (60): 3–23, 193, 194, 225–228, 797–799, 832, 833, 865–867, 899–901, 933–935, 1112, 1212, 1318–1325, 1564, 1570, 1576, 1582, 1588, 1594, 1600, 1606, 1700
  - *Stone Prophet* (14): 647, 648, 1263, 1264, 1268–1270, 1274–1276, 1280–1282, 1286
- **The neck:** on average the colour jumps no more across the cut than in the model's own picture; at 3 to 7 % of the cut's points it is clearly larger. The head looks a little grainier than the body, most at a long beard.
- **The redrawn face** is in *Strahd's Possession*'s `RES3` 2061, 2069, 2077 and 2085, the front views of one figure: made once, from 2069, tied by a third to the original's colours and set into all four. Seen from the side the figure has its EPX head, so the face changes as the party walks round it.
- **Checked by program**, over every picture, and worth checking again for a later set:
  - as many files as exported less those left out, each exactly 2 × or 3 × the original, none empty, alpha only 0 or 255
  - no colour the original picture lacks, no original pixel gone without a trace, the same outline in every palette set of an entry
  - an area within 20 % of the original's (29 pictures lose 20 to 25 %: candles, single pixels, very thin lines)
  - the colour jump at the edges against the original's (*Strahd's Possession*'s walls 1.40 against 1.13, speckled tiles as the original)
  - the lowest visible row where the original has it (at most half of one of 192 rows off), or things hover
  - the same bytes when pictures are made again
- **What still looks worse than the original**, seen in the engine:
  - *Menzoberranzan*: wooden walls (`RES4` 8, 24, 29 and the inn's) get a strong grain with knots out of what was noise.
  - *Stone Prophet*: fine worms on the ceiling of level 17 (`RES4` 1340), streaks on its floor (1371), scratches on masonry from close by, short strokes in the sky's yellow bands.
  - *Strahd's Possession*: a pale cobweb turns into dark cracks, the red village floor gets waves, door fittings get edges.
  - The sky's dither becomes slanting strokes (*Strahd's Possession*, *Menzoberranzan*), a dotted shadow under a figure fine streaks (such as *Menzoberranzan*'s `RES3` 2).
- **Left with the model though in doubt**, since they hold stones, ponds or a border (`RES4`): *Strahd's Possession* 578–583, 636; *Menzoberranzan* 986, 992, 999–1001, 1006–1008, 1012, 1013, 1034; *Stone Prophet* 1313, 1316, 1332, 1356.

### Package format

`tools/hd_package` packs a finished HD folder into the package the game list loads, and checks it: it unpacks the package with the engine's own code and compares every picture point by point ([tools/README.md](../tools/README.md)). Reader and writer are `Formats/HdPackage.cs`, the lock, which the German texts' package shares ([translation.md](translation.md#the-package)), `Formats/PackageLock.cs`, the picture and its PNG file `Formats/HdPicture.cs`, the unpacking `Simulation/Files/HdInstall.cs`. Numbers are little-endian, a text is its length in bytes (i32) and UTF-8:

| Part | Holds |
|---|---|
| Head | `DFHDPACK`, u16 version (1), the notice (whose work, which licences), the game's key |
| Directory | i32 count, then per picture: u8 number of the RES file, the file name, i64 place, i32 length; sorted by RES file, entry and name |
| Pictures | each 16 bytes start value, 32 bytes HMAC-SHA256 over the start value and the encrypted bytes, then the picture, AES-256-CBC |

- **A picture**, deflated, then encrypted: u8 form, u16 width, u16 height. Form 0: u8 whether colour number 0 is the transparent one, u16 number of colours, 3 bytes each, then a number per point. Form 1, for more than 256 colours or half-transparent points: RGBA. All pictures of the three games have form 0.
- **The key** of a picture is HMAC-SHA256, with a fixed text as its key, over the game, the RES file, the entry, the file name and the entry's raw bytes (`ResFile.ReadEntry`); the keys for encrypting, checking and the start value are derived from it. The start value depends on the picture, so the same input gives the same package, byte for byte (with the same .NET, whose deflate is used). The check comes before the decryption; when it fails, the picture is left out and counted.
- **File names** are only `<entry>.png`, `<entry>_<frame>.png` and `<entry>_p<palette set>.png`; a package with any other name is refused, so none can lead out of the HD folder.
- **The PNG** gets a palette where the colours allow it, which makes it about a third of an RGBA file; under transparent points lies the nearest opaque colour. `hd_upscale.py` fills them by the same idea, but not with the same colour everywhere: beside a visible point the two differ by 5 of 255 on average, and by more than 32 at about 3 % of those points (every 60th picture measured).
- **What it keeps from whom:** the package shows without the original which entries have a picture and how long each is, nothing of the pictures themselves. An owner of the game can of course open it.

A new set of pictures needs a new release and file name (`hd-2`) in the games' profiles (`GameProfile.HdPictures`), with the line the tool prints; the size and SHA-256 there decide what the engine accepts. Whoever has `hd-1` gets a later `hd-2` only after deleting the `RES` folders, because files that are there stay; a later engine that replaces them can bring the checksums of `hd-1`'s files itself.

### Tools and options (research as of 10 December 2026)

What follows is a desk research of tools for upscaling and redrawing the art, without an NVIDIA card and with costs known in advance. Since then only [the trial run](#the-trial-run-of-24-december-2026) and the full run have been made, where the text says so; nothing else in it was installed or run. Versions and prices are as of 10 December 2026 and change. It applies to the HD folders of all three games alike. Where it counts pictures, it assumes **3,000 pictures per game, 9,000 for all three** (an assumption from before every level could be exported at once; it is about 14,500 for all three now, see above, so times and costs come to about half as much again).

### AMD GPUs (ROCm)

- **`hd_upscale.py` runs on an AMD card.** Measured on a Radeon RX 7900 XTX under Fedora with PyTorch's ROCm build: the exports of all three games (13,670 pictures) in 54 minutes. The ROCm build compiles for some seconds whenever a picture size comes up for the first time; the tool rounds sizes up to multiples of 32 to keep those few.
- **Install:** PyTorch 2.14.1 is on the [rocm7.2 wheel index](https://download.pytorch.org/whl/rocm7.2/torch/); ComfyUI's install guide uses the same command. AMD's own guide names 2.9.1 for ROCm 7.2.1 ([AMD PyTorch install](https://rocm.docs.amd.com/projects/radeon-ryzen/en/latest/docs/install/installrad/native_linux/install-pytorch.html)). `spandrel` 0.4.2 needs Python ≥ 3.10 ([PyPI](https://pypi.org/project/spandrel/)).
  - **What ran** (24 December 2026, Fedora 45): Python 3.15.3, `torch` 2.14.1+rocm7.2, `torchvision` 0.29.1+rocm7.2, `spandrel` 0.4.2; for redrawing also `transformers` 5.27.1 and ComfyUI 0.50.0 without custom nodes. About 31 GB on the disk: the Python environment 15, its packages 6, six models 9. Upscaling alone needs less.
  - **Pin `torch` with its suffix** (`torch==2.14.1+rocm7.2`, `--only-binary :all:`): after a download that broke off, pip began to load a newer `torch` for CUDA from PyPI instead.
- **Fedora:** AMD lists the Radeon RX 7900 XTX as supported, but only for Ubuntu and RHEL ([AMD compatibility matrix](https://rocm.docs.amd.com/projects/radeon-ryzen/en/latest/docs/compatibility/compatibilityrad/native_linux/native_linux_compatibility.html)). Fedora packages ROCm itself and lists gfx1100, the 7900 XTX's chip ([Fedora HC SIG](https://fedoraproject.org/wiki/SIGs/HC)). See also the [Framework forum, January 2026](https://community.frame.work/t/linux-rocm-january-2026-stable-configurations-update/79876).
- **On an AMD Radeon RX 7900 XTX (24 GB) under Fedora**, the own machine costs only power. Redrawing with SDXL and the Tile ControlNet took 4.7 to 5.7 s per picture (20 steps, [the trial run](#the-trial-run-of-24-december-2026)), so about 4–5 h for 3,000 pictures and 12–14 h for 9,000. Upscaling was measured too (above).
- **Other upscalers on AMD:**
  - [chaiNNer](https://github.com/chaiNNer-org/chaiNNer) 0.26.1 (27 October 2026): NCNN (Vulkan) runs on AMD per its README; PyTorch with ROCm only by manual setup, per a [maintainer in 2023](https://github.com/chaiNNer-org/chaiNNer/issues/1788), no recent report. The README warns that some non-NVIDIA users get black pictures with NCNN (memory or driver). 0.26.0 was the last release with the Python backend; a Rust rewrite is announced.
  - [Upscayl](https://github.com/upscayl/upscayl) 2.15 and [Real-ESRGAN-ncnn-vulkan](https://github.com/xinntao/Real-ESRGAN-ncnn-vulkan) (NCNN/Vulkan; AGPL-3.0 and MIT): need a Vulkan GPU, no AMD list read, unverified for the card. Only four built-in models; other models need an NCNN conversion whose guide is unfinished. How they treat transparency is not documented.
  - [Colibri](https://github.com/JustVugg/colibri) 2.4.0 (6 December 2026) is a program for large language models. Its image mode (Qwen-Image-2.1 over Vulkan, [docs](https://github.com/JustVugg/colibri/blob/main/docs/qwen-image.md)) edits a reference picture from a text prompt, but "leave `mask` and `strength` out": no mask, no strength control, no upscaling, no tile or edge guidance. **Not suited** for this; for pictures not measured on the 7900 XTX (measured: 4.2 s per step at 1024² on an RTX PRO 4000 over Vulkan). HIP appears only in its acknowledgements, not in its backend list.
  - The usual AMD routes are therefore PyTorch with ROCm (this tool, ComfyUI, chaiNNer set up by hand) or NCNN/Vulkan (Upscayl, Real-ESRGAN-ncnn-vulkan).

### Choosing a model

All of these load through spandrel unless noted (ESRGAN, DAT, RGT) and allow private use; check each licence on its page.

| Model | Architecture, licence, year | Notes |
|---|---|---|
| [4x-Fatal-Pixels](https://openmodeldb.info/models/4x-Fatal-Pixels) (the tool's model for figures, items, paperdolls and cursors) | ESRGAN, CC BY-NC-SA 4.0, 2020, "Pixel Art/Sprites" | Trained on anime and manga per its page; no example pictures there |
| [1x-DitherDeleterV3-Smooth](https://openmodeldb.info/models/1x-DitherDeleterV3-Smooth) (the tool's default clean-up) | ESRGAN 1×, WTFPL, 2021, removes dither | Trained on Riemersma dither, not the ordered dither of the DOS games; in the trial run it removed the original's ordered dither, which the upscalers otherwise keep as crumbs or a maze pattern |
| [4x-PixelPerfectV4](https://openmodeldb.info/models/4x-PixelPerfectV4) | ESRGAN, WTFPL, 2020, "Sprite Upscaler" | Candidate for sprites; its example comparison is only an external link (not opened); not in the trial run |
| [4x-PBRify-UpscalerV4](https://openmodeldb.info/models/4x-PBRify-UpscalerV4) (the tool's model for surfaces, portraits, screens and sky) | DAT2, CC0, 2025, game textures of the 2000s | Newest texture model, slower; closest to the originals in the trial run |
| [4x-PBRify-RPLKSRd-V3](https://openmodeldb.info/models/4x-PBRify-RPLKSRd-V3) | RealPLKSR-dysample, CC0, 2024, about 8× faster than DAT2 | Its author says "only with ComfyUI" (chaiNNer not updated); whether spandrel loads it is not checked |
| [4x-Textures-GTAV-rgt-s-dither](https://openmodeldb.info/models/4x-Textures-GTAV-rgt-s-dither) | RGT-S, CC BY 4.0, 2024, game textures plus dither removal; `.pth`, `.safetensors`, `.onnx` | The only newer model found tagged both "dedither" and "game-textures"; second choice in the trial run |

- **OpenModelDB has no pixel-art or dither model newer than 2021.** Newer architectures (DAT, RGT, SPAN, RealPLKSR) exist there only for game textures and photos or anime (from the 672 model files in its [data repository](https://github.com/OpenModelDB/open-model-database)). How three of them do on the games' pixel art with ordered dither, the trial run below shows.
- **Another model:** `hd_upscale.py` has its models fixed; others need a change in its code. The PBRify models are in [Kim2091's releases](https://github.com/Kim2091/Kim2091-Models/releases).

### The trial run of 24 December 2026

61 originals of all three games (walls and tiles, figures, portraits, icons), ten variants each: three upscalers with and without the clean-up by `1x-DitherDeleterV3-Smooth`, and four strengths of redrawing (next section). The models of `hd_upscale.py` were chosen from it. By eye:

- **Always clean up first.** Without it the DOS dither stays: as crumbs with PBRify, as a maze pattern with GTAV.
- **Walls, floors, portraits: PBRify.** Clean stones and wood grain, right colours, the most natural skin. Weak: the finest grain is gone, carved signs get softer, skin turns slightly waxy, curls bulge.
- **Figures, items, icons: Fatal Pixels.** The only one with smooth outlines instead of steps, and steady over a figure's walking pictures. Weak: faces simplified, very thin tendrils half transparent, small holes smeared. On walls it invents scratches and edges, on portraits it yellows the skin and raises the contrast.
- **Second choice: GTAV.** Joints and carved signs a little sharper than PBRify's; outlines stay stepped, a black background turns slightly brown.
- **Fringes:** none on black, white or magenta.
- **Not tried:** `4x-PixelPerfectV4`.

| Variant | s per picture | All three games | Graphics memory, MiB | Wall | Figure | Portrait | Icon | Edge, wall | Edge, tile |
|---|---|---|---|---|---|---|---|---|---|
| Fatal Pixels | 0.123 | 29 min | 922 | 2.74 | 2.87 | 2.20 | 5.44 | 2.47 | 1.47 |
| Fatal Pixels, clean-up | 0.151 | 36 min | 284 | 4.11 | 4.46 | 3.07 | 7.06 | 2.81 | 1.49 |
| PBRify | 0.293 | 70 min | 542 | 1.50 | 1.31 | 0.91 | 3.23 | 2.16 | 1.30 |
| PBRify, clean-up | 0.338 | 80 min | 604 | 2.44 | 2.41 | 1.55 | 4.44 | 2.57 | 1.56 |
| GTAV | 0.264 | 63 min | 537 | 2.65 | 2.47 | 2.27 | 3.25 | 2.23 | 1.34 |
| GTAV, clean-up | 0.296 | 70 min | 600 | 2.72 | 2.69 | 2.32 | 3.90 | 2.81 | 1.60 |
| Redrawn at 0.30 | 4.72 | 18.7 h | – | 3.11 | 4.40 | 1.94 | 6.73 | 2.63 | 1.59 |
| Redrawn at 0.45 | 5.39 | 21.3 h | – | 3.26 | 4.63 | 2.06 | 7.08 | 2.60 | 1.53 |
| Redrawn at 0.60 | 5.68 | 22.5 h | – | 3.41 | 4.81 | 2.21 | 7.43 | 2.54 | 1.45 |
| Redrawn at 0.75 | 5.39 | 21.3 h | 20,689 | 5.24 | 7.55 | 3.93 | 9.82 | 2.33 | 1.26 |

- **Time and memory** on a Radeon RX 7900 XTX: the mean over the 61 pictures, the total for 14,245 (without fonts), the peak by PyTorch, for redrawing by the driver with what ComfyUI keeps. Redrawing starts from an upscaled picture, whose time comes on top. `hd_upscale.py` with its worker processes is faster (above).
- **Wall to icon:** the distance from the original, 0 to 255, scaled back and compared with the smoothed original. It also punishes removing the dither, so the variants without the clean-up look worse than their numbers.
- **Edge:** the colour jump where a picture meets the next one (1 = not noticeable; the originals have 2.00 and 1.19). Enlarged without their surroundings walls come to 2.97 (PBRify) and 3.17 (Fatal Pixels), tiles to 1.54 and 1.69. For PBRify's tiles the number hides what the picture shows: the seam in grass and water is plain without the surroundings and gone with them.

### Redrawing with an image model (ComfyUI)

Upscaling keeps the original's drawing; an image model redraws it with new detail and can drift from it. The route on AMD is [ComfyUI](https://github.com/Comfy-Org/ComfyUI/blob/master/docs/installation.md) 0.48.0 (9 December 2026) on ROCm: a UI plus an [HTTP interface for batches](https://docs.comfy.org/development/comfyui-server/comms_overview). An [AMD blog post](https://rocm.blogs.amd.com/artificial-intelligence/comfyui-radeon-9000/README.html) lists the 7900 XTX as tested (Ubuntu, ROCm 7.1, Docker recommended).

In order of preference:
1. **SDXL + [Tile ControlNet (xinsir)](https://huggingface.co/xinsir/controlnet-tile-sdxl-1.0) + [Ultimate SD Upscale](https://github.com/ssitu/ComfyUI_UltimateSDUpscale):** image-to-image guided by the original, the most proven way to keep outlines. ControlNet Apache-2.0, 1B, input about 1024²; the upscale node is GPL-3.0, and its page calls upscaling in tiles "unstable". Runs on ROCm; tried without the upscale node and not used (below).
2. **[SeedVR2](https://huggingface.co/ByteDance-Seed/SeedVR2-3B) 7B** ("conservative"): one-step diffusion, Apache-2.0; 7B is 16.5 GB in FP16, 8.2 GB in FP8. Built into ComfyUI since 0.28 ([docs](https://docs.comfy.org/tutorials/utility/seedvr2)); ROCm fixes are in the [node](https://github.com/numz/ComfyUI-SeedVR2_VideoUpscaler); INT8 sometimes gives black pictures. Built for video and photos, pixel art not documented; its model card says it can oversharpen slightly damaged input.
3. **[FLUX.2 klein](https://bfl.ai/blog/flux2-klein-towards-interactive-visual-intelligence) 4B:** text-to-image, image-to-image, multiple references; Apache-2.0, about 13 GB (the 9B variant is non-commercial). Fits in 24 GB; no ROCm report found, faithfulness to the original for textures unverified.

**Tried on 24 December 2026 and not used:** SDXL base with the Tile ControlNet, on the 61 pictures of the trial run, at the strengths 0.30, 0.45, 0.60 and 0.75.
- **Up to 0.60** the result can hardly be told from the upscaled picture it starts from; a figure's face already changes from one walking picture to the next.
- **At 0.75** single pictures are among the best of all, but the content goes: lettering and carved signs disappear, rings on a shelf become fire, a bear's head a shield, icons get jewels, everything gets cracks, and each walking picture shows another person. So it is no way for figures, at most for single portraits picked by hand.
- **It runs:** no black picture among 244; time and memory are in the table above.
- **Settings:** start from PBRify with the clean-up, fixed seed, 20 steps, CFG 5, `dpmpp_2m` with the `karras` schedule; ControlNet strength 0.75 until 0.9 of the steps, at redraw strength 0.75 0.5 until 0.6 (strength and end point as the run's notes are read); alpha and coarse colour from the picture it starts from.

Also found, none checked on AMD: [Z-Image-Turbo](https://huggingface.co/Tongyi-MAI/Z-Image-Turbo) (6B, Apache-2.0, about 16 GB, 8 steps; its edit variant not released); Qwen-Image-2.1 with a [restore LoRA](https://comfyui-wiki.com/en/news/2026-10-07-qwen-image-2-1-restore-lora) (non-commercial licence, 33 GB checkpoint; its author: "a redraw, not a recovery"; built for photos); [SUPIR](https://github.com/Fanghua-Yu/SUPIR) (SDXL-based, non-commercial, 12 GB + 16 GB in low-memory mode, maintenance unclear).

**Batches:** drive ComfyUI over its HTTP interface with a fixed seed scheme, a fixed prompt per kind of picture and the same settings for all. A style LoRA trained on the best 20–50 results is an option; LoRA training on AMD is unverified (Scenario sells it as a paid service).

### Tile seams

Walls, floors and ceilings repeat, so their edges must still meet after upscaling.
- **No proven way keeps the seam after an AI redraw with ControlNet.** The [Universal Seamless Tiles](https://github.com/OliverCrosby/ComfyUI-Universal-Seamless-Tiles) node (MIT; SDXL, Flux, Wan) makes generation tile, but its page says it does not act on ControlNet hint images.
- **For upscaling, surroundings do it:** `hd_upscale.py` enlarges a `RES4` picture with 16 pixels of what lies beside it and cuts them off again; the plain seam in grass and water was gone (the trial run). A 3 × 3 mosaic of the texture, upscaled or redrawn, is a proposal nobody has tried.
- **Seam test:** shift the picture by 50 % in both directions and look at the seam; no jump in brightness or pattern.

### Material maps

The engine does not use material maps yet; these tools would make normal, roughness or height maps from the art. **None is trained on or checked with pixel art**, and the originals have lighting painted in, which disturbs height maps (a note by the PBRify author).
- **[PBRify_Remix](https://github.com/Kim2091/PBRify_Remix)** for walls, floors and ceilings: upscaling plus normal and roughness maps ([1x-PBRify-NormalV3](https://openmodeldb.info/models/1x-PBRify-NormalV3)), CC0, a chaiNNer chain; runs in the same PyTorch setup as spandrel. Leave its height map off (the default is too strong); its author says height maps need shadows removed first. Trained on photos from ambientCG and Poly Haven.
- **[Laigter](https://github.com/azagaya/laigter)** for sprites: normal, parallax, specular and occlusion maps; GPL-3.0; Linux build (Qt) and a command line, one texture per call, so batches need a script.
- **Not checked:** [DeepBump](https://github.com/HugoTini/DeepBump) (Blender add-on, GPL-3.0), [Materialize](https://boundingboxsoftware.com/materialize/) (GPL v3, maintenance unclear), [SpriteIlluminator](https://www.codeandweb.com/spriteilluminator) 3.0 (49.99 $), [Adobe Substance 3D Sampler](https://www.adobe.com/products/substance3d/apps/sampler.html) (56.99 €/month incl. VAT, Linux not mentioned), [Marigold IID Appearance](https://huggingface.co/prs-eth/marigold-iid-appearance-v1-1) and [StableNormal](https://github.com/Stable-X/StableNormal) (built for photos of scenes), [fal.ai Patina](https://fal.ai/models/fal-ai/patina/material) (tiling maps up to 2048 px, 0.08 $ for 1024² with five maps; 0.17 $ for [extraction from a photo](https://fal.ai/models/fal-ai/patina/material/extract); only sensible for wall, floor and ceiling textures).

### What to use for which picture

The research's recommendation as the trial run changed it; `hd_upscale.py` works this way:
- **Walls, floors, ceilings (tiling):** clean-up, then PBRify, enlarged with their surroundings, then the seam test. Speckled ones without a model (EPX). Second choice: GTAV.
- **Sprites with transparency:** this tool's pipeline (edge colour under transparency, alpha separate, outline kept) with the clean-up and 4x-Fatal-Pixels; small faces by EPX. No redrawing: each walking picture becomes another person.
- **Portraits, icons, screen backgrounds, sky:** clean-up, then PBRify, for icons Fatal Pixels. Image-to-image gains nothing at low strength and drifts from the original at a high one; SeedVR2 is not tried.
- **Fonts:** never (see above).

### Trial run before every full run

Before a full run with any model or chain, take about 20 pictures of each kind (20 walls, 20 sprites, 20 portraits or other 2D art) and check:
1. **It runs:** on your own GPU the chain is stable: `torch.cuda.is_available()` is true, no black outputs, no out-of-memory errors. Note the time per picture and the peak memory, and extrapolate to 3,000 and 9,000 pictures.
2. **Faithful:** scale the HD picture back to the original size and compare it with the original ([odiff](https://github.com/dmtrKovalenko/odiff) or [pixelmatch](https://github.com/mapbox/pixelmatch), see [tools.md](tools.md)). Palette, outlines and lettering must not tip over.
3. **Seams:** the 50 % shift test above; no jump in brightness or pattern.
4. **Transparency:** lay each sprite on black, white and magenta; no fringe, no haze between legs and the like.
5. **Style:** five pictures of one set (for example five walls of one level) side by side: do they look like one family? Then look at them in the engine at game size.
6. **Decide:** if the own GPU is good enough (quality, and 3,000 pictures in at most 1–2 days), stay on it. Good quality but too slow: rent a 4090 or L40S (costs below). **Poor quality: change the model, don't rent.** Renting changes only speed and gives access to CUDA-only nodes, not quality. A trial run on a rented GPU costs under 5 €.

### Renting a GPU, and what it costs

Rent only if the trial run shows the own GPU's quality or speed is not enough. GPU time is billed by the hour or second, so it is cheap. Prices as of 10 December 2026, without VAT, in the provider's currency (not converted).

**Totals** (assumptions below; 3,000 pictures / all three games, 9,000):
- Upscaling only: about 1–5 € (9,000: 1–7 €).
- Redrawing at 10 s per picture: about 3–22 € (9,000: 9–56 €); at a pessimistic 30 s: about 9–57 € (9,000: 26–161 €).

| Provider | GPU and price | Notes |
|---|---|---|
| [RunPod](https://www.runpod.io/pricing) | RTX 4090 24 GB 0.89 $/h (Secure), 0.34 $/h (Community); L40S 48 GB 1.09 $/h; A100 80 GB 2.09 $/h; per second, no minimum | Official [ComfyUI template](https://docs.runpod.io/tutorials/pods/comfyui); files by [runpodctl, scp or rsync](https://docs.runpod.io/pods/storage/transfer-files); the volume disk is deleted when the pod ends, a network volume stays ([docs](https://docs.runpod.io/pods/storage/types)); EU locations not confirmed. The Community price shows only in the page's structured data |
| Hetzner [GEX45](https://www.hetzner.com/dedicated-rootserver/gex45/) | RTX PRO 4000 Blackwell 24 GB, Helsinki; 0.3429 €/h or 214 €/month; no minimum term | Own root server, set up ComfyUI yourself. Whether the 209 € setup fee also applies to hourly use is unverified. GEX131 (96 GB): 2.4022 €/h, setup 1,499 € ([GPU matrix](https://www.hetzner.com/dedicated-rootserver/matrix-gpu/)) |
| [Scaleway](https://www.scaleway.com/en/pricing/gpu/) | L4 24 GB 0.79 €/h; L40S 48 GB 1.47 €/h; H100 80 GB 2.87 €/h; Paris and Warsaw | Billing step not stated |
| [Verda](https://verda.com/pricing) (formerly DataCrunch) | RTX A6000 48 GB 0.951 $/h; RTX PRO 4500 32 GB 1.00 $/h; L40S 1.958 $/h; H100 5.619 $/h; spot at half price | Helsinki company, advertises SOC 2 and GDPR; no minimum term; no 24 GB card |
| [Nebius](https://nebius.com/prices) | L40S from 1.55 $/h (Intel) / 1.82 $/h (AMD); H100 4.50 $/h | Regions and billing step not stated |
| [OVHcloud](https://www.ovhcloud.com/en/public-cloud/gpu/) | L40S from 1.80 $/h; L4 24 GB from 1 $/h; H100 from 2.99 $/h; per second | Locations not stated on the page read |
| [Lambda](https://lambda.com/pricing) | A6000 48 GB 1.09 $/h; A10 24 GB 1.29 $/h; A100 40 GB 1.99 $/h | Locations not read |
| [Vast.ai](https://vast.ai/pricing) | Marketplace, per second, no minimum, "40+ data centres"; prices only dynamic | An aggregator (16 November 2026) gives RTX 4090 from 0.27 $/h, median 0.50 $/h, not checked at the source; hosts vary in quality |

**Worked examples** (with 2 h setup; 3,000 / 9,000 pictures):
- Upscaling, RunPod 4090: 2.15 $ / 2.89 $ (Secure), 0.82 $ / 1.10 $ (Community).
- Redrawing at 10 s: 4090 Community 3.5 $ / 9.2 $; 4090 Secure 9.2 $ / 24 $; L40S RunPod 11.3 $ / 29 $; Hetzner GEX45 3.5 € / 9.3 €; Scaleway L40S 15 € / 40 €; Verda L40S 20 $ / 53 $; Nebius L40S 16 $ / 42 $; OVHcloud L40S 18.6 $ / 49 $; Lambda A6000 11 $ / 29 $.
- Redrawing at 30 s: 4090 Community 9.2 $ / 26 $; 4090 Secure 24 $ / 69 $; Hetzner 9.3 € / 26 €; Scaleway L40S 40 € / 113 €.

**Assumptions:**
- 3,000 pictures per game, 9,000 for three; each sum includes 2 h of setup (installing ComfyUI and models, trial run).
- Upscaling: 0.5 s per picture (the upper end of the speed above, mid-range GPU): 0.42 h for 3,000, 1.25 h for 9,000.
- Redrawing: 10 s per picture on a 24 GB card of the 4090 class (SDXL + Tile ControlNet, one 1024² pass) is an own assumption; the anchor is 5.2 s for SDXL at 1024², 20 steps, without ControlNet, measured by AMD on a Radeon AI PRO R9700, not a 7900 XTX. 3,000 pictures = 8.3 h, 9,000 = 25 h; at 30 s: 25 h / 75 h. Weaker cards (L4) take longer by an unknown factor, so their figures are lower bounds.

**Which to rent:**
- Quick and simple: RunPod with the official ComfyUI template and a 4090 (24 GB) or L40S (48 GB); a network volume for models and results.
- In the EU, with a root server: Hetzner GEX45 (ask first whether the setup fee applies to hourly use); second choice Scaleway.

### Third-party services and your data

**Do not upload game art to third-party services.** (The packages of the [ready-made pictures](#ready-made-pictures) are the one deliberate exception: locked, so that they open only with the original.) The pictures are copyrighted game art; whether uploading them to a third party is allowed even for personal use has not been checked. Some services publish or keep what you send (below). Prefer your own GPU; a rented machine runs your own setup, but the pictures still leave your computer.

Services that charge per picture (only if you don't want to run anything yourself; 3,000 / 9,000 pictures):
- [fal.ai SeedVR2](https://fal.ai/models/fal-ai/seedvr/upscale/image): 0.001 $ per megapixel ([pricing](https://fal.ai/pricing)); at 1024 × 1536 output about 4.7 $ / 14 $. Whether input or output megapixels count is not stated.
- fal.ai FLUX 2 Edit: 0.012 $ per "processed" megapixel (not defined), about 38 $ / 113 $ at 1024², up to double if the input counts.
- [Stability API](https://docs.stability.ai/pricing): Fast 0.02 $, Conservative 0.40 $, Creative 0.60 $ per call: 60 $ / 180 $, **1,200 $ / 3,600 $**, 1,800 $ / 5,400 $. Not worth it.
- [Replicate](https://replicate.com/pricing): [clarity-upscaler](https://replicate.com/philz1337x/clarity-upscaler) about 0.013 $ per run (varies), 39 $ / 117 $; own GPU time there 3–4× dearer than at RunPod.
- [Topaz Gigapixel](https://www.topazlabs.com/pricing) (local program, Mac and PC, no Linux mentioned): flat 149 $/year (29 $/month with a yearly term), Pro 499 $/year; fitness for pixel art and batches unverified.
- [Magnific](https://magnific.com/pricing) from 12 €/month (yearly), Scenario Pro 45 $/month with own model training from 10–30 pictures; neither states a price per upscale.

What the providers do with your pictures, as far as read:
- **fal.ai:** generated files stay publicly reachable on its CDN for at least 7 days unless you set an access list ([FAQ](https://fal.ai/docs/model-apis/faq)); how long inputs are kept is not stated.
- **Stability:** may use inputs and outputs for training per its [privacy policy](http://stability.ai/privacypolicy); you can object.
- **Scenario:** inputs stay private but are processed by hosting and model providers.
- **RunPod:** Secure Cloud runs in T3/T4 data centres and hosts may not look at pod data per its terms; Community Cloud is a network of third-party hosts; US company with a GDPR statement for EU regions ([docs](https://docs.runpod.io/references/security-and-compliance)).
- **Hetzner** (Helsinki, Falkenstein), **Scaleway** (Paris, Warsaw), **Verda** (Helsinki company): EU locations per their pages, your own server or instance. Verda's data-centre locations and OVHcloud's seat and locations are not confirmed.
- **Not checked:** Lambda (US company), Nebius, Vast.ai (marketplace of third-party hosts), Replicate, the Topaz API.

### Not verified

- **Speed of FLUX and SeedVR2 on the 7900 XTX with ROCm 7.2:** not measured (SDXL with the Tile ControlNet: the trial run).
- **How much faster a 4090 or L40S is than the 7900 XTX:** not measured.
- **Quality of 4x-PixelPerfectV4, 4x-PBRify-RPLKSRd-V3, SeedVR2 and FLUX on the games' art:** not tried.
- **Runs on the 7900 XTX, without evidence:** FLUX.2 klein, Z-Image, Qwen-Image, SUPIR, DeepBump, Materialize, SpriteIlluminator, RealPLKSR-dysample in spandrel; Colibri's image mode.
- **chaiNNer with PyTorch-ROCm:** only the 2023 maintainer statement; Upscayl and ncnn-vulkan on AMD: only the Vulkan requirement.
- **Tile seams after an AI redraw:** in the trial run the jump at the edges was about the upscalers' (table above), by that number only; no proven method for a redraw, the mosaic is a proposal.
- **Material maps from pixel art:** quality unverified; painted-in light disturbs height maps.
- **LoRA training for image models on AMD:** unverified.
- **Prices not readable or incomplete:** Vast.ai (dynamic), Genesis Cloud (page did not load), Topaz API (no USD price), Magnific and Scenario (no price per upscale), OVHcloud, Lambda and Nebius (locations, billing step), Hetzner (setup fee with hourly billing; deletion after cancellation), RunPod (EU data centres; deletion after "Terminate" except the volume disk), Stability (input limits, alpha support), fal.ai (input or output megapixels; how long inputs are kept).

## Exporting a level's originals

In Play mode, right-click the **LevelLoader** component on **LevelWalk** and choose **Export this level's textures for HD**. That writes the current level's original textures to `originals\RES4\`, with a list of where each is used. The list takes the wall faces, floor, ceiling and overlays, whatever else the built meshes draw (door frames, the leaves' sides) and, in *Strahd*, the floor and ceiling tiles of the picture behind the view.

Level 1 of *Menzoberranzan* (the inn, wall set 0) uses 14 entries:

| Entry | What |
|---|---|
| 10, 11 | inn door, left and right half |
| 15, 16 | plank wall (two variants) |
| 19 | plank wall with a window |
| 30, 31 | bottle shelves behind the bar, left and right half |
| 32, 33 | fireplace, left and right half |
| 43 | dartboard (overlay, with transparency) |
| 44 | bear banner (overlay, with transparency) |
| 45 | framed painting (overlay, with transparency) |
| 995 | ceiling (tile 19) |
| 996 | floor (tile 20) |

## Notes

- **Overridden:**
  - walls, doors, floor and ceiling, and the pictures on all of them (`RES4`)
  - sprites (`RES3`)
  - the sky (`RES8`)
  - all 2D art the interface draws (`RES0`, `RES1`, `RES2`), the play screen included, except fonts unless switched on
- **Floor and ceiling** are drawn in the picture behind the 3D view, as in the original, not on the 3D faces, but where the walls' camera sees them (formats/sintab.md, "Floor and ceiling rows"). An HD tile (`RES4`, 64 × 64 in the original, any size here) covers its half of the picture behind the 3D view; the walls, the pictures on the floor and everything else are drawn over it.
  - **It must repeat:** the tile meets itself on all four sides, so a file whose edges don't match shows a grid.
  - **Place:** the file lies where the camera of the walls sees the floor or the ceiling, exactly as the engine's own pixels without a file do (`FloorPlane`), so the tile stays put under walls and things while the party walks, turns and tilts the view. This differs from the original, whose floor slides (the owner, 24 December 2026).
  - **Shade:** each row takes the original's shade step, blended into the next row's, and the file is darkened as on the walls, from the original tile's palette indices beneath each of its pixels (`ShadedPicture.hlsl`; see "Distance darkens an override" below). So a dark room keeps the grain of its floor and ceiling, also where the party sees in the dark (*Menzoberranzan*), and *Stone Prophet*'s colours of the desert's edge and of foul air show, down to one colour where the fog ends. Like the walls, the tile is taken from the file's palette to the one shown, so it follows the option Brightness.
  - **In the distance** the file is averaged over two texels of the original at most. The original reads single texels there; a mean over more of them would leave one colour. Walking, the floor flickers no more than the original's: the share of pixels that jump back and forth by more than 20 of 255 was the same or lower in every view measured (24 December 2026, with the original's row law, before the floor followed the camera; not measured again). Smaller changes grew a little in three of the nine views, from the finer pixels near the party. With every picture in HD, not the floor alone, five views jumped a little more than the original (*Menzoberranzan* 21: 2.13 % of the pixels against 1.88). Averaged over one texel instead of two, the desert flickered more than the original.
  - **Only the tile:** with the option Floors or Ceiling off, under a sky or where the game shows one colour, the file isn't drawn. A floor of several pictures (*Menzoberranzan*, tiles 0x1A to 0x1D) needs a file for each, else it changes between HD and original as it moves.
- **Character creation (`RES7`):** *Strahd's Possession* and *Stone Prophet* draw overrides of it once the HD folder has any file for `RES0`, `RES1` or `RES2`; cards that turn, fade or slide are drawn from the original meanwhile. *Menzoberranzan*'s creation is made of films, which have no overrides.
- **Not overridable:** what the engine writes itself (the names and hit points of the plain party strip, its log, the game list) uses Unity's font, not game art.
- **Checked:** with a blue-tinted 4× `RES2\6.png` (the AC shield), the character screen differed from the original only inside the two shields: 6,192 pixels at 4×, none elsewhere. The digits on the shield stayed the original font. With a recoloured `RES0\58_0.png`, cursor 0 came from the file and the other cursors stayed original.
- **Checked, the play screen:** in all three games the originals as files, as they are and blown up two, four and eight times, with members at ease, hurt, poisoned and dead, give the original screen again, every pixel and the window of the 3D view (`HdFrameTests`).
- **Checked, the whole screens and pointers** (24 December 2026): the originals at twice their size as files differ from the original screen by 1 of 255 at most, at the steps 0, 2 and 14 of Brightness and under a dimmed list. The finished set is as bright as the original: the mean brightness of character creation, map, spell books, pointers and items differs by 0.8 of 255 at most at the steps 0, 7 and 14.
- **Distance darkens an override as it darkens the original.** The eye darkens walls, the pictures on them and sprites by distance through palette-index steps (formats/sintab.md, "Walls"), in *Stone Prophet* through its colour tables, which also tint (the red haze at the desert's edge, the green of foul air). An override has no palette indices, so the level shader takes the original's beneath it (`ShadedPicture`): it looks at the 3 × 3 original texels around the pixel, weighs them by how near they are and how much their colour is like the pixel's own, and moves the pixel by what the step does to them. Finer detail of the file fades as the palette's own contrast does at that step (`PaletteShade.PictureSteps`), down to nothing at the end of a fog.
  - **Steps:** the same as the original's at that place, lights and wall classes included; textures the original does not darken stay as they are. Where the original alternates two steps from pixel to pixel, an override takes their mean, so no coarse pattern lies over it.
  - **Colours:** the file has those of its palette set; the engine shows them in the palette of the moment, with the brightness option and with the deep red of a party that sees in the dark (*Menzoberranzan*). A pixel moves from the original's colour beneath it in the file's palette to that colour in the shown one at the step, also where nothing is darkened. Files work best in the original's colours; a picture redrawn in quite different ones is moved by what its place in the original is moved by.
  - **Pictures on floor and ceiling** with an override now lie where the original's lie in the eye's view: behind walls and sprites, cut at the horizon, and in *Strahd's Possession* 4 rows higher.
  - **From above** overrides are shown undarkened, as the originals are.
  - Checked by calculation on the pictures of all three games (24 December 2026): against the darkened original enlarged the same way, the mean error was 0 to 3 of 255 (undarkened: 24 to 79; one factor for each picture: up to 49; the ratio of the texel's two colours: up to 42, of their lightness: up to 60; a colour table for the palette: up to 55, with contour lines and wrong hues between similar ramps), without the bright fringes such a ratio leaves at black outlines in *Stone Prophet*'s haze.
  - Checked in Unity (24 December 2026) with the originals at twice their size, in blocks, as files for everything, 31 views of the three games: the 3D view differs from the original's by 0.4 to 7.6 of 255 per pixel, by 0.1 to 2.3 over 4 × 4 pixels, most of it the smoother floor in the distance; also where the party sees in the dark in *Menzoberranzan* (0.8 to 5.8 and 0.3 to 2.2) and at the highest brightness.
- **S's inventory: a band of original pixels.** The inventory screen keeps rows 98–113 across the screen when it opens and puts them back before each item description, the first right after opening and one each time a description runs out (`ScreenLayers.GetBlock`, `PutBlock`, as the original's `gfx_get_block`). The kept rows are original pixels, so with overrides for the inventory's `RES2` pieces that reach those rows (from the top of a column: the portrait box `RES2` 0, an empty member's column `RES2` 2) that band shows coarse original pixels in an otherwise detailed screen from the moment it opens; the description bar covers it while it shows. Without overrides nothing changes.
- **The face check will fail for overridden faces.** It compares rendered walls with the decoded originals (`[CHECK]` at the start of Play).

### What HD pictures cost

Measured with the finished set on 24 December 2026, before the floor followed the walls' camera and before the shadows on the ground; the order of magnitude should still hold (not measured again). Original → HD:

- **Start** (macOS build, one throttled run each, without a window), until the level stands, and the peak of the working memory: *Strahd's Possession* 10 5.4 → 7.5 s and 326 → 662 MB, *Menzoberranzan* 1 2.7 → 2.8 s and 194 → 248 MB, *Stone Prophet* 41 2.4 → 2.7 s and 234 → 403 MB. In play the last two take more memory: their figures, furniture and items read their files only when they are first drawn (`FigureCard.FaceCamera`).
- **In the editor** (1600 × 960, nine levels of the three games): a picture takes up to 1.6 ms longer (2.1 to 4.6 ms without, 2.4 to 4.3 with), loading a level 0 to 0.6 s longer, once 1.2 s, and graphics memory grows by 18 to 173 MB (most in *Stone Prophet* 0, 250 → 423 MB). With every picture at four times its size it was up to 358 MB (*Stone Prophet* 41, 257 → 615 MB). Going round levels again adds nothing. A player build's frame time is not measured.
- **The shade** takes 36 texture reads for each pixel of an override (`ShadedPicture.hlsl`).
- **The 2D screens** are put together by the processor and kept. The whole play screen takes 18 to 55 ms (release build of .NET) or about 0.3 s (editor), at the start and when the palette set or Brightness changes; a changed hit point bar less than 1 ms. A new step of Brightness adds 20 to 50 ms for a whole screen, about 2 ms for all pointers, a dimmed list 0.03 to 0.3 s once.
- **The sky** (release build of .NET): 0.3 ms on average and 1.5 ms at most for a turn, nothing while the party only walks, up to 31 ms for the first picture of a new hour, when the files are darkened anew. If that is felt as a jerk, the work can be spread over several pictures. It holds 16 MB of prepared pictures at most (`HdSky`) and 2 MB for each of its two layers.
