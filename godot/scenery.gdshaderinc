// Trees and resources standing up from level 4 hexes: simple solid shapes, traced along the same line of sight as the columns,
// so they turn with the view, hide behind hills and cast shadows. Display only.
//
// Everything here is in the hex's own space: x and y from its middle along the level's grid, z up from its top, all in
// hex widths. A line is o + d * t. Nothing reaches outside its own hex (further than 0.5 from the middle), because the line
// is only tried against the hex it's passing over.

const float TALL = 0.66; // nothing stands higher than this

struct Thing {
	float t;     // how far along the line, or beyond the end if nothing was hit
	vec3 normal;
	vec3 colour;
	float grain; // how rough it looks
};

// The nearest so far is kept.
void take(inout Thing best, float t, vec3 normal, vec3 colour, float grain) {
	if (t > 0.002 && t < best.t) {
		best.t = t;
		best.normal = normal;
		best.colour = colour;
		best.grain = grain;
	}
}

// A ball, squashed or stretched: c its middle, r its half-widths.
void blob(inout Thing best, vec3 o, vec3 d, vec3 c, vec3 r, vec3 colour, float grain) {
	vec3 q = (o - c) / r;
	vec3 v = d / r;
	float a = dot(v, v);
	float b = dot(q, v);
	float under = b * b - a * (dot(q, q) - 1.0);
	if (under < 0.0) return;
	float t = (-b - sqrt(under)) / a;
	take(best, t, normalize((q + v * t) / r), colour, grain);
}

// A cone standing on c, so wide at the foot and narrowing to so wide at its top. The same width gives a post.
void cone(inout Thing best, vec3 o, vec3 d, vec3 c, float foot, float tip, float high, vec3 colour, float grain) {
	vec3 q = o - c;
	float k = (tip - foot) / high;
	float w = foot + k * q.z;
	float dw = k * d.z;
	float a = dot(d.xy, d.xy) - dw * dw;
	if (abs(a) < 1e-6) return;
	float b = dot(q.xy, d.xy) - w * dw;
	float under = b * b - a * (dot(q.xy, q.xy) - w * w);
	if (under < 0.0) return;
	float t = (-b - sqrt(under)) / a;
	float z = q.z + d.z * t;
	if (z < 0.0 || z > high) {
		t = (-b + sqrt(under)) / a;
		z = q.z + d.z * t;
		if (z < 0.0 || z > high) return;
	}
	vec2 out_way = normalize(q.xy + d.xy * t);
	vec3 normal = normalize(vec3(out_way, -k));
	if (dot(normal, d) > 0.0) return; // the far inside of it
	take(best, t, normal, colour, grain);
}

// A faceted stone or crystal standing on c: six upright sides r from its middle, under a six-sided point. top is how high the
// point is and shoulder how high the upright sides reach. lean tips it over, and ragged makes the sides uneven.
void stone(inout Thing best, vec3 o, vec3 d, vec3 c, float r, float shoulder, float top, float spin, vec2 lean, float ragged, vec3 colour, float grain) {
	vec3 q = o - c;
	q.xy -= lean * q.z;
	vec3 v = d;
	v.xy -= lean * v.z;
	float enter = -1e5;
	float leave = 1e5;
	vec3 face = vec3(0.0, 0.0, 1.0);
	for (int i = 0; i < 13; i++) {
		vec3 n;
		float out_by;
		if (i == 12) { // the ground it stands on
			n = vec3(0.0, 0.0, -1.0);
			out_by = 0.0;
		} else {
			float angle = spin + float(i % 6) * 1.0471976;
			float uneven = 1.0 + ragged * (fract(sin(angle * 91.7 + c.x * 53.0 + c.y * 17.0) * 437.5) - 0.5);
			vec2 way = vec2(cos(angle), sin(angle));
			if (i < 6) {
				n = vec3(way, 0.0);
				out_by = r * uneven;
			} else {
				n = normalize(vec3(way * max(top - shoulder, 0.001), r * uneven));
				out_by = dot(n, vec3(way * r * uneven, shoulder));
			}
		}
		float speed = dot(n, v);
		float room = out_by - dot(n, q);
		if (abs(speed) < 1e-6) {
			if (room < 0.0) return;
			continue;
		}
		float t = room / speed;
		if (speed < 0.0) {
			if (t > enter) { enter = t; face = n; }
		} else leave = min(leave, t);
		if (enter > leave) return;
	}
	take(best, enter, face, colour, grain);
}

