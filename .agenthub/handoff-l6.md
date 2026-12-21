# Handoff: Hex Zoom. "Real world" plan: L6 (shocks) is built, untested; next is its merge, then package L7

**Written:** 2026-12-17 by Claude (Sonnet 5.5). **Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (Windows; GitHub `Daznl/HexZoom`, **public**).
You need no memory beyond this file and the ones it names. (Earlier handoffs: `.agenthub/handoff-l5.md`, `handoff-l4.md`,
`handoff-l3.md`, `handoff-d1.md`, `handoff-l2.md`, `handoff-l1.md`, `handoff-r0.md`, `handoff-alive1.md`.)

## Rules
- **`docs/GOD_BUILD_RULES.md` applies:** work without asking questions, log choices in `docs/DECISIONS.md` (next number: **169**),
  commit by file name, never change `..\HexZoomWorld\world.json`, no paid art, God Simulator Rebuilt is read-only.
- **Push nothing. Don't touch `main`.** (The global rule about pushing finished stages to `main` does not apply: the sim is private.)
- **Leave uncommitted, and don't discard:** the modified `godot/art/*.png.import` files, `.agenthub/`, `TODO.md`,
  `orchestration/`. Untracked `godot/**/*.uid` files are Godot's own; leave them too.
- **Testing of the land packages is deferred** (owner's instruction for L1, L2, D1, L3, L4, L5 and L6). What must be tested,
  and what is unsure, is collected under **"Land checks to do"** in `HANDOFF.md`. Add L7's checks there.
- AgentHub sessions: don't use the question box. Put a decision in the reply with options and a recommendation, and end the turn.
- If anything is run that could open a window, use `tools\hidden.ps1`.
- `sim/Races/Diagnostics/` is git-ignored: `git add -f` for any file there, or the whole `git add` command fails.

Then read `CLAUDE.md`, the top of `HANDOFF.md` (with "Land checks to do"), `docs/REAL_WORLD_PLAN.md` sections 0-3, 9, 10 and
package L7, `docs/REAL_WORLD_TARGETS.md`, `docs/REAL_WORLD_BASELINE.md`, `docs/DECISIONS.md` 106-168.

## Where things stand
- Branches, all local: `real-world` (`0aaa833`, the integration branch: R0, L1, L2, D1, L3, L4, L5) -> `real-6-shocks`
  (checked out, not merged).
- L6 commits: `c16b1b3` (code), `980e4e0` (decisions, checks, handoff, plan status, `CLAUDE.md`, food notes), `6d62649`
  (notes on disease, settlements and technology; realism columns).

## What L6 built
- **`sim/Races/Settlements/Shocks.cs`** (new): one world-wide monthly pass, called from `RaceSystem.cs` after `Sites.Month`.
  State is `ShockState` (regions, and a log of the last 2000 shocks) on `RaceDataHolder`; each `RaceManager.shocks` refers to
  it. No new static or subscription.
- **Drought:** regional, in place of the 10% poor-year coin flip and the race-wide drought and blight. Each race keeps a yearly
  0.8-1.2 weather roll. `ResourceManager.Day` and `Herds.Winter` both read `Shocks.DroughtFactor`.
- **Blight:** one crop (`sim/Core/MapData/Crops.cs`, shared with the picture) over a region; `Block` now has `temperature` and
  `rain`, set in `PlanetWorld`.
- **Floods:** spring, river fields; `Site.Spoiled` closes slots for 6 months (`Sites.Spoil`, `JobManager.SiteMonth`).
- **Plague:** unstaffed slots of a town whose outbreak has killed are neglected at once.
- **Famine:** `Town.HungryThisYear` / `FamineYears`; a quarter of households leave (`sim/Races/Settlements/Migration.cs`, also
  used by `Settlements.Migrate`).
- **Raids: only a hook.** The sim has contact but no war or hostility. `Shocks.Hostile` returns false and `Shocks.Raid` is
  empty, with what belongs there written above it. No burnt fields, herd losses or wall effects.
- **Books and events:** `WorldLedger.Tallies`; food "lost to drought" / "lost to blight"; a SHOCKS table in the history report;
  `Chronicle` kinds `Flood`, `Exodus`, `Raid`; the timeline reads the log.
- `sim/Tests/state_fields.txt` edited by hand. Older saves are refused (no migration, on purpose).
- **Removed a test:** `FoodTests.Droughts_and_blights_come_and_technology_softens_them`. What it tested
  (`ResourceManager.Disaster`, the race-wide rolls) is gone and the solution wouldn't build with it. A replacement is owed.

## Test status
| Check | Result |
|---|---|
| `dotnet build dotnet/HexZoom.Net.sln -c Release` | 0 errors |
| `dotnet build godot/HexZoomGame.sln` | 0 errors |
| Game start / shader check | not run (no shader changed) |
| `dotnet test`, a history, pictures, `realism.ps1`, `resume.ps1`, `compare.ps1` | **nothing tested or run** |

`compare.ps1` still fails anyway (decision 101).

## Decisions (`docs/DECISIONS.md` 159-168)
- **159:** shocks are one world-wide monthly pass; state on `RaceDataHolder`.
- **160:** drought by the land's wetness (12 / 8 / 5 / 3% a year), shared among settlements within 8 steps; 1-3 years;
  35-60% loss; `poorHarvest` technology lowers chance and loss.
- **161:** blight 2% a year, 6 steps, 1-2 years, one crop, -50% (-25% with `crop_rotation`).
- **162:** floods in spring, 3% a year per river size, 1-2 slots closed 6 months, +0.1 soil.
- **163:** raids are a hook only.
- **164:** a killing plague neglects unstaffed slots; no extra deaths, no lost capacity.
- **165:** two hungry years running move a quarter of households to the best fed other settlement.
- **166:** tallies and ledger booking. **167:** the shock log and events.
- **168:** built without tests; `state_fields.txt` by hand; the old test removed.

## Main doubts
- **All rates are guesses:** young bands on dry land may starve in an early drought.
- **Flood and blight events** may crowd the feed.
- **Exodus churn:** households may move to a place that then starves.
- **Plague's idle land** also catches slots idle only for the season.
- **Speed:** drought and blight are looked up for every town and field job each day; `Chronicle`, floods and decay walk the land.
- **Older risks stand** (young forest rarely seen, camp churn, slow herds, founding plots fallow together): see `HANDOFF.md`.

## Next tasks, in order
1. **This stage's commit:** done (the three commits above). Check `git status` shows only the files to leave uncommitted.
2. **Merge `real-6-shocks` into `real-world`** (a fast-forward). Push nothing.
3. **Package L7, other land uses** (`docs/REAL_WORLD_PLAN.md`), on `real-7-other-land` cut from `real-world`. In short: fishing
   camps, logging camps, mines (shafts that cost more as they deepen; ore only out of seams), quarries, orchards (yield after
   6 years) and drying racks are built, costed, staffed, neglected and ruined like other land. New site kinds extend the `Site`
   record; the folk texture already has Logging, Mine, Quarry and Fishing uses, and its per-small-hex state values are all used.
   For L7:
   - `Sites.Month`, `Sites.Rewild` and `Shocks.PlagueLand` list `Field, Pasture, Camp` by hand, and `Sites.Kinds` / `OfKind` /
     `Of` name the three: add the new kinds to each.
   - A fishing or logging site should think about flood (only fields flood now) and about bringing back costs.
   - The plan asks for the `LedgerTests` check and pictures in its Acceptance; with testing deferred, follow the owner's brief.
   - Plan section 9 puts S1, S2 before L6 and L7 after S4; none of the S packages is built. The owner has L7 next; its stated
     dependencies (L5, D1) are met.

## Open, to raise with the owner
- When the deferred land testing is to be run. None of D1's or L3-L6's pictures has been looked at.
- **`realism.ps1` columns still missing:** L3 fallow share of cropland and tiles abandoned for exhaustion; L4 herd growth,
  herders' share of food and the worst winter; L5 slots in each state at years 50, 100 and 150; L6 how often each shock fired
  (only in `history.txt`) and famine counts against before. Their acceptance checks need them.
- Raids wait for a war stage, and so does the plan's burned-border-town picture.
- From R0: food workers above the band (check before S2); the 3 `Climate_zones...` test failures (decision 100).
