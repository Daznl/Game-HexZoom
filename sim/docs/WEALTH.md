# Wealth and a paid market (plan)

**Status:** plan, not built. Stage 2 of 2 after settlement stores (`SETTLEMENT_STORES.md`).
Rewritten 2026-10-11 on top of settlement stores (the first version, 2026-10-07, assumed one
store per race). Branch `wealth`.

## The owner's decisions

- (2026-10-07) A **settlement earns wealth from its people**. It **chooses to buy** what it is
  short of, and wealth goes from buyer to seller. **Essentials first**, then working goods, then
  luxuries later.
- (2026-10-07) Trade with **other races** needs a race already met, and how much gets through
  depends on merchants (Barter, Currency, Trade Routes).
- (2026-10-10) Wealth stays **per settlement**. Each settlement has **its own store** (built).
- (2026-10-10) **Settlements of the same race buy and sell with wealth** too, and can **always**
  trade with each other. **Distance cuts** how much gets through; **Roads and merchants** raise
  it.
- (2026-10-10) Wealth comes before professions phases 4-8.

## Why

Since settlement stores, nothing moves between settlements except what movers carry. Measured on
seeds 1-3 at Y150, races came out about **40 % smaller** and about **20 technologies behind**:
31 of the 37 workshops need wood, so a settlement with no forest builds none, and some capitals
have no wood or ore all game. Settlements that are short today:
- can't pay for their building sites (stone houses need ore, every workshop needs wood);
- have crafters standing idle for want of ore or wood (`ShortfallIn`);
- go hungry while a sister settlement has a year of food in store.

Between races, goods move today as **gifts** (`TradeManager.SellToContacts`): a seller's spare
goods go to short settlements of races it has met, and nothing is paid. Ore, wood and food aren't
traded at all.

This stage gives every settlement a purse, prices for what it trades, and a monthly market where
short settlements buy from their sister settlements and, with merchants, from other races.

## How the game works today (what the plan builds on)

- **Store per settlement:** `Town.Store` (food, wood, ore, rare stones), plus each settlement's
  goods and hides/wool in `TradeManager` (`TownTrades.Goods`, `.Materials`).
- **What a settlement lacks** is already measured, per settlement:
  - trades: wood, ore and rare stones wanted and not had (`TownTrades.Shortfall`), goods its own
    crafters couldn't make (`TownTrades.Unmet`);
  - building sites: what stalled sites still owe beyond the store (`ResourceNeeds`);
  - food: its outlook, rations and hunger (`TownFood`).
