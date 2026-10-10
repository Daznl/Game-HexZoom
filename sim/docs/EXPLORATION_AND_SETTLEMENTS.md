# Exploration and settlements (plan)

**Status:** built on branch `exploration-and-settlements` (2026-10-07). The plan below is kept as
written; **"As built"** says where the build differs and what it does on seed 1. Comes **before**
`WEALTH.md`: wealth is earned and spent by settlements, and trade needs routes that explorers have found.

## As built

Code: `Races/Settlements/Settlements.cs` (tiers, comfortable sizes, drawbacks, names),
`Races/RaceCreation/Exploration/ExplorationManager.cs` (known map, reasons to explore, sites,
founding), `ExpeditionManager.cs` (scouting parties; the old direction walkers are gone). Tests:
`Tests/SettlementTests.cs`.

Differences from the plan:

- **Range and speed** are larger than planned, so races ever meet (they start 37-41 tiles apart):
  15 tiles out on foot (1 day a tile), 20 with Trails (0.75), 30 with Horseback Riding (0.4), Roads
  x1.25 range and x0.75 days; 30 with Sailing, 60 with Navigation; boats cross 3 tiles a day.
  Scouts meet within 3 tiles (not 2).
- **When scouts go:** a reason only pushes when the race has no answer to it on the land it knows:
  no site to settle while the land is filling up (75 %+ of food jobs taken) or a settlement is full,
  no ore seam while it needs ore (it knows Mining, Masonry or Copper Working and works no ore), no
  forest while it has no wood. A trip that finds nothing makes the race wait before trying again for
  that reason: 1, 2, 4, 8, 16 years (at most 4 for farmland and room). At least 6 months between
  trips; curiosity alone every 8 years, halved by each of Trails, Rafts, Horseback Riding, Sailing,
  Navigation. A race needs 15 workers to send scouts and sends at most a tenth of them (2-4).
- **No target, no trip:** scouts head only for unexplored land they can see and reach; an islet
  race without boats sends no one.
