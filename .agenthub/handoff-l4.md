# Handoff: Hex Zoom. "Real world" plan: L4 (herds as animals) is built, untested; next is its merge, then package L5

**Written:** 2026-12-17 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`, **public**).
You need no memory beyond this file and the ones it names. (Earlier handoffs: `.agenthub/handoff-l3.md`, `handoff-d1.md`,
`handoff-l2.md`, `handoff-l1.md`, `handoff-r0.md`, `handoff-alive1.md`.)

## Rules
- **`docs/GOD_BUILD_RULES.md` applies:** work without asking questions, log choices in `docs/DECISIONS.md` (next number: **150**),
  commit by file name, never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- **Push nothing. Don't touch `main`.** (The global rule about pushing finished stages to `main` does not apply: the sim is private.)
- **Leave uncommitted, and don't discard:** the modified `godot/art/*.png.import` files, `.agenthub/`, `TODO.md`,
  `orchestration/`. Untracked `godot/**/*.uid` files are Godot's own; leave them too.
- **Testing of the land packages is deferred** (owner's instruction for L1, L2, D1, L3 and L4). What must be tested, and what is
  unsure, is collected under **"Land checks to do"** in `HANDOFF.md`. Add later packages' checks there. For L5 follow its own
  brief; if the brief is silent about tests, keep deferring and say so.
- AgentHub sessions: don't use the question box. Put a decision in the reply with options and a recommendation, and end the turn.
- If anything is run that could open a window, use `tools\hidden.ps1`.

Then read `CLAUDE.md`, the top of `HANDOFF.md` (with "Land checks to do"), `docs/REAL_WORLD_PLAN.md` sections 0-3, 9 and package L5,
`docs/REAL_WORLD_TARGETS.md`, `docs/REAL_WORLD_BASELINE.md`, `docs/DECISIONS.md` 106-149.

## Where things stand
- Branches, all local: `real-world` (`6eddc1c`, the integration branch: R0, L1, L2, D1, L3) -> `real-4-herds` (checked out).
- L4 is two commits: `4e64386` (code) and `b87b497` (documents: decisions, checks, handoff and notes).
- `HANDOFF.md` and `docs/REAL_WORLD_PLAN.md`, updated with this handoff, are committed (`92c5d6b`).

## What L4 built
- **`sim/Races/Settlements/Herds.cs`** (new): all the herd rules and numbers. `Herds.Month` runs from the monthly lambda in
  `RaceSystem.cs`, after `Tilth.Month` and before the races' months. Births in spring, murrain in summer, winter losses, culling and
  driving of surplus, taming from the tile's game, gift or purchase from another pasture, strays on unworked land.
- **State:** `Herd` (`Animals`, `Species`, `Age`, `Carry`) on `TileStock.Pasture.Herd` (null on fields and camps);
  `HealthManager.Murrains`. `sim/Tests/state_fields.txt` edited by hand. No new statics or subscriptions.
- **Yields:** `Sites.Ripeness` gives a herd job its share of animals (`Herds.Share`), so gathering, `JobYield` and job choice follow.
  Three herder slots of one yield each (`JobManager.HerdSlots`, `RoughLandHerdSlots`); herders without animals are sent home.
- **Land:** a pasture is wanted, or given to founders, only where it will have animals (`Herds.Promise`).
- **Ledger:** new material `livestock`; herd food, hides and wool are booked "from the herd". "From nothing: herds" is gone (hunters'
  hides are still "from nothing: hunters").
- **Dung:** `Tilth` counts the animals on the tile and beside it.
- **Picture:** `LiveSim.HerdByte` -> B of the settlements' part of the folk texture (`FolkMap`) -> `godot/works.gdshaderinc` draws
  0-5 beasts a small hex, of the herd's kind.

## Test status
| Check | Result |
|---|---|
| `dotnet build dotnet/HexZoom.Net.sln -c Release` | 0 errors |
| `dotnet build godot/HexZoomGame.sln` | 0 errors |
| One hidden start of the game on a copy of `god-world.json` | no `SHADER ERROR` |
| **The herd code** | **never run**: the start loaded no history |
| `dotnet test`, a history, pictures, `realism.ps1`, `resume.ps1`, `compare.ps1` | nothing run |

`compare.ps1` still fails anyway (decision 101). Histories saved before L4 are refused (the new fields have no migration, on purpose:
the plan says old saves don't matter).

## Decisions (`docs/DECISIONS.md` 139-149)
- **139:** a herd is on the pasture site; cattle, sheep and goats, pigs, horses (`horseback_riding`); one species a pasture; unknown
  animals (square maps) are tamed as sheep.
- **140:** taming takes one young animal a month from the tile's game while under half full; needs `animal_taming`.
- **141:** a pasture under a quarter full is stocked from a herd within 30 tiles: free within a race, bought from another. Instant;
  not in the market's yearly figures.
- **142:** 8 animals a slot; surplus is driven to another pasture of the settlement, else butchered for meat and hides.
- **143:** births 10% cattle and horses, 20% sheep, 25% pigs (x1.2 selective breeding); murrain 3% a year, 30-50% lost (crowded: twice
  as likely, +10%); under 90 days of food at winter's start loses 15%, 40% after a poor harvest; unworked herds lose 40% a year.
- **144:** herder yield = slot yield x animals on the slot / 8 x 0.5-1 by grown share; under 2 animals is no work; three slots
  (0.3, rough 0.35).
- **145:** new pasture only where there will be animals; a pasture with animals is never lost to neglect.
- **146:** hides and wool follow the herd (wool from sheep only). **147:** dung 0.03 x animals / 8, at most 1.
- **148:** the picture's herd byte (L4 changed a shader because its brief asked for the picture). **149:** built without testing.

## Main risks
- **Herds may start very slowly or not at all:** one tamed animal a month, and a pasture with no game and no herd nearby stays empty.
- **Winters may bite too often:** small bands may often hold under 90 days of food; cattle grow 10% and lose 15%.
- **Less herd food while herds are small,** which may hurt the settlements that leaned on herding.
- **Speed:** the monthly herd pass and `Herds.HasSpare` walk the land.
- **L3's risks still stand** (founding plots all fallow together in year 2; see `HANDOFF.md`), as do L2's.

## Next tasks, in order
1. **This stage's commit:** done (`92c5d6b`).
2. **Merge `real-4-herds` into `real-world`** (a fast-forward).
3. **Package L5, decay and return to wild** (`docs/REAL_WORLD_PLAN.md`), on `real-5-decay-and-wild` cut from `real-world`.
   - **It must reset a site's `Peak` when land goes wild.** Nothing resets it today, and the picture draws every slot between
     `Capacity` and `Peak` as a ruin (`LiveSim.SlotStates`), so lost slots would keep showing as ruins for ever. `Site.Ruined`,
     `LiveSim.ReadWorked` and `LiveSim.HerdByte` also read `Peak`.
   - It changes the simulation and needs D1's picture states in the same stage (`LandState` already has Neglected, Scrub and
     YoungForest): `state_fields.txt`, `resume.ps1`; a renamed or removed field needs a line in `SaveMigrations`.
   - It replaces the decay in `Sites.Month`, which now keeps a pasture alive while it has animals. L5 says a pasture without a herd
     is neglected at once and a herd without pasture dies off (today `Herds.Month` drives or butchers it, or lets it stray).

## Open, to raise with the owner
- When the deferred land testing is to be run. None of D1's, L3's or L4's pictures has been looked at.
- **`realism.ps1` columns still missing:** for L3, fallow share of cropland and tiles abandoned for exhaustion; for L4, herd growth,
  herders' share of food and the worst winter. Both packages' acceptance checks need them.
- From R0: food workers above the band (check before S2); the 3 `Climate_zones...` test failures (decision 100).
