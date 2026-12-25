shader_type canvas_item;
// Works out which hex each pixel of the planet is in, so zooming is smooth and no hex ever needs its own node.
// Every hex is a column standing up from the ball to its real height. Each pixel's line of sight is followed in from above
// the highest peak until it runs into the top or the side of one. main.gd's pick() does the same to find what's under the mouse.
//
// Space is measured in level 1 hexes from the ball's centre. +z comes out through cam (see below), +y is away from us when
// the view is tilted, and +x is to the right.

uniform vec2 size = vec2(1280.0, 800.0);
uniform vec2 shift;            // the planet's middle, in pixels from the screen's: it moves aside for a panel
uniform float px = 300.0;      // the ball's radius in pixels
uniform float ball = 2.0;      // the ball's radius in level 1 hexes
uniform vec2 cam;              // the spot on the map at the top of +z. Level 1 hexes, +y is north.
uniform float tilt = 0.0;      // how far the view leans over from looking straight down, in radians
uniform vec2 turn = vec2(1.0, 0.0); // how far it's turned round: cosine and sine
uniform float pivot = 1.0;     // the point in the middle of the screen: 0 is the ball's centre, 1 its surface at cam
uniform float lift = 0.0001;   // how far out a metre of height is
uniform float tallest = 9000.0; // the highest and lowest tops on this level, in metres
uniform float lowest = 0.0;
uniform vec2 period = vec2(10.0, 0.0); // how far apart copies of the map are

uniform int level = 1;
uniform int samples = 4;       // looks per pixel, 1 to 4
uniform ivec2 hover;           // hex number, level. Level 0 means none.
uniform int hover_parent = -1;
uniform ivec2 selected;

uniform int radius = 5;         // rings of level 1 hexes round hex 0
uniform ivec2 period_hex = ivec2(6, 5); // period as a level 1 hex
// Every hex, by number: hex n is at (n % 2048, n / 2048). landN is its land. In extraN, red is its river (bits 0-5 the
// sides it runs through, bits 6-7 how big) and green its resource (bits 0-3), how much sand is on the shore (4-5) and how big the
// waves are (6-7), from 0 to 3, blue how much water its river carries (see river_wide) and alpha which of the river's sides the water
// leaves through (bits 0-5). In heightN, red and green are the low and high
// bytes of the height of its surface in metres, and alpha is above 0 if that is below the sea.
uniform sampler2D land1 : filter_nearest, repeat_disable;
uniform sampler2D land2 : filter_nearest, repeat_disable;
uniform sampler2D land3 : filter_nearest, repeat_disable;
uniform sampler2D land4 : filter_nearest, repeat_disable;
uniform sampler2D extra1 : filter_nearest, repeat_disable;
uniform sampler2D extra2 : filter_nearest, repeat_disable;
uniform sampler2D extra3 : filter_nearest, repeat_disable;
uniform sampler2D extra4 : filter_nearest, repeat_disable;
uniform sampler2D swell_map : filter_nearest, repeat_disable; // level 3: which way the waves travel (r, g) and how big (b)
uniform sampler2D height1 : filter_nearest, repeat_disable;
uniform sampler2D height2 : filter_nearest, repeat_disable;
uniform sampler2D height3 : filter_nearest, repeat_disable;
uniform sampler2D height4 : filter_nearest, repeat_disable;
// For each level 2 hex, how high the tallest top in and around it reaches, packed the same way. Above that there's only air.
uniform sampler2D roofs : filter_nearest, repeat_disable;
uniform sampler2DArray art : filter_linear_mipmap, repeat_disable;
// The history (see FolkMap in sim/Planet): every level's hexes in one texture, hex n at (n % 2048, first row of its level + n / 2048). Red is the
// owner (bits 0-4, race number + 1) and the size of the settlement (bits 5-7), green the roads (bits 1-6 the sides, bits 0 and 7 how good),
// blue the sides where the neighbour has another owner, alpha where the settlement stands, if it is a capital and how much room it has.
uniform sampler2D folk : filter_nearest, repeat_disable;
uniform bool history = false;   // whether a history is being shown at all; if not, none of this is touched
uniform int layers = 31;        // what to show: 1 owners and borders, 2 settlements, 4 roads, 8 resources, 16 animals
// The wild species on each level 3 hex, one bit each (lowest byte in red), placed like the lands.
uniform sampler2D beasts : filter_nearest, repeat_disable;
// The fish on each level 3 hex, one bit each (red, then green), and in blue whether it has a coral reef.
uniform sampler2D sealife : filter_nearest, repeat_disable;
uniform int small_row = 0; // the first row of the level 4 roads and footpaths
uniform ivec3 folk_rows = ivec3(0, 0, 0); // the first row of level 1's hexes, level 2's and level 3's

const int WIDE = 2048;
const int LANDS = 16;
const int VERSIONS = 4; // pictures of each land, one after the other in art. After them come the resources' icons.
const vec2 PIXELS = vec2(62.72, 54.3); // the art's pixels across a hex and up it
const float ROOT7 = 2.6457513;
const vec2 ZOOM = vec2(2.5, 0.8660254);
const ivec2 PETALS[7] = { ivec2(0, 0), ivec2(1, 0), ivec2(0, 1), ivec2(-1, 1), ivec2(-1, 0), ivec2(0, -1), ivec2(1, -1) };
const int PETAL_BY_RESIDUE[7] = { 0, 1, 5, 6, 3, 2, 4 };
// Shown where the art is see-through.
const vec3 BASE[16] = { // the average colour of each picture
	vec3(0.117, 0.234, 0.368), vec3(0.211, 0.447, 0.604), vec3(0.374, 0.713, 0.714), vec3(0.925, 0.847, 0.643),
	vec3(0.902, 0.737, 0.494), vec3(0.571, 0.707, 0.408), vec3(0.478, 0.620, 0.322), vec3(0.502, 0.597, 0.322),
	vec3(0.698, 0.612, 0.439), vec3(0.549, 0.494, 0.447), vec3(0.692, 0.715, 0.754), vec3(0.817, 0.868, 0.907),
	vec3(0.282, 0.439, 0.259), vec3(0.408, 0.447, 0.282), vec3(0.243, 0.494, 0.243), vec3(0.641, 0.672, 0.593) };

// The outlines round the level 1 and level 2 hexes the mouse is in. No land is these colours.
const vec3 FAMILY[2] = { vec3(1.0, 0.3, 0.1), vec3(0.74, 0.42, 1.0) };
const vec3 RIVER = vec3(0.19, 0.44, 0.61); // the middle of a river, and its shallow edges
const vec3 RIFFLE = vec3(0.42, 0.69, 0.76);
const vec3 FOAM = vec3(0.93, 0.98, 1.0);
// One colour for each race: far apart in hue, so they can be told apart on any land. They tint the land softly and colour borders and roofs.
const vec3 RACES[16] = {
	vec3(0.90, 0.10, 0.29), vec3(0.20, 0.45, 0.95), vec3(0.98, 0.78, 0.05), vec3(0.18, 0.72, 0.30),
	vec3(0.60, 0.12, 0.78), vec3(1.00, 0.50, 0.10), vec3(0.10, 0.88, 0.92), vec3(0.96, 0.25, 0.85),
	vec3(0.55, 0.33, 0.12), vec3(0.00, 0.45, 0.50), vec3(0.62, 0.55, 1.00), vec3(0.60, 0.62, 0.05),
	vec3(1.00, 0.58, 0.72), vec3(0.05, 0.10, 0.55), vec3(0.98, 0.90, 0.62), vec3(0.45, 0.85, 0.65) };
const float STANDING = 18.0; // level 4 hexes at least this many pixels across have trees and deposits standing on them
const int SETTLE = 74; // the first of the settlements' layers in art: LANDS * VERSIONS + 10 resources. Then 5 masks (where the roofs are), then the capital's pennant.
const float CANVAS[6] = { 0.0, 0.40, 0.38, 0.37, 0.36, 0.36 }; // half the width of each size's picture in a level 3 hex, in hex widths

vec2 times(vec2 a, vec2 b) { return vec2(a.x * b.x - a.y * b.y, a.x * b.y + a.y * b.x); }
vec2 over(vec2 a, vec2 b) { return times(a, vec2(b.x, -b.y)) / dot(b, b); }

vec2 centre(ivec2 h) { return vec2(float(h.x) + float(h.y) * 0.5, float(h.y) * 0.8660254); }

ivec2 hex_at(vec2 p) {
	float r = p.y / 0.8660254;
	float q = p.x - r * 0.5;
	vec3 cube = vec3(q, r, -q - r);
	vec3 whole = round(cube);
	vec3 d = abs(whole - cube);
	if (d.x > d.y && d.x > d.z) whole.x = -whole.y - whole.z;
	else if (d.y > d.z) whole.y = -whole.x - whole.z;
	return ivec2(whole.xy);
}

// Which of the seven petals a hex is, before the table: (q + 5r) mod 7. Never write it as % on a number that can be below
// zero: under Vulkan that is undefined, and on this NVIDIA driver it numbered hexes wrongly in the copies of the map, which
// showed as straight cuts across the land. 2^16 sevens keep it above zero for any hex the game can have.
int residue_of(ivec2 h) { return (h.x + 5 * h.y + 7 * 65536) % 7; }

ivec2 parent_of(ivec2 h) {
	int residue = residue_of(h);
	ivec2 c = h - PETALS[PETAL_BY_RESIDUE[residue]];
	return ivec2((3 * c.x + c.y) / 7, (2 * c.y - c.x) / 7);
}

int hex_length(ivec2 h) { return (abs(h.x) + abs(h.y) + abs(h.x + h.y)) / 2; }
ivec2 hex_times(ivec2 a, ivec2 b) { return ivec2(a.x * b.x - a.y * b.y, a.x * b.y + a.y * b.x + a.y * b.y); }

int petal_of(ivec2 h) {
	int residue = residue_of(h);
	return PETAL_BY_RESIDUE[residue];
}

int spiral_index(ivec2 h) {
	int ring = hex_length(h);
	for (int side = 0; side < 6; side++) {
		ivec2 corner = PETALS[side + 1] * ring;
		int along = hex_length(h - corner);
		if (along < ring && corner + PETALS[(side + 2) % 6 + 1] * along == h) return 3 * ring * (ring - 1) + 1 + side * ring + along;
	}
	return 0;
}

// A hex's number (see planet.gd), however far off the map it is.
int number_of(ivec2 h, int on) {
	int digits = 0;
	int place = 1;
	for (int i = on; i > 1; i--) {
		digits += petal_of(h) * place;
		place *= 7;
		h = parent_of(h);
	}
	if (hex_length(h) > radius) {
		ivec2 guess = hex_at(over(centre(h), period));
		for (int k = 0; k < 7; k++) {
			ivec2 moved = h - hex_times(guess + PETALS[k], period_hex);
			if (hex_length(moved) <= radius) { h = moved; break; }
		}
	}
	return spiral_index(h) * place + digits;
}

int land_of(int number, int on) {
	ivec2 t = ivec2(number % WIDE, number / WIDE);
	float value;
	if (on == 1) value = texelFetch(land1, t, 0).r;
	else if (on == 2) value = texelFetch(land2, t, 0).r;
	else if (on == 3) value = texelFetch(land3, t, 0).r;
	else value = texelFetch(land4, t, 0).r;
	return int(value * 255.0 + 0.5);
}

// Its river, its resource and shore, how much water the river carries and which sides it leaves through.
ivec4 extra_of(int number, int on) {
	ivec2 t = ivec2(number % WIDE, number / WIDE);
	vec4 v;
	if (on == 1) v = texelFetch(extra1, t, 0);
	else if (on == 2) v = texelFetch(extra2, t, 0);
	else if (on == 3) v = texelFetch(extra3, t, 0);
	else v = texelFetch(extra4, t, 0);
	return ivec4(v * 255.0 + 0.5);
}

float metres(vec4 v) { return floor(v.r * 255.0 + 0.5) + floor(v.g * 255.0 + 0.5) * 256.0 - (v.a > 0.5 ? 65536.0 : 0.0); }

