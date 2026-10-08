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

## Not built yet

- **Paths and roads as things built on the map.** `BUILDING_PLAN.md` plans paved roads between towns
  (`BuildingType.Road`); a road would cut the walk only along the tiles it covers, opening land in
  its direction. Today Trails and Roads are technologies that help every tile alike.
- **Terrain:** walking over hills, forest or swamp costs the same as open land.
- **Settlement tiers** don't change reach (towns organising farm labour could add some later).
