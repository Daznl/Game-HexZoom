# Animals

The owner (2026-12-13): animals matching the real world, **native** to some lands and not others, so that a people without horses
or cattle has no riding or plough until it gets them. Few animals can be tamed, and keeping them has costs.

## Stages

1. **Wild animals** (built): native ranges, and hunting draws down real numbers.
2. **Herds:** domestication of the species a race has met; herds counted by settlement, fed, bred and slaughtered. Replaces the
   generic herds (which still give food, hides and wool with no animals). Carrying, ploughing, carts and riding need the right
   animal. Dogs from wolves.
3. **Trouble:** crop raids, predators taking stock, overgrazing, disease passed from animals, rats in stores.
4. **Seeing them:** animals on the map.

## Stage 1

**Species** (`sim/Core/MapData/Animals.cs`): 22, one bit each in `Block.animals`, with how fast the hunted ones grow back.

**Ranges** (`sim/Planet/Wildlife.cs`): each species arises in one or a few places that suit it (chosen by the world's seed) and
spreads over land: a step costs 1 through country that suits it, 3 where it can get by, 12 across country where it does not
live, and it never crosses water. Worked out from the world whenever it is loaded; the world file and its fingerprints are
unchanged. Painting land changes the ranges. `hexzoom animals --world FILE --out DIR` lists and draws them.

**Hunting** (`sim/Races/Settlements/Land.cs`), only on tiles with animals (square maps behave as before):

- A game tile holds `richness x 500` (was 20, when nothing was limited).
- A hunter brings home only what the tile gives: a full load while it is at least half full, less in proportion below that.
  Food choice and job priority use the thinned yield.
- It grows back at the mean rate of the species there (small game 0.9 a year, deer 0.5, bison 0.3, elephants 0.1).
- Under 2 % of full the last are gone. They come back only if a neighbouring tile with the same animals is wild or not hunted out.

**Seen in the game:** the inspector of a hex lists its wild animals while a history runs.

**Not yet:** predators, seals away from game tiles, and the species that are not hunted (junglefowl, wildcats, bees) have ranges
but do nothing until stages 2 and 3.
