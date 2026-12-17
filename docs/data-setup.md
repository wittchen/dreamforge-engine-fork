# Using your own game files

> The engine isn't written yet. This page is the specification for how it finds game data.

The engine ships without game data. You need an installed copy of at least one of the games, for example from GOG. The engine only reads it, and never copies it into this repository or into a build.

## 1. Get the files from the CD image

Some files exist only on the disc image. Extract it once, to a folder **outside this repository**:

```
python3 -I tools/iso_extract.py "/path/to/game.gog" "/path/to/extracted_cd"
```

| Game | Image in the GOG install | Files only on the disc |
|---|---|---|
| *Menzoberranzan* | `game.gog` | `RES9`, `RES10`, `.DFA` cutscenes (`CINE/`, `CGEN/`) |
| *Strahd's Possession* | `game.gog` | `RES9` to `RES12`, `.ANM` cutscenes |
| *Stone Prophet* | `gog.game` | `COLORS`, `INIT`, `LEVELS.DAT`, `NPCS.DAT`, `OBJECTS.DAT`, `LEVINFO`, `TABLES`, `SINTAB`, `RES10`, cutscenes (`CINE/`) |

## 2. Write `data-path.txt`

Plain UTF-8 text, one `key = path` per line. Leave out the games you don't have. Lines starting with `#` are comments, and paths are used as written (no quotes, spaces are fine).

```
# folder with the installed game, and folder with the extracted disc
menzo.install   = /games/Menzoberranzan
menzo.cd        = /games/data/menzo_cd
strahd.install  = /games/Strahds Possession/RLOFT
strahd.cd       = /games/data/strahd_cd/RLOFT
prophet.install = /games/Stone Prophet/PROPHET
prophet.cd      = /games/data/prophet_cd

# Optional: where your own upscaled textures are (see docs/hd-textures.md). Outside the repository.
# menzo.hd = /games/menzo_hd
```

`install` is the folder that holds `CODE.2`; `cd` is the one that holds `RES9`.

Where the engine looks, in this order:

1. the file named by the environment variable `DREAMFORGE_DATA_PATH`
2. `data-path.txt` in Unity's `Application.persistentDataPath`: `~/Library/Application Support/wittchen/DreamForge/` on macOS, `~/.config/unity3d/wittchen/DreamForge/` on Linux, for player builds and the editor alike
3. `data-path.txt` at the top of this repository (development only)

The file is personal and listed in `.gitignore`. Don't commit it.

## 3. Rules for the engine

- **Find files ignoring case.** The originals are upper case, but tools and file systems differ.
- **Search `install` first, then `cd`.** *Stone Prophet* has a `RES9` in both places, and they differ.
- **Open everything read-only.** Never write to either folder, including saves: the engine's own saves go in `persistentDataPath`.
- **Load at run time only.** No game data in `Assets/`, `Resources/`, `StreamingAssets/`, addressables or builds, and no importer that creates assets from it.
- **Caches** of decoded data go in `Application.temporaryCachePath`, never in the project folder.
- **Treat the files as untrusted.** Check counts, offsets and sizes before using them.
- **Check before starting:** the files every game needs to start a level exist (`LEVELS.DAT`, `COLORS`, `RES4`), and `LEVELS.DAT` holds the expected count (*Menzoberranzan* 56, *Strahd* 32, *Stone Prophet* 43). If not, say which game and file is the problem, and carry on with the other games. Other releases may differ, so a wrong count is a warning. A game whose profile names a file of sky pictures (*Strahd*: `RES8`, the clouds, sun, moon and mountains; `ViewLayout.SkyPictures`) warns when it is missing, since the sky is then drawn without them. The game list does this check for each game (`Simulation.GameCheck`): a game that fails it is grey with the reason, a wrong count or missing sky pictures show as a warning and the game can still be played.
- **Never log file contents**, only names, sizes and offsets.

## 4. Steam presence

While the engine runs, Steam can show you as playing the original game, as if you had started it from your Steam library. The Steam module (`Assets/DreamForge/Runtime/Steam/`, [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET) 2025.165.0 through the Unity Package Manager) does this. It needs the Steam client running and signed in with the account that owns the game.

