# Cutscenes

## `.DFA` (*Menzoberranzan*, *Stone Prophet*)

FFmpeg decodes this format under the name "Chronomaster DFA".

**Header, 128 bytes:** `"DFIA"`, `u8 0`, `u8 1` (planar), `u16 frames`, `u16 width`, `u16 height`, `u32 milliseconds per frame`, `u32 offset of the first chunk`, zeros.

**Chunk:** `char[4] name`, `u32 size`, `u32 type`, then `size` bytes. Use the type and ignore the name.

Each chunk draws over the previous frame. The frame buffer holds **four planes one after another**, each `width ÷ 4 × height` bytes; plane `p` holds the pixels with `x mod 4 = p`. Words are 16 bits.

| Type | Name | Data |
|---|---|---|
| 0 | EOFR | end of frame |
| 1 | PAL1 | 256 RGB triples, 6 bits per component |
| 2 | COPY | raw bytes |
| 3 | TSW1 | `u32` token count, `u32` start position. Control words of 16 bits, lowest first: 1 = match, 0 = literal word |
| 4 | BDLT | `u16` first line, `u16` lines. Per line: `u8` segments, each `u8` bytes to skip and `s8 n`: `n` literal bytes, or one byte repeated `−n` times |
| 5 | WDLT | `u16` lines. Per line: optional prefix words, then `u16` segments, each `u8` bytes to skip and `s8 n`: `n` literal words, or one word repeated `−n` times |
| 6 | TDLT | `u32` token count. Token: `u8` words to copy, `u8` words to skip **first** |
| 7 | DSW1 | `u16` token count. Control words of eight 2-bit codes, lowest first: lowest bit set = match, 0 = literal word, 2 = skip the following `u16` bytes |
| 8 | BLCK | clear the frame (P only) |

- **Match word:** length is `(top 3 bits + 2)` words, distance back is the low 13 bits, in words. Source and destination can overlap. A distance of 0 leaves the area as it is.
- **WDLT prefixes:** a value of 0xC000 or more skips `0x10000 − value` lines. From 0x8000 to 0xBFFF, its low byte is the last byte of the line.
- TSW1 and DSW1 chunks can end with an unused control word.

The engine reads the format frame by frame (`Formats/DfaFile.cs`). A film holds pictures and colours only: *Menzoberranzan* names music, sounds, voices and captions by film and picture in its program, *Stone Prophet* in the `.ACT` beside the film.

### *Menzoberranzan*'s films

Read from the game's own program (`CODE.2`, December 2026) and played by `MenzoFilms`. The program names 21 films by number, each with a rate of its own; the rate in the file's header does not count. Six of the names have no file: 2, 12 and 20 are scenes in the view, nothing starts 7, 15 and 19. The files lie in the game's folder `CINE`.

| Number | File | Pictures | Rate (a second) | Music (group/song) | What starts it |
|---|---|---|---|---|---|
| 0, 1, 16, 17 | `LOGOS`, `OPEN-A`, `OPEN-B`, `OPEN-C` | 300, 413, 129, 316 | 10, then 6 | 51/0, 35/0, 35/1, 35/2 | the intro, before the title |
| 3 | `CINEM3` | 362 | 6 | 43/0 | the scroll 0x108 read on level 0x23 with one cell in sight |
| 4 | `CINEM4` | 161 | 6 | 38/0 | a trigger on level 0x21 |
| 5 | `CINEM5` | 307 | 6 | 42/0 | a trigger on level 0x0b, with three of item 0x0f and item 0x0a |
| 6 | `CINEM6` (320 × 200, each row twice) | 318 | 9 | 41/0 | touching fixture 0xd3 |
| 8 | `CINEM8` | 324 | 6 | 36/0 | the world map's eighth place, with item 0x13e |
| 9, 13 | `CINEM9`, `CINEM13` | 353, 348 | 6 | 39/0 | a trigger on level 0x2b, by the quest flags 0x42 and 0x43 |
| 10 | `CINEM10` | 114 | 6 | 44/0 | a trigger on level 0x32 |
| 11, 18 | `END-A`, `END-B` | 237, 325 | 6 | 37/1, from picture 0xc6 of the second 37/0 | the end of the game |
| 14 | `DEATH` | 65 | 6 | 47/1 | the defeat |