const vec3 BARK = vec3(0.36, 0.25, 0.16);

// One tree. at is where it stands, s its size (1 is usual), and seed makes each one a little different.
void tree(inout Thing best, vec3 o, vec3 d, vec2 at, int kind, float s, float seed) {
	// Is the line anywhere near it?
	vec2 rel = o.xy - at;
	float a = dot(d.xy, d.xy);
	float nearest = a < 1e-6 ? 0.0 : max(0.0, -dot(rel, d.xy) / a);
	vec2 miss = rel + d.xy * nearest;
	if (dot(miss, miss) > 0.04) return;
	vec3 c = vec3(at, 0.0);
	float shade = 0.88 + 0.24 * seed;
	if (kind == 0 || kind == 8) { // a pine, and one with snow on it
		vec3 green = vec3(0.13, 0.33, 0.21) * shade;
		vec3 tip = kind == 8 ? vec3(0.86, 0.91, 0.95) : green * 1.12;
		cone(best, o, d, c, 0.022 * s, 0.018 * s, 0.11 * s, BARK, 0.2);
		cone(best, o, d, c + vec3(0.0, 0.0, 0.07 * s), 0.135 * s, 0.03 * s, 0.17 * s, green * 0.9, 0.25);
		cone(best, o, d, c + vec3(0.0, 0.0, 0.18 * s), 0.108 * s, 0.02 * s, 0.15 * s, kind == 8 ? mix(green, tip, 0.45) : green, 0.25);
		cone(best, o, d, c + vec3(0.0, 0.0, 0.28 * s), 0.078 * s, 0.0, 0.15 * s, tip, 0.25);
	} else if (kind == 1) { // an oak: a broad, lumpy head
		vec3 green = mix(vec3(0.22, 0.43, 0.17), vec3(0.34, 0.48, 0.16), seed);
		cone(best, o, d, c, 0.030 * s, 0.022 * s, 0.15 * s, BARK, 0.2);
		blob(best, o, d, c + vec3(0.0, 0.0, 0.23 * s), vec3(0.135, 0.135, 0.11) * s, green, 0.35);
		blob(best, o, d, c + vec3(0.07, 0.02, 0.19) * s, vec3(0.085, 0.085, 0.07) * s, green * 0.88, 0.35);
		blob(best, o, d, c + vec3(-0.05, -0.03, 0.31) * s, vec3(0.08, 0.08, 0.07) * s, green * 1.14, 0.35);
	} else if (kind == 2) { // a birch: pale trunk, tall light head
		vec3 green = vec3(0.47, 0.60, 0.22) * shade;
		cone(best, o, d, c, 0.018 * s, 0.012 * s, 0.24 * s, vec3(0.84, 0.82, 0.76), 0.6);
		blob(best, o, d, c + vec3(0.0, 0.0, 0.29 * s), vec3(0.082, 0.082, 0.135) * s, green, 0.4);
		blob(best, o, d, c + vec3(0.035, -0.02, 0.21) * s, vec3(0.055, 0.055, 0.065) * s, green * 0.9, 0.4);
	} else if (kind == 3) { // a jungle giant: a long bare trunk under a flat, wide head
		vec3 green = mix(vec3(0.07, 0.36, 0.17), vec3(0.20, 0.46, 0.12), seed);
		cone(best, o, d, c, 0.032 * s, 0.017 * s, 0.36 * s, vec3(0.42, 0.34, 0.22), 0.3);
		blob(best, o, d, c + vec3(0.0, 0.0, 0.40 * s), vec3(0.15, 0.15, 0.065) * s, green, 0.4);
		blob(best, o, d, c + vec3(-0.04, 0.03, 0.46) * s, vec3(0.095, 0.095, 0.052) * s, green * 1.18, 0.4);
		blob(best, o, d, c + vec3(0.02, -0.01, 0.20) * s, vec3(0.07, 0.07, 0.05) * s, green * 0.8, 0.4);
	} else if (kind == 4) { // a palm: a bent trunk and fronds spreading from the top
		vec2 bend = vec2(cos(seed * 40.0), sin(seed * 40.0)) * 0.22;
		vec3 ob = o - c;
		ob.xy -= bend * ob.z;
		vec3 db = d;
		db.xy -= bend * db.z;
		cone(best, ob, db, vec3(0.0), 0.022 * s, 0.014 * s, 0.34 * s, vec3(0.52, 0.40, 0.24), 0.5);
		vec3 head = c + vec3(bend * 0.34 * s, 0.34 * s);
		for (int i = 0; i < 5; i++) {
			float angle = seed * 9.0 + float(i) * 1.2566371;
			vec2 way = vec2(cos(angle), sin(angle));
			mat3 turned = mat3(vec3(way.x, -way.y, 0.0), vec3(way.y, way.x, 0.0), vec3(0.0, 0.0, 1.0));
			vec3 ol = turned * (o - head);
			vec3 dl = turned * d;
			ol.z -= -0.3 * ol.x; // they droop
			dl.z -= -0.3 * dl.x;
			Thing frond = best;
			blob(frond, ol, dl, vec3(0.075 * s, 0.0, 0.0), vec3(0.085, 0.030, 0.014) * s, vec3(0.24, 0.55, 0.20) * shade, 0.3);
			if (frond.t < best.t) take(best, frond.t, vec3(0.3 * way, 0.95), frond.colour, frond.grain);
		}
		blob(best, o, d, head, vec3(0.028 * s), vec3(0.45, 0.30, 0.12), 0.2);
	} else if (kind == 5) { // a willow: a low head hanging down
		vec3 green = vec3(0.40, 0.47, 0.24) * shade;
		cone(best, o, d, c, 0.030 * s, 0.018 * s, 0.17 * s, vec3(0.30, 0.25, 0.18), 0.3);
		blob(best, o, d, c + vec3(0.0, 0.0, 0.22 * s), vec3(0.13, 0.13, 0.09) * s, green, 0.55);
		cone(best, o, d, c + vec3(0.0, 0.0, 0.07 * s), 0.115 * s, 0.125 * s, 0.15 * s, green * 0.82, 0.8);
	} else if (kind == 6) { // a bush
		vec3 green = vec3(0.26, 0.44, 0.18) * shade;
		blob(best, o, d, c + vec3(0.0, 0.0, 0.035 * s), vec3(0.075, 0.075, 0.062) * s, green, 0.5);
		blob(best, o, d, c + vec3(0.055, 0.02, 0.025) * s, vec3(0.048, 0.048, 0.043) * s, green * 1.15, 0.5);
	} else if (kind == 7) { // a dead one: a bare trunk and two stubs
		vec3 wood = vec3(0.45, 0.39, 0.33) * shade;
		cone(best, o, d, c, 0.028 * s, 0.008 * s, 0.30 * s, wood, 0.3);
		stone(best, o, d, c + vec3(0.0, 0.0, 0.14 * s), 0.009 * s, 0.09 * s, 0.11 * s, seed, vec2(0.75, 0.1), 0.0, wood, 0.2);
		stone(best, o, d, c + vec3(0.0, 0.0, 0.19 * s), 0.008 * s, 0.07 * s, 0.09 * s, seed, vec2(-0.7, -0.35), 0.0, wood, 0.2);
	} else if (kind == 9) { // a cactus
		vec3 green = vec3(0.30, 0.52, 0.27) * shade;
		cone(best, o, d, c, 0.046 * s, 0.043 * s, 0.25 * s, green, 0.2);
		blob(best, o, d, c + vec3(0.0, 0.0, 0.25 * s), vec3(0.043 * s), green, 0.2);
		for (int i = 0; i < 2; i++) {
			float way = i == 0 ? 1.0 : -1.0;
			float low = i == 0 ? 0.10 : 0.07;
			vec3 arm = c + vec3(0.095 * way * s, 0.0, low * s);
			blob(best, o, d, arm - vec3(0.048 * way * s, 0.0, 0.0), vec3(0.062, 0.028, 0.028) * s, green * 0.92, 0.2);
			cone(best, o, d, arm, 0.029 * s, 0.027 * s, 0.10 * s, green, 0.2);
			blob(best, o, d, arm + vec3(0.0, 0.0, 0.10 * s), vec3(0.027 * s), green, 0.2);
		}
	}
}

