# Professions

Experience, skill and family trades for the people who do the work. The plan and its reasons are
in `PROFESSIONS_PLAN.md`; this file says what is built and what it measured.

## Measuring job churn (phase 1)

`JobChurnTracker` (`Races/Diagnostics`) follows every worker of a race month by month and
records the kind of work they do (`WorkKind`: farming, fishing, herding, hunting, woodcutting,
mining, rare stones, building, scouting, or a trade's id; idle counts as a kind). It reports:
changes of kind per worker-year, the share of workers watched 10+ years who never changed, how
many kinds they held, the median months in each kind before leaving it (completed spells only),
and the commonest moves. It only observes.

```sh
dotnet test race-progression/Tests --filter JobChurnMonitor --logger "console;verbosity=detailed"
# seeds 1-3, years 100-130 (CHURN_FROM, CHURN_TO, CHURN_RACES); writes diagnostics/job-churn-seed<N>.txt
```

### Baseline (before professions), years 100-130

| Seed | Race | Workers | Changes / worker-year | Never changed (10+ yrs) | Kinds held (median / most) | Median months: farming | building | woodcutting | mining | crafts* |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Elizabeth | 11190 | 0.29 | 15 % | 3 / 13 | 88 | 2 | 4 | 1 | 3-4 |
| 1 | Dalia | 474 | 0.52 | 24 % | 4 / 11 | 11 | 2 | 9 | 7 | 1-3 |
| 1 | Ephoreans | 100 | 0.64 | 33 % | 5 / 11 | 6 | 2 | 3 | 12 | 1 |
| 1 | Elsie | 212 | 0.05 | 57 % | 1 / 3 | (fishing 184) | 1 | - | - | - |
| 2 | Valerian | 846 | 0.40 | 14 % | 5 / 14 | 38 | 2 | 5 | 8 | 1-2 |
| 2 | Elara | 1429 | 0.21 | 23 % | 3 / 8 | 33 | 1 | 1 | - | 2-8 |
| 2 | Altari | 1017 | 0.38 | 21 % | 4 / 12 | 37 | 2 | 9 | 9 | 1-2 |
| 2 | Shalador | 2627 | 0.30 | 17 % | 3 / 9 | 35 | 2 | 4 | 6 | 1-3 |
| 3 | Emery | 207 | 0.46 | 35 % | 3 / 7 | 5 | 2 | 10 | 11 | - |
| 3 | Lachrymae | 2332 | 0.29 | 20 % | 3 / 10 | 42 | 1 | 2 | 3 | 2-4 |
| 3 | Ewan | 674 | 0.49 | 25 % | 5 / 13 | 27 | 1 | 4 | 7 | 1-2 |
| 3 | Serendia | 436 | 0.04 | 65 % | 1 / 5 | (fishing 157) | 1 | - | - | 3 |
| 3 | Darla | 199 | 0.47 | 27 % | 4 / 12 | 8 | 2 | 10 | 17 | 1-6 |

\* Crafts with many spells (toolmaker, leatherworker, potter, basket weaver, smith, smoker).
Services (healer, guard, shaman, scribe) are mostly 3-8 months.

What it shows, the same on every seed: food work lasts years in the big races (farming 27-88
months), but building lasts 1-2 months, and crafts and woodcutting a few months. The commonest
moves are a loop between farming, woodcutting and building (seed 1's biggest race: mining ->
building 1087, building -> farming 961, farming -> woodcutting 814). Small races farm in short
spells too (5-11 months), swapping with woodcutting and hunting. Two fishing races (Elsie,
Serendia) barely change at all.
