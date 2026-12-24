// What the history uses the small hexes for: farmland, camps of hunters and foragers, logging grounds, mines, quarries, pastures and
// fishing grounds. Every level 4 hex in use shows one of them: marks on the ground on every level (the upper ones look down to the very
// same small hexes), and on level 4 close up things standing on it. FolkMap in sim/Planet says which is which. Display only.

const int USE_FARM = 1;
const int USE_CAMP = 2;
const int USE_LOGGING = 3;
const int USE_MINE = 4;
const int USE_QUARRY = 5;
const int USE_PASTURE = 6;
const int USE_GRAZED = 40; // a resting field with a beast or two of a herd out on it: only for works_things, no use of its own
const int USE_FISHING = 7;
const int USE_ORCHARD = 8;
const int USE_RACKS = 9;
// Not in the texture: what stands on built land that has been let go, or has fallen. (10 is USE_TOWN.)
const int USE_NEGLECTED = 11;
const int USE_RUIN = 12;
const int USE_LOGGING_LEFT = 13; // a logging camp nobody keeps: a rotting stack and old stumps
const int USE_FISHING_LEFT = 14; // a fishing camp nobody keeps: a swamped boat and broken posts

// The 24 bits of a level 3 hex in one of the folk texture's four parts.
int part_bits(int parent, int part) {
	ivec3 v = ivec3(texelFetch(folk, ivec2(parent % WIDE, parent / WIDE + folk_rows.z + part * (small_row / 4)), 0).rgb * 255.0 + 0.5);
	return v.x | (v.y << 8) | (v.z << 16);
}
int work_bits(int parent) { return part_bits(parent, 1); } // what its small hexes are used for
int state_bits(int parent) { return part_bits(parent, 3); } // what has become of its built land, and the soil

// A level 4 hex's use: its low three bits are in the colour channels, the fourth in the alpha, one bit a child.
int use_at(int number) {
	int parent = number / 7;
	int k = number % 7;
	int high = int(texelFetch(folk, ivec2(parent % WIDE, parent / WIDE + folk_rows.z + small_row / 4), 0).a * 255.0 + 0.5);
	return ((work_bits(parent) >> (3 * k)) & 7) | (((high >> k) & 1) << 3);
}

// What has become of a level 4 hex's built land.
int state_of(int number) { return (state_bits(number / 7) >> (3 * (number % 7))) & 7; }

// What a level 4 hex is used for, or 0. Land painted over since keeps nothing that can't stand on it.
int use_of(int number) {
	if (!history || (layers & 2) == 0) return 0;
	int use = use_at(number);
	return use != USE_FISHING && land_of(number, 4) <= 2 ? 0 : use;
}

// Whether a small hex is the first of its level 3 hex's in that use that is still kept up: the first field has the farmhouse,
// the first camp the tents. A neglected field still counts, so the farmhouse doesn't move when one is left for a while.
bool first_of(int number, int use) {
	int states = state_bits(number / 7);
	for (int k = 0; k < number % 7; k++)
		if (use_at(number - number % 7 + k) == use && ((states >> (3 * k)) & 7) < (use == USE_FARM ? LAND_SCRUB : LAND_NEGLECTED)) return false;
	return true;
}

// What a camp's small hex holds besides two drying racks: the camp itself has 3 tents and a fire, the hunting ground round it
// a lone tent and two hides pegged out to cure.
int tents_at(int number) { return first_of(number, USE_CAMP) ? 3 : 1; }

vec2 around(float angle, float reach) { return reach * vec2(cos(angle), sin(angle)); }
vec2 hide_at(int number, int i) { return around(laid(number) + 1.7 + float(i) * 0.95, 0.20 + 0.07 * float(i)); }

// Where a boat goes: on the river if the hex has one and is land.
vec2 boat_spot(int number, int i, bool water, int river) {
	if (!water && river != 0) {
		int seen = 0;
		for (int s = 0; s < 6; s++) {
			if ((river & (1 << s)) == 0) continue;
			if (seen == i) return side_way(s) * 0.26;
			seen++;
		}
	}
	return around(laid(number) + float(i) * 3.4, 0.19 + 0.05 * float(i));
}

// The herd of a level 3 hex's pastures (FolkMap, B of the settlements' part): the animal in bits 0-4, and in bits 5-7 how many
// to draw on each of its small hexes.
int herd_byte(int parent) { return part_bits(parent, 2) >> 16; }
int beasts_on(int number) { return herd_byte(number / 7) >> 5; }

// The animals a pasture keeps: its herd's kind, or where none is told, by the lie of the land.
int tame_kind(int number) {
	int kept = herd_byte(number / 7) & 31;
	if (kept != 0) return kept;
	int land = land_of(number, 4);
	float roll = chance(number / 7, 421);
	if (land == 15 || land == 11) return 14;
	if (land == 3 || land == 4) return 9;
	if (land == 7 || land == 8) return roll < 0.6 ? 8 : 9;
	return roll < 0.5 ? 5 : (roll < 0.85 ? 8 : 10);
}

// ---- Marks on the ground ----

float disc(vec2 p, float r, float fine) { return 1.0 - smoothstep(r - fine, r + fine, length(p)); }

float bar(vec2 p, vec2 a, vec2 b, float half_width, float fine) {
	vec2 to = b - a;
	float d = length(p - a - to * clamp(dot(p - a, to) / dot(to, to), 0.0, 1.0));
	return 1.0 - smoothstep(half_width - fine, half_width + fine, d);
}