// Loose rock lying about: a big one and a couple of chips.
void rocks(inout Thing best, vec3 o, vec3 d, vec2 at, float s, float seed, vec3 colour) {
	vec2 rel = o.xy - at;
	float a = dot(d.xy, d.xy);
	vec2 miss = rel + d.xy * (a < 1e-6 ? 0.0 : max(0.0, -dot(rel, d.xy) / a));
	if (dot(miss, miss) > 0.04) return;
	float spin = seed * 17.0;
	vec3 c = vec3(at, 0.0);
	stone(best, o, d, c, 0.085 * s, 0.05 * s, 0.13 * s, spin, vec2(cos(spin), sin(spin)) * 0.2, 0.7, colour, 0.5);
	stone(best, o, d, c + vec3(0.09 * s * cos(spin), 0.09 * s * sin(spin), 0.0), 0.048 * s, 0.025 * s, 0.065 * s, spin + 1.0, vec2(0.0), 0.7, colour * 0.88, 0.5);
	stone(best, o, d, c + vec3(0.08 * s * cos(spin + 2.4), 0.08 * s * sin(spin + 2.4), 0.0), 0.032 * s, 0.018 * s, 0.042 * s, spin + 2.0, vec2(0.0), 0.7, colour * 1.1, 0.5);
}

