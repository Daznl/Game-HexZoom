# Workplaces and civic buildings

Stage `buildings` (2026-10-09), the next part of `BUILDING_PLAN.md` after housing. Like houses, these
are data only: a map tile is about a square kilometre, so a building belongs to a settlement and has
no tile or sprite. Data: `Races/Buildings/buildings.json`; code: `Races/Buildings/TownPlanner.cs`.

## Owner's brief

Add a blacksmith and other buildings unlocked through the technology tree: food storage, community
buildings, infirmary, herbalist and so on. Classic fantasy, each unlocked at a fitting time by a
fitting technology. The owner chose:
- **Trades need their buildings.** No Smithy, no smiths.
- **Tiers don't depend on buildings yet.** That can come with the settlement-count work.

## How it works

- **Workplaces.** Every trade (see `WORK.md`) works only in its buildings: a Smithy holds 3 smiths, a
  Blacksmith's Forge 6. Each month `TradeManager.Plan` works out how many workers each trade wants
  (as before), records that in `TownPlanner.Wanted`, and opens only as many jobs as its finished
  buildings hold (`TownPlanner.Room`). Materials go only to the workers who have room.
- **Building by need.** Each settlement runs its own trades (see
  [SETTLEMENT_STORES.md](SETTLEMENT_STORES.md)). When a settlement's trade wants more workers than
  its buildings there (finished and being built) hold, `TownPlanner.Update` starts there the best
  workplace for it that the race knows and the settlement can get materials for (the one holding
  most workers), biggest settlements first. Nothing is built for a post that rounds to no worker.
- **Civic buildings.** One of each to a settlement that needs it (`Settlements/Needs.cs`, decisions 199-207; the tier in the table below is only a display hint, and the workplaces of the plan's table need it too; landings and harbours only beside water; a Meeting Hall in
  every village), biggest settlements first, once the technology is known. Wells are the exception: a settlement digs another where water is what limits it. A building that
  `replaces` another (Stone Walls replace the Palisade) stops the older one being built there and
  takes over its effects.
- **Effects** add to the race's modifiers (`TechnologyManager.Modifier` = technologies + goods and
  services + buildings), in proportion to the share of the race's people living in settlements that
  have the building.
- **Building them.** Paid and built like houses: materials as the work goes, from the settlement's
  own store (`BuildingMaterial`; ore stands for stone), labour from the builders
  (`BuilderWorkforce`), who build in any of the race's settlements. Building sites other than houses
  are limited to 1 + one per 12 builder jobs (`TownPlanner.BuildersPerSite`), and houses are staffed
  first, so families aren't left homeless while a temple goes up. Building a Smithy is building
  practice at Copper Working's era, as for houses (`TechnologyManager.BuilderEras`).
- **Upgrades** are new buildings: once Iron Working is known, new room for smiths comes as
  Blacksmith's Forges, and the old Smithies keep working.

## Land

Fields, gardens, pasture and camps are buildings of the category `Land` (`site`: field, pasture or camp; `slots`: workers).
`LandPlanner` starts one where a settlement short of food wants a slot (`Town.WantsLand`), builders raise it from the
settlement's wood, ahead of houses, and it stays on the tile (`TileStock`). Unworked slots go back to the wild (below). Settlers start with at most three plots of one slot.

Land grows slowly (`LandPlanner`; decisions 114-122): only next to the settlement or its standing sites of that kind, at most what
its food workers and tools can open in a year, only after a year of surplus, only in autumn and winter, and not while hungry (a
hungry settlement forages and hunts without camps). A plot on woodland takes `woodland` times the labour and gives its wood. A new
field gives nothing until the next autumn and half its crop for the year after.

Cropping tires the soil (`Tilth`; decisions 130-138): a field's yield is `0.4 + 0.6 * soil`, and each worked slot wears the tile,
less with the plough and with crop rotation. Without rotation a field is cropped 2 years and then lies fallow until its soil is back
above 0.8; with it half the slots (a third with selective breeding) rest each year in turn. Resting slots are closed, keep their
place and are not lost to neglect. Animals on the tile or beside it dung the resting land.

**Herds** (`Herds.cs`, decisions 139-147): a pasture holds a counted herd, 8 animals a slot, tamed from the tile's game or brought
from another pasture. It breeds in spring, can fall to murrain, starves in a short winter, and what the pasture can't carry is
butchered. One herder tends a whole pasture (24 animals); food, hides and wool follow the animals there and the grazing, which is
best on open flat land and half as good under trees (decisions 269-271).