// Its resource. 11 is loose gold in a river, which is gold.
int resource_of(ivec4 extra) { int found = extra.y & 15; return found == 11 ? 9 : min(found, 10); }

// Metres above sea level of the surface: the ground, or the water on it.
float height_of(int number, int on) {
	ivec2 t = ivec2(number % WIDE, number / WIDE);
	vec4 v;
	if (on == 1) v = texelFetch(height1, t, 0);
	else if (on == 2) v = texelFetch(height2, t, 0);
	else if (on == 3) v = texelFetch(height3, t, 0);
	else v = texelFetch(height4, t, 0);
	return metres(v);
}

int up(int number, int levels) {
	for (int i = 0; i < levels; i++) number /= 7;
	return number;
}

// What the history says of a hex. Level 4 hexes read the level 3 hex they are in.
ivec4 folk_of(int number, int on) {
	if (on > 3) { number = up(number, on - 3); on = 3; }
	int row = on == 1 ? folk_rows.x : (on == 2 ? folk_rows.y : folk_rows.z);
	return ivec4(texelFetch(folk, ivec2(number % WIDE, number / WIDE + row), 0) * 255.0 + 0.5);
}

// Which spot on the map a point in space is over: straight out from cam, measured along the ball's surface.
vec2 spot_of(vec3 at) {
	float out_by = length(at.xy);
	float angle = atan(out_by, at.z);
	return cam + times(at.xy * (out_by < 1e-5 ? 1.0 / at.z : angle / out_by), turn) * ball;
}

// How far along a line it first meets a ball of some size round the centre, or last leaves it. Far off if it never does.
float meets(vec3 from, vec3 way, float size_of, float which) {
	float b = dot(from, way);
	float far = length(from);
	float under = b * b - (far - size_of) * (far + size_of);
	return under < 0.0 ? 1e9 : -b + which * sqrt(under);
}

#include "res://scenery.gdshaderinc"

int beasts_of(int number) {
	ivec4 v = ivec4(texelFetch(beasts, ivec2(number % WIDE, number / WIDE), 0) * 255.0 + 0.5);
	return v.x | (v.y << 8) | (v.z << 16);
}

struct Hit {
	bool thing;   // a tree or a deposit standing on the hex
	vec3 normal;  // of the thing, in the hex's space
	vec3 tint;
	float grain;
	float facing; // how squarely we see it
	vec3 spot;    // where on it, in the hex's space
	bool any;
	bool wall;    // the side of a column, not its top
	float along;  // how far along the line
	ivec2 hex;    // on the shown level's grid
	int number;
	vec2 off;     // from the middle of the hex, in hexes of this level
};

// How far along a line leaves the hex it's in, as a share of the way to a spot so far over. At most 1.
float leaves(vec2 off, vec2 over_there) {
	float share = 1.0;
	for (int s = 0; s < 6; s++) {
		vec2 outward = vec2(cos(float(s) * 1.0471976), sin(float(s) * 1.0471976));
		float speed = dot(over_there, outward);
		if (speed > 1e-5) share = min(share, max(0.0, 0.5 - dot(off, outward)) / speed);
	}
	return share;
}

float speck(vec2 at) { return fract(sin(dot(at, vec2(127.1, 311.7))) * 43758.5453); }

// A number from 0 to 1 that's always the same for a whole number.
float chance(int number, int salt) {
	uint x = (uint(number) + uint(salt) * 7919u) * 2654435761u;
	x ^= x >> 15u;
	x *= 2246822519u;
	x ^= x >> 13u;
	return float(x & 65535u) / 65535.0;
}

int side_of(vec2 off) { return int(round(atan(off.y, off.x) / 1.0471976) + 6.0) % 6; }
vec2 side_way(int side) { return vec2(cos(float(side) * 1.0471976), sin(float(side) * 1.0471976)); }

// Half as wide as a river carrying so much water is, in hexes. The flow is 2 ^ (8 + code / 16). Four times the water makes it 1.8 times as
// wide, much as with real rivers, until it's nearly half the hex. On the upper levels a hex is so big that it's drawn narrower.
float river_wide(int code, int on) {
	float wide = 0.00061 * exp2(0.43 * (8.0 + float(code) / 16.0));
	return wide / sqrt(sqrt(1.0 + pow(wide / 0.26, 4.0))) * (0.4 + 0.15 * float(on));
}

// How far a spot in a hex is from the middle of its river's branches, less half their width.
float from_river(vec2 at, int river, int code) {
	float near = 9.0;
	float wide = river_wide(code, 4);
	for (int s = 0; s < 6; s++) {
		if ((river & (1 << s)) == 0) continue;
		vec2 to = 0.5 * side_way(s);
		near = min(near, length(at - to * clamp(dot(at, to) / dot(to, to), 0.0, 1.0)) - wide);
	}
	return near;
}

#include "res://animals.gdshaderinc"
// Smooth noise from 0 to 1, with bumps about 1 across.
float noise(vec2 at) {
	vec2 box = floor(at);
	vec2 f = at - box;
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(speck(box), speck(box + vec2(1.0, 0.0)), f.x), mix(speck(box + vec2(0.0, 1.0)), speck(box + vec2(1.0, 1.0)), f.x), f.y);
}

vec3 race_colour(int owner) { return RACES[(max(owner, 1) - 1) % 16]; }

// Where a settlement stands in a level 3 hex: the middle, or a way out towards a side if the river is in the middle.
vec2 settlement_at(ivec4 f) {
	int anchor = f.w & 7;
	return anchor >= 6 ? vec2(0.0) : 0.26 * side_way(anchor);
}

float road_half(int quality, int on) { return (0.020 + 0.010 * float(quality)) * (on == 2 ? 0.8 : 1.0); }

// The roads and footpaths of a level 4 hex: the sides a road leaves by (x), a footpath's (y), the road's quality (z), and
// how overgrown they are (w: footpaths in the high four bits, roads in the low).
ivec4 lines_of(int number) {
	return ivec4(texelFetch(folk, ivec2(number % WIDE, number / WIDE + small_row), 0) * 255.0 + 0.5);
}

// How far a spot in a level 4 hex is from the middle of the line through it, in level 4 hexes. It leaves by the middle of
// each side in bits: with two, in one gentle curve from one to the other; else each to near the middle of the hex. along and
// across place the spot on the line, for a bridge's planks.
// Where a line along the river leaves a level 4 hex: beside the place the river crosses that side (as in crossing), on the
// bank left of the flow. Both hexes get the same spot.
vec2 bank_point(int number, ivec2 h, int side, ivec4 water, float clear) {
	int other = number_of(h + PETALS[side + 1], 4);
	float wide = river_wide(min(water.z, extra_of(other, 4).z), 4);
	vec2 way = side_way(side % 3);
	vec2 cross_at = 0.5 * side_way(side) + vec2(-way.y, way.x) * 2.0 * clamp(0.27 - wide, 0.0, 0.13) * (chance(min(number, other), max(number, other)) - 0.5);
	vec2 flow = side_way(side) * ((water.w & (1 << side)) != 0 ? 1.0 : -1.0);
	return cross_at + vec2(-flow.y, flow.x) * clear;
}

// A line that leaves by a side the river goes through runs beside the water there, on the bank to the left of the way the
// river flows, so that it stays on one bank from hex to hex. riverside says so.
float line_near(int bits, int number, ivec2 h, vec2 at, out float along, out float across, out bool riverside) {
	vec2 hub = 0.14 * (vec2(chance(number, 21), chance(number, 22)) - 0.5);
	ivec4 water = extra_of(number, 4);
	int rivers = water.x & 63;
	float clear = river_wide(water.z, 4) + 0.075; // from the middle of the river to the middle of the line
	riverside = false;
	vec2 downstream = vec2(0.0);
	for (int s = 0; s < 6; s++) {
		if ((rivers & bits & (1 << s)) == 0) continue;
		downstream += side_way(s) * ((water.w & (1 << s)) != 0 ? 1.0 : -1.0);
		riverside = true;
	}
	if (riverside) {
		vec2 flow = length(downstream) > 0.1 ? normalize(downstream) : side_way(0);
		hub = vec2(-flow.y, flow.x) * clear;
	}
	int first = -1;
	int count = 0;
	for (int s = 0; s < 6; s++) {
		if ((bits & (1 << s)) == 0) continue;
		if (first < 0) first = s;
		count++;
	}
	float nearest = 9.0;
	along = 0.0;
	across = 0.0;
	for (int s = 0; s < 6; s++) {
		if ((bits & (1 << s)) == 0 || (count == 2 && s != first)) continue;
		vec2 a = 0.5 * side_way(s);
		if ((rivers & (1 << s)) != 0) a = bank_point(number, h, s, water, clear);
		vec2 c = 0.5 * a;
		vec2 end = hub;
		if (count == 2) {
			for (int o = s + 1; o < 6; o++) {
				if ((bits & (1 << o)) != 0) end = (rivers & (1 << o)) != 0 ? bank_point(number, h, o, water, clear) : 0.5 * side_way(o);
			}
			c = hub;
		}
		vec2 from = a;
		float gone = 0.0;
		for (int i = 1; i <= 6; i++) {
			float t = float(i) / 6.0;
			float u = 1.0 - t;
			vec2 to = u * u * a + 2.0 * u * t * c + t * t * end;
			vec2 step_by = to - from;
			float part = clamp(dot(at - from, step_by) / max(dot(step_by, step_by), 1e-8), 0.0, 1.0);
			vec2 away = at - from - step_by * part;
			float d = length(away);
			if (d < nearest) {
				nearest = d;
				along = gone + part * length(step_by) + float(s);
				across = dot(away, vec2(-step_by.y, step_by.x)) / max(length(step_by), 1e-5);
			}
			gone += length(step_by);
			from = to;
		}
	}
	return nearest;
}

#include "res://farms.gdshaderinc"
#include "res://towns.gdshaderinc"
#include "res://works.gdshaderinc"

