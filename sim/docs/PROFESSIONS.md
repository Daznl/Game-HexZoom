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

Each seed is reproducible within one process since the land preference pool became per world
(before, a second seed in the same test run started from a half-used pool and played out
differently).

| Seed | Race | Workers | Changes / worker-year | Never changed (10+ yrs) | Kinds held (median / most) | Median months: farming | fishing | building | woodcutting | mining |
|---|---|---|---|---|---|---|---|---|---|---|
| 1 | Pellanor | 1673 | 0.31 | 11 % | 4 / 10 | 54 | 51 | 2 | 3 | 4 |
| 1 | Dalia | 182 | 0.52 | 24 % | 5 / 14 | 13 | - | 2 | 6 | 11 |
| 1 | Ephoreans | 27 | 1.10 | 33 % | 5 / 7 | 4 | - | 2 | 3 | 6 |
| 1 | Elizabeth | 466 | 0.06 | 59 % | 1 / 4 | - | 142 | 1 | - | - |
| 1 | Elsie | 213 | 0.04 | 62 % | 1 / 3 | - | 140 | 1 | - | - |
| 2 | Shalador | 3944 | 0.23 | 29 % | 3 / 11 | 27 | 23 | 2 | 6 | 7 |
| 2 | Daphne | 1844 | 0.33 | 8 % | 4 / 13 | 72 | 64 | 2 | 9 | 4 |
| 2 | Altari | 351 | 0.35 | 21 % | 4 / 14 | 28 | - | 2 | 5 | 7 |
| 2 | Valerian | 395 | 0.06 | 54 % | 1 / 5 | - | 56 | 1 | - | - |
| 2 | Elara | 338 | 0.01 | 87 % | 1 / 2 | - | 209 | 1 | - | - |
| 3 | Lachrymae | 2332 | 0.29 | 20 % | 3 / 10 | 42 | 42 | 1 | 2 | 3 |
| 3 | Ewan | 674 | 0.49 | 25 % | 5 / 13 | 27 | 28 | 1 | 4 | 7 |
| 3 | Emery | 207 | 0.46 | 35 % | 3 / 7 | 5 | - | 2 | 10 | 11 |
| 3 | Darla | 199 | 0.47 | 27 % | 4 / 12 | 8 | - | 2 | 10 | 17 |
| 3 | Serendia | 436 | 0.04 | 65 % | 1 / 5 | - | 157 | 1 | - | - |

Crafts (toolmaker, leatherworker, potter, basket weaver, smith) last 1-4 months in nearly every
race; services (healer, guard, shaman) 3-8.

What it shows, the same on every seed: land races keep their food workers for years (farming
27-72 months in the big ones), but building lasts 1-2 months, woodcutting and mining a few, and
crafts a few. The commonest moves are a loop between farming, woodcutting and building
(Pellanor: farming -> woodcutting 956, woodcutting -> building 849, building -> farming 747).
Small land races farm in short spells too (4-13 months), swapping with woodcutting, mining and
hunting. Island fishing races (Elizabeth, Elsie, Valerian, Elara, Serendia) barely change:
fishers stay, and only a few go building or scouting and come back.

## Experience and callings (phase 2)

Every person carries a `Profession` (`Races/Work/Profession.cs`): years of experience per kind of
work. `ProfessionManager.MonthTick` (start of each month, before jobs change hands) gives every
worker a month in the kind they did. Data in `Races/Work/professions.json`, checked against
`trades.json` (`ProfessionCatalogue`):

- **Levels** at a share of the kind's `masterYears`: Novice, Apprentice (1/12), Journeyman
  (3/12), Skilled (7/12), Master (12/12). A woodcutter masters in 5 years, a smith in 15, a
  wizard in 20; unlisted trades take 12.
- **Related kinds** lend a share of their experience (smith -> weaponsmith 0.6, farming <->
  herding 0.5, carpenter <-> building 0.4...): the effective experience is the larger of their
  own and the best related share.
