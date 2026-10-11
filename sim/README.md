# Race Progression (Godot 4.6 .NET)

Godot port of the **race progression** module from `../legacy/RaceProgressionUnity`. Map generation is
not part of this port (it is a separate module). Races are built on an imported world file
(`world1.json`), the same way the Unity build works.

## Requirements

- Godot **4.6.3 .NET** (the "mono" build). The standard Godot build can't run C#.
  It is installed at `C:\Tools\Godot-dotnet\Godot_v4.6.3-stable_mono_win64\`.
- .NET SDK 8 or newer.

## Run it

1. Open `Game/project.godot` in Godot .NET and press Play (F5). Or, from `Game/`:
   `Godot_v4.6.3-stable_mono_win64_console.exe --path .`
2. Press **Load World**, then **Load Map**, then **Create Races** (or press **P**).
3. Press **Space** to start or pause time.

### Desktop Launcher Script (`tools/launch_desktop.ps1`)

When launched by an AI agent or automated terminal, processes often run in an isolated window station session (`exebox-*`), which prevents GUI windows from rendering on the user's screen.

`tools/launch_desktop.ps1` resolves this by:
- Invoking Win32 `CreateProcess` with `si.lpDesktop = @"WinSta0\Default"` so the game window renders directly on the user's active desktop.
- Waiting on the process handle (`WaitForSingleObject`) until the user closes the game.

**Usage:**
- **From repository root:**
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\race-progression\tools\launch_desktop.ps1 -ProjectPath .\race-progression\Game
  ```