It is **on by default in a player build** and **off in the editor**, so development runs don't show up in Steam. Environment variables change it:

| Variable | Effect |
|---|---|
| `DREAMFORGE_STEAM=0` | Off: no call into Steam at all (`false`, `off` and `no` work too) |
| `DREAMFORGE_STEAM=1` | On in the editor too (any value other than the ones above) |
| `DREAMFORGE_STEAM_APPID=<id>` | Shows this Steam app instead of the game's own, for trying out which id works, in the editor too. A value that is not a number turns the presence off |

The app id of each game is in its profile (`GameProfile.SteamAppId`; none means no Steam presence):

| Game | App id in the profile | On Steam |
|---|---|---|
| *Strahd's Possession* | 1904570 | DLC of the collection *Dungeons & Dragons: Ravenloft Series* (1904560) |
| *Stone Prophet* | 1904571 | DLC of the same collection |
| *Menzoberranzan* | 1904550 | DLC of *Forgotten Realms: The Archives – Collection Three* (1904530) |

Steam shows the app the engine started with: with 1904570 you play *Strahd's Possession*, with 1904560 the collection (checked in the editor on macOS).

What happens:

- Steam not running, the game not in your Steam library, or no native Steam library for your system: one log line starting with `[Steam] no Steam presence`, and the engine carries on as usual. Each start of a game writes exactly one such `[Steam]` line: when the game's scene has loaded (after Play in the game list, with `-game`, or on Play directly in a game scene in the editor), not while the game list is open.
- The order is: `DREAMFORGE_STEAM=0`, then `DREAMFORGE_STEAM_APPID`, then the app id Steam gives a player it started itself (section 6), then the game's profile.
- The module never asks Steam to restart the game (`SteamAPI.RestartAppIfNecessary`): that would start the original instead.
- Steam reads the app id once per process. In the editor a different id takes effect only after restarting the editor, and Steam may show you as playing until the editor closes.
- Environment variables reach the editor only if it is started with them, for example from a terminal.

`steam_appid.txt`:

