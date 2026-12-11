# Plan: more realistic scouting

**Status:** built, all six phases (2026-10-11); measurements under "Progress". Current behaviour
is described in `EXPLORATION_AND_SETTLEMENTS.md`; this file keeps the plan and what each phase did. **Branch:**
`scouting`, on top of `founding-reasons` (race-progression only; no map format change).

## Owner's brief

Make scouting a bit more realistic. Settlements already say why they were founded
(`founding-reasons`); scouting should be just as easy to follow. Five things to add:

1. Scouts bring back reports, not a perfect map.
2. A race compares sites and can survey one before founding.
3. Scouts aim at land the race could actually use.
4. Journeys depend on supplies, ground and season, and scouts can get lost.
5. Scouts learn about other races, not just meet them.

## Where things stand (details in `EXPLORATION_AND_SETTLEMENTS.md`)

- **Knowledge has two levels already:** *explored* tiles (terrain and resources known: a scout
  walked within 1 tile, 2 on high ground) and *seen* tiles (terrain only, 2 tiles further).
  Settlements are founded only on explored land. What scouts learn joins the race's map when they
  get home, all of it, exactly.
- **Why scouts go:** each month the strongest need (farmland, crowding, no or too little ore,
  wood, rare stones) sends a party; otherwise curiosity every 8 years (less with travel
  technologies). A fruitless trip waits 1, 2, 4, 8, 16 years before trying again for that reason.
- **Where:** an unexplored tile in sight and in range, scored for what they look for (hills for
  ore, forest for wood, flat land for farms; curiosity: the furthest). Only a weak pull towards
  nearer tiles (-0.05 a tile against a random 0-2). No land in sight and boats: a voyage.
- **The trip:** a fixed range (15 tiles on foot up to 60 by sea), a tile at a time, 6 days looking
  around, back the same way. 0.15 % chance per scout per day of dying, more on rough ground.
- **Founding:** as soon as a reason holds and any explored site qualifies, the best-scoring site
  is taken (ore and wood: within 3 tiles of one known source; farmland: worth 10 flat fields).
- **Other races:** a party within 3 tiles of another race's settlement or scouts *meets* that race
  (contact: trade in ideas, epidemics). Nothing is remembered about them beyond that.

Measured today: on seed 7 the sailing bug showed how much where scouts go matters: scouts sent
40-45 tiles out skipped the land nearby, and Heliantha found no farm site for 25 years (-41 %).

## The phases

Each phase is its own commit on `scouting`, with tests, the docs brought up to current behaviour,
and seeds 1-6 at Y150 measured against the phase before (population, settlements, years to the
first and second founding, scouts lost). Single runs swing about 20 %, so judge on all six.

### Phase 0: a scouting monitor (no behaviour change)

A permanent `ScoutingMonitor` (Diagnostic) and a `scouting-seedN.txt` report: every trip with
year, race, goal, from where, target, distance, days, deaths, what it found, and whether a
settlement followed within 5 years; per race the share of trips for each goal, the share that
found something, and years with a need but no site. This is the baseline for every later phase.
Timelines byte-identical.

### Phase 1: aim at land the race can use (idea 3)

- Trips for a need (farmland, crowding, ore, wood, rare stones) only aim at tiles the race could
  settle or work from a settlement: within `MaxSettleDistance` (30) of one of its settlements, or
  `ResourceReach` (3) further for a source. Curiosity and voyages stay free to go far.
- Nearer tiles count for more on need trips (a proper distance weight, so the land next door is
  scouted before the land 25 tiles away); curiosity keeps preferring the far unknown.
- Expect: fewer fruitless trips and earlier foundings, maybe more settlements. Measure.

### Phase 2: reports, not perfect maps (idea 1)

- **What can be seen from afar:** a forest, a lake, a river, mountains. Seen tiles (not only
  explored ones) show **wood** from a distance, so a race knows "there is forest over there"
  without walking into it. Ore seams and rare stones still need a scout on the spot.
- **Scout reports:** each returning party files a report: goal, what it found in a sentence
  ("a forest of about 12 tiles 9 tiles east of Vorilstead", "no ore in the hills to the north"),
  and the year. A race keeps its last reports; the Races tab lists them, and a founding note
  names the report it relied on ("scouts reported a forest in Y70").