- **Founding for farmland:** when 85 % of the open food jobs are taken and the last settlement
  was founded 2+ years ago. (Anyone may work any settlement's fields, so a new camp's land is used
  long before many people live there; waiting for its people held founding back and people starved.)
  For ore or wood: as soon as a seam or forest is known. Cost: 2,000 labour and up to 100 wood
  (the settlers take what can be spared; they don't wait for it).
- **Not built:** the tier "work radius" (the column is the land a settlement keeps explored: 5, 5,
  6, 7, 8). Farmland reach comes from technology instead, since `travel-and-reach`: 3 tiles on foot,
  up to 8 with carts and roads (see `docs/TRAVEL.md`); families moving out of an
  overcrowded settlement (instead, new houses go to the settlement with most room for its tier);
  darkening unexplored land on the map.
- **On screen:** settlements on the map by tier (bigger and redder as they rise, gold border for
  the capital; clicking the tile names it); a **Settlements** section in the Races tab (camps to
  great cities, capital, most crowded, newest and why, food lost to crowding, scouts out,
  expeditions, known land, latest news). Timeline: `villages+ towns+ cities over% foodCrowd% known
  scouts expeds lost`, and events for founding, rising, shrinking, ore found, parties lost.

**Seed 1, 300 years** (TimelineMonitor):

| Race | People | Settlements (cities) | Feudal | Scouts lost / trips | Met first |
|---|---|---|---|---|---|
| Pellanor | 17.8k | 73 (14) | Y211 | 16 / 123 | Y160 |
| Elizabeth (islet) | 8.9k | 37 (5) | Y251 | 7 / 84 | Y199, after Sailing (Y182) |
| Ephoreans | 1.4k | 8 (1) | Y216 | 12 / 137 | Y165 |
| Dalia | 0.8k | 5 (1) | Y239 | 15 / 95 | Y160 |
| Elsie (islet) | 0.6k | 5 | - (45 technologies) | 5 / 139 | Y171 |

(This run was before settlers stopped waiting for wood; see below.) Pellanor's scouts found ore in
Y71, 41 years after it spawned, and it founded a mining camp beside it, so it learns metalworking
from its own ore. The camp waited until Y105 for 100 spare wood; settlers now take what wood there is. Hunger is low (under 40 deaths a race). Races meet much later than
with the old random roll (Y160-170 instead of Y40-60), so they learn less from each other early on.
Overcrowding rarely bites: races found new settlements (for land) before old ones fill up. A race
that grows fast still spreads widely: see "Open question" below.

**Open question for the owner: how fast should a land-hungry race spread?** A settlement's farmland
is fixed (3 tiles round it), so a growing race either founds new settlements or goes hungry and idle.
Founding when the land is full (as built) gives Pellanor 73 settlements and 17.8k people by Y300 with
little hunger. Making it wait 10 years between foundings gave 20 settlements and 4.3k, but 626 hunger
deaths and a third of workers idle. Options: (1) keep as built; (2) let higher tiers farm further
(the planned work radius), so towns and cities feed more people from one place; (3) slow founding
again and accept hunger as the brake.

## The owner's brief (2026-10-07)

- Bring exploration back and make it work this time.
- **A race can't expand without finding a good place to settle.**
- **Tiers of settlement:** camp, village, town, city and so on.
- **No cap** on a settlement's size, but **severe drawbacks above certain thresholds**, which push a
  race to explore and found new settlements.
- New settlements appear **to reach missing resources** and **to find more land for food**.

## How it works today

- **Expansion** (`ExplorationManager.HandleExpansion`, `CheckIfShouldExpand`): a race founds a new
  town when 85 % of its open food jobs are taken and every town has 40+ residents, or when every
  town has 120+. The site is the best spot within **10 tiles of any town**, so the race knows that
  land without anyone exploring it. Founding costs 10,000 builder labour and no materials. Every
  town is level 1, and nothing uses the level.
- **Expeditions** (`ExpeditionManager`, `ExploreInDirection`): the code is still there (four
  explorers walk north, south, east and west, can die, and merge what they saw on return), but
  nothing starts one (`SearchAroundTowns` is never called). It was switched off because
  expeditions rarely came back, so races never expanded.
- **Known land** (`AccessibleBlocks.ExploredBlocks / SeenBlocks`): filled in around the spawn
  point and by expeditions, but expansion ignores it.
- **Meeting other races** is a random roll per territory pair (`TechnologyManager` `MeetChance...`).
- **Crowding** already exists for disease: a town over 200 people gets sick more often
  (`DISEASE.md`, `Crowding`).
- "Explore" is a technology activity only: fishers, merchants and carters earn it.

Result: Pellanor (no ore) keeps meeting the 85 % trigger and spreads to 93 towns. The towns aren't
placed for any reason except free farmland, and none differ from the others.

## Design

### 1. What a race knows (the known map)

- Each race has a **known map**: tiles it has **explored** (it knows the terrain and the resources:
  ore, rare ore, rich forest, game, fish, luxury) and tiles it has **seen** (terrain only, from a
  distance).
- At the start: explored within 5 tiles of the spawn point, seen within 7.
- Every settlement keeps its own surroundings explored (its work radius, see section 4).
- Gatherers only work explored tiles. New settlements may only be founded on explored tiles.
  This replaces the "10 tiles around every town" rule.
- The known map is drawn in the game (unknown tiles darkened for the selected race), so you can see
  a race's horizon grow.

### 2. Why a race explores (the reasons)

Each month the race checks its **reasons to explore**. Each reason has a pressure from 0 to 1:

| Reason | Pressure rises when | Where it looks |
|---|---|---|
| **Land for food** | food per worker falls, or the race's food jobs are 80 %+ taken | grassland, river valleys, coasts: its land preference |
| **Missing resource** | the race needs a material it has no tiles of: ore for stone houses or smiths (Masonry or Copper Working known, no ore tile explored), wood (no forest), rare ore and luxury later | hills and mountains for ore, forest for wood |
| **Overcrowding** | a settlement is over its comfortable size (section 5) | near that settlement |
| **Curiosity** | always a little; more with Trails, Sailing, Navigation | unexplored land nearest home |

The strongest reason sets the next expedition's goal. Pressure grows the longer the need goes
unmet, so a race short of ore keeps sending parties further out.

### 3. Expeditions (rebuilt)

The old explorer walked tile by tile in one direction and rarely made it back. The new one is
**simple and reliable**; how it ends is rolled, not simulated step by step.

- **Sending:** when the top pressure is above 0.3 and no expedition is out (two at once from City
  level), the race opens **Scout** jobs (2-4 people, `GameResource.Explorer`). They count as
  explore work for technology. Scouts are taken from idle workers first, then from the
  lowest-priority jobs.
- **Target:** the race picks a **frontier sector**: unexplored land next to its known map, scored
  by the goal (e.g. for ore: hills and mountains seen from afar score highest; unknown land in
  that direction scores as "maybe"). Seen-but-unexplored tiles help it choose well.
- **Range and speed** (one way, in tiles), by technology:

  | Known | Range | Days per tile |
  |---|---|---|
  | (start) | 8 | 2 |
  | Trails & Paths | 12 | 1.5 |
  | Horseback Riding | 20 | 0.75 |
  | Roads | +25 % | x0.75 |
  | Rafts & Canoes | along rivers and coasts | |
  | Sailing / Navigation | across sea to other land (overseas range 15 / 40) | |

  Terrain slows them down: forest x1.5, hills x2, mountains x3, swamp x2.
- **On the way:** each tile entered is explored, with a radius of 1 (2 from hills or mountains);
  further tiles in that radius are seen. The party heads for the sector, explores around it until
  half its time is used, then comes home.
- **Danger:** each member has a small chance of dying per day away, by terrain (mountains, desert,
  swamp are worst). This is lowered by Trails, Weapons coverage and Horseback Riding. Tuned so about
  **5-10 % of scouts die per expedition**, and a whole party dies about **1 % of the time**.
- **Knowledge comes home:** what they found joins the race's map only when someone returns. If the
  whole party dies, the trip is lost and the pressure stays.
- **Findings** (shown as events in the timeline and game log):
  - **Settlement sites** (section 4) are scored and remembered in the race's **site list**.
  - **Resource finds:** "Pellanor scouts found ore in the Grey Hills".
  - **Other races** (the only way races meet; the random roll is removed): a party that comes
    within 2 tiles of another race's settlement meets that race on the spot. Two parties of
    different races within 2 tiles of each other on the same day meet each other, and the races
    are in contact once either party gets home.
  - **Explore activity** for technology: each scout-day counts like a fisher's (0.25) times 4.

### 4. Choosing where to settle

> **Changed 2026-10-10 (stage `settlement-sites`):** see "Terrain and farming" at the end of this
> file. Food now depends on terrain, and sites are scored by what their land would grow.

A **site** is an explored land tile at least 4 tiles from any settlement. Its score:

- **Food:** unworked food tiles within the new settlement's work radius (3 tiles for a Camp).
- **The missing resource:** a big bonus if an ore (or wood, or whatever is missing) tile is
  within the radius. This is what makes Pellanor found a mining camp in the hills.
- **Water:** river, lake or coast within 1 tile: bonus (fishing, disease later).
- **Land preference:** as now (`FindSpawnPointsForPreference`).
- **Distance home:** settlements far from any other (beyond 12 tiles, or 20 with Roads) score
  lower. Linking settlements matters later for trade and defence.

**Founding:** when the race wants a new settlement (section 6) and its site list has a site that
scores above a minimum, settlers set out: 10-20 people (families together) with the "Build
settlement" labour, as now, but cheaper (a Camp needs 2,000 labour plus 100 wood). The settlers
move there when it is done. **If no site is good enough, the race can't expand: it raises the
pressure to explore instead.**

### 5. Settlement tiers

Every settlement has a **tier**. A settlement **rises** when it reaches the population and
the race knows the technology. It **never has a hard cap**, but each tier has a **comfortable
size**; above it the drawbacks start and grow steeply.

| Tier | Name | Rises at | Needs | Comfortable size | Work radius |
|---|---|---|---|---|---|
| 1 | Camp | (founded) | | 40 | 3 |
| 2 | Village | 30 people | Kinship & Clans | 120 | 4 |
| 3 | Town | 100 people | Chiefdom | 400 | 5 |
| 4 | City | 300 people | Code of Laws (later: walls or a keep) | 1,200 | 6 |
| 5 | Great City | 1,000 people | Guilds or Feudalism | 3,000 | 7 |
| Capital | the race's chief settlement | the largest, or its first | its government (later: the palace etc.) | x1.5 | +1 |

Buildings (granary, walls, market) can join the "Needs" column once the buildings stage (B1-B4 in
`BUILDING_PLAN.md`) adds them. A settlement also **drops** a tier if it falls below half the
"Rises at" population for 5 years.

**Over the comfortable size** (`over = residents / comfortable size`), every drawback grows with
`over - 1`:

| Drawback | At 1.5x comfortable | At 2x | At 3x |
|---|---|---|---|
| **Disease:** crowding uses the comfortable size instead of a flat 200 (`Crowding`) | x1.5 | x2 | x3 (cap) |
| **Food:** walking further to fields; food yield of the settlement's workers | -10 % | -25 % | -50 % |
| **Birth rate** (cramped homes) | -10 % | -25 % | -50 % |
| **Accidents and fires** | x1.25 | x1.5 | x2.5 |
| **Unrest** (later: rebellion, a settlement breaking away, once government exists) | | | |

So a Village of 240 people (2x) suffers about twice the disease, a quarter less food and a quarter
fewer births. Rising to Town (100+ people and Chiefdom) lifts the comfortable size to 400 and the
drawbacks fall away. A race that **can't rise** (no Chiefdom yet) has to found new villages
instead. Technologies that ease it: Wells and Sanitation (disease, as now), Granaries (food),
Roads (+25 % comfortable size).

### 6. When a race founds a new settlement

The old 85 % / 120-residents rule goes. A race wants a new settlement when **any** of these holds:

1. **Crowding:** a settlement is over 1.2x its comfortable size and can't rise yet.
2. **Land:** food jobs within the settlements' radii are 85 %+ taken (as now).
3. **A missing resource** has been found: a site with that resource is on the site list and the
   race needs it (ore wanted for houses or smiths, no ore tile worked).

It founds at the best site for the strongest reason. If there's no site, it explores
(section 3). Only one settlement is built at a time (as now); from City level, two.

**People moving:** besides the founding settlers, new houses go to the settlement furthest **below**
its comfortable size (today: the one with the fewest people). Families in a settlement over 1.5x
its comfortable size move to one below its comfortable size within 15 tiles (a few households a
month).

### 7. Where it shows

- **Map:** settlements drawn by tier (different icons/sizes, names instead of `expansion12`), the
  selected race's unknown land darkened, expedition parties as a marker and dotted route.
- **Races tab, "Settlements":** each with tier, people / comfortable size (red when over), and
  why it was founded ("for ore", "for land").
- **Expeditions:** out now, goal, days left; recent finds.
- **Timeline:** settlements by tier, expeditions sent / lost, first ore found, worst crowding.
- **Names:** settlements get generated names (per race, from a small syllable list) so the
  log reads "Pellanor founded Ashmere (a mining camp) for ore".

## How it fits with wealth and trade

- `WEALTH.md`'s "town" becomes the **settlement**. Income per person grows with tier (a Camp earns
  little; a City earns most), and only Towns and above have **merchants who trade with other races**.
