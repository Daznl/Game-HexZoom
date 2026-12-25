# Hex Zoom

A hex planet where every hex opens into 7 smaller ones. Start with `HANDOFF.md` (state, open items, gotchas). Three versions live here, and the simulation:

- `Assets/` - the original Unity 2022.3 proof of concept. Still a flat map.
- `dotnet/` - the .NET version. Use this one to explore or edit a world from the command line.
- `godot/` - the playable game (Godot 4.8 .NET: GDScript, with the planet from `HexZoom.Core` through `WorldBridge.cs`). Shares world files with `hexzoom`, and shows edits made
  with `hexzoom set` within a second while it's running.
- `sim/` - the god simulator's race simulation (from God Simulator Rebuilt, with its history; stage 2 of
  `docs/GOD_SIMULATOR_PLAN.md`). Its projects are in `dotnet/HexZoom.Net.sln`; `sim/reference/compare.ps1` proves a change left it alone (it has failed since decision 101, as its references predate built land:
  until new ones are made, compare its `-Keep` output with that of a clone of the earlier commit).
  Everything about where tiles are (distance, neighbours, reach, steps, compass) goes through one grid: `sim/Core/Grid/` (`IGrid`,
  `SquareGrid`, `TileLayer<T>`), reached as `race.Grid`. Never write square maths in `Core` or `Races`: `GridUseTests` fails on it.
  `sim/Planet/` (stage 3, done) is the bridge to the planet: `HexGrid` (the hex `IGrid`), `PlanetWorld` (a block for every level 3 hex, from
  `HexZoom.Core`, which knows nothing of races) and `Homelands` (where each race starts). Its numbers are all in `PlanetTuning`; `docs/DECISIONS.md` 24-43 say how
  land becomes tiles and how it was balanced (`docs/PLANET_BALANCE.md`). `hexzoom history --world FILE --years 150 --out DIR` runs the races on a planet
  (about 8 min; one history per process because the sim keeps state in statics).

**The history in the game** (stage 4): `sim/Planet/LiveSim.cs` runs the sim on its own thread (no Godot in it), `godot/SimHost.cs` wraps it for `main.gd`, `sim/Planet/FolkMap.cs` is the picture the shader draws
(its bit layout is read by `hex_map.gdshader`: change them together; display only, the sim never reads it). Settlement pictures: `py art-source/make_settlements.py godot/art`, then `godot --headless --path godot --import`.
F1-F4 are the layers, F5 the names (`godot/map_names.gd`). Events are `sim/Planet/Chronicle.cs`, which watches the sim after each day and only reads. The Races, Technology and People panels are C# (`godot/panels/`): they read only `SimSnapshot.Panels`, say what is open with `LiveSim.Ask(PanelQuery)`, and `sim/Planet/PanelReader.cs` answers on the sim's thread. Reading must not change the sim (some lookups create entries on first asking; `PanelTests` compares byte for byte). `drive.gd` and `play150.gd --panels yes` take `--size WxH`. Race colours are in `godot/panels/Ui.cs` and `hex_map.gdshader`: change them together. Tests, on a copy of a world and through `tools\play.ps1 -Script`: `tests/live.gd` (same history as `hexzoom history`; needs `--refs`), `tests/live_shots.gd --out DIR` (pictures at chosen years),
`tests/live_frames.gd` (frame times; `--look big --uncapped yes`), `tests/play150.gd --ref DIR --out DIR` (150 years as played, against `hexzoom history`). The inspector's text is `sim/Planet/TileReport.cs`; reading it must not change the sim. A shader error doesn't stop the game: grep the output for `SHADER ERROR`.

**Saving a history** (stage 6): `sim/Planet/Save/`. A serializer saves every field of every object by itself, so new state needs no saving code. What does need care: a new `static` (carry it in `SimState.cs`), a new subscription (make it in `PlanetHistory.Begin`), a renamed or
removed field (a line in `SaveMigrations.Current()`, or older saves are refused). `StateGuardTests` fails on any change of the sim's fields: then rewrite `sim/Tests/state_fields.txt` with `$env:HEXZOOM_WRITE_STATE_FIELDS = 1`. `hexzoom history --save FILE [--save-at 1,50,voyage@60]` and `--load FILE`;
`sim\reference\resume.ps1` runs 150 years without stopping and again from saves, each in a new process, and compares byte for byte (tens of minutes).
In the game (decisions 80-85): the **Saves** menu (`godot/panels/SavesMenu.cs`, Ctrl+S, Ctrl+O), autosaves, and a world opening on its latest history. `sim/Planet/LiveSaving.cs` takes the state between two days and writes it on another thread; `sim/Planet/Save/SaveStore.cs`
is the `<world>.histories` folder beside the world file. What the screen shows that a save keeps is `main.gd` `_note_view` / `_restore_view`. `drive.gd` saves, restarts the game and loads damaged files (give it a world copy with no histories folder);
`tests/resume.gd` is the year 100 to 150 test inside the game (see its header).