// Built land let go: weeds (and on a pasture its broken fence), then bushes, then young trees; or where it has fallen, bare
// patches and rails in the grass. Where things stand on it (standing) only the ground is drawn. Only what was fenced shows a
// fence, and only a pasture has things standing on it while neglected.
vec3 let_go(vec3 colour, vec2 off, int number, int state, float hex_px, bool standing, bool fenced) {
	float fine = 0.7 / hex_px;
	float edge = 0.5;
	for (int s = 0; s < 6; s++) edge = min(edge, 0.5 - dot(off, side_way(s)));
	float within = smoothstep(0.03 - fine, 0.03 + fine, edge);
	float patches = noise(off * 11.0 + float(number % 47));
	float near = smoothstep(14.0, 40.0, hex_px);
	float turned = laid(number);
	vec3 ground = state == LAND_NEGLECTED ? vec3(0.55, 0.56, 0.27) : (state == LAND_SCRUB ? vec3(0.42, 0.50, 0.24) :
		(state == LAND_YOUNG ? vec3(0.27, 0.43, 0.20) : vec3(0.57, 0.50, 0.33)));
	ground += 0.12 * (speck(floor((off + centre(ivec2(number % 97, number % 89))) * 63.0)) - 0.5) * near;
	colour = mix(colour, ground, within * (0.35 + 0.4 * smoothstep(0.35, 0.65, patches)));
	float seen = smoothstep(5.0, 11.0, hex_px);
	if ((standing && (fenced || state != LAND_NEGLECTED)) || seen <= 0.0) return colour;
	vec3 drawn = colour;
	if (state == LAND_SCRUB || state == LAND_YOUNG) {
		for (int i = 0; i < 7; i++) {
			vec2 p = off - (i == 6 ? vec2(0.0) : around(turned + float(i) * 1.047, 0.27));
			float wide = state == LAND_SCRUB ? 0.060 : 0.095;
			drawn = mix(drawn, vec3(0.13, 0.25, 0.10), disc(p - vec2(0.02, -0.02), wide, fine));
			drawn = mix(drawn, state == LAND_SCRUB ? vec3(0.34, 0.47, 0.20) : vec3(0.22, 0.44, 0.18), disc(p, wide * 0.8, fine));
		}
	} else {
		for (int s = 0; s < 6 && (fenced || state == LAND_RUIN); s++) {
			if (chance(number, 470 + s) > (state == LAND_RUIN ? 0.45 : 0.7)) continue;
			vec2 way = side_way(s);
			vec2 along = vec2(-way.y, way.x);
			vec2 a = way * 0.43 - along * 0.20;
			vec2 b = way * (state == LAND_RUIN ? 0.33 : 0.43) + along * (chance(number, 476 + s) < 0.5 ? 0.02 : 0.20);
			drawn = mix(drawn, vec3(0.36, 0.25, 0.14), bar(off, a, b, 0.016, fine));
		}
		if (state == LAND_RUIN) drawn = mix(drawn, vec3(0.24, 0.16, 0.09), disc(off - around(turned, 0.2), 0.045, fine));
		else for (int i = 0; i < 6; i++)
			drawn = mix(drawn, vec3(0.30, 0.42, 0.14), disc(off - around(turned + float(i) * 2.4, 0.07 + 0.045 * float(i)), 0.04, fine));
	}
	return mix(colour, drawn, seen);
}