- **Finding** a race's ore is the first answer to "Pellanor has no ore": a mining camp in the
  hills. **Trade** is the answer when there is none within reach. War comes later.
- Expeditions that meet races open trade (contact), so exploring leads to trading.

## Build order (branch `exploration-and-settlements`, one commit each)

1. **Known map:** explored/seen per race from the start radius and settlement radii; gatherers
   and expansion use only explored tiles. Test: a race doesn't settle on land it hasn't explored.
2. **Settlement tiers:** tier, rising, dropping, comfortable size, work radius; generated names.
   Test: a settlement rises at the right population and technology; drops after 5 years low.
3. **Drawbacks over the comfortable size:** disease crowding, food yield, birth rate, accidents.
   Tests: each drawback at 1x, 2x, 3x.
4. **Reasons to explore and expeditions:** pressures, scouts, range/speed/danger by technology
   and terrain, findings on return, contact by exploration. Replaces `ExpeditionManager`'s
   direction walkers (the old code is removed). Tests: a race with no ore tiles sends scouts
   towards hills; findings join the map only on return; deaths within the tuned range.
5. **Site list and founding:** site scores, founding for crowding / land / resource, settlers
   moving, families leaving overcrowded settlements. Remove the old 85 % / 120 rule. Test: an
   ore-less race founds a camp next to ore it found.
