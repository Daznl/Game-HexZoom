# Resources that run out and grow back (plan)

**Status:** branch `resources` (on `workers-in-place`). **Phases 0 and 1 built** (2026-10-12):
`ResourceMonitor`; every worked tile keeps its stock (`TileStock`, `Land`), shown in the tile
inspector; runs byte-identical. **Phase 2 built:** forests kept, worked hard or cleared by each
settlement's needs; woodland foraged, not farmed. **The world ledger built:** every flow booked,
checked monthly; what still comes from nothing is listed. Next: phase 3.

## Owner's brief

"I would like less settlements, those are all quite high. But maybe this is a resourcing issue.
Logging requires regrowth and ore can become depleted. Food needs time to grow back. Farms have
cycles but still require the non-food stages to be processed. Realistically change the way
resources work, just like in real life."

The owner's answers (2026-10-12):

- **Wood:** forests regrow slowly (decades); a tile cut bare becomes cleared land that can be farmed.
- **Ore and rare stones:** finite; mining technologies reach deeper into what is left.
- **Farming:** all four: sow, grow and harvest; grain must be processed before it is food; soil
  tires (fallow and rotation); game and fish thin out and come back.
- **Fewer settlements:** spent camps empty out; found only under real need; measure first, then
  tune. A settlement that runs out can be abandoned and become a ruin, and clicking it says so
  ("Ruins of Ashford: founded Y75 for ore; abandoned Y140, its ore seam worked out").

## How it works today

- Every worked tile gives the same yield every day, forever (`JobManager` makes the jobs, with
  fixed `ResourcesGathered`; `ResourceManager.Day` adds them up). Forests never thin, seams never
  run out, game and fish never get scarce.
- Food comes in daily, times the season (spring 1.0, summer 1.3, autumn 1.6, winter 0.2) and the
  year's harvest roll. Nothing needs processing.
- A settlement stores a winter's food to begin with (0.25 years of need, up to about 0.7 with
  technology); more rots at half a month (`FOOD.md`).