// The ground of a small hex in use: its own colour of worked earth, and unless things stand on it, the things as seen from above.
// off is from its middle, hex_px how big it is on the screen.
vec3 use_ground(vec3 colour, vec2 off, int number, int use, int bits, float hex_px, bool standing, float seconds) {
	int state = state_of(number);
	if (use == USE_FARM && state == LAND_NEGLECTED) // still the same field
		return draw_field(colour, off, number, bits, hex_px, state, (state_bits(number / 7) >> 21) & 3);
	if (state >= LAND_NEGLECTED) {
		// Water stays water: only what was left on it shows.
		if (!(use == USE_FISHING && land_of(number, 4) <= 2)) colour = let_go(colour, off, number, state, hex_px, standing, use == USE_PASTURE);
		float left = smoothstep(5.0, 11.0, hex_px);
		if (standing || left <= 0.0 || (use != USE_LOGGING && use != USE_FISHING)) return colour;
		float edged = 0.7 / hex_px;
		float angle = laid(number);
		vec3 old = colour;
		if (use == USE_LOGGING) {
			for (int i = 0; i < 5; i++) old = mix(old, vec3(0.42, 0.34, 0.25), disc(off - around(angle + float(i) * 2.4, 0.08 + 0.06 * float(i)), 0.045, edged));
			vec2 way = around(angle, 0.12);
			old = mix(old, vec3(0.34, 0.28, 0.20), bar(off, -way, way, 0.04, edged));
		} else {
			vec2 way = around(angle, 0.09);
			vec2 at = around(angle + 2.0, 0.16);
			old = mix(old, vec3(0.30, 0.26, 0.20), bar(off, at - way, at + way, 0.05, edged));
			for (int i = 0; i < 3; i++) old = mix(old, vec3(0.22, 0.17, 0.12), disc(off - around(angle + 4.0 + float(i) * 0.5, 0.27), 0.028, edged));
		}
		return mix(colour, old, left);
	}
	// A resting garden of people who don't farm yet (drawn as a camp otherwise) shows as the fallow field it is.
	if (use == USE_FARM || state == LAND_FALLOW) return draw_field(colour, off, number, bits, hex_px, state, (state_bits(number / 7) >> 21) & 3);
	float fine = 0.7 / hex_px;
	float edge = 0.5;
	for (int s = 0; s < 6; s++) edge = min(edge, 0.5 - dot(off, side_way(s)));
	float within = smoothstep(0.03 - fine, 0.03 + fine, edge);
	float ragged = noise(off * 9.0 + float(number % 53));
	float grain = speck(floor((off + centre(ivec2(number % 97, number % 89))) * 63.0)) - 0.5;
	float near = smoothstep(14.0, 40.0, hex_px);
	bool water = land_of(number, 4) <= 2;
	float turned = laid(number);

	// The ground.
	if (use == USE_CAMP || use == USE_RACKS) colour = mix(colour, vec3(0.62, 0.48, 0.28) + 0.10 * grain * near, 0.72 * within * smoothstep(0.62, 0.36, length(off) + 0.3 * ragged));
	else if (use == USE_ORCHARD) colour = mix(colour, vec3(0.50, 0.66, 0.30) + 0.08 * grain * near, 0.6 * within);
	else if (use == USE_LOGGING) colour = mix(colour, vec3(0.58, 0.40, 0.22) + 0.16 * grain * near, (0.55 + 0.3 * step(0.45, ragged)) * within);
	else if (use == USE_MINE) colour = mix(colour, vec3(0.40, 0.37, 0.36) + 0.22 * grain * near, 0.82 * within * smoothstep(0.66, 0.42, length(off) + 0.35 * ragged));
	else if (use == USE_QUARRY) {
		float step_at = floor(clamp((0.46 - length(off) + 0.1 * ragged) * 9.0, 0.0, 3.0));
		colour = mix(colour, vec3(0.86, 0.82, 0.72) * (1.0 - 0.11 * step_at) + 0.08 * grain * near, 0.9 * within * step(0.5, step_at));
	} else if (use == USE_PASTURE) {
		colour = mix(colour, vec3(0.56, 0.72, 0.30) + 0.08 * grain * near, 0.6 * within);
		int gate = int(chance(number, 422) * 5.99);
		int side = side_of(off);
		float fence = (1.0 - smoothstep(0.022, 0.022 + 2.0 * fine, abs(edge - 0.07))) * (side == gate ? step(0.13, abs(dot(off, vec2(-side_way(side).y, side_way(side).x)))) : 1.0);
		colour = mix(colour, vec3(0.45, 0.30, 0.14), 0.9 * fence * (standing ? 0.35 : 1.0) * smoothstep(6.0, 14.0, hex_px));
	}
	if (standing) return colour;

	float seen = smoothstep(5.0, 11.0, hex_px);
	if (seen <= 0.0) return colour;
	vec3 drawn = colour;
	if (use == USE_ORCHARD) { // trees in their rows: small while young, dotted with fruit once they bear
		float big = state == LAND_SOWN ? 0.04 : 0.09;
		for (int i = 0; i < 7; i++) {
			vec2 p = off - (i == 6 ? vec2(0.0) : around(float(i) * 1.047, 0.27));
			drawn = mix(drawn, vec3(0.13, 0.28, 0.11), disc(p - vec2(0.015, -0.015), big, fine));
			drawn = mix(drawn, vec3(0.27, 0.52, 0.20), disc(p, big * 0.82, fine));
			if (state != LAND_SOWN) drawn = mix(drawn, vec3(0.90, 0.28, 0.18), disc(p - vec2(0.025, 0.02), 0.02, fine));
		}
	} else if (use == USE_RACKS) { // racks of drying meat and fish
		for (int i = 0; i < 4; i++) {
			vec2 at = around(turned + float(i) * 1.571, 0.21);
			vec2 way = vec2(-at.y, at.x) / length(at) * 0.11;
			drawn = mix(drawn, vec3(0.30, 0.20, 0.12), bar(off, at - way, at + way, 0.038, fine));
			drawn = mix(drawn, vec3(0.78, 0.34, 0.20), bar(off, at - way * 0.85, at + way * 0.85, 0.022, fine));
		}
	} else if (use == USE_CAMP) {
		int tents = tents_at(number);
		for (int i = 0; i < tents; i++) {
			vec2 p = off - around(turned + float(i) * 1.25, 0.24);
			drawn = mix(drawn, vec3(0.30, 0.20, 0.12), disc(p, 0.115, fine));
			drawn = mix(drawn, p.x + p.y > 0.0 ? vec3(0.72, 0.56, 0.36) : vec3(0.95, 0.83, 0.60), disc(p, 0.09, fine));
			drawn = mix(drawn, vec3(0.25, 0.16, 0.10), disc(p, 0.025, fine));
		}
		if (tents > 1) drawn = mix(drawn, vec3(1.0, 0.55, 0.12), disc(off, 0.05, fine));
		else for (int i = 0; i < 2; i++) {
			vec2 p = off - hide_at(number, i);
			drawn = mix(drawn, vec3(0.35, 0.22, 0.13), step(max(abs(p.x), abs(p.y)), 0.085));
			drawn = mix(drawn, vec3(0.80, 0.55, 0.34), step(max(abs(p.x), abs(p.y)), 0.062));
		}
		for (int i = 0; i < 2; i++) {
			vec2 at = around(turned + 3.9 + float(i) * 1.0, 0.27);
			vec2 way = vec2(-at.y, at.x) / length(at) * 0.10;
			drawn = mix(drawn, vec3(0.62, 0.20, 0.14), bar(off, at - way, at + way, 0.025, fine));
		}
	} else if (use == USE_LOGGING) {
		for (int i = 0; i < 7; i++) {
			vec2 p = off - around(turned + float(i) * 2.4, 0.07 + 0.052 * float(i));
			drawn = mix(drawn, vec3(0.30, 0.20, 0.11), disc(p, 0.052, fine));
			drawn = mix(drawn, vec3(0.92, 0.75, 0.48), disc(p, 0.033, fine));
		}
		for (int i = 0; i < 2; i++) {
			vec2 at = around(turned + 1.2 + float(i) * 3.1, 0.22);
			vec2 along = vec2(cos(turned + float(i) * 1.9), sin(turned + float(i) * 1.9));
			vec2 aside = vec2(-along.y, along.x) * 0.045;
			for (int k = -1; k <= 1; k++) {
				vec2 a = at + aside * float(k) - along * 0.11;
				vec2 b = at + aside * float(k) + along * 0.11;
				drawn = mix(drawn, vec3(0.22, 0.13, 0.07), bar(off, a, b, 0.026, fine));
				drawn = mix(drawn, vec3(0.55, 0.35, 0.18), bar(off, a, b, 0.014, fine));
				drawn = mix(drawn, vec3(0.93, 0.78, 0.50), disc(off - b, 0.020, fine));
			}
		}
	} else if (use == USE_MINE) {
		vec2 p = off - around(turned, 0.22);
		drawn = mix(drawn, vec3(0.45, 0.30, 0.16), disc(p, 0.12, fine));
		drawn = mix(drawn, vec3(0.05, 0.04, 0.05), disc(p, 0.07, fine));
		for (int i = 0; i < 2; i++) {
			vec2 q = off - around(turned + 2.3 + float(i) * 0.9, 0.25);
			drawn = mix(drawn, vec3(0.24, 0.22, 0.22), disc(q, 0.11 - 0.02 * float(i), fine));
			drawn = mix(drawn, vec3(0.62, 0.58, 0.55), disc(q - vec2(-0.025, 0.025), 0.05, fine));
		}
		drawn = mix(drawn, vec3(0.30, 0.20, 0.12), bar(off, around(turned, 0.22), around(turned + 4.2, 0.28), 0.014, fine));
		drawn = mix(drawn, vec3(0.78, 0.42, 0.18), disc(off - around(turned + 4.2, 0.28), 0.045, fine));
	} else if (use == USE_QUARRY) {
		for (int i = 0; i < 5; i++) {
			vec2 p = off - around(turned + float(i) * 1.3, 0.17 + 0.03 * float(i % 3));
			drawn = mix(drawn, vec3(0.45, 0.40, 0.33), step(max(abs(p.x), abs(p.y)), 0.062));
			drawn = mix(drawn, vec3(0.97, 0.94, 0.86), step(max(abs(p.x + 0.012), abs(p.y - 0.012)), 0.045));
		}
	} else if (use == USE_PASTURE) {
		int kind = tame_kind(number);
		vec3 coat = kind == 8 ? vec3(0.97, 0.95, 0.88) : (kind == 9 ? vec3(0.75, 0.70, 0.62) : (kind == 10 ? vec3(0.60, 0.31, 0.12) : (kind == 7 ? vec3(0.62, 0.40, 0.36) : vec3(0.36, 0.18, 0.09))));
		for (int i = 0; i < beasts_on(number); i++) {
			vec2 p = off - around(turned + float(i) * 1.7, 0.12 + 0.05 * float(i));
			vec2 way = around(turned + float(i) * 2.9, 0.035);
			drawn = mix(drawn, coat * 0.45, bar(off, around(turned + float(i) * 1.7, 0.12 + 0.05 * float(i)) - way, around(turned + float(i) * 1.7, 0.12 + 0.05 * float(i)) + way, 0.048, fine));
			drawn = mix(drawn, coat, bar(off, around(turned + float(i) * 1.7, 0.12 + 0.05 * float(i)) - way, around(turned + float(i) * 1.7, 0.12 + 0.05 * float(i)) + way, 0.032, fine));
			drawn = mix(drawn, coat * 0.6, disc(p - way * 1.9, 0.025, fine));
		}
	} else if (use == USE_FISHING) {
		int river = extra_of(number, 4).x & 63;
		for (int i = 0; i < 2; i++) {
			if (!water && i == 1 && river == 0) break;
			vec2 at = boat_spot(number, i, water, river);
			vec2 along = around(turned + float(i) * 1.4, 0.085);
			drawn = mix(drawn, vec3(0.85, 0.95, 1.0), 0.55 * bar(off, at - along * 2.1, at - along, 0.018, fine) * float(water));
			drawn = mix(drawn, vec3(0.20, 0.11, 0.05), bar(off, at - along, at + along, 0.058, fine));
			drawn = mix(drawn, vec3(0.72, 0.48, 0.24), bar(off, at - along * 0.9, at + along * 0.9, 0.036, fine));
			drawn = mix(drawn, vec3(0.96, 0.94, 0.86), bar(off, at - vec2(-along.y, along.x) * 0.5, at + vec2(-along.y, along.x) * 0.5, 0.016, fine));
		}
		for (int i = 0; i < (chance(number, 425) < 0.34 ? 6 : 0); i++) { // a net's floats
			vec2 p = off - around(turned + 1.7 + float(i) * 0.3, 0.30);
			drawn = mix(drawn, i % 2 == 0 ? vec3(0.95, 0.40, 0.20) : vec3(0.95, 0.90, 0.75), disc(p, 0.022, fine));
		}
	}
	return mix(colour, drawn, seen);
}

