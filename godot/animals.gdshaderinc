// Wild animals on level 4 hexes: solid shapes like the trees (scenery.gdshaderinc), a few to a hex, that graze and wander a little.
// Which species live where is the world's (HexZoom.Core's Wildlife, one bit each on level 3); which small hexes show them is
// only display. Species numbers are Core's Creature.

const int BEES = 18;

// How often a species is the one a level 3 hex shows, among those living there.
float showing(int kind) {
	if (kind == BEES) return 0.0;       // too small to see
	if (kind == 17) return 0.4;         // wildcats keep out of sight
	if (kind == 0 || kind >= 19) return 1.0; // small game and predators
	return 4.0;
}

// The species the herd of this level 3 hex is, or -1 for none.
int herd_of(int parent, int lives) {
	if (lives == 0 || chance(parent, 200) > 0.36) return -1;
	float total = 0.0;
	for (int k = 0; k < 22; k++) if ((lives & (1 << k)) != 0) total += showing(k);
	float pick = chance(parent, 201) * total;
	for (int k = 0; k < 22; k++) {
		if ((lives & (1 << k)) == 0 || showing(k) <= 0.0) continue;
		pick -= showing(k);
		if (pick <= 0.0) return k;
	}
	return -1;
}

// One animal, facing +x, standing on the origin. graze is how far its head is down (0 to 1), step swings its legs.
void shape(inout Thing best, vec3 o, vec3 d, int kind, float graze, float step_at) {
	// Half its length, width and depth; how long its legs and neck are; how big its head.
	vec3 body = vec3(0.085, 0.036, 0.045);
	float leg = 0.080, neck = 0.075, head = 0.028;
	vec3 coat = vec3(0.60, 0.31, 0.12);       // 10: a horse
	vec3 face = vec3(-1.0);                   // the coat, unless said
	if (kind == 1) { body = vec3(0.065, 0.030, 0.036); leg = 0.082; neck = 0.070; head = 0.024; coat = vec3(0.72, 0.47, 0.20); }
	else if (kind == 2) { body = vec3(0.098, 0.058, 0.064); leg = 0.048; neck = 0.0; head = 0.042; coat = vec3(0.30, 0.18, 0.10); face = vec3(0.14, 0.09, 0.06); }
	else if (kind == 4) { coat = vec3(0.95, 0.95, 0.93); neck = 0.062; }
	else if (kind == 5) { body = vec3(0.096, 0.048, 0.054); leg = 0.060; neck = 0.026; head = 0.034; coat = vec3(0.34, 0.17, 0.09); }
	else if (kind == 6) { body = vec3(0.096, 0.052, 0.056); leg = 0.055; neck = 0.018; head = 0.034; coat = vec3(0.24, 0.26, 0.30); }
	else if (kind == 7) { body = vec3(0.070, 0.040, 0.044); leg = 0.030; neck = 0.0; head = 0.032; coat = vec3(0.30, 0.23, 0.20); }
	else if (kind == 8) { body = vec3(0.064, 0.050, 0.048); leg = 0.040; neck = 0.022; head = 0.025; coat = vec3(0.93, 0.89, 0.78); face = vec3(0.24, 0.18, 0.15); }
	else if (kind == 9) { body = vec3(0.056, 0.031, 0.038); leg = 0.050; neck = 0.040; head = 0.023; coat = vec3(0.74, 0.70, 0.62); }
	else if (kind == 11) { body = vec3(0.070, 0.033, 0.040); leg = 0.062; neck = 0.050; head = 0.028; coat = vec3(0.60, 0.56, 0.55); }
	else if (kind == 12) { body = vec3(0.085, 0.038, 0.048); leg = 0.108; neck = 0.108; head = 0.026; coat = vec3(0.84, 0.64, 0.34); }
	else if (kind == 13) { body = vec3(0.058, 0.030, 0.036); leg = 0.076; neck = 0.108; head = 0.022; coat = vec3(0.80, 0.52, 0.27); }
	else if (kind == 14) { body = vec3(0.072, 0.035, 0.042); leg = 0.064; neck = 0.048; head = 0.027; coat = vec3(0.50, 0.44, 0.40); face = vec3(0.34, 0.28, 0.25); }
	else if (kind == 16) { body = vec3(0.112, 0.074, 0.082); leg = 0.085; neck = 0.012; head = 0.055; coat = vec3(0.54, 0.52, 0.52); }
	else if (kind == 17) { body = vec3(0.040, 0.019, 0.022); leg = 0.030; neck = 0.022; head = 0.019; coat = vec3(0.62, 0.52, 0.36); }
	else if (kind == 19) { body = vec3(0.064, 0.026, 0.031); leg = 0.052; neck = 0.038; head = 0.025; coat = vec3(0.47, 0.48, 0.52); }
	else if (kind == 20) { body = vec3(0.074, 0.028, 0.033); leg = 0.048; neck = 0.030; head = 0.028; coat = vec3(0.90, 0.63, 0.18); }
	else if (kind == 21) { body = vec3(0.078, 0.050, 0.055); leg = 0.040; neck = 0.022; head = 0.036; coat = vec3(0.32, 0.18, 0.08); }
	if (face.x < 0.0) face = coat * 0.92;

	if (kind == 0) { // a rabbit
		vec3 fur = vec3(0.68, 0.56, 0.42);
		blob(best, o, d, vec3(-0.004, 0.0, 0.028), vec3(0.034, 0.025, 0.027), fur, 0.3);
		blob(best, o, d, vec3(0.028, 0.0, 0.050), vec3(0.019), fur, 0.3);
		blob(best, o, d, vec3(0.022, 0.009, 0.082), vec3(0.006, 0.006, 0.024), fur * 1.1, 0.1);
		blob(best, o, d, vec3(0.022, -0.009, 0.082), vec3(0.006, 0.006, 0.024), fur * 1.1, 0.1);
		blob(best, o, d, vec3(-0.038, 0.0, 0.032), vec3(0.012), vec3(0.96), 0.1);
		return;
	}
	if (kind == 3) { // a seal, lying with its head up
		vec3 skin = vec3(0.40, 0.40, 0.44);
		blob(best, o, d, vec3(0.0, 0.0, 0.030), vec3(0.072, 0.034, 0.030), skin, 0.4);
		blob(best, o, d, vec3(-0.075, 0.0, 0.015), vec3(0.030, 0.022, 0.012), skin * 0.85, 0.2);
		blob(best, o, d, vec3(0.062, 0.0, 0.072 - 0.028 * graze), vec3(0.027), skin * 1.05, 0.3);
		blob(best, o, d, vec3(0.046, 0.0, 0.050 - 0.012 * graze), vec3(0.028), skin, 0.3);
		return;
	}
	if (kind == 15) { // a junglefowl, pecking
		vec3 plume = vec3(0.86, 0.38, 0.07);
		blob(best, o, d, vec3(0.0, 0.0, 0.045), vec3(0.031, 0.022, 0.024), plume, 0.3);
		blob(best, o, d, vec3(-0.035, 0.0, 0.070), vec3(0.022, 0.008, 0.026), vec3(0.07, 0.24, 0.18), 0.2);
		vec3 top = mix(vec3(0.030, 0.0, 0.088), vec3(0.052, 0.0, 0.022), graze);
		blob(best, o, d, top, vec3(0.015), plume * 1.15, 0.1);
		blob(best, o, d, top + vec3(0.0, 0.0, 0.016), vec3(0.010, 0.004, 0.009), vec3(0.85, 0.10, 0.08), 0.0);
		cone(best, o, d, vec3(0.008, 0.010, 0.0), 0.005, 0.005, 0.030, vec3(0.80, 0.66, 0.20), 0.0);
		cone(best, o, d, vec3(-0.008, -0.010, 0.0), 0.005, 0.005, 0.030, vec3(0.80, 0.66, 0.20), 0.0);
		return;
	}

	float back = leg + body.z;
	blob(best, o, d, vec3(0.0, 0.0, back), body, coat, 0.3);
	float thick = max(0.008, body.y * 0.24);
	for (int i = 0; i < 4; i++) {
		float fore = i < 2 ? 1.0 : -1.0;
		float beside = i == 0 || i == 2 ? 1.0 : -1.0;
		float swung = 0.018 * step_at * fore * beside;
		cone(best, o, d, vec3(fore * body.x * 0.62 + swung, beside * body.y * 0.60, 0.0), thick * 0.8, thick, leg + body.z * 0.55, coat * 0.74, 0.2);
	}
	// The head, up or down to the grass, on its neck.
	vec3 root = vec3(body.x * 0.72, 0.0, back + body.z * 0.2);
	vec3 up = vec3(body.x + 0.022 + neck * 0.35, 0.0, back + body.z * 0.35 + neck);
	vec3 down = vec3(body.x + 0.045, 0.0, max(head * 1.2, leg * 0.35));
	vec3 at = mix(up, down, graze);
	vec3 along = vec3(head * 0.55, 0.0, 0.0);
	blob(best, o, d, mix(root, at, 0.35), vec3(head * 1.05, head * 0.85, head * 1.05), coat, 0.3);
	blob(best, o, d, mix(root, at, 0.70), vec3(head * 0.90, head * 0.72, head * 0.95), coat, 0.3);
	blob(best, o, d, at + along * 0.5, vec3(head * 1.25, head * 0.85, head * 0.90), face, 0.2);

	for (int i = 0; i < 2; i++) {
		float s = i == 0 ? 1.0 : -1.0;
		vec3 ear = at + vec3(-head * 0.3, s * head * 0.62, head * 0.95);
		if (kind == 1 || kind == 14) { // antlers
			float big = kind == 14 ? 1.45 : 1.0;
			vec3 bone = vec3(0.88, 0.78, 0.55);
			blob(best, o, d, ear + vec3(-0.006, s * 0.010, 0.022) * big, vec3(0.006, 0.006, 0.028) * big, bone, 0.1);
			blob(best, o, d, ear + vec3(0.004, s * 0.022, 0.040) * big, vec3(0.020, 0.005, 0.006) * big, bone, 0.1);
			blob(best, o, d, ear + vec3(-0.016, s * 0.022, 0.052) * big, vec3(0.006, 0.016, 0.006) * big, bone, 0.1);
		} else if (kind == 2 || kind == 5 || kind == 6 || kind == 9) { // horns: out to the side, or back for a goat
			vec3 horn = kind == 6 ? vec3(0.55, 0.52, 0.46) : vec3(0.92, 0.86, 0.68);
			if (kind == 9) blob(best, o, d, ear + vec3(-0.018, 0.0, 0.010), vec3(0.022, 0.005, 0.007), horn * 0.8, 0.1);
			else {
				float wide = kind == 6 ? 1.7 : (kind == 2 ? 0.8 : 1.15);
				blob(best, o, d, ear + vec3(0.0, s * 0.016 * wide, -0.006), vec3(0.007, 0.020 * wide, 0.007), horn, 0.1);
				blob(best, o, d, ear + vec3(0.0, s * 0.033 * wide, 0.008), vec3(0.006, 0.006, 0.014), horn, 0.1);
			}
		} else if (kind == 8) { // curled horns
			blob(best, o, d, at + vec3(-head * 0.3, s * head * 1.05, head * 0.15), vec3(0.017, 0.008, 0.018), vec3(0.72, 0.62, 0.42), 0.4);
		} else if (kind == 16) { // ears like sails, and tusks
			blob(best, o, d, at + vec3(-0.026, s * 0.058, 0.004), vec3(0.012, 0.040, 0.052), coat * 0.88, 0.3);
			blob(best, o, d, at + vec3(0.050, s * 0.028, -0.040), vec3(0.026, 0.006, 0.007), vec3(0.96, 0.94, 0.84), 0.0);
		} else {
			float tall = kind == 11 ? 2.3 : (kind == 2 || kind == 21 ? 0.8 : 1.2);
			blob(best, o, d, ear + vec3(0.0, 0.0, head * 0.25 * (tall - 1.0)), vec3(head * 0.25, head * 0.28, head * 0.45 * tall), coat * 0.80, 0.1);
			if (kind == 7) blob(best, o, d, at + vec3(head * 1.4, s * head * 0.55, 0.0), vec3(0.006, 0.006, 0.014), vec3(0.95, 0.92, 0.80), 0.0);
		}
	}
	if (kind == 16) { // the trunk
		for (int i = 1; i <= 4; i++) {
			float t = float(i) / 4.0;
			blob(best, o, d, at + vec3(head * 0.9 + 0.030 * t, 0.0, -(at.z - 0.025) * t), vec3(0.020 - 0.010 * t, 0.020 - 0.010 * t, 0.028), coat * 0.94, 0.3);
		}
	}
	if (kind == 2) blob(best, o, d, vec3(body.x * 0.42, 0.0, back + body.z * 0.62), vec3(0.058, 0.050, 0.050), coat * 0.72, 0.7); // the hump and shaggy shoulders
	if (kind == 12) {
		blob(best, o, d, vec3(body.x * 0.38, 0.0, back + body.z * 0.95), vec3(0.028, 0.026, 0.034), coat * 0.88, 0.4);
		blob(best, o, d, vec3(-body.x * 0.38, 0.0, back + body.z * 0.95), vec3(0.028, 0.026, 0.034), coat * 0.88, 0.4);
	}
	if (kind == 10 || kind == 4) { // mane and tail
		vec3 hair = kind == 4 ? vec3(0.08) : vec3(0.20, 0.09, 0.04);
		blob(best, o, d, mix(root, at, 0.55) + vec3(-head * 0.5, 0.0, head * 0.85), vec3(head * 0.75, head * 0.30, head * 1.0), hair, 0.5);
		blob(best, o, d, vec3(-body.x - 0.012, 0.0, back - 0.012), vec3(0.016, 0.014, 0.042), hair, 0.5);
	}
	if (kind == 19 || kind == 20 || kind == 17) { // a long tail
		float t = kind == 19 ? 0.028 : 0.040;
		float thin = kind == 19 ? 0.012 : 0.007;
		blob(best, o, d, vec3(-body.x - t * 0.6, 0.0, back - (kind == 19 ? 0.012 : 0.0)), vec3(t, thin, thin), coat * 0.9, 0.3);
		if (kind != 19) blob(best, o, d, vec3(-body.x - t * 1.4, 0.0, back + 0.018), vec3(thin, thin, 0.020), coat * 0.75, 0.3);
	}
	if (kind == 1) blob(best, o, d, vec3(-body.x * 0.9, 0.0, back + 0.006), vec3(0.014, 0.022, 0.022), vec3(0.95, 0.90, 0.78), 0.2); // a pale rump
}