- The map gives every resource tile a richness 0-100 (`Block.resourcesAmount`, from the
  generator's `[x, y, amount]` lists); the simulation ignores it. Aethelgard: 22,951 wood tiles,
  1,922 main ore, 4,450 bonus ore, 3,178 rare stone, 7,186 game.
- Foundings (Aethelgard, seed 1, Y150): about half for farmland, then overcrowding, ore, wood and
  rare stones. **Depletion alone could raise the count**: a race whose mine is spent founds
  another mining camp. Hence phase 7.

Everything below needs no change to the map generator or `DATA_CONTRACT.md`: the richness is the
starting reserve, and all changes after that live in the simulation.

## The plan

### Phase 0: measure (no behaviour change)

`ResourceMonitor` (diagnostic): per race per decade, settlements, foundings by reason, wood and
ore income and stock, and (once built) tiles cut bare, seams spent, stocks of game and fish,
fields resting, settlements abandoned. Baseline: Aethelgard seeds 1-5 and the bundled world
seed 1 at Y150, from `workers-in-place`.

### Phase 1: tiles remember (no behaviour change)

Each worked tile (`JobManager.WorkedTile`) keeps its state: the standing wood, the ore or stone
left, the game or fish, the soil's strength. Starting values from the map's richness. What is
gathered each day is taken from the tile; once a month each worked tile regrows and its jobs'
yields are set from its state. Only worked tiles are tracked and only monthly, so the daily
simulation stays as it is (one subtraction per job a day). Runs byte-identical while every
effect is off. Shown in the tile inspector ("Forest: 340 of 800 wood; regrowing").

### Phase 2: forests, managed by need

Owner (2026-10-12): "we don't always want to cut a tile bare, we need a way of organising this
based on needs; you cannot farm on wooded areas, so cutting the trees can open this up."

- **A forest tile holds wood:** `richness x WoodPerPoint` (tuned from phase 0's numbers). A tile
  left alone regrows along an S-curve, back to full in about 50 years (`tree_planting` faster).
  It grows back fastest at about half full, so a forest kept at half gives the most wood year
  after year.
- **Woodland can't be farmed.** A wooded tile has no fields (today forests farm at forest
  fertility): only woodcutting, hunting and foraging. Clearing it opens it to farming.
- **Each settlement manages its forests by what it needs,** once a year, tile by tile:
  - **Kept** (the default): woodcutters take only what grows back, so the forest stays. Each
    tile's woodcutter jobs are opened to match its regrowth.
  - **Worked hard:** when the settlement needs more wood than its kept forests give (its use,
    its building sites, what the market sells), the forests furthest from its fields are cut
    faster than they grow, down to a floor (a quarter of full), and then left to recover.
  - **Cleared for fields:** when the settlement is short of farmland (the same test as founding
    for farmland), the wooded tiles nearest home and best for crops are cut bare. The wood goes
    to the store; the tile becomes cleared land and gets fields. A settlement always keeps
    enough forest for its own wood if it has it.
  Clearing first, then founding: a settlement short of farmland with forest near home clears
  before the race founds a new settlement for land.
- **Cleared land** farms like open ground of its terrain and is walked like open ground; it is
  drawn without trees (the tile's `hasWood` goes off and the map redraws it). Cleared land left
  unworked for years (an abandoned settlement's fields) grows back to forest.
- The tile inspector says each forest's state: "Forest, kept: 520 of 800 wood", "Being cleared
  for fields (Y92)", "Cleared land (Y95)".
- **Risk:** taking fields off wooded tiles cuts farmland at first (more founding for land) until
  clearing makes it up. Measured against phase 1.

**Built** (2026-10-12): `Forests` (Races/Settlements), monthly per settlement, before jobs are
handed out; `Land.Take` cuts wood only down to the forest's floor and the store gets only what
was cut; `JobManager`: no fields on wooded tiles, `Job.Closed`, `BeginClearing`, `ClearForest`.
As built, with what the first runs taught:

- **Wood a settlement wants on hand:** what its building sites owe, a year of its trades' use, and
  2 a person (at least 100). Short of it, it opens enough woodcutting jobs to make it up in half a
  year (best yields first) and works its forests hard; with enough, every woodcutting job is
  closed. Closed jobs don't count as sources when the race weighs a wood shortage.
- **Forest sizes:** 1,000 wood a point of richness (first guess 100 was far too little: races
  founded for wood everywhere). A kept forest of richness 50 regrows about 1,400 a year at half,
  about one woodcutter's work, so a kept tile keeps one woodcutter busy for good.
- **Clearing** takes about 1,000 worker-days a tile, however much timber it holds (felled and
  burnt; the woodcutters carry home their day's load): four clearers, under a year. Tied to the
  timber at first, a rich forest took a small band decades. Clearing jobs rank as planned work
  (`JobManager.ClearingPriority` 20, below a new settlement's builders at 40), else nobody took
  them. One tile at a time per settlement, the most fertile then the nearest, as long as the
  forests left regrow at least a year of its wood (`WoodPerPersonYear` 1 a person).
- **A settlement stands in a clearing:** the wooded tiles beside it start cleared. **Woodland is
  foraged:** a wooded tile has one foraging job (a fifth of a first field's yield, counted as a
  poor field), replaced by fields when cleared. Without these, races that started in forest had
  no food work at all and died out (seed 1, Aethelgard: 4 of 13 races extinct by Y150).
- **Hunting is food** (two fixes of old behaviour that clearing exposed): game follows the food
  priority in every food state (it fell with wood and ore when a settlement starved), and the
  monthly reshuffle leaves hunters alone and food balancing fills hunting jobs too. Before, each
  month one hunter went to a clearing job and was then pulled onto a poor field, until a forest
  band had no hunters and starved (bundled world: Pellanor, extinct at Y62).
- **Map:** a cleared tile loses `hasWood` and the map redraws its resources and minimap
  (`GameManager.LandChanged`). The tile inspector says how each forest is managed.
- **A wood shortage** sends settlers only when no forest could give more: a woodcutting job its
  settlement closed counts as a source it could open again, unless its forest is resting. (At
  first closed jobs didn't count, so every shortage looked unanswerable: 265 settlements founded
  for wood on 5 seeds, against 9.)
- Not built yet: cleared land left unworked growing back to forest (comes with phase 7's
  abandoned settlements).

**Changed since** (2026-12-17, package L2 of `docs/REAL_WORLD_PLAN.md`; decisions 116-118; where the lines above differ, these
count): a new settlement's wooded neighbours are no longer cleared for free; clearing no longer burns wood, all that is felled
reaches the store; a settlement may also clear a wooded tile by raising a plot on it (`LandPlanner`, twice the labour, only if
its other forests regrow what it uses); and a hungry settlement forages without a camp.

**Measured** (Aethelgard, seeds 1-5, Y150, against phase 1):

| | Phase 1 | Phase 2 |
|---|---|---|
| People | 122,205 | 124,182 (+2 %; by seed -2, +23, +14, -10, -3 %) |
| Settlements | 402 | 435 (+8 %) |
| Founded for farmland / crowding / ore / wood / rare stones | 231 / 66 / 29 / 9 / 2 | 116 / 200 / 23 / 21 / 10 |
| Wood in store | 12-22 million | 0.2-0.3 million |
| Forest tiles cleared (beside settlements and for fields) | 0 | 4,560 |
| Races extinct | 0 | 0 |

Farmland foundings halved (settlements clear first), but settlements then grow in place until
overcrowded and found for crowding instead: the founding bar is phase 7's work. Miners rose
(114-191 -> 139-220 on Aethelgard, ore in store 11-14 million): with woodcutting closed, idle
people go to the mines, which still dig whether or not ore is needed (phase 3).
Speed: the bundled world's 150 years take 93 s against 39 s, all from the larger population
(SpeedProbe: the last decade 33.7 s for 11,700 people against 16.2 s for 7,700; the cost per
person is unchanged).

### The world ledger (before phase 3)

Owner (2026-10-12): "Think of the map as an entity with stuff. That stuff exists when the map is
created and you can remove and add things to that map but it still exists. We do not just create
out of nothing. Trees come from the forest. A forest has so much wood and this is limited. The
earth has ore but this is finite too. Food can grow and be harvested, so the map can increase its
resources like food and wood over time, and this could be helped by the people living in the
world. Wood can be converted into timber but timber does not just spawn and wood get deleted."

**The rule.** Every unit of stuff is somewhere: on a tile, in a store, at a building site, carried
on the road, or built into a building. It changes only by:

1. **Moving** (tile to store, store to store, store to a traveller's pack): the world's total is
   unchanged.
2. **A recipe** (inputs used, outputs made; today: goods from materials; later wood -> timber,
   ore -> metal, grain -> flour).
3. **Growing on the map:** forests regrow, crops ripen, game and fish breed (later helped by
   people: planting, tending, manuring).
4. **Being used up, by name:** eaten, rotted, burnt, worn out. Gone, but counted (owner).

**The check.** `WorldLedger` keeps every flow by material and reason. Each month, for each material:
what is held now (tiles + stores + sites + on the road + built into buildings) must equal what was
held + what the map gave as its opening stock (a tile's stock is counted when it is first worked)
+ grown + made - used - used up. A mismatch is stuff created or lost unnoticed: a test fails and
names the material and the month. Leaks not yet fixed are booked under their own names
("from nothing: herds' food"), so the report lists what is left to fix and each phase removes some.

**Leaks found** (2026-10-12), and where each is fixed:

| Leak | Fixed in |
|---|---|
| A race's first settlement gets 20,000 food from nothing | ledger step: the band starts with a season's food gathered from the land round its start (owner) |
| Builders at a founding site fell 3 wood a day from nothing | ledger step: from the forest tile |
| Scouts forage on the way (half their food) from nothing | ledger step: from the game on the tiles they cross |
| Mines bring in ore whatever the seam holds | done 2026-12-17 (ore and rare stone only out of seams; untested) |
| Hunting and fishing bring in food whatever the game and fish | phase 4 |
| Herds give food, hides and wool with no animals | done 2026-12-17 (herds are animals; hunters' hides are still from nothing) |
| Hunters bring in hides from nothing | phase 4 (hides from the animals killed) |
| Field food appears daily | it is growth (booked as grown) until phase 5 grows it on the field |

**Processing chains** (timber, metal, flour) come after the ledger holds (owner: ledger first).

**Built** (2026-10-12): `WorldLedger` (Core, `GameManager.Ledger`) and `Ledger` (Races/Settlements:
booking, `Held`, `Mismatches`, `Report`). Every flow is booked where it happens: a tile's opening
stock, regrowth, the first band's food, field food (grown), game and fish taken and the food made
from them, eating (stores, sites, scouts, food packed for the road), rotting, wood burnt clearing,
materials built into buildings (paid in step with the work; a building's materials leave
circulation), materials used and goods made by trades, goods worn out, food left at abandoned
sites or lost with the dead or lost scouts. `LedgerTests` runs the bundled world 150 years and
checks every month that what the world holds matches its books (within 1 in 10,000: settlements
keep goods and hides as single-precision numbers, which drift; move them to doubles in phase 4).
Tile stocks are doubles.

Fixed on the way: the first band arrives with a season's food (10 people x 90 days = 900) booked
as gathered from the land, not 20,000 from nothing; builders at a founding site fell from the
forests round it; households moving house share their food in whole units (the remainder used to
vanish); scouts pack whole food; food left at an abandoned site is gone (builders walking home
used to pack food from it after the books had written it off); a traveller who dies on the road
loses the food they carried. Scouts' foraging is wild food eaten where it grows (neither in nor out).

**Still from nothing** (bundled world, seed 1, 150 years): herds' food 19.9 million (16 % of all food),
herds' wool 10.7 million, hides 4.6 million (hunters and herds), ore 9.6 million of the 10.3 million
mined (beyond what the seams hold), rare stones 1.8 million of 1.9 million. Phases 3 and 4 remove
these. Also seen: fish 3.5 million caught against 2.6 million regrown (waters fished down), food
eaten 127 million against 21 million rotted.

**Measured** (Aethelgard, seeds 1-5, Y150, against phase 2): people 124,182 -> 123,576, settlements
435 -> 439; one race extinct (seed 5, Khaszarans, 1,038 people in phase 2; possibly the smaller
starting store, not checked), while seed 5's Icarites went 45 -> 387.

### Wealth: barter, then coins (a stage after the ledger)

Owner (2026-10-12): "I can imagine that bartering is how everything started, so do this, and then
add in the coins technology. This could just be wood for all I care, it just needs to represent
value, and each race will have different values for those coins. The coin only means something to
the race, and other races can exchange coins back and forth but they have different values. Just
like real life."

- **Barter first:** settlements trade goods for goods at each side's values (the market's
  matching already values every item per settlement); no purses, no income from nothing.
- **Coins with a technology** (Currency): a race mints coins from a material it chooses (stuff,
  so it obeys the ledger). A coin is worth what that race's settlements value it at; within the
  race coins replace barter. Between races coins are exchanged at a rate set by what each race's
  coins buy at home, so the same coin is worth more to one race than another.
- Replaces today's purses (0.5 wealth a person a month from nothing). Planned with the owner
  before it is built.

### Phase 3: ore and rare stones

- A seam holds `richness x OrePerPoint` (rare stones `x LuxuryPerPoint`). Without mining
  technology a race reaches the surface share only; `mining`, `bronze_working`, `iron_working`
  and `steel` each reach deeper (for example 30 %, 50 %, 70 %, 85 %, 100 %).
- Yield holds until the reachable ore is nearly gone, then falls; spent, the jobs close and the
  tile shows a worked-out mine. A new technology reopens what is newly in reach.
- The existing ore shortage then sends scouts and founds mining camps elsewhere (and phase 7
  empties the old ones).

### Phase 4: game and fish

- Each game tile and fishing water has a stock (game from the map's richness; fish by water:
  sea, lake, river). Hunting and fishing take from it; it regrows by births, fastest when about
  half full (a logistic curve), so light hunting is sustainable and heavy hunting empties it for
  years.
- Yield follows the stock. Fish stocks are large (the sea is big); a lake or a shore worked by
  a big town thins. `selective_breeding` does nothing here (that is herds).

### Phase 5: the farming year

- **Sow, grow, harvest.** Spring: farmers plough and sow (work, no food). Summer: they tend the
  crop, which grows in the fields (a standing crop per settlement). Autumn: the harvest brings
  it in, times the year's harvest roll and drought or blight. Winter: no field work (see
  processing). Gathering (game, fish) and herds stay through the year, by season.
- **The store must last to the next harvest.** Today's storage (0.25-0.7 years) was built for
  food that arrives daily; grain in a barn keeps far better. So a settlement keeps **grain**
  (raw, keeps at about 1 % a month, stored up to a year and a half of need with granaries) and
  **food** (ready to eat, today's store and spoilage).
- **Processing.** Grain is threshed and milled into food: farmers do it over the winter (and
  through the year as it is needed), millers and `mills` do it faster (a miller grinds for many).
  Food comes out of grain only as fast as the work allows, so a settlement with grain and nobody
  to process it goes hungry. Game, fish and slaughtered stock are fresh food: they rot fast
  unless dried or smoked (`food_drying`, smokers), which turns them into food that keeps.
- Births and moving already follow the food outlook; with a yearly harvest it is the harvest
  against a year's need.
- **Risk:** the biggest change to how races grow. Built behind one switch and measured on its
  own before the next phase.

### Phase 6: tired soil

- Each field's strength falls a little each year it is cropped and recovers when it rests.
  Without technology, a field worked every year falls towards half; resting a year in two or
  three keeps it near full. `plough` raises yields but tires the soil faster; `crop_rotation`
  (three fields) and manure from herds (`husbandry`, herds on the land) slow the fall.
- Settlements rest their weakest fields when they have land to spare (a share of fields fallow
  each year), and work everything when short of food (and pay for it later).

**Built** (2026-12-17) as package L3 of `docs/REAL_WORLD_PLAN.md`, untested, and differently (decisions 130-138, which count):
resting is a rule, not a choice made when there is land to spare, and being short of food doesn't reopen a resting field.

### Phase 7: settlements empty out and found less

- **Spent camps empty out.** A settlement whose reason is gone (its seam spent, its forest cut,
  its land worn out and not enough work left) loses households to its sisters through the
  existing moving (`Settlements.Migrate`: people with no work move to where there is work).
  When nobody lives there it is **abandoned**: it leaves the race's settlements, its buildings
  stand empty, and its tile shows **ruins**. The tile inspector: "Ruins of Ashford (Elsie):
  founded Y75 for ore; abandoned Y140, its ore seam worked out; at most 140 people (Y110)". The
  event log and the timeline record it. A ruin can be resettled later (a founding on it starts
  with its walls).
- **Found only under real need.** Founding for farmland today fires when 85 % of the open food
  jobs are taken or the best free field is poor (`ExplorationManager.FoodLandTaken`). Raise the
  bar (for example 95 %, and only while the settlement's food outlook is short), then measure.
- **Measure, then tune.** After phases 2-6, compare settlements per race at Y150 with phase 0's
  baseline, and tune the founding thresholds with the owner.

## Phases 0 and 1 measured

**Built:** `ResourceMonitor` (Tests; `RES_WORLD`, `RES_SEED`, `RES_YEARS`, `RES_EVERY`; writes
`diagnostics/resources-seed<N>.txt`). `TileStock` (Core, on `GameManager.Land`, one per tile,
made the first time it is worked) and `Land` (Races/Settlements): starting stocks from the map's
richness (wood 100 a point, ore 100, rare stone 50, game 20; fish 5,000 sea, 2,000 lake, 1,000
river or shore), each day's gathering taken off the tile (`Job.Stock`), and a monthly logistic
regrowth of wood (0.11 a year), game (0.5) and fish (0.6) on the tiles below full only, for the
whole world (`RaceSystem`). The tile inspector shows "Left on the land: Wood 3,400 of 5,000 left,
regrowing (1,600 taken)". Nothing reads the stocks yet: the 150-year timeline is byte-identical,
and as fast (39 s against 40-43 s). Tests: `LandTests`.

**Baseline** (Aethelgard, Y150, from `workers-in-place`):

| Seed | People | Settlements | First / farmland / crowding / ore / wood / rare stones | Wood stored | Ore stored |
|---|---|---|---|---|---|
| 1 | 24,949 | 80 | 13 / 51 / 11 / 5 / 0 / 0 | 17.5 M | 12.0 M |
| 2 | 16,703 | 59 | 13 / 32 / 3 / 5 / 5 / 1 | 12.0 M | 11.6 M |
| 3 | 17,211 | 68 | 13 / 37 / 6 / 9 / 3 / 0 | 16.6 M | 7.0 M |
| 4 | 28,021 | 87 | 13 / 51 / 16 / 5 / 1 / 1 | 22.3 M | 9.7 M |
| 5 | 35,321 | 108 | 13 / 60 / 30 / 5 / 0 / 0 | 13.7 M | 8.3 M |

What it shows:

- **Farmland drives founding:** 231 of the 337 settlements founded after the first are for
  farmland, 66 for crowding, only 41 for ore, wood or rare stones. Fewer settlements has to come
  mostly from food land (phases 2, 5, 6) and the founding bar (phase 7).
- **Wood and ore pile up:** 12-22 million wood and 7-12 million ore in store by Y150 (a building
  costs at most a few hundred). Idle people are put on any open job, woodcutting and mining
  included, whether or not the settlement needs any. With stocks on the land this is waste:
  seed 1 has **259 ore seams worked out** by Y150 and 37 % of the ore on worked tiles left, with
  nothing yet reacting. **Added to phase 2 and 3: gather by need.** Woodcutter and miner jobs
  open to what the settlement uses and wants on hand (as trades already do), not to every tile.
- The starting stock sizes are a first guess; phases 2 and 3 tune them once gathering follows need.

## Order and measuring

Each phase on its own commit, tests passing, measured against the one before on Aethelgard
seeds 1-5 and the bundled seed 1 (people, settlements and foundings by reason, hunger, wood and
ore stocks). Phase 1 runs byte-identical. Phases 5 and 7 are the big ones for growth; the
others mostly change where races work and why they found.

Speed: tile state is kept only for worked tiles and updated monthly; the daily cost is one
subtraction per job. Check with `SpeedProbe` after phases 1 and 5.

## Questions for later

- How long forests take to regrow (50 years proposed) and how many years a seam lasts.
- Whether ruins can be resettled by other races (proposed: yes, any race).
- Map pictures for cleared land, worked-out mines and ruins (the map art has none yet).