- **What a settlement can spare** is also already defined: wood and ore beyond its building
  reserve (`BuildingReserve`: what its sites owe plus two of its best houses); food beyond a year
  of eating (`FoodReserve`, the brewers' rule); goods beyond `Need x (1 + SpareShare)`.
- **Reach between races:** Barter 30 %, Currency 60 %, Trade Routes 100 %, times the share of
  merchant posts filled (`TradeReach`).
- **Smiths already count as ore work** (`"activity": "ore"`), at Copper Working's era and then
  Bronze's and Iron's, so imported ore that smiths work teaches Bronze and Iron. (The first plan
  had a step for this; it is no longer needed.)
- Roads join a race's settlements once it knows Trails (`Roads`); `GameManager.roadLinks` holds them.

## Design

### 1. Wealth

- `Town.Wealth` (a float). A race's wealth is the sum of its settlements'; there is no race purse.
- **Income, monthly:** `people x WealthPerPerson x (1 + wealth bonus)`, people counted as
  `Settlements.Census` counts them (the homeless count where they stay).
  - Starting point: `WealthPerPerson = 0.1` a month.
  - A new technology effect `wealth`: Barter +0.25, Currency +0.5, Trade Routes +0.25,
    Guilds +0.25 (tuned in step 7).
- **Cap:** a settlement holds at most 5 years of its income, so a settlement with nothing to buy
  can't pile up a fortune and buy out its partners in one month. The cap can go once wealth has
  other uses.
- **A new settlement** starts with a purse from the one that founded it (see question 1).
  If a settlement is ever abandoned, its wealth goes to the capital.

### 2. Prices

Fixed prices: a `prices` block in `trades.json` for materials and a `value` on each good. No
supply and demand yet.

| Item | Price (wealth per unit) | Why |
|---|---|---|
| Food | 0.05 | bulky and cheap |
| Wood | 0.1 | common, heavy |
| Ore (and stone) | 0.25 | the main thing in short supply |
| Rare stones | 1 | |
| Hides, wool | 0.2 | |
| Stone tools, clothing, baskets, pottery | 1 | |
| Metal tools | 4 | about 2 ore, 2 wood and 8 days of a smith |
| Weapons | 6 | |
| Furniture | 5 | |
| Jewellery, potions, enchanted tools | 8-15 | later tier |

As a check: a stone house's 300 ore costs 75, about two years of income for a settlement of 30.

### 3. What a settlement wants to buy

Monthly, after the trades are planned, each settlement makes a list. Every line has an amount
and a tier:

| Tier | Item | Wanted when | Amount |
|---|---|---|---|
| 1 Essential | Food | its food lasts under 3 months, or it is on short rations | up to 6 months of eating |
| 1 Essential | Wood, ore | building sites stalled for them (beyond its store) | what the sites owe, over `BuildMonths` |
| 2 Working | Wood, ore, rare stones | its trades' shortfall (`Shortfall`) | one month's shortfall |
| 2 Working | Goods (tools, metal tools, clothing, pottery, baskets, weapons) | `Unmet` | one month's unmet |
| 3 Comfort | Furniture, jewellery, potions, rare stones for jewellers | `Unmet` | off until tiers 1-2 are tuned |

A settlement buys only what it can pay for and keeps a little back (a month's income), so one bad
month doesn't empty it.

### 4. The market

Monthly, in a fixed order (races by `InstanceId`, settlements in founding order) so a run plays out
the same every time. This replaces the gifts (`SellToContacts`).

1. Buyers go **tier 1 first**: every settlement's tier-1 lines, then tier 2. Within a tier the
   settlement with **least wealth per person** buys first, so a rich capital can't take all the
   stock.
2. **Sellers** for a line: the race's other settlements, and (with Barter) the settlements of races
   it has met. Each seller offers its **spare** (above). Nearest first.
3. **How much gets through** from seller to buyer:
   `wanted x reach x distance factor`, where
   - **reach**: between a race's own settlements `0.5 + 0.5 x carters filled`; with another race
     `max(buyer's, seller's) TradeReach` (needs Barter and merchants);
   - **distance factor** `= 1 / (1 + distance / range)`: half gets through at `range` tiles.
     `range` is 15 tiles on foot, 30 when both settlements are on the race's roads (Trails), 45
     with Roads. Distance is as the crow flies (tiles), across water too, so islands can trade
     once a race has reached them.
4. **Payment:** `amount x price` goes from the buyer's purse to the seller's. A buyer that can't pay
   for all of it buys what it can afford.
5. The goods go into the buyer's store (food, wood and ore into `Town.Store`, goods and hides into
   its `TownTrades`). The amount is recorded per settlement and per race as bought and sold, and
   split into "from our own settlements" and "from other races".

**Crafters make for the market.** Today `ExportDemand` has crafters make goods that other races
can't make (to give away). It becomes: what was **bought** from this settlement last month, by
anyone, so crafters in a settlement with ore keep busy making metal tools for sister settlements
and other races, and earn for it.

**Building sites can buy materials on the way.** A stalled site is tier 1, so a settlement without
ore that wants a stone house buys the ore from a sister settlement with mines, instead of falling
back to timber forever.

### 5. Where it shows

- **Races tab, a Wealth section:** total wealth, the richest and poorest settlement, and this year's
  trade: "Bought: 1,240 ore, 300 wood from own settlements; 30 metal tools from Dalia / Sold:
  4,000 wood".
- **Tile inspector:** a settlement's wealth and what it bought and sold this year.
- **Timeline:** columns `wealth`, `bought`, `sold` (in wealth), `importOre`; event when a race
  first buys from another race.
- **`MarketMonitor`** (diagnostic): per settlement per year, wealth, income, what it wanted, what
  it bought and from whom, and what went unbought because nobody had spare or it couldn't pay.
  This answers "why is this settlement still short?".

## Build order (one commit each; both test suites after each)

0. **`MarketMonitor` first, no behaviour change** (runs byte-identical): per settlement, what it
   would want (section 3) and what its sisters have spare. Tells us before building whether there
   is anything to buy (the main risk below).
1. **Wealth ledger:** `Town.Wealth`, income, cap, the `wealth` effect, founding purse; Races tab and
   timeline. No trading yet (runs byte-identical apart from the new columns). Tests: income grows
   with people and technology; the cap holds.
2. **Prices** in `trades.json`, loaded by `TradeCatalogue`. Test: every traded good and material
   has a price.
3. **Market between a race's own settlements:** shopping lists, spare, distance and roads,
   payment. Tests: ore goes from a mining settlement to one with a stalled stone house, wealth
   goes back; a nearer seller sells first; a poor settlement buys only what it can pay for; tier 1
   before tier 2; a hungry settlement buys food from a full one.
4. **Market with other races**, replacing the gifts: Barter and merchants needed, merchant
   reach. Tests: no Barter, no trade; a race with ore sells to one without; the old gift tests move
   to the market.
5. **Crafters make for the market** (`ExportDemand` from last month's sales).
6. **Where it shows:** Races tab, tile inspector, timeline.
7. **Measure and tune:** seeds 1-12 at Y150 with `ScoutingMonitor`'s population and technologies,
   against `main`; seeds 1-3 also against the runs before settlement stores (`SETTLEMENT_STORES.md`,
   "Measured"). Goal: most of the 40 % and the 20 technologies come back, and settlements without
   wood build workshops. Tune `WealthPerPerson`, prices, range and the cap.
8. **Docs:** `WEALTH.md` rewritten as current behaviour, `WORK.md` (trade), `SETTLEMENT_STORES.md`,
   `HANDOFF.md`.

## Risks to watch

- **Nobody has spare.** Spare wood and ore are what's left after a settlement's own two-house
  reserve; a settlement with a busy forge might never have any. Step 0 shows this before anything is
  built. If so: sellers also sell part of their monthly income, at a higher price.
- **New camps are broke.** A camp has no people to earn from and needs wood first. Hence the
  founding purse (question 1).
- **Food sloshing.** Hungry settlements buying food could keep a race's people where the land can't
  feed them, instead of moving. Movers still go by outlook; watch `hungryTowns` and migrations.
- **Every seed changes.** The market adds no random rolls, but different stock changes everything
  after it. Compare 12 seeds, not one.
- **Speed.** Monthly, settlements x settlements x items: a race of 90 settlements is about
  8,000 pairs x 15 items a month, small next to the daily simulation. If it shows, keep only the
  nearest 10 sellers per buyer.

## Later (not in this stage)

- Wealth per household (wages, savings, rich and poor).
- Prices that move with supply and demand.
- Wealth spent on buildings, wages, soldiers and taxes; luxuries (tier 3) turned on.
- War: raiding a neighbour's stores and wealth, or taking its mines.
- Carts, pack animals and ships carrying more (the "Later" of `SETTLEMENT_STORES.md`).

## Questions for the owner

1. **A new settlement's purse:** should the founding settlement give it a starting purse (say a
   year of the founder's income), or should the race's settlements share a pool for building
   materials? Without one, a new camp can't buy the wood for its first houses.
2. **Food between settlements:** should a hungry settlement buy food from its sisters (it will
   cut hunger deaths, but may keep people where the land can't feed them), or should food still
   move only with movers?
3. **Prices:** fixed prices to start (recommended), or prices that rise when something is scarce?
4. **Spare first or selling more:** should a settlement sell only what it doesn't need itself
   (recommended), or also sell what its own crafters would use if the buyer pays more?
