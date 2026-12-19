# Picture probes

Small console programs that draw a 2D screen of *Strahd's Possession* from your own game files before the screen is built in the engine. Each one starts the real quick start (`GameWorld.Start` with `SAVE01`), composes the screen with the fork's drawing code (`IndexedCanvas`, `ScreenArt`, `PlayScreen`, `InventoryScreen`, `MessageLine`) and the original's layout as revenloft-re describes it, and writes PNGs plus a `run.txt` log. The pictures settle position, size and colours of each part before any Unity code is written, and later serve as the reference the built screen is compared with.

| Folder | Screens |
|---|---|
| `spellbooks/` | Spell panels in the strip, caster icons, target prompts, spell effects, the spell book in the inventory with a scroll, the memorize and pray books, the rest menu and its prompts |
| `automap/` | The map screen: start, a note, detect enemies, an explored path, another level, all cells seen, and the picture sheets `RES0` HUD+0x34..0x3f with their colours |

They reference `dotnet/DreamForge.Tests` and find the game files the way the tests do: `GameData.Require` reads `data-path.txt` at the repository root ([../../docs/data-setup.md](../../docs/data-setup.md)). Without game data they stop with the same message the tests show when they are ignored.

## Build and run

From the repository root, under the shared dotnet lock and at background priority (`taskpolicy` is macOS; elsewhere drop it). Build and run separately; `dotnet run` would pass `-m:1` on to the program.

```bash
tools/dotnet_lock.sh taskpolicy -b nice -n 15 dotnet build tools/picture_probe/spellbooks -m:1
tools/dotnet_lock.sh taskpolicy -b nice -n 15 dotnet run --no-build --project tools/picture_probe/spellbooks -- OUT
```

`OUT` is the folder for the pictures; without it (or with `-`) they go to `dreamforge-picture-probe/<probe>/` in the system's temp folder. `automap` takes more arguments after `OUT` (the cells to explore, the other level and where to enter it); its `Program.cs` header lists them.

## A probe for a new screen

1. Copy one of the folders, rename the `.csproj` and keep `Start`, the palette code and `Save`.
2. Write the drawing as revenloft-re does it, one method per original function, its name in the comment. Use the fork's composers where they exist, so the picture shows what the engine will draw.
3. Put example states in `Main`: change the quick start party in memory (spell cells, hit points, items); never write a save.
4. Log the numbers a picture can't show (counts, indexes, which branch was taken) to `run.txt`.
5. Keep the probe in `tools/picture_probe/`: it redraws the reference pictures when the built screen is compared with them.

## The output is game content

The PNGs and `run.txt` hold graphics and text from your game files. Keep them out of this repository (`OUT` outside it, or a folder Git ignores) and never send them to outside services.
