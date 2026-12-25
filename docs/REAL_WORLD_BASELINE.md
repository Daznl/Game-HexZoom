# Realism baseline: the sim before any package

Measured on `a955b34` (the code of `a1f86a2`), before L1, with R0's metrics added, which only read. To make the table again:
`powershell -ExecutionPolicy Bypass -File sim\reference\realism.ps1` (about 10 minutes; a second run gives the same file).
Targets are in `REAL_WORLD_TARGETS.md`. The run's files are in `..\HexZoomWorld\realism\base\`.

**Furthest from the targets:**

- **Urban share:** 84.5% at year 100 and 97.7% at year 150, against under 15% before `trade_routes` and up to 25% after.
- **Urban births per death:** 2.20 at year 100 and 1.63 at year 150, against under 1. Towns grow by their own births.
- **Food workers:** 84-86% at years 25 and 150, above the 60-80% band; 72% at year 50 and 81% at year 100. The plan expected
  too few farmers, not too many: the figure counts fishers, herders and hunters too, out of those holding a job. Leaving the idle out changes little: under 4% of workers
  are idle (`timeline.csv`, `idle%`).
- **Settlement growth:** 3.7-3.8% a year at years 50 and 100 (2.4% at year 150), against at most 1.5-2%.
- **Land worked per person:** 0.34-0.48, inside the 0.3-1.0 band, near its bottom.

**Against the plan's notes:** 0.4 races extinct a seed (one each in seeds 1 and 4), and about 16,100 people at year 150,
against the 26,640 and 21,155 quoted in decision 101, which had a wider founding land (decision 104).

## Mean of the seeds

| Figure | Year 25 | Year 50 | Year 100 | Year 150 | Target |
|---|---|---|---|---|---|
| People | 89 | 383 | 3,157 | 16,135 |  |
| Settlements | 5 | 13 | 21 | 56 |  |
| Races extinct (so far) | 0.0 | 0.0 | 0.2 | 0.4 |  |
| Famine events (so far) | 1 | 10 | 41 | 90 |  |
| Deaths by hunger (so far) | 9 | 32 | 75 | 351 |  |
| Food workers, % of those at work | 84.2 | 72.1 | 80.6 | 85.5 | 60-80 before iron and plough, 50-70 after |
| Land worked, slots a person | 0.37 | 0.34 | 0.41 | 0.48 | 0.3-1.0 |
| Land slots standing | 47 | 200 | 1,468 | 8,469 |  |
| Land slots standing a person | 0.53 | 0.52 | 0.47 | 0.52 |  |
| Settlement growth, % a year (median) | n/a | 3.66 | 3.78 | 2.39 | at most 1.5-2 |
| Urban share, % (tier 3 and up) | 0.0 | 0.0 | 84.5 | 97.7 | under 15 before trade_routes, up to 25 after |
| Urban births per death | n/a | n/a | 2.20 | 1.63 | under 1 before sanitation and wells |

## Year 25, each seed

| Figure | Seed 1 | Seed 2 | Seed 3 | Seed 4 | Seed 5 |
|---|---|---|---|---|---|
| People | 102 | 59 | 72 | 130 | 83 |
| Settlements | 6 | 4 | 4 | 5 | 4 |
| Races extinct (so far) | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| Famine events (so far) | 2 | 1 | 1 | 0 | 2 |
| Deaths by hunger (so far) | 29 | 8 | 0 | 0 | 10 |
| Food workers, % of those at work | 88.4 | 80.8 | 77.6 | 94.8 | 79.5 |
| Land worked, slots a person | 0.37 | 0.39 | 0.42 | 0.35 | 0.34 |
| Land slots standing | 57 | 31 | 43 | 65 | 37 |
| Land slots standing a person | 0.56 | 0.53 | 0.60 | 0.50 | 0.45 |
| Settlement growth, % a year (median) | n/a | n/a | n/a | n/a | n/a |
| Urban share, % (tier 3 and up) | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| Urban births per death | n/a | n/a | n/a | n/a | n/a |

## Year 50, each seed