// What stands on a level 4 hex, tried against a line o + d * t through it, up to t = far. Nothing is kept beyond that.
// clock moves the animals.
Thing stands_on(int number, ivec2 h, vec3 o, vec3 d, float far, float clock) {
	Thing best;
	best.t = far;
	best.normal = vec3(0.0, 0.0, 1.0);
	best.colour = vec3(0.0);
	best.grain = 0.0;
	int land = min(land_of(number, 4), LANDS - 1);
	int use = use_of(number); // what the history uses this small hex for
	ivec4 extra = extra_of(number, 4);
	// The things of a use, traced from one place only (see works.gdshaderinc). Fields have their farmstead below instead.
	Town town = town_at(number); // the settlement that covers this small hex, if one does
	if (town.tier > 1) town_houses(best, o, d, number, town, extra.x & 63, extra.z);
	// Built land that isn't kept up has its own things, or only what grows on it (below).
	int state = use != 0 ? state_of(number) : LAND_STANDING;
	bool regrown = state == LAND_SCRUB || state == LAND_YOUNG;
	int thing = town.tier > 0 ? USE_TOWN : (state == LAND_NEGLECTED ? (use == USE_PASTURE ? USE_NEGLECTED : 0) : (state == LAND_RUIN ? USE_RUIN : (regrown || state == LAND_FALLOW || use == USE_ORCHARD ? 0 : use)));
	if (town.tier == 0 && state >= LAND_NEGLECTED && use == USE_LOGGING) thing = USE_LOGGING_LEFT;
	if (town.tier == 0 && state >= LAND_NEGLECTED && use == USE_FISHING) thing = USE_FISHING_LEFT;
	if (town.tier == 0 && use == USE_FARM && state == LAND_FALLOW && beasts_on(number) > 0) thing = USE_GRAZED;
	if (thing != 0 && thing != USE_FARM) works_things(best, o, d, number, thing, land <= 2, extra.x & 63, extra.z, clock, town);
	if (land <= 2 || town.tier > 0) return best; // only boats and nets stand on water; a settlement has its hex to itself
	ivec4 folk_here = history ? folk_of(number, 4) : ivec4(0);
	// A settlement clears the trees from the small hexes round its own.
	bool settled = (layers & 2) != 0 && (folk_here.x >> 5) > 0;
	int resource = (layers & 8) != 0 ? resource_of(extra) : 0;
	if (resource > 0) { // no two quite the same size: a vein is a line of a few big outcrops and many small ones
		float roll = chance(number, 32);
		bool washed = (extra.y & 15) == 11; // gold washed into a river's gravel: only nuggets
		float size_of = resource == 2 || resource == 7 || resource == 10 ? 0.7 + 0.35 * roll : (roll < 0.55 ? 0.35 + 0.3 * roll : 0.6 + 0.45 * roll);
		Thing found = best;
		if (washed) {
			for (int i = 0; i < 4; i++) {
				vec2 at = 0.22 * vec2(cos(float(i) * 1.7 + 6.0 * chance(number, 33)), sin(float(i) * 1.7 + 6.0 * chance(number, 33)));
				if (from_river(at, extra.x & 63, extra.z) > 0.01) blob(found, o / size_of, d / size_of, vec3(at / size_of, 0.015), vec3(0.04, 0.034, 0.028) / size_of, vec3(1.0, 0.80, 0.20), 0.2);
			}
		} else deposit(found, o / size_of, d / size_of, resource, chance(number, 31));
		best = found;
	}

	// Land put to use has its own things on it, and no wild animals or loose rocks.
	if (use == USE_FARM && state <= LAND_NEGLECTED && resource == 0 && first_of(number, USE_FARM)) farmstead(best, o, d, number);

	// Wild animals: none by a settlement, on a deposit, or where the history has hunted the game out (bit 6 of folk's blue).
	int herd = -1;
	bool thinned = false;
	if ((layers & 16) != 0 && resource == 0 && use == 0 && !(history && ((folk_here.x >> 5) > 0 || (folk_here.z & 64) != 0))) {
		int kind = herd_of(number / 7, beasts_of(number / 7));
		// A herd fills two or three of the seven small hexes; a hunter goes alone, on one of them.
		// Where the history has thinned the game (bit 7), fewer small hexes show it, and one animal each.
		thinned = history && (folk_here.z & 128) != 0;
		if (kind >= 0 && (kind >= 17 ? number % 7 == int(chance(number / 7, 205) * 6.99) : chance(number, 202) < (thinned ? 0.16 : 0.34))) herd = kind;
	}
	if (herd >= 0) animals(best, o, d, number, number / 7, herd, extra.x & 63, extra.z, clock, thinned);

	// The road through here, if there is one: trees and loose rocks keep off it.
	ivec4 road = history && (layers & 4) != 0 ? lines_of(number) : ivec4(0);
	bool roaded = road.x != 0 && (road.w & 15) < 11; // trees come back on a road long left
	bool by_river;
	float clear_of = road_half(road.z, 3) * ROOT7; // in level 4 hexes
	float along;
	float across;

	// Loose rock: a great deal on the mountains, some on high ground, shores and cold land, a little anywhere.
	float stony = land == 9 || land == 10 ? 0.55 : (land == 8 ? 0.22 : (land == 7 ? 0.13 : (land == 15 ? 0.07 : (land == 3 || land == 4 ? 0.025 : (land == 11 ? 0.04 : 0.012)))));
	if (!settled && use == 0) {
		vec3 stone_colour = land == 3 || land == 4 ? vec3(0.72, 0.57, 0.39) : (land == 11 ? vec3(0.68, 0.78, 0.86) : vec3(0.52, 0.49, 0.46));
		for (int i = 0; i < 5; i++) {
			if (chance(number, 110 + i) > stony) continue;
			float angle = 6.2831853 * chance(number, 115 + i);
			vec2 at = (0.08 + 0.22 * chance(number, 120 + i)) * vec2(cos(angle), sin(angle));
			if ((resource > 0 || herd >= 0) && length(at) < 0.33) continue;
			if ((extra.x & 63) != 0 && from_river(at, extra.x & 63, extra.z) < 0.09) continue;
			if (roaded && line_near(road.x, number, h, at, along, across, by_river) < clear_of + 0.06) continue;
			float big = (land == 9 || land == 10 ? 1.25 : 0.8) * (0.55 + 0.7 * chance(number, 125 + i));
			rocks(best, o, d, at, big, chance(number, 130 + i), stone_colour * (0.9 + 0.2 * chance(number / 7, 45)));
		}
	}

	// How many of its seven places have a tree, and what kinds grow there. Neighbouring hexes mostly share a kind, in groves.
	float grove = chance(number / 7, 40);
	float filled = 0.0;
	ivec3 kinds = ivec3(6);
	if (land == 12) { filled = 0.72; kinds = grove < 0.4 ? ivec3(0, 0, 6) : (grove < 0.75 ? ivec3(1, 1, 2) : (grove < 0.9 ? ivec3(2, 2, 1) : ivec3(0, 1, 2))); }
	else if (land == 14) { filled = 0.92; kinds = grove < 0.7 ? ivec3(3, 3, 6) : ivec3(4, 3, 4); }
	else if (land == 13) { filled = 0.32; kinds = grove < 0.65 ? ivec3(5, 6, 5) : ivec3(7, 5, 6); }
	else if (land == 15) { filled = grove < 0.45 ? 0.3 : 0.03; kinds = ivec3(8, 8, 7); }
	else if (land == 4) { filled = 0.025; kinds = ivec3(9, 9, 9); }
	else if (land == 5 || land == 6 || land == 7) { filled = chance(number, 41) < 0.08 ? 0.3 : 0.012; kinds = grove < 0.5 ? ivec3(1, 6, 6) : ivec3(2, 6, 1); }
	// A camp and a logging ground keep trees round their edges; other use clears them all. Land let go grows back: bushes, then
	// young trees of the kinds the land bears.
	float stature = 1.0;
	// An orchard's trees stand in their places, small until they bear; a neglected one still has them.
	bool orchard = use == USE_ORCHARD && state <= LAND_NEGLECTED;
	if (orchard) {
		filled = 1.0;
		kinds = ivec3(1);
		stature = state == LAND_SOWN ? 0.32 : 0.58;
	} else if (regrown) {
		if (state == LAND_SCRUB) { filled = 0.75; kinds = ivec3(6); stature = 0.9; }
		else {
			if (land != 12 && land != 13 && land != 14 && land != 15) kinds = grove < 0.5 ? ivec3(1, 2, 6) : ivec3(2, 1, 6);
			filled = 0.85;
			stature = 0.6;
		}
	} else if (filled <= 0.0 || settled || (use != 0 && use != USE_CAMP && use != USE_LOGGING)) return best;
	float turned = chance(number, 42) * 6.2831853;
	for (int i = 0; i < 7; i++) {
		if (chance(number, 50 + i) > filled) continue;
		float angle = turned + float(i) * 1.0471976;
		vec2 at = (i == 6 ? vec2(0.0) : 0.27 * vec2(cos(angle), sin(angle))) + (orchard ? 0.0 : 0.09) * (vec2(chance(number, 60 + i), chance(number, 70 + i)) - 0.5);
		if ((resource > 0 || herd >= 0) && length(at) < 0.34) continue; // room round the deposit or the animals
		if (use != 0 && !regrown && !orchard && (length(at) < 0.33 || chance(number, 140 + i) < (use == USE_LOGGING ? 0.6 : 0.35))) continue;
		if ((extra.x & 63) != 0 && from_river(at, extra.x & 63, extra.z) < 0.1) continue;
		if (roaded && line_near(road.x, number, h, at, along, across, by_river) < clear_of + 0.14) continue;
		float pick = chance(number, 80 + i);
		int kind = pick < 0.5 ? kinds.x : (pick < 0.85 ? kinds.y : kinds.z);
		tree(best, o, d, at, kind, stature * (0.82 + 0.4 * chance(number, 90 + i)), chance(number, 100 + i));
	}
	// Fruit on a bearing orchard: specks on whatever of the trees is seen.
	if (orchard && state == LAND_STANDING && best.t < far) {
		vec3 hit = o + d * best.t;
		if (hit.z > 0.04 && speck(floor(hit.xy * 60.0 + hit.z * 37.0)) > 0.86) best.colour = vec3(0.90, 0.28, 0.18);
	}
	return best;
}

// Follows a line through the columns until it runs into one, going from each hex straight to the next one it crosses.
// most is how many moves it may take: if that might not get it to the end, it makes longer ones and misses some corners.
// grid turns level 1 hexes into this level's, and copy is how far over the copy of the map we're looking at is.
Hit follow(vec3 from, vec3 way, float far, float hex_wide, int most, int on, vec2 grid, vec2 copy, bool scenery, float clock) {
	float shortest = far / hex_wide * 2.2 < float(most) ? 0.0 : far / float(most);
	Hit hit;
	hit.any = false;
	hit.wall = false;
	hit.thing = false;
	hit.along = 0.0;
	float above = scenery ? TALL * hex_wide : 0.0; // how far things stand over the tops
	for (int i = 0; i <= most; i++) {
		vec3 at = from + way * hit.along;
		vec2 here = spot_of(at) - copy;
		if (on > 2) {
			// High above everything nearby, it can go straight to the next level 2 hex, or down to the highest top in this one.
			vec2 wide_spot = times(here, ZOOM);
			ivec2 wide_hex = hex_at(wide_spot);
			int number = number_of(wide_hex, 2);
			float roof = ball + (metres(texelFetch(roofs, ivec2(number % WIDE, number / WIDE), 0)) + 5.0) * lift + above;
			if (length(at) > roof) {
				vec2 wide_over = times(spot_of(at + way / ROOT7) - copy, ZOOM) - wide_spot;
				float next = hit.along + max((leaves(wide_spot - centre(wide_hex), wide_over) + 0.002) / ROOT7, shortest);
				float down = meets(from, way, roof, -1.0);
				if (down < 1e8 && down > hit.along) next = min(next, down + 0.001 * hex_wide);
				if (next >= far) return hit;
				hit.along = next;
				continue;
			}
		}
		vec2 spot = times(here, grid);
		hit.hex = hex_at(spot);
		hit.off = spot - centre(hit.hex);
		hit.number = number_of(hit.hex, on);
		float top = ball + height_of(hit.number, on) * lift;
		if (length(at) <= top) { // it's already below the top, so it came in through the side
			hit.any = true;
			hit.wall = i > 0;
			return hit;
		}
		// Where does it leave this hex? Over such a short way the map is as good as flat.
		vec2 over_there = times(spot_of(at + way * hex_wide) - copy, grid) - spot;
		float next = min(hit.along + max((leaves(hit.off, over_there) + 0.004) * hex_wide, shortest), far);
		if (scenery && min(length(at), length(from + way * next)) < top + above) {
			vec3 local_from = vec3(hit.off, (length(at) - top) / hex_wide);
			vec3 local_way = vec3(over_there, dot(way, at / length(at)));
			Thing found = stands_on(hit.number, hit.hex, local_from, local_way, (next - hit.along) / hex_wide, clock);
			if (found.t < (next - hit.along) / hex_wide) {
				hit.any = true;
				hit.thing = true;
				hit.normal = found.normal;
				hit.tint = found.colour;
				hit.grain = found.grain;
				hit.facing = abs(dot(found.normal, normalize(local_way)));
				hit.spot = local_from + local_way * found.t;
				hit.along += found.t * hex_wide;
				return hit;
			}
		}
		if (length(from + way * next) <= top) { // it comes down on the top before then
			float exact = meets(from, way, top, -1.0);
			hit.any = true;
			hit.along = exact < 1e8 ? clamp(exact, hit.along, next) : next;
			hit.off = times(spot_of(from + way * hit.along) - copy, grid) - centre(hit.hex);
			return hit;
		}
		if (next >= far) return hit;
		hit.along = next;
	}
	return hit;
}

bool inside(int number, int on, ivec2 hex) { return hex.y > 0 && hex.y <= on && up(number, on - hex.y) == hex.x; }

// Is this hex in the same level k hex as the one under the mouse?
bool related(int number, int on, int k) { return hover.y >= k && on >= k && up(number, on - k) == up(hover.x, hover.y - k); }

