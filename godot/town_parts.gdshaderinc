// The standing things of a settlement that aren't houses: a camp's tents, walls, the landmarks, the waterside, what ruins
// are strewn with and the capital's flag, as parts in groups for works_things (see works.gdshaderinc, which includes this,
// and towns.gdshaderinc).
// Groups 0 to 5 are a camp's tents, or else the wall on each side; 6 to 11 the landmarks; 12 the flag; 13 the landing or
// harbour; 14 to 16 the bushes and fallen beams of a ruin.

const int TOWN_GROUPS = 17;
const int TENT = 0;
const int WALL = 1;
const int MARKET = 2;
const int TEMPLE = 3;
const int CASTLE = 4;
const int MILL = 5;
const int FLAG = 6;
const int GRANARY = 7;
const int WELL = 8;
const int LANDING = 9;
const int HARBOUR = 10;
const int FALLEN_TENT = 11;
const int CLUTTER = 12;
const int RAISING = 13;

void town_group(inout Group g, int i, int number, Town town) {
	float turned = laid(number);
	if (i < 6) {
		if (town.tier == 1) {
			if (i < 5) {
				bool down = lot_state(town, number * 61 + i) != 0;
				stands(g, down ? FALLEN_TENT : TENT, i, down ? 4 : 3, (0.24 + 0.03 * float(i % 2)) * heading(turned + 1.26 * float(i)),
					down ? heading(turned + float(i) * 2.0) : vec2(1.0, 0.0), 0.13);
			}
		} else if (((town.built & 3) != 0 || town.raising) && !town_beside(town.mask, number % 7, i)
				&& !(town.dock != 0 && i == town.dock_side)) { // no wall across the way to the water
			vec2 along = vec2(-side_way(i).y, side_way(i).x);
			if (town.raising && i % 2 == 0) stands(g, RAISING, i, 6, side_way(i) * 0.43, along, 0.28);
			else if ((town.built & 3) != 0) stands(g, WALL, i, 6, side_way(i) * 0.43, along, 0.31);
		}
	} else if (i < 12) {
		int j = i - 6;
		vec2 at;
		if (town_lot(town, number, j, at))
			stands(g, j < 4 ? MARKET + j : GRANARY + j - 4, 0, j == 0 ? 9 : (j == 1 ? 6 : (j == 2 ? 11 : (j == 3 ? 5 : (j == 4 ? 9 : 6)))), at, vec2(1.0, 0.0), j == 2 ? 0.20 : (j == 5 ? 0.09 : 0.16));
	} else if (i == 12) {
		if (town.capital && number % 7 == town.anchor) stands(g, FLAG, 0, 3, vec2(0.0, -0.27), vec2(1.0, 0.0), 0.10);
	} else if (i == 13) {
		if (town.dock != 0) {
			vec2 at;
			vec2 way;
			dock_frame(town, extra_of(number, 4).x & 63, at, way);
			stands(g, town.dock == 1 ? LANDING : HARBOUR, 0, town.dock == 1 ? 5 : 11, at, way, 0.22);
		}
	} else if (town.ruin || (town.fallen >= 3 && i == 14)) {
		int n = i - 14;
		stands(g, CLUTTER, n, 3, (0.09 + 0.10 * float(n)) * heading(turned + 0.6 + 2.3 * float(n)), heading(turned + float(n) * 1.9), 0.11);
	}
}

