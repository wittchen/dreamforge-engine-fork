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

## `.ANM` (*Strahd's Possession*)

`u16 frames`, `u16 ticks per frame`. Per frame: `u16` number of chunks, each `u16 type`, `u32 size`, data.

| Type | Data |
|---|---|
| 0 | palette, 768 bytes |
| 1 | none: clear screen and palette |
| 2 | 320 × 400 screen, RLE, each row separately |
| 3 | `u16` columns. Per column: `u16` columns to move right, `u16` runs. Per run: `u16` rows to skip, `u16` length, bytes going down |
| 4 | loop: `u16` count, `u32` offset (never used) |
| 5 | music: `u16` song group in `RES5`, `u16` song (played as song + 1) |
| 6 | sound: `u16`, counted from INIT entry 9; 3, 0xF and 0x88 are skipped |
| 7 | caption: `u16` text or 0, `u16` |
| 8 | 320 × 256 picture as four planes of 0x5000 bytes, starting at byte 0xFF0 of each plane (80 bytes a row) |
| 9 | speech: `u16`, the `RES10` entry itself |

### Sound in S's films

What the 13 films of S carry, counted with the fork's readers (December 2026) after revenloft-re `src/engine/cine/player.c`. The films (`CINE00.ANM` to `CINE12.ANM`) are only in the CD folder; all 13 read to the end with no byte left over and no loop chunk (type 4).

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
- So a film needs effects, speech and music changes with fades, frame by frame. The engine plays none of them yet (see "What starts a film").

### What starts a film (S)

The engine shows a placard for a film and runs what the film does to the game (`StrahdStory.PlayScene`, `SceneEffect`). Of the film's sound only the music's frame plays (the music remembered and faded out before the placard, brought back after it; roadmap item 45); the film's own music, sounds and voices are not played. From revenloft-re and S's data:

- **Trigger lists:** operation 11 with a film number: film 7 on level 0x0c, 9 on 0x0d, 2 on 0x1f, each run by a floor trigger; the film ends the list ([levels.md](levels.md#trigger-lists)).
- **Conversations:** op 36 in script 16 starts film 6, in script 32 film 1, and ends the conversation.
- **Program:** film 8 after the seed puzzle, film 10 at the end of the game.
- So five film numbers come from the data (1, 2, 6, 7, 9). After a film the original draws the play screen again (`cine_end`), except after films 0 and 12; after op 36 a second redraw follows at the conversation's end, both with the world stopped. Films 2–7 change the level while a conversation's screen may be open; the order of closing the screen, entering the level and redrawing follows `src/engine/cine/player.c:381-411` and `src/game/script/dialogue.c:923-949` (revenloft-re 10017b3).

## `.ACT` (*Stone Prophet*)

Event track for the `.DFA` of the same name, made of 16-bit signed words: a list of voice or caption numbers to preload, a list of sounds to preload, then one list per frame. Each list ends with −1.

A frame's list has pairs of event and argument: −50 caption, −51 music, −52 sound. Some negative arguments mean stop or fade.

The number of lists matches the number of frames in 30 of the 32 files that have a `.DFA` of the same name.
