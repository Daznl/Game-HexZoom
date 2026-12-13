// Fields: where the history's farmers work, seen as ploughed and sown plots on level 4 hexes, with a farmstead on one of them.
// The second half of the folk texture says how much of each hex is farmed and what grows there (see FolkMap). Display only.

ivec4 farm_of(int number, int on) {
	int row = on == 1 ? folk_rows.x : (on == 2 ? folk_rows.y : folk_rows.z);
	return ivec4(texelFetch(folk, ivec2(number % WIDE, number / WIDE + row + textureSize(folk, 0).y / 2), 0) * 255.0 + 0.5);
}

bool farmable(int number) {
	int land = land_of(number, 4);
	return land > 2 && land != 10 && land != 11;
}

// Whether a level 4 hex is one of the fields of its level 3 hex: a farmer to a field, in an order of the hex's own. rank is
// how many of them come before it. The settlement's own hex isn't ploughed.
bool field_at(int number, out int rank) {
	rank = 0;
	int parent = number / 7;
	int fields = int(float(farm_of(parent, 3).x) * 6.0 / 255.0 + 0.5);
	if (fields == 0 || !farmable(number)) return false;
	ivec4 f = folk_of(parent, 3);
	int town = (f.x >> 5) > 0 ? ((f.w & 7) >= 6 ? 0 : (f.w & 7) + 1) : -1;
	if (number % 7 == town) return false;
	float own = chance(number, 410);
	for (int k = 0; k < 7; k++) {
		int other = parent * 7 + k;
		if (other == number || k == town || !farmable(other)) continue;
		if (chance(other, 410) < own) rank++;
	}
	return rank < fields;
}

// Ripe and green of each crop: wheat, barley, millet, rice.
const vec3 RIPE[4] = { vec3(0.87, 0.70, 0.27), vec3(0.83, 0.77, 0.48), vec3(0.78, 0.55, 0.24), vec3(0.73, 0.74, 0.30) };
const vec3 GREEN[4] = { vec3(0.50, 0.66, 0.24), vec3(0.54, 0.64, 0.36), vec3(0.56, 0.60, 0.22), vec3(0.34, 0.66, 0.34) };
const vec3 SOIL = vec3(0.55, 0.43, 0.28);

// One level 4 hex of fields: three strips, each sown, ripe or lying ploughed, with furrows and a hedge between them.
vec3 draw_field(vec3 colour, vec2 off, int number, ivec4 farm, float hex_px) {
	float edge = 0.5;
	for (int s = 0; s < 6; s++) edge = min(edge, 0.5 - dot(off, side_way(s)));
	float fine = 0.7 / hex_px;
	float inside_field = smoothstep(0.045 - fine, 0.045 + fine, edge);
	int crop = min(farm.y, 3);
	float turn_by = 1.0471976 * floor(chance(number, 411) * 3.0) + 0.25;
	vec2 along = vec2(cos(turn_by), sin(turn_by));
	float across = dot(off, vec2(-along.y, along.x));
	float place = across * 3.2 + 0.5 + 0.3 * (chance(number, 412) - 0.5);
	int strip = int(floor(place)) + 2;
	float roll = chance(number * 5 + strip, 413);
	bool bare = roll > 0.82;
	vec3 plot = bare ? SOIL : (roll < 0.5 ? RIPE[crop] : GREEN[crop]);
	plot *= 0.93 + 0.14 * chance(number * 5 + strip, 414);
	// Furrows and rows of plants, which blur into one colour from further off.
	float rows = smoothstep(0.15, 0.5, abs(fract(across * 17.0) - 0.5));
	float near = smoothstep(30.0, 80.0, hex_px);
	if (crop == 3 && !bare) { // rice stands in water, in small banked paddies
		plot = mix(plot, vec3(0.38, 0.62, 0.66), 0.45 * (1.0 - rows) * near);
		float bank = abs(fract(dot(off, along) * 4.0) - 0.5);
		plot = mix(plot, SOIL * 1.15, near * step(0.45, bank));
	} else plot = mix(plot, plot * (bare ? 0.86 : 0.90), rows * near);
	plot += 0.07 * (speck(floor((off + centre(ivec2(number % 97, number % 89))) * 63.0)) - 0.5) * near;
	// Between the strips a path, or where the land is watered a ditch.
	float gap = abs(fract(place + 0.5) - 0.5) / 3.2;
	vec3 between = (farm.z & 1) != 0 ? vec3(0.36, 0.63, 0.74) : SOIL * 0.82;
	plot = mix(plot, between, (1.0 - smoothstep(0.009, 0.009 + fine, gap)) * 0.6 * smoothstep(16.0, 40.0, hex_px));
	colour = mix(colour, plot, 0.82 * inside_field); // the land still shows through, so it stays quiet
	// The hedge round it.
	float hedge = (1.0 - smoothstep(0.02, 0.02 + fine, abs(edge - 0.045))) * step(0.35, noise(off * 22.0 + float(number % 31)));
	return mix(colour, vec3(0.22, 0.34, 0.14), 0.75 * hedge * smoothstep(20.0, 50.0, hex_px));
}

