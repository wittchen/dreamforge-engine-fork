# Text (`T`)

`u32 count`, `count` × `u32` offsets, then for each entry `u16 length` and `length` bytes. XOR each byte with `0xDC`.

| Game | Entries |
|---|---|
| S | 1,073 |
| M | 1,185 |
| P | 1,655 |

In M, 1,183 entries decode to plain printable text; the other two weren't examined. Other files and scripts refer to texts by entry number, often relative to a base given in `INIT` or set by a [script](scripts.md).

In S the engine reads the spell names at entry 0x42 + spell number (mage spells 0x00–0x37, priest spells from 0x50; `SpellTables.NameBase`) and the names of the 26 lasting effects at 0x24C + effect bit (`CombatTables.EffectNames`, `InventoryLayout.EffectNames`); both bases are in the game's tables in `Games/Strahd`, so M and P need their own.