- **Fading:** out of a kind for more than 2 years, experience fades 5 % a year; anyone who ever
  reached Skilled keeps at least Journeyman.
- **Calling:** the kind with most experience. Titled "<Level> <title>" ("Master Woodcutter",
  "Journeyman Blacksmith"; a Novice is just "Farmer"); trades use their current trade title.

On screen: character details show the calling and its years, what they're working as now if
different, and the work they've done. The race dashboard has Work → Skill (average level
multiplier, 1 = Journeyman) and Masters, a Skill section for each gathering kind (workers, skill,
masters), and skill and masters on each trade's row.

Phase 2 changes nothing in the simulation: the churn reports for seeds 1-3 are identical with and
without it.

## Skill counts (phase 3)

A worker's level in the kind of work they're doing now (not their calling) multiplies what they
do, from the `multiplier` per level (Novice 0.8, Apprentice 0.9, Journeyman 1.0, Skilled 1.15,
Master 1.3) via `ProfessionManager.Skill(job)`:
- **Gathering:** `ResourceManager.JobYield` and the daily production rates.
- **Crafts and services:** `TradeManager.Day` counts each worker by skill, so a Master makes
  1.3 shares of goods (from 1.3 shares of material) and a service post held by a Master covers
  1.3 posts' worth (capped at full coverage).
- **Building:** `BuildingManager.ProgressBuilding` counts each builder by skill.
- **Practice towards technologies:** `TechnologyManager.RecordDay` multiplies each worker's
  day by the level's `practice` (Novice 0.8 ... Skilled 1.2, Master 1.5).

A smith farming during a famine farms as a Novice farmer (or better, through related kinds).
The level is looked up once a month per person (`Profession.CurrentLevel`).

The timeline has `skill%` (average multiplier of workers, 100 = Journeyman) and `masters`.

### Tuning (open)

With the first `masterYears` (farming 8, woodcutting 5) races outgrew the old balance: average
skill settled at x1.08-1.20, idleness rose in big races and populations jumped. Mastery in the
gathering kinds now takes longer (farming, herding, fishing 16; hunting, mining 12; building 15;
woodcutting, scouting 8). Seed 1, 200 years, before -> after:

| Race | Pop Y199 before | after | Avg skill after |
|---|---|---|---|
| Pellanor | 13,832 | 16,648 | x1.07 |
| Dalia | 1,638 | 1,181 | x1.09 |
| Ephoreans | 93 | 343 | x1.17 |
| Elizabeth (island) | 379 | 5,119 | x1.00 |
| Elsie (island) | 210 | 3,825 | x1.13 |

No hunger in any race. Big land races land near the old balance; small races and fishing
races, whose workers stay in one job for decades, gain the most. Whether skill should make races
more productive overall, or be balance-neutral (old balance = a typical skilled workforce), is
for the owner to decide.

**Owner's answer (2026-10-09): keep skill balance-neutral.** `balanceMultiplier` 1.1 and
`balancePractice` 1.15 in `professions.json`: a worker gives their level's multiplier over these,
so a typical seasoned workforce produces as before (Novice 0.73, Master 1.18 of the old output;
the Master/Novice ratio is still 1.3/0.8).

First check, seed 1, 200 years, Y199 (before phase 3 -> neutral): Pellanor 13,832 -> 19,414
(skill x1.07), Dalia 1,638 -> 1,166, Ephoreans 93 -> 495, Elizabeth 379 -> 13,166, Elsie 210 ->
846; 16 hunger deaths in Dalia over the run, none before. So neutral output did **not** bring the
populations back on this seed. A single seed diverges a lot from small changes (Elizabeth was
5,119 with the non-neutral version), so this needs seeds 2-3 and a look at why the island races
break out (Elizabeth gains farmland late in both runs) before phase 4 builds on it.