// The fields seen in a hex of any level. Level 3 shows the very fields of the small hexes inside it; further off they are
// patches of the same colours, as much of the hex as is farmed.
vec3 fields_over(vec3 colour, ivec2 h, vec2 off, int number, int on, float hex_px) {
	if (on == 4) {
		int rank;
		return field_at(number, rank) ? draw_field(colour, off, number, farm_of(number / 7, 3), hex_px) : colour;
	}
	ivec4 farm = farm_of(number, on);
	if (farm.x == 0) return colour;
	if (on == 3) {
		vec2 small = times(off, ZOOM);
		ivec2 petal = hex_at(small);
		if (hex_length(petal) > 1) return colour;
		int child = number * 7 + petal_of(petal);
		int rank;
		return field_at(child, rank) ? draw_field(colour, small - centre(petal), child, farm, hex_px / ROOT7) : colour;
	}
	float much = float(farm.x) / 255.0;
	vec2 spot = centre(h) + off;
	float patch_at = noise(spot * 5.0);
	float farmed = smoothstep(0.0, 0.12, much * 1.6 - patch_at * 0.9);
	int crop = min(farm.y, 3);
	float tone = speck(floor(spot * 11.0));
	vec3 plot = tone < 0.5 ? RIPE[crop] : (tone < 0.85 ? GREEN[crop] : SOIL);
	return mix(colour, plot, 0.7 * farmed);
}

// A farmhouse with its haystacks, on the first field of a level 3 hex.
void farmstead(inout Thing best, vec3 o, vec3 d, int number) {
	float turn_by = 6.2831853 * chance(number, 415);
	vec2 way = vec2(cos(turn_by), sin(turn_by));
	vec2 at = 0.20 * way;
	vec2 aside = vec2(-way.y, way.x);
	vec3 wall = vec3(0.86, 0.76, 0.58);
	vec3 thatch = vec3(0.66, 0.34, 0.20);
	for (int i = -1; i <= 1; i++) {
		vec2 part = at + aside * 0.055 * float(i);
		cone(best, o, d, vec3(part, 0.0), 0.068, 0.068, 0.085, wall, 0.3);
		cone(best, o, d, vec3(part, 0.080), 0.095, 0.006, 0.085, thatch, 0.6);
	}
	vec2 hay = -0.18 * way + aside * 0.08;
	cone(best, o, d, vec3(hay, 0.0), 0.056, 0.008, 0.11, vec3(0.90, 0.75, 0.30), 0.8);
	cone(best, o, d, vec3(hay - aside * 0.09, 0.0), 0.044, 0.007, 0.085, vec3(0.88, 0.70, 0.28), 0.8);
}
