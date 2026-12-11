# Food by hand and by tool: plan

**Status:** proposed (2026-10-12, branch `slower-growth`), waiting on the owner's go-ahead.

## What the owner asked for

> There are too many people too early in the game. We should have half as many by the year 150.
> Each person eats 1 food, and people gather food at a realistic rate relative to that. A berry
> picker without a basket holds a few handfuls; with a basket that grows 50 fold. A hunter might
> feed 20 people on a good day and 2 on a bad one. Farming brings in nothing for a very long time
> and then, all at once, enough for 200 people for many days. A farmer without the right
> equipment collects little; with a plough and a cart, much more. Consider each food source and
> how research changes it. Use this as the basis of everything.

**Target:** about half today's people at Y150 (seeds 1-3 now: 11,095 / 12,181 / 5,869, so about
5,500 / 6,000 / 3,000), with wood and ore brought in at about today's rate.

## Today, and why it grows too fast

One food is one person's day (`FoodConsumption = 1`; a year is 360 days). Today:

- **Fields from day one.** Every land tile has fields with no technology. A first farmer near home
  brings in about 3.5 food a day, every day of the year, scaled by season (spring 1.0, summer 1.3,
  autumn 1.6, winter 0.2), so a band of ten is well fed from the start.
- **Food is a daily trickle.** Fields pay out daily, so no settlement ever has to carry a harvest
  through the year.
- **Technology adds percentages.** Agriculture +25 %, Plough +20 %, and so on, squeezed by
  `FoodBonus` (diminishing returns). Owning baskets, tools or a plough changes little.
- **Hunting and foraging are just weaker fields.** A hunter brings in the same small amount
  every day.

So races grow about 3.8 % a year from Y50 to Y150, doubling every 18 years, and food never holds
them back early on. Halving the birth chance barely helped (3.5 %): women still reached their
4-7 children, only a little later. The binding limit is food, so food is where the fix belongs.

## The idea

Every food source gets a **realistic daily rate by hand**, a **season** and a **ladder of tools**,
each from a technology (and, where it is a thing people carry, from the goods that make it). The
land still limits what can be taken (game, fish and woodland stock; field size). Farming becomes
what it was: months of work and then a harvest, which has to be stored to last the year.

Early races then live as hunter-gatherers, as people did: a band feeds itself with little spare,
grows slowly, and grows faster as each tool arrives. Agriculture is the big step, the plough the
next. That is what should halve the people at Y150, not a dial on births.

## The food sources

Rates are food per worker per day, **before** the walk to the tile (the walk still costs stamina,
as now), skill (Novice 0.8 to Master 1.3) and the land's limits.

### Foraging: berries, nuts, roots, greens

Woodland and wild land, one forager per tile (as now), more on woodland.

| Season | Spring | Summer | Autumn | Winter |
|---|---|---|---|---|
| Share of the rate | 0.6 (greens, shoots) | 1.2 (berries) | 1.5 (nuts, roots) | 0.1 (roots dug from frozen ground) |

| Tool (technology) | Rate | Why |
|---|---|---|
| Hands | **1.0** | Two handfuls held to the chest; most of the day is walking back to empty them |
| + Foraging Lore | x1.25 | Knows which plants feed and which poison, so wastes no trips |
| + Digging stick (Stone Tools) | x1.2 | Roots and tubers, the winter food, can be dug |
| + **Baskets** (Basket Weaving, and baskets in store) | **x4** | A basket holds about 50 handfuls, so the picker stops walking back and picks all day. Picking speed and the bushes now set the limit, not what she can hold: 50 times the load, about 4 times the day's take |
| + Seed Gathering | x1.2 | Wild grain and seeds, which keep |

Hands: about 0.85 a day over the year. With every tool: 7.2, so 8.6 in summer, 10.8 in autumn,
0.7 in winter. **Limit:** each woodland tile gives at most about 1,500 food a year (about 4 a day),
regrowing each spring, so a well-equipped forager strips her tile by late summer and the band
must range further.

### Hunting

Game tiles (as now; the stock of game regrows, `Land`). A hunt is a gamble: most days nothing,
some days a deer.

| Tool (technology) | Chance of a kill a day | Kill feeds | Average a day |
|---|---|---|---|
| Clubs, thrown stones (start) | 10 % | 2-20 | **1.1** |
| + Spear Hunting | 20 % | 2-20 | **2.2** |
| + Tracking | 26 % | 2-20 | 2.9 |
| + Dogs (Animal Taming) | 31 % | 2-20 | 3.4 |
| + Bow and Arrow | 40 % | 2-20 | 4.4 |
| + Horses (Horseback Riding), bronze, iron, crossbow | up to 50 % | 4-24 | up to 7 |

A kill feeds 2 (a hare) to 20 (a deer), as the owner put it, and most days bring nothing; the
average is what the table shows. Autumn is best (game fat for winter, x1.2), spring leanest (x0.8).
**Fresh meat rots:** a kill bigger than the settlement eats in three days loses half the excess
unless it knows Smoking & Drying. Game taken comes off the tile's stock, so a valley is hunted
out and the hunters walk further.

### Fishing

Water, river and coast tiles (as now).

| Tool (technology) | Rate | Why |
|---|---|---|
| Hands: shellfish, wading | **1.5** | Mussels and crabs off the rocks |
| + Fishing: hooks, fish spears, weirs | x2 | |
| + Nets (Weaving) | x2 | |
| + Rafts & Canoes, Sailing, Navigation | (more slots further out, as now) | |

Winter x0.5, the rest of the year x1. Fish come off the water's stock (as now).

### Farming

**No fields before Agriculture.** Until then land is foraged and hunted. With Agriculture each
land tile has fields (fertility as now, a few farmers a tile as now).

