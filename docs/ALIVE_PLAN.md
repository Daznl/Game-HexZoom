# Plan: a world that looks lived in

Asked for by the owner (2026-12-13): cities of different tiers, docks, taverns along roads, real roads and bridges; to see hunters,
farmers, travelling carts, "everything". Stage 1 is built; stage 2 is next.

## Rules

- What is on screen comes from the history: no carts where nobody trades, no castle where none was built.
- Display only, so histories and saves stay as they are. Anything that changes the simulation is marked.
- **A hex stands for a region** (the owner: populations are huge, show only significant things). A level 4 hex shows what that
  country is used for, not each person or job in it. Something shows only when enough of the history is behind it.
- Level 4 is the closest view for now. Closer may come later; nothing here is built for it.
- Calm map art: close up is busy where people are, quiet elsewhere. Levels above reflect the small hexes.

## What the simulation already has

| Thing | State today |
|---|---|
| Walkers, porters, caravans, scouts | Tracked with a position each day; **not drawn**. They move in straight lines. |
| Settlement tiers | Camp, village, town, city, great city; drawn as flat pictures. |
| Buildings | Huts to stone houses, tavern, marketplace, mill, granary, smithy, temple, castle, walls, landing, harbour, and more; not drawn. |
| Work on the land | Farmers, hunters, fishers, woodcutters, miners, herders, each on a known hex; drawn since stage 1. |
| Roads | Laid between settlements, four grades; drawn as flat lines with plank bridges. |
| Wayside inns | **Do not exist.** Taverns are only inside settlements. |

## Stages

Each ends with pictures for the owner to judge, and is its own branch.

1. **Working regions** (built, decisions 98-99, waiting on the owner's verdict). Each small hex that is put to use shows one thing: farmland (built), hunting grounds (a hunting camp,
   drying racks), logging (stumps, log piles), mines and quarries, pasture (fences, tame herds), fishing grounds (boats).
2. **Settlements.** Five tiers, from a camp of tents to a walled great city spread over up to seven small hexes, with only the
   landmarks that matter: walls, market, temple, castle, mill. Roofs in the race's colour.
3. **Roads and bridges.** Trail, cart road, paved road, trade route, from small hex to small hex, with timber and stone bridges.
4. **Docks and ships.** Landings and harbours where the history has built them, and ships on voyages.
5. **Trade on the move.** Caravans on the busy routes (carts, then wagons), and settlers setting out to found a place. Not single
   walkers, porters or scouts.
6. **Wayside inns** on long trade routes, far from any settlement. They do not exist in the history, so display only; making them
   matter changes the simulation and is a separate decision.

## How it is built and checked

- Shapes traced in the shader, as trees, animals and farmhouses are, so they hide behind hills and turn with the view.
- **Main risk: frame time**, with many things on screen. Stage 1 measures it; if it is too slow, shapes become flat sprites.
- Checks to match the change: build, pictures from one saved year-130 history (no replay), frame time. The long game test and sim
  tests only before a stage is merged.