// The outlines of the level 1 and level 2 hexes the mouse is in. Both sides of a border draw half of it, so a hex standing
// in front of one side doesn't hide it. Where the two share a border, level 2's goes just inside level 1's, so both are
// whole. e is how many pixels away the border between number and other is.
vec3 outline(vec3 colour, int number, int other, int on, float e, float hex_px) {
	float scale = clamp(hex_px / 60.0, 0.6, 1.3);
	float from = 0.0;
	for (int k = 1; k <= min(2, hover.y - 1); k++) {
		bool ours = related(number, on, k);
		if (ours == related(other, on, k) || (from > 0.0 && !ours)) continue;
		float to = from + (k == 1 ? 3.2 : 2.4) * scale;
		float past = smoothstep(from - 0.5, from + 0.5, e + (from > 0.0 ? 0.0 : 1.0));
		colour = mix(colour, vec3(0.03), past * 0.7 * (1.0 - smoothstep(to + 0.8, to + 2.2, e))); // a dark rim
		colour = mix(colour, FAMILY[k - 1], past * (1.0 - smoothstep(to - 0.5, to + 0.5, e)));
		from = to;
	}
	return colour;
}

// Close up, what's drawn here is in the same pixels as the art.
vec2 on_pixels(vec2 off, float hex_px) { return hex_px > 90.0 ? (floor(off * PIXELS) + 0.5) / PIXELS : off; }

// The waves over one hex of any level: which way they travel on the map and how big, or nothing on land and lakes.
vec3 waves_over(int number, int of) {
	for (int i = of; i > 3; i--) number /= 7;
	for (int i = of; i < 3; i++) number *= 7; // the middle child
	vec4 v = texelFetch(swell_map, ivec2(number % WIDE, number / WIDE), 0);
	vec2 way = (v.rg * 255.0 - 128.0) / 127.0;
	return vec3(way * v.b, v.b);
}

// The open sea: long crests travelling the way the wind drives them, taller and breaking into whitecaps where they have run
// far. Each of the six directions has its own unbroken train of crests, and here they are mixed by how close the way is to
// each, so nothing jumps from hex to hex. way is a direction in this level's grid, size from 0 to 1.
vec3 open_sea(vec3 colour, vec2 spot, vec2 way, float tall, float hex_px, float seconds) {
	float height = 0.0, crest = 0.0, all = 0.0001;
	for (int k = 0; k < 6; k++) {
		vec2 to = side_way(k);
		float share = pow(max(0.0, dot(way, to)), 14.0);
		if (share < 0.01) continue;
		vec2 q = vec2(dot(spot, to), dot(spot, vec2(-to.y, to.x)));
		// Crests bend and run out, and no two gaps are quite the same.
		float bend = 0.7 * noise(q * vec2(0.5, 0.8) + float(k) * 7.3) + 0.12 * noise(q * vec2(1.6, 2.2));
		float long_wave = fract(q.x / 0.36 - seconds * 0.35 + bend);
		float short_wave = fract(q.x / 0.17 - seconds * 0.55 + 0.8 * noise(q * vec2(0.9, 1.6) + 3.0));
		float run = smoothstep(0.28, 0.62, noise(vec2((q.x - seconds * 0.09) * 1.2, q.y * 1.7) + float(k)));
		float front = smoothstep(0.45, 0.82, long_wave) * (1.0 - smoothstep(0.82, 0.92, long_wave));
		float back = smoothstep(0.0, 0.2, long_wave) * (1.0 - smoothstep(0.2, 0.55, long_wave));
		height += share * (front * run - 0.6 * back * run + 0.35 * run * (smoothstep(0.5, 0.75, short_wave) - smoothstep(0.75, 0.95, short_wave)));
		crest += share * front * run * smoothstep(0.74, 0.84, long_wave);
		all += share;
	}
	height /= all;
	crest /= all;
	float seen = smoothstep(20.0, 55.0, hex_px);
	colour += vec3(0.45, 0.7, 0.85) * height * (0.02 + 0.09 * tall) * seen;
	// Whitecaps: only where the waves are big, and only here and there along a crest.
	float torn = noise(spot * 9.0 + way * seconds * -0.8) * noise(spot * 2.3 - vec2(seconds * 0.11, seconds * 0.07));
	float cap = crest * smoothstep(0.34, 0.5, torn + 0.22 * smoothstep(0.4, 0.95, tall) - 0.08) * smoothstep(0.45, 0.75, tall);
	return mix(colour, FOAM, min(1.0, cap * 1.2) * 0.65 * seen);
}

// The sea, and the beach along either side of the line between sea and land. A sea hex knows how much sand and how big the waves are;
// near a border those blend into the next hex's, and so does the colour of the water, so nothing changes suddenly
// from hex to hex. covered is how much of what's here is sand.
vec3 draw_shore(vec3 colour, ivec2 h, vec2 off, int land, int own, float high, int lands[6], int shores[6], float hex_px, float seconds, vec3 rolling, out float covered) {
	covered = 0.0;
	bool sea = land <= 2;
	off = on_pixels(off, hex_px);
	float shore = 9.0; // how far it is to the line between land and sea, in hexes
	vec2 landward = vec2(0.0); // which way the nearest land is
	float all = sea ? 1.0 : 0.0001;
	float sand = sea ? float(own & 3) : 0.0;
	float waves = sea ? float(own >> 2) : 0.0;
	vec3 water = sea ? BASE[land] : vec3(0.0);
	for (int s = 0; s < 6; s++) {
		vec2 outward = side_way(s);
		float e = 0.5 - dot(off, outward);
		if (e > 0.5) continue;
		bool wet = lands[s] <= 2;
		if (wet != sea) {
			float near_land = length(vec2(e, max(0.0, abs(dot(off, vec2(-outward.y, outward.x))) - 0.288675)));
			shore = min(shore, near_land);
			landward += outward * max(0.0, 0.6 - near_land);
		}
		if (!wet) continue;
		float share = max(0.0, 1.0 - e / 0.5);
		if (!sea) share *= share;
		all += share;
		sand += share * float(shores[s] & 3);
		waves += share * float(shores[s] >> 2);
		water += share * BASE[lands[s]];
	}
	if (sea) colour += water / all - BASE[land];
	if (shore > 0.5) return colour;
	sand /= all;
	waves /= all * 3.0;
	// Surf is heavy on a shore that faces the waves and slack in its lee.
	if (sea && dot(landward, landward) > 0.0 && rolling.z > 0.0) {
		float facing = dot(normalize(landward), normalize(rolling.xy + vec2(1e-5)));
		waves = clamp(waves * mix(0.35, 1.5, smoothstep(-0.5, 0.9, facing)), 0.0, 1.0);
	}

	vec2 spot = centre(h) + off;
	float ragged = noise(spot * 4.0) - 0.5;
	float fine = 0.6 / hex_px; // softens edges by a pixel
	vec3 dry = BASE[3] * (0.97 + 0.06 * speck(floor(spot * 63.0)));
	if (!sea) {
		if (high >= 40.0 || land == 3) return colour; // the top of a cliff, or sand already
		float wide = 0.17 * min(sand, 1.0) + 0.1 * max(sand - 1.0, 0.0) + ragged * 0.12 * min(sand, 1.0);
		covered = 1.0 - smoothstep(wide - fine, wide + fine, shore);
		return mix(colour, dry, covered);
	}
	// The water's paler where it's shallow, beside the land.
	colour = mix(colour, BASE[2] * 1.06, 0.75 * (1.0 - smoothstep(0.05, 0.45, shore)));
	// Each wave runs a little way up the sand and back, leaving it wet.
	float wash = sin(seconds * 1.1 + noise(spot * 1.5) * 9.0);
	float beach = min(sand, 1.0) * (0.15 + ragged * 0.12) + 0.05 * max(sand - 1.0, 0.0);
	float edge = beach - min(sand, 1.0) * (0.015 + 0.03 * waves) * (0.5 + 0.5 * wash);
	float moving = smoothstep(14.0, 34.0, hex_px);
	float d = shore - edge;
	if (beach > 0.0) {
		float wet = smoothstep(edge - 0.055 - fine, edge - 0.02, shore);
		covered = 1.0 - smoothstep(-fine, fine, d);
		colour = mix(colour, dry * mix(1.0, 0.8, wet), covered);
	}
	// Foam: the edge of the water, and behind it lines of waves rolling in, longer and whiter where the waves are big.
	float reach = 0.12 + 0.33 * waves;
	float roll = fract(d / 0.15 + seconds * 0.22 + noise(spot * 2.0) * 0.9);
	float line = smoothstep(0.0, 0.1, roll) * (1.0 - smoothstep(0.14, 0.34, roll));
	float broken = smoothstep(0.34, 0.55, noise(spot * vec2(6.0, 6.0) + vec2(seconds * 0.05, 0.0)));
	float foam = line * broken * (1.0 - smoothstep(reach * 0.4, reach, d)) * (0.25 + 0.65 * waves);
	float lip = (0.018 + 0.03 * waves) * (0.75 + 0.25 * wash) + (1.0 - min(sand, 1.0)) * 0.04 * waves * (0.5 + 0.5 * sin(seconds * 1.7 + noise(spot * 3.0) * 12.0));
	foam = max(foam, (1.0 - smoothstep(lip - fine, lip + 0.02, d)) * (0.45 + 0.5 * waves));
	foam *= smoothstep(-fine, fine, d) * moving * (1.0 - covered);
	return mix(colour, vec3(0.96, 0.99, 1.0), foam);
}

// A land's picture, or its icon. The art turns with its hex, as in the original: each level is the one above turned 19.1 degrees,
// pictures and all. It fills its square with a hexagon squashed to fit, so stretch it back to a regular one.
vec3 picture_of(int land, int number, vec2 off, float lod) {
	vec2 uv = vec2(0.5) + vec2(off.x, -off.y * 0.866) * 0.98;
	int version = min(int(chance(number, 1) * float(VERSIONS)), VERSIONS - 1);
	vec4 picture = textureLod(art, vec3(uv, float(land * VERSIONS + version)), lod);
	return mix(BASE[land], picture.rgb, picture.a);
}

#include "res://fish.gdshaderinc"

// Where a river crosses the side between two hexes: not always the middle, but with room for all its width. Both hexes get the same spot.
vec2 crossing(int number, int other, int side, float wide) {
	vec2 way = side_way(side % 3);
	return 0.5 * side_way(side) + vec2(-way.y, way.x) * 2.0 * clamp(0.27 - wide, 0.0, 0.13) * (chance(min(number, other), max(number, other)) - 0.5);
}

struct River {
	float past;    // how far it is past the edge of the water, in hexes. Below 0 in the water.
	float wide;    // half as wide as it is here
	float along;   // how far down it
	float across;
	float splash;  // how near the foot of a waterfall: 1 there, 0 away from it
};

