# Architecture

> Draft 2, 9 December 2026, after two reviews. The engine today is shaped around *Menzoberranzan*. This page is the target. The system interfaces are provisional until a second game runs on the simulation.

## Goals

1. All three games run on one engine: *Strahd's Possession* first, then *Menzoberranzan* and *Stone Prophet*.
2. By default the engine behaves like the original, so every step can be checked against the original game in DOSBox.
3. Modernisation (resolution, HD art, comfort, better algorithms) comes later, one part at a time, behind switches. The switches exist from the start; nothing modern is built yet.
4. Each part can be changed or replaced without touching the others.

## Principles

- **Dependencies point down only.** A lower layer never calls a higher one.
- **Game logic doesn't know Unity.** It is plain C# and runs in tests without the editor. Unity only shows pictures, plays sound and reads input.
- **Nothing Unity computes reaches a rule.** Presentation sends raw input only. What the party sees and what is under the mouse comes from the port of the original's view computation, at the original's resolution.
- **Game differences live in `DreamForge.Games` only.** A test fails if a type outside it is named after a game or code outside it branches on the game.
- **Ported code keeps its shape.** Where the original draws a frame or waits in the middle of a rule, the port does the same (see "Control flow").
- **Random numbers, ticks and clocks are game state.**
- **Ported code says where it comes from**, in a form a tool can list (see "Provenance").

## Layers

```
  Presentation   (Unity: 3D view, scaling, HD art, input, audio, Steam presence)
       |
  Games          (one folder per game: profile, main loop order, story code, state part, screen layouts)
       |
  Simulation     (game state, systems, view computation, 2D screen code, file access interface)
       |
  Formats        (files to typed data and back: RES, levels, saves, pictures, text)
       |
  Core           (byte readers, fixed point, RNG arithmetic, provenance attributes)
```

| Layer | Assembly | Unity? | May use |
|---|---|---|---|
| Core | `DreamForge.Core` | no | nothing |
| Formats | `DreamForge.Formats` | no | Core |
| Simulation | `DreamForge.Simulation` | no | Core, Formats |
| Games | `DreamForge.Games` | no | Core, Formats, Simulation |
| Presentation | `DreamForge.Presentation` | yes | all of the above |
| Steam | `DreamForge.Steam` | yes | Core, Games, Presentation, Steamworks.NET; nothing uses it (see "Presentation") |
| Diagnostics | `DreamForge.Diagnostics` | compiled in the editor only (`defineConstraints: UNITY_EDITOR`; `includePlatforms: Editor` would make it an editor assembly whose components scenes can't hold) | all; developer tools in `Runtime/Diagnostics/`, never in a player build (no scene of the build may use them) |
| Build | `DreamForge.Build` | editor only | Unity's editor; player builds ([data-setup.md](data-setup.md#5-player-builds)) |
| Tests | `DreamForge.Tests` | no | Core, Formats, Simulation, Games, and the Unity-free halves of Presentation: Steam (`SteamLaunch.cs`), the settings file (`EngineSettings.cs`), the key table (`SimulationKeys.cs`) and the camera between two scenes (`SceneInBetween.cs`) |

The four lower assemblies set `noEngineReferences: true`. Plain SDK-style `.csproj` files over the same source folders, plus one test project, let the tests run with `dotnet test` without Unity. One architecture test checks the rules that assembly references can't: no game names or game branches outside `Games` (in Core, Formats and Simulation by their types and members; in Presentation, which doesn't compile without Unity, by the code of `Runtime/` without its comments), Simulation uses Formats' typed data only, and only the Steam module uses Steamworks.NET. The test reads names, not numbers or comments. Item numbers, texts and other values only one game has also live in its `Games/<game>` folder and reach Simulation through the profile's tables (`ItemTables`, `ClickTables`); comments and attribute texts below `Games` carry no game names and no values read from game data. A review checks both. Known exception: `GameClock.RegenerationRing` still holds an item number in Simulation. `dotnet test` compiles only the Unity-free files of `Runtime/` named in the table; everything else under `Runtime/` is compiled by Unity alone, so `dotnet test` doesn't see its compile errors (for example an `out` value used in a conditional expression, or CS1628 in a local function). Read a change under `Runtime/` line by line before it goes to the editor. Presentation logic that needs a test goes into its own Unity-free file under `Runtime/` and into the test project's compile list, like `SceneInBetween.cs`. Without the editor, `Runtime/` can still be compiled by a separate SDK project against Unity's player assemblies; it is not part of the repository.

