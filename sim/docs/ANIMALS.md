# Animals

The owner (2026-12-13): animals matching the real world, **native** to some lands and not others, so that a people without horses
or cattle has no riding or plough until it gets them. Few animals can be tamed, and keeping them has costs.

## Stages

1. **Wild animals** (built): native ranges, and hunting draws down real numbers.
2. **Herds:** domestication of the species a race has met; herds counted by settlement, fed, bred and slaughtered. Replaces the
   generic herds (which still give food, hides and wool with no animals). Carrying, ploughing, carts and riding need the right
   animal. Dogs from wolves.
3. **Trouble:** crop raids, predators taking stock, overgrazing, disease passed from animals, rats in stores.
4. **Seeing them** (built early, at the owner's asking): animals on the map, animated.

## Stage 1

**Species** (`sim/Core/MapData/Animals.cs`): 22, one bit each in `Block.animals`, with how fast the hunted ones grow back.

**Ranges** (`dotnet/HexZoom.Core/Wildlife.cs`): each species arises in one or a few places that suit it (chosen by the world's seed) and
migrates over land into all the country that suits it or that it can get by in, however far. It stops at the sea and at a belt of
country it can't live in wider than 3 to 8 tiles (by species). They are part of the world, like resources: worked out from the
generated level 3 land when first asked for, so painting doesn't move them (painted water has none). The world file and its
fingerprints are unchanged. `hexzoom animals --world FILE --out DIR` lists and draws them.

**Hunting** (`sim/Races/Settlements/Land.cs`), only on tiles with animals (square maps behave as before):

- **Game wherever animals live:** the rich game tiles (about 6 % of land) hold what they held; all other land with a hunted
  species holds 5 points of thin game, soon hunted down.
- **Hunters give up poor ground:** under 0.4 of a full load of deer a job closes and its hunter goes back to other work, so a young
  people lives much on hunting and less as the game around it thins.
- **Species matter** (`Animals.All`): what a day brings home beside deer's 1 (small game 0.8, bison and cattle 1.4, elephants 1.6),
  and the chance a year that a hunter is killed (none for small game, 0.2 % deer, 1.2 % bison, 2.5 % elephants). A mixed tile takes
  the mean. Tools that cut accidents cut this too.

- A game tile holds `richness x 500` (was 20, when nothing was limited).
- A hunter brings home only what the tile gives: a full load while it is at least half full, less in proportion below that.
  Food choice and job priority use the thinned yield.
- It grows back at the mean rate of the species there (small game 0.9 a year, deer 0.5, bison 0.3, elephants 0.1).
- Under 2 % of full the last are gone. They come back only if a neighbouring tile with the same animals is wild or not hunted out.

**Seen in the game:** a hex's panel lists its wild animals (level 3 and inside), with or without a history.

**On the map** (`godot/animals.gdshaderinc`, display only): on level 4, close enough for things to stand up, about a third of
level 3 hexes show a herd of one species that lives there, on two or three of their small hexes; predators go alone. Solid shapes
like the trees. They graze, look up and walk a small ring, and stand still further off (under 40 pixels a hex). None on a deposit,
on a level 3 hex with a settlement, or where a history has hunted the game out (`FolkMap`, bit 6 of blue);
where it is under half full (bit 7) fewer small hexes show a herd, and one animal each. Trees keep clear of
them. Switch: **Animals** or F6. Wild bees are not drawn. Keep every shape within 0.5 of its hex's middle.

**Not yet:** predators, seals away from game tiles, and the species that are not hunted (junglefowl, wildcats, bees) do nothing
in the history until stages 2 and 3.

## Taming (first part of stage 2, built)

A people's animals at hand (`TechnologyManager.AnimalsAtHand`) are those that have lived on land its settlements work, plus herd
animals from contacts that know husbandry. Without a herd animal there is no husbandry; riding needs horses or camels; the wheel
cattle, buffalo, horses or asses; the plough cattle or buffalo; porters carry double only with a pack animal. Square maps, with no
animals, hold nothing back.

**Herds** are counted on each pasture since 2026-12-17 (`Races/Settlements/Herds.cs`, `docs/DECISIONS.md` 139-148).

**Not yet:** feed grown or stored for herds, herd yield by species, dogs.
