// Settlements on the small hexes they cover: rows of houses with roofs in the race's colour, and on the ground the shapes of the
// landmarks the history has built. The houses lie on a small grid of lots, the same on every level, so that a line of sight only
// looks at the few lots it crosses however many houses there are. The standing landmarks and tents are in town_parts.gdshaderinc.
// A declining settlement shows some of its houses as roofless shells and rubble, an abandoned one nothing else.
// FolkMap in sim/Planet says which small hexes, what is built and how much is ruins. Display only.

// Which way a small hex's things are laid out, so that the marks and the standing things agree.
float laid(int number) { return 6.2831853 * chance(number, 420); }

const int USE_TOWN = 10;
const float TOWN_TALL = 0.56; // nothing of a settlement stands higher than this
const vec3 TIMBER_OLD = vec3(0.46, 0.34, 0.22);
const float HOUSE_TALL = 0.19;

struct Town {
	int tier;  // 0: no settlement covers this small hex
	int owner;
	int built; // bits 0-1 the walls (1 palisade, 2 stone, 3 warded), 2 market, 3 temple, 4 castle, 5 mill, 6 granary, 7 well
	int mask;  // the small hexes it covers, a bit for each child
	int anchor; // the one it grew from
	bool capital;
	int fallen;     // how much of it is ruins, in sevenths
	bool ruin;      // abandoned: nobody's, and drawn weathered
	bool raising;   // walls are being built
	int dock;       // 1 a landing, 2 a harbour, on this small hex (0: none here)
	int dock_side;  // and the side that faces the water
};

// The third part of the folk texture, for a hex of level 2 or 3: {covered small hexes and walls being raised, what is built,
// unused (the herd), how much is ruins and an abandoned one's size}.
ivec4 town_bits(int number, int on) {
	int row = (on == 2 ? folk_rows.y : folk_rows.z) + 2 * (textureSize(folk, 0).y / 4);
	return ivec4(texelFetch(folk, ivec2(number % WIDE, number / WIDE + row), 0) * 255.0 + 0.5);
}

// The size of the abandoned settlement a hex of level 2, 3 or 4 shows (0: none). One with somebody in it isn't one.
int ruin_size(int number, int on) {
	if (!history || (layers & 2) == 0 || on < 2) return 0;
	if (on > 3) { number = up(number, on - 3); on = 3; }
	return (town_bits(number, on).w >> 3) & 7;
}

Town town_at(int number) {
	Town t = Town(0, 0, 0, 0, 0, false, 0, false, false, 0, 0);
	if (!history || (layers & 2) == 0) return t;
	ivec4 bits = town_bits(number / 7, 3);
	if (((bits.x >> (number % 7)) & 1) == 0 || land_of(number, 4) <= 2) return t; // painted to water since
	ivec4 f = folk_of(number / 7, 3);
	int lived = f.x >> 5;
	int old = (bits.w >> 3) & 7;
	if (lived == 0 && old == 0) return t;
	t.ruin = lived == 0;
	t.tier = clamp(t.ruin ? old : lived, 1, 5);
	t.owner = t.ruin ? 0 : f.x & 31;
	t.built = bits.y;
	t.mask = bits.x & 127;
	t.anchor = (f.w & 7) >= 6 ? 0 : (f.w & 7) + 1;
	t.capital = !t.ruin && (f.w & 8) != 0;
	t.fallen = bits.w & 7;
	t.raising = !t.ruin && (bits.x & 128) != 0;
	int row = folk_rows.z + 3 * (textureSize(folk, 0).y / 4);
	int dock = int(texelFetch(folk, ivec2((number / 7) % WIDE, (number / 7) / WIDE + row), 0).a * 255.0 + 0.5);
	if ((dock >> 6) <= 2 && (dock & 7) == number % 7) {
		t.dock = dock >> 6;
		t.dock_side = ((dock >> 3) & 7) % 6;
	}
	return t;
}

// What years without a roof make of a colour.
vec3 weathered(vec3 colour) { return mix(colour, vec3(dot(colour, vec3(0.3, 0.59, 0.11))) * vec3(1.02, 0.97, 0.82), 0.7); }

// What has become of one house or tent of a settlement: 0 sound, 1 standing without a roof, 2 fallen.
int lot_state(Town t, int seed) {
	if (!t.ruin && t.fallen == 0) return 0;
	bool gone = chance(seed, 508) < float(t.fallen) / 7.0;
	if (t.ruin) return gone ? 2 : 1; // what the history still has standing is a shell, the rest has come down
	return gone ? (chance(seed, 509) < 0.35 ? 2 : 1) : 0;
}