- **From `race-progression/` folder:**
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\tools\launch_desktop.ps1 -ProjectPath Game
  ```
- **Optional Parameters:**
  - `-ProjectPath`: Relative or absolute path to the Godot project folder (default: `"Game"`).
  - `-GodotExe`: Path to Godot Mono executable (default: `C:\Tools\Godot-dotnet\Godot_v4.6.3-stable_mono_win64\Godot_v4.6.3-stable_mono_win64.exe`).
  - `-ExtraArgs`: Extra command line flags passed to Godot (e.g. `-ExtraArgs "--smoke C:/path/to/shot.png"`).

The **Races** tab (or press **Tab**) shows every race side by side, one column per race, grouped
into Population, Work, Housing, Resources, Production : Consumption, Dead, Relationships and
Modifiers. It updates live while the clock runs.

The **Technology** tab (press **Tab** again) shows one race's technology tree: eras across, branches
down. Green is known, a bar shows progress, grey is not yet possible, red is a government path the race
closed off. Click a technology to see how it is learned, what it needs and what it does. Races learn by
doing (farming, hunting, mining, living together, meeting other races); see `docs/TECHNOLOGY.md`
and the diagram `docs/technology-tree.drawio`. Disease is described in `docs/DISEASE.md`. Technologies advance only from work one era below
(see "Practice" in `docs/TECHNOLOGY.md`); next comes raw-material trade (see `../docs/HANDOFF.md`); the rest of the buildings work is planned in `docs/BUILDING_PLAN.md`.

Other controls: **W/A/S/D** move the minimap and **Q/E** zoom it. On the big map, the **mouse
wheel** zooms and **right-drag** pans. **Race Information** lists the races; pick one to show
its character list or a random character's details.

Worlds are loaded from `user://world1.json`
(`%APPDATA%\Godot\app_userdata\Race Progression\` on Windows). If that file doesn't exist, the
bundled `Game/Data/world1.json` is used.

## Test it

```
dotnet test Tests -c Release                                                      # every test but the monitors, ~2 min
dotnet test Tests -c Release --filter "Category!=Simulation&Category!=Diagnostic" # fast, ~15 s
```

With no `--filter`, `Tests/default.runsettings` leaves out the `Diagnostic` monitors (long runs
that write reports); name one, e.g. `--filter TimelineMonitor`, to run it.

The tests load the bundled world, create races, check the clock (every day, month and year fires),
check that races start at their designated lifespan-based start years, and run the simulation for 100 years with several seeds.

A visual smoke test runs Load World, Load Map and Create Races, lets the clock run for about
15 seconds, opens the Races tab, saves a screenshot and quits. From `Game/`:

```
Godot_v4.6.3-stable_mono_win64_console.exe --path . -- --smoke C:/path/to/screenshot.png
```

## Timeline (what happened, at a glance)

`Races/Diagnostics/TimelineRecorder` samples every race once a year (population, births, deaths by
cause, food, harvest, housing, towns, jobs, techs, contacts) and logs events (spawn, discoveries,
eras, new towns, contacts, extinction). `TimelineReport` renders it as one sparkline per metric,
flags population crashes with their causes, and lists the events, so a whole run reads in a few
hundred lines. Every yearly number is also written to CSV for grepping specifics.

- **Headless:** `dotnet test Tests --filter TimelineMonitor` writes `diagnostics/timeline.txt`
  (+ `timeline.csv`, `timeline-events.csv`). Optional environment variables: `TIMELINE_SEED` (1),
  `TIMELINE_YEARS` (100), `TIMELINE_FROM` / `TIMELINE_TO` to zoom, `TIMELINE_WIDTH` (60 columns),
  `TIMELINE_TECHS=0` to list era changes only, `TIMELINE_RACES=Name1,Name2`.
- **In the game:** each session records itself to `diagnostics/game-timeline.txt` (+ CSVs), saved
  every 25 years, when races are re-created, and on quit.

`diagnostics/` is gitignored.

## Layout

| Folder | What | May reference |
|---|---|---|
| `Core/` | World format (`MapData`), world loading (`Json`), `BlockArrayCreator`, `GameManager` (loaded world, building and road overlays), river sprite rules, `Compat/` (stand-ins for Unity's `Vector2Int`, `Random`, `Debug`, `Mathf`) | Newtonsoft.Json only |
| `Races/` | The race simulation, ported file for file from Unity `Scripts/Races`, plus `RaceSystem`, which wires the objects together | Core |
| `Game/` | Godot project: `MapRenderer` (TileMapLayer), `MapCamera`, `MiniMapNavigation`, UI (`Main.tscn`, `Main.cs`, `RaceDashboard`, `GameTextDisplay`, `RaceInfoPanel`) | Core, Races, Godot |
| `Tests/` | xUnit tests (headless, no Godot) | Core, Races |

`Core` and `Races` don't reference Godot, so the simulation can be tested and reused without the engine.

## How the Unity code maps across

- **Races/** is the Unity code with the Unity-specific parts replaced:
  - MonoBehaviours became plain classes. Inspector and `FindObjectOfType` wiring became
    constructor arguments or `RaceSystem`.
  - `UnityEngine.Random` became `Rng`, which keeps Unity's rules: the int max is exclusive and
    the float max inclusive. `Rng.InitState(seed)` makes runs reproducible.
  - UI `Text` fields became strings plus events, such as `RaceManager.CounterText` and
    `TimeCounter.TimeText`.
  - Sprites became string keys (`BuildingSprites`, `RiverSpriteManager`). `MapRenderer` maps
    each key to the same PNG the Unity scene used.
- **TimeCounter** takes `Update(togglePressed, deltaSeconds)` once per frame, which replaces
  Unity's `Update()` + `Input`. It advances one day at a time (see Known bugs, #1).
- **Display text** is still produced in Unity rich-text markup, and `UnityRichText` converts it
  to Godot BBCode.
- **Rendering** merges each block's sprites the same way Unity's `SpriteMaker` did (terrain,
  then resources, then river). It draws them with a TileMapLayer instead of one giant texture,
  with buildings on a separate layer. Unity's y axis points up and Godot's points down, so block
  `(x, y)` is drawn at cell `(x, size-1-y)`.

## Intentional differences from Unity

- **Building sprites** are alpha-blended over the terrain. Unity overwrote the tile pixels.
- **Every race gets a counter and description panel.** The Unity scene had six text boxes; a
  seventh race would have thrown an exception.
- **The minimap starts centred on the map.** Unity started at block (0, 0).
- **The big map can be zoomed and panned.** Unity showed a fixed image.
- **Quit Game quits.** Unity only logged a message.
- **Empty panels are dropped:** Settings, Import/Export and Map Functions were empty in Unity.
- **Create Races only works once per world.** In Unity a second press added a duplicate set of races,
  and could crash when a random race name repeated.
- **Missing prerequisites log an error instead of crashing:** Create Races or Load Map before
  loading a world, and opening Race Information before any races exist.
- **Staggered Race Emergence:** Instead of hardcoded Year 10 for all races, races dynamically calculate their start year (between Year 5 and Year 50) based on lifespan. Ancient races emerge earlier, shorter-lived races emerge later. Prior to emergence, characters and homes are not created, daily/monthly simulation loops are bypassed, and UI displays indicate when the race will spawn.
- **Interactive Character Inspection:** The Characters tab includes a race selection dropdown, click-to-view character details (with clickable links for parents, partners, siblings, and housemates), and frame-buffered reactive updates that refresh ages and statuses in real time.
- **People tab and life stories:** every character keeps a dated life story (`LifeLog`): birth,
  coming of age, partners, children, widowhood, work taken up (once kept for 3 months), levels
  reached, moves between settlements, expeditions, and death and its cause. The People tab (also
  opened by Character List) lists a race's people, alive or dead, with filters for name, status,
  age, gender, settlement, current work, calling, level (and a Masters only button), family and
  cause of death, and sorting; the selected person's page shows their work, family and life story,
  with links to the people named in it and a Back link. Logging never changes a run (seeds 1 and 2
  checked byte-identical). `Tests/LifeLogTests.cs`; the smoke test saves `_people.png`.

## Known bugs (see ../docs/HANDOFF.md)

**Bug #1 (the clock) is fixed in this port.** The clock now advances one day at a time, so every
day, month and year event fires. Races start when their designated start year arrives and spawn their first characters. Time runs
at one simulated year per real second, and a slow frame simulates at most 30 days. In Unity the
year-10 event never fired, so no characters ever spawned.

Bugs #2, #3 and #4 are also fixed, as part of the population rework. Bug #5 is still present, and
#6 applies to Unity only.

**The population simulation no longer matches Unity.** At the user's request it was reworked so
that villages behave realistically:
- **Fertility:** it follows lifespan, and partners are of the opposite gender.
- **Founders:** they arrive as adults.
- **The food cycle:** seasons, harvests, spoilage and hunger.
- **Farming:** villages put enough people on farming first.
- **Housing:** houses are built when households need them, with no cap; house size grows with technology (6 to 20 people), and builders form companies after Master Builders. See `docs/HOUSING.md`.
- **Work:** water is fished and pasture herded; 29 trades (toolmakers, smiths, weavers, healers, priests, scribes, merchants...) open as technologies are learned, sized by the materials to hand and the demand for their goods, and races trade goods with each other. See `docs/WORK.md`.
- **Food:** stored food always rots and is capped by storage; land gives diminishing returns; births follow food and work; droughts and blights cause famines. See `docs/FOOD.md`.
- **Technology by practice:** a technology advances only from work done one era below it (farmers who know Agriculture push the Plough; berry pickers don't). A race without ore never builds stone houses and stops before Mortar & Arches and metalworking. See `docs/TECHNOLOGY.md`.
- **Travel and reach:** a worker pays the walk out and the loaded walk home from their stamina before gathering; paths, baskets, pack animals, riding, carts and roads make walking cheaper, so every tile yields more and settlements work land further out (3 tiles on foot, 8 with roads). Learning such a technology re-values every worked tile at once. See `docs/TRAVEL.md`.
- **Disease:** everyday illness takes 15-40 % of children; big races and big towns are sicker; epidemics sweep through towns, spread to races in contact and leave survivors immune; medicine, wells, sanitation and quarantine push back. See `docs/DISEASE.md`.

Populations now rise and fall with food instead of growing steadily. The Races tab has "Village",
"Causes of Death" and "Health" sections. For details and tuning constants see `docs/FOOD.md`, `docs/WORK.md`, `docs/DISEASE.md` and
`docs/HOUSING.md`; open issues are in `../docs/HANDOFF.md`. `Tests/PopulationMonitor.cs` prints a
per-race breakdown every 5 years.

## Exporting

Include the data files in the export preset's **Resources → Filters to export non-resource
files**: `Data/*.json, Data/TextFile/*.txt`.
