# Tools

Python 3, standard library only. Run them with `python3 -I`. They read your own game files and write only where you tell them to.

**Keep the output out of this repository.** Extracted pictures and dumps are game content.

| Tool | Purpose |
|---|---|
| `iso_extract.py IMAGE OUT [--list]` | Extract an ISO 9660 image, such as the GOG disc images. `OUT` has to be new or empty; exit 1 at a name that would lead out of it, two entries of one name or a file in several pieces |
| `res_list.py RESFILE [--no-header]` | The directory of a RES file as a table: index, offset, size, kind, `EH` type, header length, compression, unpacked size. Prints no entry contents. Its rows are those of the engine's `ResDirectoryLogger`, so the two can be diffed. Any of the games |
| `res_sprites.py RES OUT --colors COLORS [--palette N]` | 2D pictures to indexed PNG |
| `res_fonts.py RES [--out DIR --colors COLORS] [--hash]` | Fonts (type 2): glyph sheets and width tables; `--hash` for cross-checking the engine |
| `res_textures.py RES4 OUT --colors COLORS [--palette N]` | Walls and floor/ceiling tiles to PNG |
| `res_shapes.py RES OUT --colors COLORS [--palette N] [--canvas-h 128] [--crop]` | Column shapes to RGBA PNG (`--canvas-h 128` for *Strahd*) |
| `res3_groups.py SHAPES OUT --gamedir [GAME=]DIR [--names CSV]` | Sort exported shapes by type, frame and view. With `GAME` it checks that `NPCS.DAT` has that game's record size; without it the layout is told from `NPCS.DAT` |
| `overview_sheet.py KIND_DIR OUTPREFIX` | Labelled contact sheets of the groups |
| `dfa_dump.py info\|check\|frames\|raw ...` | `.DFA` cutscenes (*Menzoberranzan*, *Stone Prophet*) |
| `anm_dump.py check\|frames ...` | `.ANM` cutscenes (*Strahd*) |
| `level_dump.py [GAME=]GAMEDIR check\|level N\|map N\|textures\|savelev FILE` | Levels and saved levels of *Menzoberranzan* (the default) or *Stone Prophet* (`prophet=`). `textures` gives *Stone Prophet*'s desert a further line for each of its 16 regions, from `LEVINFO` |
| `save_dump.py [GAME=]SAVE.DAT [--all]` | Party and built-in characters (fields only) of *Menzoberranzan* (the default) or *Stone Prophet* (`prophet=`) |
| `level_cross.py GAME=DIR ...` | Check `LEVELS.DAT` of any of the games |
| `script_cross.py check\|table GAME=RES9 ...` | Check the dialogue scripts' structure (no text) |
| `hd_upscale.py HD_FOLDER --models DIR [--game KEY] [--neighbours FILE] [--heads FILE] [--smooth] [--workers N] [--force]` | Redraw the engine's HD export on a finer pixel grid, 3× for `RES4` (speckled surfaces 2×) and 2× for the rest, in the original's own colours, transparency kept (fonts left out). **Not stdlib-only:** needs PyTorch with GPU support (CUDA on NVIDIA, ROCm on AMD), `spandrel`, `numpy`, `Pillow` and three model files. See [../docs/hd-textures.md](../docs/hd-textures.md#upscaling-the-exports) |

`GAME` is `strahd`, `menzo` or `prophet`. Formats are described in [../docs/formats/](../docs/formats/README.md).

## Picture probes

C# console programs, not Python: they reference `dotnet/DreamForge.Tests` and find the game files through `data-path.txt` as the tests do.

| Tool | Purpose |
|---|---|
| `picture_probe/spellbooks/`, `picture_probe/automap/` | Draw a 2D screen of *Strahd* (spell screens, map screen) from your game files with the fork's drawing code, to settle position, size and colours on a picture before the screen is built. Run them through `dotnet_lock.sh`; the PNGs are game content. See [picture_probe/README.md](picture_probe/README.md) |

## HD packages

`hd_package/` packs a game's finished HD pictures (an HD folder as `hd_upscale.py` fills it) into the package the game list offers as *Get HD pictures*, locked with the original's own entries, and checks it ([../docs/hd-textures.md](../docs/hd-textures.md#package-format)). C#, with the engine's own code for the format; the game files come from `data-path.txt` as for the engine. It writes the file named in the game's profile into `OUT_FOLDER`, unpacks it into a temporary folder, compares every picture point by point, and prints size, SHA-256 and number of pictures as the line for the profile. Exit code 0 only when every picture came out right. The packages hold game art, though locked: keep them out of this repository (`.gitignore` knows `*.dfhd`).

```bash
tools/dotnet_lock.sh taskpolicy -b nice -n 15 dotnet build tools/hd_package -m:1
taskpolicy -b nice -n 15 dotnet tools/hd_package/bin/Debug/net11.0/HdPackageTool.dll menzo HD_FOLDER OUT_FOLDER
```

## German texts

`game_text/` takes the texts of *Menzoberranzan* and *Stone Prophet* through their translation: `read` lays them out as sheets, `check` measures what was filled in with the game's fonts, `build` writes the file the game reads, `package` locks it into the package the game list offers and opens that again as a check ([../docs/translation.md](../docs/translation.md)). C#, with the engine's own word wrap, layouts and file classes; the game files come from `data-path.txt` as for the engine and are only read. It writes into the folder beside the game's named after it with `_de` and nowhere else (`package`: into the folder you name), never over something filled in, and prints numbers only. The sheets hold game text and the package the translation: never copy them here. Exit code of `check` and `build` 0 only when nothing is wrong or missing; `build` writes the file all the same, with what is right.

```bash
tools/dotnet_lock.sh dotnet build tools/game_text -m:1
dotnet tools/game_text/bin/Debug/net11.0/GameTextTool.dll read menzo
dotnet tools/game_text/bin/Debug/net11.0/GameTextTool.dll check menzo blatt-03
dotnet tools/game_text/bin/Debug/net11.0/GameTextTool.dll build menzo
dotnet tools/game_text/bin/Debug/net11.0/GameTextTool.dll package menzo OUT_FOLDER
```

## Save probe

`save_probe/` writes a save of *Strahd* at a chosen place, for comparisons with the original in DOSBox and for hand checks where the app's `-level`/`-cell`/`-facing` start is not enough (a quest flag, the time of day). It starts there as the app does, closes the arrival's pages, sets the flags and time, saves with the fork's save code and loads the slot back as the check, printing one line (level, cell, facing, time, flags, file sizes). `OUT` is required and a slot already in it is never overwritten; keep it outside this repository and out of a game folder you play from, as the slot is game content. Same build and lock as the picture probes, the arguments are in its `Program.cs` header. *Menzoberranzan* and *Stone Prophet* are not in it.

```bash
tools/dotnet_lock.sh taskpolicy -b nice -n 15 dotnet build tools/save_probe -m:1
tools/dotnet_lock.sh taskpolicy -b nice -n 15 dotnet run --no-build --project tools/save_probe -- OUT 7 "LEVEL 10 AT THE DOOR" 10 13 53 270 [--flag 0x3e] [--time 22:00]
```

## Getting the games from Steam

`steam-holen.sh STEAM_USER` (macOS, zsh, needs SteamCMD, e.g. `brew install steamcmd`) downloads the Windows versions of the games you own on Steam to `~/Spiele/dreamforge/`: the main app 1904560 (*Ravenloft Series*: *Strahd's Possession* and *Stone Prophet*) to `ravenloft/`, the main app 1904530 (*Menzoberranzan*) to `menzo/`. Only the main apps can be installed; their depots bring the DLCs you own. The first login asks for the password and a confirmation in the Steam app; after that SteamCMD uses the saved login. SteamCMD runs with a home folder of its own, `~/Spiele/dreamforge/.steamcmd-home`: with the normal home it shares `~/Library/Application Support/Steam` with the Steam client and overwrites the client's library list. Then point `data-path.txt` at the folders ([../docs/data-setup.md](../docs/data-setup.md#2-write-data-pathtxt)).

## Development helpers

These don't read game files.

| Tool | Purpose |
|---|---|
| `runtime_check/RuntimeCheck.csproj` | Compiles `Runtime/` (with `Dev/`) without the editor, against Unity's player assemblies; `dotnet test` doesn't. Build `dotnet/` first. It uses the `Library/` of its own checkout (only one where the editor has compiled has one), so for a worktree or an export pass that tree as `Wt`: `dotnet build -m:1 tools/runtime_check -p:Wt=<worktree>`. `UnityLibrary` and `UnityEditor` override the other paths |
| `ymfm_ref/` | Makes the reference hashes of the OPL core's tests from ymfm itself: compiles revenloft-re's unchanged ymfm copy locally (into the ignored `build/`, never into the repository), renders the eleven register scripts of `OplChipTests` and compares with the C# port. See [ymfm_ref/README.md](ymfm_ref/README.md) |
| `p32probe/p32probe.c` | C, for Linux x86-64: `gcc -O0 -no-pie -o p32probe p32probe.c && ./p32probe`. Checks whether a machine gives revenloft-re's 64-bit SDL program the low memory it needs (the 768 MB arena by `MAP_32BIT` and the image without PIE, all below 2 GB); exit 0 when it does. Only needed if revenloft-re is to be built as a reference program again, see [../docs/tools.md](../docs/tools.md#key-findings). Its folder's `.gitignore` lets the file in, as the repository ignores `*.c` |
| `dotnet_lock.sh COMMAND...` | Runs the command under one lock shared by all checkouts on this computer, so builds and test runs go one after another: `tools/dotnet_lock.sh dotnet test -m:1 dotnet/DreamForge.Tests`. Passes the exit code on; after `kill -9` remove the lock with `rmdir "${TMPDIR:-/tmp}/dreamforge-dotnet.lock"` |
| `gegenprobe.py FILE --filter FILTER --swap OLD NEW [--swap OLD NEW ...]` | Counter-check: does a test go red when the code it is meant to hold breaks? Each `--swap` replaces `OLD` (exactly once in `FILE`, taken literally; line breaks with the shell's `$'...\n...'`) by `NEW`, runs the tests `FILTER` selects through `dotnet_lock.sh`, throttled, and puts `FILE` back byte for byte from its own copy, never through git, so uncommitted changes in it survive; also on errors, Ctrl+C, SIGTERM and SIGHUP. First the tests run once on the unchanged file and must pass (`--no-baseline` skips that). Per probe: *red* with the failed tests, *GREEN* (every selected test ran and passed: the tests don't hold it, or the swap changes nothing, such as a shift smaller than one original pixel or a condition the games' data never meets), *SKIPPED* (some did not run), *NO BUILD*, *FAILED* or *HUNG* (after `--timeout`, default 900 s), the last four no evidence. Exit 0 when every probe was red, 1 otherwise, 2 for usage errors, an `OLD` not found exactly once or a red baseline. The copy also lies under `$TMPDIR/gegenprobe/`; after a `kill -9` the next call names it and refuses to start until it is put back and removed |
| `net_probe.sh [--allow-github] APP SECONDS LOGDIR [ARGS...]` | macOS: checks whether a player build opens network connections. Starts the app muted, windowed and throttled, with the game data from the `data-path.txt` at the root of the checkout (`DREAMFORGE_DATA_PATH`; without the file it stops with exit 5) and with Steam off (`DREAMFORGE_STEAM=0`; a player build has the Steam module on by default, which talks to the local Steam client); unless `ARGS` name a game it adds `-game strahd`. Automatic runs (by a session, while someone works at the Mac) pass `-batchmode`, so that no window comes to the front. It lists its sockets and those of its child processes once a second with `lsof` (after a positive probe on a test listener), and a helper does so about 20 times a second for the app and every process below it (`connections.txt`, `watcher.txt`); it takes one count from `nettop`, which knows only sockets still open, then quits the app the regular way and waits for its exit code (a run with `-batchmode` has no window for that, so a SIGTERM follows after 30 s; an app that ignores that too is killed, exit 4). Exit 0 when no socket was seen, 1 when one was, 3 when a positive probe failed, 5 without `data-path.txt`, 6 when the run proves nothing (the app ended early, `nettop` failed, the helper gave no verdict). A connection shorter than about 50 ms can still slip through; the polls, sockets and the app's own log go to `LOGDIR`. With `--allow-github`, for an installed release build: no `-game` is added, so the game list opens and looks for updates, and only TCP to port 443 of GitHub's addresses is allowed (`allowed.txt`), as in `net_probe_linux.py`; exit 1 then for any other peer or a listening socket. Another call to GitHub looks the same as the update check, so read `connections.txt`. See [../docs/data-setup.md](../docs/data-setup.md#5-player-builds) |
| `net_probe_linux.py [--allow-github] EXE SECONDS LOGDIR [ARGS...]` | Linux: the same check for a Linux player build or AppImage. It needs a display (`xvfb-run -a` for a run nobody sees), starts the app muted and throttled with Steam off, without adding `-game`, so the game list opens and an installed release build checks for updates, and ends it with SIGTERM. Every 5 ms it reads the sockets of the app and its child processes straight from `/proc` (after a positive probe on a socket of its own); polling `ss` from a shell missed the update check's short connections. Without `--allow-github` every TCP or UDP socket counts (exit 1); with it only TCP to port 443 of GitHub is allowed (its address ranges from `https://api.github.com/meta` and the addresses of its API and download hosts), and DNS on a loopback address. Exit 4 when the app ignored the SIGTERM and was killed, 5 when it ended early, 6 when the system refused to show a process's files or sockets. See [../docs/distribution.md](../docs/distribution.md#updates-in-the-engine) |
| `app_driver/drive.sh start APP FOLDER [ARGS...]`, `... send FOLDER PID COMMAND...` | macOS: steers a player build without a mouse, for what only a build shows (such as the new start after quitting a game chosen in the list). Before the one test build copy `app_driver/KlickTestDriver.cs` to `Unity_DF_Alternative/Assets/DreamForge/Runtime/Launcher/`, and take it out after it with the `.meta` Unity made: never commit it there, never pass such a build on. It reads commands from a file and answers in another (list of commands at its top); pointer and mouse button go through the game's own click areas, while `play` and `leave` only call what the list's *Play* button and a game's quit call. The app runs muted, throttled, with Steam off and a player's folder of its own; its new process after a way back to the list comes to the front by itself |
| `release_icon.svg` | Source of the release builds' app icon `Unity_DF_Alternative/Assets/DreamForge/Editor/ReleaseIcon.png` (drawn for the engine, no picture of a game). To make the PNG anew: `qlmanage -t -s 1024 -o <folder> tools/release_icon.svg`, then cut out the rounded square, as QuickLook fills the corners: `magick -size 1024x1024 xc:black -fill white -draw "roundrectangle 64,64 959,959 190,190" mask.png` and `magick <folder>/release_icon.svg.png mask.png -alpha off -compose CopyOpacity -composite ReleaseIcon.png` (ImageMagick alone draws the gradients wrong). See [../docs/data-setup.md](../docs/data-setup.md#5-player-builds) |
| `velopack/pack.sh win\|linux\|osx VERSION BUILD OUTPUT` | Packs a release build with Velopack's `vpk` into an installer, a full package and, when the previous version's full package lies in `OUTPUT`, a delta package; for Windows it first builds the start program `velopack/launcher.c` with mingw-w64 and puts it in place of Unity's `DreamForge.exe`. It refuses a build with a file of Steam, a folder not to be shipped, a path of the building machine in a file or link, a version that isn't three numbers (a pre-release part may follow) or not the build's, and for Windows a `DreamForge.exe` that is a link. For macOS `BUILD` is the `DreamForge.app`; vpk signs it again ad hoc, the script refuses a version macOS doesn't take (more than three numbers, a pre-release) and stops when the app in the installer or in the full package (unpacked as Velopack's updater does) doesn't pass `codesign --verify --deep --strict`. See [../docs/distribution.md](../docs/distribution.md) |
| `velopack/unity_exe.py EXE FOLDER` | Reads the exports (GPU choice, Direct3D 12 Agility SDK) and the manifest of Unity's Windows player exe into `FOLDER` (`unity_exports.h`, `launcher.manifest`), for `launcher.c`; `pack.sh` runs it on Unity's exe and on the start program and compares. Stops when the exe exports something it doesn't know |
| `word_merge.py FILE` | Merges conflict blocks word by word, for files with one paragraph per line such as `docs/architecture.md`. Needs the base in the blocks: `git checkout --conflict=diff3 -- FILE` first (discards hand edits in that file). Exit 0: merged and written; 1: the same word changed on both sides, file untouched, blocks listed by line; 2: blocks without base or broken markers |
