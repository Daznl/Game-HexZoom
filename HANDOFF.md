# Handoff: Hex Zoom worlds built from the rock up, warmed by the sun

**Written:** 2026-12-09, by Claude (Opus 5.5).
**Repo:** `C:\Users\danie\Desktop\Gamemaker\HexZoom` (GitHub `Daznl/HexZoom`).
**Branch:** `cleanup`, branched from `main` after the rock-up world stage (`altitude-world`) and the controls stage
(`keys-zoom`) were finished and pushed to `main`. Per the owner's rules, `main` only gets finished stages.
**Engines:** Godot 4.6.3 standard build at `C:\Tools\Godot`, .NET 9 SDK. Python is `py` on this PC (`python` is the
Microsoft Store stub).

## 0. Where this stage got to

> **STATUS: the owner chose "plan A" for the poles and it is built; waiting for their verdict in the game.**
>
> What they have seen and said, in order:
> 1. Approved plan: the sun makes poles, temperature belts, wind belts, rain belts, sea ice, a T climate view. The plan
>    said plainly the pole would be a ring, not a point. Built (commit `2383f36`).
> 2. Seeing it: "That does not make any sense at all, a single strip down the middle? it is a sphere".
> 3. Approved: one north pole and one south pole, each a point, hemispheres as triangles meeting at one point in open
>    sea. Built (commit `c2c5672`), shown in the game on their world. Then: "not happy".
> 4. Next session they asked why picking two cold points is so hard. Answer given: on this map every hex has **two**
>    furthest points (the hexagon's 6 corners fold into 2 places), so the north pole, the south pole and a third
>    point X are all equally far apart. X is equally far from both poles, so it is on the equator and, being the
>    furthest equator point from both, becomes the middle of a huge hot area (about a quarter of their planet was
>    28 C ocean). The equator is three lines crossing at X; no map like this can be split in two by one ring.
> 5. They proposed slicing a real sphere (axis, equator plane, parallel slices). Answer: that is what latitude is; the
>    catch is that hexes have no fixed seat on a sphere (the ball view is redrawn round the camera, and a map joined
>    like this is doughnut-shaped). Offered **A** (latitude from distances to the two poles, on this map) or **B** (a
>    real globe: the map wraps only east-west, its top and bottom edges are the poles pinched to points on a fixed,
>    spinning globe; exact slicing, no X, poles stay top and bottom, but squeezed hexes near the poles seen from afar,
>    no walking over a pole, ragged deeper levels at the edge, a big rewrite, every world changes).
> 6. They chose **A**, adding: "we can use the sphere as a twin of the actual map. We can set the variables on it and
>    the hexagon just checks against its location on that sphere to get its values". Latitude is that location now;
>    a longitude (for day/night or seasons) could be added the same way later. **B is still open** if A doesn't satisfy.
>
> A, as built: how far north a hex is = its straight-line distance to the south pole minus to the north pole
> (`WorldMap.Apart`, exact: it matches true map distance on 20,000 random pairs), then ranked into latitudes as before.
> Belts are even in width; seen from a pole the cap and belts are round rings. The hot area round X shrank but can't
> go: within 6 level 1 hexes of X, 62 % is within 10 degrees of the equator (92 % with the old waves); everything
> there is still tropical, which the geometry forces.

> The real limit: every hex is an identical hexagon (the owner's rule, no pentagons), so the planet is a flat map with
> opposite edges joined (a torus), only drawn as a ball. A true sphere of hexes needs 12 pentagons. Any sphere-like
> behaviour has to be faked on top of that; say so plainly when proposing, and picture the result on the ball.
>
> Ways back: `cleanup` is `main` plus the sun commits (ring, two points, then plan A) and handoffs. `git reset --hard 720d600` on `cleanup`
> (= `main`) drops the sun entirely; `2383f36` alone is the ring version. Nothing of the sun is on `main` or pushed.
> The owner's world file was never changed by any of it (only the land generated under it).

**Done and on `main`:** worlds are made the way a real one is: plates and rock first, filled with water, resources
by the rock, weather, rivers cutting valleys into lakes and the sea, then land types from all that (section 5).

**This stage, on `cleanup` (the owner approved the plan before it was built): the sun.** It makes the poles, and with
them the hot and cold belts, the wind belts and the rain belts:

- **Two poles** (`WorldMap.PlacePoles`, `Planet.TurnsOn`; the same in Godot). A first try made the pole a ring (a
  straight strip across the ball); the owner rejected it: "it is a sphere". Now there is one **north pole** and one
  **south pole**, each a point with half the planet round it. A flat map whose opposite edges join can't be split into
  two round halves, so the smoothest split is used: two triangles, one per hemisphere, pole in the middle, equator
  along the edges, and all three corners of both meeting at one point (north and south take turns round it: maths
  forces at least one such point on this kind of map). That point is put in the open sea furthest from land. How far
  north a hex is = its distance to the south pole minus to the north pole, straight across the map (`Apart`, from
  the hex's turns along the two period directions); latitude comes from its rank, so the share of
  the planet north of a latitude is (1 - sin) / 2, as on a ball. `WorldMap.Latitudes` (level 3), `LatitudeAt(level, n)`.
  The view is no longer turned; north differs from hex to hex, so the winds find it from that slope.
- **Warmth** comes from latitude (27 C at the equator to -23 C at the poles, at sea level, Earth's averages), a little
  noise for ocean currents (about +-4 C), and the sea's evening out: inland is up to 3 C hotter in the tropics and up
  to 10 C colder near the poles. Height still cools 6.5 C per km.
- **Wind belts:** trade winds (towards the west and the equator) below 30 degrees, westerlies (east and poleward)
  from 30 to 60, polar easterlies above, bent 30 degrees here and there. North at each level 2 hex is the way that
  nears the north pole fastest (from its level 3 middle's neighbours); still air at the poles and the meeting point. Water is carried
  from each upwind neighbour, weighted by how straight upwind it is.
- **Rain belts:** rising air rains (the equator, round 60 degrees), sinking air doesn't (round 25-30 degrees: the
  deserts; the poles: cold deserts). Warm air holds more water than cold, so air moving to cooler places drops it.
  Warm, wet land gives more back. Mountains still make rain shadows.
- **Ice:** sea and lakes colder than -6 C freeze (shown as Ice cap, still sea underneath; the panel says "Frozen
  sea"). Ice caps on land below -20 C, or -13 C with 300 mm of snow; tundra below -7 C.
- **The game:** **T** cycles land / temperature / rain views, with a key at the bottom left. The status line shows the
  latitude under the mouse; the panel shows the latitude. Roll onto a pole to see its ice cap and the rings round it.
- **hexzoom:** `render --show temperature` and `--show rain`; `info` has a table by latitude band (warmth, land share,
  rain, commonest land) and the share of sea frozen over; `look` gives latitude and frozen seas. `Wind` is gone from
  `WorldMap` (the wind is per hex now); `WorldMap.Latitudes` gives level 3's.
- **Every world changed again**, including the owner's: same seed, names and paints, new land under them.

Typical result (seeds 7, 42, 99, 1234 at radius 20): jungle at 0-10 degrees, savanna and grass to 20, steppe and
dunes round 20-35, forest from 40 to 60, tundra 60-70, ice beyond; about 10 % of the sea frozen.

Verified: `dotnet test` 43/43 (new: the sun makes hot tropics, cold poles, sea ice only near the poles, jungle only in
the warm belts and a wetter equator than the subtropics; one north and one south polar cap, each a single patch of the
right size, latitude smooth from hex to hex; turns match on every level), `py godot/tests/parity.py` all hexes match on
5 worlds, `tests/drive.gd` ALL PASSED. Godot loads a radius 20 world in about 4.1 s.

## 1. The project in one paragraph

A hex planet where every hex opens into 7 smaller ones, 4 levels deep. Every hex is an identical hexagon: the map is a
hexagon with opposite edges joined, only drawn as a ball. A world file holds only a seed, a radius and hand edits.
Continents, seas, islands, lakes, biomes and mountains come from a generator (after the owner's 2D map generator in
`..\2d-map-generator`) on the level 2 hexes; deeper levels add detail. New worlds have radius 20 (1,261 hexes on level
1, 432,523 on level 4). There are three versions: `Assets/` (old Unity proof of concept, untouched, the owner's
original design), `dotnet/` (library, `hexzoom` command, tests) and `godot/` (the playable game). The .NET and Godot
versions must produce identical worlds.

## 2. How to run

```sh
cd /c/Users/danie/Desktop/Gamemaker/HexZoom
dotnet build dotnet/HexZoom.Net.sln -c Release          # parity.py runs this build: rebuild after Core changes
dotnet test dotnet/HexZoom.Net.sln                       # 36 tests, ~15 s
HZ=dotnet/HexZoom.Cli/bin/Release/net9.0/hexzoom.exe
$HZ new --seed 42 --world w.json                         # radius 20 unless --radius is given
$HZ info --world w.json                                  # sea share, heights, weather, lakes, rivers, lands, resources, plates
$HZ render --out map.png --level 2 --world w.json        # best overview of the generated map
$HZ find Peak --level 2 --near 94 --world w.json         # where the mountains are

py godot/tests/parity.py                                 # Godot vs hexzoom, 5 worlds, ~30 s
G=/c/Tools/Godot/godot_console.exe
$G --headless --path godot --import                      # after adding scripts or art
$G --path godot -s tests/drive.gd -- --world COPY.json --shots FOLDER   # plays the game; needs a display, not headless
```

**Showing the game to the owner:** a Godot window started from an agent shell can open on a hidden desktop. Use the
2D project's launcher, as a background task (it returns when the window closes):

```powershell
powershell -File C:\Users\danie\Desktop\Gamemaker\2d-map-generator\godot-2d-map-generate\tools\launch_desktop.ps1 `
  -ProjectPath C:\Users\danie\Desktop\Gamemaker\HexZoom\godot `
  -ExtraArgs '-- --world "C:\Users\danie\Desktop\Gamemaker\HexZoomWorld\world.json"'
```

**Screenshots for checking the look:** write a throwaway `extends SceneTree` script in `godot/tests/` that loads
`res://main.tscn`, sets `main.cam = main.world.planet.position_of(Vector2i(HEX, 1))`, `main.level`, and
`main.px = main._target_px = HEX_PX * main.world.planet.ball * pow(main.ROOT7, level - 1)` (HEX_PX = how big that
level's hexes should be on screen), waits, then saves `root.get_texture().get_image()`. Run it with `--path godot -s`
(not headless) and delete it afterwards. Good spots in the owner's world: hex 94 (coast, plains, swamp), hex 497
(mountains, peaks, highland).

**The owner's world:** `..\HexZoomWorld\world.json` (`Play.cmd` opens it). Named places Greenhollow 4-000, Eastmark
1-000, Old Watch 0-250. Never run the drive test on it (it paints and renames): copy it first.

## 3. Controls and drawing (Godot, `main.gd` + `hex_map.gdshader`)

- **E / Q** change `level` (1-4). Nothing else moves. **Wheel** zooms (`zoom_by`, eased, anchored under the mouse),
  from "whole planet fits" (`_whole_planet_px`) to deepest hexes ~320 px. **Drag / WASD** roll the planet. Click
  inspects, Ctrl+Z undoes, Esc clears. The game starts on level 1 with the whole planet showing and slowly spinning.
- `level_shown()` now just returns `level`; `fade` is always 0 (the cross-fade between levels is unused).
- **The view is a fake sphere:** the flat map is laid round the ball from `cam` outward (azimuthal equidistant):
  a screen point at distance `out` from the middle (in ball radii) is the map spot `cam + dir * asin(out) * ball`.
  `to_map` / `to_screen` / `bring` in `main.gd` do the same maths as the shader's `fragment()`.
- **Shader per pixel:** map spot → level coordinates (`times(p, ZOOM)` per level) → `hex_at` → `number_of` (petal
  digits, parent chain, wrap the level 1 hex, spiral index) → land from the R8 texture → art (turned with the hex) →
  borders and fake height from all 6 neighbours → hover/selection → sunlight from the upper left.
- **Textures per level** (hex n at `(n % 2048, n / 2048)`): `landN` (R8, the land, re-sent after every edit),
  `extraN` (RG8: river byte, resource) and `heightN` (RG8: surface height in metres + 32768). The last two are sent only
  when the generated world changes (`_sent_map`). 13 samplers with the art; the compatibility renderer allows 16.
- **Fake height:** real surface heights (sea 0, lakes their level), in "steps" of 600 m at level 3, scaled by
  `ROOT7^(level-3)` so the same drop looks as steep on every level. A hex higher than a neighbour gets a slope lit or
  shaded by the sun; a lower one a shadow from a higher neighbour on the sun side; land hexes a small raised-tile bevel.
  The sun vector is turned with each level so it stays upper-left on screen. Borders and height fade out under ~10 px.
- **Rivers and resources:** a river byte is bits 0-5 for the sides it crosses and bits 6-7 for its size (stream, river,
  big, great). Drawn from the hex's middle to each side's middle. Resource markers only on levels 3-4 (levels 1-2 store
  the best resource inside, which would be on nearly every hex).

## 4. Architecture

```
dotnet/HexZoom.Core/            netstandard2.1, C# 9, no packages (must still drop into Unity)
  Hex.cs                        axial hex maths, petals, spiral numbering
  Planet.cs                     wrapping, positions, NumberOf(cell), NeighbourTables(deepest) (same as planet.gd's)
  WorldMap.cs                   the generator (section 5): Lands/Heights/Surfaces/Waters/Temperatures/Rains/Rivers/
                                Resources for levels 1-4, Plates, Downstream; LandAt/GroundAt for any level
  HexWorld.cs                   TerrainAt (edits over the map), GroundAt, LandsOn(level), BiomeAt, Vote (smoothing)
  Terrain.cs                    Biome/Land/Resource/WaterKind enums, Ground, BiomeOf/AltitudeOf, Overview and Weights
  Pathfinder.cs                 paths over TerrainAt
dotnet/HexZoom.Cli/             hexzoom command; list/find/render read whole levels through LandsOn
godot/
  planet.gd                     number-based, stores nothing per hex; neighbour_tables(deepest) for every level
  world_map.gd                  line-for-line copy of WorldMap.cs
  hex_world.gd                  edits over the map, level by level, into packed arrays; ground(hex); _smooth/_vote
  hex_map.gdshader              the whole map, per pixel (see section 3)
  main.gd                       view, input, UI; uploads land, river/resource and height textures
  art/*.png                     PixelLab set, one per land
  tests/drive.gd                plays the real game: zoom, levels, hover, select, name, paint, undo, drag, reload
  tests/dump.gd, parity.py      every hex on every level, Godot vs hexzoom
```

**Hex numbers:** a level 1 hex's number is its spiral index, and hex n's children are 7n to 7n + 6 in petal order.
`9-364` is ((9*7+3)*7+6)*7+4. Petal digits don't change when a hex is slid by a whole period, so only the level 1 hex
is wrapped. **Neighbour table** (`Planet.neighbours_on`): a hex's neighbour in direction d is either a sibling or child
q of its parent's neighbour in direction e, from a 7×6 table worked out with `Hex.parent`/`Hex.petal`; only level 1
needs real wrapping.

## 5. How a world is made

### The generator, `WorldMap` / `world_map.gd`
All on the level 3 hexes (61,789 at radius 20), all whole numbers, in this order. Sequential choices use one SplitMix64
dice stream seeded `Mix(Mix(Mix(seed) ^ 0x6E0106) ^ 0xD1CE)`; per-hex randomness uses `Hash(Salt(k), n)` so it doesn't
depend on order. Smooth noise (`Noise`) adds random values level by level from level 1 down, blurring twice at each.
1. **Plates** (`GrowPlates`): `clamp(isqrt(n)/16, 4, 24)` seeds, shared breadth-first queue, each its own growth chance;
   each drifts on one of 12 headings at speed 1-5.
2. **Continents** (`GrowContinents`): 2-8 spread-out middles grown through one queue along fertility noise to 40-47 %
   of the planet, ignoring plates.
3. **Height** (`Raise`): continents -150 m at the shore rising 100 m a step to 350 m, ocean floor -2000/-3300/-4200 m
   by distance from a continent, plus noise. Each plate-edge hex takes the neighbour across it that presses hardest;
   every hex feels the nearest edge of its own plate (up to 8 steps) through a height profile per edge kind
   (`Profiles`: collision, Andes-type coastal range, trench, island arc, rift, ridge, passive), scaled by how hard
   the plates press and, if up, by ruggedness noise. Then 1 + plates/5 hotspots, each a chain of 4 shrinking cones
   trailing behind its plate.
4. **Sea level** (`FillWithWater`): 62-70 % of hexes end up below it; that level becomes 0.
5. **Resources** (`PlaceResources`) by the rock's story, as listed in the README; salt on dry lake beds comes in step 8.
6. **Poles** (`PlacePoles`, section 0), then **weather** (`MakeWeather`): warmth at sea level from `WarmthByLatitude`, the sea's
   evening out (the share of sea round each level 2 hex, blurred 4 times) and noise / 30; 6.5 C colder per km. On level
   2, 48 rounds of wind carrying water, from upwind neighbours weighted by how straight upwind they are (the wind's
   east and north turned to the local north, against each direction as `SideX/Y` or `Side2X/Y` times 100). The sea adds 300 + 3 per tenth of a degree
   (50 if frozen), up to what the air holds (1500 + 15 per tenth, 500 to 6000). Land rains (120, +80 below 0 C) x
   `LiftByLatitude` per thousand, plus more the more the air climbs, and at least what the air can't hold; it gives
   back 40-80 % (more when warm). Rain (x3) goes down to level 3, blurred once, more where the ground climbs into the
   wind (the most upwind level 3 direction, which differs from level 2's as the grids are turned).
7. **Erosion**, 6 passes (`Drain`, `Gather`, `Erode`): priority flood from the ocean with a bucket queue (last in,
   first out within a height, which both versions must keep), add up rain downstream, lower each hex towards its
   downstream neighbour by `sqrt(flow) * 12 / 100` per thousand (doubled under ice), implicitly from the sea up, never
   below sea level or its outlet; then silt fills every hollow half way (`Silting = 50`).
8. **Lakes and rivers** (`SettleWater`): hollows under 25 m deep fill with mud. Each deeper one compares the water
   flowing in with what evaporates off it (600 + 6 per tenth of a degree, per hex): enough, and it's full and
   overflows; not, and it's a salt lake filled in proportion, or a dry salt flat if under 8 m. Rain is added up again,
   losing what lakes dry up. A river leaves every hex gathering 12,000 (mm x hexes) or more, except inside lake basins,
   where only a full lake's outlet runs on. Sizes at 1x, 6x, 40x, 250x that.
9. **Land** (`Classify`): see the code; ruggedness is the biggest drop to a neighbour's surface, scaled per level.
10. **Level 4** (`AddDetail`): each hex is 5/7 its level 3 hex's height and 2/7 the neighbour it faces, plus bumps as
    big as the ground is rough; water is decided from the height before the bumps so shores are clean. A level 3 river
    from a to b runs a's middle -> a's petal facing b -> b's petal facing a -> b's middle (those are always
    neighbours), which become the valley floor. A deposit sits under one of the 7.
11. **Levels 1-2** (`SumUp`): commonest land (earlier on a tie), average heights and weather, best resource, and rivers
    crossing between them of size 1+ (level 2) or 2+ (level 1).

### Edits, `HexWorld.RawTerrainAt` / `hex_world._work_out`
- Painted land wins. Otherwise generated land, unless a Biome/Altitude/HighLow edit applies: then biome and altitude
  start from the generated land's (`BiomeOf`, `AltitudeOf`), the edit overrides them, and land is rolled from the old
  `Terrain.cs` weights at level 4 (`Overview` above it). High/low is still rolled at level 3 for that.
- **Smoothing** (level 4, two passes, as before) now only changes rolled land inside those edits; generated and painted
  land is left alone but still votes. Smoothing generated land would wipe out single-hex peaks and river valleys.

## 6. Open items, in priority order

### 6.1 Tilting camera and real elevation (asked for before this stage, not started)

The owner wants to angle the camera and have tiles really stand up from the sphere's centre. Real heights now exist
(`heightN` textures, `WorldMap.Surfaces`), so tiles can stand at their real surface height instead of a height per
land type. The earlier plan still holds: ray-march in the existing shader; world space in map units with the ball's
centre at the origin and the focus point at `(0, 0, ball)`; an orthographic camera tilted about x (hold R / F, 0-65
degrees), pivoting on the focus when zoomed in and the ball's centre when the whole planet shows; `lift` about 0.1 x
the shown level's hex size per "step" of height, faded to 0 under ~4-12 px hexes; march the shell between the sea
sphere and the highest top in ~0.3 hex steps (cap ~160), bisecting ~7 times at a hex change to tell walls from tops;
tops drawn by `draw_level` lit by the sphere normal, walls in the land's `BASE` colour lit by the side's normal and
darker lower down; `to_map`/`to_screen` in GDScript must march the same way (≤160 `planet.at` calls); `drive.gd`'s
round-trip check must skip wall hits; space glow from the ray's closest approach. Heights now come from textures, so
`main.gd` needs the surfaces (from `world.map.surfaces`) for picking.

### 6.2 The rest

1. **Tuning** (none of it configurable yet): land share (62-70 %), plate and continent counts, profiles, erosion (12)
   and silting (50), lake depth (25 m), evaporation, wind, the Classify thresholds, river size thresholds. Seeds 7,
   42, 99 and 1234 at radius 20 were looked at; `hexzoom info` shows the balance. Deserts can be large on some seeds;
   swamps are rare.
2. **Generator ideas not done:** no seasons (an axis tilt moving the belts through the year), no day and night;
   no ocean currents beyond noise (warm and cold currents along coasts); no monsoons; no sediment carried to deltas; resources from water (fish, clay) not done; lakes have no level 4 rivers inside; level 1-2
   rivers are just links between hexes a big river crosses.
3. **Territory names** (the 2D project has name lists in `assets/names`). Territories no longer exist; plates or
   river basins could carry names instead.
4. **Art niggles:** the ShallowWater tile has a beach in one corner. PixelLab tile set id
   `633a0a8c-f95a-4a84-8e21-fb819038d246` (64 px, hex_pointy, top-down) for more in the same style. Resource markers
   are plain coloured dots; icons would read better.
5. **Load time:** ~3.6 s for a radius 20 world in Godot: neighbour tables 0.35 s, generator ~2.3 s (level 4 detail is
   the biggest part), edits and smoothing ~1 s. The worlds could be cached, or the level 4 pass made lazier.
6. **Size limits:** .NET radius up to 40; Godot shows 4 levels only up to radius 23 (`MAX_HEXES = 600000`); above that
   `world_map.gd` skips level 4 (`deepest`).

## 7. Rules that must not be broken

1. **Godot and .NET must match exactly.** Change both, rebuild Release, run `py godot/tests/parity.py`.
2. **Every hex is an identical hexagon with 6 neighbours.** No pentagons (the owner insists).
3. **Pictures turn with their hex**: every level is the one above turned 19.1°, pictures and all, as in the Unity
   original. Never turn the art back to north-up.
4. **`HexZoom.Core` stays netstandard2.1 / C# 9 / no packages.**
5. Changing `WorldMap`, `TerrainAt`, smoothing, the tables, the hashing or the numbering **changes every existing
   world**, including the owner's. Say so before doing it. The generator uses only whole numbers so both versions
   agree: no floating point in it, and integer division truncates the same way in C# and GDScript.
6. Enums are stored by name in world files and by number in Godot: **only append** new Biome/Land values.
7. Keep growth breadth first through one shared queue, so no plate or continent runs away.

## 8. Gotchas

- **Stale Release build:** `dotnet test` builds Debug, but parity.py runs the Release `hexzoom.exe`.
- **The bucket queue in `Drain`** pops the most recently pushed hex of the lowest height first. Both versions must keep
  that, or rivers and lakes come out different.
- **Don't call `TerrainAt` for a whole level** in .NET: it walks the address and the edits each time. Use
  `LandsOn(level)`, or `world.Map` for generated values.
- **GDScript packed arrays** are shared when assigned or passed (checked in 4.6: writing to a local copy taken from an
  `Array[PackedByteArray]` writes to the original), so `world_map.gd` fills them in place. `not flags & EDITED` means
  `not (flags & EDITED)`. Integer overflow wraps, which SplitMix relies on; `_shift` (a masked `>>`) and `_remainder`
  stand in for unsigned maths. `HexWorld._mix` is written out with masks rather than `_shift` calls: it runs ~2 million
  times per load and calls are slow. `pass` is a keyword and `floor`/`hash` are built-ins: don't name variables so.
- **The art is squashed:** each PixelLab tile fills its whole 64×64 square, so the shader stretches y by 0.866.
- **Hover follows the real pointer:** `_mouse_over` comes from mouse_entered/exited, so a test window on the owner's
  desktop loses hover if the real pointer is outside it. drive.gd sets `_mouse_over = true` before the hover check.
- **Drive test:** needs a real display. It paints and renames, so give it a copy of a world.
- **`hexzoom map`** with no `--level` shows level 1 when level 2 has over 5,000 hexes; `find` and `list` search up
  to 500,000 hexes.
- **Files without `Radius`** are read as radius 5; `hexzoom new` and the game's new worlds use 20.
- `user://world.json` (Godot's app data) is a radius 5 world the game made when launched without `--world`.