// The river in a hex. It leaves through the sides in outlets and comes in over the rest, and every branch bends round to the way out, so
// they join like real ones. It crosses sides straight on, so it runs smoothly from hex to hex. With no way in it's a spring, and with no
// way out it ends in the middle. Heights can't say which way it runs: on flat ground they're all the same.
River river_at(ivec2 h, vec2 off, int number, int river, int outlets, int code, bool sea, float high, float hex_px, int on, float hex_wide) {
	River found;
	found.past = 9.0;
	found.splash = 0.0;
	float own = river_wide(code, on);
	int others[6];
	float wides[6];
	float falls[6];
	int down = -1;
	bool fed = false; // whether it comes in anywhere
	for (int s = 0; s < 6; s++) {
		if ((river & (1 << s)) == 0) continue;
		others[s] = number_of(h + PETALS[s + 1], on);
		float there = height_of(others[s], on);
		// A branch is as wide as the smaller of the two hexes says, so a stream stays thin until it joins.
		wides[s] = river_wide(min(code, extra_of(others[s], on).z), on);
		falls[s] = (there - high) * lift / hex_wide;
		if ((outlets & (1 << s)) == 0) fed = true;
		else if (down < 0 || wides[s] > wides[down]) down = s; // above level 3 separate rivers can leave different ways: they join the biggest
	}
	// Wandering a little inside the hex, but not at its sides, where it has to meet the next one's. Any sharper and it folds over itself.
	float in_by = 0.5 - dot(off, side_way(side_of(off)));
	float salt = 40.0 * chance(number, 2);
	vec2 at = off + (vec2(noise(off * 3.0 + salt), noise(off * 3.0 + salt + 9.0)) - 0.5) * 0.14 * smoothstep(0.0, 0.22, in_by);
	for (int s = 0; s < 6; s++) {
		if ((river & (1 << s)) == 0 || (s == down && fed)) continue;
		vec2 a = crossing(number, others[s], s, wides[s]);
		vec2 a2 = a - side_way(s) * (0.17 + 0.2 * chance(number, 3 + s));
		float wide_a = wides[s];
		vec2 b = 0.16 * (vec2(chance(number, 10), chance(number, 11)) - 0.5); // the middle
		vec2 b2 = b + side_way(s) * 0.12;
		float wide_b = sea ? wide_a * 1.6 : 0.0;
		bool leaves = (outlets & (1 << s)) != 0;
		if (leaves) { // from a spring in the middle to the side
			vec2 p = a; a = b; b = p;
			p = a2; a2 = b2; b2 = p;
			float w = wide_a; wide_a = wide_b; wide_b = w;
		} else if (down >= 0) {
			b = crossing(number, others[down], down, wides[down]);
			b2 = b - side_way(down) * (0.17 + 0.2 * chance(number, 9));
			wide_b = wides[down];
		}
		vec2 from = a;
		for (int i = 1; i <= 9; i++) {
			float t = float(i) / 9.0;
			float u = 1.0 - t;
			vec2 to = u * u * u * a + 3.0 * u * u * t * a2 + 3.0 * u * t * t * b2 + t * t * t * b;
			vec2 step_by = to - from;
			float part = clamp(dot(at - from, step_by) / max(dot(step_by, step_by), 1e-8), 0.0, 1.0);
			vec2 away = at - from - step_by * part;
			float share = (float(i) - 1.0 + part) / 9.0;
			float wide = max(mix(wide_a, wide_b, share), (river < 64 ? 0.6 : 0.9) / hex_px);
			float d = length(away);
			if (d - wide < found.past) {
				found.past = d - wide;
				found.wide = wide;
				found.along = share * 0.9;
				found.across = dot(away, vec2(-step_by.y, step_by.x)) / max(length(step_by), 1e-5);
			}
			from = to;
		}
		if (!leaves && falls[s] > 0.1) {
			// The more water and the further it falls, the more spray, and the bigger the pool it has dug at the foot.
			float from_foot = length(off - a);
			float spray = 0.04 + wide_a * (1.8 + 1.6 * min(falls[s], 1.0)) + 0.05 * min(falls[s], 1.0);
			found.splash = max(found.splash, 1.0 - smoothstep(spray * 0.35, spray, from_foot));
			float pool = wide_a * (1.4 + 1.6 * min(falls[s], 1.0)) + 0.015;
			if (from_foot - pool < found.past) { found.past = from_foot - pool; found.wide = pool; }
		}
	}
	return found;
}

// A river, its banks, and the foam where one lands.
vec3 draw_river(vec3 colour, ivec2 h, vec2 off, int number, int river, int outlets, int code, int land, float high, float covered, float hex_px, int on, float hex_wide, float seconds, int number_fish, out float past) {
	bool sea = land <= 2;
	off = on_pixels(off, hex_px);
	River here = river_at(h, off, number, river, outlets, code, sea, high, hex_px, on, hex_wide);
	past = sea ? 9.0 : here.past; // how far from the water's edge: roads use it for their bridges
	float seen = river < 64 ? smoothstep(7.0, 18.0, hex_px) : smoothstep(2.0, 6.0, hex_px);
	float fine = hex_px > 90.0 ? 0.004 : 0.6 / hex_px;
	float near = smoothstep(16.0, 40.0, hex_px);
	vec2 spot = centre(h) + off;
	float ragged = noise(spot * 7.0);
	if (!sea) {
		float size_of = min(here.wide * 22.0, 3.0);
		if (land == 3 || land == 4 || land == 8) { // dry land turns green beside it
			float green = (0.035 + 0.03 * size_of) * (0.4 + 1.2 * ragged) + 0.03 * (speck(floor(spot * 63.0)) - 0.5);
			colour = mix(colour, BASE[land == 8 ? 6 : 5] * (0.86 + 0.16 * speck(floor(spot * 63.0) + 5.0)), 0.85 * seen * near * (1.0 - smoothstep(green - fine, green + fine, here.past)));
		}
		// A damp, dark edge, with bars of pale gravel here and there.
		float edge = 0.017 + 0.004 * size_of;
		colour *= 1.0 - 0.34 * seen * near * (1.0 - smoothstep(edge - fine, edge + fine, here.past));
		float bar = (ragged - 0.56) * (0.09 + 0.03 * size_of);
		if (river >= 64 && land != 11) colour = mix(colour, BASE[3] * 0.94, 0.8 * near * (1.0 - smoothstep(bar - fine, bar + fine, here.past)) * step(0.0, bar));
	}
	float water = (1.0 - smoothstep(-fine, fine, here.past)) * seen;
	if (sea) { // where it runs out, its water fades into the sea's or the lake's
		int side = side_of(off);
		float out_by = 0.5 - dot(off, side_way(side));
		bool mouth = (river & (1 << side)) != 0 && land_of(number_of(h + PETALS[side + 1], on), on) > 2;
		water = max(water * covered, !mouth ? 0.0 : 0.95 * seen * smoothstep(0.0, 0.7, -here.past / here.wide) * (1.0 - smoothstep(0.0, 0.06 + 1.6 * here.wide, out_by)));
	}
	float deep = smoothstep(0.1, 0.75, -here.past / min(here.wide, 0.1)) * (river < 64 ? 0.25 : 0.95);
	vec3 wet = mix(RIFFLE, RIVER, deep);
	// Ripples running down it.
	float ripple = smoothstep(0.62, 0.8, noise(vec2(here.along * 13.0 - seconds * 1.1, here.across * 55.0 + 20.0 * chance(number, 4))));
	wet = mix(wet, FOAM, ripple * 0.2 * smoothstep(30.0, 70.0, hex_px));
	// The widest ones have a few islands.
	if (!sea && here.wide > 0.14 && here.splash <= 0.0) {
		float island = min(noise(spot * 3.3 + 3.0) + 0.45 * noise(spot * 9.0) - 1.1 + 0.05 * speck(floor(spot * 63.0)), (-here.past - 0.05) * 2.0);
		wet = mix(wet, mix(BASE[3] * 0.94, BASE[5] * 0.95, smoothstep(0.03, 0.04, island)), smoothstep(-fine, fine, island) * near);
	}
	colour = mix(colour, wet, water);
	if (number_fish >= 0 && !sea) colour = river_fish(colour, here.along, here.across, here.wide, water, number, number_fish, hex_px, seconds);
	float spray = here.splash * (0.55 + 0.75 * noise(off * 26.0 + vec2(0.0, seconds * 3.0)));
	return mix(colour, FOAM, smoothstep(0.35, 0.75, spray) * 0.9 * seen * near);
}


// ---- The history: owners, borders, roads and settlements ----

// Land that belongs to a race is tinted softly towards its colour, keeping its own light and dark.
vec3 owned(vec3 colour, int owner) {
	if (owner == 0) return colour;
	// Lighter land takes less of it (sand would turn bright pink), and the tinted land keeps most of its own brightness (forest would go muddy).
	float l = dot(colour, vec3(0.3, 0.59, 0.11));
	vec3 tinted = mix(colour, race_colour(owner) * (0.62 + 0.75 * l), 0.34 - 0.14 * clamp(l * 1.4, 0.0, 1.0));
	return tinted * mix(1.0, l / max(dot(tinted, vec3(0.3, 0.59, 0.11)), 0.02), 0.6);
}

// A line in the race's colour along the edges where the next hex has another owner, on the owner's side, and a faint glow inside it.
vec3 borders(vec3 colour, ivec4 f, int number, int on, int others[6], int lands[6], vec2 off, float hex_px) {
	int owner = f.x & 31;
	if (owner == 0) return colour;
	vec3 hue = race_colour(owner);
	float width = clamp(0.035 * hex_px, 1.3, 4.5);
	float line = 0.0;
	float glow = 0.0;
	for (int s = 0; s < 6; s++) {
		float e = (0.5 - dot(off, side_way(s))) * hex_px;
		if (e > 6.0 * width + 4.0) continue;
		bool edge;
		if (on <= 3) edge = (f.z & (1 << s)) != 0;
		else edge = others[s] != number && up(others[s], 1) != up(number, 1) && (folk_of(others[s], on).x & 31) != owner;
		if (!edge || lands[s] <= 2) continue; // the coast isn't a border
		line = max(line, 1.0 - smoothstep(width - 0.6, width + 0.6, e));
		glow = max(glow, 1.0 - smoothstep(0.0, 5.0 * width, e));
	}
	float seen = smoothstep(1.5, 4.0, hex_px);
	colour = mix(colour, hue * 0.5 + 0.1, 0.20 * glow * seen);
	return mix(colour, mix(hue, vec3(1.0), 0.12), 0.95 * line * seen);
}

vec3 settlement(vec3 colour, ivec4 f, ivec2 h, vec2 off, int number, int on, float hex_px, float past) {
	int old = (f.x >> 5) == 0 ? ruin_size(number, on) : 0; // abandoned: drawn, but nobody's and no settlement
	int tier = clamp(old > 0 ? old : f.x >> 5, 1, 5);
	int owner = f.x & 31;
	vec3 hue = old > 0 ? vec3(0.55, 0.52, 0.45) : race_colour(owner);
	vec2 where = settlement_at(f);
	float half_size = CANVAS[tier] * (0.35 + 0.65 * float(f.w >> 4) / 15.0);
	int stands_at = (f.w & 7) >= 6 ? 0 : (f.w & 7) + 1; // the small hex it grew from
	if (on == 2) { where = vec2(0.0); half_size = 0.20 + 0.03 * float(tier); }   // a mark for the biggest inside
	bool capital = (f.w & 8) != 0;
	bool anchored = on <= 3 || petal_of(h) == stands_at;
	if (on > 3) where = vec2(0.0);
	// Too far off to see the roofs: a round mark in the race's colour, bigger for a bigger settlement.
	float far = 1.0 - smoothstep(9.0, 18.0, hex_px);
	float near = 1.0 - far;
	float dry = smoothstep(0.012, 0.045, past); // it stops at the river's bank, whatever bends the river takes
	if (near > 0.0 && on >= 3) { // the houses themselves, on every small hex it covers
		vec2 small_off = off;
		int small = number;
		float small_px = hex_px;
		if (on == 3) {
			vec2 spot = times(centre(h) + off, ZOOM);
			ivec2 at = hex_at(spot);
			small_off = spot - centre(at);
			small = number_of(at, 4);
			small_px = hex_px / ROOT7;
		}
		Town town = town_at(small);
		if (town.tier > 0) colour = mix(colour, town_ground(colour, small_off, small, town, small_px, on == 4 && hex_px > STANDING), near * dry);
	}
	vec2 d = off - where;
	if (far > 0.0 && anchored) {
		float r = (on == 2 ? 0.20 : 0.26) + 0.035 * float(tier);
		float dist = length(d);
		float disc = (1.0 - smoothstep(r - 0.07, r, dist)) * far;
		vec3 mark = mix(hue, vec3(1.0), 0.25);
		mark = mix(mark, capital ? vec3(1.0, 0.88, 0.3) : mark, 1.0 - smoothstep(0.0, 0.5 * r, dist));
		if (old > 0) disc *= smoothstep(0.35 * r, 0.55 * r, dist) * step(0.3, fract(atan(d.y, d.x) * 0.955)); // a broken ring
		colour = mix(colour, mix(vec3(0.1, 0.08, 0.1), mark, smoothstep(r - 0.16, r - 0.06, r - dist)), disc);
	}
	vec2 uv = vec2(0.5) + vec2(d.x, -d.y) / (2.0 * half_size);
	if (on == 2 && near > 0.0 && max(abs(uv.x - 0.5), abs(uv.y - 0.5)) < 0.5) {
		float lod = max(0.0, log2(256.0 / (hex_px * 2.0 * half_size)));
		vec4 pic = textureLod(art, vec3(uv, float(SETTLE + tier - 1)), lod);
		vec4 roof = textureLod(art, vec3(uv, float(SETTLE + 5 + tier - 1)), lod);
		vec3 rgb = pic.rgb / max(pic.a, 0.01);
		rgb = mix(rgb, rgb * hue * 1.3, clamp(roof.r / max(roof.a, 0.01), 0.0, 1.0));
		float decay = old > 0 ? 1.0 : float(town_bits(number, 2).w & 7) / 7.0;
		float holes = old > 0 ? step(0.28, speck(floor(uv * 22.0) + float(number % 61))) : 1.0;
		colour = mix(colour, mix(rgb, weathered(rgb), decay), pic.a * near * dry * holes);
	}
	int walls = on == 2 ? town_bits(number, 2).y & 3 : 0;
	if (walls != 0 && near > 0.0) { // a ring round the mark, only where walls were built
		float round_it = 0.0;
		for (int s = 0; s < 6; s++) round_it = max(round_it, dot(d, side_way(s)));
		float ring = 1.0 - smoothstep(0.02, 0.02 + 1.0 / hex_px, abs(round_it - half_size * 0.82));
		vec3 stuff = walls >= 2 ? vec3(0.80, 0.77, 0.70) : vec3(0.36, 0.23, 0.12);
		if (old > 0) {
			ring *= step(0.45, fract(atan(d.y, d.x) * 1.6));
			stuff = weathered(stuff);
		}
		colour = mix(colour, stuff, ring * near * dry);
	}
	if (near > 0.0 && capital && anchored && !(on == 4 && hex_px > STANDING)) { // the pennant leans towards the middle, so the hex's side doesn't cut it off
		float size_of = on == 4 ? 0.34 : half_size;
		vec2 flag_uv = vec2(0.5) + vec2(off.x - 0.65 * where.x, 0.65 * where.y - off.y) / (2.0 * size_of);
		if (max(abs(flag_uv.x - 0.5), abs(flag_uv.y - 0.5)) < 0.5) {
			vec4 flag = textureLod(art, vec3(flag_uv, float(SETTLE + 10)), max(0.0, log2(256.0 / (hex_px * 2.0 * size_of))));
			colour = mix(colour, flag.rgb / max(flag.a, 0.01), flag.a * near);
		}
	}
	return colour;
}