| Figure | Seed 1 | Seed 2 | Seed 3 | Seed 4 | Seed 5 |
|---|---|---|---|---|---|
| People | 350 | 368 | 381 | 462 | 352 |
| Settlements | 12 | 12 | 13 | 13 | 13 |
| Races extinct (so far) | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| Famine events (so far) | 8 | 12 | 10 | 10 | 8 |
| Deaths by hunger (so far) | 45 | 42 | 27 | 25 | 22 |
| Food workers, % of those at work | 68.7 | 70.2 | 73.1 | 73.3 | 75.4 |
| Land worked, slots a person | 0.34 | 0.35 | 0.30 | 0.35 | 0.35 |
| Land slots standing | 210 | 191 | 181 | 255 | 162 |
| Land slots standing a person | 0.60 | 0.52 | 0.48 | 0.55 | 0.46 |
| Settlement growth, % a year (median) | 3.86 | 3.59 | 3.82 | 3.83 | 3.18 |
| Urban share, % (tier 3 and up) | 0.0 | 0.0 | 0.0 | 0.0 | 0.0 |
| Urban births per death | n/a | n/a | n/a | n/a | n/a |

## Year 100, each seed

| Figure | Seed 1 | Seed 2 | Seed 3 | Seed 4 | Seed 5 |
|---|---|---|---|---|---|
| People | 3,015 | 3,177 | 2,752 | 3,236 | 3,603 |
| Settlements | 21 | 20 | 22 | 20 | 20 |
| Races extinct (so far) | 0.0 | 0.0 | 0.0 | 1.0 | 0.0 |
| Famine events (so far) | 40 | 43 | 40 | 39 | 44 |
| Deaths by hunger (so far) | 68 | 79 | 53 | 93 | 84 |
| Food workers, % of those at work | 79.8 | 83.1 | 78.7 | 78.0 | 83.2 |
| Land worked, slots a person | 0.40 | 0.40 | 0.42 | 0.41 | 0.41 |
| Land slots standing | 1,429 | 1,438 | 1,357 | 1,532 | 1,582 |
| Land slots standing a person | 0.47 | 0.45 | 0.49 | 0.47 | 0.44 |
| Settlement growth, % a year (median) | 3.64 | 3.21 | 3.96 | 3.26 | 4.85 |
| Urban share, % (tier 3 and up) | 82.3 | 83.3 | 85.2 | 85.8 | 85.8 |
| Urban births per death | 2.19 | 2.32 | 2.21 | 2.28 | 2.01 |

## Year 150, each seed

| Figure | Seed 1 | Seed 2 | Seed 3 | Seed 4 | Seed 5 |
|---|---|---|---|---|---|
| People | 14,089 | 14,619 | 15,491 | 15,839 | 20,636 |
| Settlements | 49 | 45 | 55 | 52 | 79 |
| Races extinct (so far) | 1.0 | 0.0 | 0.0 | 1.0 | 0.0 |
| Famine events (so far) | 93 | 83 | 82 | 84 | 108 |
| Deaths by hunger (so far) | 447 | 191 | 165 | 378 | 575 |
| Food workers, % of those at work | 87.6 | 87.4 | 84.0 | 82.9 | 85.4 |
| Land worked, slots a person | 0.53 | 0.48 | 0.44 | 0.47 | 0.49 |
| Land slots standing | 8,010 | 7,458 | 7,733 | 8,087 | 11,056 |
| Land slots standing a person | 0.57 | 0.51 | 0.50 | 0.51 | 0.54 |
| Settlement growth, % a year (median) | 1.51 | 2.51 | 3.81 | 1.58 | 2.53 |
| Urban share, % (tier 3 and up) | 97.7 | 98.9 | 96.4 | 98.3 | 97.0 |
| Urban births per death | 1.58 | 1.67 | 1.74 | 1.65 | 1.53 |

## Not measured yet

- **Fallow share of cropland:** nothing lies fallow in the sim (package L3).
- **Herd growth:** herds are job slots, not animals (L4).
- **Founding to first harvest, first-year yield:** there is no sowing or harvest; a slot yields from the day it is worked (L2).
- **Abandonment to scrub and young forest:** no such states; an unused slot only falls to ruin (L5).
