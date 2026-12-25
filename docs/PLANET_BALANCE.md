# Planet balance (stage 3)

Six radius 30 planets (world seeds 7, 42, 99, 1234, 5, 2024) and the owner's `god-world.json`, each run for 150 years (simulation seed 1) with
`hexzoom history`, against a fresh run of the saved Aethelgard map (the same report, `PlanetStartMonitor.Aethelgard_figures`). The numbers
that were turned are in `sim/Planet/PlanetTuning.cs` and the reasons are in `docs/DECISIONS.md` 39 to 43. `god-world.json` gives the same
figures as seed 42 (its edits are names and one peak, which change nothing the sim reads).

**Goal (plan, stage 3):** no more extinctions than Aethelgard (1), people and settlements in the same range, on all six planets.
**Result:** met. 0 extinctions on all six (Aethelgard 1), 25,699 to 35,287 people (Aethelgard 28,343), 102 to 127 settlements (Aethelgard 91).
The settlements run 12 to 40 per cent above Aethelgard's, almost all of it more foundings for room; the planet has more land per race to walk to.

## What was wrong, and what fixed it

1. **Races starved in their first years (cause).** `PlanetStartMonitor` showed that every race that died early began with no trees within 3 steps
   (seed 2024's Elizabeth and Xylara) or on poor farmland: a race with no wood sends a wood expedition in its first year, the whole starting
   band of 8-10 carries food away as porters, and the home starves; a poor start leaves a band that is too small, never grows, and runs out
   of couples (Elsie on seed 42 fell from 25 to 4 in a drought and had no births for 70 years; the same end as Aethelgard's Ephoreans).
   Fix: a start must have 3 trees and 24 flat fields of farming within 3 steps (`MinWoodAtStart`, `MinStartFertility`). Homeland seeds must meet it,
   and the spawn finder (planet only) prefers tiles that do. A seed gives way on the landmass quotas before it gives up the trees and the fields.
2. **Towns fed half as many again (the hex correction).** 3 steps reach 37 hexes, where the square map's reach covers 25. A tile's food is
   scaled by `FarmYieldPercent` (one number; `GameManager.FertilityScale`, 1 on every square map). The full 25/37 (68) was too much
   (13,500 to 25,300 people, 4 extinctions); **85** gives the range above. No other number was changed.
3. **Ore.** The census had ore at 1.7 per cent of land against 6.1, but an ore tile is nearly twice as rich (61 against 36) and the reach is wider, and
   the foundings for ore (7 to 12 against 8) are the same as Aethelgard's, so `OreScale` and `StoneScale` stay at 100.
   Rare stones are founded for 0 to 9 times a run (Aethelgard 4).
4. **Disease, hunger, famines, contacts and cities (looked into).** Disease is the main death on Aethelgard too (42,818 of 53,000); the planet's
   figures follow its people. Hunger deaths are lower than Aethelgard's (195 to 332 against 618), famine notes are
   in the same range (123 to 152 against 115), plagues too (17 to 30 against 18). Contacts are *more* than Aethelgard (4 to 9 pairs against 0): the earlier worry about too few was one 150-year run on one seed (2). No race reaches the city size on
   Aethelgard either (0 cities in its run); the earlier runs with cities were the oversized towns the correction removed.


### Before (the stage 3 run with homelands only)

| | Aethelgard | seed 7 | seed 42 | seed 99 | seed 1234 | seed 5 | seed 2024 | god-world |
|---|---|---|---|---|---|---|---|---|
| races | 13 | 14 | 13 | 13 | 15 | 15 | 13 | 13 |
| extinct | 1 | 0 | 0 | 0 | 0 | 0 | 2 | 0 |
| people | 28,343 | 42,916 | 37,374 | 37,085 | 54,684 | 46,894 | 30,413 | 37,374 |
| settlements | 91 | 143 | 128 | 120 | 171 | 140 | 97 | 128 |
| cities | 0 | 25 | 0 | 21 | 66 | 37 | 18 | 0 |
| founded for farmland | 22 | 16 | 13 | 14 | 15 | 14 | 12 | 13 |
| founded for room | 39 | 98 | 83 | 80 | 121 | 86 | 57 | 83 |
| founded for ore | 8 | 9 | 7 | 12 | 17 | 13 | 7 | 7 |
| founded for wood | 5 | 2 | 6 | 1 | 0 | 1 | 0 | 6 |
| founded for rare stones | 4 | 4 | 6 | 0 | 3 | 11 | 8 | 6 |
| hunger deaths | 618 | 61 | 69 | 227 | 104 | 56 | 75 | 69 |
| disease deaths | 42,818 | 63,971 | 61,544 | 60,635 | 96,815 | 75,018 | 49,807 | 61,544 |
| techs (average) | 42.2 | 46.9 | 45.2 | 48.2 | 48.7 | 47.7 | 39.1 | 45.2 |
| first contacts (pairs) | 0 | 7 | 2 | 11 | 5 | 7 | 5 | 2 |
| plagues | 18 | 31 | 24 | 32 | 37 | 30 | 17 | 24 |
| famine notes | 115 | 158 | 117 | 133 | 154 | 157 | 115 | 117 |

### After

| | Aethelgard | seed 7 | seed 42 | seed 99 | seed 1234 | seed 5 | seed 2024 | god-world |
|---|---|---|---|---|---|---|---|---|
| races | 13 | 14 | 13 | 13 | 15 | 15 | 13 | 13 |
| extinct | 1 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| people | 28,343 | 28,704 | 27,468 | 26,343 | 32,101 | 35,287 | 25,699 | 27,468 |
| settlements | 91 | 103 | 103 | 102 | 126 | 127 | 108 | 103 |
| cities | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| founded for farmland | 22 | 14 | 16 | 14 | 16 | 16 | 10 | 16 |
| founded for room | 39 | 54 | 66 | 55 | 81 | 76 | 67 | 66 |
| founded for ore | 8 | 11 | 7 | 12 | 11 | 10 | 10 | 7 |
| founded for wood | 5 | 1 | 1 | 2 | 1 | 1 | 1 | 1 |
| founded for rare stones | 4 | 9 | 0 | 6 | 2 | 9 | 7 | 0 |
| hunger deaths | 618 | 253 | 218 | 195 | 233 | 332 | 261 | 218 |
| disease deaths | 42,818 | 45,183 | 41,040 | 40,235 | 51,899 | 54,196 | 39,101 | 41,040 |
| techs (average) | 42.2 | 45.7 | 44.7 | 45.8 | 44.9 | 45.2 | 45.3 | 44.7 |
| first contacts (pairs) | 0 | 5 | 4 | 9 | 4 | 8 | 5 | 4 |
| plagues | 18 | 30 | 17 | 30 | 23 | 23 | 22 | 17 |
| famine notes | 115 | 152 | 123 | 127 | 139 | 141 | 124 | 123 |

## Pictures

One per planet, from the final run (every race's land in its colour, its settlements and roads): `docs/planet-balance/seed-7.png`, `seed-42.png`,
`seed-99.png`, `seed-1234.png`, `seed-5.png`, `seed-2024.png` and `god-world.png` (with `god-world-history.txt`, the full written history).
About 160 KB each. To redo any: `hexzoom history --world FILE --years 150 --out FOLDER` (about 8 minutes a run, 25 with six at once).

## How to see a start

`dotnet test sim/Tests -c Release --filter PlanetStartMonitor` (`PLANET_SEEDS=7,42`, `PLANET_YEARS=75`) lists each race's start tile, the land,
water, trees and farming round it and whether it was alive at the end; it writes `planet-starts.txt` in the temp folder.

## Left alone

- No planet missed the goal, so nothing is carried to `HANDOFF.md` from this step.
- The square-map histories are byte identical (`sim/reference/compare.ps1`, all four) and every test passes (see `docs/DECISIONS.md` 43).