// The road over a spot, wider and firmer the better the race's roads. Where it meets water it turns into a bridge of planks
// between rails. nearest, along and across say where the spot is by the line (line_near), in the hexes of level on.
vec3 draw_road(vec3 colour, int quality, vec2 spot, float nearest, float along, float across, int on, float hex_px, float past) {
	float half_wide = max(road_half(quality, on), (on == 2 ? 1.1 : 0.7) / hex_px); // still a line you can see from far up
	float fine = hex_px > 90.0 ? 0.004 : 0.6 / hex_px;
	float seen = smoothstep(2.0, 6.0, hex_px);
	bool over_water = past < 0.02 + 0.7 * half_wide;
	if (over_water) { // a bridge, wider than the road, with dark rails
		float half_bridge = max(max(half_wide * 1.6, on == 2 ? 0.0 : 0.038), 1.8 / hex_px);
		float deck = 1.0 - smoothstep(half_bridge - fine, half_bridge + fine, nearest);
		float plank = step(0.5, fract(along * 0.3 / max(half_wide, 0.004)));
		vec3 wood = mix(vec3(0.68, 0.53, 0.34), vec3(0.82, 0.68, 0.47), plank);
		float rail = smoothstep(half_bridge * 0.58, half_bridge * 0.70, abs(across));
		wood = mix(wood, vec3(0.17, 0.11, 0.07), rail);
		return mix(colour, wood, deck * seen);
	}
	float cover = 1.0 - smoothstep(half_wide - fine, half_wide + fine, nearest);
	// A road has to show on pale sand and on dark forest alike: trails and cart roads are dark on light land and pale on dark land.
	float on_dark = 1.0 - smoothstep(0.38, 0.50, dot(colour, vec3(0.3, 0.59, 0.11)));
	vec3 dust = mix(vec3(0.40, 0.28, 0.16), vec3(0.80, 0.66, 0.45), on_dark);
	vec3 dirt = mix(vec3(0.45, 0.33, 0.20), vec3(0.84, 0.71, 0.50), on_dark);
	vec3 stone = vec3(0.76, 0.73, 0.67);
	vec3 surface = quality == 0 ? dust : (quality == 1 ? dirt : stone);
	surface *= 0.94 + 0.12 * speck(floor(spot * 63.0));
	float kerb = smoothstep(half_wide * 0.55, half_wide, nearest) * (quality >= 2 ? 0.30 : 0.14);
	surface *= 1.0 - kerb;
	float strength = quality == 0 ? 0.92 * (0.85 + 0.15 * noise(spot * 30.0)) : 0.95;
	return mix(colour, surface, cover * strength * seen);
}

// The made-up bank under a way that runs beside a river: a strip of pale river stones, so that it reads as a way along the water.
vec3 draw_bank(vec3 colour, vec2 spot, float nearest, float half_wide, float hex_px) {
	float fine = hex_px > 90.0 ? 0.004 : 0.6 / hex_px;
	float cover = 1.0 - smoothstep(half_wide - fine, half_wide + fine, nearest);
	vec3 stones = mix(vec3(0.47, 0.44, 0.38), vec3(0.76, 0.73, 0.65), step(0.5, speck(floor(spot * 95.0))));
	return mix(colour, stones, 0.8 * cover * smoothstep(8.0, 18.0, hex_px));
}

// A footpath: a thin line of bare earth, fainter than any road, and no bridge.
vec3 draw_track(vec3 colour, vec2 spot, float nearest, int on, float hex_px, float past) {
	if (past < 0.02) return colour;
	float half_wide = max(0.011, 0.45 / hex_px);
	float fine = hex_px > 90.0 ? 0.004 : 0.6 / hex_px;
	float cover = 1.0 - smoothstep(half_wide - fine, half_wide + fine, nearest);
	float on_dark = 1.0 - smoothstep(0.38, 0.50, dot(colour, vec3(0.3, 0.59, 0.11)));
	vec3 earth = mix(vec3(0.42, 0.31, 0.19), vec3(0.76, 0.63, 0.43), on_dark);
	float broken = 0.55 + 0.35 * step(0.35, noise(spot * 22.0));
	return mix(colour, earth, cover * broken * smoothstep(6.0, 14.0, hex_px));
}

