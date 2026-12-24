# Work: food jobs, trades and goods

Before this, every job was tied to a map tile (farm, hunt, cut wood, mine), so once a race's
land was fully worked everyone else stood idle, and wood and ore piled up into the millions
with nothing to use them. Now:

- **Food jobs follow the map.** Water tiles are fished, not farmed (anyone can gather along the
  shore; Fishing, Rafts & Canoes, Sailing and Navigation open more boats). Fields beside a river
  or the sea add a little fishing. Herds graze pasture once Animal Husbandry is known (rough land
  carries more), and bring in wool and hides as well as food. See `JobManager.WaterFishSlots`,
  `ShoreFishSlots`, `HerdSlots`.
- **Trades work in buildings** (since stage `buildings`, see `BUILDINGS.md`): a trade has only as
  many jobs as its workplaces hold, and more are built when it wants more workers.
- **Trades** turn materials into **goods** (crafts) or serve the people (services). Data:
  `Races/Work/trades.json`; code: `Races/Work/TradeManager.cs`, `TradeCatalogue.cs`.

## How many work in each trade (the realistic caps)

First of all, the surplus (package S2, decision 195, untested): crafts and services in a settlement, the guard included, get
no more jobs than its surplus food feeds, less the builders living there (`sim/Races/Settlements/Specialists.cs`), highest
priority first. While food brought in is under the need, they go back to food work first (decision 196).

Every month each trade is given a number of jobs (`TradeManager.Plan`), in each settlement on its
own: its people are the users, its store holds the materials and goods, its workshops the room
(see [SETTLEMENT_STORES.md](SETTLEMENT_STORES.md)):

- **Crafts** get as many as both of these allow:
  - *Materials*: last month's income of each input, plus 1/24 of any stockpile
    (`MonthlySupply`). Wood and ore first keep back what building sites still owe plus two
    houses' worth, and leave a quarter of their income for building. Food crafts (brewing) only
    use grain beyond a year's store.
  - *Demand*: the goods that wear out each month, plus refilling the shelves (with 25% spare)
    over six months (`WantedPerMonth`), plus what traders can sell to other races (below).
- **Services** get one post per `ratio` people (or towns), as long as their materials last.
  With every service open they employ about 9 % of the population.
- A trade grows by at most half (+2) a month and shrinks by a quarter (at least 1)
  (`StepTowards`), so booms and busts play out over months.

So a race that starts smelting with a big pile of ore gets a **rush of smiths** (empty shelves
and a big pile); as the shelves fill and the pile is used up, the trade **shrinks to what the
mines keep busy**, sometimes one or two smiths. A race with plenty of ore coming in keeps many.
When metal runs out, metal tools wear out, stone tools are wanted again and the toolmakers come
back. Higher-priority trades get first call on shared materials.

Daily, each worker in a trade works if their materials are in store (`TradeManager.Day`).
Hunters bring in a hide a day; a herder with a full pasture three fleeces and 0.6 of a hide (still from nothing in the
world ledger: phase 4 of `RESOURCES_PLAN.md` takes them from the animals).

## What goods and services do

A good gives its effects in proportion to the share of its users who have one; a service in
proportion to the share of its posts filled. They add to the race's technology modifiers
(`TechnologyManager.Modifier` = known technologies + `TradeManager.Modifier`), so they speed
gathering, cut disease and spoilage, raise research and so on. A good can be **replaced by** a
better one: workers with metal tools no longer need stone ones.

Trades also teach technologies: each has an activity (smiths count as mining, scribes as living
together, potters and granary keepers as food, and so on). A trade worker's day counts 10 times a
labourer's (`TechnologyManager.SpecialistFactor`), and only at the eras of the trade's technologies
and titles (see "Practice" in `TECHNOLOGY.md`). Merchants and carters also count as exploring.

Miners: while a race has ore jobs open, about 2 % of its workers (at least 1) mine even when nothing
needs ore yet (`JobManager.KeepMiners`, monthly after `BalanceFoodWorkers`), taken from the idle
or from work that isn't food. Without them nobody mined until smiths existed, and smiths need
Copper Working, which needs mining.

## Trade between races

With Barter a race's **merchants** sell spare goods to races it has met that can't make enough
for themselves (`SellToContacts`), settlement to settlement, the nearest short settlement first.
Nothing is paid yet (stage 2, `WEALTH.md`). Reach is 30% of the buyers' shortfall with Barter, 60% with
Currency, 100% with Trade Routes, times the share of merchant posts filled. What a race's traders
can sell counts as demand for its crafters, so an ore-rich race keeps hundreds of smiths making
tools for an ore-poor neighbour. Bulky or perishable goods (ale) aren't traded.

## The goods

| Good | Used by | Lasts | Effects (all users served) |
|---|---|---|---|
| Stone tools | 1 per worker | 18 months | +6% allYield (replaced by metal_tools) |
| Metal tools | 1 per worker | 36 months | +12% allYield |
| Weapons | 1 per guard | 60 months | -10% accidents |
| Furniture | 2 per household | 120 months | -5% disease, +3% birthRate |
| Ale | 1 per people | 1 months | +4% birthRate, +1% research (not traded) |
| Jewellery | 0.5 per household | 240 months | +10% diffusion, +2% birthRate |
| Potions | 0.2 per people | 12 months | -20% disease |
| Enchanted tools | 0.25 per worker | 120 months | +5% allYield |
| Clothing | 1 per people | 24 months | -15% disease, +3% winterFood |
| Baskets | 3 per household | 24 months | -10% spoilage, +2% foodYield |
| Pottery | 4 per household | 48 months | -15% spoilage |

