<img src="tools/release_icon.svg" width="96" align="right" alt="">

# DreamForge engine

Three role-playing games by DreamForge from the nineties, playable again on today's computers: an open-source reimplementation of their engine in Unity 6, with sharper pictures and mouse look if you want them, and the original's own look and rules if you don't.

![The game list with the three games](docs/images/game-list.png)

**You need your own copy of the games.** This repository and the program hold no game files, sound, text or level data; the engine reads the files of your own installation. The only pictures of the games here are the screenshots on this page. The optional HD pictures and German texts are downloads of their own and open only beside your copy of the game ([pictures](docs/hd-textures.md#ready-made-pictures), [texts](docs/translation.md#the-package)).

**[Download the latest version](https://github.com/wittchen/dreamforge-engine-fork/releases/latest)** · [Install](#install) · [The games](#the-games) · [Controls](#controls) · [HD pictures](#hd-pictures) · [For developers](#for-developers)

## The games

All three run from the title to the ending, with fights, conversations, spells, rest, automap, saving and loading, films, music, sounds and voices.

In the tests each story runs from a new game to an ending. Save often all the same, and expect a slip here and there. What is built, item by item: [docs/roadmap.md](docs/roadmap.md).

All pictures below are taken in the engine with [HD pictures](#hd-pictures).

**Ravenloft: Strahd's Possession** (1994)

<p>
<img src="docs/images/strahd-play.png" width="32%" alt="Strahd's Possession: a tavern in the original's play screen">
<img src="docs/images/strahd-village.png" width="32%" alt="Strahd's Possession: a village in the whole window">
<img src="docs/images/strahd-spellbook.png" width="32%" alt="Strahd's Possession: a mage's spell book">
</p>

**Menzoberranzan** (1994)

<p>
<img src="docs/images/menzoberranzan-play.png" width="32%" alt="Menzoberranzan: the village in the original's play screen">
<img src="docs/images/menzoberranzan-tavern.png" width="32%" alt="Menzoberranzan: inside a tavern">
<img src="docs/images/menzoberranzan-foe.png" width="32%" alt="Menzoberranzan: an attacker at night">
</p>

**Ravenloft: Stone Prophet** (1995): a new game can start with the party of your own save of *Strahd's Possession* made here.

<p>
<img src="docs/images/stone-prophet-play.png" width="32%" alt="Stone Prophet: a chamber in the original's play screen">
<img src="docs/images/stone-prophet-desert.png" width="32%" alt="Stone Prophet: a well in the desert">
<img src="docs/images/stone-prophet-tent.png" width="32%" alt="Stone Prophet: a tent">
</p>

## Install

| System | File | Good to know |
|---|---|---|
| **Windows 10 or 11** | `DreamForge-win-Setup.exe` | Installs for your user. It isn't signed, so Edge and Windows warn: *More info*, then *Run anyway*. Smart App Control blocks it while switched on. |
| **macOS 12 or later** | `DreamForge-osx-Setup.pkg` | Choose *Install for me only*, then no update needs a password. It isn't notarized by Apple: allow it with *Open Anyway* in *System Settings > Privacy & Security*. |
| **Linux** | `DreamForge.AppImage` from [v0.1.1](https://github.com/wittchen/dreamforge-engine-fork/releases/tag/v0.1.1) | Make it executable. The versions after it have no Linux package. |

1. Start **DreamForge**. The game list looks for the games in Steam; **Set up** unpacks what it needs ([how it works](docs/first-time-setup.md)).
2. A copy from elsewhere, such as GOG, or a Mac, where the Steam client presumably doesn't install these Windows games: **Choose folder** and pick the game's folder. GOG's games hold the same files as Steam's ([compared](docs/data-setup.md#steam-and-gog)).
3. **Play**. **English | Deutsch** in the settings is the language of DreamForge itself, and of *Strahd's Possession* when your copy has its German edition, as the one from Steam does. The screens and messages of the other two games are in German as well; their stories, conversations, items and spells are a package of their own, which **Deutsche Texte laden** on the game's tile loads while the switch is on *Deutsch*; without it they are English. It is an unofficial translation, free and not for commercial use, and opens only beside your own copy of the original ([details](docs/translation.md#the-package)).

At every start DreamForge looks for a new version and updates itself on a click; saves and settings stay. More on the warnings, updates and what goes over the network: [docs/distribution.md](docs/distribution.md).

## Controls

The games play with the original's mouse and keyboard. These are the keys until you change them (**Esc**, *Options*, *Controls*, *Keys*):

| Key | What it does |
|---|---|
| **W A S D** or arrows | walk and step sideways; two together walk at a slant |
| **7** and **9** on the number pad | turn; for a keyboard without one, *Turn left* and *Turn right* take any free key |
| **Esc** | the menu: rest, pray, memorize spells, map, save, load, options, quit; on the game's own screens, back. Always Esc |
| **B** | pause, and on again |
| **Q**, **Shift + R** | quick save, quick load |
| **T** | the time of day |
| **C**, **1** to **4** | the inventory of the first member, or of member 1 to 4 |
| **Del** | in the inventory, drops what you hold |
| **F1** to **F4** | gives what you hold to member 1 to 4 (*Stone Prophet*) |
| **Space** | the mouse walks and turns, as in the original; again, and it is free |
| **M** | mouse look on or off (off by default; the game list has the same switch) |
| **O** | original mode on or off, at any time in play (off by default; the game list has the same switch) |
| **H** | the original's frame away, the view in the whole window with a party strip |
| **P** | the party strip away or back |

An action can have two keys, and the keys hold for all three games. If a key is another action's already, the page says so and offers to swap the two. Esc, Enter, Backspace, Shift, Cmd and what the number pad does stay as they are. On another keyboard layout the page shows the letters of that keyboard.

Unless Space has captured it, the pointer is free. With **mouse look** on, the right button looks around as well:

| Input | What it does |
|---|---|
| right button **held** | the mouse turns and tilts the view; let go, and the pointer is back where it was |
| right button, a short click | puts down what you hold (low in the view) or throws it |
| left button | takes and uses what the pointer is at, or just beside it |
| **X** | the next hand |

Over something you can take or use, the pointer is a hand; over someone you can talk to, a speech bubble.

**Original mode** plays and looks as the games did in 1994 and 1995: their walking with its slow start and long run-out, one key at a time, the pace of their fights, their pointer, floor, ceiling and pictures, things as high above the floor as they were drawn, the games' own menus and load screens instead of the one on Esc, and no mouse look, HD pictures or smooth camera. Of the menu's settings below only the frame rate still counts there. Switched off, all of it is back as you had it. Bugs of the originals that DreamForge fixes stay fixed, but for seven that are there as in 1994 and 1995: in *Strahd's Possession* arrows do no damage, the magic of a weapon adds none, and a Living Wall can walk off in step movement; in *Menzoberranzan* the jump potions do not come back to their cave, sling stones do no damage, and things that stand close behind one another in a passage can stop the party; and in *Menzoberranzan* and *Stone Prophet* crossbow bolts do no damage, and step movement ends at a thing that fills a passage.

- **The menu** is the same in all three games; the clock stands while it is open. Mouse look, original mode and the language switch there too. Each save shows a picture, its name and its date; one made before 0.7.0, or in the original, has no picture. The same page loads a game from the title, and after a defeat in *Stone Prophet*.
- **Options** in the menu are on four tabs. Changes hold at once. Beside the games' own options stand these, which hold for all three games:
  - *Picture:* **HD pictures** on or off, **Smooth camera** (the camera glides instead of moving in steps; the game list has the same switch; off by default), **Frame rate** (30, 60 or the display's; 60 by default) and **Display size**, the size of the menu and of the party strip without the frame (75 to 120 %).
  - *Controls:* **Mouse sensitivity** for mouse look (25 to 300 %) and **Keys**, the page where every key can be changed.
  - *Game:* **Walking pace** (50 to 150 %, not in step movement); **Enemies**, who can walk and strike slower or much slower while your own blows stay as fast; **Pause on sight**, which stops the game when an enemy comes into view (the pause key, **B**, goes on); and **Autosave**. Slower enemies and the pause are off until you choose them.
- **Autosave** is on by default: the game saves by itself in every new area and every 10 minutes of play, into three slots of its own by turns, and never over your own saves. While enemies are near it waits.
- **Quit** in a game goes back to the game list; what you haven't saved is lost. Close the list's window to end the program.
- **Saves folder** in the list opens the folder of the saves and settings.
- **What's new** in the list shows what each release brought; it opens by itself once after an update.
- From the command line, `-game strahd` (or `menzo`, `prophet`) skips the list. *Menzoberranzan* and *Stone Prophet* also take `-film` ([numbers](docs/formats/cutscenes.md)).

## HD pictures

The original on the left, HD on the right:

<p>
<img src="docs/images/strahd-compare-original.png" width="49%" alt="Strahd's Possession with the original's pictures">
<img src="docs/images/strahd-compare-hd.png" width="49%" alt="Strahd's Possession with HD pictures">
</p>

<p>
<img src="docs/images/menzoberranzan-compare-original.png" width="49%" alt="Menzoberranzan with the original's pictures">
<img src="docs/images/menzoberranzan-compare-hd.png" width="49%" alt="Menzoberranzan with HD pictures">
</p>

<p>
<img src="docs/images/stone-prophet-compare-original.png" width="49%" alt="Stone Prophet with the original's pictures">
<img src="docs/images/stone-prophet-compare-hd.png" width="49%" alt="Stone Prophet with HD pictures">
</p>

**Get HD pictures** on a game's tile loads walls, floors, sky, figures, items and the play screen at two to three times the original's detail, in the original's own colours and light (23 to 37 MB per game). They are locked with the game's own files and open only with your copy; HD files you already have are never overwritten.

Free, not for commercial use. Whose models made them, how to make your own, and the file names: [docs/hd-textures.md](docs/hd-textures.md).

## For developers

- [Unity_DF_Alternative/](Unity_DF_Alternative/): the Unity project (6000.7.1f1). The engine is in `Assets/DreamForge/`: Core, Formats, Simulation and Games without Unity, Presentation with it. Building a player: [docs/data-setup.md](docs/data-setup.md#5-player-builds).
- In the Unity editor, press Play in `Assets/DreamForge/Scenes/Launcher.unity` for the game list, or in a game scene such as `LevelWalkStrahd.unity` for that scene's game.
- [dotnet/](dotnet/): plain .NET projects over the same sources, for tests without Unity: `dotnet test dotnet/DreamForge.Tests` ([docs/architecture.md](docs/architecture.md#testing)).
- [docs/](docs/): findings and file formats, checked against the shipped data and, where noted, against the original running in DOSBox.
- [tools/](tools/): Python programs that read your own game files.
- **Steam** shows you as playing the original game only in a build of your own for macOS or Linux, and in the editor when switched on; the release packages hold nothing of Steam, and Windows builds leave the Steam module out ([docs/data-setup.md](docs/data-setup.md#4-steam-presence)).

### Working rules

- Analyse the originals with any tool: decompiler, debugger, memory scanner, and for *Strahd's Possession* the source reconstruction [revenloft-re](https://github.com/eDOSmancer/revenloft-re) ([docs/tools.md](docs/tools.md)).
- File formats stay documented in [docs/formats/](docs/formats/).
- Behaviour is ported directly from the original program or from revenloft-re, when describing it first would only cost time.
- Every ported function says in its doc comment where it comes from (address in `CODE.1` or `CODE.2`, or file and function in revenloft-re) and what it does.
- The rules of the games stay the original's. The look and the handling are the modern ones by default, for all three games; *Original mode* takes them back with one switch ([docs/architecture.md](docs/architecture.md)).

### What never goes in

- Game files and anything extracted or converted from them (pictures, sound, text, levels, scripts), raw decompiler output and analysis databases (Ghidra projects), saved games, story spoilers. The one exception: the screenshots in [docs/images/](docs/images/), chosen by the owner for this page; `.gitignore` names each of them.
- [.gitignore](.gitignore) blocks the usual cases, but `git add -f` gets past it: look at what you stage.
- On Windows and macOS its rules ignore case: don't name source folders `Game`, `Story`, `Saves` or `Decomp`, they would be left out without a warning.

## Licence

[GPL-3.0](LICENSE) for the code and documents here, with an [additional permission](LICENSES/unity-exception.txt) to combine them with the Unity engine and pass the result on; third-party credits in [NOTICE](NOTICE).

An unofficial project, not affiliated with or endorsed by the games' developers, publishers or rights holders. Product names and trademarks belong to their owners and are used only to say which games the project works with.
