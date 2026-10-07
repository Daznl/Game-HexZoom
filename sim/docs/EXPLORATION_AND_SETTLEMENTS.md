# Exploration and settlements (plan)

**Status:** plan, not built. Written 2026-10-07. Comes **before** `WEALTH.md`: wealth is earned
and spent by settlements, and trade needs routes that explorers have found.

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
- At the start: explored within 3 tiles of the spawn point, seen within 5.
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
  - **Other races:** if the party explores a tile within 3 of another race's settlement, the two
    races **meet** (contact both ways). This is added alongside the random roll; the roll is
    lowered later if exploration meets races often enough.
  - **Explore activity** for technology: each scout-day counts like a fisher's (0.25) times 4.

### 4. Choosing where to settle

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

## Questions for the owner

1. **Tier names and sizes:** happy with Camp / Village / Town / City / Great City and the
   comfortable sizes 40 / 120 / 400 / 1,200 / 3,000?
2. **How harsh:** the drawbacks above (food -25 % and births -25 % at 2x) or harsher?
3. **Gathering only on explored land:** this can shrink what a race works at the start. OK, or should
   the start radius be bigger (5)?
4. **Meeting races:** keep the random roll as well as meeting by exploration, or meet only by
   exploring (and trading partners only those found)?
5. **Splitting away:** should a far, overcrowded settlement one day break off as its own race
   (later, with government)?