// The use of the small hex at a spot in a hex of any level.
vec3 works_over(vec3 colour, ivec2 h, vec2 off, int number, int on, float hex_px, float seconds) {
	if ((layers & 2) == 0) return colour;
	bool standing = on == 4 && hex_px > STANDING;
	if (on < 4) {
		vec2 spot = centre(h) + off;
		for (int i = on; i < 4; i++) {
			spot = times(spot, ZOOM);
			hex_px /= ROOT7;
		}
		ivec2 small = hex_at(spot);
		off = spot - centre(small);
		number = number_of(small, 4);
	}
	int use = use_of(number);
	return use == 0 ? colour : use_ground(colour, off, number, use, work_bits(number / 7), hex_px, standing, seconds);
}

// ---- Things standing on them ----
//
// The shader compiler copies a function into every place that calls it, and a big shader runs slower everywhere, even where none of
// the copies runs. So these aren't drawn by calls, one for each plank: works_things has one call for each kind of solid, and asks
// for the parts one at a time, as numbers. The parts come in groups (a tent, a rack, a side of fence, a beast), so that a line of
// sight nowhere near a group never looks at its parts.

// Is the line anywhere near this spot?
bool near_line(vec3 o, vec3 d, vec2 at, float reach) {
	vec2 rel = o.xy - at;
	float a = dot(d.xy, d.xy);
	vec2 miss = rel + d.xy * (a < 1e-6 ? 0.0 : max(0.0, -dot(rel, d.xy) / a));
	return dot(miss, miss) <= reach * reach;
}

// A box, its middle at c, half so wide each way.
void box(inout Thing best, vec3 o, vec3 d, vec3 c, vec3 wide, vec3 colour, float grain) {
	vec3 to = vec3(abs(d.x) < 1e-6 ? 1e-6 : d.x, abs(d.y) < 1e-6 ? 1e-6 : d.y, abs(d.z) < 1e-6 ? 1e-6 : d.z);
	vec3 a = (c - wide - o) / to;
	vec3 b = (c + wide - o) / to;
	vec3 first = min(a, b);
	vec3 last = max(a, b);
	float enter = max(first.x, max(first.y, first.z));
	if (enter > min(last.x, min(last.y, last.z))) return;
	vec3 normal = first.x >= enter ? vec3(-sign(to.x), 0.0, 0.0) : (first.y >= enter ? vec3(0.0, -sign(to.y), 0.0) : vec3(0.0, 0.0, -sign(to.z)));
	take(best, enter, normal, colour, grain);
}

const int BOX = 1;  // wide: half its size each way
const int BALL = 2; // wide: its half-widths
const int CONE = 3; // wide: the width at the foot and at the top, and how high it is
const float WORKS_TALL = 0.36; // nothing here stands higher than this

struct Part {
	int solid;   // 0 for none
	vec3 c;      // where in the group
	vec3 wide;
	vec3 colour;
	vec3 ends;   // a box's faces along x: the sawn ends of a log
	float grain;
};

struct Group {
	int parts;   // 0 for none
	int kind;    // which sort of group of its use
	int n;       // which one of that sort
	vec2 at;     // where it stands
	vec2 way;    // which way it's turned: its x
	float reach; // how far its parts go from at
};

const vec3 TIMBER = vec3(0.46, 0.30, 0.16);
const vec3 SAWN = vec3(0.93, 0.76, 0.47);