- Rough sizes, not exact counts: reports round ("a few", "about a dozen", "a large forest").
- Expect: wood found sooner (forests seen from afar); founding for wood a little earlier.

### Phase 3: compare sites, survey before founding (idea 2)

- When a race decides to found, it shortlists the best 3 known sites. If the best is not fully
  explored (some tiles in walking reach unknown), it sends a **survey party** there first: a short
  trip that explores the site's surroundings. Then it founds at the best site on what it now
  knows.
- **Urgent needs skip the survey:** no wood or no ore at all, or a crowded settlement, found at
  once, as now (owner to confirm).
- The founding note says what was compared: "chosen over Ashford and Kelmoor after a survey in Y74".
- Expect: better sites, foundings a year or so later. Watch for races that keep surveying and
  never found (a limit of one survey per founding).

### Phase 4: journeys that depend on supplies, ground and season (idea 4)

- **Supplies:** a party carries food from its settlement's store (days x scouts). How far it can
  go is the food it carries, half out and half back, plus what it can forage on the way (land
  with food on it). Settlements short of food send shorter trips; the technology ranges become the
  most a party can manage.
- **Ground:** rough ground already slows them; it now also eats supplies faster.
- **Season:** no trips set out in winter, or winter trips are shorter and more dangerous (owner
  to choose).
- **Getting lost:** in forest, swamp and mountains, without Trails, a party can lose a few days
  wandering, using supplies. A party that runs out of food turns back early.
- Expect: fewer and shorter trips for poor or hungry races; a little slower spread overall.

### Phase 5: knowing other races (idea 5)

- Scouts who see another race's settlement remember it: name, size (camp to great city), roughly
  how many people, and the year. Old sightings are marked as old; a new sighting replaces them.
- The Races tab shows "what we know of others": each known race, its settlements seen, how big
  and how recently.
- No behaviour uses this yet. It is the groundwork for war (raiding, taking land or mines), which
  will need to know where the neighbours are and how strong. Timelines byte-identical.

## Order and size

| Phase | Changes the simulation | Size |
|---|---|---|
| 0 Monitor | no | small |
| 1 Useful targets | yes | small |
| 2 Reports | yes (wood seen from afar) | medium |
| 3 Survey before founding | yes | medium |
| 4 Supplies, ground, season | yes | large |
| 5 Knowing other races | no | medium |

Recommended order as listed: the monitor first so every change is measured, then the two that most
affect where races settle (1, 3) before the bigger journey change (4). Phase 5 can go any time.

## Questions for the owner

1. **Surveys:** should urgent needs (no wood or ore at all, crowding) skip the survey and found at
   once, as now?
2. **Winter:** no trips at all in winter, or shorter and more dangerous ones?
3. **Wood from afar:** is it right that a forest is visible from a distance but ore is not?
4. **Reports in the game:** in the Races tab, the event log, or both?
5. **Balance:** if a phase makes races smaller (slower founding), accept it, or tune it back to
   about today's sizes?

**Owner's answers (2026-10-11):** 1. **Always survey**, urgent needs too. 2. Winter trips go,
**shorter and more dangerous**. 3. Forests seen from afar, ore not (as planned). 4. Reports in
**both** the Races tab and the event log. 5. **Accept any** change in size; just report it.

## Progress

Measured with `ScoutingMonitor` (`SCOUT_SEED=N SCOUT_YEARS=150`), seeds 1-6 at Y150. People and
settlements are all races together; founding years are the median years after spawning.

| Phase | People (seeds 1-6) | Settlements | 1st founding | Trips (found) | Scouts died |
|---|---|---|---|---|---|
| 0 baseline | 10189, 9202, 8125, 6371, 18400, 4781 | 42, 36, 47, 30, 72, 21 | 59, 81, 69, 57, 57, 101 | 266-274 a seed (78-98 %) | 27-40 |
| 1 useful targets | 10189, 10827, 9365, 7571, 18515, 4470 | 42, 44, 38, 34, 77, 23 | 59, 68, 64, 61, 57, 73 | 249-277 (87-98 %) | 28-45 |
| 2 reports, forests from afar | 10258, 10998, 7487, 7571, 19875, 4470 | 46, 48, 41, 34, 82, 23 | 40, 68, 84, 61, 57, 73 | 249-277 (85-99 %) | 20-35 |
| 3 survey before founding | 5395, 13361, 4920, 7534, 14371, 4821 | 22, 51, 31, 34, 55, 19 | 39, 73, 77, 62, 61, 91 | 212-331 (82-100 %), 8-46 surveys | 14-49 |
| 4 supplies, ground, season | 8579, 12336, 6277, 5736, 16248, 4153 | 34, 53, 31, 30, 74, 23 | 55, 69, 73, 74, 64, 85 | 278-314 (69-98 %) | 28-40 |
| 4b supplies judged by the ground | 8615, 11412, 7663, 5147, 11406, 4956 | 41, 48, 40, 28, 50, 25 | 54, 68, 72, 63, 67, 72 | 235-306 (85-98 %) | 24-52 |

