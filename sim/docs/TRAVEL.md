# Travel and reach

**Stage:** `travel-and-reach` (2026-10-08). **Code:** `Races/RaceCreation/Occupation/JobManager.cs`
("Walking to work"), effects in `Races/Technology/technologies.json`. **Tests:** `Tests/TravelTests.cs`.

## Owner's brief

Better technology (baskets, wheelbarrows, horse and cart once husbandry is known) lets workers
gather further from home. Each villager has stamina for the day: the walk to the tile and the walk
back carrying the load are paid first, and what is left goes to gathering. Technology makes the
walking cheaper (baskets make the walk back easier), so more land can be worked. Paths, then roads,
make travel easier still and open up land further away. When a technology changes walking, every
location is recalculated.

## How it works

A worker has `Stamina` 7 a day. A tile `d` steps (up, down, left or right) from the settlement costs

    walk = d × MovementCost × (walkOut + walkHome)
    gathered = Stamina - walk

`walkOut` (the walk out) and `walkHome` (the walk home with the load) start at 1 each and fall with
technology, to no less than 0.1 each. A tile is worked only if at least 1 stamina is left. Each job on
it brings in `gathered` times its slot's share (see `FoodSlots` and friends), so near tiles yield
more than far ones, and every saving in walking raises the far tiles most.

| Technology | Era | Walk out | Walk home | Cost a step | Reach | Gathered at 1 / 3 steps |
|---|---|---|---|---|---|---|
| (on foot) | | 1 | 1 | 2.0 | 3 | 5.0 / 1.0 |
| Trails & Paths | Tribal | -15 % | -15 % | 1.7 | 3 | 5.3 / 1.9 |
| Basket Weaving | Tribal | | -25 % | 1.45 | 4 | 5.55 / 2.65 |
| Animal Husbandry (pack animals) | Ancient | | -15 % | 1.3 | 4 | 5.7 / 3.1 |
| Horseback Riding | Ancient | -15 % | | 1.15 | 5 | 5.85 / 3.55 |
| The Wheel & Carts | Classical | | -20 % | 0.95 | 6 | 6.05 / 4.15 |
| Roads | Classical | -20 % | -5 % | 0.7 | 8 | 6.3 / 4.9 |

(Cost, reach and yields are cumulative, in the order listed. A settlement's land grows from 24 tiles
at reach 3 to 40 at 4, 60 at 5, 84 at 6 and 144 at 8.)

These replace the flat bonuses the same technologies gave before: Trails +3 % all gathering, Basket
Weaving +5 % food, The Wheel +5 % and Roads +5 % all gathering. Their other effects (spoilage, storage,
building speed, learning from others) are unchanged. Goods (baskets made by basket weavers) and
services (carters) keep their own small yield bonuses; walking depends on technology alone, so the
land doesn't shift with each month's goods.

## Recalculation

`JobManager` keeps a record per worked tile: its distance from the nearest settlement and the jobs on
it, by kind (food slots, fishing slots, herds, game, wood, ore, luxuries). Nothing is searched for
again later.

- **When a settlement is founded,** the tiles within reach of it get jobs; tiles already worked from
  a settlement further away are now walked from the new one and yield more.
- **When the race learns a technology with a `walkOut` or `walkHome` effect,** `TechnologyManager.Learn`
  calls `JobManager.TravelChanged`. Every worked tile's jobs get their new yield (one pass over the
  worked tiles), and each settlement opens the tiles that came within reach (one pass over the ring
  around each settlement). Other technologies don't touch the jobs.
- Jobs are never removed or replaced, only re-valued, so workers keep their places. Slots that
  brought in nothing before (later workers on a far tile) are added once they bring in something.
- A settlement's people know the land they walk every day: the tiles within reach count as explored.

Founding decisions (`ExplorationManager.PickExpansionLocation`, `UnworkedTilesAround`) use the same
reach, so a race with carts and roads only founds a settlement where it opens up land beyond what
its settlements already work.

## One tile, one race (2026-10-09)

