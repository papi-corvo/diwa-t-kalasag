shader_type canvas_item;

// River water, ported from the Kingdom water demo (docs/kingdom_water_project)
// into this project's world-space river node (World/Ilog, a Polygon2D).
//
// How it works (same steps as the demo's kingdom_water.gdshader):
// 1. Displacement: the mirror is pushed by smooth noise on wide, flat rows
//    (ripple_size) that scroll with the water clock, stepped at anim_fps for a
//    hand-animated feel. The push grows over calm_band px near the far bank.
// 2. Splash rings: thin ellipses that spread and fade (data from the script).
// 3. Mirror: the scene above the far bank is mirrored around the surface line,
//    pushed by the displacement, and sampled at once per whole world pixel.
// 4. Water body: murky colour mixed with the mirror; the mirror fades with
//    depth (fade_depth, deep_fade) into the deep colour.
// 5. Light columns, glints: broken vertical streaks under torches or fires
//    (data from the script), and short horizontal light dashes on some rows.
// 6. Waterline: one bright pixel row, then one dark row, to seat the far bank.
// Perspective: the water is treated as a flat plane coming toward the viewer.
// Rows near the far bank (top) are far: small, flat features that flow slowly.
// Rows near the near bank (bottom) are close: bigger, taller features that flow
// faster (parallax). This makes the flat river read as a surface with depth.
// Plus the project's rain ripples (Shaders/rain.gdshader) on the same water.
//
// The river is seen from the side: the top edge of the shape is the far bank
// (land) and the bottom edge is the near bank. Everything is based on world
// coordinates and rounded to whole world pixels, so the pattern keeps its size
// and the camera zoom stays pixel art.
//
// Day and night (Script/DayNightCycle.cs): the engine's CanvasModulate tints
// this node's output. The mirror reads the screen, which is already tinted, so
// that sample is divided by `ambient_tint` to keep it at land x tint.
//
// Node layout notes: the river node is stretched on x and y differently, so the
// reflected world point is converted to screen UV with the actual x and y
// screen-to-world steps (dFdx / dFdy of world_pos), not with one shared scale.

// World-space y of the water surface line (top edge of the shape, far bank).
// Set every frame by Script/Ilog.cs. This value is only the start value.
uniform float surface_y = 64.0;
// Running water time in seconds, set every frame by Script/Ilog.cs.
// Stepped to anim_fps for the hand-animated feel. Start value only.
uniform float flow_time = 0.0;
// One drawn pixel block in world pixels (1 = native art pixels).
uniform float pixel_size : hint_range(1.0, 8.0) = 1.0;

group_uniforms mirror;
// 1 = true mirror, >1 squashes the mirror toward the surface.
uniform float reflection_stretch : hint_range(0.5, 2.0) = 1.15;
uniform float reflectivity : hint_range(0.0, 1.0) = 0.68;
// Reflectivity lost at the bottom of the water (0..1).
uniform float deep_fade : hint_range(0.0, 1.0) = 0.6;
// World depth (px below the surface) where the water reaches the deep colour.
uniform float fade_depth = 115.0;

group_uniforms color;
uniform vec3 water_color : source_color = vec3(0.23, 0.33, 0.33);
uniform vec3 deep_color : source_color = vec3(0.14, 0.19, 0.23);
uniform vec3 edge_color : source_color = vec3(0.62, 0.74, 0.70);
uniform vec4 foam_color : source_color = vec4(0.80, 0.95, 0.96, 1.0);
// Day/night colour (white = full day), set by Script/DayNightCycle.cs.
uniform vec4 ambient_tint = vec4(1.0, 1.0, 1.0, 1.0);