- **Time:** picture *n* shows when *n* times its film's milliseconds (1000 ÷ rate, whole) are over since the first; a late picture is not left out and does not push the rest. The game's clock runs on during a film, but stands for one that an item in the hand starts.
- **With each picture:** first the music, the sounds and the voice that belong to its number, then a look at the keys, then the picture. Esc ends the film; nothing else does. The last picture gives way at once.
- **Captions** show only for a voice that is not heard (the effects are off): centred on the picture from row 0x140, 540 ticks long or until the next.
- **Colours:** the original sets new colours as soon as it reads them, while the picture before still stands; here they come with their picture (DF-E320).
- **Scenes without a file** (2, 12, 13 and from 20 on, `MenzoScenes`) play in the view: pictures of `RES9` over it, the party led a few steps, figures and doors moved. The trigger operation 11 starts 12, 13, 26 and 29 to 33, an item 2; conversations start 20 to 25.
- **After a film** the music of before comes back (not after 4, 5, 6, 8, 10 and 11), then its effect on the game (`MenzoStory`).
- **The credits** (`MenzoCredits`) belong to the title's menu, not to the ending: 94 strings over the title's picture, two rows a tick, until a key or a click.

### *Menzoberranzan*'s character creation

Read from the game's first program (`CODE.1`, December 2026) and played by `MenzoCreationFlow`. 46 films in the folder `CGEN`, `CGEN00` to `CGEN41` and `CGEN50` to `CGEN53`, all 320 × 400 at six pictures a second. Only `CGEN50` brings colours; all others show in them.

| Films | Page |
|---|---|
| 50, 51, 53, 53, 51, 53, 53, 53, 52 | the introduction |
| 0, then 1 | the sex |
| 2, then 3 | the race |
| 4, then 5 | the class, up to three times |
| 6, then 7 to 12 and 13 to 18 | the alignment: a turn of the inner ring, a turn of the outer one |
| 19, then 20 to 26 (men) or 27 to 33 (women) | the face: the first page comes, then for each of the three pages the page itself and the turn to the next |
| 34, 35, 36 | the way to the scores, which stand on the last picture |
| 37, 38 | the name |
| 39, then 40 | keep or delete |
| 41 | the end |

- **A page's film repeats** until something is chosen, runs on to its last picture and gives way to the next. Words and frames are drawn over each picture. From row 0x140 on stands the panel (`RES7` 1) with what the figure has so far.
- **The voices** are the samples from `RES10` 0xe2 on, each bound to a picture of the films that follow; their captions, entry 39 of the texts, show only when the effects are off.

### *Stone Prophet*'s films

Read from the game's own program (`CODE.2`, December 2026) and played by `ProphetFilms`. All 36 files lie in the game's folder `CINE`; the program names them by 19 numbers and writes the version into the name. The number of the start option `-film` is the file's place in this list, from 0.

| Number | Files (`-film`) | What starts it |
|---|---|---|
| 0 | `LOGOS` (0) | the start, once |
| 0x0f, 1 | `CARD-M1` (27), `OPEN` (1) | a new game with two characters from the cards; with a party from *Strahd's Possession* only 1; 1 also from the title's menu and before the first level of a loaded game that has not been past it |
| 2 | `AWAKE` (2) | scene 0x17 |
| 3 | `SHIP1`, `SHIP2` (3, 4; the second with quest flag 5) | a conversation |
| 4 | `RAYS` (5) | item 0xc7 near figure 0x44 |
| 5 | `SLAB-D`, `SLAB-N` (6, 7; by day and by night) | scene 0x19 |
| 6, 7 | `HISTORY` (8), `FALCON-D` (9) | conversations |
| 8 | `CGEN` (10) | the making of the characters |
| 9 | `TEARS` (11) | item 0xd4 on the last of its eight walls |
| 0x0a | `WATER-D`, `WATER-N` (12, 13; by day, hours 4 to 20, and by night) | a conversation |
| 0x0b | `BATTLE-1` to `-4` (14 to 17) | an exit of level 0x14, then places and a state, see below |
| 0x0c, 0x0d, 0x11 | `FAIL-n` (18 to 21), `WIN-n` (22 to 25), `WIN-nB` (29 to 32) | the state of `ProphetFilmsEnd`; n is the number of members who live |
| 0x0e | `DEATH` (26) | the defeat, before the question about the quick save |
| 0x10, 0x12 | `URCHSPK` (28), `WINCAP1` to `3` (33 to 35) | after 0x0d; pictures without a track that repeat while a line is spoken |

