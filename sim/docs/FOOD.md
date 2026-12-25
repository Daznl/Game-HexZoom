# Food, famine and growth

The owner's aim: a race lives on what it grows each year, not on an endless stockpile; only
technology (and new land) lets it grow more; and a drought can turn into a famine because the
population eats nearly everything it produces. Code: `Races/RaceResourceManager/ResourceManager.cs`
(storage, spoilage, harvests, births per food), `JobManager` (births per work, farm workers).

Each settlement keeps its own food and is fed from it (`Town.Store`, `TownFood`; see
[SETTLEMENT_STORES.md](SETTLEMENT_STORES.md)): everything below is worked out settlement by
settlement, except the season and the ordinary weather, which are the race's.

## Food doesn't keep forever

- Stored food rots 2 % a month. Pottery, smoking, granaries and their trades slow that, but by at
  most 75 % (`MinSpoilageMultiplier`): food always rots a little.
- A settlement can only store so much (`StorageCapacity`): a winter's worth (0.25 years of need) to begin
  with, plus the `storage` effect of Basket Weaving (+0.05), Smoking & Drying (+0.1), Pottery (+0.1)
  and Granaries (+0.2), so about 0.7 years at best. Food beyond that rots at half a month
  (`OverflowSpoilage`). A new village always keeps at least 5000 (`MinStorage`), its founding store.
- A race's first band arrives with a season's food (10 people x 90 days = 900), gathered from the
  land round where it settles (`ResourceManager.StartingFoodDays`; booked in the world ledger,
  `RESOURCES_PLAN.md`). It was 20,000 from nothing, five years' food.

## Land gives diminishing returns

**Fields** (package S2, decisions 193-194): a first field two steps from the settlement feeds 1.3 people
(`JobManager.FirstFieldFeeds`), more nearer in, and `foodYield` raises it in full: agriculture 1.5, plough 1.8, iron working
1.9, crop rotation 2.2. Untested; the figures below about what a farmer feeds are from before it.

Technology and goods bonuses on herd, game and fish jobs follow `bonus / (1 + bonus)` (`ResourceManager.FoodBonus`):
+25 % counts as +20 %, +100 % as +50 %, a Feudal race's +240 % as about +70 %. Before this a late
farmer fed 10 people and only a third of workers produced food; now one feeds two or three, and
75-100 % of workers in a race that has filled its land produce food, as in a pre-industrial society.
Other work (wood, ore) keeps the full bonus.

## Births follow food and work

- **Food outlook** (last 12 months' production against need, plus up to 0.125 for food in store):
  births are almost nil at 10 % spare and normal at 35 % (`BirthModifierFor`). So a race grows until
  it eats nearly all it grows. A settlement whose outlook falls under 1.25 sends households to a
  sister settlement whose land feeds it well (`Settlements.Migrate`).
- **Work**: births are unchanged up to 10 % of workers idle, then fall to almost none at 55 %
  (`JobManager.BirthModifierForIdle`). Couples with no living to make wait. Shown as `workBirth%` on
  the timeline and "Birth (work)" on the dashboard.

## Droughts, blights and floods

Since package L6 these fall on places, not on whole races (`Races/Settlements/Shocks.cs`; decisions 159-168).
- **Drought**: a region 8 steps round, more often where the land is dry, 1-3 years, fields give 35-60% less.
- **Blight**: one crop within 6 steps for 1-2 years, half the harvest (a quarter less with crop rotation).
- **Flood**: fields on a river, in spring, lose 1-2 slots for 6 months.

Technologies that make poor harvests rarer lower a drought's chance and its loss. A drought hits fields fully and herds by
half; fish and game not at all. Each race also has its ordinary weather, 0.8-1.2 a year. Two hungry years running send a
quarter of a settlement's households to a better fed one.

## Who farms

Each month, in each settlement, enough of its people are put on its fields to bring in 1.25x its
need (1.6x while its store is under half full). With food more than 15 % over that target, the least productive food workers move to open
work that isn't food (healers, crafts, builders), only as many as there is work for. When food is
short, workers are taken from the least important work first (a woodcutter before a healer).

**Hunting is food** (`resources`, 2026-10-12): hunting jobs are filled with the fields, fishing and
herds, best yield first; the monthly reshuffle never moves a food worker (hunters included); and
game follows the food priority in every food state. Woodland has no fields, only one foraging job
a tile (a fifth of a first field), until it is cleared (`RESOURCES_PLAN.md`, phase 2).

**Built land** (2026-12-17; `BUILDINGS.md`, "Land"): fields, herds, foraging and hunting now work only built slots, grown at a
limited pace; a settlement with under a quarter of its store's room forages and hunts without camps and takes food that isn't a
crop first.

**Tired soil** (2026-12-17; `BUILDINGS.md`, "Land"): a field's yield follows its tile's soil, and fields rest (long fallow, then
rotation). A resting field gives nothing, even to a hungry settlement.

## What it looks like (seed 1, 300 years)

Small races level off at what their land feeds (the islet races at 105-120). Big races fill their
land, then live close to the edge: Pellanor fell 31 % (Y239-261, 5,947 hunger deaths), Dalia 33 %
in five years (Y250-255, 6,690), with smaller famines after. Populations still reach 10-21k
(Ephoreans was still growing at 15k), so 300 years take ~10 minutes; with children rarely dying
and no disease, growth is only checked by food and work. That is the next stage (disease). Eras:
Feudal 90-165 years after spawning (still fast for the big races; `TechnologyTree.EraCost`).

**Herds** are animals (`BUILDINGS.md`, "Land"): a herder brings in by the beasts on their pasture, and butchered surplus goes to the
store. The ledger no longer books herd food from nothing.

**Variety** (`Diet`, decisions 274-275): with the store at least half full, people want crops, fruit, fish and meat, each at least 15 % of
what they eat. A missed kind is worth up to twice its amount when work and land are chosen, its land (orchards too) comes first, and a varied table is a little healthier.
Short of food, only the amount counts.
