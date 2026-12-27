# First-time setup

The engine can set a game up by itself instead of asking the player to extract the CD image and write `data-path.txt` by hand ([data-setup.md](data-setup.md), sections 1 and 2). This page describes the Unity-free core that does it and the game list's line that calls it (`Runtime/Launcher/GameLauncher.cs`, section *The screen*).

The core reads the player's game folders and never writes to them. It writes only two things: the CD's parts, into a folder the host passes for them, and the `data-path.txt` the host names.

## The parts

| Code | Layer | What it does |
|---|---|---|
| `Formats/IsoImage.cs` | Formats | Reads an ISO 9660 image (`game.iso`, `GAME.ISO`, GOG's `game.gog`/`gog.game`): the primary volume descriptor's folder tree and each file's bytes, like `tools/iso_extract.py`. Joliet, Rock Ridge and UDF names are not read; the games' images don't need them. The image is untrusted: sectors, sizes, nesting and names are checked, and a broken image throws `InvalidDataException`, as does one the reader would read wrongly (blocks of another size than 2048 bytes, extended attribute records, interleaved files). |
| `Simulation/Files/ValveKeyValues.cs` | Simulation | Reads Valve's KeyValues text (`libraryfolders.vdf`, `appmanifest_<appid>.acf`). |
| `Simulation/Files/SteamLibraries.cs` | Simulation | Finds Steam's folders, its libraries and an installed app's folder. |
| `Simulation/Files/SteamLauncherCatalog.cs` | Simulation | Reads the catalog of the launcher in Steam's collections (`Launcher/contents.json`) with a small JSON reader. |
| `Simulation/Files/GameSetup.cs` | Simulation | Finds a game's files on Steam or in a chosen folder, unpacks the CD's parts and writes `data-path.txt`. |
| `Simulation/Files/DataPaths.cs` | Simulation | `Merge` and `Save`: the writer that goes with the reader `Parse`. |
| `Simulation/Files/FirstTimeSetup.cs` | Simulation | The game list's way over several games: `Look` finds each game that can't start yet on Steam, `InFolder` in a folder the player chose, `Run` sets the found ones up one after another and stops at the first that fails. |
| `Games/SteamCollections.cs` | Games | The two Steam collections that hold the games, and `Find(profile)`. |
| `Runtime/Launcher/FolderDialog.cs` | Presentation | The system's own folder dialog for *Choose folder*: on Windows the Explorer's *Select Folder* dialog (`IFileOpenDialog`), and the older *Browse For Folder* dialog if that one can't be shown, both owned by the app's window; on macOS `osascript` with `choose folder`; on Linux `zenity`, else `kdialog`. Unity has no folder dialog in a player, and no library is taken for it. |

## Steam

Steam sells each game as a DLC of a collection: *Strahd's Possession* (1904570) and *Stone Prophet* (1904571) of "Dungeons & Dragons: Ravenloft Series" (1904560), *Menzoberranzan* (1904550) of "Forgotten Realms: The Archives - Collection Three" (1904530). The game's own id is `GameProfile.SteamAppId`; the collection's folder holds the files. The release is a Windows one (DOSBox and a Qt launcher); Linux players get it through Proton, with the same layout:

```
<library>/steamapps/appmanifest_1904560.acf         "installdir" names the collection's folder
<library>/steamapps/common/<installdir>/
    Launcher/contents.json                          the launcher's catalog
    games/<game folder>/GAME/<NAME>/                the installed game (CODE.2, RES0 to RES8, ...)
    games/<game folder>/game.iso                    the CD image
```

Where Steam is looked for, in this order (paths as steamlocate-rs and GameFinder use them):

- **Windows:** the registry, `HKEY_CURRENT_USER\Software\Valve\Steam` value `SteamPath`, then `HKEY_LOCAL_MACHINE\SOFTWARE\Wow6432Node\Valve\Steam` and `HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam` value `InstallPath`; then `%ProgramFiles(x86)%\Steam` and `%ProgramFiles%\Steam`; then on every fixed and removable drive (network and CD drives are left out) `Steam`, `SteamLibrary`, `Program Files (x86)\Steam`, `Program Files\Steam`, `Games\Steam`, `Games\SteamLibrary`. The Unity project's API level (.NET Standard 2.1) has no registry types, but Mono's `mscorlib` for Windows has `Microsoft.Win32.Registry` (checked in Unity 6000.3.29f1's `unityjit-win32/mscorlib.dll`), so the core looks it up by name. If a build strips it, the default folders and drives are still searched.
- **Linux:** `$XDG_DATA_HOME/Steam` or `~/.local/share/Steam`, `~/.steam/steam`, `~/.steam/root`, `~/.steam/debian-installation`, Flatpak `~/.var/app/com.valvesoftware.Steam/.local/share/Steam` and `…/data/Steam`, Snap `~/snap/steam/common/.local/share/Steam`.
- **macOS:** `~/Library/Application Support/Steam`. The collections are Windows-only apps, which the Steam client for macOS presumably doesn't install (not tried); there the player chooses the folder, for example the SteamCMD copy from `tools/steam-holen.sh` (data-setup.md, section 1).

Each place with a `steamapps` folder is a library. Its `steamapps/libraryfolders.vdf` and `config/libraryfolders.vdf` list the others: older Steam writes the path as the numbered value itself, newer Steam as `"path"` inside a numbered block. Both forms are read.

### Which folder is English

A collection holds some games in more than one language: the Ravenloft collection has *Strahd's Possession* as `RAV1 - Ravenloft - Strahd's Possession-ENG` and `…-GER`. The engine is written for the English release, and plays the German one of *Strahd's Possession* too (*Two languages* below). The German disc differs: other sizes of `T`, `CODE.2`, `RES9` and `RES10`, and its files lie at the image's root instead of in `RLOFT/`.

The setup doesn't guess from the folder name. It reads the launcher's catalog `Launcher/contents.json`, which the collection's own launcher uses to start the language a player picks. For each game the catalog has its app id (`"ID"`), its collection (`"ParentID"`) and one folder per language:

```
"Ravenloft: Strahd's Possession": { "ID": 1904570, "ParentID": 1904560, "DLC": true,
  "Languages": { "English": "/games/RAV1 - Ravenloft - Strahd's Possession-ENG/",
                 "Deutsch": "/games/RAV1 - Ravenloft - Strahd's Possession-GER/" } }
```

The setup takes the folder named `"English"`. Every collection carries the launcher's whole catalog, other collections' games included, so the first collection that also holds the game's folder counts. A folder the player chooses by hand gets its language from the nearest catalog above it, and a language other than English gives a warning, unless the engine plays that edition.

### Two languages

`GameProfile.Edition` names a game's edition in another language (*Strahd's Possession*: `de`, *Deutsch* in the catalog, and the SHA-256 of its `CODE.2`). Its folders stand in `data-path.txt` under a key of their own, `strahd-de`; its CD folder is `<CD folders>/strahd-de/`, so neither edition touches the other's lines or files.

- **Set up** takes the English edition, and the German one when the catalog has no English folder.
- **The switch *English | Deutsch*** in the list's settings is the language of the whole program ([architecture.md](architecture.md#settings-and-data)). When `data-path.txt` names one edition and the launcher's catalog above its folder has the one in the chosen language whole (`GameSetup.Beside`), choosing the language in the list sets that one up, with the line's progress and *Cancel* as ever. While it is chosen and not set up, after a stop or a choice in a game's menu, the list offers it with *Set up* at every start; games found on Steam go first. After a warning that another `data-path.txt` is read first it isn't started again by itself. After *Set up* has set the English edition up with German chosen, the German one follows by itself. Without the edition only the program's own texts change, and the game's tile says that it starts in the other language. Like *Play*, the switch is off while something runs.
- **The language** is in `settings.json` (`"language": "de"`), also for a start with `-game strahd`. `EngineSettings.GameLanguages` gives it to the games with an edition in it, and `DataPaths.EditionKey` turns it into the key whose folders are read; a language that isn't set up counts as English, and a game that has only the other edition plays that one. Saves, `GAME.OPT` and the HD folder belong to the game, not to the edition.
- **Choose folder** tells the editions by the checksum of `CODE.2`, not by the folder's name, so a German copy without a catalog (GOG) is set up as such. It is offered only while a game can't start: a German copy without a catalog beside an English one that plays has to be named in `data-path.txt` by hand.

## What is unpacked

`install` is the folder that holds `CODE.2`, `cd` the one that holds `RES9` (data-setup.md, section 2). The setup finds the image's folder that holds `RES9` (Strahd's English disc: `RLOFT/`; the other discs: the root). It unpacks everything there whose name the installed folder doesn't have (compared by name, ignoring case; a folder below it whole, or not at all when the installed folder has one of that name) into `<CD folders>/<key>/`. The image's data folder has to share at least one file name with the installed folder, else it is taken for another game's disc and refused. The engine looks in `install` before `cd`, so a file of the same name on the disc would never be read: *Stone Prophet*'s `RES9` differs on the disc, and the installed one counts.

| Game (Steam, English) | Unpacked | Left out (installed) |
|---|---|---|
| *Strahd's Possession* | 21 files, 298 MB: `RES9` to `RES12`, `CINE00.ANM` to `CINE12.ANM`, and `INSTALL.EXE`, `LEV022.DAT`, `MAKSAV.BAT`, `SAVE.DAT` | 47 of the 68 files in `RLOFT/`, among them `RES0` to `RES8`, `CODE.1`, `CODE.2` |
| *Menzoberranzan* | 70 files, 305 MB: `RES9`, `RES10`, `CINE/`, `CGEN/`, the installer's archives | `RES3`, `RES6` |
| *Stone Prophet* | 87 files, 389 MB: `COLORS`, `INIT`, `LEVELS.DAT`, `NPCS.DAT`, `OBJECTS.DAT`, `LEVINFO`, `TABLES`, `SINTAB`, `RES10`, `CINE/`, ... | `RES0` to `RES9`, `README.TXT` |

Measured on odin on 21.12.2026 with the SteamCMD copies of the Windows depots, reached through `FindOnSteam` over a made-up Steam folder whose `libraryfolders.vdf` names a library holding the copies' real `appmanifest` files: all three games then pass `GameCheck` as ready, and a second run keeps every file. Every unpacked file is the same, byte for byte, as `tools/iso_extract.py` extracted it, and the C# file lists of all four images (Strahd in English and German, Menzoberranzan, Stone Prophet) match `iso_extract.py --list`. The only difference is Stone Prophet's volume name, which is padded with zero bytes: Python prints them, C# cuts them off.

Each file goes to `<name>.part` first, is flushed to the disk and moved to its place when it is whole, so a stopped setup leaves no half file. Before unpacking, the setup compares the bytes still needed with the free space of the drive that holds the CD folders.

The setup keeps its own list in the game's CD folder, `setup-inventory.txt`: the image (path, size, volume name) and every file it unpacks, written before the first file. On the next run:

- From the same image, a file whose size is right is kept, and only what is missing or broken is written.
- From another image (another language, another copy), the files of the old list are removed and all files are written anew, since a file of the same size can hold other bytes.
- A file in the folder that the list doesn't name (a save, `GAME.OPT`, files from a hand extraction) stops the setup before it writes anything, so it can never take over a folder of the player's. So does a link to another folder in it.
- Without an image, the game's `cd` line goes from `data-path.txt`, so an old disc's parts aren't mixed with another install.

Names in the image have to be file names on Windows, Linux and macOS alike: printable ASCII without `< > : " / \ | ? *`, no space or dot at the end, no device name such as `CON`. The same file twice (ignoring case) and a target outside the game's CD folder are refused.

## `data-path.txt`

`DataPaths.Save(file, entries, out error, startFrom)` sets `<key>.install` and `<key>.cd`. Lines with these keys get the new path in their place (every such line, since `Parse` reads the last one); an entry whose path is null takes its lines out. All other lines, comments included, stay as they were, and new keys are added at the end. The new text goes to `data-path.txt.part` first and then replaces the old file; a `data-path.txt` that is a link is written through, so the link stays; one that leads nowhere is refused, and nothing is written. One save runs at a time. `DataPaths.Merge` is the same without a file. It refuses a key or path that `Parse` could not read back: an empty one, one that starts or ends with a space, a key with `=` or a leading `#`, a line break in either.

`Install` passes the `data-path.txt` the engine reads now (`DataPaths.Load`) as `startFrom`: a new file starts from its text, so the other games' lines stay readable (in the editor, the file at the top of the repository). If afterwards the engine still reads another file first (`DREAMFORGE_DATA_PATH`), `SetupResult.Warning` says so.

## The interface for the screen

The screen calls only these. None of them throws; every outcome is a value with a sentence for the player. All of them look at the disks, so they belong off the main thread.

```csharp
// Where is the game? One call per profile; null for a game Steam doesn't sell. For several games, find the
// libraries once: SteamLibraries.Libraries(SteamLibraries.Candidates()).
GameSource SteamCollections.Find(GameProfile profile, IReadOnlyList<string> libraries = null)
// The same with everything given (tests, probes): Steam folders or libraries in steamPlaces, null = this computer's.
GameSource GameSetup.FindOnSteam(string key, uint gameAppId, IEnumerable<uint> collectionAppIds, IEnumerable<string> steamPlaces = null,
                                 GameEdition edition = null)
// A folder the player chose: a collection (needs gameAppId), a game's folder, or the installed folder itself. With
// programFile only an installed folder that also holds the game's own program counts (GameProfile.ProgramFile); with
// requiredFiles (GameCheck.RequiredFiles) a copy that lacks one of them, installed and on its image, has a Problem but
// keeps its InstallFolder: the game is there, the copy is not whole.
GameSource GameSetup.FromFolder(string key, string folder, uint? gameAppId = null, string programFile = null,
                                IEnumerable<string> requiredFiles = null, GameEdition edition = null)
// The other edition of a game that is set up, from the catalog above its installed folder; null: there is none.
GameSource GameSetup.Beside(string key, string install, uint gameAppId, GameEdition edition, bool english,
                            string programFile = null, IEnumerable<string> requiredFiles = null)
// The games in a chosen folder: Found (can't start yet, can be set up), Ready (start already, left as they are), Broken
// (there, but the copy can't be set up), and Message, the screen's sentence about what isn't set up.
FolderScan FirstTimeSetup.InFolder(IEnumerable<(SetupGame Game, bool CanStart)> games, string folder,
                                   Func<SetupGame, string, GameSource> fromFolder)

// GameSource: Key, InstallFolder, Image, ProtectedFolder, Language, Origin, Problem (null = can be set up), Warning, CanSetUp
// The sentences for the screen (Problem, Warning, Message) are BothLanguages, English and German; the log takes the English one.

// Set it up. Runs for seconds to minutes. Progress comes on the setup's thread, a new SetupProgress each time; a
// handler that throws ends the setup as Failed. Cancel stops between pieces of 1 MB.
SetupResult GameSetup.Install(GameSource source, string cdFolders, string dataPathFile,
                              Action<SetupProgress> progress = null, CancellationToken cancel = default)

// SetupProgress: File, FileNumber, FileCount, Bytes, TotalBytes
// SetupResult:   Outcome (Done, Failed, Cancelled), Message, Warning, CdFolder, FilesWritten, FilesKept, BytesWritten, Ok
```

Unity passes `persistentDataPath/cd` as `cdFolders` and `persistentDataPath/data-path.txt` as `dataPathFile`, then runs `GameCheck` again. Not `persistentDataPath` itself: `persistentDataPath/<key>` is the player's own folder of the game (`UnityDataPaths.GameFolder`, with the saves, `GAME.OPT` and the automaps), and the engine reads the CD folder as game data. `Install` refuses a CD folder in or around the game's folders or the `ProtectedFolder` (the Steam collection, or the folder the player chose), and a `data-path.txt` inside them.

## The screen

The game list (`Runtime/Launcher/GameLauncher.cs`) has one line for it at the bottom, beside *Saves folder*; the owner accepted the pictures on 21.12.2026 (looking by itself, setting up on a click):

- **Looking** starts by itself when the list opens and a game Steam sells can't start yet and isn't named in `data-path.txt` (`FirstTimeSetup.Wanted`, then `FirstTimeSetup.Look` over `SteamCollections.Find`, Steam's libraries read once). It only reads Steam's lists. A game whose `data-path.txt` lines exist is never offered, so a player's own line (a copy on a drive that isn't plugged in) is never replaced; its tile keeps its check's own message (`Not set up: …`); otherwise the tile says *Found on Steam, not set up yet* (with *No CD image: only the installed files are used* when the copy has none), *Not found on Steam*, or, when the game's own collection is installed but the game can't be set up from it, *On Steam, but* and why (`GameSource.OnSteamBut`; owner's choice, 21.12.2026). The full reason goes to the log (`[Setup] <key>: not found: …`).
- **Found:** *Found on Steam: …* with the button *Set up*; after it the games Steam doesn't have (*… isn't installed in Steam*) and those it has but can't give (*… can't be set up from Steam; its tile says why*).
- **Set up** runs `FirstTimeSetup.Run` with `GameSetup.Install` into `persistentDataPath/cd` and `persistentDataPath/data-path.txt` (`UnityDataPaths.SetupCdFolders`, `SetupDataPathFile`), off the main thread. The line shows the game (*2 of 3*), the file, the megabytes and a bar; *Cancel* stops between two pieces of 1 MB, and what was unpacked counts on the next try. While it runs, *Play* is off. When it ends, the list checks every game again, so the set-up games start at once with their title pictures, and the line names only the games still to set up. Quitting the program stops a setup between two pieces; what is whole stays.
- **Nothing found:** a warning with the names of the two Steam collections and *Look again*.
- **Failed:** the core's sentence (*Stone Prophet couldn't be set up: …*) and *Try again*, which sets up the found games again (what is whole stays).
- **Done:** the line names what the player should know (another `data-path.txt` read first, a game set up without its CD image) and the games still missing, with *Look again*, so a game installed in Steam afterwards is found without starting the program again (owner's choice, 21.12.2026).
- **Choose folder** sets up a copy outside Steam (GOG, a SteamCMD download on macOS, a copy of the player's own). The owner accepted the pictures on 21.12.2026 and chose one button for all games, shown only when Steam has nothing (more) to set up, on Linux too. The button stands beside *Look again* while a game can't start and the line shows nothing found, done, or a folder's problem, and when no game was looked for on Steam because every game that can't start is named in `data-path.txt`. Such a game's own lines are replaced when the chosen folder holds it, also beside another game in a collection's folder (owner's choice, 21.12.2026: the player chose the folder); the log keeps the old lines. It also stands beside *Try again* or *Set up* after a setup from a chosen folder failed or was stopped, so another folder can be chosen. Not while Steam has found a game to set up: then *Set up* is the way. An edition in the chosen language that is offered beside a game that starts takes neither button away: *Choose folder* stands where it does otherwise, *Look again* below *Set up* (`GameLauncher.EditionOffered`). It opens the system's folder dialog (`FolderDialog`) off the main thread, with *Play* off meanwhile; a cancel brings the line back. On Windows the dialog belongs to the app's window (`FolderDialog.Owner`, taken on the main thread): it stays in front of the list, which takes no clicks until the dialog closes. `FirstTimeSetup.InFolder` looks at the folder for every game, through `GameSetup.FromFolder` with the game's own program (`R.EXE`, `M.EXE`, `SP.EXE`) and `GameCheck.RequiredFiles`. The games found that can't start are set up at once, as from Steam, into the same folders; their tiles say *Found in “<folder>”*, and the done line says which games were set up from there. A game in the folder that starts already is left as it is. When nothing can be set up, nothing is written, and the line says why in the warning colour: no game in the folder, the games in it are set up already, two games lie beside one CD image (the discs hold files of the same names, so nothing tells whose it is), DreamForge's own folder lies in the chosen one (the home folder), or a copy lacks one of the files every game needs, `LEVELS.DAT`, `COLORS` and `RES4` (*“RLOFT” holds Ravenloft: Strahd's Possession, but COLORS and RES4 are missing, and there is no CD image beside it. Nothing was changed.*). A copy that has these but can't start for another reason (no save beside `INIT`) is set up, and the line points to its tile. Without a dialog program (Linux without `zenity` and `kdialog`) the line says so and points to `data-path.txt`.
- A `data-path.txt` that can't be read keeps the setup off and shows why, so the setup never writes over it.
- Not in the editor: there the repository's `data-path.txt` counts, and the setup's own file in `persistentDataPath` would be read before it from then on.
- A game that can start may show *Get HD pictures* on its tile; that is no part of the setup ([hd-textures.md](hd-textures.md#ready-made-pictures)).
- *Saves folder* opens `persistentDataPath` (the games' save folders, `settings.json`, the setup's `data-path.txt`). The developer's hints that stood there before (the path of `data-path.txt`, *Help: docs/data-setup.md*, *-game strahd on the command line skips this list*) are gone; `-game` still skips the list.
- *What's new*, below it, shows what each release brought in the list's place, in the program's language (`Runtime/Launcher/NewsPage.cs`); its text goes out with the app, so it needs no network. After an update it opens by itself once ([distribution.md](distribution.md#updates-in-the-engine)).

## Limits

- An image whose files span several extents is refused (none of the games' images has one).
- A file unpacked before from the same image is judged by its size, not by its bytes.
- The tests run on .NET, the engine on Unity's Mono. Since then the setup has run under Mono in release builds on Linux, Windows and macOS ([distribution.md](distribution.md#tried)). Not looked at there: whether Mono marks symbolic links as `ReparsePoint`, and how Mono's `Path.GetFullPath` treats names on Windows (the strict names above keep the risk small).
- On Windows the registry led the setup to Steam's games in a release build (Windows 11 VM, 21 December 2026; [distribution.md](distribution.md#tried)); the default folders and the search over the drives are not tried there. A Windows player build of Unity 6000.7.1f1 keeps `Microsoft.Win32.Registry` with `GetValue(string, string, object)` in its `mscorlib.dll`, which is not stripped (checked on the build of 21 December 2026).
- **GOG:** all four games (*Strahd's Possession* in English and in German) were set up on 25 December 2026 from what GOG's Linux installers hold: `GameSetup.FromFolder` with `data/noarch/data` found the game, its edition and its CD image, and `Install` unpacked it. The folder above, with the installer's own `data`, isn't taken: choose the one that holds the game's folder or its files. Not tried: a game installed by GOG's Windows installer or by Galaxy, and playing from a GOG copy.
- *Choose folder*: the macOS dialog was tried with `FolderDialog` itself from a .NET probe on odin (it opens and waits; a cancel ends with exit code 1, which counts as no choice). In the editor on odin (21.12.2026) the English *Strahd* folder of the SteamCMD copy was set up through the list's own way after the dialog, into folders of the test: 21 files, 298 MB, then *Ready*. In the Windows release build 0.2.0 (Windows 11 VM, 22.12.2026) the *Select Folder* dialog opened under Unity's Mono (whose `mscorlib` refuses `Type.GetTypeFromCLSID`, so `IFileOpenDialog` is made from a `ComImport` class), and a cancel and a folder without a game came back as they should; but the dialog had no owner, and a click into the list put it behind the list, with *Play* off. A probe with `FolderDialog` itself in the same VM (a window with its own message loop, the dialog on its own thread) showed the same without an owner; with the app's window as the owner both Windows dialogs stayed in front after a click on the window and after activating it, and after a cancel (with *Select Folder* also after a choice) the window took clicks again. In the release builds 0.2.0 (Windows, 22.12.2026) and 0.3.0 (both systems, 23.12.2026) the dialog stays in front of the list, and *Menzoberranzan* set up from the chosen folder turned *Ready*. Not tried yet: a folder name beyond ASCII on macOS; and `zenity` or `kdialog` from the Linux AppImage.
