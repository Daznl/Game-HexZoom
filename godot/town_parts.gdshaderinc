// The standing things of a settlement that aren't houses: a camp's tents, walls, the landmarks and the capital's flag, as parts
// in groups for works_things (see works.gdshaderinc, which includes this, and towns.gdshaderinc).
// Groups 0 to 5 are a camp's tents, or else the wall on each side; 6 to 9 the landmarks; 10 the flag.

void town_group(inout Group g, int i, int number, Town town) {
	float turned = laid(number);
	if (i < 6) {
		if (town.tier == 1) {
			if (i < 5) stands(g, 0, i, 3, (0.24 + 0.03 * float(i % 2)) * heading(turned + 1.26 * float(i)), vec2(1.0, 0.0), 0.12);
		} else if ((town.built & 3) != 0 && !town_beside(town.mask, number % 7, i))
			stands(g, 1, i, 5, side_way(i) * 0.43, vec2(-side_way(i).y, side_way(i).x), 0.31);
	} else if (i < 10) {
		int j = i - 6;
		vec2 at;
		if (town_lot(town, number, j, at)) stands(g, 2 + j, 0, j == 0 ? 9 : (j == 1 ? 6 : (j == 2 ? 11 : 5)), at, vec2(1.0, 0.0), j == 2 ? 0.20 : 0.16);
	} else if (town.capital && number % 7 == town.anchor) stands(g, 6, 0, 3, vec2(0.0, -0.27), vec2(1.0, 0.0), 0.10);
}

void town_part(inout Part p, Group g, int k, int number, Town town) {
	vec3 hue = race_colour(town.owner);
	vec3 stone_of = vec3(0.80, 0.77, 0.70);
	if (g.kind == 0) { // a tent in the race's colour
		if (k == 0) solid(p, CONE, vec3(0.0), vec3(0.105, 0.008, 0.17), mix(hue, vec3(0.85, 0.72, 0.50), 0.25) * (0.9 + 0.2 * chance(number, 423 + g.n)), 0.35);
		else if (k == 1) solid(p, CONE, vec3(0.0), vec3(0.110, 0.095, 0.030), TIMBER, 0.3);
		else solid(p, CONE, vec3(0.0, 0.0, 0.15), vec3(0.012, 0.022, 0.06), TIMBER * 0.7, 0.2);
	} else if (g.kind == 1) {
		bool gate = g.n == int(chance(number / 7, 510) * 5.99);
		if ((town.built & 3) == 2) { // stone: a wall with its battlements and a tower at one end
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
	} else if (g.kind == 2) { // a market: four stalls round a well
		if (k < 8) {
			int s = k / 2;
			vec3 at = vec3(0.095 * heading(1.5708 * float(s) + 0.78), 0.0);
			if (k % 2 == 0) solid(p, BOX, at + vec3(0.0, 0.0, 0.030), vec3(0.030, 0.022, 0.030), TIMBER, 0.3);
			else solid(p, CONE, at + vec3(0.0, 0.0, 0.066), vec3(0.058, 0.004, 0.040), s % 2 == 0 ? vec3(0.95, 0.30, 0.20) : vec3(1.0, 0.84, 0.30), 0.3);
		} else solid(p, CONE, vec3(0.0), vec3(0.030, 0.028, 0.045), stone_of * 0.8, 0.6);
	} else if (g.kind == 3) { // a temple: a pale hall under a stepped roof, with a gilded tower
		vec3 pale = vec3(0.97, 0.94, 0.86);
		if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.012), vec3(0.14, 0.085, 0.012), stone_of, 0.4);
		else if (k == 1) solid(p, BOX, vec3(0.02, 0.0, 0.075), vec3(0.105, 0.062, 0.055), pale, 0.15);
		else if (k == 2) solid(p, BOX, vec3(0.02, 0.0, 0.145), vec3(0.115, 0.045, 0.016), hue, 0.4);
		else if (k == 3) solid(p, BOX, vec3(-0.095, 0.0, 0.135), vec3(0.042, 0.042, 0.135), pale, 0.2);
		else if (k == 4) solid(p, CONE, vec3(-0.095, 0.0, 0.270), vec3(0.060, 0.004, 0.14), hue * 1.1, 0.4);
		else solid(p, BALL, vec3(-0.095, 0.0, 0.415), vec3(0.020), vec3(1.0, 0.82, 0.22), 0.1);
	} else if (g.kind == 4) { // a castle: a keep among four towers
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
	} else if (g.kind == 5) { // a mill: a round tower, its cap and its sails
		if (k == 0) solid(p, CONE, vec3(0.0), vec3(0.082, 0.050, 0.21), vec3(0.93, 0.88, 0.74), 0.4);
		else if (k == 1) solid(p, CONE, vec3(0.0, 0.0, 0.21), vec3(0.065, 0.006, 0.075), hue * 0.85, 0.4);
		else if (k == 2) solid(p, BOX, vec3(0.0, -0.078, 0.20), vec3(0.150, 0.006, 0.020), vec3(0.45, 0.30, 0.18), 0.3);
		else if (k == 3) solid(p, BOX, vec3(0.0, -0.078, 0.20), vec3(0.020, 0.006, 0.150), vec3(0.45, 0.30, 0.18), 0.3);
		else solid(p, BALL, vec3(0.0, -0.085, 0.20), vec3(0.022), vec3(0.25, 0.18, 0.12), 0.1);
	} else { // the capital's flag
		if (k == 0) solid(p, BOX, vec3(0.0, 0.0, 0.22), vec3(0.008, 0.008, 0.22), TIMBER * 0.7, 0.1);
		else if (k == 1) solid(p, BOX, vec3(0.062, 0.0, 0.385), vec3(0.058, 0.005, 0.038), hue * 1.15, 0.1);
		else solid(p, BALL, vec3(0.0, 0.0, 0.452), vec3(0.022), vec3(1.0, 0.82, 0.22), 0.1);
	}
}