// Whether a side's length of wall has come down.
bool wall_gap(Town t, int number, int s) { return chance(number * 7 + s, 511) < float(t.fallen) / (t.ruin ? 9.0 : 14.0); }

// Where a jetty lies on its small hex and which way it runs: out to the sea or lake on that side, or from the bank in to
// the river.
void dock_frame(Town t, int river, out vec2 at, out vec2 way) {
	vec2 out_to = side_way(t.dock_side);
	bool inland = river != 0 && ((river >> t.dock_side) & 1) == 0;
	at = out_to * (inland ? 0.21 : 0.29);
	way = inland ? -out_to : out_to;
}

// Is the small hex on side s also the settlement's? Child 0 is in the middle, 1 to 6 go round it.
bool town_beside(int mask, int k, int s) {
	int other = -1;
	if (k == 0) other = s + 1;
	else {
		int turn_of = (s - (k - 1) + 6) % 6; // 0 is straight out
		if (turn_of == 3) other = 0;
		else if (turn_of == 2) other = k % 6 + 1;
		else if (turn_of == 4) other = (k + 4) % 6 + 1;
	}
	return other >= 0 && ((mask >> other) & 1) != 0;
}

// The sides of this small hex that look out of the settlement, a bit for each.
int town_open(Town t, int number) {
	int open = 0;
	for (int s = 0; s < 6; s++) if (!town_beside(t.mask, number % 7, s)) open |= 1 << s;
	return open;
}

// Where landmark j (0 market, 1 temple, 2 castle, 3 mill, 4 granary, 5 well) stands, if it is built and on this small hex.
// They are dealt out round the small hexes covered, the market in the first.
bool town_lot(Town t, int number, int j, out vec2 at) {
	at = vec2(0.0);
	if (((t.built >> (2 + j)) & 1) == 0) return false;
	int count = 0;
	int rank = -1;
	for (int k = 0; k < 7; k++) {
		if (((t.mask >> k) & 1) == 0) continue;
		if (k == number % 7) rank = count;
		count++;
	}
	if (rank != j % count) return false;
	if (j != 0 || (count == 1 && (t.built >> 3) != 0)) at = 0.23 * vec2(cos(0.5 + 1.047 * float(j)), sin(0.5 + 1.047 * float(j)));
	return true;
}

const float LOT[6] = { 0.0, 0.0, 0.205, 0.180, 0.172, 0.162 };  // how far apart houses are, by size of settlement
const float FILLED[6] = { 0.0, 0.0, 0.50, 0.80, 0.93, 0.98 };    // how many of the lots have one

vec2 town_turn(int number) {
	float a = 3.1415927 * chance(number / 7, 500);
	return vec2(cos(a), sin(a));
}

struct House {
	vec2 at;      // from the small hex's middle, in the turned grid of lots
	vec2 wide;    // half its size along and across its ridge
	bool across;  // the ridge runs across the grid
	float walls;  // how high to the eaves
	float rise;   // and from there to the ridge
	vec3 roof;
	vec3 wall;
	int state;    // lot_state
	float gable;  // the rise its gable end had, which a shell keeps
};

