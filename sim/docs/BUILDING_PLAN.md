# Next stage: Buildings and settlements

**Status:** housing done (stage `housing`, 2026-10-06, see `HOUSING.md`): house types in `Races/Buildings/buildings.json`, pay-as-you-build materials, need-based house building with no cap, builders that scale with population and building companies. The owner decided: no sprites for now (a tile is ~1 km, so buildings are data only), one tile per building later, mud huts for treeless races, ore kept with stone houses costing ore, new towns at 120 residents until settlement levels. Workplaces and civic buildings done (stage `buildings`, 2026-10-09, see `BUILDINGS.md`): every trade works in its own buildings (Smithy, Blacksmith's Forge, Infirmary, Temple, Mage Tower…), and settlements raise shrines, halls, walls and baths by tier (since package S3, by need: `docs/DECISIONS.md` 199-207). Not yet: buildings on the map, tiers that need buildings, fields, mines and docks. The catalogue below was the first draft; BUILDINGS.md has what was built. Written 2026-10-06, after the `technology-system` stage.
**Branch to use:** `buildings` (race-progression only; no map format change, so `map-generator/` and
`docs/DATA_CONTRACT.md` stay untouched).

## Goal

Technologies currently say what they "bring" (baskets, granaries, castles, mage towers), but nothing
gets built. This stage makes those real: each race decides what its towns need, builds it from
the materials it has, places it on a real map tile, and the building changes how the race lives.
What a race builds and uses then teaches it more, closing the "learn by doing" loop:

```
 activities ──teach──▶ technologies ──unlock──▶ buildings
     ▲                                              │
     └──────── workers use buildings ◀──────────────┘
```

When it's done you should be able to watch a village grow on the map: huts and a fire pit, then
drying racks and a granary, fields and pens, a stone shrine, a smithy, walls, and, for some races,
a keep or a mage tower.

## Where things stand (what this stage starts from)

| Today | Problem it causes |
|---|---|
| The only building is a **house** (`Building.BuildingFunction.House`). | Nothing else to build. |
| A house needs **1,000 wood** in store before work starts (`BuildingManager.DetermineBuildingToBuild`). | Races with no trees in reach (e.g. Elizabeth, Elsie on the bundled world) never build a house after their first 5. |
| Houses belong to a town but have **no tile**. | Nothing appears on the map except the spawn marker. |
| `Town.TownLevel` is always 1 (max 10 houses). | Towns stop building at 10 houses, however many people they hold (300-500 by year 300 with technology), so the `build` activity stays under ~700 builder-days in 600 years for every race on the bundled world. Towns never grow. A second town is only founded when every town is full **and** an exploration has finished, which almost never happens. |
| `BuildingType` has `SpawnPoint`, `Town`, `Road`; only `SpawnPoint` has a sprite. | Map overlay can't show buildings. |
| Construction speed = builders × stamina; wood is consumed by builders each day. | Fine to keep, but needs to handle other materials. |
| Technology `unlocks` are plain text. | No link between a technology and what it lets a race build. |

## Design

### 1. Building definitions (data, like technologies)

New file `Races/Buildings/buildings.json`, embedded like `technologies.json`, loaded and checked by a
`BuildingCatalogue` (unknown technology ids, effects, materials or placement rules are rejected).

```json
{ "id": "granary", "name": "Granary", "category": "Food",
  "requires": ["granaries"],                 // technologies
  "townLevel": 1,                            // smallest settlement that may build it
  "cost": { "wood": 300, "stone": 100 },     // or alternatives, see Materials
  "labour": 2000,                            // builder-days of stamina
  "placement": "nearTown",                   // see Placement
  "maxPerTown": 2,
  "effects": { "spoilage": -0.15, "storage": 0.5 },
  "jobs": [],                                // workers it employs, see Jobs
  "teaches": { "food": 0.2 },                // activity it adds each day it stands
  "sprite": "Granary",
  "description": "..." }
```

Technologies keep their small race-wide bonuses; buildings carry the larger, local ones. Each
technology's `unlocks` text will be replaced by (or checked against) the buildings that list it in
`requires`, so the Technology tab can say "Brings: Granary (2 built)".

### 2. Materials

| Material | From | Notes |
|---|---|---|
| **Wood** | main and bonus wood jobs | as today |
| **Stone** | main ore jobs and quarries | rename/split today's `Ore`: quarrying stone is available everywhere hills or mountains are in reach |
| **Metal** | smelting ore at a smelter/forge | needs ore plus wood/charcoal |
| **Thatch & mud** | any food-gathering land, free | so treeless races can still build huts and shelters |
| **Hides** | hunting | tents, leather, tanner |
| **Rare stones** | luxury resource jobs | magic buildings only |

A building can list **alternative costs** (`"cost": [{ "wood": 200 }, { "stone": 150 }, { "thatch": 50 }]`),
and a town uses the first it can pay. That fixes the "no trees, no houses" dead end: a desert or
plains race builds mud-brick and stone, a forest race timber.

Materials are paid as construction progresses (as wood is today), not up front, so a building can
start with an empty store and wait for deliveries. The "wait for 1,000 wood" gate goes.

### 3. Placement on the map

Every finished building occupies one tile of `GameManager.mapBuildings` (no change to the map file;
the building overlay already exists). Rules, checked against the loaded `Block`s:

| Rule | Meaning |
|---|---|
| `nearTown` | free land tile within the town's radius (starts at 2, grows with town level) |
| `onResource:ore` / `:wood` / `:luxury` | on a tile with that resource (mine, lumber camp, crystal shrine) |
| `coast` | land tile next to sea or lake (fishing camp, dock, harbour) |
| `river` | river tile bank (watermill, tannery) |
| `field` | lowland or land, not forest (fields, pasture, orchards) |
| `high` | hill, highland or mountain (watchtower, keep, quarry) |
| `edge` | ring around the town (palisade, walls; drawn as a ring of wall tiles) |

Tiles are scored (distance to town, terrain preference from `RacePreference`, not already built),
and the best is taken, deterministically for a given seed.

### 4. What gets built: the town planner

Monthly, each town without a full building queue scores every building it may build
(technology known, town level, `maxPerTown`, a legal tile exists, materials obtainable) by **need**:

| Need signal (already in the simulation) | Favours |
|---|---|
| people per house above comfortable | huts, houses, stone houses |
| hunger / days of food < 180 / poor harvest | fields, granary, fishing camp, pasture, mill |
| spoilage losses | drying racks, storage pits, granary |
| disease deaths | herbalist, physician, bath house, healer's hall |
| accidents / (later) raids | palisade, walls, watchtower, keep |
| faith activity high | shrine, temple, monastery |
| contacts > 0 | trading post, market, road, dock |
| race's main activities | buildings that boost them (hunting race → hunting lodge, tanner) |

Score = need × effect size ÷ cost, plus a small preference for the race's land type. Housing keeps
its priority when people are homeless. At most one big project per town at a time, plus houses.

### 5. Settlement levels

| Level | Name | Needs | House cap | Radius |
|---|---|---|---|---|
| 1 | Camp | (start) | 10 | 2 |
| 2 | Village | 25 people, a hearth, Kinship & Clans | 30 | 3 |
| 3 | Town | 60 people, a granary, Chiefdom | 60 | 4 |
| 4 | City | 120 people, walls or a keep, Code of Laws | 120 | 5 |
| 5 | Seat (capital) | the race's government building (palace, senate, high temple, warlord's hall, manor) | 200 | 6 |