group_uniforms ripples;
// 0 = calm, 1 = strong gust (set from the script, default 0.3).
uniform float wind : hint_range(0.0, 1.0) = 0.3;
// Mirror push in world px at full wind.
uniform vec2 amplitude = vec2(5.0, 3.0);
// Size of the noise cells: wide and flat (world px).
uniform vec2 ripple_size = vec2(28.0, 3.0);
// Downstream speed of the river, world px/s (positive = left to right, the
// flow direction of the river seen from the side).
uniform float current_speed : hint_range(-32.0, 32.0) = 8.0;
// Animation steps per second. 60 = smooth every frame; lower (e.g. 10) gives
// the demo's stepped, hand-animated look.
uniform float anim_fps = 60.0;
// World depth over which the ripples grow from 0 to full.
uniform float calm_band = 24.0;

group_uniforms perspective;
// World depth (px below the far bank) of the near bank (bottom edge of the river
// shape). Set by Script/Ilog.cs. The water is seen as a flat plane that comes
// toward the viewer: rows near the bottom are closer, so their features are
// bigger and their flow is faster than rows near the far bank.
uniform float river_depth = 114.0;
// Flow speed scale at the far bank (top rows) and at the near bank (bottom rows):
// the lower part drifts faster than the upper part (parallax).
uniform float speed_far : hint_range(0.05, 1.0) = 0.35;
uniform float speed_near : hint_range(1.0, 3.0) = 1.8;
// Feature size scale at the far bank (small) and at the near bank (large):
// ripple bands, dashes and rings grow toward the bottom of the river.
uniform float size_far : hint_range(0.2, 1.0) = 0.7;
uniform float size_near : hint_range(1.0, 2.5) = 1.45;
// Flatness of rings at the far bank (very flat ellipses) and at the near bank
// (rounder, seen from more above): y radius = x radius x flat.
uniform float flat_far : hint_range(0.05, 0.5) = 0.24;
uniform float flat_near : hint_range(0.1, 0.8) = 0.45;

group_uniforms glints;
uniform float glint_amount : hint_range(0.0, 1.0) = 0.55;

group_uniforms;
// Filled by Script/Ilog.cs. World units. x, depth, age in seconds.
uniform int splash_count = 0;
uniform vec3 splash_data[8];
// Torch / fire light columns (group "water_lights"): x, height above the
// waterline, strength, half width, and colour. Off while light_count = 0.
uniform int light_count = 0;
uniform vec4 light_data[16];
uniform vec3 light_tint[16];

// Rain ripples (Shaders/rain.gdshader, Script/DayNightCycle.cs).
uniform float rain : hint_range(0.0, 1.0) = 0.0;
uniform float rain_time = 0.0;
uniform float ripple_density : hint_range(0.0, 1.0) = 0.55;
uniform float ripple_strength : hint_range(0.0, 1.0) = 0.85;
uniform float ripple_distort : hint_range(0.0, 4.0) = 1.5;

uniform sampler2D screen_tex : hint_screen_texture, repeat_disable, filter_nearest;

varying vec2 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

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

