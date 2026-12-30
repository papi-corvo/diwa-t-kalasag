shader_type canvas_item;

// Procedural sky drawn behind the world (World/Sky, CanvasLayer -2).
// It fills the screen with a vertical gradient (sky_top_color at the top of the
// screen to sky_color at the horizon), then draws, in order:
// - a star field that fades in at dusk and out at sunrise,
// - a pixel-art sun by day (stepped disc, halo, 8 short rays) and a crescent
//   moon by night; both arc left to right across the sky with the time of day,
// - pixel-art clouds: puffy shapes with a flat bottom, lit top rim and shaded
//   underside, only in the upper sky (they fade out before they reach the
//   ground line) and drifting left to right.
// No textures: all shapes are math. The colours come from
// Script/DayNightCycle.cs and already carry the day/night and rain tint, so the
// sky matches the world.
//
// The world tiles, trees, river and characters draw on top of this layer, so
// the sky shows only where the scene is empty. Stars, sun, moon and clouds sit
// in a far layer: they move a part of the world step when the camera moves.
// Everything snaps to the art pixel grid (pixel_size screen px = 1 art px).

// Horizon sky colour (where the sky meets the ground line), with the scene light in it.
uniform vec4 sky_color = vec4(0.64, 0.80, 0.92, 1.0);
// Zenith sky colour (top of the screen), with the scene light in it.
uniform vec4 sky_top_color = vec4(0.27, 0.53, 0.84, 1.0);
// Cloud colour, with the scene light in it.
uniform vec4 cloud_color = vec4(0.96, 0.97, 0.99, 1.0);
// Star visibility: 0 = no stars (day), 1 = full star field (night).
uniform float star_amount : hint_range(0.0, 1.0) = 0.0;
// Screen px per art px (camera zoom = 3).
uniform float pixel_size : hint_range(1.0, 8.0) = 3.0;
// Own clock in seconds, set by Script/DayNightCycle.cs (twinkle, cloud drift).
uniform float star_time = 0.0;
// How far the stars follow the camera: 0 = fixed on screen, 1 = with the world.
uniform float star_parallax : hint_range(0.0, 1.0) = 0.35;
// World point at the screen centre, set by Script/DayNightCycle.cs.
uniform vec2 cam_center = vec2(0.0, 0.0);
// Time of day in [0, 1): 0 midnight, 0.25 sunrise, 0.5 noon, 0.75 sunset.
uniform float time_of_day = 0.5;
// World y of the ground line: the sky gradient ends here, and the sun and moon
// rise from and set on this line.
uniform float horizon_y = 64.0;
// Clouds: 0 = no clouds, 1 = full cloud layer.
uniform float cloud_amount : hint_range(0.0, 1.0) = 1.0;

const float SKY_PI = 3.14159265;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// One star layer: the sky-space pixels s are cut into cells of cell_size art px.
// Some cells hold one star (chance 0..1): a 1x1 art px dot, or a 2x2 block for
// the brightest stars. Returns rgb = star colour, a = star coverage x brightness.
vec4 star_layer(vec2 s, vec2 cell_size, float chance, float seed, float twinkle_speed) {
	vec2 cell = floor(s / cell_size);
	vec2 local = s - cell * cell_size;
	if (hash21(cell + vec2(seed, seed * 1.7)) >= chance) return vec4(0.0);
	// Star position: whole art pixels, at least 2 px inside the cell.
	vec2 room = cell_size - 5.0;
	vec2 rnd = vec2(hash21(cell + vec2(seed + 3.1, seed + 9.2)), hash21(cell + vec2(seed + 7.7, seed + 1.3)));
	vec2 pos = floor(rnd * room) + 2.0;
	// Star size: most are 1x1 art px; the brightest are 2x2.
	float bright = hash21(cell + vec2(seed + 11.3, seed + 4.9));
	float size = bright > 0.80 ? 2.0 : 1.0;
	vec2 d = local - pos;
	float on = step(0.0, d.x) * step(d.x, size - 1.0) * step(0.0, d.y) * step(d.y, size - 1.0);
	// Twinkle: each star pulses slowly at its own rate and phase.
	float phase = hash21(cell + vec2(seed + 5.9, seed + 2.2)) * 6.2831;
	float twinkle = 0.72 + 0.28 * sin(star_time * twinkle_speed * (0.6 + bright) + phase);
	// Colour: pale blue-white or warm white.
	vec3 star_col = mix(vec3(0.84, 0.90, 1.0), vec3(1.0, 0.94, 0.80), hash21(cell + vec2(seed + 17.0, seed + 6.5)));
	float a = on * mix(0.35, 1.0, bright * bright) * twinkle;
	return vec4(star_col, a);
}

