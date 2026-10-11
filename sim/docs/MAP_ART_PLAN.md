# Map art: a hand-drawn chart

Status (branch `map-art`, 2026-10-11): **built except resources.** The map is drawn as an old
coloured chart: painted sea bands, pixel-art land that blends terrain into terrain, inked
coastlines, rivers and roads, mountain and hill symbols, settlement pictures and a paper grain.
Resources still use their old dot patterns (see "Resources, next").

Owner's choices: a drawn parchment map **with colour**; 32 px tiles; bigger settlements look
bigger, small ones fill one tile; resources stay as they are for now (each resource pattern uses
pixels no other uses, so any mix overlays cleanly; keep that when redesigning them).

Renderer only (`race-progression/Game`). The data contract, the map generator and the simulation
are untouched (the generator's own viewer keeps its flat colours).

| Before | After |
|---|---|
| ![before](map-art/current-look.png) | ![after](map-art/chart-full.png) |

## How it is drawn

`MapRenderer` (split over `MapRenderer.cs`, `.Terrain.cs`, `.Lines.cs`, `.Props.cs`), bottom to top:

1. **Sea** (`Shaders/Water.gdshader`). A texture holds each cell's depth (deep 0, sea 1,
   shallow 2, land 3); the shader blends it between cell centres and paints four flat bands,
   palest at the coast, with a darker line along each band edge and a little unevenness so the
   edges look painted. Colours: `MapRenderer.Terrain.cs`.
2. **Land.** One layer of 16 corner tiles per land terrain, on a grid shifted half a tile, so
   each drawn tile sits where four cells meet and takes their terrains as its corners (the
   "dual grid" of Townscaper and TileMapDual). Which terrain wins where several meet:
   `Core/MapRenderer/TerrainLayering.cs`, tested in `MapArtTests`:
   - Layers are drawn in a fixed order, lowest first: Sand, Swamplowland, Lowland, Swamp,
     DryLand, Land, Hill, Highland, Mountain, Snow, Peak. A higher layer lays its edge over a lower one.
   - Each terrain sits on a parent (Land on Lowland on Sand; Hill on Land; Swamp on
     Swamplowland on Sand; DryLand on Sand; Snow on Mountain; Peak on Snow, so a peak in a
     snowfield has no bare rock round it and elsewhere gets a thin snowy fringe; ...). A layer is drawn on a cell when it is the cell's
     terrain or one of its ancestors. So a tile touching hill, land and lowland is three stacked
     two-terrain tiles, never a three-terrain one, and the gap between two unrelated terrains
     shows their shared ancestor (sand), never the sea.
   - Sand is under all land, so its edge is the coastline; its tiles carry the coastline ink.
   - A missing sheet just leaves that terrain showing its parent.
   The land layers go through `Shaders/Wash.gdshader`, which mutes their colours toward the
   paper (strength 0.45; the mountain and hill symbols 0.15).
3. **Rivers** (`.Lines.cs`, shapes in `Core/MapRenderer/LinePieces.cs`). One piece per tile:
   an arm to each neighbour it joins, meeting the tile edge at its midpoint so pieces join
   without seams; a right-angle turn is a quarter circle. Width grows from source to mouth
   (`internalRiverNumber` counts up downstream) and flares where the river meets open water.
   Body and a one-pixel ink edge.
4. **Roads**, the same pieces as a thin brown track; where a road crosses a river cell it is a
   wider plank **bridge**.
5. **Mountains and hills** (`.Props.cs`): a mountain symbol on every Mountain cell, a snowy one
   on every Peak cell, a grassy mound on about 45 % of Hill cells and a brown rise on about 15 %
   of Highland cells. Mountain-biome territories look alpine (`RenderMap` gets their ids from
   `TerrainLayering.MountainBiomeTerritories`): a snow-covered mountain on every Snow cell, a
   snow-capped one on their bare Mountain cells and a snow-dusted rise on their Highland.
   Variant and a few pixels of nudge come from a hash of the cell, so a world
   always looks the same. They are y-sorted, so a southern mountain overlaps the one behind it.
   A settlement hides the symbol on its own cell.
   ![Mountain biome with snow](map-art/mountain-snow.png)
6. **Resources**: the old 20 px dot patterns, stacked, centred in the 32 px tile.
7. **Settlements**, centred on their cell: Camp and Village 32 px (one tile), Town 48, City 64,
   Great City 80. A capital is its picture traced in gold in code (no separate capital files).
