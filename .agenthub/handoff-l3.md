# Handoff: Hex Zoom. "Real world" plan: L3 (soil and fallow) is built, untested; next is its merge, then package L4

**Written:** 2026-12-17 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`, **public**).
You need no memory beyond this file and the ones it names. (Earlier handoffs: `.agenthub/handoff-d1.md`, `handoff-l2.md`, `handoff-l1.md`,
`handoff-r0.md`, `handoff-alive1.md`.)

## Rules
- **`docs/GOD_BUILD_RULES.md` applies:** work without asking questions, log choices in `docs/DECISIONS.md` (next number: **139**), commit by
  file name, never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- **Push nothing. Don't touch `main`.** (The global rule about pushing finished stages to `main` does not apply: the sim is private.)
- **Leave uncommitted, and don't discard:** the modified `godot/art/*.png.import` files, `.agenthub/`,
  `TODO.md`, `orchestration/`. Untracked `godot/**/*.uid` files, when they show, are Godot's own; leave them too.
- **Testing of the land packages is deferred** (owner's instruction for L1, L2, D1 and L3). What must be tested, and what is unsure, is
  collected under **"Land checks to do"** in `HANDOFF.md`. Add later packages' checks to that list. For L4 follow its own brief; if the
  brief is silent about tests, keep deferring and say so.
- AgentHub sessions: don't use the question box. Put a decision in the reply with options and a recommendation, and end the turn.
- If anything is run that could open a window, use `tools\hidden.ps1`.

Then read `CLAUDE.md`, the top of `HANDOFF.md` (with "Land checks to do"), `docs/REAL_WORLD_PLAN.md` sections 0-3, 9 and package L4,
`docs/DECISIONS.md` 106-138.

## Where things stand
- Branches, all local: `real-world` (`7fbd682`, the integration branch: R0, L1, L2, D1) -> `real-3-soil-and-fallow` (checked out,
  `b938d1a` = L3).
- This stage's documents written after `b938d1a` (`HANDOFF.md`, `sim/docs/BUILDINGS.md`, `FOOD.md`, `RESOURCES_PLAN.md`) are committed (`6eddc1c`).

## What L3 built (commit `b938d1a`)
- **`sim/Races/Settlements/Tilth.cs`** (new): all the soil rules and numbers. `Tilth.Month` runs from the existing monthly lambda in
  `RaceSystem.cs`, before the races' months: autumn charges wear; at the new year rested land recovers and it is settled which slots rest.
- **State:** `TileStock.SoilFull`; on `Site`: `Wear`, `CropDays`, `CropYears`, `Fallow`, `Resting`, `RestFrom`, `RestOwed`, and
  `Site.Rests(slot)`. `sim/Tests/state_fields.txt` was edited by hand. No new statics or subscriptions.
- **Yields:** `Sites.Ripeness` now includes the soil factor, so daily gathering, `JobYield` and the land choices follow it.
- **Jobs:** `JobManager.SiteMonth` sets `Job.Closed` on resting field slots each month, then runs `Sites.Month` (decay), which doesn't
  count resting slots.
- **Picture:** `LiveSim.ReadWorked` / `SlotStates` report `Fallow` slots and the soil band. One line each in `godot/works.gdshaderinc`
  and `godot/hex_map.gdshader` draws a resting garden of a non-farming race as a fallow field.

## Test status
| Check | Result |
|---|---|
| `dotnet build dotnet/HexZoom.Net.sln -c Release` | 0 errors |
| `dotnet build godot/HexZoomGame.sln` | 0 errors |
| One hidden start of the game on a copy of `god-world.json` | no `SHADER ERROR`, no errors logged |
| A history run, pictures, `dotnet test`, `realism.ps1`, `resume.ps1`, `compare.ps1` | **nothing run or tested** |

No history was run, so no soil has ever worn and the fallow picture has never been seen. `compare.ps1` still fails anyway (decision 101).

## Decisions (`docs/DECISIONS.md` 130-138)
- **130:** soil starts at, and recovers to, the terrain's fertility for the race that first works the tile (cap 1, `SoilFull`). Yield
  `0.4 + 0.6 * Soil` comes on top of fertility.
- **131:** wear is per worked slot (0.05; 0.03 plough; 0.02 rotation) from the tile's one soil figure, charged in autumn from slot-days.
- **132:** with rotation each resting slot gives back 0.04 (or a rotating tile would never recover). A field with no crop in the year
  recovers 0.04.
- **133:** without rotation the whole field, unbuilt slots too, is fallow after 2 cropped years (a part year counts), until soil is
  above 0.8, or back to full on poorer land. Hunger doesn't reopen it.
- **134:** rotation is settled at the new year, takes turns, and carries parts of a slot (0.5; 0.33 with selective breeding).
- **135:** dung +0.03 on any recovery, from a standing pasture on the tile or beside it, until herds exist.
- **136:** decay ignores resting slots; a field resting whole keeps its idle count; a resting top slot is never removed.
- **137:** soil bands are the share of the tile's full soil left (rich 0.85+, middling 0.6+, else tired).
- **138:** built without testing; `realism.ps1` doesn't report fallow share or exhausted tiles.

## Main risks
- **Famine in year 2 of a settlement:** founding plots are sown together, so without rotation they all go fallow together, and new land
  needs a surplus year and autumn or winter. Check this first.
- **Big fields rest very long:** a full six-slot field loses 0.6 in two years and needs about ten to recover.
- **Forests may be cleared much faster:** closed fields count as no farmland to `Forests.LandFull`.
- **Poor land is penalised twice** (fertility and soil); mountain and highland fields may not pay.
- L2's earlier risks still stand (see `HANDOFF.md`): woodland bands may never clear a field, small bands may never fill a store past half.

## Next tasks, in order
1. **This stage's commit:** done (`6eddc1c`).
2. **Merge `real-3-soil-and-fallow` into `real-world`** (a fast-forward).
3. **Package L4, herds as animals** (`docs/REAL_WORLD_PLAN.md`), on `real-4-herds` cut from `real-world`.
   - It changes the simulation: `sim/Tests/state_fields.txt` (and `SaveMigrations` if a field is renamed or removed), `resume.ps1`.
   - The dung test is `Tilth.Grazed`: it uses a standing pasture's capacity and must use the herd count instead.
   - The `"herds"` entry booked from nothing is in `ResourceManager.Day`; herd slots are `HerdSlots` / `RoughLandHerdSlots` in
     `JobManager.cs`; herd numbers for the picture go through `LiveSim.ReadWorked`.
   - Herd yields go through `Sites.Ripeness`, which only cuts cropland.

## Open, to raise with the owner
- When the deferred land testing is to be run. Neither D1's nor L3's picture has been looked at.
- From R0: food workers above the band (check before S2); the 3 `Climate_zones...` test failures (decision 100).