void solid(inout Part p, int kind, vec3 c, vec3 wide, vec3 colour, float grain) {
	p.solid = kind;
	p.c = c;
	p.wide = wide;
	p.colour = colour;
	p.ends = colour;
	p.grain = grain;
}

void stands(inout Group g, int kind, int n, int parts, vec2 at, vec2 way, float reach) {
	g.kind = kind;
	g.n = n;
	g.parts = parts;
	g.at = at;
	g.way = way;
	g.reach = reach;
}

vec2 heading(float angle) { return vec2(cos(angle), sin(angle)); }

// The most groups any use has.
const int GROUPS = 11;

#include "res://town_parts.gdshaderinc"

void group_of(inout Group g, int i, int use, int number, bool water, int river, Town town) {
	float turned = laid(number);
	if (use == USE_TOWN) town_group(g, i, number, town);
	else if (use == USE_NEGLECTED) { // 6 sides of a broken fence, some gone, and 5 clumps of weeds
		if (i < 6) {
			if (chance(number, 470 + i) <= 0.7) stands(g, 0, i, 4, side_way(i) * 0.43, vec2(-side_way(i).y, side_way(i).x), 0.26);
		} else stands(g, 1, i - 6, 3, around(turned + float(i) * 2.4, 0.07 + 0.052 * float(i - 6)), heading(turned + float(i)), 0.07);
	} else if (use == USE_RUIN) { // fallen sides of fence and the one post left
		if (i < 6) {
			if (chance(number, 470 + i) <= 0.45) stands(g, 0, i, 3, side_way(i) * 0.36, vec2(-side_way(i).y, side_way(i).x), 0.27);
		} else if (i == 6) stands(g, 1, 0, 2, around(turned, 0.2), vec2(1.0, 0.0), 0.05);
	}
	else if (use == USE_CAMP) { // up to 3 tents, up to 2 drying racks, a fire
		int tents = tents_at(number);
		if (i < tents) stands(g, 0, i, 4, around(turned + float(i) * 1.25, 0.24), vec2(1.0, 0.0), 0.125);
		else if (i >= 3 && i < 5) {
			vec2 at = around(turned + 3.9 + float(i - 3), 0.27);
			stands(g, 1, i - 3, 7, at, vec2(-at.y, at.x) / length(at), 0.125);
		} else if (i == 5 && tents > 1) stands(g, 2, 0, 3, vec2(0.0), vec2(1.0, 0.0), 0.06);
		else if (i >= 6 && i < 8 && tents == 1) stands(g, 3, i - 6, 2, hide_at(number, i - 6), heading(turned + float(i)), 0.11);
	} else if (use == USE_RACKS) { // 4 drying racks, as a camp's
		if (i < 4) {
			vec2 at = around(turned + float(i) * 1.571, 0.21);
			stands(g, 1, i, 7, at, vec2(-at.y, at.x) / length(at), 0.125);
		}
	} else if (use == USE_LOGGING_LEFT) { // one stack going to rot, a few old stumps
		if (i == 0) stands(g, 0, 0, 6, around(turned + 1.2, 0.22), heading(turned), 0.14);
		else if (i < 6) stands(g, 1, i - 1, 2, around(turned + float(i + 2) * 2.4, 0.10 + 0.05 * float(i)), vec2(1.0, 0.0), 0.042);
	} else if (use == USE_FISHING_LEFT) { // a swamped boat, and the posts of a rack
		if (i == 0) stands(g, 0, 1, 2, boat_spot(number, 0, water, river), heading(turned), 0.15);
		else if (i == 1) {
			vec2 at = around(turned + 2.6, 0.24);
			stands(g, 2, 0, 3, at, vec2(-at.y, at.x) / length(at), 0.12);
		}
	} else if (use == USE_LOGGING) { // 2 stacks of felled trunks, 8 stumps
		if (i < 2) stands(g, 0, i, 6, around(turned + 1.2 + float(i) * 3.1, 0.22), heading(turned + float(i) * 1.9), 0.14);
		else {
			int s = i - 2;
			vec2 at = around(turned + float(s) * 2.4, 0.07 + 0.048 * float(s));
			if (length(at - around(turned + 1.2, 0.22)) >= 0.12 && length(at - around(turned + 4.3, 0.22)) >= 0.12) stands(g, 1, s, 2, at, vec2(1.0, 0.0), 0.042);
		}
	} else if (use == USE_MINE) { // the pit head, 2 spoil heaps, a cart, a shed
		vec2 at = around(turned, 0.24);
		if (i == 0) stands(g, 0, 0, 11, at, at / length(at), 0.14);
		else if (i < 3) stands(g, 1, i - 1, 1, around(turned + 2.3 + float(i - 1) * 0.9, 0.26), vec2(1.0, 0.0), 0.135);
		else if (i == 3) stands(g, 2, 0, 6, around(turned + 4.3, 0.27), heading(turned), 0.085);
		else if (i == 4) stands(g, 3, 0, 2, around(turned + 5.3, 0.28), vec2(1.0, 0.0), 0.09);
	} else if (use == USE_QUARRY) { // the face being cut, 5 cut blocks, a crane
		vec2 at = around(turned, 0.24);
		if (i == 0) stands(g, 0, 0, 3, at, vec2(-at.y, at.x) / length(at), 0.21);
		else if (i < 6) stands(g, 1, i - 1, 1, around(turned + 1.7 + float(i - 1) * 0.75, 0.16 + 0.06 * float((i - 1) % 3)), vec2(1.0, 0.0), 0.05);
		else if (i == 6) stands(g, 2, 0, 4, around(turned + 2.2, 0.08), heading(turned), 0.17);
	} else if (use == USE_PASTURE) { // 6 sides of fence, one left open for the gate, and up to 5 beasts
		if (i < 6) {
			if (i != int(chance(number, 422) * 5.99)) stands(g, 0, i, 5, side_way(i) * 0.43, vec2(-side_way(i).y, side_way(i).x), 0.26);
		} else {
			int kind = tame_kind(number);
			int n = i - 6;
			if (n < beasts_on(number))
				stands(g, 1, n, 7, around(turned + float(n) * 1.7, 0.10 + 0.055 * float(n)), heading(6.2831853 * chance(number, 460 + n)), 0.19);
		}
	} else if (use == USE_GRAZED) { // loose on the fallow, no fence
		if (i < min(2, beasts_on(number)))
			stands(g, 1, i, 7, around(turned + float(i) * 2.6, 0.14 + 0.08 * float(i)), heading(6.2831853 * chance(number, 460 + i)), 0.19);
	} else if (use == USE_FISHING) { // 2 boats, a net's floats at sea, a rack of nets ashore
		if (i < 2) {
			if (water || i == 0 || river != 0) stands(g, 0, i, 5, boat_spot(number, i, water, river), heading(turned + float(i) * 1.4), 0.15);
		} else if (water) {
			if (i < 8 && chance(number, 425) < 0.34) stands(g, 1, i - 2, 1, around(turned + 1.7 + float(i - 2) * 0.3, 0.30), vec2(1.0, 0.0), 0.025);
		} else if (i == 2) {
			vec2 at = around(turned + 2.6, 0.24);
			stands(g, 2, 0, 4, at, vec2(-at.y, at.x) / length(at), 0.12);
		}
	}
}

