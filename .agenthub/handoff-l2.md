# Handoff: Hex Zoom. "Real world" plan: L2 (pace and capital) is written, untested; next is its merge, then package D1

**Written:** 2026-12-17 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`, **public**).
You need no memory beyond this file and the ones it names. (Earlier handoffs: `.agenthub/handoff-l1.md`, `handoff-r0.md`, `handoff-alive1.md`.)

## Rules
- **`docs/GOD_BUILD_RULES.md` applies:** work without asking questions, log choices in `docs/DECISIONS.md` (next number: **124**), commit by
  file name, never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- **Push nothing. Don't touch `main`.** (The global rule about pushing finished stages to `main` does not apply: the sim is private.)
- **Leave uncommitted, and don't discard:** the modified `godot/art/*.png.import` files, `.agenthub/`, `TODO.md`, `orchestration/`.
  Untracked `godot/**/*.uid` files are Godot's own; leave them too.
- **Testing of the land packages is deferred** (owner's instruction for L1 and L2): no tests written or run. What must be tested, and what
  is unsure, is collected under **"Land checks to do"** in `HANDOFF.md`. Add later packages' checks to that list. For D1 follow its own
  brief; the plan's text asks for tests, so if the brief is silent, keep deferring and say so.
- AgentHub sessions: don't use the question box. Put a decision in the reply with options and a recommendation, and end the turn.
- If anything is run that could open a window, use `tools\hidden.ps1`.

Then read `CLAUDE.md`, the top of `HANDOFF.md` (with "Land checks to do"), `docs/REAL_WORLD_PLAN.md` sections 0-3, 9 and package D1,
`docs/DECISIONS.md` 98-99 and 106-123.

## Where things stand
- Branches, all local: `real-world` (`2d58ddc`, the integration branch: R0 and L1) -> `real-2-pace-and-capital` (checked out,
  `b076486` = L2).
- This stage's documents are committed (`dd1e1b6`, the head of `real-2-pace-and-capital`).

## What L2 built (commit `b076486`)
- **Outward:** a plot starts only within a step of the settlement or of its own standing site of that kind (`LandPlanner.Joins`, on `race.Grid`).
- **Pace:** a yearly allowance per settlement by food workers and tools (`LandPlanner.ClearingRate`, `Town.LandAllowance`).
- **Surplus:** 6 of the last 12 months at 1.1 times need and the store over half full.
- **Wanted land** is a ranked list (`JobManager.LandCandidates`, `Town.WantsLand` as `List<LandWant>`, `Town.LandShortfall`).
- **Hunger** (store under a quarter): forage and game workable without a camp, non-crop food first, no land started.
- **Seasons:** land is started and worked only in months 6-11; its builders are stood down otherwise (`BuilderWorkforce.StandDown`).
- **First harvest:** `Site.ReadyYear`, `NewSlots`, `Maturity` (0, then 0.5 for twelve months from autumn, then 1); `Sites.Ripeness`.
- **Woodland:** `ClearAround` removed; a plot on a wooded tile takes `woodland` (2.0) times the labour (`Construction.Clears`), its wood
  goes to the store (`Sites.Fell`), and the tile is cleared when it finishes. `Forests` clearing no longer burns wood.
- History log: each plot started, and hunger once a year per settlement.
- `sim/Tests/state_fields.txt` edited **by hand**.

## Test status
| Check | Result |
|---|---|
| `dotnet build dotnet/HexZoom.Net.sln -c Release` | 0 errors |
| `dotnet build godot/HexZoomGame.sln` | 0 errors |
| `dotnet test`, `resume.ps1`, `realism.ps1`, `compare.ps1`, pictures, the game | **nothing run** |

No new reference histories; `compare.ps1` has failed since decision 101 (how to compare without them: `.agenthub/handoff-r0.md`).

## Decisions (`docs/DECISIONS.md` 114-123)
- **114:** section 10 items 2 and 3 are unanswered, so the plan's suggestions: hunger means wild food; slower growth accepted.
- **115:** a hungry settlement forages and hunts without a camp; those workers come home once the store is half full.
- **116:** woodland is cleared by the plot's builders at twice the labour, only if other forests regrow what the settlement uses.
- **117:** the older full-farmland clearing in `Forests` stays (all year, no surplus rule, no land slots) but keeps all the wood.
- **118:** wooded neighbours of a new settlement are no longer cleared for free.
- **119:** the allowance builds up monthly, saved up to a year's worth or 3 slots, whichever is more.
- **120:** several plots may start in a month (replaces 109).
- **121:** land starts and progresses only in autumn and winter; the surplus rule as above.
- **122:** first harvest the next autumn, half for a year; founders' plots, camps and pasture have no wait.
- **123:** built without testing, on the owner's instruction.

## Next tasks, in order
1. ~~This stage's commit~~ done: `dd1e1b6`.
2. ~~Merge into `real-world`~~ done: fast-forwarded to `dd1e1b6`; `real-world` is checked out.
3. **Package D1, drawing built land** (`docs/REAL_WORLD_PLAN.md`), on `real-d1-built-land-picture` cut from `real-world`. Do not start L3.
   - Changes no simulation state. Files: `sim/Planet/LiveSim.cs` (`ReadWorked`), `sim/Planet/FolkMap.cs`, `godot/works.gdshaderinc`,
     `godot/farms.gdshaderinc`, `godot/hex_map.gdshader` (change `FolkMap` and the shader together; shapes are tables of parts).
   - Fallow, neglected, scrub, young forest, ruin and soil bands come with L3 and L5: the sim has none of them yet. Only standing land
     (and what L2 added: `Site.Raising`, ripening slots) can be drawn from real state.
   - `ReadWorked` counts `Capacity`, so fields not yet sown already show. Camp-less foragers don't show. Whether the picture drops the
     trees of a tile cleared by a plot has not been checked.
   - A build does not catch shader errors; only running the game does (grep for `SHADER ERROR`). Say in the report if it wasn't run.
   - The plan's frame-time budget refers to "stage 2 figures"; the figures in `HANDOFF.md` are stage 1's (working regions).

## Open, to raise with the owner
- When the deferred land testing is to be run.
- L2's main risks: woodland bands may never clear a field; small bands may never fill a store past half; camps may rarely be built;
  whether a founding band survives two years on wild food is unchecked.
- From R0: food workers above the band (check before S2); the 3 `Climate_zones...` test failures (decision 100).