**Return to the wild** (`Sites.Month`, once a month for the whole world; decisions 150-158): each slot counts the months it goes
unworked (`Site.NeglectMonths`). After 1 year it is neglected (still standing, free to take up), after 5 scrub and after 20 young
forest (both lost, brought back for 40% or 80% of new), and after 40 wild. A pasture without a herd is neglected at once. A camp
shows as neglected only after 30 counts, and a hunted-out one counts faster: neglected in half a year, and through the later
stages in about 1, 3 and 5 and a half years. A herd without pasture dies. A tile cleared from
woodland with nothing left built is forest again and its wood regrows.

**Other land uses** (package L7, decisions 169-181): fishing camps, logging camps, mine shafts (each deeper one dearer),
quarries, orchards (bear after 6 years) and drying racks (a little storage) are sites too. Each forest, ore, rare stone and water
tile keeps one job by hand that needs nothing built. Ore and rare stone come only out of the seam. Fishing camps are wanted like
other food land; logging camps, mines and quarries when the settlement is short of the material; orchards and racks from a
surplus (`LandPlanner`). The `site` of a `Land` building is one of `Sites.Kinds`.

## The buildings

Generated from `buildings.json`; costs and effects are starting points for tuning.

| Workplace | Trade | Workers | Technology | Materials | Labour | Effects |
|---|---|---|---|---|---|---|
| Knapping Floor | toolmaker | 4 | Stone Tools | - | 150 | - |
| Basket Weaver's Hut | basket_weaver | 4 | Basket Weaving | - | 200 | - |
| Smokehouse | smoker | 4 | Smoking & Drying | wood 60 | 250 | - |
| Tannery | leatherworker | 4 | Leather Clothing | wood 100 | 300 | - |
| Weaver's Workshop | weaver | 4 | Weaving & Textiles | wood 150 | 400 | - |
| Pottery Kiln | potter | 4 | Pottery | wood 40, ore 80 | 350 | - |
| Smithy | smith | 3 | Copper Working | wood 100, ore 150 | 500 | - |
| Blacksmith's Forge | smith | 6 | Iron Working | wood 150, ore 300 | 900 | - |
| Armoury | weaponsmith | 4 | Bronze Weapons | wood 100, ore 250 | 700 | - |
| Carpenter's Workshop | carpenter | 4 | Carpentry | wood 250 | 500 | - |
| Tavern | brewer | 4 | Brewing | wood 250 | 600 | +2% births |
| Jeweller's Workshop | jeweller | 3 | Crystal Lore | wood 100 | 400 | - |
| Alchemist's Laboratory | alchemist | 3 | Alchemy | wood 100, ore 200 | 800 | - |
| Arcane Forge | enchanter | 3 | Enchanting | ore 400 | 1200 | - |
| Fire Circle | storyteller | 3 | Oral Tradition | - | 150 | - |
| Clan Longhouse | storyteller | 6 | Kinship & Clans | wood 300 | 800 | +2% births |
| Herbalist's Hut | healer | 2 | Herbal Medicine | - | 250 | - |
| Infirmary | healer | 6 | Physicians | wood 150, ore 300 | 1000 | -3% disease |
| House of Healing | healer | 10 | Healing Magic | wood 150, ore 600 | 1600 | -5% disease, -5% contagion |
| Spirit Lodge | shaman | 2 | Shamanism | wood 80 | 300 | - |
| Temple | shaman | 8 | Priesthood | wood 150, ore 600 | 1500 | +2% births |
| Watch Post | guard | 4 | one of Palisades / Bow & Arrow | wood 60 | 250 | - |
| Barracks | guard | 12 | Bronze Weapons | wood 200, ore 300 | 1000 | - |
| Granary | granary_keeper | 2 | Granaries | wood 200, ore 100 | 600 | +0.1 years of food storage, -5% spoilage |
| Chieftain's Hall | official | 4 | Chiefdom | wood 300 | 800 | - |
| Castle | official | 12 | Castles | wood 300, ore 1500 | 4000 | -5% accidents |
| Scriptorium | scribe | 4 | Writing | wood 150, ore 150 | 600 | - |
| School | teacher | 4 | Philosophy | wood 150, ore 200 | 700 | - |
| Courthouse | judge | 4 | Code of Laws | wood 100, ore 300 | 800 | - |
| Trading Post | merchant | 3 | Barter | wood 150 | 400 | - |
| Marketplace | merchant | 8 | Currency | wood 200, ore 300 | 1000 | +5% learning from others |
| Wagon Yard | carter | 4 | The Wheel & Carts | wood 250 | 500 | - |
| Mill | miller | 3 | Water & Wind Mills | wood 300, ore 100 | 900 | - |
| Monastery | monk | 12 | Monasteries & Scholars | wood 200, ore 800 | 2500 | +2% research |
| Knights' Hall | knight | 6 | Chivalry | wood 200, ore 600 | 1500 | - |
| Runestone Circle | runecarver | 3 | Rune Carving | ore 200 | 600 | - |
| Mage Tower | wizard | 4 | Arcane Orders | wood 200, ore 1000 | 3000 | +3% research |