### Core

Byte-order readers, fixed-point maths, the arithmetic of the original random number generator (its state lives in the game state), small value types (`CellPos`, `Facing`) instead of Unity's, and the provenance attributes. No state, no file access.

### Formats

Turns bytes into typed data and back. No rules, no drawing.

- One reader per format. Where games differ only in sizes and offsets, the game hands the reader a descriptor: `LevelLayout` (level part sizes), `TextureLayout` (RES types of walls, tiles and shapes, wall height), `SaveLayout` (where `SAVE.DAT` keeps the party, position and built-in characters, and the record's fields) and `CharacterTextLayout` (where `T` keeps the names of character fields, and the portrait entries). A second reader exists only where the structure differs, and then it lives in that game's folder.
- Saves and levels are images that keep every byte: known fields typed, the rest kept raw. Reading and writing back gives the same file. Saves stay compatible with the original game in both directions.

### Simulation

The game itself, without Unity.

- **State:** one `GameState` with a shared part and a part owned by the game. It holds the party, position, levels in play, flags, script registers, the RNG state, the raw tick counter, the boot tick and the game clock with its running stack.
  Built so far (`Simulation/State`): `GameState` with the quest flags, level, position, facing, party, effect counters, held item, missiles, story event and requests, and its groups `ClockState`, `MotionState` (the six movement axes), `InputState` (keyboard, mouse, click ring) and `LevelState` (one visited level: its records, per-column lists and doors, its figures, fixtures and floor items as life records). `ReadSave` fills it as `save_read` does. The contracts to the rest: `IStoryHooks` (the game's story rules), `ScreenLayers` (the screens the simulation draws itself, see Screens), `SceneFrame` (what Presentation draws, captured where the original draws) and `GameEvents` (sounds, music, menu, clicks for Presentation).
- **Input and clock:** `Simulation/Input` ports the keyboard handler and its readers (`Keyboard`), the mouse callback and the capture mode Space switches (`Mouse`) and the movement panel and view zones (`MovePanel`); `Simulation/Clock/Ticks` the tick hook, the running stack and the frame mark; `Simulation/Clock/GameClock` the game clock's hours (the time of day goes on every 0x438 ticks, healing at midnight and by the ring of regeneration, the half-hourly effect step). Presentation sends raw events (key down and up by scan code, pointer, captured motion, sight hit, mouse look turn), never game actions.
- **World rules:** `Simulation/World/PartyMotion` ports the movement and the collision tests of every mover (`move.c`: standing at a point against walls, doors, marked cells, teleporters, figures, fixtures and the party; the party's step with sliding along walls, the members' search for a secret door around the cell entered, the marked cells' sound, the trigger markers, teleporters and spinners it leaves and enters; the per-frame motion; the teleport). A member's spoken line (the found secret door) is `PartySay`, a sentence in the stone frame that waits for a click (and a `PartySays` event for the log); `LevelEntry` enters a level, a sequence, because arriving may say something, (the entry flags, the old level kept in `GameState.Levels`, a new one read through `LevelSource` with its figures, fixtures and floor items placed, the fog limit and the palette set); `Simulation/Scripts/TriggerScripts` runs a level's trigger scripts, whose state part is `CellObjects.Apply(GameState, TriggerAction)`; sounds and music go to `GameEvents` as `Sound`, `MusicFade` and `Music`, the text page is `TextPage` (drawn, the script waits for a click), the missile still a `TriggerOperation`. `WorldStep` turns the figures' and fixtures' frames and timers once per world step (`world_step`; walking, attacks, thrown items and missiles are placeholders). `WorldClicks` takes the clicks of the ring (`ui_click_dispatch`): a click in the 3D view walks or uses the wall, door, switch, lock or picture the ray cast finds under it (`interact_click`, with the far wall, switches and locks after the game's `ClickTables`), takes a floor item Presentation's sight hit names (with "You pick up" and its name in the message line) or hands a figure or fixture it names to the game's rules (`interact_click_sprites` after the hit; the hit itself is Unity's until the draw list ports), tells Presentation what the pointer is over (`PointerTarget`, `view_target_at_cursor`), and switches step mode; a hand button uses its item or swaps it with the item on the cursor and a portrait opens the inventory (`HandUse`), while the spell panel boxes go to Presentation as `Click` events; with an item on the cursor a click in the view that hits nothing throws it (`ThrownItems`); doors sound as `Sound` events. What only one game decides goes through `IStoryHooks` (`TouchWall`, `FixtureTouched`, `LevelEntryFlags`, `SetPresence`, `Arrive`, `Teleported`, `StoryState`, `TriggerStory`, `DispatchEvent`, `PointerTarget`, `SpriteClicked`, `ItemPickedUp`); a wall the game answers with 2 is handled and blocks, so the move ends where the game put the party. The third answer exists because of B109: in the original a mirror fires once per touch (`story_mirror_touch` returns 1, so `move_can_stand_at` ends at once, `move.c:441`); answering 0 (blocked) instead would let `party_move` retry the row and the column alone and touch the same mirror again (double damage, two half turns that cancel). Strahd's answers are `Games/Strahd/StrahdHooks`, which hands them to `StrahdWorld` (the figures' presence by hour and quest flags, the possessed members' lines, arriving in a level, the companions leaving, the finale), `StrahdStory` (the story events and the party's remarks, the possession, Strahd's return, Irmgarde breaking the wall, what a film does to the game; films and conversations are placards until they are ported, `Scene` and `Conversation` events for the log; the defeat too is a placard) `StrahdMirrors` (the mirrors' hurt, gate and flight) and `StrahdSprites` (who talks, who greets, which hostile figure takes a click, which fixture shows a picture, what the relics and the pieces start; the pointer's shape for each). `Simulation/Rules` holds the original's fixed-point products (`FixedMath`) and dice (`Dice`).
- **Items:** `Simulation/Items` keeps the party's items as the original does: 21 slots per member with weight, encumbrance band and carrying limit (`PartyInventory`), the containers' contents with their identified marks (`Containers`), the charge counters and each member's open container (all taken from `SAVE.DAT`), the item on the cursor (`GameState.SetHeldItem`, its picture `CursorSprite`), what may go where (`EquipRules`, `HandRules`, `ItemRules`), taking and dropping floor items (`FloorItems`), the hands (`HandUse`: use, swap, put away; their busy and ready times run out in the main loop) and thrown items as floor items in flight, moved by the world step (`ThrownItems`). The game's tables come through `WorldRules.Items` (`ItemTables`; Strahd: `StrahdItems`) and its own item uses through `IStoryHooks.UseItem` (`StrahdItemUse`, `StrahdStoryItems`). Hits of thrown items and arrows and spells cast from items are placeholders until combat and spells.
- **Systems:** World (cells, doors, triggers, exits, level change), Party, Items, Rules (armour class, experience, dice), Scripts (dialogue and quest interpreter), Combat, Spells, Monsters, Clock, Rest, Saving, Character creation. Each has an interface for putting a game together.
- **View:** the port of the original's view computation without pixels: ray cast, cells crossed, column records, sprite projection and the sorted draw list. Rules read it, as in the original. Its output is also the scene description Presentation draws. Ported so far: the projection (`ViewProjection`, from S's `SINTAB` read by `Formats.ViewTables`: focal lengths, eye height and eye distance as camera values; [formats/sintab.md](formats/sintab.md)); the ray cast without drawing (`RayCast`: per column of the 3D window the record of the wall met, in `GameState.Rays`, from which `PickWallPoint` gives the wall under a click; the cells crossed become the map's "in view" and "seen" marks, `ApplyViewCells`, which Strahd's main loop runs each frame where the original draws its scene; `ViewTables` reads for it the tangent table and each tile size's rows per texture row); the switch `EyePlacement` (`Original`, or the modern `InParty`); floor and ceiling per screen row in the original's pixels, and the sky (`ViewBackdrop`, `ViewSky`, the picture Presentation's `ViewBackdropView` shows behind the 3D walls; the seed of the game's random numbers from the tick count that the original sets after drawing the sky is set by Strahd's main loop in the frames where the original draws it) with the original's distance shading (`RowShade`; walls by drawn size, `WallShade`, drawn by the wall shader) and light level. The light and the sky's objects are game state (`SkyClock`): a level without a sky takes its own ambient light and boost when entered, on a level with a sky every new hour sets the hour's darkness and moves the sun or moon; Presentation reads ambient light, boost and hour from the scene frame and the sky's objects from the state when the hour changes.
- **Screens:** the 2D screens (head-up display, inventory, character sheet, spell panel, automap, dialogue, menus) are shared screen code. It draws into an `IndexedCanvas` at the original resolution and records each drawing call; the layout data (rectangles, RES entries, cursors) comes from the game. `ScreenPicture` reads one whole picture (RES file, entry, palette) from a game's files, for the engine's own screens such as the game list. The first is `PlayScreen`, the frame around the 3D view with the party strip; its descriptor `PlayScreenLayout` holds the frame's pictures, the palette set per level, the portrait boxes, the party strip, the cursor entry (`CursorEntry`), the compass (`CompassLayout`, drawn by `PlayScreen.Compass` as a picture of its own over the frame) and the controls (`PlayScreenControls`: click areas, movement zones of the panel and the 3D view, the menu row; null = the engine's controls of M). The screens of the simulated world draw themselves into three layers over the play screen, `GameState.Screen` (`ScreenLayers`: the picture over the 3D view, the message line and the page): `ViewPicture` (the mirror's flight and flash, view picture n at the view's corner with the view frame's pieces over it, drawn with each scene), `MessageLine` (`hud_msg_draw`, `hud_msg_expire`), `StoneFrame` (`ui_draw_stone_frame`, its tiles from the game's random numbers), `TextWrap` (`gfx_draw_text_wrapped`), `PartySay` (`hud_party_say` with the portrait and `dialogue_expand_alternatives`), `TextPage` (the trigger scripts' text), `PicturePage` (`ui_show_picture`) and `Placard` (not the original's: a stone frame naming what is not built yet, its tiles from numbers of its own). A fourth layer, `Full`, is a whole screen instead of the play screen (`OpenFull`, `CloseFull`): the inventory (`InventoryScreen`: the four members' columns with sheet, paper doll, pack and the open container's window, laid out by the game's `InventoryLayout` through `WorldRules.Inventory`; Strahd: `StrahdInventoryLayout`); documents (`DocumentPage`) and the magnifying glass (`Magnifier`) lie on the page. They read their pictures, fonts and strings through `ScreenArt` (the RES files and T, the bases of INIT entries the game's `WorldRules` name). Each page is a sequence that waits for the click as the original does; Presentation's `ScreenOverlay` only shows the layers, again when their `Version` changes; the whole-screen layer also when its calls grow (it only grows until it closes, so with HD art only the new calls are drawn on).
- **Files:** `DataPaths` finds the game folders from `data-path.txt`; `GameCheck` checks a game before it can start (docs/data-setup.md, section 3: its line in `data-path.txt`, the files every game needs, the level count) and returns ready, warning or missing with a reason. Planned: a small interface for the game's files: open a game file by name regardless of case; read, write, list and copy in the save and work folders. One implementation with `System.IO`, one in memory for tests. Level changes, saving and loading happen inside the simulation through it.

### Games

One folder per game: `Games/Strahd/`, `Games/Menzo/`, `Games/Prophet/`. Each holds:

- the profile: a class that puts the game together from shared systems, its own code and the settings. Today `GameProfile` holds the data key, the format descriptors, the play screen descriptor `PlayScreenLayout`, the switch `HasCharacterScreenArt` (false: the engine's plain character sheet and no portrait effects instead of the character screen and effect pictures known from M), `AnglesClockwise`, which way the game counts its facing angle (`Simulation.Facing` turns it into the engine's yaw and back), the 3D view's descriptor `ViewLayout` (projection from `SINTAB`, floor and ceiling as the original's picture behind the view, light tables; null = the engine's observed view of M), and what the game list shows: `Title`, `LevelCount` (the count `LEVELS.DAT` should hold) and `TitlePicture` (a `ScreenPicture`; null = a grey tile); `GameProfile.All` lists the games, `GameProfile.Default` names the game new scene components start with (Presentation never picks one by its place in the list), and `GameProfile.ForKey(key)` is the one place that maps a data-path.txt key to a game; a game whose world runs on the simulation (Strahd) also sets `World` (`WorldRules`: its main loop, story rules and hostile figure types) and its click tables `Clicks`, and `GameWorld` makes its `GameState` from the game's files (figure types, fixture block radii, sky sets, view layout and tables, palette sets, the world sound base) and starts it from a save,
- the order of its main loop and its frame,
- story events and other code only this game has,
- its part of the game state and the mapping between its save image and the state,
- format descriptors and any reader of its own,
- its screen layouts as data in original pixel coordinates.

No game identifier leaves this assembly; lower layers get the game's parts, not its name.

### Presentation

Unity. It turns keys and mouse into raw input (mouse in the original's screen coordinates), pumps the simulation (see "Control flow"), draws the scene description in 3D, uploads the 2D canvas or replays its drawing calls with HD art, scales the picture, and plays the sound events. It never writes and never reads game rules. Resolution, widescreen, HD, the game list and Steam presence live here. The game list (`Runtime/Launcher/`, scene `Launcher.unity`, first in a player build) shows every game of `GameProfile.All` with its `GameCheck` and title picture, and a settings row that writes `settings.json` (see "Settings and data"); `GameStart` keeps the game chosen there or with `-game` and loads the game scene, whose `LevelLoader` takes it instead of the scene's game. Steam presence is an assembly of its own, `DreamForge.Steam` (`Runtime/Steam/`): the only code that uses Steamworks.NET. It starts once per process when the game starts: it finds the `LevelLoader` after the first scene that has one has loaded (the game list has none) and reads the game's `GameProfile.SteamAppId`; Presentation doesn't know it exists ([data-setup.md](data-setup.md#4-steam-presence)).

For a game whose world runs on the simulation (`GameProfile.World`, Strahd) `LevelLoader` adds `SimulationHost`, which pumps the game's main loop every Unity frame (see "Control flow") and shows its state: the level, walls, door leaves, figures and floor items when the scene's versions change, the camera on the party's spot and facing, and through `ScreenOverlay` the message line, the pages and the inventory the simulation draws (the inventory on black, instead of the play screen). `SimulationInput` turns Unity's keys into the original's scan codes after one table (`SimulationKeys`, the only place the keys are set; the engine's own keys never go in) and the pointer into the original's screen pixels with Unity's hit on a figure, fixture or floor item (`LevelLoader.SightAt`, the state's number of each; while the game has captured the mouse, its motion as the driver's counters, with Unity's pointer locked and hidden and no mouse look turn); mouse look sends its turn as hundredths of a degree and the picture turns at once. The pointer's shape follows what the game says is under it (something to use or talk to, a hostile figure); with an item on the cursor its picture rides on the pointer. The party strip (`GameFrame`) shows the hands' state from the game state, and a floor item in flight stands lifted and faces its flight. A click on a portrait goes to the game, which opens its inventory; the engine's keys C and 1 to 4 send such a click, Delete goes in as the inventory's drop key (the original's D), and the engine's E, G and I do nothing. Fixtures show the state's frame (a secret door loads its open frame too, so it shows when a script opens it) and the figures' and fixtures' animation runs on the simulation's world step, not on a clock of Unity's. With the switch `inBetweenFrames` the camera glides between the party's places of two scenes (`SceneInBetween`, on the simulation's clock; the facing glides too, but mouse look's turn shows at once). Nothing is pumped while the menu or the view from above is open, so the game's clock stands. Menzoberranzan and Prophet keep the old walker.

Mouse look is a player's option of the presentation (`settings.json`, the game list's settings row; M for the running game). The camera stays level as in the original: tilting shifts the whole picture, the floor and ceiling picture included, by up to 127 rows of the original's 256-row window (`Simulation.ViewShift`, applied to the projection matrix in `LevelLoader`), so a point at row y of the shifted 3D view is the original's row y + shift; the floor, ceiling or sky the shift brings into view beyond the original's window goes on with the original's own row tables (`ViewBackdrop.DrawBeyond`, formats/sintab.md, "Floor and ceiling rows"); a click there goes to the simulation as the original's click at that sum. When the pointer is locked, `Simulation.MouseLookPointer` decides; the locked pointer stands for the centre of the 3D view, where the left click acts, marked by a crosshair (`MouseControls`).

Unity draws at most 30 pictures a second in the editor and in development builds and 60 in a release build: `FrameRateLimit` (`Runtime/Launcher/`) sets `Application.targetFrameRate` once before the first scene, for the game list and every game, and turns vSync off (`QualitySettings.vSyncCount = 0`), because with vSync on the player ignores the target and a 120 Hz display would get 120. Without a limit the editor drew 650 to 700 pictures a second and kept a core and the graphics card busy; the quality levels' `vSyncCount: 1` (`ProjectSettings/QualitySettings.asset`) is overridden at start, and the editor gets it back when Play ends. This is an engine addition: the original draws at most 9.1 pictures a second, and the simulation's clock and its world steps keep their own pace at any frame rate (`SimulationHost` counts ticks from the time that has passed; `SpriteFrames.WorldStepSeconds`).

The Unity project uses the **Gamma** colour space, so every palette colour reaches the screen unchanged. In Linear, the editor's IMGUI (`OnGUI`: frame, portraits, party strip) encodes to sRGB once in its shader and the game view's sRGB target encodes again, which made the 2D screens visibly paler (wood 170,109,81 shown as 213,175,152). The game has no lighting that would need linear maths. The 3D code handles both colour spaces (`LevelGeometryBuilder`).

## Control flow

The original's rules don't return once per frame: a spell, an item use or a story scene draws frames and waits for ticks or input in the middle of its code. The simulation is therefore a resumable process:

```csharp
// Ported code: yields where the original drew a frame or waited.
IEnumerable<Request> CastRayFan(...)
{
    for (int i = 0; i < 4; i++) {
        ...
        yield return Request.Frame(waitTicks: 3);
    }
}

// Host side: Presentation calls this every Unity frame.
Request Advance(int ticksElapsed, IReadOnlyList<InputEvent> input);
```

- A request is one of: `Frame(waitTicks)` (the picture is ready: show it, then wait), `WaitInput(mask, ticks, result)`, `Ask(question, answer)`. Stepping the world is not part of `Frame`: ported code calls it where the original calls `world_step_and_render`, because sequences such as `spell_play_fx` draw frames without a world step. Results come back in a small `Out<T>` holder.
- Presentation draws when a frame is requested and resumes the simulation when the ticks have passed or the input has arrived. No thread; fully deterministic; the same pump runs in tests with scripted input and a virtual clock.
- The order inside a frame is the game's own (Strahd: animate walls, compute view, mark cells seen, world step, collect sprites, draw HUD). It is ported as code in the game's folder.
- The pace comes from the game's loop: Strahd's main loop waits 2 ticks of the 18.2 Hz timer per frame, other sequences 1 to 120 ticks. Comparisons with DOSBox count frames, not seconds.
- Nested sequences run through `SequenceRunner` (`Simulation/Flow`), a stack of running iterators: an internal `Call(subSequence)` request pushes the sub-sequence, and its end resumes the caller in the same `Advance`; `Call` never reaches the host. `SpellFx.PlayFx`, the port of `spell_play_fx`, proves the pattern under tests. A method that returns a sequence does nothing until it is run: calling it as a statement compiles and is silently lost. Call it with `yield return Request.Call(…)` inside a sequence, or run it in tests (`TestWorld.Run`, or `TestWorld.RunClicking` where it waits for clicks). After turning a method into a sequence, search all its callers.
- With a game state (`new SequenceRunner(sequence, gameState)`, through `IRunnerHooks`) every input event goes into the state as the original's interrupt handlers put it, the ticks pass one by one through the tick hook, and a wait ends as `clock_wait_ticks` ends it: polled once when it starts, then after each event and tick. Strahd's main loop (`Games/Strahd/StrahdMainLoop`, the port of `game_main_loop` and its caller `main`, with the pause, the time of day key and the timed scripts) runs this way; the calls in it not ported yet stand at their places as placeholders.
- The host is `Runtime/World/SimulationHost`: it runs the game's start (`GameWorld.Start`, a sequence, since entering the first level may say something) and then the main loop in one runner; each Unity frame it passes the ticks of the 1193182 / 65536 Hz timer that have gone by (at most 18) and the frame's raw input to `Advance`, then takes the captured `SceneFrame`, the `GameEvents` and the screen layers.

## Switches: original and modern

- A switch is a typed setting: one enum per switch, default `Original`, for example `PathfinderKind { Original }`. A modern value is added together with its code.
- A switch sits where a modern variant will replace something: a small interface inside a system (`IPathfinder` inside Monsters), cut when the port reaches that spot. Not one switch per whole system.
- The profile wires implementations with a plain `switch` on the settings.
- Presentation has its own switches, for example mouse look (`settings.json`, default: the original's free pointer) or frames drawn in between (`inBetweenFrames`, default: the party's place moves only with the original's scenes).

## Provenance

```csharp
[PortedFrom(Source.StrahdCode2, "FUN_0002c328")]
[PortedFrom(Source.RevenloftRe, "src/game/dice.c", "dice_roll")]
[NotOriginal(Kind.Inferred, "door speed is 0 in every door record")]   // observed, inferred, placeholder or addition
```

- Each `Source` names one exact program file or revenloft-re commit, pinned by checksum.
- The doc comment says in one or two sentences what the function does.
- Known bugs of the original (revenloft-re `docs/refactor/original-bugs.md`) are marked where the port meets them: `[OriginalBug(id, original, now, where)]` when the port fixes one, `[OriginalBugKept(id, decision, where)]` when it keeps one on purpose. `docs/ported.md` lists both.
- A bug of the original that the fork finds itself, not in revenloft-re's list, gets the next free id `DF-E<n>` (find the highest with `grep -rhoE "DF-E[0-9]+"` over `Unity_DF_Alternative/Assets`, `docs` and `dotnet`) and is marked the same way; its attribute text says that the find is the fork's. The owner decides it like the known bugs.
- Fixing a known bug of the original that changes save-game bytes or the game's balance, or where it is unclear whether it is a bug or intent, is decided by the owner per stage before it is built; the stage's bug list shows each with what the original does and what a fix changes. Clear fixes go in without asking; bugs kept for a later review carry `[OriginalBugKept]`.
- A test lists every attributed member and compares the list with `docs/ported.md`; it fails when the file is stale. A system's original variant is complete when no `NotOriginal` is left in it other than `Addition`, which marks engine additions the original never had (Steam presence, choosing the game at start).
- Attribute texts go into the tables of `docs/ported.md` as they are, so they must not contain `|` (write ‘the size of the strafe’, not `|strafe|`).

## Settings and data

| File | Content | In the repository? |
|---|---|---|
| `data-path.txt` | where each game's files are | no |
| `settings.json` | simulation switches; presentation settings (today mouse look; later resolution, HD) in their own section | no; defaults are in code |
| environment variables | `DREAMFORGE_DATA_PATH`; Steam presence: `DREAMFORGE_STEAM`, `DREAMFORGE_STEAM_APPID` ([data-setup.md](data-setup.md#4-steam-presence)) | no |
| HD folders | upscaled art, per game | no |

`settings.json` lives in Unity's `persistentDataPath`, the folder where a player looks for `data-path.txt` first ([data-setup.md](data-setup.md#5-player-builds)); in the editor too. `Runtime/Settings/EngineSettings.cs` reads and writes it with Newtonsoft.Json (Unity package `com.unity.nuget.newtonsoft-json`, NuGet in the test project) and has no Unity in it, so the tests run it. A missing or broken file, a missing value or one the engine doesn't know means the default, which is the original's behaviour; saving keeps everything else the file holds. A file that can't be read (broken JSON, for example a comma as the decimal point: numbers take a point) is never written over: the game list's settings row says why and its switch doesn't change the file until the file is fixed or removed and the list started again. The first section is `presentation`:

```json
{ "presentation": { "mouseLook": "Look", "lookSensitivity": 0.12, "inBetweenFrames": false } }
```

- `mouseLook`: `Original` (default) or `Look`, the switch the game list's settings row shows and writes.
- `lookSensitivity`: degrees the view turns or tilts per pixel of mouse movement (default 0.12). There is no control for it; edit the file.
- `inBetweenFrames`: `false` (default) or `true`, the second switch of the game list's settings row: with the simulation the camera glides between two scenes instead of standing at each. The glide runs on the simulation's clock (the ticks passed, `SimulationHost`'s tickRest included), counted from the tick a scene was drawn at, so the camera moves the same way in every Unity frame and shows the party's place less than one scene late. The facing glides the same way, the shorter way round, but only the turn the game made (keys, move panel, the captured mouse); mouse look's turn (`mouseLook: Look`) shows at once, and the tilt is untouched. After more than 0.5 s of the simulation's clock between two scenes, or a move of more than two cells, the camera stands at the new place and facing at once; a turn of more than 45 degrees in one scene (a turn about, a turning field, a quarter turn in step movement) stands at once too (`SceneInBetween`).

## Testing

- **Formats and Simulation:** tests without Unity. Expected values come from the original: revenloft-re's tests, values read in DOSBox, the shipped data. Hashes of game data are generated locally and never committed.
- **Saves:** per game, every sample save read and written back is byte-identical.
- **Control flow:** scripted input and a virtual clock; a sequence yields the same frames and waits as the original.
- **One smoke test per game:** load the first level, take steps, no exception.
- **Pictures:** 2D screens compared without Unity; 3D frames against DOSBox frames. DOSBox screenshots are scaled and filtered, so pixels never match exactly (2 % on the quick-start floor). Compare palette colours with a tolerance per channel (15 was enough: 97.7 % on the free floor) and back the number with a one-pixel shift and a mirrored copy, which must score clearly worse (53 % and 15 %).
- **Rewrites:** a ported part keeps its tests; a rewrite must pass the same tests.
- **revenloft-re's expected outputs as templates:** `lev1`, `trig1` and `cast` print CRC-32 checksums (`t_crc`, `tests/t.c`: polynomial 0xEDB88320, start and end inverted), so ported tests rebuild chosen cases and, for `cast`, recompute the checksum. `move2` prints readable cases (`cs.*`, `pm.*`, `pmd.*`, `mot.*`) but uses stubs: the door state comes from an array (`ds[]`), not from door records, and `view_set_facing` only logs (case `fix54` shows facing 10 where the port turns to 180); its paths of 75 and 150 cells read outside the map in the original, so the port's tests use a 320×320 map.

Run them from the repository root with `dotnet test dotnet/DreamForge.Tests`. Tests that need game data find it through `data-path.txt` at the repository root (keys `strahd`, `menzo`, `prophet` with `.install` or `.cd`) and are ignored without it. Tests with values derived from game data write `dotnet/DreamForge.Tests/goldens.local.json` on their first run (result: inconclusive) and compare against it afterwards; the file is never committed.

## Where the present code goes

Moved in the first build step: the format readers to `Formats/`; the rule classes, `PartyItems`, `Inventory`, `IndexedCanvas` and `DataPaths` (Unity passes its root folders through `UnityDataPaths`) to `Simulation/`; the level and texture sizes of each game to its profile in `Games/`. `ShapeHashLogger`, `LevelMapLogger` and the data half of `FacePixelCheck` are tests in `dotnet/DreamForge.Tests`; the camera render of `FacePixelCheck` stays a Unity diagnostic.

| Today | Target |
|---|---|
| `Formats/ColumnShape` (shape canvas 192 rows), `Formats/ResFile` (stated tile size of type 5) | descriptors from the games' profiles |
| `World/LevelPlay`, `Door`, `Player/FirstPersonController`, the play part of `World/LevelLoader` | stay in Presentation as the **old walker** of Menzoberranzan and Prophet; Strahd runs on the simulation (`SimulationHost`), and the walker's Strahd parts (ported click rules, split door motion) are gone; deleted once the simulation covers every game |
| `World/LevelGeometryBuilder`, `LevelTextureCache`, `Billboard`, `SpriteViews`, `WallOverlays`, `HdArt`, `HdComposer`, `GameFrame`, `PortraitEffects`, `OnScreenLog`, panels, `MouseControls` | Presentation; screen rules in `CharacterScreen`, `PartyPanel` and `MouseControls` move to screen code when the ports of those screens replace them |
| `World/HdArtExport`, `DebugPalette`, `Formats/LevelReport`, the export methods of `LevelLoader` | `DreamForge.Diagnostics` (`Runtime/Diagnostics/*` is there already) |

Moved MonoBehaviours keep their `.meta` files, so scenes don't lose their scripts. Every new file or folder under `Unity_DF_Alternative/Assets/` is committed with its `.meta` in the same commit, also when it is written without the editor (worktrees, `dotnet test` only). `dotnet test` doesn't need it, but without it Unity creates one on its next import in whatever checkout it runs in, with a GUID of its own (presumably a different one in every checkout). Each `.meta` gets a fresh random GUID of 32 lowercase hex digits (`uuidgen | tr -d '-' | tr 'A-F' 'a-f'`). A file's `.meta` holds `fileFormatVersion: 2` and `guid: <32 hex>`, for example `printf 'fileFormatVersion: 2\nguid: %s\n' "$(uuidgen | tr -d '-' | tr 'A-F' 'a-f')"`; a folder's adds `folderAsset: yes` and an empty `DefaultImporter:` block (`externalObjects: {}`, `userData:`, `assetBundleName:`, `assetBundleVariant:`). Copy the shape from a neighbouring `.meta`. The simulation itself is built new for *Strahd's Possession* from revenloft-re.
