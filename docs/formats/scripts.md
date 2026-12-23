# Dialogue scripts

Scripts are the `RES9` entries without an `"EH"` header: `u16 count`, then `count` × `u16` words, then zero padding. In S the scripts are RES9's last 38 entries; script n is entry `INIT 15 + INIT 17 + n`, the first of them the conversation screen's pictures (`res_base_dialogue`), the second the scripts' offset behind them. Every script of S walks from word 0 to its last word instruction by instruction, ends with opcode 7 (its branches lie behind the main part) and jumps only onto instructions (`dotnet/DreamForge.Tests/Scripts/DialogueTests.cs`).

| | S | M | P |
|---|---|---|---|
| Scripts | 38 | 31 | 48 |
| `RES9` entry of script 0 | 517 | 418 | 566 |
| Script of a talking NPC | type − 0x22; type 0x52: script 0x25 | type − 0x31 | type − 0x31 |
| Opcodes | 0–41 | 2, 3, 5–44 | 2–55 |

In S, types 0x22–0x46 and 0x52 talk, but never 0x3a (the broken mirror; its script 24 is started by nothing), and 0x3b and 0x3c only with quest flag 0x35 or 0x36 set and 0x48 clear (revenloft-re `mon_type_is_talk_target`). Scripts 1, 9, 0x15, 0x17, 0x19, 0x1a and 0x1c are also started by the program (a figure risen again, the possession, three story items, Strahd's return). Opcodes 3, 4, 11, 12 and 28 occur in no script of S; ops 0 and 1 only with n = 0.

Counted in S's data: 36 placed figures of 34 types on 15 levels talk (22 of them present with no plot flag set; none on the quick start's level 0x16). The 38 scripts hold 4,237 instructions in 11,396 words with 1,030 jump targets, and mostly draw: 1,044 × op 16, 476 × op 17, 327 timers (op 15). 17 joins (op 5) in 15 scripts name each of the ten built-in characters; op 22 names 21 types and once `0xFFFF`, never 0x29, so revenloft-re's B510 is never reached; plot flags are set 50 times and tested 45 times, never cleared or toggled; items are given 11 times, taken 17 times (15 of them the coin's pieces, in one script), dropped twice and tested 6 times. INIT 15 is 103 and INIT 17 is 414; `RES9` has 555 entries, and 517–554 are the only ones without `"EH"`.

Operands that name game data count from bases. A text is the operand plus the text base (op 25; every script of S sets it once, within its first three instructions, and starting a conversation does not reset it, DF-E18); an answer slot keeps the bare operand, and op 20 compares its id with the slots'. A picture is `RES9` entry INIT 15 + picture base (op 23) + picture; all 1,245 picture references of S are `EH` type 1 pictures. A speech is sound INIT 16 + speech base (op 39) + speech, a script sound (op 28) INIT 13 + number. The original loads each answer's text into a buffer of 0x100 bytes; every answer text of S fits (the longest line of a figure has 444 characters). S's scripts use texts 239–586 of `T`, all present, with 129 `[plural|singular]` forms in 75 texts. Script 24 has no op 27, and its one line is the empty text 515.

## How a script runs

1. Run from word 0 until opcode 14 (open choices) or 27 (end); an opcode 7 on the way is passed over, opcode 36 ends the conversation.
2. Show up to four choices. The one picked runs from its target until any stop code (7, 14 or 27); opcode 27 in a branch ends only the branch. Then the choices are shown again. A right click leaves the choices. S's conversation reads no key, only the mouse; when the player picks the member who leaves for a joining companion, a right click is passed over.
3. Opcode 21 makes the conversation end after the current branch.
4. Finally, run on from behind the opcode 14 to opcode 27 (the farewells).

Five repeating timers (opcode 15) run while the script waits for a click (the NPC's line, the choices), for the talking animation; each runs its script to a stop code when its period has passed. Jump targets are word positions; `0xFFFF` means none. No operand is checked by the original: an answer slot of 4 or more, a timer of 5 or more, a local flag of 32 or more or a position behind the script would reach beyond its table (none of S's scripts does). Not checked: whether a timer's script reaches op 2, 5 or 14, whose waits would then nest inside the wait the timer runs in.

## Opcodes