Phase 0 (the monitor) leaves runs byte-identical. It shows that **88 % of trips are curiosity**;
need trips are only for ore (52), wood (69) and rare stones (67) over six seeds, and there are
**no** trips for farmland or crowding: curiosity trips explore enough that a farm site is always
known when one is wanted.

Phase 1: seed 1 is unchanged (no race there made a need trip). Seeds 2-4 +18, +15, +19 %, seed 5
+1 %, seed 6 -6 %. Need trips went from 188 to 105 over six seeds and from 37 to 24 tiles out on
average; most still find nothing, because they look for ore or wood the land near home doesn't
have.

Phase 2: against phase 1, seeds 1, 2, 5 +1, +2, +7 %, seeds 4 and 6 unchanged (no race there
needed wood it could only see), seed 3 -20 % (its first foundings came later; single runs swing
about 20 %). Wood trips no longer "find" a forest the race could already see, so all 57 wood trips
over six seeds came home empty-handed: the forests they would have found were known from afar.

Phase 3: against phase 2, seeds 1-6 -47, +21, -34, -1, -28, +8 %; to tell the effect from luck
seeds 7-12 too: -23, +45, -18, +22, -14, -20 %. **Median over 12 seeds about -16 %** (the owner
accepts any change in size). Most foundings now follow a survey (146 of 176 over seeds 1-6); a
survey takes 2-5 weeks, so the delay itself is small: what changes is that the race founds at the
best site *after* seeing the land round it, and every random roll after the first survey differs.
In seed 1 Brantley died out at one settlement (it made one trip and never founded or
surveyed).

Phase 4: against phase 3, seeds 1-12: +59, -8, +28, -24, +13, -14, -16, -29, +48, +75, +67, +36 %
(all twelve together +14 %, median about +20 %; seeds 7-12 were 5078, 7916, 12263, 5983, 12196,
9224). Trips are shorter (27 days against 35) and bring back fewer new tiles (17 against 23); about
30 % turn back short of food (half did before parties packed the 20 % margin for the way home,
which made every long trip turn back early), a fifth set out in winter, parties lose about 9 days
a seed in the woods. Scout deaths are about the same (28-44 a seed).

Phase 5 (knowing other races) leaves the simulation byte-identical (seed 2, 150 years: same
`timeline.csv`); only the report lines in the event log gained what the scouts saw.

**Phase 4b** (found by the century test: Elsie, a mountain race, lost 16 scouts in 40 trips):
parties planned their food as if the ground were nearly flat, so in mountains (3x slower, food
eaten 2x as fast) they ran out on the way home and died hungry. Now a party judges the going by
the land round its settlement, and turns back by what the trip has really cost so far. Elsie
(seed 1): 19 -> 9 scouts dead; trips turning back short of food about 30 % -> 25 %; new tiles a
trip 17 -> 20.

**Overall** against the baseline (phase 0), seeds 1-12: 10189 -> 8615, 9202 -> 11412,
8125 -> 7663, 6371 -> 5147, 18400 -> 11406, 4781 -> 4956, 8513 -> 4743, 7694 -> 8432,
11441 -> 8598, 4998 -> 4135, 10147 -> 10224, 10117 -> 8929: -15, +24, -6, -19, -38, +4, -44,
+10, -25, -17, +1, -12 % (all twelve together -14 %, median -13 %). The owner accepts the change
in size. Most of it comes from phase 3 (surveys) and phase 4 (food, ground, winter); need trips
aim nearer, forests are known from afar, and races know where their neighbours' settlements are.
