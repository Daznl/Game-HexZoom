# Technology

Races are never asked to spend points on research. They learn technologies by doing things:
picking berries leads to baskets, paths and planting trees; hunting leads to tracking, leather,
clothing, tamed animals and husbandry; rare stones lead to magic; a growing population leads to
councils, chiefs and forms of government. The tree runs from the **Primal** era to **Feudal**
and stops there: no gunpowder or machines, but magic is in.

- Tree data: `Races/Technology/technologies.json` (91 technologies, embedded in the Races assembly)
- Engine: `Races/Technology/TechnologyTree.cs` (loading and checks), `TechnologyManager.cs` (per race)
- In game: the **Technology** tab (Tab key cycles Map / Races / Technology), and a Technology
  section on the Races tab
- Every technology in one table: [TECHNOLOGY_LIST.md](TECHNOLOGY_LIST.md) (generated)
- Next stage, turning `unlocks` into real buildings: [BUILDING_PLAN.md](BUILDING_PLAN.md)
- Diagram: `docs/technology-tree.drawio` (open in draw.io), picture in `docs/technology-tree.drawio.png`.
  Both, and the list, are generated from the JSON: `node tools/tech_tree_drawio.js`, then export with
  `draw.io.exe -x -f png -e -b 10 -o docs/technology-tree.drawio.png docs/technology-tree.drawio`.

## How a race learns

Every simulated day the race's activity is counted:

| Activity | Where it comes from |
|---|---|
| `food` | each worker gathering or farming food (main food jobs) |
| `hunt` | each worker hunting (jobs on bonus-food tiles, new in this stage) |
| `wood` | each worker on main or bonus wood |
| `ore` / `rareOre` | each worker on main ore / bonus ore (bonus-ore miners count for `ore` too) |
| `luxury` | each worker gathering luxury resources (rare stones) |
| `build` | each builder |
| `explore` | each explorer, 0.25 per fisher, 0.5 per merchant or carter |
| `fish` | each fisher (out on the water: teaches Rafts & Canoes and Sailing) |
| `community` | 0.25 per living person |
| `faith` | 0.03 per person, plus 15 per death and more while people go hungry |
| `contact` | 4 per race this race has met |
| trades | each craftsperson or servant: their trade's activity x 10 (a scribe's day teaches more than a labourer's) |

Each technology lists the activities that teach it (`learnedBy`, with weights). Every technology
the race could learn next gains `sum(activity × weight)` per day, times the race's research bonus.
When progress reaches the technology's cost, it is known and its effects apply at once.

**Practice (stage `tech-practice`, owner's rule):** a technology of era E advances only from work
done at era E-1. Primal technologies take any work. Each piece of work is done at some eras:

| Work | Eras it is done at |
|---|---|
| Gathering (food, fish, herds, hunting, wood, ore, rare ore, rare stones), exploring, dealing with other races | Primal, plus the era of every known technology that activity teaches (a farmer works with all the food technologies the race knows) |
| Building | Primal, plus the eras of the technologies the house being built needs (timber house: Tribal; stone house: Ancient; large house: Classical) |
| A trade | the eras of its known technologies and titles (Shaman: Tribal, Priest: Ancient) |
| Living together, faith (headcount, deaths) | Primal and Tribal only |

So berry pickers never push a Classical technology, and a race with no ore builds no stone houses
and never gets Mortar & Arches until it gets ore (raw-material trade is the planned next stage).
A race whose land has no ore at all stops at Copper Working. While a race has ore jobs open, about
2 % of its workers (at least 1) mine whatever the need (`JobManager.KeepMiners`), taken from the idle
or from other work that isn't food. Test: `Tests/PracticeTests.cs` (includes a check that every
technology can be reached).

On top of that:
- **Everyday insight.** Every available Primal or Tribal technology also gains 10 % of the day's
  `community` points. Later technologies need practice. Technologies
  marked `"insight": false` don't: magic's roots (Crystal Lore, Arcane Metallurgy) need rare stones or
  ore, and governments only come from the race's way of life.
