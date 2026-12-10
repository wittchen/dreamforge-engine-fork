# SINTAB (S)

`SINTAB` holds the tables of S's 3D view: sines, the floor and ceiling row tables, the view metrics, the wall shade table and the pre-scaled wall columns. Source: revenloft-re `src/res/sintab.c` (`sintab_load`), commit 10017b3. The engine reads it with `Formats.ViewTables`, up to the shade table; it draws walls in 3D and skips the columns.

M's `SINTAB` (8 472 bytes) has another format: read with this layout, its shade table doesn't fit. M's projection is therefore not known from data (see images.md, "Projection").

## Layout

| Offset | Size | Field |
|---|---|---|
| 0x0000 | 450 × s32 | sine per degree, 360 + 90 entries (cosine of a = entry a + 90); sign in bit 31, magnitude in the low 16 bits (0xFFFF ≈ 1) |
| 0x0708 | 0xE10 | block B (column masks; not read) |
| 0x1518 | 128 × s16 | `floor_dl`: per screen row, the step across per pixel (in 1/32768 cell) |
| 0x1618 | 128 × s16 | `floor_hm`: per screen row, the distance of the row's left pixel (in 1/128 cell) |
| 0x1718 | 8 × s32 | `param1` (columns of the 3D window, 256), `param2`, `param3` (middle column for sprites and decals, 127), `param4`, `param5`, `view_scale` (eye behind the party, 16.16 cells, 22 272), `param7` (horizontal focal length in columns, 175), `view_param_a` (wall scale, 179 200) |
| 0x1738 | 256 × s32 | ray angle of each column in tenths of a degree (±35.9° at the edges) |
| 0x1B38 | 3 × s32 | `tile_count` (127), `shade_max` (508), `param12` |
| 0x1B44 | (`shade_max` + 1) × u16 | wall shade by drawn size |
| then | s32 + tiles | pool size, then `tile_count` columns, each with a u16 size; 512 bytes after the last tile are not read by the game |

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

For row i counted from the window's edge (0) to the horizon (127), the row's left pixel lies `floor_hm[i]` / 128 cells from the party towards facing − 32°, and each pixel steps `floor_dl[i]` / 32 768 cells to the right (revenloft-re `src/engine/view/floor.c`, `view_build_plane_table`). The ceiling uses the same rows from the top. The engine doesn't draw floor and ceiling this way yet (issue #9).
