# Handoff: Hex Zoom. "Real world" plan: L1 (land as buildings) is written, untested; next is its merge, then package L2

**Written:** 2026-12-17 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`, **public**).
You need no memory beyond this file and the ones it names. (Earlier handoffs: `.agenthub/handoff-r0.md`, `handoff-alive1.md`.)

## Rules
- **`docs/GOD_BUILD_RULES.md` applies:** work without asking questions, log choices in `docs/DECISIONS.md` (next number: **114**), commit by
  file name, never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- **Push nothing. Don't touch `main`.** (The global rule about pushing finished stages to `main` does not apply: the sim is private.)
- **Leave uncommitted, and don't discard:** the modified `godot/art/*.png.import` files, `.agenthub/`, `TODO.md`, `orchestration/`.
  Untracked `godot/**/*.uid` files are Godot's own; leave them too.
- **Testing of the land packages is deferred** (owner's instruction for L1): no tests written or run. What must be tested, and what is
  unsure, is collected under **"Land checks to do"** in `HANDOFF.md`. Add each later land package's checks to that list. For L2,
  follow its own brief; the plan's text asks for tests, so if the brief is silent, keep deferring and say so.
- AgentHub sessions: don't use the question box. Put a decision in the reply with options and a recommendation, and end the turn.
- If anything is run that could open a window, use `tools\hidden.ps1`.

Then read `CLAUDE.md`, the top of `HANDOFF.md`, `docs/REAL_WORLD_PLAN.md` sections 0-3, 9, 10 and the package in hand,
`docs/REAL_WORLD_TARGETS.md`, `docs/REAL_WORLD_BASELINE.md`, `docs/DECISIONS.md` 101-113.

## Where things stand
- Branches, all local: `real-world` (`c36b8c6`, the integration branch, has R0) -> `real-1-land-buildings` (checked out,
  `5040261` = L1).
- **Uncommitted from this stage:** `CLAUDE.md` (a "Built land" paragraph) and `docs/REAL_WORLD_PLAN.md` (its status line).

## What L1 built (commit `5040261`)
- `Land` category in `sim/Races/Buildings/buildings.json` (`site`, `slots`): `camp` (2 slots, 20 wood, 60 labour), `garden_plot` (2, 10,
  140), `field` (3, 20, 280, `agriculture`), `pasture` (3, 100, 250, `husbandry`). `BuildingCatalogue.Parse` checks them.
- `Site` on `TileStock`: `Capacity`, `Raising`, `Peak`, `IdleMonths`, `BuiltYear`. A job needs `SiteSlot < Capacity`
  (`JobManager.Workable`; `IsOpen` unchanged). Slots are numbered per site (`JobManager.NumberSlots`).
- `BalanceFoodWorkers` sets `Town.WantsLand`; `sim/Races/Buildings/LandPlanner.cs` (new, run from `HousingPlanner.Update`) starts the
  building; builders raise it ahead of houses; `BuildingManager.CompleteConstruction` calls `Sites.Raised`.
- Founders: at most three plots within 2 steps, one slot each. Decay: 36 months not fully worked loses the top slot.
- The `Sites.Order` / `Sites.Work` shortcut of decision 101 is gone. Technology panel lists Land. `realism.csv` has `builder_jobs`
  and `land_builder_jobs`. `sim/Tests/state_fields.txt` edited **by hand**. `sim/docs/BUILDINGS.md`, `HANDOFF.md` updated.
- Plan items 9 (the picture reads standing slots) and 10 (wood target counts land) were already true.

## Test status
| Check | Result |
|---|---|
| `dotnet build dotnet/HexZoom.Net.sln -c Release` | 0 errors |
| `dotnet build godot/HexZoomGame.sln` | 0 errors |
| `dotnet test`, `resume.ps1`, `realism.ps1`, `compare.ps1`, pictures, the game | **nothing run** |

No new reference histories; `compare.ps1` has failed since decision 101 (how to compare without them: `.agenthub/handoff-r0.md`).

## Decisions (`docs/DECISIONS.md` 106-113)
- **106:** builders raise the land (section 10 item 1, the plan's suggestion). No cheaper repair of ruined slots any more.
- **107:** founders: three plots in all, a plot being one use of one tile.
- **108:** foraging and hunting on a tile take separate camp slots, so a founding camp holds one worker (before: two).
- **109:** one wanted slot a settlement a month, so at most one land building started a month.
- **110:** land builders have job priority 30 and are not pulled off when food is short.
- **111:** slots nobody can use also decay; a worked slot is never taken.
- **112:** the technology panel shows land without a count of what stands; builder figures are in `realism.csv` only.
- **113:** built without testing, on the owner's instruction.

## Next tasks, in order
1. **This stage's commit** on `real-1-land-buildings`: `git add CLAUDE.md docs/REAL_WORLD_PLAN.md` and commit. No push.
2. **Merge into `real-world`:** `git switch real-world; git merge --ff-only real-1-land-buildings`. No push.
3. **Package L2, pace and capital** (`docs/REAL_WORLD_PLAN.md`), on `real-2-pace-and-capital` cut from `real-world`. Do not start L3.
   - Section 10 items 2 and 3 are for the owner; neither has an answer written in. Unless the brief says otherwise, take the plan's
     suggestion (hunger means wild food, not new land; accept slower growth) and log it.
   - L2 builds on L1's untested code. Read the risks under "Land checks to do" first; decision 109 (one land start a month) and
     land taking builders before houses bear directly on pace.

## Open, to raise with the owner
- When the deferred land testing is to be run.
- L1's main risks: large towns short of land, houses starved of builders, houses stalled for wood blocking fields.
- From R0: food workers above the band (check before S2); the 3 `Climate_zones...` test failures (decision 100).