- When the editor loads, Steamworks.NET writes `Unity_DF_Alternative/steam_appid.txt` with 480 (Valve's test app). In the editor the module overwrites it with the game's app id before it starts Steam, because Valve lets this file override what Steam provides. In player builds the module only sets environment variables.
- The file is in `.gitignore`. Never commit it and never put it next to a build you pass on.
- `ProjectSettings/SteamworksNETSettings.json` stops Steamworks.NET from adding its define to `ProjectSettings.asset`; the module doesn't need it.

Builds that contain the Steam module are for your own use only for now: whether they may be passed on under the GPL is open (see [NOTICE](../NOTICE)). To build without Steam, delete `Assets/DreamForge/Runtime/Steam/` and the `com.rlabrecque.steamworks.net` line in `Packages/manifest.json`.

## 5. Player builds

A player build is the engine as a program of its own, without the Unity editor. Build it from the menu **DreamForge > Build** in the editor, or from the command line at the top of this repository (`<Unity>` is the editor's program, on macOS `/Applications/Unity/Hub/Editor/<version>/Unity.app/Contents/MacOS/Unity`):

```
<Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.Linux64 -logFile -
<Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.MacOS -logFile -
```

- Linux needs the Unity module *Linux Build Support (Mono)* (Unity Hub > Installs > Add modules); without it the build stops with that message and exit code 1.
- Output: `Unity_DF_Alternative/Builds/Linux64/DreamForge.x86_64` or `Unity_DF_Alternative/Builds/macOS/DreamForge.app` (ignored by git); `-buildOutput <path>` puts it elsewhere. On Linux copy the whole folder: the program needs `DreamForge_Data/` and `UnityPlayer.so` next to it.
- A player build rewrites settings files in the project: `Assets/Settings/PC_RPAsset.asset` (the `m_Prefilter*` fields), `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` (the `m_RuntimeSettings` list), `ProjectSettings/ProjectSettings.asset` (`preloadedAssets`, `m_BuildTargetBatching`) and sometimes `ProjectSettings/UnityConnectSettings.asset` (`m_Enabled`, which turns Unity's online services on). They are build by-products, not settings to commit; check `git status` after a build and restore them.
- The build holds the game list (`Launcher.unity`) and the *Strahd* scene (`LevelWalkStrahd.unity`). It opens with the game list; Play on a tile starts that game. `-game strahd`, `-game menzo` or `-game prophet` on the player's command line skips the list and starts the game; a bad value shows the list with the error on top. Every game plays in the *Strahd* scene with that scene's other settings (start level, start where the save is). One start of the program plays one game; to choose another, start the program again.
- The player looks for `data-path.txt` as in section 2: `DREAMFORGE_DATA_PATH`, or `persistentDataPath`, which is `~/.config/unity3d/wittchen/DreamForge/` on Linux and `~/Library/Application Support/wittchen/DreamForge/` on macOS (company `wittchen`, product `DreamForge`, bundle id `com.github.wittchen.dreamforge`; before December 2026 the folder was `DefaultCompany/Unity_DF_Alternative/`, so move a `data-path.txt` from there). The log (`Player.log`) is in the same folder on Linux and in `~/Library/Logs/wittchen/DreamForge/` on macOS.
- The engine's settings (`settings.json`, so far only mouse look) are in the same `persistentDataPath` folder, also when you play in the editor (on macOS `~/Library/Application Support/wittchen/DreamForge/`). The game list's settings row writes the file; without it the engine behaves as the original. What it holds: [architecture.md](architecture.md#settings-and-data).
- To start a macOS build with environment variables, run the program inside the app: `DREAMFORGE_STEAM_APPID=1904560 Unity_DF_Alternative/Builds/macOS/DreamForge.app/Contents/MacOS/DreamForge`.

## 6. Steam on Linux with Proton

On Linux, Steam runs the Windows release of the games through Proton, and its Play button starts the original in DOSBox. A launch option makes the Play button start the engine instead. You enter it by hand in the Steam client; nothing in this repository changes Steam's settings. To undo it, empty the field again.

Before you start:

- The collection (for *Strahd*: *Dungeons & Dragons: Ravenloft Series*) is installed in Steam, so the Play button exists.
- A Linux player build (section 5) is copied to the Linux machine as a whole folder, for example `~/Games/DreamForge/`.
- `data-path.txt` is in `~/.config/unity3d/wittchen/DreamForge/` and points at the game's files (sections 1 and 2). Steam's copy of the game is where *Manage > Browse local files* opens.

In Steam: **Library**, right-click the collection, **Properties > General > Launch Options**, and enter (with your own path):

```
/home/you/Games/DreamForge/DreamForge.x86_64 %command%
```

- Steam's Play button then opens the game list; choose the game there. To start one game directly, add `-game strahd` (or `-game prophet`) before `%command%`; the list is skipped, and the other game of the collection can't be chosen from Steam.
- Steam puts its usual start command (Proton running DOSBox) where `%command%` stands. Written after the engine, that command only becomes arguments, which the engine ignores; only `-game` counts.
- Steam started the engine, so it already gives the engine the collection's app id, and the Steam module keeps it: Steam shows *Dungeons & Dragons: Ravenloft Series* as playing. To show *Strahd's Possession* instead, put `DREAMFORGE_STEAM_APPID=1904570` at the front of the line (see section 4). `DREAMFORGE_STEAM=0` at the front turns the Steam module off; Steam then still sees the engine as the game it started.
- Launch options belong to the collection, not to one of its games: both of its launch choices (*Strahd's Possession* and *Stone Prophet*) start the engine the same way. Without `-game` both open the game list, so both games stay reachable from Steam.
- Not checked yet: whether Steam counts the play time for a program started this way, and whether the engine runs inside Steam's Linux runtime container when Steam wraps the command in it. Look at `Player.log` (section 5) if the engine doesn't appear.
- Steam Cloud keeps syncing the original's saves before and after a run. The engine never writes to the game's folders (section 3), so it doesn't touch them.

## Without the engine

The [tools](../tools/README.md) take paths on the command line and don't read `data-path.txt`.
