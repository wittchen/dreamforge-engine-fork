# DreamForge engine

An open-source reimplementation of the engine behind three DreamForge role-playing games, built in Unity 6 (6000.7.1f1), with documentation of their file formats.

**You need your own copy of the games.** This repository holds no game files, artwork, sound, text or level data, and never will; the engine reads the files of your own installation. The HD packages of a release of their own are made from the games' art and open only with your own copy of the game ([docs/hd-textures.md](docs/hd-textures.md#ready-made-pictures)). Code ported from the original programs is marked as such ([Working rules](#working-rules)).

## Download and install

Releases: [github.com/wittchen/dreamforge-engine-fork/releases/latest](https://github.com/wittchen/dreamforge-engine-fork/releases/latest)

- **Windows 10 or 11:** `DreamForge-win-Setup.exe`, installs for your user with shortcuts on the desktop and in the start menu. Not signed, so Edge and Windows SmartScreen warn, and Smart App Control blocks it while switched on; what to do: [docs/distribution.md](docs/distribution.md).
- **Linux:** `DreamForge.AppImage` from [v0.1.1](https://github.com/wittchen/dreamforge-engine-fork/releases/tag/v0.1.1), made executable; the versions after it have no Linux package.
- **macOS 12 or later:** `DreamForge-osx-Setup.pkg` (not in v0.1.0 and v0.1.1), installs into Applications; choose *Install for me only*, then no update needs a password. Not notarized by Apple, so macOS opens it only after *Open Anyway* in *System Settings > Privacy & Security*: [docs/distribution.md](docs/distribution.md#macos-installing-and-the-first-start).

- **First start:** DreamForge finds the games in Steam and sets them up on a click ([docs/first-time-setup.md](docs/first-time-setup.md)). For a copy outside Steam, *Choose folder* sets it up from the folder you pick (not in v0.1.0 and v0.1.1); so it goes on macOS too, where the Steam client presumably doesn't install these Windows games.
- **Updates:** at every start it looks for a new version and updates itself on a click; saves and settings stay.

## State of the games

Details: [docs/roadmap.md](docs/roadmap.md).

### Ravenloft: Strahd's Possession (1994)

The whole game is built, on a port of the original program's logic:

- walking the levels, doors, switches, secret walls
- items and inventory
- combat
- dialogue and story
- spells and rest
- saving and loading
- title, menus and character creation
- automap
- sound effects, voices and music
- films and credits

The story runs from the quick start to both endings in the tests, and every place of it can be walked to. Not yet: checked against the original in play.

### Menzoberranzan (1994)

- Runs: textured, walkable levels with doors, switches, secret walls and exits; items, inventory, keys and locks; the figures walking, following the party and fighting; the conversations, the companions and the story's scenes; the world map; saving and loading with the original's menu and screens, quick save and quick load; the play screen and the character screen; mouse and keyboard as in the original; the films with their music, sounds and voices, the intro and the credits; the music of the places and of a fight, sound effects and voices with their volumes; the spells of mages and priests, scrolls and wands, and the rest; the title, a party of one's own from the character creation, and the options; the automap with notes, memory and the map of the areas.

The story runs from a new game to the ending in the tests, and a way leads to every place it needs. Not yet: played through by hand, and checked against the original in play.

### Ravenloft: Stone Prophet (1995)

- Runs: textured, walkable levels with doors, locks, chests, pits and moving floors, the desert, water and thirst; the fight against its figures with weapons, thrown things and missiles, experience and levels, the defeat; items, the inventory, potions, documents and the stones that take the party elsewhere; the conversations, the companions, the party's remarks and the story's scenes; saving and loading with the original's menu and screens, quick save and quick load; the films with their music, sounds and voices; the title with its menu, the creation of two characters on the cards, a new game with them or with the party of one of your own saves of the rebuilt *Strahd's Possession*, the options and the credits; the music of the places and of an enemy near, sound effects and voices; the automap with notes and memory; the spells of mages and priests with their books and the window they are cast from, what a class or a people can do without a book, scrolls, wands and staffs, and the rest.

The story runs from a new game to one of its two endings in the tests, and a way leads to every place it needs. Not yet: played through by hand, and checked against the original in play.

## Playing

- Start **DreamForge** (start menu or desktop), or a player build of your own. The game list opens in a window: a tile per game with its title picture from your own files, whether it is ready, and **Play**, which starts the game in the same window.
- A game that isn't set up stays grey and says why; the line at the bottom finds it in Steam, and **Set up** unpacks what it needs and writes `data-path.txt`. **Saves folder** opens the folder of the saves and settings.
- **Get HD pictures** on a game's tile loads finer pixel art for that game from this fork's GitHub (23 to 37 MB per game) and makes it with your own copy of the game, without which it can't be opened; the game then shows it in place of the original's. Free, not for commercial use ([docs/hd-textures.md](docs/hd-textures.md#ready-made-pictures)).
- **Walking:** W and S or the up and down arrows go forward and back, A and D or the left and right arrows step sideways. Two of them held together walk at a slant of 45 degrees, in all three games, no faster than straight on; in the originals the key pressed last walks alone. With **step mode** on, the party still takes one cell at a time in one direction.
- **Mouse look** (settings row): off by default, so a game plays with the original's controls. On, the mouse turns and tilts the view and a click acts at the small crosshair in the middle; M switches it during play. In all three games the left button then takes and uses what the crosshair is at, or just beside it, the crosshair shows what is in reach, and the right button puts down what you hold (looking down) or throws it; X selects the next hand. A click at the crosshair never walks. The left Alt (Option) key frees the pointer for the party strip and the menu and catches it again, a question of the game frees it by itself, and Esc frees it until the next click.
- **H** hides the original's frame and shows the view in the whole window with a party strip, **P** hides that strip; the same keys bring them back.
- **Quit** in a game goes back to the game list: DreamForge closes its window and starts again. What you haven't saved is lost. Close the list's window to end the program.
- `-game strahd` (or `menzo`, `prophet`) on the command line skips the list; quitting then ends the program.
- `-game menzo -film credits` shows *Menzoberranzan*'s credits before the title instead of the intro, `-film 11,18` films by their numbers ([docs/formats/cutscenes.md](docs/formats/cutscenes.md#menzoberranzans-films)); `-game prophet` takes both as well ([its numbers](docs/formats/cutscenes.md#stone-prophets-films)).
- **Steam** shows you as playing the original game only in a build of your own for macOS or Linux, and in the editor when switched on; the release packages hold nothing of Steam, and Windows builds leave the Steam module out ([docs/data-setup.md](docs/data-setup.md#4-steam-presence)).

## For developers

- [Unity_DF_Alternative/](Unity_DF_Alternative/): the Unity project. The engine is in `Assets/DreamForge/`: Core, Formats, Simulation and Games without Unity, Presentation with it. Building a player: [docs/data-setup.md](docs/data-setup.md#5-player-builds).
- In the Unity editor, press Play in `Assets/DreamForge/Scenes/Launcher.unity` for the game list, or in a game scene such as `LevelWalkStrahd.unity` for that scene's game.
- [dotnet/](dotnet/): plain .NET projects over the same sources, for tests without Unity: `dotnet test dotnet/DreamForge.Tests` ([docs/architecture.md](docs/architecture.md#testing)).
- [docs/](docs/): findings and file formats, checked against the shipped data and, where noted, against the original running in DOSBox.
- [tools/](tools/): Python programs that read your own game files.

### Working rules

- Analyse the originals with any tool: decompiler, debugger, memory scanner, and for *Strahd's Possession* the source reconstruction [revenloft-re](https://github.com/eDOSmancer/revenloft-re) ([docs/tools.md](docs/tools.md)).
- File formats stay documented in [docs/formats/](docs/formats/).
- Behaviour is ported directly from the original program or from revenloft-re, when describing it first would only cost time.
- Every ported function says in its doc comment where it comes from (address in `CODE.1` or `CODE.2`, or file and function in revenloft-re) and what it does.
- The original behaviour is the default; a modern variant comes behind a switch in the settings ([docs/architecture.md](docs/architecture.md)).

### What never goes in

- Game files and anything extracted or converted from them (pictures, sound, text, levels, scripts), raw decompiler output and analysis databases (Ghidra projects), saved games, story spoilers.
- [.gitignore](.gitignore) blocks the usual cases, but `git add -f` gets past it: look at what you stage.
- On Windows and macOS its rules ignore case: don't name source folders `Game`, `Story`, `Saves` or `Decomp`, they would be left out without a warning.

## Licence

[GPL-3.0](LICENSE) for the code and documents here; third-party credits in [NOTICE](NOTICE).

An unofficial project, not affiliated with or endorsed by the games' developers, publishers or rights holders. Product names and trademarks belong to their owners and are used only to say which games the project works with.
