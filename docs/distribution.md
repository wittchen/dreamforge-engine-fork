# Passing the engine on: installer and updates

How a release build (the build without Steam, [data-setup.md](data-setup.md#5-player-builds)) becomes an installer that
updates itself from the fork's GitHub releases. The tool is [Velopack](https://velopack.io) (MIT licence, free): it
makes a `Setup.exe`, a full package and, from the second version on, a delta package that holds only what changed.
Windows comes first, then Linux and macOS. Nothing here is signed with a certificate: there is no free signature that
fits a build made on this machine, so Windows warns before the first start (SmartScreen; Smart App Control blocks
unsigned programs altogether until it is turned off), and macOS opens the installer only after *Open Anyway* in its
settings (section *macOS: installing and the first start*); the macOS app is signed ad hoc, which costs nothing.

State of December 2026: the releases v0.1.0 and v0.1.1 (21 December 2026, Windows and Linux), v0.2.0 (22 December
2026), v0.3.0 (23 December 2026), v0.4.0 (24 December 2026), v0.5.0 and v0.6.0 (both 25 December 2026) and v0.7.0 (26 December 2026; all six Windows and macOS, no Linux package by the owner's choice) are published on the fork's GitHub; an installed
release build looks for a newer version each time its game list opens (section
*Updates in the engine*), and updating from the published releases was tried and accepted by the owner (section
*Tried*). Windows is what matters most (owner, 21 December 2026); Linux gets no work of its own without his word. The
owner ordered a macOS package that updates itself as well on 21 December 2026; it is in the releases from v0.2.0 on, and what was tried
of it on a Mac is in section *Tried*.

## Tools (on the Mac that builds)

| Tool | For | Install |
|---|---|---|
| `vpk` 1.2.161 | packs installer, full and delta packages for Windows, Linux and macOS on macOS, without Wine (for macOS it uses macOS's own `codesign` and `pkgbuild`) | `dotnet tool install -g vpk --version 1.2.161` (it targets .NET 8 to 10 and runs on .NET 11 with `DOTNET_ROLL_FORWARD=Major`, which `pack.sh` sets) |
| mingw-w64 | builds the Windows start program `tools/velopack/launcher.c` | `brew install mingw-w64` |
| squashfs | `mksquashfs`, which `vpk` needs for a Linux AppImage | `brew install squashfs` |
| ImageMagick | turns the release icon into the start program's `.ico` | `brew install imagemagick` |

## Packing

```
tools/velopack/pack.sh win   <version> Unity_DF_Alternative/Builds/Release/Windows64 <output folder>
tools/velopack/pack.sh linux <version> Unity_DF_Alternative/Builds/Release/Linux64   <output folder>
tools/velopack/pack.sh osx   <version> Unity_DF_Alternative/Builds/Release/macOS/DreamForge.app <output folder>
```

- `<version>` is the build's version (bundleVersion, or `-buildVersion` of the build; [data-setup.md](data-setup.md#5-player-builds)), a semantic version such as `0.2.0`.
- What comes out, for Windows: `DreamForge-<version>-full.nupkg`, from the second version on `DreamForge-<version>-delta.nupkg`, `DreamForge-win-Setup.exe`, `releases.win.json` (the list the updater reads), `assets.win.json` and `RELEASES`. vpk also makes `DreamForge-win-Portable.zip` (the program without installing); `pack.sh` removes it and leaves it out of `assets.win.json`, since the owner wants the installer only (21.12.2026); vpk 1.2.161 has a hidden switch against it, `--noPortable`, which the macOS branch uses and the Windows branch has not tried yet; for Linux `DreamForge.AppImage`, `DreamForge-<version>-linux-full.nupkg` and `releases.linux.json`; for macOS `DreamForge-osx-Setup.pkg` (the installer), `DreamForge-<version>-osx-full.nupkg`, from the second version on `DreamForge-<version>-osx-delta.nupkg`, and `releases.osx.json` (beside them `assets.osx.json` and `RELEASES-osx`); no zip (`--noPortable`).
- A delta package comes out when the previous version's full package lies in the output folder; so pack each version into the same folder. Measured on 21.12.2026: 0.1.0 to 0.1.1 (the same code, only the version differs) gave a full package of 56.2 MB and a delta of 150 KB; 4 of 222 files patched (`vpk delta patch` of the delta on 0.1.0 gave a package with the same contents as the full package of 0.1.1).
- Before packing, the script refuses a build that holds a file or folder with `steam` in its name or a folder Unity marks as not to be shipped (`…_BackUpThisFolder_ButDontShipItWithYourGame`, `…_DoNotShip`), a build in which any file holds a path of the building machine (the home folder or the checkout the script lies in, as UTF-8 or UTF-16 text; the release builds before 22 December 2026 did, v0.1.1 for Windows included), and a build whose `globalgamemanagers` doesn't carry `<version>`: so a plain build, or a release build whose own check failed, never goes out. No file is excepted from the search for paths; Unity's own libraries name folders of Unity's machines, which it doesn't look for. Pack on the machine and with the account that built, or it looks for the wrong path.
- **Windows start program**: Velopack's `Setup.exe` and `Update.exe` start the main program with `--veloapp-install`, `--veloapp-updated`, `--veloapp-obsolete` or `--veloapp-uninstall` and wait for it, up to 30 seconds by Velopack's source ([hooks](https://docs.velopack.io/integrating/hooks)); Unity's own `DreamForge.exe` would open the game's window each time, and the installer warns when the program does not answer. `launcher.c` takes the place of Unity's exe under the same name: it answers these calls at once and otherwise loads `UnityPlayer.dll` and calls `UnityMain`, as Unity's exe does (Velopack's Unity sample does the same in C++ with Visual Studio). It also gives Windows what Unity's exe gives: the same exports (`NvOptimusEnablement` and `AmdPowerXpressRequestHighPerformance`, so that laptops with two graphics chips use the fast one; `D3D12SDKVersion` and `D3D12SDKPath`, so that Windows loads the Agility SDK the build carries in `D3D12/`) and the same manifest (DPI awareness per monitor, Common Controls). `tools/velopack/unity_exe.py` reads both from the build's own exe, the script compiles them in, reads them back from the start program and stops when they differ; it also stops when Unity's exe exports anything it doesn't know. It is built on macOS with mingw-w64 and carries the release icon. Right after installing, `Setup.exe` starts the program once with the environment variable `VELOPACK_FIRSTRUN` set; the start program then asks "DreamForge is installed. Start it now?" and quits on *No* instead of opening the game unasked. The start after an update (`Update.exe`, `VELOPACK_RESTART`) is not asked about. The other way was a C# start program (`dotnet publish -r win-x64`, self-contained): about 60 MB in every full package, and Native AOT can't be built for Windows on macOS; the owner chose the C stub (21.12.2026).
- **Linux and macOS** need no start program: Velopack runs no such calls there.
- **macOS:** `vpk "[osx]" pack` takes Unity's finished app as it is and puts Velopack's updater (`Contents/MacOS/UpdateMac`) and its manifest (`sq.version`, in `Contents/Resources`, with a link to it in `Contents/MacOS`) into it. That breaks the seal of the ad hoc signature Unity gave the app (`codesign --verify --strict`: *a sealed resource is missing or invalid*), so `pack.sh` has vpk sign the app again with the identity `-`, which is an ad hoc signature: no certificate, no cost, nothing Apple checks. vpk signs the whole bundle with the hardened runtime and Velopack's default entitlements for .NET (JIT, unsigned executable memory, no library validation, dyld environment variables, Apple events), and Unity's Mono starts under them (tried 21.12.2026). The installer itself is not signed and not notarized. The script then unpacks the installer and stops when the app in it does not pass `codesign --verify --deep --strict` (tried: without the new signature it stops). The installer offers *Install for all users* (`/Applications`) and *Install for me only* (`~/Applications`); Velopack's script in it (`postinstall`) would start the app right after installing; `pack.sh` takes that line out, so nothing opens unasked (owner's choice, 21.12.2026). macOS shows the version from `CFBundleShortVersionString`, which takes `bundleVersion` and allows up to three numbers, so `pack.sh osx` refuses a pre-release such as `1.0.0-beta.1`. The installer is put together again without the start of the app and without the name of the account that packs, which `pkgutil` writes into its table of contents as the files' owner.
- An update replaces the whole program folder (on macOS the whole app; `current\` on Windows; tried on thor through Proton: a file put into `current\` was gone after the update, one beside it and in `LocalLow` stayed): whatever the engine writes at run time belongs outside it. Today it does: `data-path.txt`, the saves and `settings.json` lie in Unity's `persistentDataPath` (on Windows `%UserProfile%\AppData\LocalLow\wittchen\DreamForge\`).

## Updates in the engine

An installed release build for Windows, Linux or macOS looks for a newer version on the fork's GitHub releases each time the
game list opens, and offers it in one line at the top right; the owner chose this on 21.12.2026 (looking at every start
of the list, no switch to turn it off, downloading only on a click).

- **Where:** `Runtime/Update/VelopackUpdater.cs` in the assembly `DreamForge.Update`, which only release builds for
  Windows x64, Linux x64 and macOS compile (define constraint `DREAMFORGE_RELEASE`, the same switch that leaves Steam out). It
  uses Velopack's C# library, `Assets/Plugins/Velopack/Velopack.dll` (1.2.161, netstandard2.0, the same version as `vpk`;
  only in those builds). The game list (`Runtime/Launcher/GameLauncher.cs`) only knows `Runtime/Launcher/AppUpdate.cs`:
  without the module (the editor, a plain build) nothing sets `AppUpdate.Updater` and the line stays empty.
- **When:** at start the module runs Velopack's start code (`VelopackApp.Build().Run()`, with Velopack's own apply at
  start turned off: it would end the process with `Environment.Exit`). It only acts in a copy Velopack installed: the
  Windows install from `Setup.exe` (`current\` beside `Update.exe`), the Linux AppImage
  (`APPIMAGE`, `UpdateNix` inside it) and the macOS app from `DreamForge-osx-Setup.pkg` (`Contents/MacOS/UpdateMac` and
  `sq.version` in it). Velopack finds the macOS app by cutting the program's path after `.app/`; it takes that path from
  `Process.MainModule` by default, which is not checked under Unity's Mono, so the engine gives
  it the path from the player's `Contents` folder (`Application.dataPath`; `Runtime/Update/MacBundleProcess.cs`,
  checked against Velopack's own locator by `MacBundleProcessTests`), and Velopack's messages go into the player's log
  as `[Update] Velopack: …`. A build folder or app copied by hand gets no update check (on macOS its log then says `[Update] Velopack: Failed to
  initialise OsxVelopackLocator …` and Velopack writes `~/Library/Logs/velopack.log`). The check runs off the main
  thread each time the game list opens; a start with `-game` skips the list and with it the check.
- **What the line shows:** *Looking for a new version …*; *Version x is out* with the button *Update*; *Downloading x:
  n %, then DreamForge starts again* with a bar; *Couldn't look for a new version: no connection* (or the reason); after a failed download or hand-over *Couldn't update
  to x: …* with *Update* again. Up to date: nothing. While it downloads, *Play* is off, and the list hands the update
  over only when no first-time setup is running and neither HD pictures nor German texts are being loaded. The download shows percent, not megabytes as the accepted picture did: Velopack picks the delta or the
  full package itself, and only reports percent.
- **Update:** Velopack downloads the delta packages from the installed version on, or the full package, then
  `WaitExitThenApplyUpdates` starts Velopack's updater, which waits for the program to end; the game list quits, the
  updater replaces the program and starts the new version. On Windows that start goes through the start program
  (`VELOPACK_RESTART`, no question); on Linux the AppImage file is replaced in place. Velopack's Linux updater
  (`UpdateNix`) lies inside the AppImage, which is mounted only while the program runs: started from there it stopped
  while applying once the program had quit (thor, 21.12.2026: its log ends at *Loading bundle*, the AppImage stayed the
  old version). So the engine copies it first to `$XDG_CACHE_HOME/DreamForge/updater/usr/bin/UpdateNix` (or `~/.cache/…`;
  not `/tmp`, which may forbid running programs), with the package's `sq.version` beside it, since the updater finds its
  app from its own path and refuses a path without `/usr/bin/`, and has Velopack start the copy (a locator of its own,
  `AppImageLocator`). On macOS (`apply_osx_impl.rs` in Velopack's source; tried, section *Tried*) `UpdateMac` swaps the whole app for the new
  one in one step (`renamex_np`, as the Sparkle updater does) and starts it with `open`; when the swap is refused for
  want of rights, it asks for an administrator's password through `osascript`. An app installed for all users into
  `/Applications` belongs to `root`, so its first update asks for the password; from then on it belongs to the user, and the next one asks for nothing. Installed *for me only*
  into `~/Applications` the app belongs to the user. Velopack keeps its
  packages in `~/Library/Caches/velopack/DreamForge/packages/` and its log in
  `~/Library/Logs/velopack_DreamForge.log`. While it downloads, it locks the file `.velopack_lock` there; on macOS the
  engine takes that lock itself (`Runtime/Update/MacUpdateLock.cs`), because Velopack 1.2.161 passes the path without its
  closing zero byte, and under Unity's Mono that failed for every path whose length is a multiple of 8 (every user name
  of 6 or 14 letters): *Couldn't update … creat failed, errno: 92*. Windows locks another way, and on Linux the path is
  always 52 bytes long, so neither is affected. Saves, `settings.json` and
  `data-path.txt` lie outside the program folder (`persistentDataPath`) and stay.
- **Network:** the check reads the release list from `api.github.com` (60 requests an hour per address without a token;
  no token in the engine, none needed for a public repository) and, for each of the newest ten releases, its file
  `releases.<win|linux|osx>.json`; the download comes from `github.com`, which redirects to GitHub's download hosts. Velopack keeps an id of its
  own for staged rollouts locally; it sends none. Each request of the check gives up after a minute (Velopack's own limit is 30 minutes; owner's choice, 21.12.2026), so a hanging connection ends in *no connection*; the package's download keeps Velopack's limit. Besides these the engine only loads HD pictures and German texts, and only on a click (sections *HD pictures* and *German texts*): `tools/net_probe_linux.py
  --allow-github` checks that a Linux build connects to nothing but GitHub (TCP, port 443), `tools/net_probe.sh --allow-github` a macOS app
  (`tools/README.md`). They see addresses only, so another call to GitHub looks the same as the update check. Of the runs under
  [Tried](#tried) the one of 27 December 2026 on macOS is with the stricter probes of that day; the older ones let any port of
  GitHub's addresses pass, the Linux one passed over what the system refused to show it, and the macOS one without
  `--allow-github` looked only once a second. On Linux the stricter probe has not run yet.
- **Trying without a release:** the environment variable `DREAMFORGE_UPDATE_FEED` names a folder or URL with the
  packages (`releases.<os>.json` and the `.nupkg` files from `pack.sh`'s output folder) instead of GitHub.
- **What's new:** the game list's page of that name shows what each release brought, from
  `Runtime/Launcher/Resources/News.md`, which goes out with the app, and in German from `News.de.md` beside it, the same releases and points
  (`NewsTests`); the page shows the one in the program's language. A release starts with its entry in both, `## <version>, <date>` and
  its points, before the build (until then new points gather under `## Next version, not out yet`, in German `## Nächste Fassung, noch nicht erschienen`); the release's own text on GitHub takes its *New* part from it. An installed copy shows only its own version's news and older ones.
  At the first start of a new version the page opens by itself, once (owner's choice, 25 December 2026): `settings.json` keeps the version shown (`newsShown`);
  after the first installation, with neither `settings.json` nor `data-path.txt` there, it stays closed.
- **What a release needs:** one GitHub release per version, not marked as pre-release (`GithubSource` is made with
  `prerelease: false` and skips those) whose assets are the output of `pack.sh` for each system: `releases.win.json`, `releases.linux.json`,
  `releases.osx.json`, the full and delta packages, `DreamForge-win-Setup.exe`, `DreamForge.AppImage` and
  `DreamForge-osx-Setup.pkg`; for people only the two installers and the AppImage, the rest is what the self-update
  reads. Velopack
  finds a package by the name the `releases` file gives it, so the files keep `pack.sh`'s names. Pack each new version
  into the folder that holds the previous version's full package, or there is no delta. v0.1.0 and v0.1.1 were
  published with `gh release create` (not `vpk upload github`), now with these files: for v0.1.0 six (both full
  packages, both `releases` files, Setup, AppImage), for v0.1.1 eight (the two delta packages added); the portable zip
  that was in them at first is deleted. v0.2.0 has seven: both installers, the full packages for Windows and macOS, the
  Windows delta and both `releases` files. v0.3.0 has eight, the macOS delta added; so have v0.4.0 to v0.7.0.
  Velopack's bookkeeping beside them (`RELEASES`, `RELEASES-linux`, `RELEASES-osx`, `assets.*.json`) is not needed by
  the engine and not uploaded.
- **The next version, when the previous full package lies only in the release:** fetch it and the `releases` files into
  an empty output folder first, then pack into that folder (done for Windows on 22 December 2026, 0.1.1 to 0.2.0: a delta of 426 KB came out, and the installed 0.1.1 updated with it from a local package folder; for Windows and macOS on 23 December 2026, 0.2.0 to 0.3.0: deltas of 939 and 886 KB; not tried yet for Linux):

  ```
  gh release download v<previous> --repo wittchen/dreamforge-engine-fork --dir <output> --pattern 'DreamForge-<previous>-full.nupkg' --pattern 'DreamForge-<previous>-linux-full.nupkg' --pattern 'DreamForge-<previous>-osx-full.nupkg' --pattern 'releases.*.json'
  tools/velopack/pack.sh win   <version> <Windows release build> <output>
  tools/velopack/pack.sh linux <version> <Linux release build>   <output>
  tools/velopack/pack.sh osx   <version> <macOS release build's DreamForge.app> <output>
  ```

## HD pictures

The second thing the engine loads from GitHub, in every build, installed or not, and never by itself: a click on *Get HD
pictures* in the game list ([hd-textures.md](hd-textures.md#ready-made-pictures)) loads the game's package.

- **Address:** `https://github.com/wittchen/dreamforge-engine-fork/releases/download/hd-1/<game>-hd-1.dfhd`, which redirects
  to GitHub's download host; no request to `api.github.com`, no token, nothing sent but the request with *DreamForge* as
  its user agent. The table of release, file, size, SHA-256 and number of pictures is in the games' profiles
  (`GameProfile.HdPictures`); a file with another size or SHA-256 is thrown away before anything is unpacked.
- **Going on:** the part that has arrived stays in the HD folder as `<file>.part`, and the next click asks for the rest
  (`Range`). A connection that stays silent for a minute counts as *no connection*; how long the whole takes is not
  limited. (`Runtime/Launcher/HdDownload.cs`; the run and its words `HdPicturesJob.cs`.)
- **Its release** (published on 24 December 2026, before v0.4.0): one GitHub release with the tag `hd-1`, only with the three packages of `tools/hd_package`, **marked as
  a pre-release**:

  ```bash
  gh release create hd-1 --repo wittchen/dreamforge-engine-fork --prerelease --title "HD pictures 1" --notes-file <notes> <folder>/strahd-hd-1.dfhd <folder>/menzo-hd-1.dfhd <folder>/prophet-hd-1.dfhd
  ```

  The notes name the models, their authors and CC BY-NC-SA 4.0, as the notice at the start of each package does. Set the
  SHA-256 GitHub shows for each file against the table before the program that names it goes out.
- **It doesn't disturb the self-update**, by the source of the Velopack version in use
  ([`GithubSource.cs`](https://github.com/velopack/velopack/blob/1.2.161/src/lib-csharp/Sources/GithubSource.cs),
  [`GitBase.cs`](https://github.com/velopack/velopack/blob/1.2.161/src/lib-csharp/Sources/GitBase.cs)): the check reads the newest
  ten releases, drops pre-releases (`prerelease: false`), and passes over a release without a `releases.<os>.json`. So
  even a release `hd-1` without the mark would only be skipped. The mark also keeps GitHub from showing it as *Latest*,
  where people look for the installers. It takes one of the ten places while it is among the newest; so does `texts-1`.
- Release packages carry none of the pictures.

## German texts

The German texts of *Menzoberranzan* and *Stone Prophet* ([translation.md](translation.md#the-package)) are loaded as the HD
pictures are, from a release of their own: a click on *Deutsche Texte laden* in the game list, which offers it while the
program's language is German; the same download host, the same check of size and SHA-256 (`GameProfile.GermanTexts`).

- **Its release:** the tag `texts-1`, only with the two packages of `tools/game_text`, **marked as a pre-release** for the same
  reasons, and published before v0.7.0, the first version that asks for it:

  ```bash
  gh release create texts-1 --repo wittchen/dreamforge-engine-fork --prerelease --title "German texts 1" --notes-file <notes> <folder>/menzo-de-1.dfde <folder>/prophet-de-1.dfde
  ```

  The notes say what the notice at the start of each package says: an unofficial translation, free of charge and not for
  commercial use, that opens only beside a copy of the original. Set the SHA-256 GitHub shows for each file against the
  profiles before the program goes out.
- The owner decided on 26 December 2026 to put them out with 0.7.0.
- Release packages of the program carry none of the texts.

## macOS: installing and the first start

The installer is neither signed with a certificate nor notarized by Apple, so Gatekeeper stops it the first time
(Apple's guide, [support.apple.com/102445](https://support.apple.com/en-us/102445); the Control-click way is gone since
macOS Sequoia):

1. Download `DreamForge-osx-Setup.pkg` and double-click it. macOS says it can't verify the installer; click *Done*.
2. *System Settings > Privacy & Security*, scroll down: *"DreamForge-osx-Setup.pkg" was blocked …* with *Open Anyway*;
   click it and confirm with the password or Touch ID.
3. The installer opens. Under *Destination* choose *Install for me only* (into `~/Applications`): then updates need no
   password. *Install for all users* puts it into `/Applications`, owned by `root`, where the first
   update asks for an administrator's password (section *Updates in the engine*).
4. Start DreamForge from the Applications folder; the installer doesn't start it by itself.

Tried by the owner on 21 December 2026 with an installer marked as a browser marks a download (section *Tried*).
Careful in step 1: the other button throws the installer away. Installing from the command line (`installer -pkg … -target CurrentUserHomeDirectory`, no password) put
the app into `~/Applications`, owned by the user (21.12.2026). The installed app
carries no quarantine and starts without another question. The app needs macOS 12 or later
(`macOSTargetOSVersion`). Removing it: drag `DreamForge.app` to the Bin; saves, `settings.json` and `data-path.txt`
stay in `~/Library/Application Support/com.github.wittchen.dreamforge/`, or in `wittchen/DreamForge/` beside it where that
folder was there first (data-setup.md, section 2), Velopack's files in `~/Library/Caches/velopack/DreamForge/`
and its log in `~/Library/Logs/velopack_DreamForge.log`, and the installer's receipt (`pkgutil --pkgs`, removed with
`pkgutil --forget com.github.wittchen.dreamforge`, for an install *for me only* with `--volume ~`). The app's ad hoc
signature changes with each update, so a permission macOS asked for (a folder the game data lie in, for example) may be
asked for again after an update (not tried).

## Tried

On thor, 21 December 2026, with the packages 0.1.0 and 0.1.1 (one build, only the version differs):

- **Windows 11 25H2** (the WinBoat VM, no graphics card, so Unity draws with Microsoft's software renderer): the setup, downloaded as from GitHub, is unsigned, and Microsoft Defender SmartScreen shows *Windows protected your PC* with *More info*, then *Run anyway*. Smart App Control was in evaluation mode and did not block (whether it blocks the unsigned setup once switched on is not tried). Installing to `%LocalAppData%\DreamForge`, shortcuts on the desktop and in the start menu with the anvil, the start from the shortcut, `Update.exe apply` to 0.1.1 (restarts with *Version 0.1.1*) and removing through *Settings > Apps* (folder, shortcuts and registry key gone; Unity's logs in `LocalLow\wittchen\DreamForge` stay) all worked.
- **Proton** (GE-Proton11-19, a prefix of its own, started from the command line, not through Steam): the same steps worked; Unity drew with Direct3D 12 on the graphics card, and with a `data-path.txt` in the prefix *Strahd's Possession* started up to its opening.
- **Linux** (Fedora 45, KDE Plasma on Wayland): the AppImage opened the game list and started *Strahd's Possession*; it needs FUSE 2 (`fuse-libs`, installed on thor) and leaves nothing behind but Unity's `prefs`.
- So Unity 6.7's player runs from `launcher.c` as from its own exe, on Windows and through Proton.
- Every build opened in full screen there, with no way out in the VM but Alt+Enter; since 21 December 2026 a build opens in a window of 1280 × 800 ([data-setup.md](data-setup.md#5-player-builds)).

The update check in the engine, on thor the same day, with release builds 0.1.0 and 0.1.1 of the update check's code and
the packages in a local folder (`DREAMFORGE_UPDATE_FEED`), on an invisible display (Xvfb), muted and throttled:

- **Linux AppImage:** 0.1.0 showed *Version 0.1.1 is out*; a click on *Update* downloaded the full package (an AppImage
  keeps no base package, so there is no delta), the list quit, Velopack's updater replaced the AppImage file and started
  it, and the list came back as 0.1.1 with nothing newer. Started from inside the AppImage the updater stopped at
  *Loading bundle* once the program had quit (the AppImage stayed 0.1.0); copied to `~/.cache` without `usr/bin/` it
  refused (*Could not locate '/usr/bin/'*); the copy in `…/updater/usr/bin/` with `sq.version` beside it went through.
  Besides Unity's `prefs` a release build leaves Velopack's folder `/var/tmp/velopack/DreamForge/` (its packages and an
  id for staged rollouts), its log `velopack_DreamForge.log` in the temporary folder and, after an update, the copied
  updater in `~/.cache/DreamForge/updater/`.
- **First-time setup** in the same run, after the update, with a real Steam library holding both
  collections: *Found on Steam* named all three games, *Set up* unpacked 21, 70 and 87 files (298, 305 and 389 MB) in
  under five seconds, and all three tiles turned *Ready*.
- **Windows through Proton** (GE-Proton11-19, a new prefix, the portable zip 0.1.0, a form no longer shipped, Direct3D
  12 off for Xvfb): the same
  way from *Version 0.1.1 is out* to the restart; `Update.exe` applied the package and started `current\DreamForge.exe`,
  the start program, which opened 0.1.1 without asking. Velopack found the install from the start program's path.
- **Network** (`tools/net_probe_linux.py`): the installed 0.1.1 AppImage, looking at the fork's GitHub releases (none
  published yet), opened one connection, to `api.github.com` (140.82.121.5 or .6, port 443), in each of four runs; the
  same build unpacked, so not installed, opened none.

From the published releases v0.1.0 and v0.1.1 (release builds of one commit, 21 December 2026), without a local package
folder:

- **Linux AppImage** (on thor, invisible display): 0.1.0 from the release, byte for byte the package, reported nothing
  newer while only v0.1.0 was out; after v0.1.1 *Version 0.1.1 is out*, *Update* loaded the full package (no delta for
  an AppImage), and it came back as 0.1.1. Its connections went only to GitHub: `api.github.com`, `github.com` and
  GitHub's download host (185.199.108.133), `tools/net_probe_linux.py --allow-github` exit 0.
- **Windows through Proton, installed with `Setup.exe`** (shortcuts on the desktop and in the start menu): the setup with
  its dialog went through; *Update* loaded the **delta** (one patch on the installed 0.1.0 package, 3.4 s), `Update.exe`
  applied it with its dialog and restarted through the start program as 0.1.1; the shortcuts stayed and nothing hung
  (unlike `Setup.exe --silent` under Proton, which the engine never uses).
- **Windows 11 25H2 in the WinBoat VM**, accepted by the owner: Edge warns already at the download — *DreamForge-win-Setup.exe
  isn't commonly downloaded. Make sure you trust DreamForge-win-Setup.exe before you open it.* — and keeps the file only
  through *…* → *Keep* → *Keep anyway*; then the installed 0.1.0 offered 0.1.1, *Update* showed *Downloading 0.1.1: 70 %*
  and restarted as 0.1.1. With Steam installed and the Ravenloft collection in it, *Look again* found *Strahd's
  Possession* and *Stone Prophet* through Windows' registry, *Set up* unpacked both with its progress line, both turned
  *Ready*, and *Strahd's Possession* started in the same window up to its title menu.

The Windows packages of v0.2.0, before the release (22 December 2026, Windows 11 25H2 in the WinBoat VM, a local package
folder):

- **Update:** the installed 0.1.1 loaded the delta and came back as 0.2.0, with the packages of the first of two build
  rounds that day; from the click to the restart 2:34 minutes there (4 cores, no graphics card), nearly all of it putting
  the delta together, while the list still says *Downloading*. The packages released are from the second round and were
  installed with `Setup.exe` over the first ones; the update to them, and one from the published release, are not tried.
- **Window and folder dialog:** the window can be resized and the list goes with it; *Choose folder* opens the *Select
  Folder* dialog in front of the list, where it stays, also with the window maximized.

The macOS app of v0.2.0 (22 December 2026, macOS 27.3, Apple silicon): installed from `DreamForge-osx-Setup.pkg` into
`~/Applications`, signed whole; the game list with all three games *Ready*; *Strahd's Possession* up to the start of the
ending's film. Not tried in it: the credits after the film and the folder dialog.

v0.3.0 (23 December 2026; the same VM, and macOS 27.3 on Apple silicon). Two builds were made that day: the first was
tried in full, then the film before *Stone Prophet*'s character creation was put right (it ran unseen behind a black
cover), and the second build, the one released, was tried on Windows for that film and the update.

- **Update from the published release, Windows:** v0.2.0, installed from its published `Setup.exe`, showed *Version 0.3.0 is
  out*, loaded the delta and came back as 0.3.0 within two minutes, which found nothing newer; its program files are
  those of the release.
- **Update from a local package folder:** the installed 0.2.0 came back as 0.3.0 by delta on Windows (about two and a half
  minutes in the VM) and on macOS, with its settings and saves.
- **The games:** all three start from the list; quick save and quick load, saving and loading in the menu, *Quit* back to
  the list; a save of *Strahd's Possession* from 0.2.0 loads; its ending's film runs on both systems, on Windows with the
  credits after it, and leads back to the list. On Windows also the intros and both character creations.
- **Set up:** *Choose folder* opens in front of the window on both systems; a folder without a game is refused with its
  reason; *Menzoberranzan* set up from a chosen folder turns *Ready*.
- **A missing game file** is named on the screen or in the list, and the way back to the list works. One case was
  silent: `LEVELS.DAT` gone while the title of *Menzoberranzan* already stood, *Continue* came back to the title without a
  word. Put right after this version for all three games (tested without Unity; the notice itself not yet seen in the app).
- **Seen, not put right in this version:** on Windows *Quit* loses the log of the game just played: the new program
  writes `Player.log` anew, presumably because the old one still has it open, and `Player-prev.log` stays older. Since
  then the game copies its log to `Player-prev.log` itself before it starts the new program
  (`ProgramRestart.KeepLog`; the copying is tested without Unity). Still to be checked on Windows, with an installed build and
  `%USERPROFILE%\AppData\LocalLow\wittchen\DreamForge` open: play a game from the list and choose *Quit*;
  `Player-prev.log` then is of this minute, holds the game's `[SIM]` lines and ends with *the log up to here is kept*
  or, if the new program could rename the file after all, with the end of the run. The same after the notice of a game
  that can't start (rename its `OBJECTS.DAT` while the list is open), and after an update from the list.
- **Not tried:** the sound by ear (all runs were mute), and the macOS app of the second build.

On a Mac (macOS 27.3, Apple silicon), 21 December 2026, with release builds and packages of its own low version numbers in a local folder
(`DREAMFORGE_UPDATE_FEED`), installed from the command line into `~/Applications`:

- **Install and start:** the app came out signed whole and universal, started under the hardened runtime, and Velopack
  found it (`Initialised OsxVelopackLocator for DreamForge v0.0.1`).
- **Full update:** the list showed *Version 0.0.2 is out*; a click on *Update* (the owner's) loaded the full package (58.2 MB;
  the installer leaves no base package, so the first update has no delta), the list quit, `UpdateMac` swapped the app in
  two seconds and started 0.0.2, which found nothing newer; the app's signature was whole afterwards.
- **Delta update** from there to 0.0.3, a build of its own: the delta (156 KB) was patched onto the full package 0.0.2 from the first update; the
  result held the same 221 files as the full package 0.0.3, and the app came back as 0.0.3, signed whole.
- **A download's first start** (the installer with a browser's quarantine mark, by the owner): macOS did not open it and offered to
  throw it away or *Done*; *Open Anyway* in *Privacy & Security* then opened it. It installed into `/Applications`, owned by
  `root`, did not start the app, and the app carried no quarantine and started without another question.
- **Update in `/Applications`:** the first one asked for an administrator's password; after it the app belonged to the user, and the next one,
  a delta, asked for nothing. Nothing of the old app was left behind. The first try there failed on Velopack's lock (section *Updates in the engine*), which led to the engine's own.
- **Window:** it opened at 1280 × 800 points on a Retina display, Unity remembered the size, and the game list (dragged by
  the owner) and *Strahd's Possession* (enlarged with the green button, which fills the screen without going to full
  screen) followed the new size.
- **Network** (`tools/net_probe.sh --allow-github`): the installed app, looking at the fork's GitHub releases, opened one
  connection, to GitHub (exit 0), and found nothing newer, since they hold no macOS package; the same build not installed opened none.
  The installed 0.7.0 again on 27 December 2026 with the stricter probe, 18 to 19 looks a second: with *Strahd's Possession*
  started (`-game`, 120 s) no socket at all; in the game list (90 s) three connections in the first seconds, all to GitHub on
  port 443, two to GitHub itself and one to its download host (exit 0 both times).

- **Not tried yet:** on macOS an update from a GitHub release, an
  Intel Mac, other versions of macOS; a real Windows with a graphics card (Direct3D 12, the GPU choice of laptops with two chips, DPI
  scaling), Smart App Control switched on, and the German wording of the warnings.

v0.4.0 (24 December 2026; Windows under Proton GE 11-19 on Fedora with a Radeon RX 7900 XTX and Direct3D 12, not on Windows
itself; the macOS app from the installer package, without a window):

- **Update from a local package folder, Windows:** the installed 0.3.0 came back as 0.4.0 by delta after a click on *Update*,
  with its set-up games and settings.
- **Update from the published release, Windows:** a fresh 0.3.0 from its `Setup.exe` offered 0.4.0; a click loaded the delta
  (824 KB), and 0.4.0 ran about seven seconds later, with `settings.json` and `data-path.txt` unchanged.
- **HD pictures from GitHub:** *Get HD pictures* loaded all three packages from the published release, about 25 seconds
  each, with as many files as each package holds and no `.part` file left; the games then drew them. Before the packages were
  published the click said that the package isn't on GitHub, and *Play* stayed on. *Cancel* and going on were not tried there.
- **The games:** all three run in 3D with and without HD pictures, also walking at a slant; quick save and quick load in
  *Strahd's Possession*; *Quit* leads back to the list, and `Player-prev.log` then holds the log of the game just played.
- **macOS:** the game list and all three games ran without an error in the log.

v0.5.0 (25 December 2026; the macOS build without a window and without sound; the Windows build was not started):

- **The games:** the game list and all three games ran without an error in the log, *Strahd's Possession* in English and with
  `"languages": { "strahd": "de" }` from the German files.
- **The release:** its eight files, loaded from GitHub, are the packed ones byte for byte.
- **Not tried:** Windows itself, the sound, and the update from the published release on macOS.

v0.6.0 (25 December 2026; the macOS app out of its installer, without a window and without sound; the Windows build was not started):

- **The games:** the game list and all three games ran without an error in the log.
- **What's new:** by the log it opens once with a `settings.json` or a `data-path.txt` from before, not at the second start, and not
  after a first installation.
- **The release:** its eight files, loaded from GitHub, are the packed ones byte for byte.
- **Not tried:** Windows itself, the sound, and the update from the published release.

v0.7.0 (26 December 2026; the macOS app out of the installer of v0.6.0, brought to 0.7.0, without a window and without sound; the Windows build was not started):

- **The update:** 0.6.0 finds 0.7.0 through `DREAMFORGE_UPDATE_FEED`. `UpdateMac`, called by hand and without the restart, makes the full package's content out of the delta and swaps the app; the signature is valid after it.
- **What's new:** by the log it opens once after the update, not at the second start, and not after a first installation.
- **The games:** the game list and all three games ran without an error in the log. Settings from 0.6.0 stay, and a save of each game written by the code of v0.6.0 soon after the start loads.
- **The German texts:** the engine's loading code, outside the app, says so when the release is missing, and puts both packages in place from a server of one's own.
- **Window values:** macOS keeps the app's window size and session counter in the real account even with a home folder of one's own (`com.github.wittchen.dreamforge.plist`): export them before a trial and import them after it.
- **After it was out:** the app of 0.6.0 finds 0.7.0 on GitHub, and the engine's loading code puts both packages in place from the release `texts-1`.
- **The click on *Update*:** the owner updated his installed macOS app from 0.5.0 to 0.7.0 with it. By the log it took the deltas of 0.6.0 and 0.7.0, started again as 0.7.0 and opened *What's new* by itself; the signature is valid.
- **The button for the German texts:** in the built app, in a home folder of its own, *Deutsche Texte laden* loaded both packages from GitHub, *Deutsche Texte sind da* showed and the button was gone. By the log *Menzoberranzan* then had 1,540 texts in place and *Stone Prophet* 2,026, none left in English.
- **Clicks from outside:** Unity takes them only while its window is in front, and with two copies of the app running, macOS's window control reaches the one started first.
- **Not tried:** Windows itself and the sound.

## Open

- macOS: the app's `CFBundleShortVersionString` takes `bundleVersion`; a pre-release such as `1.0.0-beta.1` is no valid value there (Apple wants up to three numbers), so `pack.sh osx` refuses one, and a pre-release could only go out for Windows and Linux.
