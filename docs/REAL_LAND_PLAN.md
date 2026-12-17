# Plan: land that develops by real rules

**Superseded by `docs/REAL_WORLD_PLAN.md` (2026-12-17), which also covers towns and cities and is written for orchestration. Kept for the record.**

Asked for by the owner (2026-12-17): a settlement starts from nothing, and after that follows real rules. Nothing appears everywhere
at once; things are built, cost resources and time, and stay until there is a real reason for them to go. Follows decision 101
(land is built and stays), which gave the costs; this plan gives the pace, the reasons and the consequences.

## The rules, from how early farming really worked

1. **Start from nothing.** The founding band has a shelter and what it carried. For the first year or two it lives on wild food (gathering,
   hunting, fishing), which needs nothing built. The first plot is cleared next to the huts. No ring of land ready for them.
2. **Land grows outward from the settlement, nearest first.** A household works what it can walk to and back in a day. Plots join up with
   the ones before them. Land further out waits for roads, carts, or a new hamlet there (not built yet).
3. **Clearing is slow labour, and labour is the limit.** One adult opens only a small plot a year with a digging stick or hoe; a plough team
   opens more; iron tools more again. So new land per year is capped by hands and tools, and the town's land grows about as fast as
   its people do (a few per cent a year), not in bursts.
4. **Expansion is paid for by surplus.** Clearing and fencing take people from food-getting and use seed and tools. A town expands in the
   years its stores are comfortable (a good harvest), and not while it is hungry, when it eats the seed corn and falls back on wild food.
5. **The calendar.** Clearing and fencing are done in the quiet seasons (autumn, winter). A plot cleared in winter is sown in spring and
   first harvested that autumn, at a reduced yield the first year.
6. **Clearing woodland gives wood**, and costs more labour than open ground. The wood pays for the fences (it is not conjured).
7. **Soil tires.** A field cropped every year gives less. It rests fallow (a third to a half of the land at any time), is dunged by
   herds on the pasture beside it, and recovers. A fallow field is **not** a ruin: it stays, resting.
8. **Herds are capital.** Pasture is only as good as the animals on it. They are bought (traded for or bred), grow slowly (about
   a tenth a year), can die of disease or cold, and give hides and wool as well as food.
9. **Camps are cheap and seasonal.** A hunting or gathering camp is poles, hides and drying racks: it costs almost nothing, and is
   only kept where the game keeps coming. It goes when the game does.
10. **Going to ruin takes years.** Land left unworked is first fallow, then scrub (about 5 years), then young forest (about 20),
    and only then is it truly lost. A town that comes back to scrub land clears it for a share of the cost of new land.
11. **Real causes of loss:** raids and war burn fields and kill herds; drought, flood (river tiles) and blight take a harvest; plague
    removes the hands; hunger drives people off the land; soil worn out by overuse; game hunted out; a mine worked out.
12. **Location matters.** Rich soil, river water and nearby wood make a place; poor land grows slowly and a town cut off from
    wood cannot fence. A lost field or herd is a real setback to that town and not to the race as a whole.

## Stages

Each stage is its own branch, checked by a 5-seed, 150-year run against the one before (people, extinctions, famines), and by
pictures at years 5, 15, 40 and 100 of the same town. The saves and loads test runs each time. Old saves are not kept.

1. **Pace and capital (rules 1 to 6).** Nothing built at the start but one plot. New land per year capped by hands and tools;
   built only after a comfortable year; cleared in the quiet seasons; first crop the next harvest at a lower yield; woodland clearing
   gives wood. Wild food carries a hungry town. Also: no more than one new slot a season per town while small.
2. **Soil and fallow (rule 7).** `TileStock.Soil` is used: yield falls with years of cropping, recovers fallow, and dung from the
   pasture helps. The picture shows fallow, tilled and sown differently.
3. **Herds as capital (rule 8).** Herd animals counted per pasture, grow, die, are traded, and are the thing that is "built".
   Removes the "herds from nothing" leak in the ledger.
4. **Decay and return to wild (rule 10).** Fallow, scrub, young forest, as states of the tile; rebuilding costs less than new.
   Ruins and scrub drawn.
5. **Shocks (rule 11).** Raids and war on land, drought, flood, blight, plague on the hands.
6. **Camps, fishing, logging, mines and quarries** under the same rules (a landing and boats for fishing; a shaft for a mine whose
   cost grows with depth).

## Already done (decision 101)

Fields, pasture and camps are a `Site` on the tile's stock, cost wood and worker-days, stand until unused for 3 years, then fall to
ruin a slot at a time; the picture reads the sites. Founding land is the best three plots, one slot each. What stage 1 changes:
the pace, the gate on surplus, the seasons and the first-harvest lag.

## Calibrating

Figures to match, so a world is judged against life and not by feel: land per person (a farming family fed from a few hectares),
population growth (under 1.5% a year over long spans), farmland growing with population, fallow share (a third to a half),
herd growth (about 10% a year). Where the sim's numbers differ, the figure is changed in `Sites.cs` and the reason logged in
`docs/DECISIONS.md`.

## Risks

- **A slower start may starve races.** Wild food has to carry them, so the run checks for extinctions each time.
- **Histories change again** at every stage. Reference histories are rewritten each time, and old saves are refused.
- **The picture format is full** (3 bits a small hex, all 8 values used). Fallow, scrub and ruin need a new part of the folk
  texture.
