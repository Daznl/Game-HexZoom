# Wealth and trade between towns (plan)

**Status:** plan, not built. Written 2026-10-07. **Now stage 2, after settlement stores (`SETTLEMENT_STORES_PLAN.md`), and to be rewritten on top of it.** Owner's decisions of 2026-10-10 that change this plan: wealth stays per town from population; each settlement has its own store; settlements of the same race also buy and sell with wealth, and can always trade (less gets through with distance, more with Roads and merchants); trade with other races still needs Barter and merchants.

## Why

A race with no ore on its land (Pellanor, seed 1) learns Copper Working from its rare-ore miners and
then stops: Bronze and Iron Working are learned only from ore work, the Plough needs Iron Working,
and Crop Rotation and Mills need the Plough. Its fields stay full, so it keeps founding towns (93
towns, 15k people by year 300). The owner's answer: keep the iron Plough, let trade bring in the
ore (and later war, so a race can raid or conquer for it).

Trade needs something to pay with, so this stage adds **wealth**.

## The owner's brief

- Eventually: wealth per person and a general wealth of each city.
- For now: a **city generates wealth from its population**. The city as a whole **chooses to buy**
  goods from other cities, and wealth moves from buyer to seller in return.
- What gets bought first: **essentials it is short of**. Later general goods, and luxuries
  after that.
- Who trades: **only races already met**, and how much gets through depends on their merchants (as now).
- Bronze gap: **a smith smelting ore also counts as Mining practice** (era 1), so imported ore that
  smiths work teaches Bronze and Iron. Imported ore on its own is never counted as mining.

## How the game works today (what the plan builds on)

- Every material and good sits in **one store per race** (`ResourceStruct`, `TradeManager.goods`).
  A `Town` has only a name, a place and its houses. People belong to the race; they live in a
  town's house (`Town.Residents`) or are unhoused.
- Goods trade between races (`TradeManager.SellToContacts`) is a **gift**: each month a seller with
  merchants hands spare goods to races in contact that lack them. Nothing is paid. Ore, stone,
  wood and food aren't traded.
- How far trade reaches: Barter 30 %, Currency 60 %, Trade Routes 100 % of the buyer's shortfall, times the
  share of merchant posts filled (`TradeReach`).
- "Ore" covers stone as well: stone houses cost wood plus ore (`buildings.json`), and smiths and
  weaponsmiths use ore (`trades.json`).

## Design

### 1. Wealth (a store in each town)