Levelling replaces the fixed `townHouseMax` table. A full town founds a new settlement (as now), but
the trigger no longer waits for an exploration: explorers are sent when a town nears its cap.

### 6. Jobs and the learn-by-doing loop

Some buildings employ workers (`"jobs": [{ "resource": "food", "count": 4, "yield": 1.3 }]`):
a fishing camp adds fishing jobs, a mine adds mining jobs on its tile, a smithy turns ore into
metal, a temple employs priests (faith), a library scribes (community). These count as activity
exactly like gathering jobs, so building a temple speeds faith technologies and a smithy speeds
metalworking. `teaches` adds a small passive amount for buildings without workers.

### 7. Building catalogue (first draft)

Costs and effects are starting points for tuning, written with the existing effect keys plus three
new ones: `storage` (food cap before spoilage), `localYield` (gathering jobs within the building's
radius) and `defence` (for later warfare; for now it lowers accidents).

| Era | Building | Needs technology | Cost (alternatives) | Placement | Effect |
|---|---|---|---|---|---|
| Primal | Hut | Huts & Shelters | wood 50 / thatch 40 | nearTown | +2 housing |
| Primal | Fire pit / Hearth | Fire | wood 20 | nearTown | -10% disease in town, winter food +5% |
| Primal | Spirit stone | Animism | stone 20 | nearTown | teaches faith |
| Tribal | Storage pit | Basket Weaving | thatch 30 | nearTown | storage +20%, spoilage -5% |
| Tribal | Drying racks | Smoking & Drying | wood 40 | nearTown | spoilage -10%, winter food +5% |
| Tribal | Fishing camp | Fishing | wood 60 | coast | 3 fishing (food) jobs |
| Tribal | Hunting lodge | Tracking | wood 80 / hides 40 | nearTown | hunting localYield +15% |
| Tribal | Tanner | Hide Tanning | wood 60 | river or nearTown | turns hunting into hides; teaches hunt |
| Tribal | Herbalist's hut | Herbal Medicine | thatch 40 | nearTown | -15% disease |
| Tribal | Shaman's hut | Shamanism | thatch 40 | nearTown | 1 shaman (faith) job |
| Tribal | Burial ground | Burial Rites | - | field | -5% disease, teaches faith |
| Tribal | Palisade | Palisades | wood 400 | edge | defence; -15% accidents |
| Tribal | Canoe landing | Rafts & Canoes | wood 80 | coast | exploration over water |
| Tribal | Council lodge | Tribal Council | wood 200 / stone 150 | nearTown | town level 2 requirement alternative; teaches community |
| Ancient | Fields | Agriculture | labour only | field | 4 farming jobs at +30% |
| Ancient | Orchard | Orchards & Tree Planting | labour only | field | food + wood jobs |
| Ancient | Pasture / pens | Animal Husbandry | wood 150 | field | 3 herding (food) jobs, hides |
| Ancient | Granary | Granaries | wood 300 / stone 250 | nearTown | storage +50%, spoilage -15% |
| Ancient | Kiln | Pottery | stone 80 | nearTown | spoilage -5%; needed for smelter |
| Ancient | Irrigation ditches | Irrigation | labour only | river | fields within radius +15% |
| Ancient | Quarry | Mining | labour only | high | stone jobs |
| Ancient | Mine | Mining | wood 150 | onResource:ore | ore jobs at +25% |
| Ancient | Smelter | Copper / Bronze Working | stone 200 | nearTown | ore → metal |
| Ancient | Stone house | Masonry | stone 150 | nearTown | +4 housing, -5% disease |
| Ancient | Stone circle / shrine | Ritualism | stone 200 | high or field | 2 ritualist (faith) jobs |
| Ancient | Chief's longhouse | Chiefdom | wood 500 / stone 400 | nearTown | town level 3 requirement; +5% build speed |
| Ancient | Trading post | Barter | wood 200 | nearTown or coast | +25% learning from others |
| Ancient | Dock | Sailing | wood 400 | coast | overseas contact, fishing +20% |
| Ancient | Crystal shrine | Magic Stones | stone 200, rare stones 50 | onResource:luxury | 2 crystal-cutter (luxury) jobs |
| Classical | Smithy / forge | Iron Working | stone 300, metal 50 | nearTown | ore localYield +20%, tools: all gathering +5% |
| Classical | Workshop | Carpentry | wood 300 | nearTown | build speed +15% |
| Classical | Paved road | Roads | stone 50 per tile | between towns | gathering +5% along it; draws `Road` overlay |
| Classical | Library / scriptorium | Writing | stone 400 | nearTown | 2 scribe (community) jobs, research +10% |
| Classical | Temple | Priesthood | stone 600 | nearTown | 3 priest (faith) jobs |
| Classical | Physician's house | Physicians | stone 200 | nearTown | -20% disease |
| Classical | Brewery / tavern | Brewing | wood 250 | nearTown | births +5% |
| Classical | Stable | Horseback Riding | wood 300 | field | exploration speed, hunting +5% |
| Classical | Barracks | Bronze / Iron Weapons | stone 400 | nearTown | defence (warfare later) |
| Classical | Stone walls | Fortifications | stone 1500 | edge | defence; -20% accidents; town level 4 alternative |
| Classical | Market | Currency | stone 500 | nearTown | +25% learning from others, all gathering +5% |
| Classical | Seat of rule | Despotism / Monarchy / Republic / Theocracy | stone 2000, metal 200 | nearTown | warlord's hall / palace / senate / high temple; town level 5 |
| Classical | Mage circle | Elemental Magic | stone 300, rare stones 100 | high | 2 mage (luxury + faith) jobs |
| Classical | Healer's hall | Healing Magic | stone 300, rare stones 50 | nearTown | -30% disease |
| Classical | Arcane forge | Arcane Metallurgy | stone 400, metal 100 | onResource:ore | rare ore jobs at +30% |
| Feudal | Manor | Feudalism | stone 1200 | field | fields within radius +20% |
| Feudal | Keep / castle | Castles | stone 4000, metal 200 | high | defence; town level 5 alternative |
| Feudal | Watermill / windmill | Water & Wind Mills | wood 600, stone 300 | river / high | fields within radius +15% |
| Feudal | Guild hall | Guilds | stone 1000 | nearTown | all gathering +10% in town |
| Feudal | Monastery | Monasteries & Scholars | stone 1500 | high or field | research +15%, 3 monk (faith + community) jobs |
| Feudal | Blacksmith | Steel & Blacksmithing | stone 300, metal 100 | nearTown | ore +15%, defence |
| Feudal | Harbour | Navigation | stone 1200, wood 600 | coast | overseas contact ×2 |
| Feudal | Alchemist's lab | Alchemy | stone 400, rare stones 100 | nearTown | -15% disease |
| Feudal | Enchanter's workshop | Enchanting | stone 400, metal 100, rare stones 150 | nearTown | all gathering +10% |
| Feudal | Mage tower | Arcane Orders | stone 2500, rare stones 300 | high | research +20%, 3 mage jobs |
| Feudal | Warded walls | Warding Magic | upgrade of stone walls, rare stones 300 | edge | defence; -20% disease, -20% accidents |

