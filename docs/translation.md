# The games' own texts in German

*Menzoberranzan* and *Stone Prophet* came out in English only. A player who has a German text file beside the game's folder sees their own texts in German: conversations, remarks, documents, film texts, and the names of items, figures, spells and maps. *Strahd's Possession* has a German edition of its own and doesn't use this ([data-setup.md](data-setup.md)). What the engine adds itself, the words in the pictures, and what runs otherwise in German (a line waits for the reader, captions always show) are in the code ([architecture.md](architecture.md), "The games in German").

The file holds a translation of the game's texts, so it is kept like the game's files: it lies outside this repository, and nothing of it, no sentence and no screenshot of one, goes into the code, the tests or these pages.

## The file

`texte.txt` lies in the folder named after the game's installed folder with `_de` (`/games/Menzoberranzan` -> `/games/Menzoberranzan_de`). It is read when a game starts and the program's language is German (`SimulationHost.Begin`, `Formats/GameTranslation`). UTF-8, one text per line, parted by tabs:

```
DreamForge texts 1 de menzo 2
T	12	5f0c91ab	Eine Lampe glüht.
OBJECTS	3	07d2e6c4	Messinglampe
```

- Line 1: the format's number, the language, the game's key, the number of lines that follow. The file ends with a line's end.
- Column 1, the source: `T` (the game's strings), `OBJECTS` (item names), `NPCS` (figure names), or `SHORT`, the short form of a string of `T` for the places that cut a long name off (the spell panel and the spell book).
- Column 2: the entry's number in that file.
- Column 3: the first eight hex digits of the SHA-256 of the original text's bytes. No original text is in the file.
- Column 4: the German text. `\n` is the code 1 (a line's end), `\t` the tab; both are in a few texts only. Empty: the text stays as in the original on purpose (a proper name, the credits), and isn't counted as missing.

| What | What happens |
|---|---|
| no file, or the program is in English | the game is as it always was |
| a text isn't in the file, or its checksum is another one (another edition of the game) | this text alone stays English; the log says how many, in one line |
| the file is broken: another game's, cut off, a number twice, a line that isn't one | all stays English, one line in the log |

Saves hold no text of the game, so a save goes from one language to the other. The engine knows the companions by their proper names, which come from the save and not from the figures' names: they are not in the file.

## The tool

`tools/game_text` makes the file, in three steps (build and call: [tools/README.md](../tools/README.md#german-texts)). All it writes lies in the `_de` folder; its sheets are in the folder `arbeit` there. The game's files are only read.

1. **`read`** lays the texts out. `begriffe.txt` has every name once, as `<points>/<most points> | ENGLISH = `, and the words and names the conversations use often. Where a name stands the same in *Strahd's Possession* and the player has its German edition, the German one is filled in, marked `# S`. The `blatt-NN.txt` have all else, by conversation, those of a figure together, at most about 15,000 characters each. `read` again writes only what is missing, and those sheets anew in which nothing has been filled in and only the terms changed; so fill in the names first, then call `read` again. A name can also be given by its number, in `nummern.txt` beside the list: `OBJECTS | 3 | Messinglampe`, for a spell `T | <number> | <name> | <short form>`. All three steps read it, it goes before `begriffe.txt`, and `check` refuses a name given twice.
2. **`check`** looks at all of it, or at the sheets named, and writes `pruefung.txt`: mistakes, what is missing, and what is worth a look.
3. **`build`** checks all and writes what is right to `texte.txt`. A conversation goes in as a whole or stays English as a whole, so no talk changes its language halfway.

A block of a sheet, with a made-up text:

```
[T 812]
spricht: INNKEEPER
nach: 810, 811
dann: 813
grenze: Sprechfeld, höchstens 16 Zeilen zu 134 Punkten (englisch 2), grob 380 Zeichen
begriffe: BRASS LAMP = Messinglampe
en: "The brass lamp is mine. You may borrow it."
de:
hinweis:
```

Only `de:` and `hinweis:` (a remark for the one who reads it after; it shows under what is worth a look) are read back.

## What is checked

- **Room.** Each text is measured in every place it stands in, with the game's fonts and the engine's own word wrap (`TextWrap`), against that place's layout; where the original itself takes more, as much as the original. A document of *Stone Prophet* may have as many lines as fit at the closest step the engine sets them in (`DocumentPage.ClosestStep`). Lines for what is wrapped, points for what is one line. The answers a player chooses from share one field: they are added up, behind a name of eight wide letters.
- **`[several|one]`**: the game takes the first form while several of the party are alive, else the second. It does so in answers and in what a member or a stranger says in the stone bubble, not in the speech of a conversation's figure; there a bracket would show. Both forms are measured.
- **Line ends** (`\n`): as many as in the original.
- **Letters the font lacks.** Some fonts have no digits, brackets or quotation marks.
- **Terms**: a sheet's text that doesn't use the list's German word is listed, not refused, as German inflects.

While a font has no umlaut, the check takes the letter under it for its width; as soon as the engine gives the fonts umlauts, their own widths count, with nothing to change here (`Place.Shown`).

What the check can't see: whether a sentence is right, whether the figure's manner fits, and how a page looks. The bubble's limit is the end of the screen; a text should stay near the original's length.

## Later

A package a player can load, locked with the original's own entries like the HD pictures ([hd-textures.md](hd-textures.md#package-format)), can hold `texte.txt` as it is. It isn't built.
