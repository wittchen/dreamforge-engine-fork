# Text (`T`)

`u32 count`, `count` × `u32` offsets, then for each entry `u16 length` and `length` bytes. XOR each byte with `0xDC`.

| Game | Entries |
|---|---|
| S | 1,073 |
| M | 1,185 |
| P | 1,655 |

S's German edition has 1,103 entries: the numbers are the English edition's up to the credits (from 0x371), which have 30 lines more.

Characters are bytes of code page 437, and the engine keeps each byte as the character of the same number. The German texts use Ä 0x8E, Ö 0x99, Ü 0x9A, ä 0x84, ö 0x94, ü 0x81 and ß 0xE1; which picture of a font shows them: [images.md](images.md#fonts-type-2).

In M, 1,183 entries decode to plain printable text; the other two weren't examined. Other files and scripts refer to texts by entry number, often relative to a base given in `INIT` or set by a [script](scripts.md).

In S the engine reads the spell names at entry 0x42 + spell number (mage spells 0x00–0x37, priest spells from 0x50; `SpellTables.NameBase`) and the names of the 26 lasting effects at 0x24C + effect bit (`CombatTables.EffectNames`, `InventoryLayout.EffectNames`); both bases are in the game's tables in `Games/Strahd`. M and P have their own: the spell names from 0x45 (`MenzoSpells`) and 0x47 (`ProphetSpells`), the names of their 58 effects from the base of the inventory's strings (`MenzoInventoryLayout.PlayText`, `ProphetInventoryLayout.PlayText`).