void town_part(inout Part p, Group g, int k, int number, Town town) {
	vec3 hue = race_colour(town.owner);
	vec3 stone_of = vec3(0.80, 0.77, 0.70);
	if (g.kind == TENT) { // a tent in the race's colour
		if (k == 0) solid(p, CONE, vec3(0.0), vec3(0.105, 0.008, 0.17), mix(hue, vec3(0.85, 0.72, 0.50), 0.25) * (0.9 + 0.2 * chance(number, 423 + g.n)), 0.35);
		else if (k == 1) solid(p, CONE, vec3(0.0), vec3(0.110, 0.095, 0.030), TIMBER, 0.3);
		else solid(p, CONE, vec3(0.0, 0.0, 0.15), vec3(0.012, 0.022, 0.06), TIMBER * 0.7, 0.2);
	} else if (g.kind == WALL) {
		bool gate = g.n == int(chance(number / 7, 510) * 5.99);
		bool stone = (town.built & 3) >= 2;
		if (wall_gap(town, number, g.n)) { // come down: a few stumps of it
			if (k < 3) solid(p, BOX, vec3(-0.18 + 0.17 * float(k), 0.012 * float(k - 1), 0.012 + 0.012 * chance(number, 513 + g.n + k)),
				vec3(0.040, 0.024, 0.020), weathered(stone ? stone_of : TIMBER), 1.0);
		} else if (k == 5) { // a warded wall's stone, alight
			if ((town.built & 3) == 3) solid(p, BALL, vec3(-0.12, 0.0, 0.150), vec3(0.026), vec3(0.35, 0.80, 1.0), 0.0);
		} else if (stone) { // stone: a wall with its battlements and a tower at one end
			if (k < 2) {
				if (gate) solid(p, BOX, vec3(k == 0 ? -0.165 : 0.165, 0.0, 0.055), vec3(0.085, 0.028, 0.055), stone_of * 0.92, 0.6);
				else if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.055), vec3(0.25, 0.028, 0.055), stone_of * 0.92, 0.6);
			} else if (k == 2) solid(p, BOX, vec3(gate ? 0.0 : 0.02, 0.0, gate ? 0.118 : 0.122), gate ? vec3(0.08, 0.030, 0.018) : vec3(0.035, 0.030, 0.014), stone_of, 0.4);
			else if (k == 3) solid(p, CONE, vec3(0.248, 0.0, 0.0), vec3(0.048, 0.046, 0.165), stone_of, 0.6);
			else solid(p, CONE, vec3(0.248, 0.0, 0.165), vec3(0.060, 0.004, 0.075), hue * 0.9, 0.4);
		} else { // a palisade of sharpened stakes
			if (k == 0) solid(p, BOX, vec3(gate ? -0.165 : 0.0, 0.0, 0.042), vec3(gate ? 0.085 : 0.25, 0.018, 0.042), TIMBER * 0.95, 0.8);
			else if (k == 1) { if (gate) solid(p, BOX, vec3(0.165, 0.0, 0.042), vec3(0.085, 0.018, 0.042), TIMBER * 0.95, 0.8); }
			else solid(p, CONE, vec3(k == 2 ? -0.245 : (k == 3 ? -0.085 : 0.085), 0.0, 0.0), vec3(0.028, 0.004, 0.125), TIMBER * 1.2, 0.5);
		}
	} else if (g.kind == MARKET) { // a market: four stalls round its cross
		if (k < 8) {
			int s = k / 2;
			vec3 at = vec3(0.095 * heading(1.5708 * float(s) + 0.78), 0.0);
			if (k % 2 == 0) solid(p, BOX, at + vec3(0.0, 0.0, 0.030), vec3(0.030, 0.022, 0.030), TIMBER, 0.3);
			else solid(p, CONE, at + vec3(0.0, 0.0, 0.066), vec3(0.058, 0.004, 0.040), s % 2 == 0 ? vec3(0.95, 0.30, 0.20) : vec3(1.0, 0.84, 0.30), 0.3);
		} else solid(p, CONE, vec3(0.0), vec3(0.020, 0.008, 0.095), stone_of * 0.9, 0.4);
	} else if (g.kind == TEMPLE) { // a temple: a pale hall under a stepped roof, with a gilded tower
		vec3 pale = vec3(0.97, 0.94, 0.86);
		if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.012), vec3(0.14, 0.085, 0.012), stone_of, 0.4);
		else if (k == 1) solid(p, BOX, vec3(0.02, 0.0, 0.075), vec3(0.105, 0.062, 0.055), pale, 0.15);
		else if (k == 2) solid(p, BOX, vec3(0.02, 0.0, 0.145), vec3(0.115, 0.045, 0.016), hue, 0.4);
		else if (k == 3) solid(p, BOX, vec3(-0.095, 0.0, 0.135), vec3(0.042, 0.042, 0.135), pale, 0.2);
		else if (k == 4) solid(p, CONE, vec3(-0.095, 0.0, 0.270), vec3(0.060, 0.004, 0.14), hue * 1.1, 0.4);
		else solid(p, BALL, vec3(-0.095, 0.0, 0.415), vec3(0.020), vec3(1.0, 0.82, 0.22), 0.1);
	} else if (g.kind == CASTLE) { // a castle: a keep among four towers
		vec3 grey = vec3(0.72, 0.69, 0.64);
		if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.050), vec3(0.135, 0.135, 0.050), grey * 0.9, 0.6);
		else if (k == 1) solid(p, BOX, vec3(0.0, 0.0, 0.180), vec3(0.070, 0.070, 0.105), grey, 0.5);
		else if (k == 2) solid(p, CONE, vec3(0.0, 0.0, 0.285), vec3(0.105, 0.004, 0.13), hue, 0.4);
		else {
			int s = (k - 3) / 2;
			vec3 at = vec3(s < 2 ? -0.135 : 0.135, s % 2 == 0 ? -0.135 : 0.135, 0.0);
			if (k % 2 == 1) solid(p, CONE, at, vec3(0.050, 0.046, 0.215), grey * 1.08, 0.5);
			else solid(p, CONE, at + vec3(0.0, 0.0, 0.215), vec3(0.065, 0.004, 0.095), hue * 1.15, 0.3);
		}
	} else if (g.kind == MILL) { // a mill: a round tower, its cap and its sails
		if (k == 0) solid(p, CONE, vec3(0.0), vec3(0.082, 0.050, 0.21), vec3(0.93, 0.88, 0.74), 0.4);
		else if (k == 1) solid(p, CONE, vec3(0.0, 0.0, 0.21), vec3(0.065, 0.006, 0.075), hue * 0.85, 0.4);
		else if (k == 2) solid(p, BOX, vec3(0.0, -0.078, 0.20), vec3(0.150, 0.006, 0.020), vec3(0.45, 0.30, 0.18), 0.3);
		else if (k == 3) solid(p, BOX, vec3(0.0, -0.078, 0.20), vec3(0.020, 0.006, 0.150), vec3(0.45, 0.30, 0.18), 0.3);
		else solid(p, BALL, vec3(0.0, -0.085, 0.20), vec3(0.022), vec3(0.25, 0.18, 0.12), 0.1);
	} else if (g.kind == GRANARY) { // two thatched bins on a floor raised off the damp and the rats
		vec3 straw = vec3(0.93, 0.74, 0.32);
		vec3 clay = vec3(0.74, 0.54, 0.32);
		if (k < 4) solid(p, BOX, vec3(k < 2 ? -0.065 : 0.065, k % 2 == 0 ? -0.045 : 0.045, 0.016), vec3(0.010, 0.010, 0.016), TIMBER * 0.7, 0.2);
		else if (k == 4) solid(p, BOX, vec3(0.0, 0.0, 0.037), vec3(0.090, 0.062, 0.007), TIMBER, 0.3);
		else if (k == 5) solid(p, CONE, vec3(-0.037, 0.0, 0.043), vec3(0.040, 0.047, 0.085), clay, 0.5);
		else if (k == 6) solid(p, CONE, vec3(-0.037, 0.0, 0.126), vec3(0.060, 0.004, 0.060), straw, 0.8);
		else if (k == 7) solid(p, CONE, vec3(0.046, 0.0, 0.043), vec3(0.032, 0.038, 0.065), clay * 0.92, 0.5);
		else solid(p, CONE, vec3(0.046, 0.0, 0.106), vec3(0.050, 0.004, 0.048), straw * 0.9, 0.8);
		if (town.ruin && (k == 6 || k == 8)) p.solid = 0;
	} else if (g.kind == WELL) { // a stone ring, two posts and a little roof over the bucket
		if (k == 0) solid(p, CONE, vec3(0.0), vec3(0.056, 0.052, 0.040), stone_of, 0.8);
		else if (k == 1) solid(p, CONE, vec3(0.0, 0.0, 0.040), vec3(0.036, 0.036, 0.003), vec3(0.14, 0.30, 0.52), 0.1);
		else if (k < 4) solid(p, BOX, vec3(k == 2 ? -0.052 : 0.052, 0.0, 0.078), vec3(0.007, 0.007, 0.052), TIMBER, 0.2);
		else if (k == 4) solid(p, CONE, vec3(0.0, 0.0, 0.128), vec3(0.075, 0.004, 0.050), hue * 0.95, 0.4);
		else solid(p, BOX, vec3(0.0, 0.0, 0.082), vec3(0.014, 0.014, 0.015), TIMBER * 1.3, 0.2);
		if (town.ruin && k >= 3) p.solid = 0; // one post left
	} else if (g.kind == LANDING) { // a jetty of planks and a boat tied up to it
		if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.024), vec3(0.160, 0.032, 0.006), TIMBER * 1.15, 0.6);
		else if (k < 3) solid(p, BOX, vec3(0.14, k == 1 ? -0.032 : 0.032, 0.022), vec3(0.009, 0.009, 0.026), TIMBER * 0.7, 0.2);
		else if (town.ruin) return;
		else if (k == 3) solid(p, BALL, vec3(0.08, 0.078, 0.018), vec3(0.070, 0.030, 0.026), vec3(0.55, 0.33, 0.17), 0.3);
		else solid(p, BOX, vec3(0.08, 0.078, 0.040), vec3(0.044, 0.018, 0.004), vec3(0.30, 0.18, 0.09), 0.2);
	} else if (g.kind == HARBOUR) { // a stone quay, two jetties, boats, crates and a light
		if (k == 0) solid(p, BOX, vec3(-0.09, 0.0, 0.020), vec3(0.035, 0.170, 0.020), stone_of * 0.9, 0.8);
		else if (k < 3) solid(p, BOX, vec3(0.04, k == 1 ? -0.09 : 0.09, 0.024), vec3(0.110, 0.024, 0.006), TIMBER * 1.15, 0.6);
		else if (k == 7) solid(p, CONE, vec3(-0.09, -0.15, 0.0), vec3(0.046, 0.028, 0.210), vec3(0.95, 0.93, 0.88), 0.4);
		else if (town.ruin) return;
		else if (k < 5) solid(p, BALL, k == 3 ? vec3(0.07, -0.02, 0.020) : vec3(0.09, 0.15, 0.018), vec3(0.075, 0.032, 0.028), vec3(0.55, 0.33, 0.17), 0.3);
		else if (k == 5) solid(p, BOX, vec3(0.07, -0.02, 0.110), vec3(0.005, 0.005, 0.085), TIMBER * 0.8, 0.2);
		else if (k == 6) solid(p, BALL, vec3(0.068, -0.02, 0.130), vec3(0.008, 0.050, 0.052), vec3(0.97, 0.93, 0.82), 0.25);
		else if (k == 8) solid(p, BALL, vec3(-0.09, -0.15, 0.228), vec3(0.024), vec3(1.0, 0.72, 0.18), 0.0);
		else solid(p, BOX, vec3(-0.09, k == 9 ? 0.07 : 0.115, 0.060), vec3(0.022, 0.018, 0.020), TIMBER * (k == 9 ? 1.4 : 1.1), 0.5);
	} else if (g.kind == FALLEN_TENT) { // the hide slumped, its poles lying, the fire long out
		if (k == 0) solid(p, CONE, vec3(0.0), vec3(0.100, 0.045, 0.026), weathered(vec3(0.85, 0.72, 0.50)), 0.7);
		else if (k == 1) solid(p, BOX, vec3(0.020, 0.035, 0.032), vec3(0.105, 0.007, 0.007), weathered(TIMBER), 0.4);
		else if (k == 2) solid(p, BOX, vec3(-0.045, -0.015, 0.014), vec3(0.007, 0.090, 0.007), weathered(TIMBER), 0.4);
		else solid(p, CONE, vec3(0.085, -0.070, 0.0), vec3(0.042, 0.036, 0.008), vec3(0.22, 0.19, 0.16), 1.0);
	} else if (g.kind == CLUTTER) { // bushes come up where people were, and a beam that fell
		vec3 leaf = mix(vec3(0.24, 0.40, 0.14), vec3(0.45, 0.50, 0.20), chance(number, 514 + g.n));
		if (k == 0) solid(p, BALL, vec3(0.0, 0.0, 0.030), vec3(0.052, 0.050, 0.044), leaf, 0.9);
		else if (k == 1) solid(p, BALL, vec3(0.045, 0.025, 0.018), vec3(0.034, 0.034, 0.028), leaf * 1.2, 0.9);
		else solid(p, BOX, vec3(-0.035, -0.045, 0.012), vec3(0.085, 0.010, 0.010), weathered(TIMBER), 0.6);
	} else if (g.kind == RAISING) { // a wall going up: its footing, scaffolding and the stuff stacked by it
		vec3 stuff = (town.built & 3) != 0 ? stone_of : SAWN;
		if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.014), vec3(0.250, 0.028, 0.014), stuff * 0.85, 0.7);
		else if (k < 4) solid(p, BOX, vec3(0.20 * float(k - 2), -0.040, 0.075), vec3(0.008, 0.008, 0.075), TIMBER, 0.2);
		else if (k == 4) solid(p, BOX, vec3(0.0, -0.040, 0.118), vec3(0.220, 0.014, 0.006), TIMBER * 1.3, 0.3);
		else solid(p, BOX, vec3(0.09, -0.085, 0.022), vec3(0.045, 0.022, 0.022), stuff, 0.6);
	} else { // the capital's flag
		if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.22), vec3(0.008, 0.008, 0.22), TIMBER * 0.7, 0.1);
		else if (k == 1) solid(p, BOX, vec3(0.062, 0.0, 0.385), vec3(0.058, 0.005, 0.038), hue * 1.15, 0.1);
		else solid(p, BALL, vec3(0.0, 0.0, 0.452), vec3(0.022), vec3(1.0, 0.82, 0.22), 0.1);
	}
	// Abandoned: what stood high has come down, towers are broken off and everything has weathered.
	if (town.ruin && p.solid != 0 && g.kind != FALLEN_TENT && g.kind != CLUTTER) {
		if (p.c.z > 0.14) p.solid = 0;
		else if (p.solid == CONE && p.wide.z > 0.12) p.wide.z *= 0.6;
		p.colour = weathered(p.colour);
		p.ends = p.colour;
	}
}