// The animals of a level 4 hex. Each grazes for a while, then walks on round a small ring, smoothly; clock 0 holds them still.
void animals(inout Thing best, vec3 o, vec3 d, int number, int parent, int kind, int river, int flow, float clock, bool thinned) {
	bool big = kind == 16 || kind == 2 || kind == 21;
	bool alone = kind >= 17 && kind != 18;
	int count = alone || (thinned && kind < 17) ? 1 : (big ? 2 : (chance(number, 203) < 0.5 ? 2 : 3));
	float herd_way = 6.2831853 * chance(parent, 204);
	for (int i = 0; i < count; i++) {
		float own = chance(number, 210 + i);
		float u = clock / (6.0 + 4.0 * own) + own * 10.0;
		float walked = smoothstep(0.62, 1.0, fract(u));
		float angle = herd_way + (own - 0.5) * 2.0 + (floor(u) + walked) * 1.1;
		float spread = count == 1 ? 0.0 : (big ? 0.13 : 0.17);
		float place = herd_way + float(i) * 6.2831853 / float(count) + chance(number, 204);
		vec2 home = spread * vec2(cos(place), sin(place));
		if (river != 0 && from_river(home, river, flow) < 0.08) continue;
		vec2 at = home + (kind == 3 ? 0.0 : 0.055) * vec2(cos(angle), sin(angle));
		// Is the line anywhere near it?
		vec2 rel = o.xy - at;
		float a = dot(d.xy, d.xy);
		vec2 miss = rel + d.xy * (a < 1e-6 ? 0.0 : max(0.0, -dot(rel, d.xy) / a));
		if (dot(miss, miss) > 0.085) continue;

		float walking = step(0.62, fract(u));
		float graze = smoothstep(0.04, 0.14, fract(u)) * (1.0 - smoothstep(0.50, 0.60, fract(u)));
		graze *= own < 0.25 ? 0.0 : 1.0 - 0.10 * (0.5 + 0.5 * sin(clock * 7.0 + own * 40.0)); // some keep watch; the rest nibble
		float step_at = walking * sin(walked * 25.132741);
		float hop = kind == 0 ? walking * abs(sin(walked * 12.566371)) * 0.035 : 0.0;
		float size_of = (i == 2 ? 0.68 : 1.0) * (0.94 + 0.12 * chance(number, 220 + i)) * 1.35;

		// Its own space: forward along the ring it walks.
		vec2 ahead = vec2(-sin(angle), cos(angle));
		vec2 beside = vec2(-ahead.y, ahead.x);
		vec3 ol = vec3(dot(rel, ahead), dot(rel, beside), o.z - hop) / size_of;
		vec3 dl = vec3(dot(d.xy, ahead), dot(d.xy, beside), d.z) / size_of;
		Thing found = best;
		shape(found, ol, dl, kind, graze, step_at);
		if (found.t >= best.t) continue;
		vec3 spot = ol + dl * found.t;
		if (kind == 4 && spot.z > 0.035 && fract((spot.x + 0.35 * spot.z) * 30.0) < 0.45) found.colour = vec3(0.07); // stripes
		if (kind == 20 && fract(sin(dot(floor(spot * 55.0), vec3(12.9, 78.2, 37.7))) * 43758.5) < 0.18) found.colour *= 0.35; // spots
		found.normal = vec3(ahead * found.normal.x + beside * found.normal.y, found.normal.z);
		best = found;
	}
}