- **Learning from others.** Races meet only through their scouts: a party that comes within 3 tiles
  of another race's settlement, or meets its scouts in the field and gets home with the news (see
  [EXPLORATION_AND_SETTLEMENTS.md](EXPLORATION_AND_SETTLEMENTS.md)). Overseas needs boats (Rafts for
  lakes and shallows, Sailing for the open sea). After that it learns technologies the other knows (only if it does some of the work one era below) at
  1/40 of the cost a year (more teachers help with diminishing returns; Barter, Currency,
  Trade Routes and similar raise it). A technology learned mostly this way is shown as "from the X".
- **Conditions.** Some technologies need a population (Agriculture 30, Writing 50, Monarchy 60,
  Feudalism 100) or a met race (Barter).
- **Governments are exclusive.** Despotism, Monarchy, Republic and Theocracy all become possible
  around the start of the Classical era, and each is taught by a different way of life (hunting and
  mining / settled farming / meeting other races / faith). The first one a race completes closes the
  others. Feudalism needs any one of Despotism, Monarchy or Theocracy.

Era costs (`TechnologyTree.EraCost`): 2,500 / 30,000 / 200,000 / 700,000 / 1,600,000. Seed 1 with
practice: Ancient 30-65 years after spawning, Classical 55-125, Feudal 135-185 for the
races with ore (none of the islet races gets there in 300 years). Use
`dotnet test Tests --filter TechnologyMonitor --logger "console;verbosity=detailed"` to see this.

## Effects

Effects add up across known technologies. Each is wired into the simulation:

| Key | What it changes |
|---|---|
| `foodYield`, `huntYield`, `woodYield`, `oreYield`, `allYield` | output of each gathering job (`ResourceManager.JobYield`); fields take `foodYield` in full, herds, game and fish with diminishing returns |
| `spoilage` | monthly food spoilage |
| `winterFood` | added to winter's food multiplier (0.2) |
| `poorHarvest` | chance of a drought, and how much it takes (by half the figure; `Shocks`) |
| `disease` | everyday illness and epidemics; diminishing returns with a floor (see [DISEASE.md](DISEASE.md)) |
| `sanitation` | how big a town grows before it turns unhealthy |
| `contagion` | chance of an epidemic starting or spreading |
| `buildSpeed` | construction progress |
| `birthRate` | birth chance |
| `accidents` | accidental deaths |
| `research` | all technology progress |
| `diffusion` | learning from races met |

Multipliers never go below zero. Warfare technologies currently reduce accidents and help hunting.

House sizes are not an effect: Huts & Shelters, Woodworking, Masonry and Mortar & Arches unlock bigger house types
(`Races/Buildings/buildings.json`), and Master Builders lets builders form companies. See `docs/HOUSING.md`.
There is no war in the simulation yet; they are ready for it.

## Editing the tree

Each entry in `technologies.json`:

```json
{ "id": "agriculture", "name": "Agriculture", "era": 2, "category": "Food",
  "requires": ["seed_gathering"],          // all of these
  "requiresAny": [],                         // and one of these, if any
  "minPopulation": 30, "minTowns": 0, "minContacts": 0,
  "exclusiveGroup": null,                    // e.g. "government"
  "insight": true,                           // false: only its own activities or other races teach it
  "learnedBy": { "food": 1 },
  "costFactor": 1,                           // times the era cost
  "effects": { "foodYield": 0.25 },
  "unlocks": ["Fields", "Farmers"],          // flavour text for now
  "description": "..." }
```

The loader rejects unknown ids, activities, effects and categories, and prerequisite cycles; the
tests check that no technology needs one from a later era. After editing, rebuild, regenerate the
diagram, and run the monitor to check pacing.

## Not done yet

- Saves still store only a summary; technology state isn't saved (nor is the rest of a race's state).
- `unlocks` are descriptions. Nothing yet builds baskets, roads, castles or mage towers. That is the
  next stage: see [BUILDING_PLAN.md](BUILDING_PLAN.md).
- No technology needs towns (`minTowns` is supported but unused).
