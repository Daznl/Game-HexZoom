# Plan: land, towns and cities that follow real-world rules

**Status:** a plan, written 2026-12-17 by Claude (Sonnet 5.5) with the owner. **Built so far:** R0, L1, L2, D1, L3, L4, L5, L6 and L7 (quick tests done, long checks not; `HANDOFF.md`, "Land checks to do"; decisions 106-186). **S1** is built, untested (decisions 187-192; `HANDOFF.md`, "Town checks to do"). **S2** is built, untested (decisions 193-198). **S3** is built, untested (decisions 199-207). **S4** is built, untested (decisions 208-213). **S5** (214-223) and **D2** (224-230) are built, untested. It replaces `docs/REAL_LAND_PLAN.md`.
**Asked for by the owner:** a settlement starts from nothing, and after that everything follows real rules. Fields, pastures and camps are
built, cost resources and time, and stay until there is a real reason for them to go. Towns and cities should stop being game tiers
(Camp, Village, Town, City, Great City) and behave like real settlements. Old saves don't matter, as long as saving and loading work.

Each work package below is written to become one orchestrator stage (`orchestration/*.json`: `new-session`, `create-branch`, `instruct`,
`wait-for-worker`, `handoff`, `commit`, `merge-branch`, `close-session`). Section 9 says how.

---

## 0. Why this plan exists, and what went wrong before

1. **The old game had a design for this and it was never built.** `God-Simulator-Rebuilt/race-progression/docs/BUILDING_PLAN.md` lists Fields,
   Orchard, Pasture / pens, Irrigation ditches, Quarry, Mine, Fishing camp, Hunting lodge, Drying racks as buildings with a technology, a
   cost, labour, a placement rule and the jobs they open. `God-Simulator-Rebuilt/docs/HANDOFF.md` lists resource phases 4-7: game, fish and
   herds as animals; the farming year; tired soil; spent settlements emptying into ruins. `sim/Races/Buildings/buildings.json` has housing,
   workplaces and civic buildings only: **no land buildings at all**. The old design is the template. It is old and gets some things wrong
   (fields "labour only", no pace limit, no fallow), so each package says what changes.
2. **Today's land is free jobs.** A "field" is a job on a tile; `JobManager.BalanceFoodWorkers` moves workers between tiles every month.
   Nothing is built, so nothing stays. The "alive" stage 1 drew those jobs as small hexes, which is why the picture flickered.
3. **A first attempt (branch `alive-3-built-land`, decision 101) added `Site` records on `TileStock` and ordered land through a shortcut**
   (`Sites.Order`: wood from the store, labour from whoever worked the slot). It proved the idea (5 seeds, 150 years: about 21,000 people
   against 26,600, no extinctions) but it bypasses the builders, ignores seasons and surplus, and its starting land was too generous.
   Package L1 rebuilds it on the existing building machinery. Commits `97d2d9c` (Vulkan), `50154ab` and `a1f86a2` are kept as the base.
   An uncommitted sketch of L1 in the working tree is to be discarded (`git restore`), not merged.

## 1. Binding rules for every package

- Follow `docs/GOD_BUILD_RULES.md` (private sim; **push nothing, never touch `main`**; log every choice in `docs/DECISIONS.md`, numbered from
  102). `God-Simulator-Rebuilt` is read-only. Never change `..\HexZoomWorld\world.json`.
- Leave uncommitted: the 48 `godot/art/*.png.import` changes and the untracked `.agenthub/`, `TODO.md`, `orchestration/`. Commit by file name.
- **Tests must not show windows:** `tools\hidden.ps1`. Match the check to the change; long runs only before a merge.
- The renderer is Vulkan (`forward_plus`), because the NVIDIA OpenGL compiler rejects the map shader. Don't switch it back.
- Old saves are not read. A package that changes simulation state rewrites `sim/Tests/state_fields.txt`
  (`$env:HEXZOOM_WRITE_STATE_FIELDS = 1`) and keeps `sim\reference\resume.ps1` passing (a history saved and resumed is byte for byte the
  uninterrupted one). New statics go in `SimState.cs`; new subscriptions in `PlanetHistory.Begin`.
- **`sim/reference/compare.ps1` is expected to fail** for packages that change the simulation. Each such package says so and **freezes new
  reference histories** at its end (section 2).
- Shader shapes are tables of parts, traced by one loop (decision 99). The folk texture's per-small-hex field has 8 values, all used.
- Display packages change no simulation state. Simulation packages change no shader (they hand the picture what it needs through
  `LiveSim`/`FolkMap`, and the display package draws it).

## 2. The measuring stick (built first, used by every package)

Realism is judged by figures, not by eye alone. Package R0 builds these once; every later package reports the same table.

**The run.** `hexzoom history --world <god-world.json copy> --years 150 --seeds 1,2,3,4,5 --pictures no`. It takes about 5-10 minutes for five
seeds on this PC. The world is `..\HexZoomWorld\god-world.json` (copy it; histories are written beside the output folder, never into the
world). The reference numbers to beat, from the last good build before this plan (`a1f86a2` lineage, wide founding land) are recorded by R0.

**The table** (per seed and as a mean, at years 25, 50, 100, 150): people, settlements, races extinct, famines, deaths by hunger, and the
figures below. `sim/Planet/` already writes `timeline.csv`; R0 adds the columns it lacks.

| Figure | Real-world target (order of magnitude; the owner may change it) | Why |
|---|---|---|
| Food-producing share of workers | 60-80% before iron tools and the plough; 50-70% after | Early farmers fed about 1.2-1.5 people each (themselves and a little more); the sim's first slot feeds about 3, so far too many people are free to do other work |
| Land worked per person | 0.3-1.0 "slot-equivalents" a person; no jump when a town is founded | Land grows with people, not in steps |
| Sustained population growth, after year 30, per settlement | at most about 1.5-2% a year, with short bursts after good harvests | Pre-industrial growth over long spans was far lower than the sim's early 5%+ |
| Fallow share of cropland | 0% for hoe gardens with long forest fallow; a half (two-field) or a third (three-field) with `crop_rotation` | |
| Herd growth | 10% a year cattle, 20% a year sheep/goats, minus losses | |
| Urban share (people in tier 3+ settlements) | under 15% before `trade_routes`; up to 25% after | Cities need a large surplus |
| Urban births against deaths | below replacement before `sanitation` and `wells`; kept up by arrivals | Real cities were population sinks |
| Time from founding to first harvest | one growing season at least; first-year yield about half | |
| Years from abandonment to scrub / young forest | 5 / 20 | |