// The house on one lot, if there is one. open: the sides looking out; river and flow those of the small hex.
bool house_on(Town t, int number, ivec2 cell, int open, int river, int flow, out House h) {
	float lot = LOT[t.tier];
	int seed = number * 61 + (cell.x + 8) * 7 + cell.y + 8;
	h.at = (vec2(cell) + 0.5) * lot;
	vec2 p = times(h.at, town_turn(number));
	for (int s = 0; s < 6; s++) {
		float limit = (open & (1 << s)) != 0 ? ((t.built & 3) != 0 ? 0.355 : 0.40) : 0.455;
		if (dot(p, side_way(s)) > limit) return false;
	}
	if (chance(seed, 501) > FILLED[t.tier]) return false;
	for (int j = 0; j < 6; j++) {
		vec2 at;
		if (town_lot(t, number, j, at) && length(p - at) < (j == 2 ? 0.215 : (j >= 4 ? 0.13 : 0.17))) return false;
	}
	if (t.dock != 0) { // the way down to the water is kept clear
		vec2 to = side_way(t.dock_side);
		if (dot(p, to) > 0.02 && abs(dot(p, vec2(-to.y, to.x))) < (t.dock == 2 ? 0.20 : 0.08)) return false;
	}
	if (t.capital && number % 7 == t.anchor && length(p - vec2(0.0, -0.27)) < 0.08) return false;
	if (river != 0 && from_river(p, river, flow) < 0.09) return false;
	float roll = chance(seed, 502);
	h.across = chance(seed, 503) < 0.4;
	h.wide = vec2(0.43 + 0.05 * roll, 0.31 + 0.05 * chance(seed, 504)) * lot;
	h.walls = 0.045 + 0.02 * chance(seed, 505) + (t.tier >= 4 && roll > 0.7 ? 0.035 : 0.0); // some of two floors
	h.rise = 0.050 + 0.02 * roll;
	vec3 hue = race_colour(t.owner);
	h.roof = mix(hue, vec3(0.45, 0.30, 0.20), t.tier == 2 ? 0.30 : 0.12) * (0.80 + 0.40 * chance(seed, 506));
	float pale = chance(seed, 507);
	h.wall = t.tier == 2 ? vec3(0.70, 0.55, 0.36) : (pale < 0.6 ? vec3(0.92, 0.84, 0.66) : (pale < 0.85 ? vec3(0.76, 0.70, 0.62) : vec3(0.62, 0.45, 0.30)));
	h.gable = h.rise;
	h.state = lot_state(t, seed);
	if (h.state == 1) { // the walls stand, open to the sky
		h.wall = weathered(h.wall);
		h.roof = vec3(0.17, 0.13, 0.09);
		h.walls *= 0.75 + 0.35 * chance(seed, 510);
		h.rise = 0.001;
	} else if (h.state == 2) { // a low heap of what it was
		h.wall = weathered(h.wall) * 0.8;
		h.roof = weathered(mix(h.wall, TIMBER_OLD, chance(seed, 510)));
		h.walls = 0.010;
		h.rise = 0.016;
	}
	return true;
}

// A house with a pitched roof: a box up to the eaves and a ridge along its x above.
void gabled(inout Thing best, vec3 o, vec3 d, House h) {
	float slope = h.rise / h.wide.y;
	float enter = -1e5;
	float leave = 1e5;
	int face = 0;
	vec3 normal = vec3(0.0, 0.0, 1.0);
	for (int i = 0; i < 7; i++) {
		vec3 n = i < 2 ? vec3(i == 0 ? 1.0 : -1.0, 0.0, 0.0) : (i < 4 ? vec3(0.0, i == 2 ? 1.0 : -1.0, 0.0) : (i == 4 ? vec3(0.0, 0.0, -1.0) : vec3(0.0, i == 5 ? slope : -slope, 1.0)));
		float limit = i < 2 ? h.wide.x : (i < 4 ? h.wide.y : (i == 4 ? 0.0 : h.walls + h.rise));
		float speed = dot(n, d);
		float room = limit - dot(n, o);
		if (abs(speed) < 1e-6) {
			if (room < 0.0) return;
			continue;
		}
		float at = room / speed;
		if (speed < 0.0) {
			if (at > enter) { enter = at; face = i; normal = n; }
		} else leave = min(leave, at);
		if (enter > leave) return;
	}
	bool roofed = face >= 5;
	take(best, enter, normalize(normal), roofed ? h.roof : h.wall, h.state == 2 ? 1.0 : (roofed ? 0.45 : 0.15));
}

