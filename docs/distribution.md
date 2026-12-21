# Passing the engine on: installer and updates

How a release build (the build without Steam, [data-setup.md](data-setup.md#5-player-builds)) becomes an installer that
updates itself from the fork's GitHub releases. The tool is [Velopack](https://velopack.io) (MIT licence, free): it
makes a `Setup.exe`, a full package and, from the second version on, a delta package that holds only what changed.
Windows comes first, then Linux; macOS later. Nothing here is signed: there is no free signature that fits a build made
on this machine, so Windows warns before the first start (SmartScreen; Smart App Control blocks unsigned programs
altogether until it is turned off).

State of December 2026: packages are built and measured on macOS; installing and updating on Windows and Linux are not
tried yet, and the engine has no update check yet (it opens no network connection at all, `tools/net_probe.sh`).

## Tools (on the Mac that builds)

| Tool | For | Install |
|---|---|---|
| `vpk` 1.2.161 | packs installer, full and delta packages for Windows and Linux on macOS, without Wine | `dotnet tool install -g vpk --version 1.2.161` (it targets .NET 8 to 10 and runs on .NET 11 with `DOTNET_ROLL_FORWARD=Major`, which `pack.sh` sets) |
| mingw-w64 | builds the Windows start program `tools/velopack/launcher.c` | `brew install mingw-w64` |
| squashfs | `mksquashfs`, which `vpk` needs for a Linux AppImage | `brew install squashfs` |
| ImageMagick | turns the release icon into the start program's `.ico` | `brew install imagemagick` |

## Packing

```
tools/velopack/pack.sh win   <version> Unity_DF_Alternative/Builds/Release/Windows64 <output folder>
tools/velopack/pack.sh linux <version> Unity_DF_Alternative/Builds/Release/Linux64   <output folder>
```

- `<version>` is the build's version (bundleVersion, or `-buildVersion` of the build; [data-setup.md](data-setup.md#5-player-builds)), a semantic version such as `0.2.0`.
- What comes out, for Windows: `DreamForge-<version>-full.nupkg`, from the second version on `DreamForge-<version>-delta.nupkg`, `DreamForge-win-Setup.exe`, `DreamForge-win-Portable.zip` (the program without installing), `releases.win.json` (the list the updater reads), `assets.win.json` and `RELEASES`; for Linux `DreamForge.AppImage`, `DreamForge-<version>-linux-full.nupkg` and `releases.linux.json`.
- A delta package comes out when the previous version's full package lies in the output folder; so pack each version into the same folder. Measured on 21.12.2026: 0.1.0 to 0.1.1 (the same code, only the version differs) gave a full package of 56.2 MB and a delta of 150 KB; 4 of 222 files patched (`vpk delta patch` of the delta on 0.1.0 gave a package with the same contents as the full package of 0.1.1).
- Before packing, the script refuses a build that holds a file or folder with `steam` in its name or a folder Unity marks as not to be shipped (`…_BackUpThisFolder_ButDontShipItWithYourGame`, `…_DoNotShip`), and a build whose `globalgamemanagers` doesn't carry `<version>`: so a plain build, or a release build whose own check failed, never goes out.
- **Windows start program**: Velopack's `Setup.exe` and `Update.exe` start the main program with `--veloapp-install`, `--veloapp-updated`, `--veloapp-obsolete` or `--veloapp-uninstall` and wait for it, up to 30 seconds by Velopack's source ([hooks](https://docs.velopack.io/integrating/hooks)); Unity's own `DreamForge.exe` would open the game's window each time, and the installer warns when the program does not answer. `launcher.c` takes the place of Unity's exe under the same name: it answers these calls at once and otherwise loads `UnityPlayer.dll` and calls `UnityMain`, as Unity's exe does (Velopack's Unity sample does the same in C++ with Visual Studio). It also gives Windows what Unity's exe gives: the same exports (`NvOptimusEnablement` and `AmdPowerXpressRequestHighPerformance`, so that laptops with two graphics chips use the fast one; `D3D12SDKVersion` and `D3D12SDKPath`, so that Windows loads the Agility SDK the build carries in `D3D12/`) and the same manifest (DPI awareness per monitor, Common Controls). `tools/velopack/unity_exe.py` reads both from the build's own exe, the script compiles them in, reads them back from the start program and stops when they differ; it also stops when Unity's exe exports anything it doesn't know. It is built on macOS with mingw-w64 and carries the release icon. The other way was a C# start program (`dotnet publish -r win-x64`, self-contained): about 60 MB in every full package, and Native AOT can't be built for Windows on macOS; the owner chose the C stub (21.12.2026).
- **Linux** needs no start program: Velopack runs no such calls there.
- An update replaces the whole program folder (`current\` on Windows; from Velopack's documentation and source, not tried yet): whatever the engine writes at run time belongs outside it. Today it does: `data-path.txt`, the saves and `settings.json` lie in Unity's `persistentDataPath` (on Windows `%UserProfile%\AppData\LocalLow\wittchen\DreamForge\`).

## Open

- Install, start, update and remove on Windows (the WinBoat VM on thor) and through Proton, and on Linux.
- Whether Unity 6.7's player runs from `launcher.c` as from its own exe (same exports and manifest; only tried by reading the files, not on Windows).
- The update check inside the engine: Velopack's C# library (`Velopack.dll`, netstandard2.0, Mono only) with `GithubSource`. It would open connections to `api.github.com` and GitHub's download hosts; `tools/net_probe.sh` then has to allow exactly these, at the moment of the check and nowhere else.
- Publishing a release (`vpk upload github` needs a token; the client reads a public repository without one).
- macOS: the app's `CFBundleShortVersionString` takes `bundleVersion`; a pre-release such as `1.0.0-beta.1` is no valid value there (Apple wants up to three numbers).
