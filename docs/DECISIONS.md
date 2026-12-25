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

### 27. What each Hex Zoom land becomes (`sim/Planet/PlanetWorld.cs`, one tile per level 3 hex)
Land and ground are read through `ShownWorld` (so painted land counts: `Reshape` lifts or sinks the ground to suit it). Water is what the
shown land says: a sea hex is `isOcean`, any other water `isLake`.
| Hex Zoom | Sim `Blocktype` | Also |
|---|---|---|
| DeepWater, Water, ShallowWater | `Deepwater`, `Water`, `Shallowwater` | water; sea or lake as above |
| Sand: beach, coast, salt flat (dry lake) | `Sand` | |
| Dunes | `Sand` | |
| Sand: bare inland desert | `DryLand` | so desert races have a home (their liking: `DryLand` 100, `Sand` 20) |
| LowLand | `Lowland` | |
| Land | `Land`, or `DryLand` if warm (8° up) and rain under half what the warmth dries up | |
| Hill, HighLand | `Hill`, `Highland` | `isSnowCovered` if colder than -6° (Tundra's own line) |
| Mountain, Peak | `Mountain`, `Peak` | |
| IceCap | `Snow` | no game, no wood |
| Tundra | `Land` + `isSnowCovered` | a deviation from the plan's "tundra becomes snow": herders can live on it, at half fertility and 1.5 times slower; a `Snow` tile would be as hard as a peak |
| Forest, Jungle | `Lowland` under 250 m, else `Land` | trees on it (decision 29); the sim already refuses fields on a wooded tile until cleared |
| Swamp | `Swamp` | `Swamplowland` is not used |
- `isCoast` is a land tile with a sea neighbour. `Block.ocean` is the body of water's number + 1, `Block.Lake` the lake's.
- **To change it:** `LandType` in `PlanetWorld.cs`; `Each_land_becomes_the_sim_type_it_should` and `Every_land_type_painted_is_understood` say what moved.

### 28. Rivers carry sides, size and flow
- **Decision:** `Block.riverSides` (bit d for side d), `riverSize` (0 stream, 1 river, 2 big, 3 great; -1 where the map has no sizes, i.e. every
  square map) and `riverFlow` (Hex Zoom's flow code), on land tiles. `isRiver` is a land tile with a river of size 1 or more
  (`PlanetTuning.RiverFromSize`); a stream stays on the tile's sides and in its fish. In the sim, only where a size is known:
  fertility +0.15 for a river, half as much again for a big one, twice for a great one (`Terrain.Fertility`); bridging costs
  `RiverCost` x 1, 2, 4 for sizes 1, 2, 3 (`Roads.Cost`, `Terrain.CrossingFactor`); crossing a big river slows a scout by a quarter, a great one by
  half, never past a mountain's 3 (`ExpeditionManager.TerrainSlowness`, `Terrain.RiverDrag`).
- **Near a river** (the spawn finder's +100 within 3 tiles): on a planet, only big rivers count (`Terrain.IsMajorRiver`). Why: rivers are
  8-10 % of planet land against 1.8 % of Aethelgard's; with a 37-tile disc that makes "a river within reach" true for 97 % of tiles, where
  Aethelgard's 49 squares made it true for about 59 %. Big and great rivers are 1.5-2.6 %, which gives about 53 %.
- **Why the size is kept:** the road bending of stage 4 and bridges need it, and "water, fishing, travel and crossings" asked for it.
- **To change it:** `RiverFromSize`, `CrossingFactor`, `RiverDrag`, `IsMajorRiver`. Square maps cannot change: `riverSize` is -1 for them and every
  new line is guarded by it (`ExpeditionManager`, `Roads`, `Terrain`; the four reference histories are compared byte for byte).

### 29. Wood and game: whole-number hashes of the tile, by land, warmth and rain
- Wetness is the generator's own: rain x 100 / (350 + 4 x warmth over 0).
- **Wood** (richness 1-100; the sim turns a point into 1,000 timber): forest and jungle 15 at the driest (wetness 90), +1 for every 2 points
  wetter up to +50, +15 from 20° up, -15 below freezing, +/-10 by dice; jungle +10 and also bonus wood of 25-45. Open woodland on Land, LowLand, Hill,
  HighLand and Swamp that isn't forest by the land rules: from wetness 50, 5 in a thousand per point (at most 450), richness 15-45, none under 0° or over 2,200 m.
- **Game** (bonus food; richness 1-100): a chance in a thousand by land (Land 100, Forest 90, LowLand 80, Jungle 80, Hill 70, HighLand 55, Tundra 50,
  Swamp 45, Mountain 15, Sand 10, Dunes 5, none on peaks or ice), a quarter of that where wetness is under 25, none under -15°; richness 5 + rain up to 20 + dice up to 20.
- **Why these numbers:** wood 28-37 % of land and game 5.8-6.6 % come out beside Aethelgard's 31.2 and 6.3; the richness of a wooded or game tile was
  brought down to Aethelgard's too (first try 40-44 and 57, against 31 and 29). All in `PlanetTuning`.
- **Hashes** are SplitMix64 of the tile number and a salt (`Names.Mix`, the same maths as `HexWorld.Mix`, which is internal), never floats.

### 30. Fish by kind of water, warmth and neighbours
- `Block.fishStock` (-1 on square maps, which keep the sim's old 5,000 / 2,000 / 1,000): sea 5,000 on the shelf (shallow), 3,500, 1,500 deep; lake 2,000
  shallow, 1,600 deep; times a warmth share (30 % under -10°, 60 % under 0°, 100 % to 15°, 90 % to 25°, 75 % hotter), +25 % beside land, +25 % beside a big river's
  mouth. A coast tile 1,000 and a river tile 300 / 600 / 1,000 / 1,500 by size, same warmth. Land with neither: 0 (as before). `Land.Of` uses it when it is set.
- **To change it:** `PlanetTuning` and `Warmth`.

### 31. Ore, stones and oil
- Iron and copper are main ore, tin and coal bonus ore (main ore is what scouts look for and what the spawn finder weighs most); gold, silver, gems, marble and
  salt are rare stones (the sim's luxury). Only on land: under the sea a deposit is kept in `PlanetWorld.Deposits` and ignored. Oil is in `PlanetWorld.Oil` (richness
  30-90) and in no flag, until it has a use (stage 9).
- **Richness from the rock's story:** the kind's base (iron 45, copper 40, tin 35, coal 40, gold 20, silver 25, gems 15, marble 35, salt 40), + 0-39 by dice,
  + 8 for each of the 6 neighbours holding the same rock, since ore lies in belts (collisions, rifts, chains of volcanoes). `OreScale` and `StoneScale` (per cent) are
  the knobs for the balance step.
- **Scarcer than Aethelgard's** (1.7 % of land has ore, against 6.1; stones 1.1 against 2.7), as the plan said; richer per tile (61 against 36). Not tuned yet.

### 32. Names
- `World.waterBodies` (every sea and lake, typed as the contract: Ocean from 2,000 tiles, Inland Sea from 150 with deep water, Lagoon 40 or under with none, Pond 8
  or under, else Lake), `World.ocean`, and `PlanetWorld.Landmasses` (connected land, with Isle under 400 tiles). Syllable names from the seed and the body's first tile, unique.
- The owner's names stay: `PlanetWorld.PlaceNames` maps a tile to its name; a name on a level 3 or 4 hex is on its level 3 tile, on a bigger hex on every tile inside it.
- **To change it:** `Names.cs`. Territory names come with the homelands.

### 33. Painted land
- A paint on a level 1-3 hex changes the tiles under it, exactly as `ShownWorld` shows. A paint on a level 4 hex is inside a tile and leaves the tile's own land alone
  (level 4 is for showing a place; stage 8 will use it). The sim sees the planet as it is when the world is built; changes while it runs are stage 7.

### 34. The sim's blocks and the square references
- `Block` got `riverSides`, `riverSize` (-1), `riverFlow` and `fishStock` (-1); `GameManager.LoadMap(world, grid, blocks)` takes a world that isn't a square file. Every
  new line in `Races` is guarded by the new fields' square-map values, so the four reference histories must stay byte identical (`sim/reference/compare.ps1`).

### 35. Measurements (stage 3, first part)

What each planet holds beside Aethelgard (`dotnet test sim/Tests -c Release --filter PlanetCensus`, written to `sim/diagnostics/planet-census.txt`). Radius 30, seeds as named; `god-world` is the owner's planet (seed 42 with its edits). Shares are of the land unless said.

```
                                     Aethelgard      seed 7     seed 42     seed 99   seed 1234      seed 5   seed 2024   god-world
tiles                                    160000      136759      136759      136759      136759      136759      136759      136759
land share of the map %                    50.3        33.3        28.4        29.7        34.1        33.3        29.8        28.4
water share of the map %                   49.7        66.7        71.6        70.3        65.9        66.7        70.2        71.6
  of which lakes (of the water) %           5.0         3.5         0.6         1.8         0.8         1.5         2.6         0.6
desert (sand + dry land) %                 10.0        12.4         9.5         9.8         7.7        10.5        11.4         9.5
snow (snow tiles) %                         0.7         8.3         3.7         8.4         9.0         5.4         7.3         3.7
under snow cover %                          6.1         1.2         1.7         0.9         5.0         4.7         6.4         1.7
mountain + peak %                           1.6         9.4         7.5        10.9         7.4         8.2         6.2         7.5
hill + highland %                          24.7        24.2        26.3        26.9        25.7        26.8        26.8        26.3
land + lowland %                           48.2        44.4        51.3        43.3        49.7        48.6        46.3        51.3
swamp %                                    14.9         1.3         1.7         0.7         0.6         0.6         2.1         1.7
wood (tiles with trees) %                  31.2        27.9        36.6        30.6        29.9        28.1        28.2        36.6
  richness of a wooded tile                30.9        33.7        37.2        35.2        33.8        33.5        36.1        37.2
game %                                      6.3         5.8         6.6         5.8         6.1         6.4         6.5         6.6
  richness of a game tile                  28.7        32.0        32.9        32.8        32.4        31.9        31.3        32.9
river tiles %                               1.8        10.0         8.3         9.8         9.5         8.4         8.5         8.3
  of which big or great rivers %            n/a         2.5         1.5         2.2         2.6         1.8         2.0         1.5
ore (iron, copper, tin, coal) %             6.1         1.7         1.8         1.6         1.6         1.7         1.7         1.8
  of which main ore %                       1.8         0.8         0.7         0.8         0.8         0.8         0.7         0.7
  richness of an ore tile                  36.2        61.5        61.4        61.6        62.3        61.9        60.7        61.4
rare stones %                               2.7         1.0         1.1         1.2         1.1         1.1         1.0         1.1
  richness of a stone tile                 29.1        48.3        47.8        46.6        47.4        46.9        46.4        47.8
coast (land beside the sea) %               5.4         9.1        17.4        12.5        10.0        11.8        11.3        17.4
```

- **Matches:** wood, game, desert, hills and highlands, lakes. **Differs on purpose or by the generator's design:** the planet is 66-72 % sea (Aethelgard 50 %), has ice
  caps (4-9 % snow tiles against 0.7), more mountains and almost no swamp (known: `HANDOFF.md` 6.2), and a longer coast.
- **Not matched, left for the balance step:** ore (1.7 % of land against 6.1, 61 richness against 36) and rare stones (1.1 against 2.7), as the plan expected; rivers are 5 times as
  common (8-10 % against 1.8, the big ones 1.5-2.6 %), which decision 28 answers for the starting scores only.
- **Tests:** `dotnet test dotnet/HexZoom.Net.sln -c Release`: HexZoom 49 passed (the fingerprints: no world changed, `HexZoom.Core` untouched), the sim 257 passed (218 before, 17 `HexGridTests`,
  22 `PlanetWorldTests`). `sim/reference/compare.ps1`: **all 4 histories identical**, all 12 files byte for byte.

### 36. How many races a planet gets, and where they start (stage 3, second part)

- One race to every 2,900 tiles of land that isn't ice (`PlanetTuning.LandPerRace`): 13 on the radius 30 planet (37,430 tiles), fewer on smaller ones, never more than 16, and none for a world with under 300 tiles of land.
- A stretch of connected land under 35 % of the average homeland is left to sailors (4,730 tiles on `god-world`); a stretch over 60 % of it gets a race; the rest is shared by size, the largest remainders last.
- Each race starts at the best tile on its stretch by food, water, wood, climate and room, with the land it likes counting 40 % (`AffinityWeight`), and seeds at least 75 % of a homeland's radius apart. Races with the rarest land to like (swamp, desert, mountain) choose first.
- Why: the plan wanted every race to begin on good ground in its own corner. How to change it: the numbers are all in `PlanetTuning`.

### 37. Homeland borders fall where land is dear to cross

- Every territory grows from its seed at the same pace through one queue of whole numbers (step 10; mountain +40, peak +80, highland +8, hill +4, swamp +10, desert +6, big river +30, great river +60, snow cover +4), a tile going to whoever reaches it cheapest, then to the lowest territory. So borders follow mountains, big rivers and swamp, and a tile cut off from every seed stays nobody's.
- Seas, lakes and ice are never in a territory. Nothing in `Homelands` rolls the simulation's dice, so the same planet always gives the same homelands (`PlanetHistoryTests`).
- It plugs in through `IHomelands` in `CreateRaces`, used only on a planet, so the four square-map histories stay byte identical.

### 38. `hexzoom history` and what the first 150-year run showed (`god-world.json`, seed 1, 466 s)

- 13 races, 0 extinct, 37,374 people, 128 settlements, no city yet, 4 first contacts (2 pairs), 24 plagues, 117 famines. Every race reached the Classical era with 41 to 50 techs.
- The picture (`--pictures no` to skip it) shows each race's land in its own colour with its settlements and roads; none stands in water, and the sailors' islands are left empty by design (some settle overseas, e.g. Dalia's Elarmoor, 47 tiles away).
- Seen, and left for the balance step: disease is by far the main death (e.g. 14,597 of Alice's), the 4 races at the smallest homelands stay at 2-4 settlements, only 2 pairs meet in 150 years, and it takes about 8 minutes (the tests use 25 and 50 years).

### 39. A race must start with trees and farmland in reach (stage 3, balance)

- Cause found with `PlanetStartMonitor`: the races that died early began with no trees within 3 steps, or on poor farmland (fewer than 17-23 flat fields in reach). With no wood the sim's first act is a wood expedition that takes the whole band of 8-10 as porters, and the home starves.
- Fix, for planets only (`IHomelands.RequireWoodAtStart`, `MinStartFertility`; square maps leave both off): the spawn finder keeps only tiles with a tree within 3 steps and at least `PlanetTuning.MinStartFertility` (24 flat fields) of farming, if the territory has any; homeland seeds need `MinWoodAtStart` (3) trees and the same farming, and give way on the landmass quotas (relax 2) and spacing before they give those up (relax 5).
- To change: `PlanetTuning.MinWoodAtStart`, `MinStartFertility`.

### 40. The hex correction is one number: a tile's food is worth 85 per cent

- A worker's reach of 3 steps covers 37 hexes where the square map's covered 25, so a town fed about half as many again (32-55k people at year 150 against Aethelgard's 28k). `PlanetTuning.FarmYieldPercent` scales every tile's food (`GameManager.FertilityScale`, read in `Terrain.Fertility(race, block)`; 1 on a square map, so the four reference histories are unchanged).
- Tried: 100 (first run) 33-55k people; 68 (the full 25/37) 13-25k people and 4 extinctions over six seeds; **85**: 25.7-35.3k people, 102-127 settlements, no extinctions (Aethelgard: 28.3k, 91, 1).

### 41. Ore and rare stones are left alone

- The census (decision 35) found ore on 1.7 per cent of land against 6.1. With the reach 1.5 times as wide and an ore tile nearly twice as rich, races found 7-12 mines (Aethelgard 8) and rare stones 0-9 (4), so `OreScale` and `StoneScale` stay at 100. Change them if the balance later needs more.

### 42. What the first 150-year run's worries were

- Disease (14,597 deaths for one race): the sim's own, as on Aethelgard (42,818 of 53,278 deaths); it follows the people. Hunger deaths are lower than Aethelgard's (195-332 against 618), famine notes level (103-152 against 115).
- Few contacts and no cities: contacts are 4-9 pairs a run on the six planets (Aethelgard 0), and Aethelgard has no city at year 150 either.
- Small homelands: the four races that stay at 2-4 settlements were Elsie, Ephoreans, Eloise, Zephyra on their small and poor homelands, as on Aethelgard (Zephyra, Dalia, Elsie, Eloise at 2-4); not changed.

### 43. Tests and the square byte comparison after the balance

- `dotnet test dotnet/HexZoom.Net.sln -c Release`: HexZoom 49 passed, the sim 260 passed (before the new start test, which passes: 4 in `PlanetHistoryTests`); `sim/reference/compare.ps1`: all 4 histories identical. The tables are in `docs/PLANET_BALANCE.md`.

## Stage 4, first part: the simulation inside the game (2026-12-12, branch `god-4-watch-it-happen`)

### 44. The thread lives in `sim/Planet`, the game only wraps it
- **Decision:** `LiveSim` (`sim/Planet/LiveSim.cs`, no Godot in it) owns every live object of the simulation and runs its days on one background thread.
  `godot/SimHost.cs` is a thin wrapper for GDScript, and `main.gd` only ever talks to that. The game's project now references `RaceProgression.Planet`
  (always Release, like Core). The sim's global types `Land`, `Terrain` and `Json` clash with `HexZoom.Land`, `HexZoom.Terrain` and `Godot.Json`, so `WorldBridge.cs`
  names those three in full.
- **Why:** the same class is tested by `dotnet test` (no window), and the game can't touch live data by accident. The thread is a background thread, so the process can
  always exit.
- **To change it:** none needed.

### 45. One setup for `hexzoom history` and the game; a second history in one process is safe
- **Decision:** `PlanetHistory.Begin(planet, seed, dataDirectory)` makes everything a history needs (dice, world, races on their homelands, recorder), and
  `PlanetHistory.Run` now uses it, so the game and the command can't drift apart. The game runs days with `TimeCounter.AdvanceOneDay()`, not `Update`: the days come in the same
  order however they are paced, so speed, pauses and slow days never change the history.
- **Statics audited** (the plan's open worry; `CLAUDE.md` says one history per process): `Rng` (reseeded by `Begin`), `Debug.Sink` / `InfoEnabled` (set by `NewGameManager`),
  `GameManager.Instance` (replaced), the `TextFileFunctions` cache (constant files), two `ConditionalWeakTable`s keyed by the map and by the territory (per run), and
  **`RaceManager.nextInstanceId`, a counter that was never reset.** It changed a second history: settlement names come from it (`Settlements.Name`) and so does the order of
  trading. `RaceManager.ResetInstanceIds()` (called by `Begin`) fixes that. Nothing else kept state between runs.
- **Proved:** `tests/live.gd` ran 4 histories one after another in one game process (seeds 1, 2, 3, 1) and each one's timeline files were byte for byte what separate
  `hexzoom history` processes gave. So no child process is needed. **Only one history runs at a time** (they share the statics): `SimHost.Begin` stops the last first.
- **To change it:** if a new static ever keeps state between runs, `live.gd` fails; then reset it in `Begin`, or run the history in a child process.

### 46. The clock
- **Speeds** (days a second; a year is 360 days): Slow 72 (a year in 5 s), Normal 360 (a year a second, the old game's), Fast 1,800 (five years a second), Max (as fast as the thread goes).
  Buttons, and keys Space (pause) and 1-4 (speeds), which clash with nothing in `main.gd` (and are ignored while a name or seed is being typed).
- **How it paces:** a target day grows with real time times the speed; the thread runs days up to it in slices of 40 ms, looking at commands between them. Further behind than 2 s
  of simulated time and it gives up the backlog (as `TimeCounter.MaxDaysPerUpdate` did): so late in a history, years simply pass more slowly, a pause takes hold at once, and the clock
  shows "(0.04 years a second)" instead of the speed asked for. The screen never waits: it reads the newest snapshot.
- **A day is the smallest step.** The slowest day measured on Aethelgard took 0.87 s, so a pause or stop can lag by that much late on.
- **Seasons:** months 1-3 spring, 4-6 summer, 7-9 autumn, 10-12 winter (360-day year, 30-day months). Only for the clock; the simulation has no weather by season yet.
- **A new history starts running at Normal**, not paused, and is not started by itself when the game opens (unless `--history SEED`): a planet that is only being looked at or painted
  shouldn't use the processor. `--speed slow|normal|fast|max` and `--stop-year N` go with it.
- **To change it:** `LiveSim.Slow`, `Normal`, `Fast`; `SimHost.Speeds`; `BacklogSeconds`.

### 47. What a snapshot holds and how it is handed over
- `SimSnapshot` (built by the thread, never changed afterwards, so no locks): the date, race totals (people, settlements, techs, era, contacts, extinct), every settlement (tile, race,
  size 1-5, name, people, year and reason founded, capital), `Owner` (below), `Roads` (the simulation's own side bits per tile), travellers (scouting parties, porters, caravans, and
  people walking, one dot for people walking together), and new events.
- **Only what changed:** published at most 10 times a second while days are quick, at once after a slow day or when it stops. `Owner` is made again only when the set of settlements (tile,
  size, race) changed, `Roads` when its bytes changed; otherwise the new snapshot shares the old array and its `OwnerVersion` / `RoadVersion` says so (the next step uploads textures only then).
- **Events** come with a number. A snapshot carries every event the reader has not acknowledged (`LiveSim.Acknowledge`), so a reader that missed snapshots still gets them all, once;
  at most 2,000 are kept if nobody reads. They are the race timelines' events (founded, met, plague, famine, lost, extinct), which carry a year but no day.
- Settlement people come from `Settlements.Census`, one pass a race, not `People` once a town.
- Work for the thread to do on request: `LiveSim.Invoke` (waits for the answer; between two days, so at most one day's wait) is for tests, the timeline report, and next step's "what is left on the land" at a click.

### 48. Borders: claims from the cost queue, for show only
- `Claims.Compute`: each settlement claims outwards at the same pace through one queue (the homelands' costs, `PlanetTuning`: mountains, peaks, highland, hills, swamp, desert, big rivers and
  snow cost more), up to 2, 3, 4, 5 or 6 steps of open ground for a camp, village, town, city or great city; a tile goes to whoever reaches it cheapest, then to the lowest race. Water and ice are nobody's.
- **Never read by the simulation.** The histories are byte for byte as before (`LiveSimTests`, `live.gd`, `compare.ps1`).
- **To change it:** `Claims.ReachBySize` and `Claims.Cost`. The first thing to look at if the borders look wrong.

### 49. In the game
- The bar sits above the brush bar, the latest events bottom left, progress and errors above the bar. A new history is made on a copy of the world (`WorldBridge.CopyOfWorld`) as it is
  at that moment; painting afterwards doesn't reach the simulation (decision 33). Another seed, radius or size (a new planet) stops the history and says so.
- **Quitting** stops the thread after its day (`_exit_tree`; it is a background thread, so the process ends anyway). **An error on the thread** stops that history, shows
  "The history stopped: ..." in red, prints the whole error to the console, and leaves the game running; a new history can follow.
- **To change it:** `main.gd`, `_build_clock`.

### 50. Tests
- `LiveSimTests` (6, in `dotnet test`): the timeline files equal `PlanetHistory.Run`'s at Slow (1 year), Normal (2), Fast (3) and Max (25 years), each with a second thread pausing and resuming at random (more than 3 pauses each); a run in two halves; the snapshot (owners
  only on land and near a settlement of the race, settlements sorted and found by `TownAt`, events once, shared arrays when unchanged); the clock and the seasons; a failure on the thread; a clean stop.
- `godot/tests/live.gd` (needs a display; give it a copy of a world and folders of `hexzoom history --seed S --years Y --pictures no` made from that same copy): 4 histories one after another in one game process at all four speeds, paused and resumed 8-23 times each
  through the real game's buttons code, their three timeline files **byte for byte** those of separate `hexzoom history` processes; progress shown while the races are made; the longest frame (9-10 ms); changing the world stops the history and says so; a crash on the thread is shown in red and the game carries on; a new history follows. It puts the world copy back at the end.
- Passing: `dotnet test dotnet/HexZoom.Net.sln -c Release` HexZoom 49, sim 267 (261 + 6); `sim/reference/compare.ps1` all 4 square histories identical; `drive.gd` ALL PASSED; `fingerprints.gd` 7 of 7.

### 51. Frame times with a late, heavy history (radius 30, `god-world.json` copy, seed 1, Max speed)
`godot/tests/live_frames.gd`: the real game at 1280x800 on the owner's RX 9070 XT, level 2, the planet turning, the simulation on its thread at Max from year 0 to 150 (559 s). The display runs at 120 Hz, so 8.3 ms is a frame every refresh. Frames (ms) and the speed the simulation got through, per 10 years:

| years | frames | mean | p95 | p99 | max | years a second | people |
|---|---|---|---|---|---|---|---|
| 0-12 | 46 | 8.3 | 8.8 | 8.9 | 8.9 | 31.5 | 53 |
| 43-53 | 214 | 8.3 | 8.6 | 9.0 | 9.3 | 5.6 | 478 |
| 83-93 | 1,061 | 8.3 | 8.7 | 9.6 | 10.3 | 1.13 | 3,719 |
| 103-113 | 5,569 | 8.3 | 8.8 | 9.5 | 10.9 | 0.22 | 9,198 |
| 123-133 | 12,999 | 8.3 | 8.7 | 9.2 | 11.3 | 0.09 | 17,416 |
| 143-150 | 16,186 | 8.3 | 8.7 | 9.3 | **21.0** | 0.05 | 27,468 |

The screen's frames did not change as the history got heavy; the single longest frame in the run was 21 ms (once, in the last years). The years slowed from 31 a second to 0.05, as designed. It reached year 150 with 27,468 people, the figure
`docs/PLANET_BALANCE.md` gives for this planet and seed, in 559 s (the same 8 minutes as `hexzoom history`: the thread costs nothing). Not measured: close-up levels 3-4 (the shader, not the thread, sets their cost), and nothing is drawn from the simulation yet.

## Stage 4, part 2: the history on the map (2026-12-12)

### 52. One picture for the shader
- `sim/Planet/FolkMap.cs` packs every level's hexes into one RGBA texture, 2048 wide, level 3 first, then 2, then 1: R owner and settlement size, G road sides and quality, B sides with another owner, A where the
  settlement (or a river hex's road junction) stands, capital, and how much room it has. One texture because the compatibility renderer allows 16 samplers and 15 are now used.
- With no history the `history` uniform is false and the map draws exactly as before. **To change it:** `FolkMap.cs` and `folk_of` and after in `hex_map.gdshader`, together.

### 53. Roads
- Quality comes from the owner's best road technology (trails, the wheel, roads, trade routes); a stretch nobody owns takes that of the road it joins.
- Trails and cart roads are dark on light land and pale on dark land, so they show on both. On level 2 a road is at least about 2 pixels wide.
- Roads run to the settlement, and in a river's hex they meet on a bank, not in the water. Where a road is over water it is a bridge: 1.6 times as wide, pale planks, dark rails.
- A bank junction can give a road a sharp bend near the river.

### 54. Settlements
- The sim's side of placing them is on the CPU: clear of the river's branches by their flow (straight middle-to-side segments, margin 0.14), shrinking the picture when room is short. The rivers on screen bend, so the
  shader also stops the picture at the water's edge (`past`). `FolkMap.HalfSize` (what is visible) and the shader's `CANVAS` (the picture) must stay consistent.
- A capital's pennant leans towards the hex's middle so that the hex's side doesn't cut it off.

### 55. What each level shows
- Level 3 everything. Level 2 the biggest settlement inside as a mark, summed roads, owners and borders. Level 1 owners and borders only. Level 4 the parent's tint and borders and the settlement on one child; no roads.

### 56. Colours and switches
- 16 race colours (`HistoryPicture`'s). The tint is weaker on light land and keeps most of the land's own brightness, so sand doesn't turn pink or forest muddy. The coast never gets a border.
- F1 borders, F2 settlements, F3 roads, F4 resources, and buttons; a button that is on (here and on the clock) has the brush bar's gold frame. Long event lines end in an ellipsis.

### 57. Settlement pictures
- Drawn by script (`art-source/make_settlements.py`), not generated by PixelLab as the plan suggested: the build rules forbid paid art. 48x48, neutral, with a roof mask tinted by race.

### 58. Frame times with the history drawn (radius 30, `god-world.json` copy, seed 1)
`godot/tests/live_frames.gd --level 3 --look big --uncapped yes`: 1280x800 on the RX 9070 XT, vsync off, level 3 close and tilted on the biggest settlement, simulation at Max from year 0 to 150 (585 s), history drawn.

| years | mean ms | p95 | p99 | max | people |
|---|---|---|---|---|---|
| 90-100 | 4.8 | 5.1 | 6.2 | 7.6 | 5,481 |
| 120-130 | 4.6 | 4.9 | 5.4 | 8.3 | 15,962 |
| 140-150 | 4.7 | 4.9 | 5.6 | 10.0 | 27,468 |

Paused at year 150 (27,473 people, 103 settlements), same view, 600 frames, twice each: history drawn 4.69 ms, off 4.57 ms. With vsync on (`live_shots.gd`), every view at years 10, 50, 100 and 150 held 8.0-8.4 ms,
except tilted level 4 at 10.5-10.8 ms in two of the four years.

## Stage 4, part 3: clicking a hex, the totals, the first playable (2026-12-12)

### 59. The inspector asks, the sim answers in the next picture
- The game says which level 3 hex it is looking at (`LiveSim.Watch`); every snapshot after that carries a `TileReport`, also while paused. Nothing waits: until the answer is in, the panel says it is asking.
- **Reading must change nothing.** `Land.Of` and `TradeManager.Of` make an entry on first asking, so the report uses `Land.Untouched` (split out of `Land.Of`) and `TradeManager.HoldingsSoFar`. A test watches hexes all through 30
  years and requires the timeline files byte for byte; `compare.ps1` shows the split changed nothing.
- **To change it:** `sim/Planet/TileReport.cs` (the lines themselves).

### 60. What the panel shows, and in what order
- Whose land, then the settlement (name, capital and tier, race, people, founding year, why there, food and days of it, stores, houses, buildings, what is being built), then the land and climate the game already
  showed, what's left, how the forest is managed and who works there. The settlement comes first because it is what one clicks for; the rest scrolls.
- "Whose" is the drawn border (`Claims`, decision 48), the same as the tint. A hex nobody has worked says "untouched" and gives what it holds.
- "Who works here" groups people by settlement and kind of work, with up to 4 names. It does not show their professions' titles.
- A level 4 hex tells of the level 3 hex it is in. Levels 1 and 2 list the settlements inside, biggest first. Painted land is shown as painted, but the history keeps the world it started from (decision 49).

### 61. Totals and help
- A bar beside the switches: year, people, races alive (with anybody living) and settlements. The clock bar keeps year, season and speed.
- The game's help has two new lines (history and the clock; clicking a hex).

### 62. Stage 4's check: 150 years as played
`godot/tests/play150.gd` on a copy of `god-world.json`, seed 1: level 3 close and tilted on the biggest settlement with its inspector open, 1280x800 on the RX 9070 XT. The history was byte for byte
`hexzoom history`'s in all three runs (vsync on, vsync off, vsync off with logging). Vsync off, so a frame's real cost shows (paused, 600 frames):

| year | mean ms | p99 | max | people | settlements |
|---|---|---|---|---|---|
| 1 | 4.73 | 5.05 | 5.12 | 0 | 13 |
| 100 | 4.76 | 5.09 | 5.18 | 5,481 | 32 |
| 150 | 4.69 | 5.09 | 5.14 | 27,468 | 103 |

(The year 1-100 figures are the first vsync-off run; year 150 is the logged one.) The first vsync-off run also had single frames of 354 ms (running) and 202 ms (paused) late in the history. The logged replay had none
(longest 8.8 ms running, 5.1 ms paused; .NET heap 454 MB at year 150), and nor did the vsync-on run (longest 34 ms on a screen then presenting every 30.5 ms). Cause unknown. Later, with the screen presenting at 120 Hz again, `live_shots.gd` held 8.0-8.5 ms a frame with vsync on in every view at years 10, 50, 100 and 150. If stutters show in play, log
`GC.GetTotalPauseDuration()` for long frames first.

## Stage 5: the panels (2026-12-12, branch `god-5-meet-the-people`)

### 63. Panels ask, the simulation answers in the next picture
- **Decision:** `LiveSim.Ask(PanelQuery)`; only what is open goes into `SimSnapshot.Panels` (`sim/Planet/PanelViews.cs`, filled by `PanelReader.cs` on the sim's thread). Lists are kept up to 0.5-1 s
  while days pass (longer when slow to make) and made again once they stop. The fixed tables (technology, buildings, trades, professions) are loaded on the sim's thread and read by the panels.
- **Why:** the panels never touch live data. Reading must change nothing: `HealthOf`, `Land.Of`, `TradeManager.Of` and `CurrentLevel` are not used. `PanelTests` asks everything through 30 years and compares byte for byte.
- **To change it:** `PanelReader` (what), its `RacesEvery`, `PeopleEvery`, `PersonEvery` (how often).

### 64. Where the panels sit
- **Decision:** one at a time down the right side (56 % of the width, 700-1400 px), and the planet's middle moves into what is left (`shift` in `main.gd` and `hex_map.gdshader`). The clock drops to the bottom, the brushes and event lines hide, a clicked hex is inspected on the left.
- **Why:** the owner wants a good part of the planet visible. **To change it:** `_place_dock`.

### 65. The top of the screen
- **Decision:** two rows (where one is and the totals; layer switches, panel buttons, `?`). Help is hidden behind `?` / H. Three event lines, 420 px. Held keys move nothing while any text box has the keys or a panel is open. Esc closes a panel first.

### 66. Races: a line a race, not a column a race
- **Decision:** columns in groups, sorted by their headings, a yearly graph per line (from the timeline recorder), "Fly to capital"; "Everything" is the old table of all counters, a column a race. The old race buttons became "Its people".
- **Why:** 13 columns don't fit beside the planet, and lines sort naturally.

### 67. People
- **Decision:** 200 to a page, filtered on the sim's thread. The simulation keeps no health for a person, so "Health" tells their age against their lifespan and what their settlement is going through. Follow keeps the map on them until it is dragged, rolled or Esc.

### 68. Stage 5's check: the panels at 1280x720 and 2560x1400, and the history with all three in use
- **Decision:** `drive.gd --size WxH` uses the panels as a player would at both sizes. `play150.gd --panels yes` keeps all three asked for from start to end, does something with them every 0.7 s (830 and 865 things over 150 years), and compares the timeline files with `hexzoom history`'s: byte for byte the same at both sizes.
  With 27,468 people the list answered a new sort in 17-44 ms; frames stayed about 4-5 ms at 1280x720 and 15 ms at 2560x1400 (vsync off).
- **What the pictures changed:** the Races table takes only the room its lines need, its columns sharing the width; technology cards widen with the panel; a followed person has a dot on the map; the inspector goes away when the map is flown or follows beside a panel (it lay over the very spot), and sits under the "Following" line when a hex is clicked then.
- **To change it:** `RacesPanel.ShowTable`, `_clear_the_middle` and `_draw_places` in `main.gd`.

## Stage 5: events and names (2026-12-12)

### 69. Events come from watching the simulation, not from its timeline
- **Decision:** `sim/Planet/Chronicle.cs` looks at the races after every day, on the sim's thread, and writes down what changed, with its day and level 3 tile. It only reads. The yearly lines of `TimelineRecorder` have no place and no day, and are no longer what the game shows.
  The one change inside the sim: a line of a race's exploration log may carry a tag and a tile (`Log(text, tag, x, y)`). Nothing reads them there; `compare.ps1` and the 150-year runs show histories unchanged.
- **Why:** after every day the events are the same at every speed, and a history can halt on the very day of one.
- **To change it:** `Chronicle` (what is told, which technologies are key, what counts as a famine or important).

### 70. What is told, and what the simulation doesn't have
- **Told:** a race arriving or dying out; a settlement founded, a founding given up, a place left empty, growing or shrinking; plague; famine (15 % of a settlement's food unmet, after two years without); drought and blight; first contact; a new era; a key technology; a voyage setting out, land sighted across the sea, a landfall; an expedition that never came back.
- **Left empty:** new camps often stand with nobody for years (that is how the sim is), so only a place that has had people and then has none for two years is told of, once.
- **Not in the sim, so not told:** capitals never move; a built settlement is never removed; there are no "great people" (only skill levels, which are far too many to announce). They can be told of when a later stage adds them.

### 71. The feed, the pop-up, pausing
- **Decision:** the last three events are buttons at the bottom left. **Events** lists the newest 80 lines ("Show older" adds 80; laying out 300 stalled a frame for 80-140 ms), rebuilt at most once a second and not under the mouse, filtered by kind (8) and race, or only the important; small ones of one kind, race and year are gathered into one line. An important one pops up for 7 s (a newer one waits 3 s).
  "Pause on" halts after the day of a chosen kind (`LiveSim.PauseOn`) and says why until the history goes on. A click on any of them flies to the hex and opens it; the list of events is narrow so that the planet's middle fits between it and the inspector.
- **To change it:** `EventsPanel`, `_tell` and `_place_dock` in `main.gd`.

### 72. History view
- **Decision:** a fifth panel: people and settlements by race over the years, and a timeline with a row for each kind holding the important events, arrivals, foundings and landfalls. A click on a mark goes to the list of events and flies there.
- **To change it:** `HistoryPanel.Major`.

### 73. Names on the map
- **Decision:** `godot/map_names.gd`, drawn over the planet each frame: the player's names first, then races (from afar), then settlements by size, the capital first of its size. Each on a dark plate; one that would overlap tries the other side of its spot and then a line further off, else is left out; none near or past the edge of the ball. F5 or **Names** hides all but the player's.
- **To change it:** `FROM`, `CAPITAL_FROM`, `RACES_UNTIL` (pixels a level 3 hex) and `SIZES`.

### 74. Stage 5's last check: frame times at year 150, panels open and names showing
- **Measured** (`play150.gd --panels yes`, vsync off, RX 9070 XT, 27,468 people, 103 settlements, paused, close on the biggest settlement; mean / p99 ms): 1280x720: 4.2 / 4.5-4.7 with no panel or any of the five; region view 3.5 / 4.0 with 20 names. 2560x1400: 14.2-15.1 / 14.6-15.7; region 12.2 / 12.7 with 27 names. Turning the names off changes the mean by under 1 ms.
  The timeline files stayed byte for byte `hexzoom history`'s with the feed, the history view and 353 pauses on kinds.
- **Slow frames while it runs:** the list of events cost 80-113 ms a rebuild at 300 lines; at 80 lines, at most once a second, the worst with it open was 40 ms (measured while another program was loading the PC).
  **The stalls of stage 4 (decision 62) are .NET garbage collections:** the slow-frame log shows frames of 191-518 ms that were almost all collection. Rare (one to three in 150 years at Max). Not fixed: worth trying `GCSettings.LatencyMode = SustainedLowLatency`, or allocating less in snapshots.

## Stage 6: save and load (2026-12-12, branch `god-6-save-and-load`)

### 75. Shape of the save
- **Decision:** a separate file beside the world file (the world file is never written). It holds the format version, a hash of its contents, the world the history was started from (seed, radius, levels, edits: later painting never reaches a running history), hashes of the generated tiles and of the data files, and the compressed state. Written to a temporary file and swapped in. Saved only between two days, on the sim's thread. Loading runs `PlanetHistory.Begin` and then overwrites its state, the dice last.
- **Why:** `Begin` rebuilds the planet, homelands, catalogues and clock subscriptions; everything else is state.
- **To change it:** `sim/Planet/Save/` (`SaveFile.cs` for the file, `HistorySession.Load` for the order of loading).

### 76. The state is written by a generic serializer, not field by field
- **Decision:** `sim/Planet/Save/` walks the live objects and saves every instance field of each (`GraphWriter`, `GraphReader`). Shared objects stay shared, lists keep their order, and dictionaries and sets keep which slots are free and in what order (`Slots.cs`).
  What `PlanetHistory.Begin` makes again is either referred to by a key (the planet, the catalogues, every `static readonly` table) or filled in place so that subscriptions stay (the races, their technology, the clock, the recorder, the chronicle). Blocks are saved only when they differ from how the history began. The statics are carried by name (`SimState.cs`), the dice last. No constructor runs on loading, and only the sim's own types and a few collections can be made from a file.
- **Why, over hand-written binary:** about 90 classes with private and readonly fields. Written by hand, a forgotten field drifts silently, decades later; here a new field is saved without anyone doing anything. Older saves stay readable because the file names every type and field: a rename, removal or addition is one line in `SaveMigrations.Current()`, and without it the save is refused, never half read.
- **The price:** the format follows the classes' private layout, so renaming a field needs that line. It reads .NET's private fields of `Dictionary` and `HashSet` (it says so if a new .NET changes them). Only one history per process, as before.
- **To change it:** another format is a new `SaveFile.Version`, with version 1 still read through this reader.

### 77. What guards the save
- **Fingerprint:** `sim/Tests/StateFingerprint.cs` walks all the state its own way, without the saver's rules, and `SaveTests` compares it at each save point, after loading and after running on. It found the shared work-slot tables being copied.
- **Field guard:** `StateGuardTests` lists every field of the sim in `sim/Tests/state_fields.txt`. A change fails it until the list is rewritten (`HEXZOOM_WRITE_STATE_FIELDS=1`), which is the moment to see that a new static is carried by `SimState`, a new subscription is made by `Begin`, and a rename has its migration.
- **Omission:** the tests leave single fields out on purpose and check that it is noticed. A field that happens to hold its starting value at that moment can't be noticed.
- **A count that runs on between histories** (`Profession.Changes`) only says whether a job's cached level is current; the fingerprint looks at just that.

### 78. Saving from the command line, and the main test
- **Decision:** `hexzoom history --save FILE [--save-at 1,50,day400,voyage@60]` and `--load FILE` (which keeps the save's seed). `sim/reference/resume.ps1` runs a history without stopping, then saving along the way, then carries on from each save in a new process, and compares the timeline files and `history.txt` byte for byte (apart from how long it took).
  `history` now watches the chronicle too, so a save carries the events; it only reads.
- **Measured** (radius 30, carried on to year 150, every file identical: seed 1 from years 1, 50, 100; seed 2 from an outbreak in year 88, a voyage in year 110 and year 150):
  seed 1: 578 KB at year 1, 822 KB at 50, 2.7 MB at 100; seed 2: 1.8 MB at 88, 3.2 MB at 110, 10.2 MB at 150. Saving took 0.9-1.4 s up to year 110 and 4.0 s at 150; loading 2.9-4.1 s, most of it making the planet.
- **To change it:** `SavePoint.Parse` for the times.

### 79. When a save is refused
- **Decision:** refused: not a save, damaged or cut short, a newer version, another seed, radius or number of levels, tiles that the program now makes differently, or changed name lists (`sim/Data/TextFile`). Only edits differ: a warning, and the history carries on with the planet it was saved on.
- **Why:** carrying on with different land or names would be a different history without saying so.
- **To change it:** `HistorySession.Load` and `SaveFile.Compare`. A later version that changes the generator or the name lists on purpose must decide what to do with older saves.

### 80. Where the game keeps saves
- **Decision:** a folder `<world name>.histories` beside the world file: one `.hxz` a save, named after the history; autosaves as `name.auto-<date>-<time>.hxz`; `last.json` (what was open, and how the screen looked), `settings.json` (how often to autosave) and `failed.txt`. A history is called "Seed N" ("Seed N (2)" if taken) until Save as renames it. The header now also holds the name, date, people, races, a small map picture and the view, so the list reads nothing else; older saves without them still load.
- **Why:** the histories belong to a world and move with it, and the world file is never written.
- **To change it:** `sim/Planet/Save/SaveStore.cs`, `SaveHeader`.

### 81. Autosave
- **Decision:** every 10 game years (the menu offers never, 5, 10, 25, 50), at least 20 real seconds apart (the early years pass in a moment), and on leaving or starting another history if anything has happened since the last save. The last 3 autosaves of each history are kept. The simulation takes the state between two days; the picture, compression and disk are another thread's work.
- **To change it:** `SaveStore.AutosavesKept`, the default in `SaveStore.Settings`, `LiveSim.AutosaveGapSeconds`, `SavesMenu.Intervals`.

### 82. Opening a world carries its history on
- **Decision:** the save last open (or else the newest that reads) is loaded, paused, under a banner offering the other saves or a new history. Without saves the planet opens as before. A new history never writes over an old one.
- **Why paused:** so nothing happens before the player has looked.
- **To change it:** `main.gd` `_finish_reload`, `SaveStore.Latest`.

### 83. What is restored
- **Decision:** where the view looks, zoom, tilt, turn, height, level, speed, the switched layers and names, the selected hex, the seed box, and the event list's kinds, pause-on kinds, important-only and gathering. The events themselves are part of the history. Open panels and the help are not restored. The last-open save uses the screen as it was on leaving, any other the screen it was saved with.
- **To change it:** `main.gd` `_note_view` and `_restore_view`.

### 84. Saves that can't be loaded
- **Decision:** the game says which kind it is (gone, not a save, damaged or cut short, older, newer, another world, made differently by this program), leaves the file alone and keeps running whatever was running. A file that failed is listed by its file name as not loadable, is never written over or cleared away by autosave (saving under its name picks another), and can only be deleted by the player. A world painted since: it loads, with a warning (decision 79).
- **A limit:** changed data files or a changed generator are only found while the planet is being made, after the history that was running has been closed (and autosaved).
- **To change it:** `SimHost.Open` and `Explain`, `SaveStore`.

### 85. Stage 6's check in the game
- **Result:** seed 1 saved at year 100 in the game, carried on by the game started again, gave all three timeline files at year 150 byte for byte as `hexzoom history` without stopping.
- **Measured** (the game, which runs a Debug build of the sim): at year 150 (27,468 people) the file is 14.2 MB, the sim is held 2.2-2.3 s, the file is in place after 3.5 s and the screen's longest frame meanwhile is 21-27 ms. Loading takes 4.9 s, of which the screen waits about 0.2 s while the file is checked; opening the world shows it 3.6 s after the planet. At year 100: 2.7 MB, held 0.5 s.
- **Not done:** the 2.2 s is more than the 0.7 s measured before (`d23cf18`); why hasn't been looked into.
- **While developing:** `godot/tests/resume.gd` takes about 10 minutes. It is worth running after a change to what is saved or how.

## Stage 9, animals, first part: wild animals (2026-12-13, branch `god-9-wild-animals`; see `sim/docs/ANIMALS.md`)

### 86. Animals are native
- **Decision (the owner):** each species lives only where it arose and could spread to over land, so lands with the same climate have different animals.
- **To change it:** `sim/Planet/Wildlife.cs` (where each can live, how many origins, how far it spreads).

### 87. Ranges are worked out, not stored in the world
- **Decision:** `Wildlife.Live` works them out from land, climate and the world's seed each time the planet is loaded. The world file, Core and the fingerprints are unchanged. 22 species as bits of `Block.animals`.
- **Why:** Core knows nothing of the sim, and every existing world gets animals.
- **Changed the same day:** the owner wanted them on the land like resources, so the ranges moved to `dotnet/HexZoom.Core/Wildlife.cs`, from the generated land (painting doesn't move them). The species names are in Core too; a test keeps them in step with the sim's.

### 88. Hunting is limited by the game on the tile
- **Decision:** a game tile holds richness x 500 (was 20); a hunter gets a full load while it is half full or more, less below; it grows back at its species' rate; under 2 % it is empty until animals can wander in from next door. Square maps are unchanged.
- **Measured** (`plates-preview.json`, seed 1, 150 years, before and after): people 24,332 and 25,677, settlements 85 and 91, hunters at year 150 384 and 368.
- **To change it:** `WildGamePerPoint`, `EasyHunting`, `GoneShare` in `sim/Races/Settlements/Land.cs`; `Animals.All` for the rates.

### 89. Animals on the map
- **Decision (the owner: show and animate them):** `godot/animals.gdshaderinc` draws herds on level 4 as solid shapes that graze and walk a small ring; a switch (F6). Which small hexes show them is display only, about a third of level 3 hexes to keep the map calm.
- **To change it:** `herd_of` (how many herds), `showing` (which species), `shape` (the looks), `animals` (the movement).

### 90. Game wherever animals live, and hunters give up poor ground
- **Decision (the owner: hunting should affect a people as it would have then, much at first, then husbandry):** land with a hunted species but no game tile holds 5 points of game. A hunting job closes under 0.4 of a full load and its hunter takes other work.
- **Why:** without giving up, hunters stayed on emptied ground for ever: 11,892 people after 150 years and 4 races dead, against 25,677 and none before.
- **Measured** (`plates-preview.json`, seed 1, with decisions 93 and 94): 33,012 people, 108 settlements, no race dead; hunters to farmers 12:1 at year 10, 97:74 at 50, 528:1,570 at 100, 3,527:9,603 at 150.
- **To change it:** `ThinGamePoints`, `WorthHunting` in `sim/Races/Settlements/Land.cs`; `HuntedThin` in `JobManager.cs`.

### 91. Species differ in meat and danger
- **Decision:** `Animals.All` gives each hunted species a load (beside deer's 1) and a chance a year of killing its hunter. A tile takes the mean of its species. Hunting deaths are their own cause ("Killed hunting") and are counted with accidents in the tables and timeline, so their columns add up as before.
- **To change it:** `sim/Core/MapData/Animals.cs`; `ProcessHuntingDeath` in `CharacterFunctions.cs`.

### 92. Herds thin on the map
- **Decision:** bit 7 of `FolkMap`'s blue marks a level 3 hex whose game is under half full: fewer small hexes show a herd, with one animal each. Gone is still bit 6.
- **To change it:** `LiveSim` (which hexes), `stands_on` in `hex_map.gdshader`.

### 93. Animals migrate until something stops them
- **Decision (the owner: not distance based):** a species spreads from where it arose over all connected country it can live in. The sea stops it, and so does unfit country wider than its gap (3, 5 or 8 tiles).
- **To change it:** `Spread` and `Flood` in `dotnet/HexZoom.Core/Wildlife.cs`.

### 94. Taming needs the right animal
- **Decision (the owner: towards husbandry if they have the right animal near):** husbandry, riding, the wheel, the plough and pack loads each need a species that lived on the race's worked land or came from a herding neighbour.
- **To change it:** `HasAnimalsFor` and `LookForAnimals` in `TechnologyManager.cs`; the lists in `sim/Core/MapData/Animals.cs`.

### 95. Waves on the sea
- **Decision (the owner: add waves, make them real):** the sea is drawn with swell that travels the way the world's waves do (`WorldMap.SwellPicture`, from the wind and open water), bigger where it has run far, with whitecaps on big seas, and surf that is heavy on shores facing it and slack in their lee. Display only: the world, its fingerprints and histories are unchanged.
- **To change it:** `open_sea` (crests, whitecaps) and `draw_shore` (surf) in `godot/hex_map.gdshader`; the smoothing of directions in `SwellPicture`.

96. **Fish and coral reefs** (the owner: "add in fish now ... maybe add in reefs too"). `HexZoom.Core/Sealife.cs`, on level 3, worked out from
    the world like the wild animals: nothing in the world file, fingerprints unchanged. Sea fish go by the warmth and depth of the water;
    fresh water fish (and salmon) each arise in a few places and spread over that land, living in its rivers and lakes. Reefs: warm
    (21 C and up) shallow sea by a coast or the shelf's edge, away from river mouths, on 55 of 100 places fit. Drawn in the shader
    (`godot/fish.gdshaderinc`): reefs on every level, fish on level 4, under the Animals switch. **Display only**: the races fish as before.
97. **Farms on the map** (the owner: "can you addin the farms now"). Fields show where the history's farmers work open ground, once their
    race knows agriculture: one of the seven small hexes to a farmer (at most 6), never the settlement's own; woodland has none until cleared.
    Crop by climate (barley cold, millet hot and dry, rice hot and wet, else wheat), ditches once irrigation is known, a farmhouse with
    haystacks on one field. Levels 3 to 1 show the same. `FolkMap`'s second half of rows, `godot/farms.gdshaderinc`, under the Settlements
    switch. Looked at once a month; display only. No trees, rocks or wild herds on a field. No pastures and no change with the seasons.
98. **Working regions** (stage 1 of `ALIVE_PLAN.md`). Every level 4 hex the history puts to use shows one use: fields, a camp or hunting
    ground, logging, mine, quarry, pasture or fishing ground. `LiveSim.ReadWorked` counts the hands at each kind of work on every level 3
    hex (monthly, only reading); `FolkMap.Share` gives its seven small hexes to them; `godot/works.gdshaderinc` draws them, under the
    Settlements switch. **Display only**: no sim, land, resource or Core code changed. To change the choices:
    - **Dense** (the owner: quantity): a region hex with w hands fills min(7, 2w + 1) small hexes, at least one a kind.
    - **Camps** show hunting, and also food gathered without agriculture or in woods not yet cleared (most of the camps). One small hex of
      a region has the full camp (3 tents, racks, fire); the others are its hunting ground (a lone tent, or racks and a fire).
    - **Fishing** takes at most 3 small hexes of a region (more carpeted the sea with boats).
    - The upper levels draw no summaries: each pixel looks down to the very small hex under it.
    - Fishing from a land hex with no river or water small hex shows a boat drawn up and nets drying.
    - Uses go by the unpainted world's small hexes; land painted to water since keeps only boats.
99. **The standing shapes are a table of parts, traced by one loop** (`works_things`). The shader compiler copies a function into every
    call, and one call for each plank slowed every view by 5 to 11 ms, even with the history off. Don't add shapes there as calls to
    `box`, `blob` or `cone`: add parts to a group. Shapes were kept, not turned into flat sprites (frame times in `HANDOFF.md`).
100. **Three out-of-date tests changed** (checking stage 1 before its merge; all three failed before the stage too). The ore test asks for every
    resource a hex holds (`Ground.Has`), as the bridge does, not only the best one. Two tests needed a settlement founded by a set year, which
    now comes later: the snapshot test runs to year 100 (was 50) and `Carries_on_exactly_on_other_seeds` for 85 years (was 55), with the
    same checks. Why founding is later is open. The 3 `Climate_zones...` failures are left: they need a change to the generator.
101. **Land is built, and it stays** (the owner: things should be built, cost resources, exist until there is a real reason, and have consequences).
    This changes the simulation, so every history differs from before, and saves from before are not read (the owner: old saves don't matter).
    - Fields, pasture and camps are a `Site` on the tile's `TileStock` (`Capacity` slots standing, `Building` slots raised). A job on one of
      them can only be taken for a slot that stands or is being raised (`JobManager.Workable`; `IsOpen` still counts unbuilt land as
      capacity, so founding decisions are unchanged).
    - A slot costs wood from the settlement's store (booked in the ledger as built) and worker-days on the spot: the worker on a slot being raised
      builds instead of gathering (`Sites.Work`). Field 10 wood and 6 days, pasture 20 and 8, camp 4 and 2; a slot that stood before costs 40%.
    - A settlement raises the best unbuilt slot when it yields 1.25 times the best standing one (`BuildMargin`), or when none stands free.
    - The settlers' first land is raised with the settlement: tiles within 4 steps start with 3 slots (`Sites.Found`).
    - A site held more than its people used for 3 years loses its top slot, which falls to ruin (`Sites.Month`).
    - Fishing, logging, mines and quarries still need nothing built; the next stages of this work.
    - Balance, 5 seeds, 150 years: 21,155 people on average against 26,640 before (20% fewer), no extinctions, famines the same or fewer.
      Tried on seed 1: wood at 20/40/8 and decay after 1 year gave 6,654 people and 4 extinctions (too harsh); the real fault was that
      towns built only when all standing land was full, so they worked poorer land than before.
    - The picture reads the sites (`LiveSim.ReadWorked`), not who is working today, so it no longer flickers. Ruins are not drawn yet (the folk
      texture has no spare value for them).
102. **The realism figures are kept apart from the timeline** (package R0 of `REAL_WORLD_PLAN.md`). The plan adds columns to
    `TimelineRecorder` and also asks `compare.ps1` to pass; new columns would change `timeline.csv` and `timeline.txt`, and new
    fields would change the save format. So they are a recorder of their own (`sim/Races/Diagnostics/RealismRecorder.cs`),
    made only for `hexzoom history --realism yes`, writing `realism.csv` and `realism-towns.csv`. It only reads. It is not
    saved: with `--load` it counts from the load. To fold them into the timeline, move the columns to `Metrics` and freeze new
    references.
103. **How each figure is worked out** (`sim/reference/realism.ps1`; change it there):
    - Food workers: jobs held for farming, fishing, herding or hunting, over all jobs held (the idle are left out), a year's mean.
    - Land worked: jobs held on a standing field, pasture or camp slot, per person. Fishing and hunting without a site don't count.
    - Slots standing: slots on every site the race has a job on; abandoned land out of reach is not counted, and two races
      sharing a tile both count it.
    - Famine events: the history report's count (a settlement gone hungry, a drought or a blight), up to that year.
    - Settlement growth: each settlement's compound yearly rate over the 20 years up to the checkpoint, never starting before
      year 30, needing 10 years and 10 people at both ends; then the median. It includes people moving in and out. No figure at year 25.
    - Urban share: people in settlements of tier 3 (town) and up. Urban births per death: in those settlements, since the
      checkpoint before. A birth counts where a parent lived, a death where the person last lived, taken month by month.
104. **The base is `a955b34`**: `a1f86a2`'s code with the plan committed on top. The plan calls its founding land "wide", but
    `a1f86a2` narrowed it (the three best plots, one slot each); the code as it stands is what was measured.
105. **Pictures by year** (`work_shots.gd`): `--year` opens saves made beforehand with `hexzoom history --save-at` (the script
    does not run histories itself). `--picture-set towns` picks the oldest settlement, the youngest, and the one most unlike both.

## Real world, package L1: land as buildings (2026-12-17)

106. **Land is built by the settlement's builders** (section 10, item 1 has no answer from the owner, so the plan's suggestion). Four
    buildings of the category `Land` in `buildings.json` (camp, garden plot, field, pasture) at the plan's costs. This replaces the
    `Sites.Order` shortcut of decision 101, and with it the worker building on their own slot and the cheaper repair of a ruined slot.
    `Site.Peak` is still kept. To change costs or slots, edit `buildings.json`.
107. **Founders get at most three plots of one slot.** A plot is one use (field, pasture, camp) of one tile within 2 steps, ranked by the
    first slot's yield, then coordinates. "Of each use the race can already do" is read as: any such use may be among the three, not three
    of each. A camp's first slot is foraging where there is any, else hunting. Change in `JobManager.FoundLand` and `Sites`.
108. **A camp's slots are counted per site.** Foraging and hunting on one tile share its camp, so they take slot 0 and 1 of it
    (`JobManager.NumberSlots`). Before, both were slot 0 and one slot let two people work. So a founding camp now holds one worker.
109. **One wanted slot a settlement a month** (`Town.WantsLand`), as the plan says, so at most one land building is started a month,
    however high the limit of one plus one per 200 people. If large towns go hungry for land, let `LandPlanner` take the next-best too.
110. **Land builders:** job priority 30 (above clearing, below a new settlement), and `BalanceFoodWorkers` never takes them off their site,
    also when food is short. In `LandPlanner.BuilderPriority` and `JobManager`.
111. **A site not fully worked for 36 months loses its top slot**; if that slot has a worker it goes the first month it is free. Slots
    that nobody can use (a garden's fourth without agriculture, a pasture's third on flat land, a camp's second with only one kind of
    work there) are lost this way too.
112. **The technology panel lists land** under its own heading, with what is being raised but no count of what stands (a site doesn't
    remember which kind of building made it). `realism.csv` has `builder_jobs` and `land_builder_jobs`, a year's monthly mean, for the
    plan's "builders' time on land"; the script's table doesn't show them yet.
113. **L1 was built without testing**, on the owner's instruction: no tests written or run, no histories, no new references.
    `sim/Tests/state_fields.txt` was edited by hand. What is left to check is in `HANDOFF.md`, "Land checks to do".

## Real world, package L2: pace and capital (2026-12-17)

114. **Section 10, items 2 and 3 have no answer from the owner, so the plan's suggestions:** hunger means wild food, not new land, and
    slower growth and fewer specialists are accepted as the price.
115. **A hungry settlement forages and hunts without a camp.** Under a quarter of its store's room (`JobManager.HungerShare`) the forage
    and game jobs are workable where no camp stands, and food that isn't a crop is taken first. Those workers come home once the store
    is half full. Without this "wild food" would mean only the few camp slots the founders have. Fishing and herds are as before
    (herds need a standing pasture).
116. **Woodland is cleared by the plot's own builders** at `woodland` times the labour (2.0, on the garden plot and field in
    `buildings.json`). The standing wood goes to the store in step with the work, and the tile is cleared land when it is finished. A
    wooded plot ranks by its yield divided by that number, and is taken only if the settlement's other forests regrow what it uses in
    a year (the rule forest clearing already kept). Camps need no clearing; pasture on woodland is as before.
117. **The older clearing stays** (`Forests`: a settlement with full farmland has woodcutters clear a forest tile). It runs all year
    with no surplus rule, still takes 1,000 worker-days, and gives no land slots: a plot there is still started by the rules above. It
    no longer burns the wood: all of it goes to the store. To drop it, remove the clearing block in `Forests.Month`.
118. **A new settlement's wooded neighbours are no longer cleared for free** (`ClearAround` is gone), so a band in woodland may start
    with forage camps only.
119. **The yearly allowance builds up month by month** from the food workers there at the time (`LandPlanner.ClearingRate`), is spent a
    slot at a time, and is saved up to a year's worth or 3 slots, whichever is more, or a small band could never start a plot.
120. **Several plots may start in a month** (changes 109): the settlement's wanted land is a ranked list, started until the food it is
    short of is covered, within the allowance and L1's limit on buildings under way.
121. **Land is started and worked on only in autumn and winter.** In spring and summer its builders are stood down and go to houses.
    Surplus means 6 of the last 12 months at 1.1 times the need and the store over half full.
122. **First harvest:** a finished field has `ReadyYear` = the next year; its new slots give nothing until that autumn, half for twelve
    months, then all. (The plan's design says nothing before `ReadyYear` and half the first year; its test says nothing until autumn.
    This meets both.) Nobody is put on a slot that gives nothing, it doesn't count as neglected, and a tile takes no new field while
    one is still coming in. Founders' plots, camps and pasture have no wait.
123. **L2 was built without testing**, on the owner's instruction. `sim/Tests/state_fields.txt` was edited by hand. What is left to
    check is in `HANDOFF.md`, "Land checks to do".

## Real world, package D1: drawing built land (2026-12-17)

124. **One slot, one small hex, in a place of its own.** A level 3 hex's seven small hexes have a fixed order (dry, gentle ground
    without a deposit first, and among equals what a settlement would fill last). Field slots own places 1-3, pasture 4-5 and camps
    6-7, so building one kind never moves another. A slot beyond its kind's places, or one the settlement has built over, takes
    whatever is free, and may move when the owner of that place builds. Slots past the seven aren't drawn. To change: `FolkMap.Homes`.
125. **The picture reads every tile's sites** (`LandStocks`), worked or not, so abandoned land stays on the map. A field is drawn by
    what the hex's owner knows (a gatherers' camp before agriculture); unowned fields are drawn as farms. Logging, mines, quarries and
    fishing have no sites until L7, so they still follow the workers and take what built land leaves.
126. **A slot a site has lost is drawn as a ruin** (`Peak` above `Capacity`). This is the one new state the sim already produces
    (L1's decay, decision 111). It stays until the slot is built again; L5 decides how long it should. To drop it: `LiveSim.SlotStates`.
127. **A new field with no crop yet is drawn ploughed and sown** (`Maturity` 0). Land under construction (`Raising`) isn't drawn:
    the picture comes from built sites only.
128. **The folk texture has a fourth part:** 3 bits of state for each small hex and 2 bits of soil band for the hex's fields. The band
    is written as 0 (not told) until L3 wears the soil. Fallow is drawn for fields only.
129. **D1 was built without testing**, on the owner's instruction: both solutions build and the game starts without a shader error.
    No history was run, so the new picture has not been seen. What is left is in `HANDOFF.md`, "Land checks to do".

## Real world, package L3: soil and fallow (2026-12-17)

The rules are in `sim/Races/Settlements/Tilth.cs`.

130. **A tile's soil starts at, and can recover to, the terrain's fertility for the race that first works it** (at most 1, without the
    planet's farm yield scale), kept in `TileStock.SoilFull`. The yield factor `0.4 + 0.6 * Soil` comes on top of the fertility already
    in a job's yield, as the plan says, so poor land is now poorer still (a hill at 0.85 gives 0.91 of what it did).
131. **Wear is charged per worked slot**, as the plan words it, from the tile's one soil figure: a tile with six worked slots loses six
    times what a one-slot plot does. Slot-days are counted all year and charged in autumn. Gardens wear like fields. To change:
    `Tilth.Wear`, or divide by the site's capacity in `Tilth.Cropped`.
132. **With crop rotation each resting slot gives back 0.04.** Read as "only a tile not cropped at all recovers", a rotating tile would
    never recover and every one would wear out. A field with no crop in the year recovers 0.04 (long fallow included).
133. **Long fallow closes the whole field, unbuilt slots too**, after 2 cropped years (a part year counts, so a founding plot sown in
    year 0 rests in year 2), for at least a year and until the soil is above 0.8, or back to full on land that can't hold 0.8. A
    settlement therefore expands to other tiles instead of building more on a resting one. Hunger doesn't reopen it.
134. **Rotation is settled at the new year.** The turn moves on through the slots; parts of a slot add up, so a one-slot plot rests every
    other year (every third with selective breeding, 0.33). A race that learns rotation brings its fallow fields back at the next new year.
135. **Dung is added to any recovery** (+0.03) where a pasture stands on the tile or beside it, whoever owns it, until L4 has herds.
136. **Decay ignores resting slots.** A site needs hands only for the slots not resting; a field resting whole keeps its idle count
    frozen; a resting top slot is never removed.
137. **The picture:** soil bands are the share of the tile's own full soil left (rich 0.85 or more, middling 0.6 or more, else tired).
    A resting garden of a race that doesn't farm yet is drawn as a fallow field, not as the gatherers' camp its standing slots look
    like; that needed one line each in `works.gdshaderinc` and `hex_map.gdshader`.
138. **L3 was built without testing**, on the owner's instruction. `sim/Tests/state_fields.txt` was edited by hand. The realism figures
    don't report fallow share or exhausted tiles yet. What is left is in `HANDOFF.md`, "Land checks to do".

## Real world, package L4: herds as animals

139. **A herd is on the pasture site** (`Herd`: count, species, grown share, the part of a birth owed). Species: cattle (wild cattle,
    buffalo, camels), sheep and goats (with guanacos and reindeer), pigs (boar), horses (with asses, only with `horseback_riding`).
    Where the animals aren't known (square maps) game is tamed as sheep. One species a pasture.
140. **Taming** takes one young animal a month from the pasture tile's own game while the herd is under half full, needs
    `animal_taming`, and costs the game its meat (cattle 100, sheep 25, pigs 35, horses 80). The last wild ones (under
    `Land.GoneShare`) are left.
141. **Trade and gift:** a pasture under a quarter full is stocked from the nearest herd with more than half its room (and more
    than 8): free within a race, bought at 6 / 2 / 2 / 10 wealth a head from a race in reach of its merchants. Within 30 tiles;
    it arrives at once. These purchases aren't in the market's yearly spent and earned figures.
142. **Room** is 8 animals a slot. Surplus is driven to the settlement's other pastures with room, else butchered: meat to the
    store (as above) and hides (cattle 4, horses 3, others 1).
143. **The year:** born in spring at 10% (cattle, horses), 20% (sheep), 25% (pigs), a fifth more with `selective_breeding`;
    murrain in summer (3% a year, 30-50% lost; above 6 a slot twice as likely and 10% more); at the start of winter a
    settlement with under 90 days of food loses 15% of each herd, 40% if the harvest was poor. A herd on land nobody works
    loses 40% a year.
144. **A herder's yield** is the old slot yield times the animals on the slot out of 8, times 0.5 to 1 by the grown share. Under 2
    animals a slot is no work. All three pasture slots are herding jobs now (0.3, rough land 0.35, `husbandry`); there were 2 on
    flat land, and the third needed selective breeding.
145. **New pasture is wanted** only where it will have animals: an empty tile with game to tame or a herd to spare, or a herd
    within 4 of its room. A pasture with animals is never lost to neglect. Founders get a pasture plot only if it can be stocked.
146. **Hides and wool** from herders come off the animals on their slot (wool from sheep and goats only). Hunters' hides are still
    "from nothing: hunters". The ledger counts `livestock`.
147. **Dung** (135) is now 0.03 times the animals on the tile and beside it out of 8, at most 1.
148. **Picture:** B of the settlements' part of the folk texture holds the herd's animal and 0-5 beasts a small hex by how full
    its slots are. This package changed `works.gdshaderinc` too, though L4 was a simulation package, as the brief asked for it.
149. **L4 was built without tests or histories**, on the owner's instruction. `state_fields.txt` was edited by hand.
    `realism.ps1` doesn't report herd growth, herders' food share or the worst winter yet.

150. **Each slot has its own neglect count** (`Site.NeglectMonths`; the plan's `NeglectYears`, kept in months as staffing is read
    monthly). One count a site couldn't give "states of a site, per slot". A worked slot starts again at 0. A resting slot, and a
    crop still coming in, keep their count. It replaces `IdleMonths` and the 36-month decay (108, 111).
151. **The states** (`Sites.StateOf`): neglected after 12 months unworked (so the picture doesn't flicker when people change jobs
    with the season), still standing and free to take up; scrub after 5 years and young forest after 20, both lost from
    `Capacity`; wild after 40 (the plan gave no figure: about the time wood takes to regrow). Slots are lost and go wild from the
    top, so one can wait under a worked or younger slot above it. `Peak` falls as slots go wild. Change the numbers in `Sites.cs`.
152. **Decay is one world-wide monthly pass** (`Sites.Month`, after `Herds.Month`), not each race's, so land of extinct races ages
    too. Land no living race works ignores resting, and a site being raised there is dropped.
153. **Camps and pastures.** A pasture without a herd shows neglected at once; one with a herd a living race works is kept up,
    however few herd it (145 stays). A pasture nobody works ages even with strays on it, and animals over its room die
    ("died without pasture"). A camp is hunted out when its tile has been hunted and a catch isn't worth the walk: neglected at
    once, scrub in 1 year, young forest in about 3, wild in about 5 and a half (its count runs 5 then 8 times as fast, so
    game coming back never turns young forest into scrub).
154. **Bringing back** costs 40% (scrub) or 80% (young forest) of new, in wood and labour, averaged over the slots the building
    raises, and counts that much against the year's clearing allowance. Young forest on a field that was woodland takes the
    woodland labour factor on top of the 80%. Neglected land costs nothing: someone just takes the job.
155. **Preferring our own land:** at the same yield the planner takes land let go before new land, and it needn't join up with
    standing plots (117), as it was ours.
156. **Back to woodland:** when a site goes wild on a tile cleared from woodland and nothing else is built or being built there,
    the forest is Kept again, the map's trees return, the wood regrows from nothing and the working race's jobs are described
    afresh. A forest is not cleared for fields again (`Forests.Spare`) until it holds 20% of its wood. A tile cleared but never
    built on stays cleared.
157. **The picture** needed no shader change: D1's Neglected, Scrub and YoungForest states are now given. Ruin is no longer used
    (replaces 126).
158. **L5 was built without tests, histories or pictures**, on the owner's instruction. `state_fields.txt` was edited by hand.
159. **L6, where the shocks live:** `sim/Races/Settlements/Shocks.cs`, one world-wide monthly pass after `Sites.Month`. Regions and
    the log are a `ShockState` on `RaceDataHolder` (each race holds a reference), so there is no new static or subscription and
    saving needs nothing in `SimState.cs` or `PlanetHistory.Begin`.
160. **Drought** replaces the 10% poor-year coin flip and the race-wide drought and blight. Each new year a settlement not already
    under one starts one with a chance by its land's wetness (12% under 50, 8% under 90, 5% under 140, else 3%), **divided by
    the settlements within 8 steps** so crowded country has no more of them. It covers 8 steps, lasts a year (30%: 2 or 3) and
    takes 35-60%. `poorHarvest` technology lowers both the chance and the loss, by half as much as its figure. Each race keeps
    its ordinary weather roll of 0.8-1.2. Herds lose half as much as fields, as before; a herd's winter is hard when weather
    times drought is under 0.75.
161. **Blight** starts like drought (2% a year, 6 steps, 1 or 2 years) at a settlement with fields and takes one crop, the one on
    a field picked there. Fields growing it give 50% less, or 25% less for a race with `crop_rotation`. The crop comes from the
    tile's warmth and rain (`Crops.Of`, now shared with the picture), so `Block` carries `temperature` and `rain`; a map with no
    climate grows wheat.
162. **Floods:** the wet season is spring (the sim has no other). A river tile with standing fields floods with 3% a year per
    river size (a square map's rivers count as size 1). 1 or 2 slots go neglected and **can't be worked for 6 months**
    (`Site.Spoiled`); without that the same farmer would take them straight back. The tile gets +0.1 soil, up to 1.
163. **Raids are a hook only:** the sim has contact but no war or hostility. `Shocks.Hostile` answers false and `Shocks.Raid` is
    empty, with what belongs there written above it. Nothing about walls or burnt fields is built.
164. **Plague:** each month an outbreak has killed, standing slots of its town that nobody works (not resting or ripening, no
    herd) are marked neglected at once. It takes no extra lives and lowers no capacity; L5's decay does the rest.
165. **Famine:** a settlement is hungry in a year if 15% of a day's need went unmet at any monthly check. After 2 such years
    running, and each further one, a quarter of its households (at least one, picked by dice) move to the best fed of the
    race's settlements that wasn't hungry that year. With none such, or one settlement only, they stay. `Settlements.Migrate`
    no longer sends anyone to a place in that state. The move itself is `Migration.Move`, used by both.
166. **Booking:** `WorldLedger.Tallies` counts events, settlements hit, slots, families and people. Food drought and blight
    took is booked as grown and then lost, so the food books still balance. The history report has a SHOCKS table.
167. **Events:** `ShockState.Log` (last 2000) is read by `Chronicle` and the timeline. A drought or blight gives one event a race,
    a flood one a settlement a spring, a plague's idle land one an outbreak. `Flood`, `Exodus` and `Raid` are new event kinds
    under Hunger.
168. **L6 was built without tests, histories or pictures**, on the owner's instruction. `state_fields.txt` was edited by hand.
    `FoodTests.Droughts_and_blights_come_and_technology_softens_them` was removed, as what it tested is gone.

## Real world, package L7: other land uses

169. **The new land is six kinds of `Site`** (fishing, logging, mine, quarry, orchard, racks) with a building each in
    `buildings.json`. Costs (wood, labour): fishing camp 20, 100; logging camp 20, 80; mine shaft 150, 400; quarry none, 300;
    orchard 30, 200; drying racks 30, 60. The quarry's "stone, labour" is read as labour only: stone isn't a building material.
170. **The first place needs nothing built.** Each forest, ore, rare stone and water tile has one job by hand (wood at 0.6 of the
    old yield, ore and stone at 0.5, fish as before), so a young settlement can always get its first wood and miners can still
    learn mining. Camps, shafts and quarries add the places at full yield. Shore fishing from land needs the camp. A hungry
    settlement fishes without one, as it forages. To change: `JobManager.WoodSlots`, `OreSlots`, `StoneSlots`.
171. **Ore and rare stone come only out of the seam**, and a worked-out one is left, its mine or quarry neglected at once. The
    seams are ten times what they were (`Land.OrePerPoint` 1000, `StonePerPoint` 500), or they would be empty in a few years.
172. **Depth:** each shaft slot costs half a plain one more than the slot before (`Sites.DeepShaft`), in wood and labour; four
    shafts to a tile per ore.
173. **Orchards** are planted only from a surplus, one per 40 people, out of the year's clearing allowance, and bear from the
    autumn six years on. They don't count as open farmland for founding or forest clearing.
174. **Logging camps, mines and quarries are wanted** when the settlement is short of the material and the new place would yield
    1.25 times the best free one; one at a time, no surplus needed, in autumn and winter like all land. Their builders don't
    have the food builders' priority; logging camps come before houses, mines and quarries after.
175. **Drying racks** add 0.02 years of storage each, five at most to a settlement. They count as tended while anyone works
    their tile.
176. **Floods** also wash out one place of a fishing camp on a river tile. Clearing a forest removes its logging camp.
177. **The picture** reads logging, mines, quarries and fishing from the sites. (What it left out is drawn since 179.)
178. **L7 was built without tests, histories or pictures**, on the owner's instruction. `state_fields.txt` was edited by hand.
179. **Every land use is drawn.** A use now takes four bits: the low three where they were, the fourth in the alpha of the folk
    texture's uses part (bit k for child k), for Orchard (8) and Racks (9). The shader reads it with `use_at`; change it with
    `FolkMap`.
180. **Shapes:** an orchard is the scenery's own trees in the seven fixed places (small until they bear, fruit specks after), so
    no new solids; drying racks are a camp's rack, four to a small hex; an unkept logging camp is a greyed stack and stumps, an
    unkept fishing camp a swamped boat and bare posts, on land with the weeds, bushes or young trees of its state. Water stays
    water under an abandoned fishing camp.
181. **Every kind gets its first slot before any gets a second** (`FolkMap.Deal`), so each shows while the hex has a free small
    hex. Fields, pasture and camps keep their places; the others take the ground that suits them, and may move as more is built.
182. **Founding plots are laid when the band arrives** (changes 107's timing). Races arrive in years 7 to 50, but their plots were laid
    at world setup, went unworked, and were scrub by the time anyone came (L5). `JobManager.CreateJobsAround` now lays them only for a
    race that has arrived, and `SpawnInitialCharacters` calls `FoundSpawnLand`. To change: those two.
183. **The land checks changed no balance numbers.** The quick tests set up the state they ask about and call the monthly rules
    themselves (`sim/Tests/LandFixture.cs`). The same-seed shock test compares years, kinds and places, not text, as town names come
    from a count kept for the whole process. The slow growth seen in the one-seed run (1,528 people at year 150) is left for the owner,
    as L2's acceptance says; so is the one late extinction (Xylara, year 141).
184. **Land growth loosened, on the owner's word** (changes 119's numbers and 183). Measured on seed 1, 150 years, one change at a
    time: births were not the first limit (every woman at the full birth rate gave 1,701 people against 1,528, with twelve times the
    hunger deaths); settlements short of food had no free land to work. Now: a surplus is 3 months of the last 12 at 1.1 times need
    (was 6) with a quarter-full store (was half) (`LandPlanner`); a food worker opens 0.30 slots a year with stone tools, 0.45 with
    agriculture, 0.75 with the plough, 0.90 with iron, 0.15 more with the wheel (three times what it was, `ClearingRate`); and a full
    store no longer lowers the food target to today's need, farmers keep 1.25 (`JobManager.FoodSurplusTarget`; `FullStoreShare` is
    gone). Seed 1 at year 150: 4,392 people, 25 settlements, none extinct, median settlement growth 1.8% a year. The costs of land,
    the seasons, the first harvest and the hunger rule are as they were. To change: those constants.
185. **Wood felled for fields that nobody can use is burnt** (changes 117). Clearing sends every felled load to the store, and a
    settlement with all its built fields worked clears all the time, so stores reached 6 million. While it is clearing, a settlement
    now keeps twice what it wants (`Forests.WoodKept`) and the rest is burnt on the spot, booked as "burnt clearing land".
186. **Left as it was:** `Forests.LandFull` still counts only built fields, so forest is felled while open ground is unploughed.
    Stopping that gave more people but four extinctions against one on seed 1.
187. **Capacity is the smallest of food, water and fuel** (package S1; the plan's formula line shows a sum, its text and the
    task say the smallest). Never under 30 (`Settlements.MinCapacity`): a band just arrived or a camp just founded has brought
    in nothing and would otherwise be crowded without end. To change: `Settlements.Capacity`.
188. **Food support is averaged over a year** of monthly samples of `TownFood.BaseFoodProductionRate` and of caravan food, so
    a month with builders or scouts away doesn't swing it. It counts food brought in, not what unworked land could give.
    Fuel is the regrowth of the standing forests on the settlement's worked tiles (`JobManager.Regrowth`); wood bought at
    market doesn't count until S4.
189. **A settlement digs as many wells as water needs** (the formula counts wells, and only one civic building of a kind was
    ever built): another once it is above 85 % of its water support and water is what binds (`Settlements.WantsWell`).
190. **Names.** Each name needs those below it, so it only rises with people and functions. A market is a marketplace or
    trading post; a defensive work a palisade, stone or warded walls or a castle; a trading harbour a harbour (the market is
    already asked); a road hub 3 road sides at the settlement's tile. A shrinking place is told of only below 80 % of the
    name's people (`Town.ToldLevel`, used by the log and events only). Civic `minTier` still reads the name until S3, so
    stone walls and bathhouses now wait for a town with a market.
191. **The explored ring grows with people** (5, 6 from 100, 7 from 500, 8 from 2,000) instead of with tiers, and a second
    scouting party goes with 500 people in one place instead of a city.
192. **Founding by pressure replaces the crowding reason only** (85 % of capacity for 36 months in a row, counted afresh
    once settlers go). Founding for ore, wood, rare stones and full farmland is as it was; S5 ties them together. No new
    migration line for the removed `LowSinceYear` and `TownLevel`: old saves are not read (plan section 1).
193. **What "a first field feeds 1.3 people" is measured on** (package S2): flat ground two steps from the settlement, where a
    worker has 3 of 7 stamina left and no farming technology. Nearer land gives 2.2, three steps out 0.4. The later slots and
    the orchards keep their old proportions to the first (0.93, 0.65 ...). Fields and orchards now carry fractions
    (`Job.FieldYield`), added up by settlement each day and then rounded, as whole numbers can't hold 1.3. To change:
    `JobManager.FirstFieldFeeds`.
194. **Technology steps** are `foodYield` in `technologies.json`, and fields now take them in full (`FoodBonus` still damps
    herds, game and fish): with Foraging Lore and Plant Lore 1.4, agriculture 1.5, plough 1.8, iron working 1.9, crop
    rotation 2.2, mills and their miller 2.3. `foodYield` was removed from irrigation, husbandry, calendar, tree planting,
    feudalism and selective breeding (their other effects stay), and Fishing's became `fishYield`. Baskets still add 0.02.
195. **The surplus rule** (`Specialists`): a settlement feeds floor(food support - people) specialists, food support being the
    year's food a day brought in and bought; none if its year fell short (`FoodOutlook` under 1). Crafts and services (the
    guard is the soldier) take what its builders leave, highest priority first; jobs above that go at once, and workshops
    are wanted only for posts that can be fed. `ProfessionManager` opens no jobs, so it is unchanged. Scouts, porters,
    woodcutters and miners are not counted as specialists.
196. **Hunger takes specialists first:** while the food brought in is under the day's need, `BalanceFoodWorkers` moves crafts
    and services, then builders, before woodcutters and miners, and all of them only if there is food work to take.
197. **A young settlement can still build:** the race always has its 3 base builders, whatever the surplus, and only builder
    jobs beyond them need feeding. A deficit never takes the last 2 builders off their sites (`BuilderWorkforce.KeptBuilders`).
    The settlers raising a new settlement are not capped. Builders are race-wide, so they are not guaranteed to each place.
198. **Left as they were:** wild food, fish, herd, wood and ore yields, and the land rules of 184 (a surplus year before new
    land, none while hungry). S2's yields work against 184: farmers will seldom bring in 1.1 times need, so little new land
    will be started. A hunter near game now brings in far more than a farmer.
199. **What has a need rule** (package S3; `Settlements/Needs.cs`, `Needs.Rules`). The plan's table mixes civic buildings and
    workplaces; both are built from need, and a table workplace also gets no further room unless its need holds. Other workshops
    are still built when their trade wants room. A need is `INeed.Score` of 1 or more. To change: one class each.
200. **Civic buildings outside the table** had only the tier as a gate, so each got a rule: stone and warded walls with the
    other walls; spirit shrine, stone circle and oracle on five years of surplus; bathhouse on disease above the race's
    median ("sanitation later"); meeting hall at 30 people; great library like a school, with 100 who don't farm.
201. **Market**: caravan prices, and goods sold to other races at their base price, at both ends; a year's average of 10 wealth
    a month or more, 24 months running. A marketplace and a trading post are one need: the second of the two is built only
    when the merchants want more room.
202. **Granary**: the fewest days of food in store each autumn, under 90 two autumns running. A store's base size is 90 days,
    so most places without racks or pots will want one once granaries are known.
203. **Well**: the first where no river or lake is on or beside the tile (the sea doesn't count) or the dead of disease a head
    over three years are above the race's median (at least 3 dead, places of 10 or more, two or more of them). Further wells
    only where water binds (189).
204. **Defence**: a raid in the last 10 years (`Needs.Raided`), or a race in contact that `Shocks.Hostile` calls hostile with a
    settlement within 20 steps. **Both are still never true**: `Shocks.Raid` does nothing and `Hostile` says no, so no
    palisade, watch post, stone or warded walls or castle is built until the war stage. A settlement can then be no more than
    a Town by name (190), and the guard has only barracks.
205. **Faith**: the year's food brought in more than a fifth over what was eaten, 60 months running, and posts of the
    building's trade with no room (shaman, official, monk). Posts are counted after the surplus limit of 195.
206. **Landing and harbour**: beside water, with 5 people fed by fishing or 3 wealth a month carried by boat (year's
    averages). **Mill**: fields feeding 60 people (year's average). **School, scriptorium, courthouse**: the race writes, and
    10 or more, a quarter of those at work, are not on food.
207. **Lag**: `Town.Needs.Records` keeps, for each building, the day the need first arose (whether or not the technology was
    known yet) and the day the first one was finished.
208. **Carrying** (package S4; `Settlements/Transport.cs`). A porter's food load arrives as `1 / (1 + tiles * 0.05 / power)` of
    what was sent: half at 20 tiles on foot. Powers are the plan's (porter 1, pack animal 2, cart 3 or 5, river boat 15, ship
    25). Food is no longer charged a carrying price as well: the buyer values a load by the share that will arrive. Other
    goods pay `price * bulk * tiles / (15 * power)` (15: a porter's old range; trail and road ranges are gone). The carriers'
    road rations still come from their home store as before. Loads per porter are unchanged (`Founding.Load`), as are supply
    runs to founding sites and households moving, which are not imports.
209. **Which mode.** Pack animal: `animal_taming` and a carrying animal (as porters' loads). Cart: `the_wheel`, same race, and
    a road joining the two, measured in steps along it; 5 with `roads`, else 3. River boat: `rafts`, and a river or lake on or
    beside both that joins them. Ship: `sailing`, and the same sea beside both (no dock needed: a harbour's need comes from
    boat trade). The one with the least tiles over power is used. `Waterways` caches joined water from the terrain alone; it
    is only compared, so `SimState` doesn't carry it.
210. **Town strain** is "urban": places of 120 people or more (the Town line, with or without a market), since fed villages
    also sit near 80 % full. Strain is (people / capacity - 0.6) / 0.4, up to 1.5; at 1 births halve and everyday illness
    doubles (births never below a quarter). The `wells` and `sanitation` technologies each halve it. The S1 penalties above
    capacity stay on top. To change: `Settlements.UrbanStrain`, `StrainBirths`, `StrainIllness`.
211. **Arrivals** (`Settlements.DrawIn`, moved with the shocks' `Migration.Move`): the town with the fullest purse a head that
    has room, spare work and no famine takes up to 0.4 % of its people a month, one household a village, from villages of
    30 to 120 with emptier purses, nearest first. Only into spare work, so `Migrate` doesn't send them straight back.
212. **Fuel.** Regrowth is weighted by the haul from where it stands (by the best land carrier the race has). Wood bought and
    delivered in the last year adds to fuel support. What the forests don't give (people x 1 wood a year) is wanted at market,
    and a twelfth of it is burnt from the store each month, never the wood owed to building sites.
213. **Roads for trade** (`RoadNeed`, `Roads.Busy`): a pair of settlements averaging 20 loads a month (bulk) for 12 months,
    with `the_wheel` (without carts a road changes nothing), gets a road if none joins them or it is over 1.25 times the
    straight steps. It costs nothing, like the other roads. `Town.Linked` now says whether a settlement is really on the
    network, and new trails join only such ones.

## Package S5, decline, capitals, founding by pressure (branch `real-s5-life-cycle`; built, nothing tested)

214. **When a settlement is failing** (`LifeCycle`): after its first 2 years, while 15 % or more of its food need is unmet,
    or it holds over 1.2 times its capacity, or it once had fuel enough and now has under half. Treeless places that never
    had fuel aren't counted. After 12 months running, 5 % of its households a month (the smallest first) go to the nearest
    settlement that isn't failing and has room. Nobody moves into a failing place. Famine, plague and the exodus are as
    before. The drop timers the plan names went in S1; there are none left.
215. **Remnants.** A place at least 5 years old with 10 people or fewer moves in whole with the nearest bigger settlement,
    whether or not it has room. The capital only does so if it is failing.
216. **Abandonment:** 12 months with nobody (5 years for a new camp nobody came to), never the capital or the race's last
    settlement, and not while carriers are still on the road to or from it. Store and purse go to the capital; goods on the
    workshops' shelves are lost ("left in a ruin"); building sites are dropped; its land and jobs are given up, and what
    another settlement can reach is taken up from there. The rest goes wild by L5's states. It stays in
    `BuildingManager.Ruins`, off the map, and a later camp may be founded on or beside it.
217. **Ruin by material:** huts 10 years (no materials, or a house without stone of at most 600 labour), other timber 25,
    anything with stone (ore) 100, walls and castles 150. It counts for every empty house anywhere, and for other
    buildings only where nobody lives. Moving back in starts the count again.
218. **The capital** (`Capitals`, `race.Capital`): score = share of the race's wealth + share of its surplus food. Reviewed
    each new year; it moves when another scores over 1.25 times the capital and the capital has held 5 years, or at once if
    the capital stands empty. No ruler or tribute (section 10 has no answer asking for them). Households with no settlement
    of their own stay with the old capital.
219. **`StartingTown` keeps:** the founders' homes, land and store, the arrival event, the founding sites list
    (`BuildingManager.Foundings`, worked daily whether or not anyone lives there) and "no founding yet". Everything that
    meant "the capital" reads `race.Capital`; race totals read every settlement.
220. **Founding for trade** ("trade"): the race has a market, 2 or more settlements and 20 wealth a month of trade, and no
    post was founded for 30 years. The site is on a river or the shore, nearer its settlements the better, and needs half
    a farming camp's land.
221. **A clan splitting** ("split"): a settlement of 150 people or more that hasn't lost a clan (or been founded) for 40
    years. Clans aren't modelled: the camp fills by the usual moves. It comes last, after pressure, materials, land and
    trade.
222. **No founding by a race under 40 people** (seen: a band of 21 split in two and died of old age).
223. **Water and fuel floor kept.** Water never falls below 60, so only food can empty a place entirely; fuel loss drives
    people out as in 214.

## Package D2, draw settlements by what they have (branch `real-d2-settlement-picture`; built, nothing tested or looked at)

224. **What is drawn from what** (`LiveSim.Landmarks`): a trading post counts as a market; warded walls are their own wall
    state (stone with blue ward stones); "harbour" is two pictures, the landing's one jetty and the harbour's quay; walls
    being raised show on every second open side (footing, scaffold, stacked material), over the old wall where there is one.
    Stone walls and palisade under construction look alike unless an older wall says it is stone's turn.
225. **Declining** is what `LifeCycle.Failing` says, or a place that had people and now has none. Its share of ruins is its
    empty and fallen houses over all it had, held between 2/7 and 6/7. Free houses in a sound town are not ruins, and a
    recovered town shows none, though the sim still counts what once fell.
226. **Abandoned** places (`BuildingManager.Ruins`) are drawn as long as the sim keeps them: houses still standing as
    roofless shells, fallen ones (`RuinedHouses`) as rubble, other buildings the sim still has as broken, roofless and
    weathered ones. The fallen kinds of `RuinedWorks` aren't known, so nothing marks where they stood.
227. **A ruin is nobody's:** it goes in `SimSnapshot.Ruins`, not `Towns`, so it has no claim, name on the map, marker colour,
    capital flag or place in the counts. In the folk texture it has no owner and no size in the first part. Its size is read
    off the houses it had (under 6 a camp, 28 a village, 110 a town, 450 a city). A live settlement on the hex hides it;
    of two ruins on one hex the later race's, or the later one, shows.
228. **Texture** (`FolkMap`): settlements' part R bit 7 walls being raised, G granary and well in bits 6-7, A ruins in
    sevenths and an abandoned place's size; the state part's A is the landing or harbour (small hex, side, which).
229. **The waterside** is a dry small hex of the settlement beside water, or else by a river, or else another of its level 3
    hex, which then belongs to the settlement in the picture. No wall is drawn on the side facing the water. A harbour whose
    level 3 hex has no water or river in or beside any small hex draws nothing (the sim allows water a tile away).
230. **Two small changes to what was there:** the market's middle is a market cross, since wells have their own picture, and
    landmarks sharing a small hex stand 60 degrees apart. Other civic buildings (shrines, stone circle, halls, school,
    barracks, watch post and so on) still have no picture.

## Town checks: the quick tests (branch `real-town-checks`)

231. **The surplus is measured before anyone is staffed** (`RaceManager.OnMonthIncremented`): `Settlements.Measure` now runs
    before `housing.Update`. Builders were staffed by last month's surplus, so there could be more builder jobs than the race
    was allowed. To change: the order there.
232. **A homeless family builds what can be had** (`HousingPlanner.HouseNow`). Wood "coming in" meant only that a woodcutting
    job existed, so a hungry camp with all its people after food started a timber house nobody would cut wood for, and it held
    up the queue. A house for the homeless now needs its materials in the store, or someone at work gathering them; else it
    is a mud hut. An unstarted house waiting for materials in such a place is swapped the same way. To change: `HouseNow`.
233. **Tests brought up to the new rules, not loosened:** `ResourceNeedsTests` makes its race 40 people (222), looks for the
    founding in `BuildingManager.Foundings` (219) and lets the survey come home first.
234. **No yield or birth rule changed after seed 1.** The towns packages end above the 4,392 people of 184-186 (6,655), so S2's
    yields stay. One small desert band still dies out, late (Zephyra, year 148): its cause is in "Town checks to do", one seed
    swings that much (Serrulia died in one run and reached 846 in the next), and the five seeds should decide.
235. **The acceptance figures get their own files** (written, not yet run over five seeds): `RealismRecorder` also writes
    `realism-race.csv`, `realism-world.csv` and `realism-end.csv`, and adds river, coast, road and capital to
    `realism-towns.csv`; `sim/reference/realism_extra.py` tables them. It reads only, which is still to be proved: seed 1 must
    end on 6,655 people, as before the change. To change: the recorder.
236. **A camp no longer goes neglected after one unworked month** (the owner saw camps come and go every month). Hunters left
    ground just under the worth-hunting line and returned when it recovered, and a hunted-out camp was drawn without tents after
    one month: from a save of seed 1, 122 camps changed 6 times or more in 5 years. A camp now shows as neglected at a count of 30
    (6 months hunted out, 2.5 years otherwise). Only the picture changes: histories are the same. To change:
    `Sites.CampNeglectedAfter`.
237. **A field looks like one kind of tile through its states** (the owner: a change of farm state looked like a change of
    tile). Working, sown, resting and neglected fields all keep the same strips and hedge; only colour, weeds and how whole the
    hedge is change. A neglected field keeps its farmhouse and shows no fence. Broken fences are now only a pasture's: a
    neglected camp, mine or quarry shows weeds. Scrub and young forest are as before, the field being lost by then. Drawing only.
238. **The straight cuts across the land were the shader's arithmetic** (the owner: hexes didn't meet, off by 20 or so). It
    took `% 7` of numbers that can be below zero, which Vulkan leaves undefined, so since the change to Vulkan some hexes were
    numbered wrongly in the tiled copies of the map. The world itself was right. The remainder is now taken of a number kept
    above zero (`residue_of`). Never use `%` on a number that can be negative in a shader.

### 239. Roads on level 4
- Level 4 draws the road of the level 3 hex under each pixel, at the same place and width as on level 3 (replaces "no roads" on level 4 in stage 4). Small lakes in its way are bridged; trees and loose rocks keep off it.
- Cost: about 25 % more time a frame on level 4 (two spots, hidden window, 4 looks a pixel: 121 to 152 ms, about 129-148 to 172 ms). Not yet reduced.

### 240. Roads and bridges cost work, and take the cheapest way
- A road is a project (`Roads.Plan`, `RoadProject`), laid step by step by builders the building sites leave over (the first project always has one; up to 4 each). Each step shows on the map as it is finished.
- A step costs 1 on open level ground; swamp 3, mountain or snow 2, forest +2, existing road 0.4; a climb of c hundred metres adds c + c*c/3. A river is paid only where the road crosses it: 3, 6 or 12 by size (a stream 0.5), and a bridge takes 60, 120 or 240 wood from the store of the settlement that began the road.
- A unit of cost is 300 builder stamina-days. A new settlement's road goes to whichever of the 6 nearest is cheapest, not nearest. All these numbers are first guesses.
- Heights come from the planet (`GameManager.heights`) and aren't saved. Older saves keep their roads (`roadWorks` is added on load).

### 241. Trips have routes, footpaths wear in, towns build roads to sites that pay
- Each worked hex has its easiest route from its town (`sim/Races/Settlements/Tracks.cs`), measured monthly. Its length in open flat hexes sets the day's walk: a climb or drop over 200 m adds (m - 200)/800, swamp, mountain or snow 0.25, forest 0.1, crossing a river 0.25, 0.5 or 1. A road step counts 0.6, a footpath 0.8.
- A link walked by 2 or more in a month wears by one (else loses one), and is a footpath from 3 (at most 8).
- A town that knows trails builds a road to one of its 3 most valuable worked hexes if what the road's users gain pays for the labour within 2 years (a load of food 1, wood 1, ore 4, rare stone 12). One at a time a town. The numbers are first guesses.
- Seed 1, 100 years: 1,339 people and no race lost (1,301 before). With heavier trip penalties it was 670 and 2 lost.

### 242. Roads shun slopes and can't take a steep step
- A climb or drop of c hundred metres now costs c + 2c² in choosing the way (100 m: 3; 200 m: 10); builders' work counts at most 8 of it.
- No new road step climbs or drops more than 200 m; 300 with `masonry`, 400 with `roads`, 600 with `trade_routes`. A town with no way is tried again once a year. Roads already laid stay. Footpaths are not limited.
- On a planet (seed 42) half of neighbouring land hexes differ by under 51 m, a quarter by over 159 m, a tenth by over 386 m.

## Roads on the small hexes (2026-12-20)

243. Roads on a planet are planned and laid on the level 4 hexes (the owner's choice over planning on level 3 and refining). Level
     3 links are read off the line, so travel, trade and walking are unchanged in kind.
244. A small step costs a third of a tile's. A slope costs the same over three small steps as over one tile step; the climb limit
     for a small step is half the tile's, as the small hexes are bumpier.
245. Turning costs 0.03 (60 degrees) or 0.4 (120), and turning back isn't done. A road never runs along a river, only across it.
     A small lake inside a tile of land is crossed by a causeway. The search is bounded by distance.
246. Every level draws the one level 4 line; a hex with two ways is one curve from side to side.
247. Footpaths are drawn over the small hexes by the same search (roads not counted), for the picture only; walking is unchanged.
248. An older save's roads are traced over the small hexes when it loads, along their old tiles.

## Big steps cost more (2026-12-21)

249. A road's slope cost is doubled where it grows with the square (the owner: roads still climbed high where there was a way
     about): c + 4c² a tile step, c + 12c² a small step, c in hundreds of metres. Builders' work is capped as before.
250. Walkers keep their old routes. Choosing them round big steps was tried and taken out: over seeds 1-5 it cost about
     12 % of the people at year 75 (525 against 594; the road change alone 614) and hardly changed the steep footpaths
     (steps over 200 m: 30 to 28). Footpaths are still where the steep lines are (year-100 world: road steps at most 97 m,
     footpath steps to 333 m), partly as each link is drawn through the middle small hex of its tile.

## Closer to early life (2026-12-21)

251. A footpath is drawn past whichever small hex of each tile is most level with where it goes, not always the middle one
     (`sim/Planet/Footpaths.cs`); with a road on the tile it keeps to the middle. Picture only. Year-100 world: path steps over
     200 m from 28 to 9; real cliffs stay.
252. Wild animals are caught up to 6 tiles from a pasture (on ground the race works) and driven to it, so a pasture needn't
     stand where they live. A pasture beside the settlement's fields is wanted 25 % more.
253. A field that farmers have held stays a farm in the picture whoever claims it (`Site.Farmed`); it no longer flips to a camp.
254. A landing takes 80 wood and a quarry 50. Huts and floors of reeds, earth and stone stay labour only. Road upkeep isn't done.
255. Over seeds 1-5, 75 years: 624, 638, 502, 639, 563 people (before the day's work 622, 581, 586, 594, 588).

256. A footpath is laid over the small hexes when a link first wears in and stays on that line (it used to be worked out
     afresh, so it jumped whenever a path beside it came or went). Unwalked, it fades and is gone after 72 months.
257. A road is kept while it joins lived-in settlements or runs between tiles walked to work, else it breaks up and is gone
     after 40 years (`Ways.cs`). A year's use mends five years of neglect. Upkeep by passing feet: no labour or material.
258. A footpath beside a new road is left to fade instead of being wiped.
259. A road along a footpath is 0.7 of the work and cost, so new roads tend to follow the old ways.

260. The owner's limit: 25 m up or down from one small hex to the next, for new roads in every era (it was 100 to 300 m,
     more with technology) and for footpaths where such a way exists; else a footpath takes the gentlest of 50, 100, 200 m
     or any, and a road isn't built. Measured over 300 pairs of land tiles 5 apart: a road way for 39 % at 25 m, 70 % at
     50 m, 100 % at 100 m, and 30 % longer at 25 m.

261. Gold and silver are precious metals of their own (`Block.hasPrecious`, `GameResource.Precious`), no longer rare stone.
262. They are panned and picked by hand from the start (two places a tile); mining opens two more.
263. A town that knows mining builds a gold mine on such a tile whatever it has stored.
264. A goldworker (from stone tools on) beats them into gold ornaments, worth more than jewellery and traded.
265. Settlers and scouting parties are drawn to gold they have seen; no race sends a party out only because it has none.

266. Nobody walks up or down more than 60 m from one small hex to the next. Footpaths try 25 m, then 60 m, and no more
     (260's steeper steps are gone). Two tiles with no such way between them and the tiles beside them aren't walked
     between, and land that can't be reached from its settlement isn't worked (`Job.CutOff`).
267. Paths and roads may run along a river (they could only cross one); each step along it costs a little for the soft bank.
268. A way along a river is drawn on the bank to the left of the flow, on a strip of river stones.
     Measured with 266: five seeds at year 100 average 1,009 people (1,342 before) and 10 of 65 races die out (none before);
     seed 1 at year 150 has 4,302 (7,054). 34 % of steps between small hexes of land are over 60 m.

## Crops before herds, and a varied table (2026-12-24)

The owner saw pasture overtake farming (year 150, seeds 1-5: 578 field slots, 1,382 of pasture; herds 44 % of food, fields 4 %).
A hex of pasture gave nearly three times a hex of field, as S2 cut the fields (193) and left the herds (198).

269. **One herder tends a whole pasture**: 24 animals (`Herds.PerHerder`), 0.3 of a day's load in all, where three herders brought in
     0.3 each. Hides and wool per animal are as they were. Slots 2 and 3 of a pasture are room for animals, not work.
     `JobManager.RoughLandHerdSlots` is unused but stays: older saves name it.
270. **Grazing follows the land** (`Terrain.Grazing`): it falls half as fast as crops on poor ground, gains nothing from a river, and
     is half under trees (`WoodlandGrazing`), as pasture stood on uncleared forest at full worth while a field paid for the clearing.
271. **Land and food work are ranked by what the race's technology makes of them** (fields take it in full, the rest damped). A new
     pasture counts as three quarters full (`Herds.NewShare`, its first ten years), an added slot as a third of a load; both counted as
     full. The 25 % for a pasture beside the fields (252) now only decides between pastures, never against a field.
272. **A first field feeds 1.8** (`FirstFieldFeeds`, was 1.3), to make up for the herds. Tried 1.3, 1.5 and 1.8: people at year 150
     3,540, 3,861 and 4,259 (4,345 before). It is over the 1.2-1.5 in `REAL_WORLD_TARGETS.md`, which the owner may want to look at.
273. **Tried and dropped:** letting food workers change to better food work each month. It made no difference to who farmed.
274. **People want variety** (the owner: a demand of its own, not only hunger). Four kinds of food (`Diet`): crops, fruit and
     gathered food, fish, meat. With the store at least half full, a kind under 15 % of a settlement's food is worth up to twice its amount when
     work and land are chosen; one worker a month turns to a kind that is missed, if that is worth it at that rate; and where
     no place for it is free, its land is wanted before any other, orchards too (one lot at a time, as they take six years to bear).
     With less in store only the amount counts. Tried 0.5 and 1 (`Diet.Craving`) against none, seeds 1-5 at year 150:
     variety 0.47, 0.52, 0.54; field slots 1,180, 1,591, 1,737; pasture 862, 633, 675; people 4,055, 3,654, 3,816; races alive 55, 55, 53 of 65.
     The people figures swing by a thousand between seeds, so a small loss is likely but not certain. **First try, dropped:** only settlements that also brought in 1.25 of their need
     varied. That was 2 % of them, and the diet came out the same with the rule off (0.47 and 0.47 at year 150).
275. **A dull diet is a little less healthy**: everyday illness from 1.1 (one kind) to 0.95 (enough of all four). `TownFood.Variety`
     is saved; the inspector says "Diet: plain". Not done: buying food for the sake of variety, as stores hold one kind of food.
276. **Older saves** load, and their land is brought to the new yields (`JobManager.NewYields`, called by `SimState.Apply`).

## Herds on the fallow, crops on the good ground (2026-12-24)

The owner still saw too many pastures and asked for a balance like real life. By amount herds were right already (5.8 % of food at year 150); the
land was not: in seed 1 every pasture stood on good or best cropland, and 4 of 53 settlements had more pasture than fields. What the balance is judged by is
in `REAL_WORLD_TARGETS.md` (herds 5-15 % of food, at least 5 slots of field to one of pasture), agreed with the owner.

277. **Good ground is for the plough** (`JobManager.KeepForThePlough`): on ground of `Terrain.Arable` (0.75 of the best for the race) or more, a settlement
     makes pasture only among its fields, where they would feed a herder's worth of animals (24) of the new herd (`Herds.StubbleFor`), and has at
     most `ArablePasture` (0.35) slots of pasture to one of field, to the nearest plot. Where poorer ground in reach has grass at least half as good
     (`PoorerGrass`), that is made pasture in its place. Poorer ground has no limit, so a people whose land bears few crops can live off herds.
278. **Herds graze the fields** (`Herds.Graze`, `Herd.Stubble`): each slot of field kept up feeds 4 animals (`PerFieldSlot`: a resting slot as many as grass) of the pastures on its tile and
     beside it, shared between them. It counts every field, not only this year's resting ones, so that a herd doesn't swing with the rotation. A pasture so
     holds more than its own 24, and its second and third places are work for a herder once there are 8 animals or more for them.
279. **The picture** shows a beast or two on resting fields that a herd uses (`USE_GRAZED`, `LiveSim.HerdByte`). `realism-land.csv` lists every field and
     pasture at the end of a run with its ground and herders. `work_shots.gd` looked for its places in the wrong part of the folk texture; mended.
     Measured, seeds 1-5 at year 150, before and after: field to pasture 2.6 and 7.7; herds' share of food 5.8 and 4.1 %; people 3,816 and 3,591 (it swings by a
     thousand between seeds); races alive 53 and 52 of 65. Tried: an allowance of 0.5 gave 6.6 and 4.4 % and bigger clusters; pasture anywhere in reach (0.4, 3 animals) gave 5.3 and
     4.9 %, but 22 pastures together on good ground at Vorilstead in seed 1, half of them with no grazing from any field. **First try, dropped:** no good ground at all while
     any poorer was in reach; the poorer was then too poor to be built, and seed 2 got 1.3 % of its food from herds.
     Not reached: herds are under 5 % of food in seeds 1, 2, 3 and 5 (2.5-3.9 %), and seed 4 has 4.8 fields to a pasture. Only a few percent of pasture is on poorer ground, as settlements
     have little of it in reach. Pastures in older saves stay as they are; the rules hold for new ones.

## Civilisation features held against real life (2026-12-24)

The owner asked for every feature of the civilisations to be written down, judged against real societies and mended where it wasn't realistic.
The features and the verdicts are in `CIVILISATION_FEATURES.md`; the targets in `REAL_WORLD_TARGETS.md` were not changed.

280. **Ground chosen for a settlement is the founders'** from that day (`JobManager.ClaimedByOther`): no other race works it or founds within
     `MinTownSpacing` of it. A founding only looked at whose land it was on the day it was chosen, and the building takes months or years, so another race could
     begin working the ground meanwhile, and the settlement was finished on its fields (2 of 10 seeds in 140 years). If another people has the ground after all
     (it woke there), the builders turn back and the founding is given up. `SettlementTests.Over_a_century` passes again.
281. **Ore is left in the ground until it is wanted** (`LandPlanner.OreKept`): a settlement's miners bring ore home only while its store is under what its
     building sites owe, five years of its trades' use and 10 a person (500 at least). They still look for seams and learn, so the pace of metalworking doesn't change.
     Every settlement with ore had kept a miner digging for nobody. Seeds 1-10 at year 150, before and after: ore 958 and 24 a person; people 3,520 and 3,631;
     peoples that learn copper 2 and 3 (`HANDOFF.md` said none ever did). Dials: `OreYears`, `OrePerPerson`. Gold and silver are still always dug (263).
282. **Children eat 0.6 of a grown-up's ration** (`TownFood.ChildRation`, `Ration`, `Rations`), wherever food need is counted: eating, stores, food support, markets,
     granaries, winter fodder, the panels. Four in ten people are children and all had eaten alike. Seeds 1-10 at year 150, before and after: people 3,631 and 5,045;
     food work 85 and 79 % of jobs (target 60-80, reached for the first time); herds 4.2 and 6.3 % of food (target 5-15, reached); fields to a pasture 8.0 and 5.3;
     peoples with copper 3 and 20. **Missed:** urban share 13 and 26 % (target under 15 % before `trade_routes`, which no people has by then; it was 18 % before 281, so
     it swings), as more places pass 120 people. Tried with it, with 283 and 284 in: `FirstFieldFeeds` 1.5 in place of 1.8, to fit the 1.2-1.5 that real farmers fed: 4.6 fields to a
     pasture (under the owner's 5) and the urban share no lower, so it stays 1.8. `TownFood.Ration` is saved; older saves count everyone as grown until the first day is played.
283. **Firewood comes out of the forests** (`Forests.FuelPerPerson`, `JobManager.GatherFirewood`): a person burns 12 wood a year where the year averages 10 degrees, 7 in hot
     lands and up to 24 in cold ones, where it had been 1 everywhere, most of it never taken from any forest. Households gather it themselves, out of the nearest forests
     that are kept, never below what those are kept at; then the store burns, then they buy. Brush on open land, straw and dung burn first (`OtherFuel`). The settlement keeps wood
     for it. The amounts are orders of magnitude, about a tonne a head.
284. **Raids** (`Raids.cs`; the hook of 163 is gone): once a year, at the harvest, a settlement of 30 or more that went hungry (30 %), was raided within ten years
     (30 %) or is pressed for room (10 %) may send up to 40 against the nearest settlement of another people it knows, within 15 tiles; half as often between peoples who trade.
     Numbers, weapons, a watch and walls decide it. Won: at most 30 % of the food (what they can carry) and of the herds, and up to a third of the fields burnt for half a year, all less behind walls. A few
     die on both sides (`DeathCause.Raid`). The raided put up defences (`DefenceNeed`, 204). No conquest: that is the war stage of the plan.
     283 and 284 together, seeds 1-10 at year 150, against 282: people 5,045 and 4,665; peoples alive 107 and 108 of 129; wood in store 59 and 64 a person; 113 raids, in few of the
     worlds as few peoples meet; 0.2 % of deaths. Still no city: the biggest place has about 300 people.
285. **A clan that splits off really goes** (`ExplorationManager.MoveClan`): a village of 150 or more, 20 years after it was founded or last split (40 before), founds a new home,
     and when that stands a quarter of its households move there with their share of the food. It had been the last reason of all to found, so it never happened, and
     nobody moved. Villages living by kinship broke up at about this size. Seeds 1-10 at year 150: 232 settlements founded so; people 4,665 and 4,729, settlements 59.6 and 60.3 a seed, fields to a
     pasture 6.1 and 6.4, herds 5.4 and 5.0 % of food. It was tried to bring the urban share down and **did not** (24 and 26 %): people went on filling other places.

## Slopes, towns and gold as in real life (2026-12-25)

The owner, asked where the town line, the walking limit and gold should lie: whatever is realistic. Seeds 1-10 at year 150 in all figures.

286. **People walk up to 200 m from one small hex to the next with a load** (`Roads.MaxWalk`, was 60 in 266), and **slopes slow them** (`Tracks.Walk`,
     `SlopeFactor`): Tobler's hiking function, the mean of up and down, on the least tiring way over the small hexes: 1.1 at 60 m, 1.3 at 100 m, 2 at 200 m. As a world of
     radius 30 is drawn (`LIFT`), 100 m is a slope of about 13 %, so 60 m was a gentle 8 %; 200 m is 25 %. Porters in Nepal carry on up to 50 %. The
     scale is by the drawing, as a small hex is nominally about 23 km. Roads stay at 25 m (260). Footpaths try 25, 60, 120, then 200 m. Only trips to work are
     limited: scouts, settlers and raiders never were. With 288's first try, before and after: people 4,729 and 6,428; peoples alive 108 and 126 of 129.
     So bands hardly ever die out now, where a fifth of them did.
287. **A town is a place that doesn't live off the land** (`Settlements.TownShare`): 120 people, a market, and a quarter of its workers in crafts, trade, services
     or mining (`Town.TownWork`, about a year's mean; saved). A size alone called farming villages towns: places of over 200 people had a median of 1 % in such work. English
     boroughs were as small as 300 people. Town health and arrivals still go by 120 people (`CrowdedPeople`). Urban share 25 and 0.2 %: one town in ten
     worlds. Nothing in the target changed, only what is called a town. Not built: wayside inns that live by travellers, which would become towns by this rule.
288. **Gold runs out and wears away.** A deposit holds a tenth of what it did (`PreciousPerPoint` 50, was 500), a digger brings in 1 a day (about a sixth of before), each worth six
     loads in choosing work (`PreciousWorth`). Two people empty a middling deposit in about three years, a rich one in seven; real placer fields faded in 2 to 15. Of what is in
     store 2 % is lost a year, worn, buried or hidden (`PreciousLoss`; historians use 2 % for Roman coin), and raiders take up to half of it (`Raids.GoldShare`). It is still dug whatever is in
     store (263). In store at year 150: about 76,000 a world; one world had 746,000 before (`HANDOFF.md`, an earlier build). Still far more than goldworkers use. Older saves dig at the
     new pace (`JobManager.NewDiggings`) but keep their big deposits and stores.
     All three together, before and after: people 4,729 and 6,550; peoples alive 108 and 126; fields to a pasture 6.4 and 5.8; herds 5.0 and 5.3 % of food; fields resting 59 and 61 %.
