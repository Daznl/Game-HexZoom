// Fish and coral reefs, seen from above through the water: flat shapes on the sea, lakes and rivers. Which live where is the
// world's (HexZoom.Core's Sealife: level 3 hexes, fish in bits 0-13 of sealife and a reef in bit 16); which small hexes show
// them is only display. Kind numbers are Core's FishKind.

int sea_of(int number) {
	ivec4 v = ivec4(texelFetch(sealife, ivec2(number % WIDE, number / WIDE), 0) * 255.0 + 0.5);
	return v.x | (v.y << 8) | (v.z << 16);
}

// How much of a hex of some level is reef: the reefs of the level 3 hexes in it.
float reef_share(int number, int on) {
	if (on >= 3) {
		for (int i = on; i > 3; i--) number /= 7;
		return float(sea_of(number) >> 16);
	}
	int under = on == 2 ? 7 : 49;
	float found = 0.0;
	for (int k = 0; k < under; k++) found += float(sea_of(number * under + k) >> 16);
	return found / float(under);
}

// A coral reef: pale sandy shallows with heads of coral in them. spot is on the level's grid and much is how much reef is here.
vec3 draw_reef(vec3 colour, vec2 spot, float much, float hex_px) {
	float ragged = noise(spot * 2.6 + 11.0) * 0.65 + noise(spot * 6.5) * 0.35;
	float shallow = smoothstep(0.62, 0.30, ragged + 0.45 * (1.0 - much)) * smoothstep(0.0, 0.3, much);
	colour = mix(colour, vec3(0.45, 0.78, 0.72), 0.65 * shallow);
	float near = smoothstep(14.0, 40.0, hex_px);
	float head = noise(spot * 11.0 + 3.0) * 0.6 + noise(spot * 24.0) * 0.4;
	float tone = noise(spot * 4.3 + 7.0);
	vec3 coral = tone < 0.4 ? vec3(0.47, 0.40, 0.27) : (tone < 0.52 ? vec3(0.70, 0.44, 0.42) : (tone < 0.62 ? vec3(0.53, 0.42, 0.58) : vec3(0.66, 0.57, 0.30)));
	float grown = smoothstep(0.54, 0.62, head) * shallow;
	// Each head has a shadowed side below it, so it stands off the sand.
	float under = smoothstep(0.54, 0.62, noise((spot + vec2(-0.02, 0.025)) * 11.0 + 3.0) * 0.6 + noise((spot + vec2(-0.02, 0.025)) * 24.0) * 0.4) * shallow;
	colour = mix(colour, colour * 0.68, under * near);
	coral *= 0.9 + 0.2 * speck(floor(spot * 63.0));
	// From far off the heads run together into a mottling.
	colour = mix(colour, mix(colour, vec3(0.52, 0.45, 0.34), 0.35 * shallow), 1.0 - near);
	return mix(colour, coral, 0.85 * grown * near);
}

// The fish a school of this level 3 hex is, or -1 for none.
int school_of(int parent, int lives) {
	int kinds = lives & 0x3fff;
	if (kinds == 0 || chance(parent, 300) > 0.6) return -1;
	int count = 0;
	for (int k = 0; k < 14; k++) if ((kinds & (1 << k)) != 0) count++;
	int pick = min(int(chance(parent, 301) * float(count)), count - 1);
	for (int k = 0; k < 14; k++) {
		if ((kinds & (1 << k)) == 0) continue;
		if (pick == 0) return k;
		pick--;
	}
	return -1;
}

// The fish seen in a river's hex, or -1.
int river_kind(int number, int lives) {
	int kinds = lives & 0x3f00; // salmon and the fresh water ones
	if (kinds == 0 || chance(number, 304) > 0.55) return -1;
	int count = 0;
	for (int k = 8; k < 14; k++) if ((kinds & (1 << k)) != 0) count++;
	int pick = min(int(chance(number / 7, 305) * float(count)), count - 1);
	for (int k = 8; k < 14; k++) {
		if ((kinds & (1 << k)) == 0) continue;
		if (pick == 0) return k;
		pick--;
	}
	return -1;
}

// How much of a fish is at a spot p from its middle: +x is the way it heads. swish bends its tail.
float fish_shape(vec2 p, int kind, float big, float swish, float fine) {
	p /= big;
	fine /= big;
	if (kind == 6) { // a ray: a broad diamond and a thin tail
		float wings = 1.0 - smoothstep(1.0 - fine * 14.0, 1.0 + fine * 14.0, abs(p.x) / 0.055 + abs(p.y) / (0.075 + 0.006 * swish));
		float tail = step(-0.11, p.x) * step(p.x, -0.04) * (1.0 - smoothstep(0.005, 0.005 + fine, abs(p.y - 0.01 * swish * (-p.x - 0.04) / 0.07)));
		return max(wings, tail);
	}
	float thin = kind == 4 ? 0.024 : (kind == 7 || kind == 10 || kind == 13 ? 0.027 : (kind == 12 ? 0.022 : 0.017));
	float behind = max(0.0, -p.x) / 0.06;
	p.y -= 0.014 * swish * behind * behind;
	float body = 1.0 - smoothstep(1.0 - fine / thin, 1.0 + fine / thin, length(p / vec2(0.06, thin)));
	float back = (-p.x - 0.048) / 0.035; // the tail fin, spreading
	float fin = step(0.0, back) * step(back, 1.0) * (1.0 - smoothstep(0.028 * back, 0.028 * back + fine, abs(p.y)));
	float shape = max(body, fin);
	if (kind == 5) { // a shark's side fins
		float out_by = abs(p.y) / 0.055;
		shape = max(shape, step(out_by, 1.0) * (1.0 - smoothstep(0.014 * (1.0 - out_by), 0.014 * (1.0 - out_by) + fine, abs(p.x - 0.008 + 0.03 * out_by))));
	}
	return shape;
}