**Built land** (package L1, decisions 106-113): fields, gardens, pasture and camps are `Land` buildings in `buildings.json`; `LandPlanner` starts the one a settlement wants
(`Town.WantsLand`), builders raise it, and it stays on the tile as a `Site` (`sim/Races/Settlements/Sites.cs`). Since L2 (decisions 114-123) land also grows only outward, within a yearly allowance, after a surplus, in autumn and winter,
with a first harvest the next autumn (`Site.ReadyYear`); hungry settlements forage without camps (the surplus, clearing rate and food target
were loosened by decision 184; felled wood a settlement can't use is burnt, 185). Since D1 (decisions 124-129) each slot is one small hex with a fixed place (`FolkMap.Deal`), and the folk texture has a state for it
(`LandState`: change `FolkMap`, `farms.gdshaderinc` and `works.gdshaderinc` together). Since L3 (decisions 130-138) cropping tires a tile's soil and fields
rest (`sim/Races/Settlements/Tilth.cs`; a resting slot's job is `Closed`). Since L4 (decisions 139-149) a pasture holds a counted
herd (`sim/Races/Settlements/Herds.cs`; every animal is booked as `livestock` in the ledger), and herders' yields follow it. One herder tends a whole pasture and grazing follows the land (269-271); people also want variety, four kinds of food (`sim/Races/Settlements/Diet.cs`, 274-275). Since L5 (decisions 150-158) unworked land is neglected, then scrub, young forest and wild
(`Sites.Month`, once for the whole world), costs less to bring back, and a cleared tile gone wild is woodland again. Since L6 (decisions 159-168) bad harvests are regional
droughts and blights, rivers flood fields and famine drives families on (`sim/Races/Settlements/Shocks.cs`; raids are a hook). The land packages have quick tests
(`LandBuildingTests`, `SoilAndDecayTests`, `HerdTests`, `ShockTests`, `LandPictureTests`); the long checks are still under "Land checks to do" in `HANDOFF.md`.
Since L7 (decisions 169-178) fishing camps, logging camps, mines, quarries, orchards and drying racks are sites too; the
first wood, ore, stone or fish of a tile is still taken by hand, and ore and stone come only out of the seam. In the picture a use
is 4 bits (the fourth in the alpha of the uses part; `use_at` in `works.gdshaderinc`, change it with `FolkMap`).

**Roads** (decisions 239-248): `Roads.cs` plans and builds them step by step for labour and bridge wood, `Tracks.cs` measures the trips to
worked hexes, wears footpaths and starts roads to sites that pay. On a planet they are planned and laid on the level 4 hexes
(`Roads.Route`, `SmallGround`, `GameManager.smallRoads`); every level draws that line, and the level 3 `roadLinks` are read off it.
Square-map tests still use the tile-by-tile `Roads.Plan`.

**Towns** (package S1, decisions 187-192): a settlement's capacity is the smallest of its food, water and fuel (`Settlements.Measure`, monthly),
overcrowding is people over it, and Camp to Great City is only a name read off people and buildings (`Town.TownLevel` is computed). S1-S5 and D2
have quick tests only (decisions 231-234): "Town checks to do" in `HANDOFF.md`.

**Specialists** (package S2, decisions 193-198, untested): a first field two steps out feeds 1.8 (`JobManager.FirstFieldFeeds`; fields carry
fractions, `Job.FieldYield`), and crafts, services and builders beyond the first 3 exist only as far as surplus food feeds them
(`sim/Races/Settlements/Specialists.cs`).

**Functions** (package S3, decisions 199-207, untested): civic buildings and the plan's table of workplaces are raised from a
monthly need, one `INeed` class a rule (`sim/Races/Settlements/Needs.cs`); `minTier` is only a display hint. Walls wait for raids.

**Logistics** (package S4, decisions 208-213, untested): food loses part of a load by distance and carrier
(`sim/Races/Settlements/Transport.cs`), towns of 120 or more are unhealthy from 60 % full and are kept up by arrivals, fuel counts
hauling and bought wood, and a busy trade route gets a road.

**Life cycle** (package S5, decisions 214-223, untested): failing settlements lose households, empty ones are abandoned
(`BuildingManager.Ruins`; `AllTowns` is only the lived-in ones, `StartingTown` may be a ruin) and empty buildings fall by
material (`sim/Races/Settlements/LifeCycle.cs`). The capital is `race.Capital` (`Capitals.cs`), not `StartingTown`; founding
sites are `buildingManager.Foundings`. Founding also serves trade and a clan splitting off.

**Settlement picture** (package D2, decisions 224-230, never looked at): `TownInfo.Built`, `Fallen` and `SimSnapshot.Ruins`
(abandoned places: drawn, but not in `Towns`, so they claim nothing) go through `FolkMap` to `towns.gdshaderinc` and
`town_parts.gdshaderinc`; the bit layout is in `FolkMap`'s summary and `town_at`.

**Realism** (`docs/REAL_WORLD_PLAN.md`: packages that make land, towns and cities follow real rules): `sim\reference\realism.ps1` runs 5 seeds and
writes the figures (`-Label NAME`; about 6 min), from `hexzoom history --realism yes` (`sim/Races/Diagnostics/RealismRecorder.cs`, reads only; that folder is
git-ignored, so `git add -f` new files). Targets are the owner's, in `docs/REAL_WORLD_TARGETS.md`; before any package: `docs/REAL_WORLD_BASELINE.md`.

**Working on the god simulator** (`docs/GOD_SIMULATOR_PLAN.md`, branches `god-*`): follow `docs/GOD_BUILD_RULES.md`
(never push, never touch `main`, God Simulator Rebuilt is read-only, never change `world.json`) and log choices in
`docs/DECISIONS.md`.

## Using the world (dotnet/)

```
dotnet build dotnet/HexZoom.Net.sln -c Release      # once
dotnet/HexZoom.Cli/bin/Release/net9.0/hexzoom.exe help
```

- Always pass `--world FILE` (or set `HEXZOOM_WORLD`), because the default is `world.json` in the current folder.
- Start with `info`, then `map --level 1 --show id` for where the level 1 hexes are, then `look <address>`.
  `at <east> <north>` finds the hex that many level 1 hexes from the middle of hex 0.
- To see the planet, `render --out something.png` and open the image. Add an address to see the ball from there.
- Addresses: `9-364` is level 1 hex 9, then petals 3, 6, 4. A shared prefix means "inside the same hex".
- Every hex is an identical hexagon with 6 neighbours, which the user insists on. A true sphere can't do that (it needs
  12 pentagons), so it's a flat map with opposite edges joined, only drawn as a ball. Don't reintroduce pentagons.

## Changing the code

- `HexZoom.Core` must stay netstandard2.1 and C# 9 with no packages, so it can be dropped into Unity.
- A world file is only a seed, a radius, edits and optionally how many plates and continents. `WorldMap.cs` makes the whole world on level 3, rock first (plates,
  sea level, plains and plateaus, resources, weather, rivers cutting valleys, waves cutting cliffs and moving sand, lakes), then land types from height and climate; level 4 adds
  detail and levels 1-2 sum up. `HexWorld.TerrainAt` applies edits. Changing any of that, the hashing, the tables in
  `Terrain.cs` or the numbering in `Planet` changes every existing world.
- The game gets its planet from `HexZoom.Core`: `WorldBridge.cs` (the file, `WorldMap`, `ShownWorld`) hands whole levels
  to `hex_world.gd` as packed arrays. `ShownWorld` keeps every level's shown land and tops and redoes only what's inside a
  changed edit; its tests compare it with `TerrainAt`, `LandsOn` and `GroundAt`. `planet.gd` stays for the screen maths.
- There is one generator, in Core: the game has no copy of its own. **Fingerprints** of 7 worlds
  (`dotnet/HexZoom.Tests/fingerprints.json`: a hash per world, level and field) notice any change to the world:
  `FingerprintTests` in `dotnet test` checks Core, `godot/tests/fingerprints.gd` the game. For a change that's meant, rewrite
  them with `$env:HEXZOOM_WRITE_FINGERPRINTS = 1; dotnet test dotnet/HexZoom.Net.sln --filter Fingerprint` and say so.
- Hex numbers: a level 1 hex's number is its spiral index and hex n's children are 7n to 7n + 6, so nothing is stored
  per hex. The shader works numbers out per pixel and reads each level's lands from a texture by number.
- The art in `godot/art` is a PixelLab set (pointy-top hexes squashed to fill 64x64), 4 pictures per land (`Forest.png`, `Forest2.png`...),
  made from `art-source/` by `make_art.py`. Keep them calm and low in contrast: things will be placed on the hexes later.
  Shores, rivers, waterfalls and the ragged edges between lands aren't pictures: the shader draws them.
- Tests: `dotnet test dotnet/HexZoom.Net.sln -c Release` (HexZoom 51, of which 3 `Climate_zones` fail, and the sim 305; ~20 min; `--filter FullyQualifiedName~HexZoom` for HexZoom alone), `godot/tests/fingerprints.gd` (headless), and `godot/tests/drive.gd` plays the
  real game (give it a world copy). `godot/tests/shot.gd` takes pictures (`--at` to compare two runs). On this PC `python` is
  only the Store stub: use `py`.
- `hexzoom render --show height --out h.png` draws the height map with rivers (`--show warmth` and `rain` the climate, `waves` the waves, beaches and cliffs); `look` gives height, weather, river, waves, resource.
- **Always check a world against the real Earth**, as the user asked: `hexzoom compare` prints its figures beside the
  Earth's (desert, ice, rain, what lies beside what) and `py dotnet/earth/earth.py FOLDER` draws the Earth in the same
  hexes and colours. Look at several seeds side by side with it after any change to the generator.
- The game draws every hex as a column at its real height, traced per pixel in `hex_map.gdshader`. `main.gd`'s `pick` and
  `to_screen` do the same maths for the mouse: change them together, and `drive.gd` checks they agree.
- Level 4 trees and resource deposits are solid shapes traced in the shader (`godot/scenery.gdshaderinc`, `stands_on` in `hex_map.gdshader`): display only, placed by
  hex number and land, and a settlement clears its level 3 hex. Keep every shape within 0.5 of its hex's middle and under `TALL`, or it gets cut off.
- Wild animals: ranges in `HexZoom.Core/Wildlife.cs`, drawn and animated on level 4 by `godot/animals.gdshaderinc` (`sim/docs/ANIMALS.md`).
- Worked small hexes: fields, camps, logging, mines, quarries, pastures, boats (`LiveSim.ReadWorked`, `FolkMap.Share` and the second half of
  its texture, `godot/works.gdshaderinc`, `farms.gdshaderinc`). Display only. Standing shapes there are parts in groups, never one call a plank
  (decision 99). Test on a copy of `..\HexZoomWorld\test-histories\god-y130` (a saved year 130): `tests/work_shots.gd --out DIR`,
  `tests/live_frames.gd --saved yes`.
- Fish and coral reefs: `HexZoom.Core/Sealife.cs`, drawn by `godot/fish.gdshaderinc`. Display only so far.
- A hex may hold several resources: `WorldMap.Holds` / `Ground.Has` is what to ask; `Resources` is only the best one (icons, level 4's single deposit a hex).
- River bends are part of the world, made on level 3 (`WanderRivers` in `WorldMap.cs`), so every level shows the same course. Never add bends
  that only one level draws: the levels above must reflect the ones below.
- Which way a river runs comes from `Outlets` / `outlets`, never from comparing heights: flat ground is all the same height.
- Painted land gets a height that suits it: `TerrainRules.Reshape`.

## Running the game

The game needs the .NET (C#) build of Godot 4.8 (`winget install GodotEngine.GodotEngine.Mono`; the standard one can't run it).
`tools\play.ps1` finds it, builds the C# and opens the game on the visible desktop:

```
powershell -ExecutionPolicy Bypass -File tools\play.ps1 -World FILE [-Wait] [-Script tests/drive.gd -Extra '--shots DIR']
dotnet build godot/HexZoomGame.sln                                   # by hand: build, then
Godot_v4.8-stable_mono_win64_console.exe --path godot -- --world FILE
```