### 8. On screen

- **Map:** each building's sprite on its tile (TileMapLayer `Buildings`, already used for the spawn
  marker); walls and roads as connected tiles. Sprites: placeholder icons first; PixelLab (MCP is
  connected) can generate a matching 16/32 px set once the list settles.
- **Tile inspector:** building name, race, town, what it does, workers.
- **Races tab:** new "Settlements" section: towns, level, buildings, what's under construction.
- **Technology tab:** "Brings" lists real buildings with how many are built.
- New **Town** view (click a town on the map): its buildings, queue, need scores (why it chose what it
  is building). This is the main debugging tool for the planner.

### 9. Saving

Saves are still summaries. Saving buildings (and technologies, and characters) properly is a separate
stage; this one should keep building state in plain classes so it can be serialised later.

## Build order (phases, each committed on the branch and tested)

| # | Phase | Done when |
|---|---|---|
| B1 | **Catalogue and materials.** `buildings.json`, `BuildingCatalogue` (load + validation), material types (stone, thatch, hides, metal, rare stones), alternative costs, pay-as-you-build. Houses moved into the catalogue. | Tests load and validate the catalogue; treeless races build huts in the 600-year monitor. |
| B2 | **Placement.** Placement rules, tile scoring, buildings on `mapBuildings`, town radius. | Tests: each rule picks a legal tile; nothing overlaps; same seed gives the same layout. |
| B3 | **Town planner.** Need signals, scoring, queue; replaces `DetermineBuildingToBuild`. | Monitor shows sensible orders (huts → hearth → storage → fields → granary…), differs by race. |
| B4 | **Effects, jobs and teaching.** Building effects into the existing hooks plus `storage` / `localYield` / `defence`; building jobs counted as activities. Rebalance tech costs so eras land roughly where they do now. | Monitor: populations stable, era timings within ±25 % of today's. |
| B5 | **Settlement levels and expansion.** Levels, radius, house caps; expansion without waiting for explorers. | Races found second towns in the 600-year monitor. |
| B6 | **On screen.** Sprites, tile inspector, Settlements section, Technology "Brings", Town view. | Smoke-test screenshots show a grown village; owner checks it in the game. |
| B7 | **Docs and diagram.** `docs/BUILDINGS.md`, generated building list, buildings added to the draw.io tree (a second page). | Docs match the data. |

## Decisions for the owner before/while building

1. **Sprites:** placeholders first, then PixelLab-generated art, or hand-drawn?
2. **One tile per building**, or bigger buildings (castle 2×2)? The plan assumes one tile.
3. **Decay and destruction:** should buildings age, need repairs, or be lost when a town empties?
4. **Player (god) influence:** for now the races decide everything. Should the player later be able to
   bless/curse buildings or towns?
5. **Rename `Ore` to `Stone`**, or keep ore and add stone as a separate material (plan assumes split)?