A tile is worked by one settlement only. Within a race this was always so: there is one record per
tile, walked from the nearest settlement. Between races it was not, because each race had its own
records. On seed 1, Dalia and Pellanor both worked (46, 57). Now the claim is first come, first served
(`JobManager.ClaimedByOther`):

- A race never opens jobs on a tile another race already works, or on another race's settlement.
- Free land for founding (`UnworkedTilesAround`) doesn't count other races' tiles, a known ore seam
  or stand of wood that another race works isn't a reason to found a mining camp
  (`ExplorationManager.ResourceSite`), and no settlement is founded on another race's land (`CanSettle`).
- Claims are never given up or taken. Taking land is for war, later.

Seed 1 at Y200, before -> after: Pellanor 17.6k and 25 settlements -> 18.5k and 21. Elizabeth 11.4k and 16 -> 2.2k and 7. Elizabeth's
land touches no other race's (its spawn is 52 tiles from Pellanor's) and it keeps its ore seam. The
drop comes from the shared random stream: other races' changes reshuffle its weather, plagues and
technology rolls, and its growth swings widely with them (under 2k before travel-and-reach).

## Knock-on fixes

Bigger reach broke three things that had only worked because land ran out fast. All three are in
this stage.

1. **Founding for farmland** (`ExplorationManager.FoodLandTaken`). The rule "found when 85 % of the
   open food jobs are taken" never fired once each settlement had hundreds of far, poor fields:
   Pellanor stopped at 5 settlements, every worker farmed, crowding reached 176 % and disease cut it
   from 1.8k to 1.2k. The land now also counts as full when the best free field brings in less than
   `PoorFieldShare` (half) of a field two steps from a new settlement (`NewFieldYield`). On foot that
   is the old point, when only the 1-yield fields are left.
2. **Founding for room** (`ExplorationManager.WhyFound`). It had no wait between foundings, and a new
   camp doesn't empty the crowded town at once, so Elizabeth founded 103 camps in 12 years. It now
   waits `YearsBetweenFoundings` (2) like founding for farmland.
3. **Builders pulled onto full granaries** (`JobManager.BalanceFoodWorkers`). The race aimed for
   125 % of the day's food and took builders off their sites to get there, even with the store at
   90 % of capacity, where the extra only rots. Elizabeth had 107 house sites and no builders, so no
   houses and no new settlements. Now a store at `FullStoreShare` (90 %) or more aims for 100 %, and
   builders are taken only while the store is low (under half).

## Results (seed 1)

| | Before (`exploration-and-settlements`) | Now |
|---|---|---|
| Pellanor, Y200 | about 7k | 17.6k, 25 settlements |
| Elizabeth, Y200 | under 2k | 11.2k, 16 settlements |
| Pellanor, Y300 | 17.8k, 73 settlements | 51.5k (run before fix 3) |
| Hunger, homeless, stalled sites, Y200 | (not compared) | none |
| 300-year timeline | 3-8 min | 34 min (run before fix 3) |

Better yields feed more people per worker, so races grow much faster. If that is too fast, the walk
percentages in the table above are the dial. 200 years take about 4 minutes.

## Not built yet

- **Paths and roads as things built on the map.** `BUILDING_PLAN.md` plans paved roads between towns
  (`BuildingType.Road`); a road would cut the walk only along the tiles it covers, opening land in
  its direction. Today Trails and Roads are technologies that help every tile alike.
- **Terrain:** walking over hills, forest or swamp costs the same as open land.
- **Settlement tiers** don't change reach (towns organising farm labour could add some later).

## Going places

**Stage:** `settler-founding` (2026-10-11). **Code:** `Races/Settlements/Travel.cs`. **Tests:**
`FoundingTests`, `SettlementStoreTests` (movers, a builder from another settlement).

Owner's brief: nothing happens at a distance at once. Everyone who goes somewhere takes the time to
get there, and in a paused game every person is somewhere: at home, staying elsewhere, or on the
road.

