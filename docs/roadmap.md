# Roadmap

Future milestones for the Unity engine in `Unity_DF_Alternative/`. Kept short; details are worked out when a milestone starts.

## Done

1. `RES` directory reader
2. Level parser and ASCII map
3. Walkable 3D level, untextured
4. Palette and wall/tile texture decode; textured level 1 (walls, floor, ceiling), checked against the game in DOSBox for handedness and tile axes
5. All levels textured: wall-set starts and tile start from `INIT` (0 missing faces across all 35 levels), two-row walls, masked walls (type-6 shapes as faces, alpha clip); checked pixel for pixel on levels 1 and 0
6. Floor and ceiling under wall cells with a masked face (no more black sliver through level 0's broken palisade)
7. Doors, floor triggers, wall switches (E) and exits between levels, driven by the levels' trigger lists; walked through on levels 1 and 18
8. Wall overlays: switch and lock pictures (892 drawn across M), pixel-checked on levels 1 and 18
9. On-screen play log (L)
10. Spot check: one level per wall set (0, 40, 18, 47, 36, 9, 33, 21, 49, 42, 30, 44, 14, 45 for sets 0–13), rendered from the spawn. All 14 look coherent with no placeholder quads. Level 45's lower right (x 6–13, y 6–13) is open up to the map edge, so the dark map-edge debug faces show there.
11. Items, inventory and locks: items lie in the level as sprites, E picks them up (kept across levels), and a lock opens with its key. Walked through on level 21: switch, silver moon key, lock, door.
12. Set wall (trigger operation 4): secret walls open and close (levels 10, 24, 30, 35), and the geometry is rebuilt.
13. NPCs and objects drawn as sprites at their spawns (759 NPC and 5,678 object spawns, 0 missing shapes), standing on the floor or hanging from the ceiling. They are only drawn, with no behaviour yet.
14. Inventory list (I) and dropping items (G). A dropped key no longer opens its lock until it is picked up again.
15. Sprite facing: NPCs and objects show the view for their spawn facing and the viewer's angle.
16. Level state kept across level changes for the session: doors, set walls, enabled flags, and picked-up and dropped items. Exits within a level (level 24's teleport) keep it too. Nothing is written to disk yet.
17. Proportions: walls use a texel aspect of 5/3, which makes level 1's dartboard round; checked by eye against DOSBox. Row height, texel aspect and cell size can be changed live, and - and = step the texel aspect while walking. Sprites use the same texel shape, which fixes sprites drawn twice too wide since the sprites commit.
18. Collision: objects and NPCs block the player (checked in the game: the bar, tables and chairs block). An arrival inside one is moved to a clear spot.
19. Camera: eye height 0.5 of a row (was 0.6) and a 60° vertical field of view, both live in the inspector. At 0.6 the bar and tables you stand against were below the bottom of the screen. View selection was not inverted: renders from the room show the fronts, and no sprite in any level picks an empty view from any of 64 angles. The eye height is not from data; confirm against DOSBox.
20. Billboarding fixed: sprite cards only turned to the camera in hand-made test renders. Under URP the per-object camera callback gets no camera in normal frames, so in play the cards stayed fixed and went edge-on or vanished from the side and behind. Cards now turn from the render pipeline's per-camera hook. Checked over real frames on level 21: a Derro and a column, walked around in full circles and rendered from 8 angles, always face the camera. The Derro's picture changes with the angle.
21. Party: the party is loaded from a save (the first `SAVEnn` folder, or the one set in the inspector). A panel shows portraits, names, classes and hit points, P toggles it, and 1–4 or C open a read-only character sheet: race, sex, alignment, classes and levels, XP, HP, base AC, THAC0, abilities, equipment and backpack. The C# reader matches `tools/save_dump.py` line for line on both saves, and Drizzt reads as his published statistics.
22. Start where the save is: the party's save gives the level, position and facing. A Start At Saved Position switch (on by default) falls back to Level Number. Checked: the engine starts at the save's exact 16.16 position (6.5, 4.5) and (6.088, 4.5), yaw 180.
23. Armour class on the character sheet: base AC plus each worn item's AC byte, the magic plus of armour and shields, and the published dexterity adjustment, with the breakdown shown. An independent Python calculation gives the same result for all 10 characters in the quick-start save (Dulcineao 1, Aldicow 7, Drizzt −3).
24. The game's play screen (`RES2` 95) around the 3D view, which is drawn in the screen's 256 × 256 viewport, with the party portraits in its four boxes. H toggles it. The character screen is item 30. In S the screen is composed from two `RES0` halves per palette set (the level picks the set and its palette), the twelve view pieces and the original's party strip (portrait frame, portrait, health bar, caster icon, hand buttons); the save is read with S's layout and the cursors come from `RES0` 62; the compass and the screen's controls are item 32. S shows the engine's plain character sheet and no portrait effects. See images.md, "The play screen (S)".
25. Moving items: on the character sheet, click an item, then an empty slot on any member's sheet (1–4 switch members), or Put to send it to the shared inventory. A shared item clicked goes into a backpack slot. While the sheet is open the mouse is free and walking stops. Checked by driving the same click handlers: each move lands in the right slot, taken, empty and full slots are refused, and the total item count never changes. Weight and carrying rules aren't known yet, so none apply.
26. Portrait effects: the 48 × 80 effect sets in `RES0` play over a portrait, on the game screen, the party panel and the sheet. The transparent pixels of every frame match `res_sprites.py`. Nothing starts them yet; that waits on spells and status. O cycles through them on the selected character for testing.
29. 16-view objects use 8 pictures *(inferred from data, not observed in game)*: view v draws picture v mod 8.
30. The game's own character screen: four 80-pixel columns (empty slots show a web), each a paperdoll (mannequin, worn armour, helm and hand items, the backpack grid) or the statistics, flipped by the switch box. A portrait click opens it and a right click closes it; V switches to the engine's sheet with the shared inventory. Matches DOSBox screenshots of the original at every pixel; see images.md, "The character screen". Items move by click between backpack cells and every worn slot. Hands, body (armour, cloak or robe), head, neck, quiver and wrists are redrawn on the figure; rings go on the hand runes. AC follows at once. Equipping follows the original's observed routing and the manual's class and race rules; see types.md, "Equipping". Not known yet: what weight the clock shows.
31. HD overrides for all 2D art: portraits, item icons and worn pictures, mannequins, the character and play screens, cursors and portrait effects (`RES0`, `RES1`, `RES2`), one PNG per picture, partial sets allowed. Fonts stay original unless switched on. Another export writes every 2D picture with manifests; see hd-textures.md.
    - Before this, the bar read 16 pictures from its first shape, so its views 8–15 were the chair's pictures.
    - Checked by rendering from 16 points around the bar: all 16 views appear, and every one uses the bar's own pictures (`RES3` 1966–1973).
27. Mouse and keyboard like the original (M; S has its own click areas and zones, item 32):
    - **Mouse:** the game's own cursor is always visible, with no mouse lock. The 3D view is split into a 3 × 3 grid of zones laid out like the arrow pad, each showing its arrow cursor. Holding the left button moves or turns continuously and follows the cursor between zones; turn-around zones turn 180° per click; the middle zone uses, like E.
    - **Clicks:** the arrow pad works too. Portraits open the character sheet. The top-right button opens a menu: Load works; Save, Options and Quit are stubs.
    - **Keys:** W/S and up/down move, A/D strafe, the left/right arrows turn, and the keypad works like the arrow pad.
    - **Live settings:** zone boundaries and speeds. Mouse look is a player's option now (item 37).
    - **Checked** with queued mouse and key events: holding forward walked out through the inn door; sliding into turn left turned at 90° a second; releasing stopped; the menu opened and Load returned to the save's spot; a portrait click opened that member's sheet.
    - The attack cursor waits for combat.
28. Matched to M's original, observed in DOSBox (see images.md, "Observed in the original"):
    - **Movement** is smooth; a step option exists and is off. In S step mode is the original's own, switched on the compass (item 32).
    - **View zones** have boundaries at 5/16 and 11/16. The cursor stays the pointer until the button is held, then shows the zone's arrow.
    - **Turn-around zones** turn continuously while held.
    - **Turning** is 53° a second.
    - **Hand cursor:** over an item in reach (pixel-accurate) or a usable wall, the cursor is the hand. A click picks up the item or uses the wall.
    - **Checked with queued mouse events:** the level 21 key was picked up by clicking its pixels (60 px above them shows the pointer); the level 21 switch opened its door; a held turn-around turned 160°.
32. S's play screen controls, ported from revenloft-re (see images.md, "The play screen (S)"):
    - **Facing:** S counts its angle counterclockwise, so yaw = 360 − angle (`GameProfile.AnglesClockwise`, `Simulation.Facing`). The quick start (angle 270) now faces south as in DOSBox; exits that turn the party turn the same way as in the original. The Strahd scene starts where the save is.
    - **Compass:** `RES0` 59 scrolls under the window at (140, 276) with the facing, 192 positions to a full turn, with the original's edge shading; an HD file for the band is used when there is one (hd-textures.md).
    - **Click areas** as in the original's table: the movement panel's seven buttons, the view's zones in thirds (the top corners move forward and turn), the compass switching step mode ("Stepping Mode On/Off" in the on-screen log), portraits. Hands, caster icons and spell bars take the click and say "not built yet". The menu opens when the pointer reaches the top row of the screen. Over something to use the cursor is picture 1; a held view zone shows its arrow.
    - **Checked** without Unity: offsets and windows of the compass against an independent drawing that matches two DOSBox screenshots, click areas and zones at their edges (`dotnet/DreamForge.Tests`).
    - **Not yet:** speed by the distance from the view's edge, the double arrow's faster start, the message line, what hands and spells do.
33. Steam presence and player builds (issue #1; see data-setup.md, sections 4–6):
    - **Steam:** while S runs, Steam is asked to show its DLC (1904570) as playing; on by default, `DREAMFORGE_STEAM=0` turns it off, `DREAMFORGE_STEAM_APPID` tries another id. Without Steam one log line, and the engine runs as before. Only the module `DreamForge.Steam` uses Steamworks.NET.
    - **Builds:** Linux 64-bit and macOS players from the menu or the command line; `-game` picks the game. A launch option in Steam on Linux starts the engine instead of the original in DOSBox.
    - **Checked** without Unity: the switch, the app id and the start without Steam (`dotnet/DreamForge.Tests`).
    - **Not yet:** tried with a running Steam (which id Steam shows: DLC or collection), a Linux build (the Unity module is not installed), app ids for M and P.
34. S's view projection (issue #10; see formats/sintab.md):
    - **Projection from `SINTAB`:** 72.4° across and 47.4° down instead of the 82° observed in M, so near things have the original's size. The eye sits at 5/8 of a wall and 0.34 cells behind the party, as in the original; it swings around the party when turning.
    - **Switch:** *Eye Placement* in the `LevelLoader` inspector: Original (default) or In Party, a modern addition with the eye on the party.
    - **Checked** without Unity: the reader's offsets and the camera values on a made-up file, and S's own file gives 72.4°, 47.4° and 0.34 (`dotnet/DreamForge.Tests/ViewProjectionTests.cs`).
    - **M unchanged:** 82° and eye 0.6 (its `SINTAB` has another format).
35. S's floor and ceiling (issue #9; see formats/sintab.md, "Floor and ceiling rows" and "Shading"):
    - **As the original draws them:** textured from the level header's tiles, per screen row in 256 × 256 pixels with the original's row shading, behind the 3D walls; on all 32 levels. The 3D floor and ceiling remain for the view from above (Tab) and for walking.
    - **Light:** levels without a sky their own light level, levels with a sky the darkness of the hour, the hour taken from the save once (without a save 14:00).
    - **Checked** without Unity: shading and rows on worked examples, S's floors and ceilings are tiles, and the quick-start picture matches the DOSBox screenshot on 97.7 % of the free floor at the same pixels (`dotnet/DreamForge.Tests/ViewBackdropTests.cs`).
    - **Sky:** on the 11 levels with one, the sky colour of the light level (9 levels) or the sky set's clouds, sun or moon and mountains (levels 11 and 22), placed by compass angle as in the original; the sky of the quick start matches the DOSBox screenshot (`ViewSkyTests`, formats/sintab.md, "Sky").
    - **Walls:** darkened by their drawn size as the original does, dithered on its pixel grid (`WallShade`, formats/sintab.md, "Walls").
    - **Open:** the party's light and the scripted boost on levels with a sky; the hour stays as the save has it; the shade of sprites and decals.
36. Game list (issue #2; see data-setup.md, sections 3 and 5):
    - **List:** a player build opens with a tile per game: the title picture from the game's own files, the title, Ready, a warning or why it can't start, and Play. `-game <key>` skips the list. Without `data-path.txt` the list says where it looked; **Open folder** opens the folder for it. A settings row sits under the tiles.
    - **Check:** each game's line in `data-path.txt`, `LEVELS.DAT`, `COLORS` and `RES4`, and the level count (a different count is a warning); S's sky pictures `RES8` (missing: a warning).
    - **Checked** without Unity: the check's outcomes on stand-in files, the list of profiles, and S's title picture (`RES0` 97, palette 12) read as 320 × 400 from the game's files (`dotnet/DreamForge.Tests`).
    - **Steam:** the Steam presence starts when the game starts (its scene has loaded), not with the list. The launch option on Linux leaves out `-game`, so Steam's Play button opens the list.
    - **Not yet:** title pictures of M (`RES0` 11, palette unknown) and P (entry unknown); a way back from a game to the list (one start of the program plays one game).
37. Mouse look, a player's option (see architecture.md, "Settings and data"):
    - **Setting:** the engine's first `settings.json`, in `persistentDataPath` next to `data-path.txt`. The game list's settings row switches *Mouse look* (default off, the original's controls) and writes the file at once; `lookSensitivity` (0.12° per mouse pixel) is a value in the file, without a control.
    - **Looking:** with mouse look on, the pointer is locked: moving the mouse sideways turns the party, up and down tilts the view. The tilt shifts the picture up or down instead of tilting the camera, so walls stay upright, and it stops where the original's view ends (S: about ±23.5°, M: about ±40.8°; `Simulation.ViewShift`). In step mode the mouse only tilts. M switches mouse look for the running game; the setting stays.
    - **Clicking:** the locked pointer stands for the centre of the 3D view. A small crosshair (9 × 9 play-screen pixels, an engine addition) marks it; over something to use it turns into the game's use cursor, by the same rule as the free pointer. A left click is the original's left click at the centre (use, pick up, a door); a right click waits for the hands, as with the free pointer. Without the frame (H) the crosshair sits in the middle of the window; the view from above (Tab) has none.
    - **Floor and ceiling** (item 35) move with the shift: their picture hangs on the eye and goes through the same projection. The rows the original never draws (at the bottom when looking down, at the top when looking up, up to half the view) go on seamlessly with the law of S's row tables, at the shade of the window's edge row; above, the sky colour, or the sky set's top row without sun, moon and mountains (an engine addition; formats/sintab.md, "Floor and ceiling rows"). In M the 3D floor and ceiling fill them.
    - **Free pointer:** holding the left Alt (Option) key, the menu, the character sheet (M, P), the inventory (S) and the view from above free the pointer while they last; Esc frees it until the next click, which only locks it again (`Simulation.MouseLookPointer`).
    - **Checked** without Unity: a missing, broken or unknown setting means the original's behaviour, saving keeps the rest of the file, and a file that can't be read is never written over (`dotnet/DreamForge.Tests/EngineSettingsTests.cs`); the tilt brings the original's row 128 + shift to the centre and stays in the original's window, and when the pointer is locked (`MouseLookTests.cs`); the rows beyond the window continue S's row tables without a step at the edge and are all drawn at the largest tilt (`ViewBackdropTests.cs`).
38. S's items and inventory, on the simulation (stage 2 of the Strahd order; see architecture.md, "Simulation", items and screens):
    - **Items:** each member's 21 slots, the containers' contents, the charges and the open container come from the save; a floor item clicked goes onto the cursor and is dropped in the inventory or thrown from the view; a hand uses its item (throwing weapons, bow and sling, potions, documents, the magnifying glass, Strahd's story items) or swaps it with the cursor, with busy and ready times; equipping, weight and encumbrance follow the original's rules.
    - **Inventory screen:** a click on a portrait opens it (C and 1–4 too, an engine shortcut): the four members' columns with sheet, paper doll, pack and the open container's window; a right click closes it, Delete drops the held item. Documents and the magnifying glass show on the page.
    - **In Unity:** the held item rides on the pointer, the hand buttons show their state, thrown items fly as sprites. The engine's own inventory (I, G, E and the shared items) is gone in S; M and P keep it.
    - **Checked** without Unity: the rules against revenloft-re in `dotnet/DreamForge.Tests` (items, containers, hands, throws, the inventory screen's clicks and pictures).
    - **Not yet:** spells cast from items (spells); the throw and bow sounds (no sound output yet). Hits of thrown items and arrows came with combat (item 39).
39. S's combat, on the simulation (stage 3 of the Strahd order; see architecture.md, "Simulation", combat):
    - **The party** attacks with its hand buttons or by a click on a hostile figure in reach; thrown items, arrows, stones and burning oil hit. Hits, damage, immunities, loot and experience follow the original's rules.
    - **Figures** walk, attack, flee, shoot and die by the original's rules, Strahd included; poison and timed effects run and end; a defeat plays its scene, and a click starts again from the game's start save.
    - **First level:** the assassin's four pieces, once picked up, run the closing scene and lead on to level 0x17.
    - **In Unity:** figures and missiles show the picture of their state and view; portraits show the hit, the status tint and the frames.
    - **Own choices** (owner, 17.12.2026): figures and hands run at three quarters of the original's pace (`StrahdsPossession.FigurePace`, `HandPace`), and the assassin walks at a fast figure's step instead of one cell per step. With in-between frames on, a figure glides until its next step. Sprites beyond the fog limit stay visible; the original leaves them out. A pointer outside the window no longer opens the menu.
    - **Bugs** of the original fixed or kept are marked in the code and listed in ported.md.
    - **Checked:** the rules against revenloft-re in `dotnet/DreamForge.Tests`; in play the assassin's fight and its pace; in pictures from Unity Strahd, his fireball and burning oil; by a scripted click test the pieces, the closing scene, level 0x17 and the defeat.
    - **Not yet:** wands and the other items that cast (spells); sounds.

40. S's dialogue and story, on the simulation (stage 4 of the Strahd order; see architecture.md, "Simulation", conversations; formats/scripts.md):
    - **Conversations:** a click on a talking figure opens the conversation on the whole screen: its pictures and animation, its lines, up to four answers (the one under the pointer highlighted), the party below; a right click leaves the answers. The 38 scripts run by the original's interpreter, their flags, items given and taken, figures that leave the level.
    - **Companions** join in a free slot or, with the party full, in place of the member the player picks, who says farewell and leaves with the items handed on; the ten companions' templates come from the save and take a leaving companion back. With nobody to pick, the companion does not join (owner, 17.12.2026).
    - **Story conversations** run where the story starts them (the possession, Strahd's return, the tome of evil, the scrolls, the golden dust, the figure risen after a fight), with their consequences: a wall opened, level 6, the story events, the dissolving fixture.
    - **The play screen redrawn** with a world step at the end of a conversation (the world still stopped), after a film, on a palette change when entering a level, on leaving the inventory and the magnifying glass (owner, 17.12.2026).
    - **Own choices** (owner, 17.12.2026): films stay placards with their effect, also from a conversation; no sound, voices and music are events only; the talking animation keeps the original's pace.
    - **Checked:** the interpreter's rules against revenloft-re's templates (every rule opcode, 3000 seeded cases), all 38 scripts read whole, a conversation by a click from start to end on the quick start's data, joins, a story exit and the redraw in `dotnet/DreamForge.Tests`.
    - **Not yet:** saving companions and conversations; spell books of joining companions (spells); sound.

## Next

- **Strahd, stage order** (decided 10.12.2026, after the inventory of what a playthrough needs): 1 the world runs on the simulation (done), 2 items and inventory (done, item 38), 3 combat (done, item 39), 4 dialogue and story (item 40), then spells and rest; save games once everything they store is built; title, menus and character creation late; automap; sound last, sound effects before music. One pull request `fundament` → `main` per stage. Spells and rest and the automap are planned, not yet confirmed by the owner.
- **Kind 0 records ("decals").** 173 in M, all face 0, position 0, flags 0x10, with the high byte of 0x08 on a wall texture. Not wall pictures; meaning unknown.
- **Overlay half.** Which half of the face an even overlay position is on is not settled (`WallOverlays.EvenPositionHalf`); check level 1's pictures in the game.
- **Sky (M).** Levels with ceiling tile −1 show the background colour and no ceiling; sky art is not drawn yet (S's is, roadmap item 35).
- **Show text, sound and plot flags (operations 5, 7–10) are unused in M's levels.** No trigger list in M uses them, and examine spots carry a picture number, not text. Their arguments (y, x, argument, argument 2) can't be pinned down from M's data, so they stay logged. They need *Stone Prophet* or *Strahd* data, or a DOSBox check. Operation 12 (raise an event, 11 uses, argument 2–42) is handled by the program.
- **Other trigger operations.** Effects, sound, music, text, plot flags, cutscenes, events and NPC spawns are logged but not run.
- **World map.** Exits to level 99 (the world map) are logged and ignored.
- **Map edges.** Some levels (for example 45) are open up to the edge of the grid, where we draw dark debug faces. What the game shows there is unknown (sky, nothing, or unreachable).
- **Inventory screen** with the game's icons, and keys being used up. Level state lasts for the Play session; saving it to disk is not done. Items carried by NPCs (20 in M) are kept on their NPC but not drawn.
- **Sprite animation.** NPCs and objects show frame 0 of the view for their facing. Animated objects (frames > 0) and items lying in other views are not done.
- **Stacking.** Items lying on furniture (object stacking height, INIT +7) are drawn on the floor.
