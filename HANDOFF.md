# Handoff: Hex Zoom

**Written:** 2026-12-11, by Claude (Opus 5.5); last updated 2026-12-18 (Claude Sonnet 5.5), after the land tests and growth tuning, and 2026-12-20 (the owner's first look at the whole build). A fresh session: `.agenthub/handoff.md`.
**Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (GitHub `Daznl/HexZoom`).
**Branch:** see START HERE below.
Since 2026-12-20 the **local** `main` holds all of it (the owner asked for the work not to be left on a branch). `origin/main` is
still at `map-art` (`8972209`): nothing since has been pushed, and the GitHub repo is public.
**The simulation (`sim/`, stage 2):** its square-map maths all sits behind one grid, `sim/Core/Grid/` (`IGrid`, `SquareGrid`, `TileLayer<T>`;
races ask `race.Grid`). `sim/Tests/GridUseTests.cs` fails if hand-written distance, neighbour or edge maths appears in `Core` or `Races`.
`sim/reference/compare.ps1` proves a change left the histories byte for byte alone. Stage 3 added the hex grid behind `IGrid`, `sim/Planet/` (the planet as the races' world, homelands, `PlanetTuning.cs`) and `hexzoom history`; its figures are in `docs/PLANET_BALANCE.md`.
Per the owner's rules, `main` only gets finished stages. God simulator work follows `docs/GOD_BUILD_RULES.md`: never pushed, never on `main`.
**Engines:** Godot 4.6.3 .NET at `C:\Tools\Godot-dotnet\Godot_v4.6.3-stable_mono_win64` (since god simulator stage 1; the standard build
in `C:\Tools\Godot` can't run the game any more), .NET 9 SDK. Python is `py` on this PC (`python` is the
Microsoft Store stub).

**How the owner works:** they say what they want, Claude explains and proposes a plan, they approve it, then Claude
builds. Show pictures of their own world (`hexzoom render`, before and after of the same spots, side by side) before
asking them to look in the game, and open the game for them with the launcher in section 2. They judge by eye; a
technical fix that looks "forced" gets rejected.

## Latest (2026-12-24): crops before herds, variety, Godot 4.8

Branch `feat/crops-before-herds` (local, from `god-river-ways`), decisions 269-285. The game now runs on Godot 4.8 and .NET 10; `tools\play.ps1`
finds the winget install. Land is ranked so that crops take the good ground, and people want four kinds of food. Not judged by the owner yet.
Decisions 277-279 (herds on the fallow, good ground for crops) came after the owner still saw too many pastures.
Decisions 280-285 hold every feature of the civilisations against real life: `docs/CIVILISATION_FEATURES.md` has the list, the verdicts and the figures. Next decision number: **289**.
Decisions 286-288 (2026-12-25, the owner: whatever is realistic): people carry loads up slopes of 200 m a small hex, more slowly the steeper; a town needs a quarter of its workers off the
land; gold deposits run out. Not looked at on screen. Offered, not answered: wayside inns that grow into towns. A world grown with them: `..\HexZoomWorld\real-life-year150`.
Not looked at on screen: raids, clans, the new firewood. Saves made before them load (`herds-on-fallow-year150` played on ten years from a copy: people 2,914 to 3,940, as children now eat less).
New world grown with these rules: `..\HexZoomWorld\herds-on-fallow-year150`, and the one before them `crops-variety-year150` (outside the repository).

Known failing sim tests, all failing on `god-river-ways` too: `CodeReferenceTests` (1), `MarketTests` (3), `PlanetHistoryTests.A_50_year_run`, `ScoutingTests` (2),
`SettlementTests.A_race_short_of_ore`, `TechnologyTests` (2), `TerrainTests.Mountain_fields`. `SettlementTests.Over_a_century` passes again (280).

## START HERE (2026-12-21, evening): moving computer; realism, gold and river paths

**State.** Local `main` holds everything below (fast-forwarded for the move). Nothing has been pushed: `origin/main` is at
`map-art`, and the repo is public, so ask first. Next decision number: see "Latest".

**Since roads on level 4**, each on its own branch, all in `main`:
- `god-gentle-paths` (249-255): steeper-slope cost, herds caught and driven in, farmed fields stay farms.
- `god-lasting-ways` (256-260): footpaths stay where worn and fade (6 years); unused roads break up (40 years); 25 m a step.
- `god-precious-metals` (261-265): gold and silver are their own deposit, job, mine, craft and ornaments.
- `god-river-ways` (266-268): paths and roads run along rivers (drawn on a bank of stones); nobody walks a step over 60 m.

**The owner has judged little of this by eye**, and the riverside paths have never been looked at.

**Open, waiting for the owner's word:**
1. **The 60 m limit is harsh** (the last thing reported): five seeds at year 100 average 1,009 people (1,342 before), 10 of 65
   races die out (none before). Offered: walkers up to 100 m, roads kept at 25 m, footpaths drawn only up to 60 m (not measured).
2. **Gold piles up and the mines stand idle**: at year 150 (before 266) one person was digging, with 746,000 in store.
   Offered: small, very valuable finds, people kept on the mines, and more uses (ornaments, trade, tribute).
3. (Settled by 281-282: a few peoples learn copper by year 150, and ore is left in the ground until wanted.)
4. Upkeep of roads costs nothing. `TODO.md` lists waterfalls (believed done) and farming (done by 251-255; not ticked).

**Tests.** Old failures, the same as before this day's work: Market 3, Technology 2, Scouting 2, SettlementStore partners 2,
Travel 1, Terrain 1, CodeReference 1, Settlement 1-2. The full suite (about 35 min) was last run on 261-265 before its fixes;
after 266-268 only the planet, settlement store, save, state, picture and travel sets ran (save 9 of 9).
`resume.ps1`, `compare.ps1` and frame times were not run.

## Before that (2026-12-21): steep paths and early-life realism

Branch `god-gentle-paths` (from `god-roads-level4`, decisions 249-255); not pushed, `main` untouched, **not judged by the owner**.
Heavier road slope cost, footpaths that bend to level ground, herds caught and driven in, fields stay farms, landing and
quarry take wood. Not looked at on screen. Known failing sim tests are the same ones as before this branch (Market, Scouting,
Technology and others). `resume.ps1`, `compare.ps1`, frame times and road upkeep are not done.

## Before that (2026-12-20, late): roads on the level 4 hexes

**Built** on branch `god-roads-level4` (decisions 243-248), at the owner's word, in place of the two-pass plan: roads are planned
and laid small hex by small hex, and footpaths are drawn that way. **The owner has not judged it yet**: show them
`..\HexZoomWorld\roads-level4-pictures` (`before\` is the old build at the same tiles) or open
`..\HexZoomWorld\roads-level4-year100`. When they approve, fast-forward `main` to the branch (push nothing).
Not checked: the full `dotnet test` (the road, save, picture, ledger and trade sets ran; 3 `MarketTests` fail as they did before),
`resume.ps1`, seeds other than 1. `godot/tests/road_shots.gd` takes the pictures.

**Built today** (branch `road-costs`, fast-forwarded to local `main`; not pushed), decisions 239-242: roads on level 4; roads and
bridges cost labour and wood and are laid step by step; trips have real routes, footpaths wear in, towns build roads to sites
that pay (`sim/Races/Settlements/Roads.cs`, `Tracks.cs`); roads shun slopes, with a climb limit by technology. The owner
likes the roads.

**Gotcha:** the folk texture is four equal parts and then the footpath rows. The shaders find the parts by `track_row / 4`;
using the texture's height for that made all farms and settlements vanish. Anything appended goes after, never between.

**Not checked:** the full `dotnet test` (last run of the road set: 41 tests, then 18 after a one-line fix); frame times since
footpaths (level 4 was already about 25 % slower from decision 239); decision 242's routes never looked at on the map; only
seed 1. `godot/tests/work_shots.gd` line 171 still takes a third of the folk height (likely stale).

**Still free, offered to the owner** ("nothing should be free"): road upgrades by technology, carts, boats and ships, pack
animals, upkeep, and the labour-only buildings (the landing should probably need wood).

**Test worlds:** `..\HexZoomWorld\roads-gentle-year100` (newest rules, year 100), `footpaths-year100`, `look-2026-12-20` (the owner's
copy, year 190; loads).

## Earlier that day: the first look at the whole build

Everything was on local `main`. Start the next piece of work on a new
branch from `main`. Don't push without the owner's yes: it would publish the simulation code.

**The owner played the build** (on a copy of their world, `..\HexZoomWorld\look-2026-12-20`) and these were fixed:
- Camps came and went every month (decision 236). Picture only.
- Farm states looked like different kinds of tile, with fences on neglected fields (237). Before and after:
  `..\HexZoomWorld\farm-states-pictures`.
- Straight cuts across the land near a corner of the flat map (238): the shader took `%` of negative numbers, undefined under
  Vulkan. `..\HexZoomWorld\split-fixed.png`.

The owner has not yet said how 237 and 238 look to them: the game was reopened with them just before this handover.

**Open:**
- **Farm and camp swap, offered, not answered:** a field is drawn as a camp while the people claiming its hex don't farm, and
  as a farm when nobody claims it (`LiveSim.ReadWorked`), so at a border it could flip back and forth. Seen only once, when a
  race learned farming. The fix would be to draw a field by who built it.
- `godot/tests/drive.gd` had one failure, `close: names { "mine": 1 }` (name labels). Not checked whether it failed before.
- The full `dotnet test`, the five seeds, `resume.ps1`, `compare.ps1` and frame times are still not run (below).
- `TODO.md` (untracked, the owner's): waterfalls.
- `sim/Tests/ZzPlaces.cs` (untracked) is a temporary helper: never commit it.

## Before the owner's look (2026-12-18)

**Package D2 is built** (decisions 224-230), the last package of the plan: settlements show their granary, well, landing or
harbour and walls going up, declining ones show roofless houses and rubble, and abandoned ones stay drawn as ruins. Both
solutions build and one hidden start showed no `SHADER ERROR`; **none of it has been looked at or tested**. Next: merge into
`real-world`, then the last stage on `real-town-checks`: the town and land checks below, once.

**Package S5 is built** (`4bd42d7`, decisions 214-223): failing settlements lose households, empty ones are abandoned and
their buildings fall by material, the capital can move (`race.Capital`), and founding also serves trade and a clan splitting
off. It builds; nothing has been run.

**Package S4 is built** (decisions 208-213): food loses part of each load on the way, by the mode that carries it
(`sim/Races/Settlements/Transport.cs`), towns are unhealthy from 60 % full and are kept up by arrivals, fuel counts hauling and
bought wood, and a busy trade route gets a road. It builds; nothing has been run.

**Package S3 is built** (decisions 199-207): civic buildings, and the workplaces in the plan's table, are raised where a
settlement needs them (`sim/Races/Settlements/Needs.cs`), not by tier. It builds; nothing has been run. No walls, watch post or
castle can appear until raids exist (204).

**Package S2 is built** (`2fd5ba6`, decisions 193-198): a first field two steps out feeds 1.3, and crafts, services and
builders beyond the first 3 exist only as far as surplus food feeds them. It builds; nothing has been run, and its yields
work against the growth tuning of 184-186. A fresh session: `.agenthub/handoff.md`.

**Package S1 is built** (`647fb86`, decisions 187-192): a settlement holds the smallest of what its food, water and fuel support,
overcrowding is people over that, the tier is only a name, and founding starts from pressure. It builds; nothing has been run.

The land section of the real-world plan (R0, L1-L7, D1; decisions 102-181) is built, and now has its quick tests (`sim/Tests/`:
`LandBuildingTests`, `SoilAndDecayTests`, `HerdTests`, `ShockTests`, `LandPictureTests`). They, `StateGuardTests`, `LedgerTests` and
`GridUseTests`, `LandTests` and `JobTests` passed at their last runs (`fee8d94` to `8ea4d0f`). One bug was found and fixed (decision 182: founding bands arrived to scrub). The full `dotnet test`, the five
seeds and the pictures have not been run, and the pictures of D1 and L3-L7 have never been seen.

**Growth was loosened on 2026-12-18** (decisions 184-186; seed 1 only). At year 150: 4,392 people and 25 settlements, 17 of them
of tier 3 or more, the largest 443, none extinct, median settlement growth 1.8% a year (before: 1,528, 19, 5, one extinct). The
baseline's five-seed mean is 16,135. Outcomes swing by a few hundred people and an extinction or two with any small change, so the
five seeds are needed before trusting the figures. Wood stores are fixed (about 150,000 in all).

**Still missing for the checks:** `realism.ps1` lacks
columns for L3 (fallow share, exhausted tiles), L4 (herd growth, herders' food share, worst winter), L5 (slots in each state), L6 (how
often each shock fired; `history.txt` has the SHOCKS table) and L7 (how many of each camp, mine, quarry, orchard and rack; seams
worked out).

### Town checks to do

**Quick tests done** (2026-12-18, branch `real-town-checks`, decisions 231-234). `TownTests`, `NeedTests` (with
`NeedHistoryTests`), `LogisticsTests`, `LifeCycleTests` and two more `LandPictureTests` passed with the land tests,
`StateGuardTests`, `LedgerTests`, `GridUseTests`, `LandTests`, `JobTests`, `HousingTests` and `ResourceNeedsTests` (126 of 126).
`state_fields.txt` is rewritten. Where the lists below ask for those tests or that rewrite, it is done; the five seeds, the
pictures, `resume.ps1`, `compare.ps1`, frame times and the full `dotnet test` are not. Other older tests (`SettlementTests`,
`FoundingTests`, `ScoutingTests` and more) have not been run and some are likely to fail on the new rules. Trade and split
foundings are tested for what they log and for the split's size, not for `WhyFound` choosing them.

**Seed 1, 150 years** (no crash). Years 25 / 50 / 100 / 150:
- Before S1: 108 / 284 / 1,386 / 4,392 people; 6 / 14 / 18 / 25 settlements; largest 443; 112 famines; none extinct.
- Towns with 231: 109 / 275 / 1,127 / 5,576; 6 / 12 / 34 / 78; largest 280; 376 famines; Serrulia extinct in year 97.
- Towns with 231 and 232: 109 / 292 / 1,222 / 6,655; 6 / 12 / 40 / 98; largest 252; 371 famines; Zephyra extinct in year 148.

To judge over five seeds: many more and smaller settlements, three times the famines, and 3 places of tier 3 or more against 17.
**Zephyra** (desert, seed 1): under S2 a field there is worth less than hunting, so the band hunts; in a drought (years 24-30)
it lost 10 to hunger and fell from 20 to 12, and among so few close relatives births stopped by year 60. Not changed
(decision 234).

**D2, settlements drawn by what they have** (branch `real-d2-settlement-picture`, decisions 224-230): built, builds, shader
compiles (start with no history loaded), **never seen**.

To run:
- `dotnet test` for `LandPictureTests`, `LiveSimTests`; a `FolkMap` test still to write: a ruin claims nothing, is in `Ruins`
  not `Towns`, excludes uses from its small hexes, and two builds of one saved history give the same texture.
- Pictures (`tests/work_shots.gd`, a newly saved history; `god-y130` predates the state changes, so expect it to be refused): three towns
  of different ages; a town with well and granary; landing and harbour on a coast and on a river; walls (none are built until
  raids exist, so paint the case in a test); a declining town; a ruin just abandoned and 30 years on, near, at level 3, 2.
- Frame times: `tests/live_frames.gd --saved yes --uncapped yes` at 1600x900 and 2560x1400. The town loop went from 11 to 17
  groups and six landmarks; budget 10 % over stage 2 at level 4.
- Determinism: the same save gives the same picture twice.

Unsure about:
- Sizes and crowding of up to six landmarks on a one-small-hex village; a camp's waterside adds a second hex of tents.
- Which way a jetty faces on screen (level 4 sides are taken to match `side_way`, as on level 3), and whether it reads over
  the ragged shore.
- A ruin may hide worked land of a neighbour on its hex: its small hexes are kept from uses for as long as it stands.


**S1, size from the food hinterland** (branch `real-s1-hinterland`, decisions 187-192): built, builds, **nothing run**.

To run:
- `dotnet test`: rewrite `sim/Tests/state_fields.txt` first (`Town` and `TownFood` gained and lost fields). The old tier test was
  removed from `SettlementTests`; others only had `new Town` calls updated. Expect failures where a test assumes tiers
  (`TileInspectorTests` once made a village by number; `HealthTests` assumes a village holds 120).
- New tests from the plan: the name is derived and monotone; capacity is the smallest of its parts; no well means at most
  60 plus the waterside 200; overcrowding uses capacity; nothing writes `TownLevel`.
- 5 seeds: how many settlements of each name at years 50, 100, 150; no extinction; biggest on rivers or coasts (share
  reported); famines not over 25 % worse. Pictures of a river city against an inland town.
- `resume.ps1`, `compare.ps1` (new references), and the game: the inspector's "Can support" lines.

Unsure about:
- **Food support follows the workers**, not the land: farmers aim at 1.25 times need, so a well-fed place sits near 80 %
  full and founding may start rarely, or often where the target is just missed. A food shortfall now also counts as crowding.
- **Treeless places** have no fuel and stay at 30, with full crowding penalties. Grassland and desert races could die of it.
- **Water:** inland with no `wells` technology holds 60; wells cost ore, so a place with none stays at 60 or 260.
- **Big places may never appear:** a City needs a market and walls; 2,000 inland needs about 15 wells and forest enough.
- **Penalties bite harder** than before: the old camp held 40 and the capital half again.
- **Markers** on the map follow the name month by month and may flicker at 30, 120 or 500 people.
- **Houses** go to the place with most room by capacity, which may be one with no food to spare for newcomers to grow.

**S2, specialists from surplus** (branch `real-s2-specialists`, decisions 193-198): built, builds, **nothing run**.

To run:
- `dotnet test` (rewrite `state_fields.txt` first: `Job.FieldYield`). Expect failures where a test assumes the old yields or
  `foodYield` values (`TechnologyTests`, `TravelTests`, perhaps `FoodTests`, `JobTests`, `TradeTests`, `HousingTests`).
- New tests: a first field two steps out gives 1.3, and the technology steps; no craft or service job without a surplus,
  and never more than it feeds; a deficit moves specialists back to food before anyone starves; 3 builders with no surplus;
  a new settlement still raises its first field and hut.
- 5 seeds: **extinctions first**; food workers' share (60-80 % early); specialists against surplus by year (needs a column
  in `RealismRecorder`, not written); trade volume and technology pace against the baseline; people against decision 184.
- `resume.ps1`, `compare.ps1` (new references).

Unsure about, from arithmetic only:
- **It may starve or stall.** About three quarters of people work and all eat, so a food worker must bring in about 1.6 to
  break even with 80 % of them on food, and farmers aim at 1.25 times need. Fields give 2.2 one step out, 1.3 at two.
- **Little new land:** the surplus year of decision 184 will be rare, so the growth tuning is largely blocked.
- **Few specialists**, so few healers (more disease), toolmakers (lower yields), traders and research.
- **Hunting and fishing** now beat farming by far.
- **Capacity** (S1) follows food brought in, so more places will be overcrowded.
- If it fails, the dials are `JobManager.FirstFieldFeeds` and the `foodYield` values.

**S3, functions from need** (branch `real-s3-functions`, decisions 199-207): built, builds, **nothing run**.

To run:
- `dotnet test` (rewrite `state_fields.txt` first: `Town.Needs`, `NeedState`, `NeedRecord`, `TownFood.FishFood`; new static
  `Needs.Rules`). Expect failures where a test assumes civic buildings by tier or a workshop for guards, merchants, officials,
  shamans, teachers and so on without its need (`BuildingTests`, perhaps `TradeTests`, `ProfessionTests`, `SailingTests`).
- New tests: each rule's score on either side of its threshold; a need is recorded once, with its finishing day; no building
  in `Needs.Rules` stands without a record; a palisade follows `Needs.Raided`.
- 5 seeds: how many of each building, the lag from first need to completion, buildings without a need (none), no extinction.
  `realism.ps1` needs columns for these first. Voyages from islands (docks now need fishing or boat trade).
- Pictures of two towns with different functions. `resume.ps1`, `compare.ps1` (new references).

Missing: raids (`Shocks.Raid` is empty, `Shocks.Hostile` always says no), so walls never follow from anything yet.

Unsure about, from reading the code:
- **The thresholds are guesses** (`Needs.cs`): trade 10 a month, fishing 5 people, mill 60 people, 10 who don't farm.
- **Temples, shrines and halls may never come:** a fifth of surplus for five years is rare with S2's yields.
- **Granaries everywhere** once known (202), and a well at once in every dry new camp.
- **Fewer docks,** so shorter and riskier voyages for coastal races until fishing or boat trade builds up.
- **Fewer Towns by name** until a market is earned (some years of trade); no City or Great City without walls.

**S4, logistics and limits** (branch `real-s4-logistics`, decisions 208-213): built, builds, **nothing run**.

To run:
- `dotnet test` (rewrite `state_fields.txt` first: `Town.Linked`, `CrowdStrain`, fuel fields, `NeedState.Routes`,
  `RouteTraffic`, `Caravan.Share`). Expect failures in `MarketTests` (food arrives short, no carrying price on food, ranges
  replaced) and perhaps `LedgerTests`, `HealthTests`, `BuildingTests` (`Needs.Rules` now has `road`, not a building).
- New tests: each better mode delivers more of the same load; food support counts only what arrives; the ledger balances
  with "lost on the way to market" and "burnt for fuel"; strain is 0 under 120 people or 60 % full and halves with `wells`
  and again with `sanitation`; arrivals go to the best purse with spare work; a busy route gets one road; `GridUseTests`.
- 5 seeds: urban births per death before wells and sanitation (under 1); largest settlements on rivers, coasts or roads
  (share); how rare big inland places are; loads by carrying mode (needs a column); roads laid for trade; no extinction;
  trade volume and technology pace against the baseline.
- `resume.ps1` (the water cache and road walks must give the same after a load), `compare.ps1` (new references).

Unsure about, from reading the code:
- **Thresholds are guesses:** 0.05 lost a tile, 20 loads for a road, 0.4 % arrivals, strain 0.5 births and 1.0 illness.
- **River boats** may join almost any two river towns (one connected network, however long the way round), and are charged by
  the straight distance.
- **Towns may die out**: strain, S1 crowding and too little spare work for arrivals together.
- **Fuel burning** spends wood that the settlement's own woodcutters then cut again, which may wear its forests down.
- **Speed:** road walks and need figures are worked out monthly; not timed.

**S5, decline, capitals, founding by pressure** (branch `real-s5-life-cycle`, decisions 214-223): built, builds, **nothing
run**.

To run:
- `dotnet test` (rewrite `state_fields.txt` first: `Town` life-cycle fields, `Building.EmptyMonths`,
  `BuildingManager.Ruins`, `RaceManager.capital` and `CapitalSince`, `ExplorationManager.lastTradePostYear`, two new
  `ExploreReason` values). Expect failures where a test founds with a band under 40, or reads `StartingTown` for the capital.
- New tests: a starved settlement empties and is abandoned, a fed one never is; a new camp gets 5 years; huts, timber,
  stone and walls fall in 10, 25, 100 and 150 years; the ledger balances across an abandonment (`LedgerTests`); the last
  settlement is never abandoned; the capital moves past the margin, not within it, and at once when empty; trade and split
  foundings log their purpose.
- 5 seeds: settlements declining and abandoned (count, none by timer alone); seeds where the capital moves and how often;
  foundings by purpose; no extinction beyond reason. `realism.ps1` needs columns for these.
- `resume.ps1` with saves holding a ruin, a moved capital and a founding under way; `compare.ps1` (new references).
- Pictures of a ruined town over 30 years. An abandoned town leaves the map; only the inspector tells of its ruins until
  package D2 draws them.
- The game: the events feed ("abandoned", "becomes the capital"), a ruin's tile in the inspector, the Races panel's capital.

Unsure about, from reading the code:
- **All thresholds are guesses** (`LifeCycle`, `Capitals`, `ExplorationManager`).
- **Churn:** people leave a failing place, `Migrate` or a famine exodus may still bring some back once it recovers, and new
  camps may be founded where one was just abandoned.
- **The capital may jump** to a small rich place with a big surplus.
- **Abandonment frees land** that other settlements retake with new jobs; watch the job lists and `Sites` slot numbering.
- **Split and trade camps** may stay empty if no one has cause to move there.

### Land checks to do

To run:
- `dotnet test` in full (about 20 minutes; 3 `Climate_zones` failures are known).
- `sim\reference\resume.ps1`, including a save made while a land building is under way.
- `sim\reference\realism.ps1 -Label l1` (5 seeds): **no extinctions**, mean people within 25% of the baseline, and builders' time on land
  (`builder_jobs` and `land_builder_jobs` in `realism.csv`).
- Pictures at years 5, 15, 40 (`work_shots.gd --year`, never yet run): one or two plots by the huts, then a handful, never a ring.
- Open the game: the technology panel's Land heading, a tile's "Being built" line, loading a save.
- Freeze new reference histories (this also repairs `compare.ps1`).

Unsure about, from reading the code:
- **Too slow for big towns:** one land building a month a settlement at most (decision 109).
- **Houses starved of builders:** land is staffed first and the builder pool is small (3 + 1 per 15 people), shared by all settlements and
  set monthly. A finished land building's builders are not moved to a house until the next month. Watch `homeless`.
- **Land blocked by houses:** `MaterialCheck` counts wood owed to other sites, so a house stalled for wood can stop a settlement
  starting a field. A land building stalled for wood also blocks its site and counts to the limit.
- **Founders' food:** three one-slot plots, and a camp now holds one worker, not one forager and one hunter (decision 108).
- **Slots lost and rebuilt:** slots nobody can use are lost after 3 years (decision 111); check towns don't keep rebuilding them.
- **Moving house:** `Settlements.Migrate` counts unbuilt slots as work going spare (`IsOpen`, unchanged), so people may move to a
  settlement where the work isn't built yet.
- `HousingTests` and `TechnologyTests` were not run against the new category of building.

**Seen in the one-seed runs** (`hexzoom history`, seed 1, 150 years, no crash):
- Xylara died out in year 141, 97 years after arriving: a band that never passed about 21 split into two camps and died of old age
  with food in store. Not from hunger. Founding from a band that small may want a floor (towns section, S5).

**L2, pace and capital** (where it differs from the L1 lines above, this counts: several plots may start in a month, decision 120).

To run:
- **Does a founding band survive its first two years on wild food?** Try each race, several seeds, and a homeland that is all woodland.
  If not, raise `ResourceManager.StartingFoodDays` or the forage slot yield, and log it. (Seed 1 lost no band early; one seed only.)
- `resume.ps1` with a save during a woodland plot and with a field not yet
  harvested.
- `realism.ps1 -Label l2`: at most one extinction in 65 races and none in 3 seeds; land worked per person 0.3-1.0 at years 25, 50 and
  100; report sustained growth even if over 1.5-2% a year.
- Pictures at years 5, 15, 40, 100: 1-2 plots by year 5 and 15, then slow growth, no jump at a founding.

Unsure about, from reading the code:
- **Woodland bands may never clear:** with forage camps only, 3 surplus months and a quarter-full store (decision 184) may not happen.
- **Small stores:** a store holds at least 5,000, so a quarter of it can be far more than a small band ever saves, and no land starts.
- **Camps may rarely be built:** hungry towns forage without them, and hunger starts no land.
- **Too slow:** land is wanted only when food falls short, but started only after a surplus year and only in autumn and winter.
- **Forest clearing** (`Forests`) now yields up to fifty times more wood a clearer a day than before; watch wood stores and trade.
- **History panel:** every plot started and each hungry settlement's year is logged; it keeps only 200 events, so these may crowd out others.
- **Speed:** `JobManager.LandCandidates` walks every worked tile for each settlement short of food, monthly.

**D1, drawing built land** (branch `real-d1-built-land-picture`, decisions 124-129; display only).

To run:
- **Nothing has been seen:** open a history and look at the built land. `FolkMap.Build` with sites has never run.
- `tests/live.gd` (the history must be unchanged) and `drive.gd`.
- `tests/work_shots.gd` pictures at years 5, 15, 40, 100; the same save twice gives the same picture in the game.
- The states the sim can't produce yet (fallow, neglected, scrub, young forest) and the soil bands: force them in
  `LiveSim.SlotStates` and picture each, near (level 4) and far.
- A slot keeps its small hex as more is built and as a settlement grows.
- `tests/live_frames.gd --saved yes --uncapped yes` at 1600x900 and 2560x1400: at most 10% over stage 2's level 4 figures. This file
  has only stage 1's.

Unsure about, from reading the code:
- Slots past a kind's own places (3 field, 2 pasture, 2 camp) can move, and big tiles don't show all their slots.
- Ruins never go away until rebuilt (decision 126); decay may litter the map with them.
- Trees of a tile cleared for a plot still stand on its other small hexes.
- A saved year from before L1 is refused, so `test-histories\god-y130` needs making again.

**L3, soil and fallow** (decisions 130-138; `sim/Races/Settlements/Tilth.cs`).

To run:
- `resume.ps1` with saves during a long fallow and during a rotation.
- 5 seeds, 150 years: **no extinctions**; fallow share by technology (0% hoe gardens with long fallow, a half or a third with
  rotation); tiles abandoned for exhaustion rare. `realism.ps1` needs columns for fallow slots and soil first.
- Pictures of one tile across years 20-60: soil falling, fallow fields, the three bands, and a resting garden before agriculture.

Unsure about, from reading the code:
- **Famine in year 2 of a settlement:** its founding plots are sown together, so without rotation they all go fallow together
  (decision 133), and new land needs a surplus year and autumn or winter. This is the biggest risk.
- **Big fields rest for very long:** a full six-slot field loses 0.6 in two years and needs about ten to recover (decision 131).
- **More forest clearing:** closed fields count as no farmland to `Forests.LandFull`, so woodland may be cleared much faster.
- **Poor land** is penalised twice, by fertility and by soil (decision 130); mountain and highland fields may no longer pay.
- **Extinct races' fields** recover but no longer take turns, and their jobs are not reopened.

**L4, herds as animals** (decisions 139-149; `sim/Races/Settlements/Herds.cs`).

To run:
- `resume.ps1` with saves in a winter and with
  herds on several pastures, `compare.ps1`'s references still to be frozen.
- 5 seeds, 150 years: **no race wiped out by herd collapse**; herd growth in the 10-25% band; report the worst winter and herders'
  share of food (`realism.ps1` needs columns for these first).
- Pictures: one pasture at years 30 and 60 with different herd sizes; pigs, horses and sheep told apart.

Unsure about, from reading the code:
- **Herds may start very slowly:** one tamed animal a month, none of it grown, and many pasture tiles have no game. A race
  without game under its pastures has no herd at all.
- **Winters may bite too often:** under 90 days of food at the start of winter may be common for small bands; cattle grow 10%
  and lose 15%.
- **Less herd food than before** while herds are small, and more when three herders replace two.
- **Horses** are only food and hides; riding doesn't use them.
- **Extinct or departed owners:** strays are lost, not returned to the wild game.
- **Speed:** `HasSpare` and the monthly herd pass walk the land; check long runs.

**L6, shocks** (branch `real-6-shocks`, decisions 159-168; `sim/Races/Settlements/Shocks.cs`).

To run:
- `ChronicleTests`, `resume.ps1`
  with saves during a drought, a blight and a flood's 6 months, `drive.gd` and `tests/live.gd`.
- 5 seeds, 150 years: **no race wiped out by a single shock**; every shock but raids fires at least once (the SHOCKS table in
  `history.txt`); famine count within 25% of before; `realism.ps1 -Label l6`.
- Pictures of a flooded field and a plague's idle land. The plan's burned border town waits for raids.

Unsure about, from reading the code:
- **More or fewer bad years than before:** the rates are guesses, and young bands on dry land may starve in an early drought.
- **Flood and blight events** may crowd the feed; floods repeat on the same river every few springs.
- **Exodus churn:** households may move on to a place that then starves, and arrive homeless in winter.
- **Plague's idle land** also catches slots unworked only for the season.
- **Speed:** blight and drought are looked up for every field job and town each day.

**L7, other land uses** (branch `real-7-other-land`, decisions 169-178).

To run:
- `LandTests`, `BuildingTests`, `TechnologyTests`, `JobTests` (not run since L7), `resume.ps1` with saves while a mine and an orchard are going up, `drive.gd`, `tests/live.gd`.
- 5 seeds, 150 years: **no extinctions**; wood and ore stores against before; seams worked out; how many of each are built
  (`realism.ps1` needs columns first).
- Pictures of one mine and one fishing ground over time, and a logging camp. Frame times.

Unsure about, from reading the code:
- **Less wood early:** by hand is 0.6 of the old yield, and a camp waits for autumn. Houses may stall.
- **Fishing bands:** beyond the first place on the water, boats and shore fishing now need a camp, built only after a surplus.
- **Ore:** slower than before (no ore from nothing), and ten times the seam may be too much or too little.
- **Mines may not be built:** while free surface places beat the shaft's margin, or miners stay at the surface.
- **Orchards** may rarely be planted (surplus, allowance), and racks do little while stores sit at the 5,000 floor.
- **More sites a tile:** save files and the monthly passes grow.
- **Picture:** resource slots can move when their neighbours are built over.
- **Picture, to look at (179-181):** nothing of it has been seen. Orchards young and bearing, drying racks, logging and fishing
  camps neglected, scrub and young forest (on water too), neglected orchards; near (level 4) and far. Fourth use bit: check no
  orchard or rack reads as another use. A hex with more kinds than free small hexes leaves the later ones out. Frame times
  (`tests/live_frames.gd`), and the same save twice gives the same picture.

**L5, decay and return to wild** (decisions 150-158; `sim/Races/Settlements/Sites.cs`). Where the L1-L4 lines above speak of the
36-month decay or of ruins, this counts.

To run:
- `resume.ps1` with saves while a slot is being
  brought back, with scrub on the map, and across a tile going back to woodland.
- 5 seeds, 150 years: **no extinctions**; count slots in each state at years 50, 100 and 150 (`realism.ps1` needs columns first).
- Pictures: one abandoned tile over 25 years (neglected, scrub, young forest), and a wild one; `drive.gd` and `tests/live.gd`.

Unsure about, from reading the code:
- **Young forest may hardly be seen** near living towns: scrub is cheap to bring back; and a slot under a worked one never lapses.
- **Seasonal work:** one month's work resets a slot's count, so barely used land never decays.
- **Camps may churn:** hunted-out camps go to scrub in a year and are rebuilt when game recovers.
- **Rewilded tiles** change a race's jobs in mid-history: watch wood stores, `Forests` and anything counting woodland.
- **Speed:** the decay pass walks every built tile and every race's jobs monthly.

## Before L1: package R0, the measuring stick

**The work now is `docs/REAL_WORLD_PLAN.md`:** land, towns and cities that follow real-world rules, in packages. It is built on
`alive-3-built-land` (land that is built and stays, decision 101; settlements drawn as houses; Vulkan). `real-world` is the integration branch.
**Package R0, the measuring stick, is built** (`418ca41`, decisions 102-105) and merged into `real-world`. Then came L1, land as
buildings. `.agenthub/handoff.md` has the detail. Push nothing; leave `main` alone.

- `sim\reference\realism.ps1` gives the realism figures (5 seeds, about 6 minutes), judged by `docs/REAL_WORLD_TARGETS.md`, against
  `docs/REAL_WORLD_BASELINE.md`.
- **`sim\reference\compare.ps1` fails since decision 101**: its references are from before built land. Until new ones are frozen (L1),
  compare its `-Keep` output between a clone of the earlier commit and the repo.
- `sim/.gitignore` ignores `diagnostics/`, so a new file in `sim/Races/Diagnostics` needs `git add -f`.

## Before that: working regions (2026-12-14, branch `alive-1-working-regions`, on `god-13-farms`)

**Next, in order:** merge this branch into the local `god-simulator` (a fast-forward; it carries all the stacked work since `731bb7c`), then
stage 2 of `docs/ALIVE_PLAN.md` on a new branch from there. Push nothing; leave `main` alone.

**Stage 1 of `docs/ALIVE_PLAN.md`, working regions, is built and waits on the owner's verdict** (decisions 98-100). Pictures: `..\HexZoomWorld\alive1-pictures`. Test history (year 130 of `god-world.json`, seed 1, read only; copy it before use):
`..\HexZoomWorld\test-histories\god-y130`. The same save is in `god-world.histories`, so the game opens that world on it.

Frame times, ms, `live_frames.gd --saved yes --uncapped yes`, biggest settlement tilted, before -> after:

| | 1600x900, 4 looks | 2560x1400, 4 looks | 2560x1400, 2 looks | 2560x1400, 1 look |
|---|---|---|---|---|
| Level 3 | 8.4 -> 10.6 | 19.1 -> 23.9 | | |
| Level 4 | 14.3 -> 22.4 | 34.4 -> 53.5 | 17.4 -> 26.8 | 8.7 -> 13.5 |
| Level 4, heaviest view | 17.6 -> 25.7 | 41.8 -> 59.5 | | |

The game halves its looks a pixel while frames stay over 20 ms, so at 2560x1400 level 4 now settles at 1 look (before: 2). If that looks
too rough to the owner, the next thing to try is flat sprites (the plan's fallback) or no shadows from the working things. About a third of
the added cost at level 4 is there with the history off: the shader is bigger.

**Seen in the data, to tell the owner:** camps are nearly as common as fields (5,162 small hexes to 6,127), mostly food gathered without
agriculture or in woods; logging is rare (84). Settlements are still the small flat pictures (stage 2).

**Checks before merging** (2026-12-14): `fingerprints.gd` passed; `play150.gd` passed, its history byte for byte the one the previous
commit's build (`5de407a`) makes, so this stage changes no history; `dotnet test` fails only the 3 `Climate_zones...` tests, which failed
before this stage too (those worlds have fewer than five weather zones: a generator matter, to raise with the owner). Three other old
failures were out-of-date tests and are fixed. Two of them had needed a settlement by a set year: **settlements are now founded later than
when those tests were written**, which is still worth looking into as balance. `drive.gd` was not run.

## Before that: the handover before stage 1 (branch `god-13-farms`)

**Next work:** `docs/ALIVE_PLAN.md`, a world that looks lived in. Proposed and discussed, **not yet approved**: wait for the owner to say
start. Stage 1 is working regions (hunting grounds, logging, mines, pasture, fishing grounds), one thing per level 4 hex.
`LiveSim.ReadFarms` → `FolkMap`'s second half → `godot/farms.gdshaderinc` is the pattern to follow (`FolkMap` has no spare bits in its
first half; the second half's alpha is free).

**What the owner said this session:**
- Populations are huge and a hex stands for a region: show only significant things. Level 4 is the closest view for now.
- Test windows must not show: use `tools/hidden.ps1`, never `tools/play.ps1`, unless showing the owner.
- They asked why adding farms took long tests. Match checks to the change: build, pictures, frame time. Replaying a history or running
  `drive.gd` takes minutes; reuse a saved history (a world opens on its latest one) and keep the long tests for before a merge.

**Branches stack**, each waiting on the owner's verdict: `god-11-waves` → `god-12-fish` → `god-13-farms`. None merged or pushed.

**Not run:** `drive.gd` on the farms (stopped partway); the full sim tests since the animals. Known failures: 3 climate tests,
`LiveSimTests.Snapshots_...`, `SaveTests.Carries_on_exactly_on_other_seeds(seed: 5)`, and `drive.gd` "close: names".

**Untracked and not Claude's, left alone:** `TODO.md`, `orchestration/`, `.agenthub/`.

## Farms, waiting on the owner's verdict (branch `god-13-farms`, on `god-12-fish`, not merged or pushed)

Decision 97. `LiveSim.ReadFarms` → the second half of `FolkMap`'s texture → `godot/farms.gdshaderinc`. Fields first appear between years 40
and 90 (`plates-preview.json`, seed 1). Seen in pictures by Claude, not yet by the owner. Offered next: pastures for the herds, and fields
that turn with the seasons (at Max speed that may flicker).

## Before that: fish and coral reefs, waiting on the owner's verdict (branch `god-12-fish`, on `god-11-waves`, not merged or pushed)

Decision 96. `Sealife.cs` → `WorldBridge.Fish` → texture `sealife` → `godot/fish.gdshaderinc`. `hexzoom fish --world FILE` gives the figures:
on `plates-preview.json`, 392 reef hexes (0.41 % of the sea, 14 % of its shallows). Seen in pictures by Claude, not yet by the owner.
Display only: the history is unchanged. Offered next: reefs and fish kinds counting in what the races catch (`PlanetTuning`, fish stocks).

Checks: HexZoom tests 48 of 51 pass (the 3 old climate ones fail); `drive.gd` fails only "close: names" (old). Sim tests not run (sim untouched).

**Windows for tests must not show** (the owner asked). Running the .NET Godot through `CreateProcess` with `lpDesktop` set to a desktop made
by `CreateDesktop` renders normally and is never seen; use `--log-file` to read the output. `tools/play.ps1` is for showing the owner.

## Before that: waves, waiting on the owner's verdict (2026-12-13, branch `god-11-waves`, not merged or pushed)

Branches stack: `level4-scenery` → `god-9-wild-animals` → `god-10-hunting` → `god-11-waves` (all local; nothing is in `god-simulator` or
`main` yet).

**Waves** (decision 95, `ef6e206`), asked for as "add in some waves make it real". `WorldMap.SwellPicture` (display only: way and size per
level 3 hex, directions eased over 24 passes) → `WorldBridge.Swell` → texture `swell_map` → `open_sea` and `draw_shore` in
`hex_map.gdshader`. Swell travels with the wind, whitecaps on big seas, heavy surf on shores facing it. Under 8 ms a frame at
1600x1000. The game was opened on `plates-preview.json` for the owner to look; **they haven't said what they think.**

**Shader errors don't fail the build.** Run `tests/shot.gd` and grep for `SHADER ERROR` (new names easily clash with uniforms such as
`size`, `level`). Warn the owner before anything opens a window.

## Animals: hunting, ranges and taming (2026-12-13, branch `god-10-hunting`, decisions 90-94, `sim/docs/ANIMALS.md`)

The owner asked for ranges set by nature and not by distance, and hunting that affects a people as it would have: much at first, then
husbandry where the right animal is near. **Built, and not yet seen by them in the game** (the drawn herds themselves they called great).

- Ranges: a species migrates over all connected country it can live in; the sea and wide unfit country stop it (`Wildlife.cs`).
- Thin game (5 points) on all land with animals; hunters give up under 0.4 of a load; species differ in meat and danger; herds on
  the map thin with their game.
- Husbandry, riding, the wheel, the plough and pack loads each need the right species at hand (`TechnologyManager.HasAnimalsFor`).

**150 years, `plates-preview.json`, simulation seed 1:** 33,012 people, 108 settlements, no race dead (before: 25,677, 91, none).
Hunters to farmers 12:1 at year 10, 97:74 at 50, 3,527:9,603 at 150. 12 of 13 races herd; only one rides. One seed only.
Saved histories from before are refused.

**Tests** (full run on `5719f38`): 6 of 354 fail. Four are older (three `Climate_zones...`, `PlanetWorldTests.Iron_copper_tin...`).
**Two are new and open:** `LiveSimTests.Snapshots_...` (no settlement founded by year 50 on its world) and
`SaveTests.Carries_on_exactly_on_other_seeds(seed: 5)` (none by year 30, so no moment to save at). Both suggest some young peoples now
grow more slowly; check that before changing tests or balance. Since the waves only the fingerprint and wave tests were run.
`drive.gd` hasn't been run since the herds were drawn (it failed 2 checks on this world before that: race's line, close names).
`dotnet test` in the repo locks the build output: to work meanwhile, clone into a scratch folder.

**Next:**
1. The owner's verdict on the waves.
2. The two new test failures.
3. Herds as counted animals (fed, bred, slaughtered): yield by species, wool only from woolly ones, dogs. Today all herds give the same.
4. Then trouble: predators on stock, crop raids, goats stripping woodland, disease.

## Before that: wild animals (2026-12-13, branch `god-9-wild-animals`, on `level4-scenery`, not merged or pushed)

The owner asked for realistic animals, **native** to certain lands. `sim/docs/ANIMALS.md` has the stages; decisions 86-89.

**Built:** 22 species with ranges worked out from the world (`HexZoom.Core/Wildlife.cs`, like resources); drawn and animated on level 4
(`godot/animals.gdshaderinc`, switch Animals / F6); listed in a hex's panel; hunting limited by the game on the tile;
`hexzoom animals --world FILE --out DIR`. The owner saw them in their world: **"looks great"**.

**How the world interacts with them (told to the owner):** barely. Only hunting, on the ~6 % of land with game; species only sets regrowth;
the herds drawn are not counted animals; settlements and hunted-out hexes clear them. Predators, raids, taming: nothing.

**The plan handed over then** (1 is done, 2 partly): proposed to them, to be done in this order. They said to hand it to the next session; they haven't
said anything about the details, so give a short plan first (their way of working, see the top of this file).
1. **Hunting matches what is seen:** game wherever animals live; catch and danger by species; herds on screen thin as they are hunted.
   It moves the population balance: measure 150 years on `plates-preview.json` seed 1 (now 25,677 people, 91 settlements; without
   animals 24,332 and 85).
2. **Taming and herds:** only species a people lives near or gets from others; riding needs horses, the plough cattle or buffalo.
   Replaces the generic herds.
3. **Trouble:** predators on stock, boar and elephants raiding fields, goats stripping woodland, disease from pigs and poultry.

**To check:**
- The full test run with the drawing changes had not reported when this was written: run `dotnet test dotnet/HexZoom.Net.sln -c Release`
  (~18 min). Before the drawing, only the five known ones below failed.
- `drive.gd` hasn't been run since the drawing (it now expects layer bits 31, 23, 30).
- Frame cost at 1600x1000: 0.2-1.3 ms on nine views, but the first view measured 49 ms against 22 and was never re-measured.
- Old saved histories are refused (new fields). Their saved view is still applied first; a switch newer than the view now stays on.
- The owner closed the test windows that kept popping up: warn them before running anything that opens one.

Five tests already failed before this work, on `level4-scenery`: the three climate ones,
`PlanetWorldTests.Iron_copper_tin_and_coal_are_ore...` and `SaveTests.Carries_on_exactly_from_awkward_moments` (no voyage on day 40).
`drive.gd` on a copy of `plates-preview.json` fails 2 checks with or without the animals: "a race's line tells of its capital and
scouting" (no scouts have reported yet) and "close: names" (only one name in view).

## Before that: level 4 scenery and resources (2026-12-13, branch `level4-scenery`, not merged or pushed)

The owner on the trees: "Perfect looks amazing"; on the final resource amounts: "these quantities look better".

**Scenery** (`godot/scenery.gdshaderinc`, `stands_on` in `hex_map.gdshader`; display only): trees by land, loose rocks, and each resource
as a solid shape, traced in the shader so it turns with the view, hides behind hills and casts shadows. A settlement clears the trees from
its level 3 hex. Worst view timed at 2560x1440 took 24 ms a frame (18 without trees), measured before the rocks.

**Resources** (`WorldMap.Gather` and `SettleResources`; changes every world's deposits, nothing else):
- A hex may hold several (`Holds`, `Ground.Has`). Level 4 shows one to a small hex.
- Gold, silver, tin and marble are veins of 2-4 hexes; coal, oil and salt beds; copper round masses; gems pipes; iron large beds on old
  ground (a third) and small showings anywhere. Some gold is washed down rivers and shows as nuggets (`Washed`); vein gold shows as rock.
- How common is `OneIn` (share of land hexes): iron 1/10, salt 1/30, copper 1/40, gold 1/80, coal 1/100, silver and marble 1/250,
  tin 1/400; gems and oil as the rocks scatter them. On the owner's preview world: iron 4,223, salt 1,413, copper 1,119, gold 582.
- Fingerprints are rewritten on this branch. Saved histories from before are refused.

**150 years, one run each on `plates-preview.json`, simulation seed 1:**

| | before veins | veins, scarce | now |
|---|---|---|---|
| People | 31,848 | 30,978 | **24,332** |
| Settlements | 120 | 119 | **85** |
| Races alive | 13 | 13 | 13 |
| Races more than half short of ore | 1 | 7 | 1 |
| Settlements founded for ore | 11 | 7 | 0 |

Open:
- **About 22 % fewer people with common resources. Not traced.** A guess: more hands go to mining with ore everywhere, and no
  settlements are founded for ore any more. The sim was balanced with far less ore (about 6 % of land). Tell the owner and check before
  tuning; `PlanetTuning.OreScale` and the job choice in `sim/Races` are the places to look.
- Settlements are still flat pictures, and trees in front can partly hide one at a steep tilt.
- Trees follow the land, not the history (cutting wood removes none), and the sim's thin woodland on grassland isn't drawn.
- Three tests fail (`Climate_zones_sit_apart...`, seeds 7, 42, 99); land and weather are unchanged on this branch. `drive.gd` and both
  fingerprint checks passed. The sim tests haven't been run since the resources changed.

**Next, proposed to the owner and not yet confirmed:** small 3D houses, settlements covering 1 to 7 level 4 hexes by size, and roads drawn
from small hex to small hex as narrow tracks (level 3 showing the same layout). It was put aside to do the resources first.

## BEST STATE: the plate history (2026-12-13, branch `plate-history`, tag `best-state-2026-12-13`, not merged or pushed)

The owner asked for this to be kept as the best current state. Judged on `..\HexZoomWorld\plates-preview.json` (seed 42, radius 30):
"land mass amounts and continent sizes are perfect", then mountain ranges were added back without moving a coast.

- Plates and continents now come out of the crust's history (`dotnet/HexZoom.Core/Tectonics.cs`): plates shift, turn, collide, weld and
  split; continents have strong cores that rifts go round; trapped seas fill when it ends. `WorldMap.RaiseRanges` folds ranges
  where continents collided. **Don't change the shapes of this world without asking.**
- Old worlds don't matter: the owner said everything before can go.
- **Tests don't pass and the fingerprints aren't rewritten.** `fingerprints.gd` and `drive.gd` haven't been run. Before this stage, 7 of
  345 tests failed on `6163b57`: 4 world statistics, `LiveSimTests.Snapshots_...`, `ChronicleTests.Events_...` (watching may change a
  history, check this one) and `PlanetWorldTests.Fish_...`.
- Still wrong: seed 7 is one giant continent with 22 % land; seeds 7, 99 and 1234 have about twice the Earth's mountainous land;
  plateaus are about twice the Earth's. `ContinentsAsked` (the game's continents choice) no longer does anything.
- Earlier points to go back to: tags `plates-before-lake-fix`, `plates-before-cratons`, `plates-good-shapes` (flat).

The section below is the plan this came from.

## NEXT: natural causes in place of shortcuts (branch `bigger-worlds`)

**Agreed with the owner 2026-12-12** ("you understand perfectly"): fix the process, never paint over the result. Do this next.

**First:** get the tests passing on the last commit (marked WIP), so there is a safe point to compare against. The round before it
(mountain widths, interiors, plate mix) failed 4 of 345: `WorldTests.Rivers_run_downhill_and_join_up(radius 20, seed 42)`,
`WorldTests.Climate_zones_sit_apart_on_land_and_the_land_is_like_the_Earths(seed 99)`,
`LiveSimTests.Snapshots_are_finished_pictures_...` and `ChronicleTests.Events_are_the_same_halted_on_or_not_...`. Not looked into.
The WIP commit's own full run had not finished when this was written: run `dotnet test dotnet/HexZoom.Net.sln -c Release` (~14 min).
`godot/tests/fingerprints.gd` and `drive.gd` haven't been run since the river fix.

**Then: run the plates through time.** Several rounds in which plates rotate (on Earth an edge can collide at one end and slide at the
other), collide, split, join and are swallowed. Plate sizes, continent shapes, curved ranges of uneven width, old worn ranges
inland and shelf widths (wide on a pulled-apart coast, narrow where a plate dives under) should come out of it. Remove each shortcut
once the simulation gives the same by itself:

| Shortcut now in `WorldMap.cs` | What should cause it instead |
|---|---|
| 7 large and 8 small plates set by hand (`GrowPlates`) | splitting, collision, subduction over time |
| Continent sizes 12/8/4/1-3 and middles kept apart (`GrowContinents`) | rifting and joining |
| Shelf depth by distance from the coast (`ShelfFoot`, `ShelfWide`) | stretched crust at rifted coasts; narrow where subducting |
| Raised rock and `_squeeze` blurred to hide slats (`SlumpEvery`, `PressPasses`) | push worked out from plate motion per hex, so no slats arise |
| Old ranges with a hand-set profile (`OldRange`) | ranges left by earlier collisions, worn by erosion |
| `FillHoles` | (tidying; should become unnecessary) |

**Known to be wrong still** (the owner judges by eye, against the Earth): straight cuts and ridges along plate edges, which grow too
smooth; shelves too wide and even; grassland 2-4 times Earth's; desert 5-26% by seed (Earth 12); some worlds have only 1-2 landmasses.

## Bigger worlds, watching one being made, and natural rivers (branch `bigger-worlds`, off `god-simulator`, not merged or pushed)

- A world file may hold `Plates` and `Continents`; `hexzoom new --plates 15 --continents 7`. The radius cap is 60 (was 40).
- In the game: **Worlds** (top row, Ctrl+N) makes a new world file beside the current one or opens another (`godot/worlds.gd`).
  "Watch it being made" plays the generator's steps: `dotnet/HexZoom.Core/Making.cs`, `godot/MakingPainter.cs`, `godot/tests/worlds.gd`.
- **Every world has changed** since `god-simulator` (the owner asked for the river fix everywhere), so older saved histories are refused.
- Water on flat ground and slopes picks its way by lot (`Drain`), so rivers branch and join. The owner: "Those rivers look perfect".
  Check after generator changes: the share of level 3 river hexes that run straight 3 steps beside another doing the same
  (about 1% now, 10-17% before at radius 60).
- On worlds over radius 20, widths are in kilometres (`_wide`), and hills, coasts and continents are shaped on a radius 20 map and
  laid over the hexes (`Reference.cs`). The owner on the result: "looks a lot better".
- The owner's radius 60 world is `..\HexZoomWorld\world-r60-594775.json`. Their `world.json` and `god-world.json` files are unchanged.

## River bends across tiles (2026-12-12, approved: "That looks perfect", merged into `god-simulator`)

The owner asked for rivers that bend dramatically, cut new paths and look mature, without just cutting a thicker trench. They meant
**across tiles**, and want each map level to reflect the levels below as closely as it can.

- `WanderRivers` in `WorldMap.cs` (section 5, step 8) moves river courses on gentle ground on level 3, so every level follows the same
  course. It uses whole numbers only, and its own salt (`CourseSalt`).
- **Every world changed, including the owner's** (the world file didn't). Histories saved before this are refused (decision 79); the
  owner's world had none.
- Checked: the 49 planet tests, `fingerprints.gd` (fingerprints rewritten), `compare`: land with a river went from 13.9 to 15.4 % (Earth
  14.2), as winding courses are longer.
- **Rejected first, don't retry:** meanders and oxbow lakes drawn inside each hex by the shader. Each level drew its own, so zooming
  changed the river. It's on the unmerged local branch `river-meanders`.

Loose ends:

- **One sim test fails: `SaveTests.Carries_on_after_a_race_has_died_out`** (295 of 296 pass). It fails on its setup line, before anything is
  saved: it sets every living member of a race to a lifespan of 1, and on the new world one 8-year-old is alive afterwards. It passes on
  the old world, and on the new one with history seed 1, 2 or 4 instead of 3. Why the child survives isn't known: they may have been
  away when the list was taken, or it may be a real sim bug. **Trace it before changing the test**; the owner was told this and asked
  for the merge anyway.
- `drive.gd` on the owner's world: 8 checks fail (seven "columns fill" checks in the panels and one on map names). They fail the same way
  without any of today's river work. Not looked into.
- No oxbow lakes: a whole level 3 hex is too big to read as one. Not asked for again.

## God simulator stage 6: save and load (2026-12-12, done, merged into `god-simulator`, not pushed)

`sim/Planet/Save/`, `hexzoom history --save/--save-at/--load`, `sim\reference\resume.ps1`. Decisions 75-85; a fresh session starts from `.agenthub/handoff.md`. A history saved and carried on is byte for byte the uninterrupted one.
**In the game** (decisions 80-85): the **Saves** button or Ctrl+O lists a world's histories (picture, name, year, people, races, date) with Load and Delete (which asks); **Save** (Ctrl+S) and **Save as** (Ctrl+Shift+S); autosaves every 10 game years and on leaving, the last 3 kept;
opening a world carries its latest history on, paused, with the view, speed, layers and event list as they were. Files are in `<world name>.histories` beside the world file. `sim/Planet/LiveSaving.cs`, `sim/Planet/Save/SaveStore.cs`, `godot/SimHost.cs`, `godot/panels/SavesMenu.cs`.
Checked by `drive.gd` (it restarts the game), `godot/tests/resume.gd` (year 100 to 150 in the game) and `SaveStoreTests`.
Pictures of the menus: `..\HexZoomWorld\stage6-pictures`. A year-150 save: 14 MB, the history held 2.2 s, loading 4.9 s (decision 85).
Loose ends:

- **Saving holds the history 2.2 s at year 150,** against 0.7 s measured before the menus (`d23cf18`). Cause unknown. The game runs a Debug build of the sim; whether that is it hasn't been measured.
- **Loading hitches the screen 0.2 s:** `SimHost.Open` reads and checks the whole file on the screen's thread before anything is given up for it.
- **Old saves are refused after a change to the generator or the sim's name lists** (decision 79), and after a renamed or removed field without its line in `SaveMigrations.Current()`.
- **The serializer relies on .NET internals:** `Slots.cs` reads the private fields of `Dictionary` and `HashSet` to keep their order. A new .NET that changes them makes saving fail with a message.
- A save holds the planet its history started on: painting since is shown on screen but doesn't reach a loaded history (it says so). Stage 7 has to change this.
- A save that fails on the simulation's thread (changed data files or generator) is found after the running history has been closed (and autosaved).
- Deleting the running history's saves doesn't stop it: leaving saves it again if it has moved on.

## God simulator stage 5: meet the people (2026-12-12, done, merged into `god-simulator`, not pushed)

**Races**, **Technology** (tree and Buildings) and **People** open from the top row, one at a time down the right side, with the planet moved into what is left. Esc or Close shuts them; H or ? shows the help.
The panels are C# (`godot/panels/`) and read only the snapshot (`sim/Planet/PanelViews.cs`, filled by `PanelReader.cs`). Decisions 63-68. Pictures: `..\HexZoomWorld\stage5-pictures`.
Checked with `drive.gd --size 1280x720` and `2560x1400`, `play150.gd --panels yes` (history unchanged), `PanelTests`.
**Events and names:** the last three events at the bottom left, the **Events** and **History** panels, pop-ups, "Pause on" a kind, and names of races and settlements on the map (F5). Events come from `sim/Planet/Chronicle.cs`,
which only reads; names are `godot/map_names.gd`. Decisions 69-74.
The old loose end about help and events covering the left side is fixed: help is behind ?, and three short event lines remain.

Loose ends:

- **Stalls late in a history are .NET garbage collections:** single frames of 190-520 ms, one to three in 150 years at Max (decision 74). Not fixed.
- **No health record per person:** the People panel tells age against lifespan and what the settlement is going through.
- **Not in the sim, so not told:** capitals never move, there are no great people, and built settlements are never removed (the feed says "left empty" instead).
- **New camps often stand empty for years.** The sim's behaviour, unchanged.

## God simulator stage 4: the history on the map (2026-12-12, branch `god-4-watch-it-happen`, not pushed)

Press **New history** in the game: races settle the planet while you watch. `sim/Planet/LiveSim.cs` runs the simulation on its own thread (through `godot/SimHost.cs`), `sim/Planet/FolkMap.cs` packs owners,
settlements and roads into one texture, and `hex_map.gdshader` draws them. F1-F4 switch borders, settlements, roads and resources; Space and 1-4 run the clock. Decisions 44-58.
**Playing it:** New history (bottom bar, with a seed box), Pause or Space, Slow/Normal/Fast/Max or 1-4; the bar by the switches counts year, people, races alive and settlements. Click a hex for whose it is, its settlement
(people, why it was founded, food, stores, buildings), what's left on the land, its forest and who works there; on levels 1 and 2, the settlements inside; Esc closes. The panel asks the sim (`LiveSim.Watch`,
`sim/Planet/TileReport.cs`, decisions 59-61): **anything it reads must not change the sim**. `godot/tests/play150.gd` plays 150 years, times the frames and checks the history against `hexzoom history`.
Stage 4 is done. Pictures: `..\HexZoomWorld\stage4-pictures`. Loose ends:

- Stalls late in a history: since found to be garbage collections (see stage 5 above).
- Level 4 has no roads; a road can bend sharply where it meets another on a river bank.

Next then: stage 6 (save and load), done above.

## River directions (2026-12-11, merged into `god-simulator`, not on `main`)

The owner: "make sure that the rivers all run in the correct direction". The generator's rivers were right; the drawing wasn't. The shader
took the lowest neighbour as the way out, so on flat ground (all the same height) it picked the first one: about 10 % of river hexes on
levels 3-4 and up to a quarter on level 2 had their branches and ripples bent the wrong way.

- The generator now says which sides the water leaves through: `Outlets` / `outlets`, sent in `extraN`'s alpha. `river_at` and `draw_wall`
  use that, never heights.
- Levels 1-2 (`SettleRivers`, and the end of `_sum_up`): one way through each side (the bigger river wins), none out of the sea, and a hex the
  river would have to climb into is lowered to it (typically 10-20 m; hundreds in a few that rivers cut through). Levels 3-4 are unchanged.
- The river test checks every side on every level, `parity.py` compares the outlets, and `look` says where a river comes in and flows out.
- Not handled: high land painted over a river. The river is drawn across its top, without falls where it comes in from below.
- Picture, before and after: `..\HexZoomWorld\preview-river-directions.png` (456-60 on level 3, 456-600 on level 4, 885-0 on level 2).

## Before anything else: poles were tried and dropped (2026-12-09)

After the islands stage, a "sun" stage gave the planet a north and a south pole with climate belts. The owner had it
**removed entirely**; `main` never had it. The work is kept, unpushed, on the local branch `sun-stage` (ring poles in
`2383f36`, point poles in `c2c5672`, latitude from distances to the poles in `a677d61`, pole markers in `fbd032c`;
its HANDOFF.md tells the whole story).

Why it can't work as the owner wants: every hex has 6 neighbours, so the map is a doughnut (a hexagon whose opposite
edges join), only drawn as a ball. On it every hex has **two** furthest points, so a north pole, a south pole and a
third point X are all equally far apart. X lands on the equator as a big hot spot where the equator crosses itself,
the caps and belts come out as triangles, and from the south pole the north pole is 20.5 level 1 hexes away in three
directions but 41 (through X) in the opposite three, where a real ball of that size would give 26.4 every way. A pole
ring instead was rejected ("it is a sphere"). Reshaping hexes doesn't help: the neighbour count, not the shape, makes
it a doughnut. The owner understood this from a picture of the map laid out flat with its copies tiled round it.
Only two things would give real poles, and neither was chosen: a map that wraps only east-west with the poles at its
top and bottom edges (a fixed globe; squeezed hexes near the poles, no walking over them, a big rewrite), or 12
pentagons (against the owner's rule). Don't propose poles again unless the owner asks.

## 0. Where things are

**Not on `main`:** everything on `god-simulator` (see the top, and `docs/DECISIONS.md`). Everything else is approved and on `main`, pushed.

**Next, offered to the owner and not answered yet** (ask which; none is started):

0. **Things on the hexes.** The owner said things "will eventually be placed on them" (not what: ask). The art is kept calm for it, and resource
   icons sit off to one side so the middle is free. Nothing exists for it yet in the world file or the game. Wide rivers can cover nearly
   half of a hex's middle, so placed things will need to know about `flows` and `rivers`. New kinds of hex (volcano, canyon, reef, savanna) were also
   mentioned to them; those need the generator to know where they go.
   **Waterfalls** are done as far as Claude knows. The owner's `TODO.md` (theirs, not committed; leave it alone) still lists them, so
   ask whether it can be ticked off. Falls show best when the view is turned to face the cliff.
1. **Switch their `world.json` to radius 30** (ask first, keep a backup). The map they approve everything on is
   `..\HexZoomWorld\preview-radius30.json`, the same seed at the bigger size; `Play.cmd` still opens the radius 20 one, which
   looks different (5 zones, not 8, and its wet and dry continents swapped in the oceans stage). Names and edits carry over.
2. **How tall the land stands.** They were asked to try `-` / `+` and say what looks right; "looks great" was the answer, so
   `LIFT` stays as it is unless they say.
3. **Rivers on flat land** run side by side in straight parallel lines instead of joining up (section 6.2, item 2).
4. **More of the 3D map** (section 6.1). Loading time is done: about half a second at radius 30 since god simulator stage 1
   (section 6.2, item 5).

### Map art (approved, this stage)

The owner: "Add more variety but make sure that they are not so extreme as to not allow things that will eventually be placed on them.
Remake the rivers and everything else to make this a very attractive map". Only the drawing changed: no world is different.

- **Pictures:** 4 for each land, picked by the hex's number (`picture_of`, `chance`; `VERSIONS` in both `main.gd` and the shader). Four PixelLab
  sheets of 16 (60 generations), ids `b94e5ab0-17c8-45fb-96eb-8ecc9890a243`, `8f041730-5733-4f25-ada4-d4b9c3afa5f0`, `7a5345f4-ef2e-4b5c-9d61-8f2f27c5c151`,
  `fe53d2bc-ff3a-44bd-a91a-a21c8d5152ef`. `art-source/make_art.py` gives each land its colour and evens out the contrast. Forest and
  jungle with a clearing in the middle were tried: from further off they were a field of dots, so a mirrored picture replaced them.
- **Rivers** (`river_at`, `draw_river`): curves, not straight lines. Every branch bends to the lowest side of its hex, so they join like real
  ones, and they cross sides at a spot both hexes work out (`crossing`). Streams stay thin until they join. Banks, gravel, green strips in
  dry land, ripples running downhill. The wandering inside a hex can't be much sharper, or the river folds over itself.
- **As wide as their water** (asked for next: "increase the width of the river on that tile based on the amount of water flowing into it ... as well as
  larger waterfalls"): the generator now keeps each river hex's flow, `Flows` / `flows`, one byte, 16 steps per doubling (`FlowCode`). It
  rolls no dice and changes no world (checked: `list` is the same as before on seeds 42, 7 and 99, radius 30). `river_wide` in the shader turns it into a
  width: flow to the power 0.43, levelling off at nearly half a hex (flows run from 600 to 3 million). Where two hexes meet, both use the smaller of
  their flows, so it's the same on both sides. Falls spread as they drop and dig a pool, by flow and height; the widest rivers have islands and
  mouths fade into the sea. The 4 sizes are still there, for `look` and for how pale a stream is. `hexzoom render` still draws those.
- **Waterfalls:** `draw_wall` draws the fall and `splash` and the pool in `river_at` its foot. Steps under about a tenth of a hex are only ripples.
- **Edges between lands** are ragged where the ground is level. Borders are much fainter, but still thicker between bigger families.
- **Resources** are pixel icons off the middle of the hex (drawn in `make_art.py`), hidden when hexes are under ~12 px.
- Cliffs have a ragged fringe and uneven layers, shadows are cool and sunlight warm, light moves on the sea.
- Verified: `dotnet test` 42/42, `parity.py` all hexes match on 7 worlds (flows too), `drive.gd` ALL PASSED. Frames at 2560x1400 up to about 15 % slower
  than at the first map art commit where many rivers show, the same elsewhere (measured with another game window open, so only the comparison counts). `hexzoom render` and `earth.py` keep their own, older colours. Pictures: `..\HexZoomWorld\preview-art.png`
  and `preview-rivers.png`.
- Good spots for waterfalls: 1773-206 and 1773-260 (turn 2.7), 836-421 (turn 3.7); the biggest rivers: 171-651, 2696-340.

### Coasts (approved, the stage before this)

The owner asked for "nicer beaches using some sort of wave effect ... a wave map generation stage in the water stage that does weathering and
also creates beaches and cliff just like the real world does", approved a plan in two steps, and after both said "That looks great". After step 1
alone, the generator, they asked "by beaches do you just mean shallow water? because I don't see sandy beaches": only whole Sand hexes
showed. Lesson: don't ask them to judge something the game doesn't draw yet.

**How it's drawn:**

- `draw_shore` in `hex_map.gdshader`, from `draw_top`, for any hex beside a different water or a shore. It works from the distance to the nearest
  land/sea border (only neighbours matter within half a hex). Sand lies on both sides of it, only on the sea side under a cliff (land 40 m up or more).
  Sand, waves and water colour blend across borders by distance, so nothing steps from hex to hex. Waves wash up and down the sand, and lines of foam roll
  in (hidden under ~14 px a hex). Close up it's snapped to the art's pixels.
- The sand and wave bits travel in the top 4 bits of `extraN`'s resource byte. Only sea hexes' bits are used.
- `Shores` now covers levels 1-2 too, for sea hexes: summed up in `SumUp` from the level 3 sea inside.
- `ShallowWater.png` is now `Water.png` recoloured turquoise, so no shore is painted in it. The old one is in git before this stage.
- Neighbours are only looked up within reach (40 px or half a hex). Frames: 1280x800 about the same (4-6 ms); 2560x1400 over the sea about 16-17 ms, against 12-16
  before (timings there vary from run to run). The game halves its smoothing if frames stay over 20 ms.

**The generator:**

- `WearCoasts` / `_wear_coasts` was replaced, in the same place in the water phase (section 5, step 7), and `ShapeShores` shapes level 4. `Shores` holds
  sand, waves and cliffs. The old beaches were a 1 in 3 roll on warm low shores.
- Six seeds: beaches 31 % of the coast (Earth 31, Luijendijk 2018), cliffs 44 % (Earth 52, Young & Carilli 2019). "Cliff" here means a shore
  at least 40 m high (`CliffLow`) with strong waves, so the two cliff figures aren't measured quite the same way. Both are in `hexzoom compare`.
- Found on the way: without waves closing in on land that sticks out, tiny islands went from 8 to 20 per world, which the owner doesn't want. Fixed at
  the cause; now about 8 again. **Check that after any change here.** Silting up was added because the waves ate too much low coast (plains).
- `compare` no longer counts the generator's beaches as desert, as the Earth's hexes are too big to
  show any. The Earth's own figures were recounted without the old dice-roll beaches (desert 12.2 -> 12.0 %).
- Climate zones stay put on the owner's world and on seeds 7 and 42. Plains 31.1 -> 30.2 % (Earth 32.8).
- Pictures: `..\HexZoomWorld\preview-coasts.png` (the owner's world, before and after: 718-200, 338-300, 41-400, 718-20) and `preview-waves.png`.
- About 1-2 s more to load at radius 30 (10 -> 11-12 s).
- Verified: `dotnet test` 42/42, `parity.py` all hexes match on 7 worlds, `drive.gd` ALL PASSED.
- If the shore or wave bits change, `--show waves` is the quickest way to see them.

### Gorges (approved, before that)

The owner asked whether plateaus would make gorges "slightly more significant". Measured: at level 3 valleys are already as deep as the
Earth's, but a level 3 hex (~60 km) is wider than any gorge. A level 4 hex (~23 km) fits one, and there `AddDetail` put rivers at the level 3
average height, only 27-44 m below their banks. The owner said yes to cutting them on level 4.

- `RiverBeds` / `_river_beds` (section 5, step 10) gives each river a bed with an even slope, gentler the more water it has, worked
  back upstream from every drop. So gorges form where rivers leave plateaus or cross ranges, deepest at the edge, and plains aren't cut.
- Six seeds: over 500 m up the typical river lies 140-260 m below its banks (was 28-44), a tenth of them over 440-520 m, about 0.5 % over
  1000 m. Under 200 m up nothing changed (2-5 m). Gentler or deeper: `GorgeCut`, `GorgeSlope`, `GorgeMost`.
- Levels 1-3, water and climate don't change. Land types beside a gorge go by the ground as it was without it (`uncut`), or every rim would turn
  into Hill or Mountain. A few hundred gorge floors turn to warmer land (forest, jungle).
- Found on the way: where rivers crossed a lake's shore they ran uphill, as the shore leant to the lake's bottom. Fixed, and the river test
  now checks that no river climbs on level 4 either.
- Streams aren't cut, so they fall into gorges from the rim: good places for the owner's waterfalls.

Verified: `dotnet test` 40/40, `parity.py` all hexes match on 7 worlds. `drive.gd` said 2 FAILED once (which ones wasn't captured), then ALL PASSED
three times running; the same one-off as in the mountain rivers stage, probably the real pointer. Picture: `..\HexZoomWorld\preview-gorges.png`. Good
spots, level 4: 1842-020 (plateau to sea), 2721-451 (below a lake), 1550-015.

### Plains and plateaus (approved, before that)

The owner: "make sure there are plains and plateaus similar to real life ... the current level is still quite flat ... I am not
looking for extremes". The real Earth, cut into our hexes, showed what was wrong: our heights were about right overall, but all our high
ground was steep (above 3.5 km the relief round a hex was 2,500 m, against Tibet's 665 m), so thin ranges stood straight up out of
land that was the same lumps everywhere. Earth has broad high country, and dead flat lowlands between.

- New last step of the land phase, `LevelLand` / `_level_land`, right after the sea is poured in (section 5, step 4). Three causes: old crust
  wears flat or stays hilly, crust thickened by a collision spreads into a tableland behind the range, and the mantle lifts
  whole countries. Debris makes plains at the foot of ranges. Ranges are worn a little (900 per thousand), so peaks are calmer.
- It only touches ground above the sea, and leaves hollows below it alone. **Keep that:** raising hollows moved the middles
  `PlaceZones` finds and swapped the wet and dry continents on the owner's map. As it is, coasts and all climate zones stay put on
  the six seeds tried.
- `hexzoom compare` now counts plains, plateaus, hills and mountains. Averages of six seeds, before -> after (Earth): plains
  25 -> 32 % (33), plateaus 17 -> 12 % (11), of those over 1000 m 1.7 -> 3.5 % (3.4), hilly 22 -> 28 % (30), half the land below 410 -> 372 m (364).
  Forest, hills and highland came out closer to the Earth too. Still off: Mountain 6-11 % of the land (5), a little more than before.
- Rivers went up by about a point to 18-22 %. The owner doesn't want more; raise `SourceFlow` if they mind.

Verified: `dotnet test` 40/40, `parity.py` all hexes match on 7 worlds, `drive.gd` ALL PASSED. Pictures: `..\HexZoomWorld\preview-plateaus.png`
(the game, before and after) and `preview-heights-earth.png` (height maps beside the Earth's). Good spots in the approved map: 1425-21 and
2349-53 (lifted plateaus), 486-53 (tableland behind a range), 515-45 (plain).

### Rivers from the mountains (approved, before that)

The owner asked why water mostly doesn't flow from the tops of mountains. A river needed 12,000 mm of rain from upstream, about 14
hexes' worth, and nothing drains into a summit, so none of 353 summits had one and rivers typically began at 244 m.

- The first try started a stream on any steep hex and wherever ice ended. The owner: "way too many". They were right: 46 % of the
  land over 1500 m had one.
- So the real Earth was measured: Natural Earth's 1:50 million rivers on our hexes, now in `earth.py` and `hexzoom compare`. 14 % of
  the land that isn't ice has a river, and 16 % of it over 1500 m. An atlas shows few rivers but follows each up to its source, and
  `RunRivers` now does the same (section 5, step 8). Six seeds give 17-20 % overall and 13-22 % over 1500 m, a little over the
  Earth. The owner approved this amount: **don't add streams back**. If it ever needs fewer, raise `SteepFlow` or `SourceFlow`.
- Most single peaks have no stream of their own, and the owner was told. They chose that ice has no rivers, only where it ends.
- River sizes moved up one to make room for thin, pale streams (size 0); the old biggest size hardly ever occurred.
- Level 3 heights, lakes and land types didn't change. About 1 % of level 4 hexes did, as a stream smooths the ground under it.

Verified: `dotnet test` 40/40, `parity.py` all hexes match on 7 worlds, `drive.gd` ALL PASSED. Two oddities, each seen once and never
again: `drive.gd` failed 4 mouse checks (probably the real pointer), and headless Godot crashed starting `parity.py` (exit
3228369023). Run them again before looking for a bug. Picture, first try on the left: `..\HexZoomWorld\preview-mountain-streams.png`.

### Hover families (approved, before that)

Hovering a hex also lights its cousins (same grandparent) more faintly than its siblings, and outlines the level 2 hex it's in
(violet) and the level 1 hex (orange-red). `outline()` and `FAMILY` (the colours) in `hex_map.gdshader`. Picture:
`..\HexZoomWorld\preview-borders.png`.

### The 3D map (approved, before that)

The owner asked how altitude worked, then to "see this altitude on a 3 dimensional map". Every hex stands up from the ball as a
column to its real height, with cliffs, cast shadows and rivers falling down the sides, and the view tilts and turns. How it
works is in section 3. Known and told to the owner: a painted peak is an honest tower (4.5 km, over 5 level 4 hexes tall) when
only one small hex is painted, and painting while tilted hits a new tower's side, so hexes behind it can't be reached until the
view is turned or `T` is pressed. Level 1 looks nearly smooth, because its heights are averages of what's inside.

Verified: `dotnet test` 40/40, `parity.py` all hexes match on 7 worlds, `drive.gd` ALL PASSED (it now tilts, turns and checks
the screen maths at each). At 1280x800 frames take 2-6 ms on the owner's RX 9070 XT, at 2560x1400 2-23 ms. Not tried on any
weaker graphics card. Picture: `..\HexZoomWorld\preview-3d.png`.

### Clean oceans (approved, before that)

The owner: the islands fix "created
small patches of shallow water that stand out". Every world had 100-145 patches of lighter water in open ocean, in dashed
lines along the plate edges. Two causes, both fixed in the land phase (section 5, step 3):

- Mid-ocean ridges were narrow rough walls capped 1 km down. Now they are smooth swells about 2.5-3 km down that sink away
  over 8 hexes, as the real ones do. The cap (`RidgeTop`) is gone.
- Island arc volcanoes were sprinkled singly, most too low to surface. Now they stand only along stretches where molten rock
  wells up (`MagmaSalt` noise over `ArcQuiet`), tall enough to make island groups; the rest of the arc lies deep.

Now 3-6 patches per world, and fewer 1-2 hex islands than before. `hexzoom compare` counts them. The Earth has 135, mostly lone
seamounts, so this is cleaner than the Earth **on purpose**: don't tune it back. Continents and climate zones stayed put on the
six radius 30 seeds tried; on the owner's radius 20 world the wet and dry continents swapped (a near tie in `PlaceZones`).
Picture: `..\HexZoomWorld\preview-oceans.png`. Not touched: the mix of turquoise and blue hexes along coasts, where the shelf
is a patchwork; the Earth's is a turquoise band with a thin blue rim.

Verified: `dotnet test` 39/39, `parity.py` all hexes match on 7 worlds, `drive.gd` ALL PASSED.

### Bigger worlds and climate zones (approved, before that)

The owner asked for a bigger world so zones aren't next to each
other, zones made of 7 level 1 hexes (one and the 6 round it) at the middle of each landmass, realistic deserts instead of
deserts everywhere, and to **always compare with the real Earth**.

- New worlds have radius 30 (2,791 level 1 hexes, 2.2 times as many as before). Section 5, step 6 says how zones work. Their
  middles are 8 or more level 1 hexes apart on the seeds tried.
- This replaced `e333ebe`'s three climate areas (hot pool, cold pool, wet area).
- `hexzoom compare` and `dotnet/earth/earth.py` are new (section 2). What comparing showed, each fixed at its cause:
  hollows below sea level got no rain and silted up into dunes, which put desert specks in jungles; land was 1.7 times too
  wet and 6 C too cold; cold air carried as much water as warm, so cold lands were buried in ice; the land rules made
  Siberia an ice sheet.
- The owner then asked for one dry, one cold and one wet zone and the rest normal. So worlds have less desert (4-8 % of the
  land on six seeds, against 12) and often less ice than the Earth **on purpose**: don't tune that away to match `compare`.
  Mild zones can still have a smaller rain-shadow desert; seed 7 has the most noticeable one.
- Still unlike the Earth: about twice the grassland, too few hills and swamps.
- The owner liked it, but saw "a giant canyon" of sea cutting continents in half: **rifts**. The rift profile sank the whole
  plate edge ~1 km in a straight trench 4 hexes wide, so the sea ran in from end to end. Now (`RiftLift`) a rift is a broad
  bulge with a narrow valley that wanders up to 3 hexes off the plate edge, deep in some stretches, like East Africa's. Its
  floor isn't silted up, so it holds small lakes. Other edge kinds and the dice are unchanged. Zone
  middles were made steadier at the same time (section 5, step 6).
- **The owner's world file is untouched** (radius 20), but it's drawn differently since. Its three named places are
  in the sea at either size, as they were before.
- Pictures beside it, all made by Claude: `preview-zones.png` (the approved map), `preview-rift.png` (the sea canyon before
  and after). `preview-compare.png` is out of date, from before the rift and zone changes.

Verified: `dotnet test` 39/39, `parity.py` all hexes match on 7 worlds including radius 30, `drive.gd` ALL PASSED.

**The stage before (on `main`):** Natural islands, approved. The owner pointed at ocean hexes holding "just a couple dots of land due to
the tectonic plates". Each world had 60-90 land patches of 1-5 level 3 hexes: tips of one-hex-wide plate-edge
profiles (island arcs, mid-ocean ridges) and hotspot cones, and noise bumps just off coasts.

- A first fix (`f6a5a99`, reverted in `30235ae`) grew tall specks into stamped 19-hex islands and sank low ones. The
  owner: "that looks terrible and very forced". Lesson: shape the ground and let the sea decide; never stamp results.
- What's built (`1ce4d3d`), as the owner asked, in two phases: **land first, then water**, with no extra stages:
  - Land: hotspots build chains of broad overlapping volcanic domes that get lower with age (a big ragged island,
    smaller ones, seamounts); island arcs are a broad underwater ridge with volcanoes here and there on the crest;
    mid-ocean ridges stay at least 1 km down. Section 5, steps 3-4.
  - Water: after river erosion, waves wear down low land that sticks out to sea, more slowly on volcanic rock
    (`WearCoasts`). Section 5, step 7.
  - Rivers on dead-flat ground used to zigzag (the drain queue was last in, first out); it is now first in, first out.
- Result: 6-11 islands of 1-2 level 3 hexes per world (tall volcano tips) instead of about 50; no near-shore specks.
  (The lighter-blue dashes this left in open ocean were cleaned up later, see the top.)
- **Every world changed, including the owner's**; its names and edits are kept.

Verified: `dotnet test` 36/36, `py godot/tests/parity.py` all hexes match on 5 worlds, `tests/drive.gd` ALL PASSED;
the owner looked in the game and approved.

**Earlier stage (on `main` before this):** worlds made the way a real one is, rock first, then water (section 5).

## 1. The project in one paragraph

A hex planet where every hex opens into 7 smaller ones, 4 levels deep. Every hex is an identical hexagon: the map is a
hexagon with opposite edges joined, only drawn as a ball. A world file holds only a seed, a radius and hand edits.
Continents, seas, islands, lakes, biomes and mountains come from a generator (after the owner's 2D map generator in
`..\2d-map-generator`) on the level 3 hexes; level 4 adds detail and levels 1-2 sum up. New worlds have radius 30 (2,791 hexes on level
1, 957,313 on level 4). Races can live on the planet (`sim/`, the god simulator). There are three versions: `Assets/` (old Unity proof of concept, untouched, the owner's
original design), `dotnet/` (library, `hexzoom` command, tests) and `godot/` (the playable game). The game gets its planet
from the .NET library (`HexZoom.Core`, through `godot/WorldBridge.cs`), so there is only one generator.

## 2. How to run

```sh
cd /c/Users/danie/Desktop/Gamemaker/HexZoom
dotnet build dotnet/HexZoom.Net.sln -c Release          # the hexzoom command: rebuild after Core changes
dotnet test dotnet/HexZoom.Net.sln -c Release           # 49 HexZoom tests (~20 s, with the fingerprints) + the sim's 296 (~12 min)
HZ=dotnet/HexZoom.Cli/bin/Release/net9.0/hexzoom.exe
$HZ new --seed 42 --world w.json                         # radius 30 unless --radius is given
$HZ info --world w.json                                  # sea share, heights, weather, lakes, rivers, lands, resources, plates
$HZ render --out map.png --level 2 --world w.json        # best overview of the generated map
$HZ render --out t.png --level 2 --show warmth --world w.json   # also --show rain (or height)
$HZ compare --world w.json                               # its figures beside the real Earth's: do this for several seeds
py dotnet/earth/earth.py FOLDER                          # the Earth in our hexes and colours, FOLDER/earth.png (downloads 130 MB once)
$HZ find Peak --level 2 --near 94 --world w.json         # where the mountains are
$HZ history --world w.json --seed 1 --years 150 --out DIR   # races on a planet (~8 min)

dotnet build godot/HexZoomGame.sln                       # the game's C#: before running Godot by hand
G=/c/Tools/Godot-dotnet/Godot_v4.6.3-stable_mono_win64/Godot_v4.6.3-stable_mono_win64_console.exe
$G --headless --path godot -s tests/fingerprints.gd     # the game against the fingerprints, ~10 s
$G --headless --path godot --import                      # after adding scripts or art
$G --path godot -s tests/drive.gd -- --world COPY.json --shots FOLDER   # plays the game, saves and restarts it; needs a display, not headless (--size WxH)
```

**Showing the game to the owner:** a Godot window started from an agent shell can open on a hidden desktop. Use
`tools\play.ps1`: it builds the C#, then opens the .NET Godot on the visible desktop (with `-Wait`, as a background task, it
returns when the window closes):

```powershell
powershell -ExecutionPolicy Bypass -File tools\play.ps1 -World C:\Users\danie\Desktop\Gamemaker\HexZoomWorld\world.json
```

**Fingerprints:** `dotnet/HexZoom.Tests/fingerprints.json` holds, for 7 worlds (radius 1 to 30, with and without edits), a hash of
every level's land, top, height, water, temperature, rain, river, flow, outlets, resource and shore, and of the roofs.
`FingerprintTests` (in `dotnet test`) checks Core against it, and `godot/tests/fingerprints.gd` the arrays the game gets. Any
change to the generator, the edits or the numbering fails them, naming the worlds, levels and fields. Only for a change that's
meant (checked against the Earth, shown to the owner), rewrite them: `$env:HEXZOOM_WRITE_FINGERPRINTS = 1; dotnet test
dotnet/HexZoom.Net.sln --filter Fingerprint`, then run `fingerprints.gd`.

**Screenshots for checking the look:** `godot/tests/shot.gd` saves the real game from chosen places and times the frames:

```sh
$G --path godot -s tests/shot.gd -- --world COPY.json --out FOLDER peaks:206-030:3:40:1.1:0.9   # name:hex:level:hex px:tilt:turn. --hover hovers the middle hex
```

Good spots in the approved map (`preview-radius30.json`): 206-030 (a range by the sea, the best for heights), and the zone middles
332 (jungle), 2070 (desert and mountains), 1459 (ice) and 2545 (mild, snowy ranges).

**The owner's world:** `..\HexZoomWorld\world.json`. `..\HexZoomWorld\Play.cmd` (outside this repo) opens it through `tools\play.ps1`
in the .NET Godot (`PlayGod.cmd` beside it opens `god-world.json`; `Play.cmd.bak` is the old one, for the standard build, and
both fall back to that when `tools\play.ps1` isn't there, as on `main`). The god simulator's planet is `..\HexZoomWorld\god-world.json` (radius 30, the same names and edits); never change `world.json`. Named places Greenhollow 4-000, Eastmark
1-000, Old Watch 0-250. Never run the drive test on it (it paints and renames): copy it first.

## 3. Controls and drawing (Godot, `main.gd` + `hex_map.gdshader`)

- **E / Q** change `level` (1-4). Nothing else moves. **Wheel** zooms (`zoom_by`, eased, anchored under the mouse),
  from "whole planet fits" (`_whole_planet_px`) to deepest hexes ~320 px. **Drag / WASD** roll the planet. **Right-drag, R / F
  or the arrow keys** tilt and turn it (`orbit`), **T** looks straight down with north up and back, **- / +** make it flatter
  or taller (`relief`, not in the world file; a saved history keeps it with its view). Click inspects, Ctrl+Z undoes, Esc clears. The game starts on level 1 with the whole planet
  showing and slowly spinning.
- **Saves** (top row, Ctrl+O) lists a world's saved histories; **Ctrl+S** saves, **Ctrl+Shift+S** saves under a new name.
- **With a history** (bottom bar: New history, seed, speeds): **Space** pauses, **1-4** set the speed, **F1-F4** switch borders, settlements, roads and resources;
  a click also says whose the hex is, its settlement, what's left and who works there. **F5** hides the names of races and settlements (yours stay).
  The top row opens **Races, Technology, People, Events, History**; Esc closes one, **H** or **?** shows the help.
- **Space** is in level 1 hexes from the ball's centre: +z comes out through `cam`, +y is away from us when tilted, +x right.
  The flat map is laid round the ball from `cam` outward (azimuthal equidistant): `spot_of` / `_over`. The camera is
  orthographic. `leaning()` is the real tilt: at most 0.45 radians with the whole planet showing (there it would only roll it, and
  the map stretches badly past the horizon), 1.2 close up. The screen's middle is the ball's centre from far away and its
  surface at `cam` close up (`pivot` = `_nearness()`).
- **Columns, traced per pixel** (`follow` in the shader): each line of sight starts above the tallest top and goes from each
  hex straight to the next one it crosses, until it's under one's top: above the top at the way in means it hit the top,
  otherwise the side. Over level 2 hexes it's well above (`roofs`: the highest top in and around each) it skips a whole
  one at a time. A second line towards the sun makes the shadows. `pick()` in `main.gd` does the same for the mouse (without
  the skipping) and gives east, north and height; `bring()` puts something picked at a screen point, exactly; `to_screen()`
  is the way back. Change these together; `drive.gd` checks they agree.
- **Height scale:** `LIFT` x `ball` per metre, the same on every level, so mountains don't move when the level changes. An 8 km
  peak sticks out 4 % of the ball's radius, about 35 times the real Earth's.
- **Smooth edges:** 4 looks per pixel (`samples`); `_process` halves that if frames stay over 20 ms for 2 s.
- **Drawing a hit:** `draw_top` (art, `draw_shore`'s sand and surf, borders, river, resource, hover) or `draw_wall` (layers of rock at the same heights all
  over the planet, the land's colour hanging over the edge, a waterfall where a river crosses that side).
- **Textures per level** (hex n at `(n % 2048, n / 2048)`): `landN` (R8, the land, re-sent after every edit),
  `extraN` (RGBA8: river byte, resource and shore bits, flow, which sides it leaves by; sent only when the generated world changes, `_sent_map`) and `heightN` (RGBA8: the
  bytes of the surface height in metres, straight from a PackedInt32Array; re-sent after edits). Plus `roofs`, and `folk` for a history. 15 samplers
  with the art; the compatibility renderer allows 16.
- **Rivers and resources:** a river byte is bits 0-5 for the sides it crosses and bits 6-7 for its size (stream, river,
  big, great). Streams are drawn paler, or they don't show on dark rock, and fade out sooner from far away. How they're drawn: `river_at`. Resource icons only on levels 3-4 (levels 1-2 store
  the best resource inside, which would be on nearly every hex).

## 4. Architecture

```
dotnet/HexZoom.Core/            netstandard2.1, C# 9, no packages (must still drop into Unity)
  Hex.cs                        axial hex maths, petals, spiral numbering
  Planet.cs                     wrapping, positions, NumberOf(cell), NeighbourTables(deepest) (same as planet.gd's)
  WorldMap.cs                   the generator (section 5): Lands/Heights/Surfaces/Waters/Temperatures/Rains/Rivers/
                                Resources for levels 1-4, Plates, Downstream; LandAt/GroundAt for any level
  HexWorld.cs                   TerrainAt (edits over the map), GroundAt, LandsOn(level), BiomeAt, Vote (smoothing)
  ShownWorld.cs                 every level's shown land, tops, tallest/lowest and roofs in arrays; Update redoes only inside changed edits
  Terrain.cs                    Biome/Land/Resource/WaterKind enums, Ground, BiomeOf/AltitudeOf, Overview and Weights
  Pathfinder.cs                 paths over TerrainAt
dotnet/HexZoom.Cli/             hexzoom command; list/find/render read whole levels through LandsOn
godot/
  HexZoomGame.csproj, .sln      the game's C# (Godot.NET.Sdk 4.6.3, net9.0), references HexZoom.Core (built Release)
  SimHost.cs                    the history for GDScript: wraps sim/Planet/LiveSim
  panels/*.cs                   the Races, Technology, People, Events and History panels (PanelDock holds them; race colours in Ui.cs), SavesMenu
  map_names.gd                  the names on the map: the player's, races and settlements, none overlapping
  WorldBridge.cs                the world file, WorldMap and ShownWorld, handed over a whole level at a time as packed arrays
  hex_world.gd                  wraps WorldBridge for the rest of the game; loads on a thread; takes only the levels an edit changed
  planet.gd                     number-based, stores nothing per hex: the screen maths (find, address_of, at, way...)
  hex_map.gdshader              the whole map, per pixel (see section 3)
  main.gd                       view, input, UI; uploads land, river/resource and height textures
  art/*.png                     PixelLab set, 4 per land; art/icons the resources (made by art-source/make_art.py)
  tests/drive.gd                plays the real game: zoom, levels, hover, select, name, paint, undo, drag, reload
  tests/fingerprints.gd         the game's arrays against dotnet/HexZoom.Tests/fingerprints.json
  tests/shot.gd                 pictures of chosen places; --at for comparing two runs
  tests/live.gd, live_shots.gd, live_frames.gd, play150.gd    a history in the game: the same as hexzoom history, pictures, frame times
  tests/resume.gd               a year 100 save carried to 150 by the game started again (~10 min)
sim/                            the race simulation: Core, Races, Tests, reference histories
sim/Planet/                     the planet as their world (HexGrid, PlanetWorld, Homelands) and the history in the game
                                (LiveSim, LiveSaving, SimSnapshot, FolkMap, Claims, TileReport, PanelViews, PanelReader, Chronicle)
sim/Planet/Save/                saving a history: the serializer, the file, the folder of saves beside a world (SaveStore)
tools/play.ps1                  builds, then opens the game on the visible desktop
```

**Hex numbers:** a level 1 hex's number is its spiral index, and hex n's children are 7n to 7n + 6 in petal order.
`9-364` is ((9*7+3)*7+6)*7+4. Petal digits don't change when a hex is slid by a whole period, so only the level 1 hex
is wrapped. **Neighbour table** (`Planet.neighbours_on`): a hex's neighbour in direction d is either a sibling or child
q of its parent's neighbour in direction e, from a 7×6 table worked out with `Hex.parent`/`Hex.petal`; only level 1
needs real wrapping.

## 5. How a world is made

### The generator, `WorldMap`
All on the level 3 hexes (136,759 at radius 30), all whole numbers, in this order. Sequential choices use one SplitMix64
dice stream seeded `Mix(Mix(Mix(seed) ^ 0x6E0106) ^ 0xD1CE)`; per-hex randomness uses `Hash(Salt(k), n)` so it doesn't
depend on order. Smooth noise (`Noise`) adds random values level by level from level 1 down, blurring twice at each.
1. **Plates** (`GrowPlates`): `clamp(isqrt(n)/16, 4, 24)` seeds, shared breadth-first queue, each its own growth chance;
   each drifts on one of 12 headings at speed 1-5.
2. **Continents** (`GrowContinents`): 2-8 spread-out middles grown through one queue along fertility noise to 40-47 %
   of the planet, ignoring plates.
3. **Height** (`Raise`): continents -150 m at the shore rising 100 m a step to 350 m, ocean floor -2000/-3300/-4200 m
   by distance from a continent, plus noise. Each plate-edge hex takes the neighbour across it that presses hardest;
   every hex feels the nearest edge of its own plate (up to 8 steps) through a height profile per edge kind
   (`Profiles`: collision, Andes-type coastal range, trench, island arc, rift, ridge, passive), scaled by how hard
   the plates press and, if up, by ruggedness noise (but not mid-ocean ridges, which are smooth swells staying 2.5-3 km
   down). The island arc profile is a broad, deep underwater ridge. Then
   **volcanoes** (`Dome`, round parabolic domes measured by true distance, overlapping by max): 1 + plates/5 hotspots,
   each a chain of 5 volcanoes 3 hexes apart trailing behind its plate, the youngest 4500-7500 m over the floor and
   each older one a fifth lower (so the chain goes island, smaller islands, seamounts); each volcano is 2-4 domes of
   radius 3-4, the extra vents 1-2 hexes off and 60-100 % as high. Along island arc crests (edge distance 1), where
   `magma` noise is over `ArcQuiet`, up to 35 % of hexes get a dome of radius 3-4, 3400-5700 m. Hexes under any dome are `_volcanic` (hard rock).
4. **Sea level** (`FillWithWater`): 66-72 % of hexes end up below it; that level becomes 0.
   That ends the **land phase**; everything after is the **water phase** working on it (the owner's rule: build the
   land first, then the water; don't add stages in between). Islands come only from the land's shape: there is no
   step that stamps or removes them. (Before this, 1-hex profile peaks and hotspot cones left 60-90 specks per world;
   a stamped 19-hex island fix was tried and rejected as "forced".)
   **Plains and plateaus** (`LevelLand`), the land phase's last step, on land above the sea only: `broad` is the height blurred 4 times,
   and each hex's bumps over it are scaled by `rough` (worn-crust noise, 100-1900 per thousand; 300 at most beside a range, 700 in one,
   900 at rifts, 1000 on volcanoes), then the whole by `kept` (flat land has worn lower). Where swell noise is over `SwellFrom` the
   ground is lifted 350-1150 m. Near collisions and Andes-type edges (`_squeeze`, up to `SpreadReach` hexes in) the ground is
   raised to at least a tableland 1400-3600 m high (less where the plates press less), as wide as the spread noise says. Both lifts fade over the last 3 hexes to the sea.
5. **Resources** (`PlaceResources`) by the rock's story, as listed in the README; salt on dry lake beds comes in step 8.
6. **Weather** (`MakeWeather`): the wind's direction is rolled first. Then **climate zones** (`PlaceZones`, the owner's
   design): the level 1 hex with the most of each continent's land in and round it (land counted per level 1 hex, blurred 8
   times) is the middle of a zone; the zone is that and the 6 round it. It used to be the spot furthest from the sea, but then
   closing one channel sent climates to other continents. A middle within ~7 level 1 hexes of an earlier continent's is
   skipped. The dice pick one zone to be cold; of the two furthest from it one is dry and one wet; **all the rest are mild** (the owner's choice: exactly one each of cold, dry and wet).
   `Away` gives true squared distances on level 2, the short way round.
   - Warmth at sea level is every zone's `ZoneWarmth` averaged by 1 / squared distance, plus noise; 6.5 C colder per km up.
   - A dry zone's air sinks and blows outwards, so sea air can't get in and little rain falls; a wet one's rises and draws air
     in. That bends the world's prevailing wind out to about 7 level 1 hexes (`ZoneReach`). A mild zone gets storm
     fronts (`Fronts`), a little water whichever way the wind blows, so there are no big rain-shadow deserts there.
   - On level 2, 48 rounds of wind carrying water: sea adds water (more when warm), up to what air of that warmth can hold
     (`holds`), land rains 12 % plus more the more the air climbs, giving back 75 %. The year's rain is blurred twice, then goes
     down to level 3, more where the ground climbs into the wind. Land below sea level gets rain too (it silts up later).
   So each world has one big desert, plus small ones in the rain shadow of ranges. `hexzoom info` lists the zones.
7. **Erosion**, 6 passes (`Drain`, `Gather`, `Erode`): priority flood from the ocean with a bucket queue (first in,
   first out within a height, which both versions must keep: last in, first out made rivers zigzag across flat silted
   basins), add up rain downstream, lower each hex towards its
   downstream neighbour by `sqrt(flow) * 12 / 100` per thousand (doubled under ice), implicitly from the sea up, never
   below sea level or its outlet; then silt fills every hollow half way (`Silting = 50`).
   **Waves** (`MakeWaves`): for each of the 6 directions, waves start at 0 on a shore and grow towards 1000 over ~24 hexes of open sea,
   less over shallows, times how near that way is to the wind (`Blown`), spread a little to the sides. `_swell` keeps all 6, `Waves` the strongest.
   **Cutting** (`WearCoasts`), 6 passes: each land hex adds up the waves beating on its open sides, half as much again for each side past 3, and over
   `CalmWaves` loses rock from its foot (`_worn`), by hardness (noise, at least 1.5 for volcanoes and ranges). Its height stays, as a cliff, until it's all
   gone and leaves a -15 m shelf, which weakens the next waves. **Sand** (`DriftSand`): 80 % of that, plus what rivers bring (the last
   erosion pass), moves 12 rounds along the shore the way the waves push; storms and steep floors lose some. It raises the floor, and
   calm sandy shallows become land 4 m high. Level 4 (`ShapeShores`): strong waves drown the low ground between and keep the edge up to 260 m high;
   sandy shores are low; plenty of sand makes a strip of Sand hexes, under the cliff if there is one.
   About 8 islands of 1-2 level 3 hexes are left per world (tall volcano peaks).
8. **Lakes and rivers** (`SettleWater`): hollows under 25 m deep fill with mud. Each deeper one compares the water
   flowing in with what evaporates off it (600 + 6 per tenth of a degree, per hex): enough, and it's full and
   overflows; not, and it's a salt lake filled in proportion, or a dry salt flat if under 8 m. Rain is added up again,
   losing what lakes dry up. Then `RunRivers`: a river starts where a hex gathers 12,000 (mm x hexes), or less
   where the ground drops over 500 m to the next hex (by the square of the slope, how real channels start, down to 2,500), and
   runs on to the sea or a lake that keeps its water. Then each is followed up to its source, always up the branch with the most
   water, until 600 is left or it comes to ice. The other streams aren't shown: that's what keeps the number like an atlas's.
   **Bends** (`WanderRivers`): sources, lakes, mouths and drops of over 90 m a hex stay put. Between them a river, the biggest course
   first, is led two hexes to one side and then the other every 3 hexes, over free ground no more than 60 m above where the stretch
   starts, cutting only as deep as it takes to keep running downhill. A tributary left short follows the old channel until it's beside
   the river. Then silt raises any low hex so no river runs uphill.
   Inside lake basins nothing shows but a full lake's outlet. Sizes: stream below 12,000, then river, big
   river (6x) and great river (40x).
9. **Land** (`Classify`): see the code; ruggedness is the biggest drop to a neighbour's surface, scaled per level.
10. **Level 4** (`AddDetail`): each hex is 5/7 its level 3 hex's height and 2/7 the neighbour it faces, plus bumps as
    big as the ground is rough; water is decided from the height before the bumps so shores are clean. A level 3 river
    from a to b runs a's middle -> a's petal facing b -> b's petal facing a -> b's middle (those are always
    neighbours), which become the valley floor, cut down to the river's bed (`RiverBeds`: from the sea up, at most `GorgeSlope / sqrt(flow)`
    metres higher per level 3 hex, but at most `GorgeCut / 100 * sqrt(flow)` and `GorgeMost` deep). Under a stream they only lose their bumps. A deposit sits under one of the 7.
11. **Levels 1-2** (`SumUp`): commonest land (earlier on a tie), average heights and weather, best resource, and rivers
    crossing between them of size 2+ (level 2) or 3 (level 1).

### Edits, `HexWorld.RawTerrainAt` / `ShownWorld`
- **Heights follow edits:** where an edit shows another land than the generator made, the ground is raised or lowered just enough
  to suit it (`TerrainRules.Reshape`, `ShownWorld.Raise`, the table `Stands`); water put on land is a lake at
  that height. `ShownWorld` keeps the results in `Tops`, the game in `tops`. The fingerprints check them.
- Painted land wins. Otherwise generated land, unless a Biome/Altitude/HighLow edit applies: then biome and altitude
  start from the generated land's (`BiomeOf`, `AltitudeOf`), the edit overrides them, and land is rolled from the old
  `Terrain.cs` weights at level 4 (`Overview` above it). High/low is still rolled at level 3 for that.
- **Smoothing** (level 4, two passes, as before) now only changes rolled land inside those edits; generated and painted
  land is left alone but still votes. Smoothing generated land would wipe out single-hex peaks and river valleys.

## 6. Open items, in priority order

### 6.1 The 3D map, next steps

Not done: perspective (it's orthographic, so far hexes are as big as near ones), trees or other models standing on tiles, water
that sits a little below its shore, the sea floor seen through water, saving the tilt and relief with the world (only a saved history keeps them), and a touch or on-screen control.

### 6.2 The rest

1. **Tuning** (none of it configurable yet): sea share (66-72 %), plate and continent counts, profiles, erosion (12)
   and silting (50), lake depth (25 m), evaporation, wind, the Classify thresholds, river size thresholds. Seeds 7,
   42, 99, 1234, 5 and 2024 at radius 30 were looked at; `hexzoom info` and `compare` show the balance. Swamps are rare.
2. **Generator ideas not done:** wind varies only a little (no real wind belts, as there are no poles); deltas are just silted up
   shallows; resources from water (fish, clay) not done; lakes have no level 4 rivers inside; level 1-2
   rivers are just links between hexes a big river crosses.
   Rivers crossing dead-flat silted basins run side by side as parallel lines instead of joining up.
   Islands, if the owner wants more: coral
   reefs and atolls round old warm volcanoes; barrier islands along low sandy coasts; shelf islands cut off a coast.
3. **Territory names** (the 2D project has name lists in `assets/names`). Territories no longer exist; plates or
   river basins could carry names instead.
4. **More art:** use the settings of the sheets in the map art stage (64 px, hex_pointy, top-down, outline_mode segmentation). The first set,
   `633a0a8c-f95a-4a84-8e21-fb819038d246`, was louder and is no longer used.
5. **Load time:** the planet takes about 0.5 s at radius 30 (it was ~11 s in GDScript before god simulator stage 1), and the game
   is ready about 2.7 s after it's started, 1.7 s of that Godot's own start. Caching worlds would only save the 0.5 s.
6. **Size limits:** .NET radius up to 40; Godot shows 4 levels only up to radius 30 (`WorldBridge.MaxHexes = 1000000`); above that
   it shows 3.

## 7. Rules that must not be broken

1. **One generator.** The game uses `HexZoom.Core`; there's no second copy to keep in step. After a change that could touch
   the world, run `dotnet test` and `godot/tests/fingerprints.gd`; rewrite the fingerprints only for a change that's meant (section 2).
2. **Every hex is an identical hexagon with 6 neighbours.** No pentagons (the owner insists).
3. **Pictures turn with their hex**: every level is the one above turned 19.1°, pictures and all, as in the Unity
   original. Never turn the art back to north-up.
4. **`HexZoom.Core` stays netstandard2.1 / C# 9 / no packages.**
5. Changing `WorldMap`, `TerrainAt`, smoothing, the tables, the hashing or the numbering **changes every existing
   world**, including the owner's. Say so before doing it. The generator uses only whole numbers, so a seed makes the
   same world on every machine: no floating point in it.
6. Enums are stored by name in world files and by number in Godot: **only append** new Biome/Land values.
7. Keep growth breadth first through one shared queue, so no plate or continent runs away.

## 8. Gotchas

- **Shader mistakes don't stop the game:** Godot prints SHADER ERROR and draws nothing or white. Look at a `shot.gd` picture
  after every shader change; `drive.gd` only checks the GDScript half.
- **Floats in the 3D maths are 32-bit** in the shader and in Vector3: work from the surface at `cam` outwards, and never
  take `acos` of nearly 1 (`atan` of the small sideways part is exact).
- **Build before running Godot by hand:** Godot runs `godot/.godot/mono/temp/bin/Debug/HexZoomGame.dll` (with Core in Release
  beside it) and doesn't build it. After changing Core or `WorldBridge.cs`, `dotnet build godot/HexZoomGame.sln`, or use
  `tools\play.ps1`. `hexzoom` has its own Release build: `dotnet test` doesn't rebuild that.
- **C# from GDScript:** `load("res://WorldBridge.cs").new()`, and its methods and properties keep their C# names
  (`Reload()`, `Generation`). A C# array comes back as a new packed array, a copy, so `hex_world.gd` only takes the levels
  `TakeChangedFrom()` says have changed.
- **The bucket queue in `Drain`** pops the earliest pushed hex of the lowest height first (`Queue` keeps a tail per
  height). Keep that, or rivers and lakes come out different (the fingerprints will say).
- **Don't call `TerrainAt` for a whole level** in .NET: it walks the address and the edits each time. Use
  `LandsOn(level)`, or `world.Map` for generated values.
- **GDScript packed arrays** are shared when assigned or passed (checked in 4.6: writing to a local copy taken from an
  `Array[PackedByteArray]` writes to the original). `pass` is a keyword and `floor`/`hash` are built-ins: don't name variables so.
- **The art is squashed:** each PixelLab tile fills its whole 64×64 square, so the shader stretches y by 0.866.
- **Hover follows the real pointer:** `_mouse_over` comes from mouse_entered/exited, so a test window on the owner's
  desktop loses hover if the real pointer is outside it. drive.gd sets `_mouse_over = true` before the hover check.
- **A history:** the sim keeps state in statics, so one history per process at a time; anything the inspector or a panel reads must not change it.
- **Long rich text is slow to lay out** in Godot (300 wrapped lines: 140 ms in one frame). The Events list shows 80 at a time.
- **Drive test:** needs a real display. It paints and renames, so give it a copy of a world.
- **`hexzoom map`** with no `--level` shows level 1 when level 2 has over 5,000 hexes; `find` and `list` search up
  to 1,000,000 hexes.
- **Files without `Radius`** are read as radius 5; `hexzoom new` and the game's new worlds use 30.
- `user://world.json` (Godot's app data) is a radius 5 world the game made when launched without `--world`.