**Pictures.** `godot/tests/work_shots.gd` on a saved history (a world opens on its latest one). Same town, same angle, at years 5, 15, 40,
100. One picture of three towns of different ages. R0 adds a `--year` option so a saved history at each year is available (save with
`--save-at 5,15,40,100`).

**Acceptance habit.** A package is accepted when: the build is clean; the listed tests pass; the 5-seed table shows no extinctions beyond what the
package says to expect and no figure moving the wrong way without a logged reason; the pictures are in `..\HexZoomWorld\real-<id>-pictures\`;
`resume.ps1` passes; the decision is logged.

## 3. Map of the packages

```
R0 measuring stick
 |
 +-- L1 land as buildings --- L2 pace and capital --- L3 soil and fallow --- L4 herds as animals --- L5 decay and return to wild --- L6 shocks
 |                                    |                                                                   |
 |                                    +--- S1 size from the food hinterland ---- S2 specialists from surplus
 |                                                                              |
 |                                                                              +--- S3 functions from need --- S4 logistics and limits --- S5 decline, capitals, founding
 |
 +-- D1 draw built land      (after L1; redone by L3/L5 for fallow, scrub, ruins)
 +-- D2 draw settlements by what they have (after S3)
 +-- L7 other land uses (camps, fishing, logging, mines, quarries; after L5)