// The top of a column. sun is the way to the sun across this level's grid, and shade how much of its light gets here.
vec3 draw_top(ivec2 h, vec2 off, int number, float hex_px, int on, vec2 sun, float shade, float slant, float seconds) {
	int land = min(land_of(number, on), LANDS - 1);
	ivec4 extra = extra_of(number, on);
	int river = extra.x;
	int resource = resource_of(extra);

	float lod = max(0.0, log2(256.0 / (hex_px * sqrt(max(slant, 0.1)))));
	vec3 colour = picture_of(land, number, off, lod);
	ivec4 folk_here = (history && land > 2) ? folk_of(number, on) : ivec4(0);
	float hex_wide = pow(ROOT7, -float(on - 1)); // in level 1 hexes
	float high = height_of(number, on);
	int others[6];
	int lands[6];
	int shores[6];
	bool mixed = false; // whether the water changes near here, or there's a shore
	bool coast = false;
	for (int s = 0; s < 6; s++) {
		others[s] = number;
		lands[s] = land;
		shores[s] = 0;
		if ((0.5 - dot(off, side_way(s))) * hex_px > max(40.0, 0.52 * hex_px)) continue; // too far off to matter
		others[s] = number_of(h + PETALS[s + 1], on);
		lands[s] = min(land_of(others[s], on), LANDS - 1);
		if (lands[s] == land) continue;
		if ((lands[s] <= 2) != (land <= 2)) coast = true;
		else if (land <= 2) mixed = true;
	}
	if (coast) {
		for (int s = 0; s < 6; s++) if (lands[s] <= 2) shores[s] = extra_of(others[s], on).y >> 4;
	}
	// Lands grow a little way into each other where the ground is level, so their edges are ragged, not cut out. Both hexes work
	// out the same line: grown is above 0 on the side of the land that comes first.
	if (land > 2 && hex_px > 8.0) {
		vec2 grain = on_pixels(off, hex_px);
		vec2 spot = centre(h) + grain;
		float wander = 1.3 * noise(spot * 4.0) + 0.8 * noise(spot * 11.0) + 0.5 * speck(floor(spot * 63.0)) - 1.3;
		for (int s = 0; s < 6; s++) {
			if (lands[s] == land || lands[s] <= 2) continue;
			float e = 0.5 - dot(grain, side_way(s));
			if (e > 0.2) continue;
			float reach = 0.15 * (1.0 - smoothstep(0.06, 0.4, abs(high - height_of(others[s], on)) * lift / hex_wide));
			float grown = (land < lands[s] ? e : -e) + wander * reach;
			if ((grown > 0.0) != (land < lands[s])) {
				colour = picture_of(lands[s], others[s], off, lod);
				break;
			}
		}
	}
	// Each hex is a slightly different shade, and so is each family. Less so for water, so the sea looks like one thing.
	colour *= 1.0 + (land > 2 ? 0.07 : 0.025) * (chance(number, 5) - 0.5) + (on > 1 && land > 2 ? 0.06 * (chance(number / 7, 6) - 0.5) : 0.0);
	if (history && land > 2) colour = works_over(colour, h, on_pixels(off, hex_px), number, on, hex_px, seconds);
	float covered = 0.0; // by sand
	// The waves here, mixed with those of the hexes beside it, their way turned into this level's grid.
	vec3 rolling = vec3(0.0);
	if (hex_px > 20.0 && (land <= 2 || coast)) {
		vec3 sum = vec3(0.0);
		float weight = 0.0;
		vec3 mine = waves_over(number, on);
		if (mine.z > 0.0) { sum = mine; weight = 1.0; }
		for (int s = 0; s < 6; s++) {
			if (others[s] == number || lands[s] > 2) continue;
			float share = max(0.0, 1.0 - (0.5 - dot(off, side_way(s))) / 0.5);
			vec3 theirs = waves_over(others[s], on);
			if (theirs.z <= 0.0) continue;
			sum += share * theirs;
			weight += share;
		}
		if (weight > 0.0 && dot(sum.xy, sum.xy) > 0.0) {
			vec2 way = sum.xy;
			for (int i = 1; i < on; i++) way = times(way, ZOOM);
			rolling = vec3(normalize(way), sum.z / weight);
		}
	}
	// What lives in the water: reefs, and on level 4 the fish. Waves, surf and glints pass over them.
	int here_lives = on == 4 && (layers & 16) != 0 ? sea_of(number / 7) : 0;
	if (land <= 2) {
		float much = reef_share(number, on);
		float all = 1.0;
		// Reefs run into each other and thin out into the next hex, so they don't stop at a hex's side.
		for (int s = 0; s < 6; s++) {
			float share = max(0.0, 1.0 - (0.5 - dot(off, side_way(s))) / 0.45);
			if (share <= 0.0 || on < 3) continue;
			int next = number_of(h + PETALS[s + 1], on);
			if (land_of(next, on) > 2) continue;
			much += share * reef_share(next, on);
			all += share;
		}
		much /= all;
		if (much > 0.0) colour = draw_reef(colour, centre(h) + on_pixels(off, hex_px), much, hex_px);
		if (here_lives != 0 && hex_px > 26.0) {
			// Reef fish crowd a reef; elsewhere two or three of the seven small hexes hold the school of their level 3 hex.
			int kind = -1;
			if ((here_lives >> 16) != 0 && chance(number, 302) < 0.6) kind = 7;
			else {
				int school = school_of(number / 7, here_lives);
				if (school >= 0 && chance(number, 303) < 0.4) kind = school;
			}
			if (kind >= 0) colour = draw_fish(colour, on_pixels(off, hex_px), number, kind, hex_px, seconds);
		}
	}
	if (land <= 2 && rolling.z > 0.0) colour = open_sea(colour, centre(h) + on_pixels(off, hex_px), rolling.xy, rolling.z, hex_px, seconds);
	if (coast || mixed) colour = draw_shore(colour, h, off, land, extra.y >> 4, high, lands, shores, hex_px, seconds, rolling, covered);
	if (land <= 2 && hex_px > 20.0) { // light catching the swell as it moves
		vec2 spot = centre(h) + on_pixels(off, hex_px);
		float swell = noise(spot * 1.3 + vec2(seconds * 0.09, seconds * 0.05)) * noise(spot * 2.9 - vec2(seconds * 0.12, seconds * 0.03));
		float glint = smoothstep(0.3, 0.6, swell) * smoothstep(0.74, 0.8, noise(spot * vec2(7.0, 24.0) + vec2(seconds * 0.2, seconds * 0.35)));
		colour += vec3(0.5, 0.75, 0.85) * (0.07 * (swell - 0.25) + 0.11 * glint) * smoothstep(20.0, 60.0, hex_px) * (1.0 - covered);
	}

	if (history && land <= 2) colour = works_over(colour, h, on_pixels(off, hex_px), number, on, hex_px, seconds); // boats and nets

	// Borders show the family tree. Every side is checked, not just the nearest, so corners where a thin border meets
	// a thick one come out right. Hexes with the same parent get a faint line. Where the parents differ, the border is
	// thicker the further up the two sides stay different, with a soft shadow inside it so each family reads as a tile.
	float scale = clamp(hex_px / 150.0, 0.35, 1.0);
	float line = 0.0;
	float shadow = 0.0;
	float light = 1.0;
	for (int s = 0; s < 6; s++) {
		vec2 outward = side_way(s);
		float e = (0.5 - dot(off, outward)) * hex_px;
		if (e > max(40.0, 0.4 * hex_px)) continue;
		int other = others[s];
		float drop = (high - height_of(other, on)) * lift / hex_wide; // in hexes
		// Every land hex has a little bevel round its edge, lit on the side facing the sun, so even flat ground reads as tiles.
		// It's stronger above a drop. At the foot of a higher neighbour it's a little darker, as less sky shines in there.
		if (land > 2) light *= 1.0 + dot(outward, sun) * (0.1 + 0.2 * min(max(drop, 0.0), 1.0)) * (1.0 - smoothstep(0.0, 0.07 * hex_px, e));
		if (drop < 0.0) light *= 1.0 - min(-drop, 1.0) * 0.35 * (1.0 - smoothstep(0.0, min(-drop, 1.0) * 0.4 * hex_px, e));
		if (e > 40.0) continue;
		int apart = 0; // how many levels up the two sides are still in different hexes
		for (int k = 1; k < on; k++) {
			if (up(number, k) == up(other, k)) break;
			apart = k;
		}
		if (on == 1) line = max(line, 0.34 * (1.0 - smoothstep(0.6, 1.6, e)));
		else if (apart == 0) line = max(line, 0.13 * (1.0 - smoothstep(0.2, 1.2, e)));
		else {
			float a = float(apart);
			float w = (0.6 + 0.6 * a) * scale;
			line = max(line, (0.16 + 0.12 * a) * (1.0 - smoothstep(w - 0.5, w + 0.7, e)));
			shadow = max(shadow, (0.03 + 0.03 * a) * (1.0 - smoothstep(w, w + (8.0 + 6.0 * a) * scale, e)));
		}
	}
	// Hexes only a few pixels across would be all border, so the borders fade out as they get that small.
	float seen = smoothstep(3.0, 10.0, hex_px);
	line *= 1.0 - 0.75 * covered; // sand lies over them
	if (land <= 2) { line *= 0.6; shadow *= 0.5; } // the sea is one thing
	shadow *= 1.0 - covered;
	light = mix(light, 1.0, 0.7 * covered);
	colour *= (1.0 - shadow * seen) * mix(vec3(1.0), vec3(0.12, 0.1, 0.16), line * seen) * mix(1.0, light, seen);
	if (land > 2) colour *= 0.9 + 0.03 * clamp(high / 1000.0, 0.0, 5.0); // high ground a little brighter

	if ((layers & 1) != 0) colour = owned(colour, folk_here.x & 31); // each race's land, tinted

	// In the sea a river only shows where it crosses the beach, or falls in over a cliff.
	float past = 9.0;
	if ((river & 63) != 0 && hex_px > 2.0) colour = draw_river(colour, h, off, number, river, extra.w, extra.z, land, high, covered, hex_px, on, hex_wide, seconds, river_kind(number, here_lives), past);

	// A vein shows in the ground as a ragged seam from one outcrop to the next.
	if (on == 4 && hex_px > STANDING && (layers & 8) != 0 && (extra.y & 15) != 11 && (resource == 1 || resource == 5 || resource == 8 || resource == 9)) {
		vec2 grain = on_pixels(off, hex_px);
		vec2 spot = centre(h) + grain;
		vec2 bent = grain + 0.24 * (vec2(noise(spot * 4.0), noise(spot * 4.0 + 9.0)) - 0.5);
		float near = 9.0;
		for (int s = 0; s < 6; s++) {
			if ((extra_of(number_of(h + PETALS[s + 1], on), on).y & 15) != resource) continue;
			vec2 to = 0.52 * side_way(s);
			near = min(near, length(bent - to * clamp(dot(bent, to) / dot(to, to), 0.0, 1.0)));
		}
		float wide = max(0.0, 0.085 * noise(spot * 9.0) + 0.07 * noise(spot * 3.0) - 0.035); // it pinches out and swells
		vec3 ore = resource == 1 ? vec3(0.88, 0.86, 0.82) : resource == 4 ? vec3(0.62, 0.29, 0.16) :
			resource == 5 ? vec3(0.62, 0.68, 0.74) : resource == 6 ? vec3(0.18, 0.62, 0.50) : resource == 8 ? vec3(0.83, 0.86, 0.92) : vec3(0.95, 0.73, 0.16);
		float fleck = speck(floor(spot * 63.0));
		if (land > 2 && near < wide && past > 0.02) colour = mix(colour, mix(ore * 0.55, ore, step(0.45, fleck)), near < wide * 0.55 || fleck > 0.7 ? 0.9 : 0.5);
	}

	// A resource is a small icon off the middle of the hex, so there's room for something else there.
	if (resource > 0 && on >= 3 && (layers & 8) != 0 && !(on == 4 && hex_px > STANDING)) { // above level 3 it's only the best one inside, which would be everywhere
		vec2 from_icon = (off - vec2(0.2, -0.2)) / 0.25;
		if (max(abs(from_icon.x), abs(from_icon.y)) < 0.5) {
			vec4 icon = textureLod(art, vec3(0.5 + from_icon.x, 0.5 - from_icon.y, float(LANDS * VERSIONS + resource - 1)), max(0.0, lod + 2.0));
			colour = mix(colour, icon.rgb / max(icon.a, 0.01), icon.a * smoothstep(12.0, 24.0, hex_px) * (land <= 2 ? 0.6 : 1.0));
		}
	}
	// Roads and footpaths are laid on the level 4 hexes, and every level draws the same line.
	if (history && land > 2 && (layers & 4) != 0) {
		vec2 spot = centre(h) + on_pixels(off, hex_px);
		vec2 fine_spot = spot; // the same spot on the level 4 grid
		float apart = 1.0;     // level 4 hexes to one of this level's
		for (int k = on; k < 4; k++) {
			fine_spot = times(fine_spot, ZOOM);
			apart *= ROOT7;
		}
		ivec2 small = hex_at(fine_spot);
		int small_number = on == 4 ? number : number_of(small, 4);
		ivec4 lines = lines_of(small_number);
		// On level 4 the widths are still the level 3 hex's.
		int as_on = min(on, 3);
		float as_px = on == 4 ? hex_px * ROOT7 : hex_px;
		float shrink = on == 4 ? ROOT7 : apart; // level 4 hexes to one of as_on's
		float past_as = on == 4 ? past / ROOT7 : past;
		float along;
		float across;
		bool riverside;
		if (lines.y != 0 && on >= 3) {
			float nearest = line_near(lines.y, small_number, small, fine_spot - centre(small), along, across, riverside) / shrink;
			if (riverside) colour = draw_bank(colour, spot, nearest, 0.026, as_px);
			colour = mix(colour, draw_track(colour, spot, nearest, as_on, as_px, past_as), 1.0 - 0.8 * float(lines.w >> 4) / 15.0);
		}
		if (lines.x != 0) {
			float nearest = line_near(lines.x, small_number, small, fine_spot - centre(small), along, across, riverside) / shrink;
			if (riverside) colour = draw_bank(colour, spot, nearest, road_half(lines.z, as_on) + 0.022, as_px);
			colour = mix(colour, draw_road(colour, lines.z, spot, nearest, along / shrink, across / shrink, as_on, as_px, past_as), 1.0 - 0.8 * float(lines.w & 15) / 15.0);
		}
	}
	if (history && land > 2) {
		if ((layers & 1) != 0 && (folk_here.x & 31) != 0) colour = borders(colour, folk_here, number, on, others, lands, off, hex_px);
		if ((layers & 2) != 0 && on >= 2 && ((folk_here.x >> 5) > 0 || ruin_size(number, on) > 0)) colour = settlement(colour, folk_here, h, off, number, on, hex_px, past);
	}
	colour *= mix(vec3(0.54, 0.58, 0.69), vec3(1.04, 1.01, 0.96), shade); // warm in the sun, cool in the shade

	// Which of the six sides is nearest, and how many pixels away? (For the hover and selection outlines.)
	int side = side_of(off);
	float edge = (0.5 - dot(off, side_way(side))) * hex_px;
	int next = others[side];

	if (hover.y > 1) {
		for (int s = 0; s < 6; s++) {
			float e = (0.5 - dot(off, side_way(s))) * hex_px;
			if (e < 10.0) colour = outline(colour, number, others[s], on, e, hex_px);
		}
	}
	if (inside(number, on, hover)) {
		colour = colour * 1.12 + 0.05;
		if (!inside(next, on, hover)) colour = mix(vec3(1.0), colour, smoothstep(1.5, 2.8, edge));
	} else if (hover.y > 1 && inside(number, on, ivec2(hover_parent, hover.y - 1))) {
		colour = colour * 1.05 + 0.02;
		if (!inside(next, on, ivec2(hover_parent, hover.y - 1)))
			colour = mix(mix(colour, vec3(1.0), 0.6), colour, smoothstep(1.0, 2.0, edge));
	} else if (hover.y > 2 && related(number, on, hover.y - 2)) { // cousins: the same, but fainter
		colour = colour * 1.04 + 0.015;
		if (up(number, 1) != up(next, 1) && related(next, on, hover.y - 2)) colour = mix(mix(colour, vec3(1.0), 0.35), colour, smoothstep(1.0, 2.0, edge));
	}
	if (inside(number, on, selected) && !inside(next, on, selected)) {
		float glow = 0.8 + 0.2 * sin(seconds * 4.0);
		colour = mix(vec3(1.0, 0.82, 0.25) * glow, colour, smoothstep(2.5, 4.0, edge));
	}
	return colour;
}