// Rain ripples on the river: many small drops landing on the water.
// Spots on a world pixel grid each start their own flat ring cycle: a bright
// 1 px impact dot, then two thin rings (outer and inner) that spread out and
// fade. `grow` (0..1) is the depth growth of the water. `amount` (0..1) sets
// how many spots ripple. `rscl` (feature size) and `rflat` (ellipse flatness)
// follow the river perspective: rings are small and very flat near the far
// bank, bigger and rounder near the near bank.
// Returns: x = ring brightness for the foam colour, yz = push (world px, x and
// y) that wobbles the mirror around the ring.
vec3 rain_ripples(vec2 wp, float grow, float time, float amount, float rscl, float rflat) {
	vec3 res = vec3(0.0);
	if (amount <= 0.001) return res;
	float vis = smoothstep(0.0, 0.25, amount);
	vec2 cell_size = vec2(19.0, 12.0);
	vec2 base = floor(wp / cell_size);
	float rpersp = mix(0.55, 1.0, clamp(grow, 0.0, 1.0)) * rscl;
	float best_ring = 0.0;
	vec2 push = vec2(0.0);
	for (int j = -1; j <= 1; j++) {
		for (int i = -1; i <= 1; i++) {
			vec2 cell = base + vec2(float(i), float(j));
			if (hash21(cell + vec2(19.7, 5.3)) >= ripple_density * amount) continue;
			float hp = hash21(cell + vec2(3.1, 7.7));
			float hl = hash21(cell + vec2(11.3, 2.9));
			float hr = hash21(cell + vec2(23.9, 13.1));
			float period = mix(0.62, 1.05, hp);
			float life = period * mix(0.50, 0.68, hl);
			float age = fract(time / period + hp * 5.0) * period;
			if (age >= life) continue;
			float p = age / life; // 0 = the drop just landed, 1 = the ring is gone
			vec2 rnd = vec2(hash21(cell + vec2(31.4, 8.8)), hash21(cell + vec2(27.6, 1.9)));
			// Ring centre: a whole world pixel, at least 1 px inside the spot.
			vec2 center = cell * cell_size + floor(rnd * (cell_size - 3.0)) + 1.5;
			vec2 e = wp - center;
			float rmax = mix(4.0, 7.5, hr) * rpersp;
			float q = 1.0 - p;
			float R = rmax * (1.0 - q * q); // fast start, slow end
			float fade = q * q;
			float ring = 0.0;
			if (R > 1.2) {
				// Outer ring, 1 px thick: distance to the ellipse in world px.
				float ry = max(R * rflat, 0.9);
				float en = sqrt((e.x / R) * (e.x / R) + (e.y / ry) * (e.y / ry));
				float gx = e.x / (R * R);
				float gy = e.y / (ry * ry);
				float gl = sqrt(gx * gx + gy * gy) / max(en, 0.0001);
				ring = step(abs(en - 1.0) / max(gl, 0.0001), 0.55);
				// Push on the mirror: a bump on the ring with a dip just beside it.
				vec2 nrm = vec2(gx, gy) / max(length(vec2(gx, gy)), 0.0001);
				float sdr = (en - 1.0) * R;
				float band = exp(-sdr * sdr * 0.55);
				push += nrm * (sin(sdr * 2.4) * band * ripple_distort * rpersp * fade);
				// Inner ring: born a little later, smaller and softer.
				float R2 = R * 0.52;
				float ry2 = max(R2 * rflat, 0.9);
				float en2 = sqrt((e.x / R2) * (e.x / R2) + (e.y / ry2) * (e.y / ry2));
				float gx2 = e.x / (R2 * R2);
				float gy2 = e.y / (ry2 * ry2);
				float gl2 = sqrt(gx2 * gx2 + gy2 * gy2) / max(en2, 0.0001);
				float inner = step(abs(en2 - 1.0) / max(gl2, 0.0001), 0.55) * smoothstep(0.18, 0.38, p) * 0.55;
				ring = max(ring, inner);
			}
			// Impact dot: one bright pixel where the drop lands.
			float dotc = step(max(abs(e.x), abs(e.y)), 0.5) * (1.0 - smoothstep(0.0, 0.16, p));
			ring = max(ring * fade, dotc);
			best_ring = max(best_ring, ring);
		}
	}
	res.x = best_ring * vis * mix(0.72, 1.0, rpersp);
	res.yz = clamp(push * vis, vec2(-3.0), vec2(3.0));
	return res;
}