8. **Paper** (`Shaders/Paper.gdshader`): soft blotches, fine grain and darker sheet edges,
   multiplied over everything below the selection highlight.

Selection, the tile inspector, the camera and the minimap work in the same cell coordinates as
before (tiles are now 32 px instead of 20). The minimap keeps its own flat colours.

## Art files and tools

- `Game/Assets/Sprites/Terrain/<Terrain>.png`: 4x4 sheet of 32 px tiles; the tile at
  (code % 4, code / 4) has corners code = NW*8 + NE*4 + SW*2 + SE (1 = this terrain), with the
  other terrain cut out to transparent. Made by `tools/map-art/Import-TerrainSet.ps1` from a
  PixelLab tileset; `tools/map-art/Import-All.ps1` lists the tileset behind each terrain and
  re-imports them all. Uncut sheets are kept in `tools/map-art/raw/`.
- The cut: a pixel is the other terrain when its colour is in the other terrain's pure tile and
  not in this one's, or is a near shade (within 48 RGB) of the other terrain's colours and nearer
  them than this terrain's (mixed tiles repaint the lower terrain in their own shades); then lone
  pixels flip to their neighbours' side. Coastline ink and grass tufts are far from both and stay.
- `Game/Assets/Sprites/Props/Mountain1-3.png`, `Peak1-2.png`, `Hill1.png`, `Highland1.png`,
  and for the Mountain biome `SnowMountain1-2.png`, `SnowcapMountain1-2.png`,
  `AlpineHighland1.png`: more variants are picked up by name (`<Kind><n>.png`).
- `Game/Assets/Sprites/RaceSprites/<Tier>.png` and `Spawn.png`.
- **Preview without the game** (dev tool, `Game/Scenes/MapPreview.tscn`): renders the bundled
  world with one settlement of each size and roads between them, saves a screenshot and quits.
  `Godot_v4.6.3-stable_mono_win64_console.exe --path race-progression/Game --resolution 1600x1200
  res://Scenes/MapPreview.tscn -- out=C:/path/map.png x=60 y=62 zoom=2` (x, y: block at the
  centre; zoom 0 fits the map; `world=C:/path/world.json` shows a generated world instead, e.g.
  one from the generator CLI with `--mountains 2` to see snow). It renders off-screen from an
  agent shell too. New PNGs need one
  `--headless --import --path race-progression/Game` first.

## PixelLab: what worked