| Op | Operands | Meaning | Games |
|---|---|---|---|
| 0 | n, n words | set the texts of choices 0 to n − 1 (the others keep theirs) and the choice count; no text is loaded | S |
| 1 | n, n words | set all choice targets | S |
| 2 | speech, text | NPC speaks. S: speech (`0xFFFF`: none, 0 is a voice), then pairs up to the end test | all |
| 3 | target, choice | change a choice's target | all |
| 4 | text, choice | change a choice's text (P: no operands, does nothing) | S |
| 5 | character | a built-in character joins | all |
| 6 | item | give an item | all |
| 7 | – | end of branch | all |
| 8 | item, target | jump if the party has the item. S: item `0xFFFF` means all fifteen pieces of item 0x75 | all |
| 9, 13 | flag, target | jump if a plot flag is set, not set | all |
| 10, 11, 12 | flag | set, clear, toggle a plot flag | all |
| 14 | – | open the choices | all |
| 15 | timer, target, ticks | repeating timer, target `0xFFFF` = off | all |
| 16 | picture, y, x | draw | all |
| 17 | – | draw the picture field's corners and show what was drawn: the whole screen before the first choices, afterwards the picture field only; inside a call (op 18) wait 4 ticks | all |
| 18 | target | call: run until a branch ends, then return | all |
| 19, 26 | target, id, pairs. S: text, target | add a choice at the first free slot, at the front (the fourth drops out). S: with all four slots used, op 19 reads neither operand (DF-E21) | all |
| 20 | id | remove a choice | all |
| 21 | – | leave after this branch | all |
| 22 | NPC type | the present NPCs of that type leave the level (hit points 0). S: `0xFFFF` sends away type 0x18, which keeps its hit points | all |
| 23, 25, 39 | base | picture, text, speech base | all |
| 24 | target | jump | all |
| 27 | – | end | all |
| 28, 29 | number | sound, music. S: sounds 3 and 0x88 are skipped; music does nothing in conversation 0x1a | all |
| 30, 31, 32 | flag | set, clear, toggle a local flag | all |
| 33, 34 | flag, target | jump if a local flag is set, not set | all |
| 35 | picture, count, y, x | draw one of several at random, from the game's random numbers | all |
| 36 | number | cutscene | all |
| 37, 38 | picture, y, x | draw mirrored (each part flipped left to right); draw clipped to the picture field (rows 8–0xcf, columns 0xc–0x9b), all parts at one place | all |
| 40, 41 | item | take an item, drop an item | all |
| 42 | flag, pairs | party remark, once unless the flag is `0xFFFF`. M: works in the first answer's place, whose pairs it overwrites | M, P |
| 43 | speech, speaker, text | a line on a speech page: speaker below 10 a member, otherwise the portrait of that number | M, P |
| 44 | – | marks "inside a call", so that op 17 waits. M's timers put the mark back after their script | M, P |
| 45 | n, n pictures | pictures this conversation does not draw: ops 16, 35, 37 and 38 pass them over | P |
| 46 | item, slot, target | jump if an item is in a slot | P |
| 47 | item, count, target | jump if the party has exactly that many | P |
| 48, 49 | number | break promise n, do deed n: its flag once, and the count of deeds down or up | P |
| 50 | character | a companion leaves without a word; what it carries falls to the floor | P |
| 51, 52, 53 | target | jump if the count is above 4, if any deed is done, if a promise is broken that no deed made up for | P |
| 54 | number, target | jump if this is the place in the row of conversations (see below) | P |
| 55 | n, n words | preload pictures | P |

### Menzoberranzan's rules

Read from its own program (`menzo-code2`, 0x29b18) and built in `Simulation/Scripts` behind `ConversationRules`; its 31 scripts have the numbers 1–15, 19–26, 30–36 and 50.

- Ops 0, 1 and 4 do nothing and have no operands. Op 2 has a speech and a text, no pairs.
- Ops 19 and 26: an answer whose id is there already is passed over. With four answers op 19 wrote behind the table (DF-E401). Speaker and text are chosen again each time the answers are loaded; the test 0x21 takes a member at random, companions last.
- Op 8: 0x70 stands for 0x70 or 0x71; `0xFFFF` asks for four pieces of item 0xe, `0xFFFE` for two of item 0x13. Op 40: 0xa3 takes 0xa3 to 0xa5, 0x53 takes 0x52, 0x70 takes 0x71 where there is one.
- Op 22: `0xFFFF` turns the figures of type 0x39 into 0x21; 0x4f turns type 0x1d into an enemy; otherwise the figures leave.
- Op 29: volume 0x4b, not in conversation 0x1a. Op 36 plays a scene and the script goes on.
- Op 17 shows the whole screen the first time, then the picture field only.
- Conversations 1, 10, 14, 19–21, 30, 32, 35, 36 and 50 run over the view: lines and remarks on speech pages, no screen, no answers.
- Conversations are held by the figure types 0x31 and up (number = type − 0x31), by a wall picture (0x17), by items (0x21, 0x32) and by the story's events.

### Stone Prophet's rules

Read from its own program (`prophet-code2`, 0x2e1e4) and built in `Games/Prophet/ProphetConversations` and, behind `ScriptForm.StoryOps`, in the shared interpreter. All 48 scripts read whole and end (`StoneProphetConversationTests`). No script uses ops 45, 48 and 54. As Menzoberranzan's, but for:

- **Tests of the speaker.** 0 to 0x18 are the other games'. 0x19 to 0x1c: people 6 to 9. 0x1e to 0x23: fighter, ranger, paladin, mage, cleric, thief. 0x24, 0x25: male, female. 0x26: anyone, and the end of a list (0x21 in the other games). 0x27: companion 0.
- **Anyone** is a member who can act and is no companion, else one who can act; people 9 speaks only an answer, and only when nobody else can (DF-E525).
- Ops 9 and 13 with flag 0x80 ask whether the party understands foreign writing (one helm; the spells follow), not a flag.
- Op 28's sounds have no base; op 29 plays song 0 of group INIT 44 + number. Scripts are counted from INIT 19 alone.
- **The picture field** is as large as the first picture drawn. It is a scroll: op 17 unrolls it the first time, and it rolls up at the end of each conversation.
- Op 35 never draws the same picture twice in a row. The original tested one by lot and drew another (DF-E524).
- **A row of conversations.** Four figures who stand together speak by turns: 7, 0x1d, 7, 0xe, 0x16, 0x1d, 0x16, 0xe, 0x1d, 0x16, 7, without those who are not there. Local flag 15 + place is on in each. After that, and after any other conversation, one that a flag asks for follows (0x2d: 0x1f, 0x33: 0xe). Text base and op 45's list last through the row, all else begins anew. Each shows in its own colours (DF-E523).
- Colours: `COLORS` entry 0x12 + number; 5, 0xb, 0xc and 0x15 have others by night (0x36 to 0x39).
- Conversations 0x24 to 0x2d and 0x31 to 0x3a run over the view. 0x1c has a narrower answer field and is not left by the right button.
- Conversations 3, 4, 0x18 and 0x1e are started by scenes and items, all others by a click on a figure of type 0x31 + number. 0x31 to 0x3a need a party that understands animals.

## Speech, sound and music (S)

Since the sound stage the engine plays them as the original does (roadmap item 45; `DialogueScreen.SayLine`, `Conversation`, `MusicPlayer`). What the original does, read from revenloft-re `src/game/script/dialogue.c`:

- **Speech.** 173 lines (op 2); 171 carry a speech (not `0xFFFF`), 28 of them speech 0; the two without are in scripts 3 and 7. Op 39 is in every script but 24. With sound a line ends at a click or when its speech ends; without sound it waits for the click. Conversations 9 and 0x17 follow speech 2 and speech 0 with a reply speech, 10 and 2 (ported as read, `StrahdConversations.ReplyVoice`; not compared with the running original). A companion who leaves says its farewell text with its speech (`npc_leave_farewell`).
- **Music.** A conversation remembers the music's group, song, volume and tempo, fades it out and puts it back at its end; conversation 0x1c (Strahd's return) does neither, and after conversation 0x14 has changed the level the music is not put back. Op 29 waits for a running fade, then fades its group in at tempo 0x64 and volume 0x37. S has 36 ops 29, one in every script but 24 and 28, with music 26–33.
- **Sounds.** Op 28 occurs in no script of S.

## Who speaks

A choice or remark has up to four (test, text) pairs, ending with the test 0x21 (S, M) or 0x26 (P). The first pair that some able party member satisfies is used, and that member says the line. In S, the pairs belong to the NPC's line instead and test the current speaker: the member who spoke the last choice, also of an earlier conversation (the original never resets it, DF-E17); the first pair that holds wins, else the text after 0x21. Classes count in any class slot. Only one line of S's scripts has tests besides 0x21.

| Test | Meaning |
|---|---|
| 0–5 | alignment: lawful good, neutral good, chaotic good, lawful neutral, true neutral, chaotic neutral |
| 6–17 | ability 17 or more, ability below 10; in the order charisma, strength, intelligence, dexterity, constitution, wisdom |
| 18–24 | human, elf, half-elf, dwarf, gnome, halfling, any of elf/dwarf/gnome/halfling |
| 25–30 | fighter, ranger, paladin, mage, cleric, thief |
| 31, 32 | male, female |
| 33 | anyone, and end of the list |

In P, 25–28 are four more races, 29 is unused, and the rest moves up by five, so "anyone" is 38.

Text can contain `[plural|singular]`. The first form is used unless only one member is able (S: alive, neither dead nor gone).

## Plot flags

256 bits. Story flags come first, and later bits record that a remark has been said: `128 + id` in S and M, `150 + id` in P.

Scripts, the program and (in the format) trigger lists can set flags. Remarks outside conversations, which NPCs are hidden, and similar rules are in the program, not in the data.