void fragment() {
	// Stepped clock: hand-animated feel (anim_fps steps per second).
	float t = floor(flow_time * anim_fps) / anim_fps;

	// Guard pixel_size once, then snap to the world pixel grid so the whole
	// effect stays pixel art.
	float px = max(pixel_size, 0.001);
	vec2 wp = (floor(world_pos / px) + 0.5) * px;
	// Distance below the far bank (the surface), in world px.
	float d = max(wp.y - surface_y, 0.0);
	float row = floor(d);
	float wx = floor(wp.x / px) * px;
	float k = clamp(d / fade_depth, 0.0, 1.0);
	float grow = smoothstep(0.0, calm_band, d);
	float gust = mix(0.35, 1.5, wind);

	// Perspective (flat water plane seen from the side, coming toward the viewer):
	// depth_p = 0 at the far bank (top), 1 at the near bank (bottom). Rows near
	// the bottom are closer: features are bigger and flow faster (parallax).
	float depth_total = max(river_depth, 1.0);
	float depth_p = clamp(d / depth_total, 0.0, 1.0);
	float persp = smoothstep(0.0, 1.0, depth_p);
	float scl = mix(size_far, size_near, persp);   // feature size
	float spd = mix(speed_far, speed_near, persp); // flow speed
	float flatness = mix(flat_far, flat_near, persp);
	// Plane depth: grows fast near the far bank (thin, compressed rows) and slow
	// near the near bank (tall rows), so flat lines lie down on the water.
	float zplane = depth_total * sqrt(depth_p);

	// 1. Displacement, computed in world pixels so it never swims with the camera.
	//    The noise cells drift downstream (+x, left to right) with the current;
	//    the far rows drift slower than the near rows (parallax drift). The second
	//    noise sample slides slowly so the wobble changes in place.
	float drift = t * current_speed * spd;
	vec2 p = vec2((wx - drift) / (ripple_size.x * scl), zplane / ripple_size.y);
	vec2 n = vec2(vnoise(p), vnoise(p + vec2(58.3, 31.7 + t * 0.4))) * 2.0 - 1.0;
	vec2 offset = n * amplitude * gust * vec2(mix(0.3, 1.0, grow), grow) * mix(0.75, 1.3, persp);

	// 2. Splash rings: ellipses that expand and fade. Each ring uses the
	//    perspective of its own depth: small and very flat near the far bank
	//    (lying on the far water), bigger and rounder near the bottom.
	//    `d` is the depth, `wx` the world x of the ring centre.
	//    One thin line only (same size, flatness and band as the first version,
	//    which looked right); the fade holds full strength for the first 35% of
	//    the 1.4 s life, then fades out.
	float ring = 0.0;
	for (int i = 0; i < splash_count; i++) {
		vec3 s = splash_data[i];
		float rpersp = smoothstep(0.0, 1.0, clamp(s.y / depth_total, 0.0, 1.0));
		float rscl = mix(size_far, size_near, rpersp);
		float rflat = mix(flat_far, flat_near, rpersp);
		vec2 rd = vec2(wx - s.x, (d - s.y) / rflat);
		float r = (4.0 + s.z * 30.0) * rscl;
		float band = 1.0 - step(1.5, abs(length(rd) - r));
		float fade = 1.0 - smoothstep(0.35, 1.0, clamp(s.z / 1.4, 0.0, 1.0));
		ring = max(ring, band * fade);
	}
	offset.y += ring * 2.4;

	// Rain ripples (the project's rain layer) push the mirror too.
	float rscl = mix(0.75, 1.3, persp);
	float rflat = mix(flat_far + 0.04, flat_near, persp);
	vec3 ripple = rain_ripples(wp, grow, rain_time, rain, rscl, rflat);
	offset += vec2(ripple.y, ripple.z);
	offset = round(offset / px) * px; // whole world pixels only

	// 3. Mirror. The surface is `d` px above us; sample the same distance
	//    above it, squashed by reflection_stretch, and never below the surface.
	vec2 refl_world = vec2(
		(floor((wp.x + offset.x) / px) + 0.5) * px,
		(floor((surface_y - (d * reflection_stretch - offset.y)) / px) + 0.5) * px
	);
	refl_world.y = min(refl_world.y, surface_y - 0.5 * px);

	// Convert the reflected world point to screen UV with the actual x and y
	// screen-to-world steps (the river node is stretched on x and y differently).
	vec2 world_step_x = dFdx(world_pos);
	vec2 world_step_y = dFdy(world_pos);
	float determinant = world_step_x.x * world_step_y.y - world_step_x.y * world_step_y.x;
	determinant = abs(determinant) < 1e-8 ? 1e-8 : determinant; // guard a collapsed polygon
	vec2 world_delta = refl_world - world_pos;
	vec2 screen_pixel_delta = vec2(
		(world_delta.x * world_step_y.y - world_delta.y * world_step_y.x) / determinant,
		(world_step_x.x * world_delta.y - world_step_x.y * world_delta.x) / determinant
	);
	vec2 sample_uv = SCREEN_UV + screen_pixel_delta * SCREEN_PIXEL_SIZE;
	// Undo the day/night tint the screen already carries (the engine tints this
	// node's output once more, which gives land x tint).
	vec3 mirrored = texture(screen_tex, sample_uv).rgb / max(ambient_tint.rgb, vec3(0.001));

	// 4. Murky water body mixed with the reflection.
	vec3 body = mix(water_color, deep_color, k);
	float amount = reflectivity * (1.0 - deep_fade * k);
	amount *= smoothstep(0.0, 8.0 * SCREEN_PIXEL_SIZE.y, sample_uv.y); // nothing exists above the screen
	vec3 col = mix(body, mirrored, amount);

	// 5a. Light columns: broken vertical streaks under torches and fires.
	for (int i = 0; i < light_count; i++) {
		vec4 l = light_data[i];
		float jitter = round((vnoise(vec2(row / 2.0 - t * 6.0, float(i) * 7.0)) - 0.5) * 8.0 * gust) * px;
		float across = 1.0 - smoothstep(l.w * 0.4, l.w, abs(wx - l.x - jitter));
		float along = exp(-pow((d - l.y * reflection_stretch) / (14.0 + l.y * 0.4), 2.0));
		float broken = step(0.42, vnoise(vec2(float(i) * 13.0 + (wx - t * 12.0 * spd) / 9.0, row / 1.5 - t * 8.0)));
		// Divide by the day/night tint: the engine tints this node's output once
		// more, so the fire glow keeps the flame colour and stays bright at night
		// (as it does in the demo, which draws unshaded).
		col += light_tint[i] * l.z * across * along * broken * grow / max(ambient_tint.rgb, vec3(0.001));
	}

	// 5b. Glints: short horizontal dashes on some rows, drifting downstream (+x).
	//     They lie on the water plane: thin 1 px lines near the far bank, taller
	//     and longer near the bottom, and the lower ones drift faster (parallax).
	//     More rows and longer dashes toward the bottom, and they stay visible
	//     down to the near bank (fade to 65%), so the faster lower flow can be
	//     seen.
	float gz = floor(zplane);
	float g = vnoise(vec2((wx - t * 14.3 * spd + hash21(vec2(gz, 3.0)) * 550.0) / (11.0 * scl), gz * 0.73));
	float glint_gate = mix(0.82, 0.56, persp); // share of rows with glints: more near the bottom
	float glint_cut = mix(0.80, 0.73, persp);  // noise cut: longer dashes near the bottom
	float glint_fade = mix(1.0, 0.65, k);      // stay visible deep in the river
	float glint = step(glint_cut, g) * step(glint_gate, hash21(vec2(gz, 9.0))) * grow * glint_fade;
	col = mix(col, foam_color.rgb, glint * glint_amount);
	// Splash ring: the thin line now mixes to the brighter foam colour (was
	// edge_color at 0.55) so the thin arc reads in daylight.
	col = mix(col, foam_color.rgb, clamp(ring, 0.0, 1.0) * 0.70);

	// Rain ripples: thin pixel rings and impact dots in the foam colour.
	col = mix(col, foam_color.rgb, ripple.x * ripple_strength);

	// 6. Waterline: one bright pixel row, then one dark one, to seat the bank.
	if (row < 1.0) {
		col = mix(col, edge_color, 0.6);
	} else if (row < 2.0) {
		col *= 0.75;
	}

	COLOR = vec4(col, 1.0);
}
