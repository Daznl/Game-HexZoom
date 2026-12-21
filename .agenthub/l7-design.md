# L7 design notes (2026-12-17, branch real-7-other-land at 6d62649). No code changed yet.

## Sites
- `TileStock`: add `Site Fishing, Logging, Mine, Quarry, Orchard, Racks` and an `AllSites` helper. Add them to `Sites.Kinds`, `Of`, `OfKind`,
  `Sites.Month`, `Rewild`, `Shocks.PlagueLand` (not racks), `LiveSim.ReadWorked`. Edit `sim/Tests/state_fields.txt` by hand.
- `Sites.Of` tags: "fish", "main wood"/"bonus wood", "main ore"/"bonus ore", "luxury resource", "orchard".

## Free hand slots (young settlements are never locked out)
- A `Free` count on `JobManager.TileWork`: leading slots with no Site. 1 for water fish, wood, ore and rare stone; 0 for shore fish and orchard.
- Wood (0.6, 1, 1), ore (0.5, then 4 x 1.0 needing `mining`), stone (0.5, 1, 1 needing `mining`). Keep the min-1 yield on free slots.
- `IsWild` includes "fish" (hungry settlements fish without a camp).

## Buildings (buildings.json, category Land)
- fishing_camp: `fishing`, 2 slots, wood 20, labour 100.
- logging_camp: `stone_tools`, 2 slots, wood 20, labour 80.
- mine: `mining`, 1 slot, wood 150, labour 400. Depth: `Sites.Share` cost x (1 + 0.5 x slot) for the mine.
- quarry: `mining`, 2 slots, labour 300, no materials.
- orchard: `tree_planting`, 2 slots, wood 30, labour 200. `ReadyYear = year + 6`; `Ripeness` applies Maturity to "orchard" too.
- drying_racks: `food_drying`, 1 slot, wood 30, labour 60. +0.02 storage years each in `ResourceManager.Month`, 5 at most; "staffed" if anyone works the tile.

## Ore only from seams
- `Land.Limits` includes ore and rare stone; drop "mined beyond the seam".
- Raise `OrePerPoint` to 1000 and `StonePerPoint` to 500, or seams run out within a few years.
- `WorkedOut(job)`: part of `IsOpen`; send those miners home with the hunted-out hunters; neglect the site at once; check it in
  `BuildingMaterial.Gathered` and `ExplorationManager.NeedsOre`.
- `KeepMiners` uses `IsOpen`: change to `Workable`.

## Planner and jobs
- Fishing camps go through the normal food wants. No `Joins` rule for fishing, logging, mine or quarry.
- Logging/mine/quarry: separate path, one under way per settlement; start when short of the material and the unbuilt slot yields 1.25 x the best
  vacant workable one. Orchard and racks: from surplus (orchard about 1 per 40 people).
- `Forests.Month`: "cutting" counts built or free jobs only; leave unbuilt camp jobs open.
- Exclude "orchard" from `Forests.LandFull`, `ExplorationManager.FoodLandTaken`, `FoundLand` and `LandCandidates`.
- `ClearForest`: wipe the logging site; add orchard work. `SiteMonth`: close spoiled fish jobs. Floods also spoil fishing camps.
- Builder order: food land, logging, houses, rest. Only food-land builders are protected and get `LandPlanner.BuilderPriority`.

## Picture
- `Worked`: replace `Hands` with BuiltLand Logging, Mine, Quarry, Fishing; remove `FolkMap.Share`; place them by `Suits` among free small hexes
  (fishing may take water; mine and quarry may take bare land). No use value is left for orchards or racks: list them in `TileReport` instead.
- Check that `works.gdshaderinc` draws neglected/scrub states sensibly for these uses.

## After building
Build both solutions, start the game once through tools\hidden.ps1 if a shader changed, log decisions from 169, add checks to HANDOFF.md
"Land checks to do", commit by file name.
