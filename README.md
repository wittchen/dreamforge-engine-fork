# DreamForge engine

An open-source reimplementation of the engine behind three DreamForge role-playing games, built in Unity 6 (6000.7.1f1), and documentation of their file formats:

- *Menzoberranzan* (1994)
- *Ravenloft: Strahd's Possession* (1994)
- *Ravenloft: Stone Prophet* (1995)

**You need your own copy of a game.** This repository has no game files, artwork, sound, text or level data, and it never will. Code ported from the original programs is marked as such (see [Working rules](#working-rules)). The engine reads the files from your own installation when it runs: see [docs/data-setup.md](docs/data-setup.md).

## Download and install

Releases are on [GitHub](https://github.com/wittchen/dreamforge-engine-fork/releases/latest). Windows comes first:

- **Windows (10 or 11, x64):** `DreamForge-win-Setup.exe` installs DreamForge for your user, with shortcuts on the desktop and in the start menu; `DreamForge-win-Portable.zip` runs without installing. Nothing is signed, so Edge warns at the download and Windows SmartScreen before the first start; how to get past both, and what Smart App Control does, is in [docs/distribution.md](docs/distribution.md).
- **Linux (x64):** `DreamForge.AppImage`, made executable.
- **macOS:** no package yet; build it from source ([docs/data-setup.md](docs/data-setup.md#5-player-builds)).

An installed copy looks for a newer release each time it starts and updates itself on a click; saves and settings stay. You need your own copy of the games on Steam: the first start finds them there and sets them up on a click ([docs/first-time-setup.md](docs/first-time-setup.md)).

## Status

| Game | State ([docs/roadmap.md](docs/roadmap.md)) |
|---|---|
| *Strahd's Possession* | Runs on a port of the original program's logic: items, combat, dialogue and story, spells and rest, saves, title, menus and character creation, automap, sound and music, films and credits. A playthrough from start to end is not checked yet |
| *Menzoberranzan* | Levels textured and walkable with doors, switches, secret walls, items, inventory and the party from a save; figures are drawn but have no behaviour yet; sound, music and films are missing |
| *Stone Prophet* | Plays in the engine's own walker, like *Menzoberranzan*; level effects, sound, music and films are missing |

| Part | State |
|---|---|
| [docs/](docs/) | Findings and format specifications. Checked against the shipped data, and where the roadmap says so against the original running in DOSBox |
| [tools/](tools/) | Python programs that read your own game files |
| [Unity_DF_Alternative/](Unity_DF_Alternative/) | Unity project. The engine lives in `Assets/DreamForge/`: Core, Formats, Simulation and Games without Unity, Presentation with it |
| [dotnet/](dotnet/) | Plain .NET projects over the same sources, for tests without Unity: `dotnet test dotnet/DreamForge.Tests`. See [docs/architecture.md](docs/architecture.md#testing) |

## Starting a game

The installed app (start menu or desktop: **DreamForge**) and a player build of your own ([docs/data-setup.md](docs/data-setup.md#5-player-builds)) both open with the game list, in a window: a tile per game with its title picture from your own files, whether it is ready, and Play. A game that isn't set up stays grey and says why; with the games installed in Steam, the line at the bottom finds them and **Set up** unpacks what they need and writes `data-path.txt` ([docs/first-time-setup.md](docs/first-time-setup.md)); **Saves folder** opens the folder of the saves and settings. The settings row below the tiles switches mouse look (see [docs/data-setup.md](docs/data-setup.md#5-player-builds)); it is off by default, so a game plays with the original's controls. With mouse look the mouse turns and tilts the view, and a click acts at the small crosshair in the middle of the view; M switches it during play, holding the left Alt (Option) key frees the pointer for the party strip and the menu, and Esc frees it until the next click. Play starts the game in the same window. `-game strahd` (or `menzo`, `prophet`) on the command line skips the list. In the Unity editor, press Play in `Assets/DreamForge/Scenes/Launcher.unity` for the list, or directly in a game scene such as `LevelWalkStrahd.unity` for that scene's game.

## Working rules

- Analyse the originals with any tool: decompiler, debugger, memory scanner, and for *Strahd's Possession* the source reconstruction [revenloft-re](https://github.com/eDOSmancer/revenloft-re). See [docs/tools.md](docs/tools.md).
- File formats stay documented in [docs/formats/](docs/formats/), as before.
- Behaviour is ported directly from the original program or from revenloft-re, when describing it first would only cost time.
- Every ported function says where it comes from (address in `CODE.1` or `CODE.2`, or file and function in revenloft-re) and what it does, in its doc comment.
- The original behaviour is the default. Where a modern variant will replace part of it, a switch in the settings chooses. See [docs/architecture.md](docs/architecture.md).

## What never goes in

Game files, anything extracted or converted from them (pictures, sound, text, levels, scripts), raw decompiler output and analysis databases (Ghidra projects), saved games, and story spoilers. [.gitignore](.gitignore) blocks the usual cases, but `git add -f` gets past it, so look at what you stage.

On Windows and macOS those rules ignore case. Don't name source folders `Game`, `Story`, `Saves` or `Decomp`: they would be left out without a warning.

## Licence and credits

[GPL-3.0](LICENSE), for the code and documents in this repository. Third-party credits are in [NOTICE](NOTICE).

This is an unofficial project, not affiliated with or endorsed by the games' developers, publishers or rights holders. Product names and trademarks belong to their owners and are used only to say which games the project works with.