6. **On screen:** map icons and known-map shading, Settlements section, expeditions, timeline.
7. **Tune on seed 1 (300 years):** Pellanor finds ore or stays boxed in; no race sprawls to 93
   settlements; Feudal timing for Dalia and the Ephoreans stays within ±25 %; no race dies out
   from exploring. Then `docs/`, `HANDOFF.md`.

After this: `WEALTH.md` (wealth per settlement and trade), then war (raiding and taking land
or mines).

## The owner's answers (2026-10-07)

1. **Tier names and sizes:** yes, as in the table.
2. **How harsh:** as in the table.
3. **Start radius:** **5** explored (7 seen), not 3.
4. **Meeting races: only by exploring. The random roll goes.** Two races meet when
   - their explorers meet in the field (within 2 tiles of each other on the same day) and a party
     **gets home** with the news, or
   - an explorer **reaches a settlement** of another race (within 2 tiles of it); that town sees them.
5. **Splitting away:** eventually, not in this stage.

## Terrain and farming (stage `settlement-sites`, 2026-10-10)

Owner's brief: settlements should appear near flat land unless the race prefers mountains.

**Before:** every land tile grew the same food, and a site scored +1 for every free tile in reach
(water and mountains included), +5 for water beside it, + the race's liking for the centre tile
/ 5, less distance. Measured over seeds 1-3 (`SettlementSiteMonitor`), the land around a race's
settlements had the same terrain mix as the land it had explored: no choosing at all.

