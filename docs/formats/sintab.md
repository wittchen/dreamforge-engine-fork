# SINTAB (S)

`SINTAB` holds the tables of S's 3D view: sines, the floor and ceiling row tables, the view metrics, the wall shade table and the pre-scaled wall columns. Source: revenloft-re `src/res/sintab.c` (`sintab_load`), commit 10017b3. The engine reads it with `Formats.ViewTables`, up to the shade table, and of the columns only the rows per texture row (below); it draws walls in 3D, and it doesn't use the floor and ceiling row tables, whose law differs from the walls' (below).

M's `SINTAB` (8 472 bytes) holds only the angle tables; its program works out the rest (section "*Menzoberranzan*" at the end). The engine reads P's file the same way (`ViewLayout.AngleTablesOnly`, `ProphetView.Layout`).

## Layout

| Offset | Size | Field |
|---|---|---|
| 0x0000 | 450 × s32 | sine per degree, 360 + 90 entries (cosine of a = entry a + 90); sign in bit 31, magnitude in the low 16 bits (0xFFFF ≈ 1) |
| 0x0708 | 900 × s32 | block B: tangent of 0 to 89.9 degrees per tenth of a degree, 16.16 (the ray caster's step across one cell; revenloft-re src/engine/view/raycast.c, cast_rays) |
| 0x1518 | 128 × s16 | `floor_dl`: per screen row, the step across per pixel (in 1/32768 cell) |
| 0x1618 | 128 × s16 | `floor_hm`: per screen row, the distance of the row's left pixel (in 1/128 cell) |
| 0x1718 | 8 × s32 | `param1` (columns of the 3D window, 256), `param2`, `param3` (middle column for sprites and decals, 127), `param4`, `param5`, `view_scale` (eye behind the party, 16.16 cells, 22 272), `param7` (horizontal focal length in columns, 175), `view_param_a` (wall scale, 179 200) |
| 0x1738 | 256 × s32 | ray angle of each column in tenths of a degree (±35.9° at the edges) |
| 0x1B38 | 3 × s32 | `tile_count` (127), `shade_max` (508), `param12` |
| 0x1B44 | (`shade_max` + 1) × u16 | wall shade by drawn size |
| then | s32 + tiles | pool size, then `tile_count` columns, each with a u16 size; 512 bytes after the last tile are not read by the game. Tile k (from 1) is the column scaler of wall size k (scale 4k; size 0 repeats size 1): 129 u16 code offsets, at 0x102 129 u16 rows per texture row (the screen rows each of the 128 texture rows covers, then 0), from 0x204 x86 code. The engine reads only the rows per texture row (`ViewTables.RowsPerTexel`; the click picks a texture row with them, view_pick_wall_point) |

Values in brackets are S's (GOG release).

## Projection

The original draws into a 256 × 256 window; the horizon is row 128.

- **Across:** a point at depth D and L across sits at column `param3 + param7 · L / D` (`vmath.c` `view_project_point`). With 175 over 128 columns: 2 · atan(128/175) = **72.4°**.
- **Down:** a wall at depth D (16.16 cells) is `view_param_a / (D >> 8)` tall, of which half is drawn: 350 rows at one cell (`raycast.c` `draw_run`, `scale_direct`). In the engine's world (cell 2.5 m, wall 3 m, texel shape 5/3) that is 2 · atan(128 / (350 / 1.2)) = **47.4°**.
- **Eye height:** a wall of s rows runs from row 128 − 3/8 s to 128 + 5/8 s, so the eye is at **5/8 of a wall** (`scale_direct`).
- **Eye distance:** the rays start `view_scale` / 65 536 = **0.34 cells behind the party** (`raycast.c` `view_cast`). Standing with its back to a wall, the original looks through that wall; so does the engine (its faces are drawn one-sided).
- On the 4:3 screen a pixel of 320 × 400 is 5/3 as wide as high, so the projection is undistorted: 175 · 2.5 = 291.7 · 1.5 = 437.5 screen units per cell across and down.

`Simulation.ViewProjection` turns these into camera values for any cell size and wall height. The profile switches it on with `ViewLayout.ProjectionFromSintab`. The engine's switch `EyePlacement.InParty` (a modern addition, off by default; inspector field *Eye Placement* of `LevelLoader`) puts the eye on the party instead.

## Floor and ceiling rows

The original draws floor and ceiling before the walls, row by row into its 256 × 256 window, and the walls over them (revenloft-re `src/engine/view/floor.c` `view_build_plane_table`, `view_draw_textured_plane`; `frame.c` `view_render_scene`). The engine draws them in the same order in `Simulation.ViewBackdrop`, but for the camera that draws the walls, or, with `PlayStyle.Original`, as the original does (`Simulation.FloorRows`); Presentation shows the picture behind the 3D walls (`ViewBackdropView`), HD tiles over it (`HdFloorView`; hd-textures.md).

- **The original's rows** (`FloorRows.Table`; M and P work their tables out from the eye's height, `ViewTables.MakeRows`)**.** For row i counted from the window's edge (0) to the horizon (127), the row's left pixel lies `floor_hm[i]` / 128 cells from the party towards facing − 32°, and each pixel steps `floor_dl[i]` / 32 768 cells to the right. In numbers: with a = 360 − facing and b = a − 32, the row starts at u = sin(b − 270) · `floor_hm[i]` >> 13 and v = sin(b) · `floor_hm[i]` >> 13 (low byte each) and steps by sin(a + 90 − 270) · `floor_dl[i]` >> 13 and sin(a + 90) · `floor_dl[i]` >> 13 (16 bits each), with the sines' low words as signed 16-bit quarter waves.
- **The original's texels** (`FloorRows.Draw`)**.** Pixel x reads texel row u >> 10 and column v >> 10 of a 64 × 64 tile, at u = ((start u + the party's y fraction) << 8) + (x + 4) · step u, 16 bits (v likewise with the party's x fraction; the fraction is its bits 8–15). From row 0x50 to the horizon two pixels share one texel, the even pixel's.
- **Where.** Floor row i is window row 255 − i, ceiling row i window row i. The ceiling is drawn only on levels without a sky; a level with a sky draws the sky into the upper half ("Sky", below).
- **Textures.** The level header's `s16` at 0x007 (floor) and 0x005 (ceiling) count from the texture base, the `RES4` entry number in `INIT` entry 7 (formats/levels.md). On all 32 levels they are 64 × 64 tiles.
- **Shade.** A pixel is the texel minus its row's shade step (below), as a byte.
- **Not ported:** the original stops at the depth limit of the frame (`g_plane_row_count`, set behind the farthest wall); the engine draws all 128 rows, which differs only where the walls don't cover them.
- **How the tables differ from the walls.** Each table follows `K / (h − i)` to within its rounding, the depth of a pinhole camera, but not of the one that draws the walls: S's floor has the walls' scale and starts farther ahead, its ceiling lies 1.67 times as far as the walls' top edge; in M and P with the eye at 0xD4 the floor lies 1.81 times and the ceiling 2.46 times as far. So the original's floor slides under walls and things while the party walks and turns.
- **The engine's rows (not the original's; the owner, 24 December 2026).** `Simulation.FloorPlane` puts floor and ceiling where the walls' camera sees them, in all three games, with and without HD tiles, unless `PlayStyle.Original` is on: r rows from the horizon lie `WallRows` · away / r cells in front of the eye, `away` being the eye's distance from the plane in storeys (the ceiling lies on top of the level's one or two storeys) and `WallRows` the rows a storey has at one cell (S 350, M and P 175); a column c columns from the middle lies c / 175 of that to the side. The eye is 0.34 cells behind the party, and the party's exact spot and the camera's exact facing count, also between whole degrees. Each pixel shows the texel at its middle; from row 0x50 to the horizon two pixels share one, as in the original. A picture of the engine without HD tiles therefore no longer matches the original's floor pixel by pixel; near the window's edge M's and P's tiles look about 1.7 times as large as in the original.
- **Beyond the window (mouse look, an engine addition).** Tilting shifts the picture by up to 127 rows (architecture.md, "Presentation"), which brings rows into view that the original never draws: below the window when looking down, above it when looking up. `ViewBackdrop.DrawBeyond` draws them by the same law, each pixel its own texel and with the shade of the edge row (bytes 1 and 255: the original's nearest rows are its brightest, and the strip keeps them). Above the window a level with a sky colour goes on in that colour; a level with a sky set repeats the cloud tiles' top row up the strip and draws the set's objects over it at their own rows, so the sun or moon goes on above the edge. Only object 0 reaches there: in S's, M's and P's sets no other object's top row lies above the window. It crosses the window's top edge at 1:00, 3:00, 12:00 and 16:00 in S, at 1:00, 7:00, 16:00 and 22:00 in M, and at 1:00, 7:00 to 16:00 and 22:00 in P, whose sun is 105 rows high; it stands wholly above it at 2:00 and 13:00 to 15:00 in S, at 0:00, 8:00 to 15:00 and 23:00 in M, and at 0:00 and 23:00 in P. Only the side the view tilts to is drawn, and only while it tilts.
- **HD tiles (an engine addition).** The shader `HdFloor` computes each screen pixel's place on the tile from the same `Simulation.FloorPlane`.

## Shading

`shade_build_table` (revenloft-re `src/engine/view/sky.c`) builds, for light level L (0 bright to 10 dark) and extra darkness d (party light plus the level's boost, at most 8), a shade step for every drawn size i from 0 to `shade_max`; a step darkens a pixel by subtracting it from the palette index. The engine ports it as `Simulation.RowShade`.

- a = ((`shade_max` + 2 − i) · (L + 1) + (`shade_max` + 1) / 2) / (`shade_max` + 1), then a · 5 / `g_light_level_scale[L]` (rounded; 9, 9, 8, 7, 7, 6, 6, 6, 5, 5, 5 in S), at most 9.
- Extra darkness: beyond size `tile_count` − d · (`tile_count` / (9 − d)) the step falls linearly by up to 8 towards `shade_max`, not below 0.
- Walls take a pair of steps per size for dithering; floor and ceiling take one per row, at most 8: sizes 0x46–0xC5 fill row bytes 0x80–0xFF, sizes 0x32–0xB1 bytes 0x7F down to 0. The floor reads bytes 1 to 128 from its edge to the horizon, the ceiling bytes 255 down to 128.
- **Light level.** A level without a sky (sky byte 0xFF) sets its own light level and boost when entered (`src/game/level/load.c` `level_enter`; in S 10 and 3 on 21 levels); a level with a sky takes the darkness of the hour (`g_hour_darkness`, sky.c), the hour being the high word of the save's time of day (formats/saves.md). The engine takes the hour from the game state's clock (the save's time of day when the game starts); on a level with a sky it keeps the boost of the level before, as the original does, and adds the party's light on every level.

`dotnet/DreamForge.Tests/ViewBackdropTests.cs` checks the shading on worked examples and draws S's levels; `FloorPlaneTests` checks for each game that a point of floor and ceiling lies where the walls' camera shows it.

### Walls

`draw_run` (revenloft-re `src/engine/view/raycast.c`) shades each wall column by its drawn size; the engine ports it as `Simulation.WallShade` and draws it in the wall shader (`WallShadeView`, `LevelUnlit.shader` with `_WALLSHADE_ON`).

- **Size.** A wall at depth D (16.16 cells along the view, at least 0x1680) is `view_param_a / (D >> 8)` tall (16 bits); the size is that rounded down to whole 8ths and halved, the rows drawn (348 at one cell).
- **Pair.** Sizes up to `shade_max` take their pair from the table, larger ones the last pair. The cell's shade class (map word bits 14–15) is subtracted from both bytes as one 16-bit number (a byte below 0 becomes 0; a borrow from the low byte stays in the high byte); S's 27,602 wall cells all have class 0. Odd columns swap the bytes; the pair is then capped at 0x808 as one number (0x709 keeps its 9). The textures `RES4` 0x242–0x24D take entry 0 of the table, unswapped.
- **Lights** (`view_add_light_source`, `src/engine/view/sprites.c`; the engine's `DrawList.AddLight`). A figure, fixture, floor item or missile in the draw list whose type gives light (figure type +0x1B, item type +0x2B, fixture and missile type +6; in S figure type 3 with 3, 14 fixture types with 1 to 3, 8 missile types with 1 to 5, no item) adds to the shade class of the view's columns before the walls are drawn: its strength on the columns whose wall cell is its own cell, strength − 1 on the eight cells around it (strength 2 and more), and 1 on the sixteen cells two away for strength 3. The rings are cell index offsets by the map's width (`level_init_neighbour_offsets`), so at the map's left and right edge they reach into the row before or after. The pair takes the class as above, so a lit wall is lighter by that many steps (0 at most); the far pair and the unshaded textures stay as they are. The engine adds the lights after the collectors (they only add, so the columns come out the same; checked against revenloft-re's `view2` cases, `light.s*`), the scene frame hands each wall cell's class to the presentation (`SceneFrame.WallClasses`), and the wall shader reads the class of the cell just behind a face from a texture of the map's size (`WallShadeView.SetCells`, a table row per class 0 to 15).
- **Rows.** The low byte shades the column's first row, the high byte the next, alternating; the first row is (256 − size) / 2 + size / 8, or 0 when the column is cut at the top (`scale_direct`).
- **Engine.** `LevelTextureCache` keeps every wall texture also darkened by 0 to 9 palette indices (a texture array); the shader takes the depth of the pixel along the eye's view, the column and row on the original's 256 × 256 grid of its unshifted picture (from the eye's view space, so mouse look's shift of the picture moves the grid with the walls), and picks the step from the table `WallShade.Table`. Only the eye shades. HD overrides take the same steps, by the original's palette indices beneath them (hd-textures.md, "Notes").
- **Not like the original:** the original swaps the bytes by the first column of a run of equal columns (4 pixels a byte column) and draws the smaller sizes with scalers compiled into `SINTAB`, which are taken to alternate the rows the same way; the engine swaps by each column.

`dotnet/DreamForge.Tests/WallShadeTests.cs` checks size, pair, cap, borrow and first row on worked examples.

### Sprites and decals

Decals are shaded per row like the floor, sprites per picture like walls (revenloft-re `src/engine/view/floor.c` `quad_span`, `src/engine/view/sprscale.c` `view_draw_scaled_sprite`); the engine ports them as `RowShade.DecalRow` and `Simulation.SpriteShade` and draws them in the level shader (`_ShadeFixed` 2 and 3, `WallShadeView`).

- **Decals.** A decal's pixel in window row r (0 top to 255 bottom) is its texel minus byte r of the row block: `quad_span` subtracts byte r of the memory from `s_quad_span_dv` on, r being the page row, the window starts at page row 4 and the block lies behind `s_quad_span_dv`'s 4 bytes (`floor.asm`). A floor decal (rows 128–255, its clip rows 0x84–0x103) thus takes bytes 128–255 from the horizon down, a ceiling decal (rows 0–127) bytes 0–127, while the floor itself reads bytes 1–128 from its edge up. In S at night (light 10) the floor decals' rows turn from 8 to 7 at row 221, the floor's at row 242: from there the original's decals are a step lighter than the floor beside them; at 10:00 and 18:00 (light 5) 4 to 3 at row 187 against 208; at 14:00 every row is 1. The original draws decals 4 rows higher than walls of the same depth (`RowShade.DecalRaise`): their corners lie about page row 0x80 (`decal.c` `decal_draw_square`: 0x80 + s/8 ± s/2 with s = `scale_table[k]` = 4k), the walls' about window row 128, page row 0x84 (the walls start at `param5`, 0x148 in S: page row 4, byte 8), and the floor decals' clip from page row 0x84 cuts them at the horizon. It draws them after the floor and before the walls and sprites, so walls cover a decal's top rows where it meets their foot. The engine's decals lie at the depth the original projects them (1/8 cell towards the camera); in the eye the level shader draws them 4 rows of the window higher and behind everything but the picture behind the view, cuts floor decals at the horizon and ceiling decals there too, and takes the shade of the row a pixel is drawn in. Rows beyond the window that mouse look shows take the edge's. M's are not raised and take the floor's own byte of their row (`CODE.2` 0x4C4C4, 0x4BE94; `DecalRule.ShadedAsFloor`, `RowShade.DecalRowAsFloor`), so a picture is as dark as the floor around it.
- **Sprites.** A sprite of projected size s (`view_param_a` / (D >> 8) at depth D along the view, after `view_project_point`'s 1/8 cell; the draw list's distance, (s · 0x78 + 0x6C) / 0xD8 for the two-layer figure's picture and upper layer) takes entry (s rounded down to whole 8ths, halved) plus the figure type's word +0x27 (0 for fixtures, floor items and missiles) of the wall table; beyond the table's end it is unshaded (0, where a wall takes the last pair). The pair is capped at 0x808 as one number, then the bytes are swapped by the option Sprite Dithering: on, on every other window column; off, after every drawn picture column, the original drawing the columns from the picture's middle (half its width, its word +0) to the left down to its first column, then from the middle to the right, the first drawn with the pair as it is (`sprscale.c` `draw_run`, `SpriteShade.Swapped`); the bytes alternate from row to row. In S at night a sprite one cell deep takes 0x304, two cells 0x607, four 0x808 (0x809 capped); at 10:00 and 18:00 one cell 0x202, four 0x404, eight 0x505; at 14:00 one cell 0, two 0x101. The engine's cards stand at the projected depth, so the shader computes s from the card's depth.
- **Not like the original:** with Sprite Dithering off the engine counts every picture column as drawn; the original skips the columns its scaler leaves out at small sizes and those hidden by walls, which don't swap the pair. The row alternation of sprites follows the row's parity on the window; the original's column scalers are taken to start with the low byte at the picture's first drawn row.

- **Engine.** Decals and sprites keep their palette indices and cover (two bytes a texel, `PaletteShade.Pack`) and the level's palette; the level shader draws the colour of index − step as a byte (`PaletteShade.Shade`), as the original subtracts the step from the texel. The walls keep their ten darkened copies (above). Measured on odin at level 0x17 at night: the ten copies of the 290 sprite pictures took 185 MB of graphics memory, their palette indices take 9.5 MB (the graphics driver 270 MB before, 185 MB after); the picture is the same to the pixel but for figures that walked on.

`dotnet/DreamForge.Tests/View/SpriteShadeTests.cs` checks decal rows at S's hours against the original's values.

## Sky

On a level with a sky (sky byte not 0xFF) the original draws the window's upper half before the floor (revenloft-re `src/engine/view/frame.c` `view_render_scene`, `sky.c` `view_draw_sky`, `sky_hourly_update`). The engine ports it as `Simulation.ViewSky`, into the same picture as floor and ceiling.

- **Sky colour.** A level whose ceiling byte (header 0x298) is 0x2C fills the upper half with the sky colour of its light level, `g_sky_fill_by_light` (0x2B bright … 0x24 dark). 9 of S's 11 levels with a sky do this.
- **Clouds.** Otherwise the level's sky set (formats/types.md, "Sky sets") is drawn: 32 cloud tiles of 8 × 128 pixels side by side, each a random one of 7 variants from the set's tile base, the game's random generator (the Watcom C `rand`, `Core.OriginalRandom`) seeded with the facing, so the band changes only when the party turns. At light 9 the tiles come from base + 8, at 10 from base + 16, shaded by 8; below that from the base, shaded by the light level.
- **Objects.** Then the set's objects up to the first with picture 0: an object of width w at compass angle a stands at screen column 0xA0 − ((a − facing) · 128 + 18) / 36 − w / 2 (C division, towards zero; the engine takes the camera's facing also between whole degrees, so the objects turn with the walls), tried again with a ± 360 when it is off the window, its top at its row, clipped to the upper half. Shaded by the light level (at most 8); object 0 by half that if it is the sun, not at all if it is the moon.
- **Sun and moon.** Each hour object 0 becomes the sun (picture 0x18) while the hour's darkness is below 10, else the next of 8 night pictures (the first night's is 0), at the hour's angle and row (`g_hour_sun_angle`, `g_hour_sun_row`). At 14:00 the sun's row is −70, above the window.
- The screen has the window at column 0x20, row 4; the engine's picture is the window's 256 × 256 pixels.
- **Reseeding:** after the clouds the original reseeds the game's random generator from the tick count; the engine does the same where the sky is drawn (`StrahdMainLoop.SeedAfterSky`), while the presentation draws the clouds with a generator of its own seeded with the facing.

`dotnet/DreamForge.Tests/ViewSkyTests.cs` checks the generator, the placement and the shading on made-up pictures and reads S's sets. The quick-start picture's sky matches the DOSBox screenshot on 90 % of the top 60 rows (the rows below are mostly behind trees in the screenshot).

## *Menzoberranzan*

Read from its program (`CODE.2`, addresses in the code's `[PortedFrom("menzo-code2", …)]`); the window sizes were compared with the program's own routines run in an emulator.

| Offset | Size | Field |
|---|---|---|
| 0x0000 | 450 × s32 | sine per degree, as S's |
| 0x0708 | 900 × s32 | tangent per tenth of a degree, as S's |
| 0x1518 | 3 × 256 × s32 | ray angle of each column in tenths of a degree, for windows 256, 224 and 192 wide |

- **Across:** the focal length is 175 columns in the 256 wide window, so 2 · atan(128/175) = **72.4°**, as in S (153 and 131 in the smaller windows).
- **Down:** a storey at depth D is 175 / D rows tall, as many as a cell is columns wide. S's walls have twice as many rows. The view is 72.4° in rows as well.
- **Eye height:** a number E from 0xD4 (on the floor) to 0x180 (levitating); the eye is (E − 96) / 192 of a storey above the floor, 0.604 for a party that stands.
- **Eye distance:** 0x5700 / 0x10000 = **0.34 cells behind the party**, as in S.
- **Second storey:** drawn when byte 9 of the level header is 0, one storey above the first.
- **Floor and ceiling:** the original works its row tables out from E and the window height. Their scale does not match the walls, so its floor slides against them; the engine draws both for the walls' camera instead ("Floor and ceiling rows", above).
- **Wall shade:** from the drawn height and the hour's darkness, less the light of the column's source and of the way the wall faces.
