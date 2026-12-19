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

What **S** has: 266 effects in `RES6`, 265 of version 1.10 with blocks 1 and 0 only (8-bit unsigned mono at 11,111 Hz, 10,989 Hz in six files, 11,025 Hz in one), and effect 64, which holds a block 9 only and so stays silent in the original. 219 speech entries in `RES10` (only in the CD folder), each one block 1 at 11,111 Hz and a terminator.
