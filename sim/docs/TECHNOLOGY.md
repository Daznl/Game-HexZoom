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
| `ore` / `rareOre` | each worker on main ore / bonus ore |
| `luxury` | each worker gathering luxury resources (rare stones) |
| `build` | each builder |
| `explore` | each explorer |
| `community` | 0.25 per living person |
| `faith` | 0.03 per person, plus 15 per death and more while people go hungry |
| `contact` | 4 per race this race has met |

Each technology lists the activities that teach it (`learnedBy`, with weights). Every technology
the race could learn next gains `sum(activity × weight)` per day, times the race's research bonus.
When progress reaches the technology's cost, it is known and its effects apply at once.

On top of that:
- **Everyday insight.** Every available technology also gains 10 % of the day's `community`
  points, so a race whose land has (say) no ore still gets to Mining, just slowly. Technologies
  marked `"insight": false` don't: magic's roots (Crystal Lore, Arcane Metallurgy) need rare stones or
  ore, and governments only come from the race's way of life.
- **Learning from others.** A race meets another when its explorers see the other's territory, or by chance
  each month: likely when they share a territory, less likely when the territories are joined by land,
  and overseas only once it knows Sailing. After that it learns technologies the other knows at
  1/40 of the cost a year (more teachers help with diminishing returns; Barter, Currency,
  Trade Routes and similar raise it). A technology learned mostly this way is shown as "from the X".
- **Conditions.** Some technologies need a population (Agriculture 30, Writing 50, Monarchy 60,
  Feudalism 100) or a met race (Barter).
- **Governments are exclusive.** Despotism, Monarchy, Republic and Theocracy all become possible
  around the start of the Classical era, and each is taught by a different way of life (hunting and
  mining / settled farming / meeting other races / faith). The first one a race completes closes the
  others. Feudalism needs any one of Despotism, Monarchy or Theocracy.

Era costs (`TechnologyTree.EraCost`): 2,500 / 30,000 / 200,000 / 700,000 / 1,600,000. On the bundled
world, races reach Tribal within about 15 years of appearing, Ancient by year 55-75, Classical
by 130-165, and their first Feudal technology by 240-300. They are still learning at year 600. Use
`dotnet test Tests --filter TechnologyMonitor --logger "console;verbosity=detailed"` to see this.

## Effects

Effects add up across known technologies. Each is wired into the simulation:

| Key | What it changes |
|---|---|
| `foodYield`, `huntYield`, `woodYield`, `oreYield`, `allYield` | output of each gathering job (`ResourceManager.JobYield`) |
| `spoilage` | monthly food spoilage |
| `winterFood` | added to winter's food multiplier (0.2) |
| `poorHarvest` | chance of a poor harvest year |
| `disease` | everyday illness and epidemics; diminishing returns with a floor (see [DISEASE.md](DISEASE.md)) |
| `sanitation` | how big a town grows before it turns unhealthy |
| `contagion` | chance of an epidemic starting or spreading |
| `buildSpeed` | construction progress |
| `birthRate` | birth chance |
| `accidents` | accidental deaths |
| `research` | all technology progress |
| `diffusion` | learning from races met, and the chance of meeting them |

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
- Races rarely build a second town in the current simulation, so no technology needs towns
  (`minTowns` is supported but unused).
- Explorers seldom go out, so most races meet by chance rather than by exploring.