void neglected_part(inout Part p, Group g, int k, int number) {
	vec3 grey = vec3(0.45, 0.38, 0.28); // weathered timber
	if (g.kind == 0) { // three posts, some short, and a rail that may have dropped
		if (k < 3) {
			float high = chance(number, 480 + g.n * 3 + k) < 0.35 ? 0.018 : 0.040;
			solid(p, BOX, vec3(0.235 * float(k - 1), 0.0, high), vec3(0.011, 0.011, high), grey, 0.5);
		} else if (chance(number, 500 + g.n) < 0.5) solid(p, BOX, vec3(0.0, 0.0, 0.064), vec3(0.245, 0.006, 0.007), grey * 1.15, 0.5);
		else solid(p, BOX, vec3(-0.10, 0.012, 0.012), vec3(0.13, 0.008, 0.008), grey, 0.5);
	} else { // tall weeds
		vec3 green = mix(vec3(0.36, 0.48, 0.16), vec3(0.62, 0.58, 0.28), chance(number, 510 + g.n));
		solid(p, CONE, vec3(k == 0 ? 0.0 : (k == 1 ? 0.035 : -0.028), k == 2 ? 0.025 : -0.008 * float(k), 0.0),
			vec3(0.020, 0.002, 0.085 - 0.018 * float(k)), green * (1.0 - 0.1 * float(k)), 0.9);
	}
}

void ruin_part(inout Part p, Group g, int k, int number) {
	vec3 rot = vec3(0.38, 0.29, 0.19);
	if (g.kind == 0) { // rails in the grass and a stump of a post
		if (k < 2) solid(p, BOX, vec3(k == 0 ? -0.11 : 0.12, k == 0 ? -0.02 : 0.03, 0.008), vec3(0.105, 0.008, 0.008), rot * (1.0 + 0.2 * float(k)), 0.6);
		else solid(p, BOX, vec3(0.22 * (chance(number, 520 + g.n) - 0.5), 0.0, 0.012), vec3(0.012, 0.012, 0.012), rot, 0.5);
	} else if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.070), vec3(0.014, 0.014, 0.070), rot, 0.5); // the post still up
	else solid(p, BALL, vec3(0.0, 0.0, 0.140), vec3(0.018, 0.018, 0.010), rot * 1.25, 0.3);
}

void camp_part(inout Part p, Group g, int k, int number, float clock) {
	if (g.kind == 0) { // a tent of hides, its poles poking out of the top
		if (k == 0) solid(p, CONE, vec3(0.0), vec3(0.115, 0.008, 0.19), (g.n == 1 ? vec3(0.78, 0.58, 0.36) : vec3(0.93, 0.80, 0.56)) * (0.92 + 0.16 * chance(number, 423 + g.n)), 0.35);
		else if (k == 1) solid(p, CONE, vec3(0.0, 0.0, 0.035), vec3(0.098, 0.082, 0.022), vec3(0.58, 0.22, 0.14), 0.2);
		else if (k == 2) solid(p, CONE, vec3(0.0, 0.0, 0.17), vec3(0.012, 0.022, 0.06), TIMBER * 0.7, 0.2);
		else solid(p, BALL, vec3(-normalize(g.at) * 0.095, 0.025), vec3(0.030, 0.030, 0.045), vec3(0.22, 0.13, 0.08), 0.1);
	} else if (g.kind == 1) { // a drying rack hung with meat
		if (k < 2) solid(p, BOX, vec3(k == 0 ? -0.10 : 0.10, 0.0, 0.065), vec3(0.009, 0.009, 0.065), TIMBER, 0.2);
		else if (k == 2) solid(p, BOX, vec3(0.0, 0.0, 0.128), vec3(0.115, 0.008, 0.008), TIMBER * 1.2, 0.2);
		else solid(p, BOX, vec3(-0.066 + 0.044 * float(k - 3), 0.0, 0.095 - 0.006 * float((k - 3) % 2)), vec3(0.015, 0.022, 0.028), k % 2 == 1 ? vec3(0.68, 0.19, 0.13) : vec3(0.80, 0.36, 0.20), 0.3);
	} else if (g.kind == 3) { // a hide pegged out on the ground
		if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.008), vec3(0.082, 0.064, 0.008), TIMBER * 0.75, 0.3);
		else solid(p, BOX, vec3(0.0, 0.0, 0.018), vec3(0.062, 0.046, 0.006), g.n == 0 ? vec3(0.82, 0.57, 0.35) : vec3(0.70, 0.45, 0.28), 0.7);
	} else { // the fire on its stones
		float lick = 0.012 * sin(clock * 9.0 + float(number % 17));
		if (k == 0) solid(p, CONE, vec3(0.0), vec3(0.055, 0.050, 0.018), vec3(0.55, 0.52, 0.50), 0.8);
		else if (k == 1) solid(p, CONE, vec3(0.0), vec3(0.030, 0.002, 0.085 + lick), vec3(1.0, 0.50, 0.08), 0.5);
		else solid(p, CONE, vec3(0.008, 0.006, 0.0), vec3(0.016, 0.001, 0.055 - lick), vec3(1.0, 0.85, 0.25), 0.3);
	}
}