// Signed distance (art px) from p to one cloud puff group (5 round puffs on a
// flat base). p: cloud-local art px, x right, y down, the flat base row is
// y = 0. R: size of the big puffs, v: small per-cloud variation. Negative = inside.
float cloud_sdf(vec2 p, float R, float v) {
	float d = length(p - vec2(0.9 * R, -0.50 * R)) - 0.55 * R;
	d = min(d, length(p - vec2(2.3 * R, -1.05 * R)) - (0.88 + 0.16 * v) * R);
	d = min(d, length(p - vec2(3.8 * R, -0.95 * R)) - 0.88 * R);
	d = min(d, length(p - vec2(5.2 * R, -0.50 * R)) - 0.55 * R);
	// Flat-bottom body that fills the gap between the puffs.
	vec2 f = abs(p - vec2(3.05 * R, -0.32 * R)) - vec2(2.15 * R, 0.32 * R);
	return min(d, length(max(f, 0.0)) + min(max(f.x, f.y), 0.0));
}

// One layer of pixel-art clouds: at most one cloud per cell, on the art pixel
// grid with a flat bottom. Returns (rim, underside, coverage): rim 1 = lit top
// edge, underside 1 = darker bottom band, coverage 1 = cloud pixel.
vec3 cloud_layer(vec2 s, vec2 cell_size, float chance, float seed) {
	vec2 cell = floor(s / cell_size);
	vec2 local = s - cell * cell_size;
	if (hash21(cell + vec2(seed, seed * 1.7)) >= chance) return vec3(0.0);
	float h1 = hash21(cell + vec2(seed + 3.1, 7.7));
	float h2 = hash21(cell + vec2(seed + 5.3, 1.9));
	float h3 = hash21(cell + vec2(seed + 9.4, 2.3));
	float v = hash21(cell + vec2(seed + 13.7, 4.1));
	// Size and place of this cloud inside its cell: the whole cloud (5.4 R wide)
	// fits in the cell, so its right side is never cut off.
	float R = min(cell_size.y * 0.36, cell_size.x * 0.14) * mix(0.72, 1.0, h1);
	float base = round(cell_size.y * 0.93);
	float ox = round((cell_size.x - 5.4 * R) * h2);
	vec2 p = vec2(local.x - ox, local.y - base); // cloud-local: left edge x = 0, flat base y = 0
	if (p.x < 0.0 || p.x > 5.4 * R || p.y > 0.0) return vec3(0.0);
	vec2 q = vec2(p.x + 0.35 * R, p.y); // cloud_sdf: left puff starts at x = 0.35 R
	if (cloud_sdf(q, R, v) >= 0.0) return vec3(0.0);
	// Lit top rim: the cloud pixel 2 art px above is outside the cloud.
	float rim = step(0.0, cloud_sdf(q - vec2(0.0, 2.0), R, v));
	// Underside: darker band along the flat bottom.
	float under = step(-0.34 * R, p.y);
	return vec3(rim, under, 1.0);
}

