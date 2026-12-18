# Founding a settlement

**Stage:** `settler-founding` (2026-10-11, on `island-settling`). **Code:** `Races/Settlements/Founding.cs`,
`BuildingManager` (`ConstructNewTown`, `CompleteTownConstruction`, `AbandonTownConstruction`).
**Tests:** `Tests/FoundingTests.cs`. When and where a race founds a settlement:
`EXPLORATION_AND_SETTLEMENTS.md`.

**Since package S5** (`docs/DECISIONS.md` 214-223): the purse comes from the capital of the day (`race.Capital`), sites under way
are `BuildingManager.Foundings`, a race under 40 people founds nothing, and there are two more purposes: a trading post on a
river or shore, and a clan splitting off a big settlement. A finished settlement can later decline and be abandoned
(`Races/Settlements/LifeCycle.cs`).

## Owner's brief

A new settlement needs builders and resources, and they all have to travel to the site, for every
settlement, not only across the sea. The goods don't have to come in one trip: the site is treated
like a building, resources are added as they arrive, and it can be built before they have all
arrived.

Before this, founding cost 2,000 labour done by builders anywhere (nobody went to the site) and up
to 100 wood taken from the capital, which vanished; the new settlement started with an empty store.

## How it works

- **The site** (`TownConstruction`) costs **2,000 labour and 100 wood**. Like a building, it uses its
  wood in step with the work (reaching half the labour has used half) from what has been carried
  there, and waits when it runs out. It also has a **larder**: the food its builders live on.
- **Builders travel there and stay.** The site has 10 builder jobs (priority 40, above most work).
  Each day the race fills the empty ones: idle people first, then workers off work other than
  farming, fishing and herding, from the settlements nearest the site first. A builder sets out
  from their own settlement when they take the job (`TRAVEL.md`, "Going places"), with food for
  the road and 30 days' more for the larder, and works only once there. They live at the site,
  eating a day's food a day from its larder; builders with nothing to eat don't work. When the
  settlement is finished (or the site given up, or the job goes to someone else) they walk home.
- **Porters carry the goods** (`SupplyRun`). Each day, while the site still needs wood beyond what it
  has, has used and has on the way, or its larder holds less than 60 days for its builders, and
  fewer than 2 loads are on the road to it, porters set out from the nearest settlement (by travel
  time) that can spare some and has someone to send: up to a quarter of its wood or food on one
  trip, as much as 1-4 porters carry (20 each on foot, x2 with Animal Husbandry's pack animals, x2
  again with The Wheel's carts; by boat at least 50), wood first. They take their own food for the
  road there and back, are taken off their work (idle people of that settlement first) for the
  trip, and unload at the site on arrival. Loads still on the road when the settlement is finished
  go into its store; if the site was given up, back home.
- **Felling on site.** Builders on site with no wood to build with, and forest within 2 tiles, fell
  3 wood each a day instead of building.
- **Finished:** what is left at the site (mostly food) is the new settlement's first store; the
  capital hands it a purse as before. Households then walk there for work with their share of food
  (`SETTLEMENT_STORES.md`, `TRAVEL.md`).
- **Given up:** a site with no work done for 5 years is abandoned (logged), so the race can choose
  another.
- **On screen:** Races tab, Settlements, **Founding**: "Yarhill: 40% built, wood 40/100, food for 25
  days; 3 builders there, 2 on the way; 1 load on the road". The log: "Founded Yarhill, a camp,
  for farmland, after 47 days of building (3 loads carried there)". Timeline: `scouts` counts
  scouts only; `porters` counts porters away; `onRoad` and `awayStay` count people on the road and
  staying away from home.

## Not changed (yet)

- Porters and people on the road are not in danger and don't get lost (scouts are and do).
- Builders for a building in another settlement are whoever takes the job, from any settlement
  (they walk there); local builders aren't preferred.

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

**With everyone travelling** (builders living at the site on its larder, movers, builders to other
settlements, scouts' food leaving the store), against founding by transport alone:

- Bundled world, seed 1: people Y50 147 -> 188, Y100 1,322 -> 1,545, Y149 8,097 -> 10,785; 30
  foundings, 42 days median, 174 at most.
- Aethelgard seeds 1-5, Y150: settlements 415 -> 415, people 124,082 -> 128,820 (+4 %), off their
  home island 17 -> 31, foundings given up 4 -> 0 (seeds: 88 -> 101, 73 -> 61, 64 -> 57, 86 -> 91,
  104 -> 105 settlements). Within single-run noise; 12 seeds not run.