void logging_part(inout Part p, Group g, int k, int number) {
	if (g.kind == 0) { // trunks stacked 3, 2 and 1, their sawn ends pale
		float across = k < 3 ? (float(k) - 1.0) * 0.050 : (k < 5 ? (float(k) - 3.5) * 0.050 : 0.0);
		float up = k < 3 ? 0.026 : (k < 5 ? 0.069 : 0.112);
		solid(p, BOX, vec3(0.0, across, up), vec3(0.118, 0.022, 0.022), TIMBER * (0.85 + 0.3 * chance(number, 430 + k)), 0.4);
		p.ends = SAWN;
	} else {
		float high = 0.030 + 0.030 * chance(number, 440 + g.n);
		if (k == 0) solid(p, CONE, vec3(0.0), vec3(0.040, 0.032, high), TIMBER * 0.8, 0.4);
		else solid(p, BALL, vec3(0.0, 0.0, high), vec3(0.032, 0.032, 0.007), SAWN, 0.2);
	}
}

void mine_part(inout Part p, Group g, int k) {
	if (g.kind == 0) { // a shaft under a timber frame with its wheel
		if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.010), vec3(0.075, 0.075, 0.010), TIMBER * 0.7, 0.4);
		else if (k == 1) solid(p, BOX, vec3(0.0, 0.0, 0.022), vec3(0.052, 0.052, 0.004), vec3(0.05, 0.04, 0.05), 0.0);
		else if (k < 6) solid(p, BOX, vec3(k < 4 ? 0.066 : -0.066, k % 2 == 0 ? 0.066 : -0.066, 0.12), vec3(0.011, 0.011, 0.12), TIMBER, 0.3);
		else if (k < 8) solid(p, BOX, vec3(0.0, k == 6 ? 0.066 : -0.066, 0.240), vec3(0.080, 0.011, 0.011), TIMBER * 1.1, 0.3);
		else if (k == 8) solid(p, CONE, vec3(0.0, 0.0, 0.245), vec3(0.105, 0.006, 0.085), vec3(0.62, 0.28, 0.17), 0.5);
		else if (k == 9) solid(p, BALL, vec3(0.0, 0.0, 0.175), vec3(0.010, 0.040, 0.040), vec3(0.30, 0.30, 0.34), 0.2);
		else solid(p, BOX, vec3(0.0, 0.0, 0.100), vec3(0.003, 0.003, 0.075), vec3(0.25, 0.20, 0.15), 0.1);
	} else if (g.kind == 1) solid(p, CONE, vec3(0.0), vec3(0.13 - 0.03 * float(g.n), 0.008, 0.13 - 0.035 * float(g.n)), vec3(0.47, 0.43, 0.41), 1.0); // spoil
	else if (g.kind == 2) { // a cart of ore
		if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.050), vec3(0.055, 0.036, 0.024), TIMBER, 0.3);
		else if (k == 1) solid(p, BALL, vec3(0.0, 0.0, 0.075), vec3(0.048, 0.030, 0.026), vec3(0.80, 0.44, 0.20), 0.9);
		else solid(p, BALL, vec3(k < 4 ? 0.035 : -0.035, k % 2 == 0 ? 0.040 : -0.040, 0.022), vec3(0.022, 0.008, 0.022), vec3(0.16, 0.12, 0.10), 0.2);
	} else if (k == 0) solid(p, CONE, vec3(0.0), vec3(0.062, 0.062, 0.070), vec3(0.64, 0.52, 0.38), 0.3); // a shed
	else solid(p, CONE, vec3(0.0, 0.0, 0.068), vec3(0.088, 0.006, 0.070), vec3(0.34, 0.30, 0.34), 0.5);
}

void quarry_part(inout Part p, Group g, int k, int number) {
	vec3 pale = vec3(0.90, 0.86, 0.76);
	if (g.kind == 0) { // steps
		if (k == 0) solid(p, BOX, vec3(0.0, -0.035, 0.028), vec3(0.17, 0.040, 0.028), pale * 0.94, 0.5);
		else if (k == 1) solid(p, BOX, vec3(-0.015, 0.020, 0.052), vec3(0.14, 0.032, 0.052), pale * 0.86, 0.5);
		else solid(p, BOX, vec3(0.020, 0.068, 0.072), vec3(0.11, 0.030, 0.072), pale * 0.78, 0.5);
	} else if (g.kind == 1) solid(p, BOX, vec3(0.0, 0.0, 0.030), vec3(0.038, 0.030, 0.030), pale * (0.95 + 0.1 * chance(number, 450 + g.n)), 0.3);
	else { // a crane with a block on its rope
		if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.14), vec3(0.012, 0.012, 0.14), TIMBER, 0.3);
		else if (k == 1) solid(p, BOX, vec3(0.060, 0.0, 0.272), vec3(0.085, 0.009, 0.009), TIMBER * 1.15, 0.3);
		else if (k == 2) solid(p, BOX, vec3(0.135, 0.0, 0.205), vec3(0.003, 0.003, 0.062), vec3(0.25, 0.20, 0.15), 0.1);
		else solid(p, BOX, vec3(0.135, 0.0, 0.130), vec3(0.028, 0.024, 0.022), pale, 0.3);
	}
}

void pasture_part(inout Part p, Group g, int k, int number, float clock) {
	if (g.kind == 0) { // posts and two rails
		if (k < 3) solid(p, BOX, vec3(0.235 * float(k - 1), 0.0, 0.040), vec3(0.011, 0.011, 0.040), TIMBER, 0.2);
		else solid(p, BOX, vec3(0.0, 0.0, k == 3 ? 0.064 : 0.034), vec3(0.245, 0.006, 0.007), TIMBER * 1.4, 0.2);
		return;
	}
	int kind = tame_kind(number); // one of the herd, its head down for the most part
	float own = chance(number, 460 + g.n);
	float graze = step(0.3, fract(clock / (7.0 + 5.0 * own) + own * 3.0));
	float s = kind == 5 || kind == 10 || kind == 14 ? 1.2 : 1.0;
	vec3 coat = kind == 8 ? vec3(0.95, 0.92, 0.84) : (kind == 9 ? vec3(0.74, 0.70, 0.62) : (kind == 10 ? vec3(0.60, 0.31, 0.12) : (kind == 14 ? vec3(0.50, 0.44, 0.40) : (kind == 7 ? vec3(0.62, 0.40, 0.36) : vec3(0.36, 0.18, 0.09)))));
	float leg = (kind == 8 ? 0.046 : 0.072) * s;
	if (k == 0) solid(p, BALL, vec3(0.0, 0.0, leg + 0.040 * s), (kind == 8 ? vec3(0.078, 0.060, 0.056) : vec3(0.092, 0.042, 0.046)) * s, coat, 0.3);
	else if (k == 1) solid(p, BALL, mix(vec3(0.100, 0.0, 0.098), vec3(0.128, 0.0, 0.036 - leg), graze) * s + vec3(0.0, 0.0, leg), vec3(0.038, 0.028, 0.030) * s, kind == 8 ? vec3(0.24, 0.18, 0.15) : coat * 0.9, 0.2);
	else if (k == 2) solid(p, BALL, mix(vec3(0.078, 0.0, leg + 0.070), vec3(0.096, 0.0, leg * 0.85), graze) * vec3(s, s, 1.0), vec3(0.032, 0.024, 0.040) * s, coat, 0.3);
	else solid(p, BOX, vec3((k < 5 ? 0.056 : -0.056) * s, (k % 2 == 0 ? 0.024 : -0.024) * s, leg * 0.6), vec3(0.009 * s, 0.009 * s, leg * 0.6), coat * 0.7, 0.2);
}

