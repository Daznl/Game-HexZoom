# Handoff: Hex Zoom. "Real world" plan: L5 (decay and return to wild) is built, untested; next is its merge, then package L6

**Written:** 2026-12-17 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`, **public**).
You need no memory beyond this file and the ones it names. (Earlier handoffs: `.agenthub/handoff-l4.md`, `handoff-l3.md`,
`handoff-d1.md`, `handoff-l2.md`, `handoff-l1.md`, `handoff-r0.md`, `handoff-alive1.md`.)

## Rules
- **`docs/GOD_BUILD_RULES.md` applies:** work without asking questions, log choices in `docs/DECISIONS.md` (next number: **159**),
  commit by file name, never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- **Push nothing. Don't touch `main`.** (The global rule about pushing finished stages to `main` does not apply: the sim is private.)
- **Leave uncommitted, and don't discard:** the modified `godot/art/*.png.import` files, `.agenthub/`, `TODO.md`,
  `orchestration/`. Untracked `godot/**/*.uid` files are Godot's own; leave them too.
- **Testing of the land packages is deferred** (owner's instruction for L1, L2, D1, L3, L4 and L5). What must be tested, and what
  is unsure, is collected under **"Land checks to do"** in `HANDOFF.md`. Add later packages' checks there. For L6 follow its own
  brief; if the brief is silent about tests, keep deferring and say so.
- AgentHub sessions: don't use the question box. Put a decision in the reply with options and a recommendation, and end the turn.
- If anything is run that could open a window, use `tools\hidden.ps1`.

Then read `CLAUDE.md`, the top of `HANDOFF.md` (with "Land checks to do"), `docs/REAL_WORLD_PLAN.md` sections 0-3, 9, 10 and
package L6, `docs/REAL_WORLD_TARGETS.md`, `docs/REAL_WORLD_BASELINE.md`, `docs/DECISIONS.md` 106-158.

## Where things stand
- Branches, all local: `real-world` (`92c5d6b`, the integration branch: R0, L1, L2, D1, L3, L4) -> `real-5-decay-and-wild`
  (checked out, not merged).
- L5 is `75f6ae4` (code) and `d51e61d` (documents: decisions, checks, plan status, `CLAUDE.md`). A further documents commit
  (`sim/docs/BUILDINGS.md`) was made with this handoff.

## What L5 built
- **States per slot** (`sim/Races/Settlements/Sites.cs`, `Sites.StateOf`): standing, fallow (L3), neglected after 12 months
  unworked, scrub after 5 years, young forest after 20, wild after 40. Neglected slots still stand; scrub and young forest are
  above `Capacity` and at or below `Peak`; going wild lowers `Peak`, so nothing lingers as a ruin.
- **Counts:** `Site.NeglectMonths` (a list, one per slot) replaces `IdleMonths` and the 36-month decay. A worked slot resets.
- **`Sites.Month`** is now one world-wide monthly pass, called from `RaceSystem.cs` after `Herds.Month`.
- **Bringing back:** 40% (scrub) or 80% (young forest) of new, wood and labour (`Sites.Share`, `Construction.CostShare`,
  `Construction.CostOf`, used by every place that counts wood owed). The planner prefers land let go at the same yield
  (`LandWant.Again`).
- **Back to woodland:** a wild, cleared tile with nothing built is Kept again, its trees and woodland jobs return
  (`Sites.Rewild`, `JobManager.Rewild`). `Forests.Spare` won't clear a forest under 20% of its wood.
- **Camps and pastures:** herdless pasture neglected at once; hunted-out camp 1 / 3 / about 5.5 years; a herd without pasture
  dies (`Herds.Month`, booked "died without pasture").
- **Picture:** `LiveSim.SlotStates` now gives D1's Neglected, Scrub and YoungForest. No shader changed. `LandState.Ruin` is unused.
- `sim/Tests/state_fields.txt` edited by hand (`Site.NeglectMonths`, `Construction.CostShare`). No new statics or subscriptions.
  Older saves are refused (no migration, on purpose: the plan says old saves don't matter).

## Test status
| Check | Result |
|---|---|
| `dotnet build dotnet/HexZoom.Net.sln -c Release` | 0 errors |
| `dotnet build godot/HexZoomGame.sln` | 0 errors |
| Game start / shader check | not run (no shader changed) |
| `dotnet test`, a history, pictures, `realism.ps1`, `resume.ps1`, `compare.ps1` | **nothing tested or run** |

`compare.ps1` still fails anyway (decision 101).

## Decisions (`docs/DECISIONS.md` 150-158)
- **150:** a neglect count per slot, in months (not one `NeglectYears` per site); resting slots and unripe crops keep theirs.
- **151:** 12 months / 5 / 20 / 40 years (the plan gave no wild figure); slots are lost and go wild from the top.
- **152:** decay is one world-wide pass, so extinct races' land ages; land no living race works ignores resting and drops a
  raising.
- **153:** camp and pasture rules, as above; a pasture with a herd a living race works is kept up (145 stays).
- **154:** bring-back costs, counted against the yearly clearing allowance; young forest on former woodland also takes the
  woodland labour factor; neglected land costs nothing.
- **155:** land let go is preferred at equal yield and needn't join standing plots.
- **156:** rewilding, and the 20% rule before clearing again.
- **157:** no shader change needed; ruins are gone (replaces 126).
- **158:** built without tests, histories or pictures.

## Main doubts
- **Young forest may hardly be seen** near living towns: scrub is cheap to bring back, and a slot under a worked one never lapses.
- **One month's work resets a slot**, so barely used land never decays.
- **Camps may churn:** hunted out, scrub in a year, rebuilt when the game recovers.
- **Rewilding changes a race's jobs in mid-history:** watch wood stores, `Forests` and anything counting woodland.
- **Speed:** the decay pass walks every built tile and every race's jobs monthly.
- **Older risks still stand** (L4: herds may start very slowly, winters may bite too often; L3: founding plots all fallow
  together in year 2; L2's): see `HANDOFF.md`.

## Next tasks, in order
1. **This stage's commit:** done (`75f6ae4`, `d51e61d`, and the documents commit made with this handoff). Check `git status`
   shows only the files to leave uncommitted.
2. **Merge `real-5-decay-and-wild` into `real-world`** (a fast-forward). Push nothing.
3. **Package L6, shocks** (`docs/REAL_WORLD_PLAN.md`), on `real-6-shocks` cut from `real-world`. In short: a new `Shocks.cs` with
   monthly checks on `Rng` (regional drought replacing the global `HarvestFactor` coin flip, river floods, blight, raids only as
   far as the sim has contact or war state, plague leaving land neglected, famine sending families to other settlements), all
   booked in the ledger and logged for `Chronicle`. It changes the simulation: `state_fields.txt`, new statics in `SimState.cs`,
   new subscriptions in `PlanetHistory.Begin`.
   - For L6: the L4 winter rule reads `ResourceManager.HarvestFactor` (`Herds.Winter`), so a regional drought must reach it too.
   - L5 has no call for "this slot is now neglected": flood and plague need one (set `Site.NeglectMonths`; a worked slot resets
     to 0 on the next pass, so its workers must be taken off).

## Open, to raise with the owner
- When the deferred land testing is to be run. None of D1's, L3's, L4's or L5's pictures has been looked at.
- **`realism.ps1` columns still missing:** for L3, fallow share of cropland and tiles abandoned for exhaustion; for L4, herd
  growth, herders' share of food and the worst winter; for L5, slots in each state at years 50, 100 and 150. Their acceptance
  checks need them.
- From R0: food workers above the band (check before S2); the 3 `Climate_zones...` test failures (decision 100).
