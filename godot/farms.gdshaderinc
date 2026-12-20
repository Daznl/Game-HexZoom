// Fields: where the history's farmers work, seen as ploughed and sown plots on level 4 hexes, with a farmstead on one of them.
// Which small hexes are fields is in the second half of the folk texture (see works.gdshaderinc and FolkMap). Display only.

// Ripe and green of each crop: wheat, barley, millet, rice.
const vec3 RIPE[4] = { vec3(0.87, 0.70, 0.27), vec3(0.83, 0.77, 0.48), vec3(0.78, 0.55, 0.24), vec3(0.73, 0.74, 0.30) };
const vec3 GREEN[4] = { vec3(0.50, 0.66, 0.24), vec3(0.54, 0.64, 0.36), vec3(0.56, 0.60, 0.22), vec3(0.34, 0.66, 0.34) };
const vec3 SOIL = vec3(0.55, 0.43, 0.28);

// What has become of a slot of built land (LandState in sim/Planet/FolkMap.cs).
const int LAND_STANDING = 0;
const int LAND_SOWN = 1;
const int LAND_FALLOW = 2;
const int LAND_NEGLECTED = 3;
const int LAND_SCRUB = 4;
const int LAND_YOUNG = 5;
const int LAND_RUIN = 6;

// One level 4 hex of fields: three strips, each sown, ripe or lying ploughed, with furrows and a hedge between them.
// bits are the second half of the folk texture for its level 3 hex: the crop, and whether it is watered. state is LAND_STANDING,
// LAND_SOWN, LAND_FALLOW or LAND_NEGLECTED, all drawn as the same strips and hedge so that a field stays one kind of tile
// through them (the owner: a change of state shouldn't look like a change of tile), and band the soil: 0 not told, 1 tired, 2 middling, 3 rich.
vec3 draw_field(vec3 colour, vec2 off, int number, int bits, float hex_px, int state, int band) {
	float edge = 0.5;
	for (int s = 0; s < 6; s++) edge = min(edge, 0.5 - dot(off, side_way(s)));
	float fine = 0.7 / hex_px;
	float inside_field = smoothstep(0.045 - fine, 0.045 + fine, edge);
	int crop = (bits >> 21) & 3;
	float turn_by = 1.0471976 * floor(chance(number, 411) * 3.0) + 0.25;
	vec2 along = vec2(cos(turn_by), sin(turn_by));
	float across = dot(off, vec2(-along.y, along.x));
	float place = across * 3.2 + 0.5 + 0.3 * (chance(number, 412) - 0.5);
	int strip = int(floor(place)) + 2;
	float roll = chance(number * 5 + strip, 413);
	bool bare = roll > 0.82;
	vec3 plot = bare ? SOIL : (roll < 0.5 ? RIPE[crop] : GREEN[crop]);
	vec3 earth = band == 1 ? vec3(0.68, 0.59, 0.44) : (band == 3 ? vec3(0.42, 0.29, 0.17) : SOIL);
	if (bare) plot = earth;
	if (state == LAND_SOWN) plot = mix(earth, GREEN[crop], bare ? 0.12 : (roll < 0.5 ? 0.30 : 0.48)); // sown, barely up
	else if (state == LAND_FALLOW) // gone to grass, strip by strip
		plot = bare ? mix(earth, vec3(0.50, 0.60, 0.30), 0.45) : (roll < 0.5 ? vec3(0.70, 0.66, 0.40) : vec3(0.49, 0.62, 0.29));
	else if (band == 1) plot = mix(plot, earth, 0.35); // thin crops
	else if (band == 3) plot *= vec3(0.92, 0.98, 0.90);
	plot *= 0.93 + 0.14 * chance(number * 5 + strip, 414);
	// Furrows and rows of plants, which blur into one colour from further off.
	float rows = smoothstep(0.15, 0.5, abs(fract(across * 17.0) - 0.5));
	float near = smoothstep(30.0, 80.0, hex_px);
	if (crop == 3 && !bare && (state == LAND_STANDING)) { // rice stands in water, in small banked paddies
		plot = mix(plot, vec3(0.38, 0.62, 0.66), 0.45 * (1.0 - rows) * near);
		float bank = abs(fract(dot(off, along) * 4.0) - 0.5);
		plot = mix(plot, SOIL * 1.15, near * step(0.45, bank));
	} else plot = mix(plot, plot * (bare ? 0.86 : 0.90), rows * near);
	if (state == LAND_FALLOW) { // the last crop's stubble, in its rows
		float stubble = step(0.55, speck(floor((off + centre(ivec2(number % 89, number % 97))) * 46.0))) * rows;
		plot = mix(plot, vec3(0.83, 0.74, 0.46), 0.7 * stubble * near);
	}
	plot += 0.07 * (speck(floor((off + centre(ivec2(number % 97, number % 89))) * 63.0)) - 0.5) * near;
	if (state == LAND_NEGLECTED) { // the strips still show, faded, with weeds coming up in clumps
		plot = mix(plot, vec3(0.55, 0.56, 0.29), 0.45);
		float weeds = smoothstep(0.60, 0.72, noise(off * 13.0 + float(number % 41)));
		plot = mix(plot, vec3(0.31, 0.43, 0.16), 0.75 * weeds * smoothstep(12.0, 30.0, hex_px));
	}
	// Between the strips a path, or where the land is watered a ditch.
	float gap = abs(fract(place + 0.5) - 0.5) / 3.2;
	vec3 between = (bits >> 23) != 0 ? vec3(0.36, 0.63, 0.74) : SOIL * 0.82;
	plot = mix(plot, between, (1.0 - smoothstep(0.009, 0.009 + fine, gap)) * 0.6 * smoothstep(16.0, 40.0, hex_px));
	colour = mix(colour, plot, 0.82 * inside_field); // the land still shows through, so it stays quiet
	// The hedge round it.
	float hedge = (1.0 - smoothstep(0.02, 0.02 + fine, abs(edge - 0.045))) * step(state == LAND_NEGLECTED ? 0.52 : 0.35, noise(off * 22.0 + float(number % 31)));
	return mix(colour, vec3(0.22, 0.34, 0.14), 0.75 * hedge * smoothstep(20.0, 50.0, hex_px));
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
