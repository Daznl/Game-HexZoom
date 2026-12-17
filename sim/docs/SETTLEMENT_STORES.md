# Settlement stores

Each settlement keeps its own store and lives on its own land. Stage `settlement-stores`
(2026-10-10), stage 1 of 2: stage 2 is wealth and a paid market (`WEALTH.md`), which replaces the
free gifts between races and lets settlements buy what their land can't give.

Code: `Settlements/Town.cs` (`Town.Store`), `Settlements/TownFood.cs`, `ResourceManager` (food per
settlement), `JobManager` (work per settlement), `TradeManager` (trades per settlement),
`Settlements.Migrate` and `Travel.Moved` (moving).

## The owner's decisions (2026-10-10)

- **Each settlement keeps its own store**: food, wood, ore, rare stones, hides and wool, and goods.
- **People work only for their own settlement**: its land and its workshops.
- **Stores first, then wealth**, as two stages.
- **In stage 1 a settlement is on its own.** Nothing moves between a race's settlements except
  what movers carry. Settlements without forest or ore stay short until stage 2. The owner
  accepted the cost (smaller races, fewer technologies, below) rather than sharing materials for
  now.
- **Stage 2:** settlements of the same race buy and sell with wealth. They can always trade with
  each other; distance cuts how much gets through, and Roads and merchants raise it.

## How it works

**Store.** `Town.Store` holds food, wood, ore and rare stones and what the settlement's workers
bring in today. The race's figures on the screens and the timeline are totals
(`ResourceManager.Totals`). The starting 20,000 food is the first settlement's.

**Land and work.** Each worked tile belongs to its nearest settlement (the older one on a tie) and
moves to a new settlement founded closer to it. Every job has a settlement (`Job.Town`): a
gathering job its tile's, a trade the settlement whose workshops it works in, a scout the one it
set out from. People take only jobs of the settlement they live in, and leave them when they move.
**Builders are the exception**: they build in any of the race's settlements (a new camp has nobody
to raise its first houses), and the materials come from the site's own settlement. Farmers,
miners kept at work and idle hands are balanced settlement by settlement.

**Food.** Each settlement's workers fill its store; its people eat from it (`TownFood`): rations,
hunger and hunger deaths, spoilage, storage (each settlement at least 5,000), the food outlook and
the births it allows, accidents by how well fed it is, and illness made worse by hunger. The
season and the ordinary weather are the race's (droughts fall on regions). Overcrowding cuts food only in the
crowded settlement.

**Where people live.** A homeless household stays with the settlement it last lived in (the
first homeless, before any houses, are the capital's). The homeless take free houses only in their
own settlement, and houses are started where they are. Couples who want a home of their own still
go to the settlement with most room.

**Moving (monthly, `Settlements.Migrate`).** Households move to the sister settlement with the
most work going spare (its open jobs beyond its own idle people) when
- they have no work and their settlement has none for them: idle people beyond 5 % of its workers
  (at least 2), the most idle households first;
- or their settlement's land barely feeds it (food outlook under 1.25) while the other's feeds it
  well (over 1.5): 2 % of its people a month, smallest households first.

Movers walk (or sail) to their new home, taking days, with their share of the old settlement's
food, at most a year's eating each, which reaches the new one when they do (`Travel.Moved`; `TRAVEL.md`).

**Building.** A site pays from its own settlement's store. A settlement starts a building only if
its own store (or its own gathering) can pay for it. The best house is chosen per settlement, so a
settlement without ore builds timber houses while the capital builds stone. The founding wood
comes from the capital.

**Trades.** Each settlement plans its own: its people, workers and households are its users; its
services get one post per `ratio` of its own people; its workshops set the room; its materials and
goods are its own. A settlement wants a workshop when its own trade wants more workers than its
buildings hold. Goods serve their own settlement. The race's coverage is the average over its
settlements (goods by their users, services by their posts), and the effects that add to the
race's technology modifiers are averaged by people.

**Shortages** of ore, wood and rare stones (`ResourceNeeds`) are measured per settlement and
averaged by people, so a settlement short of ore counts even if another has plenty.

**The market** (stage 2, being built, `WEALTH.md`): each month a race's settlements buy from one
another what they are short of, paying from their purses, so food, wood, ore and goods now move
between settlements as well as with movers.

**Gifts between races** (until stage 2's step 4) go settlement to settlement: a seller's settlement with
spare goods gives to the buyer's settlements that are short, nearest first.

## On screen

- **Races tab, Settlements section:** Hungry (settlements going hungry), Least Food (the
  settlement with the fewest days of food), Capital Store (its food, wood and ore).
- **Timeline:** `hungryTowns` column (most settlements hungry in a month); event `HUNGER <names>`
  when settlements start going hungry while others of the race eat.
- **Monitor:** `SettlementStoreMonitor` (`STORES_SEED`, `STORES_YEARS`, `STORES_EVERY`) writes
  each settlement's people, idle, open jobs, food, outlook, hunger, wood, ore and sites to
  `diagnostics/settlement-stores-seed<N>.txt`.

## Measured (seeds 1-3, Y150, against `main` before this stage)

| Seed | Population | Technologies |
|---|---|---|
| 1 | 5,124 -> 3,004 | Pellanor 71 -> 49, the small races 2-9 fewer |
| 2 | 16,654 -> 9,709 | Shalador 76 -> 54, Daphne 65 -> 47 |
| 3 | 9,149 -> 5,063 | Lachrymae 65 -> 47, Ewan 60 -> 47 |

Hunger deaths and idle people stay near what they were. Why the races are smaller:
- **Wood.** 31 of the 37 workshops need wood; a settlement with no forest in reach builds none,
  and some capitals have no wood or ore all game. So there are fewer craftspeople and servants,
  whose work teaches technologies, and the goods and services reach fewer people.
- **Full capitals.** A capital that has filled its land has few births; its people move out only
  when idle or when its outlook falls under 1.25, more slowly than one shared store let the whole
  race grow.

Stage 2's market is meant to close the first gap. Re-measure then, before tuning.

## Later

- Stage 2: wealth, prices, a market between settlements and with other races (`WEALTH.md`).
- Per-settlement harvest and weather.
- Carts, pack animals and ships carrying more between settlements.
