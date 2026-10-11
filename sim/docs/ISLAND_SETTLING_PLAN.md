# Island settling (plan)

**Status:** plan, not built. Written 2026-10-11, branch `island-settling` (on `wealth-and-map`).
The owner noticed that island races found the most settlements first and don't spread to the
mainland for a very long time, and asked for the findings and the fixes below as the plan for the
next session. **The owner hasn't chosen a fix yet:** ask first (section 4).

## 1. What was measured

`IslandMonitor` on the owner's world `Aethelgard.json` (400x400, 13 territories), seed 1, 150
years, branch `wealth-and-map`:

```
ISLAND_WORLD=<path to Aethelgard.json> ISLAND_SEED=1 ISLAND_YEARS=150 \
  dotnet test race-progression/Tests -c Release --filter IslandMonitor
```

The monitor now also lists each race's settlements (year founded, why, people now), its sea
voyages and the years it wanted a settlement but knew no site.

| Race | Home land (tiles) | Sea to the nearest other land | People Y150 | Settlements | Off its home land | Voyages (found land) |
|---|---|---|---|---|---|---|
| Elizabeth (island) | 785 | 31 tiles | 5,198 | 14 | 0 | 8 (8) |
| Serrulia (island) | 523 | 24 tiles | 2,241 | 8 | 0 | 23 (19) |
| Alice (island off the coast) | 576 | 1 tile | 2,301 | 6 | 0 | 43 (1) |
| Brantley (mainland, biggest) | 81,437 shared | - | 7,146 | 17 | - | 1 (1) |
| Other mainland races (9) | 81,437 shared | - | 100-3,080 | 2-9 | - | 0-3 |

No race met another in 150 years (the map is large). None of the three island races ever had a
"no site" year.

## 2. Why island races found so many settlements

- **Settlements are about the same size everywhere**, 300-450 people each, so the number of settlements follows a race's population.
- **The island races here grow big**: Elizabeth to 5,198 people, Serrulia and Alice to about
  2,300, while most mainland races stay at 100-600 with 2 settlements.
- **Not investigated:** why they grow so well. Likely factors: nearly all their land is in reach
  of the sea for fishing, and no other race claims their tiles. Check with the timeline
  (`fishers`, `outlook%`) before changing anything for it.

## 3. Why they don't settle the mainland

They find it (Elizabeth's 8 voyages all found land, Serrulia's 19 did), but the founding rules in
`ExplorationManager` keep them home:

1. **Settling range.** A site must be within `MaxSettleDistance` = 30 tiles (steps across plus steps
   down, water included) of one of the race's own settlements (`CanSettle`). Elizabeth's island is 31
   tiles of sea from the nearest other land, so **no mainland site is ever legal for it**, however
   full the island gets.
2. **Distance penalty.** Every tile beyond `NearDistance` = 12 (20 with Roads) from the nearest
   settlement costs a point of site score (`SiteScore`). Serrulia's mainland is 24 tiles off, so
   its sites start 12 or more points behind sites at home.
3. **Tight spacing.** Settlements only need `MinTownSpacing` = 4 tiles between them, so a small
   island keeps offering legal sites at home for a very long time; the race is never pushed to
   look further (no "no site" years).

So an island race packs its island, and crosses only once the island has no site left, and only
if the strait is narrower than 30 tiles.

Alice's island is 1 tile from other land, yet it never settled there either and 42 of its 43
voyages found nothing: worth a look when building (is the near land another race's claimed land,
or out of its known tiles?).

## 4. Fixes to choose from (the owner decides)

- **A. Sea voyages count as reach.** Once a race knows Sailing, land its voyages have found
  counts as within settling range up to its voyage range (`ExpeditionManager.VoyageRange`), not
  `MaxSettleDistance`. Lets Elizabeth cross; the distance penalty still favours home.
- **B. Distance by land, not by sea.** Measure "too far" (both the 30-tile limit and the penalty
  past 12) by walking distance on land, counting a sea crossing as a fixed cost once the race has
  boats (Rafts for short straits, Sailing for open sea). A short crossing then costs little.
- **C. Crowded islands prefer new land.** When the race's home landmass is mostly worked (its
  farmland nearly all used, the same test as founding "for land"), sites on other landmasses get
  a bonus instead of the distance penalty, so the overflow goes overseas instead of packing the
  island.

They combine: A alone lets crossings happen at all; B or C decides how soon. A + C is the smallest
change that gives "fill the island, then cross". Whichever is chosen:

- Test: an island race with Sailing and known mainland within voyage range founds there once its
  island is full (`SailingTests`, `SettlementTests` have island set-ups to copy).
- Measure: `IslandMonitor` on `Aethelgard.json` (settlements off home land, year of the first)
  and on the bundled world; 12 seeds at Y150 for population (timeline runs per seed, as for
  `WEALTH.md` step 3).

## 5. Also open from this session (not island work)

- **Leftover races start as if they liked grassland.** Races given a territory in the second
  round (`TerritoryAllocate`, "leftover") spawn with Land weights (`spawnBiome = Land`), even a
  Mountain race in a mountain territory. Now that spawn scoring uses every terrain weight
  (branch `spawn-on-land`), they could start on their own terrain instead. Offered, not answered.
- **Balance of the spawn fixes not measured.** Mountain, highland, desert and swamp races now
  start on their own (poorer) farmland. Run the 12-seed comparison against `main`.
