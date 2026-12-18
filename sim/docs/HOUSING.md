# Housing and builders

Stage `housing` (2026-10-06), the first part of `BUILDING_PLAN.md`. Data only: a map tile is roughly
a square kilometre, so houses have no tile or sprite; they belong to a town.

## Households and houses

- Everyone belongs to a **household** (`LivingGroup`): children are born into their parents'
  household; a couple that pairs up merges households and joins `CoupleLookingForHome`.
- A household lives in one **house**. A house sleeps a fixed number of people, set by its type:

| House | Technology | Sleeps | Materials | Labour | Builders |
|---|---|---|---|---|---|
| Mud & Thatch Hut | none | 6 | none | 400 | 3 |
| Hut | Huts & Shelters | 8 | wood 200 | 600 | 3 |
| Timber House | Woodworking | 12 | wood 350 | 1000 | 3 |
| Stone House | Masonry | 16 | wood 100, ore 300 | 1800 | 4 |
| Large House | Mortar & Arches | 20 | wood 150, ore 450 | 2500 | 4 |

  Data: `Races/Buildings/buildings.json` (loaded and checked by `BuildingCatalogue`). Labour is in
  builder stamina-days (a builder gives `Stamina`, 7, a day, times build-speed bonuses). The founders
  arrive with 5 mud huts. A house keeps the size it was built with.
- Overcrowding (people beyond the beds, per house) drives disease, as before.

## Each month (`HousingPlanner.Update`)

1. **Crowded households split.** While a household has more people than its house sleeps, the
   youngest couple that isn't the household's eldest moves out with their children; failing that,
   the eldest grown single. They become a homeless household, still of the settlement they lived in.
2. **Empty houses are filled**: homeless households take a house in their own settlement (largest
   first, smallest house that fits), then couples living with family who want their own home (in
   any settlement).
3. **New houses are started** for every homeless household, in its own settlement, and, while some
   settlement has wood plentiful (2 houses' worth in store beyond what its sites owe), for couples
   waiting to move out, in the settlement with most room. Lone founders don't count; they pair up.
   Each house is the roomiest type the race knows and the settlement can get materials for: its
   store covers it, or its people gather the material and none of its sites is already stalled
   waiting for it. Builders build in any settlement; each site pays from its own settlement's store
   (see [SETTLEMENT_STORES.md](SETTLEMENT_STORES.md)). **There is no cap.**
4. **Builder jobs** are matched to the sites (below), and wood or ore gathering is raised while a
   site needs it (1.5 while stalled, 1.0 while building).

Materials are paid as the work progresses (`BuildingManager.PayForWork`): a tenth of the labour costs
a tenth of the materials. Main and bonus wood (and ore) count as the same material. A site short of
materials stalls, keeps one builder and lets the rest go back to other work.

New settlements are founded by need on land the race's scouts have explored (see
[EXPLORATION_AND_SETTLEMENTS.md](EXPLORATION_AND_SETTLEMENTS.md)). New houses go to the settlement
with the most room (beds, built and being built, against its capacity), so a
new camp fills up first.

## Builders (`BuilderWorkforce`)

- Builder jobs the race can support: `3 + population / 15`. Each site gets its usual crew
  (3 or 4) in the order sites were started, while that lasts. Beyond the first 3, builders exist only as far as the
  settlements' surplus food feeds them (`Specialists`, decisions 195-197); a deficit sends them to food work, but never
  the last 2. Jobs are created and removed as
  sites start, stall and finish, so builders return to other work when nothing needs building.
- **Master Builders** (Ancient era; needs Huts & Shelters and Chiefdom; learned by building and
  living together) brings **building companies**:
  - capacity becomes `3 + population / 8`;
  - each site is taken by a company: an idle company if there is one, else a new one led by a
    working builder, an idle worker, or whoever holds the least important ordinary job;
  - a company works its site with up to **6** builders. Its own members are called in first (never
    off farming, hunting or an expedition); anyone else who takes one of its jobs is hired, up to
    6 members;
  - between sites, members go back to ordinary work but stay in the company, and are called back
    first next time. A dead leader is replaced by the longest-serving member.

## Seeing it

- Races tab, Housing section: beds, homeless people, crowded households, builder jobs (used /
  capacity), building companies.
- Timeline (`diagnostics/timeline.txt` or `game-timeline.txt`): `houses`, `beds`, `homeless`,
  `crowded`, `sites`, `builders`, `companies` rows; events `first hut`, `first stone_house`, ...,
  `building companies`.
- Tests: `Tests/HousingTests.cs`.

## Tuning notes (seed 1, 300 years, bundled world)

- Huts by year ~30-45, timber houses ~50-60, stone houses ~135-140, large houses ~260-280.
- Races found 3-6 towns (one before this stage). Homeless stays near 0.
- Beds run well above population (often 3-4x) because couples move out into their own house
  whenever wood is plentiful, and houses are never removed. Decay/abandonment is a later decision.
- Still open, not housing: many people stay idle because gathering jobs only exist on tiles within
  walking range, and hunger crashes (30-50 %) recur as populations outgrow their land.
