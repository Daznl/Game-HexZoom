# Settlement stores (plan)

**Status:** plan, not built. Stage branch `settlement-stores`. Written 2026-10-10.
This is stage 1 of 2. Stage 2 is wealth and a paid market (`WEALTH.md`), which replaces the free
gifts between races.

## Why

Today a race has **one store**. Ore mined at a far outpost is in the capital's pile the same day,
and a camp of ten eats from the same granary as a city of a thousand. Settlements can't trade with
each other because there's nothing to trade. The owner wants each settlement to have its own
store, so that settlements of a race depend on their own land and, in stage 2, buy from each other
and from other races with wealth.

## The owner's decisions (2026-10-10)

- **Each settlement keeps its own store**: food, wood, ore, rare stones, craft materials (hides,
  wool, ...) and goods (tools, clothes, ...).
- **People work only for their own settlement**: its land and its workshops. What they gather or
  make goes into its store.
- **Stores first, then wealth**, as two stages.
- **In stage 1 a settlement is on its own.** Nothing moves between settlements except what settlers
  carry. New settlers bring about a year's food and the founding wood from their old home. A short
  settlement goes hungry until stage 2 lets it buy.
- **Stage 2:** settlements of the same race **buy and sell with wealth**, like foreign races. They
  can always trade with each other. Distance cuts how much gets through, and Roads (and merchants)
  raise it. Trade with other races still needs Barter and merchants.

## How the game works today (what this changes)

- `ResourceManager.resourceStruct` holds the race's food, wood, ore, rare stones and their daily
  production. `TradeManager` holds the craft materials and goods. All of them are race-wide.
- Jobs are race-wide. A gathering job is on a tile (`JobManager.workedTiles`), and each tile
  remembers its walk from the nearest settlement but not which one. Anyone in the race can take any job.
- Workshops and civic buildings belong to a town (`Town.Works`), but their workers can live
  anywhere.
- Building sites belong to a town but pay from the race store (`BuildingManager.PayForWork`, which
  already takes the store as a parameter).
- A person's home is `Settlements.HomeOf`: their house's town, or the capital if they have no
  house.
- Spoilage, storage (granaries), famine, rationing, the food outlook that drives births, and
  shortages (`ResourceNeeds`) are all worked out for the whole race.

## Design

### 1. A store per settlement

- `Town` gets its own store: a `ResourceStruct` for food, wood, ore and rare stones, plus a
  dictionary each for craft materials and goods.
- The race keeps **totals** (the sum over its towns) for the screens, timeline and technology
  monitors, and for anything that is still race-wide (below). Nothing is stored race-wide any more.
- The race's starting food goes to its first settlement.

### 2. Land and jobs belong to a settlement

- Each worked tile belongs to its **nearest settlement** (the older one on a tie). It already keeps
  that distance; now it keeps the town too. When a new settlement is founded closer to a tile, the
  tile moves to it (as its distance already does).
- Each job knows its town: a gathering job through its tile, a trade job through its workshop, a
  builder through its site.
- **People take only their own settlement's jobs** (`HomeOf`). The homeless count as the capital's,
  as they do for crowding.
- Job balancing runs per settlement: farmers by that settlement's food (`BalanceFoodWorkers`), the
  kept miners (`KeepMiners`) by its ore land, idle workers into its open jobs. A settlement with
  more people than jobs has idle people even when a sister settlement is short of hands. They fix
  that by moving house (below), not by walking to work.

### 3. Food per settlement

- Each settlement's workers feed its store, and its people eat from it. Rationing, hunger and
  hunger deaths are per settlement: a starving camp no longer drains the capital, and a famine in
  the capital no longer spares a camp.
- Spoilage and storage per settlement. Granaries and pottery count where they are, and
  overcrowding cuts food only in the crowded settlement (it does that already).
- Births follow the food outlook of the parents' settlement.
- The harvest roll (good year, drought) stays race-wide for now.

### 4. Building per settlement

- A site pays its wood and ore from its own town's store (`PayForWork` gets the town's store).
- Housing and workshop planners (`HousingPlanner`, `TownPlanner`) check the store of the town
  they would build in.
- Builders work on their own town's sites.

### 5. Trades per settlement

- A workshop's workers take materials from their town's store and put goods into it.
- **Goods serve their own settlement.** A town's tools serve its own workers, and its clothes its
  own people. The race-wide effect of a good (`TradeManager.Modifier`, which feeds the technology
  modifiers) becomes the average over the settlements, weighted by people. That way technology
  stays race-wide.