void fragment() {
	// Screen position snapped to the centre of its art pixel block.
	vec2 sp = (floor(FRAGCOORD.xy / pixel_size) + 0.5) * pixel_size;
	vec2 view_px = 1.0 / SCREEN_PIXEL_SIZE;
	vec2 view_art = view_px / pixel_size;
	vec2 art_c = (sp - 0.5 * view_px) / pixel_size; // art px from the screen centre
	float hz = horizon_y - cam_center.y;             // horizon in art px from the screen centre

	// 1. Gradient: sky_top_color at the top of the screen down to sky_color on the horizon.
	float top_row = floor(FRAGCOORD.y / pixel_size);
	float horizon_row = max(hz + 0.5 * view_art.y, 1.0);
	float g = clamp(top_row / horizon_row, 0.0, 1.0);
	g = smoothstep(0.0, 1.0, g);
	vec3 sky = mix(sky_top_color.rgb, sky_color.rgb, g);

	// 2. Stars: above the horizon only, fading in with star_amount.
	if (star_amount > 0.001) {
		vec2 s = floor((sp - 0.5 * view_px) / pixel_size + cam_center * star_parallax + 4096.0);
		// Three layers: far dim dots, mid stars, then a few large bright stars.
		vec4 l1 = star_layer(s, vec2(17.0, 13.0), 0.15, 11.0, 0.9);
		vec4 l2 = star_layer(s, vec2(29.0, 23.0), 0.20, 37.0, 1.3);
		vec4 l3 = star_layer(s, vec2(53.0, 41.0), 0.28, 73.0, 1.7);
		float a1 = l1.a * 0.65;
		float a2 = l2.a * 0.85;
		float a3 = l3.a;

		// Composite back to front (premultiplied).
		vec3 prem = vec3(0.0);
		float acc = 0.0;
		prem = prem * (1.0 - a1) + l1.rgb * a1;
		acc = acc * (1.0 - a1) + a1;
		prem = prem * (1.0 - a2) + l2.rgb * a2;
		acc = acc * (1.0 - a2) + a2;
		prem = prem * (1.0 - a3) + l3.rgb * a3;
		acc = acc * (1.0 - a3) + a3;

		vec3 star_col = prem / max(acc, 0.0001);
		float visible = acc * smoothstep(0.0, 0.35, star_amount) * step(art_c.y, hz - 1.0);
		sky = mix(sky, star_col, clamp(visible, 0.0, 1.0));
	}

	// 3. Sun: rises on the left at 0.25, highest at noon, sets on the right at 0.75.
	//    A stepped pixel disc (hot core, golden mid, warm edge), a two-step round
	//    halo and 8 short rays (4 straight, 4 diagonal) with a gap from the disc.
	float sun_t = (time_of_day - 0.25) / 0.5;
	if (sun_t > 0.0 && sun_t < 1.0) {
		float elev = sin(SKY_PI * sun_t);
		float a = smoothstep(0.0, 0.07, elev);
		vec2 sc = vec2(mix(-0.40, 0.40, sun_t) * view_art.x, hz - (hz + 0.5 * view_art.y - 16.0) * elev);
		vec2 d = art_c - sc;
		float r = length(d);
		vec3 sun_halo = vec3(1.0, 0.84, 0.52);
		vec3 sun_edge = vec3(1.0, 0.80, 0.42);
		vec3 sun_gold = vec3(1.0, 0.92, 0.58);
		vec3 sun_core = vec3(1.0, 0.99, 0.86);
		// Halo: two flat pixel rings around the disc.
		float halo = step(r, 22.0) * 0.10 + step(r, 17.5) * 0.12;
		sky = mix(sky, sun_halo, clamp(halo, 0.0, 1.0) * a);
		// Rays: 2 art px wide, 3-4 art px long, with a gap from the disc.
		float ray_s = max(
			step(abs(d.x), 1.0) * step(16.0, abs(d.y)) * step(abs(d.y), 19.5),
			step(abs(d.y), 1.0) * step(16.0, abs(d.x)) * step(abs(d.x), 19.5));
		float ray_d = step(abs(abs(d.x) - abs(d.y)), 1.0) * step(16.0, r) * step(r, 21.0);
		float rays = clamp(ray_s + ray_d, 0.0, 1.0);
		// Disc: warm edge, golden mid, hot core (all snapped to art pixels).
		sky = mix(sky, sun_edge, clamp(step(r, 13.0) + rays, 0.0, 1.0) * a);
		sky = mix(sky, sun_gold, step(r, 10.5) * a);
		sky = mix(sky, sun_core, step(r, 6.5) * a);
	}

	// 4. Test moon: rises at sunset (0.75), highest at midnight, sets at sunrise (0.25).
	float moon_t = fract(time_of_day + 0.25);
	if (moon_t < 0.5) {
		float mt = moon_t / 0.5;
		float elev = sin(SKY_PI * mt);
		float a = smoothstep(0.0, 0.07, elev);
		vec2 mc = vec2(mix(-0.36, 0.36, mt) * view_art.x, hz - (hz + 0.5 * view_art.y - 16.0) * elev);
		vec2 d = art_c - mc;
		float r = length(d);
		// Full moon disc with a crescent bite cut from the upper right.
		float disc = step(r, 10.0);
		float bite = step(length(d - vec2(5.0, -3.0)), 9.0);
		float lit = disc * (1.0 - bite);
		// Two craters on the lit side.
		float cr = max(step(length(d - vec2(-4.0, -2.0)), 2.0), step(length(d - vec2(-2.0, 4.0)), 1.5));
		sky = mix(sky, vec3(0.82, 0.88, 1.0), step(r, 15.0) * 0.10 * a);
		sky = mix(sky, vec3(0.90, 0.93, 1.0), lit * a);
		sky = mix(sky, vec3(0.78, 0.82, 0.93), lit * cr * a);
	}

	// 5. Clouds: puffy flat-bottomed clouds, one per cell of 150 x 64 art px at
	//    45% chance (a few clouds on screen). They drift left to right and stay
	//    in the upper sky: they fade out 56-92 art px above the ground line, so
	//    the sky near the ground stays clear.
	if (cloud_amount > 0.001) {
		float above = hz - art_c.y; // art px above the ground line
		float band = smoothstep(56.0, 92.0, above);
		if (band > 0.001) {
			float drift = star_time * 3.0;
			vec2 cq = floor((sp - 0.5 * view_px) / pixel_size + cam_center * 0.2 + 4096.0);
			vec2 cp = vec2(cq.x - drift, cq.y);
			vec3 cl = cloud_layer(cp, vec2(150.0, 64.0), 0.45, 91.0);
			float cover = cl.z * band * cloud_amount;
			float rim = cl.x * (1.0 - cl.y);
			// Lit body, darker underside, lighter top rim; all follow cloud_color.
			vec3 cc = cloud_color.rgb * mix(1.0, 0.82, cl.y);
			cc = mix(cc, cloud_color.rgb + (vec3(1.0) - cloud_color.rgb) * 0.35, rim);
			sky = mix(sky, cc, cover);
		}
	}

	COLOR = vec4(sky, 1.0);
}
