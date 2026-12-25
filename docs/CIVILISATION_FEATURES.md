# The civilisations: every feature, held against real life

What the simulated peoples do, read from the code on 2026-12-24 (not from the notes), and whether real societies worked that way. The measure is
`REAL_WORLD_TARGETS.md`. Changes made because of this page are decisions 280 and on in `DECISIONS.md`. Paths are under `sim/Races/` unless they say otherwise.

Verdicts: **Realistic**; **Close enough** (simplified, but it behaves like the real thing); **Mended** (it wasn't, and was changed); **Left** (not realistic, with the reason).

## Food

| Feature | What the code does | Verdict |
|---|---|---|
| Food work | `JobManager.BalanceFoodWorkers`: each settlement puts enough people on food for 1.25 of its need, 1.6 when under half its store. Hunger takes crafts and services first, then builders | **Realistic**: farmers sowed a margin against bad years, and most people worked on food |
| What a farmer feeds | `FirstFieldFeeds` 1.8 people on a first field two steps out; more workers on a tile add less each; technologies raise it | **Left**: early farmers fed 1.2-1.5. 1.5 was tried and left too few fields to a pasture (282). 1.8 was chosen with yields that fall off per plot (decision 272), so the average farmer feeds less than the first |
| Rations | One ration for everybody, whatever their age | **Mended** (282): four in ten people are children, and they ate as much as grown-ups. A child eats 0.6 of a ration |
| Harvest | Seasons 1.0 / 1.3 / 1.6 / 0.2; a yearly weather factor 0.8-1.2 for a whole people; droughts and blights are regional | **Close enough**: ordinary weather should differ by region too, but the losses that matter do |
| Storage | A quarter of a year's food, more with granaries and drying racks; 2 % spoils a month; what doesn't fit rots | **Realistic** |
| Diet | `Diet`: four kinds of food; people with enough in store want the ones they lack; a dull diet is a little less healthy | **Realistic** |
| Wild food | Hunting, fishing and foraging draw on stocks that shrink and regrow (`Land.Take`) | **Realistic** |

## Farming and land

| Feature | What the code does | Verdict |
|---|---|---|
| New land | `LandPlanner`: started in autumn and winter after a surplus, within a yearly clearing allowance, joined to what stands, first harvest the next autumn | **Realistic** |
| Rest and soil | `Tilth`: cropping tires the soil; plots rest until they recover, less with crop rotation | **Left**: 59 % of fields rest, a little above the two-field system's half. It is early farming on tired soil, and few peoples have crop rotation by year 150 |
| Abandoned land | `Sites.Month`: neglected at 1 year, scrub at 5, young forest at 20, wild at 40 | **Realistic**, on target |
| Good ground | Crops first, pasture where crops grow badly or among the fields (decisions 277-279) | **Realistic**, by the owner's rule |
| Orchards | Six years to bear | **Realistic** |

## Herding

| Feature | What the code does | Verdict |
|---|---|---|
| Herds | `Herds`: counted animals, 24 to a herder, 8 to a plot of grass, 4 to a plot of field for its stubble | **Realistic** |
| Growth | 10 % a year for cattle, 20 % for sheep and goats, 25 % for the quickest; winter, murrain and straying take some | **Realistic**, on target |
| Start | Caught young from the wild, or bought, or given by a neighbour | **Realistic** |

## Wood, ore, stone and fuel

| Feature | What the code does | Verdict |
|---|---|---|
| Forests | `Forests`: a tile holds a stock that regrows; kept at half, worked harder when short, cleared for fields | **Realistic**: managed woodland |
| Firewood | Each person needed 1 wood a year, a fifth of what their share of a hut takes, and most of it was never taken from any forest | **Mended** (283): about 12 a year in mild lands, 7 in hot, up to 24 in cold; households gather it from the forests round them. Brush, straw and dung burn too |
| Mining | Every settlement with ore kept at least one miner, who dug whether or not it was wanted: 958 ore a person lay unused at year 150 | **Mended** (281): miners look for seams and learn, but bring ore home only while the settlement has a use for it |
| Gold and silver | Always dug, whatever is in store (decision 263); deposits were huge and nothing was ever lost | **Mended** (288): small deposits that run out, slow digging, 2 % lost a year, and raiders take it |

## Settlements

| Feature | What the code does | Verdict |
|---|---|---|
| Size | `Settlements.Measure`: the least of what food, water and fuel support | **Realistic**: these are what held places back |
| Names | Camp, village 30, town 120 with a market, city 500 with defences, great city 2,000 | **Mended** (287): a farming village of 120 with a market counted as a town; now a quarter of its workers must live by crafts, trade, services or mining too |
| Town health | From 60 % full a place of 120 or more is unhealthy, less with wells and sanitation; arrivals keep it up | **Realistic**, on target |
| Capital | `Capitals`: the seat moves to a place that has outgrown it | **Realistic** |

## Buildings

| Feature | What the code does | Verdict |
|---|---|---|
| Houses | `HousingPlanner`: built when needed; crowded households split; the kind goes by technology and materials | **Realistic** |
| Workplaces and civic buildings | `Needs`: each is raised from a measured need (a market from trade, a granary from thin autumns, a well from thirst) | **Realistic** |
| Defences | Raised after a raid or beside a hostile people; as nobody ever raided, none were ever built and no place could be a city | **Mended** by raids (284) |
| Labour and materials | Builders work day by day and materials are paid as the work goes; empty buildings fall down by material | **Realistic** |

## Work and specialists

| Feature | What the code does | Verdict |
|---|---|---|
| Share outside food | `Specialists.Fed`: crafts, services and builders beyond the first three only as far as surplus feeds them | **Realistic** rule; food work is now 79 % of jobs, inside the 60-80 % target |
| Skill | From 0.8 of the output for a novice to 1.3 for a master; it fades when unused | **Realistic** |
| Working age | 0.15 of a lifetime | **Realistic** |

## Technology

| Feature | What the code does | Verdict |
|---|---|---|
| Learning | By doing the work it grows from; an era opens from work of the one before | **Realistic** |
| Spread | From peoples in contact, about 1 in 40 a year for what is practised | **Realistic** |
| Order and pace | Farming, pottery, weaving, then copper. Farming about year 100, copper about 145 for a few peoples | Order **realistic**; pace **left**: really it took thousands of years. How fast it should go is taste |

## Trade, transport and roads

| Feature | What the code does | Verdict |
|---|---|---|
| Market | `Market`: a people's settlements trade monthly; prices follow what each has and wants; caravans take days | **Realistic** |
| Cost of carrying | `Transport`: food loses part of each load by distance; porter, pack animal, cart, road, river boat, ship in rising order | **Realistic**: water far cheaper than land |
| Trade between peoples | `TradeManager`: surplus goods are sold to peoples in contact, with no cost of carrying | **Left**: contacts are few, so it moves little; it needs caravans between peoples, a package of its own |
| Wealth | `Wealth`: half a unit a person a month from nowhere, up to five years' worth | **Left**: it stands for work the sim doesn't show; making it earned would rebalance every price |
| Roads | Built for labour where trade or a site pays for them, at most 25 m of climb a step; footpaths wear in and fade | **Realistic** |
| Walking limit | Nobody walked a step over 60 m, a slope of only 8 % as drawn | **Mended** (286): up to 200 m (25 %) with a load, and slopes slow people as they really do |

## Population and health

| Feature | What the code does | Verdict |
|---|---|---|
| Families | Pairing, births spaced in years, 4-7 children at most; fewer when hungry, crowded or short of work | **Realistic** |
| Deaths | Infants 22 % in the first year, a fifth more in childhood; illness, old age, accidents, hunger, childbirth | Pattern **realistic**: disease leads and children die most |
| Rates | Births and deaths both over 60 per 1,000 a year | **Left**: real societies had 30-50, but peoples here live 20 to 100 years by kind, and the short-lived must turn over faster |
| Epidemics | Kill 10-30 % in a few months, leave immunity, travel between towns and along contacts | **Realistic** |
| Growth | Fast from a band of ten, slower as land fills | **Realistic** |
| Failure of small bands | About one in five peoples die out | **Realistic** for a band of ten |

## Migration, founding and abandonment

| Feature | What the code does | Verdict |
|---|---|---|
| Moving house | Idle and hungry households move to a better place; a few go to the richest town | **Realistic** |
| Famine flight | A quarter of families leave after two hungry years | **Realistic** |
| Founding | For ore, wood, room, land or trade, or a clan splitting off; scouts look first; builders carry food and take months | **Realistic** |
| Whose ground it is | A settlement could be finished on fields another people had begun meanwhile | **Mended** (280) |
| Villages splitting | A clan was to leave a village of 150 after 40 years, but every other reason came first and nobody moved | **Mended** (285): it splits after 20 years, and a quarter of the households go |
| Decline | `LifeCycle`: failing places lose households and are abandoned; ruins remain | **Realistic** |

## Exploration

| Feature | What the code does | Verdict |
|---|---|---|
| Scouting | Parties go out of need or curiosity, eat supplies, get lost, sometimes die | **Realistic** |
| Meeting | Peoples meet when scouts come within 3 tiles of each other's places | **Close enough**: contacts are few because worlds are large and bands start far apart |

## Disasters and conflict

| Feature | What the code does | Verdict |
|---|---|---|
| Drought, blight, flood | `Shocks`: by dryness, crop and river size | **Realistic** |
| Raids | Nothing: a hook that did nothing | **Mended** (284): hungry, crowded or wronged settlements raid neighbours of another people within 15 tiles, in autumn. Food and beasts are carried off, fields burnt, a few killed; walls, a watch and weapons help |
| War and conquest | None | **Left**: a later stage in `GOD_SIMULATOR_PLAN.md` |

## Not there at all

Religion beyond its buildings, law, rank and inheritance, slavery, tax and tribute, and marriage between peoples. Chiefs, priests and courts exist as technologies and
buildings only. Each would be a new system, not a repair, so none was begun.

## Figures

Means of ten worlds (seeds 1-10) at year 150. Before is decision 280's build without 280 itself; after is with 281-285. People swing by a thousand between seeds.

| Figure | Target | Before | After |
|---|---|---|---|
| Food work, share of jobs | 60-80 % | 85 % | **79 %** |
| Herds' share of food | 5-15 % | 4.5 % | **5.0 %** |
| Fields to a pasture | 5 or more | 7.3 | **6.4** |
| Field slots a person | 0.3-1.0 | 0.46 | **0.39** |
| Urban share (no people has `trade_routes`) | under 15 % | 18 % | 26 %, **missed** |
| Fields resting | half (two-field) | 57 % | 59 %, a little over |
| People a world | | 3,520 | 4,729 |
| Peoples alive | | 105 of 129 | 108 of 129 |
| Ore in store, a person | | 958 | 35 |
| Peoples with copper | | 2 | 18 |
| Births / deaths, per 1,000 a year | | 69 / 62 | 71 / 68 |
| Raids, all ten worlds | | 0 | 157, in few of the worlds |
| Biggest place | | 285 | 310 |

With 286-288 (2026-12-25): people 6,550, peoples alive 126 of 129, urban share **0.2 %**, fields to a pasture 5.8, herds 5.3 % of food, fields resting 61 %.

Not measured here: growth per settlement, urban births against deaths.