All terrain: `create_topdown_tileset`, `mode "standard"`, `tile_size 32`, `view "high top-down"`,
`outline "lineless"`, `shading "flat shading"`, `transition_size 0`, `detail "low detail"`
(medium for sand, meadow, dry land), each chained to its parent with `lower_base_tile_id` (the
parent set's upper base tile). Lessons:

- **`transition_size` is height.** Anything above 0 grew raised cliff lips, whatever the prompt
  said. Use 0 for every flat terrain; 0.25 only where a lip is wanted (the coast).
- **Words that make patterns:** "parchment" (became paving), "stones / stone flecks / scree"
  (cobbles), "reeds" with medium detail (stripes). "plain smooth ... watercolour wash, subtle
  texture, flat ground, no pattern" with low detail gives calm ground.
- **Water does not work as Wang tiles:** both tries drew walls or rims between depths. The sea
  is painted by the shader instead.
- Generated colours come out saturated; the wash shader mutes them rather than re-prompting.

| Terrain | Lower (chained from) | Upper prompt |
|---|---|---|
| Sand | "calm sea, flat muted blue-green colour, almost no texture" | "pale sandy beach in soft muted watercolour tones, warm beige, fine speckles, flat ground"; transition "thin dark ink coastline then a thin pale wet-sand line, flat, no cliff", size 0.25 |
| Lowland | Sand | "muted sage green meadow grass, soft watercolour texture with small lighter and darker grass strokes, flat ground" |
| Swamplowland | Sand | "marshland, plain smooth pale grey-green watercolour wash with a few small irregular blue-grey puddles and tiny reed ticks, subtle texture, flat ground, no stripes, no lines, no pattern" |
| Swamp | (an earlier marsh) | "swamp, muted watercolour, mossy olive-brown ground a little darker than marsh, a few small still pools and reed tufts, flat ground" |
| DryLand | Sand | "dry ochre steppe earth, muted watercolour, uneven orange-tan soil with a few thin hairline cracks and sparse dry grass strokes, flat ground, no stones" |
| Hill (swapped, see below) | Lowland | "grassland, plain smooth muted medium green watercolour wash, slightly deeper green than sage meadow, a few faint grass ticks, subtle texture, flat ground, no pattern" |
| Land (swapped, see below) | the set above | "hill country, plain smooth muted olive-green watercolour wash, a little darker and browner than grassland, a few faint soft shading strokes, subtle texture, flat ground, no pattern" |
| Highland | (an earlier hill) | "upland heath, plain smooth khaki-olive watercolour wash with a few faint purple heather dabs, subtle texture, flat ground, no stones, no pattern" |
| Mountain | Highland | "bare mountain ground, plain smooth pale grey-brown watercolour wash with a few faint darker scree ticks, subtle texture, flat ground, no stones, no cobbles, no pattern" |
| Snow | Mountain | "high mountain snow, plain smooth off-white watercolour wash with soft pale blue-grey shadow patches and a few tiny grey rock flecks, subtle texture, flat ground, no pattern" |
| Peak | Mountain | "snowfield, plain smooth white watercolour wash with faint pale blue shadows, subtle texture, flat ground, no pattern" |

The owner swapped Land and Hill after seeing them (2026-10-11): grassland uses the olive set and
hills the medium-green one. `Import-All.ps1` maps them that way.

Symbols and settlements: `create_map_object`, `view "high top-down"`, `outline "single color
outline"`, `shading "basic shading"`, `detail "medium detail"` (hills `low`, `view "low top-down"`),
no background image. Prompts follow the pattern "<thing> symbol on an old hand-drawn fantasy
map: <what is in it>, brown ink outline, muted watercolour colours, no trees, no ground,
transparent background":

| Sprite | Size | What |
|---|---|---|
| Mountain1-3 | 48x48 | single mountain; broad with two summits; tall narrow peak ("shaded on the right side") |
| Peak1-2 | 48x56 | snow-capped mountain; jagged twin snowy summits |
| Hill1 | 32x32 | "a single smooth gentle rounded hill like a low half-dome ... olive green watercolour" |
| Highland1 | 32x32 | "small low rounded hill symbol ... a single brown ink arc" (came out as a brown mound) |
| SnowMountain1-2 | 48x48 | "mountain almost entirely covered in white snow with pale blue shadows on the right side and a little grey rock showing"; the same, "broad ... with two snowy summits" |
| SnowcapMountain1-2 | 48x48 | "rocky mountain ... with a white snow cap on its top third, grey-brown rock below"; "steep narrow rocky mountain ... with a small white snow cap on its tip" |
| AlpineHighland1 | 32x32 | "small low rounded rocky hill ... grey-brown rock lightly dusted with white snow on top" (`view "low top-down"`) |
| Camp | 32 | "two small hide tents and a campfire" |
| Village | 32 | "four little thatched cottages clustered around a well" |
| Town | 48 | "cluster of timber houses with red roofs around a small church tower" |
| City | 64 | "round grey stone wall with towers enclosing many red-roofed houses and a church" |
| GreatCity | 80 | "large walled city with a central castle keep, a cathedral, many towers and dense red and blue roofs inside a double stone wall" |

Rejected along the way: water sets (walls, rims), "parchment" sea, cliff-lipped meadow/marsh/dry
land, cobbled highland and mountain, striped marsh, a dark brown swamp, a lime grassland, a
bush-like and a cube-like hill.

## Resources, next

The six dot patterns (`BonusFood`, `Forrest`, `BonusWood`, `MainOre`, `BonusOre`,
`LuxuryResource`, 20x20) share no pixel, so any combination stacks without clashing. On the new
map the wood pattern (a 10x10 grid of brown dots) reads as a dark checker on grassland. A redesign
should keep "no two resources share a pixel" (e.g. one 32x32 mask with a region per resource),
and could draw forests as tree symbols placed the same way as the mountains.

## Possible polish

- The data is blocky, so coasts and terrain borders follow the cell grid with rounded corners.
  A softer outline would need the generator to give smoother shapes, or wider transitions.
- Coastal ripple lines in the sea (parallel to the coast), a slow shimmer on the water.
- Biome variants: dunes for Sand in Desert territories, lusher land on Islands.
- Race-coloured banners on settlements; worked fields round towns; race borders.