- How many work in each trade is planned per settlement, from its own demand and materials.
- Technology practice stays race-wide: every worker's day still counts for the race.

### 6. Founding and moving

- When a settlement is founded, the settlers take the founding wood (up to 100, as now) from the
  settlement they leave, plus **a year's food for the first residents**.
- When a household moves house to another settlement, it takes a year's food with it (or what its
  old settlement can spare). This is the only way food moves between settlements in stage 1.
- New houses still go to the settlement with most room. Now a settlement with spare jobs and food
  is also more attractive than one with idle people (a small extra term, tuned in step 7).

### 7. Shortages and founding new settlements

- Shortages (`ResourceNeeds`: ore, wood, rare stones) are measured per settlement. The race
  founds a new settlement for the material its settlements are shortest of, weighted by their
  people, so sites are still scored as they are now.
- A settlement short of a material that its land can't give stays short until stage 2. That
  shortage is what stage 2's market is for.

### 8. Trade between races (until stage 2)

- The monthly gift (`SellToContacts`) stays, but works settlement by settlement. A seller's
  settlements with spare goods give to the buyer's settlements that are short, nearest first.
  Stage 2 replaces it with buying.

### 9. Where it shows

- **Races tab:** a table of settlements with their people and store (food, wood, ore, tools) and
  what each is short of. The race's totals stay where they are.
- **Timeline:** a "HUNGER <town>" event when a settlement starts going hungry while its race as a
  whole has food. Settlements' food is counted in a new CSV column.
- **People tab:** a person's settlement is already shown. Their job's settlement is the same by
  design.

## Build order (one commit each, on `settlement-stores`)

1. **Store per town, race totals:** move the store into `Town`, with all of it held by the first
   town and every reader going through race totals. No behaviour change: **the timeline must be
   byte-identical** to `main`.
2. **Land and jobs to towns:** each worked tile and each job knows its town. People still take any
   job (byte-identical again). Test: a tile goes to the nearest town and moves when a closer one
   is founded.
3. **Own settlement's jobs:** people take only their town's jobs, and balancing runs per town.
   Gathered resources go to the job's town. Tests: a worker never holds another town's job, and
   ore from an outpost's mine goes into the outpost's store.
4. **Food per town:** eating, rationing, hunger, spoilage and storage per town. Settlers and
   movers carry food. Tests: one town starves while another eats, and a new camp starts with a
   year's food.
5. **Building and trades per town:** sites pay from their town, workshops use and fill their
   town's store, goods serve their town, and the gift between races goes town by town. Tests: a
   site in a town with no ore waits even if another town has some, and a town's tools serve only
   its workers.
6. **Screens and timeline:** the settlement table in the Races tab, the HUNGER event and the CSV
   column.
7. **Measure seeds 1-3 (150 years) against `main`:** population, settlements, hunger deaths,
   technology timing, run time. Then tune the house choice (section 6) and anything that
   collapses.
8. **Docs:** `FOOD.md`, `WORK.md`, `BUILDINGS.md`, `HOUSING.md`, `EXPLORATION_AND_SETTLEMENTS.md`,
   `ARCHITECTURE.md`, `HANDOFF.md`, and `WEALTH.md` updated to build on settlement stores.

## Risks to watch

- **New settlements starve.** A camp founded for ore on poor land can't feed itself once its
  year's food runs out. The settlement goes hungry, people die or move back (by house choice),
  and it shrinks. That's realistic, but if most new settlements fail it's too harsh until stage 2.
  If so, settlers bring more food, or sites need a little farmland too.
- **Idle hands in one town, open jobs in the next.** A race's people are less used than now.
  Watch the idle share (it lowers births: `JobManager.BirthModifierForIdle`) and the house choice
  that should fix it.
- **The capital's homeless** all count in the capital. In a race that is short of wood they crowd
  the capital and work only its land.
- **Speed.** The daily loops (production, eating, trades) run per town instead of per race. Towns
  are few (most races have 1-20), but the monitors and `SpeedProbe` should be checked at step 7.
- **Balance moves a lot.** Professions phase 3 balance isn't settled yet. Re-measure after this
  stage rather than before.

## Later

- Stage 2: wealth, prices, a market between settlements and with other races (`WEALTH.md`).
- Per-settlement harvest and weather, and illness kept to its own settlement's food.
- Carts, pack animals and ships carrying more between settlements (stage 2 reach).
