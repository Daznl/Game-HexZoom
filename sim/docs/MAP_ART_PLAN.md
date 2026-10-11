# Map art plan: a beautiful world map

Status: **plan + pilot only** (branch `map-art`, 2026-10-11). Nothing in the game has changed yet.

Today every tile is one flat 20 px colour square (`MapRenderer.cs`), with resource icons, river
and road pieces, and settlement icons blended on top. This plan replaces that with pixel-art
terrain whose types merge into each other, plus rivers, roads, forests, mountains and towns
drawn as part of the landscape.

Scope: renderer and art only (`race-progression/Game`). The data contract does not change, the
map generator is not touched, and the simulation sees nothing (runs stay byte-identical). The
standalone generator viewer keeps its flat colours.

![today](map-art/current-look.png)

## 1. What others do, and what we take from it

| Technique | Who | What it gives | Cost |
|---|---|---|---|
| **Blob / 47-tile autotiling** | RPG Maker, many indies | A tile per pattern of 8 neighbours | 47 tiles for **each pair** of terrains |
| **Edge + corner overlays with precedence** | Wesnoth, the *Artifact* article (gamedev.net r934) | Each terrain has a rank; where two meet, the higher one draws its edge over the lower. Base first, then transitions lowest rank first. Rank is chosen by what *looks* best overlapping, not strictly by height | 32 pieces per terrain; handles any number of terrains |
| **Dual grid (corner / Wang tiles)** | Oskar Stålberg (Townscaper), jess::codes, Godot plugin TileMapDual | Draw tiles on a grid shifted half a cell, so each drawn tile sits where 4 data cells meet and reads their 4 terrains as its corners. Only **16 tiles** per pair, and corners round off naturally | 16 tiles per layer; for >2 terrains, one layer per terrain (TileMapDual's own advice) |
| **Props on top, y-sorted** | Civilization, Dorfromantik, fantasy map makers (Inkarnate) | Forests, mountains and towns are sprites taller than a tile that overlap the row behind them; this is most of what makes a map look "drawn" rather than "tiled" | One set of sprites per biome |
| **Rivers and roads as lines, not tiles** | Civ VI, Inkarnate, most strategy maps | Smooth curves that widen downstream, independent of the terrain under them | Code, not art |

**Our choice:** dual grid + precedence layers for the ground, props for everything that stands
up, lines for rivers and roads. PixelLab's `create_topdown_tileset` produces exactly a dual-grid
set: 16 tiles chosen by their NW/NE/SW/SE corners (`lower` / `upper`).

## 2. Which terrain wins (the merging rule)

Every terrain gets a **rank**. Each rank is its own drawing layer. A layer is drawn on every
data cell whose terrain is that rank **or higher** (on its chain, below), using the 16-tile set
of "this terrain over transparent". Layers are drawn lowest rank first, so a higher terrain
always lays its edge over a lower one.

A tile next to **land, lowland and hill** therefore needs no three-terrain tile: the lowland
layer draws, then land over it, then hill over that. Each layer only ever knows "me / not me",
so 16 tiles per terrain cover every mix. (In the bundled world 175 of 9,801 corners touch three
or more terrains; with layers they need nothing special.)

Rank, low to high (chosen so that higher ground overlaps lower, and wetter overlaps nothing):

| Rank | Terrain | Sits on (chain parent) | Most common lower neighbour (bundled world) |
|---|---|---|---|
| 0 | Deepwater | - (fills the whole map) | - |
| 1 | Water | Deepwater | Deepwater 752 |
| 2 | Shallowwater | Water | Water 668 |
| 3 | Sand | Shallowwater | Shallowwater 604 |
| 4 | Swamplowland | Sand | Highland 113 (sic), Swamp 58, Shallow 32 |
| 5 | Lowland | Sand | Shallowwater 10, Sand 5 |
| 6 | Swamp | Swamplowland | Swamplowland 58 |
| 7 | DryLand | Sand | Sand 101 |
| 8 | Land | Lowland | Sand 313, Lowland 137 |
| 9 | Hill | Land | Land 218 |
| 10 | Highland | Hill | Hill 83 |
| 11 | Mountain | Highland | Highland 100 |
| 12 | Peak | Mountain | Mountain 36 |

**Chains, not just ranks.** A layer is drawn on a cell only if that layer is in the cell's
chain (itself, its parent, its parent's parent ...). So Land draws Land, Lowland, Sand and the
water layers under it, but not Swamp or DryLand. Two reasons:

- **No holes.** Wherever two terrains meet, the layer of their closest shared ancestor is drawn
  under both, so a gap between their edges shows something sensible (sand between dry land and
  highland), never deep water.
- **No needless bands.** Terrains on other branches don't stack their edges under you.

On the main chain a steep coast (Highland straight onto shallow water, 33 times in the bundled
world) still stacks sand, lowland, land and hill edges under the highland edge, which reads as a
terraced shore. The pilot (phase 1) checks how that looks; if it is noisy, a layer is skipped at
a vertex more than two ranks below the cell's own terrain.

**Elevation reads through shadow.** Light comes from the north-west. Flat transitions (water,
sand, lowland, land, swamp, dry land) have no lip. Raised ones (hill, highland, mountain, peak)
get a soft darker edge on their south and east side, so the eye reads height from the order.

## 3. How the ground is drawn

- **Grid:** tiles become **32 px** (`MapRenderer.TileSize` 20 -> 32; the bundled 100x100 world
  is 3,200 px). 32 px gave much richer edges than 16 in the pilot.
- **Dual grid:** each terrain layer is a `TileMapLayer` offset by half a tile, with
  `(size + 1)^2` cells. Drawn tile `(i, j)` reads the four data cells around it as corners;
  outside the map counts as Deepwater. Data cells stay where they are, so selection, the tile
  inspector, settlements and roads keep their coordinates; a cell's centre is a vertex of the
  dual grid and always shows that cell's own terrain.
- **Cut-out:** PixelLab sets have an opaque lower terrain. A one-off tool (from the pilot
  script) makes the lower part transparent: a pixel is lower when its colour appears in the
  pure lower tile and not in the pure upper tile. In the pilot this left **0 ambiguous pixels**
  in 16 tiles. The cut sheets are committed as PNGs; nothing is cut at runtime.
- **Breaking repetition:** a scatter layer of small decals (tufts, flowers, pebbles, shells,
  reeds) placed by a hash of the cell, and a very low-frequency brightness noise (about +-4 %)
  over the terrain layers. Both are deterministic per world.
- **Biome variants (later):** Sand in a Desert territory uses a dune set; land in an Island
  territory a lusher set. Territory biome is already in the contract.
- **Minimap:** keeps its own colours, sampled from each set's pure tile.

## 4. Rivers

The contract gives each river block its previous/next/merge directions and `internalRiverNumber`
(its position along the river). Drawn in code, not tiles:

1. Build each river's centre line through its cell centres, following `nextDirection`;
   tributaries join at the merge directions.
2. Smooth with Chaikin corner-cutting (two passes) so bends curve inside the tile.
3. Width grows from 3 px at the source to 8 px at the mouth (by position along the river), and a
   tributary widens the river below the confluence.
4. Rasterise into one image at map resolution: dark 1 px bank, body in the Shallowwater colour,
   a lighter highlight line. Colours come from the terrain sets, so rivers match the lakes.
5. The mouth runs half a tile into the water it reaches and fades out; a source starts as a
   small spring dot.
6. Optional later: a gentle scrolling-highlight shader.

The old river pieces (`RiverSprites/`) and `RiverSpriteManager` stay for the road shapes until
roads move over, then go.

## 5. Roads and bridges

Same line approach from `GameManager.roadLinks`: smoothed centre lines, a 3 px packed-earth
track with a darker edge, drawn above rivers and below settlements. Where a road crosses a river
cell, a **bridge** prop is placed (horizontal or vertical variant). A ford (shallow crossing)
variant for roads before Construction is possible later. Road pieces in `RoadSprites/` go away.

## 6. Things that stand up (props)

One `y-sorted` prop layer above the ground, rivers and roads. Props are anchored at the bottom
centre of their cell and may be taller than a tile, so a forest's back row tucks behind the row
in front.

| What | Where (data) | Art |
|---|---|---|
| **Forests** | `hasWood` / `hasBonusWood` | 3-5 tree sprites per wood tile, kind by terrain: broadleaf (Land, Lowland), conifer (Hill, Highland, Mountain), palm (Sand, Island), mangrove/dead (Swamp), acacia (DryLand). Bonus wood = denser cluster |
| **Mountains** | Mountain, Peak | One rocky mountain sprite per cell (48x48, overlaps north); Peak has snow. 4 variants each |
| **Hills** | Hill, some Highland | Low grassy mound sprites, sparse (1 per cell, about 60 % of cells), so hills read without hiding the ground |
| **Ore** | `hasMainOre` / `hasBonusOre` | Rock outcrop with metal glints |
| **Food** | `hasBonusFood` | Berry bushes / wild wheat on land, fish shoal in water |
| **Luxury** | `hasLuxuryResource` | Small crystal / gem cluster |
| **Settlements** | `BuildingInfo.BuildingSprite` | Regenerated at 32 px for Camp, 48 px for Village, Town; 64 px for City, Great City; a race-coloured banner sprite above (tinted per race), capital = gold banner. They hide the props of their own cell |
| **Worked land (later)** | farmed tiles of a settlement | Field patches (crop rows) around towns |
| **Race borders (later)** | settlement land | Dotted race-coloured line along the edge |

The current icon overlays remain available as a **Resources** toggle in the map view, because
gameplay needs to see them at a glance.

## 7. PixelLab: how to prompt every generation

Measured in the pilot: `create_topdown_tileset`, standard mode, 32 px, returns 16 tiles in about
100 s and costs 1-4 generations. The account has ~2,000 generations this cycle; the whole plan
needs roughly 150-250 including retries.

**Settings for every terrain set:** `mode "standard"`, `tile_size 32`, `view "high top-down"`,
`outline "lineless"` (outlines make the grid visible), `shading "basic shading"`,
`detail "medium detail"`, `transition_size 0.25` (0.5 for the shore). Describe *ground texture
only*: no trees, no rocks bigger than 2 px, no buildings, since props come separately. Say
"flat, no cliff, no raised edge" for flat transitions (the pilot beach grew a brown lip without
it). **Chain** each set to its parent: pass the parent's `upper` base tile id as
`lower_base_tile_id`, so the shared terrain looks the same in both sets.

Generation order follows the chain: 1, 2, 3, then the rest (independent ones in parallel).

| # | Layer | lower_description (chained from) | upper_description | transition_description |
|---|---|---|---|---|
| 1 | Water | deep dark navy ocean water, faint long swells | open ocean water, mid blue, small wave glints | soft gradient between blues, no foam |
| 2 | Shallowwater | (#1 upper) | shallow turquoise water over a pale sandy seabed, gentle ripples | lighter blue fading to turquoise |
| 3 | Sand | (#2 upper) | warm golden beach sand, fine grain, a few tiny pebbles, flat | wet darker sand with a thin white foam line, flat, no cliff (size 0.5) |
| 4 | Swamplowland | (#3 upper) | murky olive marsh, shallow brown-green water between reed clumps, flat | muddy wet bank, no cliff |
| 5 | Lowland | (#3 upper) | soft light-green meadow grass, short, damp, flat | sparse grass tufts on sand, flat, no cliff |
| 6 | Swamp | (#4 upper) | dark boggy ground, moss and mud, small dark pools, flat | moss creeping into marsh water |
| 7 | DryLand | (#3 upper) | cracked dry ochre earth with sparse dead grass, flat | sand blowing over dry earth, flat |
| 8 | Land | (#5 upper) | lush green grassland, medium-short grass, natural variation, flat | meadow grass blending into darker grass, flat, no edge |
| 9 | Hill | (#8 upper) | rolling darker green grass on gentle slopes, soft light from the north-west | low grassy rise with a soft shadow on the south side |
| 10 | Highland | (#9 upper) | rough upland heath, olive grass with heather and small grey stones | stony grassy ridge, darker on the south side |
| 11 | Mountain | (#10 upper) | bare grey-brown rock, fractured slabs and scree | rocky ledge with a shadow on the south side |
| 12 | Peak | (#11 upper) | snow and ice over grey rock, bright white with blue shadows | snow line thinning over rock |

After all twelve: one `reduce_colors` call with **all twelve sheets together** (a 128x128 sheet
each, within the 512x512 limit) to put them on one shared palette, then feed that palette strip
to `reduce_colors` for every prop afterwards. Keep the palette PNG in the repo.

**Props:** `create_map_object` with **style matching**: pass a 128x128 crop of the rendered
terrain where the prop will stand as `background_image` (oval inpainting 0.5), so the prop
comes out in the terrain's palette and light. Settings: `view "high top-down"`,
`outline "selective outline"` (props need to separate from the ground), `shading "basic shading"`,
`detail "medium detail"`. Ask for a transparent background and the object only.

| Prop | Canvas | Prompt (one generation per variant) |
|---|---|---|
| Broadleaf trees x4 | 32x40 | "cluster of 2-3 round broadleaf trees, top-down map style, light from north-west, shadow to the south-east" |
| Conifers x4 | 32x40 | "cluster of 3 dark green pine trees, ..." (same tail) |
| Palms x3 | 32x40 | "two leaning palm trees, ..." |
| Swamp trees x3 | 32x40 | "gnarled mangrove tree with roots in water, ..." |
| Acacia x3 | 32x40 | "flat-topped acacia tree, sparse, ..." |
| Mountain x4 | 48x48 | "single rocky grey-brown mountain, top-down strategy map icon, light from north-west" |
| Snowy peak x3 | 48x56 | "tall mountain with a snow cap, ..." |
| Hill mound x3 | 32x24 | "low rounded grassy hill, soft shading, ..." |
| Ore outcrop x2 | 32x32 | "small grey rock outcrop with copper and iron glints" |
| Berry bushes / wild wheat x2 | 32x32 | "patch of wild berry bushes" / "patch of wild golden wheat" |
| Fish shoal x2 | 32x32 | "small shoal of silver fish under clear water, seen from above" (on a water crop) |
| Gems x2 | 32x32 | "small cluster of glowing purple crystals among rocks" |
| Bridge x2 | 32x32 | "small wooden plank bridge crossing a river, horizontal" / "... vertical" |
| Settlements x5 | 32 to 64 | "nomad camp of 3 hide tents and a campfire", "small village of 4 thatched cottages around a well", "market town of timber houses with a church and a low wall", "walled stone city with towers and red roofs", "great walled city with a keep, cathedral and many roofs" |
| Banner | 16x24 | "small white pennant flag on a pole" (tinted per race in code; capital uses a gold one) |

Decals for the scatter layer: one `create_tiles_pro` call per biome with numbered tiles and
`style_images` = that terrain's pure tile, e.g. "1). small grass tuft 2). three tiny white
flowers 3). two small pebbles 4). a fallen leaf cluster", then cut to transparent with the same
tool.

**Free tools for fixing:** `pixelart_workbench` (exact pixel edits) for small repairs instead of
regenerating; `inpaint_image` for a single bad tile.

Pilot results so far (in `map-art/`): `pilot-beach32-sheet.png` (set #3 at 32 px, tileset
`74bb1ec7-0e5a-4082-93b4-16edf1b0cadf`) and `pilot-coast.png` (that set on the bundled world's
coast at x 18-47, y 28-51, dual grid, any land = sand).

![pilot coast](map-art/pilot-coast.png)

## 8. Phases

Each phase ends with a preview PNG of the same crops of the bundled world (the pilot script
grown into `race-progression/tools/MapArtPreview.ps1`), then the game launched for the owner.
Both test suites must pass; simulation output is byte-identical throughout.

0. **Pilot (done in part):** beach set at 16 and 32 px; dual grid on the real coast; cut-out
   test. Next: sets #1, #2, #8, #9 chained, stacked with the cut-out, on a crop that has coast,
   grass and hills. **Owner decides** tile size and the look before the rest is generated.
1. **Terrain layers in the game:** all 12 sets, palette, cut-out tool, dual-grid layers in
   `MapRenderer`, `TileSize` 32, the old terrain squares and resource blending removed (resource
   icons become the toggle layer). Check the steep-coast banding here.
2. **Rivers** as smoothed lines.
3. **Roads and bridges** as lines + bridge props; delete the old river/road piece sprites.
4. **Forests and resources** as props, y-sorted.
5. **Mountains and hills** as props.
6. **Settlements** regenerated, banners in race colours.
7. **Polish:** decal scatter, brightness noise, biome variants (dunes, island), water shimmer
   shader, worked fields and race borders if the owner wants them.

## 9. Questions for the owner

1. **Style:** the pilot's soft, lineless look (`pilot-coast.png`) or something closer to a
   drawn parchment map? Everything else follows from this.
2. **Tile size:** 32 px (recommended; richer edges, the map is 3,200 px across) or 16 px
   (lighter, closer to the zoomed-out view)?
3. **Resources on the map:** forests/ore/fish as landscape props with the icons behind a
   toggle (recommended), or keep the icons always on?
4. **Settlements:** bigger than a tile (city covers a 2x2 area visually, recommended) or keep
   one-tile markers?
5. **Order:** terrain first (phases 0-1) as planned, or rivers/roads first since they're code
   only and need no art?

Sources: Red Blob Games, *Autotiling* (redblobgames.com/articles/autotile); TileMapDual
(github.com/pablogila/TileMapDual); Excalibur.js, *Dual Tilemap Autotiling Technique*;
gamedev.net, *Tile/Map-Based Game Techniques: Handling Terrain Transitions* (r934); Wesnoth wiki,
*TerrainMacros*; PixelLab docs `pixellab://docs/godot/wang-tilesets`.
