# Disease

Stage `disease` (2026-10-07). Code: `Races/Health/HealthManager.cs` (one per race, `RaceManager.health`),
tests: `Tests/HealthTests.cs`.

**Why:** disease had vanished. It only came from overcrowded houses, and housing builds far more beds
than needed. Children almost never died, so big races grew to 10-21k and famine was their only check.
That made runs slow (300 years took ~10 minutes) and big races research fast.

**The owner's choices (2026-10-07):** historical child deaths; crowding measured by town size, not
beds; epidemics that spread by contact with survivors immune for a while; a few new technologies.

## How it works

Every day, each person rolls once against their chance of dying of disease
(`HealthManager.Roll`, called from `CharacterFunctions.HandleCharacterDeath` after accidents, old age
and hunger). The chance depends on their stage of life and their town. `HealthManager.Day` works out
the chances once a day for each town; `HealthManager.Month` updates town sizes and epidemics.

An outbreak that has killed also leaves the town's unstaffed land neglected at once (`Shocks.PlagueLand`,
decision 164).

### Everyday illness

Yearly chance of dying, before any medicine:

| Stage | Who | Chance |
|---|---|---|
| Infant | age 0 | 22 % |
| Child | age 1 to adulthood (`BirthingAge`) | 22 % over the whole of childhood |
| Adult | adulthood to 80 % of their lifespan | 35 % over those years |
| Elderly | from 80 % of their lifespan | 5 % a year |

So 30-50 % of children never grow up, as before ~1800. Races with few children raise hardier ones:
childhood illness is scaled by `maximum children / 7` (a 4-child race loses ~23 %, a 7-child race ~39 %).

This is then multiplied by:

- **Medicine** (`DiseaseMultiplier`): every `disease` effect (11 technologies, Wells, Sanitation, the
  healer/shaman/monk/wizard services, clothing, potions, furniture) adds up, with diminishing returns
  and a floor of 0.45. Medicine before germ theory could only do so much. -100 % gives x0.73, -200 %
  x0.63. (The old rule simply added them up, which reached zero disease late in the game.)
- **Race size** (`Endemic`): a band of 10 has few diseases to catch (x0.5, rising to x1 at 200
  people). A big race keeps diseases going among its people: +50 % per doubling beyond 2000 (x1.5 at
  2000, x2 at 6000, x2.5 at 14000). This is the main brake on big races.
- **Settlement size** (`Crowding`): a settlement is healthy up to its tier's comfortable size
  (camp 40, village 120, town 400, city 1200, great city 3000; x1.5 for the capital, see
  [EXPLORATION_AND_SETTLEMENTS.md](EXPLORATION_AND_SETTLEMENTS.md)); beyond it illness rises in step:
  x2 at twice the size, up to x3. `sanitation` raises the healthy size (Wells +50 %, Sanitation
  +100 %). People without a house count in the settlement they last lived in. (Until 2026-10-07 every town was
  healthy up to 200 people, and each doubling beyond that added half again.)
- **Hunger**: x2 in a settlement while its food is short.

### Epidemics

- **Starting:** each month a town of 30+ people may start one. The base chance is 1.5 % a year per
  1000 residents, x(1 + race population / 3000), x crowding, x2 while hungry, x `contagion`.
- **Spreading:** each month an outbreak may spread to the race's other towns (25 % to towns within
  15 tiles, 6 % to farther ones) and to each race in contact (6 %, into its town nearest the source).
  `contagion` (Quarantine -50 %, Sanitation -20 %) lowers both the sender's and the receiver's chance.
- **Course:** 2-5 months, killing 10-30 % of the town. This is scaled by the square root of medicine
  (it did little against plague) and by the square root of crowding, capped at 60 %. Children and
  the old suffer most (x1.4), adults least (x0.8).
- **Immunity:** a town that has had an outbreak can't catch one again for 15 years.

### New technologies

| Technology | Era | Needs | Effects |
|---|---|---|---|
| Wells | Ancient | Masonry | -10 % disease, +50 % healthy town size |
| Quarantine | Classical | Physicians, Code of Laws | -50 % epidemics |
| Sanitation | Classical | Mortar & Arches, Wells | -10 % disease, +100 % healthy town size, -20 % epidemics |

New effect keys: `sanitation` and `contagion` (`TechEffect`).

### Small bands

A race of under 40 people (`RaceManager.SmallBand`) keeps having children however many of its
workers are idle. Without this, the idle-workers rule from the food stage stopped births on a
crowded islet, and child deaths then ended the race (Elizabeth on seed 1, Y90).

## Where to see it

- **Races tab, "Health":** child deaths (the share of children who would die at today's medicine and
  race size), disease risk (medicine multiplier), biggest town and its illness factor, epidemics
  raging or so far, epidemic deaths.
- **Timeline rows:** `d.disease` (all disease deaths), `d.epidem` (epidemic deaths), `d.child`
  (disease deaths before adulthood), `child%`, `outbreaks` (most at once), `crowd%` (worst town).
  Events: `PLAGUE the capital`, `PLAGUE x12 towns`, `<Dalia` when another race brought it.

## Results (seed 1, 300 years)

| | Before (food-and-work) | Now |
|---|---|---|
| Pellanor | 12k peak, 9.7k at Y300 | levels off at ~3k (famines now kill hundreds, not thousands) |
| Dalia | 21k | 11k, still growing (lots of land) |
| Ephoreans | 15.3k | 3k |
| Islet races | 105-120 | 105-116 |
| Disease deaths | ~0 | 15k for Dalia, 9k for Pellanor; child deaths 16-41 % |
| Epidemics | none | 12 outbreak events, up to 50 towns at once in Dalia |
| Run time | ~10 min | ~3 min |
| Feudal era | ~90 years after spawning | 107-194 years after spawning |

Seeds 1-4 at 200 years: no race dies out; the biggest race reaches 3-13k. Results vary a lot between
seeds and runs, because the biggest race's size depends mostly on how much land it has.

**What disease can't do:** a race with plenty of free land still grows. Births reach 1.8x normal
while food is plentiful (food stage), so extra deaths mostly mean more births. Dalia and Daphne
(seed 2) still reach 11-13k. If they should stop lower, the lever is births (`ResourceManager.BirthModifierFor`)
or stronger epidemics (`MaxOutbreakDeaths`, `EndemicPerDoubling`), not more illness.