// What a deposit looks like where it breaks out of the ground (see the Resource list in Terrain.cs).
void deposit(inout Thing best, vec3 o, vec3 d, int resource, float seed) {
	float spin = seed * 6.0;
	if (resource == 7) { // oil: stained ground, black pools with the light on them, and a spring of it welling up
		blob(best, o, d, vec3(0.0, 0.0, 0.0), vec3(0.30, 0.24, 0.010), vec3(0.34, 0.26, 0.17), 0.6);
		blob(best, o, d, vec3(-0.02, 0.01, 0.0), vec3(0.21, 0.16, 0.018), vec3(0.09, 0.07, 0.11), 0.05);
		blob(best, o, d, vec3(0.17, -0.13, 0.0), vec3(0.10, 0.08, 0.016), vec3(0.09, 0.07, 0.11), 0.05);
		blob(best, o, d, vec3(-0.09, 0.05, 0.012), vec3(0.075, 0.030, 0.010), vec3(0.45, 0.36, 0.66), 0.1);
		blob(best, o, d, vec3(0.05, -0.02, 0.010), vec3(0.040, 0.020, 0.012), vec3(0.20, 0.52, 0.56), 0.1);
		cone(best, o, d, vec3(0.03, 0.03, 0.0), 0.050, 0.012, 0.13, vec3(0.11, 0.08, 0.13), 0.1);
		blob(best, o, d, vec3(0.03, 0.03, 0.14), vec3(0.028, 0.028, 0.034), vec3(0.24, 0.18, 0.30), 0.1);
		return;
	}
	if (resource == 1) { // marble: cut-looking white blocks
		vec3 white = vec3(0.90, 0.88, 0.84);
		stone(best, o, d, vec3(-0.05, 0.02, 0.0), 0.11, 0.17, 0.19, spin, vec2(0.08, 0.0), 0.25, white, 0.35);
		stone(best, o, d, vec3(0.13, -0.08, 0.0), 0.075, 0.10, 0.115, spin + 0.4, vec2(0.0), 0.25, white * 0.93, 0.35);
		stone(best, o, d, vec3(0.06, 0.15, 0.0), 0.055, 0.06, 0.072, spin + 0.9, vec2(-0.1, 0.0), 0.25, white * 1.04, 0.35);
		return;
	}
	if (resource == 2 || resource == 10) { // salt and gems: clusters of crystals
		for (int i = 0; i < 5; i++) {
			float angle = spin + float(i) * 1.2566371;
			vec2 way = vec2(cos(angle), sin(angle));
			float reach = i == 0 ? 0.0 : 0.11;
			float high = i == 0 ? 0.36 : 0.15 + 0.11 * fract(seed * float(i) * 7.3);
			vec3 colour = vec3(0.93, 0.95, 0.97);
			if (resource == 10) colour = i % 3 == 0 ? vec3(0.66, 0.30, 0.90) : (i % 3 == 1 ? vec3(0.16, 0.78, 0.74) : vec3(0.92, 0.22, 0.40));
			stone(best, o, d, vec3(way * reach, 0.0), i == 0 ? 0.060 : 0.042, high * 0.68, high, angle, way * (i == 0 ? 0.06 : 0.45), 0.1, colour, 0.12);
		}
		stone(best, o, d, vec3(0.0), 0.17, 0.02, 0.055, spin, vec2(0.0), 0.4, resource == 10 ? vec3(0.36, 0.32, 0.36) : vec3(0.82, 0.80, 0.78), 0.4);
		return;
	}
	// The rest are boulders, each with its own rock and its own metal showing in it.
	vec3 rock = vec3(0.50, 0.47, 0.44);
	vec3 metal = vec3(0.0);
	if (resource == 3) { rock = vec3(0.21, 0.21, 0.24); metal = vec3(0.40, 0.43, 0.55); }      // coal
	else if (resource == 4) { rock = vec3(0.40, 0.30, 0.27); metal = vec3(0.74, 0.34, 0.16); } // iron
	else if (resource == 5) { rock = vec3(0.45, 0.47, 0.50); metal = vec3(0.67, 0.74, 0.80); } // tin
	else if (resource == 6) { rock = vec3(0.45, 0.35, 0.28); metal = vec3(0.20, 0.70, 0.57); } // copper
	else if (resource == 8) { rock = vec3(0.38, 0.39, 0.43); metal = vec3(0.90, 0.93, 0.98); } // silver
	else if (resource == 9) { rock = vec3(0.43, 0.38, 0.33); metal = vec3(1.00, 0.78, 0.16); } // gold
	stone(best, o, d, vec3(-0.04, 0.01, 0.0), 0.135, 0.11, 0.23, spin, vec2(0.14, 0.05), 0.55, rock, 0.5);
	stone(best, o, d, vec3(0.14, -0.07, 0.0), 0.085, 0.07, 0.14, spin + 1.3, vec2(-0.1, 0.0), 0.55, rock * 0.9, 0.5);
	stone(best, o, d, vec3(0.03, 0.17, 0.0), 0.060, 0.04, 0.09, spin + 2.1, vec2(0.0, 0.15), 0.55, rock * 1.1, 0.5);
	for (int i = 0; i < 5; i++) { // the metal pokes out of it
		float angle = spin + 0.5 + float(i) * 1.2566371;
		vec2 way = vec2(cos(angle), sin(angle));
		vec3 at = vec3(-0.04, 0.01, i == 0 ? 0.17 : 0.03 + 0.05 * float(i % 2)) + vec3(way * (i == 0 ? 0.02 : 0.115), 0.0);
		stone(best, o, d, at, i == 0 ? 0.052 : 0.044, 0.055, 0.115, angle, way * 0.55, 0.3, metal, 0.15);
	}
}