// The houses of a small hex, along a line: lot by lot in the order the line crosses them, so the first one hit is the nearest.
void town_houses(inout Thing best, vec3 o, vec3 d, int number, Town t, int river, int flow) {
	float down = abs(d.z) < 1e-6 ? 1e-6 : d.z;
	float a = -o.z / down;
	float b = (HOUSE_TALL - o.z) / down;
	float from = max(0.0, min(a, b));
	float to = min(best.t, max(a, b));
	if (from >= to) return;
	int open = town_open(t, number);
	vec2 turned = town_turn(number);
	vec2 back = vec2(turned.x, -turned.y);
	vec2 q = times(o.xy, back);
	vec2 v = times(d.xy, back);
	v = vec2(abs(v.x) < 1e-6 ? 1e-6 : v.x, abs(v.y) < 1e-6 ? 1e-6 : v.y);
	float lot = LOT[t.tier];
	ivec2 cell = ivec2(floor((q + v * from) / lot));
	ivec2 step_by = ivec2(sign(v));
	vec2 next = ((vec2(cell) + max(sign(v), vec2(0.0))) * lot - q) / v;
	vec2 per = abs(vec2(lot) / v);
	for (int i = 0; i < 9; i++) {
		House h;
		if (house_on(t, number, cell, open, river, flow, h)) {
			vec3 ol = vec3(q - h.at, o.z);
			vec3 dl = vec3(v, d.z);
			if (h.across) { ol.xy = vec2(ol.y, -ol.x); dl.xy = vec2(dl.y, -dl.x); }
			Thing found = best;
			int pieces = h.state == 1 ? 2 : 1; // a shell keeps the gable at one end
			for (int k = 0; k < pieces; k++) {
				House piece = h;
				vec3 from_it = ol;
				if (k == 1) {
					from_it.x -= h.wide.x - 0.007;
					piece.wide.x = 0.007;
					piece.rise = h.gable;
					piece.roof = h.wall;
				}
				gabled(found, from_it, dl, piece);
			}
			if (found.t < best.t) {
				if (h.across) found.normal.xy = vec2(-found.normal.y, found.normal.x);
				found.normal.xy = times(found.normal.xy, turned);
				best = found;
				return;
			}
		}
		if (min(next.x, next.y) > to) return;
		if (next.x < next.y) { cell.x += step_by.x; next.x += per.x; }
		else { cell.y += step_by.y; next.y += per.y; }
	}
}

float town_disc(vec2 p, float r, float fine) { return 1.0 - smoothstep(r - fine, r + fine, length(p)); }
float town_square(vec2 p, vec2 wide, float fine) { vec2 q = abs(p) - wide; return 1.0 - smoothstep(-fine, fine, max(q.x, q.y)); }