- **Where people are** (`Travel.Away`): at home (most people), on the road (from, to, the day they
  set out and the day they arrive; their spot each day is along the straight line), or staying in
  another settlement or at a settlement being founded. Scouts are where their party is, porters
  where their load is. The People tab says it under the person's name ("Now: On the way to Yarhill
  (to build), day 3 of 9, at 120,44").
- **Travel time** (`Founding.RouteDays`): along the straight line, a day a tile at the race's
  walking pace (0.75 with Trails, 0.4 on horseback, x0.75 with Roads), slower over rough ground
  (x1.5 forest, x2 hills and swamp, x3 mountains); water at 0.3 days a tile by boat (twice the walk
  round without boats).
- **Who travels:**
  - **Builders.** A builder whose work is in another settlement, or at a settlement being founded,
    walks there and works only once there; while there they live there. When the work ends (built,
    or the job is given to someone else), they walk home.
  - **Households moving house** (`Settlements.Migrate`, then `Travel.Moved` the same month) set out
    from the old settlement with their share of its food (at most a year's eating each), and it
    reaches the new one when they do. They take no work until they arrive.
  - **Scouts** and **porters** travel as before (`EXPLORATION_AND_SETTLEMENTS.md`, `FOUNDING.md`).
  - **Workers on the land** (stage `workers-in-place`) are on their job's tile: farmers, hunters,
    fishers, herders, woodcutters, miners and quarriers ("Now: Farming at 46,57, 2 tiles from
    Toramere"). The walk out and back is already paid from their day's stamina (see "How it
    works" above), so this is where they are, not a change to what they bring in. Crafts,
    services and builders in their own settlement are in it. `Travel.Position(c)` gives anyone's
    tile; nothing is stored or updated daily, it is worked out when asked (`Job.TileX/TileY`).
  - **Partners meet where they are** (`CharacterFunctions.FindAcceptableCharacter`,
    `Travel.MeetingSpot`). Before, anyone in the race could pair with anyone. Now:
    - people in a settlement (at home, or staying there to build) meet those in it or in one
      within `Travel.MeetDays` (5 days' walk; neighbouring settlements are mostly 2.5-7 days
      apart). Which settlements meet is worked out once a month (`Travel.MeetingPlaces`), so the
      search costs one lookup per candidate;
    - people away meet those in the same place: builders at the same site being founded, the
      same scouting party, porters on the same trip, carriers in the same caravan, or two
      travellers on the same tile of the road the same day.

    The couple's home is one of theirs. The other walks there: with the monthly moving house, or
    once back from scouting or carrying; someone already walking home when it changed carries on
    to the new home from where the old one was.
  - **Market carriers** (`Market.Send`, `Caravan`; stage `market-carriers`) take what the market
    sold from one settlement to the other and the price back: see "Carriers" in `WEALTH.md`.
- **Food on the way and away:** people pack food for the road from the store they leave (a day's
  food a day of travel); builders going to a settlement being founded take 30 days more to live on,
  for the site's larder. Each settlement's store feeds the people there today: its own people at
  home, plus builders staying from elsewhere; people on the road eat what they carry; builders at a
  site eat the site's food. Scouts' supplies leave the store when they set out and what is left
  comes back with them.
- **Away means unavailable:** people on the road or staying elsewhere (and scouts and porters) are
  in `AliveCharacters.OnExpedition`: they take no other work there, aren't moved to other jobs and
  don't move house.

**Measured (`workers-in-place`, against `market-carriers`):** Aethelgard seeds 1-5, Y150, people
(settlements):

| Partners from | People | Settlements |
|---|---|---|
| Anyone in the race (before) | 124,024 | 407 |
| The same settlement only | 112,979 (-9 %, lower in all 5 seeds) | 379 |
| Same or within 5 days' walk | 116,901 (-6 %) | 387 |
| ... and away: same site, party, trip or road tile (built) | 122,205 (-1.5 %; -5, -6, +6, -3, +1 % by seed) | 402 |

Bundled seed 1 Y149: 8,643 -> 7,502.

**Not yet:** meetings between races happen when scouts get home (as before). The map doesn't draw
people on the road, and nobody on the road (but scouts) is in danger.
