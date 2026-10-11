# Island settling

**Status:** built, branch `island-settling` (on `wealth-and-map`), 2026-10-11. The rules as they
stand now are in `EXPLORATION_AND_SETTLEMENTS.md` ("Voyages of discovery", "Sight at sea", "Land
across the sea", "Choosing where to settle"); this file keeps why, and the measurements.

## 1. The problem

The owner noticed that island races found the most settlements first and don't spread to the
mainland for a very long time. On the owner's world `Aethelgard.json` (400x400, 13 territories),
seed 1, 150 years, none of the three island races (Elizabeth 785 tiles, Serrulia 523, Alice 576)
founded a single settlement off its island.

## 2. Why

The first plan blamed the founding rules (settling range 30 tiles from a settlement, a point lost a
tile past 12, 4 tiles between settlements, so a small island never runs out of sites). Gemini
started on fixes A (sea voyages count as reach) and C (a full island favours sites across the sea),
but with those alone nothing changed: the island races never knew a single tile of land across the
sea. The voyages were the problem:

1. **Every voyage turned back short of food.** Food was packed as if the whole trip were at sea,
   but the party walks from an inland settlement to the shore first, at several times the cost.
2. **Voyages repeated the same wrong bearing.** A voyage aimed at the furthest unexplored tile along
   a bearing, measured in straight-line steps, while its range counts steps side to side and up and
   down. On a diagonal the target was out of reach, so it stayed unexplored and won again: Serrulia
   sailed south-west every year from Y109 and found nothing, with land 33 tiles due south.
3. **Nothing was remembered.** Land seen far out was not a target for anyone (need trips aim within
   30 tiles of a settlement; trips on foot within their walking range).
4. **Voyages walked along the coast** when land and sea got them equally close to the target.

## 3. What was built (the owner's idea: remember the bearing, go back with food for the distance)

- **Sight at sea:** 8 tiles from a boat (on land 3).
- **Landfalls:** land sighted on a landmass with none of the race's settlements is remembered: its
  nearest tile and how far from where the party set out. The race's log says so ("Scouts from
  Calwick sighted land across the sea, 47 tiles to the west").
- **Going back:** with no unexplored land in sight, the next voyage sails for the nearest landfall
  not yet landed on, packed for that distance + 5 tiles, whatever its usual range, if its
  settlement can spare the food.
- **Settling:** once scouts set foot on it, the race may found a settlement **on the shore** (beside water) within 30 tiles of the landing, the nearer the shortest known crossing the better (-1 a tile beyond it); it spreads inland from that settlement later, as on its own land. The owner: settlers coming by boat set up a landing zone, they don't carry their goods 30 tiles inland.
  Across water from its own settlements only with Rafts & Canoes (before, a narrow strait didn't
  need boats). A race from an island (2,000 tiles or fewer) whose farmland is full, or that has no
  wood or ore, gives sites across the sea +10 instead of the distance penalty (Gemini's fix C).
- **Voyage fixes:** food counts the land walked towards the target before the water; voyage
  targets stay within the range; a bearing counts tiles never *seen*; a voyage sails rather than
  walking when both get it closer.
- Sailing range 30 -> 40 (Gemini's change, kept; it is also the range on foot of a race that knows
  Sailing, as before).
- `Landmasses` (shared by all races) says which landmass a tile is on.
- `IslandMonitor` lists each race's landfalls and how many voyages turned back for food.

## 4. Results

`IslandMonitor` on `Aethelgard.json`, Y150, seeds 1-5. Settlements off the race's home island
(before -> after), the three island races of each seed (785 / 523 / 576 tiles; names differ by seed):

| Seed | 785-tile island | 523-tile island | 576-tile island (1 tile off the mainland) |
|---|---|---|---|
| 1 | 0 of 14 -> 0 of 9 (landed Y132) | 0 of 8 -> 0 of 10 | 0 of 6 -> 0 of 12 (landed Y86) |
| 2 | 0 of 13 -> 0 of 9 | 0 of 9 -> 2 of 6 | 0 of 13 -> 2 of 10 |
| 3 | 0 of 3 -> 0 of 2 (no Sailing) | 0 of 10 -> 3 of 11 | 0 of 7 -> 0 of 7 |
| 4 | 0 of 15 -> 3 of 16 | 0 of 17 -> 1 of 14 | 0 of 7 -> 4 of 14 |
| 5 | 0 of 16 -> 2 of 11 | 1 of 15 -> 9 of 12 | 0 of 8 -> 11 of 19 |

Off the home island: 1 -> 37 settlements, 1 -> 9 of the 15 races. Island races' settlements all
together: 161 -> 162 (they spread rather than grow). Mainland races now also land on islands they
sight (seed 1: Pellanor landed on 4). With the first settlement on new land kept to the shore
(added after this table): 33 off the home island, 9 of 15 races; every race's first settlement
across the sea is on the shore, and the later ones spread inland from it.

Single runs swing a lot (seed 1 run twice during the work: Elizabeth 6 off, then 0, as every
random roll after the first change differs). Not measured yet: population over 12 seeds.

## 5. Open

- **Island towns rarely get a landing:** a landing needs water within 1 tile of the settlement
  centre, and island settlements sit inland, so the x1.5 voyage range and safety at sea seldom
  apply. Offered: water within 3 tiles.
- **"Turned back for food" while looking round:** a party eats during its 6 days at the target
  without walking further, which raises its food-per-tile estimate and flags the trip as short of
  food although it was coming home anyway. Cosmetic in the reports; not changed.
- **Leftover races start as if they liked grassland** (`TerritoryAllocate`, second round): offered,
  not answered. **Balance of the spawn fixes** not measured (12 seeds against `main`).