vec3 fish_colour(int kind, float own) {
	if (kind == 7) return own < 0.34 ? vec3(0.95, 0.62, 0.12) : (own < 0.67 ? vec3(0.95, 0.85, 0.25) : vec3(0.20, 0.45, 0.90));
	if (kind == 0) return vec3(0.62, 0.72, 0.80);
	if (kind == 1) return vec3(0.52, 0.64, 0.74);
	if (kind == 2) return vec3(0.40, 0.38, 0.24);
	if (kind == 3) return vec3(0.16, 0.36, 0.40);
	if (kind == 4) return vec3(0.08, 0.14, 0.30);
	if (kind == 5) return vec3(0.34, 0.39, 0.46);
	if (kind == 6) return vec3(0.34, 0.28, 0.24);
	if (kind == 8) return vec3(0.80, 0.42, 0.38);
	if (kind == 9) return vec3(0.34, 0.33, 0.22);
	if (kind == 10) return vec3(0.55, 0.42, 0.18);
	if (kind == 11) return vec3(0.22, 0.34, 0.18);
	if (kind == 12) return vec3(0.20, 0.17, 0.17);
	return vec3(0.42, 0.46, 0.44);
}

// The fish of a level 4 hex of open water, swimming round slow loops.
vec3 draw_fish(vec3 colour, vec2 off, int number, int kind, float hex_px, float seconds) {
	if (dot(off, off) > 0.17) return colour;
	bool big = kind == 4 || kind == 5 || kind == 6;
	bool alone = kind == 5 || kind == 6;
	bool many = kind == 0 || kind == 1;
	int count = alone ? 1 : (big ? 3 : (many ? 9 : (kind == 7 ? 7 : 5)));
	float size_of = kind == 5 ? 1.9 : (kind == 6 ? 1.3 : (kind == 4 ? 1.55 : (many ? 0.75 : (kind == 7 ? 0.8 : 1.1))));
	float way_round = chance(number, 310) < 0.5 ? 1.0 : -1.0;
	float wide = 0.13 + 0.07 * chance(number, 311);
	float speed = (alone ? 0.22 : 0.35) * (0.8 + 0.4 * chance(number, 312));
	float fine = 0.8 / hex_px;
	float shape = 0.0;
	float shadow = 0.0;
	float shade = 0.0;
	for (int i = 0; i < count; i++) {
		float own = chance(number, 320 + i);
		// Each keeps its place in the school: a way behind or ahead, and a way in or out.
		float angle = way_round * (seconds * speed + 6.2831853 * chance(number, 313) - float(i) * (alone ? 0.0 : (big ? 0.75 : 0.30)) + (own - 0.5) * 0.3);
		float ring = wide + (alone ? 0.0 : (chance(number, 340 + i) - 0.5) * (kind == 7 ? 0.20 : 0.13));
		vec2 at = ring * vec2(cos(angle), sin(angle));
		vec2 ahead = way_round * vec2(-sin(angle), cos(angle));
		vec2 rel = off - at;
		if (dot(rel, rel) > 0.04) continue;
		float swish = sin(seconds * (big ? 5.0 : 9.0) + own * 20.0);
		vec2 p = vec2(dot(rel, ahead), dot(rel, vec2(-ahead.y, ahead.x)));
		float here = fish_shape(p, kind, size_of, swish, fine);
		if (here > shape) { shape = here; shade = own; }
		vec2 low = rel - vec2(0.022, -0.030);
		shadow = max(shadow, fish_shape(vec2(dot(low, ahead), dot(low, vec2(-ahead.y, ahead.x))), kind, size_of, swish, fine * 3.0));
	}
	float seen = smoothstep(26.0, 60.0, hex_px);
	colour *= 1.0 - 0.28 * shadow * seen;
	return mix(colour, fish_colour(kind, shade) * (0.92 + 0.16 * shade), 0.86 * shape * seen);
}

// Fish in a river, holding against the stream. along runs down it and across over it, in hexes; water is how much of this is water.
vec3 river_fish(vec3 colour, float along, float across, float wide, float water, int number, int kind, float hex_px, float seconds) {
	if (water < 0.5 || wide < 0.03 || hex_px < 40.0) return colour;
	float place = along * 6.0 + seconds * 0.18;
	int slot = int(floor(place));
	if (chance(number + slot * 31, 360) > 0.6) return colour;
	float aside = (chance(number + slot * 31, 361) - 0.5) * wide;
	vec2 p = vec2((0.5 - fract(place)) / 6.0, across - aside); // it heads upstream
	float size_of = min(0.9, wide / 0.05);
	float shape = fish_shape(p, kind, size_of, sin(seconds * 8.0 + float(slot)), 0.8 / hex_px);
	return mix(colour, fish_colour(kind, chance(number + slot, 362)) * 0.65, 0.92 * shape * smoothstep(40.0, 90.0, hex_px));
}