A farmer works the field all spring and summer and brings in **nothing** until the harvest.
Each day of work adds to the crop standing on the tile; in the first month of autumn the whole
crop comes in at once (times the year's harvest: 0.8-1.2, poor years, droughts, blights, as now).
In autumn and winter the farmers are free for other work: hunting, wood, building.

What one farmer brings in a year, after keeping seed back:

| Tool (technology) | Food a year | People it feeds | Why |
|---|---|---|---|
| Digging stick (Agriculture) | **550** | 1.5 | Half a hectare scratched by hand |
| + Hoe (Stone Tools) | x1.3 | 2 | |
| + Metal hoe and sickle (metal tools in store) | x1.4 | 2.8 | Faster to work, faster to reap before the rain |
| + Irrigation | x1.3 | 3.6 | And fewer poor harvests (as now) |
| + **Plough and ox** (Plough) | **x2** | 7 | One family works four times the ground; the ox eats some |
| + **Cart** (The Wheel) | brings far fields in | | Without one the harvest is carried home on backs (walkHome, as now) |
| + Crop Rotation | x1.25 | 9 | |
| + Mills | x1.1 | 10 | Less lost in hand-grinding |

**What a harvest looks like:** a village of 60 farmers with hoes harvests about 43,000 food in one
autumn month: enough for 200 people for 7 months, or 120 people for the year. The rest of the
year it lives off the store.

**Storage has to hold the harvest.** Today a settlement keeps a quarter of a year's food and what
is over that rots at half a month, which would throw most of a harvest away. With Agriculture
comes the storage pit (+0.5 years); Pottery +0.1, Granaries +0.4 as now. Grain still rots 2 % a
month (less with pots, granaries and their keepers). A bad harvest with an empty store is a
famine, as it should be.

### Herds

With Animal Husbandry (as now). Milk and cheese in spring and summer, slaughter in autumn of what
won't be fed through winter: about **3 food a herder a day**, half in winter, a little more with
Selective Breeding. (Herds as real animals that breed and are eaten is phase 4 of
`RESOURCES_PLAN.md`; not this stage.)

## How it plays out

Worked by hand from the rates above (to be checked against the simulation in phase 4). A band of
10 has about 6 workers; everyone eats 1 a day, 3,600 a year.

| When | Food sources | Food a worker a day (year round) | Spare | What happens |
|---|---|---|---|---|
| **Founding** (no tools) | 3 foragers 0.85, 3 hunters 1.1 | ~1.0 x 6 = 5.9 | short: 10 need 10 | Lives on the season's food it carried and on spring and autumn plenty, hungry each late winter. Hardly grows |
| **Spear Hunting, Foraging Lore** (Y10-30) | 3 x 1.05, 3 x 2.2 | ~1.6 x 6 = 9.8 | none | Holds steady at a band of 10-20 |
| **Baskets, Tracking, Smoking & Drying** (Y20-50) | foragers ~4 a day (the tile's limit), hunters 2.9; dried meat for winter | ~3.5 | plenty | Grows fast until the woodland and game near home are taken, then splits into camps further out. The land, not the tools, now holds it back |
| **Agriculture** (Y60-120, needs 30 people) | fields 550-700 a farmer a year, paid in autumn | farmers ~2, with foraging and hunting between | 20-40 % | The same land feeds several times as many people, but only once a year: growth slows in the first farming years (early farmers ate worse than foragers), then picks up as hoes, metal and irrigation arrive |
| **Plough, Wheel, Crop Rotation** (Y120+) | 2,600-3,600 a farmer a year | 7-10 | lots | Most people no longer farm: workshops, builders, soldiers. Towns grow fast |

So the early years are slow and tool-driven, and the big growth starts with farming and the
plough, not at Y40.

## Wood and ore at today's rate

With half the people there are fewer woodcutters and miners. Wood and ore per worker go up by
about the drop in population (1.5-2x, measured in phase 4) so that wood and ore brought in a
year stay at today's level. Food is not given this boost: it follows the people who eat it (every
food eaten is booked in the world ledger, `RESOURCES_PLAN.md`).

## What changes in the code

- `Races/Work/food.json` (new): each food source's base rate, seasons, and its tool ladder
  (technology, goods needed, multiplier). Read like `trades.json`.
- `JobManager` (`FoodSlots`, `ForageSlots`, fish and herd slots): slot yields become the share of
  the tile's land a worker works; the rate comes from `food.json`. No `food` fields before
  Agriculture.
- `ResourceManager.Day`: hunting rolls a kill each day; farming adds to the crop on the tile;
  `SeasonFoodMultiplier` replaced by each source's seasons.
- `ResourceManager`: the harvest month brings each field's crop in; `FoodBonus` and food's
  `foodYield`/`huntYield`/`fishYield` percentages replaced by the tool ladders.
- `technologies.json`: food technologies name their tool instead of a percentage (the tech cards
  then say "Baskets: foragers bring in 4x").
- Storage: the pit with Agriculture.
- The world ledger books the harvest as grown on the fields, game and fish as now.
- `FoodMonitor` (new diagnostic): food a worker a day by source, season and tool, people by year.

## Phases

1. **Food sources and tools** for foraging, hunting (daily kills), fishing and herds, from
   `food.json`; `FoodMonitor`. Fields still as now.
2. **Farming by harvest:** no fields before Agriculture, crops standing on the tile, harvest in
   autumn, storage pits, farmers free for other work in autumn and winter.
3. **Technology cards and docs:** tools named on the cards, `FOOD.md` rewritten.
4. **Calibrate:** seeds 1-5 to Y150 against today: people about half, wood and ore about the
   same; famines and hunger looked at; the rates above adjusted where the simulation disagrees.
