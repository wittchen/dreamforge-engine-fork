# Dialogue scripts

Scripts are the `RES9` entries without an `"EH"` header: `u16 count`, then `count` × `u16` words, then zero padding. In S the scripts are RES9's last 38 entries; script n is entry `INIT 15 + INIT 17 + n`, the first of them the conversation screen's pictures (`res_base_dialogue`), the second the scripts' offset behind them. Every script of S walks from word 0 to its last word instruction by instruction, ends with opcode 7 (its branches lie behind the main part) and jumps only onto instructions (`dotnet/DreamForge.Tests/Scripts/DialogueTests.cs`).

| | S | M | P |
|---|---|---|---|
| Scripts | 38 | 31 | 48 |
| `RES9` entry of script 0 | 517 | 418 | 566 |
| Script of a talking NPC | type − 0x22; type 0x52: script 0x25 | type − 0x31 | type − 0x31 |
| Opcodes | 0–41 | 2, 3, 5–44 | 2–55 |

In S, types 0x22–0x46 and 0x52 talk, but never 0x3a (the broken mirror; its script 24 is started by nothing), and 0x3b and 0x3c only with quest flag 0x35 or 0x36 set and 0x48 clear (revenloft-re `mon_type_is_talk_target`). Scripts 1, 9, 0x15, 0x17, 0x19, 0x1a and 0x1c are also started by the program (a figure risen again, the possession, three story items, Strahd's return). Opcodes 3, 4, 11, 12 and 28 occur in no script of S; ops 0 and 1 only with n = 0.

## How a script runs

1. Run from word 0 until opcode 14 (open choices) or 27 (end); an opcode 7 on the way is passed over, opcode 36 ends the conversation.
2. Show up to four choices. The one picked runs from its target until any stop code (7, 14 or 27); opcode 27 in a branch ends only the branch. Then the choices are shown again. A right click leaves the choices.
3. Opcode 21 makes the conversation end after the current branch.
4. Finally, run on from behind the opcode 14 to opcode 27 (the farewells).

Five repeating timers (opcode 15) run while the script waits for a click (the NPC's line, the choices), for the talking animation; each runs its script to a stop code when its period has passed. Jump targets are word positions; `0xFFFF` means none. No operand is checked by the original: an answer slot of 4 or more, a timer of 5 or more, a local flag of 32 or more or a position behind the script would reach beyond its table (none of S's scripts does).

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
| 42 | flag, pairs | party remark, once unless the flag is `0xFFFF` | M, P |
| 43 | speech, speaker, text | pop-up line | M, P |
| 44 | – | marks "inside a call" *(likely)* | M, P |
| 45 | n, n words | fill a table of pictures | P |
| 46 | item, slot, target | jump if an item is in a slot | P |
| 47 | item, count, target | jump if the party has exactly that many | P |
| 48, 49 | number | set a numbered flag once and lower, raise a counter | P |
| 50 | character | a built-in character leaves | P |
| 51, 52, 53 | target | jump if the counter is above 4, if any of a block of flags is set, on five flag pairs | P |
| 54 | number, target | jump if a variable has that value | P |
| 55 | n, n words | preload pictures | P |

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