```

- **Order is serial for anything that changes the simulation** (L1-L7, S1-S5): they share `JobManager.cs`, `ResourceManager.cs`,
  `Settlements.cs` and `buildings.json`, and merge conflicts there are costly. Run them one at a time, each merged before the next starts.
- **Parallel is safe** for R0 (harness only) alongside nothing else, and for the display packages D1/D2 alongside a *different* simulation
  package, because they touch only `sim/Planet/FolkMap.cs`, `godot/*.gdshaderinc`, `godot/tests`. Each D package starts from the merged
  state of the package it depends on.
- The integration branch is **`real-world`**, cut from `alive-3-built-land` (`a1f86a2`). Each package branch is cut from `real-world` and
  merged back into it. `main` is untouched.

---

# Package R0 - the measuring stick

**Branch** `real-0-measuring-stick`. **Depends on** nothing. **Size** S (one session). **Changes the simulation:** no.

**Goal.** Make every later package comparable: one script that runs the five seeds, prints the table in section 2, and saves it; frozen
reference numbers; the pictures harness gets a year.

**Read first.** `docs/GOD_BUILD_RULES.md`, `sim/Planet/` history code (`hexzoom history`), `sim/Races/Diagnostics/TimelineRecorder.cs`,
`sim/reference/compare.ps1` and `resume.ps1`, `godot/tests/work_shots.gd`.

**Do.**
1. `sim/reference/realism.ps1 -World FILE -Seeds 1,2,3,4,5 -Years 150 -Out DIR [-Label NAME]`: builds, runs the seeds (in parallel, as separate
   processes, one history each), then writes `DIR\realism-NAME.md` with the table. Columns not in `timeline.csv` today are added to
   `TimelineRecorder` (read-only metrics): farmers' share of workers, slots standing, urban share, urban births and deaths. Metrics read the
   sim and never change it.
2. Run it on `a1f86a2` (the base) and write the result to `docs/REAL_WORLD_BASELINE.md`, together with a one-line note of the
   figures that are furthest from the section 2 targets (expected: farmers' share, growth, urban share).
3. `work_shots.gd`: add `--save-at` support through the existing `hexzoom history --save-at`, and a `--picture-set towns` that shoots the three
   most different towns. Pictures go to `..\HexZoomWorld\real-<id>-pictures\`.
4. Write `docs/REAL_WORLD_TARGETS.md`: the section 2 table as the owner's agreed targets (a place the owner edits).

**Files.** `sim/reference/realism.ps1` (new), `sim/Races/Diagnostics/TimelineRecorder.cs`, `godot/tests/work_shots.gd`, `docs/REAL_WORLD_BASELINE.md`,
`docs/REAL_WORLD_TARGETS.md`.

**Acceptance.** `realism.ps1` runs end to end and prints the table for base; running it twice on the same build gives identical numbers
(determinism); no simulation behaviour changed (`compare.ps1` passes on the base, because only metrics were added).

**Report.** The baseline table; any figure that can't be measured yet and why.

---

# Track L - the land

## Package L1 - land as buildings

**Branch** `real-1-land-buildings`. **Depends on** R0. **Size** L. **Changes the simulation:** yes (every history changes; `compare.ps1`
fails by design; freeze new references at the end).

**Goal.** Fields, gardens, pasture and camps are real buildings. A settlement that wants more land starts the building; its builders raise it
from its wood; it stands on the tile afterwards. A new settlement starts with almost nothing.

**Read first.** `sim/Races/Buildings/` (`Building.cs`, `BuildingCatalogue.cs`, `HousingPlanner.cs`, `TownPlanner.cs`, `BuilderWorkforce.cs`,
`buildings.json`), `sim/Races/RaceCreation/RaceInfrastructure/BuildingManager.cs` (`StartHouse`, `ProgressBuilding`, `PayForWork`,
`CompleteConstruction`), `sim/Races/RaceCreation/Occupation/JobManager.cs` (`Refresh`, `BalanceFoodWorkers`, `Workable`), `sim/Core/MapData/TileStock.cs`,
`sim/Races/Settlements/Land.cs`, `docs/DECISIONS.md` 101, `God-Simulator-Rebuilt/race-progression/docs/BUILDING_PLAN.md` (the Ancient table).

**Design.**
1. **A "Land" category in `buildings.json`** with two new fields: `site` (`field`, `pasture` or `camp`) and `slots` (worker slots it adds). The
   catalogue check (`BuildingCatalogue.Parse`) learns the category and requires a valid `site` and `slots > 0`. Land is not a house, workplace
   or civic building, so `TownPlanner` and `HousingPlanner` ignore it except where a rule below says so.
2. **Starting entries** (costs are starting values; R0's baseline decides the first tune):

   | id | name | site | slots | requires | wood | labour (builder stamina-days) | builders |
   |---|---|---|---|---|---|---|---|
   | `camp` | Camp | camp | 2 | none | 20 | 60 | 2 |
   | `garden_plot` | Garden Plot | field | 2 | none | 10 | 140 | 3 |
   | `field` | Field | field | 3 | `agriculture` | 20 | 280 | 3 |
   | `pasture` | Pasture | pasture | 3 | `husbandry` | 100 | 250 | 3 |

   (`BUILDING_PLAN.md` made fields labour-only and +30%; here a field costs fencing wood and a lot of labour, and gives no bonus until L3.)
3. **A `Site` record per tile and kind** on `TileStock` (field, pasture, camp): `Capacity` (slots standing), `Raising` (slots under construction),
   `Peak` (most it ever had), `IdleMonths`, `BuiltYear`. It is on the tile's stock so it outlives any settlement, and the generic save
   serializer saves it with no extra code.
4. **Jobs gate on sites.** A job for a slot is workable only if `slot < Capacity` (`JobManager.Workable`). `IsOpen` is untouched, so
   `ExplorationManager`, `Forests.LandFull` and founding decisions still count unbuilt land as capacity and behave as before.
   Wild gathering (fish, wood, ore, stone) needs no site yet (L7).
5. **`LandPlanner`** (new, `sim/Races/Buildings/LandPlanner.cs`), run from `HousingPlanner.Update` before `TownPlanner`. `BalanceFoodWorkers`
   leaves the best wanted slot in `Town.WantsLand` (the best unbuilt slot when it beats the best standing one by `BuildMargin` 1.25 or none
   stands free); the planner starts the land building for it with `BuildingManager.StartHouse`, records the tile on the `Construction`
   (`TileX`, `TileY`), and adds to `Site.Raising`. It chooses the unlocked kind with the most slots (then least labour) whose wood the settlement
   can pay (`MaterialCheck`). Limits: one land building under way per settlement plus one per 200 people; none while a slot of the same site is
   being raised.
6. **Builders build it.** `BuilderWorkforce` and `HousingPlanner.Update` already staff any `Construction`; land goes **before houses** in the
   order (people eat before they are housed). `TownPlanner`'s site cap excludes land so workplaces aren't starved.
   `BuildingManager.CompleteConstruction` calls `Sites.Raised`: slots stand, `Raising` falls, `Peak` and `BuiltYear` are set.
7. **Founders.** A new settlement starts with its **best three plots** within 2 steps, **one slot each, of each use the race can already do**
   (a pasture only if the race knows `husbandry`). Ranking is by first-slot yield, ties by coordinates (determinism). Nothing else is built.
8. **Decay stays minimal here:** a site not fully staffed for 36 months loses its top slot (the staffed ones are not touched). L5 replaces
   this with real decay.
9. **The picture reads the sites** (`LiveSim.ReadWorked`), standing slots only, so it no longer flickers. Ruins are not drawn (D1/L5).
10. **Wood.** `Forests.Month` already raises its wood target for building sites' owed wood; extend `owed` with land constructions so a
    settlement short of wood fells more before it builds more.

**Files.** `sim/Races/Buildings/{BuildingCatalogue.cs,Building.cs,HousingPlanner.cs,TownPlanner.cs,LandPlanner.cs,buildings.json}`,
`sim/Races/Settlements/{Sites.cs,Town.cs,Forests.cs}`, `sim/Races/RaceCreation/RaceInfrastructure/BuildingManager.cs`,
`sim/Races/RaceCreation/Occupation/JobManager.cs`, `sim/Core/MapData/TileStock.cs`, `sim/Planet/LiveSim.cs`, `sim/Tests/` (new `LandBuildingTests`),
`sim/Tests/state_fields.txt`, `docs/DECISIONS.md`.

**Tests to add.** Catalogue loads and rejects a land building with no site. A settlement that wants land starts exactly one land building,
pays its wood as it goes (ledger books balance: `LedgerTests` passes), and the slots stand only when it completes. Founders get at most
3 plots and 1 slot each. A save made while a land building is under way resumes and finishes it (`resume.ps1`).

**Acceptance.** 5 seeds, 150 years: **no extinctions**, mean people within 25% of the baseline (the first attempt's 21,155 against 26,640 is the
bar to beat), builders' time on land logged. Pictures at years 5, 15, 40: year 5 shows one or two plots by the huts, year 15 a handful, never
a ring. `resume.ps1` passes. New reference histories frozen.

**Not in scope.** Pace limits, seasons, soil, herds (L2-L4). Do not tune for realism here beyond avoiding extinction.

---

## Package L2 - pace and capital

**Branch** `real-2-pace-and-capital`. **Depends on** L1. **Size** M. **Changes the simulation:** yes.

**Goal.** Land grows the way a real settlement's does: outward, nearest first, no faster than hands and tools allow, paid for by a surplus,
in the right season, with the first harvest a year later. Wild food carries a young or hungry town.

**Read first.** L1's report, `sim/Races/RaceResourceManager/ResourceManager.cs` (`Season`, `SeasonFoodMultiplier`, `HarvestFactor`, `Day`,
`YieldBonus`), `sim/Races/Settlements/TownFood.cs`, `JobManager.cs` (`FoodSlots`, `ForageSlots`, `Terrain.Fertility`), `Forests.cs`,
`technologies.json` (`seed_gathering`, `tree_planting`, `agriculture`, `plough`, `iron_working`, `crop_rotation`, `the_wheel`).

**Design.**
1. **Outward order.** A land building may start only on a tile that is within one step of the settlement or of a tile where this settlement
   already has a standing site of the same kind (plots join up). The `LandPlanner` candidate list is filtered with the grid
   (`race.Grid.Neighbours`, never hand-written square maths: `GridUseTests`).
2. **Hands and tools cap new land a year.** `capacity_per_year = workers_in_food * clearing_rate(tech)` where `clearing_rate` is slots of new land one
   food worker can open a year: 0.10 with only `stone_tools`; 0.15 with `agriculture`; 0.25 with `plough`; 0.30 with `iron_working`; +0.05 with
   `the_wheel` (carts bring fencing). The planner keeps a running yearly allowance per settlement and starts nothing beyond it. Starting values; R0
   figures set the final ones so land per person stays in the target band.
3. **Surplus before expansion.** A settlement starts new land only if, over the last 12 months, `FoodState.MonthProduced >= 1.1 * MonthNeeded`
   in at least 6 of them *and* the store is above half capacity. Starting only after a comfortable harvest. A town in deficit starts none.
   **Since decision 184** (seed 1 starved for land): a surplus is 3 months of 12 with a quarter-full store, the clearing rates of
   item 2 are three times those above, and a full store no longer lowers the food target.
4. **Hunger means wild food, not new land.** When the store is below 25% of capacity, `BalanceFoodWorkers` prefers hunting, foraging, fishing
   and herd slots that need no building (the camp and wild "game"/"forage" jobs) and does **not** call for land. This is the real "eat the seed
   corn" behaviour. Check that a founding band survives its first two years on wild food alone (the two extinctions seen with tight founding
   were exactly this); if not, raise the founding store's days (`ResourceManager.StartingFoodDays`) or the forage slot yield, and log it.
5. **Seasons.** Land buildings progress only in autumn and winter (months 6-11; `ResourceManager.CurrentSeason`): `ProgressBuilding` gives zero
   work to a land construction in spring and summer (the builders stay on houses). Wood for it is paid as the work goes, as now.
6. **First-harvest lag and yield.** A newly completed slot sets `Site.ReadyYear = year + 1` (completed in winter, sown in spring). Jobs on slots with
   `year < ReadyYear` yield nothing for crops; the first full year yields 50%, then 100% (a `Site.Maturity` 0, 0.5, 1). Camps and pasture have no lag
   (pasture has a herd lag in L4).
7. **Woodland.** Clearing a wooded tile (tiles where `JobManager.Wooded`) costs 2x labour and gives its standing wood to the settlement's
   store as it is cleared (`Forests` already fells it; the garden or field is allowed on a tile only when `TileStock.Forest == Cleared`).
   Remove the stamp where `ClearAround` marks wooded neighbours of a new settlement as cleared for free: they start as woodland and are cleared by
   the same labour (a founding band lives on its first plot and clears more).
8. **Reporting:** `LandPlanner` logs each start with its reason ("surplus year", "hunger: none started") to `explorationManager.Log` for the history panel.

**Files.** `LandPlanner.cs`, `Sites.cs`, `TileStock.cs` (`Site.ReadyYear`, `Maturity`), `JobManager.cs`, `ResourceManager.cs`, `BuildingManager.cs` (season
gate), `Forests.cs`, `buildings.json` (woodland multiplier as a field `woodland: 2.0`), tests, decisions.

**Tests.** A deficit town starts no land; a surplus town starts at most the yearly allowance; nothing progresses in summer; a slot completed in winter
yields 0 until the next autumn and 50% the year after; a tile outside one step of any standing site is never chosen.

**Acceptance.** 5 seeds: **no more than one extinction in 65 races and none in 3 seeds** (expected cost: slower growth; the report states it);
land per person inside the target band at years 25/50/100; no step when a town is founded (picture at year 5 and 15 shows 1-2 plots, then slow
growth). A sustained growth figure goes in the report even if it fails the 1.5-2% target; the owner decides what to loosen. Pictures years 5, 15,
40, 100.

---

## Package L3 - soil and fallow

**Branch** `real-3-soil-and-fallow`. **Depends on** L2. **Size** M. **Changes the simulation:** yes.

**Goal.** Cropping tires the soil; resting restores it; herds dung it. Fallow is a state, not a ruin.

**Read first.** `TileStock.Soil` (a field that exists and is unused: "fields that are cropped every year tire (later phase)"),
`sim/Races/Settlements/Land.cs`, `ResourceManager.Day`, `JobManager.Refresh` (yields), `technologies.json` (`crop_rotation`, `plough`, `mills`),
`God-Simulator-Rebuilt/docs/HANDOFF.md` phase 6.

**Design.**
1. **Soil index** `TileStock.Soil` in 0..1, starting at the terrain's fertility (`Terrain.Fertility`, cap 1). A crop slot's food yield is multiplied by
   `0.4 + 0.6 * Soil`.
2. **Tiring:** each crop year a worked field slot costs `0.05` soil (0.03 with `plough`-turned soil, since deeper working restores structure; 0.02 with
   `crop_rotation`). Applied monthly in autumn from the days actually worked.
3. **Resting:** a tile not cropped in a year regains `0.04` (fallow), `+0.03` if a standing pasture is on the same tile or beside it with a herd
   (dung, from L4's herd count; until L4 use the pasture's `Capacity`), capped at the terrain's fertility.
4. **Fallow as the rule:** without `crop_rotation` a field is cropped 2 years and then left fallow until soil is back above 0.8 (long fallow, as slash and burn
   gardens did), so a settlement needs several times the land it crops. With `crop_rotation` a **half or third of the field slots on a tile rest
   each year** by rotation: `FallowShare = 0.5` for `crop_rotation`, `0.33` with `crop_rotation` and `selective_breeding` (dung and fodder crops). The jobs that
   would be on a resting slot are closed for the year (`Job.Closed`, as `Forests` already does); resting slots are not ruins and keep their `Capacity`.
5. **Display data for D1:** `LiveSim.ReadWorked` also reports, per tile, fallow slots and the soil band (tired, middling, rich) for the picture.

**Files.** `Land.cs`, `TileStock.cs`, `JobManager.cs`, `ResourceManager.cs`, `Sites.cs`, `LiveSim.cs`, tests, decisions.

**Tests.** Soil falls with cropping, recovers fallow; rotation closes the right share of jobs; ledger unchanged (soil is not a material); save/resume byte
for byte.

**Acceptance.** 5 seeds: no extinctions; fallow share in the section 2 band per technology level; tiles abandoned for exhaustion are rare (reported). Pictures
of one tile across years 20-60 (a sequence) showing soil falling and fallow.

---

## Package L4 - herds as animals

**Branch** `real-4-herds`. **Depends on** L3. **Size** L. **Changes the simulation:** yes.

**Goal.** Pasture is only as good as its herd, and a herd is an asset that is bought or bred, grows slowly, can die, and gives food, hides and wool. This
removes the "herds from nothing" leak in the ledger (`Ledger.FromNothing(... "herds" ...)` in `ResourceManager.Day`).

**Read first.** `FOOD_REALISM_PLAN.md` ("Herds") and `HANDOFF.md` phase 4 in the old repo, `sim/Races/Settlements/Land.cs` (wild game as animals), the
ledger (`WorldLedger`, `Ledger`), `sim/Races/Work/TradeCatalogue.cs` (hides, wool), `technologies.json` (`animal_taming`, `husbandry`, `selective_breeding`,
`horseback_riding`, `weaving`, `tanning`).

**Design.**
1. **`Herd`** on a pasture site: `Animals` (a count), `Species` (cattle, sheep/goats, pigs; horses with `horseback_riding`), `Age` mix as a single float.
   Stock comes from **taming wild animals on the tile** (`animal_taming`: takes game from the tile's `TileStock.Game`, booked as game out, herd in) or by
   **trade/gift** from another settlement (market). It is never created from nothing.
2. **Growth.** Yearly: cattle +10%, sheep/goats +20%, pigs +25%, `selective_breeding` +20% of those; limited by pasture capacity
   (`Capacity * 8` animals a slot to start; tune in R0 figures) and by winter fodder: if stored food or hay is short in winter the herd loses 15%, and 40% in a
   hard winter (`HarvestFactor` poor).
3. **Yield.** Food from the herd is a share of its number (milk and meat, culled so the herd stays stable), `hides` and `wool` go to the settlement's store as
   trade materials (`TradeMaterial`), booked in the ledger as "from the herd". Replaces the `HerdSlots` fixed yields: the herders' slots now work the herd.
4. **Disease.** A herd can fall to a murrain: loses 30-60% in the year, more when crowded (animals per slot above a threshold). Hooks into `HealthManager`.
5. **Dung** feeds the soil (L3).
6. **Display data:** animals per pasture, for D1 (more sheep drawn for more animals; the shader already draws herds in pastures).

**Files.** `Sites.cs`/new `Herds.cs`, `TileStock.cs`, `Land.cs`, `ResourceManager.cs`, `JobManager.cs` (herd slots), `Ledger.cs`, `TradeCatalogue.cs`, `HealthManager.cs`,
`LiveSim.cs`, tests, decisions.

**Tests.** The ledger has no "from nothing: herds" entry any more and `LedgerTests` passes for 150 years; herd growth follows the table; a poor harvest cuts it; a
herd cannot exceed pasture capacity; save/resume.

**Acceptance.** 5 seeds: herd growth in band; no race wiped out by herd collapse (report the worst winter); herders' food share reported. Pictures: a pasture
at years 30 and 60 with different herd sizes.

---

## Package L5 - decay and return to wild

**Branch** `real-5-decay-and-wild`. **Depends on** L4. **Size** M. **Changes the simulation:** yes. **Also needs** D1's picture work in the same stage (it adds the
new states to the folk texture; see D1).

**Goal.** Land left unworked does not vanish on a timer: fallow becomes scrub, then young forest, then wild again. Rebuilding costs less than new land.
Replaces L1's minimal decay.

**Design.**
1. **States of a site, per slot:** `Standing` (staffed), `Fallow` (resting by rotation, L3), `Neglected` (unstaffed), `Scrub` (after 5 years neglected; costs 40%
   of new to bring back), `Young forest` (after 20; costs 80%, needs clearing again), `Wild` (the site is gone; the tile's `Forest` returns to `Kept` and its
   wood regrows by `Land`'s existing logistic curve).
2. **Timers** are counted in `Site.NeglectYears`, reset when staffed. Staffing is read from the jobs as L1 does, monthly. A pasture without a herd (L4) is
   neglected immediately; a herd without pasture dies off.
3. **Raising again** uses `Site.Peak`: the cost factor is by state (above). The planner prefers raising scrub land that was already ours over new tiles
   at the same yield.
4. **Camps** are seasonal: a camp whose game has been hunted out (`Land.WorthHunting` and `HuntedThin`) goes straight to neglected, and its timers are 1 and 3
   years.
5. **Display:** the five states are reported per tile for D1.

**Files.** `Sites.cs`, `TileStock.cs`, `Land.cs`, `Forests.cs`, `LandPlanner.cs`, `LiveSim.cs`, tests, decisions.

**Tests.** Timers; cost factors; wood regrows on wild tiles; save/resume.

**Acceptance.** 5 seeds: abandoned land passes through the states; reported counts per state at years 50, 100, 150; no extinction. Pictures: a sequence of one
abandoned tile over 25 years.

---

## Package L6 - shocks

**Branch** `real-6-shocks`. **Depends on** L5. **Size** M. **Changes the simulation:** yes.

**Goal.** Real causes of loss, local not global.

**Design.** (each is a monthly check in a new `Shocks.cs`, driven by `Rng` so it is reproducible per seed; all booked in the ledger and logged as events for
`Chronicle`)
1. **Drought:** replaces the global `HarvestFactor` coin flip with a regional one (a drought hits settlements within N steps of a centre), `PoorHarvestChance` becomes a
   per-region rate by climate (`Rains` layer).
2. **Flood:** river tiles flood in the wet season with a chance by river size; a flood destroys 1-2 slots on those tiles' fields (they go to `Neglected` and the soil
   gains +0.1 silt).
3. **Blight:** a crop disease in one region for 1-2 years: field yield -50% for the species; mitigated by `crop_rotation`.
4. **Raids and war:** where races are in contact and hostile, a raid burns up to a third of a border settlement's fields and kills part of its herd (needs
   the contact/war state the sim has; if there is none yet, this part waits for the war stage and is only the hook). Walls (`palisade`, `fortifications`) cut losses.
5. **Plague** (already in `HealthManager`) now also removes hands: unstaffed land goes `Neglected` (L5), which is the real cause of fallow after a plague.
6. **Hunger drives people off:** a settlement in famine for 2 years sends families to other settlements of the race (a migration the sim does not have; a small
   `Migration` helper that moves a `LivingGroup`).

**Acceptance.** 5 seeds with shocks on: no race wiped out by a single shock; every shock type fires at least once across the seeds (reported); famine count
within +/-25% of before. Pictures: a burned border town.

---

## Package L7 - other land uses

**Branch** `real-7-other-land`. **Depends on** L5 (and D1). **Size** L. **Changes the simulation:** yes.

**Goal.** Fishing, logging, mines, quarries and orchards follow the same rules: built, costed, staffed, neglected, ruined.

**Design.** Land buildings from the old table (re-costed): `fishing_camp` (coastal, `fishing`), `landing` stays civic (docks, S3), `logging_camp` (a camp on a forest tile,
tools), `mine` (wood 150 + depth: a mine is a shaft that deepens; `mining`, the existing ore seams; each shaft slot costs more than the last, and the ore
comes out of the seam only), `quarry` (stone, labour), `orchard` (`tree_planting`: yields after 6 years), `drying_racks` (a store effect, small). Site kinds
extend (`mine`, `quarry`, `fishing`, `logging`, `orchard`) with the same `Site` record. The folk texture's use list already has Logging, Mine, Quarry and
Fishing, so D1 only changes where they come from.

**Acceptance.** 5 seeds, ore/stone ledger balanced (phase 3 of the old resources plan: ore only out of seams; check `LedgerTests`), no extinction, pictures of one mine
and one fishing ground over time.

---

# Track S - towns and cities

## Package S1 - size from the food hinterland; tiers become labels

**Branch** `real-s1-hinterland`. **Depends on** L2 (it needs real surplus). **Size** L. **Changes the simulation:** yes.

**Goal.** A settlement is as big as its land, water, wood and imports can feed. The tier (Camp... Great City) becomes a name derived from what the place is, and
gates nothing.

**Read first.** `sim/Races/Settlements/Settlements.cs` (`Tiers`, `ComfortableSize`, `Overcrowding`, `UpdateTiers`, `RiseTo`, `CanRiseTo`), its users (grep
`Overcrowding`, `ComfortableSize`, `TownLevel`, `MinTier`), `docs/EXPLORATION_AND_SETTLEMENTS.md` (the old repo's copy in `sim/docs` if present), `TownFood.cs`,
`Founding.cs`, `ExplorationManager.cs`.

**Design.**
1. **Carrying capacity.** `Capacity(town) = FoodSupport + WaterSupport + FuelSupport` in people, each real:
   - `FoodSupport = (standing food yield per day of the settlement's sites + imports per day) / (FoodConsumption per person)`, read from
     `TownFood.BaseFoodProductionRate` and the market's inflow (S4 adds transport; until then imports are the existing caravans).
   - `WaterSupport = base 60 + 120 per well (wells, `buildings.json` `well`) + river/coast bonus 200`, so unwatered land stays small.
   - `FuelSupport` = the wood regrowing within reach per year / wood per person per year (`Forests.WoodPerPersonYear`).
   The smallest of the three binds (Liebig), not their sum.
2. **Overcrowding becomes `People / Capacity`** and uses the same penalties already coded (sickness, food, births, accidents). The flat tier `Comfortable`,
   `CapitalFactor` and `RoadsBonus` are deleted.
3. **The tier is derived** (`Settlements.TierOf(town)`) from people and function: Camp under 30; Village 30-120; Town 120-500 *with a market*; City 500-2,000
   *with a market and a defensive work*; Great City 2,000+ *and* a trading harbour or road hub. Used for names, the history panel and the picture only. No technology gate, no
   `RisesAt`, no drop timer. (`TownLevel` is kept as a computed property so existing readers compile; its writers go.)
4. **Founding is by pressure,** not by "can't rise": a settlement above 85% of `Capacity` for 3 years sends settlers to found; ties into S5. (Keep the existing
   `ExplorationManager` site choice; change only the trigger.)
5. **Report** capacity components per settlement in `TileReport` (so the inspector says what limits a place).

**Files.** `Settlements.cs`, `Town.cs`, `TownFood.cs`, `HousingPlanner.cs` (comfortable size use), `ExplorationManager.cs`, `Founding.cs`, `sim/Planet/` (`TownInfo`,
`TileReport`), `GridUseTests` unaffected, tests, decisions. `BuildingDefinition.MinTier` stays and is reinterpreted in S3.

**Tests.** The tier is derived and monotone; capacity is the minimum of its parts; a settlement with no well stays under 60 + river; overcrowding uses capacity;
nothing writes `TownLevel`.

**Acceptance.** 5 seeds: settlement size distribution (reported: how many at each derived tier, at 50/100/150), no extinction, **the biggest settlements sit on rivers or
coasts** (a reported share), famines not worse than before by more than 25%. Pictures: a river city against an inland town.

---

## Package S2 - specialists from surplus

**Branch** `real-s2-specialists`. **Depends on** S1. **Size** M. **Changes the simulation:** yes.

**Goal.** People who do not farm exist because farmers produce more than they eat, not because a tier unlocks jobs. The food share of workers falls into
the section 2 band.

**Design.**
1. **Calibrate food yields.** `JobManager.FoodSlots` first slot (0.7 of a tile's harvest) feeds about 3 people; set it so the **first farming slot feeds 1.3 people**,
   rising with `agriculture` (1.5), `plough` (1.8), `iron_working` (1.9), `crop_rotation` (2.2), `mills` (+0.1 grain processing). Do it through the slot yields and
   the tech modifiers (`TechEffect.FoodYield`), not new code paths. Re-tune wood and ore yields only if R0 shows trades starve.
2. **Non-food jobs open by surplus:** `TradeManager` and `ProfessionManager` read each settlement's `FoodOutlook` and the share of food workers: crafts and
   services open only for the share of workers the surplus can feed (`workers_free = floor((production - consumption) / consumption_per_person)`); the planner
   already uses `Wanted(town, trade)`; cap it by this.
3. **Hunger removes specialists first:** in a deficit, craft and service workers go back to food before anyone starves (`BalanceFoodWorkers` already pulls
   non-food workers when `storeLow`; make it the rule and log it).
4. **Builders and soldiers** count as specialists: the number of builder jobs (`BuilderWorkforce.Capacity`) is capped by the same surplus.

**Acceptance.** 5 seeds: food workers' share in the band (60-80% early); specialists appear only after surpluses (a reported curve); no extinctions; trade volume
and tech pace reported against the baseline (research speed will fall; the owner decides whether to compensate).

---

## Package S3 - functions from need

**Branch** `real-s3-functions`. **Depends on** S2. **Size** L. **Changes the simulation:** yes.

**Goal.** A market, walls, a temple, a granary, a harbour appear because the place needs them, not because it reached a tier.

**Read first.** `TownPlanner.Update` ("Civic buildings, biggest settlements first"), `buildings.json` (civic list and `minTier`), `Market.cs`, `Wealth.cs`,
`HealthManager.cs`, `Chronicle.cs`.

**Design.** Replace "one of each at `minTier`" with a **need score per building** computed monthly per settlement, started when the score passes a threshold and materials
and labour are available:

| Building | Need (starting rule) |
|---|---|
| `marketplace`, `trading_post` | trade volume through the settlement (caravans, exports and imports) above a threshold for 2 years |
| `granary` | winter food gap (the store's days of cover below 90 in autumn for 2 years) |
| `well` | disease deaths above the race median, or no river; `sanitation` later |
| `palisade`, `watch_post`, `fortifications`, `castle` | raid losses in the last 10 years, or contact with a hostile race within reach |
| `temple`, `spirit_lodge`, `chieftains_hall`, `monastery` | surplus above 20% of production for 5 years and the settlement's belief/faith jobs unfilled |
| `landing`, `harbour` | coastal, with fishing or sea trade volume |
| `mill` | grain over a threshold of the settlement's crop food |
| `school`, `scriptorium`, `courthouse` | non-farmer share and writing |

`MinTier` stays as a hint to the display, not a gate. Effects stay as they are (`TownPlanner.Recount`). Each need rule is one small class implementing
`INeed { float Score(RaceManager, Town); }` so a rule is added or tuned in one place.

**Acceptance.** 5 seeds: buildings appear after their need event (reported: the lag from first need to completion); walls follow raids; no civic building in a settlement that
never had the need (a reported count of "unneeded"); no extinction; pictures of two towns with different functions.

---

## Package S4 - logistics and limits

**Branch** `real-s4-logistics`. **Depends on** S3. **Size** L. **Changes the simulation:** yes.

**Goal.** Big cities exist only where food and fuel can be carried to them. Crowding kills.

**Read first.** `Market.cs`, `Travel.cs`, `Roads.cs`, `Founding.cs` (porters), `HealthManager.cs`.

**Design.**
1. **Carrying cost by mode** (relative to a porter = 1): porter 1; pack animal 2 (`animal_taming`); cart on a trail 3, on a road 5 (`the_wheel`, `roads`);
   river boat 15, sea ship 25 (`rafts`, `sailing`). A food import's delivered amount is the amount sent times `1 / (1 + distance * cost_factor)`; the rest is lost to
   porters' own eating and spoilage. `FoodSupport` in S1 uses delivered amounts. This is what limits inland cities.
2. **Urban penalty.** Above `0.6 * Capacity`, births fall and deaths rise (disease by crowding); with `wells` the penalty halves, with `sanitation` it halves again.
   Cities stay population sinks until then, kept up by arrivals (a small `Migration` flow from villages to the settlement that pays best, using `Wealth`).
3. **Fuel limit.** Wood use per person per year and distance to the nearest forest set a fuel cost that raises the city's wood imports; when the
   wood within reach is cut, `FuelSupport` falls and the city shrinks.
4. **Roads matter.** `Roads.cs` roads now change carrying cost, so a trade route between two towns is worth building when volume is high (a need rule in S3's table).

**Acceptance.** 5 seeds: urban births below replacement before wells/sanitation (reported); largest cities on rivers/coasts/roads (reported share); inland
cities rare; no extinction; trade volume and tech pace reported.

---

## Package S5 - decline, capitals, founding by pressure

**Branch** `real-s5-life-cycle`. **Depends on** S4 and L6. **Size** M. **Changes the simulation:** yes.

**Goal.** Places rise and fall for real reasons, and the ends of the life cycle are no longer timers.

**Design.**
1. **Decline.** A settlement that loses its food (land neglected, soil, raids), water or fuel shrinks by famine, plague and emigration, down to nothing; the houses and
   workplaces left standing go to ruin on a timer by material (huts 10 years, timber 25, stone 100; walls 150), with the land going through L5's states. Replaces
   `DropAfterYears`/`LowSinceYear`.
2. **Capitals emerge.** The capital is the settlement with the greatest wealth and surplus that holds the ruler's seat; it can move (a founding story event). The flat
   `CapitalFactor` is already gone in S1; here the capital stops being "the first one" (`StartingTown`), which many readers use: add `race.Capital` and migrate readers
   one by one, keeping `StartingTown` for "where we began".
3. **Founding by pressure and purpose,** with the story logged: land hunger, a clan splitting, a trade post at a river crossing or harbour (`FoundedFor`
   values "land", "ore", "wood", "crowding" exist; add "trade" and "split").

**Acceptance.** 5 seeds: some settlements decline and are abandoned (reported count), none by timer alone; capitals move in some seeds; no extinction beyond reason; pictures of
a ruined town over 30 years.

---

# Track D - the picture

## Package D1 - draw built land

**Branch** `real-d1-built-land-picture`. **Depends on** L1; extended by L3/L5/L7 (it reopens at each). **Size** M. **Changes the simulation:** no.

**Goal.** The picture shows exactly the built land, and later its states, without flicker.

**Read first.** `sim/Planet/LiveSim.cs` (`ReadWorked`), `sim/Planet/FolkMap.cs` (`Share`, `Suits`, `AddUses`, the second half of the folk texture),
`godot/works.gdshaderinc`, `godot/farms.gdshaderinc`, `godot/hex_map.gdshader` (`stands_on`), decisions 98-99 (**shapes are tables of parts**).

**Do.**
1. Feed `FolkMap` from the sites only (L1 did this) and keep the share stable: the same slot always takes the same small hex (the dealing order is by
   slot index, not by hands today).
2. **Widen the folk texture** (the per-small-hex field is 3 bits with all 8 values used): add a **state** field (a second texture row or the alpha of the second half):
   standing, fallow, neglected, scrub, young forest, ruin (L3/L5), and a soil band for fields (L3). Change `FolkMap` and `hex_map.gdshader` together.
3. **Drawing:** fallow = grass-green with stubble; neglected = weeds and a broken fence; scrub = low bushes; young forest = small trees (the existing tree
   shapes at 0.6 scale); ruin = fallen fence and a post. All as parts in groups.
4. **Frame time:** measure `tests/live_frames.gd --saved yes --uncapped yes` at 1600x900 and 2560x1400. Budget: no more than 10% over the stage 2 figures at level 4.

**Tests.** `tests/work_shots.gd`; a test that two builds of the same saved history give the same picture (`FolkMap` determinism).

**Acceptance.** Pictures for each state; frame times; the picture identical across two runs of the same save.

## Package D2 - draw settlements by what they have

**Branch** `real-d2-settlement-picture`. **Depends on** S3. **Size** M. **Changes the simulation:** no.

**Goal.** A settlement is drawn from its derived tier and its real functions (S1, S3), with ruins when declining (S5).

**Do.** `TownInfo.Built` is already the walls/market/temple/castle/mill bitset; add granary, well, harbour, wall state and a ruin state; `towns.gdshaderinc` /
`town_parts.gdshaderinc` draw them as parts in groups. The picture of a Village/Town/City follows the derived tier from S1.

**Acceptance.** Pictures of three towns of different ages; frame times; determinism.

---

## 8. Calibration and the owner's say

The section 2 targets are order-of-magnitude starting values. R0 reports how far the baseline is from them, and **after each package the owner may loosen or tighten
a target** (`docs/REAL_WORLD_TARGETS.md`). A package never "fixes" a failed target by quietly changing another system; it reports and stops, and the decision is
the owner's. Two targets will probably fight the existing game: sustained growth under 2% (the sim grows far faster) and 1.3 people fed per farmer (the sim feeds 3).
Both are in S2 and L2; they are the biggest changes to how the game plays, and the owner should see their pictures and tables first.

## 9. How to orchestrate it

Each package becomes one stage in a new `orchestration/real-world.json`, in the format the existing files use:

```
new-session -> create-branch (real-N-...) -> instruct (the build brief) -> wait-for-worker (the acceptance check)
 -> instruct (final fixes, merge checks) -> wait-for-worker (tests and the table) -> handoff -> commit -> merge-branch (target real-world) -> close-session
```

- **The build brief** (the first `instruct`) is: "Read docs/GOD_BUILD_RULES.md, then docs/REAL_WORLD_PLAN.md sections 0-3 and package X in full, docs/REAL_WORLD_TARGETS.md
  and docs/REAL_WORLD_BASELINE.md, and the previous package's handoff. Build package X exactly as written. Where the plan is unclear, choose, and log the choice in
  docs/DECISIONS.md. Report the table and the pictures."
- **The check** (`wait-for-worker`) is the package's *Acceptance* paragraph, copied. A failed check sends the worker back with the failing figure, not a new design.
- **The final stage step** runs `dotnet test` filtered for the new tests plus `StateGuardTests`, `LedgerTests`, `resume.ps1`, and `realism.ps1` (5 seeds). The full
  `dotnet test` (about 20 minutes, 3 `Climate_zones` failures known) runs only on L1, S1 and the last package.
- **Order:** R0, L1, L2, D1 (parallel with L2 if two workers are free), L3, L4, L5 (+D1 states), S1, S2, L6, S3, D2 (parallel with S4), S4, L7, S5. After L2, S1 can
  also start in parallel with L3 only if the two workers do not touch `JobManager.cs`, `Settlements.cs` or `buildings.json` in the same hours; the safe default
  is serial.
- **Between packages the owner looks** at the pictures and the table (a `wait-for-owner`-style pause is the `handoff` step; if the orchestrator has no pause, run
  one package at a time).

## 10. Open decisions for the owner (answer before the matching package starts)

1. **L1:** build land through the builders (this plan), or let farmers raise their own plots? (Builders are shared with houses; land goes first.)
2. **L2:** hunger means wild food, not new land (this plan). Confirm.
3. **L2/S2:** accept slower growth and fewer specialists as the price of realism (the targets in section 2)? This changes how the game feels the most.
4. **S1:** keep the names Village/Town/City as labels shown to the player (this plan), or remove them?
5. **S5:** a real ruler and tribute (a governance stage) is not in this plan. Add it later?
6. **Calibration:** are the section 2 figures the right ones to judge by, or do you want different ones?