- `Town.Wealth` (a float). A race's wealth is the sum of its towns; no separate race purse.
- **Income, monthly:** `people x WealthPerPerson x (1 + wealth bonus)`, where `people` is the town's
  residents. Unhoused people count towards the capital (the first town).
  - Starting point: `WealthPerPerson = 0.1` a month (one unit buys about a day's ore; see prices).
  - Technology bonus through a new effect `wealth` in `technologies.json`: Barter +0.25,
    Currency +0.5, Trade Routes +0.25, Guilds +0.25 (tuned in step 6).
- **Cap:** a town holds at most 5 years of its income. Without a cap, a race with nothing to buy
  piles up wealth forever and later buys up every partner in one month. The cap can go once
  wealth has other uses (wages, buildings, war).
- A new town starts with nothing. If a town is ever removed, its wealth goes to the capital.

### 2. Prices

Fixed base prices, in a new `prices` block in `trades.json` (materials) plus a `value` on each
good. No supply-and-demand pricing yet.

| Item | Value (wealth per unit) | Reason |
|---|---|---|
| Food | 0.05 | bulky and cheap; mostly bought in famine |
| Wood | 0.1 | everywhere, heavy |
| Ore (and stone) | 0.25 | the main trade of this stage |
| Luxury (rare stones) | 1 | later tier |
| Stone tools | 1 | |
| Metal tools | 4 | ~2 ore, 2 wood and 8 days of a smith's work |
| Weapons | 6 | |
| Clothing, baskets, pottery | 1 | |
| Furniture | 5 | |
| Jewellery, potions, enchanted tools | 8-15 | later tier |

As a check: a stone house needs 300 ore = 75 wealth, about 2 years of income from a town of 30.

### 3. The shopping list (what a race is short of)

Each month, after its own trades are planned (`TradeManager.Plan`), a race lists what it is short
of. Each item has an amount, a tier and the town that pays for it:

| Tier | Item | Short when | Paid by |
|---|---|---|---|
| 1 Essential | Food | store below 3 months' eating (famine) | towns by residents |
| 1 Essential | Ore / stone | building sites owe ore the store can't pay | the town of the site |
| 1 Essential | Wood | building sites owe wood the store can't pay | the town of the site |
| 2 Working | Ore for smiths | the smiths' share of `MaterialPool` is short of what demand for metal tools/weapons would use | towns by residents |
| 2 Working | Tools, metal tools, clothing, pottery, baskets | `Unmet` (as now) | towns by residents |
| 3 Comfort (later) | Furniture, jewellery, potions, luxury | `Unmet` | towns by residents |

Tier 3 is listed now but switched off by a flag until the first two tiers are tuned.

### 4. The market (buying from other races)

Each month, buyers go in race order; this replaces the gift `SellToContacts`.

1. A buyer works through its list, **tier 1 first**, then by town (the poorest town buys first,
   so one rich town can't take all the stock).
2. For each item it looks for **sellers among races in contact** (fixed order by `InstanceId` for
   repeatable runs; those with the most spare go first).
   - **Spare** is what the seller doesn't need for itself: for ore and wood, the stock left after
     its own building reserve, minus what its smiths and potters will use over the next 6 months.
     For food, the stock above a year's eating (the same reserve brewers use). For goods, the stock
     above `Need x (1 + SpareShare)`, as now.
3. **Volume through the merchants:** at most `reach x amount wanted` gets through, where
   `reach = max(buyer.TradeReach, seller.TradeReach)`: either side's merchants can carry the
   goods. A pair with no merchants at all (neither knows Barter) doesn't trade.
4. **Payment:** `amount x price` leaves the buying town and goes to the seller's towns, split by
   residents. If the buying town can't afford the whole amount, it buys what it can afford.
5. The goods go into the buyer's race-wide store (ore to `Ore`, wood to `Wood`, food to `Food`,
   goods to `TradeManager.goods`). The amount bought is recorded as imports and exports per
   item, per race.

Sellers selling ore earn wealth, so an ore-rich race that sells keeps its miners busy and in time
can buy what *it* lacks. Selling is not yet limited by how many miners the seller has; spare is
enough.

### 5. Practice: smelting is Mining work

- Add `"practises": ["mining"]` to `smith` and `weaponsmith` in `trades.json`. `TradeEras` also
  includes the eras of a trade's `practises`. A smith then works at era 1 (Mining) and era 2
  (Copper/Bronze), so their work teaches Bronze Working (needs era-1 ore work) and Iron Working
  (needs era-2).
- `RecordDay` is unchanged: importing ore adds no activity. Only the people who work it do.
- Masons building stone houses with imported ore already count at Masonry's era (`BuilderEras`),
  which leads on to Mortar & Arches.

### 6. Where it shows

- **Game, Races tab:** a race's wealth (and its richest town), and this year's imports and exports,
  e.g. "Imports: 1,240 ore, 30 metal tools / Exports: 4,000 wood".
- **Timeline** (`TimelineMonitor`): sparklines of wealth, ore imported and ore exported per race;
  an event when a race first imports ore.
- **Technology monitor:** whether Bronze/Iron were learned by a race with no ore of its own.

## Build order (one commit each, on `raw-material-trade`)

1. **Wealth ledger:** `Town.Wealth`, monthly income, cap, `wealth` technology effect; shown in the
   Races tab and the timeline. No trading yet. Test: income grows with residents and technology;
   the cap holds.
2. **Prices:** price data in `trades.json`, loaded by `TradeCatalogue`.
3. **Shopping list:** shortages per tier and per town. Test: a race with stone-house sites and no
   ore lists ore, paid by the right town.
4. **Market:** buyer-driven purchase from contacts, payment, merchant reach; remove the gift
   `SellToContacts`. Tests: ore moves from an ore race to an ore-less one and wealth goes the
   other way; no merchants means no trade; a poor town buys only what it can afford; tier 1
   before tier 2.
5. **Smelting is Mining practice:** `practises` in `trades.json`, `TradeEras`. Test (in
   `PracticeTests`): a smith adds era-1 and era-2 ore work; imported ore adds none.
6. **Tune on seed 1 (300 years):** Pellanor imports ore, has smiths, learns Bronze, Iron and the
   Plough; its town count falls well below 93. Dalia and the Ephoreans still reach Feudal on
   about the same timeline. Tune prices, `WealthPerPerson` and the cap.
7. **Docs:** `WORK.md` (trade between races), `TECHNOLOGY.md` (practice), `HANDOFF.md`.

## Risks to watch

- **No one has spare ore.** If Dalia and the Ephoreans use all their ore themselves, Pellanor
  can't buy any. Check first in step 4: log monthly ore spare per race. If it's always zero, sellers may also sell some of
  what their smiths would use (higher price), or miners get a demand signal from exports.
- **Sprawl hides shortages.** Pellanor's 93 towns spread the purse thin. The poorest-first rule
  may mean no town can afford a stone house's ore. If so, a race pools a share of all towns' wealth
  for ore that smiths use.
- **Speed.** Monthly, per race and item, over contacts: small. Towns are touched only to pay and
  get paid.
- **Flaky `WorkTests`** (shared state): the goods-trade test will change in step 4; worth fixing
  the shared state at the same time.

## Later (not in this stage)

- Wealth per person and per household (wages, savings, rich and poor).
- Trade between towns of the same race. It means little while the store is race-wide; it matters
  once towns keep their own stores.
- Prices that move with supply and demand; distance and transport cost (Roads, Trade Routes, ships).
- Luxuries (tier 3) and wealth from crafts and trade rather than just population.
- War: raiding a neighbour's ore and wealth, or taking its mines.
- Spending wealth on buildings, wages for builders and soldiers, taxes.