## The trades

Crafts: workers = min(materials, demand). Services: posts = basis / ratio. Titles change as
technologies are learned; the last one known applies. Priority decides who gets workers when
nobody is idle (a gatherer's priority is its daily yield, about 1-7).

| Trade | Titles | Needs | Uses per day | Makes / staffing | Effects |
|---|---|---|---|---|---|
| toolmaker | Toolmaker | Stone Tools | - | 0.15 stone tools | see good |
| leatherworker | Leatherworker | Leather Clothing | 1 hides | 0.1 clothing | see good |
| weaver | Weaver | Weaving & Textiles | 1 wool | 0.15 clothing | see good |
| basket_weaver | Basket weaver | Basket Weaving | - | 0.3 baskets | see good |
| potter | Potter | Pottery | 1.5 wood | 0.25 pottery | see good |
| smith | Coppersmith, Bronzesmith (Bronze Working), Blacksmith (Iron Working) | Copper Working | 2 ore, 2 wood | 0.12 metal tools | see good |
| weaponsmith | Weaponsmith, Armourer (Plate Armour) | Bronze Weapons | 3 ore, 1 wood | 0.08 weapons | see good |
| carpenter | Carpenter, Joiner (Guilds) | Carpentry | 3 wood | 0.06 furniture | see good |
| brewer | Brewer, Alewife (Guilds) | Brewing | 3 food | 5 ale | see good |
| jeweller | Beadmaker, Jeweller (Bronze Working), Goldsmith (Guilds) | Crystal Lore | 2 luxury | 0.1 jewellery | see good |
| alchemist | Alchemist | Alchemy | 0.5 luxury, 1 food | 0.5 potions | see good |
| enchanter | Enchanter | Enchanting | 1 luxury, 1 ore | 0.05 enchanted tools | see good |
| healer | Herbalist, Physician (Physicians), Healer (Healing Magic) | Herbal Medicine | - | 1 per 100 people | -30% disease |
| shaman | Shaman, Priest (Priesthood) | Shamanism | - | 1 per 200 people | -5% disease, +2% birthRate |
| storyteller | Storyteller, Elder (Kinship & Clans) | Oral Tradition | - | 1 per 130 people | +4% research |
| smoker | Smoker | Smoking & Drying | 1 wood | 1 per 80 people | -15% spoilage, +5% winterFood |
| guard | Watchman, Warrior (Bow & Arrow), Soldier (Bronze Weapons), Spearman (Iron Weapons), Crossbowman (Crossbows), Man-at-arms (Chivalry) | one of Palisades / Bow & Arrow | - | 1 per 70 people | -15% accidents |
| granary_keeper | Granary keeper | Granaries | - | 1 per 250 people | -15% spoilage |
| official | Retainer, Enforcer (Despotism), Courtier (Monarchy), Magistrate (Republic), Temple official (Theocracy), Steward (Feudalism) | Chiefdom | - | 1 per 330 people | +2% research, -3% accidents |
| scribe | Scribe | Writing | - | 1 per 200 people | +6% research |
| teacher | Teacher, Scholar (Monasteries & Scholars) | Philosophy | - | 1 per 330 people | +6% research |
| judge | Judge | Code of Laws | - | 1 per 400 people | -8% accidents |
| merchant | Trader, Merchant (Currency), Caravan master (Trade Routes) | Barter | - | 1 per 250 people | +15% diffusion |
| carter | Carter, Waggoner (Roads) | The Wheel & Carts | - | 1 per 250 people | +3% allYield |
| miller | Miller | Water & Wind Mills | - | 1 per 170 people | +6% foodYield |
| monk | Monk | Monasteries & Scholars | - | 1 per 250 people | +5% research, -5% disease |
| knight | Knight | Chivalry | 2 food | 1 per 400 people | -5% accidents |
| runecarver | Runecarver | Rune Carving | 0.3 luxury | 1 per 500 people | +3% research |
| wizard | Wizard | Arcane Orders | 1 luxury | 1 per 650 people | +6% research, -5% disease |

## Diagnostics

The timeline (`dotnet test Tests --filter TimelineMonitor`) has rows `idle%`, `farmers`,
`fishers`, `herders`, `hunters`, `gatherers`, `crafts`, `services`, `smiths`, `exports`,
`imports`, `tools%`, `metal%`, `clothes%`, a "first <trade>" event when a trade first gets
workers, and per race a `trades now/peak` and `coverage now` summary. The in-game dashboard has
a "Trades & Goods" section.

## Results (seed 1, 200 years, before the food rework)

These were measured before `docs/FOOD.md`. Since then food workers are 75-100 % of a big race's
workforce, populations are food-limited, and the biggest races are 20-30 % idle after famines
rather than ~50 %. The trade behaviour (booms, busts, exports) is unchanged.

- Mid-sized races have almost no idle workers (Ephoreans 0-5%, ~25% of people in trades).
- Ephoreans (ore-rich) keep ~170-280 smiths exporting tools; Pellanor (no ore at all) has
  every worker on imported metal tools.
- Dalia's smiths boomed to ~90, then went to zero as its ore and then its wood ran out
  (deforestation: smoking, smithing and carpentry all burn wood).
- The two islet races (Elizabeth, Elsie spawn on one land tile in the sea) now live by fishing,
  at 60-210 people; before, they farmed the ocean.
- **Still idle: the two biggest races** (Pellanor, Dalia: 25-29k people, ~50% idle). They have
  outgrown their land: nothing in the simulation stops growth but food, children rarely die and
  disease is gone. That is the disease/population stage, not something more trades can fix.
