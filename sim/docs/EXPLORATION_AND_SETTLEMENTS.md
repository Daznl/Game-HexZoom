# Exploration and settlements

How races learn the map, send scouts, choose where to settle and grow their settlements. Built in
stage `exploration-and-settlements` (2026-10-07); terrain and shortages added in `settlement-sites`
(2026-10-10). The original plan is in git history (this file before 2026-10-10).

Code: `Races/Settlements/Settlements.cs` (capacity, names, drawbacks),
`Races/RaceCreation/Exploration/ExplorationManager.cs` (known map, reasons to explore, founding,
site scores, surveys), `ExpeditionManager.cs` (scouting parties, supplies, seasons),
`ScoutReports.cs` (reports), `Sightings.cs` (other races' settlements), `ResourceNeeds.cs` (shortages),
`Races/RaceCreation/Occupation/Terrain.cs` (fertility). Tests: `SettlementTests`, `ScoutingTests`, `TerrainTests`,
`ResourceNeedsTests`, `FoodTests`. Diagnostics: `SettlementSiteMonitor` (terrain around each race's
settlements, `diagnostics/settlement-sites-seed<N>.txt`) and `ScoutingMonitor` (every trip, its
goal, distance, days, food, losses and finds, reports, surveys, foundings and what each race knows
of others; `SCOUT_SEED`, `SCOUT_YEARS`, writes `diagnostics/scouting-seed<N>.txt`). Scouting was
reworked in stage `scouting` (2026-10-11, `SCOUTING_PLAN.md`).

## The owner's brief and choices

- Exploration that works. **A race can't expand without finding a good place to settle.**
- **Names:** camp, village, town, city, great city. **No cap** on size, but **severe drawbacks**
  above what a place can support, which push a race to explore and found new settlements.
- New settlements appear **to reach missing resources** and **to find more land for food**.
- Start: 5 tiles explored around the spawn (7 seen). **Races meet only by exploring** (no random
  roll). Settlements splitting away: later.
- (2026-10-10) Settlements go **near flat land unless the race prefers mountains**, and races
  settle for **what they are short of**, not only for food.

## The known map

- Each race has **explored** tiles (terrain and resources known) and **seen** tiles (terrain only).
  At the start: explored within 5 tiles of the spawn, seen 2 tiles beyond.
- Every settlement keeps its surroundings explored: 5 tiles, 6 from 100 people, 7 from 500, 8 from 2,000.
- Gatherers only work explored tiles, and settlements are only founded on explored tiles.
- What scouts find joins the map only when someone gets home.
- **Forests show from afar:** a race knows of wood on tiles it has only *seen*, so it can found a
  settlement by a forest it has looked at but never walked into (the site itself must still be
  explored land). Ore seams and rare stones need a scout on the spot (explored tiles).

## Scout reports (`ScoutReports.cs`)

Each party that gets home files a report in words, not exact counts: what it went for and what
it found, roughly where ("a forest of about a dozen tiles 9 tiles east of Vorilstead", "a few ore
seams 16 tiles south-west of Toramere", "good farmland (several fields) ...", "met the Dalia"),
or what it didn't ("no wood to the east"). Sizes are rounded: one, a few, several, about a dozen,
dozens, a great many. A report lists forests the race had never seen and seams, rare stones and
good farmland (fertility 0.85+ for the race) it had never explored.

- The race keeps its last 12 reports. The **Scout Reports** section of the Races tab shows the
  latest three in a few words ("Y70 forest 9E"), the whole report on hover; the report is also the
  event log line ("Scouts back from looking for wood after 30 days: ...").
- A founding note cites the latest report of a find of the kind it was founded for within 8 tiles
  of the site: "... Scouts reported a forest of several tiles 12 tiles north of Ashford in Y70."

## Scouts

- **Reasons** each month, with a pressure from 0 to 1; the strongest above 0.3 sends a party:

  | Reason | Pushes when | Scouts head for |
  |---|---|---|
  | Land | 75 %+ of food jobs taken and no site known (up to 0.6; 1 once a search failed) | seen flat land, then hills, away from settlements |
  | Crowding | a settlement over its capacity, or long near it, and no site known | as for land, from that settlement |
  | Ore, wood, rare stones | the race wants it (see "Shortages") and knows no free source: as hard as it is short (wood x0.8, rare stones x0.7) | ore: high ground and seen seams; wood: seen forest; rare stones: seen rare stones, high ground |
  | Curiosity | otherwise, every 8 / (1 + how many of Trails, Rafts, Horseback Riding, Sailing, Navigation it knows) years | the far unknown |

- A trip that finds nothing makes the race wait before trying again for that reason: 1, 2, 4, 8,
  16 years (at most 4 for land and crowding; a fruitless voyage of discovery 1). At least 6 months
  between trips. A race needs 15 workers to send scouts, sends at most a tenth of them (2-4), and
  one party at a time (two from City level). No unexplored land in sight and no boats (an island
  race before Rafts & Canoes): no trip.
- **Voyages of discovery** (`ExplorationManager.VoyageTarget`): when no unexplored land is in sight
  to aim for, a race with boats sails out into the unknown. Along each of 16 bearings from the
  settlement it goes as far as its boats can (Rafts & Canoes: lakes and shallows; Sailing: open
  sea) and its range allows (counted in steps side to side and up and down, so a diagonal
  bearing ends within reach); the bearing crossing the most tiles it has never seen wins (it
  doesn't know what lies there). Without boats, an island race with its island explored sends no
  one. On a voyage the party sails rather than walking along the coast when both get it closer.
- **Sight at sea:** from a boat a party sees 8 tiles round it (`ExpeditionManager.SeaSight`; on
  land 3, 4 from high ground).
- **Land across the sea** (`ExplorationManager.Landfalls`): land a party sees on a landmass where
  the race has no settlement is a landfall: the race remembers its nearest tile and how far that
  is from where the party set out ("Scouts from Calwick sighted land across the sea, 47 tiles to
  the west"). With no unexplored land in sight, the next voyage sails straight back to the
  nearest landfall not yet landed on, packed for that distance and 5 tiles more to look round
  (`LandfallTarget`, `LandfallMargin`), whatever its usual range, if its settlement can spare the
  food. Once scouts set foot on it, the race may found a landing settlement on its shore within 30 tiles of where they landed.
- **Where need trips aim** (`PickTarget`): trips for a need (farmland, crowding, ore, wood, rare
  stones) only aim at land the race could use, within 30 tiles (`MaxSettleDistance`) of one of
  its settlements, 33 for a source; nearer targets score higher (-0.12 a tile from home), so the
  land next door is scouted before land 25 tiles off. With nothing worth scouting for that need in
  reach, the need waits a year and curiosity may send the scouts instead. Curiosity aims at the far
  unknown (+0.05 a tile).
- **Where scouts set out from:** the biggest settlement with a landing or a harbour, else the
  capital (crowding: the crowded settlement). Since package S5 the capital moves to the settlement with the most wealth and
  surplus food (`Capitals.cs`), and abandoned settlements drop out of all of the above (`LifeCycle.cs`).
- **Range** (tiles out) and **days per tile:** 15 and 1 on foot; Trails 20 and 0.75; Horseback
  Riding 30 and 0.4; Roads x1.25 range, x0.75 days; Sailing 40, Navigation 60 over water (boats
  0.3 days a tile; Rafts cross lakes and shallows); a voyage of discovery goes x1.5 as far from a
  settlement with a landing or a harbour (scouts on foot don't: a dock town's land trips would
  otherwise skip the land nearby and find no sites). They look around the target for 6 days.
- **Supplies** (`ExpeditionManager.Pack`, `TripRange`, `GroundCost`): a party packs food for the
  trip it plans (out and back, 6 days looking round, and a 20 % margin for the way home), judging
  the going by the land within 6 tiles of its settlement (a tile of mountains costs about 6 times
  the food of a tile of plains: 3x slower and eaten 2x as fast; at least 1.3x the open-land
  pace; a voyage counts the land it walks to the shore that way at that cost and the rest at sea
  pace, `ShoreSteps`), but no more than a fifth of its settlement's store, so a settlement short of food, or in
  rough country, sends shorter trips. The technology range is the most a party can manage; targets
  are picked within the range it has now. Each scout eats a day's food a day, more on rough
  ground (forest x1.25, hills and swamp x1.5, mountains x2), half that on land with food on it
  (foraging). A party turns back as soon as its food would not see it home with 20 % to spare,
  judged by what each tile out has cost it so far ("turned back short of food" in its report). The food goes with them: it leaves the store when they set out, they eat
  nothing from it while away, and what they bring back goes back in (`TRAVEL.md`, "Going places").
- **Winter** (owner: shorter and more dangerous): a party setting out in winter has 60 % of its
  range, and every winter day away is twice as dangerous.
- **Getting lost:** in forest, swamp and mountains a party without Trails & Paths loses a day
  wandering with a 4 % chance a day, eating its food without getting anywhere.
- **Danger:** 0.15 % per scout per day away; x0.75 with Trails, x0.75 with Horseback Riding, and
  up to -30 % with weapons for all; at sea x0.5 for a party from a settlement with a landing or a
  harbour; x2 in winter; x4 on a day without food.
- **Docks** (`BUILDINGS.md`): a Landing (Rafts & Canoes, labour only) and a Harbour (Sailing,
  replaces it) in any settlement beside water: more fish, and voyages from it go further and lose
  fewer. They help; a race can sail without one.
- **Meeting:** a party within 3 tiles of another race's settlement, or of another race's party,
  meets that race; the races are in contact once a party gets home.

## Knowing other races (`Sightings.cs`)

Scouts who come within sight of another race's settlement (the 3-4 tiles they see round them)
remember it: its name, its size (camp to great city), roughly how many people ("a few dozen",
"about 300") and the year. It joins what the race knows when the party gets home, and the report
says so ("saw Yarhill, a Valerian camp of a few dozen people, 18 tiles south of Vorilstead"). A
newer sighting of a settlement replaces the old one; sightings 20+ years old are marked "long ago".
The **Other Races** section of the Races tab shows the races known this way, how many of their
settlements have been seen, the biggest and the latest sighting (every sighting on hover).
Nothing uses this yet: it is the groundwork for war, which will need to know where the neighbours
are and how strong. (Meeting a race, below, is separate: it is about contact, not knowledge.)

## Shortages (`ResourceNeeds`)

Monthly, for ore, wood and rare stones (luxury):

- **Wanted and not had**, in each settlement: what its trades wanted at their last plan beyond
  what they could have (`TradeManager.ShortfallIn`), plus what its stalled building sites still
  owe beyond its store, spread over 6 months.
- **Shortage** = wanted-and-not-had / (wanted-and-not-had + last month's income + 1), moving a
  quarter of the way to this month's figure each month. Shown in the timeline as `woodShort%`,
  `oreShort%`, `gemShort%`.
- **Missing:** a material the race uses with no source at all is fully short at once: ore once it
  knows Mining, Masonry or Copper Working and works no seam; wood with no wood job; rare stones
  once it knows a trade that works them.
- **Wants it** when missing, or 40 %+ short **with its own sources all worked** (fewer than 20 %
  of their jobs empty). Empty mines mean too few hands, not too little land, so no new camp. A
  woodcutting job its settlement closed (it needed no more wood) counts as a source it could open
  again, unless its forest is resting (`Forests`).

## When a race founds a settlement (`WhyFound`)

In order:

1. **No ore, or no wood, at all** and a free source known: at once.
2. Otherwise only 2+ years after the last founding:
   1. **Crowding:** a settlement above 85 % of its capacity for 36 months in a row; after founding it counts afresh.
   2. **Short of something** it wants (above) with a free source known: the shortest first.
   3. **Land:** 85 % of the open food jobs are taken (or the best free field gives less than half
      what a field by a new settlement would), and no settlement is clearing forest for fields or
      could (`Forests.Clearing`: clearing comes before founding).
3. No site for the reason: the race explores instead (see "Scouts").

Each settlement keeps a note of why it was founded (`FoundingStory`, shown as "Founded" in the
tile inspector and in `SettlementSiteMonitor`): the reason and year, what the race lacked (no ore
or wood at all, how short, how much of its farmland was worked, or which settlement was crowded),
and what the site offered (known sources within 3 tiles, farmland, water, liked terrain, distance
to the nearest settlement).

**Survey before founding** (owner: always, urgent needs too). Once it has a reason and a site,
the race shortlists its best 3 sites (one per place: sites within 4 tiles of a better one are the
same place). If it doesn't know every tile in walking reach of the best one, it sends a **survey
party** of 2 from the nearest settlement (it needs 4 workers; it goes as far as the site whatever
its range) and waits. At the site the party looks over the land in walking reach, then walks home
and files a report ("surveyed the site 7 tiles south of Toramere: good farmland ..."). Within 2
years of a survey's return the race founds at the best site on what it now knows, without another
survey. The founding note ends with what was compared: "Chosen over 2 other sites (7 tiles north
of Toramere; 6 tiles south of Toramere) after a survey in Y54." A lost survey party still counts:
the race founds on what it knew.

One settlement is built at a time. It is built on its site like a building (`FOUNDING.md`):
2,000 builder labour, 100 wood and 300 food, and the builders and the goods all travel there.
New houses go to the settlement with most room (beds against capacity).

## Choosing where to settle

A **site** is an explored land tile (not a peak) that no other race works, at least 4 tiles from
every settlement (any race's) and within reach (`CanSettle`): at most 30 tiles from one of the
race's settlements on the same landmass (across water too once it has Rafts & Canoes), or at most
30 from where its scouts landed on land across the sea (see "Land across the sea"). The first
settlement on a landmass where the race has none is a landing place: beside water (a tile with
water at a side or corner), never inland; the race spreads inland from it later. An island race
looking across the sea scores its landing places -1 a tile beyond the shortest crossing it knows
(instead of beyond 12), so it lands where the sea is narrowest. Its score:

- **Land:** `JobManager.SiteValue`, the fertility for this race of every free tile in walking
  reach (water 0.5 for fishing). A farmland site must be worth 10 flat tiles.
- **Short resources:** 8 x shortage for each free source in reach of a material the race is short
  of (any reason; a farming camp by a forest wins when wood is short).
- **For a resource:** the site must be within 3 tiles of a free source, +10 per source in that range.
- **Water:** +5 for river, lake or coast within 1 tile.
- **Preference:** + the race's liking for the centre tile / 5.
- **Distance:** -1 per tile beyond 12 from the nearest settlement (20 with Roads).
- **Across the sea from a full island:** a race that started on an island (a landmass of 2,000
  tiles or fewer) gives a site on another landmass +10 instead of the distance penalty once its
  farmland is full (`LandFullShare`) or it has no wood or ore at all.

### Terrain and farming (`Terrain.cs`)

A food tile gives its harvest times its fertility; fish and herds are unchanged (herds already
depend on terrain).

| Terrain | Lowland, Land | Hill, lowland swamp | Highland | Dry land | Swamp | Sand | Mountain | Peak, Snow |
|---|---|---|---|---|---|---|---|---|
| Fertility | 1 | 0.7 | 0.55 | 0.5 | 0.4 | 0.35 | 0.25 | 0.1 |

River land +0.15. A race farms its own land: its liking for a terrain (`RacePreference`) lifts
that terrain to at least 1 (liking 20+), 0.85 (10+) or 0.6 (5+). Mountain folk farm mountains as
well as plains, desert races dry land and sand, swamp races both swamps.

**Snow** (only round the peaks of Mountain-biome territories) is mountain everywhere else: slow and
dangerous to cross (x3), high ground, a place to get lost without Trails, no pasture. Mountain folk
like it as much as mountains (20, so they farm it at 1), highland folk as little as peaks (5).

**Snow cover** (map version 4) lies on land, hills and highland round those peaks; the ground keeps
its type. It gives half the food the bare ground would (`Terrain.SnowCoverFertility`), and is x1.5
slower and more dangerous to cross, never worse than a mountain (`ExpeditionManager.SnowCoverHardship`).
The tile inspector says "(under snow)"; the map draws the snow layer over it.

### Families leaving a famine

A settlement hungry in each of two years running loses a quarter of its households, each further such year too, to the
race's best fed other settlement (`Shocks.Famine`, `Migration`; decision 165).

## Capacity and names

A settlement supports the **smallest** of three numbers of people, measured monthly (`Settlements.Measure`), never less than 30:

- **Food:** what its workers bring in a day (before season, harvest and crowding), and what caravans brought, both averaged
  over 12 months, over the food a person eats.
- **Water:** 60, plus 120 a well, plus 200 beside a river, lake or coast. Where water binds, more wells are dug.
- **Fuel:** what the standing forests on the land it works regrow in a year, at 1 wood a person a year.

The tile inspector shows the three and which limits the place. The name is only a label:

| Name | People | And |
|---|---|---|
| Camp | under 30 | |
| Village | 30 | |
| Town | 120 | a marketplace or trading post |
| City | 500 | also walls, a palisade or a castle |
| Great City | 2,000 | also a harbour, or roads leaving in 3 or more directions |

The homeless count in the settlement they last lived in.

**Over capacity** (`over` = people / capacity), from 1 upwards:

| Drawback | 1.5x | 2x | 3x |
|---|---|---|---|
| Food from the settlement's workers | -10 % | -25 % | -50 % (at most -80 %) |
| Births | -10 % | -25 % | -50 % (at most -90 %) |
| Accidents | x1.25 | x1.5 | x2.5 |
| Illness (see `DISEASE.md`) | x1.5 | x2 | x3 (cap) |

## On screen

Settlements on the map by tier (camp, village, palisaded town, walled city, great city with
towers; the capital traced in gold; clicking the tile names it). Once a race knows Trails & Paths
each settlement gets a dirt road to the nearest of its settlements already on the road
(`Races/Settlements/Roads.cs`, tests `RoadTests`): the easiest way over land, round water and peaks,
along existing road where it can, over rivers only when it must. One with no way over land to
its nearest three stays off the road. The map draws roads as brown tracks, with a bridge where
one crosses a river (`MAP_ART_PLAN.md`). A **Settlements** section in the Races tab (counts by tier, capital,
most crowded, newest and why, food lost to crowding, scouts, expeditions, known land, latest
news). Timeline rows `villages+ towns+ cities over% foodCrowd% known scouts expeds lost` and
the shortages; events for founding (and why), rising, shrinking, finds and lost parties.

## Results

**Seeds 1-3, 150 years** (2026-10-10, with terrain and shortages; `diagnostics/needs-timeline-seed*-150y.txt`):
98 foundings, 82 for farmland, 10 for ore, 5 for wood, 1 for rare stones. Where races have a
choice they settle flat land (seed 3's Land race: 81 % flat in reach vs 48 % of its explored land;
before terrain counted, the land around settlements matched the explored land). People against the
runs before terrain: seed 1 6.4k -> 5.1k, seed 2 19.5k -> 16.7k, seed 3 10.6k -> 9.2k; hunger
deaths 93 -> 103 in all. Dalia (seed 1, a Lowland race on 34 % hills) is the hungriest: 46 deaths.

**Seed 1, 300 years** (2026-10-07, before terrain and shortages): Pellanor 17.8k people in 73
settlements (14 cities), found ore in Y71, 41 years after it spawned; races first met Y160-171
(Y40-60 with the old random roll).

## Open questions

- **Stuck races:** Elsie, Elara and Serendia (seeds 1-3) stay at one settlement, short of wood
  and ore all game: they never find a site they can reach.
- **Hills at 0.7:** too harsh? Dalia goes hungry on a hilly home.
- **How strongly flat land should weigh** in the choice.
- **Starting spots:** Mountain-liking races start on plains in the test world (the spawn finder
  falls back when there are no mountains).
- **How fast a land-hungry race should spread** (asked 2026-10-07): founding whenever the land
  fills gives many settlements and little hunger; waiting 10 years between foundings gave 20
  settlements, 4.3k people and 626 hunger deaths (seed 1, 300 years).
