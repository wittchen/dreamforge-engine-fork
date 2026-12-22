# Sound (`RES5`, `RES6`, `RES10`)

Same in all three games as far as known; checked on **S**. Each sound is an `"EH"` entry ([resources.md](resources.md)) with header length 0, followed by `u32 length` and `length` bytes of the file below. Type 3 holds XMIDI music (`RES5`), type 4 a Creative Voice File (`RES6` effects, `RES10` speech).

## Creative Voice File (type 4)

The game's effects and speech are Creative Voice Files as Creative's tools wrote them. The game copies one into its buffer and hands it to the digital driver of the Audio Interface Library, which plays it block by block (revenloft-re `src/platform/audio/pfa_voc.c`, after AIL 2's `DMASOUND.ASM`).

| Offset | Content |
|---|---|
| 0x00 | `"Creative Voice File"` and 0x1A, 20 bytes |
| 0x14 | `u16` offset of the first block (26 in every file of **S**) |
| 0x16 | `u16` version (0x010A for 1.10, 0x0114 for 1.20) |
| 0x18 | `u16` check value: `~version + 0x1234` |
| ... | blocks, each `u8 type`, `u24 length`, then `length` bytes |

| Type | Block |
|---|---|
| 0 | terminator: only the type byte, no length |
| 1 | voice data: `u8` time constant `tc`, `u8` packing (0 = 8-bit unsigned PCM), then the samples. Rate = 1,000,000 / (256 − `tc`) Hz |
| 2 | more voice data at the rate of the last block 1 |
| 3 | silence: `u16` samples − 1, `u8` time constant |
| 4 | marker: `u16` number; the driver stops here |
| 5 | text; skipped |
| 6 | repeat start: `u16` count; the blocks up to type 7 play count + 1 times (0xFFFF: for ever) |
| 7 | repeat end |
| 8 | extended: `u16` time constant (its high byte is used), `u8` packing, `u8` mode (1 = stereo) for the next block 1 |
| 9 | voice data of version 1.20: `u32` rate, `u8` bits, `u8` channels, `u16` format, 4 reserved bytes, then the samples. The game's drivers skip it |

What **S** has: 266 effects in `RES6`, 265 of version 1.10 with blocks 1 and 0 only (8-bit unsigned mono at 11,111 Hz, 10,989 Hz in six files), and effect 64, which holds a block 9 only (11,025 Hz) and so stays silent in the original. 219 speech entries in `RES10` (only in the CD folder), each one block 1 at 11,111 Hz and a terminator.

## XMIDI (type 3)

The music is Extended MIDI as the Audio Interface Library (AIL 2) plays it: one entry of `RES5` is a song group, an IFF file with big-endian chunk lengths. The game copies a group into its sequence buffer and registers a song with the music driver when it is first started, installing its timbres then; DreamForge registers all songs of a group when it loads it. Read by `Formats/XmidiFile.cs` after revenloft-re `src/platform/audio/pfa_parse.c`, which walks the file as AIL's `find_seq` and `register_seq` do; played by `Audio/Music/XmidiSequencer.cs` and `Audio/Music/FmDriver.cs`.

| Chunk | Content |
|---|---|
| `FORM` `XDIR` | optional; its `INFO` chunk holds the `u16` number of songs; the driver does not read it |
| `CAT ` `XMID` | one `FORM XMID` per song; a file may also be a single `FORM XMID`, which is song 0 only |
| `FORM` `XMID` | the chunks of one song: `TIMB` and `RBRN` (both optional), `EVNT` last |
| `TIMB` | `u16` count, then count pairs of `u8` patch, `u8` bank: the timbres the song plays |
| `RBRN` | `u16` count, then count records of `u16` marker, `u32` offset into `EVNT`: branch points |
| `EVNT` | the events |

No IFF pad byte is skipped, as AIL skips none. A song is counted as AIL's `find_seq` counts it: the first `CAT` or `FORM` of type `XMID`, then the `FORM XMID`s inside it.

Events in `EVNT`, read one interval at a time (the driver's clock runs 120 intervals per second at tempo 100 %):

| Byte | Event |
|---|---|
| 0x00..0x7F | a delay: the song waits max(byte, 1) intervals; delay bytes in a row add up |
| 0x8n, 0x9n | note on: key, velocity, then the note's duration in intervals as a variable-length number (7 bits per byte, high bit = more); the driver turns the note off itself. 0x8n is played as 0x9n |
| 0xAn | polyphonic pressure: key, value |
| 0xBn | controller: number, value (below) |
| 0xCn | program change: program |
| 0xDn | channel pressure: value |
| 0xEn | pitch wheel: low 7 bits, high 7 bits (centre 0x2000) |
| 0xF0, 0xF7 | system exclusive: variable-length size, then the bytes; skipped (the driver skips 0xF1..0xFE the same way) |
| 0xFF | meta: type, variable-length size, data. 0x2F ends the song; 0x51 (tempo) and 0x58 (time signature) only feed AIL's beat and bar count, not the speed |

Controllers XMIDI gives a meaning: 116 starts a loop (value = count, 0 = for ever) and 117 ends it (a value below 64 is a "break" and is ignored), in four levels; 110 to 112 lock and protect channels and voices, 113 protects the channel's timbre, 114 selects the timbre bank, 115 is an indirect prefix, 118 resets the beat and bar count, 119 calls the program back, 120 is a sequence index. The FM driver acts on modulation (1), volume (7), pan (10), expression (11), sustain (64), 112 to 114, reset all (121) and all notes off (123), and ignores every other controller.

A song's length: the driver runs a song's first events at its first service and its delays one interval each, so a song without a loop plays the sum of its delay bytes (each max(byte, 1)) up to the meta event 0x2F, then one service, at 120 intervals a second; the tempo starts at 100 % (the start rewinds it) and divides that time by tempo / 100. The driver then marks the song DONE, and the game's fade out and wait for a fade only forget it (revenloft-re `music.c`, `snd_music_fade_out`, `snd_music_wait_fade`). A song with a loop (116) has no such length. `XmidiFile.Intervals` counts it for the simulation, which plays no sequence (architecture.md, "Music of another game").

What **S** has: 98 groups in `RES5`, all `FORM XDIR` + `CAT XMID` with two or three songs. INIT's `u16` at byte 16 (49) splits them: groups 0 to 48 are the FM songs (Ad Lib, Sound Blaster), 49 to 97 the same songs for the MT-32 and General MIDI (music devices 3 and 4 add 49). Song 0 of every group holds no note: the game plays it to stop the music (revenloft-re `snd_music_stop`). The FM songs use the controllers 1, 7, 10, 11, 64, 116 and 117 (every loop endless; 70 of the 75 songs from 1 up loop, song 1 of the groups 16, 17, 25, 30 and 44 ends by itself, after about 5.5, 9.0, 21.4, 287.6 and 38.7 s) and also 65, 91, 93, 94, which the FM driver ignores; none of 110 to 115, 118 to 120 and no branch point (`RBRN`). Every FM song plays only 2-operator timbres from `SAMPLE.AD`, none missing.

## The timbre library `SAMPLE.AD`

The timbres of the FM music (Ad Lib and Sound Blaster) are not in `RES5` but in the file `SAMPLE.AD`, a Global Timbre Library of AIL. The game loads it once; after registering a song it asks the driver for each timbre of the song's `TIMB` that the driver's cache lacks, looks it up here and hands it over (revenloft-re `src/engine/audio/music.c`, `snd_music_load_song` and `snd_music_find_timbre`). Read by `Formats/TimbreLibrary.cs` after revenloft-re `pfa_parse.c` (`pfa_gtl_*`).

| Offset | Content |
|---|---|
| 0 | directory: 6-byte entries `u8` patch, `u8` bank, `u32` offset of the timbre from the start of the file (little-endian) |
| ... | ended by an entry whose bank is 0xFF (the end mark needs only its first two bytes) |
| timbre | `u16` size, then the timbre: 14 bytes in all for a 2-operator timbre (the .AD / .BNK layout below), 25 for a 4-operator one (OPL3 only) |

The first matching entry wins. The game's lookup compares patch and bank as signed bytes, so an entry with a patch or bank from 128 to 254 is never found by the original; **S** has none.

A 2-operator timbre (offsets from the start of the timbre, bytes 0 and 1 being the size word; register names of the OPL2):

| Byte | Content |
|---|---|
| 2 | transpose (signed semitones); on the rhythm channel (MIDI channel 10, bank 127, patch = key) the key the timbre sounds at |
| 3, 9 | modulator, carrier: register 0x20 (tremolo, vibrato, sustain, key scaling, multiplier) |
| 4, 10 | modulator, carrier: register 0x40 (key scale level, total level) |
| 5, 11 | modulator, carrier: register 0x60 (attack, decay) |
| 6, 12 | modulator, carrier: register 0x80 (sustain level, release) |
| 7, 13 | modulator, carrier: wave select (register 0xE0) |
| 8 | register 0xC0: feedback (bits 1 to 3) and connection (bit 0: 1 = additive, both operators scaled by the volume) |

A 4-operator timbre adds bytes 14 to 24 for the second operator pair: 14 to 18 as 3 to 7 and 20 to 24 as 9 to 13 (byte 19 is not read); bit 7 of byte 8 is its second connection bit.

What **S** has: 233 timbres, all different, all 14 bytes: bank 0 128 times, bank 1 52 times, bank 127 (rhythm) 53 times; the same file in the install and CD folders.

## The sound setup file `SOUND.CFG` (S)

The game's setup (`SOUND.BAT`, `SINSTALL.EXE`) writes the chosen devices into `SOUND.CFG` in the game's folder. The game reads exactly 59 (0x3B) bytes of it once at start and hands the block on from `CODE.1` to `CODE.2`, so a change takes effect only after a restart (revenloft-re `src/engine/core/sys.c` `sys_init`, `include/records.h` `struct game_config`). Words are little-endian `u16`; a shorter file leaves the rest of the block 0.

| Offset | Content | Read by the game |
|---|---|---|
| 0x00 | music: port, IRQ, DMA, DRQ (`u16` each, −1 for none) | yes |
| 0x08 | the music device's setup code: 0x71 turns all sound off (music and effects), 0x79 writes the mixer at the effects' port; other codes only matter to the setup | compared |
| 0x0A | effects: port, IRQ, DMA, DRQ | yes |
| 0x12 | the effects device's setup code | no |
| 0x14 | effects driver present (non-zero) | yes |
| 0x16 | the music driver's file name, 14 bytes, zero-padded | yes |
| 0x24 | the effects driver's file name, 14 bytes, zero-padded | yes |
| 0x32 | music mode: 0 no timbre library; 1 or 2 FM (song groups 0 to 48 with `SAMPLE.AD`); 3 General MIDI (groups + 49, volume 90 %, no timbre library); 4 MT-32 (groups + 49) | yes (`music.c`) |
| 0x34 to 0x3A | setup fields *(likely: 0x36 and 0x38 the setup's list entries for the effects and the music)* | no |

- A music driver that fails (file missing, wrong driver type, card not found) makes `snd_music_init` return quietly: no music, while the effects and the game go on. `GAME.OPT` can still switch the music off on its own.
- `SINSTALL.EXE` holds a table of ready-made 59-byte templates from file offset 0x5961C, one every 0x3B bytes (36 places, some empty). For two cards it takes the music half of one template and the effects half of another *(likely: the install below is built that way)*. The install read on 20.12.2026 combines "MT-32 only" (port 0x330, IRQ 2, code 0x78, `a32mt32.dll`, mode 4) with a Sound Blaster Pro for the effects (0x220, IRQ 7, DMA 1, code 0x7A, `a32sbpdg.dll`).
- To hear the FM songs the fork plays, take the music half of the template "Ad Lib alone" (offset 0x5991B): port 0x388, IRQ, DMA and DRQ −1, code 0x68, `a32adlib.dll`, mode 1, and keep the effects half. The Ad Lib driver shares no IRQ or DMA with the effects driver, and the setup never pairs `a32sbfm.dll` with `a32sbpdg.dll` (only with `a32sbdg.dll`). The comparison in DOSBox on 21.12.2026 ran this way, with the file put back afterwards (roadmap item 45): the original played its music and effects.
- Which setup code names which card is not read; that would need the setup disassembled. For the game only 0x71 and 0x79 count.

## Another game (M, P)

What is known of *Menzoberranzan* and *Stone Prophet*, and what is left to check.

- **Bare samples instead of Creative Voice Files.** The type 4 entries of **M**'s and **P**'s `RES6` and `RES10` hold the 8-bit unsigned samples alone after the `u32 length`, without header and blocks. Both play them with the time constant 0xA6, 1,000,000 / (256 − 166) = 11,111 Hz (**M** `CODE.2` 0x3fcac, 0x3f9b0; **P** `CODE.2` 0x4b110, 0x4ae10). The engine wraps them in one voice block (`VocFile.SoundData`) and plays them as **S**'s.
- **Song 0 can be music.** In **M** 24 of 104 groups have their only or first piece as song 0, among them the films' groups; in **P** every group has. A silent song 0 has no `TIMB` chunk (all 98 of **S**, 80 of **M**). **M** stops its music by halting the song (0x40f74) and never runs song 0 for it, so the engine runs the silent song only where it is silent.
- **XMIDI and the timbre library** are formats of the Audio Interface Library, and their readers and the driver model name no game. **M** brings a `SAMPLE.AD` of 233 timbres; its groups 0x00 to 0x33 are for FM, 0x34 to 0x67 the same for the MT-32. Whether **P** does the same is not checked; nor whether their banks hold a patch or bank from 128 to 254, which the original's signed lookup never finds (above).
- **Fade times** are milliseconds on every game that uses AIL 2: the driver's ramp counts 100 µs units, 83 per 120 Hz service (revenloft-re `src/platform/audio/pfa_seq.c`, `pfa.h`); revenloft-re's comments in `music.c` that call them driver ticks are inexact. S passes 2500 (0x9C4) everywhere.
- **The OPL chip** is the same for every game whose music an AIL FM driver writes to it; assumed, not checked, that M and P use AIL 2 FM drivers, so they would need only their song groups and their timbre library.
- **`SOUND.CFG`.** Whether M and P read the same 59-byte block (their drivers are AIL/32 too, assumed) and pick FM or MT-32 songs by the same mode word is not checked.