- **Time:** six pictures a second for every film. The events of a picture's track come as soon as the picture before stands, its caption with it; Esc ends the film. The game's clock stands meanwhile.
- **Music** is group 50 + number (the defeat: film 0x0c's), at volume 70; before a film the game's music fades out for 2.5 s, except group 0x3d, and after the film's own has faded out it starts anew (not after 0x0b).
- **Captions:** the original showed only some of film 3's when nothing could be heard; here every line that cannot be heard has its caption (DF-E506).
- **Effects** (`ProphetFilmsRun.Effect`) happen also after Esc. The film leads back to the screen of before, the play screen or a conversation's.
- **Scenes without a file** (from 0x14 on, `ProphetFilmsScenes`): trigger operation 11 starts 0x14 on level 4, 0x18 and 0x19 on level 0x29, 0x1a on 0x1e, 0x1b on 0x14 and 0x1c on 2; conversations start 0x15 and 0x16, an item or the fixture it belongs to 0x17, item 0xa2 also 0x19. 0x18 and 0x1a are conversations.
- **Films 0x0b to 0x0d** (`ProphetFilmsEnd`): an exit of level 0x14 starts the first part of 0x0b, the others follow by place and state; 0x0c and 0x0d end the game. The rule is in the code (DF-E507).
- **The credits** (`ProphetFilmsCredits`) follow 0x0c and 0x0d: 140 strings, two rows every two ticks, darker towards the window's edges, with a voice; the right mouse button or Esc ends them. The title's menu has a shorter list, the first 119 strings once round with song 0x40, which any key or button ends.

## `.ANM` (*Strahd's Possession*)

`u16 frames`, `u16 ticks per frame`. Per frame: `u16` number of commands, each `u16 type`, `u32 size`, data. All words are little-endian. No magic, no version. The engine reads it frame by frame (`Formats/AnmFile.cs`); a command of more than 0x1F400 bytes (320 × 400, the original's buffer), a command whose data end before what it draws or says, or a file that ends inside a frame is a format error.

| Type | Data | What the original's player does (revenloft-re `src/engine/cine/player.c`) |
|---|---|---|
| 0 | palette, 768 bytes, 6 bits per component | shown after the frame's picture |
| 1 | none | clears the 320 × 400 picture to colour 0 and turns the palette black at once |
| 2 | 320 × 400 picture, runs per row | see "Runs" |
| 3 | delta by columns | see "Columns"; the frame is timed |
| 4 | `u16` frames, `u32` offset from the file's start | frames elsewhere in the file; broken in the original and in no film. The engine reads it as a format error (DF-E143) |
| 5 | music: `u16` group in `RES5`, `u16` song | fades the music out, waits for the fade, starts group and song + 1 with a fade |
| 6 | sound: `u16`, counted from INIT entry 9 | queued, played after the picture; 3, 0xF and 0x88 are skipped |
| 7 | caption: `u16` text (0: none), `u16` font | text 0x324 + text in the caption band, rows 320 to 399, until the next type 7; text 0 clears the band to colour 0 at once |
| 8 | 4 × 0x5000 bytes | see "Planes"; the frame is timed |
| 9 | speech: `u16`, the `RES10` entry itself | spoken at once |

Other types (none is in the files) are read and passed over. The words of types 5, 6, 7 and 9 are signed (a song of 0xFFFF plays as song 0), the font is unsigned.

- **Runs (type 2):** 400 rows. Per row, control bytes `c` until 320 pixels stand: `c` below 0x80 is `c + 1` literal bytes; `c` of 0x80 and above is the next byte `0x101 − c` times (0x80: 129). What a row's last run brings past 320 is dropped (the original unpacks the row into a buffer of 177 bytes and overruns it, B120). Every row of the 73 pictures in the files is exactly 320. revenloft-re's C function `cine_decode_rle_frame` (`player.c:94`) reads 0x80 as nothing; the command path never calls it (`player.c:201` calls the assembler routine `cine_unpack_rle_frame`), and revenloft-re's test (`tests/engine/cine/t_cine.c`) checks that dead version, not the one the films use.
- **Columns (type 3):** `u16` groups. Per group the column moves right by a `u16` (the column goes on from the group before, 0 at the start), then `u16` runs. Per run the row moves down by a `u16` (from where the run before ended, 0 at the group's start), then `u16` length and that many colours going down the column. Pixels outside the picture are dropped: the original writes a column of 320 or more into a later row and a run of length 0 loops 2³² times (B121), and goes on past row 399 (DF-E142). The files have none of these. In films 00 to 11 every type 3 is empty (0 groups): a frame that only holds the picture for the timed ticks. Real deltas are only in the prologue (film 12).
- **Planes (type 8):** a 320 × 256 picture plane by plane: byte `k` of plane `p` is pixel `x = ((0xFF0 + k) mod 80) · 4 + p`, `y = (0xFF0 + k) div 80`, so rows 51 to 306; the rest of the picture stays.
- **Timing:** a frame with type 3 or 8 waits 6 ticks (the prologue, film 12: 2), any other frame the header's ticks. The header has 1 in all films but 10 and 11, which have 0. A frame shows what the frames before left: the picture stays from frame to frame.
- **Order in a frame:** the commands in the file's order (speech plays at once, a music change waits for its fade), then the caption band, the picture shown, the queued sound, the palette, the wait, then the check for Esc.
- The player (`FilmPlayer`) runs a frame's commands in file order: a voice (9) plays at once; music (5) fades the old song out and waits for the fade (up to 2.5 s, the frame stands meanwhile), then plays group, song + 1 at tempo and volume 100 with a fade (group 0x15 as 0x30 in film 11); a sound (6) is queued and played with the picture (3, 0xf and 0x88 are left out); a caption (7) is string 0x324 + its index in the command's font, printed centred from row 320 in steps of 16 over the band filled with colour 0, in the glyphs' own colours, every frame until the next command 7.
- A frame stands 6 ticks when it had a command 3 or 8 (the prologue 2), else the header's ticks; films 10 and 11 give 0 in the header, which the fork plays as 1 (DF-E146). The wait counts from the frame's start, a music command's wait included. Esc is peeked once a frame after the wait and ends the whole film; other keys and clicks do nothing.
- **Length of the endings** (issue 36, 22 December 2026): the pace is the original's, and the app keeps it. Worked out from the frames: 772 of film 10's 826 frames and 782 of film 11's 836 stand 6 ticks, the other 54 of each stand 1, so 4,686 and 4,746 ticks. 6 ticks a frame are 3.03 pictures a second. Two music fades of 46 ticks each come on top, one in the film and one after it.

| Film | Film alone | With both fades | Release build 0.2.0 |
|---|---|---|---|
| 10 | 257.4 s | 262.4 s | 262.2 s |
| 11 | 260.7 s | 265.7 s | 265.4 s |

Measured on macOS from the log (the start of the film to the start of the next one), the film in the place of the title's film 0, `-mute -batchmode`, at lowered priority, load average 5 to 12. Every music, voice and sound command came within 0.3 s of its tick, and from the first voice to the end the gap changed by at most 0.13 s. Not measured: with a window, and at the load of 17 at which the film had felt slow; ticks are lost only when a single frame takes longer than 18 ticks (0.99 s, `SimulationHost.MaxTicksPerFrame`). The voice lines leave little room for a faster pace: above about 1.07 times, one line would run into the next.

### Sound in S's films

What the 13 films of S carry, counted with the fork's readers (December 2026) after revenloft-re `src/engine/cine/player.c`. The films (`CINE00.ANM` to `CINE12.ANM`) are only in the CD folder; all 13 read to the end with no byte left over and no command 4.

| Film | Frames | Music (group/song) | Sounds (+ skipped) | Speech | Captions |
|---|---|---|---|---|---|
| 00 | 405 | 1 (23/1) | 1 (+1) | 11 | 12 |
| 01 | 453 | 1 (18/1) | 2 | 8 | 8 |
| 02, 03, 04, 05 (same size) | 128 each | 1 each (19/1) | 0 | 2 each | 2 each |
| 06 | 181 | 1 (19/1) | 2 | 3 | 4 |
| 07 | 551 | 1 (20/1) | 0 | 9 | 16 |
| 08 | 182 | 0 | 1 | 4 | 5 |
| 09 | 112 | 0 | 1 | 1 | 2 |
| 10 | 826 | 2 (21/1, 22/1) | 1 (+4) | 6 | 12 |
| 11 | 836 | 2 (21/1, 22/1) | 1 (+4) | 6 | 12 |
| 12 | 91 | 0 | 0 | 0 | 0 |

- In all: 12 music, 9 played and 9 skipped sound (numbers 3, 0xF, 0x88) and 56 speech events.
- **Sounds:** number + INIT entry 9 gives 7 different `RES6` entries (49, 56, 63, 65, 67, 68, 172), all present.
- **Speech:** 46 different `RES10` entries (0–17, 20–47), all present.
- **Music:** groups 18 to 23, always song 1 (data word + 1); in the ending with no survivors the game turns group 0x15 into 0x30 (48) (revenloft-re `player.c`).
- So a film needs effects, speech and music changes with fades, frame by frame; the engine's player plays them (see the player above and "What starts a film").

### What starts a film (S)

The engine plays a film from its file (`FilmPlayer`) and runs what the film does to the game (`StrahdStory.PlayScene`, `SceneEffect`): the music is remembered and faded out before the film and brought back after it, not after films 2 to 7, which enter a level with its own music. Without the film's file (no CD folder) a placard stands in, where the original ended the program (DF-E147); so too for a file that is no film, not to be read up to its first frame. A film damaged further on ends with the frame before the damage, and the game goes on as after its last frame. After the endings (film 10, or 11 when no member lives), also after Esc, the credits follow (`credits_run`, `StrahdCredits`) and the program ends: the rest of `cine_end` never runs, so the music the film started last plays on into the credits (group 22, song 1 when the film ran to its end; after an early Esc group 21, as 0x30 in film 11, or none), nothing fades, no effect and no redraw follow. Esc in the intro film skips the prologue and the cards, Esc in the prologue the cards (`frontend.c`). From revenloft-re and S's data:

- **Trigger lists:** operation 11 with a film number: film 7 on level 0x0c, 9 on 0x0d, 2 on 0x1f, each run by a floor trigger; the film ends the list ([levels.md](levels.md#trigger-lists)).
- **Conversations:** op 36 in script 16 starts film 6, in script 32 film 1, and ends the conversation.
- **Program:** film 8 after the seed puzzle, film 10 at the end of the game (11 when no member lives), after which the credits run and the program ends; films 0 and 12 at the first title, film 0 again from the title's menu.
- So five film numbers come from the data (1, 2, 6, 7, 9). After a film the original draws the play screen again (`cine_end`), except after films 0 and 12 and after the endings (10, 11), whose credits end the program; after op 36 a second redraw follows at the conversation's end, both with the world stopped. Films 2–7 change the level while a conversation's screen may be open; the order of closing the screen, entering the level and redrawing follows `src/engine/cine/player.c:381-411` and `src/game/script/dialogue.c:923-949` (revenloft-re 10017b3).

## `.ACT` (*Stone Prophet*)

Event track for the `.DFA` of the same name, made of 16-bit signed words: a list of voice or caption numbers to preload, a list of sounds to preload, then one list per frame. Each list ends with −1.

A frame's list has pairs of event and argument: −50 caption, −51 music, −52 sound. Some negative arguments mean stop or fade.

The number of lists matches the number of frames in 30 of the 32 files that have a `.DFA` of the same name (`LOGOS` has more, `CGEN` one less).

The engine reads the format in `Formats/ActTrack.cs`: −51 with −4 fades the music out and with −3 stops it, −50 with −2 takes the caption away. A line or sound that is not in the lists before does nothing. `SHIP.ACT` has no film.