void fishing_part(inout Part p, Group g, int k, int number, bool afloat, float clock) {
	if (g.kind == 0) { // a boat; the first of a pair that is on water carries a sail
		float bob = afloat ? 0.006 * sin(clock * 1.6 + float(number % 31) + float(g.n) * 2.0) : 0.0;
		vec3 wood = vec3(0.55, 0.33, 0.17);
		if (k == 0) solid(p, BALL, vec3(0.0, 0.0, 0.020 + bob), vec3(0.125, 0.052, 0.038), wood, 0.3);
		else if (k == 1) solid(p, BOX, vec3(0.0, 0.0, 0.052 + bob), vec3(0.085, 0.034, 0.008), wood * 0.55, 0.2);
		else if (k == 2) solid(p, BALL, vec3(0.115, 0.0, 0.052 + bob), vec3(0.022, 0.012, 0.030), wood * 1.2, 0.2);
		else if (g.n != 0 || !afloat) return;
		else if (k == 3) solid(p, BOX, vec3(0.012, 0.0, 0.17 + bob), vec3(0.008, 0.008, 0.125), TIMBER * 0.8, 0.2);
		else solid(p, BALL, vec3(0.008, 0.0, 0.185 + bob), vec3(0.014, 0.080, 0.082), vec3(0.97, 0.93, 0.82), 0.25);
	} else if (g.kind == 1) solid(p, BALL, vec3(0.0, 0.0, 0.008), vec3(0.022), g.n % 2 == 0 ? vec3(0.95, 0.40, 0.20) : vec3(0.95, 0.90, 0.75), 0.1); // a float
	else if (k < 3) solid(p, BOX, vec3(0.10 * float(k - 1), 0.0, 0.070), vec3(0.008, 0.008, 0.070), TIMBER, 0.2); // nets hung up to dry
	else solid(p, BOX, vec3(0.0, 0.0, 0.085), vec3(0.11, 0.004, 0.045), vec3(0.62, 0.60, 0.46), 1.2);
}

// What stands on a small hex in use (fields have their farmstead, see farms.gdshaderinc). Nothing on land stands in a river.
void works_things(inout Thing best, vec3 o, vec3 d, int number, int use, bool water, int river, int flow, float clock, Town town) {
	if (min(o.z, o.z + d.z * best.t) > (use == USE_TOWN ? TOWN_TALL : WORKS_TALL)) return; // the line passes over everything
	int groups = use == USE_TOWN ? TOWN_GROUPS : GROUPS;
	for (int i = 0; i < groups; i++) {
		Group g;
		g.parts = 0;
		group_of(g, i, use, number, water, river, town);
		if (g.parts == 0 || !near_line(o, d, g.at, g.reach)) continue;
		bool moored = use == USE_TOWN && (g.kind == LANDING || g.kind == HARBOUR); // these belong on the water
		if (!water && river != 0 && !moored && use != USE_FISHING && use != USE_FISHING_LEFT && from_river(g.at, river, flow) < 0.03) continue;
		vec2 aside = vec2(-g.way.y, g.way.x);
		vec2 rel = o.xy - g.at;
		vec3 ol = vec3(dot(rel, g.way), dot(rel, aside), o.z);
		vec3 dl = vec3(dot(d.xy, g.way), dot(d.xy, aside), d.z);
		for (int k = 0; k < g.parts; k++) {
			Part p;
			p.solid = 0;
			if (use == USE_TOWN) town_part(p, g, k, number, town);
			else if (use == USE_NEGLECTED) neglected_part(p, g, k, number);
			else if (use == USE_RUIN) ruin_part(p, g, k, number);
			else if (use == USE_CAMP || use == USE_RACKS) camp_part(p, g, k, number, clock);
			else if (use == USE_LOGGING || use == USE_LOGGING_LEFT) logging_part(p, g, k, number);
			else if (use == USE_MINE) mine_part(p, g, k);
			else if (use == USE_QUARRY) quarry_part(p, g, k, number);
			else if (use == USE_PASTURE || use == USE_GRAZED) pasture_part(p, g, k, number, clock);
			else fishing_part(p, g, k, number, water || river != 0, clock);
			if (p.solid == 0) continue;
			if (use == USE_LOGGING_LEFT || use == USE_FISHING_LEFT) { // weathered grey, and the boat half under
				p.colour = mix(p.colour, vec3(0.40, 0.38, 0.32), 0.7);
				p.ends = mix(p.ends, vec3(0.45, 0.41, 0.32), 0.7);
				if (use == USE_FISHING_LEFT && g.kind == 0) p.c.z -= 0.018;
			}
			Thing found = best;
			if (p.solid == BOX) box(found, ol, dl, p.c, p.wide, p.colour, p.grain);
			else if (p.solid == BALL) blob(found, ol, dl, p.c, p.wide, p.colour, p.grain);
			else cone(found, ol, dl, p.c, p.wide.x, p.wide.y, p.wide.z, p.colour, p.grain);
			if (found.t >= best.t) continue;
			if (p.solid == BOX && abs(found.normal.x) > 0.5) found.colour = p.ends;
			found.normal = vec3(g.way * found.normal.x + aside * found.normal.y, found.normal.z);
			best = found;
		}
	}
}