| Civic building | From | Technology | Materials | Labour | Effects |
|---|---|---|---|---|---|
| Spirit Shrine | camp | Animism | - | 150 | +1% births |
| Meeting Hall | village | Tribal Council | wood 200 | 600 | +2% research |
| Palisade | village | Palisades | wood 400 | 800 | -5% accidents |
| Well | village | Wells | ore 150 | 500 | -5% disease |
| Stone Circle | village | Ritualism | ore 300 | 1000 | +1% births, -5% poor harvests |
| Oracle's Sanctum | town | Divination | wood 100, ore 400 | 1200 | -10% poor harvests, +1% research |
| Stone Walls | town | Fortifications | ore 1500 | 3000 | -10% accidents, -5% contagion (replaces Palisade) |
| Bathhouse | town | Sanitation | wood 200, ore 600 | 1500 | -8% disease, +10% healthy town size |
| Warded Walls | town | Warding Magic, Fortifications | ore 800 | 2000 | -5% accidents, -10% contagion |
| Great Library | city | Monasteries & Scholars | wood 300, ore 1200 | 3500 | +4% research |
| Landing | camp, beside water | Rafts & Canoes | - | 300 | +10% fishing; voyages from it go x1.5 as far and lose half as many at sea |
| Harbour | village, beside water | Sailing | wood 300, ore 100 | 1500 | +20% fishing, +5% learning from others; voyages as from a landing (replaces Landing) |

The effects are on top of what the technologies already give (Granaries still give -30% spoilage
and +0.2 years of storage on their own), so they are kept small.

## Seeing it

- Tile inspector: a settlement's tile lists its buildings ("Smithy x2, Temple, Well").
- Races tab, Settlements: number of workplaces and civic buildings, and what is being built.
- Timeline: row `works` (buildings other than houses) and a "first <building>" event, e.g.
  `Y131 first smithy`, `Y162 first blacksmith`.

## Results

- **Seed 1, 200 years:** Pellanor raised its first buildings in a sensible order: Meeting Hall Y52,
  Clan Longhouse Y57, Chieftain's Hall Y77, Granary Y88, Temple Y99, Oracle's Sanctum Y108,
  Infirmary Y129, Smithy Y131, Barracks Y137, Monastery, Great Library and Marketplace Y148,
  Blacksmith's Forge Y162, Bathhouse Y188. Big races have 500-750 buildings besides houses
  by Y200 (about 25-35 to a settlement).
- **Trades keep up.** Seed 2 at Y160, against `main`: every service and good the big races use is
  97-100 % covered, as before, and trade workers grow with the population (Shalador 16.2k people:
  162 healers, 72 smiths; on `main` 13k people: 130 healers, 61 smiths).
- **Speed:** about the same. Seed 1, 200 years: 3 min (`main` 3.5 min). Seed 2, 160 years: 2m44
  (`main` 2m18, with populations 20-40 % smaller). Seed 2 grows big races after Y120, so 200
  years of it take much longer than seed 1.
- Populations swing from run to run whatever the change, because the races share one random stream
  (see TRAVEL.md, One tile, one race). One seed says little about a single race.

## Not built yet

- Buildings on the map (sprites, one per tile).
- Settlement tiers that need buildings (a town needs a Granary and a Shrine).
- Buildings that wear out, burn or are taken in war.
- Harbours and docks (they need a coastal settlement), mines and quarries on the resource tile.
