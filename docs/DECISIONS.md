# Decisions for the god simulator

Choices made while building `docs/GOD_SIMULATOR_PLAN.md`, newest last. Each says why, and how to change it. The rules
for making them are in `docs/GOD_BUILD_RULES.md`.

## Stage 0 (2026-12-11)

### 1. Nothing is pushed until the code's home is settled
- **Decision:** no branch of the god simulator work is pushed and no pull request is opened. Work stays on local branches
  and is merged into the local branch `god-simulator`. `main` and `origin/main` are not touched.
- **Why:** Hex Zoom is public on GitHub and God Simulator Rebuilt is private, so pushing would publish the simulation
  (plan question 1). The plan suggests making Hex Zoom private; that is the owner's call, on GitHub.
- **To change it:** once the owner makes `Daznl/HexZoom` private (or chooses another home), record it here and push
  `god-simulator` as usual.

### 2. One game from now on
- **Decision:** the simulation lives and grows in Hex Zoom. God Simulator Rebuilt stays as it is, read-only, for
  reference (plan question 2, the plan's suggestion).
- **Why:** keeping both going would mean making every change twice.
- **To change it:** carry changes back by hand; nothing here depends on the old project after stage 2's copy.

### 3. The planet is radius 30
- **Decision:** the simulation's planet is `..\HexZoomWorld\god-world.json`: seed 42, radius 30, a copy of
  `preview-radius30.json` (the map the owner approved every stage on), with the same names and edits as `world.json`
  (checked: Greenhollow 4-000, Eastmark 1-000, Old Watch 0-250 with its Peak; nothing was missing). `world.json`
  (radius 20) is not changed. (Plan question 3, the plan's suggestion: about 13 races, like Aethelgard.)
- **Why:** radius 20 has half the land and only 3 big landmasses. Keeping `world.json` as it is means nothing of the owner's is lost.
- **To change it:** point the game and `hexzoom history` at another world file. If the owner wants radius 30 in
  `world.json` itself, back it up first, then copy `god-world.json` over it.

### 4. river-directions is in, main is unchanged
- **Decision:** `god-simulator` (and every stage branch from it) contains `river-directions` (`3f8a017`, "Make every
  river run the right way"). `main` stays at `8972209` (map art).
- **Why:** the fix is built and tested, but the owner hasn't looked at it yet (`..\HexZoomWorld\preview-river-directions.png`),
  and `main` only gets approved stages.
- **To change it:** only on the owner's word (the build rules forbid touching `main` otherwise): when they approve the rivers, fast-forward `main` to `river-directions` (`3f8a017`) and push
  `main`. If they reject it, the fix has to be reverted on `god-simulator` too.

## Baseline (stage 0, 2026-12-11)

The tests before anything of the simulation moves in, on `god-0-groundwork` at `2e5f340` (with `river-directions`). Nothing needed fixing.

| Check | Result | Time |
|---|---|---|
| `dotnet build dotnet/HexZoom.Net.sln -c Release` | succeeded, 0 warnings, 0 errors | 10 s |
| `dotnet test dotnet/HexZoom.Net.sln` | 42 passed, 0 failed, 0 skipped | 46 s of tests, 59 s with the build |
| `py godot/tests/parity.py` | all hexes match on all 7 worlds (radius 1, 3, 3, 5, 20, 30, 30) | 3 min 21 s |
| `godot/tests/drive.gd` on a copy of `god-world.json` | 37 checks ok, ALL PASSED (a paint redraw took 4.2 ms) | 35 s |

Godot's own load times in `parity.py`: radius 20 4.8 s, radius 30 11.4 s (seed 42) and 11.1 s (seed 99). Godot was the standard 4.6.3
build, on the owner's RX 9070 XT.

## Stage 1, first half (2026-12-12, branch `god-1-one-engine`)

### 5. The game reaches the C# planet through a GDScript wrapper
- **Decision:** `godot/WorldBridge.cs` (a `RefCounted`) holds Core's `HexWorld` and a new Core class, `ShownWorld`, and hands
  everything over a whole level at a time as packed arrays. `hex_world.gd` keeps the class name `HexWorld` and wraps it, so
  `main.gd`, `shot.gd` and the shader barely changed. `terrain()` now returns a dictionary (`biome`, `altitude`, `high_low`,
  `land`) instead of a 7-slot array. `planet.gd` stays in GDScript: `main.gd` calls it many times a frame, and crossing into
  C# that often would cost more than it saves.
- **Why:** GDScript can't use a C# class as a type or read its constants, and keeping the game's GDScript as it was keeps the
  move small. Whole arrays, never a call per hex.
- **To change it:** move more into C# (`main.gd`'s picking, say) only if a frame ever needs it.

### 6. ShownWorld, the level arrays, lives in Core
- **Decision:** `dotnet/HexZoom.Core/ShownWorld.cs` is `hex_world.gd`'s arrays in C#: shown land, tops, tallest, lowest and
  roofs for levels 1-4, worked out again only inside changed edits (`Update`), more than 50 at once redoes everything. It is
  plain netstandard2.1, so `hexzoom` and the simulation's bridge can use it too.
- **Why:** Core's `TerrainAt` walks the address and the edits for each hex and `LandsOn` redoes a whole level, far too slow for
  painting. Its tests compare it hex by hex with `TerrainAt`, `LandsOn` and `GroundAt` after random edits.
- **Found on the way:** `_lift_roof` stopped when a level 2 hex's own roof was already high enough, so its neighbours' roofs
  could stay under a painted peak (the shader could skip past its side). `ShownWorld` raises them all; the old source still has it.
- **To change it:** the rules it copies are `HexWorld.RawTerrainAt` and `LandsOn`: change them together, the tests will say.

### 7. The game's C# targets net9.0 and is always optimised
- **Decision:** `godot/HexZoomGame.csproj` targets net9.0 (Godot's template says net8.0), turns `Optimize` on, and builds Core in
  Release (`AdditionalProperties`). Godot runs the Debug build of the game's assembly.
- **Why:** .NET 9 is the SDK and runtime on this PC, the same as `dotnet/`. Unoptimised, the generator is several times slower.
- **To change it:** for net8.0 the 8.0 runtime is installed too; set `TargetFramework`.

### 8. Old and new source side by side, new by default
- **Decision:** `--source old` (after `--`) runs the game on the GDScript copy (`hex_world.gd` became `hex_world_old.gd`, class
  `OldHexWorld`; `world_map.gd` only had that name changed). The default is the C# planet. `parity.py` checks both against
  `hexzoom`; `drive.gd` passes on both.
- **Why:** the plan deletes the copy only once both are shown to give the same hexes.
- **To change it:** the second half of stage 1 deletes `world_map.gd`, `hex_world_old.gd`, the flag and `--source old` in `parity.py`.

### 9. Loading on another thread
- **Decision:** `hex_world.gd`'s `start_reload()` runs `reload()` on a `Thread`; `main.gd` hides the map and shows "Making the
  planet..." until `busy()` is false, and ignores input meanwhile. Changes to the file are noticed on the main thread by its
  digest (`file_changed()`, every 0.5 s) and then read on the thread too, as another seed means a new planet. Scripts wait
  for `main.loaded`.
- **Why:** asked for; with the old source a radius 30 load froze the window for 11 s.

### 10. The bridge reads and writes the file; creating a world works again
- **Decision:** `WorldBridge` reads and saves the world file with Godot's own JSON, so files look exactly as before. A world
  that doesn't exist yet is written by `hex_world.gd`'s `create()` and then loaded like any other.
- **Found on the way:** the old `create()` saved, which set the digest, so its `reload()` found nothing new and returned false:
  starting the game on a world file that didn't exist said "Couldn't save a new world".

### 11. Launching
- **Decision:** `tools\play.ps1` builds `godot/HexZoomGame.sln`, then starts the .NET Godot on the visible desktop (the 2D
  project's `CreateProcess` on `WinSta0\Default` trick, copied in). `..\HexZoomWorld\Play.cmd` was backed up as `Play.cmd.bak`
  and now calls it; `PlayGod.cmd` opens `god-world.json`. Both fall back to the standard Godot if `play.ps1` isn't there (when
  `main` is checked out). `world.json` was not touched.
- **To change it:** `play.ps1 -Godot PATH` for another engine; restore `Play.cmd.bak` to go back.

### Measurements (stage 1, first half)

On the owner's RX 9070 XT, .NET Godot 4.6.3. "Planet" is the time to make the world and every level's arrays; "ready" is from
starting the game until it can be played (including Godot's start and the art).

| | New source (C#) | Old source (GDScript) |
|---|---|---|
| Radius 30, seed 42 (`parity.py`) | 0.46 s | 10.7 s |
| Radius 30, seed 99, with edits | 0.48 s | 10.5 s |
| Radius 20, seed 42, with edits | 0.28 s | 4.6 s |
| `god-world.json` in the game (`drive.gd`) | planet 0.50-0.52 s, ready 2.6-2.7 s | planet 10.7 s, ready 12.7 s |
| Redraw after a paint (`_upload`) | 3.0-3.6 ms | 3.2 ms |
| Working out and saving one painted hex (`set_edit`) | 6.6 ms | 5.9 ms |

Plan question: this plan said 0.3 s for radius 30, `dotnet/README.md` about a second; it is about half a second.

Tests: `dotnet test` 48 passed (42 + 6 for `ShownWorld`); `parity.py` all hexes match on all 7 worlds for both sources (5 min);
`drive.gd` ALL PASSED on both sources, on copies of `god-world.json`, and through `tools\play.ps1 -Script tests/drive.gd`.

## Stage 1, second half (2026-12-12, branch `god-1-one-engine`)

### 12. Old and new were compared hex by hex before the copy went
- **What:** in the game, every hex on every level of the 7 parity worlds (radius 1 to 30; 4 of them with 10 edits), old source
  against new: land, ground height, top, water, temperature, rain, river, flow, outlets, resource and shore, raw. **Identical
  on all 7.** The only difference was the roofs, on the 4 worlds with edits: 9, 2, 9 and 14 level 2 hexes, always higher in the
  new source, by 4,500, 60 or 50 m (Peak, Forest, IceCap): the fix in decision 6, nothing else.
- **Pictures** from 9 places (the whole ball on levels 1 and 2, close up on levels 2 to 4: peaks, jungle, ice, a waterfall, a big
  river, the painted Old Watch, a coast) differed by no more than two runs of the same source do, once taken at the same moment
  of the water's movement (`shot.gd --at`). Without that, the old source's 10 s load put every wave elsewhere.

### 13. Fingerprints instead of parity.py
- **Decision:** `dotnet/HexZoom.Tests/fingerprints.json`: for the 7 parity worlds (with the same edits), the first 16 hex digits of
  the SHA-256 of every level's land, top, height, water, temperature, rain, river, flow, outlets, resource and shore, and of the
  roofs. `FingerprintTests` checks Core; `godot/tests/fingerprints.gd` the arrays the game gets (land, top, river, flow,
  outlets, resource, shore, roofs). `HEXZOOM_WRITE_FINGERPRINTS=1` rewrites them.
- **Why:** with one generator there's nothing to compare against, but a change to the world must still be noticed, and
  hashes say which world, level and field. Checked: a single wrong hash fails the test.
- **To change it:** add a world to the file (with empty `Fingerprints`) and rewrite them.

### 14. What went with the copy
- `world_map.gd`, `hex_world_old.gd` (ROLLS, OVERVIEW, STANDS, the smoothing and raising), `tests/dump.gd`, `tests/parity.py`,
  the `--source` switch and `play.ps1 -Source`, and `planet.gd`'s neighbour tables, which only the old generator used.
  `Play.cmd.bak` still opens the standard Godot, but only `main` can run there now.

### 15. Painting does less than before
- **Decision:** `ShownWorld.Update` works out again only the tops of the hexes whose land can have changed (inside the edit, and
  on level 4 the hexes smoothing can reach), keeping the tallest exact with a sorted set of raised tops, and returns the
  shallowest level changed. The bridge remembers it (`TakeChangedFrom`), so the game copies only those levels.
- **Why:** copying C# arrays into Godot costs about 1 ms that the GDScript copy, sharing its arrays, didn't pay. Redoing all of
  level 4's tops cost 1.8 ms; now `Update` takes 0.6 ms. Of `SetEdit`'s 4-5 ms, 3 ms is saving the file, as before.

### Measurements (stage 1, second half)

Radius 30, `god-world.json` copies, the owner's RX 9070 XT. "Before" is the old (GDScript) source at `6e40c4e`, with the same
timings added to `drive.gd`.

| | Before (old source) | After (one engine) |
|---|---|---|
| Making the planet | 10.8 s | 0.50-0.51 s |
| Game ready, from Godot starting | 12.8 s | 2.6-2.7 s (Godot's own start 1.7 s, art 0.18 s, planet 0.51 s, first upload 0.17 s) |
| Redraw after a paint (`_upload`) | 3.4 ms | 3.4-3.7 ms |
| Working out and saving a painted hex (`set_edit`) | 5.2 ms | 4.5-4.8 ms |
| A whole paint (work out, save, redraw, panel) | 11.6 ms | 7.7-11.0 ms |
| A whole undo | 8.6 ms | 7.9-8.2 ms |
| Radius 20, making the planet (`fingerprints.gd`) | 4.6 s | 0.21 s |

Frames in `shot.gd` were no slower (whole ball 1.4 ms, close up 4-9 ms at 1280x800).

Tests: `dotnet test` 49 passed (42 + 6 `ShownWorld` + 1 fingerprints); `fingerprints.gd` 7 of 7 worlds; `drive.gd` ALL PASSED
(37 checks) on copies of `god-world.json`, four times on the final code. The before figures are one run, and a whole paint
varies by a few ms from run to run (mostly saving the file).

## Stage 2, first half (2026-12-12, branch `god-2-simulation-in`)

### 16. The sim came in with its history, filtered in a clone
- **Decision:** `sim/` holds God Simulator Rebuilt's `race-progression/Core`, `Races`, `Tests`, `docs` and `README.md`, its bundled
  data (`Game/Data`: `world1.json` and the name lists, now `sim/Data`) and `docs/DATA_CONTRACT.md` (now `sim/docs/`), from
  `detailed-terrain` `8998d86`. In a temporary clone, `git filter-branch --index-filter` kept only those paths, moved under `sim/`,
  and pruned empty commits: 116 of its 163 commits. That was merged with `--allow-unrelated-histories`; no commit of this
  repository was rewritten. The merged files are byte-identical to `8998d86`'s (blob for blob). Left out: `Game/` (apart from its
  data), `tools/`, the map generator, `legacy/`.
- **Why:** `git filter-repo` isn't installed here, and `filter-branch` needs nothing. `git log -- sim/Races/...` shows the old commits.
- **Line endings:** the old repository stores LF; with this repository's `* text=auto` and `core.autocrlf=true` they check out as
  CRLF, the same as in a clone of the old one, so nothing shows as changed.

### 17. One solution, and the sim keeps its own settings
- **Decision:** the sim's three projects are in `dotnet/HexZoom.Net.sln` (solution folder `sim`), so `dotnet build` / `dotnet test
  dotnet/HexZoom.Net.sln` covers everything. They stay as they were: net8.0, C# 12, Newtonsoft.Json in `RaceProgression.Core`, xUnit.
  `HexZoom.Core` is untouched (netstandard2.1, C# 9, no packages).
- **Why:** moving the sim to net9.0 could change floating point results in a byte-for-byte history; the 8.0 runtime is on this PC.
  The repo root's `HexZoom.sln` is Unity's, so the .NET solution stays where every doc already points.
- **Use `-c Release`:** the sim's long runs are several times slower in Debug. `--filter Fingerprint` still works (the sim's
  assembly just reports that no test matches).
- **To change it:** retarget the sim projects only after the histories in `sim/reference` show the change is harmless.

### 18. The tests find their data in sim/Data
- **Decision:** `TestWorld` looks for `Data/world1.json` instead of `Game/Data/world1.json` and gives `SimDirectory` (the folder holding
  Core, Races, Tests and Data); the monitors write to `sim/diagnostics/` (ignored) and `CodeReferenceTests` scans `sim/`. Only test
  code changed.

### 19. Reference histories and how they're compared
- **Decision:** `sim/reference/` holds 150-year histories made in the untouched clone before anything moved: the bundled world on
  seeds 1-3 (`TimelineMonitor`) and Aethelgard on seed 1. Aethelgard needed a run on another world, so `sim/Tests/ReferenceHistory.cs`
  (a Diagnostic test: `TimelineMonitor`'s run, on any world, into any folder) was added to the clone first; on the bundled world it
  gives `TimelineMonitor`'s files byte for byte. `sim/reference/compare.ps1` reruns all four here side by side and compares them by
  SHA-256 (about 6 minutes). First run: **all 12 files identical.**
- **Aethelgard's map** (20 MB) isn't in git: it stays in `%APPDATA%\Godot\app_userdata\God Simulator Rebuilt\worlds\Aethelgard.json`,
  checked by its SHA-256 (`world.sha256`). If it's missing or changed, the script skips that run and says so.
- **The files hold Windows line endings** (the report is written with `Environment.NewLine`), and `.gitattributes` keeps them as they
  are. A run on another OS would differ in line endings only.

### Measurements (stage 2, first half)

| | Clone of `8998d86` | Here (`god-2-simulation-in`) |
|---|---|---|
| Sim tests (`-c Release`, monitors left out) | 200 passed, 0 failed (8 min 28 s, alongside the reference runs) | 200 passed, 0 failed (7 min 27 s) |
| HexZoom tests | - | 49 passed, 0 failed |
| 150-year history, bundled world | seed 1 135 s, seed 2 123 s (one at a time) | 4 histories side by side, 342 s |
| 150-year history, Aethelgard seed 1 | 6 min 2 s | (side by side, above) |

## Stage 2, second half: the grid (2026-12-12, branch `god-2-simulation-in`)

### 20. Every question about tiles goes to one grid
- **Decision:** `sim/Core/Grid/`: `IGrid` (whether a place exists, a stable number per tile, how far apart in steps / in a straight
  line / in a box, the neighbours by side and with corners, everything within reach as a diamond / ring / box / disc, the next
  step towards a tile, the walk between two tiles, a place along the way, a place on a bearing, the compass in words, the tile
  nearest the middle of a group), `SquareGrid` (the old square map: every answer and its order exactly as the hand-written loops
  gave them; `SquareGrid.Unbounded` for tests without a map) and `TileLayer<T>` (a value per tile by tile number). `GameManager.Grid`
  is set by `LoadMap`; `race.Grid` falls back to `Unbounded`. The map's blocks, buildings and road links are `TileLayer`s, not
  width x height arrays. `GridTests` (14) test every question at middle, edges and corners against the old loops as oracles;
  `GridUseTests` scans `Core` and `Races` so no hand-written distance, neighbour or edge check comes back.
- **Why order matters:** the order tiles are listed in decides which of two equal tiles wins and when dice are rolled, so a grid
  answer is the tiles *and* their order. Iteration lists only places that exist.
- **To change it:** stage 3 writes a hex grid (6 sides, wrapping) behind the same interface; nothing else should need to change.

### 21. The upside-down compass is kept, for stage 3
- `SquareGrid.Compass` calls -y "north" (as `ScoutReports.Direction` did), but the map file has y growing north
  (`docs/DATA_CONTRACT.md`), so scouts' "north" is the map's south and "east/west" are right. Kept so histories don't change; the
  test `Compass_points_with_north_still_at_minus_y` pins it. **Stage 3: the hex grid's compass should say what is true** (and
  the fingerprints of reports will change, on purpose).

### 22. What stays outside the grid, and why
- The loader of the square world file (`Core/Json.cs`, `BlockArrayCreator.cs`, `MapData.cs`, and the one line in `GameManager.LoadMap`
  that turns its array into a `SquareGrid`): the file *is* a square map, and stage 3 replaces it with the planet. River directions
  (up/down/left/right) in that file and their wording in the tile inspector go with it. `Core/MapRenderer` (picture pieces for
  the old square map) is not used by the simulation.
- Coordinate lookups by `globalMap.TryGetValue` remain where they fetch a block's data (the grid says whether a place exists first).

### 23. Two edge behaviours changed, without touching a history
- `JobManager.UnworkedTilesAround` (only tests call it) no longer counts places off the map as free land; `OpenLandAround` no longer
  visits them (it skipped them once a race has an exploration record). All four reference histories are unchanged.
- `TileInspectorFormatter` says "outside the map boundaries" without the size, and shows the tile's number instead of the old
  Godot render cell (`size - 1 - y`, for a renderer that isn't here).

## Stage 3, first part: the hex grid and the bridge (2026-12-12, branch `god-3-planet-world`)

### 24. A bridge project holds the hex grid and the planet loader
- **Decision:** `sim/Planet/` (`RaceProgression.Planet`, net8.0, in `dotnet/HexZoom.Net.sln`) references `RaceProgression.Core` and `HexZoom.Core`.
  It is the only place the two meet: `HexZoom.Core` stays netstandard2.1, C# 9, package free and knows nothing of races, and the sim's
  `Core` and `Races` know nothing of the planet. `HexGrid` (an `IGrid`) lives there, not in `sim/Core/Grid/`.
- **Why:** rule 10 of `docs/GOD_BUILD_RULES.md`. `GridUseTests` still scans only `Core` and `Races`, so no square maths can creep in there.
- **To change it:** none needed; the sim only ever sees `IGrid`.

### 25. How the hex grid answers each question
- **A tile** is one level 3 hex, numbered as `Planet.NumberOf` numbers it (0 to 136,758 at radius 30), and named by two numbers where the
  game's textures keep it: `x = n % 2048`, `y = n / 2048`. `Index` is `n`. So a picture of the sim can be drawn straight from the same
  texture layout, and nothing about a tile's name changes when the planet is drawn deeper.
- **Sides** 0 to 5 are `HexDirection`'s (E, NE, NW, W, SW, SE); `Opposite` is `(side + 3) % 6`; neighbours come from `Planet.NeighbourTables(3)`
  and wrap. The road bits (`1 << (side + 1)`) still fit a byte. `Touching` is the 6 sides (a hex has no corners that touch).
- **Steps** are whole numbers: the hex length of the offset between two tiles' axial hexes, the smallest over the copies of the map that tile
  the plane (the period times each hex within 3 of the middle, as `Planet.Wrap` slides them), with a fast path when no copy can be nearer.
  Checked against a breadth-first search over every pair on two small planets. 2 million distances take well under a second.
- **Reach:** `Within` goes from the middle, ring by ring, each ring from the tile k steps east, anticlockwise: 3k(k+1)+1 hexes. Past half way
  round a planet each tile is listed once, and a `Ring` only holds tiles exactly that far by the shortest way. `WithinBox` is the same disc
  (a box means nothing on hexes), and so is `WithinCircle`: a disc of 3 steps holds 37 hexes, and so does the square map's disc of radius 3
  (dx² + dy² <= 12), so the 7 x 7 box (49 squares) the spawn finder scans becomes 37 hexes. Balance may change that.
- **Going places:** `StepTowards` takes the neighbour that gets one step nearer by the shortest way, of two as good the one leaving the
  straighter line (smaller straight-line remainder, then lowest side). `Along` and `OnBearing` slide round the joined edge through `Planet.Wrap`.
- **Straight** is the straight-line distance in tiles (integer Eisenstein norm, then one square root), by the nearest copy.
- **Central** averages each tile's offset from the first (so a group over the joined edge isn't pulled apart) and takes the tile nearest the
  average, the first on a tie; all whole numbers.
- **To change it:** `HexGrid.cs`; `HexGridTests` say what broke.

### 26. The hex compass tells the truth; the square one is kept
- **Decision:** `HexGrid.Compass` gives 8 points from the real bearing in the map's frame, north being +Y of `Planet.Position` (decision 21's
  promise). Level 3's own grid is turned 2 x 19.1° from that frame, so side 0 (east in the level's own frame) is *south-east* on the map;
  `OnBearing` turns a map bearing into the level's frame the same way. Checked against `Planet.Position` and `Planet.Way` independently.
  `SquareGrid.Compass` (north at -y) and its test `Compass_points_with_north_still_at_minus_y` are untouched, so the square reference
  histories stay identical.