**Now** (`Races/RaceCreation/Occupation/Terrain.cs`):
- **Fertility:** a food tile gives its harvest times its terrain's fertility. Lowland and Land 1,
  Hill and lowland swamp 0.7, Highland 0.55, Dry land 0.5, Swamp 0.4, Sand 0.35, Mountain 0.25,
  Peak 0.1. River land +0.15. Fish and herds are unchanged (herds already depend on terrain).
- **A race farms its own land:** the race's liking for a terrain (`RacePreference`) lifts it to at
  least 1 (liking 20+, its home terrain), 0.85 (10+) or 0.6 (5+). Mountain folk farm mountains as
  well as plains; desert races farm dry land and sand; swamp races both kinds of swamp (lowland
  swamp added to their likings).
- **Site score:** `JobManager.SiteValue`, the sum of the fertility of every free tile in reach
  (water 0.5 for fishing; off-map tiles no longer count), replaces the tile count. A farmland site
  must be worth 10 flat tiles. Water beside it, the liking for the centre tile and the distance
  penalty are as before.

**Measured** (seeds 1-3, year 150; `diagnostics/settlement-sites-seed*.txt`, before in
`diagnostics/before-sites/`): races now lean to flat land where they have a choice (seed 3 Land
race: 81% flat in reach vs 48% of its explored land; seed 1 Highland race 62% vs 47%). The test
world has little mountain land and every Mountain-liking race starts on plains, so mountain
settling isn't seen there yet. Populations: see the handoff.

## Settling for what is short (stage `settlement-sites`, 2026-10-10)

Owner's brief: settlements should also go where the race can get the resources it lacks, not
only food.

**Before:** a race looked for ore only when it worked no ore seam at all (and knew Mining,
Masonry or Copper Working), and for wood only with no wood job at all. A race with one small
seam and smiths waiting for ore never looked further, and farmland sites ignored resources.

**Now** (`Races/RaceCreation/Exploration/ResourceNeeds.cs`), monthly, for ore, wood and rare
stones (luxury):
- **Wanted and not had:** what the trades wanted at their last plan beyond what they could have
  (`TradeManager.Shortfall`), plus what stalled building sites still owe beyond the store, spread
  over 6 months.
- **Shortage** = wanted-and-not-had / (wanted-and-not-had + last month's income + 1), smoothed
  (a quarter of the way to this month's figure each month). A material the race uses but has no
  source of at all is fully short at once (the old "needs ore / needs wood"; rare stones once a
  trade that works them is known).
- **Founding:** no ore or wood at all and a source known: at once, as before. Otherwise, after the
  usual 2 years since the last founding and after crowding: a shortage of 40%+ **with the race's
  own sources all worked** (fewer than 20% of their jobs empty; empty mines mean too few hands,
  not too little land) sends settlers to the best site within 3 tiles of a known free source,
  shortest material first. Then farmland.
- **Every site** (farmland ones too) scores 8 x shortage for each free source of a short material
  in walking reach, so a farming camp by a forest wins when wood is short.
- **Scouts:** each material pushes as hard as it is short (wood x0.8, rare stones x0.7) while no
  source is known; scouts for rare stones head for seen rare stones and high ground, scouts for
  ore also for seen seams.
- Timeline rows `woodShort%`, `oreShort%`, `gemShort%`; settlements founded "for rare stones".

**Measured** (seeds 1-3, year 150, `diagnostics/needs-timeline-seed*-150y.txt`): 98 foundings,
82 for farmland, 10 for ore, 5 for wood, 1 for rare stones. Populations and hunger deaths are
close to before the terrain change (seed 1: 6.4k -> 5.1k, seed 2: 19.5k -> 16.7k, seed 3:
10.6k -> 9.2k; hunger deaths 93 -> 103 in all). Three races (Elsie, Elara, Serendia) stay at
one settlement short of wood and ore all game: they never find a site they can reach.
