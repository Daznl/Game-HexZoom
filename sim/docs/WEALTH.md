# Wealth and a paid market (plan)

**Status:** steps 0-3 built (prices, values, dry-run report; a purse per settlement; the market between a race's own settlements). Stage 2 of 2 after settlement stores (`SETTLEMENT_STORES.md`). **Owner, 2026-10-12: to be redesigned** as barter first, then each race's own coins with a technology (no wealth from nothing): see `RESOURCES_PLAN.md`, "Wealth: barter, then coins". Plan it with the owner before step 4.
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
- (2026-10-11) **A new settlement gets a purse from the settlement that founds it.**
- (2026-10-11) **A hungry settlement buys food** from its sisters when its stores run low.
- (2026-10-11) **Fixed base prices.**
- (2026-10-11) **Every settlement has its own supply and demand, and that decides what is
  sold.** A settlement normally sells what it can spare, but it keeps selling something it could
  use itself if a buyer keeps paying a high enough price. "Plan this out very carefully."

The last two fit together like this: each item has one fixed **base price**, and each settlement
puts its **own value** on it from its own supply and demand (section 3). The base price never
moves; what a settlement will pay or accept moves with how much it has against how much it needs.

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

## How the game works today (what the plan builds on)

- **Store per settlement:** `Town.Store` (food, wood, ore, rare stones), plus each settlement's
  goods and hides/wool in `TradeManager` (`TownTrades.Goods`, `.Materials`).
- **What a settlement uses**, per settlement and per month, is already worked out:
  - food: its people's eating (`TownFood`);
  - wood, ore, rare stones: what its trades want (`MaterialPool`, `Shortfall`) and what its building
    sites still owe (`BuildingReserve`, `ResourceNeeds`);
  - goods: what its people, workers and households want in use (`Need`) and what wears out.
- **What it brings in:** last month's income per material (`TownTrades.LastIncome`) and its
  crafters' output.
- **Reach between races:** Barter 30 %, Currency 60 %, Trade Routes 100 %, times the share of
  merchant posts filled (`TradeReach`).
- **Smiths already count as ore work** (`"activity": "ore"`), at Copper Working's era and then
  Bronze's and Iron's, so imported ore that smiths work teaches Bronze and Iron. (The first plan
  had a step for this; it is no longer needed.)
- Roads join a race's settlements once it knows Trails (`Roads`).

## Design

### 1. Wealth

- `Town.Wealth` (a float). A race's wealth is the sum of its settlements'; there is no race purse.
- **Income, monthly:** `people x WealthPerPerson x (1 + wealth bonus)`, people counted as
  `Settlements.Census` counts them (the homeless count where they stay). Plus whatever it sells.
  - `Wealth.PerPerson = 0.5` a month (measured in step 1, below).
  - A new technology effect `wealth`: Barter +0.25, Currency +0.5, Trade Routes +0.25,
    Guilds +0.25 (tuned in step 8).
- **Cap:** a settlement holds at most 5 years of its income from people, so a settlement with
  nothing to buy can't pile up a fortune and buy out its partners in one month.
- **Founding purse:** the settlement that founds a new one gives it a year of its own income (no
  more than half its purse), so a camp can buy the wood for its first houses. If a settlement is
  ever abandoned, its wealth goes to the capital.

### 2. Base prices (fixed)

A `prices` block in `trades.json` for materials and a `value` on each good. Each item also has a
**bulk**: how much carrying it costs for its price (food and wood are heavy and cheap; tools are
light and dear).

| Item | Base price | Bulk | Why |
|---|---|---|---|
| Food | 0.05 | 1 | bulky and cheap |
| Wood | 0.1 | 1 | common, heavy |
| Ore (and stone) | 0.25 | 0.5 | the main thing in short supply |
| Rare stones | 1 | 0.1 | |
| Hides, wool | 0.2 | 0.3 | |
| Stone tools, clothing, baskets, pottery | 1 | 0.1 | |
| Metal tools | 4 | 0.05 | about 2 ore, 2 wood and 8 days of a smith |
| Weapons | 6 | 0.05 | |
| Furniture | 5 | 0.2 | |
| Jewellery, potions, enchanted tools | 8-15 | 0.02 | later tier |

As a check: a stone house's 300 ore at base price is 75, about two years of income for a
settlement of 30.

### 3. Each settlement's own value (its supply and demand)

Every month each settlement weighs, for each item, its **supply** against its **demand** over the
next `TargetMonths` (6 for food, 3 for everything else):

    supply = stock + TargetMonths x monthly income
    demand = TargetMonths x monthly use (+ what it wants on hand)

| Item | Monthly income | Monthly use (+ wanted on hand) |
|---|---|---|
| Food | its fields, herds, fish and game, averaged over the last 12 months (so the harvest month doesn't swing it) | its people's eating, averaged the same way |
| Wood, ore | last month's gathering (`LastIncome`) | what its trades want at the last plan (`MaterialPool` demand) + everything its building sites still owe |
| Rare stones, hides, wool | last month's income | what its trades want |
| Goods | last month's output of its crafters | what wears out (`Need / lifeMonths`) + a full shelf (`Need x (1 + SpareShare)`) |

Its **own value** of one more unit (what it would pay, or what it would want to give one up) is

    value = base price x clamp(demand / supply, 0.25, 4)

| Supply against demand | Value | What it means |
|---|---|---|
| none, and needed | 4 x base | desperate: will pay a lot, won't sell |
| half of demand | 2 x base | short |
| equal | 1 x base | comfortable, e.g. a settlement whose income just covers its use |
| 4 x demand or more | 0.25 x base | true surplus: glad to sell cheap |

A settlement that doesn't use an item at all values it at 0.25 x base (it can only sell it), and a
settlement that has none and doesn't use it doesn't take part. A settlement can only sell what is
**in its store**, not income it hasn't had yet.

**Values move as trading goes on.** Every unit sold lowers the seller's supply and raises its
value; every unit bought raises the buyer's supply and lowers its value. That is what stops a sale:
**a settlement keeps selling something it needs as long as the buyer offers more than its own
rising value**, and stops when they meet. A settlement with ore piled high sells cheaply and a lot;
one with just enough sells a little, and only to someone desperate.

**Essentials first** comes out of the same rule: a settlement with no food or a stalled building
site has the highest values, so it is served first (section 4). Tier 3 goods (furniture,
jewellery, potions, enchanted tools) and ale (perishable) stay out of the market until the rest is
tuned.

### 4. The market (monthly)

Runs once a month after the trades are planned. It replaces the gifts (`SellToContacts`). All
orders are fixed (races by `InstanceId`, settlements in founding order, items in catalogue order)
so a run plays out the same every time. No random rolls are drawn.

**Who can trade with whom:**
- a race's own settlements: always;
- settlements of another race: only once the races have met, and only with Barter (either side)
  and merchants.

**Carrying costs and capacity:**
- **Carrying** (package S4, `Settlements/Transport.cs`, decisions 208-209): each way has a power against a porter's 1:
  pack animal 2, cart on a trail 3 or road 5, river boat 15, ship 25. Goods other than food pay
  `base price x bulk x tiles / (15 x power)` per unit. Food pays no price: only `1 / (1 + tiles x 0.05 / power)` of a load
  arrives, and the buyer values it by that.
- **Capacity** per pair per month, counted in loads (`units x bulk`, so a load of tools is many
  tools), the most that can be moved between two settlements (`CarryPerPerson` starts at 2 loads
  a person a month):
  - own race: `CarryPerPerson x (smaller settlement's people) x (1 + carters filled)`;
  - another race: the same, times `max(buyer's, seller's) TradeReach` (merchants).

  This is what "Roads and merchants raise it" means in practice: roads lower the cost to carts, carters and
  merchants carry more.

**A trade happens** when, for an item,

    buyer's value  >  seller's value + carrying cost

and the **price paid** is halfway between the two (`(buyer's value + seller's value + carrying
cost) / 2`, the carrying cost itself going nowhere for now). Both sides gain, and the hungrier the
buyer, the more the seller earns, so a seller that could use the goods still sells when the offer
is high.

**The matching**, per item:
1. Every settlement with a value above base is a **buyer**; it buys in **lots** of a quarter of a
   month's use.
2. Buyers go **most desperate first** (highest value over base); ties by founding order.
3. For its next lot, a buyer looks at every possible seller and picks the cheapest delivered
   (`seller's value + carrying cost`). If that is still below its own value, and it can pay, and
   the pair's capacity isn't used up, the lot is sold. Both sides' values are worked out again.
4. A buyer stops when its value is no longer above the cheapest seller's, it can't pay, or it has
   bought 8 lots this month. Then the next buyer goes, until none can buy.

To keep it quick, a buyer looks at its race's 12 nearest settlements and the 12 nearest of each
race it trades with.

**Payment and delivery:** carriers take the goods and the price between the two settlements
(see "Carriers" below); the price goes from the buyer's purse to the seller's. Food, wood and
ore go into `Town.Store`, goods and hides into the settlement's trades. A buyer keeps back a
month's income in its purse, so one bad month doesn't empty it. Every lot is recorded per
settlement and per race, split into "with our own settlements" and "with other races".

**Example.** Ironvale has 2 years of ore for its smiths (supply 8 x demand, value 0.25 x 0.25 =
0.06). Ashford, 20 tiles away on foot, has a stalled stone house and no ore (value 4 x 0.25 =
1.00). Carrying ore costs 0.25 x 0.5 x 20 / 15 = 0.17. Ashford buys at (1.00 + 0.06 + 0.17) / 2 =
0.62 a unit. As it buys, Ashford's value falls; as Ironvale sells, its value rises. Lots go on
until Ashford's value is no longer above Ironvale's plus the carrying cost, perhaps when Ashford
has about as much as it needs and Ironvale is down to a year. Had Ironvale only 3 months of ore
(value 0.25), it would still sell a few lots to a desperate Ashford, at about 0.71.

### 5. Making for the market

**Crafters.** Today `ExportDemand` has crafters make goods other races can't make (to give away).
It becomes: **what buyers within reach wanted last month and didn't get**, where their value was
above this settlement's value plus carrying cost, shared over the possible sellers by their
people. So a settlement with ore keeps smiths busy making metal tools for its sisters and other
races, and earns for it.

**Gatherers.** A mining or forest settlement that sells its ore or wood sees its own supply fall,
so its value rises and its building sites and trades plan with less. Whether its miners and
woodcutters grow to meet the market (`JobManager.KeepMiners`, the gathering jobs) is checked in
step 0; if they don't, step 6 adds the market's demand to the jobs opened.

### 6. Where it shows

- **Races tab, a Wealth section:** total wealth, the richest and poorest settlement, and this year's
  trade: "Bought: 1,240 ore, 300 wood from own settlements; 30 metal tools from Dalia / Sold:
  4,000 wood".
- **Tile inspector:** a settlement's wealth, its values that stand out (what it's desperate for,
  what it has to spare) and what it bought and sold this year.
- **Timeline:** columns `wealth`, `bought`, `sold` (in wealth), `importOre`; event when a race
  first buys from another race.
- **`MarketMonitor`** (diagnostic): per settlement per year, wealth, income, supply, demand and value of
  each item, what it bought and sold, from whom and at what price, and what it wanted but didn't
  get, and why (nobody would sell, too far, no capacity, couldn't pay).

## Build order (one commit each; both test suites after each)

0. **Prices, values and `MarketMonitor`, no behaviour change** (runs byte-identical): base
   prices and bulk in `trades.json`, loaded by `TradeCatalogue`; each settlement's supply, demand
   and value per item (`Market`); the trades that *would* happen if the market ran (a dry run on
   copies, with no purses yet, so payment is left out). Tells us before building whether there
   is anything to trade and whether the values look right. Tests: every traded item has a price;
   value is 4 x base with no supply, base when supply meets demand, 0.25 x base with plenty; the
   dry run moves ore from a settlement with plenty to one with none, not the other way.
1. **Wealth ledger:** `Town.Wealth`, income, cap, the `wealth` effect, founding purse; Races tab and
   timeline. No trading yet (runs byte-identical apart from the new columns). Tests: income grows
   with people and technology; the cap holds; a new settlement gets its purse.
2. (Folded into step 0.)
3. **Market between a race's own settlements:** matching, carrying cost, capacity, payment.
   Tests: ore goes from a mining settlement to one with a stalled stone house and wealth goes
   back; a settlement keeps selling ore it uses to a desperate buyer but not to a comfortable one;
   the nearer of two equal sellers sells; a poor settlement buys only what it can pay for; a
   hungry settlement buys food from a full one; roads make a far trade happen that didn't on foot.
4. **Market with other races,** replacing the gifts: met races only, Barter and merchants needed.
   Tests: no Barter, no trade; a race with ore sells to one without; the old gift tests move to the
   market.
5. **Crafters make for the market** (`ExportDemand` from buyers' unmet wants).
6. **Gatherers for the market**, if step 0 shows they need it.
7. **Where it shows:** Races tab, tile inspector, timeline.
8. **Measure and tune:** seeds 1-12 at Y150 against `main`; seeds 1-3 also against the runs before
   settlement stores (`SETTLEMENT_STORES.md`, "Measured"). Goal: most of the 40 % and the 20
   technologies come back, and settlements without wood build workshops. Tune `WealthPerPerson`,
   `TargetMonths`, the value range (0.25-4), bulk, range and `CarryPerPerson`.
9. **Docs:** `WEALTH.md` rewritten as current behaviour, `WORK.md` (trade), `SETTLEMENT_STORES.md`,
   `HANDOFF.md`.

## Step 0 measured (dry run, seeds 1-3, one month at Y150)

Built: base prices and bulk in `trades.json`; `Market` (supply, demand, value, dry run);
`MarketMonitor`. Runs byte-identical to `main` (seed 1, 150 years). Two fixes came out of the
first reading: a settlement is now on **one side of an item a month** (tools were going back and
forth between two settlements), and carrying capacity is set by the **larger** settlement (a camp
of 3 couldn't be sent its first wood).

- **There is plenty to trade.** In one month, per seed: 20-40 thousand wood and 4-30 thousand ore
  would move, mostly to settlements with stalled stone houses and to camps with no forest; plus a
  few thousand goods. Stores are huge where they exist (the Ephoreans hold 2 million wood and
  1.4 million ore at Y100), so "nobody has spare" (risk below) is not a problem.
- **Goods are short everywhere.** Most settlements value metal tools, clothing, pottery and
  baskets at 2-4x: nobody makes enough. The market can only spread them; step 5 (crafters making
  for the market) is what adds more.
- **Trade between races happens** wherever races have met and one has merchants (reach 0.10-0.27
  at Y150); seed 3's biggest race, Lachrymae, has met nobody.
- **Why buyers stay short:** most often the 8-lot monthly limit (60-100 settlement-items a seed),
  then "too dear or too far" (60-80), rarely capacity.
- **Prices against income are far apart** at the plan's 0.1 wealth a person: a month's would-be
  purchases are 30-80 times income. Settled in step 1 (below).

## Step 1 measured (purses, seeds 1-3)

Built: `Town.Wealth` and `WealthIncome`, `Wealth.Month` (income, 5-year cap), the `wealth`
effect (Barter +25 %, Currency +50 %, Trade Routes +25 %, Guilds +25 %), the founding purse;
**Wealth** and **Richest** rows in the Races tab (Settlements section), **Wealth** in the tile
inspector, a `wealth` column in the timeline. Nothing is bought yet. Runs are byte-identical to
step 0 apart from the new column (seed 1, 150 years).

**Income per person.** At base prices a person brings in about 2.5-5 a month (1.5-2.5 of it
food) and uses 2-3.5, so the plan's 0.1 was 3 % of their output. The dry run now goes on for 24
months on a frozen economy (stores gain income and lose use, purses earn, trades move goods),
which shows trade once the first rush is bought. At Y150, seeds 1 and 2, month 24:

| Income a person a month | Paid a month | Settlements out of money |
|---|---|---|
| 0.3 | 9,000-12,000 (2.7-2.8x income) | 36-78: money throttles nearly everyone |
| **0.5 (chosen)** | **13,500-14,000 (1.9-2.7x income)** | **about 10: those that buy a lot and sell little** |
| 1.0 | 14,000-15,000 (1.0-1.3x income) | none: money stops mattering |

At 0.5 (about 15 % of what a person produces) money starts to bite only for settlements that buy
much and sell little, and they get poorer as their sellers get richer. Earlier in the game trade is
small: 0.1-0.5x income at Y50-Y100. In the late game about a quarter to a third of what people
make changes hands, mostly goods and ore between a race's own settlements.

## Step 3 measured (the market between a race's own settlements)

Built: `Market.Run`, monthly after each settlement's income: the race's settlements buy from one
another (food, wood, ore, rare stones, hides, wool, and the goods of tiers 1-2). Goods move store
to store (`TradeManager.MoveGood`, `MoveMaterial`), wealth purse to purse, and each race keeps a
ledger of this year and last (`MarketLedger`). Shown as **Market** in the Races tab (what its
settlements bought from one another this year, and the wealth paid), "spent / earned at market"
in the tile inspector, and a `market` column in the timeline. Gifts between races still run
until step 4. Tests: ore to a stalled site and wealth back; a settlement sells ore it uses to a
desperate buyer but not to a comfortable one; the nearer seller sells more; a poor settlement buys
only what it can pay for; a hungry settlement buys food from a full one; roads make a far trade
happen that didn't on foot.

Seeds 1-12 at Y150, against `main` (single runs swing 20-40 % on luck):

| | `main` | step 3 |
|---|---|---|
| People (median change by seed) | | -7 % (mean +2 %; -42 % to +57 %) |
| Hunger deaths, all seeds | 2,725 | 1,838 (-33 %; lower in 9 of 12) |
| Craftspeople at Y150 | | more in 10 of 12 seeds (seed 7: 46 -> 222) |
| Best race's technologies | | about the same (-8 to +6) |
| Settlements at Y150, all seeds | 432 | 375 (-13 %; fewer in 9 of 12) |
| Founded for room (overcrowding) | 92 | 29 |
| Founded for farmland / ore / wood / rare stones | 196 / 31 / 15 / 28 | 213 / 27 / 16 / 18 |
| Wealth paid between settlements in the last year | | 800-8,200 a seed |

The market does what it is for: food reaches hungry settlements (a third fewer hunger deaths) and
settlements without ore or wood get them, so more people work in crafts. **Open:** settlements
founded "for room" fell from 92 to 29, and with them about 13 % of all settlements. Tiers depend
only on technology, and average crowding and births are the same as on `main`, so the cause isn't
found yet; look at it in step 8 (seed 10, -42 %: Calantha 9 settlements on `main`, 4 here).

## Carriers (goods and the price travel)

**Stage:** `market-carriers` (2026-10-12, on `settler-founding`). **Code:** `Market.Send`,
`Market.UpdateCaravans`, `Caravan`. **Tests:** `MarketTests` (goods and the price travel with
the carriers; a buyer larger than the seller fetches the goods itself). Owner's brief, from
`TRAVEL.md`: nothing happens at a distance at once.

The matching is unchanged; what it agrees is carried, not moved the same month:

- **Who carries:** the larger of the two settlements (by people) sends carriers, as porters are
  taken (idle people first, then work other than food, then food work), each with a carrying job
  for the trip. A settlement keeps at most a tenth of its people (at least one) away carrying for
  the market at once; the deals between a pair shrink to what its carriers can take, in the order
  they were made.
- **How much:** a carrier carries `Founding.Load` loads (units x bulk): 20 on foot, x2 with pack
  animals, x2 with carts; by boat (the way crosses water and the race knows Rafts) at least 50.
  So one carrier on foot takes 20 food or wood, 40 ore, or 200 tools.
- **The trip:** out to the other settlement and back, at `Founding.RouteDays`, with their own food
  for the road both ways from their store. When the seller carries, the goods arrive with them
  and the price comes back with them; when the buyer carries, they take the price there and bring
  the goods home. The seller's goods and the buyer's price leave their stores when the carriers
  set out, so nothing is sold or spent twice; the price counts in `Wealth.Total` until the seller
  has it.
- **On the road** counts towards the buyer's supply (not its stock), so it doesn't buy the same
  goods again next month and can't sell them before they arrive.
- **Ledger:** a trade is recorded when the carriers set out.
- **On screen:** People tab, "Now: Carrying 40 ore to Ashford for the market, at 120,44";
  Races tab **Market** row adds "12 carriers on the road (5 loads)"; timeline `carriers`.

**Measured** against `settler-founding`:

- Aethelgard, seeds 1-5, Y150 (`IslandMonitor`): people 128,820 -> 124,024 (-4 %; by seed -18,
  -2, +5, -1, +2 %); settlements 415 -> 407; off their home island 31 -> 39; foundings given up 0 -> 1.
- Bundled world, seed 1 (timeline): people Y50 188 -> 172, Y100 1,545 -> 1,412, Y149 10,785 ->
  8,643 (-20 %, one seed). Carriers away at the month's peak are 2-4 % of a race's people (Elizabeth
  Y149: 122 of 5,578; Brantley: 45 of 2,150).

Within single-run noise (20-40 %); 12 seeds not run.

**Not yet:** carriers face no danger on the road (as porters); nothing is drawn on the map.

## Risks to watch

- **Values that swing.** A settlement that sells down to its target one month and buys back the
  next would make goods ping-pong. The carrying cost stops two settlements trading the same item
  both ways, and lots of a quarter month keep each step small; step 0 shows whether it happens.
- **Rich buyers starve poor ones.** The most desperate buy first, not the richest, but a broke
  settlement can't pay at all. Its income from people and the founding purse are its only money
  at first; watch the poorest settlements in `MarketMonitor`.
- **Food sloshing.** Hungry settlements buying food could keep people where the land can't feed
  them, instead of moving. Movers still go by outlook; watch `hungryTowns` and migrations.
- **Selling a settlement into trouble.** A seller never goes below what its value says, but its
  value looks only a few months ahead; a settlement could sell food in autumn and be short by
  spring. Food's target of 6 months is meant to cover a winter; check in step 0.
- **Every seed changes.** The market draws no random numbers, but different stock changes
  everything after it. Compare 12 seeds, not one.
- **Speed.** Monthly, per item: buyers x up to 8 lots x about 12-24 sellers. A race of 90
  settlements is a few hundred thousand checks a month at most, small next to the daily
  simulation.

## Later (not in this stage)

- Wealth per household (wages, savings, rich and poor).
- Base prices that drift with what a whole region has, rather than staying fixed.
- Carrying cost paid to carters and merchants (earned wealth) instead of vanishing.
- Wealth spent on buildings, wages, soldiers and taxes; luxuries (tier 3) turned on.
- War: raiding a neighbour's stores and wealth, or taking its mines.
- Carts, pack animals and ships carrying more (the "Later" of `SETTLEMENT_STORES.md`).
