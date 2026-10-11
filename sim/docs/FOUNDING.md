# Founding a settlement

**Stage:** `settler-founding` (2026-10-11, on `island-settling`). **Code:** `Races/Settlements/Founding.cs`,
`BuildingManager` (`ConstructNewTown`, `CompleteTownConstruction`, `AbandonTownConstruction`).
**Tests:** `Tests/FoundingTests.cs`. When and where a race founds a settlement:
`EXPLORATION_AND_SETTLEMENTS.md`.

## Owner's brief

A new settlement needs builders and resources, and they all have to travel to the site, for every
settlement, not only across the sea. The goods don't have to come in one trip: the site is treated
like a building, resources are added as they arrive, and it can be built before they have all
arrived.

Before this, founding cost 2,000 labour done by builders anywhere (nobody went to the site) and up
to 100 wood taken from the capital, which vanished; the new settlement started with an empty store.

## How it works

- **The site** (`TownConstruction`) costs **2,000 labour, 100 wood and 300 food** (the builders'
  rations: a day's food for each builder-day, at 7 labour a day). Like a building, it uses its
  materials in step with the work (reaching half the labour has used half of each) from what has
  been carried there, and waits when it runs out.
- **Builders travel.** The site has 10 builder jobs (priority 40, above most work). Each day the
  race fills the empty ones: idle people first, then workers off work other than farming, fishing
  and herding, from the settlements nearest the site first. A builder sets out from their own
  settlement when they take the job and works only once there: one day a tile at the race's walking
  pace (slower over rough ground: x1.5 forest, x2 hills and swamp, x3 mountains), boats at 0.3 days
  a tile over water (twice the walk round without boats). Someone who leaves the job and comes back
  walks again.
- **Porters carry the goods** (`SupplyRun`). Each day, while the site still needs wood or food beyond
  what it has, has used and has on the way, and fewer than 2 loads are on the road to it, porters
  set out from the settlement nearest by travel time that can spare some: up to a quarter of its
  wood or food on one trip, as much as 1-4 porters carry (20 each on foot, x2 with Animal
  Husbandry's pack animals, x2 again with The Wheel's carts; by boat at least 50), wood first. They
  are taken off their work (idle people of that settlement first) for the trip there and back, and
  unload at the site on arrival. Loads still on the road when the settlement is finished go into its
  store; if the site was given up, back home.
- **Felling on site.** Builders on site with no wood to build with, and forest within 2 tiles, fell
  3 wood each a day instead of building.
- **Finished:** what is left at the site (mostly food) is the new settlement's first store; the
  capital hands it a purse as before. Households then move there for work, carrying food
  (`SETTLEMENT_STORES.md`).
- **Given up:** a site with no work done for 5 years is abandoned (logged), so the race can choose
  another.
- **On screen:** Races tab, Settlements, **Founding**: "Yarhill: 40% built, wood 40/100, food
  120/300; 3 builders there, 2 on the way; 1 load on the road". Timeline: `scouts` now counts scouts
  only; `porters` counts porters away.

## Not changed (yet)

- Households moving to another settlement still arrive the same month, however far and across the
  sea included.
- Builders working on buildings in the race's other settlements still don't travel there.
- Porters on the road are not in danger and don't get lost (scouts are and do).
- Builders away still eat from their home settlement's store in the food model; the 300 food
  is what the site uses up on top of that.

## Results

**Founding times** (bundled world, seed 1, Y150, from the "Founded ..." log lines): 27 foundings,
47 days median, 51 mean, 123 at most, 3.3 loads carried each; none given up. A first version left
the builder jobs to whoever was idle: one site (Elizabeth's Yarhill) had its goods within weeks but
no builders for two years (1,000 days). Hence the recruiting and priority 40.

**Aethelgard, seeds 1-5, Y150** (`IslandMonitor`), against `island-settling`:

| Seed | Settlements | People | Off their home island |
|---|---|---|---|
| 1 | 88 -> 88 | 25,139 -> 27,664 | 0 -> 4 |
| 2 | 67 -> 73 | 20,803 -> 20,944 | 5 -> 2 |
| 3 | 66 -> 64 | 19,271 -> 16,937 | 3 -> 0 |
| 4 | 98 -> 86 | 29,420 -> 24,716 | 7 -> 7 |
| 5 | 109 -> 104 | 40,003 -> 33,821 | 18 -> 4 |
| All | 428 -> 415 (-3 %) | 134,636 -> 124,082 (-8 %) | 33 -> 17 |

Single runs swing 20-40 %, and every roll after the first founding differs. Seed 5's drop is mostly
Brinley, an island race that died out (it appeared in Y48 with 10 people, never passed 18 and never
started a founding: not caused by this change); Jarnara and Iridessa learned Sailing 8-17 years
later than before and had less time to cross. No island race gave up a founding; two small mainland
races (576 and 194 people) gave up 2 each, likely too few people off the farms to build. Not done:
12 seeds.
