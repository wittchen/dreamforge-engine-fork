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

### From Steam

On macOS, `tools/steam-holen.sh <steam user>` downloads the Windows versions you own with SteamCMD to `~/Spiele/dreamforge/` (`ravenloft/` for *Strahd's Possession* and *Stone Prophet*, `menzo/` for *Menzoberranzan*). SteamCMD gets a home folder of its own there (`.steamcmd-home`), because with the normal home it shares `~/Library/Application Support/Steam` with the Steam client and overwrites the client's library list. Details: [tools/README.md](../tools/README.md#getting-the-games-from-steam). In the game list, *Choose folder* with `~/Spiele/dreamforge/ravenloft` (or `menzo`) then sets the games up (section *First-time setup* below).

### First-time setup

With the games installed in Steam, sections 1 and 2 by hand are not needed: the game list finds the Steam release, takes the English game folder from the launcher's catalog and, on *Set up*, unpacks the disc's parts into its own folder and writes `data-path.txt` ([first-time-setup.md](first-time-setup.md), *The screen*). A copy outside Steam (GOG, a SteamCMD download on macOS, a copy of your own) is set up the same way with *Choose folder*, which opens the system's folder dialog: choose the game's folder, the installed folder with `CODE.2`, or a Steam collection's folder, which sets up every game in it. Sections 1 and 2 by hand remain the way for a copy the setup can't read, such as one without its CD image whose disc files were extracted by hand.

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
- **Open everything read-only.** Never write to either folder, including saves: the engine's own saves go in `persistentDataPath` (section 5).
- **Load at run time only.** No game data in `Assets/`, `Resources/`, `StreamingAssets/`, addressables or builds, and no importer that creates assets from it.
- **Caches** of decoded data go in `Application.temporaryCachePath`, never in the project folder.
- **Treat the files as untrusted.** Check counts, offsets and sizes before using them.
- **Check before starting:** the files every game needs to start a level exist (`LEVELS.DAT`, `COLORS`, `RES4`), and `LEVELS.DAT` holds the expected count (*Menzoberranzan* 56, *Strahd* 32, *Stone Prophet* 43). If not, say which game and file is the problem, and carry on with the other games. Other releases may differ, so a wrong count is a warning. A game whose profile names a file of sky pictures (*Strahd*: `RES8`, the clouds, sun, moon and mountains; `ViewLayout.SkyPictures`) warns when it is missing, since the sky is then drawn without them. A game whose world runs on the simulation (*Strahd*) takes its party from a save, so it also needs `INIT` and beside it a `SAVEnn` folder whose `SAVE.DAT` can be read; without one it can't start. The game list does this check for each game (`Simulation.GameCheck`): a game that fails it is grey with the reason, a wrong count or missing sky pictures show as a warning and the game can still be played.
- **Tell the games apart by their own program.** A folder the player chooses holds a game only if its installed folder (the one with `CODE.2`) also holds the original's program: `R.EXE` (*Strahd*), `M.EXE` (*Menzoberranzan*), `SP.EXE` (*Stone Prophet*; `GameProfile.ProgramFile`). All three have a `CODE.2`, so without it another game's folder could be taken for this one.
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
- A newer Unity may move the working directory on macOS: an open Steamworks.NET issue reports `steam_appid.txt` not found from Unity 6000.5 on (section 7).

Builds that contain the Steam module are for your own use only for now: whether they may be passed on under the GPL is open (see [NOTICE](../NOTICE)). The plain builds carry it on macOS and Linux, and Steamworks.NET with Valve's `steam_api64.dll` on Windows too, where the module itself is left out. To pass a build on, make a release build (section 5): it holds no file of it.

## 5. Player builds

A player build is the engine as a program of its own, without the Unity editor. Build it from the menu **DreamForge > Build** in the editor, or from the command line at the top of this repository (`<Unity>` is the editor's program, on macOS `/Applications/Unity/Hub/Editor/<version>/Unity.app/Contents/MacOS/Unity`):

```
<Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.Linux64 -logFile -
<Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.MacOS -logFile -
<Unity> -batchmode -quit -projectPath Unity_DF_Alternative -executeMethod DreamForge.Build.PlayerBuild.Windows64 -logFile -
```

- The editor version is 6000.7.1f1 (6.7 LTS, since 21 December 2026); section 7.
- **Version**: a build carries the project's `bundleVersion` (Project Settings > Player > Version, in `ProjectSettings/ProjectSettings.asset`), the one place it is kept; the game list shows it at the top right (`Version 0.1.0`, Unity's `Application.version`), and the installer packages of [distribution.md](distribution.md) are named by it. `-buildVersion <version>` on the build's command line builds once under another version and leaves `bundleVersion` as it is. It must be a semantic version such as `0.2.0` or `1.0.0-beta.1` (semver.org; Velopack takes no other): otherwise the build stops before anything is built (`[Build] …: the version "1.0" from -buildVersion is no semantic version …`, exit code 1; `Editor/BuildVersion.cs`). A macOS app shows it as `CFBundleShortVersionString`, where Apple allows up to three numbers, so the macOS installer is only packed for a version such as `0.2.0` (`tools/velopack/pack.sh osx` refuses a pre-release; [distribution.md](distribution.md#packing)). The log names the version (`[Build] version 0.1.0`) and it is in the last line.
- **Release builds** are the ones to pass on (**DreamForge > Build > Release (to pass on)**, or `-executeMethod DreamForge.Build.PlayerBuild.ReleaseWindows64`, `ReleaseLinux64`, `ReleaseMacOS`; output in `Unity_DF_Alternative/Builds/Release/<platform>/`). They hold no file of Steam (section 4, [NOTICE](../NOTICE)): the build compiles the player with the define `DREAMFORGE_RELEASE`, which the Steam module's assembly definition excludes (`"!DREAMFORGE_RELEASE"`); it leaves Steamworks.NET's assembly out (`IFilterBuildAssemblies`) and its native libraries (`PluginImporter.SetIncludeInBuildDelegate`, as the package is read-only), deletes the note `Plugins/Steamworks.NET.txt` the package's build step writes and the folder `DreamForge_BackUpThisFolder_ButDontShipItWithYourGame`, and then looks through the whole folder of the program for a file or folder of Steam (every name with `steam` in it, which takes in `steam_api*`, `libsteam_api*`, `com.rlabrecque.steamworks.net*`, `DreamForge.Steam.dll`, `Steamworks.NET.txt` and `steam_appid.txt`, and `sdkencryptedappticket*`; `Editor/BuildRelease.cs`): when one is left the build fails (`[Build] release build: files of Steam are still in it …`, exit code 1), otherwise the log says `[Build] release build: no file of Steam in …`. Give a release build a folder of its own (the default output is one): the check and the deletions act on the whole folder. Unity's table of script names in `globalgamemanagers.assets` still lists Steamworks.NET's classes by name, without their code; the player's log of a release build names nothing of Steam (macOS, December 2026). The plain builds above stay as they are, with the Steam presence on macOS and Linux.
- Linux needs the Unity module *Linux Build Support (Mono)*, Windows *Windows Build Support (Mono)* (Unity Hub > Installs > Add modules); without it the build stops with that message and exit code 1. A macOS editor builds Windows with Mono only.
- Output: `Unity_DF_Alternative/Builds/Linux64/DreamForge.x86_64`, `Unity_DF_Alternative/Builds/macOS/DreamForge.app` or `Unity_DF_Alternative/Builds/Windows64/DreamForge.exe` (ignored by git); `-buildOutput <path>` puts it elsewhere. On Linux and Windows copy the whole folder: the program needs `DreamForge_Data/` and `UnityPlayer.so` or `UnityPlayer.dll` next to it. Builds are not compressed (no LZ4), so an update only needs the files that changed. The folder `DreamForge_BackUpThisFolder_ButDontShipItWithYourGame` (since 6.7 in the Linux build too, one Burst text file) is not passed on.
- A release build gets the engine's own app icon, an anvil with a flame (`Editor/ReleaseIcon.png`, drawn for the engine from `tools/release_icon.svg`, no picture of a game): the build makes it Unity's default icon (`PlayerSettings.SetIcons` for `NamedBuildTarget.Unknown`) for the time of the build and puts the old one back afterwards; Unity then writes it into the Windows exe, the Linux build's `DreamForge_Data/Resources/UnityPlayer.png` and the macOS app's `PlayerIcon.icns`. Without the file the build stops before anything is built.
- A plain macOS build gets its app icon from the game data on the building machine, from the first game that brings one (`GameProfile.AppIcon`; today *Strahd*: its title picture, `RES0` 97 in palette 12, cut at 115, 16, 205 × 342, each pixel 5 × 3, filling the square of 1024, so macOS only rounds its corners). It is written as an ICNS file into `Contents/Resources/` under the name the app's `Info.plist` gives as `CFBundleIconFile` (Unity 6000.3.29f1 and 6000.7.1f1 name `PlayerIcon.icns` there without writing the file; without the entry the build adds `AppIcon.icns`), and an app Unity had signed is signed anew ad hoc (`codesign --force --sign -`; Unity's own signature was ad hoc without entitlements, checked on a build of December 2026). The log says `[Build] app icon: …`. A build run by Unity wrote the file and that log line (December 2026); whether the Dock shows the icon has not been looked at. No picture is kept in the repository or in `ProjectSettings.asset`. Without the game data (`data-path.txt`, section 2) the build goes on without an icon and says why in its log (`[Build] no app icon, the app keeps the default one: …`).
- Every build carries the licence notices: `NOTICE` and the folder `LICENSES` from the repository root, in a macOS app in `DreamForge.app/Contents/Resources/` (`NOTICE`, `LICENSES/…`), on Linux and Windows next to the program (`Editor/BuildLicences.cs`). A macOS app Unity had signed is signed anew ad hoc, as for the icon. The log says `[Build] licence notices: …`; when they cannot be copied the build counts as failed (`[Build] licence notices not copied: …`, exit code 1), so no build goes out without them. Checked on the three builds of 21 December 2026 (Unity 6000.7.1f1).
- A player build rewrites settings files in the project: `Assets/Settings/PC_RPAsset.asset` (the `m_Prefilter*` fields), `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` (the `m_RuntimeSettings` list), `ProjectSettings/ProjectSettings.asset` (`preloadedAssets`, `m_BuildTargetBatching`), and since 6.7 also `Assets/Settings/DefaultVolumeProfile.asset` and `ProjectSettings/MultiplayerManager.asset` (with 6.7 the build also writes the new fields of these files that Unity added in memory when it opened the project). They are build by-products, not settings to commit; check `git status` after a build and restore them.
- Every build has Unity's online services and engine diagnostics off (`Editor/BuildServices.cs`): a build of December 2026 (Unity 6.3) opened HTTPS connections at start to `engine-data.unity3d.com`, `api.uca.cloud.unity3d.com`/`cdp.cloud.unity3d.com` and `config.uca.cloud.unity3d.com`, and had turned `m_Enabled` in `ProjectSettings/UnityConnectSettings.asset` on. Before building, `PlayerBuild` turns off Analytics, performance reports, crash reports, engine diagnostics and the crash report API through Unity's editor API, sets every other switch of the list to 0 (in `UnityConnectSettings.asset`: `m_Enabled`, `InsightsSettings.m_Enabled`, in-app purchasing and ads; in `ProjectSettings.asset`: `submitAnalytics`, `cloudEnabled`) and saves them. It reads the ten switches of the settings files and engine diagnostics again before and after the build (since Unity 6.7 engine diagnostics belong to the build profile and are no longer kept as `InsightsSettings.m_EngineDiagnosticsEnabled`; only `EngineDiagnosticsSettings.enabled` tells them, and the Windows profile has them on from the start: the build first makes its target Unity's active build target, so the switching off and both checks act on the profile that is built; a build profile of its own or the server subtarget stops the build before anything is built, as the guard does not look at their settings); when one is on or missing the build fails (`[Build] Unity's services are not off or a Unity Cloud project is bound …`, exit code 1), otherwise the log says `[Build] Unity's online services and engine diagnostics are off and no Unity Cloud project is bound …`. The committed settings have them all off (`BuildServicesTests`). A build with all of them off opened no network connection in two silent starts of 60 seconds each, and its `globalgamemanagers` held no service address (December 2026, Unity 6.3); the macOS build of Unity 6.7 opened none either (`tools/net_probe.sh`, 60 polls, no socket, 21 December 2026), the Linux release build installed as an AppImage connected only to GitHub, for its update check, and the same build unpacked (not installed) opened none (`tools/net_probe_linux.py`, about 2,000 polls each, 21 December 2026; docs/distribution.md, *Tried*); the Windows build is not measured; which switch had opened which connection was not measured. To check a build again on macOS: `tools/net_probe.sh <DreamForge.app> 60 <log folder>` (with the repository's `data-path.txt`, `-game strahd` and Steam off; see [tools/README.md](../tools/README.md#development-helpers)).
- The project is bound to no Unity Cloud project: in `ProjectSettings/ProjectSettings.asset` `cloudProjectId`, `organizationId` and `projectName` are empty, as in the project templates Unity 6000.3.29f1 and 6000.7.1f1 bring (until December 2026 they named the original author's cloud project and organization). The build checks them before and after building and fails when one is set or missing (`[Build] … a Unity Cloud project is bound …`, the log gives a field's length, not its value). Don't link the project in the editor (Project Settings > Services); to unbind it again use Unity's *Unlink Project* there or empty the three fields.
- The build holds the game list (`Launcher.unity`) and the *Strahd* scene (`LevelWalkStrahd.unity`). It opens with the game list; Play on a tile starts that game. `-game strahd`, `-game menzo` or `-game prophet` on the player's command line skips the list and starts the game; a bad value shows the list with the error on top. Every game plays in the *Strahd* scene with that scene's other settings (start level, start where the save is). *Strahd* begins with its intro and title (the intro only at the first title of a start of the program; Escape skips it); continue opens the list of saves, a new game takes the game copy's own `SAVE.DAT` (beside the game files; the player cannot save over it), or the save folder `SAVE01` when it is missing, with the created party, the defeat comes back to the title, and the ending's credits end the program. The films (`CINE00.ANM` to `CINE12.ANM`) are read from the CD folder; without it a placard stands in for each. A developer's start skips intro and title: `-level`, the scene's start without the save, or a save folder chosen in the editor (`PartyPanel`). One start of the program plays one game; to choose another, start the program again.
- `-level <n> -cell <column>,<row>` starts a game whose world runs on the simulation (*Strahd*) in level `n` at that cell, with the save's party, instead of where the save is (an engine addition for checks: `-game strahd -level 9 -cell 22,66` stands beside a figure to talk to). Without `-cell` the engine picks an open cell (the one with the most open neighbours, nearest the middle of the map); a cell that is no open floor becomes the nearest one; a level the game doesn't have stops the start with a message. `-facing <degrees>` (0 to 359, the game's angle as the log's `facing` names it) turns the party there; without it the start faces 0. `-game strahd -level 9 -cell 23,66 -facing 90` faces the figure of conversation 15 straight on (measured December 2026). A bad value is reported in the log (`[SIM] -level needs …`, `[SIM] -facing needs …`) and the game starts as the scene says (a bad `-facing` only faces 0); a good one is logged as `[SIM] start given on the command line: level …, cell …, facing …`. The line `[SIM] started: level …` before it still names the save's level: it is written when the save has been read, before the given level is entered. After a defeat the game loads its scene anew, which reads the command line again, so the start given holds again.
- Five paces nobody has seen in the running original are start options too, each in ticks of the game clock (18.2 a second), so an acceptance can start the program again with another number instead of building anew (Thomas, December 2026): `-rest-step <ticks>` how long each 10-minute step of a rest stands (Strahd's own value 2, about 5 seconds for 8 hours), `-rest-learned <ticks>` how long each `… LEARNED …` message of a rest stands (0x12 = 18, about a second), `-spell-fx <ticks>` how long each picture of a spell's animation over the portraits stands (3, the original's), `-spell-busy <ticks>` how long a spell panel stays grey after a cast (0x40 = 64, about 3.5 seconds), `-card-pace <ticks>` how long each picture of the character creation's card animations (dealing, turning, fading, sliding) stands (1, the owner's choice of 20.12.2026 after trying `-card-pace 1`; `CreationLayout.FrameTicks`). They hold for every start of the program, with or without `-level`, the load from the menu and the start after a defeat included; without them the game's own values hold. Each value set is logged as `[SIM] pace given on the command line: -rest-step 4: each 10-minute step of a rest stands 4 ticks (SpellTables.RestStepTicks)`; a bad value is logged as `[SIM] -rest-step needs ticks of the game clock (0 or more, 18.2 a second); the game's own value holds`. Example: `DreamForge.app/Contents/MacOS/DreamForge -game strahd -rest-step 4 -rest-learned 36 -spell-fx 5 -spell-busy 96`.
- The sound has start options too (an engine addition for the acceptance and for test runs; none of them changes `GAME.OPT` or `settings.json`): `-mute` plays nothing and still logs every command as `[SOUND] …`; `-sound-volume <percent>` and `-music-volume <percent>` set the level of effects and speech and of music (0 to 400, 100 as in the original, whose sound card mixed the two without weighting). They hold for every start of the program and are logged as `[SOUND] given on the command line: …`; a bad value is logged as a warning and the default stays. Speech needs `RES10`, which only the CD folder has; without it the log says `[SOUND] RES10 not found …` and the lines stay silent. The music needs `RES5` and the timbre library `SAMPLE.AD` of the game folder; without `SAMPLE.AD` the log says `[SOUND] SAMPLE.AD not found …` and the songs run without timbres, silently.
- `-music-fade <milliseconds>` sets how long every music fade of the game takes, and so how long the game stands waiting for one, as the original waits when a level is entered, a document is read, a trigger script or a conversation plays music, a conversation or a film ends, Strahd dies or the creation is left (0 to 60000; the original's 2500; 0: no fade and no wait; `WorldRules.MusicFade`, an engine addition for the acceptance, Thomas, 20.12.2026). It holds for every start of the program and is logged as `[SIM] given on the command line: -music-fade 1000: every music fade takes 1000 ms, and the game waits for it (WorldRules.MusicFade)`; a bad value is logged as a warning and the original's 2500 stay.
- A build opens in a window of 1280 × 800 of the screen's pixels (four times the original's 320 × 200), not in full screen, and the window can't be resized (Project Settings > Player > Resolution: *Fullscreen Mode* Windowed, `fullscreenMode: 3`, `resizableWindow: 0`). Until 21 December 2026 the default was full screen (`fullscreenMode: 1`): on a computer that had never run the engine it opened in full screen, and in the Windows VM there was no way out but Alt+Enter. Alt+Enter no longer switches to full screen either (*Allow Fullscreen Switch* off, `allowFullscreenSwitch: 0`; owner's choice, 21.12.2026), so a remembered full screen can't come back that way; this holds in the games too. Unity remembers the window's mode and size per user (macOS `~/Library/Preferences/com.github.wittchen.dreamforge.plist`, Linux `~/.config/unity3d/wittchen/DreamForge/prefs`, Windows the registry under `HKEY_CURRENT_USER\Software\wittchen\DreamForge`, keys `Screenmanager …`), also from `-screen-…` on the command line, and keeps the build's defaults beside them (`… Default`); when a build's defaults differ from those, it takes the new defaults once. Tried on thor on 21.12.2026 on an invisible display of 2560 × 1440: the Linux build with nothing remembered opened a window of 1280 × 800; the build before the change opened in full screen (`requesting fullscreen 2560 x 1440`), and the new build started after it with that remembered state opened in the window again; the Windows build in a new Proton prefix opened a window of 1280 × 800 in the middle of the screen. On a display of double density (Retina) the window is half as big in points (640 × 400); not tried on macOS.
- Unity's `-screen-width <w> -screen-height <h>` set the window's size in the screen's pixels, not in the points macOS lays windows out in: on a display of double density (Retina) the window comes out half as big. `-screen-width 1600 -screen-height 1000` gave a window of 800 × 500 points there (measured December 2026); for 1600 × 1000 points give `-screen-width 3200 -screen-height 2000`, e.g. `DreamForge.app/Contents/MacOS/DreamForge -game strahd -level 9 -cell 23,66 -facing 90 -screen-fullscreen 0 -screen-width 3200 -screen-height 2000`.
- The player looks for `data-path.txt` as in section 2: `DREAMFORGE_DATA_PATH`, or `persistentDataPath`, which is `~/.config/unity3d/wittchen/DreamForge/` on Linux and `~/Library/Application Support/wittchen/DreamForge/` on macOS (company `wittchen`, product `DreamForge`, bundle id `com.github.wittchen.dreamforge`; before December 2026 the folder was `DefaultCompany/Unity_DF_Alternative/`, so move a `data-path.txt` from there). The log (`Player.log`) is in the same folder on Linux and in `~/Library/Logs/wittchen/DreamForge/` on macOS. Read it, or a log named with `-logFile`, after the program has quit normally: a run ended by a signal left 5120 bytes without its last lines (observed on macOS, December 2026; buffering is assumed), so it can't be read along while the game runs.
- The engine's settings (`settings.json`, so far only mouse look) are in the same `persistentDataPath` folder, also when you play in the editor (on macOS `~/Library/Application Support/wittchen/DreamForge/`). The game list's settings row writes the file; without it the engine behaves as the original. What it holds: [architecture.md](architecture.md#settings-and-data).
- A game on the simulation (*Strahd*) saves into its own folder `persistentDataPath/<game>/` (on macOS `~/Library/Application Support/wittchen/DreamForge/strahd/`, also from the editor): `SAVE00` the quick save, `SAVE01` to `SAVE10` the slots of the save screen, each with `SAVE.DAT` and a `LEVnnn.DAT` per level visited, in the original's format. A slot that folder lacks is read from the game's own folder (the one with `INIT`), so the game's start save shows in slot 1 until you save there; the game's folder is never written. To use a save in DOSBox, copy its `SAVEnn` folder into the game's folder; to load one from DOSBox, copy it here. Tried in both directions on 21.12.2026 ([tools.md](tools.md#checking-against-the-original-in-dosbox-staging)); back up the game's own `SAVEnn` first, above all `SAVE01`, the game's quick-start save the engine starts from, or copy only into a slot number the game's folder does not have.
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

## 7. Unity version

The project is on **Unity 6000.7.1f1** (6.7 LTS, the last Unity on Mono; `ProjectSettings/ProjectVersion.txt`) since 21 December 2026, for all three games. Before that it was on 6000.3.29f1, which the original project's author had set on 25 November 2026; the owner decided to switch after the stage of films and credits, for the Windows build. The research further down (as of 10 December 2026) is from before the switch.

### The switch to 6.7 (21 December 2026)

- **How:** one jump from 6000.3.29f1, without the versions between (Unity advises going step by step; the jump went through). Unity opened the project once in batch mode (6 minutes 23 seconds, with a copy of the old `Library/`), with no compile error and no warning. The first player builds afterwards took 13, 21 and 19 minutes (macOS, Linux, Windows; shaders and the platform switch), later ones 4, 1.5 and 2.5 minutes.
- **Packages Unity moved:** Input System 1.20.1 to 6.7.0 (now a core package with the editor's number), URP 17.3.0 to 17.7.0, Timeline 6.7.0, uGUI 2.7.0, Test Framework 1.9.0, Multiplayer Center 3.0.0, the IDE packages; new built-in modules (localization, physics core 2D, sprite mask, timeline foundation, …), the VR module is gone. *MCP for Unity* (`#main`) and Steamworks.NET 2025.165.0 stayed at their locked commits.
- **Settings Unity rewrote:** new fields in `GraphicsSettings`, `URPProjectSettings`, `EditorBuildSettings`, `PackageManagerSettings`, the URP global settings and the two volume profiles; new files `ProjectSettings/PhysicsCoreProjectSettings2D.asset`, `ProjectAuditorSettings.asset`, `UIToolkitProjectSettings.asset` and `ProjectSettings/Packages/com.unity.dedicated-server/ContentSelectionSettings.asset`. `ProjectSettings/PackageManager.policy`, which the upgrade guide names as new, was in the project already and stayed unchanged. The first build also writes `ProjectSettings.asset` in 6.7's format (serialized version 28 to 32); the builds' by-products are in section 5.
- **What changed in the code:** only the build guard, and the new Windows target (`PlayerBuild.Windows64`). Engine diagnostics are no longer kept in `UnityConnectSettings.asset` but per build profile, and the Windows profile has them on from the start; the guard reads them through `EngineDiagnosticsSettings.enabled` and the build switches to its target first (section 5). The editor stays on the target of the last build; File > Build Profiles switches back.
- **Checked in the editor (21 December 2026):** the *MCP for Unity* bridge works (`execute_code`; after a reload of play mode it moved to port 6401 when 6400 was not free yet); *Strahd*'s intro with its film, then level 22 with the 3D view, figures and a fight; sound measured, not heard: `OnAudioFilterRead` keeps rendering (48000 Hz, the frame counter grows) and the last rendered block carried signal in all its samples, music and a sample playing, with the editor's output muted. The runtime check without Unity (`tools/runtime_check`) builds against 6000.7.1f1's player DLLs with no error or warning, and the tests (`dotnet test`) are unchanged.
- **Windows build:** `Builds/Windows64/DreamForge.exe`, 132 MB in 223 files (Linux 143 MB, macOS 141 MB). Since 6.7 the Windows player links the Visual C++ runtime dynamically, and the build carries it beside `UnityPlayer.dll`: `vcruntime140.dll`, `vcruntime140_1.dll`, `vcruntime140_threads.dll`, `msvcp140.dll`, `msvcp140_1.dll`, `msvcp140_2.dll`, `msvcp140_atomic_wait.dll`, `msvcp140_codecvt_ids.dll`, `concrt140.dll` (about 1.7 MB); with it come `DirectML.dll`, `dstorage.dll`, `dstoragecore.dll` and `D3D12/D3D12Core.dll`. A copy passed on needs all of them. The build carries `steam_api64.dll` (`DreamForge_Data/Plugins/x86_64/`) and `com.rlabrecque.steamworks.net.dll`: the Steam module itself is left out of Windows builds by its assembly definition, but the package Steamworks.NET is not; such a build is for your own use (section 4, NOTICE). Its `mscorlib.dll` keeps `Microsoft.Win32.Registry`, which the first-time setup reads (docs/first-time-setup.md); nothing is stripped there. The release build for Windows (section 5) has run on Windows since: installed in a Windows 11 VM without a graphics card and under Proton on thor (21 December 2026; [distribution.md](distribution.md#tried)).
- **Not checked yet:** Steamworks.NET's open issue #791 (since 6000.5 the macOS editor would not find `steam_appid.txt`; only the editor path reads it, `SteamPresence.cs`); the Windows player on a Windows machine with a graphics card (the release build ran in a VM and under Proton, above); the macOS player started from these builds (only in the network probe's silent start, section 5), and the plain Linux one (the Linux release build ran as an AppImage, [distribution.md](distribution.md#tried)); whether the Windows and Linux builds open network connections (`tools/net_probe.sh` runs on macOS only); a build profile of its own or the server subtarget stopping the build (compiled and built, never set off).
- **Next:** Unity 7 replaces Mono with CoreCLR (expected early 2027); 6.7 brings the Project Auditor's "Migrate to CoreCLR" for that step.

### Versions

| Version | Kind | Released | Supported until |
|---|---|---|---|
| 6.0 | LTS | 29 April 2024 | October 2026; Enterprise/Industry one year more |
| **6.3** | LTS | 4 December 2025 | **December 2027**; Enterprise/Industry one year more ([endoflife.date](https://endoflife.date/unity): 4 December 2028 extended) |
| 6.4 | Update | 18 March 2026 (endoflife.date) | ended 17 June 2026 (endoflife.date) |
| 6.5 | Update | 15 June 2026 (endoflife.date) | ended 31 August 2026 (endoflife.date) |
| 6.6 | Update | 1 September 2026 | until 6.7 arrives ([forum](https://discussions.unity.com/t/unity-6-6-is-now-available/1735357)) |
| 6.7 | LTS | dates differ: [forum announcement](https://discussions.unity.com/t/unity-6-7-lts-is-now-available/1743329) 4 December 2026, [release notes of 6000.7.0f1](https://unity.com/releases/editor/whats-new/6000.7.0f1) 9 December 2026 | "two-year LTS", Enterprise/Industry one year more; no date given (about the end of 2028 is our own arithmetic, not Unity's) |
| 7.0 | Alpha | announced in the forum; release "planned for early 2027" per [80.lv](https://80.lv/articles/unity-6-7-lts-is-out-now-with-real-time-bounce-lighting-without-baking) | – |

Sources: [Unity 6 releases](https://unity.com/releases/unity-6), [support page](https://unity.com/releases/unity-6/support), [6.3 LTS blog](https://unity.com/blog/unity-6-3-lts-is-now-available).

- **Newest 6.3 patch:** 6000.3.30f1 of 3 December 2026 ([release notes](https://unity.com/releases/editor/whats-new/6000.3.30)): Package Manager fixes, a particle prewarm fix and two Android issues. Whether later 6.3 patches came out is not confirmed.
- **Unity's advice** (support page): LTS for live games and for teams that want to fix a production version; update releases are "the preferred choice for new and mid-cycle productions". The 6.3 blog also recommends 6.3 LTS for teams that settle on one version.
- **6.4 to 6.6 are no sensible target:** their support has ended or ends with 6.7. Unity calls 6.7 the run-up to Unity 7.

### What a move to 6.7 would bring

Only what touches this project (URP, own shaders, IMGUI, macOS and Linux, Steam):
- **Shorter shader builds (6.7):** URP uses dynamic branching for more keyword sets instead of one variant per combination; Unity names 30–70 % shorter clean builds "depending on the project", plus a new "Fast Build" setting for compatible shaders ([what's new in 6.7](https://docs.unity.com/en-us/engine/6000.7/manual/whats-new/unity67.md)). Whether it helps the engine's own shaders with `shader_feature_local` is unclear.
- **Steam build profile (6.7):** profiles for Steam on top of Windows, macOS or Linux; saves only the hand work of setting up profiles.
- **Shader constants per build profile (6.5):** a value per platform without shader variants; useful only if platform differences are solved by keywords.
- **Longer support:** about the end of 2028 instead of December 2027 (own arithmetic).
- **Nothing found** for IMGUI (no additions or removals in the upgrade guides 6.4–6.7 or what's new 6.6/6.7), the Linux player or the Apple Silicon editor. Intel macOS is deprecated from 6.5 on (no effect on Apple Silicon). Bug fixes in the 6.4–6.7 release notes were not evaluated.

### Risks

**System requirements** ([6.3](https://docs.unity.com/en-us/engine/6000.3/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements), [6.7](https://docs.unity.com/en-us/engine/6000.7/manual/get-started/install-and-upgrade/getting-started-installing-unity/system-requirements.md)): the editor needs macOS Ventura 13 or later, the Linux player Ubuntu 22.04 or 24.04, both the same in 6.3 and 6.7. The Linux editor moves from Ubuntu 22.04/24.04 (6.3) to 24.04/26.04 (6.7); that matters only when working in the editor on Linux.

**Documented changes from 6.3 to 6.7 that may touch the project** (upgrade guides [6.4](https://docs.unity.com/en-us/engine/6000.7/manual/upgrade-guides/upgrade-guide-unity64.md), [6.5](https://docs.unity.com/en-us/engine/6000.7/manual/upgrade-guides/upgrade-guide-unity65.md), [6.6](https://docs.unity.com/en-us/engine/6000.7/manual/upgrade-guides/upgrade-guide-unity66.md), [6.7](https://docs.unity.com/en-us/engine/6000.7/manual/upgrade-guides/upgrade-guide-unity67.md); [what's new in 6.6](https://docs.unity.com/en-us/engine/6000.7/manual/whats-new/unity66.md)). None of them has been checked against the code:
- 6.4: URP's Compatibility Mode for custom render passes is gone (`URP_COMPATIBILITY_MODE` dropped), Render Graph is required. Matters only for own `ScriptableRenderPass` classes.
- 6.4: `Object.Destroy` now calls `OnDisable` on all descendants, not just the object and its direct children; workarounds in code lead to double calls. The engine has `OnDisable` methods (for example `Billboard`, `FigureCards`, `SpriteViews`, `MouseControls`).
- 6.4: the asset database reimports dependants only when a dependency's result changes; custom importers or postprocessors may need explicit dependencies.
- 6.5: the `InstanceID` APIs are obsolete and `EntityId` is 8 bytes: code using `GetInstanceID()` as an `int` no longer compiles. MCP for Unity fixed this in v9.6.8.
- 6.5: Unity ships `System.Text.Json` and others itself; own copies are dropped (Newtonsoft is not mentioned).
- 6.5: the built-in render pipeline is deprecated (the project uses URP); Render Pipeline Core no longer depends on uGUI (`com.unity.ugui` is in the manifest anyway).
- 6.6: dynamic batching is obsolete; `UNITY_64` and `DEVELOPMENT_BUILD` are deprecated (warning in 6.6, compile error in 6.8); release builds no longer carry SRP debug shader variants; surface shader code generation uses the "caching preprocessor" (the engine's own shaders are probably HLSL for URP, not checked).
- 6.6: YAML format: line wrapping in YAML files is off and the "Reduce Version Control Noise" option is gone. Unity warns that YAML files may change without edits and recommends `ForceReserializeAssets`. For the fork that means large diffs in scenes and assets against the original project.
- 6.7: a new `ProjectSettings/PackageManager.policy` appears on first open ("Commit this file"); diagnostic data is on by default for projects linked to Unity Cloud (profiles that used the project default are set to "Enabled"); diagnostics settings move into build profiles.
- Unity advises upgrading "sequentially from one major version to the next", with version control as the backup, and checking package compatibility ([upgrade page](https://docs.unity.com/en-us/engine/6000.7/manual/upgrade-guides/upgrade-project.md)). Users in the 6.7 LTS forum thread report a hanging Project Auditor, uGUI changes, many assets needing a resave and slower script compilation (about 24 s instead of 10 s): user reports, not Unity statements.
- Which other files a version change rewrites (`ProjectVersion.txt`, `packages-lock.json`, the rest of `ProjectSettings`) no guide says; the test would be upgrading a copy of the project.

**Packages:**
- **MCP for Unity** ([CoplayDev/unity-mcp](https://github.com/CoplayDev/unity-mcp)): the project follows its branch `#main`, not a tag (`Packages/manifest.json`), so it moves with the branch. The README names "Unity 2021.3 LTS → 6.x", not 6.7. The last release, v10.3.0 (4 October 2026), fixes an `InstanceIDToObjectCompat` error in 6000.6; no release note mentions 6000.7. The first page of open issues has nothing on 6.4–6.7 (later pages not read). Behaviour on 6.7 unverified.
- **Steamworks.NET** 2025.165.0 ([rlabrecque/Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET)): the README names no Unity versions; it builds against the Steamworks SDK 1.65 for Windows, macOS and Linux. Open issues: [#791](https://github.com/rlabrecque/Steamworks.NET/issues/791) "steam_appid.txt not found in Unity 6000.5 on macOS" (10 July 2026, unanswered; claims that from 6000.5 on the working directory is inside the `.app` bundle instead of next to it; a single report, not confirmed by Unity; would affect the editor's `steam_appid.txt` handling in section 4 on a macOS build); #804 "UNITY_64 removal" (24 November 2026, state and content not readable; fits the `UNITY_64` removal in 6.8); #802 "Warnings on unity 7"; PR #800 "Refactor STEAMWORKS defines for Unity 7000 or newer" (merged 27 October 2026).
- **The other packages** (URP, Input System, uGUI, Test Framework, AI Inference) come with the editor; Unity advises updating them on upgrade, no compatibility list found. The 6.7 docs link the Input System as "inputsystem@6.7" (the project has 1.20.1); whether the numbering changes is not cleared up.

**Licence (Unity Personal):**
- The runtime fee for games was cancelled "effective immediately" on 12 September 2024 ([blog](https://unity.com/blog/unity-is-canceling-the-runtime-fee)); the [Personal page](https://unity.com/products/unity-personal) names none.
- Personal is for less than 200,000 USD revenue and funding in the last 12 months; the splash screen is optional since Unity 6.
- Unity 6 requires accepting the Editor Software Terms of 10 October 2024 ([terms update](https://unity.com/blog/terms-update-runtime-fee-cancellation)). No change between 6.3 and 6.7 was found, but the current full terms were not read: that is not a statement that there is none.
- Apart from cost: 6.7 collects diagnostic data by default for projects linked to Unity Cloud. Whether this project is linked is unknown.

### The options (10 December 2026, before the switch)

- **A. Stay on 6000.3.29f1**, **B. a later 6.3 patch**, **C. 6.7 LTS**, **D. an update release (6.4–6.6)**. The research judged A the cleanest at the time; the owner chose C on 21 December 2026, for the Windows build of the engine passed on (above).

## Without the engine

The [tools](../tools/README.md) take paths on the command line and don't read `data-path.txt`.