// The side of a column: bare earth and rock in layers, with the land's own colour hanging over the top of it.
vec3 draw_wall(ivec2 h, vec2 off, int number, float metres, float hex_px, int on, float upright, float seconds) {
	int land = min(land_of(number, on), LANDS - 1);
	int side = side_of(off);
	float top = height_of(number, on);
	float below = (top - metres) * lift * pow(ROOT7, float(on - 1)); // how far down from the top, in hexes
	int other = number_of(h + PETALS[side + 1], on);
	float foot = (metres - height_of(other, on)) * lift * pow(ROOT7, float(on - 1));
	float across = dot(off, vec2(-side_way(side).y, side_way(side).x));
	vec2 grain = vec2(across, below); // in the art's pixels close up
	if (hex_px > 90.0) grain = (floor(grain * 63.0) + 0.5) / 63.0;
	float salt = 30.0 * chance(number, 7 + side);
	vec3 rock = mix(vec3(0.53, 0.42, 0.31), vec3(0.52, 0.49, 0.47), smoothstep(800.0, 3200.0, metres));
	if (land == 3 || land == 4) rock = vec3(0.76, 0.6, 0.4);
	else if (land == 11) rock = mix(rock, vec3(0.68, 0.8, 0.88), 0.75);
	else if (land <= 2) rock = BASE[land] * 0.9;
	// Layers of rock, the same height all over the planet.
	float layer = metres / 180.0 + 0.5 * noise(vec2(grain.x * 7.0 + salt, metres / 400.0));
	float clear = clamp(180.0 * lift * px / ball * upright / 5.0, 0.0, 1.0); // they blur together when they get thin
	rock *= 1.0 + (0.16 * fract(sin(floor(layer) * 78.233) * 43758.5453) - 0.08) * clear;
	float near = smoothstep(16.0, 40.0, hex_px);
	rock *= 1.0 + near * (0.16 * (noise(vec2(grain.x * 16.0 + salt, grain.y * 5.0)) - 0.5) + 0.1 * (speck(floor(grain * 63.0)) - 0.5));
	// The land hangs over the edge, further in some places than others.
	float fringe = 0.045 + 0.075 * noise(vec2(grain.x * 13.0 + salt, 3.0)) + 0.02 * speck(vec2(floor(grain.x * 63.0), salt));
	vec3 colour = mix(BASE[land] * mix(0.95, 0.8, smoothstep(0.0, fringe, grain.y)), rock, smoothstep(fringe - 0.004, fringe + 0.004 + 0.6 / hex_px, grain.y));
	colour *= 0.96 + 0.08 * chance(number, 5);
	float seen = smoothstep(3.0, 10.0, hex_px);
	colour *= 1.0 - 0.35 * seen * (1.0 - smoothstep(0.0, 0.25, foot)); // darker at the foot

	// A river that leaves through this side falls down it. (Where one comes in from lower ground, the hex has been painted over it.)
	ivec4 extra = extra_of(number, on);
	int river = extra.x;
	if ((extra.w & (1 << side)) != 0 && land > 2) {
		float shared = river_wide(min(extra.z, extra_of(other, on).z), on);
		vec2 middle = crossing(number, other, side, shared);
		float aside = grain.x - dot(middle, vec2(-side_way(side).y, side_way(side).x));
		float shown = river < 64 ? smoothstep(7.0, 18.0, hex_px) : smoothstep(2.0, 6.0, hex_px);
		float wide = max(shared * (1.25 + 1.3 * smoothstep(0.0, 0.9, below)) + 0.012 * (noise(vec2(grain.y * 14.0 - seconds * 4.0, salt)) - 0.5), 0.6 / hex_px);
		vec3 white = FOAM * 1.2; // bright even in the shade
		float streak = noise(vec2(aside * 70.0 + salt, grain.y * 5.0 - seconds * 2.6));
		float tall = smoothstep(0.06, 0.25, below + foot); // a small step is only a ripple
		vec3 wet = mix(RIVER, RIFFLE, 0.6);
		vec3 fall = mix(wet, white, 0.25 + 0.6 * smoothstep(0.35, 0.7, streak));
		fall = mix(wet, mix(fall, white, 0.7 * (1.0 - smoothstep(0.0, 0.03, grain.y))), tall); // breaking over the edge
		float mist = (1.0 - smoothstep(0.0, 0.07 + 1.1 * wide, foot)) * (0.6 + 0.6 * noise(vec2(aside * 24.0, foot * 24.0 + seconds * 2.0)));
		colour = mix(colour, fall, (1.0 - smoothstep(wide - 0.6 / hex_px, wide + 0.6 / hex_px, abs(aside))) * shown);
		colour = mix(colour, white, 0.85 * tall * near * shown * mist * (1.0 - smoothstep(wide, wide * 2.2 + 0.03, abs(aside))));
	}
	// Dark lines down the corners and along the top.
	float corner = (0.2887 - abs(across)) * hex_px;
	colour *= 1.0 - 0.22 * seen * (1.0 - smoothstep(0.3, 1.3, corner));
	colour *= 1.0 - 0.15 * seen * (1.0 - smoothstep(0.3, 1.3, below * hex_px * upright));
	if (inside(number, on, hover)) colour = colour * 1.12 + 0.05;
	if (hover.y > 1) colour = outline(colour, number, other, on, below * hex_px * upright, hex_px);
	if (inside(number, on, selected)) colour = mix(colour, vec3(1.0, 0.82, 0.25), 0.25);
	return colour;
}

vec3 space(vec2 at, float from_middle) {
	// Mostly nothing, with the odd star and a glow of air round the planet.
	vec2 box = floor(at / 14.0);
	vec2 chance = fract(sin(vec2(dot(box, vec2(127.1, 311.7)), dot(box, vec2(269.5, 183.3)))) * 43758.5453);
	float star = chance.x > 0.96 ? smoothstep(1.3, 0.2, distance(at, (box + 0.2 + 0.6 * chance.yx) * 14.0)) * chance.y : 0.0;
	float air = exp(-(from_middle - 1.0) * 14.0);
	return vec3(0.025, 0.03, 0.055) + star * 0.8 + vec3(0.25, 0.5, 0.9) * air * 0.45;
}

// only_things: all that's wanted is a tree or deposit there; w is 0 if there's none.
vec4 look(vec2 pixel, float seconds, bool scenery, bool only_things) {
	vec2 p = (pixel - size * 0.5 - shift) / px * ball;
	p.y = -p.y;
	vec3 to_us = vec3(0.0, -sin(tilt), cos(tilt));
	vec3 upward = vec3(0.0, cos(tilt), sin(tilt));
	vec3 from = vec3(p.x, 0.0, ball * pivot) + upward * p.y;
	float from_middle = length(vec2(p.x, p.y + ball * pivot * sin(tilt))) / ball;
	vec3 nothing = space(pixel, max(1.0, from_middle));

	float above = scenery ? TALL * pow(ROOT7, -float(level - 1)) : 0.0;
	float outer = ball + (tallest + 1.0) * lift + above;
	float start = meets(from, -to_us, outer, -1.0);
	if (start > 1e8) return vec4(nothing, 0.0);
	float far = min(meets(from, -to_us, ball + lowest * lift - 1e-5, -1.0), meets(from, -to_us, outer, 1.0)) - start;
	from -= to_us * start;

	vec2 grid = vec2(1.0, 0.0); // this level's grid is level 1's, stretched and turned
	for (int i = 1; i < level; i++) grid = times(grid, ZOOM);
	float hex_wide = 1.0 / length(grid);
	vec2 copy = times(centre(hex_at(over(spot_of(from - to_us * far), period))), period);

	// Too far off to see them move, the animals stand still.
	float clock = px / ball * hex_wide > 40.0 ? seconds : 0.0;
	Hit hit = follow(from, -to_us, far, hex_wide, 220, level, grid, copy, scenery, clock);
	if (!hit.any || (only_things && !hit.thing)) return vec4(nothing, 0.0);

	vec3 at = from - to_us * hit.along;
	float high = length(at);
	vec3 ground = at / high; // straight up from here
	float facing = dot(ground, to_us);
	// Hexes are drawn wider than they are far from cam, since the flat map has to stretch to go round the ball.
	float angle = atan(length(at.xy), at.z);
	float hex_px = px / ball * hex_wide * (angle < 0.001 ? 1.0 : clamp(sin(angle) / angle, 0.1, 1.0));

	// The sun is always over our left shoulder, so shadows fall the same way everywhere.
	vec3 left = vec3(-0.86, 0.5, 0.0);
	vec3 level_left = normalize(left - ground * dot(left, ground));
	vec3 sun = normalize(level_left + ground * 0.95);
	vec2 sun_flat = normalize(times(times(left.xy, turn), grid));

	// Is anything between here and the sun?
	vec3 outward = ground;
	if (hit.wall) {
		vec2 way = side_way(side_of(hit.off));
		way = over(over(way, grid), turn) * length(grid);
		vec3 across = vec3(way, 0.0);
		outward = normalize(across - ground * dot(across, ground));
	}
	float shade = clamp(dot(outward, sun) * 4.0, 0.0, 1.0);
	// A thing is lit from the same side, in the hex's own space.
	vec3 sun_here = normalize(vec3(sun_flat * 1.0, 0.95));
	if (hit.thing) {
		outward = ground;
		shade = 1.0;
	}
	float small = smoothstep(2.5, 6.0, hex_px);
	if (shade > 0.0 && small > 0.0) {
		vec3 begin = at + (outward * 0.02 + sun * 0.01) * hex_wide;
		float until = (tallest * lift + above + ball - high) / dot(ground, sun);
		if (until > 0.0) {
			Hit block = follow(begin, sun, until, hex_wide, 60, level, grid, copy, scenery, clock);
			if (block.any) shade = 0.0;
		}
	}
	shade = mix(1.0, shade, small);

	vec3 colour;
	if (hit.thing) { // a few flat tones and a rough grain, as pixel art has
		float lit = dot(hit.normal, sun_here);
		float tone = lit > 0.62 ? 1.18 : (lit > 0.18 ? 0.96 : 0.68);
		vec3 cell = floor(hit.spot * 42.0);
		float grain = speck(cell.xy + cell.z * 17.31) - 0.5;
		colour = hit.tint * (tone + hit.grain * 0.55 * grain);
		colour *= hit.facing < 0.28 ? 0.62 : 1.0; // a dark rim
		colour *= 0.82 + 0.18 * smoothstep(0.0, 0.14, hit.spot.z); // darker at the foot
		colour *= mix(vec3(0.62, 0.66, 0.79), vec3(1.04, 1.01, 0.96), shade);
		if (inside(hit.number, level, hover)) colour = colour * 1.12 + 0.05;
	} else if (hit.wall) {
		colour = draw_wall(hit.hex, hit.off, hit.number, (high - ball) / lift, hex_px, level, sqrt(max(0.0, 1.0 - facing * facing)), seconds);
		colour *= mix(vec3(0.6, 0.64, 0.73), vec3(1.16, 1.12, 1.04), max(0.0, dot(outward, sun)) * shade);
	} else colour = draw_top(hit.hex, hit.off, hit.number, hex_px, level, sun_flat, shade, facing, seconds);

	// The ball as a whole is lit the same way, with a haze towards the horizon.
	vec3 seen_from_here = vec3(ground.x, dot(ground, upward), facing);
	float day = dot(seen_from_here, normalize(vec3(-0.45, 0.45, 1.0)));
	colour *= 0.35 + 0.75 * smoothstep(-0.15, 0.85, day);
	return vec4(mix(colour, vec3(0.45, 0.68, 0.95), pow(1.0 - clamp(facing, 0.0, 1.0), 3.0) * 0.55), hit.thing ? 1.0 : 0.0);
}

void fragment() {
	// Several looks per pixel smooth the edges of the columns. main.gd asks for fewer if the game runs slowly.
	const vec2 SPREAD[4] = { vec2(-0.125, -0.375), vec2(0.375, -0.125), vec2(-0.375, 0.125), vec2(0.125, 0.375) };
	float wide_px = px / ball * pow(ROOT7, -float(level - 1));
	bool scenery = level == 4 && wide_px > STANDING;
	// Trees and deposits are drawn in square blocks, the size of the pixels in the art under them.
	float block = scenery ? max(1.0, floor(wide_px / 63.0 + 0.5)) : 1.0;
	bool done = false;
	if (block > 1.0) {
		vec2 middle = size * 0.5 + shift;
		vec4 thing = look(middle + (floor((UV * size - middle) / block) + 0.5) * block, TIME, true, true);
		if (thing.w > 0.5) {
			COLOR = vec4(thing.rgb, 1.0);
			done = true;
		}
	}
	if (!done) {
		vec3 colour = vec3(0.0);
		for (int i = 0; i < samples; i++) colour += look(UV * size + (samples == 1 ? vec2(0.0) : SPREAD[i]), TIME, scenery && block <= 1.0, false).rgb;
		COLOR = vec4(colour / float(samples), 1.0);
	}
}