// The ground of a small hex a settlement covers, and from above (where nothing stands) its houses, walls and landmarks.
// off is from its middle, hex_px how big it is on the screen.
vec3 town_ground(vec3 colour, vec2 off, int number, Town t, float hex_px, bool standing) {
	float fine = 0.7 / hex_px;
	int open = town_open(t, number);
	int walls = t.built & 3;
	float edge = 0.5; // from the settlement's edge
	for (int s = 0; s < 6; s++) if ((open & (1 << s)) != 0) edge = min(edge, 0.5 - dot(off, side_way(s)));
	float grain = speck(floor((off + centre(ivec2(number % 97, number % 89))) * 63.0)) - 0.5;
	vec3 paving = t.tier <= 2 ? vec3(0.64, 0.52, 0.34) : (t.tier == 3 ? vec3(0.69, 0.60, 0.44) : vec3(0.70, 0.66, 0.57));
	float trodden = smoothstep(0.0, 0.14, edge + 0.12 * (noise(off * 9.0 + float(number % 53)) - 0.5));
	float overgrown = t.ruin ? 0.65 : float(t.fallen) / 14.0;
	paving = mix(paving, vec3(0.37, 0.43, 0.20) * (0.8 + 0.5 * noise(off * 17.0 + float(number % 31))), overgrown);
	colour = mix(colour, paving * (1.0 + 0.16 * grain * smoothstep(20.0, 50.0, hex_px)), (walls != 0 ? max(trodden, step(0.04, edge)) : trodden) * (t.tier == 1 ? 0.6 : 0.92) * (t.ruin ? 0.75 : 1.0));
	if (standing) return colour;
	int river = extra_of(number, 4).x & 63;
	int flow = extra_of(number, 4).z;
	float soft = max(fine, 0.004);
	vec3 bare = colour;
	if (t.tier == 1) {
		for (int i = 0; i < 5; i++) {
			vec2 p = off - (0.24 + 0.03 * float(i % 2)) * vec2(cos(laid(number) + 1.26 * float(i)), sin(laid(number) + 1.26 * float(i)));
			if (lot_state(t, number * 61 + i) != 0) { // a cold hearth and the poles that fell across it
				colour = mix(colour, vec3(0.20, 0.17, 0.14), town_disc(p, 0.055, soft));
				colour = mix(colour, weathered(TIMBER_OLD), max(town_square(p, vec2(0.095, 0.009), soft), town_square(p - vec2(0.02, 0.0), vec2(0.009, 0.08), soft)));
				continue;
			}
			colour = mix(colour, vec3(0.22, 0.14, 0.09), town_disc(p, 0.11, soft));
			colour = mix(colour, mix(race_colour(t.owner), vec3(0.85, 0.72, 0.5), 0.25) * (p.x < p.y ? 1.15 : 0.82), town_disc(p, 0.085, soft));
		}
	} else {
		vec2 turned = town_turn(number);
		vec2 q = times(off, vec2(turned.x, -turned.y));
		// The house of this lot, and a shadow to its lower right.
		ivec2 cell = ivec2(floor(q / LOT[t.tier]));
		House h;
		if (house_on(t, number, cell, open, river, flow, h)) {
			vec2 p = q - h.at;
			vec2 wide = h.across ? h.wide.yx : h.wide;
			if (h.state == 0) {
				colour = mix(colour, vec3(0.20, 0.14, 0.12), 0.6 * town_square(p - times(vec2(0.02, -0.022), vec2(turned.x, -turned.y)), wide, soft));
				float side_of_ridge = h.across ? p.x : p.y;
				colour = mix(colour, h.roof * (side_of_ridge > 0.0 ? 1.18 : 0.78), town_square(p, wide, soft));
			} else if (h.state == 1) { // walls round a dark floor
				colour = mix(colour, h.wall, town_square(p, wide, soft));
				colour = mix(colour, h.roof, town_square(p, wide * 0.68, soft));
			} else {
				float broken = noise(p * 70.0 + float(number % 41));
				colour = mix(colour, h.roof * (0.7 + 0.7 * broken), town_square(p, wide * 1.1, soft) * step(0.3, broken));
			}
		}
	}
	for (int j = 0; j < 6; j++) {
		vec2 at;
		if (!town_lot(t, number, j, at)) continue;
		vec2 p = off - at;
		if (j == 0) { // stalls round a well
			for (int i = 0; i < 4; i++) {
				vec2 q = p - 0.085 * vec2(cos(1.5708 * float(i) + 0.78), sin(1.5708 * float(i) + 0.78));
				colour = mix(colour, i % 2 == 0 ? vec3(0.95, 0.30, 0.20) : vec3(1.0, 0.82, 0.25), town_square(q, vec2(0.042, 0.032), soft));
				colour = mix(colour, vec3(0.97, 0.95, 0.88), town_square(q, vec2(0.012, 0.032), soft));
			}
			colour = mix(colour, vec3(0.35, 0.55, 0.75), town_disc(p, 0.028, soft));
		} else if (j == 1) { // a temple: a cross of pale roofs with a gilded middle
			float shape = max(town_square(p, vec2(0.125, 0.055), soft), town_square(p, vec2(0.055, 0.105), soft));
			colour = mix(colour, vec3(0.25, 0.18, 0.14), town_disc(p, 0.15, soft) * 0.35);
			colour = mix(colour, vec3(0.97, 0.95, 0.90), shape);
			colour = mix(colour, vec3(1.0, 0.80, 0.20), town_disc(p, 0.042, soft));
		} else if (j == 2) { // a castle: a walled square with a tower at each corner
			colour = mix(colour, vec3(0.30, 0.28, 0.28), town_square(p, vec2(0.145), soft));
			colour = mix(colour, vec3(0.80, 0.77, 0.71), town_square(p, vec2(0.125), soft));
			colour = mix(colour, race_colour(t.owner), town_square(p, vec2(0.055), soft));
			for (int i = 0; i < 4; i++) {
				vec2 q = p - vec2(i < 2 ? -0.13 : 0.13, i % 2 == 0 ? -0.13 : 0.13);
				colour = mix(colour, vec3(0.30, 0.28, 0.28), town_disc(q, 0.055, soft));
				colour = mix(colour, race_colour(t.owner) * 1.15, town_disc(q, 0.035, soft));
			}
		} else if (j == 4) { // a granary: two round thatched bins on a raised floor
			colour = mix(colour, vec3(0.30, 0.20, 0.12), town_square(p, vec2(0.095, 0.068), soft));
			for (int i = 0; i < 2; i++) {
				vec2 q = p - vec2(i == 0 ? -0.037 : 0.045, 0.0);
				colour = mix(colour, vec3(0.62, 0.45, 0.20), town_disc(q, i == 0 ? 0.056 : 0.046, soft));
				colour = mix(colour, vec3(0.92, 0.74, 0.34), town_disc(q, i == 0 ? 0.030 : 0.024, soft));
			}
		} else if (j == 5) { // a well: a ring of stones round dark water
			colour = mix(colour, vec3(0.25, 0.19, 0.14), town_disc(p, 0.072, soft) * 0.5);
			colour = mix(colour, vec3(0.86, 0.83, 0.76), town_disc(p, 0.056, soft));
			colour = mix(colour, vec3(0.14, 0.30, 0.52), town_disc(p, 0.033, soft));
		} else { // a mill and its sails
			colour = mix(colour, vec3(0.88, 0.83, 0.70), town_disc(p, 0.07, soft));
			vec2 q = vec2(p.x + p.y, p.y - p.x) * 0.7071;
			float sails = max(town_square(q, vec2(0.125, 0.017), soft), town_square(q, vec2(0.017, 0.125), soft));
			colour = mix(colour, vec3(0.32, 0.20, 0.12), sails);
		}
	}
	if (t.dock != 0) {
		vec2 at;
		vec2 way;
		dock_frame(t, river, at, way);
		vec2 p = off - at;
		vec2 q = vec2(dot(p, way), dot(p, vec2(-way.y, way.x)));
		vec3 planks = vec3(0.55, 0.37, 0.20) * (fract(q.x * 22.0) < 0.2 ? 0.7 : 1.0);
		if (t.dock == 1) { // a landing: one jetty and a boat beside it
			colour = mix(colour, planks, town_square(q, vec2(0.16, 0.032), soft));
			colour = mix(colour, vec3(0.32, 0.18, 0.09), town_disc((q - vec2(0.08, 0.078)) * vec2(0.45, 1.0), 0.030, soft) * (t.ruin ? 0.0 : 1.0));
		} else { // a harbour: a stone quay, two jetties, boats and a light
			colour = mix(colour, vec3(0.70, 0.67, 0.60), town_square(q - vec2(-0.09, 0.0), vec2(0.035, 0.17), soft));
			colour = mix(colour, planks, town_square(vec2(q.x - 0.04, abs(q.y) - 0.09), vec2(0.11, 0.024), soft));
			if (!t.ruin) {
				colour = mix(colour, vec3(0.32, 0.18, 0.09), town_disc((q - vec2(0.07, -0.02)) * vec2(0.45, 1.0), 0.034, soft));
				colour = mix(colour, vec3(0.97, 0.93, 0.82), town_square(q - vec2(0.07, -0.02), vec2(0.010, 0.040), soft));
				colour = mix(colour, vec3(0.32, 0.18, 0.09), town_disc((q - vec2(0.09, 0.15)) * vec2(0.45, 1.0), 0.032, soft));
			}
			colour = mix(colour, vec3(0.95, 0.93, 0.88), town_disc(q - vec2(-0.09, -0.15), 0.045, soft));
			colour = mix(colour, vec3(1.0, 0.72, 0.18), town_disc(q - vec2(-0.09, -0.15), 0.020, soft) * (t.ruin ? 0.0 : 1.0));
		}
	}
	if (t.ruin && distance(colour, bare) > 0.002) colour = mix(bare, weathered(colour), 0.8); // what was built, faintly grey
	if (walls != 0 || t.raising) {
		for (int s = 0; s < 6; s++) {
			if ((open & (1 << s)) == 0 || (t.dock != 0 && s == t.dock_side)) continue; // open to the water
			float out_by = dot(off, side_way(s));
			float along = dot(off, vec2(-side_way(s).y, side_way(s).x));
			float line = (1.0 - smoothstep(0.030, 0.030 + 2.0 * fine, abs(out_by - 0.43))) * step(abs(along), 0.265);
			if (river != 0 && from_river(off, river, flow) < 0.03) line = 0.0;
			vec3 stuff = walls >= 2 ? vec3(0.82, 0.79, 0.72) : vec3(0.42, 0.27, 0.14);
			float footing = 1.0;
			if (t.raising && s % 2 == 0) { // new work: its footing laid in lengths
				line *= step(0.4, fract(along * 9.0));
				stuff = vec3(0.93, 0.76, 0.47);
			} else if (walls == 0) line = 0.0;
			if (walls == 0 && s % 2 != 0) footing = 0.0;
			if (wall_gap(t, number, s)) {
				line *= step(0.55, fract(along * 5.0 + chance(number, 512 + s)));
				footing = 0.5;
			}
			if (t.ruin) stuff = weathered(stuff);
			colour = mix(colour, vec3(0.18, 0.13, 0.10), (1.0 - smoothstep(0.050, 0.050 + 2.0 * fine, abs(out_by - 0.43))) * step(abs(along), 0.27) * 0.7 * footing);
			colour = mix(colour, stuff * (walls >= 2 && fract(along * 16.0) < 0.3 ? 0.75 : 1.0), line);
			if (walls == 3 && !t.ruin) colour = mix(colour, vec3(0.35, 0.80, 1.0), line * step(fract(along * 5.0), 0.16)); // ward stones
		}
	}
	return colour;
}
